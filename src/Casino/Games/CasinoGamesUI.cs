using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DvergrCasino
{
    public enum CasinoBtnStyle
    {
        Emerald = 0,
        Crimson = 1,
        Gold = 2,
        Slate = 3
    }

    /// <summary>
    /// RDR2 / GTA-Style First-Person Seated Casino HUD (1920x1080):
    /// - 1-click Top-Bar Seat Switcher ([Seat 1..4])
    /// - Clean round graphical chips (1, 5, 10, 50, 100) + Custom Bet Input Modal (up to 10,000)
    /// - Realistic 8.5s Roulette spin & 1.6s Dice roll with zero pre-fire outcome spoilers
    /// - Real-life Blackjack pacing (~0.70s card deal, ~0.95s hole flip, ~1.18s dealer draw), large centered
    ///   Dealer cards, emerald/gold/crimson card victory highlights, and an expressive comparison plaque
    /// - True No-Limit Poker ALL-IN button + Post-Hand Result Notification Plaque + 10-Hand Bronze Cheat-Sheet
    /// </summary>
    public static class CasinoGamesUI
    {
        private class GraphicalCardWidget
        {
            public GameObject Root;
            public RectTransform Rect;
            public RectTransform GlowRect;
            public RectTransform ShadowRect;
            public RectTransform FaceRect;
            public Image CardImage;
            public GameObject GoldGlowBorder;
            public Image GlowImage;
            public Vector2 BasePos;

            // Sequential deal & flip animation state
            public bool IsActiveSlot;
            public int DisplayedCardId = -999;
            public int TargetCardId = -999;
            public float DelayTimer;
            public float DealAnimT = 1f;
            public float FlipAnimT = 1f;
            public bool FlipSwapped = true;
            public Vector2 TargetAnimatedPos;
            public float TargetRotZ;
        }

        private class BettingCellWidget
        {
            public Button Button;
            public Text Label;
            public GameObject ChipBadgeRoot;
            public Image ChipBadgeImg;
            public Text ChipBadgeText;
        }

        private class PokerSeatPlaqueWidget
        {
            public GameObject Root;
            public CanvasGroup Group;
            public Image TranslucentFoldGlowImg;
            public GameObject ActiveTurnBorderObj;
            public Image ChipIconImg;
            public Text NameText;
            public Text BetText;
            public Text StatusText;
        }

        private static GameObject s_canvasObj;
        private static CanvasGroup s_masterGroup;
        private static bool s_isOpen;
        private static bool s_inputBlocked;

        private static CasinoMultiplayerTable s_activeTable;
        private static int s_selectedChipDenom = 10;
        private static readonly int[] Denoms = new int[5] { 1, 5, 10, 50, 100 };
        private static readonly int[] HighDenoms = new int[11] { 250, 500, 1000, 2500, 5000, 10000, 15000, 30000, 50000, 100000, 1000000 };
        private static readonly List<int> s_tempVisibleCards = new List<int>(8);

        // Top Bronze Header Bar & Quick Seat Switcher
        private static Text s_titleText;
        private static GameObject s_seatSwitcherRow;
        private static readonly Button[] s_seatSwitchBtns = new Button[4];
        private static readonly Text[] s_seatSwitchTexts = new Text[4];
        private static Text s_freelookHintText;
        private static Text s_bannerText;
        private static Text s_balanceText;
        private static GameObject s_recenterViewBtnObj;
        private static Text s_recenterViewBtnText;
        private static Text s_closeBtnText;
        private static GameObject s_pokerModeSwitcherRoot;
        private static Button s_btnPokerModeStd;
        private static Text s_btnPokerModeStdText;
        private static Button s_btnPokerModeVip;
        private static Text s_btnPokerModeVipText;
        private static bool s_lastSyncedPokerVipMode;

        // Bottom Left Round Graphical Chip Buttons (1, 5, 10, 50, 100) + [▲] High-Roller Drawer (250..1M) + Custom Bet Button
        private static GameObject s_chipRackRoot;
        private static readonly RectTransform[] s_chipBtnRects = new RectTransform[5];
        private static readonly GameObject[] s_chipGlowRings = new GameObject[5];
        private static Button s_highChipsToggleBtn;
        private static Image s_highChipsToggleBtnImg;
        private static Text s_highChipsToggleBtnText;
        private static GameObject s_highChipsDrawerPanel;
        private static bool s_highChipsDrawerOpen;
        private static readonly RectTransform[] s_highChipBtnRects = new RectTransform[11];
        private static readonly GameObject[] s_highChipGlowRings = new GameObject[11];
        private static Button s_customBetOpenBtn;
        private static Image s_customBetOpenBtnImg;
        private static Text s_customBetOpenBtnText;

        // Custom Bet Input Modal (1 .. 10,000)
        private static GameObject s_customBetModalBackdrop;
        private static Text s_customBetTitleText;
        private static Text s_customBetHintText;
        private static InputField s_customBetInput;
        private static Text s_customBetPreviewText;
        private static Button s_customBetApplyBtn;
        private static Text s_customBetApplyBtnText;
        private static Text s_customBetCancelBtnText;
        private static Text s_customBetMaxPillText;

        // Bottom Right Context Action Controls
        private static GameObject s_preRoundControls;
        private static Text s_myStagedBetText;
        private static Button s_btnAddBet;
        private static Text s_btnAddBetText;
        private static Button s_btnRepeatBet;
        private static Text s_btnRepeatBetText;
        private static Button s_btnClearBet;
        private static Text s_btnClearBetText;
        private static Button s_btnDealOrSpin;
        private static Text s_btnDealOrSpinText;
        private static GameObject s_bjSideBetRoot;
        private static Button s_btnBjSidePair;
        private static Text s_btnBjSidePairText;
        private static Button s_btnBjSide21Plus3;
        private static Text s_btnBjSide21Plus3Text;

        // Saved previous-round wagers per game for 1-click «↻ Repeat Bet»
        private static int s_pendingBjMainBet;
        private static int s_pendingBjPairBet;
        private static int s_pendingBj21Plus3Bet;
        private static int s_lastBjMainBet;
        private static int s_lastBjPairBet;
        private static int s_lastBj21Plus3Bet;

        private static int s_pendingPokerOpeningBet;
        private static int s_lastPokerOpeningBet;

        private static readonly Dictionary<int, int> s_pendingRouletteBets = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> s_lastRouletteBets = new Dictionary<int, int>();
        private static TablePhase s_prevRecordedPhase = TablePhase.WaitingForBets;

        private static GameObject s_bjTurnControls;
        private static Text s_btnBjHitText;
        private static Text s_btnBjStandText;
        private static Button s_btnBjDouble;
        private static Text s_btnBjDoubleText;
        private static Button s_btnBjSplit;
        private static Text s_btnBjSplitText;
        private static Button s_btnBjInsurance;
        private static Text s_btnBjInsuranceText;
        private static Button s_btnBjSurrender;
        private static Text s_btnBjSurrenderText;

        private static GameObject s_pkTurnControls;
        private static Text s_pkCallBtnText;
        private static Button s_pkRaiseBtn;
        private static Text s_pkRaiseBtnText;
        private static Button s_pkAllInBtn;
        private static Text s_pkAllInBtnText;
        private static Text s_pkFoldBtnText;

        private static GameObject s_slotControls;
        private static Text s_slotBetText;
        private static Text s_slotSpinBtnText;

        // Game-Specific Non-Blocking HUD Layers
        private static GameObject s_cardHudLayer;
        private static RectTransform s_cardHudLayerRect;
        private static float s_bjMainCircleWarnFlashTimer;
        private static int s_hoveredFeltCircleKind = -1;
        private static GameObject s_rouletteHudLayer;
        private static CanvasGroup s_rouletteGridGroup;
        private static GameObject s_diceHudLayer;
        private static GameObject s_slotsHudLayer;

        // Card HUD (Blackjack & Poker)
        private static RectTransform s_dealerStripRect;
        private static RectTransform s_dealerHdrRect;
        private static Text s_dealerMiniHeader;
        private static readonly GraphicalCardWidget[] s_dealerMiniCards = new GraphicalCardWidget[6];
        private static GameObject s_boardMiniPanel;
        private static Text s_boardMiniHeader;
        private static readonly GraphicalCardWidget[] s_boardMiniCards = new GraphicalCardWidget[5];

        private static Text s_myHandHeader;
        private static readonly GraphicalCardWidget[] s_myLargeCards = new GraphicalCardWidget[7];
        private static Text s_mySplitHandHeader;
        private static readonly GraphicalCardWidget[] s_mySplitLargeCards = new GraphicalCardWidget[7];
        private static GameObject s_pokerSeatsRoot;
        private static readonly PokerSeatPlaqueWidget[] s_pokerSeatPlaques = new PokerSeatPlaqueWidget[4];
        private static GameObject s_pokerLiveComboPlaque;
        private static Text s_pokerLiveComboText;
        private static GameObject s_bjSideWinPlaque;
        private static Text s_bjSideWinPlaqueText;
        private static GameObject s_bjResultPlaque;
        private static Text s_bjResultPlaqueText;
        private static string s_lastHudCardStateSig = "";

        // Central Post-Hand Poker Result Notification Plaque
        private static GameObject s_pokerResultModal;
        private static Text s_pkResHeadlineText;
        private static Text s_pkResWinnerLineText;
        private static Text s_pkResYourLineText;
        private static readonly Image[] s_pkResYourCardImgs = new Image[2];
        private static Text s_pkResDealerLineText;
        private static readonly Image[] s_pkResDealerCardImgs = new Image[2];
        private static Text s_pkResOkBtnText;
        private static int s_lastSeenPokerResultSeqId = -1;
        private static int s_dismissedPokerResultSeqId = -1;
        private static float s_pokerResultRevealDelay;
        private static float s_zeroChipAllInSyncCooldown;

        // Collapsible Poker 10-Hand Reference Guide (Right Side)
        private static GameObject s_pokerGuideToggleBtnObj;
        private static Text s_pokerGuideToggleText;
        private static GameObject s_pokerGuidePanel;
        private static Text s_pokerGuideTitleText;
        private static readonly Text[] s_pokerGuideRows = new Text[10];
        private static readonly Image[] s_pokerGuideRowBgs = new Image[10];
        private static bool s_pokerGuideExpanded = true;
        private static readonly HashSet<int> s_pokerHighlightSet = new HashSet<int>();

        // Collapsible Blackjack Rules & Side-Bets Cheat-Sheet (Top-Right Side, just like Poker!)
        private static GameObject s_bjGuideToggleBtnObj;
        private static Text s_bjGuideToggleText;
        private static GameObject s_bjGuidePanel;
        private static Text s_bjGuideTitleText;
        private static readonly Text[] s_bjGuideRows = new Text[7];
        private static readonly Image[] s_bjGuideRowBgs = new Image[7];
        private static bool s_bjGuideExpanded = true;

        // Roulette HUD widgets
        private static Image s_roulMiniRotorImg;
        private static Text s_roulOutcomeBadgeText;
        private static readonly Dictionary<int, BettingCellWidget> s_roulCells = new Dictionary<int, BettingCellWidget>();
        private static int s_lastSeenRoulSpinId = -1;
        private static float s_roulAnimTimer;

        // Eitr Slots HUD widgets
        private static Text s_slotPaytableTitle;
        private static readonly Text[] s_slotPaytableRowTexts = new Text[8];
        private static readonly Image[] s_slotHudReelImgs = new Image[3];
        private static Text s_slotOutcomeText;
        private static int s_slotBet = 10;
        private static bool s_slotSpinning;
        private static float s_slotSpinTimer;
        private static float s_slotTickAccum;
        private static readonly int[] s_slotFinalReels = new int[3] { 5, 5, 5 };

        public static bool IsOpen
        {
            get { return s_isOpen && s_canvasObj != null && s_canvasObj.activeSelf; }
        }

        public static CasinoMultiplayerTable ActiveTable
        {
            get { return IsOpen ? s_activeTable : null; }
        }

        public static float BjMainCircleWarnFlashTimer
        {
            get { return s_bjMainCircleWarnFlashTimer; }
        }

        public static int HoveredFeltCircleKind
        {
            get { return IsOpen ? s_hoveredFeltCircleKind : -1; }
        }

        public static bool IsCustomBetModalOpen
        {
            get { return IsOpen && s_customBetModalBackdrop != null && s_customBetModalBackdrop.activeSelf; }
        }

        public static void OpenForTable(CasinoMultiplayerTable table)
        {
            if (table == null || Player.m_localPlayer == null) return;

            if (VegasirCashierUI.IsOpen) VegasirCashierUI.Close();
            if (HazardorIdolShopUI.IsOpen) HazardorIdolShopUI.Close();
            if (CasinoNoticeBoardUI.IsOpen) CasinoNoticeBoardUI.Close();

            EnsureBuilt();
            s_activeTable = table;
            s_lastSeenRoulSpinId = table.SpinSequenceId;
            s_lastSeenPokerResultSeqId = table.HandResultSeqId;
            s_dismissedPokerResultSeqId = table.HandResultSeqId;
            s_pokerResultRevealDelay = 0f;
            s_roulAnimTimer = (table.GameKind == CasinoGameKind.Roulette && table.Phase == TablePhase.InProgress)
                ? CasinoMultiplayerTable.RouletteSpinDuration * 0.5f
                : 0f;
            s_slotSpinning = false;
            s_lastHudCardStateSig = "";
            s_hoveredFeltCircleKind = -1;
            s_prevRecordedPhase = table.Phase;
            ResetAllHudCardSlots();

            if (s_slotOutcomeText != null) s_slotOutcomeText.text = "";
            if (s_pokerResultModal != null) s_pokerResultModal.SetActive(false);
            if (s_bjResultPlaque != null) s_bjResultPlaque.SetActive(false);
            if (s_bjSideWinPlaque != null) s_bjSideWinPlaque.SetActive(false);
            if (s_customBetModalBackdrop != null) s_customBetModalBackdrop.SetActive(false);

            int minBet = GetMinBet();
            int maxBet = GetMaxBet();
            if (table.GameKind == CasinoGameKind.Poker)
            {
                s_lastSyncedPokerVipMode = table.IsHighStakesPoker || table.IsDedicatedVipPokerTable;
                if (s_selectedChipDenom < minBet)
                {
                    s_selectedChipDenom = minBet;
                }
            }
            s_selectedChipDenom = Mathf.Clamp(s_selectedChipDenom, minBet, maxBet);
            s_slotBet = Mathf.Clamp(s_slotBet, minBet, maxBet);

            s_canvasObj.SetActive(true);
            s_isOpen = true;
            if (!s_inputBlocked)
            {
                s_inputBlocked = true;
                GUIManager.BlockInput(true);
            }

            CasinoSeatedCamera.EnterForTable(table);
            if (table.GameKind == CasinoGameKind.Dice)
            {
                CasinoMonopolyUI.ResetOnOpen(table);
            }

            SwitchVisibleGameLayers(table.GameKind);
            RefreshView();
        }

        public static void Close()
        {
            CasinoSeatedCamera.Exit();

            if (s_activeTable != null)
            {
                if (s_activeTable.GameKind == CasinoGameKind.Dice)
                {
                    CasinoMonopolyEngine mono = s_activeTable.GetComponent<CasinoMonopolyEngine>();
                    if (mono != null)
                    {
                        mono.SendAction(CasinoMonopolyEngine.ActPlayerSteppedAway);
                    }
                }
                else if (s_activeTable.GameKind != CasinoGameKind.Slots)
                {
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActLeaveSeat, 0, 0);
                }
            }
            s_activeTable = null;
            s_slotSpinning = false;
            s_highChipsDrawerOpen = false;
            if (s_highChipsDrawerPanel != null) s_highChipsDrawerPanel.SetActive(false);

            if (s_customBetModalBackdrop != null) s_customBetModalBackdrop.SetActive(false);
            if (s_canvasObj != null) s_canvasObj.SetActive(false);
            s_isOpen = false;

            if (s_inputBlocked)
            {
                s_inputBlocked = false;
                GUIManager.BlockInput(false);
            }
        }

        public static void DestroyUI()
        {
            CasinoSeatedCamera.Exit();
            s_isOpen = false;
            s_activeTable = null;
            if (s_inputBlocked)
            {
                s_inputBlocked = false;
                GUIManager.BlockInput(false);
            }
            if (s_canvasObj != null)
            {
                UnityEngine.Object.Destroy(s_canvasObj);
                s_canvasObj = null;
            }
            s_roulCells.Clear();
            CasinoMonopolyUI.OnCanvasDestroyed();
        }

        private static int GetMinBet()
        {
            if (s_activeTable != null)
            {
                if (s_activeTable.GameKind == CasinoGameKind.Poker)
                {
                    return s_activeTable.GetPokerMinBet();
                }
                return CasinoConfig.GetMinBetForGame(s_activeTable.GameKind);
            }
            return CasinoConfig.MinBetChips != null ? Mathf.Max(1, CasinoConfig.MinBetChips.Value) : 1;
        }

        private static int GetMaxBet()
        {
            int minB = GetMinBet();
            if (s_activeTable != null && s_activeTable.GameKind == CasinoGameKind.Poker)
            {
                return Mathf.Max(minB, s_activeTable.GetPokerMaxHandBet());
            }
            return CasinoConfig.MaxBetChips != null ? Mathf.Max(minB, CasinoConfig.MaxBetChips.Value) : 10000;
        }

        public static void UpdateTick()
        {
            if (!IsOpen)
            {
                if (s_inputBlocked)
                {
                    s_inputBlocked = false;
                    GUIManager.BlockInput(false);
                }
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null || local.IsDead() || s_activeTable == null ||
                Vector3.Distance(local.transform.position, s_activeTable.transform.position) > 8.5f)
            {
                Close();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (IsCustomBetModalOpen)
                {
                    CloseCustomBetModal();
                    return;
                }
                if (s_highChipsDrawerOpen)
                {
                    s_highChipsDrawerOpen = false;
                    if (s_highChipsDrawerPanel != null) s_highChipsDrawerPanel.SetActive(false);
                    CasinoMusicAndSfx.PlayChipClink();
                    return;
                }
                if (s_pokerResultModal != null && s_pokerResultModal.activeSelf && s_activeTable != null)
                {
                    s_dismissedPokerResultSeqId = s_activeTable.HandResultSeqId;
                    s_pokerResultModal.SetActive(false);
                    CasinoMusicAndSfx.PlayChipClink();
                    return;
                }
                if (s_activeTable.GameKind == CasinoGameKind.Dice)
                {
                    CasinoMonopolyUI.TryCloseTopModalOnEscape();
                    return;
                }
                Close();
                return;
            }

            if (IsCustomBetModalOpen && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                ApplyCustomBetFromModal();
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (!IsCustomBetModalOpen && !CasinoMonopolyUI.IsBlockingModalOpen)
            {
                CasinoSeatedCamera.UpdateSeatedTick(dt);
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (s_masterGroup != null)
            {
                bool freelook = !IsCustomBetModalOpen && CasinoSeatedCamera.IsFreelooking;
                float targetAlpha = freelook ? 0.16f : 1.0f;
                s_masterGroup.alpha = Mathf.MoveTowards(s_masterGroup.alpha, targetAlpha, dt * 6.5f);
                s_masterGroup.blocksRaycasts = !freelook;
            }

            UpdateAnimations(dt);
            Update3DFeltCircleHoverAndClicks();
            RefreshView();
        }

        private static void Update3DFeltCircleHoverAndClicks()
        {
            s_hoveredFeltCircleKind = -1;
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;

            CasinoGameKind kind = s_activeTable.GameKind;
            if (kind != CasinoGameKind.Blackjack && kind != CasinoGameKind.Poker) return;
            if (s_activeTable.Phase != TablePhase.WaitingForBets) return;
            if (IsCustomBetModalOpen || CasinoSeatedCamera.IsFreelooking) return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            Camera cam = Utils.GetMainCamera();
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            Transform tr = s_activeTable.transform;
            Vector3 planeOrigin = tr.TransformPoint(new Vector3(0f, Casino3DFurnitureBuilder.TableTopY, 0f));
            Plane feltPlane = new Plane(tr.up, planeOrigin);
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);

            float enter;
            if (!feltPlane.Raycast(ray, out enter) || enter <= 0.05f || enter > 6.5f)
            {
                return;
            }

            Vector3 localHit = tr.InverseTransformPoint(ray.GetPoint(enter));
            Vector2 hitXZ = new Vector2(localHit.x, localHit.z);

            int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
            if (mySeatIdx < 0)
            {
                mySeatIdx = Mathf.Clamp(s_activeTable.PreferredLocalSeatHint >= 0 ? s_activeTable.PreferredLocalSeatHint : 0, 0, 3);
            }

            if (kind == CasinoGameKind.Poker)
            {
                Vector3 pkPos = Casino3DFurnitureBuilder.GetPokerSeatCircleLocalPosition(mySeatIdx);
                float dist = Vector2.Distance(hitXZ, new Vector2(pkPos.x, pkPos.z));
                if (dist <= Casino3DFurnitureBuilder.PokerBetCircleRadius * 1.18f)
                {
                    s_hoveredFeltCircleKind = 0;
                }
            }
            else
            {
                Vector3 mainPos, leftPairPos, right213Pos;
                Quaternion seatRot;
                Casino3DFurnitureBuilder.GetBlackjackSeatCircleLocalPositions(
                    mySeatIdx, out mainPos, out leftPairPos, out right213Pos, out seatRot);

                float bestScore = 1.0001f;
                float dMain = Vector2.Distance(hitXZ, new Vector2(mainPos.x, mainPos.z)) / (Casino3DFurnitureBuilder.BjMainCircleRadius * 1.15f);
                if (dMain <= bestScore) { bestScore = dMain; s_hoveredFeltCircleKind = 0; }

                float dLeft = Vector2.Distance(hitXZ, new Vector2(leftPairPos.x, leftPairPos.z)) / (Casino3DFurnitureBuilder.BjSideCircleRadius * 1.32f);
                if (dLeft <= bestScore) { bestScore = dLeft; s_hoveredFeltCircleKind = 1; }

                float dRight = Vector2.Distance(hitXZ, new Vector2(right213Pos.x, right213Pos.z)) / (Casino3DFurnitureBuilder.BjSideCircleRadius * 1.32f);
                if (dRight <= bestScore) { bestScore = dRight; s_hoveredFeltCircleKind = 2; }
            }

            if (s_hoveredFeltCircleKind >= 0)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    if (s_hoveredFeltCircleKind == 0) OnPlaceTableBetClicked(0);
                    else if (s_hoveredFeltCircleKind == 1) OnPlaceBlackjackSideBetClicked(false);
                    else if (s_hoveredFeltCircleKind == 2) OnPlaceBlackjackSideBetClicked(true);
                }
                else if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace))
                {
                    if (kind == CasinoGameKind.Blackjack) OnClearSingleBlackjackCircleClicked(s_hoveredFeltCircleKind);
                    else OnClearTableBetsClicked();
                }
            }
        }

        private static void UpdateAnimations(float dt)
        {
            if (s_activeTable == null) return;

            // 1) Roulette 8.5s realistic wheel & ball spin timer (STOPS completely when spin finishes!)
            const float RoulDur = CasinoMultiplayerTable.RouletteSpinDuration;
            if (s_activeTable.GameKind == CasinoGameKind.Roulette && s_activeTable.SpinSequenceId != s_lastSeenRoulSpinId)
            {
                s_lastSeenRoulSpinId = s_activeTable.SpinSequenceId;
                s_roulAnimTimer = RoulDur;
                s_slotTickAccum = 0f;
            }
            if (s_roulAnimTimer > 0f)
            {
                s_roulAnimTimer = Mathf.Max(0f, s_roulAnimTimer - dt);
                s_slotTickAccum += dt;
                float norm = s_roulAnimTimer / RoulDur; // 1.0 -> 0.0
                float interval = Mathf.Lerp(0.36f, 0.048f, Mathf.Pow(norm, 0.75f));
                if (s_slotTickAccum >= interval)
                {
                    s_slotTickAccum = 0f;
                    CasinoMusicAndSfx.PlayWheelOrReelTick(Mathf.Lerp(0.88f, 1.12f, norm));
                }
                if (s_roulMiniRotorImg != null)
                {
                    float speed = Mathf.Pow(norm, 1.85f) * 520f;
                    s_roulMiniRotorImg.rectTransform.Rotate(0f, 0f, -speed * dt);
                }
            }
            if (s_rouletteGridGroup != null)
            {
                bool roulBusy = (s_activeTable.Phase != TablePhase.WaitingForBets) || (s_roulAnimTimer > 0.15f);
                float gTarget = roulBusy ? 0.28f : 0.96f;
                s_rouletteGridGroup.alpha = Mathf.MoveTowards(s_rouletteGridGroup.alpha, gTarget, dt * 4f);
                s_rouletteGridGroup.interactable = !roulBusy;
            }

            // 3) Sequential HUD Card Deal & Flip Animations
            if (s_activeTable.GameKind == CasinoGameKind.Blackjack || s_activeTable.GameKind == CasinoGameKind.Poker)
            {
                bool isBj = (s_activeTable.GameKind == CasinoGameKind.Blackjack);
                float dealSpd = isBj ? 2.25f : 3.1f;
                float flipSpd = isBj ? 2.4f : 3.4f;
                TickHudCardArray(s_dealerMiniCards, dt, new Vector2(105f, 44f), dealSpd, flipSpd);
                TickHudCardArray(s_boardMiniCards, dt, new Vector2(90f, 42f), dealSpd, flipSpd);
                TickHudCardArray(s_myLargeCards, dt, new Vector2(140f, 160f), dealSpd, flipSpd);
                TickHudCardArray(s_mySplitLargeCards, dt, new Vector2(140f, 160f), dealSpd, flipSpd);
                if (s_bjMainCircleWarnFlashTimer > 0f)
                {
                    s_bjMainCircleWarnFlashTimer = Mathf.Max(0f, s_bjMainCircleWarnFlashTimer - dt);
                }
            }

            // 4) Poker Post-Hand Result Modal Delay
            if (s_activeTable.GameKind == CasinoGameKind.Poker)
            {
                if (s_activeTable.Phase == TablePhase.ShowdownResult &&
                    s_activeTable.HandResultSeqId != s_lastSeenPokerResultSeqId)
                {
                    s_lastSeenPokerResultSeqId = s_activeTable.HandResultSeqId;
                    s_pokerResultRevealDelay = (s_activeTable.HandEndReason == 2) ? 0.25f : 0.70f;
                }
                if (s_pokerResultRevealDelay > 0f)
                {
                    s_pokerResultRevealDelay = Mathf.Max(0f, s_pokerResultRevealDelay - dt);
                }
                if (s_zeroChipAllInSyncCooldown > 0f)
                {
                    s_zeroChipAllInSyncCooldown = Mathf.Max(0f, s_zeroChipAllInSyncCooldown - dt);
                }
            }

            // 5) Personal Eitr Slot Machine sequential 3-reel spin
            if (s_slotSpinning)
            {
                s_slotSpinTimer += dt;
                s_slotTickAccum += dt;
                if (s_slotTickAccum >= 0.075f)
                {
                    s_slotTickAccum = 0f;
                    CasinoMusicAndSfx.PlayWheelOrReelTick(0.92f + s_slotSpinTimer * 0.16f);
                }

                for (int r = 0; r < 3; r++)
                {
                    float stopAt = 0.65f + r * 0.55f;
                    int sym = (s_slotSpinTimer < stopAt)
                        ? CasinoCardEngine.NextInt(0, 6)
                        : s_slotFinalReels[r];
                    if (s_slotHudReelImgs[r] != null)
                    {
                        s_slotHudReelImgs[r].sprite = CasinoAssetAtlas.GetSlotSymbolSprite(sym);
                    }
                }

                if (s_slotSpinTimer >= 1.85f)
                {
                    s_slotSpinning = false;
                    FinishPersonalSlotSpin();
                }
            }
        }

        private static void TickHudCardArray(GraphicalCardWidget[] arr, float dt, Vector2 dealFromOffset, float dealSpeed, float flipSpeed)
        {
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
            {
                GraphicalCardWidget w = arr[i];
                if (w == null || !w.IsActiveSlot) continue;

                if (w.DelayTimer > 0f)
                {
                    w.DelayTimer -= dt;
                    if (w.DelayTimer > 0f)
                    {
                        if (w.Root.activeSelf) w.Root.SetActive(false);
                        continue;
                    }
                }

                if (!w.Root.activeSelf) w.Root.SetActive(true);

                // Slide-in deal animation
                if (w.DealAnimT < 1f)
                {
                    w.DealAnimT = Mathf.Min(1f, w.DealAnimT + dt * dealSpeed);
                    float e = 1f - Mathf.Pow(1f - w.DealAnimT, 3f);
                    w.Rect.anchoredPosition = Vector2.Lerp(w.TargetAnimatedPos + dealFromOffset, w.TargetAnimatedPos, e);
                    w.Rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-16f, w.TargetRotZ, e));
                    w.Rect.localScale = Vector3.Lerp(new Vector3(0.75f, 0.75f, 1f), Vector3.one, e);
                }
                else
                {
                    // Hole-card horizontal flip animation (CardBack -> CardFace)
                    if (w.FlipAnimT < 1f)
                    {
                        w.FlipAnimT = Mathf.Min(1f, w.FlipAnimT + dt * flipSpeed);
                        if (w.FlipAnimT >= 0.5f && !w.FlipSwapped)
                        {
                            w.FlipSwapped = true;
                            w.DisplayedCardId = w.TargetCardId;
                            w.CardImage.sprite = CasinoAssetAtlas.GetCardSprite(w.DisplayedCardId);
                        }
                        float sx = Mathf.Abs(Mathf.Cos(w.FlipAnimT * Mathf.PI));
                        w.Rect.localScale = new Vector3(Mathf.Max(0.04f, sx), 1f, 1f);
                    }
                    else
                    {
                        w.Rect.localScale = Vector3.one;
                    }
                    w.Rect.anchoredPosition = Vector2.Lerp(w.Rect.anchoredPosition, w.TargetAnimatedPos, dt * 14f);
                    w.Rect.localRotation = Quaternion.Euler(0f, 0f, w.TargetRotZ);
                }
            }
        }

        private static bool IsAnyHudCardStillDealing()
        {
            return CheckArrayDealing(s_dealerMiniCards) || CheckArrayDealing(s_boardMiniCards) ||
                   CheckArrayDealing(s_myLargeCards) || CheckArrayDealing(s_mySplitLargeCards);
        }

        private static bool CheckArrayDealing(GraphicalCardWidget[] arr)
        {
            if (arr == null) return false;
            for (int i = 0; i < arr.Length; i++)
            {
                GraphicalCardWidget w = arr[i];
                if (w != null && w.IsActiveSlot && (w.DelayTimer > 0.01f || w.DealAnimT < 0.92f || w.FlipAnimT < 0.92f))
                {
                    return true;
                }
            }
            return false;
        }

        private static void ResetAllHudCardSlots()
        {
            ResetCardArray(s_dealerMiniCards);
            ResetCardArray(s_boardMiniCards);
            ResetCardArray(s_myLargeCards);
            ResetCardArray(s_mySplitLargeCards);
        }

        private static void ResetCardArray(GraphicalCardWidget[] arr)
        {
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] == null) continue;
                arr[i].IsActiveSlot = false;
                arr[i].DisplayedCardId = -999;
                arr[i].TargetCardId = -999;
                arr[i].DelayTimer = 0f;
                arr[i].DealAnimT = 1f;
                arr[i].FlipAnimT = 1f;
                arr[i].FlipSwapped = true;
                if (arr[i].GoldGlowBorder != null) arr[i].GoldGlowBorder.SetActive(false);
                if (arr[i].CardImage != null) arr[i].CardImage.color = Color.white;
                if (arr[i].Root != null) arr[i].Root.SetActive(false);
            }
        }

        private static void SwitchVisibleGameLayers(CasinoGameKind kind)
        {
            bool isCards = (kind == CasinoGameKind.Blackjack || kind == CasinoGameKind.Poker);
            bool isPoker = (kind == CasinoGameKind.Poker);
            bool isBj = (kind == CasinoGameKind.Blackjack);

            if (s_cardHudLayer != null) s_cardHudLayer.SetActive(isCards);
            if (s_rouletteHudLayer != null) s_rouletteHudLayer.SetActive(kind == CasinoGameKind.Roulette);
            if (s_diceHudLayer != null) s_diceHudLayer.SetActive(kind == CasinoGameKind.Dice);
            if (s_slotsHudLayer != null) s_slotsHudLayer.SetActive(kind == CasinoGameKind.Slots);
            if (s_chipRackRoot != null) s_chipRackRoot.SetActive(kind != CasinoGameKind.Dice);
            if (kind == CasinoGameKind.Dice)
            {
                s_highChipsDrawerOpen = false;
                if (s_highChipsDrawerPanel != null) s_highChipsDrawerPanel.SetActive(false);
            }

            if (s_seatSwitcherRow != null) s_seatSwitcherRow.SetActive(kind != CasinoGameKind.Slots);
            if (s_pokerModeSwitcherRoot != null) s_pokerModeSwitcherRoot.SetActive(isPoker);
            if (s_pokerSeatsRoot != null) s_pokerSeatsRoot.SetActive(isPoker);
            if (s_pokerGuideToggleBtnObj != null) s_pokerGuideToggleBtnObj.SetActive(isPoker);
            if (s_pokerGuidePanel != null) s_pokerGuidePanel.SetActive(isPoker && s_pokerGuideExpanded);
            if (s_bjGuideToggleBtnObj != null) s_bjGuideToggleBtnObj.SetActive(isBj);
            if (s_bjGuidePanel != null) s_bjGuidePanel.SetActive(isBj && s_bjGuideExpanded);
            if (!isPoker && s_pokerResultModal != null) s_pokerResultModal.SetActive(false);
            if (s_bjSideBetRoot != null) s_bjSideBetRoot.SetActive(false);
            if (!isBj)
            {
                if (s_bjResultPlaque != null) s_bjResultPlaque.SetActive(false);
                if (s_bjSideWinPlaque != null) s_bjSideWinPlaque.SetActive(false);
                if (s_mySplitHandHeader != null) s_mySplitHandHeader.text = "";
            }

            ConfigureDealerStripLayout(kind);
        }

        private static void ConfigureDealerStripLayout(CasinoGameKind kind)
        {
            if (s_dealerStripRect == null) return;

            if (kind == CasinoGameKind.Blackjack)
            {
                // Prominent Top-Center Dealer Hand directly opposite Player's cards with large readable 82x122 cards!
                s_dealerStripRect.anchoredPosition = new Vector2(0f, 352f);
                s_dealerStripRect.sizeDelta = new Vector2(620f, 178f);
                if (s_dealerHdrRect != null)
                {
                    s_dealerHdrRect.anchoredPosition = new Vector2(0f, 64f);
                    s_dealerHdrRect.sizeDelta = new Vector2(580f, 30f);
                }
                if (s_dealerMiniHeader != null)
                {
                    s_dealerMiniHeader.fontSize = 20;
                    s_dealerMiniHeader.alignment = TextAnchor.MiddleCenter;
                }
                Vector2 bjCardSize = new Vector2(82f, 122f);
                for (int i = 0; i < s_dealerMiniCards.Length; i++)
                {
                    SetCardWidgetSize(s_dealerMiniCards[i], bjCardSize, new Vector2(-190f + i * 76f, -14f));
                }
            }
            else
            {
                // Compact Top-Left Dealer Strip for Poker (leaving space for 5 Community Cards & 10-Hand Guide)
                s_dealerStripRect.anchoredPosition = new Vector2(-695f, 380f);
                s_dealerStripRect.sizeDelta = new Vector2(470f, 134f);
                if (s_dealerHdrRect != null)
                {
                    s_dealerHdrRect.anchoredPosition = new Vector2(10f, 44f);
                    s_dealerHdrRect.sizeDelta = new Vector2(420f, 24f);
                }
                if (s_dealerMiniHeader != null)
                {
                    s_dealerMiniHeader.fontSize = 16;
                    s_dealerMiniHeader.alignment = TextAnchor.MiddleLeft;
                }
                Vector2 pkCardSize = new Vector2(56f, 84f);
                for (int i = 0; i < s_dealerMiniCards.Length; i++)
                {
                    SetCardWidgetSize(s_dealerMiniCards[i], pkCardSize, new Vector2(-170f + i * 66f, -12f));
                }
            }
        }

        private static void SetCardWidgetSize(GraphicalCardWidget w, Vector2 size, Vector2 basePos)
        {
            if (w == null) return;
            w.BasePos = basePos;
            if (w.Rect != null) w.Rect.sizeDelta = size;
            if (w.GlowRect != null) w.GlowRect.sizeDelta = size + new Vector2(10f, 10f);
            if (w.ShadowRect != null) w.ShadowRect.sizeDelta = size;
            if (w.FaceRect != null) w.FaceRect.sizeDelta = size;
        }

        // ====================================================================
        // CUSTOM BET MODAL (1 .. 10,000 CHIPS)
        // ====================================================================
        private static void OpenCustomBetModal()
        {
            if (s_customBetModalBackdrop == null || s_activeTable == null) return;
            CasinoMusicAndSfx.PlayChipClink();
            s_customBetModalBackdrop.SetActive(true);
            if (s_customBetInput != null)
            {
                int seedAmt = (s_activeTable.GameKind == CasinoGameKind.Slots) ? s_slotBet : s_selectedChipDenom;
                s_customBetInput.text = Mathf.Clamp(seedAmt, GetMinBet(), GetMaxBet()).ToString(CultureInfo.InvariantCulture);
                s_customBetInput.ActivateInputField();
                s_customBetInput.Select();
            }
            RefreshView();
        }

        private static void CloseCustomBetModal()
        {
            if (s_customBetModalBackdrop != null)
            {
                CasinoMusicAndSfx.PlayChipClink();
                s_customBetModalBackdrop.SetActive(false);
            }
        }

        private static int ParseCustomBetInput()
        {
            if (s_customBetInput == null || string.IsNullOrEmpty(s_customBetInput.text)) return 0;
            int val;
            if (!int.TryParse(s_customBetInput.text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out val))
            {
                return 0;
            }
            return Mathf.Clamp(val, 0, GetMaxBet());
        }

        private static void SetCustomBetInputValue(int val)
        {
            if (s_customBetInput == null) return;
            CasinoMusicAndSfx.PlayChipClink();
            s_customBetInput.text = Mathf.Clamp(val, 0, GetMaxBet()).ToString(CultureInfo.InvariantCulture);
        }

        private static void ApplyCustomBetFromModal()
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;

            int minB = GetMinBet();
            int maxB = GetMaxBet();
            int entered = ParseCustomBetInput();
            if (entered < minB)
            {
                entered = minB;
            }
            entered = Mathf.Clamp(entered, minB, maxB);
            s_selectedChipDenom = entered;

            CasinoGameKind kind = s_activeTable.GameKind;
            if (kind == CasinoGameKind.Slots)
            {
                s_slotBet = entered;
                CloseCustomBetModal();
                return;
            }

            if (kind == CasinoGameKind.Roulette || kind == CasinoGameKind.Dice || kind == CasinoGameKind.Blackjack)
            {
                CloseCustomBetModal();
                local.Message(MessageHud.MessageType.Center, CasinoLocalization.LocFmt("$cas_bet_custom_selected_msg", entered));
                return;
            }

            // Poker direct staged bet:
            if (s_activeTable.Phase == TablePhase.WaitingForBets || s_activeTable.Phase == TablePhase.ShowdownResult)
            {
                DismissPokerResultModal();
                int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
                int existing = (mySeatIdx >= 0 && s_activeTable.Phase == TablePhase.WaitingForBets)
                    ? s_activeTable.Seats[mySeatIdx].TotalBet
                    : 0;

                if (entered > existing)
                {
                    int delta = entered - existing;
                    int myChips = CasinoChipSystem.CountChips(local);
                    if (myChips <= 0)
                    {
                        local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                        CloseCustomBetModal();
                        return;
                    }
                    int spend = Mathf.Min(delta, myChips);
                    if (CasinoChipSystem.TrySpendChips(local, spend))
                    {
                        CasinoMusicAndSfx.PlayChipClink();
                        s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPlaceBet, 0, spend);
                    }
                }
                else if (entered < existing && s_activeTable.Phase == TablePhase.WaitingForBets)
                {
                    CasinoMusicAndSfx.PlayChipClink();
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActSetExactBet, 0, entered);
                }
            }

            CloseCustomBetModal();
        }

        // ====================================================================
        // LIVE VIEW REFRESH
        // ====================================================================
        private static void SetButtonNineSlice(Button btn, string spriteRes)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img == null) return;
            Sprite sp = CasinoAssetAtlas.GetNineSliceSprite(spriteRes, 18f);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
            }
        }

        private static void RefreshView()
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;

            CasinoGameKind kind = s_activeTable.GameKind;
            int myChips = CasinoChipSystem.CountChips(local);
            int myCoins = CasinoChipSystem.CountCoins(local);

            bool isVipPoker = (kind == CasinoGameKind.Poker) &&
                              (s_activeTable.IsHighStakesPoker || s_activeTable.IsDedicatedVipPokerTable);
            string titleTok = kind == CasinoGameKind.Roulette ? "$cas_roul_title"
                            : kind == CasinoGameKind.Blackjack ? "$cas_bj_title"
                            : kind == CasinoGameKind.Poker ? (isVipPoker ? "$cas_pk_title_vip" : "$cas_pk_title")
                            : kind == CasinoGameKind.Dice ? "$cas_dice_title"
                            : "$cas_slot_title";

            s_titleText.text = CasinoLocalization.Loc(titleTok);

            if (s_pokerModeSwitcherRoot != null)
            {
                bool showModeTabs = (kind == CasinoGameKind.Poker) && !s_activeTable.IsDedicatedVipPokerTable;
                s_pokerModeSwitcherRoot.SetActive(showModeTabs);
                if (kind == CasinoGameKind.Poker && isVipPoker != s_lastSyncedPokerVipMode)
                {
                    s_lastSyncedPokerVipMode = isVipPoker;
                    if (isVipPoker && s_selectedChipDenom < CasinoMultiplayerTable.HighStakesPokerMinBet)
                    {
                        s_selectedChipDenom = CasinoMultiplayerTable.HighStakesPokerMinBet;
                    }
                    else if (!isVipPoker && s_selectedChipDenom > CasinoMultiplayerTable.StandardPokerMaxHandBet)
                    {
                        s_selectedChipDenom = 100;
                    }
                }
                if (showModeTabs)
                {
                    bool canSwitchMode = (s_activeTable.Phase != TablePhase.InProgress);
                    s_btnPokerModeStd.interactable = canSwitchMode;
                    s_btnPokerModeVip.interactable = canSwitchMode;
                    s_btnPokerModeStdText.text = CasinoLocalization.Loc("$cas_pk_mode_std");
                    s_btnPokerModeVipText.text = CasinoLocalization.Loc("$cas_pk_mode_vip");
                    SetButtonNineSlice(s_btnPokerModeStd, !isVipPoker ? "Ui_BtnEmerald.png" : "Ui_BtnSlate.png");
                    SetButtonNineSlice(s_btnPokerModeVip, isVipPoker ? "Ui_BtnGold.png" : "Ui_BtnSlate.png");
                }
            }
            s_freelookHintText.text = CasinoLocalization.Loc("$cas_ui_freelook_hint");
            s_closeBtnText.text = "✕  " + CasinoLocalization.Loc("$cas_ui_close");
            s_balanceText.text = string.Format("<color=#FFD858><b>{0:N0}</b></color> <size=15><color=#D8C89C>{1}  ({2}: {3:N0})</color></size>",
                myChips, CasinoLocalization.Loc("$cas_ui_chips"), CasinoLocalization.Loc("$cas_ui_coins"), myCoins);

            if (s_recenterViewBtnObj != null)
            {
                bool showRecenter = CasinoSeatedCamera.HasHeadOffset && !CasinoSeatedCamera.IsFreelooking;
                s_recenterViewBtnObj.SetActive(showRecenter);
                if (showRecenter && s_recenterViewBtnText != null)
                {
                    s_recenterViewBtnText.text = CasinoLocalization.Loc("$cas_ui_center_view") + " [R]";
                }
            }

            bool isStandardDenom = false;
            for (int i = 0; i < Denoms.Length; i++)
            {
                bool sel = (s_selectedChipDenom == Denoms[i]);
                if (sel) isStandardDenom = true;
                if (s_chipBtnRects[i] != null)
                {
                    s_chipBtnRects[i].anchoredPosition = new Vector2(-836f + i * 82f, sel ? -452f : -466f);
                    s_chipBtnRects[i].localScale = sel ? new Vector3(1.13f, 1.13f, 1f) : Vector3.one;
                }
                if (s_chipGlowRings[i] != null)
                {
                    s_chipGlowRings[i].SetActive(sel);
                }
            }

            bool isHighDenom = false;
            for (int i = 0; i < HighDenoms.Length; i++)
            {
                bool sel = (s_selectedChipDenom == HighDenoms[i]);
                if (sel) isHighDenom = true;
                if (s_highChipBtnRects[i] != null)
                {
                    s_highChipBtnRects[i].localScale = sel ? new Vector3(1.13f, 1.13f, 1f) : Vector3.one;
                }
                if (s_highChipGlowRings[i] != null)
                {
                    s_highChipGlowRings[i].SetActive(sel);
                }
            }

            bool showDrawer = s_highChipsDrawerOpen && (kind != CasinoGameKind.Dice);
            if (s_highChipsDrawerPanel != null && s_highChipsDrawerPanel.activeSelf != showDrawer)
            {
                s_highChipsDrawerPanel.SetActive(showDrawer);
            }

            if (s_highChipsToggleBtnText != null)
            {
                string arrow = showDrawer ? "▼" : "▲";
                s_highChipsToggleBtnText.text = isHighDenom
                    ? (arrow + " " + CasinoAssetAtlas.FormatChipShortLabel(s_selectedChipDenom))
                    : arrow;
                if (s_highChipsToggleBtnImg != null)
                {
                    string btnRes = (isHighDenom || showDrawer) ? "Ui_BtnGold.png" : "Ui_BtnSlate.png";
                    Sprite sp = CasinoAssetAtlas.GetNineSliceSprite(btnRes, 18f);
                    if (sp != null) { s_highChipsToggleBtnImg.sprite = sp; s_highChipsToggleBtnImg.type = Image.Type.Sliced; }
                }
            }

            // Custom Bet Button right next to [▲]
            if (s_customBetOpenBtnText != null)
            {
                bool customActive = !isStandardDenom && !isHighDenom;
                s_customBetOpenBtnText.text = customActive
                    ? CasinoLocalization.LocFmt("$cas_bet_custom_active", s_selectedChipDenom)
                    : CasinoLocalization.Loc("$cas_bet_custom_btn");
                if (s_customBetOpenBtnImg != null)
                {
                    Sprite sp = CasinoAssetAtlas.GetNineSliceSprite(customActive ? "Ui_BtnGold.png" : "Ui_BtnSlate.png", 18f);
                    if (sp != null) { s_customBetOpenBtnImg.sprite = sp; s_customBetOpenBtnImg.type = Image.Type.Sliced; }
                }
            }

            if (IsCustomBetModalOpen)
            {
                RefreshCustomBetModal(kind, myChips);
            }

            s_btnAddBetText.text = CasinoLocalization.Loc("$cas_ui_add_bet") + " (+" + s_selectedChipDenom + ")";
            s_btnClearBetText.text = CasinoLocalization.Loc("$cas_roul_clear");
            s_btnBjHitText.text = CasinoLocalization.Loc("$cas_bj_hit");
            s_btnBjStandText.text = CasinoLocalization.Loc("$cas_bj_stand");
            s_btnBjDoubleText.text = CasinoLocalization.Loc("$cas_bj_double");
            if (s_btnBjSplitText != null) s_btnBjSplitText.text = CasinoLocalization.Loc("$cas_bj_split");
            if (s_btnBjInsuranceText != null) s_btnBjInsuranceText.text = CasinoLocalization.Loc("$cas_bj_insurance");
            if (s_btnBjSurrenderText != null) s_btnBjSurrenderText.text = CasinoLocalization.Loc("$cas_bj_surrender");
            s_pkFoldBtnText.text = CasinoLocalization.Loc("$cas_pk_fold");

            if (kind == CasinoGameKind.Slots)
            {
                s_bannerText.text = s_slotOutcomeText != null ? s_slotOutcomeText.text : "";
                s_preRoundControls.SetActive(false);
                s_bjTurnControls.SetActive(false);
                s_pkTurnControls.SetActive(false);
                s_slotControls.SetActive(true);

                s_slotBetText.text = string.Format("{0}\n<color=#FFD858><size=23><b>{1:N0}</b></size></color>",
                    CasinoLocalization.Loc("$cas_ui_bet"), s_slotBet);
                s_slotSpinBtnText.text = "★  " + CasinoLocalization.Loc("$cas_slot_spin") + "  ★";
                RefreshSlotsPaytableTexts();
                return;
            }

            s_slotControls.SetActive(false);

            // Refresh Top-Bar 1-Click Seat Switcher Pills (Seats 1..4)
            long myId = local.GetPlayerID();
            int mySeatIdx = s_activeTable.FindSeatForPlayer(myId);
            CasinoSeatSnapshot mySeat = (mySeatIdx >= 0) ? s_activeTable.Seats[mySeatIdx] : null;
            TablePhase phase = s_activeTable.Phase;

            TrackLastPlayedRoundBets(kind, phase, mySeat);

            // Banner text (with personal win/loss summary appended cleanly after Roulette/Dice stops!)
            string banner = !string.IsNullOrEmpty(s_activeTable.TableBannerText) ? s_activeTable.TableBannerText : "";
            if ((kind == CasinoGameKind.Roulette || kind == CasinoGameKind.Dice) &&
                phase == TablePhase.ShowdownResult && mySeat != null && mySeat.TotalBet > 0)
            {
                int net = mySeat.LastPayoutReturn - mySeat.TotalBet;
                if (net > 0)
                {
                    banner += "   •   <color=#58FF92><b>+" + net + "</b></color>";
                }
                else if (mySeat.LastPayoutReturn == 0)
                {
                    banner += "   •   <color=#FF8888>-" + mySeat.TotalBet + "</color>";
                }
            }
            s_bannerText.text = banner;

            for (int i = 0; i < CasinoMultiplayerTable.MaxSeats; i++)
            {
                CasinoSeatSnapshot s = s_activeTable.Seats[i];
                bool isMe = (s.PlayerId == myId && myId != 0);
                bool isFree = (s.PlayerId == 0);
                bool isTurn = (phase == TablePhase.InProgress && s_activeTable.ActiveTurnSeat == i);

                s_seatSwitchBtns[i].interactable = isFree && (phase != TablePhase.InProgress);
                Image pillImg = s_seatSwitchBtns[i].GetComponent<Image>();
                if (pillImg != null)
                {
                    string pillRes = isMe ? "Ui_BtnGold.png" : (isFree ? "Ui_BtnEmerald.png" : "Ui_BtnSlate.png");
                    Sprite sp = CasinoAssetAtlas.GetNineSliceSprite(pillRes, 18f);
                    if (sp != null) { pillImg.sprite = sp; pillImg.type = Image.Type.Sliced; }
                }

                if (isFree)
                {
                    s_seatSwitchTexts[i].text = string.Format("<color=#C8E8D0>{0} {1}</color>",
                        CasinoLocalization.Loc("$cas_ui_seat"), i + 1);
                }
                else
                {
                    string shortName = s.PlayerName.Length > 10 ? s.PlayerName.Substring(0, 10) : s.PlayerName;
                    s_seatSwitchTexts[i].text = string.Format("{0}<b>{1}: {2}</b> ({3})",
                        isTurn ? "►" : "", i + 1, shortName, s.TotalBet);
                }
            }

            if (kind == CasinoGameKind.Dice)
            {
                s_preRoundControls.SetActive(false);
                s_bjTurnControls.SetActive(false);
                s_pkTurnControls.SetActive(false);

                CasinoMonopolyEngine mono = s_activeTable.GetComponent<CasinoMonopolyEngine>();
                if (mono != null)
                {
                    s_bannerText.text = mono.StatusBanner;
                    bool iAmInOngoing = mono.IsPlayerInOngoingMatch(myId);
                    if (iAmInOngoing)
                    {
                        s_closeBtnText.text = "⏸  " + CasinoLocalization.Loc("$cas_ui_close");
                    }
                }
                CasinoMonopolyUI.UpdateAndRefresh(s_activeTable, Time.unscaledDeltaTime);
                return;
            }

            bool isPoker = (kind == CasinoGameKind.Poker);
            bool isCards = (kind == CasinoGameKind.Blackjack || isPoker);
            bool cardsStillFlying = isCards && IsAnyHudCardStillDealing();
            bool canBetNow = (phase == TablePhase.WaitingForBets || phase == TablePhase.ShowdownResult);
            bool myTurnNow = (phase == TablePhase.InProgress && mySeatIdx >= 0 && s_activeTable.ActiveTurnSeat == mySeatIdx && !cardsStillFlying);

            // Safety guard: if it ever becomes our Poker turn when we already have 0 Chips left (or hit the 10,000 Standard Poker cap!),
            // auto-declare All-In (0 extra chips) immediately so the hand runs out to Showdown without demanding impossible bets!
            int myPokerHandRoom = (isPoker && mySeat != null)
                ? Mathf.Max(0, s_activeTable.GetPokerMaxHandBet() - mySeat.TotalBet)
                : int.MaxValue;
            int myPokerEffChips = Mathf.Min(myChips, myPokerHandRoom);
            if (isPoker && myTurnNow && mySeat != null && !mySeat.Folded && !mySeat.AllIn && myPokerEffChips <= 0)
            {
                myTurnNow = false;
                if (s_zeroChipAllInSyncCooldown <= 0f)
                {
                    s_zeroChipAllInSyncCooldown = 0.45f;
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkAllIn, 0, 0);
                }
            }

            s_preRoundControls.SetActive(canBetNow);
            s_bjTurnControls.SetActive(kind == CasinoGameKind.Blackjack && myTurnNow);
            s_pkTurnControls.SetActive(isPoker && myTurnNow);

            if (canBetNow)
            {
                bool isBj = (kind == CasinoGameKind.Blackjack);
                bool isWaiting = (phase == TablePhase.WaitingForBets);
                if (s_bjSideBetRoot != null) s_bjSideBetRoot.SetActive(false);

                // During the 5-second ShowdownResult display, hide overlapping Deal/+Bet inputs over finished cards;
                // show ONLY «↻ Repeat Bet» (which immediately clears & places last round's chips!) and «New Round».
                if (s_btnAddBet != null) s_btnAddBet.gameObject.SetActive(isWaiting && isPoker);
                if (s_btnDealOrSpin != null) s_btnDealOrSpin.gameObject.SetActive(isWaiting);

                bool hasSavedRepeat = HasSavedRepeatBetForGame(kind);
                if (s_btnRepeatBet != null)
                {
                    s_btnRepeatBet.gameObject.SetActive(kind != CasinoGameKind.Dice);
                    s_btnRepeatBet.interactable = hasSavedRepeat;
                }
                if (s_btnRepeatBetText != null)
                {
                    s_btnRepeatBetText.text = CasinoLocalization.Loc("$cas_ui_repeat_bet");
                }
                if (s_btnClearBetText != null)
                {
                    s_btnClearBetText.text = CasinoLocalization.Loc(isWaiting ? "$cas_roul_clear" : "$cas_ui_next_round");
                }

                RectTransform stagedRt = s_myStagedBetText.GetComponent<RectTransform>();
                if (!isWaiting)
                {
                    s_myStagedBetText.text = "";
                }
                else if (isBj)
                {
                    if (stagedRt != null)
                    {
                        stagedRt.anchoredPosition = new Vector2(12f, -490f);
                        stagedRt.sizeDelta = new Vector2(672f, 44f);
                    }
                    int pairBet = mySeat != null ? mySeat.BjPairBet : 0;
                    int mainBet = mySeat != null ? mySeat.TotalBet : 0;
                    int t3Bet = mySeat != null ? mySeat.Bj21Plus3Bet : 0;

                    if (s_hoveredFeltCircleKind == 0)
                    {
                        s_myStagedBetText.text = CasinoLocalization.LocFmt("$cas_felt_hover_bj_main", mainBet, s_selectedChipDenom);
                    }
                    else if (s_hoveredFeltCircleKind == 1)
                    {
                        s_myStagedBetText.text = CasinoLocalization.LocFmt("$cas_felt_hover_bj_pair", pairBet, s_selectedChipDenom);
                    }
                    else if (s_hoveredFeltCircleKind == 2)
                    {
                        s_myStagedBetText.text = CasinoLocalization.LocFmt("$cas_felt_hover_bj_213", t3Bet, s_selectedChipDenom);
                    }
                    else
                    {
                        s_myStagedBetText.text = CasinoLocalization.LocFmt("$cas_bj_sep_bets_fmt",
                            pairBet > 0 ? "#FFD858" : "#9AA2AE", pairBet,
                            mainBet > 0 ? "#58FF98" : "#9AA2AE", mainBet,
                            t3Bet > 0 ? "#FFD858" : "#9AA2AE", t3Bet);
                    }
                }
                else
                {
                    if (stagedRt != null)
                    {
                        stagedRt.anchoredPosition = new Vector2(isPoker ? -80f : 12f, -490f);
                        stagedRt.sizeDelta = new Vector2(isPoker ? 488f : 672f, 44f);
                    }
                    int curBet = (mySeat != null) ? mySeat.TotalBet : 0;
                    if (isPoker && s_hoveredFeltCircleKind == 0)
                    {
                        s_myStagedBetText.text = CasinoLocalization.LocFmt("$cas_felt_hover_pk", curBet, s_selectedChipDenom);
                    }
                    else
                    {
                        s_myStagedBetText.text = string.Format("{0}: <color=#FFD858><b>{1:N0}</b></color>",
                            CasinoLocalization.Loc("$cas_ui_bet"), curBet);
                    }
                }

                string startTok = kind == CasinoGameKind.Roulette ? "$cas_roul_spin"
                                : kind == CasinoGameKind.Dice ? "$cas_dice_roll"
                                : isPoker ? "$cas_pk_deal"
                                : "$cas_bj_deal";
                s_btnDealOrSpinText.text = "★  " + CasinoLocalization.Loc(startTok) + "  ★";
            }

            if (kind == CasinoGameKind.Blackjack && myTurnNow && mySeat != null)
            {
                bool onSplitHand = mySeat.HasSplit && (mySeat.ActiveHandIndex == 1);
                List<int> activeHand = onSplitHand ? mySeat.SplitCards : mySeat.Cards;
                bool activeDoubled = onSplitHand ? mySeat.SplitDoubled : mySeat.Doubled;
                int activeBet = onSplitHand ? mySeat.SplitBet : mySeat.TotalBet;

                bool canDouble = (activeHand.Count == 2) && !activeDoubled && (activeBet > 0);
                if (s_btnBjDouble != null) s_btnBjDouble.interactable = canDouble;

                bool canSplit = !mySeat.HasSplit && mySeat.Cards.Count == 2 && !mySeat.Doubled &&
                                !mySeat.Surrendered && CasinoCardEngine.CanSplitBlackjackCards(mySeat.Cards);
                if (s_btnBjSplit != null) s_btnBjSplit.gameObject.SetActive(canSplit);

                bool dealerShowsAce = s_activeTable.DealerCards.Count > 0 &&
                                      CasinoCardEngine.CardRank(s_activeTable.DealerCards[0]) == 12;
                bool canInsure = dealerShowsAce && mySeat.InsuranceBet == 0 && !mySeat.InsuranceDecided &&
                                 !mySeat.HasSplit && mySeat.Cards.Count == 2 && !mySeat.Doubled && !mySeat.Surrendered;
                if (s_btnBjInsurance != null)
                {
                    s_btnBjInsurance.gameObject.SetActive(canInsure);
                    if (canInsure && s_btnBjInsuranceText != null)
                    {
                        int insCost = Mathf.Max(1, mySeat.TotalBet / 2);
                        s_btnBjInsuranceText.text = CasinoLocalization.Loc("$cas_bj_insurance") + " (" + insCost + ")";
                    }
                }

                bool canSurrender = !mySeat.HasSplit && mySeat.Cards.Count == 2 && !mySeat.Doubled &&
                                    !mySeat.Surrendered && mySeat.InsuranceBet == 0;
                if (s_btnBjSurrender != null) s_btnBjSurrender.gameObject.SetActive(canSurrender);
            }

            if (kind == CasinoGameKind.Roulette)
            {
                RefreshRouletteHud(mySeat, phase);
            }
            else if (isCards)
            {
                RefreshCardHud(isPoker, phase, mySeatIdx, mySeat, myChips);
            }
        }

        private static void RefreshCustomBetModal(CasinoGameKind kind, int myChips)
        {
            int minB = GetMinBet();
            int maxB = GetMaxBet();
            int rate = CasinoConfig.CoinsPerChip != null ? Mathf.Max(1, CasinoConfig.CoinsPerChip.Value) : 10;
            int entered = ParseCustomBetInput();
            bool isCellMode = (kind == CasinoGameKind.Roulette || kind == CasinoGameKind.Dice || kind == CasinoGameKind.Blackjack);
            bool isVipUnlimPoker = (kind == CasinoGameKind.Poker && s_activeTable != null &&
                                    (s_activeTable.IsHighStakesPoker || s_activeTable.IsDedicatedVipPokerTable));

            s_customBetTitleText.text = CasinoLocalization.Loc("$cas_bet_custom_title");
            if (isCellMode)
            {
                s_customBetHintText.text = CasinoLocalization.LocFmt("$cas_bet_custom_hint_chip", maxB);
            }
            else if (isVipUnlimPoker)
            {
                s_customBetHintText.text = CasinoLocalization.LocFmt("$cas_bet_custom_hint_direct_unlim", minB);
            }
            else
            {
                s_customBetHintText.text = CasinoLocalization.LocFmt("$cas_bet_custom_hint_direct_range", minB, maxB);
            }
            s_customBetPreviewText.text = CasinoLocalization.LocFmt(
                "$cas_bet_custom_preview", entered, (long)entered * rate, myChips);

            int maxAllowed = Mathf.Clamp(myChips > 0 ? myChips : maxB, minB, maxB);
            s_customBetMaxPillText.text = "MAX (" + maxAllowed.ToString("N0", CultureInfo.InvariantCulture) + ")";

            s_customBetApplyBtn.interactable = entered > 0;
            s_customBetApplyBtnText.text = CasinoLocalization.LocFmt(
                isCellMode ? "$cas_bet_custom_apply_chip" : "$cas_bet_custom_apply_direct", Mathf.Max(GetMinBet(), entered));
            s_customBetCancelBtnText.text = CasinoLocalization.Loc("$cas_ui_cancel");
        }

        // ====================================================================
        // CARD GAMES HUD + REAL-TIME BLACKJACK COMPARISON + POKER MODAL
        // ====================================================================
        private static void RefreshCardHud(bool isPoker, TablePhase phase, int mySeatIdx, CasinoSeatSnapshot mySeat, int myInventoryChips)
        {
            s_pokerHighlightSet.Clear();
            int activePokerCategory = -1;
            string pokerDetailSuffix = "";

            if (isPoker && mySeat != null && mySeat.Cards.Count > 0 && !mySeat.Folded)
            {
                activePokerCategory = CasinoCardEngine.EvaluateHoldemForHelper(
                    mySeat.Cards, s_activeTable.CommunityCards, out pokerDetailSuffix, s_pokerHighlightSet);
            }

            // Detect card state transitions & schedule sequential staggered card dealing!
            StringBuilder sig = new StringBuilder(128);
            sig.Append((int)phase).Append('|').Append(s_activeTable.DealerRevealHole ? '1' : '0').Append('|');
            for (int i = 0; i < s_activeTable.DealerCards.Count; i++) sig.Append(s_activeTable.DealerCards[i]).Append(',');
            sig.Append('|');
            for (int i = 0; i < s_activeTable.CommunityCards.Count; i++) sig.Append(s_activeTable.CommunityCards[i]).Append(',');
            sig.Append('|');
            if (mySeat != null)
            {
                for (int i = 0; i < mySeat.Cards.Count; i++) sig.Append(mySeat.Cards[i]).Append(',');
                if (mySeat.HasSplit)
                {
                    sig.Append('/');
                    for (int i = 0; i < mySeat.SplitCards.Count; i++) sig.Append(mySeat.SplitCards[i]).Append(',');
                }
            }

            string curCardSig = sig.ToString();
            if (curCardSig != s_lastHudCardStateSig)
            {
                s_lastHudCardStateSig = curCardSig;
                StageSequentialHudCardTargets(isPoker, phase, mySeat);
            }

            bool anyCardsStillFlying = IsAnyHudCardStillDealing();
            int dCount = Mathf.Min(s_dealerMiniCards.Length, s_activeTable.DealerCards.Count);
            int myCount = (mySeat != null) ? Mathf.Min(s_myLargeCards.Length, mySeat.Cards.Count) : 0;
            int mySplitCount = (mySeat != null && mySeat.HasSplit) ? Mathf.Min(s_mySplitLargeCards.Length, mySeat.SplitCards.Count) : 0;

            // Position & highlight Poker vs Blackjack cards!
            if (isPoker)
            {
                if (s_bjGuideToggleBtnObj != null) s_bjGuideToggleBtnObj.SetActive(false);
                if (s_bjGuidePanel != null) s_bjGuidePanel.SetActive(false);
                if (s_bjResultPlaque != null) s_bjResultPlaque.SetActive(false);
                if (s_bjSideWinPlaque != null) s_bjSideWinPlaque.SetActive(false);
                if (s_mySplitHandHeader != null) s_mySplitHandHeader.text = "";
                RefreshPokerSeatsStrip(phase, Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L);

                for (int i = 0; i < dCount; i++)
                {
                    s_dealerMiniCards[i].GoldGlowBorder.SetActive(false);
                    s_dealerMiniCards[i].CardImage.color = Color.white;
                }

                for (int c = 0; c < 5; c++)
                {
                    GraphicalCardWidget bw = s_boardMiniCards[c];
                    if (c < s_activeTable.CommunityCards.Count)
                    {
                        int cid = s_activeTable.CommunityCards[c];
                        bool hl = s_pokerHighlightSet.Contains(cid);
                        if (bw.GlowImage != null) bw.GlowImage.color = new Color(1.0f, 0.84f, 0.24f, 0.94f);
                        bw.GoldGlowBorder.SetActive(hl && bw.DealAnimT >= 0.99f);
                        bw.TargetAnimatedPos = bw.BasePos + (hl ? new Vector2(0f, 6f) : Vector2.zero);
                    }
                    else
                    {
                        bw.GoldGlowBorder.SetActive(false);
                        bw.TargetAnimatedPos = bw.BasePos;
                    }
                }

                bool myFolded = (mySeat != null && mySeat.Folded && (phase == TablePhase.InProgress || phase == TablePhase.ShowdownResult));
                for (int i = 0; i < myCount; i++)
                {
                    GraphicalCardWidget mw = s_myLargeCards[i];
                    int cid = mySeat.Cards[i];
                    bool hl = !myFolded && s_pokerHighlightSet.Contains(cid);
                    float centerOff = i - (myCount - 1) * 0.5f;
                    mw.TargetAnimatedPos = new Vector2(centerOff * 78f, hl ? -364f : -374f);
                    mw.TargetRotZ = -centerOff * 2.5f;
                    mw.CardImage.color = myFolded ? new Color(0.60f, 0.66f, 0.74f, 0.52f) : Color.white;
                    if (mw.GlowImage != null)
                    {
                        mw.GlowImage.color = myFolded
                            ? new Color(0.62f, 0.84f, 1.00f, 0.30f)
                            : new Color(1.0f, 0.84f, 0.24f, 0.94f);
                    }
                    mw.GoldGlowBorder.SetActive((hl || myFolded) && mw.DealAnimT >= 0.99f);
                }
            }
            else
            {
                // BLACKJACK: Flat 3D felt circles glow directly on the tabletop; refresh Rules Cheat-Sheet & card glows!
                RefreshBlackjackRulesGuide(phase, mySeatIdx, mySeat);
                RefreshBlackjackVisualOutcomeAndCardGlows(phase, anyCardsStillFlying, mySeat, myCount, mySplitCount, dCount);
            }

            // 1) Dealer Header (Live landed-card score in Blackjack; Dealer Bet/Action + Pot readout in Poker)
            if (isPoker)
            {
                string dealerStatus = "";
                if (s_activeTable.DealerFolded)
                {
                    dealerStatus = " <color=#FF7878>(" + CasinoLocalization.Loc("$cas_pk_res_dealer_folded") + ")</color>";
                }
                else
                {
                    string actFmt = FormatPokerSeatActionShort(s_activeTable.DealerActionTag);
                    if (s_activeTable.DealerTotalBet > 0 || !string.IsNullOrEmpty(actFmt))
                    {
                        dealerStatus = string.Format(" <size=14><color=#D8E4F0>({0}: {1}{2})</color></size>",
                            CasinoLocalization.Loc("$cas_ui_bet"),
                            s_activeTable.DealerTotalBet,
                            !string.IsNullOrEmpty(actFmt) ? (" • " + actFmt) : "");
                    }
                }
                s_dealerMiniHeader.text = string.Format("{0}{1}  •  <color=#FFD858><b>{2}: {3:N0}</b></color>",
                    CasinoLocalization.Loc("$cas_ui_dealer"), dealerStatus,
                    CasinoLocalization.Loc("$cas_ui_pot"), s_activeTable.SharedPot);
            }
            else
            {
                bool dHasHidden;
                int dLandedTot = EvaluateLandedBlackjackWidgets(s_dealerMiniCards, dCount, out dHasHidden);
                string dBadge = "";
                if (dLandedTot > 0)
                {
                    if (dHasHidden)
                    {
                        dBadge = string.Format("   •   <color=#FFE078><b>[ {0} + ? ]</b></color>", dLandedTot);
                    }
                    else
                    {
                        string col = dLandedTot > 21 ? "#FF6464" : "#FFD858";
                        dBadge = string.Format("   •   <color={0}><size=23><b>[ {1} ]</b></size></color>", col, dLandedTot);
                    }
                }
                s_dealerMiniHeader.text = CasinoLocalization.Loc("$cas_ui_dealer") + dBadge;
            }

            s_boardMiniPanel.SetActive(isPoker);
            if (isPoker) s_boardMiniHeader.text = CasinoLocalization.Loc("$cas_ui_board");

            // 2) Player Hand Score (computed strictly from cards that have physically landed on screen!)
            RectTransform handHdrRt = s_myHandHeader.GetComponent<RectTransform>();
            if (mySeat != null && myCount > 0)
            {
                if (!isPoker)
                {
                    bool pHidden;
                    int landedPlayerTot = EvaluateLandedBlackjackWidgets(s_myLargeCards, myCount, out pHidden);
                    string scoreStr = landedPlayerTot > 0 ? landedPlayerTot.ToString() : "...";
                    string scoreCol = landedPlayerTot > 21 ? "#FF6464" : "#FFD858";

                    string statusLoc = "";
                    if (!anyCardsStillFlying)
                    {
                        string cleanMainTag = FormatCleanBlackjackStatusTag(mySeat.StatusTag);
                        if (!string.IsNullOrEmpty(cleanMainTag))
                        {
                            statusLoc = " <color=#FFE066>" + cleanMainTag + "</color>";
                        }
                    }

                    if (mySeat.HasSplit)
                    {
                        if (handHdrRt != null)
                        {
                            handHdrRt.anchoredPosition = new Vector2(-185f, -490f);
                            handHdrRt.sizeDelta = new Vector2(280f, 44f);
                        }
                        bool h1Active = (phase == TablePhase.InProgress && s_activeTable.ActiveTurnSeat == mySeatIdx && mySeat.ActiveHandIndex == 0);
                        s_myHandHeader.text = string.Format("{0}{1}: <color={2}><size=22><b>[{3}]</b></size></color> ({4}){5}",
                            h1Active ? "<color=#FFE868>► </color>" : "",
                            CasinoLocalization.Loc("$cas_bj_hand_1"), scoreCol, scoreStr, mySeat.TotalBet, statusLoc);

                        bool spHidden;
                        int landedSplitTot = EvaluateLandedBlackjackWidgets(s_mySplitLargeCards, mySplitCount, out spHidden);
                        string spScoreStr = landedSplitTot > 0 ? landedSplitTot.ToString() : "...";
                        string spScoreCol = landedSplitTot > 21 ? "#FF6464" : "#FFD858";
                        string spStatusLoc = "";
                        if (!anyCardsStillFlying)
                        {
                            string cleanSpTag = FormatCleanBlackjackStatusTag(mySeat.SplitStatusTag);
                            if (!string.IsNullOrEmpty(cleanSpTag))
                            {
                                spStatusLoc = " <color=#FFE066>" + cleanSpTag + "</color>";
                            }
                        }
                        bool h2Active = (phase == TablePhase.InProgress && s_activeTable.ActiveTurnSeat == mySeatIdx && mySeat.ActiveHandIndex == 1);
                        if (s_mySplitHandHeader != null)
                        {
                            s_mySplitHandHeader.text = string.Format("{0}{1}: <color={2}><size=22><b>[{3}]</b></size></color> ({4}){5}",
                                h2Active ? "<color=#FFE868>► </color>" : "",
                                CasinoLocalization.Loc("$cas_bj_hand_2"), spScoreCol, spScoreStr, mySeat.SplitBet, spStatusLoc);
                        }
                    }
                    else
                    {
                        if (handHdrRt != null)
                        {
                            handHdrRt.anchoredPosition = new Vector2(-70f, -490f);
                            handHdrRt.sizeDelta = new Vector2(420f, 44f);
                        }
                        if (s_mySplitHandHeader != null) s_mySplitHandHeader.text = "";

                        string extraTags = "";
                        if (mySeat.InsuranceBet > 0) extraTags += "  <size=14><color=#88F0B8>[Ins:" + mySeat.InsuranceBet + "]</color></size>";
                        s_myHandHeader.text = string.Format("{0}: <color={1}><size=24><b>[ {2} ]</b></size></color>   •   {3}: <b>{4:N0}</b>{5}{6}",
                            CasinoLocalization.Loc("$cas_ui_your_hand"), scoreCol, scoreStr,
                            CasinoLocalization.Loc("$cas_ui_bet"), mySeat.TotalBet, statusLoc, extraTags);
                    }
                }
                else
                {
                    if (handHdrRt != null)
                    {
                        handHdrRt.anchoredPosition = new Vector2(-70f, -490f);
                        handHdrRt.sizeDelta = new Vector2(420f, 44f);
                    }
                    if (s_mySplitHandHeader != null) s_mySplitHandHeader.text = "";

                    string actText = FormatPokerSeatActionShort(mySeat.StatusTag);
                    string statusLoc = !string.IsNullOrEmpty(actText) ? ("  <color=#FFE066>" + actText + "</color>") : "";
                    string betCol = (mySeat.Folded && (phase == TablePhase.InProgress || phase == TablePhase.ShowdownResult)) ? "#9EB4C8" : "#FFD858";
                    s_myHandHeader.text = string.Format("{0}: <color={1}><b>{2:N0}</b></color>{3}",
                        CasinoLocalization.Loc("$cas_ui_bet"), betCol, mySeat.TotalBet, statusLoc);
                }
            }
            else
            {
                s_myHandHeader.text = "";
                if (s_mySplitHandHeader != null) s_mySplitHandHeader.text = "";
            }

            // 3) Live Poker Hand Plaque & Collapsible 10-Hand Bronze Guide
            bool showLivePlaque = isPoker && activePokerCategory >= 0 && !anyCardsStillFlying;
            s_pokerLiveComboPlaque.SetActive(showLivePlaque);
            if (showLivePlaque)
            {
                string catName = CasinoLocalization.Loc("$cas_pk_hand_" + activePokerCategory);
                s_pokerLiveComboText.text = "★  " + CasinoLocalization.LocFmt("$cas_pk_now_you_have",
                    "<color=#FFE478><b>" + catName + "</b></color><color=#D8EED8>" + pokerDetailSuffix + "</color>") + "  ★";
            }

            if (isPoker)
            {
                s_pokerGuideToggleText.text = CasinoLocalization.Loc("$cas_pk_guide_toggle");
                s_pokerGuidePanel.SetActive(s_pokerGuideExpanded);
                if (s_pokerGuideExpanded)
                {
                    s_pokerGuideTitleText.text = CasinoLocalization.Loc("$cas_pk_guide_title");
                    string[] examples = new string[10]
                    {
                        "A  K  10  7  4",
                        "K♠ K♥  9  6  2",
                        "Q♠ Q♥  10♦ 10♣",
                        "J♠ J♥ J♦  8  3",
                        "6  7  8  9  10",
                        "A♥ J♥ 9♥ 5♥ 2♥",
                        "K♠ K♥ K♦  9♠ 9♥",
                        "A♠ A♥ A♦ A♣  K",
                        "7♠ 8♠ 9♠ 10♠ J♠",
                        "10♥ J♥ Q♥ K♥ A♥"
                    };

                    for (int row = 0; row < 10; row++)
                    {
                        int cat = 9 - row;
                        bool isCurrent = (cat == activePokerCategory);
                        string hName = CasinoLocalization.Loc("$cas_pk_hand_" + cat);

                        s_pokerGuideRowBgs[row].color = isCurrent
                            ? new Color(0.56f, 0.42f, 0.10f, 0.92f)
                            : new Color(0.10f, 0.12f, 0.14f, (row % 2 == 0) ? 0.55f : 0.32f);

                        s_pokerGuideRows[row].text = isCurrent
                            ? string.Format("<color=#FFE878><b>► {0}</b></color>  <size=12><color=#FFF4C8>{1}</color></size>", hName, examples[cat])
                            : string.Format("<color=#D4CCB8>{0}</color>  <size=12><color=#8F96A2>{1}</color></size>", hName, examples[cat]);
                    }
                }
            }

            // 4) Poker Turn Button Dynamic Amounts (Call / Raise / ALL-IN — respecting 10,000 cap in Standard Poker & unlimited in VIP!)
            if (isPoker && phase == TablePhase.InProgress && mySeat != null && s_activeTable.ActiveTurnSeat == mySeatIdx)
            {
                int handRoom = Mathf.Max(0, s_activeTable.GetPokerMaxHandBet() - mySeat.TotalBet);
                int effChips = Mathf.Min(myInventoryChips, handRoom);
                int toCall = Mathf.Max(0, s_activeTable.CurrentStreetMaxBet - mySeat.StreetBet);
                if (toCall <= 0)
                {
                    s_pkCallBtnText.text = CasinoLocalization.Loc("$cas_pk_check");
                }
                else if (effChips > 0 && effChips < toCall)
                {
                    s_pkCallBtnText.text = CasinoLocalization.LocFmt("$cas_pk_call_allin", effChips);
                }
                else
                {
                    s_pkCallBtnText.text = CasinoLocalization.LocFmt("$cas_pk_call", Mathf.Min(toCall, handRoom));
                }

                int maxRaiseRoom = Mathf.Max(0, handRoom - toCall);
                int dispRaise = (maxRaiseRoom > 0) ? Mathf.Clamp(s_selectedChipDenom, 1, maxRaiseRoom) : 0;
                if (s_pkRaiseBtn != null)
                {
                    s_pkRaiseBtn.interactable = (maxRaiseRoom > 0) && (effChips > toCall) && (s_activeTable.RaisesThisStreet < 3);
                }
                s_pkRaiseBtnText.text = CasinoLocalization.LocFmt("$cas_pk_raise", dispRaise > 0 ? dispRaise : s_selectedChipDenom);
                if (s_pkAllInBtn != null)
                {
                    s_pkAllInBtn.interactable = effChips > 0;
                    s_pkAllInBtnText.text = "★ " + CasinoLocalization.LocFmt("$cas_pk_allin", effChips);
                }
            }

            // 5) Central Post-Hand Poker Result Notification Plaque!
            RefreshPokerResultModal(isPoker, phase, mySeat);
        }

        private static int EvaluateLandedBlackjackWidgets(GraphicalCardWidget[] arr, int count, out bool anyFaceDownLanded)
        {
            anyFaceDownLanded = false;
            s_tempVisibleCards.Clear();
            for (int i = 0; i < count; i++)
            {
                GraphicalCardWidget w = arr[i];
                if (w == null || !w.IsActiveSlot) continue;
                if (w.DelayTimer > 0.001f || w.DealAnimT < 0.78f) continue;

                if (w.DisplayedCardId < 0)
                {
                    anyFaceDownLanded = true;
                }
                else
                {
                    s_tempVisibleCards.Add(w.DisplayedCardId);
                }
            }

            if (s_tempVisibleCards.Count == 0) return 0;
            bool soft;
            return CasinoCardEngine.EvaluateBlackjackTotal(s_tempVisibleCards, out soft);
        }

        private static void SetButtonSpriteStyle(Button btn, string spriteName)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img == null) return;
            Sprite sp = CasinoAssetAtlas.GetNineSliceSprite(spriteName, 18f);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
            }
        }

        private static string FormatPokerSeatActionShort(string rawTag)
        {
            if (string.IsNullOrEmpty(rawTag)) return "";
            if (rawTag.StartsWith("+"))
            {
                return CasinoLocalization.LocFmt("$cas_pk_raise_tag_fmt", rawTag.Substring(1));
            }
            if (rawTag.StartsWith("$"))
            {
                return CasinoLocalization.Loc(rawTag);
            }
            return rawTag;
        }

        private static void RefreshPokerSeatsStrip(TablePhase phase, long myId)
        {
            if (s_pokerSeatsRoot == null || s_activeTable == null) return;

            for (int i = 0; i < CasinoMultiplayerTable.MaxSeats; i++)
            {
                PokerSeatPlaqueWidget w = s_pokerSeatPlaques[i];
                if (w == null || w.Root == null) continue;

                CasinoSeatSnapshot s = s_activeTable.Seats[i];
                if (s.PlayerId == 0)
                {
                    w.Group.alpha = 0.28f;
                    w.TranslucentFoldGlowImg.gameObject.SetActive(false);
                    w.ActiveTurnBorderObj.SetActive(false);
                    w.ChipIconImg.gameObject.SetActive(false);
                    w.NameText.text = string.Format("<color=#9EA6B2>{0} {1}</color>", CasinoLocalization.Loc("$cas_ui_seat"), i + 1);
                    w.BetText.text = "<color=#7D8590>" + CasinoLocalization.Loc("$cas_ui_empty_seat") + "</color>";
                    w.StatusText.text = "";
                    continue;
                }

                bool isMe = (s.PlayerId == myId && myId != 0);
                bool isTurn = (phase == TablePhase.InProgress && s_activeTable.ActiveTurnSeat == i);
                bool isFolded = s.Folded && (phase == TablePhase.InProgress || phase == TablePhase.ShowdownResult) && s.TotalBet > 0;

                if (isFolded)
                {
                    // Dimmed bet plaque + soft pulsing translucent glow when a player has folded!
                    w.Group.alpha = 0.52f;
                    w.TranslucentFoldGlowImg.gameObject.SetActive(true);
                    float pulse = 0.20f + 0.16f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.6f + i * 0.9f));
                    w.TranslucentFoldGlowImg.color = new Color(0.62f, 0.86f, 1.00f, pulse);
                }
                else
                {
                    w.Group.alpha = 1.0f;
                    w.TranslucentFoldGlowImg.gameObject.SetActive(false);
                }

                w.ActiveTurnBorderObj.SetActive(isTurn && !isFolded);
                w.ChipIconImg.gameObject.SetActive(s.TotalBet > 0);
                if (s.TotalBet > 0)
                {
                    w.ChipIconImg.sprite = CasinoAssetAtlas.GetBlankChipBadgeSprite(s.TotalBet);
                    w.ChipIconImg.color = isFolded ? new Color(0.72f, 0.80f, 0.90f, 0.72f) : Color.white;
                }

                string shortName = s.PlayerName.Length > 13 ? s.PlayerName.Substring(0, 13) : s.PlayerName;
                string nameCol = isFolded ? "#B4C4D4" : (isTurn ? "#FFE868" : (isMe ? "#FFD858" : "#F4EFE2"));
                w.NameText.text = string.Format("<color={0}><b>{1}{2}. {3}</b></color>",
                    nameCol, isTurn ? "► " : "", i + 1, shortName);

                string streetPart = (phase == TablePhase.InProgress && s.StreetBet > 0 && s.StreetBet != s.TotalBet)
                    ? (" <size=11><color=#B8C6B8>" + CasinoLocalization.LocFmt("$cas_pk_street_bet_fmt", s.StreetBet) + "</color></size>")
                    : "";
                string betCol = isFolded ? "#A6BED2" : "#FFD858";
                w.BetText.text = string.Format("{0}: <color={1}><b>{2:N0}</b></color>{3}",
                    CasinoLocalization.Loc("$cas_ui_bet"), betCol, s.TotalBet, streetPart);

                if (isFolded)
                {
                    w.StatusText.text = "<color=#BCE0FA><b>" + CasinoLocalization.Loc("$cas_pk_folded_badge") + "</b></color>";
                }
                else if (s.AllIn)
                {
                    w.StatusText.text = "<color=#FFAE38><b>★ " + CasinoLocalization.Loc("$cas_pk_allin_tag") + " ★</b></color>";
                }
                else if (isTurn)
                {
                    w.StatusText.text = "<color=#FFE868><b>" + CasinoLocalization.Loc("$cas_pk_thinking_badge") + "</b></color>";
                }
                else if (phase == TablePhase.WaitingForBets)
                {
                    w.StatusText.text = s.Ready
                        ? ("<color=#68F0A0><b>✓ " + CasinoLocalization.Loc("$cas_pk_ready_badge") + "</b></color>")
                        : ("<color=#C8C0A8>" + CasinoLocalization.Loc("$cas_pk_waiting_badge") + "</color>");
                }
                else
                {
                    string act = FormatPokerSeatActionShort(s.StatusTag);
                    w.StatusText.text = !string.IsNullOrEmpty(act)
                        ? ("<color=#94F2B8><b>" + act + "</b></color>")
                        : "";
                }
            }
        }

        private static string FormatCleanBlackjackStatusTag(string rawTag)
        {
            if (string.IsNullOrEmpty(rawTag) || rawTag == "0") return "";
            int plainScore;
            if (int.TryParse(rawTag, NumberStyles.Integer, CultureInfo.InvariantCulture, out plainScore))
            {
                return ""; // Score is already displayed right before the bet as [ 13 ], avoid duplicate digit!
            }
            if (rawTag.StartsWith("$")) return CasinoLocalization.Loc(rawTag);
            return rawTag;
        }

        private static void RefreshBlackjackRulesGuide(TablePhase phase, int mySeatIdx, CasinoSeatSnapshot mySeat)
        {
            if (s_bjGuideToggleBtnObj == null || s_bjGuidePanel == null || s_activeTable == null) return;

            s_bjGuideToggleBtnObj.SetActive(true);
            s_bjGuideToggleText.text = CasinoLocalization.Loc("$cas_bj_guide_toggle");
            s_bjGuidePanel.SetActive(s_bjGuideExpanded);
            if (!s_bjGuideExpanded) return;

            s_bjGuideTitleText.text = CasinoLocalization.Loc("$cas_bj_guide_title");

            bool waitingNoMain = (phase == TablePhase.WaitingForBets) && (mySeat == null || mySeat.TotalBet <= 0);
            bool naturalMain = mySeat != null && !mySeat.HasSplit && !mySeat.Doubled && CasinoCardEngine.IsNaturalBlackjack(mySeat.Cards);
            bool pairActive = mySeat != null && ((phase == TablePhase.WaitingForBets && mySeat.BjPairBet > 0) || mySeat.BjPairWinReturn > 0);
            bool t3Active = mySeat != null && ((phase == TablePhase.WaitingForBets && mySeat.Bj21Plus3Bet > 0) || mySeat.Bj21Plus3WinReturn > 0);
            bool canSplitNow = phase == TablePhase.InProgress && mySeat != null && s_activeTable.ActiveTurnSeat == mySeatIdx &&
                               !mySeat.HasSplit && mySeat.Cards.Count == 2 && !mySeat.Doubled && !mySeat.Surrendered &&
                               CasinoCardEngine.CanSplitBlackjackCards(mySeat.Cards);
            bool splitActive = canSplitNow || (mySeat != null && mySeat.HasSplit);
            bool doubleActive = mySeat != null && (mySeat.Doubled || mySeat.SplitDoubled);
            bool dealerAce = phase == TablePhase.InProgress && s_activeTable.DealerCards.Count > 0 &&
                             CasinoCardEngine.CardRank(s_activeTable.DealerCards[0]) == 12;
            bool insActive = dealerAce || (mySeat != null && mySeat.InsuranceBet > 0);
            bool surrActive = mySeat != null && mySeat.Surrendered;

            bool[] rowHighlights = new bool[7]
            {
                waitingNoMain || naturalMain,
                pairActive,
                t3Active,
                splitActive,
                doubleActive,
                insActive,
                surrActive
            };

            for (int r = 0; r < 7; r++)
            {
                bool hl = rowHighlights[r];
                s_bjGuideRowBgs[r].color = hl
                    ? new Color(0.56f, 0.42f, 0.10f, 0.90f)
                    : new Color(0.10f, 0.12f, 0.14f, (r % 2 == 0) ? 0.56f : 0.34f);
                s_bjGuideRows[r].text = CasinoLocalization.Loc("$cas_bj_g_row" + r);
                s_bjGuideRows[r].color = hl ? new Color(1.0f, 0.94f, 0.62f, 1f) : new Color(0.95f, 0.91f, 0.80f, 1f);
            }
        }

        private static void RefreshBlackjackVisualOutcomeAndCardGlows(
            TablePhase phase, bool anyCardsStillFlying, CasinoSeatSnapshot mySeat, int myCount, int mySplitCount, int dCount)
        {
            bool showdownReady = (phase == TablePhase.ShowdownResult) && !anyCardsStillFlying && myCount >= 2 && dCount >= 2 && mySeat != null;

            // Show completely separate live Side-Bet Victory Lines («ПАРА» vs «21+3») as soon as opening cards land!
            if (s_bjSideWinPlaque != null)
            {
                bool pairWon = mySeat != null && mySeat.BjPairWinReturn > 0;
                bool t3Won = mySeat != null && mySeat.Bj21Plus3WinReturn > 0;
                bool showSideWin = !anyCardsStillFlying && (pairWon || t3Won) &&
                                   (phase == TablePhase.InProgress || phase == TablePhase.ShowdownResult);
                s_bjSideWinPlaque.SetActive(showSideWin);
                if (showSideWin && s_bjSideWinPlaqueText != null)
                {
                    List<string> lines = new List<string>(2);
                    if (pairWon)
                    {
                        string pLabel = (!string.IsNullOrEmpty(mySeat.BjPairWinTag) && mySeat.BjPairWinTag.StartsWith("$"))
                            ? CasinoLocalization.Loc(mySeat.BjPairWinTag)
                            : mySeat.BjPairWinTag;
                        int pairProfit = Mathf.Max(1, mySeat.BjPairWinReturn - mySeat.BjPairBet);
                        lines.Add("<color=#68FFA8>" + CasinoLocalization.LocFmt("$cas_bj_pair_won_fmt", pLabel, pairProfit) + "</color>");
                    }
                    if (t3Won)
                    {
                        string tLabel = (!string.IsNullOrEmpty(mySeat.Bj21Plus3WinTag) && mySeat.Bj21Plus3WinTag.StartsWith("$"))
                            ? CasinoLocalization.Loc(mySeat.Bj21Plus3WinTag)
                            : mySeat.Bj21Plus3WinTag;
                        int t3Profit = Mathf.Max(1, mySeat.Bj21Plus3WinReturn - mySeat.Bj21Plus3Bet);
                        lines.Add("<color=#FFE468>" + CasinoLocalization.LocFmt("$cas_bj_213_won_fmt", tLabel, t3Profit) + "</color>");
                    }
                    RectTransform swRt = s_bjSideWinPlaque.GetComponent<RectTransform>();
                    if (swRt != null) swRt.sizeDelta = new Vector2(650f, lines.Count > 1 ? 72f : 46f);
                    s_bjSideWinPlaqueText.text = string.Join("\n", lines.ToArray());
                }
            }

            Color emeraldWin = new Color(0.24f, 0.96f, 0.54f, 0.96f);
            Color goldNatural = new Color(1.00f, 0.85f, 0.24f, 0.98f);
            Color crimsonLose = new Color(0.92f, 0.22f, 0.24f, 0.94f);
            Color dimTint = new Color(0.76f, 0.72f, 0.72f, 1f);

            int playerState = 0; // 0=neutral, 1=win, 2=goldBJ/push, -1=lose/bust
            int splitState = 0;
            int dealerState = 0;
            string plaqueMsg = "";

            if (showdownReady)
            {
                bool pSoft, dSoft;
                int pTot = CasinoCardEngine.EvaluateBlackjackTotal(mySeat.Cards, out pSoft);
                int dTot = CasinoCardEngine.EvaluateBlackjackTotal(s_activeTable.DealerCards, out dSoft);
                bool pBJ = !mySeat.HasSplit && !mySeat.Doubled && (mySeat.Cards.Count == 2) && CasinoCardEngine.IsNaturalBlackjack(mySeat.Cards);
                bool dBJ = (s_activeTable.DealerCards.Count == 2) && CasinoCardEngine.IsNaturalBlackjack(s_activeTable.DealerCards);
                int mainWagered = mySeat.TotalBet + (mySeat.HasSplit ? mySeat.SplitBet : 0) + mySeat.InsuranceBet;
                int net = mySeat.LastPayoutReturn - mainWagered;

                if (mySeat.Surrendered)
                {
                    playerState = 2;
                    plaqueMsg = "<color=#FFE078>" + CasinoLocalization.LocFmt("$cas_bj_plaque_surrender", mySeat.TotalBet / 2) + "</color>";
                }
                else if (dBJ && mySeat.InsuranceBet > 0)
                {
                    playerState = pBJ ? 2 : -1;
                    dealerState = 2;
                    plaqueMsg = "<color=#58FF92>" + CasinoLocalization.LocFmt("$cas_bj_plaque_insured", mySeat.InsuranceBet * 2) + "</color>";
                }
                else if (mySeat.HasSplit)
                {
                    bool spSoft;
                    int spTot = CasinoCardEngine.EvaluateBlackjackTotal(mySeat.SplitCards, out spSoft);
                    playerState = (pTot > 21) ? -1 : ((dTot > 21 || pTot > dTot) ? 1 : (pTot == dTot ? 2 : -1));
                    splitState = (spTot > 21) ? -1 : ((dTot > 21 || spTot > dTot) ? 1 : (spTot == dTot ? 2 : -1));
                    dealerState = (dTot > 21) ? -1 : ((playerState < 0 && splitState < 0) ? 1 : 0);
                    string netStr = net >= 0 ? ("+" + net) : net.ToString(CultureInfo.InvariantCulture);
                    string colHex = net > 0 ? "#58FF92" : (net == 0 ? "#FFE066" : "#FF6E6E");
                    plaqueMsg = "<color=" + colHex + ">" +
                        CasinoLocalization.LocFmt("$cas_bj_plaque_split_fmt", pTot, spTot, dTot, mySeat.LastPayoutReturn, netStr) + "</color>";
                }
                else if (pTot > 21)
                {
                    playerState = -1;
                    dealerState = dTot <= 21 ? 1 : 0;
                    plaqueMsg = "<color=#FF6E6E>" + CasinoLocalization.LocFmt("$cas_bj_plaque_bust", pTot, mySeat.TotalBet) + "</color>";
                }
                else if (pBJ && !dBJ)
                {
                    playerState = 2;
                    dealerState = -1;
                    plaqueMsg = "<color=#FFE45E>" + CasinoLocalization.LocFmt("$cas_bj_plaque_bj", Mathf.Max(0, net)) + "</color>";
                }
                else if (dBJ && !pBJ)
                {
                    playerState = -1;
                    dealerState = 2;
                    plaqueMsg = "<color=#FF6E6E>" + CasinoLocalization.LocFmt("$cas_bj_plaque_dbj", mySeat.TotalBet) + "</color>";
                }
                else if (dTot > 21)
                {
                    playerState = 1;
                    dealerState = -1;
                    plaqueMsg = "<color=#58FF92>" + CasinoLocalization.LocFmt("$cas_bj_plaque_win_dbust", pTot, dTot, Mathf.Max(0, net)) + "</color>";
                }
                else if (pTot > dTot)
                {
                    playerState = 1;
                    dealerState = -1;
                    plaqueMsg = "<color=#58FF92>" + CasinoLocalization.LocFmt("$cas_bj_plaque_win", pTot, dTot, Mathf.Max(0, net)) + "</color>";
                }
                else if (pTot == dTot)
                {
                    playerState = 2;
                    dealerState = 2;
                    plaqueMsg = "<color=#FFE066>" + CasinoLocalization.LocFmt("$cas_bj_plaque_push", pTot, dTot, mySeat.LastPayoutReturn) + "</color>";
                }
                else
                {
                    playerState = -1;
                    dealerState = 1;
                    plaqueMsg = "<color=#FF6E6E>" + CasinoLocalization.LocFmt("$cas_bj_plaque_lose", pTot, dTot, mySeat.TotalBet) + "</color>";
                }
            }

            // Center Dealer's large cards horizontally and apply victory/bust glow
            for (int i = 0; i < dCount; i++)
            {
                GraphicalCardWidget dw = s_dealerMiniCards[i];
                float off = i - (dCount - 1) * 0.5f;
                float yLift = (dealerState > 0) ? -8f : -14f;
                dw.TargetAnimatedPos = new Vector2(off * 88f, yLift);
                dw.TargetRotZ = 0f;

                if (showdownReady && dealerState != 0)
                {
                    dw.GoldGlowBorder.SetActive(true);
                    if (dw.GlowImage != null)
                        dw.GlowImage.color = dealerState == 1 ? emeraldWin : (dealerState == 2 ? goldNatural : crimsonLose);
                    dw.CardImage.color = (dealerState < 0) ? dimTint : Color.white;
                }
                else
                {
                    dw.GoldGlowBorder.SetActive(false);
                    dw.CardImage.color = Color.white;
                }
            }

            bool hasSplit = (mySeat != null && mySeat.HasSplit);
            float mainCenterX = hasSplit ? -190f : 0f;
            float splitCenterX = 145f;
            float cardStep = hasSplit ? 58f : 88f;

            bool highlightActiveSplitHand0 = hasSplit && phase == TablePhase.InProgress && mySeat.ActiveHandIndex == 0;
            bool highlightActiveSplitHand1 = hasSplit && phase == TablePhase.InProgress && mySeat.ActiveHandIndex == 1;

            for (int i = 0; i < myCount; i++)
            {
                GraphicalCardWidget mw = s_myLargeCards[i];
                float off = i - (myCount - 1) * 0.5f;
                float yLift = (playerState > 0 || highlightActiveSplitHand0) ? -362f : -374f;
                mw.TargetAnimatedPos = new Vector2(mainCenterX + off * cardStep, yLift);
                mw.TargetRotZ = -off * (hasSplit ? 1.5f : 2.2f);

                if (showdownReady && playerState != 0)
                {
                    mw.GoldGlowBorder.SetActive(true);
                    if (mw.GlowImage != null)
                        mw.GlowImage.color = playerState == 1 ? emeraldWin : (playerState == 2 ? goldNatural : crimsonLose);
                    mw.CardImage.color = (playerState < 0) ? dimTint : Color.white;
                }
                else if (highlightActiveSplitHand0)
                {
                    mw.GoldGlowBorder.SetActive(mw.DealAnimT >= 0.99f);
                    if (mw.GlowImage != null) mw.GlowImage.color = goldNatural;
                    mw.CardImage.color = Color.white;
                }
                else
                {
                    mw.GoldGlowBorder.SetActive(false);
                    mw.CardImage.color = Color.white;
                }
            }

            for (int i = 0; i < mySplitCount; i++)
            {
                GraphicalCardWidget sw = s_mySplitLargeCards[i];
                float off = i - (mySplitCount - 1) * 0.5f;
                float yLift = (splitState > 0 || highlightActiveSplitHand1) ? -362f : -374f;
                sw.TargetAnimatedPos = new Vector2(splitCenterX + off * cardStep, yLift);
                sw.TargetRotZ = -off * 1.5f;

                if (showdownReady && splitState != 0)
                {
                    sw.GoldGlowBorder.SetActive(true);
                    if (sw.GlowImage != null)
                        sw.GlowImage.color = splitState == 1 ? emeraldWin : (splitState == 2 ? goldNatural : crimsonLose);
                    sw.CardImage.color = (splitState < 0) ? dimTint : Color.white;
                }
                else if (highlightActiveSplitHand1)
                {
                    sw.GoldGlowBorder.SetActive(sw.DealAnimT >= 0.99f);
                    if (sw.GlowImage != null) sw.GlowImage.color = goldNatural;
                    sw.CardImage.color = Color.white;
                }
                else
                {
                    sw.GoldGlowBorder.SetActive(false);
                    sw.CardImage.color = Color.white;
                }
            }

            if (s_bjResultPlaque != null)
            {
                bool showBjPlaque = showdownReady && !string.IsNullOrEmpty(plaqueMsg);
                s_bjResultPlaque.SetActive(showBjPlaque);
                if (showBjPlaque && s_bjResultPlaqueText != null)
                {
                    s_bjResultPlaqueText.text = plaqueMsg;
                }
            }
        }

        private static void StageSequentialHudCardTargets(bool isPoker, TablePhase phase, CasinoSeatSnapshot mySeat)
        {
            int dealOrder = 0;
            float stepSec = isPoker ? 0.42f : CasinoMultiplayerTable.BlackjackCardDealInterval;
            int myCount = (mySeat != null) ? Mathf.Min(s_myLargeCards.Length, mySeat.Cards.Count) : 0;
            int mySplitCount = (!isPoker && mySeat != null && mySeat.HasSplit) ? Mathf.Min(s_mySplitLargeCards.Length, mySeat.SplitCards.Count) : 0;
            int dCount = Mathf.Min(s_dealerMiniCards.Length, s_activeTable.DealerCards.Count);
            bool hasSplit = (!isPoker && mySeat != null && mySeat.HasSplit);
            float mainCenterX = hasSplit ? -190f : 0f;
            float cardStep = isPoker ? 78f : (hasSplit ? 58f : 88f);

            // Authentic casino alternation for initial 2 cards: My Card 0 -> Dealer Card 0 -> My Card 1 -> Dealer Card 1
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass < myCount)
                {
                    float off = pass - (myCount - 1) * 0.5f;
                    StageSingleHudCard(s_myLargeCards[pass], mySeat.Cards[pass], 1f,
                        new Vector2(mainCenterX + off * cardStep, -374f), -off * 2.5f, stepSec, ref dealOrder);
                }
                if (pass < dCount)
                {
                    bool hideHole = (phase == TablePhase.InProgress && !s_activeTable.DealerRevealHole && (isPoker || pass >= 1));
                    Vector2 dPos = isPoker
                        ? s_dealerMiniCards[pass].BasePos
                        : new Vector2((pass - (dCount - 1) * 0.5f) * 88f, -14f);
                    StageSingleHudCard(s_dealerMiniCards[pass], hideHole ? -1 : s_activeTable.DealerCards[pass], 1f,
                        dPos, 0f, stepSec, ref dealOrder);
                }
            }

            // Extra player hit cards (index >= 2)
            for (int i = 2; i < myCount; i++)
            {
                float off = i - (myCount - 1) * 0.5f;
                StageSingleHudCard(s_myLargeCards[i], mySeat.Cards[i], 1f,
                    new Vector2(mainCenterX + off * cardStep, -374f), -off * 2.5f, stepSec, ref dealOrder);
            }
            for (int i = myCount; i < s_myLargeCards.Length; i++)
            {
                ClearSingleHudCard(s_myLargeCards[i]);
            }

            // Blackjack Split Hand cards (Hand 2)
            for (int i = 0; i < mySplitCount; i++)
            {
                float off = i - (mySplitCount - 1) * 0.5f;
                StageSingleHudCard(s_mySplitLargeCards[i], mySeat.SplitCards[i], 1f,
                    new Vector2(145f + off * 58f, -374f), -off * 1.5f, stepSec, ref dealOrder);
            }
            for (int i = mySplitCount; i < s_mySplitLargeCards.Length; i++)
            {
                ClearSingleHudCard(s_mySplitLargeCards[i]);
            }

            // Poker 5 Community Cards (Flop 0..2 -> Turn 3 -> River 4)
            if (isPoker)
            {
                int bCount = Mathf.Min(5, s_activeTable.CommunityCards.Count);
                for (int c = 0; c < 5; c++)
                {
                    if (c < bCount)
                    {
                        StageSingleHudCard(s_boardMiniCards[c], s_activeTable.CommunityCards[c], 1f,
                            s_boardMiniCards[c].BasePos, 0f, stepSec, ref dealOrder);
                    }
                    else
                    {
                        GraphicalCardWidget w = s_boardMiniCards[c];
                        w.IsActiveSlot = false;
                        w.DisplayedCardId = -999;
                        w.TargetCardId = -999;
                        w.Root.SetActive(true);
                        w.CardImage.sprite = CasinoAssetAtlas.GetCardSprite(-1);
                        w.CardImage.color = new Color(1f, 1f, 1f, 0.18f);
                        w.GoldGlowBorder.SetActive(false);
                        w.Rect.anchoredPosition = w.BasePos;
                        w.Rect.localScale = Vector3.one;
                    }
                }
            }

            // Extra Dealer draw cards (index >= 2)
            for (int i = 2; i < dCount; i++)
            {
                bool hideHole = (phase == TablePhase.InProgress && !s_activeTable.DealerRevealHole);
                Vector2 dPos = isPoker
                    ? s_dealerMiniCards[i].BasePos
                    : new Vector2((i - (dCount - 1) * 0.5f) * 88f, -14f);
                StageSingleHudCard(s_dealerMiniCards[i], hideHole ? -1 : s_activeTable.DealerCards[i], 1f,
                    dPos, 0f, stepSec, ref dealOrder);
            }
            for (int i = dCount; i < s_dealerMiniCards.Length; i++)
            {
                ClearSingleHudCard(s_dealerMiniCards[i]);
            }
        }

        private static void StageSingleHudCard(
            GraphicalCardWidget w, int cardId, float alpha, Vector2 targetPos, float rotZ, float stepSec, ref int dealOrder)
        {
            w.CardImage.color = new Color(1f, 1f, 1f, alpha);
            w.TargetAnimatedPos = targetPos;
            w.TargetRotZ = rotZ;

            if (w.IsActiveSlot)
            {
                if (w.TargetCardId != cardId)
                {
                    int prev = w.TargetCardId;
                    w.TargetCardId = cardId;
                    if (prev == -1 && cardId >= 0 && w.DealAnimT >= 0.98f)
                    {
                        // Smooth flip from face-down to face-up!
                        w.FlipAnimT = 0f;
                        w.FlipSwapped = false;
                    }
                    else
                    {
                        w.DisplayedCardId = cardId;
                        w.FlipAnimT = 1f;
                        w.FlipSwapped = true;
                        w.CardImage.sprite = CasinoAssetAtlas.GetCardSprite(cardId);
                    }
                }
                return;
            }

            w.IsActiveSlot = true;
            w.TargetCardId = cardId;
            w.DisplayedCardId = cardId;
            w.CardImage.sprite = CasinoAssetAtlas.GetCardSprite(cardId);
            w.DelayTimer = dealOrder * stepSec;
            w.DealAnimT = 0f;
            w.FlipAnimT = 1f;
            w.FlipSwapped = true;
            w.GoldGlowBorder.SetActive(false);
            w.Root.SetActive(false);
            dealOrder++;
        }

        private static void ClearSingleHudCard(GraphicalCardWidget w)
        {
            if (w == null) return;
            w.IsActiveSlot = false;
            w.DisplayedCardId = -999;
            w.TargetCardId = -999;
            w.DelayTimer = 0f;
            w.DealAnimT = 1f;
            w.FlipAnimT = 1f;
            w.FlipSwapped = true;
            if (w.GoldGlowBorder != null) w.GoldGlowBorder.SetActive(false);
            if (w.CardImage != null) w.CardImage.color = Color.white;
            if (w.Root != null) w.Root.SetActive(false);
        }

        private static void RefreshPokerResultModal(bool isPoker, TablePhase phase, CasinoSeatSnapshot mySeat)
        {
            if (s_pokerResultModal == null) return;

            bool shouldShow = isPoker &&
                              phase == TablePhase.ShowdownResult &&
                              s_activeTable.HandEndReason > 0 &&
                              s_activeTable.HandResultSeqId != s_dismissedPokerResultSeqId &&
                              s_pokerResultRevealDelay <= 0.01f &&
                              !IsAnyHudCardStillDealing();

            s_pokerResultModal.SetActive(shouldShow);
            if (!shouldShow) return;

            s_pkResOkBtnText.text = CasinoLocalization.Loc("$cas_pk_res_ok");

            int myBet = mySeat != null ? mySeat.TotalBet : 0;
            int myRet = mySeat != null ? mySeat.LastPayoutReturn : 0;
            int myNet = myRet - myBet;
            bool wonByFold = (s_activeTable.HandEndReason == 2);

            if (myNet > 0)
            {
                s_pkResHeadlineText.text = "<color=#58FF92>" +
                    CasinoLocalization.LocFmt(wonByFold ? "$cas_pk_res_victory_fold" : "$cas_pk_res_victory", myNet) +
                    "</color>";
            }
            else if (myRet > 0 && myNet == 0)
            {
                s_pkResHeadlineText.text = "<color=#FFE066>" +
                    CasinoLocalization.LocFmt("$cas_pk_res_split", myRet) +
                    "</color>";
            }
            else if (mySeat != null && mySeat.Folded && myBet > 0)
            {
                s_pkResHeadlineText.text = "<color=#FF9088>" +
                    CasinoLocalization.LocFmt("$cas_pk_res_folded", myBet) +
                    "</color>";
            }
            else
            {
                s_pkResHeadlineText.text = "<color=#FF6868>" +
                    CasinoLocalization.LocFmt("$cas_pk_res_defeat", Mathf.Max(0, -myNet)) +
                    "</color>";
            }

            string winHandStr = (s_activeTable.LastWinningCategory >= 0)
                ? CasinoLocalization.Loc("$cas_pk_hand_" + s_activeTable.LastWinningCategory)
                : CasinoLocalization.Loc("$cas_pk_res_dealer_folded");
            s_pkResWinnerLineText.text = CasinoLocalization.LocFmt("$cas_pk_res_winner_line",
                "<color=#FFD858><b>" + s_activeTable.LastWinnerNames + "</b></color>",
                "<color=#FFF0B8><b>" + winHandStr + "</b></color>");

            if (mySeat != null && mySeat.Cards.Count >= 2)
            {
                string myDet;
                int myCat = CasinoCardEngine.EvaluateHoldemForHelper(mySeat.Cards, s_activeTable.CommunityCards, out myDet, null);
                string myComboStr = mySeat.Folded
                    ? ("<color=#C89898>" + CasinoLocalization.Loc("$cas_pk_fold") + "</color>")
                    : ("<color=#FFE478><b>" + CasinoLocalization.Loc("$cas_pk_hand_" + Mathf.Max(0, myCat)) + "</b></color>" + myDet);
                s_pkResYourLineText.text = CasinoLocalization.LocFmt("$cas_pk_res_your_line", "\n" + myComboStr);

                for (int c = 0; c < 2; c++)
                {
                    s_pkResYourCardImgs[c].gameObject.SetActive(true);
                    s_pkResYourCardImgs[c].sprite = CasinoAssetAtlas.GetCardSprite(mySeat.Cards[c]);
                }
            }
            else
            {
                s_pkResYourLineText.text = "";
                s_pkResYourCardImgs[0].gameObject.SetActive(false);
                s_pkResYourCardImgs[1].gameObject.SetActive(false);
            }

            if (s_activeTable.DealerFolded || s_activeTable.DealerCards.Count < 2)
            {
                s_pkResDealerLineText.text = CasinoLocalization.LocFmt("$cas_pk_res_dealer_line",
                    "\n<color=#C89898>" + CasinoLocalization.Loc("$cas_pk_res_dealer_folded") + "</color>");
                for (int c = 0; c < 2; c++)
                {
                    s_pkResDealerCardImgs[c].gameObject.SetActive(true);
                    s_pkResDealerCardImgs[c].sprite = CasinoAssetAtlas.GetCardSprite(-1);
                }
            }
            else
            {
                string dDet;
                int dCat = CasinoCardEngine.EvaluateHoldemForHelper(s_activeTable.DealerCards, s_activeTable.CommunityCards, out dDet, null);
                string dComboStr = "<color=#9EE8FF><b>" + CasinoLocalization.Loc("$cas_pk_hand_" + Mathf.Max(0, dCat)) + "</b></color>" + dDet;
                s_pkResDealerLineText.text = CasinoLocalization.LocFmt("$cas_pk_res_dealer_line", "\n" + dComboStr);

                for (int c = 0; c < 2; c++)
                {
                    int cid = s_activeTable.DealerRevealHole ? s_activeTable.DealerCards[c] : -1;
                    s_pkResDealerCardImgs[c].gameObject.SetActive(true);
                    s_pkResDealerCardImgs[c].sprite = CasinoAssetAtlas.GetCardSprite(cid);
                }
            }
        }

        // ====================================================================
        // ROULETTE & DICE COMPACT HUD (ZERO PRE-FIRE + NUMBERLESS CHIP BADGES)
        // ====================================================================
        private static void RefreshRouletteHud(CasinoSeatSnapshot mySeat, TablePhase phase)
        {
            bool spinning = (phase == TablePhase.InProgress) || (s_roulAnimTimer > 0.05f);
            if (s_roulOutcomeBadgeText != null)
            {
                if (spinning)
                {
                    int idx = Mathf.Abs(Mathf.FloorToInt(Time.unscaledTime * 18f)) % 37;
                    int animNum = CasinoCardEngine.EuropeanWheelOrder[idx];
                    s_roulOutcomeBadgeText.text = FormatRouletteBallBadge(animNum, true);
                }
                else if (s_activeTable.LastOutcomeNumber >= 0 && phase == TablePhase.ShowdownResult)
                {
                    s_roulOutcomeBadgeText.text = FormatRouletteBallBadge(s_activeTable.LastOutcomeNumber, false);
                }
                else
                {
                    s_roulOutcomeBadgeText.text = "<color=#E2D2A6>0 – 36</color>";
                }
            }

            foreach (var kv in s_roulCells)
            {
                int code = kv.Key;
                BettingCellWidget cell = kv.Value;
                cell.Label.text = GetRouletteBaseLabel(code);

                int betAmt = 0;
                if (mySeat != null) mySeat.BetMap.TryGetValue(code, out betAmt);
                UpdateCellGraphicalChipBadge(cell, betAmt);
            }
        }

        private static string FormatRouletteBallBadge(int num, bool spinning)
        {
            string colHex = (num == 0) ? "#3CE874" : (CasinoCardEngine.IsRouletteRed(num) ? "#FF5C5C" : "#ECEFF8");
            return spinning
                ? string.Format("<color=#D0C094>⟳</color> <color={0}><b>{1}</b></color>", colHex, num)
                : string.Format("★ <color={0}><b>{1}</b></color> ★", colHex, num);
        }

        private static void UpdateCellGraphicalChipBadge(BettingCellWidget cell, int betAmt)
        {
            if (cell == null || cell.ChipBadgeRoot == null) return;
            if (betAmt <= 0)
            {
                cell.ChipBadgeRoot.SetActive(false);
                return;
            }

            cell.ChipBadgeRoot.SetActive(true);
            // Clean numberless chip medallion so dynamic bet amount text never overlaps baked digits!
            cell.ChipBadgeImg.sprite = CasinoAssetAtlas.GetBlankChipBadgeSprite(betAmt);
            cell.ChipBadgeText.fontSize = (betAmt >= 1000) ? 10 : 12;
            cell.ChipBadgeText.text = (betAmt >= 10000) ? ((betAmt / 1000) + "K") : betAmt.ToString(CultureInfo.InvariantCulture);
            cell.ChipBadgeText.color = (betAmt < 5) ? new Color(0.12f, 0.10f, 0.08f, 1f) : new Color(1f, 0.96f, 0.84f, 1f);
        }

        private static void RefreshSlotsPaytableTexts()
        {
            if (s_slotPaytableTitle != null) s_slotPaytableTitle.text = CasinoLocalization.Loc("$cas_slot_paytable");
            int[] mults = new int[6] { 3, 6, 15, 30, 60, 150 };
            for (int i = 0; i < 6; i++)
            {
                int sym = 5 - i;
                if (s_slotPaytableRowTexts[i] != null)
                {
                    s_slotPaytableRowTexts[i].text = string.Format("{0}   <color=#FFD858><b>x{1}</b></color>",
                        CasinoLocalization.Loc("$cas_slot_sym_" + sym), mults[sym]);
                }
            }
            if (s_slotPaytableRowTexts[6] != null)
                s_slotPaytableRowTexts[6].text = CasinoLocalization.Loc("$cas_slot_pair7") + "   <color=#FFD858><b>x5</b></color>";
            if (s_slotPaytableRowTexts[7] != null)
                s_slotPaytableRowTexts[7].text = CasinoLocalization.Loc("$cas_slot_pair0") + "   <color=#FFD858><b>x2</b></color>";
        }

        // ====================================================================
        // USER INTERACTION HANDLERS
        // ====================================================================
        private static void DismissPokerResultModal()
        {
            if (s_activeTable != null)
            {
                s_dismissedPokerResultSeqId = s_activeTable.HandResultSeqId;
            }
            if (s_pokerResultModal != null) s_pokerResultModal.SetActive(false);
        }

        private static void TrackLastPlayedRoundBets(CasinoGameKind kind, TablePhase phase, CasinoSeatSnapshot mySeat)
        {
            if (mySeat != null && phase == TablePhase.WaitingForBets)
            {
                if (kind == CasinoGameKind.Blackjack)
                {
                    if ((mySeat.TotalBet + mySeat.BjPairBet + mySeat.Bj21Plus3Bet) > 0)
                    {
                        s_pendingBjMainBet = mySeat.TotalBet;
                        s_pendingBjPairBet = mySeat.BjPairBet;
                        s_pendingBj21Plus3Bet = mySeat.Bj21Plus3Bet;
                    }
                }
                else if (kind == CasinoGameKind.Poker)
                {
                    if (mySeat.TotalBet > 0)
                    {
                        s_pendingPokerOpeningBet = mySeat.TotalBet;
                    }
                }
                else if (kind == CasinoGameKind.Roulette)
                {
                    if (mySeat.BetMap.Count > 0)
                    {
                        s_pendingRouletteBets.Clear();
                        foreach (var kv in mySeat.BetMap)
                        {
                            if (kv.Value > 0) s_pendingRouletteBets[kv.Key] = kv.Value;
                        }
                    }
                }
            }
            else if (phase == TablePhase.InProgress && s_prevRecordedPhase != TablePhase.InProgress)
            {
                if (kind == CasinoGameKind.Blackjack && (s_pendingBjMainBet + s_pendingBjPairBet + s_pendingBj21Plus3Bet) > 0)
                {
                    s_lastBjMainBet = s_pendingBjMainBet;
                    s_lastBjPairBet = s_pendingBjPairBet;
                    s_lastBj21Plus3Bet = s_pendingBj21Plus3Bet;
                }
                else if (kind == CasinoGameKind.Poker && s_pendingPokerOpeningBet > 0)
                {
                    s_lastPokerOpeningBet = s_pendingPokerOpeningBet;
                }
                else if (kind == CasinoGameKind.Roulette && s_pendingRouletteBets.Count > 0)
                {
                    s_lastRouletteBets.Clear();
                    foreach (var kv in s_pendingRouletteBets) s_lastRouletteBets[kv.Key] = kv.Value;
                }
            }
            s_prevRecordedPhase = phase;
        }

        private static bool HasSavedRepeatBetForGame(CasinoGameKind kind)
        {
            if (kind == CasinoGameKind.Blackjack) return (s_lastBjMainBet + s_lastBjPairBet + s_lastBj21Plus3Bet) > 0;
            if (kind == CasinoGameKind.Poker) return s_lastPokerOpeningBet > 0;
            if (kind == CasinoGameKind.Roulette) return s_lastRouletteBets.Count > 0;
            return false;
        }

        private static void OnRepeatLastBetsClicked()
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;
            if (s_activeTable.Phase == TablePhase.InProgress) return;

            CasinoGameKind kind = s_activeTable.GameKind;
            if (!HasSavedRepeatBetForGame(kind)) return;

            DismissPokerResultModal();
            bool wasShowdown = (s_activeTable.Phase == TablePhase.ShowdownResult);
            int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
            CasinoSeatSnapshot mySeat = (!wasShowdown && mySeatIdx >= 0) ? s_activeTable.Seats[mySeatIdx] : null;
            int availChips = CasinoChipSystem.CountChips(local);

            if (kind == CasinoGameKind.Blackjack)
            {
                int curMain = mySeat != null ? mySeat.TotalBet : 0;
                int curPair = mySeat != null ? mySeat.BjPairBet : 0;
                int cur213 = mySeat != null ? mySeat.Bj21Plus3Bet : 0;

                int addMain = Mathf.Max(0, s_lastBjMainBet - curMain);
                int addPair = Mathf.Max(0, s_lastBjPairBet - curPair);
                int add213 = Mathf.Max(0, s_lastBj21Plus3Bet - cur213);
                int totalNeed = addMain + addPair + add213;

                if (totalNeed > availChips)
                {
                    local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                    return;
                }

                if (wasShowdown)
                {
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActClearBets, 0, 0);
                }
                else
                {
                    if (s_lastBjMainBet == 0 && curMain > 0) s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjClearSingleCircle, 0, 0);
                    if (s_lastBjPairBet == 0 && curPair > 0) s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjClearSingleCircle, 1, 0);
                    if (s_lastBj21Plus3Bet == 0 && cur213 > 0) s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjClearSingleCircle, 2, 0);
                }

                if (addMain > 0 && CasinoChipSystem.TrySpendChips(local, addMain))
                {
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPlaceBet, 0, addMain);
                }
                if (addPair > 0 && CasinoChipSystem.TrySpendChips(local, addPair))
                {
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjPlaceSideBetPair, 0, addPair);
                }
                if (add213 > 0 && CasinoChipSystem.TrySpendChips(local, add213))
                {
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjPlaceSideBet21Plus3, 0, add213);
                }
                CasinoMusicAndSfx.PlayChipClink();
            }
            else if (kind == CasinoGameKind.Poker)
            {
                int targetOpen = Mathf.Clamp(s_lastPokerOpeningBet, GetMinBet(), GetMaxBet());
                int curBet = mySeat != null ? mySeat.TotalBet : 0;
                int add = Mathf.Max(0, targetOpen - curBet);
                if (add > availChips)
                {
                    local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                    return;
                }

                if (wasShowdown)
                {
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActClearBets, 0, 0);
                }
                else if (targetOpen < curBet)
                {
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActSetExactBet, 0, targetOpen);
                }

                if (add > 0 && CasinoChipSystem.TrySpendChips(local, add))
                {
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPlaceBet, 0, add);
                }
                CasinoMusicAndSfx.PlayChipClink();
            }
            else if (kind == CasinoGameKind.Roulette)
            {
                int totalNeed = 0;
                foreach (var kv in s_lastRouletteBets)
                {
                    int curCell = 0;
                    if (mySeat != null) mySeat.BetMap.TryGetValue(kv.Key, out curCell);
                    if (kv.Value > curCell) totalNeed += (kv.Value - curCell);
                }
                if (totalNeed > availChips)
                {
                    local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                    return;
                }

                if (wasShowdown)
                {
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActClearBets, 0, 0);
                }

                foreach (var kv in s_lastRouletteBets)
                {
                    int curCell = 0;
                    if (mySeat != null) mySeat.BetMap.TryGetValue(kv.Key, out curCell);
                    int delta = kv.Value - curCell;
                    if (delta > 0 && CasinoChipSystem.TrySpendChips(local, delta))
                    {
                        s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPlaceBet, kv.Key, delta);
                    }
                }
                CasinoMusicAndSfx.PlayChipClink();
            }
        }

        private static void OnPlaceTableBetClicked(int betCode)
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;
            if (s_activeTable.Phase != TablePhase.WaitingForBets) return;

            DismissPokerResultModal();

            int maxBet = GetMaxBet();
            int minBet = GetMinBet();
            int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
            int existing = (mySeatIdx >= 0 && s_activeTable.Phase == TablePhase.WaitingForBets)
                ? s_activeTable.Seats[mySeatIdx].TotalBet
                : 0;

            if (existing >= maxBet)
            {
                local.Message(MessageHud.MessageType.Center, CasinoLocalization.LocFmt("$cas_ui_max_bet_msg", maxBet));
                return;
            }

            int desiredDenom = s_selectedChipDenom;
            if (s_activeTable.GameKind == CasinoGameKind.Poker && (existing + desiredDenom) < minBet)
            {
                desiredDenom = minBet - existing;
            }

            int add = Mathf.Clamp(desiredDenom, 1, Mathf.Max(1, maxBet - existing));
            int avail = CasinoChipSystem.CountChips(local);
            if (s_activeTable.GameKind == CasinoGameKind.Poker && (existing + avail) < minBet)
            {
                local.Message(MessageHud.MessageType.Center, CasinoLocalization.LocFmt("$cas_pk_min_bet_msg", minBet));
                return;
            }
            if (avail > 0 && avail < add)
            {
                add = avail;
            }

            if (!CasinoChipSystem.TrySpendChips(local, add))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            CasinoMusicAndSfx.PlayChipClink();
            s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPlaceBet, betCode, add);
        }

        private static void OnClearTableBetsClicked()
        {
            if (s_activeTable == null) return;
            if (s_activeTable.Phase != TablePhase.WaitingForBets && s_activeTable.Phase != TablePhase.ShowdownResult) return;
            CasinoMusicAndSfx.PlayChipClink();
            s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActClearBets, 0, 0);
        }

        private static void OnClearSingleBlackjackCircleClicked(int circleKind)
        {
            if (s_activeTable == null || s_activeTable.GameKind != CasinoGameKind.Blackjack) return;
            if (s_activeTable.Phase != TablePhase.WaitingForBets) return;
            CasinoMusicAndSfx.PlayChipClink();
            s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjClearSingleCircle, circleKind, 0);
        }

        private static void OnPlaceBlackjackSideBetClicked(bool is21Plus3)
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null || s_activeTable.GameKind != CasinoGameKind.Blackjack) return;
            if (s_activeTable.Phase != TablePhase.WaitingForBets) return;

            int maxBet = GetMaxBet();
            int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
            int existing = 0;
            if (mySeatIdx >= 0 && s_activeTable.Phase == TablePhase.WaitingForBets)
            {
                existing = is21Plus3 ? s_activeTable.Seats[mySeatIdx].Bj21Plus3Bet : s_activeTable.Seats[mySeatIdx].BjPairBet;
            }

            if (existing >= maxBet)
            {
                local.Message(MessageHud.MessageType.Center, CasinoLocalization.LocFmt("$cas_ui_max_bet_msg", maxBet));
                return;
            }

            int add = Mathf.Clamp(s_selectedChipDenom, 1, Mathf.Max(1, maxBet - existing));
            int avail = CasinoChipSystem.CountChips(local);
            if (avail > 0 && avail < add) add = avail;

            if (!CasinoChipSystem.TrySpendChips(local, add))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            CasinoMusicAndSfx.PlayChipClink();
            int act = is21Plus3 ? CasinoMultiplayerTable.ActBjPlaceSideBet21Plus3 : CasinoMultiplayerTable.ActBjPlaceSideBetPair;
            s_activeTable.SendActionToOwner(act, 0, add);
        }

        private static void OnStartOrSpinTableClicked()
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;
            if (s_activeTable.Phase != TablePhase.WaitingForBets) return;

            DismissPokerResultModal();

            int minBet = GetMinBet();
            int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
            int curBet = (mySeatIdx >= 0 && s_activeTable.Phase == TablePhase.WaitingForBets)
                ? s_activeTable.Seats[mySeatIdx].TotalBet
                : 0;

            if (curBet < minBet && s_activeTable.GameKind == CasinoGameKind.Blackjack)
            {
                // In Blackjack, bets are placed directly onto the 3 table circles!
                s_bjMainCircleWarnFlashTimer = 1.6f;
                CasinoMusicAndSfx.PlayChipClink();
                local.Message(MessageHud.MessageType.Center, "$cas_bj_click_main_circle_msg");
                return;
            }

            if (curBet < minBet && s_activeTable.GameKind == CasinoGameKind.Poker)
            {
                int avail = CasinoChipSystem.CountChips(local);
                if ((curBet + avail) < minBet)
                {
                    local.Message(MessageHud.MessageType.Center, CasinoLocalization.LocFmt("$cas_pk_min_bet_msg", minBet));
                    return;
                }
                OnPlaceTableBetClicked(0);
                mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
                curBet = (mySeatIdx >= 0 && s_activeTable.Phase == TablePhase.WaitingForBets)
                    ? s_activeTable.Seats[mySeatIdx].TotalBet
                    : curBet;
                if (curBet < minBet && CasinoChipSystem.CountChips(local) <= 0 && curBet == 0)
                {
                    return;
                }
            }
            else if (curBet < minBet)
            {
                return;
            }

            CasinoMusicAndSfx.PlayCardDeal();
            s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActStartOrSpin, 0, 0);
        }

        private static void OnBlackjackDoubleClicked()
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;
            int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
            if (mySeatIdx < 0 || s_activeTable.ActiveTurnSeat != mySeatIdx) return;

            CasinoSeatSnapshot seat = s_activeTable.Seats[mySeatIdx];
            bool onSplitHand = seat.HasSplit && (seat.ActiveHandIndex == 1);
            List<int> activeHand = onSplitHand ? seat.SplitCards : seat.Cards;
            bool alreadyDoubled = onSplitHand ? seat.SplitDoubled : seat.Doubled;
            int cost = onSplitHand ? seat.SplitBet : seat.TotalBet;

            if (activeHand.Count != 2 || alreadyDoubled || cost <= 0) return;

            if (!CasinoChipSystem.TrySpendChips(local, cost))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            CasinoMusicAndSfx.PlayCardDeal();
            s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjDouble, 0, cost);
        }

        private static void OnBlackjackSplitClicked()
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;
            int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
            if (mySeatIdx < 0 || s_activeTable.ActiveTurnSeat != mySeatIdx) return;

            CasinoSeatSnapshot seat = s_activeTable.Seats[mySeatIdx];
            if (seat.HasSplit || seat.Cards.Count != 2 || seat.TotalBet <= 0 || !CasinoCardEngine.CanSplitBlackjackCards(seat.Cards))
            {
                return;
            }

            if (!CasinoChipSystem.TrySpendChips(local, seat.TotalBet))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            CasinoMusicAndSfx.PlayCardDeal();
            s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjSplit, 0, seat.TotalBet);
        }

        private static void OnBlackjackInsuranceClicked()
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;
            int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
            if (mySeatIdx < 0 || s_activeTable.ActiveTurnSeat != mySeatIdx) return;

            CasinoSeatSnapshot seat = s_activeTable.Seats[mySeatIdx];
            if (seat.InsuranceBet > 0 || seat.InsuranceDecided || seat.TotalBet <= 0) return;

            int insCost = Mathf.Max(1, seat.TotalBet / 2);
            if (!CasinoChipSystem.TrySpendChips(local, insCost))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            CasinoMusicAndSfx.PlayChipClink();
            s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjInsurance, 0, insCost);
        }

        private static void OnBlackjackSurrenderClicked()
        {
            if (s_activeTable == null) return;
            CasinoMusicAndSfx.PlayCardDeal();
            s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjSurrender, 0, 0);
        }

        private static void OnPokerCheckOrCallClicked()
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;
            int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
            if (mySeatIdx < 0 || s_activeTable.ActiveTurnSeat != mySeatIdx) return;

            CasinoSeatSnapshot seat = s_activeTable.Seats[mySeatIdx];
            int handRoom = Mathf.Max(0, s_activeTable.GetPokerMaxHandBet() - seat.TotalBet);
            int toCall = Mathf.Min(handRoom, Mathf.Max(0, s_activeTable.CurrentStreetMaxBet - seat.StreetBet));
            if (toCall <= 0)
            {
                CasinoMusicAndSfx.PlayChipClink();
                s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkCheckCall, 0, 0);
                return;
            }

            int myChips = Mathf.Min(CasinoChipSystem.CountChips(local), handRoom);
            if (myChips <= 0)
            {
                CasinoMusicAndSfx.PlayChipClink();
                s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkAllIn, 0, 0);
                return;
            }
            if (myChips < toCall)
            {
                if (CasinoChipSystem.TrySpendChips(local, myChips))
                {
                    CasinoMusicAndSfx.PlayChipClink();
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkAllIn, 0, myChips);
                }
                return;
            }

            if (!CasinoChipSystem.TrySpendChips(local, toCall))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            CasinoMusicAndSfx.PlayChipClink();
            s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkCheckCall, 0, toCall);
        }

        private static void OnPokerRaiseClicked()
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;
            int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
            if (mySeatIdx < 0 || s_activeTable.ActiveTurnSeat != mySeatIdx) return;
            if (s_activeTable.RaisesThisStreet >= 3)
            {
                OnPokerCheckOrCallClicked();
                return;
            }

            CasinoSeatSnapshot seat = s_activeTable.Seats[mySeatIdx];
            int handRoom = Mathf.Max(0, s_activeTable.GetPokerMaxHandBet() - seat.TotalBet);
            int toCall = Mathf.Min(handRoom, Mathf.Max(0, s_activeTable.CurrentStreetMaxBet - seat.StreetBet));
            int maxRaiseRoom = Mathf.Max(0, handRoom - toCall);
            if (maxRaiseRoom <= 0)
            {
                OnPokerCheckOrCallClicked();
                return;
            }

            int raiseBy = Mathf.Clamp(s_selectedChipDenom, 1, maxRaiseRoom);
            int totalSpend = toCall + raiseBy;

            int myChips = Mathf.Min(CasinoChipSystem.CountChips(local), handRoom);
            if (myChips <= 0)
            {
                CasinoMusicAndSfx.PlayChipClink();
                s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkAllIn, 0, 0);
                return;
            }
            if (myChips <= totalSpend)
            {
                if (CasinoChipSystem.TrySpendChips(local, myChips))
                {
                    CasinoMusicAndSfx.PlayWinChime(s_activeTable.transform.position, false);
                    s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkAllIn, 0, myChips);
                }
                return;
            }

            if (!CasinoChipSystem.TrySpendChips(local, totalSpend))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            CasinoMusicAndSfx.PlayChipClink();
            s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkRaise, 0, totalSpend);
        }

        private static void OnPokerAllInClicked()
        {
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;
            int mySeatIdx = s_activeTable.FindSeatForPlayer(local.GetPlayerID());
            if (mySeatIdx < 0 || s_activeTable.ActiveTurnSeat != mySeatIdx) return;

            CasinoSeatSnapshot seat = s_activeTable.Seats[mySeatIdx];
            int handRoom = Mathf.Max(0, s_activeTable.GetPokerMaxHandBet() - seat.TotalBet);
            int pushChips = Mathf.Min(CasinoChipSystem.CountChips(local), handRoom);
            if (pushChips <= 0)
            {
                CasinoMusicAndSfx.PlayChipClink();
                s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkAllIn, 0, 0);
                return;
            }

            if (!CasinoChipSystem.TrySpendChips(local, pushChips))
            {
                return;
            }

            CasinoMusicAndSfx.PlayWinChime(s_activeTable.transform.position, false);
            s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkAllIn, 0, pushChips);
        }

        private static void OnPullSlotLeverClicked()
        {
            if (s_slotSpinning) return;
            Player local = Player.m_localPlayer;
            if (local == null || s_activeTable == null) return;

            s_slotBet = Mathf.Clamp(s_slotBet, GetMinBet(), GetMaxBet());

            if (!CasinoChipSystem.TrySpendChips(local, s_slotBet))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            CasinoMusicAndSfx.PlayChipClink();
            s_slotFinalReels[0] = CasinoCardEngine.SpinSingleSlotReel();
            s_slotFinalReels[1] = CasinoCardEngine.SpinSingleSlotReel();
            s_slotFinalReels[2] = CasinoCardEngine.SpinSingleSlotReel();

            CasinoTableLiveVisuals live3D = s_activeTable.GetComponent<CasinoTableLiveVisuals>();
            if (live3D != null)
            {
                live3D.TriggerSlotSpin3D(s_slotFinalReels[0], s_slotFinalReels[1], s_slotFinalReels[2]);
            }

            s_slotSpinning = true;
            s_slotSpinTimer = 0f;
            s_slotTickAccum = 0f;
            if (s_slotOutcomeText != null) s_slotOutcomeText.text = "<color=#E2D2A6>⟳ ...</color>";
        }

        private static void FinishPersonalSlotSpin()
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            for (int r = 0; r < 3; r++)
            {
                if (s_slotHudReelImgs[r] != null)
                {
                    s_slotHudReelImgs[r].sprite = CasinoAssetAtlas.GetSlotSymbolSprite(s_slotFinalReels[r]);
                }
            }

            int totalRet = CasinoCardEngine.EvaluateSlotReturn(s_slotFinalReels[0], s_slotFinalReels[1], s_slotFinalReels[2], s_slotBet);
            int netProfit = totalRet - s_slotBet;
            if (netProfit != 0)
            {
                CasinoLedgerSystem.RecordCasinoDelta(local.GetPlayerName() ?? "Viking", -netProfit);
            }

            if (totalRet > 0)
            {
                CasinoChipSystem.GiveChips(local, totalRet);
                int bigThresh = CasinoConfig.BigWinAnnounceThresholdChips != null ? CasinoConfig.BigWinAnnounceThresholdChips.Value : 100;
                Vector3 pos = s_activeTable != null ? s_activeTable.transform.position : local.transform.position;
                CasinoMusicAndSfx.PlayWinChime(pos, netProfit >= bigThresh);

                string msg = CasinoLocalization.LocFmt("$cas_win_fmt", netProfit, totalRet);
                if (s_slotOutcomeText != null) s_slotOutcomeText.text = "<color=#58FF92><b>★ " + msg + " ★</b></color>";
                local.Message(MessageHud.MessageType.Center, msg);

                if (s_activeTable != null && netProfit >= bigThresh)
                {
                    s_activeTable.TriggerBigWinBroadcast(local.GetPlayerName() ?? "Viking", netProfit);
                }
            }
            else
            {
                if (s_slotOutcomeText != null)
                {
                    s_slotOutcomeText.text = "<color=#C89898>" + CasinoLocalization.LocFmt("$cas_lose_fmt", s_slotBet) + "</color>";
                }
            }
        }

        // ====================================================================
        // HUD CONSTRUCTION (1920x1080 NON-BLOCKING RDR2 LUXURY CASINO OVERLAY)
        // ====================================================================
        private static void EnsureBuilt()
        {
            if (s_canvasObj != null) return;

            s_canvasObj = CasinoUiBuilder.CreateFullscreenCanvas("DvergrCasino_GamesCanvas", 60, false);
            s_masterGroup = s_canvasObj.AddComponent<CanvasGroup>();

            Transform root = s_canvasObj.transform;

            // 1) Top Forged-Bronze Header Bar (y = +494, height = 72)
            GameObject topBar = CasinoUiBuilder.CreateOrnatePanel(root, "TopHeaderBar", new Vector2(0f, 494f), new Vector2(1876f, 72f), false);
            s_titleText = CasinoUiBuilder.CreateLabel(topBar.transform, "Title", "", 22, TextAnchor.MiddleLeft,
                new Color(1.0f, 0.86f, 0.42f), new Vector2(-650f, 15f), new Vector2(540f, 28f));

            // 1-Click Standard Poker (10–10K) vs VIP High-Stakes Poker (1,000+ Unlimited) Switcher right next to POKER title!
            s_pokerModeSwitcherRoot = new GameObject("PokerModeSwitcher", typeof(RectTransform));
            s_pokerModeSwitcherRoot.transform.SetParent(topBar.transform, false);
            s_btnPokerModeStd = CasinoUiBuilder.CreateStyledButton(s_pokerModeSwitcherRoot.transform, "BtnPkModeStd", "", 12,
                new Vector2(-668f, 15f), new Vector2(182f, 26f), CasinoBtnStyle.Emerald,
                () =>
                {
                    if (s_activeTable != null && s_activeTable.Phase != TablePhase.InProgress)
                    {
                        CasinoMusicAndSfx.PlayChipClink();
                        s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkSetHighStakesMode, 0, 0);
                    }
                });
            s_btnPokerModeStdText = s_btnPokerModeStd.GetComponentInChildren<Text>();

            s_btnPokerModeVip = CasinoUiBuilder.CreateStyledButton(s_pokerModeSwitcherRoot.transform, "BtnPkModeVip", "", 12,
                new Vector2(-478f, 15f), new Vector2(186f, 26f), CasinoBtnStyle.Slate,
                () =>
                {
                    if (s_activeTable != null && s_activeTable.Phase != TablePhase.InProgress)
                    {
                        CasinoMusicAndSfx.PlayChipClink();
                        s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkSetHighStakesMode, 1, 0);
                    }
                });
            s_btnPokerModeVipText = s_btnPokerModeVip.GetComponentInChildren<Text>();
            s_pokerModeSwitcherRoot.SetActive(false);

            // 1-Click Seat Switcher Pills (Seats 1..4) right under the game title!
            s_seatSwitcherRow = new GameObject("SeatSwitcherRow", typeof(RectTransform));
            s_seatSwitcherRow.transform.SetParent(topBar.transform, false);
            for (int s = 0; s < 4; s++)
            {
                int seatIdx = s;
                Button sb = CasinoUiBuilder.CreateStyledButton(s_seatSwitcherRow.transform, "BtnSeat_" + seatIdx, "", 12,
                    new Vector2(-854f + seatIdx * 136f, -15f), new Vector2(130f, 26f), CasinoBtnStyle.Slate,
                    () => { if (s_activeTable != null) s_activeTable.RequestSwitchSeatFromHud(seatIdx); });
                s_seatSwitchBtns[seatIdx] = sb;
                s_seatSwitchTexts[seatIdx] = sb.GetComponentInChildren<Text>();
            }

            s_bannerText = CasinoUiBuilder.CreateLabel(topBar.transform, "Banner", "", 19, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.90f, 0.48f), new Vector2(15f, 11f), new Vector2(640f, 28f));
            s_freelookHintText = CasinoUiBuilder.CreateLabel(topBar.transform, "FreelookHint", "", 13, TextAnchor.MiddleCenter,
                new Color(0.82f, 0.76f, 0.62f), new Vector2(15f, -14f), new Vector2(640f, 20f));

            Button recenterBtn = CasinoUiBuilder.CreateStyledButton(topBar.transform, "BtnRecenter", "", 14,
                new Vector2(375f, 0f), new Vector2(168f, 40f), CasinoBtnStyle.Slate, CasinoSeatedCamera.RecenterHeadView);
            s_recenterViewBtnObj = recenterBtn.gameObject;
            s_recenterViewBtnText = recenterBtn.GetComponentInChildren<Text>();

            CasinoUiBuilder.CreateSpriteIcon(topBar.transform, "HeaderChipIcon", CasinoAssetAtlas.GetChipSprite(100),
                new Vector2(484f, 0f), new Vector2(38f, 38f));
            s_balanceText = CasinoUiBuilder.CreateLabel(topBar.transform, "Balance", "", 20, TextAnchor.MiddleRight,
                Color.white, new Vector2(636f, 0f), new Vector2(306f, 44f));

            Button closeBtn = CasinoUiBuilder.CreateStyledButton(topBar.transform, "BtnStandUp", "✕", 16,
                new Vector2(855f, 0f), new Vector2(132f, 44f), CasinoBtnStyle.Crimson, Close);
            s_closeBtnText = closeBtn.GetComponentInChildren<Text>();

            // 2) Bottom Stitched-Leather & Bronze Control Bar Backdrop
            CasinoUiBuilder.CreateOrnatePanel(root, "BottomControlDock", new Vector2(0f, -492f), new Vector2(1876f, 88f), false);

            // Clean Round Chip Selector (Halo is Sibling 0 BEHIND Chip Image Sibling 1 — zero number overlap!)
            s_chipRackRoot = new GameObject("RoundChipSelector", typeof(RectTransform));
            s_chipRackRoot.transform.SetParent(root, false);
            for (int i = 0; i < Denoms.Length; i++)
            {
                int val = Denoms[i];
                GameObject slotContainer = new GameObject("RoundChipSlot_" + val, typeof(RectTransform));
                slotContainer.transform.SetParent(s_chipRackRoot.transform, false);
                RectTransform crt = slotContainer.GetComponent<RectTransform>();
                crt.anchoredPosition = new Vector2(-836f + i * 82f, -466f);
                crt.sizeDelta = new Vector2(76f, 76f);
                s_chipBtnRects[i] = crt;

                GameObject halo = new GameObject("CleanGoldHalo", typeof(RectTransform), typeof(Image));
                halo.transform.SetParent(slotContainer.transform, false);
                halo.GetComponent<RectTransform>().sizeDelta = new Vector2(96f, 96f);
                Image hImg = halo.GetComponent<Image>();
                hImg.sprite = CasinoAssetAtlas.GetCleanGoldHaloSprite();
                hImg.raycastTarget = false;
                s_chipGlowRings[i] = halo;

                GameObject chipFace = new GameObject("ChipFaceBtn", typeof(RectTransform), typeof(Image), typeof(Button));
                chipFace.transform.SetParent(slotContainer.transform, false);
                chipFace.GetComponent<RectTransform>().sizeDelta = new Vector2(74f, 74f);
                Image cImg = chipFace.GetComponent<Image>();
                cImg.sprite = CasinoAssetAtlas.GetChipSprite(val);
                cImg.preserveAspect = true;

                Button cBtn = chipFace.GetComponent<Button>();
                cBtn.targetGraphic = cImg;
                cBtn.onClick.AddListener(() =>
                {
                    s_selectedChipDenom = val;
                    s_highChipsDrawerOpen = false;
                    CasinoMusicAndSfx.PlayChipClink();
                });
            }

            // Up-Arrow Button [▲] right next to 100 Chip to expand High-Roller Chips (250 .. 1,000,000)
            s_highChipsToggleBtn = CasinoUiBuilder.CreateStyledButton(s_chipRackRoot.transform, "BtnToggleHighChips", "▲", 15,
                new Vector2(-416f, -490f), new Vector2(82f, 54f), CasinoBtnStyle.Slate,
                () =>
                {
                    s_highChipsDrawerOpen = !s_highChipsDrawerOpen;
                    CasinoMusicAndSfx.PlayChipClink();
                });
            s_highChipsToggleBtnImg = s_highChipsToggleBtn.GetComponent<Image>();
            s_highChipsToggleBtnText = s_highChipsToggleBtn.GetComponentInChildren<Text>();

            // Custom Bet Button right next to [▲]
            s_customBetOpenBtn = CasinoUiBuilder.CreateStyledButton(s_chipRackRoot.transform, "BtnOpenCustomBet", "", 14,
                new Vector2(-310f, -490f), new Vector2(118f, 54f), CasinoBtnStyle.Slate, OpenCustomBetModal);
            s_customBetOpenBtnImg = s_customBetOpenBtn.GetComponent<Image>();
            s_customBetOpenBtnText = s_customBetOpenBtn.GetComponentInChildren<Text>();

            BuildBottomActionControls(root);

            // 3) Game-Specific Non-Blocking HUD Layers
            BuildCardHudLayer(root);
            BuildRouletteHudLayer(root);
            BuildDiceHudLayer(root);
            BuildSlotsHudLayer(root);

            // 3.5) Popup High-Roller Chip Drawer (250 .. 1M) above the bottom chip rack
            BuildHighRollerChipsDrawer(root);

            // 4) Top-most Custom Bet Input Modal
            BuildCustomBetModal(root);

            s_canvasObj.SetActive(false);
        }

        private static void BuildBottomActionControls(Transform root)
        {
            // Pre-round controls
            s_preRoundControls = new GameObject("PreRoundControls", typeof(RectTransform));
            s_preRoundControls.transform.SetParent(root, false);

            s_myStagedBetText = CasinoUiBuilder.CreateLabel(s_preRoundControls.transform, "MyStagedBet", "", 17, TextAnchor.MiddleRight,
                Color.white, new Vector2(12f, -490f), new Vector2(672f, 44f));

            s_btnAddBet = CasinoUiBuilder.CreateStyledButton(s_preRoundControls.transform, "BtnAddBet", "", 16,
                new Vector2(268f, -490f), new Vector2(174f, 54f), CasinoBtnStyle.Emerald, () => OnPlaceTableBetClicked(0));
            s_btnAddBetText = s_btnAddBet.GetComponentInChildren<Text>();

            s_btnRepeatBet = CasinoUiBuilder.CreateStyledButton(s_preRoundControls.transform, "BtnRepeatBet", "", 15,
                new Vector2(440f, -490f), new Vector2(150f, 54f), CasinoBtnStyle.Slate, OnRepeatLastBetsClicked);
            s_btnRepeatBetText = s_btnRepeatBet.GetComponentInChildren<Text>();

            s_btnClearBet = CasinoUiBuilder.CreateStyledButton(s_preRoundControls.transform, "BtnClearBet", "", 15,
                new Vector2(600f, -490f), new Vector2(152f, 54f), CasinoBtnStyle.Crimson, OnClearTableBetsClicked);
            s_btnClearBetText = s_btnClearBet.GetComponentInChildren<Text>();

            s_btnDealOrSpin = CasinoUiBuilder.CreateStyledButton(s_preRoundControls.transform, "BtnDealOrSpin", "", 18,
                new Vector2(812f, -490f), new Vector2(248f, 58f), CasinoBtnStyle.Gold, OnStartOrSpinTableClicked);
            s_btnDealOrSpinText = s_btnDealOrSpin.GetComponentInChildren<Text>();

            // Blackjack Optional Pre-Deal Side Bets («Пара» / Perfect Pairs & «21+3») right above Deal buttons
            s_bjSideBetRoot = new GameObject("BjSideBetControls", typeof(RectTransform));
            s_bjSideBetRoot.transform.SetParent(s_preRoundControls.transform, false);

            s_btnBjSidePair = CasinoUiBuilder.CreateStyledButton(s_bjSideBetRoot.transform, "BtnSidePair", "", 15,
                new Vector2(516f, -428f), new Vector2(198f, 44f), CasinoBtnStyle.Slate, () => OnPlaceBlackjackSideBetClicked(false));
            s_btnBjSidePairText = s_btnBjSidePair.GetComponentInChildren<Text>();

            s_btnBjSide21Plus3 = CasinoUiBuilder.CreateStyledButton(s_bjSideBetRoot.transform, "BtnSide21Plus3", "", 15,
                new Vector2(728f, -428f), new Vector2(198f, 44f), CasinoBtnStyle.Slate, () => OnPlaceBlackjackSideBetClicked(true));
            s_btnBjSide21Plus3Text = s_btnBjSide21Plus3.GetComponentInChildren<Text>();

            // Blackjack Turn Controls (Hit, Stand, Double + contextual Split, Insurance, Surrender)
            s_bjTurnControls = new GameObject("BjTurnControls", typeof(RectTransform));
            s_bjTurnControls.transform.SetParent(root, false);

            Button bHit = CasinoUiBuilder.CreateStyledButton(s_bjTurnControls.transform, "BtnHit", "", 19,
                new Vector2(405f, -490f), new Vector2(190f, 56f), CasinoBtnStyle.Emerald,
                () => { s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjHit, 0, 0); });
            s_btnBjHitText = bHit.GetComponentInChildren<Text>();

            Button bStand = CasinoUiBuilder.CreateStyledButton(s_bjTurnControls.transform, "BtnStand", "", 19,
                new Vector2(608f, -490f), new Vector2(190f, 56f), CasinoBtnStyle.Crimson,
                () => { CasinoMusicAndSfx.PlayChipClink(); s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActBjStand, 0, 0); });
            s_btnBjStandText = bStand.GetComponentInChildren<Text>();

            s_btnBjDouble = CasinoUiBuilder.CreateStyledButton(s_bjTurnControls.transform, "BtnDouble", "", 18,
                new Vector2(816f, -490f), new Vector2(204f, 56f), CasinoBtnStyle.Gold, OnBlackjackDoubleClicked);
            s_btnBjDoubleText = s_btnBjDouble.GetComponentInChildren<Text>();

            s_btnBjSplit = CasinoUiBuilder.CreateStyledButton(s_bjTurnControls.transform, "BtnSplit", "", 16,
                new Vector2(405f, -428f), new Vector2(188f, 46f), CasinoBtnStyle.Gold, OnBlackjackSplitClicked);
            s_btnBjSplitText = s_btnBjSplit.GetComponentInChildren<Text>();

            s_btnBjInsurance = CasinoUiBuilder.CreateStyledButton(s_bjTurnControls.transform, "BtnInsurance", "", 15,
                new Vector2(608f, -428f), new Vector2(198f, 46f), CasinoBtnStyle.Emerald, OnBlackjackInsuranceClicked);
            s_btnBjInsuranceText = s_btnBjInsurance.GetComponentInChildren<Text>();

            s_btnBjSurrender = CasinoUiBuilder.CreateStyledButton(s_bjTurnControls.transform, "BtnSurrender", "", 16,
                new Vector2(816f, -428f), new Vector2(198f, 46f), CasinoBtnStyle.Slate, OnBlackjackSurrenderClicked);
            s_btnBjSurrenderText = s_btnBjSurrender.GetComponentInChildren<Text>();

            // Poker Turn Controls: [Check / Call]  [Raise (+N)]  [★ ALL-IN ★]  [Fold]
            s_pkTurnControls = new GameObject("PkTurnControls", typeof(RectTransform));
            s_pkTurnControls.transform.SetParent(root, false);

            Button pCall = CasinoUiBuilder.CreateStyledButton(s_pkTurnControls.transform, "BtnPkCall", "", 16,
                new Vector2(288f, -490f), new Vector2(174f, 56f), CasinoBtnStyle.Emerald, OnPokerCheckOrCallClicked);
            s_pkCallBtnText = pCall.GetComponentInChildren<Text>();

            Button pRaise = CasinoUiBuilder.CreateStyledButton(s_pkTurnControls.transform, "BtnPkRaise", "", 16,
                new Vector2(468f, -490f), new Vector2(172f, 56f), CasinoBtnStyle.Slate, OnPokerRaiseClicked);
            s_pkRaiseBtn = pRaise;
            s_pkRaiseBtnText = pRaise.GetComponentInChildren<Text>();

            s_pkAllInBtn = CasinoUiBuilder.CreateStyledButton(s_pkTurnControls.transform, "BtnPkAllIn", "", 17,
                new Vector2(666f, -490f), new Vector2(208f, 58f), CasinoBtnStyle.Gold, OnPokerAllInClicked);
            s_pkAllInBtnText = s_pkAllInBtn.GetComponentInChildren<Text>();

            Button pFold = CasinoUiBuilder.CreateStyledButton(s_pkTurnControls.transform, "BtnPkFold", "", 17,
                new Vector2(852f, -490f), new Vector2(148f, 56f), CasinoBtnStyle.Crimson,
                () => { CasinoMusicAndSfx.PlayCardDeal(); s_activeTable.SendActionToOwner(CasinoMultiplayerTable.ActPkFold, 0, 0); });
            s_pkFoldBtnText = pFold.GetComponentInChildren<Text>();

            // Personal Slot Machine Controls (clicking the Bet readout also opens Custom Bet Modal!)
            s_slotControls = new GameObject("SlotControls", typeof(RectTransform));
            s_slotControls.transform.SetParent(root, false);

            CasinoUiBuilder.CreateStyledButton(s_slotControls.transform, "BtnSlotMinus", "−", 26,
                new Vector2(352f, -490f), new Vector2(60f, 54f), CasinoBtnStyle.Crimson,
                () => { s_slotBet = Mathf.Max(GetMinBet(), s_slotBet - s_selectedChipDenom); CasinoMusicAndSfx.PlayChipClink(); });

            Button slotBetBtn = CasinoUiBuilder.CreateStyledButton(s_slotControls.transform, "SlotBetCustomBtn", "", 15,
                new Vector2(465f, -490f), new Vector2(146f, 54f), CasinoBtnStyle.Slate, OpenCustomBetModal);
            s_slotBetText = slotBetBtn.GetComponentInChildren<Text>();

            CasinoUiBuilder.CreateStyledButton(s_slotControls.transform, "BtnSlotPlus", "+", 26,
                new Vector2(578f, -490f), new Vector2(60f, 54f), CasinoBtnStyle.Emerald,
                () =>
                {
                    s_slotBet = Mathf.Min(GetMaxBet(), s_slotBet + s_selectedChipDenom);
                    CasinoMusicAndSfx.PlayChipClink();
                });

            Button sPull = CasinoUiBuilder.CreateStyledButton(s_slotControls.transform, "BtnPullLever", "", 20,
                new Vector2(778f, -490f), new Vector2(296f, 60f), CasinoBtnStyle.Gold, OnPullSlotLeverClicked);
            s_slotSpinBtnText = sPull.GetComponentInChildren<Text>();
        }

        private static void BuildCardHudLayer(Transform root)
        {
            s_cardHudLayer = new GameObject("CardHudLayer", typeof(RectTransform));
            s_cardHudLayer.transform.SetParent(root, false);
            s_cardHudLayerRect = s_cardHudLayer.GetComponent<RectTransform>();
            s_cardHudLayerRect.anchorMin = Vector2.zero;
            s_cardHudLayerRect.anchorMax = Vector2.one;
            s_cardHudLayerRect.offsetMin = Vector2.zero;
            s_cardHudLayerRect.offsetMax = Vector2.zero;

            // Dealer Strip (dynamically enlarged & top-centered in Blackjack, compact top-left in Poker)
            GameObject dealerStrip = CasinoUiBuilder.CreateOrnatePanel(s_cardHudLayer.transform, "DealerMiniStrip",
                new Vector2(-695f, 380f), new Vector2(470f, 134f), true);
            s_dealerStripRect = dealerStrip.GetComponent<RectTransform>();
            s_dealerMiniHeader = CasinoUiBuilder.CreateLabel(dealerStrip.transform, "DealerHdr", "", 16, TextAnchor.MiddleLeft,
                new Color(1.0f, 0.88f, 0.48f), new Vector2(10f, 44f), new Vector2(420f, 24f));
            s_dealerHdrRect = s_dealerMiniHeader.GetComponent<RectTransform>();

            for (int i = 0; i < s_dealerMiniCards.Length; i++)
            {
                s_dealerMiniCards[i] = CreateGraphicalCardWidget(dealerStrip.transform, "DealerCard_" + i,
                    new Vector2(-170f + i * 66f, -12f), new Vector2(56f, 84f));
            }

            // Top-Left Poker 5 Community Cards Strip
            s_boardMiniPanel = CasinoUiBuilder.CreateOrnatePanel(s_cardHudLayer.transform, "BoardMiniStrip",
                new Vector2(-695f, 228f), new Vector2(470f, 142f), true);
            s_boardMiniHeader = CasinoUiBuilder.CreateLabel(s_boardMiniPanel.transform, "BoardHdr", "", 15, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.94f, 0.86f), new Vector2(10f, 48f), new Vector2(420f, 22f));
            for (int c = 0; c < 5; c++)
            {
                s_boardMiniCards[c] = CreateGraphicalCardWidget(s_boardMiniPanel.transform, "BoardCard_" + c,
                    new Vector2(-156f + c * 78f, -12f), new Vector2(62f, 92f));
            }

            // Bottom-Center Local Player Close-up Graphical Hand (+ Split Hand 2)
            for (int i = 0; i < s_myLargeCards.Length; i++)
            {
                s_myLargeCards[i] = CreateGraphicalCardWidget(s_cardHudLayer.transform, "MyCard_" + i,
                    new Vector2(0f, -374f), new Vector2(92f, 136f));
                s_mySplitLargeCards[i] = CreateGraphicalCardWidget(s_cardHudLayer.transform, "MySplitCard_" + i,
                    new Vector2(145f, -374f), new Vector2(92f, 136f));
            }
            s_myHandHeader = CasinoUiBuilder.CreateLabel(s_cardHudLayer.transform, "MyHandHdr", "", 18, TextAnchor.MiddleCenter,
                Color.white, new Vector2(-70f, -490f), new Vector2(400f, 44f));
            s_mySplitHandHeader = CasinoUiBuilder.CreateLabel(s_cardHudLayer.transform, "MySplitHandHdr", "", 18, TextAnchor.MiddleCenter,
                Color.white, new Vector2(96f, -490f), new Vector2(200f, 44f));

            // Top-Center 4-Seat Poker Players Strip (shows who bet how much, actions, and dimmed translucent glow on Fold!)
            BuildPokerSeatsStrip(s_cardHudLayer.transform);

            // Live Current Poker Hand Evaluation Plaque
            s_pokerLiveComboPlaque = CasinoUiBuilder.CreateOrnatePanel(s_cardHudLayer.transform, "PokerLiveComboPlaque",
                new Vector2(0f, -276f), new Vector2(480f, 46f), true);
            s_pokerLiveComboText = CasinoUiBuilder.CreateLabel(s_pokerLiveComboPlaque.transform, "ComboTxt", "", 17, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, new Vector2(456f, 38f));

            // Blackjack Side-Bet Win Banner («Пара» / «21+3»)
            s_bjSideWinPlaque = CasinoUiBuilder.CreateOrnatePanel(s_cardHudLayer.transform, "BlackjackSideWinPlaque",
                new Vector2(0f, -200f), new Vector2(620f, 46f), true);
            s_bjSideWinPlaqueText = CasinoUiBuilder.CreateLabel(s_bjSideWinPlaque.transform, "BjSideWinTxt", "", 17, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, new Vector2(592f, 38f));
            s_bjSideWinPlaqueText.fontStyle = FontStyle.Bold;
            s_bjSideWinPlaque.SetActive(false);

            // Expressive Blackjack Showdown Plaque right between Dealer's Cards and Player's Cards!
            s_bjResultPlaque = CasinoUiBuilder.CreateOrnatePanel(s_cardHudLayer.transform, "BlackjackOutcomePlaque",
                new Vector2(0f, -258f), new Vector2(720f, 58f), false);
            s_bjResultPlaqueText = CasinoUiBuilder.CreateLabel(s_bjResultPlaque.transform, "BjOutcomeTxt", "", 20, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, new Vector2(692f, 48f));
            s_bjResultPlaqueText.fontStyle = FontStyle.Bold;
            s_bjResultPlaque.SetActive(false);

            // Right-Side Collapsible Forged-Bronze 10-Hand Cheat-Sheet Plaque
            Button toggleBtn = CasinoUiBuilder.CreateStyledButton(s_cardHudLayer.transform, "BtnTogglePokerGuide", "", 15,
                new Vector2(832f, 426f), new Vector2(180f, 42f), CasinoBtnStyle.Gold,
                () => { s_pokerGuideExpanded = !s_pokerGuideExpanded; CasinoMusicAndSfx.PlayChipClink(); });
            s_pokerGuideToggleBtnObj = toggleBtn.gameObject;
            s_pokerGuideToggleText = toggleBtn.GetComponentInChildren<Text>();

            s_pokerGuidePanel = CasinoUiBuilder.CreateOrnatePanel(s_cardHudLayer.transform, "PokerHandsGuide",
                new Vector2(758f, 171f), new Vector2(332f, 446f), false);
            s_pokerGuideTitleText = CasinoUiBuilder.CreateLabel(s_pokerGuidePanel.transform, "GuideTitle", "", 17, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.86f, 0.44f), new Vector2(0f, 194f), new Vector2(300f, 28f));

            for (int r = 0; r < 10; r++)
            {
                float ry = 154f - r * 38f;
                GameObject rowBg = CasinoUiBuilder.CreatePanel(s_pokerGuidePanel.transform, "GuideRow_" + r,
                    new Vector2(304f, 34f), new Color(0.12f, 0.14f, 0.16f, 0.5f));
                rowBg.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, ry);
                s_pokerGuideRowBgs[r] = rowBg.GetComponent<Image>();
                s_pokerGuideRows[r] = CasinoUiBuilder.CreateLabel(rowBg.transform, "RowTxt", "", 14, TextAnchor.MiddleLeft,
                    Color.white, new Vector2(4f, 0f), new Vector2(288f, 32f));
            }

            // Top-Right Collapsible Forged-Bronze Blackjack «21» Rules & Side-Bets Cheat-Sheet (exact counterpart to Poker!)
            BuildBlackjackRulesGuide(s_cardHudLayer.transform);

            // Central Expressive Post-Hand Poker Result Notification Plaque!
            BuildPokerResultModal(s_cardHudLayer.transform);
        }

        private static void BuildBlackjackRulesGuide(Transform parent)
        {
            Button toggleBtn = CasinoUiBuilder.CreateStyledButton(parent, "BtnToggleBlackjackGuide", "", 15,
                new Vector2(832f, 426f), new Vector2(180f, 42f), CasinoBtnStyle.Gold,
                () => { s_bjGuideExpanded = !s_bjGuideExpanded; CasinoMusicAndSfx.PlayChipClink(); });
            s_bjGuideToggleBtnObj = toggleBtn.gameObject;
            s_bjGuideToggleText = toggleBtn.GetComponentInChildren<Text>();

            s_bjGuidePanel = CasinoUiBuilder.CreateOrnatePanel(parent, "BlackjackRulesGuide",
                new Vector2(732f, 118f), new Vector2(384f, 554f), false);
            s_bjGuideTitleText = CasinoUiBuilder.CreateLabel(s_bjGuidePanel.transform, "BjGuideTitle", "", 17,
                TextAnchor.MiddleCenter, new Color(1.0f, 0.86f, 0.44f), new Vector2(0f, 250f), new Vector2(352f, 28f));

            for (int r = 0; r < 7; r++)
            {
                float ry = 200f - r * 70f;
                GameObject rowBg = CasinoUiBuilder.CreatePanel(s_bjGuidePanel.transform, "BjGuideRow_" + r,
                    new Vector2(356f, 65f), new Color(0.12f, 0.14f, 0.16f, 0.52f));
                rowBg.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, ry);
                s_bjGuideRowBgs[r] = rowBg.GetComponent<Image>();
                s_bjGuideRows[r] = CasinoUiBuilder.CreateLabel(rowBg.transform, "RowTxt", "", 13,
                    TextAnchor.MiddleLeft, Color.white, new Vector2(2f, 0f), new Vector2(340f, 62f));
            }
        }

        private static void BuildPokerSeatsStrip(Transform parent)
        {
            s_pokerSeatsRoot = new GameObject("PokerCoopSeatsStrip", typeof(RectTransform));
            s_pokerSeatsRoot.transform.SetParent(parent, false);

            for (int i = 0; i < 4; i++)
            {
                float px = -304f + i * 244f;
                Vector2 pos = new Vector2(px, 400f);
                Vector2 size = new Vector2(232f, 84f);

                GameObject container = new GameObject("PokerSeatPlaque_" + i, typeof(RectTransform));
                container.transform.SetParent(s_pokerSeatsRoot.transform, false);
                RectTransform crt = container.GetComponent<RectTransform>();
                crt.anchoredPosition = pos;
                crt.sizeDelta = size;

                // Soft Translucent Outer Glow (visible ONLY when player has Folded, independent of dimmed CanvasGroup!)
                GameObject foldGlowObj = new GameObject("TranslucentFoldGlow", typeof(RectTransform), typeof(Image));
                foldGlowObj.transform.SetParent(container.transform, false);
                foldGlowObj.GetComponent<RectTransform>().sizeDelta = size + new Vector2(14f, 14f);
                Image foldGlowImg = foldGlowObj.GetComponent<Image>();
                Sprite glowNine = CasinoAssetAtlas.GetNineSliceSprite("Ui_PanelFrame.png", 20f);
                if (glowNine != null)
                {
                    foldGlowImg.sprite = glowNine;
                    foldGlowImg.type = Image.Type.Sliced;
                }
                foldGlowImg.color = new Color(0.62f, 0.86f, 1.00f, 0.30f);
                foldGlowImg.raycastTarget = false;
                CasinoUiBuilder.AddGoldOutline(foldGlowObj, new Color(0.70f, 0.90f, 1.00f, 0.42f), 2.5f);
                foldGlowObj.SetActive(false);

                // Bright Gold Active-Turn Frame
                GameObject turnObj = new GameObject("ActiveTurnGoldFrame", typeof(RectTransform), typeof(Image));
                turnObj.transform.SetParent(container.transform, false);
                turnObj.GetComponent<RectTransform>().sizeDelta = size + new Vector2(8f, 8f);
                Image turnImg = turnObj.GetComponent<Image>();
                turnImg.color = new Color(1.00f, 0.85f, 0.25f, 0.88f);
                turnImg.raycastTarget = false;
                turnObj.SetActive(false);

                // Inner Plaque with CanvasGroup (dimmed to alpha ~ 0.52f on Fold!)
                GameObject plaque = CasinoUiBuilder.CreateOrnatePanel(container.transform, "PlaqueBody", Vector2.zero, size, false);
                CanvasGroup cg = plaque.AddComponent<CanvasGroup>();

                Text nameTxt = CasinoUiBuilder.CreateLabel(plaque.transform, "SeatName", "", 14, TextAnchor.MiddleLeft,
                    Color.white, new Vector2(4f, 24f), new Vector2(204f, 20f));

                Image chipImg = CasinoUiBuilder.CreateSpriteIcon(plaque.transform, "BetChipIcon",
                    CasinoAssetAtlas.GetBlankChipBadgeSprite(10), new Vector2(-88f, -2f), new Vector2(22f, 22f));

                Text betTxt = CasinoUiBuilder.CreateLabel(plaque.transform, "SeatBet", "", 14, TextAnchor.MiddleLeft,
                    Color.white, new Vector2(16f, -2f), new Vector2(180f, 22f));

                Text statusTxt = CasinoUiBuilder.CreateLabel(plaque.transform, "SeatStatus", "", 13, TextAnchor.MiddleCenter,
                    Color.white, new Vector2(0f, -24f), new Vector2(212f, 20f));

                s_pokerSeatPlaques[i] = new PokerSeatPlaqueWidget
                {
                    Root = container,
                    Group = cg,
                    TranslucentFoldGlowImg = foldGlowImg,
                    ActiveTurnBorderObj = turnObj,
                    ChipIconImg = chipImg,
                    NameText = nameTxt,
                    BetText = betTxt,
                    StatusText = statusTxt
                };
            }
        }

        private static void BuildPokerResultModal(Transform parent)
        {
            s_pokerResultModal = CasinoUiBuilder.CreateOrnatePanel(parent, "PokerShowdownModal",
                new Vector2(-20f, 46f), new Vector2(680f, 346f), false);

            GameObject hdrBar = CasinoUiBuilder.CreateOrnatePanel(s_pokerResultModal.transform, "ResHdrPlaque",
                new Vector2(0f, 122f), new Vector2(636f, 64f), true);
            s_pkResHeadlineText = CasinoUiBuilder.CreateLabel(hdrBar.transform, "Headline", "", 24,
                TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(604f, 52f));

            s_pkResWinnerLineText = CasinoUiBuilder.CreateLabel(s_pokerResultModal.transform, "WinnerLine", "", 18,
                TextAnchor.MiddleCenter, new Color(0.95f, 0.92f, 0.84f), new Vector2(0f, 68f), new Vector2(620f, 30f));

            GameObject yourBox = CasinoUiBuilder.CreateOrnatePanel(s_pokerResultModal.transform, "YourHandBox",
                new Vector2(-160f, -22f), new Vector2(298f, 134f), true);
            for (int c = 0; c < 2; c++)
            {
                s_pkResYourCardImgs[c] = CasinoUiBuilder.CreateSpriteIcon(yourBox.transform, "MyResCard_" + c,
                    CasinoAssetAtlas.GetCardSprite(-1), new Vector2(-102f + c * 52f, 0f), new Vector2(54f, 82f));
            }
            s_pkResYourLineText = CasinoUiBuilder.CreateLabel(yourBox.transform, "YourTxt", "", 15,
                TextAnchor.MiddleLeft, Color.white, new Vector2(46f, 0f), new Vector2(180f, 114f));

            GameObject dealerBox = CasinoUiBuilder.CreateOrnatePanel(s_pokerResultModal.transform, "DealerHandBox",
                new Vector2(160f, -22f), new Vector2(298f, 134f), false);
            for (int c = 0; c < 2; c++)
            {
                s_pkResDealerCardImgs[c] = CasinoUiBuilder.CreateSpriteIcon(dealerBox.transform, "DlrResCard_" + c,
                    CasinoAssetAtlas.GetCardSprite(-1), new Vector2(-102f + c * 52f, 0f), new Vector2(54f, 82f));
            }
            s_pkResDealerLineText = CasinoUiBuilder.CreateLabel(dealerBox.transform, "DlrTxt", "", 15,
                TextAnchor.MiddleLeft, Color.white, new Vector2(46f, 0f), new Vector2(180f, 114f));

            Button okBtn = CasinoUiBuilder.CreateStyledButton(s_pokerResultModal.transform, "BtnResOk", "", 18,
                new Vector2(0f, -126f), new Vector2(240f, 50f), CasinoBtnStyle.Gold,
                () => { CasinoMusicAndSfx.PlayChipClink(); DismissPokerResultModal(); });
            s_pkResOkBtnText = okBtn.GetComponentInChildren<Text>();

            s_pokerResultModal.SetActive(false);
        }

        private static void BuildHighRollerChipsDrawer(Transform root)
        {
            s_highChipsDrawerPanel = CasinoUiBuilder.CreateOrnatePanel(root, "HighRollerChipsDrawer",
                new Vector2(-590f, -330f), new Vector2(548f, 200f), false);

            for (int i = 0; i < HighDenoms.Length; i++)
            {
                int val = HighDenoms[i];
                bool topRow = (i < 6);
                int col = topRow ? i : (i - 6);
                float x = topRow ? (-215f + col * 86f) : (-172f + col * 86f);
                float y = topRow ? 44f : -44f;

                GameObject slotContainer = new GameObject("HighChipSlot_" + val, typeof(RectTransform));
                slotContainer.transform.SetParent(s_highChipsDrawerPanel.transform, false);
                RectTransform crt = slotContainer.GetComponent<RectTransform>();
                crt.anchoredPosition = new Vector2(x, y);
                crt.sizeDelta = new Vector2(74f, 74f);
                s_highChipBtnRects[i] = crt;

                GameObject halo = new GameObject("CleanGoldHalo", typeof(RectTransform), typeof(Image));
                halo.transform.SetParent(slotContainer.transform, false);
                halo.GetComponent<RectTransform>().sizeDelta = new Vector2(92f, 92f);
                Image hImg = halo.GetComponent<Image>();
                hImg.sprite = CasinoAssetAtlas.GetCleanGoldHaloSprite();
                hImg.raycastTarget = false;
                halo.SetActive(false);
                s_highChipGlowRings[i] = halo;

                GameObject chipFace = new GameObject("ChipFaceBtn", typeof(RectTransform), typeof(Image), typeof(Button));
                chipFace.transform.SetParent(slotContainer.transform, false);
                chipFace.GetComponent<RectTransform>().sizeDelta = new Vector2(72f, 72f);
                Image cImg = chipFace.GetComponent<Image>();
                cImg.sprite = CasinoAssetAtlas.GetChipSprite(val);
                cImg.preserveAspect = true;

                Button cBtn = chipFace.GetComponent<Button>();
                cBtn.targetGraphic = cImg;
                cBtn.onClick.AddListener(() =>
                {
                    s_selectedChipDenom = val;
                    s_highChipsDrawerOpen = false;
                    CasinoMusicAndSfx.PlayChipClink();
                });
            }

            s_highChipsDrawerPanel.SetActive(false);
        }

        private static void BuildCustomBetModal(Transform root)
        {
            s_customBetModalBackdrop = new GameObject("CustomBetModalBackdrop", typeof(RectTransform), typeof(Image));
            s_customBetModalBackdrop.transform.SetParent(root, false);
            RectTransform brt = s_customBetModalBackdrop.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            s_customBetModalBackdrop.GetComponent<Image>().color = new Color(0.01f, 0.01f, 0.02f, 0.72f);

            GameObject box = CasinoUiBuilder.CreateOrnatePanel(s_customBetModalBackdrop.transform, "CustomBetBox",
                Vector2.zero, new Vector2(620f, 376f), false);

            GameObject hdr = CasinoUiBuilder.CreateOrnatePanel(box.transform, "Hdr", new Vector2(0f, 134f), new Vector2(572f, 60f), true);
            s_customBetTitleText = CasinoUiBuilder.CreateLabel(hdr.transform, "Title", "", 22, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.88f, 0.44f), new Vector2(-14f, 0f), new Vector2(486f, 46f));

            CasinoUiBuilder.CreateStyledButton(box.transform, "BtnCloseCustomBet", "✕", 18,
                new Vector2(258f, 134f), new Vector2(44f, 42f), CasinoBtnStyle.Crimson, CloseCustomBetModal);

            s_customBetHintText = CasinoUiBuilder.CreateLabel(box.transform, "Hint", "", 16, TextAnchor.MiddleCenter,
                new Color(0.90f, 0.88f, 0.80f), new Vector2(0f, 78f), new Vector2(560f, 28f));

            s_customBetInput = CasinoUiBuilder.CreateNumericInputField(box.transform, "CustomBetInput", "100", 26,
                new Vector2(0f, 24f), new Vector2(276f, 58f), 8, (_) => RefreshView());

            // Quick bet increment & max pills (evenly spaced inside 620px box)
            int[] presets = new int[] { 500, 5000, 25000, 100000, 1000000 };
            for (int i = 0; i < presets.Length; i++)
            {
                int val = presets[i];
                CasinoUiBuilder.CreateStyledButton(box.transform, "BtnPreset_" + val, CasinoAssetAtlas.FormatChipShortLabel(val), 13,
                    new Vector2(-236f + i * 86f, -36f), new Vector2(78f, 36f), CasinoBtnStyle.Slate,
                    () => SetCustomBetInputValue(val));
            }

            Button maxPill = CasinoUiBuilder.CreateStyledButton(box.transform, "BtnMaxBetPill", "MAX", 13,
                new Vector2(212f, -36f), new Vector2(118f, 36f), CasinoBtnStyle.Emerald,
                () =>
                {
                    Player p = Player.m_localPlayer;
                    int avail = p != null ? CasinoChipSystem.CountChips(p) : GetMaxBet();
                    SetCustomBetInputValue(Mathf.Clamp(avail > 0 ? avail : GetMaxBet(), GetMinBet(), GetMaxBet()));
                });
            s_customBetMaxPillText = maxPill.GetComponentInChildren<Text>();

            GameObject prevPlaque = CasinoUiBuilder.CreateOrnatePanel(box.transform, "CustomBetPreviewPlaque",
                new Vector2(0f, -90f), new Vector2(566f, 50f), true);
            s_customBetPreviewText = CasinoUiBuilder.CreateLabel(prevPlaque.transform, "PrevTxt", "", 18,
                TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(540f, 42f));

            s_customBetApplyBtn = CasinoUiBuilder.CreateStyledButton(box.transform, "BtnApplyCustomBet", "", 18,
                new Vector2(-82f, -148f), new Vector2(280f, 52f), CasinoBtnStyle.Gold, ApplyCustomBetFromModal);
            s_customBetApplyBtnText = s_customBetApplyBtn.GetComponentInChildren<Text>();

            Button cancelBtn = CasinoUiBuilder.CreateStyledButton(box.transform, "BtnCancelCustomBet", "", 16,
                new Vector2(154f, -148f), new Vector2(152f, 52f), CasinoBtnStyle.Crimson, CloseCustomBetModal);
            s_customBetCancelBtnText = cancelBtn.GetComponentInChildren<Text>();

            s_customBetModalBackdrop.SetActive(false);
        }

        private static GraphicalCardWidget CreateGraphicalCardWidget(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            GameObject glow = new GameObject("ComboGoldGlow", typeof(RectTransform), typeof(Image));
            glow.transform.SetParent(go.transform, false);
            RectTransform grt = glow.GetComponent<RectTransform>();
            grt.sizeDelta = size + new Vector2(10f, 10f);
            Image gImg = glow.GetComponent<Image>();
            gImg.color = new Color(1.0f, 0.84f, 0.24f, 0.94f);
            glow.SetActive(false);

            GameObject sh = new GameObject("Shadow", typeof(RectTransform), typeof(Image));
            sh.transform.SetParent(go.transform, false);
            RectTransform srt = sh.GetComponent<RectTransform>();
            srt.anchoredPosition = new Vector2(3f, -4f);
            srt.sizeDelta = size;
            sh.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            GameObject cardFace = new GameObject("CardSprite", typeof(RectTransform), typeof(Image));
            cardFace.transform.SetParent(go.transform, false);
            RectTransform frt = cardFace.GetComponent<RectTransform>();
            frt.sizeDelta = size;
            Image cImg = cardFace.GetComponent<Image>();
            cImg.sprite = CasinoAssetAtlas.GetCardSprite(-1);
            cImg.preserveAspect = true;

            go.SetActive(false);
            return new GraphicalCardWidget
            {
                Root = go,
                Rect = rt,
                GlowRect = grt,
                ShadowRect = srt,
                FaceRect = frt,
                CardImage = cImg,
                GoldGlowBorder = glow,
                GlowImage = gImg,
                BasePos = pos,
                TargetAnimatedPos = pos
            };
        }

        private static void BuildRouletteHudLayer(Transform root)
        {
            s_rouletteHudLayer = new GameObject("RouletteHudLayer", typeof(RectTransform));
            s_rouletteHudLayer.transform.SetParent(root, false);

            GameObject wheelPlaque = CasinoUiBuilder.CreateOrnatePanel(s_rouletteHudLayer.transform, "MiniWheelBadge",
                new Vector2(-785f, 362f), new Vector2(280f, 152f), true);
            Image bowl = CasinoUiBuilder.CreateSpriteIcon(wheelPlaque.transform, "MiniBowl",
                CasinoAssetAtlas.GetSprite("Roulette_Bowl.png"), new Vector2(-68f, 0f), new Vector2(124f, 124f));
            s_roulMiniRotorImg = CasinoUiBuilder.CreateSpriteIcon(bowl.transform, "MiniRotor",
                CasinoAssetAtlas.GetSprite("Roulette_Rotor.png"), Vector2.zero, new Vector2(88f, 88f));
            s_roulOutcomeBadgeText = CasinoUiBuilder.CreateLabel(wheelPlaque.transform, "OutcomeTxt", "0 – 36", 28,
                TextAnchor.MiddleCenter, Color.white, new Vector2(58f, 0f), new Vector2(142f, 96f));

            GameObject dock = CasinoUiBuilder.CreateOrnatePanel(s_rouletteHudLayer.transform, "RouletteBetDock",
                new Vector2(0f, -288f), new Vector2(968f, 286f), true);
            s_rouletteGridGroup = dock.AddComponent<CanvasGroup>();

            AddBettingCell(s_roulCells, dock.transform, 0, new Vector2(-426f, 38f), new Vector2(56f, 150f), new Color(0.10f, 0.50f, 0.24f));

            for (int col = 0; col < 12; col++)
            {
                for (int row = 0; row < 3; row++)
                {
                    int num = col * 3 + (row + 1);
                    float x = -364f + col * 62f;
                    float y = -12f + row * 50f;
                    Color c = CasinoCardEngine.IsRouletteRed(num)
                        ? new Color(0.66f, 0.14f, 0.17f)
                        : new Color(0.13f, 0.14f, 0.18f);
                    AddBettingCell(s_roulCells, dock.transform, num, new Vector2(x, y), new Vector2(59f, 47f), c);
                }
            }

            for (int row = 0; row < 3; row++)
            {
                AddBettingCell(s_roulCells, dock.transform, 109 + row, new Vector2(386f, -12f + row * 50f), new Vector2(68f, 47f), new Color(0.16f, 0.32f, 0.22f));
            }

            AddBettingCell(s_roulCells, dock.transform, 106, new Vector2(-240f, -64f), new Vector2(244f, 40f), new Color(0.15f, 0.32f, 0.22f));
            AddBettingCell(s_roulCells, dock.transform, 107, new Vector2(8f, -64f), new Vector2(244f, 40f), new Color(0.15f, 0.32f, 0.22f));
            AddBettingCell(s_roulCells, dock.transform, 108, new Vector2(256f, -64f), new Vector2(244f, 40f), new Color(0.15f, 0.32f, 0.22f));

            int[] outCodes = new int[] { 104, 102, 100, 101, 103, 105 };
            Color[] outCols = new Color[]
            {
                new Color(0.16f, 0.28f, 0.22f),
                new Color(0.16f, 0.28f, 0.22f),
                new Color(0.66f, 0.14f, 0.17f),
                new Color(0.13f, 0.14f, 0.18f),
                new Color(0.16f, 0.28f, 0.22f),
                new Color(0.16f, 0.28f, 0.22f)
            };
            for (int i = 0; i < 6; i++)
            {
                AddBettingCell(s_roulCells, dock.transform, outCodes[i], new Vector2(-302f + i * 124f, -108f), new Vector2(120f, 40f), outCols[i]);
            }
        }

        private static void BuildDiceHudLayer(Transform root)
        {
            s_diceHudLayer = new GameObject("MonopolyHudLayer", typeof(RectTransform));
            s_diceHudLayer.transform.SetParent(root, false);
            CasinoMonopolyUI.BuildIntoLayer(s_diceHudLayer.transform);
        }

        private static void BuildSlotsHudLayer(Transform root)
        {
            s_slotsHudLayer = new GameObject("SlotsHudLayer", typeof(RectTransform));
            s_slotsHudLayer.transform.SetParent(root, false);

            GameObject miniStrip = CasinoUiBuilder.CreateOrnatePanel(s_slotsHudLayer.transform, "SlotsMiniReadout",
                new Vector2(-45f, -384f), new Vector2(440f, 112f), false);
            for (int r = 0; r < 3; r++)
            {
                GameObject frame = CasinoUiBuilder.CreatePanel(miniStrip.transform, "MiniReelBg_" + r,
                    new Vector2(84f, 84f), new Color(0.06f, 0.06f, 0.09f, 0.96f));
                frame.GetComponent<RectTransform>().anchoredPosition = new Vector2(-104f + r * 104f, 0f);
                CasinoUiBuilder.AddGoldOutline(frame, new Color(0.86f, 0.68f, 0.28f, 0.9f), 1.5f);

                s_slotHudReelImgs[r] = CasinoUiBuilder.CreateSpriteIcon(frame.transform, "SymImg_" + r,
                    CasinoAssetAtlas.GetSlotSymbolSprite(5), Vector2.zero, new Vector2(74f, 74f));
            }

            s_slotOutcomeText = CasinoUiBuilder.CreateLabel(s_slotsHudLayer.transform, "SlotOutcomeBanner", "", 22,
                TextAnchor.MiddleCenter, Color.white, new Vector2(-45f, -304f), new Vector2(680f, 40f));

            GameObject payPlaque = CasinoUiBuilder.CreateOrnatePanel(s_slotsHudLayer.transform, "SlotsPaytablePlaque",
                new Vector2(742f, 115f), new Vector2(360f, 476f), false);
            s_slotPaytableTitle = CasinoUiBuilder.CreateLabel(payPlaque.transform, "PayHdr", "", 18,
                TextAnchor.MiddleCenter, new Color(1.0f, 0.86f, 0.44f), new Vector2(0f, 204f), new Vector2(326f, 30f));

            for (int i = 0; i < 6; i++)
            {
                int sym = 5 - i;
                float ry = 152f - i * 52f;
                CasinoUiBuilder.CreateSpriteIcon(payPlaque.transform, "PayIcon_" + sym,
                    CasinoAssetAtlas.GetSlotSymbolSprite(sym), new Vector2(-128f, ry), new Vector2(44f, 44f));
                s_slotPaytableRowTexts[i] = CasinoUiBuilder.CreateLabel(payPlaque.transform, "PayRow_" + sym, "", 16,
                    TextAnchor.MiddleLeft, Color.white, new Vector2(24f, ry), new Vector2(246f, 42f));
            }
            s_slotPaytableRowTexts[6] = CasinoUiBuilder.CreateLabel(payPlaque.transform, "PayPair7", "", 14,
                TextAnchor.MiddleCenter, new Color(0.86f, 0.84f, 0.78f), new Vector2(0f, -166f), new Vector2(320f, 24f));
            s_slotPaytableRowTexts[7] = CasinoUiBuilder.CreateLabel(payPlaque.transform, "PayPair0", "", 14,
                TextAnchor.MiddleCenter, new Color(0.86f, 0.84f, 0.78f), new Vector2(0f, -194f), new Vector2(320f, 24f));
        }

        private static void AddBettingCell(
            Dictionary<int, BettingCellWidget> map, Transform parent, int betCode, Vector2 pos, Vector2 size, Color bgCol)
        {
            Button btn = CasinoUiBuilder.CreateButton(parent, "BetCell_" + betCode, "", 14, pos, size, bgCol,
                () => OnPlaceTableBetClicked(betCode));
            Text lbl = btn.GetComponentInChildren<Text>();

            GameObject badge = new GameObject("ChipTokenBadge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(btn.transform, false);
            RectTransform brt = badge.GetComponent<RectTransform>();
            float d = Mathf.Clamp(Mathf.Min(size.x, size.y) * 0.74f, 28f, 40f);
            brt.sizeDelta = new Vector2(d, d);
            brt.anchoredPosition = new Vector2(size.x * 0.22f, -size.y * 0.14f);
            Image bImg = badge.GetComponent<Image>();
            bImg.sprite = CasinoAssetAtlas.GetBlankChipBadgeSprite(10);
            bImg.raycastTarget = false;

            Text bTxt = CasinoUiBuilder.CreateLabel(badge.transform, "Amt", "", 12, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, new Vector2(d + 10f, d));
            bTxt.fontStyle = FontStyle.Bold;
            bTxt.raycastTarget = false;
            badge.SetActive(false);

            map[betCode] = new BettingCellWidget
            {
                Button = btn,
                Label = lbl,
                ChipBadgeRoot = badge,
                ChipBadgeImg = bImg,
                ChipBadgeText = bTxt
            };
        }

        private static string GetRouletteBaseLabel(int code)
        {
            if (code >= 0 && code <= 36) return "<b>" + code + "</b>";
            switch (code)
            {
                case 100: return CasinoLocalization.Loc("$cas_roul_red");
                case 101: return CasinoLocalization.Loc("$cas_roul_black");
                case 102: return CasinoLocalization.Loc("$cas_roul_even");
                case 103: return CasinoLocalization.Loc("$cas_roul_odd");
                case 104: return CasinoLocalization.Loc("$cas_roul_low");
                case 105: return CasinoLocalization.Loc("$cas_roul_high");
                case 106: return CasinoLocalization.Loc("$cas_roul_doz1");
                case 107: return CasinoLocalization.Loc("$cas_roul_doz2");
                case 108: return CasinoLocalization.Loc("$cas_roul_doz3");
                default: return CasinoLocalization.Loc("$cas_roul_col");
            }
        }

        private static string GetDiceBaseLabel(int code)
        {
            if (code >= 1 && code <= 6) return CasinoLocalization.LocFmt("$cas_dice_exact", code);
            switch (code)
            {
                case 10: return CasinoLocalization.Loc("$cas_dice_low");
                case 11: return CasinoLocalization.Loc("$cas_dice_high");
                case 12: return CasinoLocalization.Loc("$cas_dice_odd");
                default: return CasinoLocalization.Loc("$cas_dice_even");
            }
        }
    }

    /// <summary>
    /// Shared luxury Dvergr Hammered-Brass, Black-Marble & Emerald-Felt 9-Slice UI widget builder used across all 3 floors.
    /// </summary>
    public static class CasinoUiBuilder
    {
        private static Font s_cachedFont;

        public static Font GetValheimFont()
        {
            if (s_cachedFont == null && GUIManager.Instance != null)
            {
                s_cachedFont = GUIManager.Instance.AveriaSerifBold;
            }
            if (s_cachedFont == null)
            {
                s_cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            return s_cachedFont;
        }

        public static GameObject CreateFullscreenCanvas(string name, int sortOrder, bool dimBackdrop = true)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            UnityEngine.Object.DontDestroyOnLoad(go);
            if (GUIManager.CustomGUIFront != null) go.layer = GUIManager.CustomGUIFront.layer;

            Canvas c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = sortOrder;

            CanvasScaler cs = go.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            cs.matchWidthOrHeight = 0.5f;

            if (dimBackdrop)
            {
                GameObject dim = new GameObject("DimBackdrop", typeof(RectTransform), typeof(Image));
                dim.transform.SetParent(go.transform, false);
                RectTransform rt = dim.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                dim.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.03f, 0.68f);
            }

            return go;
        }

        public static GameObject CreatePanel(Transform parent, string name, Vector2 size, Color bgColor)
        {
            GameObject p = new GameObject(name, typeof(RectTransform), typeof(Image));
            p.transform.SetParent(parent, false);
            RectTransform rt = p.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            p.GetComponent<Image>().color = bgColor;
            return p;
        }

        public static GameObject CreateOrnatePanel(Transform parent, string name, Vector2 pos, Vector2 size, bool emeraldFelt)
        {
            GameObject p = new GameObject(name, typeof(RectTransform), typeof(Image));
            p.transform.SetParent(parent, false);
            RectTransform rt = p.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = p.GetComponent<Image>();
            Sprite nine = CasinoAssetAtlas.GetNineSliceSprite(emeraldFelt ? "Ui_PlaqueFelt.png" : "Ui_PanelFrame.png", 20f);
            if (nine != null)
            {
                img.sprite = nine;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.color = emeraldFelt ? new Color(0.08f, 0.24f, 0.16f, 0.95f) : new Color(0.09f, 0.09f, 0.12f, 0.96f);
                AddGoldOutline(p, new Color(0.86f, 0.68f, 0.28f, 0.9f), 2f);
            }
            return p;
        }

        public static Image CreateSpriteIcon(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        public static void AddGoldOutline(GameObject target, Color col, float thickness)
        {
            Outline ol = target.GetComponent<Outline>();
            if (ol == null) ol = target.AddComponent<Outline>();
            ol.effectColor = col;
            ol.effectDistance = new Vector2(thickness, -thickness);
        }

        public static Text CreateLabel(Transform parent, string name, string text, int fontSize, TextAnchor align, Color color, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Text t = go.GetComponent<Text>();
            t.font = GetValheimFont();
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = text;

            Shadow sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(1.2f, -1.2f);
            return t;
        }

        public static InputField CreateNumericInputField(
            Transform parent, string name, string placeholderText, int fontSize, Vector2 pos, Vector2 size, int maxDigits,
            UnityEngine.Events.UnityAction<string> onValueChanged)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.SetActive(false);
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image bg = go.GetComponent<Image>();
            bg.color = new Color(0.06f, 0.06f, 0.09f, 0.98f);
            AddGoldOutline(go, new Color(0.95f, 0.78f, 0.30f, 0.95f), 2.0f);

            GameObject phObj = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
            phObj.transform.SetParent(go.transform, false);
            RectTransform phRt = phObj.GetComponent<RectTransform>();
            phRt.anchoredPosition = Vector2.zero;
            phRt.sizeDelta = size - new Vector2(24f, 8f);
            Text phTxt = phObj.GetComponent<Text>();
            phTxt.font = GetValheimFont();
            phTxt.fontSize = fontSize;
            phTxt.fontStyle = FontStyle.Italic;
            phTxt.alignment = TextAnchor.MiddleCenter;
            phTxt.color = new Color(0.65f, 0.62f, 0.54f, 0.50f);
            phTxt.supportRichText = false;
            phTxt.text = placeholderText;

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(Text));
            txtObj.transform.SetParent(go.transform, false);
            RectTransform txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchoredPosition = Vector2.zero;
            txtRt.sizeDelta = size - new Vector2(24f, 8f);
            Text valTxt = txtObj.GetComponent<Text>();
            valTxt.font = GetValheimFont();
            valTxt.fontSize = fontSize;
            valTxt.fontStyle = FontStyle.Bold;
            valTxt.alignment = TextAnchor.MiddleCenter;
            valTxt.color = new Color(1.0f, 0.90f, 0.46f, 1f);
            valTxt.supportRichText = false; // Required by Unity InputField for accurate caret layout
            valTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            valTxt.verticalOverflow = VerticalWrapMode.Overflow;

            InputField inp = go.AddComponent<InputField>();
            inp.targetGraphic = bg;
            inp.textComponent = valTxt;
            inp.placeholder = phTxt;
            inp.contentType = InputField.ContentType.IntegerNumber;
            inp.characterLimit = Mathf.Clamp(maxDigits, 1, 9);
            inp.customCaretColor = true;
            inp.caretColor = new Color(1.0f, 0.90f, 0.44f, 1f);
            inp.caretWidth = 2;
            inp.selectionColor = new Color(0.90f, 0.72f, 0.24f, 0.35f);
            if (onValueChanged != null)
            {
                inp.onValueChanged.AddListener(onValueChanged);
            }

            go.SetActive(true);
            return inp;
        }

        public static Button CreateStyledButton(
            Transform parent, string name, string label, int fontSize, Vector2 pos, Vector2 size, CasinoBtnStyle style, UnityEngine.Events.UnityAction onClick)
        {
            string res = style == CasinoBtnStyle.Emerald ? "Ui_BtnEmerald.png"
                       : style == CasinoBtnStyle.Crimson ? "Ui_BtnCrimson.png"
                       : style == CasinoBtnStyle.Gold ? "Ui_BtnGold.png"
                       : "Ui_BtnSlate.png";

            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            Sprite nine = CasinoAssetAtlas.GetNineSliceSprite(res, 18f);
            if (nine != null)
            {
                img.sprite = nine;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.color = new Color(0.24f, 0.22f, 0.28f, 1f);
            }

            Button btn = go.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.16f, 1.14f, 1.06f, 1f);
            cb.pressedColor = new Color(0.80f, 0.78f, 0.72f, 1f);
            cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
            btn.colors = cb;
            if (onClick != null) btn.onClick.AddListener(onClick);

            Text txt = CreateLabel(go.transform, "Text", label, fontSize, TextAnchor.MiddleCenter,
                new Color(0.99f, 0.95f, 0.85f, 1f), Vector2.zero, size - new Vector2(12f, 4f));
            txt.fontStyle = FontStyle.Bold;
            return btn;
        }

        public static Button CreateButton(Transform parent, string name, string label, int fontSize, Vector2 pos, Vector2 size, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            img.color = bgColor;
            AddGoldOutline(go, new Color(0.88f, 0.72f, 0.30f, 0.78f), 1.2f);

            Button btn = go.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.15f, 1.05f, 1f);
            cb.pressedColor = new Color(0.80f, 0.78f, 0.72f, 1f);
            btn.colors = cb;
            if (onClick != null) btn.onClick.AddListener(onClick);

            CreateLabel(go.transform, "Text", label, fontSize, TextAnchor.MiddleCenter,
                new Color(0.98f, 0.94f, 0.84f, 1f), Vector2.zero, size - new Vector2(8f, 4f));
            return btn;
        }
    }
}
