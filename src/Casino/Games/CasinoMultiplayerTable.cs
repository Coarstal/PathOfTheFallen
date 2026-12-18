using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace DvergrCasino
{
    public enum TablePhase
    {
        WaitingForBets = 0,
        InProgress = 1,
        ShowdownResult = 2
    }

    public class CasinoSeatSnapshot
    {
        public long PlayerId;
        public string PlayerName = "";
        public int TotalBet;
        public int StreetBet;
        public bool Ready;
        public bool Folded;
        public bool Stood;
        public bool Doubled;
        public bool AllIn;
        public int RemainingChips = 1;
        public int LastPayoutReturn;
        public string StatusTag = "";
        public readonly List<int> Cards = new List<int>();
        public readonly Dictionary<int, int> BetMap = new Dictionary<int, int>(); // Roulette (0..111) or Dice (1..13)

        // Blackjack Independent Side Bets («Пара» & «21+3»), Split, Insurance & Surrender
        public int BjPairBet;
        public int BjPairWinReturn;
        public string BjPairWinTag = "";
        public bool BjPairSettled;

        public int Bj21Plus3Bet;
        public int Bj21Plus3WinReturn;
        public string Bj21Plus3WinTag = "";
        public bool Bj21Plus3Settled;

        public bool HasSplit;
        public int ActiveHandIndex; // 0 = Main Hand (Cards), 1 = Split Hand (SplitCards)
        public readonly List<int> SplitCards = new List<int>();
        public int SplitBet;
        public bool SplitDoubled;
        public bool SplitStood;
        public string SplitStatusTag = "";
        public int InsuranceBet;
        public bool InsuranceDecided;
        public bool Surrendered;
    }

    /// <summary>
    /// Attached to each individual Dvergr stool ("SeatStoolHitbox_0..3") around a table so players
    /// can hover & press [E] on the exact chair they want to sit on!
    /// </summary>
    public class CasinoSeatStoolInteractable : MonoBehaviour, Interactable, Hoverable
    {
        private int m_seatIndex = -1;
        private CasinoMultiplayerTable m_table;

        private void EnsureResolved()
        {
            if (m_table == null) m_table = GetComponentInParent<CasinoMultiplayerTable>();
            if (m_seatIndex < 0)
            {
                string n = gameObject.name ?? "";
                int us = n.LastIndexOf('_');
                int parsed;
                if (us >= 0 && int.TryParse(n.Substring(us + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                {
                    m_seatIndex = Mathf.Clamp(parsed, 0, CasinoMultiplayerTable.MaxSeats - 1);
                }
                else
                {
                    m_seatIndex = 0;
                }
            }
        }

        public string GetHoverName()
        {
            EnsureResolved();
            return m_table != null ? m_table.GetHoverName() : "";
        }

        public float GetHoverOffset()
        {
            return 0f;
        }

        public string GetHoverText()
        {
            EnsureResolved();
            if (m_table == null) return "";
            if (m_table.GameKind == CasinoGameKind.Slots) return m_table.GetHoverText();

            CasinoSeatSnapshot seat = m_table.Seats[m_seatIndex];
            long localId = Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L;
            string title = CasinoLocalization.Loc(m_table.GetObjectTitleToken());
            string keyUse = Localization.instance != null ? Localization.instance.Localize("$KEY_Use") : "E";

            if (seat.PlayerId != 0 && seat.PlayerId != localId)
            {
                return string.Format("{0}\n<color=#FF8888>{1} {2} — {3}</color>",
                    title,
                    CasinoLocalization.Loc("$cas_ui_seat"),
                    m_seatIndex + 1,
                    CasinoLocalization.LocFmt("$cas_seat_taken_by", seat.PlayerName));
            }

            return string.Format("{0} — <color=#FFD858>{1} {2}</color> ({3})\n[<color=yellow><b>{4}</b></color>] {5}",
                title,
                CasinoLocalization.Loc("$cas_ui_seat"),
                m_seatIndex + 1,
                CasinoLocalization.Loc("$cas_ui_empty_seat"),
                keyUse,
                CasinoLocalization.LocFmt("$cas_prompt_sit_seat", m_seatIndex + 1));
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold) return false;
            EnsureResolved();
            Player player = user as Player;
            if (m_table == null || player == null || player != Player.m_localPlayer) return false;

            if (m_table.GameKind == CasinoGameKind.Slots)
            {
                return m_table.Interact(user, hold, alt);
            }

            return m_table.InteractAtSpecificSeat(player, m_seatIndex);
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            return false;
        }
    }

    /// <summary>
    /// Networked ZNetView table component supporting up to 4 co-op players seated together
    /// at Roulette (0-36), Blackjack (21), Poker (shared pot + AI Dealer + true No-Limit All-In & side pots),
    /// and Dice (1-6), plus personal instant-spin Eitr Mechanical Slots!
    /// </summary>
    public class CasinoMultiplayerTable : MonoBehaviour, Interactable, Hoverable
    {
        public const int MaxSeats = 4;

        // Action codes sent via RPC_Action
        public const int ActJoinSeat = 1;          // betCode = preferred seat (0..3) or -1
        public const int ActLeaveSeat = 2;
        public const int ActPlaceBet = 3;          // betCode, amount (already deducted on client)
        public const int ActClearBets = 4;         // refunds unspun bets in WaitingForBets
        public const int ActStartOrSpin = 5;       // Ready / Deal / Spin / Roll
        public const int ActSwitchSeat = 7;        // betCode = desired free seat (0..3) while seated!
        public const int ActSetExactBet = 8;       // amount = exact target staged bet (refunding excess if decreased)
        public const int ActBjHit = 10;
        public const int ActBjStand = 11;
        public const int ActBjDouble = 12;         // extra bet amount already deducted on client
        public const int ActBjPlaceSideBetPair = 13;    // Blackjack pre-deal Perfect Pairs side bet
        public const int ActBjPlaceSideBet21Plus3 = 14; // Blackjack pre-deal 21+3 side bet
        public const int ActBjSplit = 15;               // Blackjack Split (+1x main bet already deducted)
        public const int ActBjInsurance = 16;           // Blackjack Insurance vs Dealer Ace (50% main bet deducted)
        public const int ActBjSurrender = 17;           // Blackjack Late Surrender (returns 50% of main bet)
        public const int ActBjClearSingleCircle = 18;   // betCode: 0 = Main Circle, 1 = Left Pair Circle, 2 = Right 21+3 Circle
        public const int ActPkCheckCall = 20;      // call delta already deducted on client
        public const int ActPkRaise = 21;          // call + raise delta already deducted on client
        public const int ActPkFold = 22;
        public const int ActPkAllIn = 23;          // full remaining inventory chips pushed All-In!
        public const int ActPkSetHighStakesMode = 24; // betCode = 1 for VIP High-Stakes (1000+, unlimited), 0 for Standard (10..10000)

        public const int StandardPokerMinBet = 10;
        public const int StandardPokerMaxHandBet = 10000;
        public const int HighStakesPokerMinBet = 1000;
        public const int UnlimitedPokerMaxHandBet = 400000000; // 400M per player (5 * 400M = 2.0B, safe inside 32-bit int)

        private static readonly List<CasinoMultiplayerTable> s_allTables = new List<CasinoMultiplayerTable>();

        public CasinoGameKind GameKind = CasinoGameKind.Roulette;
        private ZNetView m_nview;

        // Synced / local snapshot read by CasinoGamesUI & CasinoTableLiveVisuals
        public TablePhase Phase = TablePhase.WaitingForBets;
        public readonly CasinoSeatSnapshot[] Seats = new CasinoSeatSnapshot[MaxSeats];
        public readonly List<int> DealerCards = new List<int>();
        public readonly List<int> CommunityCards = new List<int>();
        public bool DealerRevealHole;
        public bool DealerFolded;
        public int DealerStreetBet;
        public int DealerTotalBet;
        public string DealerActionTag = "";
        public int SharedPot;
        public int CurrentStreetMaxBet;
        public int PokerStreet; // 0=PreFlop, 1=Flop, 2=Turn, 3=River, 4=Showdown
        public int RaisesThisStreet;
        public int ActiveTurnSeat = -1;
        public int LastOutcomeNumber = -1; // Roulette 0..36 or Dice 1..6
        public int SpinSequenceId;
        public string TableBannerText = "";

        // Synced post-hand result fields for Poker Result Notification Modal
        public int HandResultSeqId;
        public int HandEndReason; // 0=None, 1=Showdown, 2=WonByFold
        public string LastWinnerNames = "";
        public int LastWinningCategory = -1;
        public int PreferredLocalSeatHint = -1;
        public bool IsDedicatedVipPokerTable;
        public bool IsHighStakesPoker;

        public int GetPokerMinBet()
        {
            if (IsHighStakesPoker || IsDedicatedVipPokerTable) return HighStakesPokerMinBet;
            return CasinoConfig.PokerMinBetChips != null
                ? Mathf.Clamp(CasinoConfig.PokerMinBetChips.Value, 1, StandardPokerMaxHandBet)
                : StandardPokerMinBet;
        }

        public int GetPokerMaxHandBet()
        {
            return (IsHighStakesPoker || IsDedicatedVipPokerTable) ? UnlimitedPokerMaxHandBet : StandardPokerMaxHandBet;
        }

        public const float RouletteSpinDuration = 8.50f;
        public const float DiceRollDuration = 1.60f;
        public const float BlackjackCardDealInterval = 0.70f;
        public const float BlackjackDealerRevealDelay = 0.95f;
        public const float BlackjackDealerDrawInterval = 1.18f;
        public const float PostRoundAutoClearSeconds = 5.0f;

        // Authoritative owner-only deck/shoe & timers
        private List<int> m_ownerShoe = new List<int>();
        private float m_turnTimeoutTimer;
        private float m_coopSpinCountdown = -1f;
        private float m_pokerRunoutTimer = -1f;
        private float m_spinResolveTimer = -1f;
        private float m_bjSideBetSettleTimer = -1f;
        private float m_bjDealerStepTimer = -1f;
        private int m_bjDealerStepStage; // 0=Idle, 1=FlipHoleCard, 2=DrawStepByStepOrFinalize
        private float m_showdownAutoClearTimer = -1f;
        private int m_dealerPokerBluffPlan; // 0=Balanced, 1=Intentional Trash Power-Bluff, 2=Sticky Trap & Value
        private bool m_rpcsRegistered;

        private void Awake()
        {
            InferKindFromPrefabName();
            for (int i = 0; i < MaxSeats; i++)
            {
                Seats[i] = new CasinoSeatSnapshot();
            }

            m_nview = GetComponent<ZNetView>();
            EnsureRpcsRegistered();

            if (GameKind == CasinoGameKind.Dice && GetComponent<CasinoMonopolyEngine>() == null)
            {
                gameObject.AddComponent<CasinoMonopolyEngine>();
            }
        }

        private void EnsureRpcsRegistered()
        {
            if (m_rpcsRegistered) return;
            if (m_nview == null) m_nview = GetComponent<ZNetView>();
            if (m_nview != null && m_nview.IsValid())
            {
                m_rpcsRegistered = true;
                m_nview.Register<ZPackage>("CAS_Action", RPC_ActionPkg);
                m_nview.Register<string>("CAS_State", RPC_State);
                m_nview.Register<ZPackage>("CAS_Payout", RPC_PayoutPkg);
                m_nview.Register<string, int, string>("CAS_BigWin", RPC_BigWin);
            }
        }

        private void OnEnable()
        {
            if (!s_allTables.Contains(this)) s_allTables.Add(this);
        }

        private void OnDisable()
        {
            s_allTables.Remove(this);
        }

        private void OnDestroy()
        {
            s_allTables.Remove(this);
        }

        private void Update()
        {
            if (GameKind == CasinoGameKind.Slots || GameKind == CasinoGameKind.Dice) return;
            EnsureRpcsRegistered();

            if (m_nview != null && m_nview.IsValid())
            {
                long owner = m_nview.GetZDO().GetOwner();
                if (owner == 0L && (Phase != TablePhase.WaitingForBets || CountOccupiedSeats() > 0))
                {
                    m_nview.ClaimOwnership();
                }
                if (!m_nview.IsOwner() && m_nview.GetZDO().GetOwner() != 0L)
                {
                    return;
                }
            }

            // Co-op countdown when 2+ players are seated
            if (Phase == TablePhase.WaitingForBets && m_coopSpinCountdown > 0f)
            {
                m_coopSpinCountdown -= Time.deltaTime;
                if (m_coopSpinCountdown <= 0f)
                {
                    m_coopSpinCountdown = -1f;
                    if (GameKind == CasinoGameKind.Roulette) ExecuteOwnerRouletteSpin();
                    else if (GameKind == CasinoGameKind.Dice) ExecuteOwnerDiceRoll();
                    else if (GameKind == CasinoGameKind.Blackjack) ExecuteOwnerBlackjackStart();
                    else if (GameKind == CasinoGameKind.Poker) ExecuteOwnerPokerStart();
                }
            }

            // Automatic 5-second post-round cleanup (ShowdownResult -> WaitingForBets)
            if (Phase == TablePhase.ShowdownResult && m_showdownAutoClearTimer > 0f)
            {
                m_showdownAutoClearTimer -= Time.deltaTime;
                if (m_showdownAutoClearTimer <= 0f)
                {
                    m_showdownAutoClearTimer = -1f;
                    PrepareFreshBettingPhase();
                    BroadcastTableState();
                }
            }

            // Authoritative Roulette (8.5s) / Dice (1.6s) spin timer — payouts & result fire ONLY when wheel/die stops!
            if ((GameKind == CasinoGameKind.Roulette || GameKind == CasinoGameKind.Dice) &&
                Phase == TablePhase.InProgress && m_spinResolveTimer > 0f)
            {
                m_spinResolveTimer -= Time.deltaTime;
                if (m_spinResolveTimer <= 0f)
                {
                    m_spinResolveTimer = -1f;
                    if (GameKind == CasinoGameKind.Roulette) FinishOwnerRouletteSpin();
                    else FinishOwnerDiceRoll();
                }
                return;
            }

            // Independent Blackjack Side-Bet Settlement («ПАРА» & «21+3») right after the opening 4 cards finish dealing!
            if (GameKind == CasinoGameKind.Blackjack && Phase == TablePhase.InProgress && m_bjSideBetSettleTimer > 0f)
            {
                m_bjSideBetSettleTimer -= Time.deltaTime;
                if (m_bjSideBetSettleTimer <= 0f)
                {
                    m_bjSideBetSettleTimer = -1f;
                    SettlePendingBlackjackSideBetsIndependently(true);
                }
            }

            // Realistic step-by-step Blackjack Dealer turn (flip hole card -> pause -> draw 1 card every ~1.18s -> finalize)!
            if (GameKind == CasinoGameKind.Blackjack && Phase == TablePhase.InProgress && m_bjDealerStepStage > 0)
            {
                m_bjDealerStepTimer -= Time.deltaTime;
                if (m_bjDealerStepTimer <= 0f)
                {
                    StepOwnerBlackjackDealerSequence();
                }
                return;
            }

            // Dramatic street-by-street All-In Runout in Poker (Flop -> Turn -> River -> Showdown)!
            if (GameKind == CasinoGameKind.Poker && Phase == TablePhase.InProgress && m_pokerRunoutTimer > 0f)
            {
                m_pokerRunoutTimer -= Time.deltaTime;
                if (m_pokerRunoutTimer <= 0f)
                {
                    m_pokerRunoutTimer = -1f;
                    StepOwnerPokerAllInRunout();
                }
                return;
            }

            // Disconnect / Co-Op AFK safety:
            // - Solo player physically at the table: Dealer waits INDEFINITELY (never auto-plays your hand!).
            // - 2+ players physically at the table: 4-minute generous patience before fallback.
            // - Disconnected / walked-away ghost player: 10-second cleanup so friends aren't stuck.
            if (Phase == TablePhase.InProgress && ActiveTurnSeat >= 0 && ActiveTurnSeat < MaxSeats)
            {
                long activePid = Seats[ActiveTurnSeat].PlayerId;
                bool presentAtTable = IsSeatedPlayerPresentNearTable(activePid, 14f);
                if (presentAtTable && CountOccupiedSeats() <= 1)
                {
                    m_turnTimeoutTimer = 0f;
                }
                else
                {
                    float timeoutLimit = presentAtTable ? 240f : 10f;
                    m_turnTimeoutTimer += Time.deltaTime;
                    if (m_turnTimeoutTimer >= timeoutLimit)
                    {
                        m_turnTimeoutTimer = 0f;
                        if (GameKind == CasinoGameKind.Blackjack) OwnerBlackjackStand(ActiveTurnSeat);
                        else if (GameKind == CasinoGameKind.Poker) OwnerPokerFold(ActiveTurnSeat);
                    }
                }
            }
        }

        private bool IsSeatedPlayerPresentNearTable(long playerId, float maxDist)
        {
            if (playerId == 0) return false;
            List<Player> players = Player.GetAllPlayers();
            if (players == null) return false;
            float maxSq = maxDist * maxDist;
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p != null && !p.IsDead() && p.GetPlayerID() == playerId)
                {
                    return (p.transform.position - transform.position).sqrMagnitude <= maxSq;
                }
            }
            return false;
        }

        private void InferKindFromPrefabName()
        {
            string n = gameObject.name ?? "";
            if (n.IndexOf("Blackjack", StringComparison.OrdinalIgnoreCase) >= 0) GameKind = CasinoGameKind.Blackjack;
            else if (n.IndexOf("Poker", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                GameKind = CasinoGameKind.Poker;
                if (n.IndexOf("PokerVIP", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    IsDedicatedVipPokerTable = true;
                    IsHighStakesPoker = true;
                }
            }
            else if (n.IndexOf("Dice", StringComparison.OrdinalIgnoreCase) >= 0) GameKind = CasinoGameKind.Dice;
            else if (n.IndexOf("Slot", StringComparison.OrdinalIgnoreCase) >= 0) GameKind = CasinoGameKind.Slots;
            else GameKind = CasinoGameKind.Roulette;
        }

        public static CasinoMultiplayerTable FindNearestTable(Vector3 pos, CasinoGameKind kind, float maxDist)
        {
            CasinoMultiplayerTable best = null;
            float bestSq = maxDist * maxDist;
            for (int i = 0; i < s_allTables.Count; i++)
            {
                CasinoMultiplayerTable t = s_allTables[i];
                if (t == null || t.GameKind != kind) continue;
                float sq = (t.transform.position - pos).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = t;
                }
            }
            return best;
        }

        public string GetObjectTitleToken()
        {
            switch (GameKind)
            {
                case CasinoGameKind.Blackjack: return "$cas_obj_blackjack";
                case CasinoGameKind.Poker: return (IsDedicatedVipPokerTable || IsHighStakesPoker) ? "$cas_obj_poker_vip" : "$cas_obj_poker";
                case CasinoGameKind.Dice: return "$cas_obj_dice";
                case CasinoGameKind.Slots: return "$cas_obj_slots";
                default: return "$cas_obj_roulette";
            }
        }

        public string GetHoverName()
        {
            return CasinoLocalization.Loc(GetObjectTitleToken());
        }

        public float GetHoverOffset()
        {
            return 0f;
        }

        public string GetHoverText()
        {
            int occ = CountOccupiedSeats();
            string seatInfo = (GameKind == CasinoGameKind.Slots)
                ? ""
                : string.Format(" ({0}/{1})", occ, MaxSeats);

            return string.Format("{0}{1}\n[<color=yellow><b>$KEY_Use</b></color>] {2}",
                CasinoLocalization.Loc(GetObjectTitleToken()),
                seatInfo,
                CasinoLocalization.Loc("$cas_prompt_play"))
                .Replace("$KEY_Use", Localization.instance != null ? Localization.instance.Localize("$KEY_Use") : "E");
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold) return false;
            Player player = user as Player;
            if (player == null || player != Player.m_localPlayer) return false;

            if (GameKind == CasinoGameKind.Slots)
            {
                PreferredLocalSeatHint = 0;
                CasinoMusicAndSfx.PlayChipClink();
                CasinoGamesUI.OpenForTable(this);
                return true;
            }

            // Clicking the tabletop picks the closest open stool to where the player is standing!
            int nearestSeat = FindClosestFreeSeatToWorldPos(player.transform.position, player.GetPlayerID());
            if (nearestSeat < 0)
            {
                player.Message(MessageHud.MessageType.Center, "$cas_seat_already_taken");
                return false;
            }
            return InteractAtSpecificSeat(player, nearestSeat);
        }

        public bool InteractAtSpecificSeat(Player player, int desiredSeatIdx)
        {
            if (player == null || player != Player.m_localPlayer) return false;
            int clamped = Mathf.Clamp(desiredSeatIdx, 0, MaxSeats - 1);
            long myId = player.GetPlayerID();

            if (GameKind == CasinoGameKind.Dice)
            {
                CasinoMonopolyEngine mono = GetComponent<CasinoMonopolyEngine>();
                if (mono != null)
                {
                    int existingMonoSlot = mono.FindHumanSlot(myId);
                    if (existingMonoSlot >= 0)
                    {
                        clamped = existingMonoSlot;
                    }
                    else if (Seats[clamped].PlayerId != 0 && Seats[clamped].PlayerId != myId)
                    {
                        player.Message(MessageHud.MessageType.Center, "$cas_seat_already_taken");
                        return false;
                    }

                    PreferredLocalSeatHint = clamped;
                    CasinoMusicAndSfx.PlayChipClink();
                    mono.SendAction(CasinoMonopolyEngine.ActPlayerSatBackDown, clamped);
                    CasinoGamesUI.OpenForTable(this);
                    return true;
                }
            }

            if (Seats[clamped].PlayerId != 0 && Seats[clamped].PlayerId != myId)
            {
                player.Message(MessageHud.MessageType.Center, "$cas_seat_already_taken");
                return false;
            }

            PreferredLocalSeatHint = clamped;
            CasinoMusicAndSfx.PlayChipClink();
            SendActionToOwner(ActJoinSeat, clamped, 0);
            CasinoGamesUI.OpenForTable(this);
            return true;
        }

        public void RequestSwitchSeatFromHud(int desiredSeatIdx)
        {
            Player local = Player.m_localPlayer;
            if (local == null || GameKind == CasinoGameKind.Slots) return;
            if (Phase == TablePhase.InProgress) return;

            int clamped = Mathf.Clamp(desiredSeatIdx, 0, MaxSeats - 1);
            if (Seats[clamped].PlayerId != 0) return;

            PreferredLocalSeatHint = clamped;
            CasinoMusicAndSfx.PlayChipClink();
            SendActionToOwner(ActSwitchSeat, clamped, 0);
        }

        public int FindClosestFreeSeatToWorldPos(Vector3 playerWorldPos, long myPlayerId)
        {
            int existing = FindSeatForPlayer(myPlayerId);
            if (existing >= 0) return existing;

            int best = -1;
            float bestSq = float.MaxValue;
            for (int i = 0; i < MaxSeats; i++)
            {
                if (Seats[i].PlayerId != 0) continue;
                Transform anchor = transform.Find("SeatAnchor_" + i);
                Vector3 wPos = anchor != null ? anchor.position : transform.position;
                float sq = (wPos - playerWorldPos).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = i;
                }
            }
            return best;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            return false;
        }

        public int CountOccupiedSeats()
        {
            int c = 0;
            for (int i = 0; i < MaxSeats; i++)
            {
                if (Seats[i] != null && Seats[i].PlayerId != 0) c++;
            }
            return c;
        }

        public int FindSeatForPlayer(long playerId)
        {
            if (playerId == 0) return -1;
            for (int i = 0; i < MaxSeats; i++)
            {
                if (Seats[i] != null && Seats[i].PlayerId == playerId) return i;
            }
            return -1;
        }

        public void SendActionToOwner(int actionCode, int betCode, int chipAmount)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;
            EnsureRpcsRegistered();
            long pid = local.GetPlayerID();
            string pname = local.GetPlayerName() ?? "Viking";
            int remChips = CasinoChipSystem.CountChips(local);

            if (m_nview != null && m_nview.IsValid())
            {
                long owner = m_nview.GetZDO().GetOwner();
                if (owner == 0L)
                {
                    m_nview.ClaimOwnership();
                    owner = m_nview.GetZDO().GetOwner();
                }

                if (owner == 0L || m_nview.IsOwner())
                {
                    RPC_Action(0L, pid, pname, actionCode, betCode, chipAmount, remChips);
                }
                else
                {
                    ZPackage pkg = new ZPackage();
                    pkg.Write(pid);
                    pkg.Write(pname);
                    pkg.Write(actionCode);
                    pkg.Write(betCode);
                    pkg.Write(chipAmount);
                    pkg.Write(remChips);
                    m_nview.InvokeRPC(owner, "CAS_Action", pkg);
                }
            }
            else
            {
                RPC_Action(0L, pid, pname, actionCode, betCode, chipAmount, remChips);
            }
        }

        private void RPC_ActionPkg(long sender, ZPackage pkg)
        {
            if (pkg == null) return;
            long pid = pkg.ReadLong();
            string pname = pkg.ReadString();
            int act = pkg.ReadInt();
            int betCode = pkg.ReadInt();
            int amt = pkg.ReadInt();
            int remChips = (pkg.GetPos() < pkg.Size()) ? pkg.ReadInt() : 1;
            RPC_Action(sender, pid, pname, act, betCode, amt, remChips);
        }

        public void TriggerBigWinBroadcast(string playerName, int netProfitChips)
        {
            int threshold = CasinoConfig.BigWinAnnounceThresholdChips != null ? CasinoConfig.BigWinAnnounceThresholdChips.Value : 100;
            if (netProfitChips < threshold) return;

            string gameTitle = CasinoLocalization.Loc(GetObjectTitleToken());
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.InvokeRPC(ZNetView.Everybody, "CAS_BigWin", playerName, netProfitChips, gameTitle);
            }
            else
            {
                RPC_BigWin(0L, playerName, netProfitChips, gameTitle);
            }
        }

        // ====================================================================
        // AUTHORITATIVE OWNER TABLE STATE MACHINE
        // ====================================================================
        private void RPC_Action(long sender, long playerId, string playerName, int actionCode, int betCode, int amount, int remainingChips = 1)
        {
            if (m_nview != null && m_nview.IsValid())
            {
                if (m_nview.GetZDO().GetOwner() == 0L)
                {
                    m_nview.ClaimOwnership();
                }
                if (!m_nview.IsOwner() && m_nview.GetZDO().GetOwner() != 0L)
                {
                    return;
                }
            }

            int seatIdx = FindSeatForPlayer(playerId);

            if (actionCode == ActJoinSeat)
            {
                if (seatIdx < 0)
                {
                    int pref = (betCode >= 0 && betCode < MaxSeats && Seats[betCode].PlayerId == 0) ? betCode : -1;
                    if (pref < 0)
                    {
                        for (int i = 0; i < MaxSeats; i++)
                        {
                            if (Seats[i].PlayerId == 0) { pref = i; break; }
                        }
                    }

                    if (pref >= 0)
                    {
                        ResetSeat(Seats[pref]);
                        Seats[pref].PlayerId = playerId;
                        Seats[pref].PlayerName = playerName;
                        Seats[pref].RemainingChips = remainingChips;
                        if (Phase == TablePhase.InProgress)
                        {
                            Seats[pref].Folded = true;
                            Seats[pref].Stood = true;
                        }
                        seatIdx = pref;
                    }
                }
                else
                {
                    Seats[seatIdx].RemainingChips = remainingChips;
                }
                BroadcastTableState();
                return;
            }

            if (actionCode == ActSwitchSeat)
            {
                int target = Mathf.Clamp(betCode, 0, MaxSeats - 1);
                if (Phase != TablePhase.InProgress && seatIdx >= 0 && seatIdx != target && Seats[target].PlayerId == 0)
                {
                    CasinoSeatSnapshot src = Seats[seatIdx];
                    CasinoSeatSnapshot dst = Seats[target];
                    ResetSeat(dst);
                    dst.PlayerId = src.PlayerId;
                    dst.PlayerName = src.PlayerName;
                    dst.RemainingChips = remainingChips;
                    if (Phase == TablePhase.WaitingForBets)
                    {
                        dst.TotalBet = src.TotalBet;
                        dst.BjPairBet = src.BjPairBet;
                        dst.Bj21Plus3Bet = src.Bj21Plus3Bet;
                        dst.Ready = src.Ready;
                        dst.AllIn = src.AllIn;
                        foreach (var kv in src.BetMap) dst.BetMap[kv.Key] = kv.Value;
                    }
                    ResetSeat(src);
                    BroadcastTableState();
                }
                return;
            }

            if (seatIdx < 0)
            {
                for (int i = 0; i < MaxSeats; i++)
                {
                    if (Seats[i].PlayerId == 0)
                    {
                        ResetSeat(Seats[i]);
                        Seats[i].PlayerId = playerId;
                        Seats[i].PlayerName = playerName;
                        Seats[i].RemainingChips = remainingChips;
                        seatIdx = i;
                        break;
                    }
                }
                if (seatIdx < 0)
                {
                    if (amount > 0) DispatchPayout(playerId, playerName, amount, 0, "");
                    return;
                }
            }

            CasinoSeatSnapshot seat = Seats[seatIdx];
            seat.RemainingChips = remainingChips;

            if (actionCode == ActLeaveSeat)
            {
                int pendingStaked = seat.TotalBet + seat.BjPairBet + seat.Bj21Plus3Bet;
                if ((Phase == TablePhase.WaitingForBets || Phase == TablePhase.ShowdownResult) && pendingStaked > 0)
                {
                    if (Phase == TablePhase.WaitingForBets)
                    {
                        seat.TotalBet = 0;
                        seat.BjPairBet = 0;
                        seat.Bj21Plus3Bet = 0;
                        seat.BetMap.Clear();
                        DispatchPayout(playerId, playerName, pendingStaked, 0, "");
                    }
                }
                else if (Phase == TablePhase.InProgress)
                {
                    int unsettledPair = (!seat.BjPairSettled) ? seat.BjPairBet : 0;
                    int unsettled213 = (!seat.Bj21Plus3Settled) ? seat.Bj21Plus3Bet : 0;
                    int forfeited = seat.TotalBet + (seat.HasSplit ? seat.SplitBet : 0) +
                                    unsettledPair + unsettled213 + seat.InsuranceBet;
                    if (forfeited > 0)
                    {
                        CasinoLedgerSystem.RecordCasinoDelta(playerName, forfeited);
                    }
                    seat.Folded = true;
                    seat.Stood = true;
                    seat.SplitStood = true;
                    if (ActiveTurnSeat == seatIdx)
                    {
                        if (GameKind == CasinoGameKind.Blackjack) AdvanceBlackjackTurn();
                        else if (GameKind == CasinoGameKind.Poker) AdvancePokerTurn(seatIdx);
                    }
                }
                ResetSeat(seat);
                BroadcastTableState();
                return;
            }

            if (Phase == TablePhase.ShowdownResult &&
                (actionCode == ActPlaceBet || actionCode == ActBjPlaceSideBetPair || actionCode == ActBjPlaceSideBet21Plus3 ||
                 actionCode == ActSetExactBet || actionCode == ActStartOrSpin || actionCode == ActPkSetHighStakesMode))
            {
                PrepareFreshBettingPhase();
            }

            if (actionCode == ActPkSetHighStakesMode)
            {
                if (GameKind != CasinoGameKind.Poker || IsDedicatedVipPokerTable || Phase != TablePhase.WaitingForBets)
                {
                    return;
                }
                bool wantVip = (betCode != 0);
                if (wantVip != IsHighStakesPoker)
                {
                    for (int i = 0; i < MaxSeats; i++)
                    {
                        CasinoSeatSnapshot st = Seats[i];
                        if (st.PlayerId != 0 && st.TotalBet > 0)
                        {
                            int refBet = st.TotalBet;
                            st.TotalBet = 0;
                            st.Ready = false;
                            st.AllIn = false;
                            st.RemainingChips += refBet;
                            DispatchPayout(st.PlayerId, st.PlayerName, refBet, 0, "");
                        }
                    }
                    IsHighStakesPoker = wantVip;
                    m_coopSpinCountdown = -1f;
                    BroadcastTableState();
                }
                return;
            }

            if (actionCode == ActSetExactBet)
            {
                if (Phase != TablePhase.WaitingForBets) return;
                int targetAmt = Mathf.Max(0, amount);
                int minReq = (GameKind == CasinoGameKind.Poker) ? GetPokerMinBet() : CasinoConfig.GetMinBetForGame(GameKind);
                if (targetAmt > 0 && targetAmt < minReq) targetAmt = minReq;
                if (targetAmt < seat.TotalBet)
                {
                    int refund = seat.TotalBet - targetAmt;
                    seat.TotalBet = targetAmt;
                    seat.RemainingChips = remainingChips + refund;
                    seat.AllIn = false;
                    if (targetAmt == 0)
                    {
                        seat.Ready = false;
                        seat.BetMap.Clear();
                    }
                    DispatchPayout(playerId, playerName, refund, 0, "");
                    BroadcastTableState();
                }
                return;
            }

            if (actionCode == ActBjPlaceSideBetPair || actionCode == ActBjPlaceSideBet21Plus3)
            {
                if (GameKind != CasinoGameKind.Blackjack || Phase != TablePhase.WaitingForBets)
                {
                    if (amount > 0) DispatchPayout(playerId, playerName, amount, 0, "");
                    return;
                }
                if (actionCode == ActBjPlaceSideBetPair) seat.BjPairBet += amount;
                else seat.Bj21Plus3Bet += amount;
                seat.RemainingChips = remainingChips;
                BroadcastTableState();
                return;
            }

            if (actionCode == ActPlaceBet)
            {
                if (Phase != TablePhase.WaitingForBets)
                {
                    if (amount > 0) DispatchPayout(playerId, playerName, amount, 0, "");
                    return;
                }

                if (GameKind == CasinoGameKind.Poker)
                {
                    int maxHand = GetPokerMaxHandBet();
                    if ((long)seat.TotalBet + amount > maxHand)
                    {
                        int allowedAdd = Mathf.Max(0, maxHand - seat.TotalBet);
                        int excess = amount - allowedAdd;
                        amount = allowedAdd;
                        remainingChips += excess;
                        if (excess > 0) DispatchPayout(playerId, playerName, excess, 0, "");
                    }
                }

                seat.TotalBet += amount;
                seat.RemainingChips = remainingChips;
                if (GameKind == CasinoGameKind.Poker)
                {
                    seat.AllIn = (seat.TotalBet > 0 && (remainingChips <= 0 || seat.TotalBet >= GetPokerMaxHandBet()));
                }
                if (GameKind == CasinoGameKind.Roulette || GameKind == CasinoGameKind.Dice)
                {
                    int cur;
                    seat.BetMap.TryGetValue(betCode, out cur);
                    seat.BetMap[betCode] = cur + amount;
                }
                BroadcastTableState();
                return;
            }

            if (actionCode == ActClearBets)
            {
                if (Phase == TablePhase.ShowdownResult)
                {
                    PrepareFreshBettingPhase();
                    BroadcastTableState();
                    return;
                }
                int refund = seat.TotalBet + seat.BjPairBet + seat.Bj21Plus3Bet;
                if (Phase == TablePhase.WaitingForBets && refund > 0)
                {
                    seat.TotalBet = 0;
                    seat.BjPairBet = 0;
                    seat.Bj21Plus3Bet = 0;
                    seat.Ready = false;
                    seat.AllIn = false;
                    seat.RemainingChips = remainingChips + refund;
                    seat.BetMap.Clear();
                    DispatchPayout(playerId, playerName, refund, 0, "");
                    BroadcastTableState();
                }
                return;
            }

            if (actionCode == ActBjClearSingleCircle)
            {
                if (GameKind == CasinoGameKind.Blackjack && Phase == TablePhase.WaitingForBets)
                {
                    int refund = 0;
                    if (betCode == 0 && seat.TotalBet > 0)
                    {
                        refund = seat.TotalBet;
                        seat.TotalBet = 0;
                        seat.Ready = false;
                    }
                    else if (betCode == 1 && seat.BjPairBet > 0)
                    {
                        refund = seat.BjPairBet;
                        seat.BjPairBet = 0;
                    }
                    else if (betCode == 2 && seat.Bj21Plus3Bet > 0)
                    {
                        refund = seat.Bj21Plus3Bet;
                        seat.Bj21Plus3Bet = 0;
                    }

                    if (refund > 0)
                    {
                        seat.RemainingChips = remainingChips + refund;
                        DispatchPayout(playerId, playerName, refund, 0, "");
                        BroadcastTableState();
                    }
                }
                return;
            }

            if (actionCode == ActStartOrSpin)
            {
                if (Phase != TablePhase.WaitingForBets) return;
                int minReqBet = (GameKind == CasinoGameKind.Poker) ? GetPokerMinBet() : CasinoConfig.GetMinBetForGame(GameKind);
                if (seat.TotalBet < minReqBet) return;

                seat.Ready = true;
                int occCount = CountOccupiedSeats();
                bool allSeatedReady = true;
                for (int i = 0; i < MaxSeats; i++)
                {
                    if (Seats[i].PlayerId != 0 && (!Seats[i].Ready || Seats[i].TotalBet < minReqBet))
                    {
                        allSeatedReady = false;
                        break;
                    }
                }

                if (occCount <= 1 || allSeatedReady)
                {
                    m_coopSpinCountdown = -1f;
                    if (GameKind == CasinoGameKind.Roulette) ExecuteOwnerRouletteSpin();
                    else if (GameKind == CasinoGameKind.Dice) ExecuteOwnerDiceRoll();
                    else if (GameKind == CasinoGameKind.Blackjack) ExecuteOwnerBlackjackStart();
                    else if (GameKind == CasinoGameKind.Poker) ExecuteOwnerPokerStart();
                }
                else
                {
                    if (m_coopSpinCountdown < 0f) m_coopSpinCountdown = 5.0f;
                    TableBannerText = CasinoLocalization.Loc("$cas_coop_countdown");
                    BroadcastTableState();
                }
                return;
            }

            // In-Progress Blackjack Actions (Hit, Stand, Double, Split, Insurance, Surrender)
            if (GameKind == CasinoGameKind.Blackjack && Phase == TablePhase.InProgress)
            {
                if (ActiveTurnSeat != seatIdx)
                {
                    if (amount > 0) DispatchPayout(playerId, playerName, amount, 0, "");
                    return;
                }
                m_turnTimeoutTimer = 0f;

                bool dealerSecretNatural = (DealerCards.Count == 2) && CasinoCardEngine.IsNaturalBlackjack(DealerCards);
                bool dealerShowsAce = (DealerCards.Count > 0) && (CasinoCardEngine.CardRank(DealerCards[0]) == 12);

                if (actionCode == ActBjInsurance)
                {
                    bool canInsure = dealerShowsAce && seat.InsuranceBet == 0 && !seat.InsuranceDecided &&
                                     !seat.HasSplit && seat.Cards.Count == 2 && !seat.Doubled && !seat.Surrendered && amount > 0;
                    if (!canInsure)
                    {
                        if (amount > 0) DispatchPayout(playerId, playerName, amount, 0, "");
                        return;
                    }

                    seat.InsuranceBet = amount;
                    seat.InsuranceDecided = true;
                    if (dealerSecretNatural || CasinoCardEngine.IsNaturalBlackjack(seat.Cards))
                    {
                        seat.Stood = true;
                        AdvanceBlackjackTurn(0.55f);
                    }
                    else
                    {
                        BroadcastTableState();
                    }
                    return;
                }

                // If Dealer was showing an Ace and secretly has Natural Blackjack, peeking immediately ends this seat's turn
                // (refunding any Double/Split bet just clicked so the player never loses extra chips to a hidden Natural BJ!)
                if (dealerSecretNatural)
                {
                    if (amount > 0) DispatchPayout(playerId, playerName, amount, 0, "");
                    seat.InsuranceDecided = true;
                    seat.Stood = true;
                    AdvanceBlackjackTurn(0.45f);
                    return;
                }

                seat.InsuranceDecided = true;

                if (actionCode == ActBjSurrender)
                {
                    if (!seat.HasSplit && seat.Cards.Count == 2 && !seat.Doubled && !seat.Surrendered)
                    {
                        seat.Surrendered = true;
                        seat.Stood = true;
                        seat.StatusTag = "$cas_bj_surrendered";
                        AdvanceBlackjackTurn(0.50f);
                    }
                    return;
                }

                if (actionCode == ActBjSplit)
                {
                    if (!seat.HasSplit && seat.Cards.Count == 2 && !seat.Doubled && !seat.Surrendered &&
                        amount > 0 && CasinoCardEngine.CanSplitBlackjackCards(seat.Cards))
                    {
                        int secondCard = seat.Cards[1];
                        seat.Cards.RemoveAt(1);
                        seat.SplitCards.Clear();
                        seat.SplitCards.Add(secondCard);

                        seat.HasSplit = true;
                        seat.SplitBet = amount;
                        seat.ActiveHandIndex = 0;
                        seat.SplitDoubled = false;
                        seat.SplitStood = false;
                        seat.SplitStatusTag = "";

                        seat.Cards.Add(DrawCardFromOwnerShoe(6));
                        seat.SplitCards.Add(DrawCardFromOwnerShoe(6));

                        bool soft1;
                        int tot1 = CasinoCardEngine.EvaluateBlackjackTotal(seat.Cards, out soft1);
                        if (tot1 >= 21)
                        {
                            seat.StatusTag = (tot1 > 21) ? "$cas_bj_bust" : "21";
                            FinishCurrentBlackjackHandOrAdvanceSeat(seatIdx, 0.85f);
                        }
                        else
                        {
                            TableBannerText = CasinoLocalization.LocFmt("$cas_turn_fmt", seat.PlayerName) +
                                              " (" + CasinoLocalization.Loc("$cas_bj_hand_1") + ")";
                            BroadcastTableState();
                        }
                    }
                    else if (amount > 0)
                    {
                        DispatchPayout(playerId, playerName, amount, 0, "");
                    }
                    return;
                }

                if (actionCode == ActBjHit)
                {
                    bool onSplitHand = seat.HasSplit && (seat.ActiveHandIndex == 1);
                    List<int> targetHand = onSplitHand ? seat.SplitCards : seat.Cards;
                    targetHand.Add(DrawCardFromOwnerShoe(6));
                    bool soft;
                    int tot = CasinoCardEngine.EvaluateBlackjackTotal(targetHand, out soft);
                    if (tot >= 21)
                    {
                        string tag = (tot > 21) ? "$cas_bj_bust" : "21";
                        if (onSplitHand) seat.SplitStatusTag = tag;
                        else seat.StatusTag = tag;
                        FinishCurrentBlackjackHandOrAdvanceSeat(seatIdx, 0.90f);
                    }
                    else
                    {
                        BroadcastTableState();
                    }
                }
                else if (actionCode == ActBjStand)
                {
                    OwnerBlackjackStand(seatIdx);
                }
                else if (actionCode == ActBjDouble)
                {
                    bool onSplitHand = seat.HasSplit && (seat.ActiveHandIndex == 1);
                    List<int> targetHand = onSplitHand ? seat.SplitCards : seat.Cards;
                    bool alreadyDoubled = onSplitHand ? seat.SplitDoubled : seat.Doubled;

                    if (targetHand.Count == 2 && !alreadyDoubled && amount > 0)
                    {
                        if (onSplitHand)
                        {
                            seat.SplitBet += amount;
                            seat.SplitDoubled = true;
                        }
                        else
                        {
                            seat.TotalBet += amount;
                            seat.Doubled = true;
                        }

                        targetHand.Add(DrawCardFromOwnerShoe(6));
                        bool soft;
                        int tot = CasinoCardEngine.EvaluateBlackjackTotal(targetHand, out soft);
                        string tag = (tot > 21) ? "$cas_bj_bust" : ("x2 (" + tot + ")");
                        if (onSplitHand) seat.SplitStatusTag = tag;
                        else seat.StatusTag = tag;
                        FinishCurrentBlackjackHandOrAdvanceSeat(seatIdx, 0.90f);
                    }
                    else if (amount > 0)
                    {
                        DispatchPayout(playerId, playerName, amount, 0, "");
                    }
                }
                return;
            }

            // In-Progress Poker Actions (including True No-Limit ALL-IN!)
            if (GameKind == CasinoGameKind.Poker && Phase == TablePhase.InProgress && m_pokerRunoutTimer <= 0f)
            {
                if (ActiveTurnSeat != seatIdx)
                {
                    if (amount > 0) DispatchPayout(playerId, playerName, amount, 0, "");
                    return;
                }
                m_turnTimeoutTimer = 0f;

                int pkMaxHand = GetPokerMaxHandBet();
                if (actionCode == ActPkCheckCall || actionCode == ActPkRaise || actionCode == ActPkAllIn)
                {
                    int room = Mathf.Max(0, pkMaxHand - seat.TotalBet);
                    if (amount > room)
                    {
                        int excess = amount - room;
                        amount = room;
                        remainingChips += excess;
                        if (excess > 0) DispatchPayout(playerId, playerName, excess, 0, "");
                    }
                }

                if (actionCode == ActPkFold)
                {
                    OwnerPokerFold(seatIdx);
                }
                else if (actionCode == ActPkCheckCall)
                {
                    seat.TotalBet += amount;
                    seat.StreetBet += amount;
                    SharedPot = (int)Math.Min((long)int.MaxValue, (long)SharedPot + amount);
                    seat.Ready = true;
                    if (remainingChips <= 0 || seat.TotalBet >= pkMaxHand)
                    {
                        seat.AllIn = true;
                        seat.StatusTag = "$cas_pk_allin_tag";
                    }
                    else
                    {
                        seat.StatusTag = (amount > 0) ? "$cas_pk_call_tag" : "$cas_pk_check";
                    }
                    AdvancePokerTurn(seatIdx);
                }
                else if (actionCode == ActPkRaise)
                {
                    seat.TotalBet += amount;
                    seat.StreetBet += amount;
                    SharedPot = (int)Math.Min((long)int.MaxValue, (long)SharedPot + amount);
                    if (seat.StreetBet > CurrentStreetMaxBet)
                    {
                        CurrentStreetMaxBet = seat.StreetBet;
                        RaisesThisStreet++;
                        for (int i = 0; i < MaxSeats; i++)
                        {
                            if (i != seatIdx && Seats[i].PlayerId != 0 && !Seats[i].Folded && !Seats[i].AllIn)
                            {
                                Seats[i].Ready = false;
                            }
                        }
                    }
                    seat.Ready = true;
                    if (remainingChips <= 0 || seat.TotalBet >= pkMaxHand)
                    {
                        seat.AllIn = true;
                        seat.StatusTag = "$cas_pk_allin_tag";
                    }
                    else
                    {
                        seat.StatusTag = "+" + amount;
                    }
                    AdvancePokerTurn(seatIdx);
                }
                else if (actionCode == ActPkAllIn)
                {
                    seat.TotalBet += amount;
                    seat.StreetBet += amount;
                    SharedPot = (int)Math.Min((long)int.MaxValue, (long)SharedPot + amount);
                    seat.AllIn = true;
                    seat.Ready = true;
                    seat.StatusTag = "$cas_pk_allin_tag";

                    if (seat.StreetBet > CurrentStreetMaxBet)
                    {
                        CurrentStreetMaxBet = seat.StreetBet;
                        RaisesThisStreet++;
                        for (int i = 0; i < MaxSeats; i++)
                        {
                            if (i != seatIdx && Seats[i].PlayerId != 0 && !Seats[i].Folded && !Seats[i].AllIn)
                            {
                                Seats[i].Ready = false;
                            }
                        }
                    }
                    AdvancePokerTurn(seatIdx);
                }
            }
        }

        private void PrepareFreshBettingPhase()
        {
            Phase = TablePhase.WaitingForBets;
            DealerCards.Clear();
            CommunityCards.Clear();
            DealerRevealHole = false;
            DealerFolded = false;
            DealerStreetBet = 0;
            DealerTotalBet = 0;
            DealerActionTag = "";
            SharedPot = 0;
            CurrentStreetMaxBet = 0;
            PokerStreet = 0;
            RaisesThisStreet = 0;
            ActiveTurnSeat = -1;
            TableBannerText = "";
            HandEndReason = 0;
            LastWinnerNames = "";
            LastWinningCategory = -1;
            m_pokerRunoutTimer = -1f;
            m_spinResolveTimer = -1f;
            m_bjSideBetSettleTimer = -1f;
            m_bjDealerStepTimer = -1f;
            m_bjDealerStepStage = 0;
            m_showdownAutoClearTimer = -1f;

            for (int i = 0; i < MaxSeats; i++)
            {
                Seats[i].TotalBet = 0;
                Seats[i].StreetBet = 0;
                Seats[i].Ready = false;
                Seats[i].Folded = false;
                Seats[i].Stood = false;
                Seats[i].Doubled = false;
                Seats[i].AllIn = false;
                Seats[i].LastPayoutReturn = 0;
                Seats[i].StatusTag = "";
                Seats[i].Cards.Clear();
                Seats[i].BetMap.Clear();
                Seats[i].BjPairBet = 0;
                Seats[i].BjPairWinReturn = 0;
                Seats[i].BjPairWinTag = "";
                Seats[i].BjPairSettled = false;
                Seats[i].Bj21Plus3Bet = 0;
                Seats[i].Bj21Plus3WinReturn = 0;
                Seats[i].Bj21Plus3WinTag = "";
                Seats[i].Bj21Plus3Settled = false;
                Seats[i].HasSplit = false;
                Seats[i].ActiveHandIndex = 0;
                Seats[i].SplitCards.Clear();
                Seats[i].SplitBet = 0;
                Seats[i].SplitDoubled = false;
                Seats[i].SplitStood = false;
                Seats[i].SplitStatusTag = "";
                Seats[i].InsuranceBet = 0;
                Seats[i].InsuranceDecided = false;
                Seats[i].Surrendered = false;
            }
        }

        private static void ResetSeat(CasinoSeatSnapshot s)
        {
            s.PlayerId = 0;
            s.PlayerName = "";
            s.TotalBet = 0;
            s.StreetBet = 0;
            s.Ready = false;
            s.Folded = false;
            s.Stood = false;
            s.Doubled = false;
            s.AllIn = false;
            s.RemainingChips = 1;
            s.LastPayoutReturn = 0;
            s.StatusTag = "";
            s.Cards.Clear();
            s.BetMap.Clear();
            s.BjPairBet = 0;
            s.BjPairWinReturn = 0;
            s.BjPairWinTag = "";
            s.BjPairSettled = false;
            s.Bj21Plus3Bet = 0;
            s.Bj21Plus3WinReturn = 0;
            s.Bj21Plus3WinTag = "";
            s.Bj21Plus3Settled = false;
            s.HasSplit = false;
            s.ActiveHandIndex = 0;
            s.SplitCards.Clear();
            s.SplitBet = 0;
            s.SplitDoubled = false;
            s.SplitStood = false;
            s.SplitStatusTag = "";
            s.InsuranceBet = 0;
            s.InsuranceDecided = false;
            s.Surrendered = false;
        }

        private int DrawCardFromOwnerShoe(int deckCount)
        {
            if (m_ownerShoe == null || m_ownerShoe.Count < (deckCount > 1 ? 52 : 12))
            {
                m_ownerShoe = CasinoCardEngine.BuildShuffledShoe(deckCount);
            }
            int last = m_ownerShoe.Count - 1;
            int card = m_ownerShoe[last];
            m_ownerShoe.RemoveAt(last);
            return card;
        }

        // ====================================================================
        // 1) ROULETTE (0..36) — REALISTIC 8.5s SPIN, ZERO PRE-FIRE!
        // ====================================================================
        private void ExecuteOwnerRouletteSpin()
        {
            int winNum = CasinoCardEngine.NextInt(0, 37);
            LastOutcomeNumber = winNum; // Used only by 3D wheel trajectory; hidden in UI until Phase == ShowdownResult!
            SpinSequenceId++;
            Phase = TablePhase.InProgress;
            TableBannerText = CasinoLocalization.Loc("$cas_roul_spinning");
            m_spinResolveTimer = RouletteSpinDuration;

            for (int i = 0; i < MaxSeats; i++)
            {
                Seats[i].LastPayoutReturn = 0;
                Seats[i].StatusTag = "";
            }

            BroadcastTableState();
        }

        private void FinishOwnerRouletteSpin()
        {
            int winNum = Mathf.Clamp(LastOutcomeNumber, 0, 36);
            Phase = TablePhase.ShowdownResult;
            m_showdownAutoClearTimer = PostRoundAutoClearSeconds;
            HandResultSeqId++;
            TableBannerText = CasinoLocalization.LocFmt("$cas_roul_result", winNum, CasinoCardEngine.GetRouletteColorLabel(winNum));

            for (int i = 0; i < MaxSeats; i++)
            {
                CasinoSeatSnapshot s = Seats[i];
                if (s.PlayerId == 0 || s.TotalBet <= 0) continue;

                int totalReturn = 0;
                foreach (KeyValuePair<int, int> kv in s.BetMap)
                {
                    totalReturn += CasinoCardEngine.CalculateRouletteTotalReturn(winNum, kv.Key, kv.Value);
                }

                int netProfit = totalReturn - s.TotalBet;
                s.LastPayoutReturn = totalReturn;
                s.StatusTag = totalReturn > 0 ? ("+" + totalReturn) : "0";
                DispatchPayout(s.PlayerId, s.PlayerName, totalReturn, netProfit, TableBannerText);
            }

            BroadcastTableState();
        }

        // ====================================================================
        // 2) DVERGR DICE (1..6) — REALISTIC 1.6s TUMBLE, ZERO PRE-FIRE!
        // ====================================================================
        private void ExecuteOwnerDiceRoll()
        {
            int rolled = CasinoCardEngine.NextInt(1, 7);
            LastOutcomeNumber = rolled;
            SpinSequenceId++;
            Phase = TablePhase.InProgress;
            TableBannerText = CasinoLocalization.Loc("$cas_dice_rolling");
            m_spinResolveTimer = DiceRollDuration;

            for (int i = 0; i < MaxSeats; i++)
            {
                Seats[i].LastPayoutReturn = 0;
                Seats[i].StatusTag = "";
            }

            BroadcastTableState();
        }

        private void FinishOwnerDiceRoll()
        {
            int rolled = Mathf.Clamp(LastOutcomeNumber, 1, 6);
            Phase = TablePhase.ShowdownResult;
            HandResultSeqId++;
            TableBannerText = CasinoLocalization.LocFmt("$cas_dice_rolled_banner", rolled);

            for (int i = 0; i < MaxSeats; i++)
            {
                CasinoSeatSnapshot s = Seats[i];
                if (s.PlayerId == 0 || s.TotalBet <= 0) continue;

                int totalReturn = 0;
                foreach (KeyValuePair<int, int> kv in s.BetMap)
                {
                    totalReturn += CasinoCardEngine.CalculateDiceTotalReturn(rolled, kv.Key, kv.Value);
                }

                int netProfit = totalReturn - s.TotalBet;
                s.LastPayoutReturn = totalReturn;
                s.StatusTag = totalReturn > 0 ? ("+" + totalReturn) : "0";
                DispatchPayout(s.PlayerId, s.PlayerName, totalReturn, netProfit, TableBannerText);
            }

            BroadcastTableState();
        }

        // ====================================================================
        // 3) BLACKJACK «21» — REAL-LIFE CROUPIER PACING & STEP-BY-STEP DEALER
        // ====================================================================
        private void ExecuteOwnerBlackjackStart()
        {
            Phase = TablePhase.InProgress;
            DealerCards.Clear();
            DealerRevealHole = false;
            m_turnTimeoutTimer = 0f;
            m_bjDealerStepStage = 0;
            m_bjDealerStepTimer = -1f;
            m_bjSideBetSettleTimer = -1f;

            int activeBettors = 0;
            bool anySideBetsPlaced = false;
            for (int i = 0; i < MaxSeats; i++)
            {
                CasinoSeatSnapshot s = Seats[i];
                s.Cards.Clear();
                s.SplitCards.Clear();
                s.Folded = false;
                s.Doubled = false;
                s.HasSplit = false;
                s.ActiveHandIndex = 0;
                s.SplitBet = 0;
                s.SplitDoubled = false;
                s.SplitStood = false;
                s.SplitStatusTag = "";
                s.InsuranceBet = 0;
                s.InsuranceDecided = false;
                s.Surrendered = false;
                s.BjPairWinReturn = 0;
                s.BjPairWinTag = "";
                s.BjPairSettled = false;
                s.Bj21Plus3WinReturn = 0;
                s.Bj21Plus3WinTag = "";
                s.Bj21Plus3Settled = false;
                s.LastPayoutReturn = 0;
                s.StatusTag = "";
                if (s.PlayerId != 0 && s.TotalBet > 0)
                {
                    activeBettors++;
                    if (s.BjPairBet > 0 || s.Bj21Plus3Bet > 0) anySideBetsPlaced = true;
                    s.Cards.Add(DrawCardFromOwnerShoe(6));
                    s.Cards.Add(DrawCardFromOwnerShoe(6));
                    s.Stood = false;
                }
                else
                {
                    s.Stood = true;
                }
            }

            DealerCards.Add(DrawCardFromOwnerShoe(6));
            DealerCards.Add(DrawCardFromOwnerShoe(6));

            bool dealerShowsAce = (DealerCards.Count > 0) && (CasinoCardEngine.CardRank(DealerCards[0]) == 12);

            // Evaluate optional pre-deal side bets («Perfect Pairs» & «21+3») completely independently!
            for (int i = 0; i < MaxSeats; i++)
            {
                CasinoSeatSnapshot s = Seats[i];
                if (s.PlayerId == 0 || s.TotalBet <= 0 || s.Cards.Count < 2) continue;

                if (s.BjPairBet > 0)
                {
                    string ppTok;
                    int ppMult = CasinoCardEngine.EvaluateBlackjackPerfectPairMultiplier(s.Cards[0], s.Cards[1], out ppTok);
                    if (ppMult > 0)
                    {
                        s.BjPairWinReturn = s.BjPairBet * ppMult;
                        s.BjPairWinTag = ppTok;
                    }
                }
                if (s.Bj21Plus3Bet > 0 && DealerCards.Count > 0)
                {
                    string t3Tok;
                    int t3Mult = CasinoCardEngine.EvaluateBlackjack21Plus3Multiplier(s.Cards[0], s.Cards[1], DealerCards[0], out t3Tok);
                    if (t3Mult > 0)
                    {
                        s.Bj21Plus3WinReturn = s.Bj21Plus3Bet * t3Mult;
                        s.Bj21Plus3WinTag = t3Tok;
                    }
                }

                if (CasinoCardEngine.IsNaturalBlackjack(s.Cards) && !dealerShowsAce)
                {
                    s.Stood = true;
                }
            }

            int openingCardsCount = 2 + activeBettors * 2;
            float openingDealWait = openingCardsCount * BlackjackCardDealInterval + 0.35f;
            if (anySideBetsPlaced)
            {
                m_bjSideBetSettleTimer = Mathf.Max(0.45f, openingDealWait - 0.12f);
            }

            // Only skip straight to Dealer Natural BJ reveal when Dealer's face-up card is a 10/J/Q/K;
            // when Dealer shows an Ace, give players their turn opportunity to purchase Insurance (2:1) first!
            if (CasinoCardEngine.IsNaturalBlackjack(DealerCards) && !dealerShowsAce)
            {
                ActiveTurnSeat = -1;
                TableBannerText = CasinoLocalization.Loc("$cas_bj_dealing");
                m_bjDealerStepStage = 1;
                m_bjDealerStepTimer = openingDealWait;
                BroadcastTableState();
                return;
            }

            ActiveTurnSeat = -1;
            AdvanceBlackjackTurn(openingDealWait);
        }

        private void FinishCurrentBlackjackHandOrAdvanceSeat(int seatIdx, float delay)
        {
            CasinoSeatSnapshot seat = Seats[seatIdx];
            if (seat.HasSplit && seat.ActiveHandIndex == 0 && !seat.SplitStood)
            {
                seat.ActiveHandIndex = 1;
                m_turnTimeoutTimer = 0f;
                bool soft2;
                int tot2 = CasinoCardEngine.EvaluateBlackjackTotal(seat.SplitCards, out soft2);
                if (tot2 >= 21)
                {
                    seat.SplitStood = true;
                    seat.SplitStatusTag = (tot2 > 21) ? "$cas_bj_bust" : "21";
                    seat.Stood = true;
                    AdvanceBlackjackTurn(delay);
                    return;
                }
                TableBannerText = CasinoLocalization.LocFmt("$cas_turn_fmt", seat.PlayerName) +
                                  " (" + CasinoLocalization.Loc("$cas_bj_hand_2") + ")";
                BroadcastTableState();
                return;
            }

            if (seat.HasSplit) seat.SplitStood = true;
            seat.Stood = true;
            AdvanceBlackjackTurn(delay);
        }

        private void OwnerBlackjackStand(int seatIdx)
        {
            CasinoSeatSnapshot seat = Seats[seatIdx];
            bool onSplitHand = seat.HasSplit && (seat.ActiveHandIndex == 1);
            bool soft;
            if (onSplitHand)
            {
                seat.SplitStatusTag = CasinoCardEngine.EvaluateBlackjackTotal(seat.SplitCards, out soft).ToString();
            }
            else if (!seat.Surrendered)
            {
                seat.StatusTag = CasinoCardEngine.EvaluateBlackjackTotal(seat.Cards, out soft).ToString();
            }
            FinishCurrentBlackjackHandOrAdvanceSeat(seatIdx, 0.45f);
        }

        private void AdvanceBlackjackTurn(float delayBeforeDealerIfDone = 0.55f)
        {
            m_turnTimeoutTimer = 0f;
            for (int i = ActiveTurnSeat + 1; i < MaxSeats; i++)
            {
                if (Seats[i].PlayerId != 0 && Seats[i].TotalBet > 0 && !Seats[i].Stood)
                {
                    ActiveTurnSeat = i;
                    TableBannerText = CasinoLocalization.LocFmt("$cas_turn_fmt", Seats[i].PlayerName);
                    BroadcastTableState();
                    return;
                }
            }

            // All seated players have finished -> transition into step-by-step Dealer sequence!
            ActiveTurnSeat = -1;
            m_bjDealerStepStage = 1;
            m_bjDealerStepTimer = Mathf.Max(0.35f, delayBeforeDealerIfDone);
            BroadcastTableState();
        }

        private void StepOwnerBlackjackDealerSequence()
        {
            if (m_bjDealerStepStage == 1)
            {
                // Step 1: Flip Dealer's face-down hole card and pause so everyone reads the 2-card score!
                DealerRevealHole = true;
                for (int i = 0; i < MaxSeats; i++)
                {
                    if (Seats[i].PlayerId != 0 && Seats[i].TotalBet > 0 && !Seats[i].HasSplit && !Seats[i].Doubled &&
                        !Seats[i].Surrendered && CasinoCardEngine.IsNaturalBlackjack(Seats[i].Cards))
                    {
                        Seats[i].StatusTag = "$cas_bj_blackjack";
                    }
                }
                TableBannerText = CasinoLocalization.Loc("$cas_bj_dealer_reveals");
                m_bjDealerStepStage = 2;
                m_bjDealerStepTimer = BlackjackDealerRevealDelay;
                BroadcastTableState();
                return;
            }

            if (m_bjDealerStepStage == 2)
            {
                bool anyLiveNonNatural = false;
                for (int i = 0; i < MaxSeats; i++)
                {
                    CasinoSeatSnapshot st = Seats[i];
                    if (st.PlayerId != 0 && st.TotalBet > 0 && !st.Surrendered)
                    {
                        bool sSoft;
                        int sTot = CasinoCardEngine.EvaluateBlackjackTotal(st.Cards, out sSoft);
                        if (sTot <= 21 && (st.HasSplit || st.Doubled || !CasinoCardEngine.IsNaturalBlackjack(st.Cards)))
                        {
                            anyLiveNonNatural = true;
                            break;
                        }
                        if (st.HasSplit)
                        {
                            bool spSoft;
                            int spTot = CasinoCardEngine.EvaluateBlackjackTotal(st.SplitCards, out spSoft);
                            if (spTot <= 21)
                            {
                                anyLiveNonNatural = true;
                                break;
                            }
                        }
                    }
                }

                bool dSoft;
                int dealerTot = CasinoCardEngine.EvaluateBlackjackTotal(DealerCards, out dSoft);
                bool dealerBJ = (DealerCards.Count == 2) && CasinoCardEngine.IsNaturalBlackjack(DealerCards);

                // Step 2: If Dealer needs another card (< 17), draw ONE card at a time every ~1.18s!
                if (anyLiveNonNatural && !dealerBJ && dealerTot < 17)
                {
                    DealerCards.Add(DrawCardFromOwnerShoe(6));
                    TableBannerText = CasinoLocalization.Loc("$cas_bj_dealer_draws");
                    m_bjDealerStepTimer = BlackjackDealerDrawInterval;
                    BroadcastTableState();
                    return;
                }

                // Step 3: All Dealer cards drawn & settled -> Finalize Blackjack Showdown & Payouts!
                m_bjDealerStepStage = 0;
                m_bjDealerStepTimer = -1f;
                FinishOwnerBlackjackShowdown();
            }
        }

        private void SettlePendingBlackjackSideBetsIndependently(bool broadcastAfter)
        {
            bool changed = false;
            for (int i = 0; i < MaxSeats; i++)
            {
                CasinoSeatSnapshot s = Seats[i];
                if (s.PlayerId == 0 || s.TotalBet <= 0) continue;

                if (s.BjPairBet > 0 && !s.BjPairSettled)
                {
                    s.BjPairSettled = true;
                    changed = true;
                    int pairNet = s.BjPairWinReturn - s.BjPairBet;
                    string pairSummary = s.BjPairWinReturn > 0
                        ? CasinoLocalization.LocFmt("$cas_bj_pair_won_fmt", CasinoLocalization.Loc(s.BjPairWinTag), pairNet)
                        : "";
                    DispatchPayout(s.PlayerId, s.PlayerName, s.BjPairWinReturn, pairNet, pairSummary);
                }

                if (s.Bj21Plus3Bet > 0 && !s.Bj21Plus3Settled)
                {
                    s.Bj21Plus3Settled = true;
                    changed = true;
                    int t3Net = s.Bj21Plus3WinReturn - s.Bj21Plus3Bet;
                    string t3Summary = s.Bj21Plus3WinReturn > 0
                        ? CasinoLocalization.LocFmt("$cas_bj_213_won_fmt", CasinoLocalization.Loc(s.Bj21Plus3WinTag), t3Net)
                        : "";
                    DispatchPayout(s.PlayerId, s.PlayerName, s.Bj21Plus3WinReturn, t3Net, t3Summary);
                }
            }

            if (changed && broadcastAfter)
            {
                BroadcastTableState();
            }
        }

        private void FinishOwnerBlackjackShowdown()
        {
            ActiveTurnSeat = -1;
            DealerRevealHole = true;
            m_bjDealerStepStage = 0;
            m_bjDealerStepTimer = -1f;
            m_bjSideBetSettleTimer = -1f;

            // Ensure «Пара» and «21+3» side bets are settled independently before Main Hand showdown!
            SettlePendingBlackjackSideBetsIndependently(false);

            bool dSoft;
            int dealerTot = CasinoCardEngine.EvaluateBlackjackTotal(DealerCards, out dSoft);
            bool dealerBJ = (DealerCards.Count == 2) && CasinoCardEngine.IsNaturalBlackjack(DealerCards);

            Phase = TablePhase.ShowdownResult;
            m_showdownAutoClearTimer = PostRoundAutoClearSeconds;
            HandResultSeqId++;
            TableBannerText = dealerBJ
                ? CasinoLocalization.Loc("$cas_bj_dealer_bj")
                : (dealerTot > 21
                    ? CasinoLocalization.LocFmt("$cas_bj_dealer_bust", dealerTot)
                    : CasinoLocalization.LocFmt("$cas_bj_dealer_score", dealerTot));

            for (int i = 0; i < MaxSeats; i++)
            {
                CasinoSeatSnapshot s = Seats[i];
                if (s.PlayerId == 0 || s.TotalBet <= 0) continue;

                // Main Hand (+ Split + Insurance) settles completely separately from «Пара» and «21+3»!
                int mainWagered = s.TotalBet + (s.HasSplit ? s.SplitBet : 0) + s.InsuranceBet;

                int mainRet = 0;
                if (s.Surrendered)
                {
                    mainRet = s.TotalBet / 2;
                    s.StatusTag = "$cas_bj_surrendered";
                }
                else
                {
                    string mainTag;
                    mainRet = SettleSingleBlackjackHand(s.Cards, s.TotalBet, !s.HasSplit && !s.Doubled, dealerTot, dealerBJ, out mainTag);
                    s.StatusTag = mainTag;
                }

                int splitRet = 0;
                if (s.HasSplit && s.SplitBet > 0)
                {
                    string spTag;
                    splitRet = SettleSingleBlackjackHand(s.SplitCards, s.SplitBet, false, dealerTot, dealerBJ, out spTag);
                    s.SplitStatusTag = spTag;
                }

                int insRet = (s.InsuranceBet > 0 && dealerBJ) ? (s.InsuranceBet * 3) : 0;
                int totalMainReturn = mainRet + splitRet + insRet;
                int netMainProfit = totalMainReturn - mainWagered;

                s.LastPayoutReturn = totalMainReturn;
                DispatchPayout(s.PlayerId, s.PlayerName, totalMainReturn, netMainProfit, TableBannerText);
            }

            BroadcastTableState();
        }

        private static int SettleSingleBlackjackHand(
            List<int> cards, int handBet, bool eligibleForNatural3To2, int dealerTot, bool dealerBJ, out string statusTag)
        {
            bool pSoft;
            int pTot = CasinoCardEngine.EvaluateBlackjackTotal(cards, out pSoft);
            bool pBJ = eligibleForNatural3To2 && CasinoCardEngine.IsNaturalBlackjack(cards);

            if (pTot > 21)
            {
                statusTag = "$cas_bj_bust";
                return 0;
            }
            if (pBJ && !dealerBJ)
            {
                statusTag = "$cas_bj_blackjack";
                return handBet * 2 + (handBet + 1) / 2;
            }
            if (dealerBJ && !pBJ)
            {
                statusTag = "0";
                return 0;
            }
            if (dealerTot > 21 || pTot > dealerTot)
            {
                int ret = handBet * 2;
                statusTag = "+" + (ret - handBet);
                return ret;
            }
            if (pTot == dealerTot)
            {
                statusTag = "=";
                return handBet;
            }
            statusTag = "0";
            return 0;
        }

        // ====================================================================
        // 4) POKER (SHARED POT + AI DEALER + TRUE NO-LIMIT ALL-IN & SIDE POTS)
        // ====================================================================
        private void ExecuteOwnerPokerStart()
        {
            m_ownerShoe = CasinoCardEngine.BuildShuffledShoe(1);

            Phase = TablePhase.InProgress;
            PokerStreet = 0;
            RaisesThisStreet = 0;
            DealerCards.Clear();
            CommunityCards.Clear();
            DealerRevealHole = false;
            DealerFolded = false;
            DealerStreetBet = 0;
            DealerTotalBet = 0;
            DealerActionTag = "";
            SharedPot = 0;
            CurrentStreetMaxBet = 0;
            HandEndReason = 0;
            LastWinnerNames = "";
            LastWinningCategory = -1;
            m_turnTimeoutTimer = 0f;
            m_pokerRunoutTimer = -1f;

            int activeBettors = 0;
            for (int i = 0; i < MaxSeats; i++)
            {
                CasinoSeatSnapshot s = Seats[i];
                s.Cards.Clear();
                s.Doubled = false;
                s.LastPayoutReturn = 0;
                if (s.PlayerId != 0 && s.TotalBet > 0)
                {
                    activeBettors++;
                    bool preDealAllIn = (s.RemainingChips <= 0 || s.TotalBet >= GetPokerMaxHandBet());
                    s.Folded = false;
                    s.AllIn = preDealAllIn;
                    s.StreetBet = s.TotalBet;
                    s.Ready = preDealAllIn;
                    s.StatusTag = preDealAllIn ? "$cas_pk_allin_tag" : "";
                    SharedPot = (int)Math.Min((long)int.MaxValue, (long)SharedPot + s.TotalBet);
                    if (s.StreetBet > CurrentStreetMaxBet) CurrentStreetMaxBet = s.StreetBet;
                    s.Cards.Add(DrawCardFromOwnerShoe(1));
                    s.Cards.Add(DrawCardFromOwnerShoe(1));
                }
                else
                {
                    s.AllIn = false;
                    s.Folded = true;
                    s.StreetBet = 0;
                    s.Ready = true;
                }
            }

            if (activeBettors == 0)
            {
                PrepareFreshBettingPhase();
                BroadcastTableState();
                return;
            }

            m_dealerPokerBluffPlan = CasinoCardEngine.RollDealerPokerBluffPlan();
            // Strictly fair uniform 2-card deal straight from the shuffled 52-card shoe (zero peeking, zero rigging!)
            DealerCards.Add(DrawCardFromOwnerShoe(1));
            DealerCards.Add(DrawCardFromOwnerShoe(1));
            DealerStreetBet = CurrentStreetMaxBet;
            DealerTotalBet = CurrentStreetMaxBet;
            SharedPot += DealerStreetBet;

            ActiveTurnSeat = -1;
            AdvancePokerTurn(-1);
        }

        private void OwnerPokerFold(int seatIdx)
        {
            Seats[seatIdx].Folded = true;
            Seats[seatIdx].Ready = true;
            Seats[seatIdx].StatusTag = "$cas_pk_fold";
            AdvancePokerTurn(seatIdx);
        }

        private void AdvancePokerTurn(int justActedSeat)
        {
            m_turnTimeoutTimer = 0f;

            int liveHumans = 0;
            int actionableHumans = 0;
            int lastLiveHumanSeat = -1;
            bool anyAllIn = false;

            for (int i = 0; i < MaxSeats; i++)
            {
                if (Seats[i].PlayerId != 0 && !Seats[i].Folded)
                {
                    liveHumans++;
                    lastLiveHumanSeat = i;
                    if (Seats[i].AllIn) anyAllIn = true;
                    else actionableHumans++;
                }
            }

            int totalLive = liveHumans + (DealerFolded ? 0 : 1);
            if (totalLive <= 1)
            {
                FinishOwnerPokerByFold(liveHumans == 1 ? lastLiveHumanSeat : -1);
                return;
            }

            // Find next non-folded, non-AllIn human who still needs to act on this street
            for (int step = 1; step <= MaxSeats; step++)
            {
                int cand = (justActedSeat + step + MaxSeats) % MaxSeats;
                if (justActedSeat < 0) cand = step - 1;
                CasinoSeatSnapshot cs = Seats[cand];
                if (cs.PlayerId != 0 && !cs.Folded && !cs.AllIn)
                {
                    if (!cs.Ready || cs.StreetBet < CurrentStreetMaxBet)
                    {
                        ActiveTurnSeat = cand;
                        TableBannerText = GetPokerStreetName(PokerStreet) + " — " + CasinoLocalization.LocFmt("$cas_turn_fmt", cs.PlayerName);
                        BroadcastTableState();
                        return;
                    }
                }
            }

            // All actionable humans have acted -> AI Dealer acts if still in the hand!
            if (!DealerFolded)
            {
                int maxHandCap = GetPokerMaxHandBet();
                int dealerRoom = Mathf.Max(0, maxHandCap - DealerTotalBet);
                int dealerToCall = Mathf.Min(dealerRoom, Mathf.Max(0, CurrentStreetMaxBet - DealerStreetBet));
                int minRaiseStep = (IsHighStakesPoker || IsDedicatedVipPokerTable) ? 100 : 10;
                int maxHumanRemaining = 0;
                for (int i = 0; i < MaxSeats; i++)
                {
                    if (Seats[i].PlayerId != 0 && !Seats[i].Folded && !Seats[i].AllIn)
                    {
                        int seatRoom = Mathf.Min(Seats[i].RemainingChips, Mathf.Max(0, maxHandCap - Seats[i].TotalBet));
                        if (seatRoom > maxHumanRemaining) maxHumanRemaining = seatRoom;
                    }
                }
                int potRef = Mathf.Max(minRaiseStep * 2, SharedPot);
                int streetCeiling = (PokerStreet == 0)
                    ? Mathf.Max(minRaiseStep * 5, (int)Math.Min(maxHandCap, (long)Math.Round(potRef * 0.85)))
                    : Mathf.Max(minRaiseStep * 10, Mathf.Min(maxHandCap, potRef));
                int maxDealerRaise = Mathf.Max(0, dealerRoom - dealerToCall);
                int dynamicRaiseCap = Mathf.Min(maxDealerRaise, Mathf.Min(streetCeiling, maxHumanRemaining));

                if ((anyAllIn || actionableHumans == 0) && dealerToCall > 0)
                {
                    // Facing a player's All-In shove: strictly Call or Fold (never re-raise over an All-In)!
                    bool dealerCalls = CasinoCardEngine.DecideDealerCallAllIn(DealerCards, CommunityCards, dealerToCall, SharedPot - dealerToCall);
                    if (!dealerCalls)
                    {
                        DealerFolded = true;
                        DealerActionTag = "$cas_pk_fold";
                        if (liveHumans <= 1)
                        {
                            FinishOwnerPokerByFold(lastLiveHumanSeat);
                            return;
                        }
                    }
                    else
                    {
                        DealerStreetBet += dealerToCall;
                        DealerTotalBet += dealerToCall;
                        SharedPot = (int)Math.Min((long)int.MaxValue, (long)SharedPot + dealerToCall);
                        DealerActionTag = "$cas_pk_call_tag";
                    }
                }
                else if (dealerToCall > 0 || (RaisesThisStreet == 0 && actionableHumans > 0))
                {
                    int chosenRaiseDelta;
                    int aiMove = CasinoCardEngine.DecideDealerHoldemActionWithSizing(
                        DealerCards, CommunityCards, dealerToCall, SharedPot, RaisesThisStreet, m_dealerPokerBluffPlan,
                        Mathf.Max(minRaiseStep, dynamicRaiseCap), out chosenRaiseDelta);

                    if (aiMove == 0 && dealerToCall > 0)
                    {
                        DealerFolded = true;
                        DealerActionTag = "$cas_pk_fold";
                        if (liveHumans <= 1)
                        {
                            FinishOwnerPokerByFold(lastLiveHumanSeat);
                            return;
                        }
                    }
                    else if (aiMove == 2 && RaisesThisStreet < 2 && actionableHumans > 0 && dynamicRaiseCap >= minRaiseStep)
                    {
                        int raiseDelta = Mathf.Clamp(chosenRaiseDelta, minRaiseStep, dynamicRaiseCap);
                        int add = dealerToCall + raiseDelta;
                        DealerStreetBet += add;
                        DealerTotalBet += add;
                        SharedPot = (int)Math.Min((long)int.MaxValue, (long)SharedPot + add);
                        CurrentStreetMaxBet = DealerStreetBet;
                        RaisesThisStreet++;
                        DealerActionTag = "+" + raiseDelta;

                        for (int i = 0; i < MaxSeats; i++)
                        {
                            if (Seats[i].PlayerId != 0 && !Seats[i].Folded && !Seats[i].AllIn)
                            {
                                Seats[i].Ready = false;
                            }
                        }
                        for (int i = 0; i < MaxSeats; i++)
                        {
                            if (Seats[i].PlayerId != 0 && !Seats[i].Folded && !Seats[i].AllIn)
                            {
                                ActiveTurnSeat = i;
                                TableBannerText = CasinoLocalization.LocFmt("$cas_pk_dealer_raised", raiseDelta, Seats[i].PlayerName);
                                BroadcastTableState();
                                return;
                            }
                        }
                    }
                    else if (dealerToCall > 0)
                    {
                        DealerStreetBet += dealerToCall;
                        DealerTotalBet += dealerToCall;
                        SharedPot = (int)Math.Min((long)int.MaxValue, (long)SharedPot + dealerToCall);
                        DealerActionTag = "$cas_pk_call_tag";
                    }
                    else
                    {
                        DealerActionTag = "$cas_pk_check";
                    }
                }
            }

            // Re-count how many contenders can still make future bets (actionable humans + live Dealer)
            int futureActiveBettors = actionableHumans + (DealerFolded ? 0 : 1);
            if (actionableHumans == 0 || futureActiveBettors <= 1)
            {
                // Everyone remaining is All-In (or 1 live player matched an All-In)!
                // Reveal hole cards and run out remaining streets (Flop -> Turn -> River -> Showdown) sequentially with suspense!
                ActiveTurnSeat = -1;
                DealerRevealHole = !DealerFolded;
                if (PokerStreet >= 3)
                {
                    m_pokerRunoutTimer = 0.85f;
                }
                else
                {
                    TableBannerText = CasinoLocalization.Loc("$cas_pk_dealer_called_allin");
                    m_pokerRunoutTimer = 1.15f;
                }
                BroadcastTableState();
                return;
            }

            // Normal advance to next betting street (Flop -> Turn -> River -> Showdown)
            PokerStreet++;
            RaisesThisStreet = 0;
            CurrentStreetMaxBet = 0;
            DealerStreetBet = 0;
            if (!DealerFolded) DealerActionTag = "";
            for (int i = 0; i < MaxSeats; i++)
            {
                Seats[i].StreetBet = 0;
                Seats[i].Ready = false;
                if (!Seats[i].Folded && !Seats[i].AllIn && Seats[i].PlayerId != 0) Seats[i].StatusTag = "";
            }

            if (PokerStreet == 1)
            {
                CommunityCards.Add(DrawCardFromOwnerShoe(1));
                CommunityCards.Add(DrawCardFromOwnerShoe(1));
                CommunityCards.Add(DrawCardFromOwnerShoe(1));
            }
            else if (PokerStreet == 2 || PokerStreet == 3)
            {
                CommunityCards.Add(DrawCardFromOwnerShoe(1));
            }
            else
            {
                FinishOwnerPokerShowdown();
                return;
            }

            for (int i = 0; i < MaxSeats; i++)
            {
                if (Seats[i].PlayerId != 0 && !Seats[i].Folded && !Seats[i].AllIn)
                {
                    ActiveTurnSeat = i;
                    TableBannerText = GetPokerStreetName(PokerStreet) + " — " + CasinoLocalization.LocFmt("$cas_turn_fmt", Seats[i].PlayerName);
                    BroadcastTableState();
                    return;
                }
            }

            FinishOwnerPokerShowdown();
        }

        private void StepOwnerPokerAllInRunout()
        {
            PokerStreet++;
            if (PokerStreet == 1)
            {
                CommunityCards.Add(DrawCardFromOwnerShoe(1));
                CommunityCards.Add(DrawCardFromOwnerShoe(1));
                CommunityCards.Add(DrawCardFromOwnerShoe(1));
                TableBannerText = CasinoLocalization.LocFmt("$cas_pk_runout_street", GetPokerStreetName(1));
                m_pokerRunoutTimer = 1.35f;
                BroadcastTableState();
            }
            else if (PokerStreet == 2 || PokerStreet == 3)
            {
                CommunityCards.Add(DrawCardFromOwnerShoe(1));
                TableBannerText = CasinoLocalization.LocFmt("$cas_pk_runout_street", GetPokerStreetName(PokerStreet));
                m_pokerRunoutTimer = 1.15f;
                BroadcastTableState();
            }
            else
            {
                FinishOwnerPokerShowdown();
            }
        }

        private void FinishOwnerPokerByFold(int winningHumanSeat)
        {
            ActiveTurnSeat = -1;
            m_pokerRunoutTimer = -1f;
            Phase = TablePhase.ShowdownResult;
            m_showdownAutoClearTimer = PostRoundAutoClearSeconds;
            HandResultSeqId++;
            HandEndReason = 2; // Won by fold
            LastWinningCategory = -1;

            int rake = (PokerStreet >= 1 && SharedPot >= 35) ? (int)Math.Min(5L, ((long)SharedPot * 3L) / 100L) : 0;
            int awardPot = Mathf.Max(0, SharedPot - rake);

            if (winningHumanSeat >= 0 && winningHumanSeat < MaxSeats)
            {
                CasinoSeatSnapshot w = Seats[winningHumanSeat];
                w.LastPayoutReturn = awardPot;
                w.StatusTag = "+" + (awardPot - w.TotalBet);
                LastWinnerNames = w.PlayerName;
                TableBannerText = CasinoLocalization.LocFmt("$cas_pk_win_fold_player", w.PlayerName, awardPot);
                DispatchPayout(w.PlayerId, w.PlayerName, awardPot, awardPot - w.TotalBet, TableBannerText);
            }
            else
            {
                LastWinnerNames = CasinoLocalization.Loc("$cas_ui_dealer");
                TableBannerText = CasinoLocalization.LocFmt("$cas_pk_win_fold_dealer", SharedPot);
            }

            for (int i = 0; i < MaxSeats; i++)
            {
                if (i != winningHumanSeat && Seats[i].PlayerId != 0 && Seats[i].TotalBet > 0)
                {
                    Seats[i].LastPayoutReturn = 0;
                    DispatchPayout(Seats[i].PlayerId, Seats[i].PlayerName, 0, -Seats[i].TotalBet, TableBannerText);
                }
            }

            BroadcastTableState();
        }

        private void FinishOwnerPokerShowdown()
        {
            ActiveTurnSeat = -1;
            m_pokerRunoutTimer = -1f;
            DealerRevealHole = !DealerFolded;
            Phase = TablePhase.ShowdownResult;
            m_showdownAutoClearTimer = PostRoundAutoClearSeconds + 0.65f;
            HandResultSeqId++;
            HandEndReason = 1; // Showdown!

            // Evaluate 7-card Hold'em score for AI Dealer & all non-folded seats
            int dealerScore = -1;
            int dealerCat = -1;
            if (!DealerFolded)
            {
                dealerScore = CasinoCardEngine.EvaluateHoldem7Cards(DealerCards, CommunityCards, out dealerCat);
            }

            int[] seatScores = new int[MaxSeats];
            int[] seatCats = new int[MaxSeats];
            for (int i = 0; i < MaxSeats; i++)
            {
                seatScores[i] = -1;
                seatCats[i] = -1;
                CasinoSeatSnapshot s = Seats[i];
                s.LastPayoutReturn = 0;
                if (s.PlayerId == 0 || s.Folded) continue;

                seatScores[i] = CasinoCardEngine.EvaluateHoldem7Cards(s.Cards, CommunityCards, out seatCats[i]);
                s.StatusTag = "$cas_pk_hand_" + seatCats[i];
            }

            // Build sorted unique contribution levels across all seats + Dealer for exact No-Limit Side-Pot & Uncalled-Excess resolution!
            List<int> levels = new List<int>(6);
            if (DealerTotalBet > 0 && !levels.Contains(DealerTotalBet)) levels.Add(DealerTotalBet);
            for (int i = 0; i < MaxSeats; i++)
            {
                int b = Seats[i].TotalBet;
                if (b > 0 && !levels.Contains(b)) levels.Add(b);
            }
            levels.Sort();

            int[] seatReturns = new int[MaxSeats];
            int dealerReturn = 0;
            int prevLevel = 0;

            List<string> mainPotWinnerNames = new List<string>();
            int mainPotBestCat = -1;

            for (int l = 0; l < levels.Count; l++)
            {
                int curLevel = levels[l];
                int delta = curLevel - prevLevel;
                prevLevel = curLevel;
                if (delta <= 0) continue;

                int contributors = (DealerTotalBet >= curLevel) ? 1 : 0;
                for (int i = 0; i < MaxSeats; i++) if (Seats[i].TotalBet >= curLevel) contributors++;
                int slicePot = (int)Math.Min((long)int.MaxValue, (long)delta * contributors);
                if (slicePot <= 0) continue;

                // Eligible live contenders for this slice (human seats first so odd-chip split remainder favors player over House!)
                List<int> eligible = new List<int>(5); // 0..3 = Seat, -99 = Dealer
                for (int i = 0; i < MaxSeats; i++)
                {
                    if (Seats[i].PlayerId != 0 && !Seats[i].Folded && Seats[i].TotalBet >= curLevel)
                    {
                        eligible.Add(i);
                    }
                }
                if (!DealerFolded && DealerTotalBet >= curLevel) eligible.Add(-99);

                if (eligible.Count == 0) continue;

                // Uncalled excess bet above everyone else's stack -> 100% instant refund with 0 rake!
                if (contributors == 1 && eligible.Count == 1)
                {
                    int sole = eligible[0];
                    if (sole == -99) dealerReturn += slicePot;
                    else seatReturns[sole] += slicePot;
                    continue;
                }

                int bestSc = -1;
                int bestCatSlice = 0;
                List<int> sliceWinners = new List<int>();

                for (int e = 0; e < eligible.Count; e++)
                {
                    int id = eligible[e];
                    int sc = (id == -99) ? dealerScore : seatScores[id];
                    int ct = (id == -99) ? dealerCat : seatCats[id];
                    if (sc > bestSc)
                    {
                        bestSc = sc;
                        bestCatSlice = ct;
                        sliceWinners.Clear();
                        sliceWinners.Add(id);
                    }
                    else if (sc == bestSc)
                    {
                        sliceWinners.Add(id);
                    }
                }

                // Charge 3% house rake (max 5 chips) ONLY when there is a single outright winner (0 rake on split-pot ties!)
                if (l == 0 && slicePot >= 35 && sliceWinners.Count == 1)
                {
                    int rake = (int)Math.Min(5L, ((long)slicePot * 3L) / 100L);
                    slicePot -= rake;
                }

                int share = sliceWinners.Count > 0 ? (slicePot / sliceWinners.Count) : 0;
                int rem = sliceWinners.Count > 0 ? (slicePot % sliceWinners.Count) : 0;
                for (int w = 0; w < sliceWinners.Count; w++)
                {
                    int wid = sliceWinners[w];
                    int award = share + (w == 0 ? rem : 0);
                    if (wid == -99) dealerReturn += award;
                    else seatReturns[wid] += award;

                    string wName = (wid == -99) ? CasinoLocalization.Loc("$cas_ui_dealer") : Seats[wid].PlayerName;
                    if (!mainPotWinnerNames.Contains(wName)) mainPotWinnerNames.Add(wName);
                }
                if (bestCatSlice > mainPotBestCat) mainPotBestCat = bestCatSlice;
            }

            LastWinningCategory = mainPotBestCat;
            LastWinnerNames = string.Join(" & ", mainPotWinnerNames.ToArray());
            string handName = mainPotBestCat >= 0 ? CasinoLocalization.Loc("$cas_pk_hand_" + mainPotBestCat) : "";

            if (mainPotWinnerNames.Count == 1 && dealerReturn > 0 && mainPotWinnerNames[0] == CasinoLocalization.Loc("$cas_ui_dealer"))
            {
                TableBannerText = CasinoLocalization.LocFmt("$cas_pk_win_showdown_dealer", handName, SharedPot);
            }
            else
            {
                int topHumanWin = 0;
                for (int i = 0; i < MaxSeats; i++) if (seatReturns[i] > topHumanWin) topHumanWin = seatReturns[i];
                TableBannerText = CasinoLocalization.LocFmt("$cas_pk_win_showdown_player", LastWinnerNames, handName, topHumanWin);
            }

            for (int i = 0; i < MaxSeats; i++)
            {
                CasinoSeatSnapshot s = Seats[i];
                if (s.PlayerId == 0 || s.TotalBet <= 0) continue;

                int ret = seatReturns[i];
                s.LastPayoutReturn = ret;
                DispatchPayout(s.PlayerId, s.PlayerName, ret, ret - s.TotalBet, TableBannerText);
            }

            BroadcastTableState();
        }

        private static string GetPokerStreetName(int street)
        {
            return CasinoLocalization.Loc("$cas_pk_street_" + Mathf.Clamp(street, 0, 4));
        }

        // ====================================================================
        // STATE SERIALIZATION & CLIENT PAYOUT / CELEBRATION RPCS
        // ====================================================================
        public void DispatchExternalPayout(long targetPlayerId, string targetPlayerName, int returnChips, int netProfitChips, string summary)
        {
            DispatchPayout(targetPlayerId, targetPlayerName, returnChips, netProfitChips, summary);
        }

        public void BroadcastTableStateExternal()
        {
            BroadcastTableState();
        }

        private void DispatchPayout(long targetPlayerId, string targetPlayerName, int returnChips, int netProfitChips, string summary)
        {
            if (netProfitChips != 0 && !string.IsNullOrEmpty(targetPlayerName))
            {
                CasinoLedgerSystem.RecordCasinoDelta(targetPlayerName, -netProfitChips);
            }

            if (m_nview != null && m_nview.IsValid())
            {
                ZPackage pkg = new ZPackage();
                pkg.Write(targetPlayerId);
                pkg.Write(targetPlayerName ?? "");
                pkg.Write(returnChips);
                pkg.Write(netProfitChips);
                pkg.Write(summary ?? "");
                m_nview.InvokeRPC(ZNetView.Everybody, "CAS_Payout", pkg);
            }
            else
            {
                RPC_Payout(0L, targetPlayerId, targetPlayerName, returnChips, netProfitChips, summary ?? "");
            }

            if (netProfitChips > 0)
            {
                TriggerBigWinBroadcast(targetPlayerName, netProfitChips);
            }
        }

        private void RPC_PayoutPkg(long sender, ZPackage pkg)
        {
            if (pkg == null) return;
            long tid = pkg.ReadLong();
            string tname = pkg.ReadString();
            int ret = pkg.ReadInt();
            int net = pkg.ReadInt();
            string sum = pkg.ReadString();
            RPC_Payout(sender, tid, tname, ret, net, sum);
        }

        private void RPC_Payout(long sender, long targetPlayerId, string targetPlayerName, int returnChips, int netProfitChips, string summary)
        {
            Player local = Player.m_localPlayer;
            if (local == null || local.GetPlayerID() != targetPlayerId) return;

            if (returnChips > 0)
            {
                CasinoChipSystem.GiveChips(local, returnChips);
            }

            if (netProfitChips > 0)
            {
                int bigThresh = CasinoConfig.BigWinAnnounceThresholdChips != null ? CasinoConfig.BigWinAnnounceThresholdChips.Value : 100;
                CasinoMusicAndSfx.PlayWinChime(transform.position, netProfitChips >= bigThresh);
                local.Message(MessageHud.MessageType.Center, CasinoLocalization.LocFmt("$cas_win_fmt", netProfitChips, returnChips));
            }
            else if (returnChips > 0 && netProfitChips == 0 && !string.IsNullOrEmpty(summary))
            {
                CasinoMusicAndSfx.PlayChipClink();
                local.Message(MessageHud.MessageType.Center, CasinoLocalization.LocFmt("$cas_push_fmt", returnChips));
            }
            else if (netProfitChips < 0 && !string.IsNullOrEmpty(summary))
            {
                local.Message(MessageHud.MessageType.TopLeft, CasinoLocalization.LocFmt("$cas_lose_fmt", -netProfitChips));
            }
        }

        private void RPC_BigWin(long sender, string winnerName, int netProfitChips, string gameTitle)
        {
            CasinoMusicAndSfx.PlayWinChime(transform.position, true);
            CasinoNpcController.BroadcastCroupirBigWinShout(transform.position, winnerName, netProfitChips, gameTitle);

            Player local = Player.m_localPlayer;
            if (local != null && CasinoSanctuaryDome.IsPositionInsideAnyCasinoDome(local.transform.position, 5f))
            {
                local.Message(MessageHud.MessageType.TopLeft,
                    CasinoLocalization.LocFmt("$cas_announce_bigwin", winnerName, netProfitChips, gameTitle));
            }
        }

        private void BroadcastTableState()
        {
            string payload = SerializeState();
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.InvokeRPC(ZNetView.Everybody, "CAS_State", payload);
            }
            else
            {
                RPC_State(0L, payload);
            }
        }

        private void RPC_State(long sender, string payload)
        {
            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner() && sender != 0L)
            {
                return;
            }
            DeserializeState(payload);
        }

        private string SerializeState()
        {
            StringBuilder sb = new StringBuilder(640);
            sb.Append((int)Phase).Append('|')
              .Append(DealerRevealHole ? 1 : 0).Append('|')
              .Append(DealerFolded ? 1 : 0).Append('|')
              .Append(DealerStreetBet).Append('|')
              .Append(SharedPot).Append('|')
              .Append(CurrentStreetMaxBet).Append('|')
              .Append(PokerStreet).Append('|')
              .Append(RaisesThisStreet).Append('|')
              .Append(ActiveTurnSeat).Append('|')
              .Append(LastOutcomeNumber).Append('|')
              .Append(SpinSequenceId).Append('|')
              .Append(Sanitize(TableBannerText)).Append('|')
              .Append(JoinInts(DealerCards)).Append('|')
              .Append(JoinInts(CommunityCards)).Append('|')
              .Append(DealerTotalBet).Append('|')
              .Append(HandResultSeqId).Append('|')
              .Append(HandEndReason).Append('|')
              .Append(Sanitize(LastWinnerNames)).Append('|')
              .Append(LastWinningCategory).Append('|')
              .Append(Sanitize(DealerActionTag)).Append('|')
              .Append(IsHighStakesPoker ? 1 : 0).Append('|')
              .Append(IsDedicatedVipPokerTable ? 1 : 0);

            for (int i = 0; i < MaxSeats; i++)
            {
                CasinoSeatSnapshot s = Seats[i];
                sb.Append('\n')
                  .Append(s.PlayerId.ToString(CultureInfo.InvariantCulture)).Append('|')
                  .Append(Sanitize(s.PlayerName)).Append('|')
                  .Append(s.TotalBet).Append('|')
                  .Append(s.StreetBet).Append('|')
                  .Append(s.Ready ? 1 : 0).Append('|')
                  .Append(s.Folded ? 1 : 0).Append('|')
                  .Append(s.Stood ? 1 : 0).Append('|')
                  .Append(s.Doubled ? 1 : 0).Append('|')
                  .Append(Sanitize(s.StatusTag)).Append('|')
                  .Append(JoinInts(s.Cards)).Append('|')
                  .Append(JoinBetMap(s.BetMap)).Append('|')
                  .Append(s.AllIn ? 1 : 0).Append('|')
                  .Append(s.LastPayoutReturn).Append('|')
                  .Append(s.BjPairBet).Append('|')
                  .Append(s.Bj21Plus3Bet).Append('|')
                  .Append(s.BjPairWinReturn).Append('|')
                  .Append(Sanitize(s.BjPairWinTag)).Append('|')
                  .Append(s.HasSplit ? 1 : 0).Append('|')
                  .Append(s.ActiveHandIndex).Append('|')
                  .Append(JoinInts(s.SplitCards)).Append('|')
                  .Append(s.SplitBet).Append('|')
                  .Append(s.SplitDoubled ? 1 : 0).Append('|')
                  .Append(s.SplitStood ? 1 : 0).Append('|')
                  .Append(Sanitize(s.SplitStatusTag)).Append('|')
                  .Append(s.InsuranceBet).Append('|')
                  .Append(s.InsuranceDecided ? 1 : 0).Append('|')
                  .Append(s.Surrendered ? 1 : 0).Append('|')
                  .Append(s.BjPairSettled ? 1 : 0).Append('|')
                  .Append(s.Bj21Plus3WinReturn).Append('|')
                  .Append(Sanitize(s.Bj21Plus3WinTag)).Append('|')
                  .Append(s.Bj21Plus3Settled ? 1 : 0);
            }
            return sb.ToString();
        }

        private void DeserializeState(string payload)
        {
            if (string.IsNullOrEmpty(payload)) return;
            string[] lines = payload.Split('\n');
            if (lines.Length < 1 + MaxSeats) return;

            string[] h = lines[0].Split('|');
            if (h.Length < 14) return;

            Phase = (TablePhase)ParseInt(h[0]);
            DealerRevealHole = ParseInt(h[1]) != 0;
            DealerFolded = ParseInt(h[2]) != 0;
            DealerStreetBet = ParseInt(h[3]);
            SharedPot = ParseInt(h[4]);
            CurrentStreetMaxBet = ParseInt(h[5]);
            PokerStreet = ParseInt(h[6]);
            RaisesThisStreet = ParseInt(h[7]);
            ActiveTurnSeat = ParseInt(h[8]);
            LastOutcomeNumber = ParseInt(h[9]);
            SpinSequenceId = ParseInt(h[10]);
            TableBannerText = h[11];
            ParseInts(h[12], DealerCards);
            ParseInts(h[13], CommunityCards);

            if (h.Length >= 19)
            {
                DealerTotalBet = ParseInt(h[14]);
                HandResultSeqId = ParseInt(h[15]);
                HandEndReason = ParseInt(h[16]);
                LastWinnerNames = h[17];
                LastWinningCategory = ParseInt(h[18]);
            }
            DealerActionTag = (h.Length >= 20) ? h[19] : "";
            if (h.Length >= 22)
            {
                IsDedicatedVipPokerTable = ParseInt(h[21]) != 0;
                IsHighStakesPoker = IsDedicatedVipPokerTable || (ParseInt(h[20]) != 0);
            }
            else if (h.Length >= 21)
            {
                IsHighStakesPoker = IsDedicatedVipPokerTable || (ParseInt(h[20]) != 0);
            }

            for (int i = 0; i < MaxSeats; i++)
            {
                string[] sp = lines[1 + i].Split('|');
                if (sp.Length < 11) continue;
                CasinoSeatSnapshot s = Seats[i];
                long.TryParse(sp[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out s.PlayerId);
                s.PlayerName = sp[1];
                s.TotalBet = ParseInt(sp[2]);
                s.StreetBet = ParseInt(sp[3]);
                s.Ready = ParseInt(sp[4]) != 0;
                s.Folded = ParseInt(sp[5]) != 0;
                s.Stood = ParseInt(sp[6]) != 0;
                s.Doubled = ParseInt(sp[7]) != 0;
                s.StatusTag = sp[8];
                ParseInts(sp[9], s.Cards);
                ParseBetMap(sp[10], s.BetMap);
                if (sp.Length >= 13)
                {
                    s.AllIn = ParseInt(sp[11]) != 0;
                    s.LastPayoutReturn = ParseInt(sp[12]);
                }
                if (sp.Length >= 27)
                {
                    s.BjPairBet = ParseInt(sp[13]);
                    s.Bj21Plus3Bet = ParseInt(sp[14]);
                    s.BjPairWinReturn = ParseInt(sp[15]);
                    s.BjPairWinTag = sp[16];
                    s.HasSplit = ParseInt(sp[17]) != 0;
                    s.ActiveHandIndex = ParseInt(sp[18]);
                    ParseInts(sp[19], s.SplitCards);
                    s.SplitBet = ParseInt(sp[20]);
                    s.SplitDoubled = ParseInt(sp[21]) != 0;
                    s.SplitStood = ParseInt(sp[22]) != 0;
                    s.SplitStatusTag = sp[23];
                    s.InsuranceBet = ParseInt(sp[24]);
                    s.InsuranceDecided = ParseInt(sp[25]) != 0;
                    s.Surrendered = ParseInt(sp[26]) != 0;
                }
                if (sp.Length >= 31)
                {
                    s.BjPairSettled = ParseInt(sp[27]) != 0;
                    s.Bj21Plus3WinReturn = ParseInt(sp[28]);
                    s.Bj21Plus3WinTag = sp[29];
                    s.Bj21Plus3Settled = ParseInt(sp[30]) != 0;
                }
            }
        }

        private static string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('|', '/').Replace('\n', ' ').Replace('\r', ' ');
        }

        private static string JoinInts(List<int> list)
        {
            if (list == null || list.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(list[i]);
            }
            return sb.ToString();
        }

        private static void ParseInts(string csv, List<int> dst)
        {
            dst.Clear();
            if (string.IsNullOrEmpty(csv)) return;
            string[] parts = csv.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                int v;
                if (int.TryParse(parts[i], out v)) dst.Add(v);
            }
        }

        private static string JoinBetMap(Dictionary<int, int> map)
        {
            if (map == null || map.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<int, int> kv in map)
            {
                if (sb.Length > 0) sb.Append(',');
                sb.Append(kv.Key).Append(':').Append(kv.Value);
            }
            return sb.ToString();
        }

        private static void ParseBetMap(string raw, Dictionary<int, int> dst)
        {
            dst.Clear();
            if (string.IsNullOrEmpty(raw)) return;
            string[] pairs = raw.Split(',');
            for (int i = 0; i < pairs.Length; i++)
            {
                string[] kv = pairs[i].Split(':');
                if (kv.Length == 2)
                {
                    int k, v;
                    if (int.TryParse(kv[0], out k) && int.TryParse(kv[1], out v)) dst[k] = v;
                }
            }
        }

        private static int ParseInt(string s)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0;
        }
    }
}
