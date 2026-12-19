using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace DvergrCasino
{
    public enum MonoMatchStage
    {
        Lobby = 0,
        Playing = 1,
        VictorySummary = 2
    }

    public enum MonoTurnStep
    {
        WaitingForRoll = 0,
        DiceRolling = 1,
        BuyOrAuctionDecision = 2,
        Auction = 3,
        DebtSettlement = 4,
        ReadyToEndTurn = 5,
        PawnMoving = 6
    }

    public class MonoActorState
    {
        public int Slot;          // 0..3 = Human Seats, 4 = Дилер, 5 = «Бот»
        public bool IsBot;
        public long PlayerId;
        public string Name = "";
        public bool SeatedNow;
        public bool PaidBuyIn;
        public bool InMatch;
        public bool Bankrupt;
        public bool LeftMatch;
        public int Cash;          // Isolated Monopoly Wallet!
        public int Tile;          // 0..39
        public bool InJail;
        public int JailTurns;
        public int JailFreeCards;
        public int DoublesStreak;
        public int LastNetPayout; // Final real-chip payout shown on VictorySummary
    }

    public class MonoTileRuntime
    {
        public int Owner = -1;    // -1 = Unowned, 0..5 = Actor Slot
        public int Houses;        // 0..4 = Green Houses, 5 = Red Hotel
        public bool Mortgaged;
    }

    public class MonoPendingTrade
    {
        public bool Active;
        public int FromActor = -1;
        public int ToActor = -1;
        public int OfferTile = -1;
        public int OfferCash;
        public int RequestTile = -1;
        public int RequestCash;
        public long OfferMask;
        public long RequestMask;

        public void Clear()
        {
            Active = false;
            FromActor = -1;
            ToActor = -1;
            OfferTile = -1;
            OfferCash = 0;
            RequestTile = -1;
            RequestCash = 0;
            OfferMask = 0L;
            RequestMask = 0L;
        }
    }

    /// <summary>
    /// Authoritative Networked Hasbro Gaming 40-Square Monopoly Engine attached to CasinoTable_Dice.
    /// Supports 1–4 Seated Human Players + mandatory AI «Дилер» (Slot 4) + mandatory AI «Бот» (Slot 5),
    /// custom host Buy-In (>= 1,500 Chips) with proportional price scaling, isolated Monopoly wallets,
    /// Pause & Step-Away chair detaching, Live Auctions, Trading, Houses/Hotels/Mortgages,
    /// and x1.5 Earned-Profit Payout to all surviving players when both AI bots go bankrupt!
    /// </summary>
    public class CasinoMonopolyEngine : MonoBehaviour
    {
        public const int MaxHumanSeats = 4;
        public const int DealerSlot = 4;
        public const int BotSlot = 5;
        public const int TotalActors = 6;

        // RPC Action Codes ("CAS_MonoAct")
        public const int ActSetBuyIn = 1;           // a = desired buyIn (>= 1500)
        public const int ActPayBuyInAndReady = 2;   // a = paid buyIn chips (already deducted on client)
        public const int ActForceStartLobby = 3;    // start match with all currently paid humans (min 1)
        public const int ActRefundLobbyBuyIn = 4;   // cancel buy-in while still in Lobby
        public const int ActPlayerSteppedAway = 5;  // stood up from chair during match (keeps wallet & pauses!)
        public const int ActPlayerSatBackDown = 6;  // sat back down (a = preferred seat if Lobby)
        public const int ActTogglePause = 7;        // pause / resume ongoing match
        public const int ActLeaveMatch = 8;         // «Покинуть партию» (cash out liquid Cash; auction streets if 2+ humans, reset if 1)
        public const int ActRollDice = 10;
        public const int ActPayJailFine = 11;
        public const int ActUseJailCard = 12;
        public const int ActBuyLandedProperty = 13;
        public const int ActDeclineToAuction = 14;
        public const int ActAuctionBid = 15;        // a = new total bid amount
        public const int ActAuctionPass = 16;
        public const int ActBuildHouse = 17;        // a = tileIdx (0..39)
        public const int ActSellHouse = 18;         // a = tileIdx
        public const int ActToggleMortgage = 19;    // a = tileIdx
        public const int ActEndTurn = 20;
        public const int ActPayPendingDebt = 21;
        public const int ActDeclareBankruptcy = 22;
        public const int ActProposeTrade = 23;      // packed in trade args
        public const int ActRespondTrade = 24;      // a = 1 accept, 0 decline
        public const int ActSetTradeModalOpen = 25; // a = 1 open (freezes 15s end-turn timer), 0 closed
        public const int ActToggleLobbyBot = 26;    // a = 0 toggle Дилер (Slot 4), 1 toggle Бот (Slot 5)

        public const float PawnHopInterval = 0.30f;
        public const float BotActionThinkSeconds = 2.15f;
        public const float EndTurnTimeoutSeconds = 15.0f;

        private CasinoMultiplayerTable m_table;
        private ZNetView m_nview;

        // Synced Game State
        public MonoMatchStage Stage = MonoMatchStage.Lobby;
        public MonoTurnStep Step = MonoTurnStep.WaitingForRoll;
        public int BuyInChips = CasinoMonopolyData.MinBuyInChips;
        public bool IsPaused;
        public string PausedByName = "";
        public int TurnActor = 0;
        public int Die1 = 6;
        public int Die2 = 6;
        public int RollSeqId;
        public bool RolledExtraTurn;
        public int PendingTile = -1;
        public int DebtAmount;
        public int DebtCreditor = -1; // -1 = Bank, 0..5 = Actor
        public int AuctionTile = -1;
        public int AuctionStartPrice;
        public int AuctionSellerSlot = -1;
        public int AuctionHighBid;
        public int AuctionHighBidder = -1;
        public int AuctionPassedMask;
        public string StatusBanner = "";
        public string CardPopupTitle = "";
        public string CardPopupBody = "";
        public int CardPopupSeqId;
        public bool CardPopupIsChance = true;
        public int EndTurnSecondsLeft = -1;
        public bool EnableDealerBot = true;
        public bool EnableSecondBot = true;
        public int ActiveBotsAtMatchStart = 2;
        public int RevisitedOwnedTile = -1;
        public bool BuiltOnCurrentVisit;

        public readonly MonoActorState[] Actors = new MonoActorState[TotalActors];
        public readonly MonoTileRuntime[] Board = new MonoTileRuntime[40];
        public readonly MonoPendingTrade PendingTrade = new MonoPendingTrade();

        // Owner-only runtime timers & card decks
        private readonly List<int> m_chanceDeck = new List<int>(16);
        private readonly List<int> m_chestDeck = new List<int>(16);
        private readonly List<int> m_auctionQueue = new List<int>();
        private int m_resumeTurnAfterAuction = -1;
        private bool m_auctionFromTurnLanding;
        private float m_stepTimer = -1f;
        private float m_aiThinkTimer = -1f;
        private float m_auctionAiTimer = -1f;
        private float m_victoryResetTimer = -1f;
        private int m_pendingRentOverrideMode; // 0=normal, 1=2x Railroad, 2=10x Utility
        private int m_movingActorSlot = -1;
        private int m_remainingMoveSteps;
        private float m_currentHopInterval = PawnHopInterval;
        private bool m_moveCollectStart;
        private string m_movePassStartNote = "";
        private float m_endTurnTimer = -1f;
        private bool m_turnOwnerInTradeModal;
        private int m_pvpEscrowPool;

        private void Awake()
        {
            m_table = GetComponent<CasinoMultiplayerTable>();
            m_nview = GetComponent<ZNetView>();

            for (int i = 0; i < TotalActors; i++)
            {
                Actors[i] = new MonoActorState
                {
                    Slot = i,
                    IsBot = (i >= DealerSlot)
                };
            }
            Actors[DealerSlot].Name = "Дилер";
            Actors[BotSlot].Name = "Бот";

            for (int t = 0; t < 40; t++)
            {
                Board[t] = new MonoTileRuntime();
            }

            EnsureRpcsRegistered();
        }

        private bool m_rpcsRegistered;

        private void EnsureRpcsRegistered()
        {
            if (m_rpcsRegistered) return;
            if (m_nview == null) m_nview = GetComponent<ZNetView>();
            if (m_nview != null && m_nview.IsValid())
            {
                m_rpcsRegistered = true;
                m_nview.Register<ZPackage>("CAS_MonoAct", RPC_MonoAction);
                m_nview.Register<string>("CAS_MonoState", RPC_MonoState);
            }
        }

        public int Scale(int baseVal)
        {
            return CasinoMonopolyData.ScaleAmount(baseVal, BuyInChips);
        }

        public int FindHumanSlot(long playerId)
        {
            if (playerId == 0L) return -1;
            for (int i = 0; i < MaxHumanSeats; i++)
            {
                if (Actors[i].PlayerId == playerId) return i;
            }
            return -1;
        }

        public bool IsPlayerInOngoingMatch(long playerId)
        {
            if (Stage != MonoMatchStage.Playing || playerId == 0L) return false;
            int s = FindHumanSlot(playerId);
            return s >= 0 && Actors[s].InMatch && !Actors[s].Bankrupt && !Actors[s].LeftMatch;
        }

        public int CountActiveHumans()
        {
            int c = 0;
            for (int i = 0; i < MaxHumanSeats; i++)
            {
                if (Actors[i].InMatch && !Actors[i].Bankrupt && !Actors[i].LeftMatch) c++;
            }
            return c;
        }

        public int CountPaidLobbyHumans()
        {
            int c = 0;
            for (int i = 0; i < MaxHumanSeats; i++)
            {
                if (Actors[i].PlayerId != 0L && Actors[i].PaidBuyIn) c++;
            }
            return c;
        }

        public bool IsBotSlotEnabledInLobby(int slot)
        {
            if (slot == DealerSlot) return EnableDealerBot;
            if (slot == BotSlot) return EnableSecondBot;
            return false;
        }

        public int GetEnabledLobbyBotCount()
        {
            return (EnableDealerBot ? 1 : 0) + (EnableSecondBot ? 1 : 0);
        }

        public int GetMinHumansToStart()
        {
            return GetEnabledLobbyBotCount() == 0 ? 2 : 1;
        }

        public float GetVictoryProfitMultiplier()
        {
            int botCnt = (Stage == MonoMatchStage.Lobby) ? GetEnabledLobbyBotCount() : ActiveBotsAtMatchStart;
            return botCnt >= 2 ? 1.5f : (botCnt == 1 ? 1.25f : 1.0f);
        }

        public bool OwnsFullColorGroup(int actorSlot, int colorGroup)
        {
            if (actorSlot < 0 || colorGroup < 0 || colorGroup >= 8) return false;
            for (int t = 0; t < 40; t++)
            {
                MonoTileDef def = CasinoMonopolyData.Tiles[t];
                if (def.Kind == MonoTileKind.Street && def.ColorGroup == colorGroup)
                {
                    if (Board[t].Owner != actorSlot) return false;
                }
            }
            return true;
        }

        public bool AnyMortgagedInGroup(int colorGroup)
        {
            for (int t = 0; t < 40; t++)
            {
                MonoTileDef def = CasinoMonopolyData.Tiles[t];
                if (def.Kind == MonoTileKind.Street && def.ColorGroup == colorGroup && Board[t].Mortgaged)
                {
                    return true;
                }
            }
            return false;
        }

        public bool AnyHousesInGroup(int colorGroup)
        {
            for (int t = 0; t < 40; t++)
            {
                MonoTileDef def = CasinoMonopolyData.Tiles[t];
                if (def.Kind == MonoTileKind.Street && def.ColorGroup == colorGroup && Board[t].Houses > 0)
                {
                    return true;
                }
            }
            return false;
        }

        public bool CanBuildHouseOnTile(int actorSlot, int tileIdx)
        {
            if (Stage != MonoMatchStage.Playing || IsPaused || TurnActor != actorSlot) return false;
            if (Step != MonoTurnStep.ReadyToEndTurn && Step != MonoTurnStep.WaitingForRoll) return false;
            if (tileIdx < 0 || tileIdx >= 40 || actorSlot < 0 || actorSlot >= TotalActors) return false;
            if (RevisitedOwnedTile != tileIdx || BuiltOnCurrentVisit || Actors[actorSlot].Tile != tileIdx) return false;

            MonoTileDef def = CasinoMonopolyData.Tiles[tileIdx];
            if (def.Kind != MonoTileKind.Street || Board[tileIdx].Owner != actorSlot || Board[tileIdx].Mortgaged) return false;
            if (Board[tileIdx].Houses >= 5) return false;
            if (!OwnsFullColorGroup(actorSlot, def.ColorGroup) || AnyMortgagedInGroup(def.ColorGroup)) return false;

            int cost = Scale(def.BaseHouseCost);
            return Actors[actorSlot].Cash >= cost;
        }

        public bool CanSellHouseOnTile(int actorSlot, int tileIdx)
        {
            if (tileIdx < 0 || tileIdx >= 40 || actorSlot < 0 || actorSlot >= TotalActors) return false;
            MonoTileDef def = CasinoMonopolyData.Tiles[tileIdx];
            return def.Kind == MonoTileKind.Street && Board[tileIdx].Owner == actorSlot && Board[tileIdx].Houses > 0;
        }

        public bool CanToggleMortgage(int actorSlot, int tileIdx, out int cashDelta)
        {
            cashDelta = 0;
            if (tileIdx < 0 || tileIdx >= 40 || actorSlot < 0 || actorSlot >= TotalActors) return false;
            MonoTileDef def = CasinoMonopolyData.Tiles[tileIdx];
            if (!def.IsBuyable || Board[tileIdx].Owner != actorSlot) return false;

            int baseScaled = Scale(def.BasePrice);
            if (!Board[tileIdx].Mortgaged)
            {
                if (def.Kind == MonoTileKind.Street && AnyHousesInGroup(def.ColorGroup)) return false;
                cashDelta = Mathf.Max(1, baseScaled / 2);
                return true;
            }
            else
            {
                int unmortgageCost = Mathf.Max(1, Mathf.CeilToInt(baseScaled * 0.55f));
                cashDelta = -unmortgageCost;
                return Actors[actorSlot].Cash >= unmortgageCost;
            }
        }

        public int CalculateCurrentRent(int tileIdx, int diceSum, int specialMode = 0)
        {
            if (tileIdx < 0 || tileIdx >= 40) return 0;
            MonoTileDef def = CasinoMonopolyData.Tiles[tileIdx];
            MonoTileRuntime rt = Board[tileIdx];
            if (!def.IsBuyable || rt.Owner < 0 || rt.Mortgaged) return 0;

            if (def.Kind == MonoTileKind.Street)
            {
                int h = Mathf.Clamp(rt.Houses, 0, 5);
                int rent = Scale(def.BaseRents[h]);
                if (h == 0 && OwnsFullColorGroup(rt.Owner, def.ColorGroup))
                {
                    rent *= 2; // Classic Hasbro 2x rent on unimproved full color set!
                }
                return rent;
            }
            if (def.Kind == MonoTileKind.Railroad)
            {
                int ownedStations = 0;
                int[] st = new int[] { 5, 15, 25, 35 };
                for (int i = 0; i < 4; i++) if (Board[st[i]].Owner == rt.Owner && !Board[st[i]].Mortgaged) ownedStations++;
                int idx = Mathf.Clamp(ownedStations - 1, 0, 3);
                int rent = Scale(def.BaseRents[idx]);
                if (specialMode == 1) rent *= 2;
                return rent;
            }
            if (def.Kind == MonoTileKind.Utility)
            {
                if (specialMode == 2) return Scale(10 * Mathf.Max(2, diceSum));
                bool both = (Board[12].Owner == rt.Owner && !Board[12].Mortgaged) &&
                            (Board[28].Owner == rt.Owner && !Board[28].Mortgaged);
                int mult = both ? 10 : 4;
                return Scale(mult * Mathf.Max(2, diceSum));
            }
            return 0;
        }

        public int ComputeActorLiquidationValue(int actorSlot)
        {
            int val = 0;
            for (int t = 0; t < 40; t++)
            {
                if (Board[t].Owner != actorSlot) continue;
                MonoTileDef def = CasinoMonopolyData.Tiles[t];
                if (Board[t].Houses > 0)
                {
                    val += Board[t].Houses * Mathf.Max(1, Scale(def.BaseHouseCost) / 2);
                }
                if (!Board[t].Mortgaged)
                {
                    val += Mathf.Max(1, Scale(def.BasePrice) / 2);
                }
            }
            return val;
        }

        /// <summary>
        /// Full 100% purchase cost of all owned properties + 100% of all built houses &amp; hotels.
        /// For mortgaged properties, 50% was already added to Cash upon mortgaging, so we count the remaining 50% equity.
        /// </summary>
        public int ComputeActorFullAssetValue(int actorSlot)
        {
            int val = 0;
            for (int t = 0; t < 40; t++)
            {
                if (Board[t].Owner != actorSlot) continue;
                MonoTileDef def = CasinoMonopolyData.Tiles[t];
                int fullPrice = Scale(def.BasePrice);
                if (Board[t].Mortgaged)
                {
                    val += Mathf.Max(0, fullPrice - Mathf.Max(1, fullPrice / 2));
                }
                else
                {
                    val += fullPrice;
                }
                if (Board[t].Houses > 0)
                {
                    val += Board[t].Houses * Scale(def.BaseHouseCost);
                }
            }
            return val;
        }

        public static int FirstTileInMask(long mask)
        {
            for (int t = 0; t < 40; t++)
            {
                if ((mask & (1L << t)) != 0L) return t;
            }
            return -1;
        }

        public static int CountTilesInMask(long mask)
        {
            int c = 0;
            for (int t = 0; t < 40; t++)
            {
                if ((mask & (1L << t)) != 0L) c++;
            }
            return c;
        }

        public static string FormatTileMaskShort(long mask)
        {
            StringBuilder sb = new StringBuilder();
            for (int t = 0; t < 40; t++)
            {
                if ((mask & (1L << t)) == 0L) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(CasinoMonopolyData.Tiles[t].NameRu);
            }
            return sb.ToString();
        }

        public void SendTradeOffer(int targetActor, long offerMask, int offerCash, long reqMask, int reqCash)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;
            EnsureRpcsRegistered();

            ZPackage pkg = new ZPackage();
            pkg.Write(local.GetPlayerID());
            pkg.Write(local.GetPlayerName());
            pkg.Write(ActProposeTrade);
            pkg.Write(targetActor);
            pkg.Write(FirstTileInMask(offerMask));
            pkg.Write(offerCash);
            pkg.Write(FirstTileInMask(reqMask));
            pkg.Write(reqCash);
            pkg.Write(offerMask);
            pkg.Write(reqMask);

            DispatchActionPackage(pkg);
        }

        public void SendAction(int actionCode, int argA = 0, int argB = 0, int argC = 0, int argD = 0, int argE = 0)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;
            EnsureRpcsRegistered();

            ZPackage pkg = new ZPackage();
            pkg.Write(local.GetPlayerID());
            pkg.Write(local.GetPlayerName());
            pkg.Write(actionCode);
            pkg.Write(argA);
            pkg.Write(argB);
            pkg.Write(argC);
            pkg.Write(argD);
            pkg.Write(argE);

            DispatchActionPackage(pkg);
        }

        private void DispatchActionPackage(ZPackage pkg)
        {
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
                    pkg.SetPos(0);
                    RPC_MonoAction(0L, pkg);
                }
                else
                {
                    m_nview.InvokeRPC(owner, "CAS_MonoAct", pkg);
                }
            }
            else
            {
                pkg.SetPos(0);
                RPC_MonoAction(0L, pkg);
            }
        }

        private void Update()
        {
            if (m_table == null || m_table.GameKind != CasinoGameKind.Dice) return;
            EnsureRpcsRegistered();

            if (m_nview != null && m_nview.IsValid())
            {
                long owner = m_nview.GetZDO().GetOwner();
                if (owner == 0L && Stage != MonoMatchStage.Lobby)
                {
                    m_nview.ClaimOwnership();
                }
                if (!m_nview.IsOwner() && m_nview.GetZDO().GetOwner() != 0L)
                {
                    return;
                }
            }

            Actors[DealerSlot].Name = CasinoLocalization.Loc("$cas_ui_dealer");
            Actors[BotSlot].Name = CasinoLocalization.Loc("$cas_mono_bot_name");

            float dt = Time.deltaTime;

            if (Stage == MonoMatchStage.VictorySummary)
            {
                if (m_victoryResetTimer > 0f)
                {
                    m_victoryResetTimer -= dt;
                    if (m_victoryResetTimer <= 0f)
                    {
                        ResetToFreshLobby();
                        BroadcastState();
                    }
                }
                return;
            }

            if (Stage != MonoMatchStage.Playing || IsPaused) return;

            // 1) Wait for 1.60s 3D dual-dice tumble + brief read pause before starting step-by-step pawn hops!
            if (Step == MonoTurnStep.DiceRolling && m_stepTimer > 0f)
            {
                m_stepTimer -= dt;
                if (m_stepTimer <= 0f)
                {
                    m_stepTimer = -1f;
                    FinishOwnerDiceMoveAndResolveLanding();
                }
                return;
            }

            // 1b) Step-by-step Pawn Hopping (~0.30s per square around the perimeter, never teleporting!)
            if (Step == MonoTurnStep.PawnMoving && m_stepTimer > 0f)
            {
                m_stepTimer -= dt;
                if (m_stepTimer <= 0f)
                {
                    StepOwnerPawnHop();
                }
                return;
            }

            // 2) Live Auction AI bidding (Дилер & «Бот» place calm competitive bids every ~1.45s)
            if (Step == MonoTurnStep.Auction)
            {
                m_auctionAiTimer -= dt;
                if (m_auctionAiTimer <= 0f)
                {
                    m_auctionAiTimer = 1.45f;
                    TickOwnerAuctionAi();
                }
                return;
            }

            // 3) AI Turn Driver for Дилер (4) and «Бот» (5) (~2.15s calm human-like pacing)
            if (TurnActor >= 0 && TurnActor < TotalActors && Actors[TurnActor].IsBot)
            {
                m_aiThinkTimer -= dt;
                if (m_aiThinkTimer <= 0f)
                {
                    m_aiThinkTimer = BotActionThinkSeconds;
                    TickOwnerBotTurn(TurnActor);
                }
                return;
            }

            // 4) 15-Second Auto «Завершить ход» Countdown for Human Turn (freezes on Pause or while Trade Modal / Offer is open!)
            if (Step == MonoTurnStep.ReadyToEndTurn && TurnActor >= 0 && TurnActor < MaxHumanSeats && !Actors[TurnActor].IsBot)
            {
                if (!PendingTrade.Active && !m_turnOwnerInTradeModal && m_endTurnTimer > 0f)
                {
                    int prevWhole = Mathf.CeilToInt(m_endTurnTimer);
                    m_endTurnTimer -= dt;
                    int nextWhole = Mathf.Max(0, Mathf.CeilToInt(m_endTurnTimer));
                    EndTurnSecondsLeft = nextWhole;

                    if (m_endTurnTimer <= 0f)
                    {
                        m_endTurnTimer = -1f;
                        EndTurnSecondsLeft = -1;
                        AdvanceToNextTurnOwner();
                        BroadcastState();
                    }
                    else if (nextWhole != prevWhole)
                    {
                        BroadcastState();
                    }
                }
            }
        }

        // ====================================================================
        // AUTHORITATIVE OWNER RPC HANDLER
        // ====================================================================
        private void RPC_MonoAction(long sender, ZPackage pkg)
        {
            if (pkg == null) return;
            if (m_nview != null && m_nview.IsValid())
            {
                if (m_nview.GetZDO().GetOwner() == 0L) m_nview.ClaimOwnership();
                if (!m_nview.IsOwner() && m_nview.GetZDO().GetOwner() != 0L) return;
            }
            long playerId = pkg.ReadLong();
            string playerName = pkg.ReadString();
            int act = pkg.ReadInt();
            int argA = pkg.ReadInt();
            int argB = pkg.ReadInt();
            int argC = pkg.ReadInt();
            int argD = pkg.ReadInt();
            int argE = pkg.ReadInt();

            int mySlot = FindHumanSlot(playerId);

            // 1) Player sat down at table stool
            if (act == ActPlayerSatBackDown)
            {
                if (mySlot >= 0)
                {
                    Actors[mySlot].SeatedNow = true;
                    Actors[mySlot].Name = playerName;
                    // Mirror onto base table seat snapshot so top-bar seat pills match
                    SyncTableSeatsFromActors();
                    BroadcastState();
                    return;
                }

                // New visitor: can only take a free seat while in Lobby!
                if (Stage == MonoMatchStage.Lobby)
                {
                    int pref = Mathf.Clamp(argA, 0, MaxHumanSeats - 1);
                    int target = (Actors[pref].PlayerId == 0L) ? pref : -1;
                    if (target < 0)
                    {
                        for (int i = 0; i < MaxHumanSeats; i++) if (Actors[i].PlayerId == 0L) { target = i; break; }
                    }
                    if (target >= 0)
                    {
                        ResetSingleHumanActor(Actors[target], target);
                        Actors[target].PlayerId = playerId;
                        Actors[target].Name = playerName;
                        Actors[target].SeatedNow = true;
                        SyncTableSeatsFromActors();
                        BroadcastState();
                    }
                }
                return;
            }

            // 2) Player stood up from chair (Esc / Stand Up button)
            if (act == ActPlayerSteppedAway)
            {
                if (mySlot < 0) return;
                Actors[mySlot].SeatedNow = false;
                if (Stage == MonoMatchStage.Lobby)
                {
                    if (Actors[mySlot].PaidBuyIn && Actors[mySlot].Cash > 0)
                    {
                        int refund = Actors[mySlot].Cash;
                        Actors[mySlot].Cash = 0;
                        Actors[mySlot].PaidBuyIn = false;
                        DispatchChips(playerId, playerName, refund, 0, "");
                    }
                    ResetSingleHumanActor(Actors[mySlot], mySlot);
                    SyncTableSeatsFromActors();
                }
                else if (Stage == MonoMatchStage.Playing && Actors[mySlot].InMatch && !Actors[mySlot].Bankrupt)
                {
                    // Keep their isolated Monopoly wallet intact and automatically pause the match so they can step away!
                    IsPaused = true;
                    PausedByName = playerName;
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_paused_by", playerName);
                }
                BroadcastState();
                return;
            }

            // 3) Lobby Buy-In Amount Configuration (min 1500) & Independent AI Toggles
            if (act == ActSetBuyIn)
            {
                if (Stage == MonoMatchStage.Lobby && CountPaidLobbyHumans() == 0)
                {
                    BuyInChips = Mathf.Clamp(argA, CasinoMonopolyData.MinBuyInChips, 10000000);
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_lobby_buyin_set", BuyInChips);
                    BroadcastState();
                }
                return;
            }

            if (act == ActToggleLobbyBot)
            {
                if (Stage == MonoMatchStage.Lobby && (CountPaidLobbyHumans() == 0 || (mySlot >= 0 && Actors[mySlot].PaidBuyIn)))
                {
                    if (argA == 0) EnableDealerBot = !EnableDealerBot;
                    else if (argA == 1) EnableSecondBot = !EnableSecondBot;
                    BroadcastState();
                }
                return;
            }

            // 4) Pay Buy-In & Ready Up in Lobby
            if (act == ActPayBuyInAndReady)
            {
                int paid = Mathf.Max(0, argA);
                if (Stage != MonoMatchStage.Lobby)
                {
                    if (paid > 0) DispatchChips(playerId, playerName, paid, 0, "");
                    return;
                }
                if (mySlot < 0)
                {
                    for (int i = 0; i < MaxHumanSeats; i++)
                    {
                        if (Actors[i].PlayerId == 0L)
                        {
                            ResetSingleHumanActor(Actors[i], i);
                            Actors[i].PlayerId = playerId;
                            Actors[i].Name = playerName;
                            Actors[i].SeatedNow = true;
                            mySlot = i;
                            break;
                        }
                    }
                    if (mySlot < 0)
                    {
                        if (paid > 0) DispatchChips(playerId, playerName, paid, 0, "");
                        return;
                    }
                }

                if (Actors[mySlot].PaidBuyIn || paid < CasinoMonopolyData.MinBuyInChips)
                {
                    if (paid > 0) DispatchChips(playerId, playerName, paid, 0, "");
                    return;
                }

                if (CountPaidLobbyHumans() == 0)
                {
                    BuyInChips = paid;
                }
                else if (paid != BuyInChips)
                {
                    DispatchChips(playerId, playerName, paid, 0, "");
                    return;
                }

                Actors[mySlot].PaidBuyIn = true;
                Actors[mySlot].Cash = BuyInChips;
                SyncTableSeatsFromActors();

                int seatedHumans = 0;
                int paidHumans = 0;
                for (int i = 0; i < MaxHumanSeats; i++)
                {
                    if (Actors[i].PlayerId != 0L)
                    {
                        seatedHumans++;
                        if (Actors[i].PaidBuyIn) paidHumans++;
                    }
                }

                int minHumans = GetMinHumansToStart();
                if (paidHumans >= minHumans && paidHumans >= seatedHumans)
                {
                    StartOwnerMatch();
                }
                else
                {
                    StatusBanner = (paidHumans < minHumans)
                        ? string.Format("Для игры без ИИ нужен минимум 2-й игрок ({0}/{1} готовы, вход {2:N0})", paidHumans, minHumans, BuyInChips)
                        : CasinoLocalization.LocFmt("$cas_mono_waiting_friends", paidHumans, seatedHumans, BuyInChips);
                    BroadcastState();
                }
                return;
            }

            if (act == ActRefundLobbyBuyIn)
            {
                if (Stage == MonoMatchStage.Lobby && mySlot >= 0 && Actors[mySlot].PaidBuyIn)
                {
                    int refund = Actors[mySlot].Cash;
                    Actors[mySlot].Cash = 0;
                    Actors[mySlot].PaidBuyIn = false;
                    if (refund > 0) DispatchChips(playerId, playerName, refund, 0, "");
                    BroadcastState();
                }
                return;
            }

            if (act == ActForceStartLobby)
            {
                if (Stage == MonoMatchStage.Lobby && CountPaidLobbyHumans() >= GetMinHumansToStart())
                {
                    // Clear un-paid spectators from active match slots
                    for (int i = 0; i < MaxHumanSeats; i++)
                    {
                        if (Actors[i].PlayerId != 0L && !Actors[i].PaidBuyIn)
                        {
                            ResetSingleHumanActor(Actors[i], i);
                        }
                    }
                    StartOwnerMatch();
                }
                return;
            }

            // Below actions require an active match participant!
            if (Stage != MonoMatchStage.Playing || mySlot < 0 || !Actors[mySlot].InMatch || Actors[mySlot].Bankrupt)
            {
                return;
            }

            // 5) Toggle Pause / Resume
            if (act == ActTogglePause)
            {
                IsPaused = !IsPaused;
                PausedByName = IsPaused ? playerName : "";
                StatusBanner = IsPaused
                    ? CasinoLocalization.LocFmt("$cas_mono_paused_by", playerName)
                    : CasinoLocalization.LocFmt("$cas_turn_fmt", Actors[TurnActor].Name);
                BroadcastState();
                return;
            }

            // 6) Permanent Exit: «Покинуть партию»
            if (act == ActLeaveMatch)
            {
                ExecuteOwnerPlayerLeaveMatch(mySlot);
                return;
            }

            if (IsPaused) return;

            // 7) Respond to incoming co-op Trade Offer
            if (act == ActRespondTrade)
            {
                if (PendingTrade.Active && PendingTrade.ToActor == mySlot)
                {
                    if (argA == 1) ExecutePendingTrade();
                    else
                    {
                        PendingTrade.Clear();
                        StatusBanner = CasinoLocalization.LocFmt("$cas_mono_trade_declined", Actors[mySlot].Name);
                    }
                    BroadcastState();
                }
                return;
            }

            // 8) Live Auction Bids & Passes (any active human participant can bid during Auction!)
            if (Step == MonoTurnStep.Auction)
            {
                if (act == ActAuctionBid)
                {
                    int newBid = argA;
                    int minNext = (AuctionHighBid <= 0)
                        ? Mathf.Max(Scale(10), AuctionStartPrice)
                        : (AuctionHighBid + Scale(10));
                    if ((AuctionPassedMask & (1 << mySlot)) == 0 && newBid >= minNext && Actors[mySlot].Cash >= newBid)
                    {
                        AuctionHighBid = newBid;
                        AuctionHighBidder = mySlot;
                        m_auctionAiTimer = 1.25f;
                        StatusBanner = CasinoLocalization.LocFmt("$cas_mono_auc_bid_banner",
                            Actors[mySlot].Name, newBid, CasinoMonopolyData.Tiles[AuctionTile].NameRu);
                        CheckOwnerAuctionComplete();
                        BroadcastState();
                    }
                }
                else if (act == ActAuctionPass)
                {
                    AuctionPassedMask |= (1 << mySlot);
                    CheckOwnerAuctionComplete();
                    BroadcastState();
                }
                return;
            }

            // 9) Property Management (Houses / Hotels / Mortgages / Trade Proposals — allowed on your turn)
            if (TurnActor != mySlot) return;

            if (act == ActSetTradeModalOpen)
            {
                m_turnOwnerInTradeModal = (argA == 1);
                if (!m_turnOwnerInTradeModal && Step == MonoTurnStep.ReadyToEndTurn)
                {
                    RefreshHumanEndTurnTimer();
                    BroadcastState();
                }
                return;
            }

            if (act == ActBuildHouse)
            {
                if (CanBuildHouseOnTile(mySlot, argA))
                {
                    int cost = Scale(CasinoMonopolyData.Tiles[argA].BaseHouseCost);
                    Actors[mySlot].Cash -= cost;
                    Board[argA].Houses++;
                    BuiltOnCurrentVisit = true;
                    RefreshHumanEndTurnTimer();
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_built_banner",
                        Actors[mySlot].Name, CasinoMonopolyData.Tiles[argA].NameRu,
                        Board[argA].Houses == 5 ? CasinoLocalization.Loc("$cas_mono_hotel") : (Board[argA].Houses.ToString()));
                    BroadcastState();
                }
                return;
            }

            if (act == ActSellHouse)
            {
                if (CanSellHouseOnTile(mySlot, argA))
                {
                    int refund = Mathf.Max(1, Scale(CasinoMonopolyData.Tiles[argA].BaseHouseCost) / 2);
                    Board[argA].Houses--;
                    Actors[mySlot].Cash += refund;
                    RefreshHumanEndTurnTimer();
                    BroadcastState();
                }
                return;
            }

            if (act == ActToggleMortgage)
            {
                int delta;
                if (CanToggleMortgage(mySlot, argA, out delta))
                {
                    Board[argA].Mortgaged = !Board[argA].Mortgaged;
                    Actors[mySlot].Cash += delta;
                    RefreshHumanEndTurnTimer();
                    BroadcastState();
                }
                return;
            }

            if (act == ActProposeTrade)
            {
                // argA = targetActor (0..5), argB = offerTile (-1..39), argC = offerCash, argD = reqTile (-1..39), argE = reqCash
                // Optional trailing longs: offerMask, reqMask (for multi-street swaps!)
                long offerMask = 0L;
                long reqMask = 0L;
                if (pkg.GetPos() + 16 <= pkg.Size())
                {
                    offerMask = pkg.ReadLong();
                    reqMask = pkg.ReadLong();
                }
                else
                {
                    if (argB >= 0 && argB < 40) offerMask = 1L << argB;
                    if (argD >= 0 && argD < 40) reqMask = 1L << argD;
                }
                m_turnOwnerInTradeModal = false;
                RefreshHumanEndTurnTimer();
                HandleOwnerProposeTradeMask(mySlot, argA, offerMask, argC, reqMask, argE);
                return;
            }

            // 10) Core Turn Step Actions
            if (Step == MonoTurnStep.WaitingForRoll)
            {
                int jailFine = Scale(50);
                if (act == ActPayJailFine && Actors[mySlot].InJail && Actors[mySlot].Cash >= jailFine)
                {
                    Actors[mySlot].Cash -= jailFine;
                    Actors[mySlot].InJail = false;
                    Actors[mySlot].JailTurns = 0;
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_jail_paid", Actors[mySlot].Name, jailFine);
                    BroadcastState();
                    return;
                }
                if (act == ActUseJailCard && Actors[mySlot].InJail && Actors[mySlot].JailFreeCards > 0)
                {
                    Actors[mySlot].JailFreeCards--;
                    Actors[mySlot].InJail = false;
                    Actors[mySlot].JailTurns = 0;
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_jail_card_used", Actors[mySlot].Name);
                    BroadcastState();
                    return;
                }
                if (act == ActRollDice)
                {
                    BeginOwnerDiceRoll(mySlot);
                }
                return;
            }

            if (Step == MonoTurnStep.BuyOrAuctionDecision && PendingTile >= 0)
            {
                int price = Scale(CasinoMonopolyData.Tiles[PendingTile].BasePrice);
                if (act == ActBuyLandedProperty && Actors[mySlot].Cash >= price && Board[PendingTile].Owner < 0)
                {
                    Actors[mySlot].Cash -= price;
                    Board[PendingTile].Owner = mySlot;
                    Board[PendingTile].Houses = 0;
                    Board[PendingTile].Mortgaged = false;
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_bought_banner",
                        Actors[mySlot].Name, CasinoMonopolyData.Tiles[PendingTile].NameRu, price);
                    PendingTile = -1;
                    FinishCurrentActionOrEndTurn();
                    BroadcastState();
                }
                else if (act == ActDeclineToAuction)
                {
                    int tileToAuc = PendingTile;
                    PendingTile = -1;
                    StartOwnerSingleOrQueuedAuction(tileToAuc, true, mySlot);
                    BroadcastState();
                }
                return;
            }

            if (Step == MonoTurnStep.DebtSettlement)
            {
                if (act == ActPayPendingDebt && Actors[mySlot].Cash >= DebtAmount)
                {
                    Actors[mySlot].Cash -= DebtAmount;
                    if (DebtCreditor >= 0 && DebtCreditor < TotalActors && !Actors[DebtCreditor].Bankrupt)
                    {
                        Actors[DebtCreditor].Cash += DebtAmount;
                    }
                    DebtAmount = 0;
                    DebtCreditor = -1;
                    FinishCurrentActionOrEndTurn();
                    BroadcastState();
                }
                else if (act == ActDeclareBankruptcy)
                {
                    ExecuteOwnerBankruptcy(mySlot, DebtCreditor);
                    BroadcastState();
                }
                return;
            }

            if (Step == MonoTurnStep.ReadyToEndTurn && act == ActEndTurn)
            {
                AdvanceToNextTurnOwner();
                BroadcastState();
            }
        }

        // ====================================================================
        // MATCH START, LEAVE, & VICTORY / BANKRUPTCY LOGIC
        // ====================================================================
        private void StartOwnerMatch()
        {
            Stage = MonoMatchStage.Playing;
            IsPaused = false;
            PausedByName = "";
            PendingTrade.Clear();
            m_auctionQueue.Clear();
            CardPopupTitle = "";
            CardPopupBody = "";

            for (int t = 0; t < 40; t++)
            {
                Board[t].Owner = -1;
                Board[t].Houses = 0;
                Board[t].Mortgaged = false;
            }

            ActiveBotsAtMatchStart = GetEnabledLobbyBotCount();
            int startedHumans = 0;
            int firstTurn = -1;
            for (int i = 0; i < MaxHumanSeats; i++)
            {
                if (Actors[i].PlayerId != 0L && Actors[i].PaidBuyIn)
                {
                    startedHumans++;
                    Actors[i].InMatch = true;
                    Actors[i].Bankrupt = false;
                    Actors[i].LeftMatch = false;
                    Actors[i].Cash = BuyInChips;
                    Actors[i].Tile = 0;
                    Actors[i].InJail = false;
                    Actors[i].JailTurns = 0;
                    Actors[i].JailFreeCards = 0;
                    Actors[i].DoublesStreak = 0;
                    Actors[i].LastNetPayout = 0;
                    if (firstTurn < 0) firstTurn = i;
                }
                else
                {
                    ResetSingleHumanActor(Actors[i], i);
                }
            }
            m_pvpEscrowPool = startedHumans * BuyInChips;

            // Initialize enabled AI «Дилер» (4) & «Бот» (5) independently with equal wallet limit = BuyInChips!
            for (int b = DealerSlot; b <= BotSlot; b++)
            {
                bool botOn = IsBotSlotEnabledInLobby(b);
                Actors[b].IsBot = true;
                Actors[b].InMatch = botOn;
                Actors[b].Bankrupt = false;
                Actors[b].LeftMatch = !botOn;
                Actors[b].Cash = botOn ? BuyInChips : 0;
                Actors[b].Tile = 0;
                Actors[b].InJail = false;
                Actors[b].JailTurns = 0;
                Actors[b].JailFreeCards = 0;
                Actors[b].DoublesStreak = 0;
                Actors[b].LastNetPayout = 0;
            }

            RebuildShuffledDeck(m_chanceDeck, 16);
            RebuildShuffledDeck(m_chestDeck, 16);

            TurnActor = firstTurn >= 0 ? firstTurn : 0;
            Step = MonoTurnStep.WaitingForRoll;
            RolledExtraTurn = false;
            PendingTile = -1;
            RevisitedOwnedTile = -1;
            BuiltOnCurrentVisit = false;
            DebtAmount = 0;
            DebtCreditor = -1;
            StatusBanner = CasinoLocalization.LocFmt("$cas_mono_match_started", BuyInChips, Actors[TurnActor].Name);

            if (m_table != null)
            {
                m_table.Phase = TablePhase.InProgress;
            }
            SyncTableSeatsFromActors();
            BroadcastState();
        }

        private void ExecuteOwnerPlayerLeaveMatch(int slot)
        {
            MonoActorState a = Actors[slot];
            if (!a.InMatch || a.LeftMatch || a.Bankrupt) return;

            int cashOut = Mathf.Max(0, a.Cash);
            if (ActiveBotsAtMatchStart == 0)
            {
                cashOut = Mathf.Clamp(cashOut, 0, Mathf.Min(BuyInChips, m_pvpEscrowPool));
                m_pvpEscrowPool = Mathf.Max(0, m_pvpEscrowPool - cashOut);
            }
            int netVsBuyIn = cashOut - BuyInChips;
            a.Cash = 0;
            a.InMatch = false;
            a.LeftMatch = true;
            a.PaidBuyIn = false;
            a.SeatedNow = false;

            // Return remaining liquid Monopoly cash (no profit bonus on early voluntary exit!)
            DispatchChips(a.PlayerId, a.Name, cashOut, netVsBuyIn, CasinoLocalization.Loc("$cas_mono_left_reason"));

            int remainingHumans = CountActiveHumans();
            if (remainingHumans <= 0)
            {
                // Solo player (or last human) exited -> match ends immediately and resets to initial state!
                ResetToFreshLobby();
                SyncTableSeatsFromActors();
                BroadcastState();
                return;
            }
            if (ActiveBotsAtMatchStart == 0 && remainingHumans == 1)
            {
                ResetSingleHumanActor(a, slot);
                FinishMatchPvPLastHumanStanding();
                SyncTableSeatsFromActors();
                BroadcastState();
                return;
            }

            // 2+ players were in the match -> all properties owned by the leaving player go straight to automatic Auction!
            List<int> freedTiles = new List<int>();
            for (int t = 0; t < 40; t++)
            {
                if (Board[t].Owner == slot)
                {
                    Board[t].Owner = -1;
                    Board[t].Houses = 0;
                    Board[t].Mortgaged = false;
                    freedTiles.Add(t);
                }
            }

            if (PendingTrade.Active && (PendingTrade.FromActor == slot || PendingTrade.ToActor == slot))
            {
                PendingTrade.Clear();
            }

            StatusBanner = CasinoLocalization.LocFmt("$cas_mono_player_left_auc", a.Name, freedTiles.Count);

            int nextTurnAfter = (TurnActor == slot) ? FindNextActiveActorAfter(slot) : TurnActor;
            for (int i = 0; i < freedTiles.Count; i++)
            {
                m_auctionQueue.Add(freedTiles[i]);
            }

            ResetSingleHumanActor(a, slot);
            SyncTableSeatsFromActors();

            if (Step == MonoTurnStep.Auction)
            {
                AuctionPassedMask |= (1 << slot);
                CheckOwnerAuctionComplete();
            }
            else if (m_auctionQueue.Count > 0)
            {
                int firstTile = m_auctionQueue[0];
                m_auctionQueue.RemoveAt(0);
                m_resumeTurnAfterAuction = nextTurnAfter;
                m_auctionFromTurnLanding = false;
                BeginOwnerAuctionForTile(firstTile);
            }
            else if (TurnActor == slot)
            {
                TurnActor = nextTurnAfter;
                PrepareStartOfTurnOwner(TurnActor);
            }

            BroadcastState();
        }

        private void ExecuteOwnerBankruptcy(int slot, int creditorSlot)
        {
            MonoActorState victim = Actors[slot];
            if (victim.Bankrupt) return;

            victim.Bankrupt = true;
            victim.InJail = false;
            DebtAmount = 0;
            DebtCreditor = -1;

            if (!victim.IsBot)
            {
                // Human player lost their BuyInChips to the Casino!
                DispatchChips(victim.PlayerId, victim.Name, 0, -BuyInChips, CasinoLocalization.Loc("$cas_mono_bankrupt_reason"));
            }

            if (creditorSlot >= 0 && creditorSlot < TotalActors && Actors[creditorSlot].InMatch && !Actors[creditorSlot].Bankrupt)
            {
                // Transfer remaining cash, Jail cards & properties directly to creditor!
                Actors[creditorSlot].Cash += Mathf.Max(0, victim.Cash);
                Actors[creditorSlot].JailFreeCards += victim.JailFreeCards;
                victim.Cash = 0;
                victim.JailFreeCards = 0;

                for (int t = 0; t < 40; t++)
                {
                    if (Board[t].Owner == slot)
                    {
                        if (Board[t].Houses > 0)
                        {
                            // Hasbro rule: houses return to bank at 50% cash to creditor
                            Actors[creditorSlot].Cash += Board[t].Houses * Mathf.Max(1, Scale(CasinoMonopolyData.Tiles[t].BaseHouseCost) / 2);
                            Board[t].Houses = 0;
                        }
                        Board[t].Owner = creditorSlot;
                    }
                }
                StatusBanner = CasinoLocalization.LocFmt("$cas_mono_bankrupt_to_actor", victim.Name, Actors[creditorSlot].Name);
            }
            else
            {
                // Bankrupted to Bank (Tax / Card) -> properties return unowned & queue for Auction!
                victim.Cash = 0;
                victim.JailFreeCards = 0;
                for (int t = 0; t < 40; t++)
                {
                    if (Board[t].Owner == slot)
                    {
                        Board[t].Owner = -1;
                        Board[t].Houses = 0;
                        Board[t].Mortgaged = false;
                        m_auctionQueue.Add(t);
                    }
                }
                StatusBanner = CasinoLocalization.LocFmt("$cas_mono_bankrupt_to_bank", victim.Name);
            }

            if (ActiveBotsAtMatchStart > 0)
            {
                // VICTORY CHECK 1: Are ALL enabled AI Bots now Bankrupt?!
                bool allEnabledBotsBankrupt =
                    (!Actors[DealerSlot].InMatch || Actors[DealerSlot].Bankrupt) &&
                    (!Actors[BotSlot].InMatch || Actors[BotSlot].Bankrupt);
                if (allEnabledBotsBankrupt)
                {
                    FinishMatchPlayersWonBotsBankrupt();
                    return;
                }

                // VICTORY CHECK 2: Are ALL human players now Bankrupt?
                if (CountActiveHumans() <= 0)
                {
                    m_auctionQueue.Clear();
                    Stage = MonoMatchStage.VictorySummary;
                    m_victoryResetTimer = 6.5f;
                    StatusBanner = (ActiveBotsAtMatchStart == 1)
                        ? "ПОРАЖЕНИЕ! ИИ обанкротил всех игроков за столом."
                        : CasinoLocalization.Loc("$cas_mono_bots_won_banner");
                    if (m_table != null) m_table.Phase = TablePhase.ShowdownResult;
                    return;
                }
            }
            else
            {
                // Pure PvP (0 AI bots): Last standing human wins the entire PvP escrow pot!
                if (CountActiveHumans() <= 1)
                {
                    FinishMatchPvPLastHumanStanding();
                    return;
                }
            }

            // Match continues! Run any queued bank-foreclosure auctions, then advance turn.
            int nextActor = FindNextActiveActorAfter(slot);
            if (m_auctionQueue.Count > 0)
            {
                int firstTile = m_auctionQueue[0];
                m_auctionQueue.RemoveAt(0);
                m_resumeTurnAfterAuction = nextActor;
                m_auctionFromTurnLanding = false;
                BeginOwnerAuctionForTile(firstTile);
            }
            else
            {
                TurnActor = nextActor;
                PrepareStartOfTurnOwner(TurnActor);
            }
        }

        private void FinishMatchPlayersWonBotsBankrupt()
        {
            m_auctionQueue.Clear();
            Stage = MonoMatchStage.VictorySummary;
            m_victoryResetTimer = 7.5f;
            if (m_table != null) m_table.Phase = TablePhase.ShowdownResult;

            float mult = (ActiveBotsAtMatchStart >= 2) ? 1.5f : 1.25f;
            string multLabel = (ActiveBotsAtMatchStart >= 2) ? "1.5" : "1.25";
            StringBuilder winnersSummary = new StringBuilder();
            for (int i = 0; i < MaxHumanSeats; i++)
            {
                MonoActorState h = Actors[i];
                if (!h.InMatch || h.Bankrupt || h.LeftMatch) continue;

                int assetWorth = ComputeActorFullAssetValue(i);
                int totalWorth = h.Cash + assetWorth;
                int earnedProfit = Mathf.Max(0, totalWorth - BuyInChips);
                int bonusProfit = Mathf.RoundToInt(earnedProfit * mult);
                int finalPayout = (earnedProfit > 0) ? (BuyInChips + bonusProfit) : Mathf.Max(BuyInChips, totalWorth);
                int netLedger = finalPayout - BuyInChips;

                h.LastNetPayout = finalPayout;
                string winBanner = (ActiveBotsAtMatchStart >= 2)
                    ? CasinoLocalization.LocFmt("$cas_mono_x5_win_announce", h.Name, finalPayout)
                    : string.Format("ПОБЕДА В МОНОПОЛИИ (x{0})! {1} получает {2:N0} фишек!", multLabel, h.Name, finalPayout);
                DispatchChips(h.PlayerId, h.Name, finalPayout, netLedger, winBanner);

                if (winnersSummary.Length > 0) winnersSummary.Append("  •  ");
                winnersSummary.AppendFormat("{0}: +{1:N0} (кошелёк {2:N0} + улицы/дома {3:N0}, x{4}!)",
                    h.Name, finalPayout, h.Cash, assetWorth, multLabel);
            }

            StatusBanner = (ActiveBotsAtMatchStart >= 2)
                ? CasinoLocalization.LocFmt("$cas_mono_players_won_x5", winnersSummary.ToString())
                : string.Format("ПОБЕДА ИГРОКОВ (бонус x{0})!  {1}", multLabel, winnersSummary.ToString());
        }

        private void FinishMatchPvPLastHumanStanding()
        {
            m_auctionQueue.Clear();
            Stage = MonoMatchStage.VictorySummary;
            m_victoryResetTimer = 7.5f;
            if (m_table != null) m_table.Phase = TablePhase.ShowdownResult;

            for (int i = 0; i < MaxHumanSeats; i++)
            {
                MonoActorState h = Actors[i];
                if (!h.InMatch || h.Bankrupt || h.LeftMatch) continue;

                int finalPayout = Mathf.Max(0, m_pvpEscrowPool);
                m_pvpEscrowPool = 0;
                int netLedger = finalPayout - BuyInChips;
                h.LastNetPayout = finalPayout;
                string winBanner = string.Format("ПОБЕДА В МОНОПОЛИИ (PvP)! {0} забирает весь банк ({1:N0} фишек)!", h.Name, finalPayout);
                DispatchChips(h.PlayerId, h.Name, finalPayout, netLedger, winBanner);
                StatusBanner = winBanner;
                return;
            }

            StatusBanner = "Партия Монополии завершена.";
        }

        public void ResetToFreshLobby()
        {
            Stage = MonoMatchStage.Lobby;
            Step = MonoTurnStep.WaitingForRoll;
            IsPaused = false;
            PausedByName = "";
            PendingTrade.Clear();
            m_auctionQueue.Clear();
            PendingTile = -1;
            RevisitedOwnedTile = -1;
            BuiltOnCurrentVisit = false;
            AuctionTile = -1;
            AuctionStartPrice = 0;
            AuctionSellerSlot = -1;
            DebtAmount = 0;
            DebtCreditor = -1;
            CardPopupTitle = "";
            CardPopupBody = "";
            m_stepTimer = -1f;
            m_aiThinkTimer = -1f;
            m_victoryResetTimer = -1f;
            m_endTurnTimer = -1f;
            EndTurnSecondsLeft = -1;
            m_turnOwnerInTradeModal = false;
            m_remainingMoveSteps = 0;

            for (int t = 0; t < 40; t++)
            {
                Board[t].Owner = -1;
                Board[t].Houses = 0;
                Board[t].Mortgaged = false;
            }

            for (int i = 0; i < MaxHumanSeats; i++)
            {
                bool keepSeated = Actors[i].SeatedNow && Actors[i].PlayerId != 0L;
                long pid = Actors[i].PlayerId;
                string pname = Actors[i].Name;
                ResetSingleHumanActor(Actors[i], i);
                if (keepSeated)
                {
                    Actors[i].PlayerId = pid;
                    Actors[i].Name = pname;
                    Actors[i].SeatedNow = true;
                }
            }

            for (int b = DealerSlot; b <= BotSlot; b++)
            {
                Actors[b].InMatch = false;
                Actors[b].Bankrupt = false;
                Actors[b].Cash = 0;
                Actors[b].Tile = 0;
                Actors[b].InJail = false;
                Actors[b].JailTurns = 0;
                Actors[b].JailFreeCards = 0;
            }

            StatusBanner = CasinoLocalization.LocFmt("$cas_mono_lobby_prompt", BuyInChips);
            if (m_table != null)
            {
                m_table.Phase = TablePhase.WaitingForBets;
            }
            SyncTableSeatsFromActors();
        }

        private static void ResetSingleHumanActor(MonoActorState a, int slot)
        {
            a.Slot = slot;
            a.IsBot = false;
            a.PlayerId = 0L;
            a.Name = "";
            a.SeatedNow = false;
            a.PaidBuyIn = false;
            a.InMatch = false;
            a.Bankrupt = false;
            a.LeftMatch = false;
            a.Cash = 0;
            a.Tile = 0;
            a.InJail = false;
            a.JailTurns = 0;
            a.JailFreeCards = 0;
            a.DoublesStreak = 0;
            a.LastNetPayout = 0;
        }

        // ====================================================================
        // TURN DICE MOVEMENT, TILE RESOLUTION & CARD DECKS
        // ====================================================================
        private void BeginOwnerDiceRoll(int slot)
        {
            Die1 = CasinoCardEngine.NextInt(1, 7);
            Die2 = CasinoCardEngine.NextInt(1, 7);
            RollSeqId++;
            RevisitedOwnedTile = -1;
            BuiltOnCurrentVisit = false;
            m_pendingRentOverrideMode = 0;
            m_endTurnTimer = -1f;
            EndTurnSecondsLeft = -1;
            Step = MonoTurnStep.DiceRolling;
            m_stepTimer = 1.62f; // 1.25s 3D dice tumble + 0.37s pause to clearly read rolled pips!
            StatusBanner = CasinoLocalization.LocFmt("$cas_mono_rolling_banner", Actors[slot].Name);
            BroadcastState();
        }

        private void FinishOwnerDiceMoveAndResolveLanding()
        {
            MonoActorState a = Actors[TurnActor];
            bool isDoubles = (Die1 == Die2);
            int sum = Die1 + Die2;

            if (a.InJail)
            {
                RolledExtraTurn = false;
                a.DoublesStreak = 0;
                if (isDoubles)
                {
                    a.InJail = false;
                    a.JailTurns = 0;
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_jail_double_escape", a.Name, Die1, Die2);
                    MoveActorForwardAndResolve(TurnActor, sum, true);
                }
                else
                {
                    a.JailTurns++;
                    if (a.JailTurns >= 3)
                    {
                        int fine = Scale(50);
                        a.InJail = false;
                        a.JailTurns = 0;
                        if (a.Cash >= fine)
                        {
                            a.Cash -= fine;
                            MoveActorForwardAndResolve(TurnActor, sum, true);
                        }
                        else
                        {
                            // Charge fine after movement or trigger debt
                            a.Tile = (a.Tile + sum) % 40;
                            ChargeActorOrSettleDebt(TurnActor, fine, -1, CasinoLocalization.Loc("$cas_mono_jail_fine_lbl"));
                        }
                    }
                    else
                    {
                        StatusBanner = CasinoLocalization.LocFmt("$cas_mono_jail_stay", a.Name, Die1, Die2, a.JailTurns);
                        EnterReadyToEndTurnState();
                    }
                }
                BroadcastState();
                return;
            }

            if (isDoubles)
            {
                a.DoublesStreak++;
                if (a.DoublesStreak >= 3)
                {
                    // 3 consecutive doubles -> Straight to Jail!
                    SendActorToJail(TurnActor);
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_three_doubles_jail", a.Name);
                    EnterReadyToEndTurnState();
                    BroadcastState();
                    return;
                }
                RolledExtraTurn = true;
            }
            else
            {
                a.DoublesStreak = 0;
                RolledExtraTurn = false;
            }

            MoveActorForwardAndResolve(TurnActor, sum, true);
            BroadcastState();
        }

        private void MoveActorForwardAndResolve(int slot, int steps, bool collectStartSalary)
        {
            RevisitedOwnedTile = -1;
            BuiltOnCurrentVisit = false;
            if (steps <= 0)
            {
                ResolveLandedTile(slot, Actors[slot].Tile, "");
                return;
            }

            m_movingActorSlot = slot;
            m_remainingMoveSteps = steps;
            m_moveCollectStart = collectStartSalary;
            m_movePassStartNote = "";
            m_currentHopInterval = (steps > 12) ? 0.19f : PawnHopInterval;
            m_endTurnTimer = -1f;
            EndTurnSecondsLeft = -1;
            Step = MonoTurnStep.PawnMoving;
            m_stepTimer = 0.08f; // Immediate first hop right after dice pause!
        }

        private void StepOwnerPawnHop()
        {
            if (m_movingActorSlot < 0 || m_movingActorSlot >= TotalActors)
            {
                m_stepTimer = -1f;
                EnterReadyToEndTurnState();
                BroadcastState();
                return;
            }

            MonoActorState a = Actors[m_movingActorSlot];
            if (m_remainingMoveSteps > 0)
            {
                m_remainingMoveSteps--;
                a.Tile = (a.Tile + 1) % 40;
                if (m_moveCollectStart && a.Tile == 0)
                {
                    int salary = Scale(200);
                    a.Cash += salary;
                    m_movePassStartNote = " (+" + salary + " СТАРТ!)";
                }

                StatusBanner = string.Format("{0} [{1}+{2}] → {3}{4}",
                    a.Name, Die1, Die2, CasinoMonopolyData.Tiles[a.Tile].NameRu, m_movePassStartNote);

                // After the final hop lands on the destination square, wait 0.34s for the jump arc to settle before resolving!
                m_stepTimer = (m_remainingMoveSteps > 0) ? m_currentHopInterval : 0.34f;
                BroadcastState();
                return;
            }

            m_stepTimer = -1f;
            ResolveLandedTile(m_movingActorSlot, a.Tile, m_movePassStartNote);
            BroadcastState();
        }

        private void ResolveLandedTile(int slot, int tileIdx, string prefixNote)
        {
            MonoActorState a = Actors[slot];
            MonoTileDef def = CasinoMonopolyData.Tiles[tileIdx];
            MonoTileRuntime rt = Board[tileIdx];

            switch (def.Kind)
            {
                case MonoTileKind.Start:
                case MonoTileKind.Jail:
                case MonoTileKind.FreeParking:
                    StatusBanner = string.Format("{0} [{1}+{2}] → {3}{4}", a.Name, Die1, Die2, def.NameRu, prefixNote);
                    FinishCurrentActionOrEndTurn();
                    break;

                case MonoTileKind.GoToJail:
                    SendActorToJail(slot);
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_landed_go_to_jail", a.Name);
                    EnterReadyToEndTurnState();
                    break;

                case MonoTileKind.Tax:
                    int tax = Scale(def.BasePrice);
                    StatusBanner = string.Format("{0} → {1} (-{2}){3}", a.Name, def.NameRu, tax, prefixNote);
                    ChargeActorOrSettleDebt(slot, tax, -1, def.NameRu);
                    break;

                case MonoTileKind.Chance:
                    ExecuteDrawnDeckCard(slot, true);
                    break;

                case MonoTileKind.CommunityChest:
                    ExecuteDrawnDeckCard(slot, false);
                    break;

                case MonoTileKind.Street:
                case MonoTileKind.Railroad:
                case MonoTileKind.Utility:
                    if (rt.Owner < 0)
                    {
                        PendingTile = tileIdx;
                        Step = MonoTurnStep.BuyOrAuctionDecision;
                        StatusBanner = CasinoLocalization.LocFmt("$cas_mono_unowned_prompt",
                            a.Name, def.NameRu, Scale(def.BasePrice)) + prefixNote;
                        if (a.IsBot) m_aiThinkTimer = BotActionThinkSeconds;
                    }
                    else if (rt.Owner == slot || rt.Mortgaged)
                    {
                        if (rt.Owner == slot && def.Kind == MonoTileKind.Street)
                        {
                            RevisitedOwnedTile = tileIdx;
                            BuiltOnCurrentVisit = false;
                        }
                        StatusBanner = string.Format("{0} → {1}{2}", a.Name, def.NameRu, prefixNote);
                        m_pendingRentOverrideMode = 0;
                        FinishCurrentActionOrEndTurn();
                        if (!a.IsBot && rt.Owner == slot && CanBuildHouseOnTile(slot, tileIdx))
                        {
                            StatusBanner = string.Format("{0} → {1}{2}  •  Можно построить +1 {3}!",
                                a.Name, def.NameRu, prefixNote, rt.Houses == 4 ? "ОТЕЛЬ ★" : "дом");
                        }
                    }
                    else
                    {
                        int rent = CalculateCurrentRent(tileIdx, Die1 + Die2, m_pendingRentOverrideMode);
                        m_pendingRentOverrideMode = 0;
                        StatusBanner = CasinoLocalization.LocFmt("$cas_mono_rent_banner",
                            a.Name, Actors[rt.Owner].Name, rent, def.NameRu) + prefixNote;
                        ChargeActorOrSettleDebt(slot, rent, rt.Owner, def.NameRu);
                    }
                    break;
            }
        }

        private void ExecuteDrawnDeckCard(int slot, bool isChance)
        {
            List<int> deck = isChance ? m_chanceDeck : m_chestDeck;
            if (deck.Count == 0) RebuildShuffledDeck(deck, 16);
            int cardIdx = deck[deck.Count - 1];
            deck.RemoveAt(deck.Count - 1);

            MonoDeckCardDef card = isChance ? CasinoMonopolyData.ChanceCards[cardIdx] : CasinoMonopolyData.ChestCards[cardIdx];
            MonoActorState a = Actors[slot];

            CardPopupIsChance = isChance;
            CardPopupTitle = card.TitleRu;
            CardPopupSeqId++;

            switch (card.Effect)
            {
                case MonoCardEffectKind.GiveCash:
                {
                    int amt = Scale(card.ParamA);
                    a.Cash += amt;
                    CardPopupBody = card.TextRu + " (+" + amt + ")";
                    StatusBanner = a.Name + " — " + card.TitleRu + " (+" + amt + ")";
                    FinishCurrentActionOrEndTurn();
                    break;
                }
                case MonoCardEffectKind.PayBank:
                {
                    int amt = Scale(card.ParamA);
                    CardPopupBody = card.TextRu + " (-" + amt + ")";
                    StatusBanner = a.Name + " — " + card.TitleRu + " (-" + amt + ")";
                    ChargeActorOrSettleDebt(slot, amt, -1, card.TitleRu);
                    break;
                }
                case MonoCardEffectKind.MoveToTile:
                {
                    int dst = Mathf.Clamp(card.ParamA, 0, 39);
                    int steps = (dst - a.Tile + 40) % 40;
                    if (steps == 0 && dst == 0) steps = 40;
                    CardPopupBody = card.TextRu;
                    MoveActorForwardAndResolve(slot, steps, true);
                    break;
                }
                case MonoCardEffectKind.MoveBackSteps:
                {
                    CardPopupBody = card.TextRu;
                    RevisitedOwnedTile = -1;
                    BuiltOnCurrentVisit = false;
                    a.Tile = ((a.Tile - card.ParamA) % 40 + 40) % 40;
                    ResolveLandedTile(slot, a.Tile, "");
                    break;
                }
                case MonoCardEffectKind.GoToJail:
                {
                    CardPopupBody = card.TextRu;
                    SendActorToJail(slot);
                    StatusBanner = a.Name + " — " + card.TitleRu;
                    EnterReadyToEndTurnState();
                    break;
                }
                case MonoCardEffectKind.GetOutOfJailCard:
                {
                    a.JailFreeCards++;
                    CardPopupBody = card.TextRu;
                    StatusBanner = a.Name + " — " + card.TitleRu;
                    FinishCurrentActionOrEndTurn();
                    break;
                }
                case MonoCardEffectKind.StreetRepairs:
                {
                    int perHouse = Scale(card.ParamA);
                    int perHotel = Scale(card.ParamB);
                    int houses = 0, hotels = 0;
                    for (int t = 0; t < 40; t++)
                    {
                        if (Board[t].Owner == slot)
                        {
                            if (Board[t].Houses == 5) hotels++;
                            else if (Board[t].Houses > 0) houses += Board[t].Houses;
                        }
                    }
                    int total = houses * perHouse + hotels * perHotel;
                    CardPopupBody = string.Format("{0} (-{1})", card.TextRu, total);
                    StatusBanner = a.Name + " — " + card.TitleRu + " (-" + total + ")";
                    if (total > 0) ChargeActorOrSettleDebt(slot, total, -1, card.TitleRu);
                    else FinishCurrentActionOrEndTurn();
                    break;
                }
                case MonoCardEffectKind.CollectFromEach:
                {
                    int per = Scale(card.ParamA);
                    int gained = 0;
                    for (int i = 0; i < TotalActors; i++)
                    {
                        if (i == slot || !Actors[i].InMatch || Actors[i].Bankrupt) continue;
                        int take = Mathf.Min(Actors[i].Cash, per);
                        Actors[i].Cash -= take;
                        gained += take;
                    }
                    a.Cash += gained;
                    CardPopupBody = card.TextRu + " (+" + gained + ")";
                    StatusBanner = a.Name + " — " + card.TitleRu + " (+" + gained + ")";
                    FinishCurrentActionOrEndTurn();
                    break;
                }
                case MonoCardEffectKind.PayEachPlayer:
                {
                    int per = Scale(card.ParamA);
                    int others = 0;
                    for (int i = 0; i < TotalActors; i++)
                        if (i != slot && Actors[i].InMatch && !Actors[i].Bankrupt) others++;
                    int total = per * others;
                    CardPopupBody = card.TextRu + " (-" + total + ")";
                    if (a.Cash >= total)
                    {
                        a.Cash -= total;
                        for (int i = 0; i < TotalActors; i++)
                            if (i != slot && Actors[i].InMatch && !Actors[i].Bankrupt) Actors[i].Cash += per;
                        FinishCurrentActionOrEndTurn();
                    }
                    else
                    {
                        ChargeActorOrSettleDebt(slot, total, -1, card.TitleRu);
                    }
                    break;
                }
                case MonoCardEffectKind.NearestRailroad2x:
                {
                    CardPopupBody = card.TextRu;
                    int dst = 5;
                    if (a.Tile >= 5 && a.Tile < 15) dst = 15;
                    else if (a.Tile >= 15 && a.Tile < 25) dst = 25;
                    else if (a.Tile >= 25 && a.Tile < 35) dst = 35;
                    int steps = (dst - a.Tile + 40) % 40;
                    m_pendingRentOverrideMode = 1;
                    MoveActorForwardAndResolve(slot, steps, true);
                    break;
                }
                case MonoCardEffectKind.NearestUtility10x:
                {
                    CardPopupBody = card.TextRu;
                    int dst = (a.Tile >= 12 && a.Tile < 28) ? 28 : 12;
                    int steps = (dst - a.Tile + 40) % 40;
                    m_pendingRentOverrideMode = 2;
                    MoveActorForwardAndResolve(slot, steps, true);
                    break;
                }
            }
        }

        private void ChargeActorOrSettleDebt(int debtorSlot, int amount, int creditorSlot, string reason)
        {
            if (amount <= 0)
            {
                FinishCurrentActionOrEndTurn();
                return;
            }

            MonoActorState debtor = Actors[debtorSlot];
            if (debtor.Cash >= amount)
            {
                debtor.Cash -= amount;
                if (creditorSlot >= 0 && creditorSlot < TotalActors && !Actors[creditorSlot].Bankrupt)
                {
                    Actors[creditorSlot].Cash += amount;
                }
                FinishCurrentActionOrEndTurn();
                return;
            }

            if (debtor.IsBot)
            {
                // AI automatically sells houses & mortgages least critical properties to survive!
                AutoLiquidateForBot(debtorSlot, amount);
                if (debtor.Cash >= amount)
                {
                    debtor.Cash -= amount;
                    if (creditorSlot >= 0 && creditorSlot < TotalActors && !Actors[creditorSlot].Bankrupt)
                    {
                        Actors[creditorSlot].Cash += amount;
                    }
                    FinishCurrentActionOrEndTurn();
                }
                else
                {
                    ExecuteOwnerBankruptcy(debtorSlot, creditorSlot);
                }
                return;
            }

            // Human player: if they own houses or unmortgaged properties that could cover the debt, let them choose what to sell/mortgage!
            int maxPossible = debtor.Cash + ComputeActorLiquidationValue(debtorSlot);
            if (maxPossible < amount)
            {
                ExecuteOwnerBankruptcy(debtorSlot, creditorSlot);
                return;
            }

            DebtAmount = amount;
            DebtCreditor = creditorSlot;
            Step = MonoTurnStep.DebtSettlement;
            StatusBanner = CasinoLocalization.LocFmt("$cas_mono_debt_prompt", debtor.Name, amount, reason);
        }

        private void SendActorToJail(int slot)
        {
            Actors[slot].Tile = 10;
            Actors[slot].InJail = true;
            Actors[slot].JailTurns = 0;
            Actors[slot].DoublesStreak = 0;
            RolledExtraTurn = false;
            RevisitedOwnedTile = -1;
            BuiltOnCurrentVisit = false;
        }

        private void RefreshHumanEndTurnTimer()
        {
            if (Step == MonoTurnStep.ReadyToEndTurn && TurnActor >= 0 && TurnActor < MaxHumanSeats && !Actors[TurnActor].IsBot)
            {
                m_endTurnTimer = EndTurnTimeoutSeconds;
                EndTurnSecondsLeft = Mathf.CeilToInt(EndTurnTimeoutSeconds);
            }
        }

        private void EnterReadyToEndTurnState()
        {
            Step = MonoTurnStep.ReadyToEndTurn;
            m_turnOwnerInTradeModal = false;
            if (Actors[TurnActor].IsBot)
            {
                m_endTurnTimer = -1f;
                EndTurnSecondsLeft = -1;
                m_aiThinkTimer = BotActionThinkSeconds;
            }
            else
            {
                m_endTurnTimer = EndTurnTimeoutSeconds;
                EndTurnSecondsLeft = Mathf.CeilToInt(EndTurnTimeoutSeconds);
            }
        }

        private void FinishCurrentActionOrEndTurn()
        {
            if (RolledExtraTurn && !Actors[TurnActor].InJail && !Actors[TurnActor].Bankrupt)
            {
                RolledExtraTurn = false;
                m_endTurnTimer = -1f;
                EndTurnSecondsLeft = -1;
                Step = MonoTurnStep.WaitingForRoll;
                if (Actors[TurnActor].IsBot) m_aiThinkTimer = BotActionThinkSeconds;
            }
            else
            {
                EnterReadyToEndTurnState();
            }
        }

        private void AdvanceToNextTurnOwner()
        {
            TurnActor = FindNextActiveActorAfter(TurnActor);
            PrepareStartOfTurnOwner(TurnActor);
        }

        private void PrepareStartOfTurnOwner(int slot)
        {
            TurnActor = slot;
            RolledExtraTurn = false;
            PendingTile = -1;
            RevisitedOwnedTile = -1;
            BuiltOnCurrentVisit = false;
            DebtAmount = 0;
            DebtCreditor = -1;
            m_endTurnTimer = -1f;
            EndTurnSecondsLeft = -1;
            m_turnOwnerInTradeModal = false;
            Step = MonoTurnStep.WaitingForRoll;
            StatusBanner = CasinoLocalization.LocFmt("$cas_turn_fmt", Actors[slot].Name);
            if (Actors[slot].IsBot)
            {
                m_aiThinkTimer = BotActionThinkSeconds;
            }
        }

        private int FindNextActiveActorAfter(int current)
        {
            for (int step = 1; step <= TotalActors; step++)
            {
                int cand = (current + step) % TotalActors;
                if (Actors[cand].InMatch && !Actors[cand].Bankrupt && !Actors[cand].LeftMatch)
                {
                    return cand;
                }
            }
            return 0;
        }

        // ====================================================================
        // LIVE AUCTION ENGINE (DECLINED STREETS & PLAYER-EXIT FORECLOSURES)
        // ====================================================================
        private void StartOwnerSingleOrQueuedAuction(int tileIdx, bool fromTurnLanding, int resumeActor)
        {
            m_auctionFromTurnLanding = fromTurnLanding;
            m_resumeTurnAfterAuction = resumeActor;
            BeginOwnerAuctionForTile(tileIdx, fromTurnLanding ? resumeActor : -1);
        }

        private void BeginOwnerAuctionForTile(int tileIdx, int sellerSlot = -1)
        {
            AuctionTile = tileIdx;
            AuctionSellerSlot = sellerSlot;
            int nomPrice = Scale(CasinoMonopolyData.Tiles[tileIdx].BasePrice);
            AuctionStartPrice = (sellerSlot >= 0)
                ? Mathf.Max(Scale(10), Mathf.RoundToInt(nomPrice * 1.5f))
                : Scale(10);
            AuctionHighBid = 0;
            AuctionHighBidder = -1;
            AuctionPassedMask = 0;

            if (sellerSlot >= 0 && sellerSlot < TotalActors)
            {
                // The player who put the street up for +50% auction acts as the seller receiving the proceeds!
                AuctionPassedMask |= (1 << sellerSlot);
            }

            for (int i = 0; i < TotalActors; i++)
            {
                if (!Actors[i].InMatch || Actors[i].Bankrupt || Actors[i].LeftMatch || Actors[i].Cash < AuctionStartPrice)
                {
                    AuctionPassedMask |= (1 << i);
                }
            }

            Step = MonoTurnStep.Auction;
            m_auctionAiTimer = 1.45f;
            if (sellerSlot >= 0 && sellerSlot < TotalActors)
            {
                StatusBanner = string.Format("{0} выставил «{1}» на АУКЦИОН (+50%): старт от {2:N0} фишек!",
                    Actors[sellerSlot].Name, CasinoMonopolyData.Tiles[tileIdx].NameRu, AuctionStartPrice);
            }
            else
            {
                StatusBanner = CasinoLocalization.LocFmt("$cas_mono_auc_start_banner",
                    CasinoMonopolyData.Tiles[tileIdx].NameRu, AuctionStartPrice);
            }
            CheckOwnerAuctionComplete();
        }

        private void TickOwnerAuctionAi()
        {
            if (Step != MonoTurnStep.Auction || AuctionTile < 0) return;

            // Let living bots (Дилер = 4, «Бот» = 5) bid or pass competitively
            for (int b = DealerSlot; b <= BotSlot; b++)
            {
                if ((AuctionPassedMask & (1 << b)) != 0) continue;
                if (AuctionHighBidder == b) continue;

                int maxWillPay = EvaluateBotMaxAuctionBid(b, AuctionTile);
                int nextBid = (AuctionHighBid <= 0)
                    ? Mathf.Max(Scale(10), AuctionStartPrice)
                    : (AuctionHighBid + Scale((b == DealerSlot) ? 20 : 10));

                if (nextBid <= maxWillPay && Actors[b].Cash >= nextBid)
                {
                    AuctionHighBid = nextBid;
                    AuctionHighBidder = b;
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_auc_bid_banner",
                        Actors[b].Name, nextBid, CasinoMonopolyData.Tiles[AuctionTile].NameRu);
                    CheckOwnerAuctionComplete();
                    BroadcastState();
                    return;
                }
                else
                {
                    AuctionPassedMask |= (1 << b);
                }
            }

            CheckOwnerAuctionComplete();
            BroadcastState();
        }

        private void CheckOwnerAuctionComplete()
        {
            if (Step != MonoTurnStep.Auction) return;

            int activeBidders = 0;
            int lastStanding = -1;
            for (int i = 0; i < TotalActors; i++)
            {
                if ((AuctionPassedMask & (1 << i)) == 0)
                {
                    activeBidders++;
                    lastStanding = i;
                }
            }

            bool finished = (activeBidders == 0) || (activeBidders == 1 && AuctionHighBidder == lastStanding && AuctionHighBid > 0);
            if (!finished) return;

            int minReq = Mathf.Max(Scale(10), AuctionStartPrice);
            if (AuctionHighBidder >= 0 && AuctionHighBid >= minReq && Actors[AuctionHighBidder].Cash >= AuctionHighBid)
            {
                Actors[AuctionHighBidder].Cash -= AuctionHighBid;
                Board[AuctionTile].Owner = AuctionHighBidder;
                Board[AuctionTile].Houses = 0;
                Board[AuctionTile].Mortgaged = false;

                if (AuctionSellerSlot >= 0 && AuctionSellerSlot < TotalActors &&
                    Actors[AuctionSellerSlot].InMatch && !Actors[AuctionSellerSlot].Bankrupt)
                {
                    Actors[AuctionSellerSlot].Cash += AuctionHighBid;
                    StatusBanner = string.Format("{0} купил «{1}» на аукционе за {2:N0} (выручка +{2:N0} → {3})!",
                        Actors[AuctionHighBidder].Name, CasinoMonopolyData.Tiles[AuctionTile].NameRu,
                        AuctionHighBid, Actors[AuctionSellerSlot].Name);
                }
                else
                {
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_auc_won_banner",
                        Actors[AuctionHighBidder].Name, CasinoMonopolyData.Tiles[AuctionTile].NameRu, AuctionHighBid);
                }
            }
            else
            {
                StatusBanner = string.Format("Аукцион «{0}» (старт {1:N0}): все спасовали, поле осталось свободным.",
                    CasinoMonopolyData.Tiles[AuctionTile].NameRu, minReq);
            }

            AuctionTile = -1;
            AuctionStartPrice = 0;
            AuctionSellerSlot = -1;

            if (m_auctionQueue.Count > 0)
            {
                int nextTile = m_auctionQueue[0];
                m_auctionQueue.RemoveAt(0);
                BeginOwnerAuctionForTile(nextTile);
                return;
            }

            if (m_auctionFromTurnLanding)
            {
                m_auctionFromTurnLanding = false;
                FinishCurrentActionOrEndTurn();
            }
            else
            {
                TurnActor = (m_resumeTurnAfterAuction >= 0 && Actors[m_resumeTurnAfterAuction].InMatch && !Actors[m_resumeTurnAfterAuction].Bankrupt)
                    ? m_resumeTurnAfterAuction
                    : FindNextActiveActorAfter(TurnActor);
                PrepareStartOfTurnOwner(TurnActor);
            }
        }

        // ====================================================================
        // TRADING («⇄ СДЕЛКА») WITH PLAYERS, ДИЛЕР & «БОТ» (MULTI-STREET MASKS)
        // ====================================================================
        private void HandleOwnerProposeTradeMask(int fromSlot, int toSlot, long offerMask, int offerCash, long reqMask, int reqCash)
        {
            if (toSlot < 0 || toSlot >= TotalActors || toSlot == fromSlot) return;
            if (!Actors[toSlot].InMatch || Actors[toSlot].Bankrupt) return;

            offerCash = Mathf.Clamp(offerCash, 0, Actors[fromSlot].Cash);
            reqCash = Mathf.Clamp(reqCash, 0, Actors[toSlot].Cash);

            // Validate every offered and requested tile bit (must be owned by sender/target with no houses in its color group)
            long validOffer = 0L;
            long validReq = 0L;
            for (int t = 0; t < 40; t++)
            {
                long bit = 1L << t;
                MonoTileDef d = CasinoMonopolyData.Tiles[t];
                bool groupHasHouses = (d.Kind == MonoTileKind.Street && AnyHousesInGroup(d.ColorGroup));
                if ((offerMask & bit) != 0L)
                {
                    if (!d.IsBuyable || Board[t].Owner != fromSlot || groupHasHouses) return;
                    validOffer |= bit;
                }
                if ((reqMask & bit) != 0L)
                {
                    if (!d.IsBuyable || Board[t].Owner != toSlot || groupHasHouses) return;
                    validReq |= bit;
                }
            }

            // Require at least one property involved AND neither side completely empty (supports buying/selling for chips OR swaps)
            if (validOffer == 0L && validReq == 0L) return;
            if (validOffer == 0L && offerCash <= 0) return;
            if (validReq == 0L && reqCash <= 0) return;

            PendingTrade.Active = true;
            PendingTrade.FromActor = fromSlot;
            PendingTrade.ToActor = toSlot;
            PendingTrade.OfferMask = validOffer;
            PendingTrade.RequestMask = validReq;
            PendingTrade.OfferTile = FirstTileInMask(validOffer);
            PendingTrade.OfferCash = offerCash;
            PendingTrade.RequestTile = FirstTileInMask(validReq);
            PendingTrade.RequestCash = reqCash;

            if (Actors[toSlot].IsBot)
            {
                bool botAccepts = EvaluateBotTradeAcceptance(toSlot, PendingTrade);
                if (botAccepts)
                {
                    ExecutePendingTrade();
                }
                else
                {
                    PendingTrade.Clear();
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_trade_declined", Actors[toSlot].Name);
                }
            }
            else
            {
                StatusBanner = CasinoLocalization.LocFmt("$cas_mono_trade_sent", Actors[fromSlot].Name, Actors[toSlot].Name);
            }
            BroadcastState();
        }

        private void ExecutePendingTrade()
        {
            if (!PendingTrade.Active) return;
            int a = PendingTrade.FromActor;
            int b = PendingTrade.ToActor;
            if (a < 0 || b < 0 || a >= TotalActors || b >= TotalActors ||
                Actors[a].Cash < PendingTrade.OfferCash || Actors[b].Cash < PendingTrade.RequestCash)
            {
                PendingTrade.Clear();
                return;
            }

            long offMask = PendingTrade.OfferMask;
            if (offMask == 0L && PendingTrade.OfferTile >= 0 && PendingTrade.OfferTile < 40) offMask = 1L << PendingTrade.OfferTile;
            long reqMask = PendingTrade.RequestMask;
            if (reqMask == 0L && PendingTrade.RequestTile >= 0 && PendingTrade.RequestTile < 40) reqMask = 1L << PendingTrade.RequestTile;

            for (int t = 0; t < 40; t++)
            {
                long bit = 1L << t;
                MonoTileDef d = CasinoMonopolyData.Tiles[t];
                bool groupHasHouses = (d.Kind == MonoTileKind.Street && AnyHousesInGroup(d.ColorGroup));
                if ((offMask & bit) != 0L && (Board[t].Owner != a || groupHasHouses))
                {
                    PendingTrade.Clear();
                    return;
                }
                if ((reqMask & bit) != 0L && (Board[t].Owner != b || groupHasHouses))
                {
                    PendingTrade.Clear();
                    return;
                }
            }

            for (int t = 0; t < 40; t++)
            {
                long bit = 1L << t;
                if ((offMask & bit) != 0L) Board[t].Owner = b;
                if ((reqMask & bit) != 0L) Board[t].Owner = a;
            }

            Actors[a].Cash = Actors[a].Cash - PendingTrade.OfferCash + PendingTrade.RequestCash;
            Actors[b].Cash = Actors[b].Cash - PendingTrade.RequestCash + PendingTrade.OfferCash;
            PendingTrade.Clear();
            StatusBanner = CasinoLocalization.LocFmt("$cas_mono_trade_accepted", Actors[b].Name, Actors[a].Name);
        }

        private bool EvaluateBotTradeAcceptance(int botSlot, MonoPendingTrade tr)
        {
            // Never let a bot spend itself below a safe ~15% BuyIn rent cushion via trade!
            if (tr.RequestCash > 0 && (Actors[botSlot].Cash - tr.RequestCash) < Scale(220)) return false;

            long offMask = tr.OfferMask;
            if (offMask == 0L && tr.OfferTile >= 0 && tr.OfferTile < 40) offMask = 1L << tr.OfferTile;
            long reqMask = tr.RequestMask;
            if (reqMask == 0L && tr.RequestTile >= 0 && tr.RequestTile < 40) reqMask = 1L << tr.RequestTile;

            float botGains = tr.OfferCash;
            float botLoses = tr.RequestCash;
            for (int t = 0; t < 40; t++)
            {
                long bit = 1L << t;
                if ((offMask & bit) != 0L)
                {
                    botGains += EvaluateStrategicTileValueForActor(botSlot, t, true);
                }
                if ((reqMask & bit) != 0L)
                {
                    MonoTileDef reqDef = CasinoMonopolyData.Tiles[t];
                    float baseVal = EvaluateStrategicTileValueForActor(botSlot, t, false);
                    // If bot already owns the full color monopoly, demand a massive 2.2x premium!
                    if (reqDef.Kind == MonoTileKind.Street && OwnsFullColorGroup(botSlot, reqDef.ColorGroup))
                    {
                        baseVal *= 2.20f;
                    }
                    // If giving this street completes the human proposer's color monopoly, demand 1.45x!
                    if (reqDef.Kind == MonoTileKind.Street && WouldCompleteColorGroup(tr.FromActor, t))
                    {
                        baseVal *= 1.45f;
                    }
                    botLoses += baseVal;
                }
            }

            float requiredEdge = (botSlot == DealerSlot) ? 1.12f : 1.05f;
            return botGains >= (botLoses * requiredEdge);
        }

        // ====================================================================
        // SMART AI TURN & VALUATION FOR «ДИЛЕР» (4) & «БОТ» (5)
        // ====================================================================
        private void TickOwnerBotTurn(int botSlot)
        {
            MonoActorState bot = Actors[botSlot];
            if (!bot.InMatch || bot.Bankrupt)
            {
                AdvanceToNextTurnOwner();
                BroadcastState();
                return;
            }

            // Pre-action upkeep: unmortgage & build Houses/Hotels on completed color sets!
            PerformBotPropertyUpkeep(botSlot);

            if (Step == MonoTurnStep.WaitingForRoll)
            {
                if (bot.InJail)
                {
                    int unownedCount = CountUnownedBuyableTiles();
                    int fine = Scale(50);
                    if (unownedCount >= 7)
                    {
                        if (bot.JailFreeCards > 0)
                        {
                            bot.JailFreeCards--;
                            bot.InJail = false;
                            bot.JailTurns = 0;
                        }
                        else if (bot.Cash >= fine + Scale(200))
                        {
                            bot.Cash -= fine;
                            bot.InJail = false;
                            bot.JailTurns = 0;
                        }
                    }
                }
                BeginOwnerDiceRoll(botSlot);
                return;
            }

            if (Step == MonoTurnStep.BuyOrAuctionDecision && PendingTile >= 0)
            {
                MonoTileDef def = CasinoMonopolyData.Tiles[PendingTile];
                int price = Scale(def.BasePrice);
                bool completesSet = (def.Kind == MonoTileKind.Street && WouldCompleteColorGroup(botSlot, PendingTile));
                int reserve = completesSet ? 0 : Scale(botSlot == DealerSlot ? 90 : 50);

                if (bot.Cash >= price + reserve && Board[PendingTile].Owner < 0)
                {
                    bot.Cash -= price;
                    Board[PendingTile].Owner = botSlot;
                    Board[PendingTile].Houses = 0;
                    Board[PendingTile].Mortgaged = false;
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_bought_banner", bot.Name, def.NameRu, price);
                    PendingTile = -1;
                    FinishCurrentActionOrEndTurn();
                }
                else
                {
                    int tileToAuc = PendingTile;
                    PendingTile = -1;
                    StartOwnerSingleOrQueuedAuction(tileToAuc, true, botSlot);
                }
                BroadcastState();
                return;
            }

            if (Step == MonoTurnStep.ReadyToEndTurn)
            {
                PerformBotPropertyUpkeep(botSlot);
                AdvanceToNextTurnOwner();
                BroadcastState();
            }
        }

        private void PerformBotPropertyUpkeep(int botSlot)
        {
            MonoActorState bot = Actors[botSlot];
            int safetyCushion = Scale(botSlot == DealerSlot ? 220 : 160);

            // 1) Unmortgage properties if flush with cash
            for (int t = 0; t < 40; t++)
            {
                if (Board[t].Owner == botSlot && Board[t].Mortgaged)
                {
                    int delta;
                    if (CanToggleMortgage(botSlot, t, out delta) && (bot.Cash + delta) >= safetyCushion * 2)
                    {
                        Board[t].Mortgaged = false;
                        bot.Cash += delta;
                    }
                }
            }

            // 2) Revisit-only rule: Build at most +1 House / Hotel only when standing on a revisited street of a completed color set!
            if (RevisitedOwnedTile >= 0 && !BuiltOnCurrentVisit && CanBuildHouseOnTile(botSlot, RevisitedOwnedTile))
            {
                int cost = Scale(CasinoMonopolyData.Tiles[RevisitedOwnedTile].BaseHouseCost);
                if (bot.Cash - cost >= safetyCushion)
                {
                    bot.Cash -= cost;
                    Board[RevisitedOwnedTile].Houses++;
                    BuiltOnCurrentVisit = true;
                    StatusBanner = CasinoLocalization.LocFmt("$cas_mono_built_banner",
                        bot.Name, CasinoMonopolyData.Tiles[RevisitedOwnedTile].NameRu,
                        Board[RevisitedOwnedTile].Houses == 5 ? CasinoLocalization.Loc("$cas_mono_hotel") : Board[RevisitedOwnedTile].Houses.ToString());
                }
            }
        }

        private void AutoLiquidateForBot(int botSlot, int neededCash)
        {
            MonoActorState bot = Actors[botSlot];

            // 1) Mortgage single unimproved properties not part of a completed color set first
            for (int t = 0; t < 40 && bot.Cash < neededCash; t++)
            {
                MonoTileDef def = CasinoMonopolyData.Tiles[t];
                if (Board[t].Owner == botSlot && !Board[t].Mortgaged &&
                    (def.Kind != MonoTileKind.Street || !OwnsFullColorGroup(botSlot, def.ColorGroup)))
                {
                    int delta;
                    if (CanToggleMortgage(botSlot, t, out delta) && delta > 0)
                    {
                        Board[t].Mortgaged = true;
                        bot.Cash += delta;
                    }
                }
            }

            // 2) Sell houses evenly if still short
            for (int guard = 0; guard < 60 && bot.Cash < neededCash; guard++)
            {
                int bestTile = -1;
                for (int t = 0; t < 40; t++)
                {
                    if (CanSellHouseOnTile(botSlot, t)) { bestTile = t; break; }
                }
                if (bestTile < 0) break;
                Board[bestTile].Houses--;
                bot.Cash += Mathf.Max(1, Scale(CasinoMonopolyData.Tiles[bestTile].BaseHouseCost) / 2);
            }

            // 3) Mortgage remaining unmortgaged properties
            for (int t = 0; t < 40 && bot.Cash < neededCash; t++)
            {
                int delta;
                if (Board[t].Owner == botSlot && !Board[t].Mortgaged && CanToggleMortgage(botSlot, t, out delta) && delta > 0)
                {
                    Board[t].Mortgaged = true;
                    bot.Cash += delta;
                }
            }
        }

        private int EvaluateBotMaxAuctionBid(int botSlot, int tileIdx)
        {
            MonoActorState bot = Actors[botSlot];
            int maxSpendable = Mathf.Max(0, bot.Cash - Scale(110));
            if (maxSpendable < Scale(10)) return 0;

            float val = EvaluateStrategicTileValueForActor(botSlot, tileIdx, true);
            for (int i = 0; i < MaxHumanSeats; i++)
            {
                if (Actors[i].InMatch && !Actors[i].Bankrupt &&
                    CasinoMonopolyData.Tiles[tileIdx].Kind == MonoTileKind.Street &&
                    WouldCompleteColorGroup(i, tileIdx))
                {
                    val = Mathf.Max(val, Scale(CasinoMonopolyData.Tiles[tileIdx].BasePrice) * 1.72f);
                    break;
                }
            }

            // When flush with cash (>= 70% BuyIn), bots occasionally (~30%) pay the +50% auction price even for a fresh color group starter
            int deterministicRoll = ((RollSeqId * 37) + (botSlot * 53) + (tileIdx * 19)) % 100;
            if (bot.Cash >= (BuyInChips * 7 / 10) && deterministicRoll < 32)
            {
                val = Mathf.Max(val, Scale(CasinoMonopolyData.Tiles[tileIdx].BasePrice) * 1.56f);
            }

            return Mathf.Min(maxSpendable, Mathf.RoundToInt(val));
        }

        private float EvaluateStrategicTileValueForActor(int actorSlot, int tileIdx, bool acquiring)
        {
            MonoTileDef def = CasinoMonopolyData.Tiles[tileIdx];
            float val = Scale(def.BasePrice) * (Board[tileIdx].Mortgaged ? 0.55f : 1.05f);

            if (def.Kind == MonoTileKind.Street)
            {
                if (acquiring && WouldCompleteColorGroup(actorSlot, tileIdx)) val *= 1.90f;
                else
                {
                    List<int> grp = CasinoMonopolyData.GetGroupTileIndices(def.ColorGroup);
                    for (int i = 0; i < grp.Count; i++)
                    {
                        if (grp[i] != tileIdx && Board[grp[i]].Owner == actorSlot) { val *= 1.54f; break; }
                    }
                }
            }
            else if (def.Kind == MonoTileKind.Railroad)
            {
                int cnt = 0;
                int[] st = new int[] { 5, 15, 25, 35 };
                for (int i = 0; i < 4; i++) if (st[i] != tileIdx && Board[st[i]].Owner == actorSlot) cnt++;
                val *= (1.0f + cnt * 0.50f);
            }
            else if (def.Kind == MonoTileKind.Utility)
            {
                int other = (tileIdx == 12) ? 28 : 12;
                if (Board[other].Owner == actorSlot) val *= 1.60f;
            }
            return val;
        }

        private bool WouldCompleteColorGroup(int actorSlot, int candidateTile)
        {
            MonoTileDef def = CasinoMonopolyData.Tiles[candidateTile];
            if (def.Kind != MonoTileKind.Street || def.ColorGroup < 0) return false;
            for (int t = 0; t < 40; t++)
            {
                if (t == candidateTile) continue;
                MonoTileDef other = CasinoMonopolyData.Tiles[t];
                if (other.Kind == MonoTileKind.Street && other.ColorGroup == def.ColorGroup && Board[t].Owner != actorSlot)
                {
                    return false;
                }
            }
            return true;
        }

        private int CountUnownedBuyableTiles()
        {
            int c = 0;
            for (int t = 0; t < 40; t++)
            {
                if (CasinoMonopolyData.Tiles[t].IsBuyable && Board[t].Owner < 0) c++;
            }
            return c;
        }

        private static void RebuildShuffledDeck(List<int> deck, int count)
        {
            deck.Clear();
            for (int i = 0; i < count; i++) deck.Add(i);
            for (int i = count - 1; i > 0; i--)
            {
                int j = CasinoCardEngine.NextInt(0, i + 1);
                int tmp = deck[i];
                deck[i] = deck[j];
                deck[j] = tmp;
            }
        }

        private void SyncTableSeatsFromActors()
        {
            if (m_table == null) return;
            for (int i = 0; i < MaxHumanSeats; i++)
            {
                CasinoSeatSnapshot s = m_table.Seats[i];
                if (Actors[i].PlayerId != 0L && (Actors[i].SeatedNow || Actors[i].InMatch))
                {
                    s.PlayerId = Actors[i].PlayerId;
                    s.PlayerName = Actors[i].Name;
                    s.TotalBet = Actors[i].Cash;
                }
                else
                {
                    s.PlayerId = 0L;
                    s.PlayerName = "";
                    s.TotalBet = 0;
                }
            }
            m_table.BroadcastTableStateExternal();
        }

        private void DispatchChips(long playerId, string playerName, int returnChips, int netProfit, string reason)
        {
            if (m_table != null)
            {
                m_table.DispatchExternalPayout(playerId, playerName, returnChips, netProfit, reason);
            }
        }

        // ====================================================================
        // COMPACT MULTIPLAYER STATE SERIALIZATION ("CAS_MonoState")
        // ====================================================================
        public void BroadcastState()
        {
            string payload = SerializeState();
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.InvokeRPC(ZNetView.Everybody, "CAS_MonoState", payload);
            }
            else
            {
                RPC_MonoState(0L, payload);
            }
        }

        private void RPC_MonoState(long sender, string payload)
        {
            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner() && sender != 0L)
            {
                return;
            }
            DeserializeState(payload);
        }

        private string SerializeState()
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.Append((int)Stage).Append('|')
              .Append((int)Step).Append('|')
              .Append(BuyInChips).Append('|')
              .Append(IsPaused ? 1 : 0).Append('|')
              .Append(Clean(PausedByName)).Append('|')
              .Append(TurnActor).Append('|')
              .Append(Die1).Append('|')
              .Append(Die2).Append('|')
              .Append(RollSeqId).Append('|')
              .Append(RolledExtraTurn ? 1 : 0).Append('|')
              .Append(PendingTile).Append('|')
              .Append(DebtAmount).Append('|')
              .Append(DebtCreditor).Append('|')
              .Append(AuctionTile).Append('|')
              .Append(AuctionHighBid).Append('|')
              .Append(AuctionHighBidder).Append('|')
              .Append(AuctionPassedMask).Append('|')
              .Append(Clean(StatusBanner)).Append('|')
              .Append(Clean(CardPopupTitle)).Append('|')
              .Append(Clean(CardPopupBody)).Append('|')
              .Append(CardPopupSeqId).Append('|')
              .Append(PendingTrade.Active ? 1 : 0).Append('|')
              .Append(PendingTrade.FromActor).Append('|')
              .Append(PendingTrade.ToActor).Append('|')
              .Append(PendingTrade.OfferTile).Append('|')
              .Append(PendingTrade.OfferCash).Append('|')
              .Append(PendingTrade.RequestTile).Append('|')
              .Append(PendingTrade.RequestCash).Append('|')
              .Append(EndTurnSecondsLeft).Append('|')
              .Append(AuctionStartPrice).Append('|')
              .Append(AuctionSellerSlot).Append('|')
              .Append(EnableDealerBot ? 1 : 0).Append('|')
              .Append(EnableSecondBot ? 1 : 0).Append('|')
              .Append(ActiveBotsAtMatchStart).Append('|')
              .Append(CardPopupIsChance ? 1 : 0).Append('|')
              .Append(RevisitedOwnedTile).Append('|')
              .Append(BuiltOnCurrentVisit ? 1 : 0).Append('|')
              .Append(PendingTrade.OfferMask.ToString(CultureInfo.InvariantCulture)).Append('|')
              .Append(PendingTrade.RequestMask.ToString(CultureInfo.InvariantCulture));

            for (int i = 0; i < TotalActors; i++)
            {
                MonoActorState a = Actors[i];
                sb.Append('\n')
                  .Append(a.PlayerId.ToString(CultureInfo.InvariantCulture)).Append('|')
                  .Append(Clean(a.Name)).Append('|')
                  .Append(a.SeatedNow ? 1 : 0).Append('|')
                  .Append(a.PaidBuyIn ? 1 : 0).Append('|')
                  .Append(a.InMatch ? 1 : 0).Append('|')
                  .Append(a.Bankrupt ? 1 : 0).Append('|')
                  .Append(a.LeftMatch ? 1 : 0).Append('|')
                  .Append(a.Cash).Append('|')
                  .Append(a.Tile).Append('|')
                  .Append(a.InJail ? 1 : 0).Append('|')
                  .Append(a.JailTurns).Append('|')
                  .Append(a.JailFreeCards).Append('|')
                  .Append(a.DoublesStreak).Append('|')
                  .Append(a.LastNetPayout);
            }

            sb.Append('\n');
            for (int t = 0; t < 40; t++)
            {
                if (t > 0) sb.Append(';');
                sb.Append(Board[t].Owner).Append(',')
                  .Append(Board[t].Houses).Append(',')
                  .Append(Board[t].Mortgaged ? 1 : 0);
            }

            return sb.ToString();
        }

        private void DeserializeState(string payload)
        {
            if (string.IsNullOrEmpty(payload)) return;
            string[] lines = payload.Split('\n');
            if (lines.Length < 1 + TotalActors + 1) return;

            string[] h = lines[0].Split('|');
            if (h.Length < 28) return;

            Stage = (MonoMatchStage)PInt(h[0]);
            Step = (MonoTurnStep)PInt(h[1]);
            BuyInChips = Mathf.Max(CasinoMonopolyData.MinBuyInChips, PInt(h[2]));
            IsPaused = PInt(h[3]) != 0;
            PausedByName = h[4];
            TurnActor = PInt(h[5]);
            Die1 = Mathf.Clamp(PInt(h[6]), 1, 6);
            Die2 = Mathf.Clamp(PInt(h[7]), 1, 6);
            RollSeqId = PInt(h[8]);
            RolledExtraTurn = PInt(h[9]) != 0;
            PendingTile = PInt(h[10]);
            DebtAmount = PInt(h[11]);
            DebtCreditor = PInt(h[12]);
            AuctionTile = PInt(h[13]);
            AuctionHighBid = PInt(h[14]);
            AuctionHighBidder = PInt(h[15]);
            AuctionPassedMask = PInt(h[16]);
            StatusBanner = h[17];
            CardPopupTitle = h[18];
            CardPopupBody = h[19];
            CardPopupSeqId = PInt(h[20]);
            PendingTrade.Active = PInt(h[21]) != 0;
            PendingTrade.FromActor = PInt(h[22]);
            PendingTrade.ToActor = PInt(h[23]);
            PendingTrade.OfferTile = PInt(h[24]);
            PendingTrade.OfferCash = PInt(h[25]);
            PendingTrade.RequestTile = PInt(h[26]);
            PendingTrade.RequestCash = PInt(h[27]);
            EndTurnSecondsLeft = (h.Length >= 29) ? PInt(h[28]) : -1;
            AuctionStartPrice = (h.Length >= 30) ? PInt(h[29]) : 0;
            AuctionSellerSlot = (h.Length >= 31) ? PInt(h[30]) : -1;
            EnableDealerBot = (h.Length >= 32) ? (PInt(h[31]) != 0) : true;
            EnableSecondBot = (h.Length >= 33) ? (PInt(h[32]) != 0) : true;
            ActiveBotsAtMatchStart = (h.Length >= 34) ? PInt(h[33]) : 2;
            CardPopupIsChance = (h.Length >= 35) ? (PInt(h[34]) != 0) : true;
            RevisitedOwnedTile = (h.Length >= 36) ? PInt(h[35]) : -1;
            BuiltOnCurrentVisit = (h.Length >= 37) ? (PInt(h[36]) != 0) : false;
            if (h.Length >= 39)
            {
                long om, rm;
                long.TryParse(h[37], NumberStyles.Integer, CultureInfo.InvariantCulture, out om);
                long.TryParse(h[38], NumberStyles.Integer, CultureInfo.InvariantCulture, out rm);
                PendingTrade.OfferMask = om;
                PendingTrade.RequestMask = rm;
            }
            else
            {
                PendingTrade.OfferMask = (PendingTrade.OfferTile >= 0 && PendingTrade.OfferTile < 40) ? (1L << PendingTrade.OfferTile) : 0L;
                PendingTrade.RequestMask = (PendingTrade.RequestTile >= 0 && PendingTrade.RequestTile < 40) ? (1L << PendingTrade.RequestTile) : 0L;
            }

            for (int i = 0; i < TotalActors; i++)
            {
                string[] ap = lines[1 + i].Split('|');
                if (ap.Length < 14) continue;
                MonoActorState a = Actors[i];
                a.Slot = i;
                a.IsBot = (i >= DealerSlot);
                long.TryParse(ap[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out a.PlayerId);
                a.Name = ap[1];
                a.SeatedNow = PInt(ap[2]) != 0;
                a.PaidBuyIn = PInt(ap[3]) != 0;
                a.InMatch = PInt(ap[4]) != 0;
                a.Bankrupt = PInt(ap[5]) != 0;
                a.LeftMatch = PInt(ap[6]) != 0;
                a.Cash = PInt(ap[7]);
                a.Tile = Mathf.Clamp(PInt(ap[8]), 0, 39);
                a.InJail = PInt(ap[9]) != 0;
                a.JailTurns = PInt(ap[10]);
                a.JailFreeCards = PInt(ap[11]);
                a.DoublesStreak = PInt(ap[12]);
                a.LastNetPayout = PInt(ap[13]);
            }

            string[] tp = lines[1 + TotalActors].Split(';');
            for (int t = 0; t < 40 && t < tp.Length; t++)
            {
                string[] cell = tp[t].Split(',');
                if (cell.Length >= 3)
                {
                    Board[t].Owner = PInt(cell[0]);
                    Board[t].Houses = PInt(cell[1]);
                    Board[t].Mortgaged = PInt(cell[2]) != 0;
                }
            }
        }

        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('|', '/').Replace('\n', ' ').Replace('\r', ' ');
        }

        private static int PInt(string s)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0;
        }
    }
}
