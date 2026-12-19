using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DvergrCasino
{
    /// <summary>
    /// Full Interactive Hasbro Gaming 40-Square Monopoly Seated HUD:
    /// - 6-Participant Top Wallet Strip (Players 1..4 + Дилер + «Бот» with isolated Monopoly wallets)
    /// - Toggleable 2D 40-Square Hasbro Board Map + Direct 3D Tabletop Square Hover/Click Raycasting
    /// - Official Hasbro Title Deed Inspector (Buy/Sell Houses & Hotels, Mortgage 50% / Unmortgage 55%)
    /// - Custom Host Buy-In Lobby (>= 1,500 Chips) with live price-scale preview
    /// - Live Auction Panel, Player/AI Trade Modal («⇄ Сделка»), Pause/Resume, and safe «🏳 Покинуть партию» confirmation
    /// </summary>
    public static class CasinoMonopolyUI
    {
        private class ActorStripWidget
        {
            public GameObject Root;
            public GameObject TurnBorder;
            public Image ColorDot;
            public Text NameText;
            public Text CashText;
            public Text SubText;
        }

        private class BoardTileWidget
        {
            public Button Btn;
            public Image OwnerTint;
            public GameObject SelectOutline;
            public Text HouseText;
            public Text PriceLabel;
            public readonly Image[] TokenDots = new Image[CasinoMonopolyEngine.TotalActors];
        }

        private class TradePropRowWidget
        {
            public GameObject Root;
            public Button Btn;
            public Image Bg;
            public Image Swatch;
            public Text CheckText;
            public Text NameText;
            public Text PriceText;
            public Text TagText;
            public int BoundTileIdx = -1;
        }

        private static GameObject s_rootLayer;
        private static bool s_built;
        private static int s_selectedTile = 39; // Default inspect Arbat
        private static int s_hovered3DTile = -1;
        private static bool s_show2DBoard = false; // Hidden by default so the full 2048x2048 3D tabletop board shines!
        private static bool s_showDeedCard = true;
        private static bool s_showRulesGuide;
        private static int s_lastSeenCardPopupSeq = -1;
        private static int s_lastAutoOpenedRevisitRollSeq = -1;
        private static float s_cardPopupTimer;

        // Top 6-Actor Wallet Strip
        private static readonly ActorStripWidget[] s_actorWidgets = new ActorStripWidget[CasinoMonopolyEngine.TotalActors];

        // Left 2D 40-Square Interactive Hasbro Board
        private static GameObject s_board2DPanel;
        private static readonly BoardTileWidget[] s_tileWidgets = new BoardTileWidget[40];
        private static int s_last2DBoardScaledBuyIn = -1;
        private static Text s_centerDiceText;
        private static Text s_centerScaleText;
        private static GameObject s_centerCardPopup;
        private static Image s_centerCardArtImg;
        private static Text s_centerCardDeckTag;
        private static Text s_centerCardTitle;
        private static Text s_centerCardBody;

        // Right Title Deed Inspector & Rules Guide
        private static Button s_guideToggleBtn;
        private static Text s_guideToggleText;
        private static GameObject s_rulesPanel;
        private static Text s_rulesTitleText;
        private static Text s_rulesBodyText;

        private static GameObject s_deedPanel;
        private static Image s_deedHeaderBg;
        private static Text s_deedSubHeaderText;
        private static Text s_deedTitleText;
        private static Text s_deedOwnerText;
        private static Text s_deedYieldBoxText;
        private static Text s_deedBodyText;
        private static Image s_deedDeckCardArtImg;
        private static Button s_btnTopDownTop;
        private static Text s_btnTopDownTopText;
        private static Button s_btnBuildHouse;
        private static Text s_btnBuildHouseText;
        private static Button s_btnSellHouse;
        private static Text s_btnSellHouseText;
        private static Button s_btnMortgage;
        private static Text s_btnMortgageText;

        // Center Lobby Buy-In Panel
        private static GameObject s_lobbyPanel;
        private static Text s_lobbyTitleText;
        private static Text s_lobbyDescText;
        private static InputField s_lobbyBuyInInput;
        private static Button s_lobbyToggleDealerBtn;
        private static Text s_lobbyToggleDealerText;
        private static Button s_lobbyToggleBotBtn;
        private static Text s_lobbyToggleBotText;
        private static Text s_lobbyScalePreviewText;
        private static Button s_lobbyJoinBtn;
        private static Text s_lobbyJoinBtnText;
        private static Button s_lobbyForceStartBtn;
        private static Text s_lobbyForceStartBtnText;
        private static int s_localDraftBuyIn = CasinoMonopolyData.MinBuyInChips;
        private static int s_lastSyncedLobbyBuyIn = -1;

        // Center Live Auction Panel
        private static GameObject s_auctionPanel;
        private static Image s_aucColorBar;
        private static Text s_aucTitleText;
        private static Text s_aucBidInfoText;
        private static Button s_aucBid10Btn;
        private static Text s_aucBid10Text;
        private static Button s_aucBid50Btn;
        private static Text s_aucBid50Text;
        private static Button s_aucBid100Btn;
        private static Text s_aucBid100Text;
        private static Button s_aucPassBtn;

        // Trade Modal («⇄ Сделка») — Two-Column Multi-Street Swap & Incoming Trade Prompt
        private static GameObject s_tradeModal;
        private static int s_tradeTargetSlot = CasinoMonopolyEngine.DealerSlot;
        private static long s_tradeOfferMask;
        private static long s_tradeReqMask;
        private static int s_tradeOfferCash;
        private static int s_tradeReqCash;
        private static bool s_suppressTradeInputEvent;
        private static readonly Button[] s_tradePartnerBtns = new Button[5];
        private static readonly Text[] s_tradePartnerTexts = new Text[5];
        private static readonly Image[] s_tradePartnerDots = new Image[5];
        private static readonly int[] s_tradePartnerBoundSlots = new int[5];
        private static Text s_tradeLeftHeaderText;
        private static Text s_tradeRightHeaderText;
        private static Text s_tradeLeftEmptyText;
        private static Text s_tradeRightEmptyText;
        private static RectTransform s_tradeLeftContentRt;
        private static RectTransform s_tradeRightContentRt;
        private static readonly List<TradePropRowWidget> s_tradeLeftRows = new List<TradePropRowWidget>(28);
        private static readonly List<TradePropRowWidget> s_tradeRightRows = new List<TradePropRowWidget>(28);
        private static InputField s_tradeOfferCashInput;
        private static InputField s_tradeReqCashInput;
        private static Text s_tradeSummaryGiveText;
        private static Text s_tradeSummaryGetText;
        private static Button s_tradeSendBtn;

        private static GameObject s_incomingTradePanel;
        private static Text s_incomingTradeText;

        // Confirm Leave Match Modal («🏳 Покинуть партию»)
        private static GameObject s_leaveConfirmModal;
        private static Text s_leaveConfirmText;

        // Double-Check Action Confirmation Modal («Вы точно хотите заложить?...»)
        private static GameObject s_actionConfirmModal;
        private static Text s_actionConfirmTitleText;
        private static Text s_actionConfirmBodyText;
        private static Action s_pendingConfirmedAction;

        // Victory Summary Plaque
        private static GameObject s_victoryPanel;
        private static Text s_victoryText;

        // Bottom Monopoly Action Bar
        private static GameObject s_bottomBar;
        private static Button s_btnPause;
        private static Text s_btnPauseText;
        private static Button s_btnLeaveMatch;
        private static Text s_btnLeaveMatchText;
        private static Button s_btnOpenTrade;
        private static Button s_btnToggle2DBoard;
        private static Text s_btnToggle2DBoardText;
        private static Button s_btnTopDownBottom;
        private static Text s_btnTopDownBottomText;

        private static Button s_btnPrimaryAction;
        private static Text s_btnPrimaryActionText;
        private static Button s_btnSecondaryAction;
        private static Text s_btnSecondaryActionText;
        private static Button s_btnTertiaryAction;
        private static Text s_btnTertiaryActionText;

        public static int SelectedTileIndex { get { return s_selectedTile; } }
        public static int Hovered3DTileIndex { get { return s_hovered3DTile; } }

        public static int GetEffectiveDisplayBuyIn(CasinoMonopolyEngine mono)
        {
            if (mono == null) return CasinoMonopolyData.MinBuyInChips;
            if (mono.Stage == MonoMatchStage.Lobby && mono.CountPaidLobbyHumans() == 0)
            {
                return Mathf.Max(CasinoMonopolyData.MinBuyInChips, s_localDraftBuyIn);
            }
            return Mathf.Max(CasinoMonopolyData.MinBuyInChips, mono.BuyInChips);
        }

        public static bool IsBlockingModalOpen
        {
            get
            {
                return (s_actionConfirmModal != null && s_actionConfirmModal.activeSelf) ||
                       (s_tradeModal != null && s_tradeModal.activeSelf) ||
                       (s_leaveConfirmModal != null && s_leaveConfirmModal.activeSelf) ||
                       (s_lobbyPanel != null && s_lobbyPanel.activeSelf && s_lobbyBuyInInput != null && s_lobbyBuyInInput.isFocused);
            }
        }

        public static bool TryCloseTopModalOnEscape()
        {
            if (s_actionConfirmModal != null && s_actionConfirmModal.activeSelf)
            {
                CloseActionConfirmModal();
                return true;
            }
            if (s_leaveConfirmModal != null && s_leaveConfirmModal.activeSelf)
            {
                s_leaveConfirmModal.SetActive(false);
                CasinoMusicAndSfx.PlayChipClink();
                return true;
            }
            if (s_tradeModal != null && s_tradeModal.activeSelf)
            {
                s_tradeModal.SetActive(false);
                CasinoMonopolyEngine m = GetActiveMono();
                if (m != null) m.SendAction(CasinoMonopolyEngine.ActSetTradeModalOpen, 0);
                CasinoMusicAndSfx.PlayChipClink();
                return true;
            }
            if (s_showRulesGuide)
            {
                s_showRulesGuide = false;
                CasinoMusicAndSfx.PlayChipClink();
                return true;
            }
            if (s_cardPopupTimer > 0.01f)
            {
                s_cardPopupTimer = 0f;
                CasinoMusicAndSfx.PlayChipClink();
                return true;
            }
            if (s_showDeedCard)
            {
                s_showDeedCard = false;
                CasinoMusicAndSfx.PlayChipClink();
                return true;
            }
            if (s_show2DBoard)
            {
                s_show2DBoard = false;
                CasinoMusicAndSfx.PlayChipClink();
                return true;
            }
            return false;
        }

        public static void BuildIntoLayer(Transform diceHudLayer)
        {
            s_rootLayer = diceHudLayer.gameObject;
            s_built = true;

            BuildTopActorsStrip(diceHudLayer);
            Build2DBoardPanel(diceHudLayer);
            BuildRightDeedAndRulesPanel(diceHudLayer);
            BuildLobbyPanel(diceHudLayer);
            BuildAuctionPanel(diceHudLayer);
            BuildvictoryPlaque(diceHudLayer);
            BuildBottomActionDock(diceHudLayer);
            BuildTradeModals(diceHudLayer);
            BuildLeaveConfirmModal(diceHudLayer);
            BuildActionConfirmModal(diceHudLayer);
        }

        public static void OnCanvasDestroyed()
        {
            s_built = false;
            s_rootLayer = null;
            s_tradeModal = null;
            s_tradeOfferCashInput = null;
            s_tradeReqCashInput = null;
            s_tradeLeftRows.Clear();
            s_tradeRightRows.Clear();
            s_last2DBoardScaledBuyIn = -1;
            s_leaveConfirmModal = null;
            s_actionConfirmModal = null;
            s_pendingConfirmedAction = null;
            s_lobbyPanel = null;
            s_lobbyBuyInInput = null;
        }

        public static void ResetOnOpen(CasinoMultiplayerTable table)
        {
            s_hovered3DTile = -1;
            s_cardPopupTimer = 0f;
            s_lastAutoOpenedRevisitRollSeq = -1;
            s_show2DBoard = false;
            s_showDeedCard = false;
            s_showRulesGuide = false;
            s_pendingConfirmedAction = null;
            s_last2DBoardScaledBuyIn = -1;
            if (s_tradeModal != null) s_tradeModal.SetActive(false);
            if (s_leaveConfirmModal != null) s_leaveConfirmModal.SetActive(false);
            if (s_actionConfirmModal != null) s_actionConfirmModal.SetActive(false);

            CasinoMonopolyEngine mono = table != null ? table.GetComponent<CasinoMonopolyEngine>() : null;
            if (mono != null)
            {
                s_lastSeenCardPopupSeq = mono.CardPopupSeqId;
                s_localDraftBuyIn = Mathf.Max(CasinoMonopolyData.MinBuyInChips, mono.BuyInChips);
                s_lastSyncedLobbyBuyIn = mono.BuyInChips;
                if (s_lobbyBuyInInput != null)
                {
                    s_lobbyBuyInInput.text = s_localDraftBuyIn.ToString(CultureInfo.InvariantCulture);
                }
            }
        }

        public static void UpdateAndRefresh(CasinoMultiplayerTable table, float dt)
        {
            if (!s_built || table == null) return;
            CasinoMonopolyEngine mono = table.GetComponent<CasinoMonopolyEngine>();
            if (mono == null) return;

            Player local = Player.m_localPlayer;
            long myId = local != null ? local.GetPlayerID() : 0L;
            int mySlot = mono.FindHumanSlot(myId);
            MonoActorState me = (mySlot >= 0) ? mono.Actors[mySlot] : null;

            // Card popup timer
            if (mono.CardPopupSeqId != s_lastSeenCardPopupSeq)
            {
                s_lastSeenCardPopupSeq = mono.CardPopupSeqId;
                if (!string.IsNullOrEmpty(mono.CardPopupTitle))
                {
                    s_cardPopupTimer = 4.5f;
                }
            }
            if (s_cardPopupTimer > 0f)
            {
                s_cardPopupTimer = Mathf.Max(0f, s_cardPopupTimer - dt);
            }

            // 3D Tabletop Board Raycast Hover & Click to select any of the 40 Hasbro squares directly on the 3D table!
            Update3DBoardTileRaycast(table);

            // Auto-focus pending property when landing on unowned street or during auction
            if (mono.Stage == MonoMatchStage.Playing)
            {
                if (mono.Step == MonoTurnStep.Auction && mono.AuctionTile >= 0)
                {
                    s_selectedTile = mono.AuctionTile;
                    s_showDeedCard = true;
                }
                else if (mono.Step == MonoTurnStep.BuyOrAuctionDecision && mono.PendingTile >= 0 && mono.TurnActor == mySlot)
                {
                    s_selectedTile = mono.PendingTile;
                    s_showDeedCard = true;
                }
                else if (mySlot >= 0 && mono.TurnActor == mySlot && mono.RevisitedOwnedTile >= 0 &&
                         s_lastAutoOpenedRevisitRollSeq != mono.RollSeqId &&
                         mono.CanBuildHouseOnTile(mySlot, mono.RevisitedOwnedTile))
                {
                    s_lastAutoOpenedRevisitRollSeq = mono.RollSeqId;
                    s_selectedTile = mono.RevisitedOwnedTile;
                    s_showDeedCard = true;
                }
            }

            // Drawn Chance / Community Chest Card Popup (always visible regardless of 2D mini-board toggle!)
            bool showCard = s_cardPopupTimer > 0.01f && !string.IsNullOrEmpty(mono.CardPopupTitle);
            if (s_centerCardPopup != null)
            {
                s_centerCardPopup.SetActive(showCard);
                if (showCard)
                {
                    if (s_centerCardArtImg != null)
                    {
                        s_centerCardArtImg.sprite = CasinoAssetAtlas.GetSprite(
                            mono.CardPopupIsChance ? "MonoCard_Chance.png" : "MonoCard_Chest.png");
                    }
                    if (s_centerCardDeckTag != null)
                    {
                        s_centerCardDeckTag.text = mono.CardPopupIsChance
                            ? "<color=#FF9E44><b>КОЛОДА «ШАНС ?»</b></color>"
                            : "<color=#6EC4FF><b>КОЛОДА «ОБЩЕСТВЕННАЯ КАЗНА»</b></color>";
                    }
                    s_centerCardTitle.text = mono.CardPopupTitle;
                    s_centerCardBody.text = mono.CardPopupBody;
                }
            }

            string topDownLbl = CasinoSeatedCamera.IsTopDownBoardView ? "📷 Вид с места [V]" : "📷 Вид сверху [V]";
            if (s_btnTopDownTopText != null) s_btnTopDownTopText.text = topDownLbl;
            if (s_btnTopDownBottomText != null) s_btnTopDownBottomText.text = topDownLbl;

            RefreshTopActorsStrip(mono, mySlot);
            Refresh2DBoard(mono);
            RefreshRightDeedAndRules(mono, mySlot);
            RefreshLobby(mono, local, me);
            RefreshAuction(mono, mySlot, me);
            RefreshTradeUI(mono, mySlot, me);
            RefreshVictoryPlaque(mono);
            RefreshBottomDock(mono, mySlot, me);
        }

        private static void Update3DBoardTileRaycast(CasinoMultiplayerTable table)
        {
            s_hovered3DTile = -1;
            if (CasinoGamesUI.IsCustomBetModalOpen || IsBlockingModalOpen || CasinoSeatedCamera.IsFreelooking) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Camera cam = Utils.GetMainCamera();
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            Transform tr = table.transform;
            Vector3 boardOrigin = tr.TransformPoint(new Vector3(0f, Casino3DFurnitureBuilder.TableTopY + 0.004f, 0f));
            Plane boardPlane = new Plane(tr.up, boardOrigin);
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);

            float enter;
            if (!boardPlane.Raycast(ray, out enter) || enter <= 0.05f || enter > 6.5f) return;

            Vector3 localHit = tr.InverseTransformPoint(ray.GetPoint(enter));
            int hitTile = CasinoMonopolyData.HitTestBoardTileFromLocalXZ(new Vector2(localHit.x, localHit.z));
            if (hitTile >= 0)
            {
                s_hovered3DTile = hitTile;
                if (Input.GetMouseButtonDown(0))
                {
                    s_selectedTile = hitTile;
                    s_showDeedCard = true;
                    s_showRulesGuide = false;
                    CasinoMusicAndSfx.PlayChipClink();
                }
            }
        }

        // ====================================================================
        // REFRESH SECTIONS
        // ====================================================================
        private static void RefreshTopActorsStrip(CasinoMonopolyEngine mono, int mySlot)
        {
            for (int i = 0; i < CasinoMonopolyEngine.TotalActors; i++)
            {
                ActorStripWidget w = s_actorWidgets[i];
                MonoActorState a = mono.Actors[i];

                bool show = (mono.Stage == MonoMatchStage.Lobby)
                    ? (a.IsBot ? mono.IsBotSlotEnabledInLobby(i) : (a.PlayerId != 0L))
                    : (a.InMatch || a.Bankrupt);

                w.Root.SetActive(show);
                if (!show) continue;

                bool isTurn = (mono.Stage == MonoMatchStage.Playing && mono.TurnActor == i);
                w.TurnBorder.SetActive(isTurn);

                string dispName = a.IsBot
                    ? (i == CasinoMonopolyEngine.DealerSlot ? CasinoLocalization.Loc("$cas_ui_dealer") : CasinoLocalization.Loc("$cas_mono_bot_name"))
                    : (string.IsNullOrEmpty(a.Name) ? ("Игрок " + (i + 1)) : a.Name);
                if (dispName.Length > 11) dispName = dispName.Substring(0, 11);

                string youTag = (i == mySlot) ? " <color=#FFE468>★</color>" : "";
                w.NameText.text = (isTurn ? "<color=#FFE868>► </color>" : "") + "<b>" + dispName + "</b>" + youTag;

                if (a.Bankrupt)
                {
                    w.CashText.text = "<color=#FF6A6A><b>БАНКРОТ</b></color>";
                    w.SubText.text = "Выбыл из игры";
                }
                else if (mono.Stage == MonoMatchStage.Lobby)
                {
                    int previewCash = a.IsBot ? mono.BuyInChips : (a.PaidBuyIn ? a.Cash : 0);
                    w.CashText.text = string.Format("<color=#FFD858><b>{0:N0}</b></color>", previewCash);
                    w.SubText.text = a.IsBot ? "Участвует всегда" : (a.PaidBuyIn ? "<color=#68FFA4>Готов</color>" : "Выбирает ставку...");
                }
                else
                {
                    int propCnt = 0;
                    for (int t = 0; t < 40; t++) if (mono.Board[t].Owner == i) propCnt++;
                    w.CashText.text = string.Format("<color=#FFD858><b>{0:N0}</b></color> <size=11><color=#C8C0AA>({1} ул.)</color></size>", a.Cash, propCnt);

                    string locStr = a.InJail
                        ? ("<color=#FFA458>Тюрьма (" + a.JailTurns + "/3)</color>")
                        : CasinoMonopolyData.Tiles[Mathf.Clamp(a.Tile, 0, 39)].ShortRu;
                    if (!a.IsBot && !a.SeatedNow) locStr = "<color=#9AD8FF>⏸ Отошёл</color>";
                    w.SubText.text = locStr;
                }
            }
        }

        private static void Refresh2DBoard(CasinoMonopolyEngine mono)
        {
            s_board2DPanel.SetActive(s_show2DBoard);
            if (!s_show2DBoard) return;

            bool dub = (mono.Die1 == mono.Die2 && mono.RollSeqId > 0);
            s_centerDiceText.text = string.Format("🎲 <b>[ {0} ] + [ {1} ] = <color=#FFE268>{2}</color></b>{3}",
                mono.Die1, mono.Die2, mono.Die1 + mono.Die2,
                dub ? "  <color=#68FFA4><size=13>ДУБЛЬ!</size></color>" : "");

            int dispBuyIn = GetEffectiveDisplayBuyIn(mono);
            float mult = (float)dispBuyIn / CasinoMonopolyData.MinBuyInChips;
            s_centerScaleText.text = string.Format("Банк входа: <color=#FFD858><b>{0:N0}</b></color> (x{1:0.##})\nКруг «ВПЕРЁД»: <color=#68FFA4><b>+{2:N0}</b></color>",
                dispBuyIn, mult, CasinoMonopolyData.ScaleAmount(200, dispBuyIn));

            if (dispBuyIn != s_last2DBoardScaledBuyIn)
            {
                s_last2DBoardScaledBuyIn = dispBuyIn;
                for (int pt = 0; pt < 40; pt++)
                {
                    if (s_tileWidgets[pt] != null && s_tileWidgets[pt].PriceLabel != null)
                    {
                        int baseAmt = (pt == 0) ? 200 : CasinoMonopolyData.Tiles[pt].BasePrice;
                        int scaled = CasinoMonopolyData.ScaleAmount(baseAmt, dispBuyIn);
                        s_tileWidgets[pt].PriceLabel.text = (pt == 0)
                            ? ("ПОЛУЧИТЕ " + CasinoMonopolyData.FormatBoardMoneyCompact(scaled))
                            : CasinoMonopolyData.FormatBoardMoneyCompact(scaled);
                    }
                }
            }

            for (int t = 0; t < 40; t++)
            {
                BoardTileWidget tw = s_tileWidgets[t];
                MonoTileRuntime rt = mono.Board[t];

                tw.SelectOutline.SetActive(t == s_selectedTile || t == s_hovered3DTile);

                if (rt.Owner >= 0 && rt.Owner < CasinoMonopolyEngine.TotalActors)
                {
                    Color oc = CasinoMonopolyData.ActorTokenColors[rt.Owner];
                    tw.OwnerTint.color = new Color(oc.r, oc.g, oc.b, rt.Mortgaged ? 0.22f : 0.44f);
                }
                else
                {
                    tw.OwnerTint.color = new Color(0f, 0f, 0f, 0f);
                }

                if (rt.Mortgaged)
                {
                    tw.HouseText.text = "<color=#FF9488>З</color>";
                }
                else if (rt.Houses == 5)
                {
                    tw.HouseText.text = "<color=#FF4242>★О</color>";
                }
                else if (rt.Houses > 0)
                {
                    tw.HouseText.text = "<color=#58FF88>⌂" + rt.Houses + "</color>";
                }
                else
                {
                    tw.HouseText.text = "";
                }

                for (int a = 0; a < CasinoMonopolyEngine.TotalActors; a++)
                {
                    bool here = (mono.Stage != MonoMatchStage.Lobby) &&
                                mono.Actors[a].InMatch &&
                                !mono.Actors[a].Bankrupt &&
                                mono.Actors[a].Tile == t;
                    tw.TokenDots[a].gameObject.SetActive(here);
                }
            }
        }

        private static void RefreshRightDeedAndRules(CasinoMonopolyEngine mono, int mySlot)
        {
            s_guideToggleText.text = s_showRulesGuide ? "Карточка поля" : "? Правила";
            s_rulesPanel.SetActive(s_showRulesGuide);
            s_deedPanel.SetActive(!s_showRulesGuide && s_showDeedCard);

            if (s_showRulesGuide)
            {
                s_rulesTitleText.text = "МОНОПОЛИЯ HASBRO — ПРАВИЛА";
                s_rulesBodyText.text =
                    "• <b>Участники:</b> 1–4 игрока, а также настраиваемые в лобби <b>Дилер</b> и <b>«Бот»</b> (каждого ИИ можно включить или выключить отдельно!).\n" +
                    "• <b>Постройка домов и отелей:</b> Соберите весь цветовой квартал и <b>наступите повторно на свою улицу</b>, чтобы улучшить её на <b>+1 уровень</b> за визит (4 дома → Отель ★).\n" +
                    "• <b>Аукцион +50%:</b> Если вы выставляете свободное поле на аукцион, стартовая цена составляет <b>+50%</b> от номинала, а вся выручка с торгов уходит вам.\n" +
                    "• <b>Награда за победу:</b> Учитываются <b>100% стоимости всех ваших улиц, домов и отелей</b> + кошелёк! Против 2 ИИ — <color=#58FF98><b>x1.5 от прибыли</b></color>, против 1 ИИ — <color=#58FF98><b>x1.25 от прибыли</b></color>.\n" +
                    "• <b>Управление и таймер 15с:</b> Клик по любой клетке на 3D-столе открывает её карточку (<b>Esc</b> — закрыть); ход ждёт 15с после броска.";
                return;
            }

            if (!s_showDeedCard) return;

            int idx = Mathf.Clamp(s_selectedTile, 0, 39);
            MonoTileDef def = CasinoMonopolyData.Tiles[idx];
            MonoTileRuntime rt = mono.Board[idx];

            Color hdrCol = new Color(0.18f, 0.34f, 0.26f, 1f);
            bool lightHeader = false;
            if (def.Kind == MonoTileKind.Street && def.ColorGroup >= 0)
            {
                hdrCol = CasinoMonopolyData.GroupColors[def.ColorGroup];
                lightHeader = (def.ColorGroup == 1 || def.ColorGroup == 5); // Light Blue & Yellow use dark ink text!
            }
            else if (def.Kind == MonoTileKind.Railroad) hdrCol = new Color(0.16f, 0.18f, 0.22f, 1f);
            else if (def.Kind == MonoTileKind.Utility) hdrCol = new Color(0.18f, 0.42f, 0.62f, 1f);
            else if (def.Kind == MonoTileKind.Chance) hdrCol = new Color(0.84f, 0.38f, 0.14f, 1f);
            else if (def.Kind == MonoTileKind.CommunityChest) hdrCol = new Color(0.16f, 0.44f, 0.72f, 1f);
            else if (def.Kind == MonoTileKind.Tax) hdrCol = new Color(0.56f, 0.20f, 0.18f, 1f);

            s_deedHeaderBg.color = hdrCol;
            Color titleInk = lightHeader ? new Color(0.08f, 0.10f, 0.10f, 1f) : Color.white;
            s_deedTitleText.color = titleInk;
            if (s_deedSubHeaderText != null)
            {
                s_deedSubHeaderText.color = lightHeader ? new Color(0.16f, 0.18f, 0.18f, 0.85f) : new Color(1f, 0.94f, 0.78f, 0.90f);
                s_deedSubHeaderText.text = def.IsBuyable ? "КАРТОЧКА СОБСТВЕННИКА" : ("ОСОБОЕ ПОЛЕ  •  #" + idx);
            }
            s_deedTitleText.text = def.NameRu.ToUpperInvariant();

            if (!def.IsBuyable)
            {
                s_deedOwnerText.text = "<color=#3A423C><b>Банк / Правило поля</b></color>";
                if (def.Kind == MonoTileKind.Start)
                {
                    s_deedYieldBoxText.text = string.Format("Выплата за круг: <color=#157A3C><b>+{0:N0} фишек</b></color>", mono.Scale(200));
                    s_deedBodyText.text = string.Format("Каждый раз, когда ваша пешка останавливается на поле <b>«ВПЕРЁД»</b> или проходит его по кругу, Банк выплачивает вам жалование:\n\n<b>+{0:N0} фишек</b>", mono.Scale(200));
                }
                else if (def.Kind == MonoTileKind.Tax)
                {
                    s_deedYieldBoxText.text = string.Format("Налог в Банк: <color=#B82424><b>−{0:N0} фишек</b></color>", mono.Scale(def.BasePrice));
                    s_deedBodyText.text = string.Format("Обязательный сбор при остановке на клетке:\n\nЗаплатите в казну Банка <b>{0:N0} фишек</b>.", mono.Scale(def.BasePrice));
                }
                else if (def.Kind == MonoTileKind.Jail)
                {
                    s_deedYieldBoxText.text = string.Format("Выход за выкуп: <b>{0:N0} фишек</b> (или дубль)", mono.Scale(50));
                    s_deedBodyText.text = string.Format("<b>Просто посетитель:</b> безопасная остановка без штрафов.\n\n<b>В Тюрьме:</b> выбросите дубль (до 3 ходов), используйте карту «Амнистия» или оплатите штраф <b>{0:N0} фишек</b>.", mono.Scale(50));
                }
                else if (def.Kind == MonoTileKind.GoToJail)
                {
                    s_deedYieldBoxText.text = "Перемещение: <color=#B82424><b>Прямо в Тюрьму</b></color>";
                    s_deedBodyText.text = "Ваша пешка немедленно отправляется на клетку <b>«В Тюрьме»</b>.\n\nЖалование за прохождение поля «ВПЕРЁД» при этом не начисляется.";
                }
                else if (def.Kind == MonoTileKind.Chance)
                {
                    s_deedYieldBoxText.text = "Колода: <b>16 карт «ШАНС ?»</b>";
                    s_deedBodyText.text = "Возьмите верхнюю карточку из колоды <b>«ШАНС ?»</b>:\n• Переходы на улицы и вокзалы (с 2× рентой)\n• Премии и дивиденды Банка\n• Ремонт домов и отелей\n• Бесплатный выход из Тюрьмы";
                }
                else if (def.Kind == MonoTileKind.CommunityChest)
                {
                    s_deedYieldBoxText.text = "Колода: <b>16 карт «ОБЩЕСТВЕННАЯ КАЗНА»</b>";
                    s_deedBodyText.text = "Возьмите карточку из колоды <b>«КАЗНА»</b>:\n• Банковская ошибка, наследство, подарки от всех игроков\n• Налоговые и врачебные сборы\n• Бесплатный выход из Тюрьмы";
                }
                else
                {
                    s_deedYieldBoxText.text = "Статус: <color=#157A3C><b>Безопасная стоянка</b></color>";
                    s_deedBodyText.text = "Бесплатная стоянка — спокойная передышка в углу поля. Никакой ренты и налогов.";
                }

                if (s_deedDeckCardArtImg != null)
                {
                    bool showDeckCard = (def.Kind == MonoTileKind.Chance || def.Kind == MonoTileKind.CommunityChest);
                    s_deedDeckCardArtImg.gameObject.SetActive(showDeckCard);
                    if (showDeckCard)
                    {
                        s_deedDeckCardArtImg.sprite = CasinoAssetAtlas.GetSprite(
                            def.Kind == MonoTileKind.Chance ? "MonoCard_Chance.png" : "MonoCard_Chest.png");
                    }
                }

                s_btnBuildHouse.gameObject.SetActive(false);
                s_btnSellHouse.gameObject.SetActive(false);
                s_btnMortgage.gameObject.SetActive(false);
                return;
            }

            if (s_deedDeckCardArtImg != null) s_deedDeckCardArtImg.gameObject.SetActive(false);

            int price = mono.Scale(def.BasePrice);
            int mortVal = Mathf.Max(1, price / 2);
            int unmortCost = Mathf.Max(1, Mathf.CeilToInt(price * 0.55f));

            if (rt.Owner < 0)
            {
                s_deedOwnerText.text = string.Format("Владелец: <color=#157A3C><b>Свободно (Банк)</b></color>  •  Цена: <b>{0:N0}</b>", price);
            }
            else
            {
                string oName = string.IsNullOrEmpty(mono.Actors[rt.Owner].Name) ? ("Игрок " + (rt.Owner + 1)) : mono.Actors[rt.Owner].Name;
                string mTag = rt.Mortgaged ? " <color=#B82424><b>[В ЗАЛОГЕ]</b></color>" : "";
                s_deedOwnerText.text = string.Format("Владелец: <color=#8A4B08><b>{0}</b></color>{1}  •  Цена: <b>{2:N0}</b>", oName, mTag, price);
            }

            if (def.Kind == MonoTileKind.Street)
            {
                int r0 = mono.Scale(def.BaseRents[0]);
                int rFull = r0 * 2;
                int r1 = mono.Scale(def.BaseRents[1]);
                int r2 = mono.Scale(def.BaseRents[2]);
                int r3 = mono.Scale(def.BaseRents[3]);
                int r4 = mono.Scale(def.BaseRents[4]);
                int r5 = mono.Scale(def.BaseRents[5]);
                int hCost = mono.Scale(def.BaseHouseCost);

                bool ownerHasFullSet = (rt.Owner >= 0) && mono.OwnsFullColorGroup(rt.Owner, def.ColorGroup);
                int liveRent = (rt.Owner >= 0 && !rt.Mortgaged) ? mono.CalculateCurrentRent(idx, 7) : r0;
                if (rt.Owner < 0)
                {
                    s_deedYieldBoxText.text = string.Format("Принесёт ренту: <b>{0:N0}</b>  (с Отелем ★: <color=#157A3C><b>{1:N0}</b></color>)", r0, r5);
                }
                else if (rt.Mortgaged)
                {
                    s_deedYieldBoxText.text = string.Format("Сейчас приносит: <color=#B82424><b>0 (в залоге)</b></color>  •  Макс: <b>{0:N0}</b>", r5);
                }
                else
                {
                    s_deedYieldBoxText.text = string.Format("Сейчас приносит: <color=#157A3C><b>{0:N0} фишек</b></color>  •  Макс: <b>{1:N0}</b>", liveRent, r5);
                }

                int activeTier = (rt.Owner < 0 || rt.Mortgaged) ? -1 : (rt.Houses > 0 ? (rt.Houses + 1) : (ownerHasFullSet ? 1 : 0));
                s_deedBodyText.text = string.Format(
                    "<b>{0}</b>\n" +
                    "{1}Рента без построек: <b>{2:N0}</b>\n" +
                    "{3}Весь цветовой квартал (×2): <b>{4:N0}</b>\n" +
                    "{5}С 1 домом: <b>{6:N0}</b>\n" +
                    "{7}С 2 домами: <b>{8:N0}</b>\n" +
                    "{9}С 3 домами: <b>{10:N0}</b>\n" +
                    "{11}С 4 домами: <b>{12:N0}</b>\n" +
                    "{13}С ОТЕЛЕМ ★: <color=#157A3C><b>{14:N0}</b></color>\n\n" +
                    "Дом / Отель: <b>{15:N0}</b>  •  Построено: <b>{16}</b>\n" +
                    "Залог (50%): <b>{17:N0}</b>  •  Выкуп: <b>{18:N0}</b>",
                    CasinoMonopolyData.GroupNamesRu[def.ColorGroup],
                    activeTier == 0 ? "<color=#157A3C>► </color>" : "   ", r0,
                    activeTier == 1 ? "<color=#157A3C>► </color>" : "   ", rFull,
                    activeTier == 2 ? "<color=#157A3C>► </color>" : "   ", r1,
                    activeTier == 3 ? "<color=#157A3C>► </color>" : "   ", r2,
                    activeTier == 4 ? "<color=#157A3C>► </color>" : "   ", r3,
                    activeTier == 5 ? "<color=#157A3C>► </color>" : "   ", r4,
                    activeTier == 6 ? "<color=#157A3C>► </color>" : "   ", r5,
                    hCost,
                    rt.Houses == 5 ? "ОТЕЛЬ ★" : (rt.Houses + " дом."),
                    mortVal, unmortCost);
            }
            else if (def.Kind == MonoTileKind.Railroad)
            {
                int liveRent = (rt.Owner >= 0 && !rt.Mortgaged) ? mono.CalculateCurrentRent(idx, 7) : mono.Scale(25);
                s_deedYieldBoxText.text = (rt.Owner >= 0 && !rt.Mortgaged)
                    ? string.Format("Сейчас приносит: <color=#157A3C><b>{0:N0} фишек</b></color>  •  4 ж/д: <b>{1:N0}</b>", liveRent, mono.Scale(200))
                    : string.Format("Принесёт ренту: <b>{0:N0} – {1:N0} фишек</b>", mono.Scale(25), mono.Scale(200));

                s_deedBodyText.text = string.Format(
                    "<b>Железнодорожный вокзал</b>\n\n" +
                    "   Рента за 1 вокзал: <b>{0:N0}</b>\n" +
                    "   Если в собственности 2 ж/д: <b>{1:N0}</b>\n" +
                    "   Если в собственности 3 ж/д: <b>{2:N0}</b>\n" +
                    "   Все 4 вокзала: <color=#157A3C><b>{3:N0}</b></color>\n\n" +
                    "Залог банку (50%): <b>{4:N0}</b>  •  Выкуп: <b>{5:N0}</b>",
                    mono.Scale(25), mono.Scale(50), mono.Scale(100), mono.Scale(200), mortVal, unmortCost);
            }
            else
            {
                bool both = (rt.Owner >= 0) && (mono.Board[12].Owner == rt.Owner && !mono.Board[12].Mortgaged) &&
                            (mono.Board[28].Owner == rt.Owner && !mono.Board[28].Mortgaged);
                int curMult = both ? mono.Scale(10) : mono.Scale(4);
                s_deedYieldBoxText.text = (rt.Owner >= 0 && !rt.Mortgaged)
                    ? string.Format("Сейчас приносит: <color=#157A3C><b>{0:N0} × кубики</b></color> (~{1:N0})", curMult, curMult * 7)
                    : string.Format("Принесёт: <b>{0:N0}×</b> или <b>{1:N0}× сумма кубиков</b>", mono.Scale(4), mono.Scale(10));

                s_deedBodyText.text = string.Format(
                    "<b>Коммунальное предприятие</b>\n\n" +
                    "   1 предприятие: <b>{0:N0} × сумма очков на кубиках</b>\n" +
                    "   Оба предприятия (Электростанция + Водопровод):\n" +
                    "   <color=#157A3C><b>{1:N0} × сумма очков на кубиках</b></color>\n\n" +
                    "Залог банку (50%): <b>{2:N0}</b>  •  Выкуп: <b>{3:N0}</b>",
                    mono.Scale(4), mono.Scale(10), mortVal, unmortCost);
            }

            bool isMyTurnOwner = (mono.Stage == MonoMatchStage.Playing && !mono.IsPaused &&
                                  mySlot >= 0 && mono.TurnActor == mySlot && rt.Owner == mySlot);

            s_btnBuildHouse.gameObject.SetActive(def.Kind == MonoTileKind.Street && rt.Owner == mySlot && mono.Stage == MonoMatchStage.Playing);
            s_btnSellHouse.gameObject.SetActive(def.Kind == MonoTileKind.Street && rt.Owner == mySlot && mono.Stage == MonoMatchStage.Playing);
            s_btnMortgage.gameObject.SetActive(rt.Owner == mySlot && mono.Stage == MonoMatchStage.Playing);

            if (s_btnBuildHouse.gameObject.activeSelf)
            {
                int hc = mono.Scale(def.BaseHouseCost);
                bool canBuild = isMyTurnOwner && mono.CanBuildHouseOnTile(mySlot, idx);
                s_btnBuildHouse.interactable = canBuild;
                if (canBuild)
                {
                    s_btnBuildHouseText.text = (rt.Houses == 4 ? "+ Отель (" : "+ Дом (") + hc + ")";
                }
                else if (rt.Houses >= 5)
                {
                    s_btnBuildHouseText.text = "Макс: ОТЕЛЬ ★";
                }
                else if (!mono.OwnsFullColorGroup(mySlot, def.ColorGroup) || mono.AnyMortgagedInGroup(def.ColorGroup))
                {
                    s_btnBuildHouseText.text = "Нужен весь цвет";
                }
                else if (mono.TurnActor == mySlot && mono.RevisitedOwnedTile == idx && mono.BuiltOnCurrentVisit)
                {
                    s_btnBuildHouseText.text = "Улучшено (+1)";
                }
                else if (mono.TurnActor != mySlot || mono.RevisitedOwnedTile != idx)
                {
                    s_btnBuildHouseText.text = "Наступите снова";
                }
                else
                {
                    s_btnBuildHouseText.text = (rt.Houses == 4 ? "+ Отель (" : "+ Дом (") + hc + ")";
                }
            }
            if (s_btnSellHouse.gameObject.activeSelf)
            {
                int refH = Mathf.Max(1, mono.Scale(def.BaseHouseCost) / 2);
                s_btnSellHouse.interactable = isMyTurnOwner && mono.CanSellHouseOnTile(mySlot, idx);
                s_btnSellHouseText.text = "− Продать (+" + refH + ")";
            }
            if (s_btnMortgage.gameObject.activeSelf)
            {
                int mDelta = -Mathf.Max(1, Mathf.CeilToInt(price * 0.55f));
                bool canM = isMyTurnOwner && mono.CanToggleMortgage(mySlot, idx, out mDelta);
                s_btnMortgage.interactable = canM;
                s_btnMortgageText.text = rt.Mortgaged
                    ? ("Выкупить (" + Mathf.Abs(mDelta) + ")")
                    : ("Заложить (+" + Mathf.Max(1, price / 2) + ")");
            }
        }

        private static void RefreshLobby(CasinoMonopolyEngine mono, Player local, MonoActorState me)
        {
            bool inLobby = (mono.Stage == MonoMatchStage.Lobby);
            s_lobbyPanel.SetActive(inLobby);
            if (!inLobby) return;

            int paidCount = mono.CountPaidLobbyHumans();
            if (paidCount > 0 && mono.BuyInChips != s_lastSyncedLobbyBuyIn)
            {
                s_lastSyncedLobbyBuyIn = mono.BuyInChips;
                s_localDraftBuyIn = mono.BuyInChips;
                if (s_lobbyBuyInInput != null && !s_lobbyBuyInInput.isFocused)
                {
                    s_lobbyBuyInInput.text = s_localDraftBuyIn.ToString(CultureInfo.InvariantCulture);
                }
            }

            bool canEditBots = (paidCount == 0) || (me != null && me.PaidBuyIn);
            if (s_lobbyToggleDealerBtn != null)
            {
                s_lobbyToggleDealerBtn.interactable = canEditBots;
                s_lobbyToggleDealerText.text = mono.EnableDealerBot ? "✓ Дилер (ИИ): ВКЛ" : "✕ Дилер (ИИ): ВЫКЛ";
                SetMonoBtnStyle(s_lobbyToggleDealerBtn, mono.EnableDealerBot ? "Ui_BtnEmerald.png" : "Ui_BtnSlate.png");
            }
            if (s_lobbyToggleBotBtn != null)
            {
                s_lobbyToggleBotBtn.interactable = canEditBots;
                s_lobbyToggleBotText.text = mono.EnableSecondBot ? "✓ Бот (ИИ): ВКЛ" : "✕ Бот (ИИ): ВЫКЛ";
                SetMonoBtnStyle(s_lobbyToggleBotBtn, mono.EnableSecondBot ? "Ui_BtnEmerald.png" : "Ui_BtnSlate.png");
            }

            int botCount = mono.GetEnabledLobbyBotCount();
            if (botCount == 2)
            {
                s_lobbyDescText.text =
                    "Против вас играют <b>Дилер</b> и <b>«Бот»</b> с кошельком равным вашей ставке.\n" +
                    "Обанкротьте обоих ИИ, чтобы получить <color=#68FFA4><b>x1.5 от заработанной прибыли</b></color>!";
            }
            else if (botCount == 1)
            {
                string oneBotName = mono.EnableDealerBot ? "<b>Дилер</b>" : "<b>«Бот»</b>";
                s_lobbyDescText.text =
                    "Против вас играет 1 ИИ (" + oneBotName + ") с кошельком равным вашей ставке.\n" +
                    "Обанкротьте его, чтобы получить <color=#68FFA4><b>x1.25 от заработанной прибыли</b></color>!";
            }
            else
            {
                s_lobbyDescText.text =
                    "Режим <b>PvP без ИИ</b> (требуется минимум <b>2 живых игрока</b>).\n" +
                    "Победитель партии забирает <color=#FFD858><b>весь общий банк фишек</b></color> участников!";
            }

            s_lobbyBuyInInput.interactable = (paidCount == 0);
            int shownBuyIn = (paidCount > 0) ? mono.BuyInChips : Mathf.Max(CasinoMonopolyData.MinBuyInChips, s_localDraftBuyIn);
            float scale = (float)shownBuyIn / CasinoMonopolyData.MinBuyInChips;
            int myInvChips = local != null ? CasinoChipSystem.CountChips(local) : 0;

            s_lobbyScalePreviewText.text = string.Format(
                "Стартовый кошелёк каждого участника: <color=#FFD858><b>{0:N0}</b></color> фишек  (Масштаб: <b>x{1:0.##}</b>)\n" +
                "Круг «ВПЕРЁД»: <color=#68FFA4><b>+{2:N0}</b></color>  •  Улицы: <b>{3:N0} – {4:N0}</b>  •  У вас в сумке: <b>{5:N0}</b>",
                shownBuyIn, scale,
                CasinoMonopolyData.ScaleAmount(200, shownBuyIn),
                CasinoMonopolyData.ScaleAmount(60, shownBuyIn),
                CasinoMonopolyData.ScaleAmount(400, shownBuyIn),
                myInvChips);

            bool alreadyPaid = (me != null && me.PaidBuyIn);
            if (alreadyPaid)
            {
                s_lobbyJoinBtnText.text = "Отменить готовность (вернуть " + me.Cash + ")";
                s_lobbyJoinBtn.interactable = true;
            }
            else
            {
                s_lobbyJoinBtnText.text = string.Format("★  Вступить в Монополию ({0:N0} фишек)  ★", shownBuyIn);
                s_lobbyJoinBtn.interactable = myInvChips >= shownBuyIn;
            }

            int minHumans = mono.GetMinHumansToStart();
            s_lobbyForceStartBtn.gameObject.SetActive(alreadyPaid && paidCount >= 1);
            if (paidCount < minHumans)
            {
                s_lobbyForceStartBtn.interactable = false;
                s_lobbyForceStartBtnText.text = "Нужен мин. 2-й игрок (или включите ИИ выше)";
            }
            else
            {
                s_lobbyForceStartBtn.interactable = true;
                string aiSuffix = (botCount == 2) ? " + Дилер + Бот"
                    : (botCount == 1 ? (mono.EnableDealerBot ? " + Дилер" : " + Бот") : " • PvP без ИИ");
                s_lobbyForceStartBtnText.text = "Начать партию сейчас (" + paidCount + " игр." + aiSuffix + ")";
            }
        }

        private static void RefreshAuction(CasinoMonopolyEngine mono, int mySlot, MonoActorState me)
        {
            bool show = (mono.Stage == MonoMatchStage.Playing && mono.Step == MonoTurnStep.Auction && mono.AuctionTile >= 0);
            s_auctionPanel.SetActive(show);
            if (!show) return;

            MonoTileDef def = CasinoMonopolyData.Tiles[mono.AuctionTile];
            s_aucColorBar.color = (def.Kind == MonoTileKind.Street && def.ColorGroup >= 0)
                ? CasinoMonopolyData.GroupColors[def.ColorGroup]
                : new Color(0.26f, 0.34f, 0.42f, 1f);
            bool hasSeller = (mono.AuctionSellerSlot >= 0 && mono.AuctionSellerSlot < CasinoMonopolyEngine.TotalActors);
            s_aucTitleText.text = hasSeller
                ? string.Format("АУКЦИОН (+50%): {0}  <size=13><color=#FFE488>(старт {1:N0})</color></size>", def.NameRu, mono.AuctionStartPrice)
                : string.Format("АУКЦИОН: {0}  <size=14><color=#CFC6B0>(номинал {1:N0})</color></size>", def.NameRu, mono.Scale(def.BasePrice));

            string leader = (mono.AuctionHighBidder >= 0)
                ? (mono.Actors[mono.AuctionHighBidder].Name + " — <color=#68FFA4><b>" + mono.AuctionHighBid + "</b></color> фишек")
                : "<color=#CFC6B0>Ставок ещё нет</color>";
            s_aucBidInfoText.text = hasSeller
                ? string.Format("Выручка → <color=#FFD858><b>{0}</b></color>  •  Лидер: {1}", mono.Actors[mono.AuctionSellerSlot].Name, leader)
                : ("Текущий лидер: " + leader);

            bool canBid = !mono.IsPaused && me != null && me.InMatch && !me.Bankrupt &&
                          ((mono.AuctionPassedMask & (1 << mySlot)) == 0);

            int b10 = GetAuctionButtonBid(mono, 0);
            int b50 = GetAuctionButtonBid(mono, 50);
            int b100 = GetAuctionButtonBid(mono, 100);

            s_aucBid10Text.text = "Ставка " + b10;
            s_aucBid50Text.text = "Ставка " + b50;
            s_aucBid100Text.text = "Ставка " + b100;

            s_aucBid10Btn.interactable = canBid && me.Cash >= b10;
            s_aucBid50Btn.interactable = canBid && me.Cash >= b50;
            s_aucBid100Btn.interactable = canBid && me.Cash >= b100;
            s_aucPassBtn.interactable = canBid;
        }

        private static void RefreshTradeUI(CasinoMonopolyEngine mono, int mySlot, MonoActorState me)
        {
            // Incoming Trade Prompt for a co-op human target
            bool hasIncoming = mono.Stage == MonoMatchStage.Playing &&
                               mono.PendingTrade.Active &&
                               mySlot >= 0 &&
                               mono.PendingTrade.ToActor == mySlot;
            s_incomingTradePanel.SetActive(hasIncoming);
            if (hasIncoming)
            {
                string fromName = mono.Actors[mono.PendingTrade.FromActor].Name;
                long offMask = mono.PendingTrade.OfferMask;
                if (offMask == 0L && mono.PendingTrade.OfferTile >= 0) offMask = 1L << mono.PendingTrade.OfferTile;
                long reqMask = mono.PendingTrade.RequestMask;
                if (reqMask == 0L && mono.PendingTrade.RequestTile >= 0) reqMask = 1L << mono.PendingTrade.RequestTile;

                string offList = CasinoMonopolyEngine.FormatTileMaskShort(offMask);
                string reqList = CasinoMonopolyEngine.FormatTileMaskShort(reqMask);
                if (string.IsNullOrEmpty(offList)) offList = "без улиц";
                if (string.IsNullOrEmpty(reqList)) reqList = "без улиц";

                s_incomingTradeText.text = string.Format(
                    "<b>СДЕЛКА ОТ {0}:</b>\n" +
                    "<color=#68FFA4><b>ВЫ ПОЛУЧАЕТЕ:</b></color> {1}  +  <b>{2:N0}</b> фишек\n" +
                    "<color=#FFE068><b>ВЫ ОТДАЁТЕ:</b></color> {3}  +  <b>{4:N0}</b> фишек",
                    fromName, offList, mono.PendingTrade.OfferCash, reqList, mono.PendingTrade.RequestCash);
            }

            if (s_tradeModal == null || !s_tradeModal.activeSelf) return;
            if (mono.Stage != MonoMatchStage.Playing || me == null || mono.TurnActor != mySlot)
            {
                s_tradeModal.SetActive(false);
                return;
            }

            EnsureValidTradeSelections(mono, mySlot);

            // 1) Partner selector pill bar (up to 5 active rivals)
            int btnIdx = 0;
            for (int i = 0; i < CasinoMonopolyEngine.TotalActors && btnIdx < 5; i++)
            {
                if (i == mySlot) continue;
                MonoActorState cand = mono.Actors[i];
                if (!cand.InMatch || cand.Bankrupt) continue;

                int propCnt = 0;
                for (int t = 0; t < 40; t++) if (mono.Board[t].Owner == i) propCnt++;

                s_tradePartnerBoundSlots[btnIdx] = i;
                Button pb = s_tradePartnerBtns[btnIdx];
                pb.gameObject.SetActive(true);
                bool selected = (i == s_tradeTargetSlot);
                SetMonoBtnStyle(pb, selected ? "Ui_BtnGold.png" : "Ui_BtnSlate.png");
                s_tradePartnerDots[btnIdx].color = CasinoMonopolyData.ActorTokenColors[i];

                string nm = string.IsNullOrEmpty(cand.Name) ? ("Игрок " + (i + 1)) : cand.Name;
                if (nm.Length > 10) nm = nm.Substring(0, 10);
                s_tradePartnerTexts[btnIdx].text = string.Format("<b>{0}</b>\n<size=10>{1:N0} • {2} ул.</size>", nm, cand.Cash, propCnt);
                btnIdx++;
            }
            for (int k = btnIdx; k < 5; k++) s_tradePartnerBtns[k].gameObject.SetActive(false);

            MonoActorState target = mono.Actors[s_tradeTargetSlot];
            string tgtName = string.IsNullOrEmpty(target.Name) ? ("Игрок " + (s_tradeTargetSlot + 1)) : target.Name;
            s_tradeLeftHeaderText.text = string.Format("<color=#68FFA4><b>ВЫ ОТДАЁТЕ</b></color>  <size=12><color=#CFC6B0>(в кошельке: {0:N0})</color></size>", me.Cash);
            s_tradeRightHeaderText.text = string.Format("<color=#FFD858><b>ВЫ ПОЛУЧАЕТЕ ОТ {0}</b></color>  <size=12><color=#CFC6B0>({1:N0})</color></size>", tgtName.ToUpperInvariant(), target.Cash);

            // 2) Populate both scrollable color-coded property checklists
            s_tradeOfferMask = RefreshTradeChecklistColumn(mono, mySlot, s_tradeLeftRows, s_tradeLeftContentRt, s_tradeLeftEmptyText, s_tradeOfferMask, true);
            s_tradeReqMask = RefreshTradeChecklistColumn(mono, s_tradeTargetSlot, s_tradeRightRows, s_tradeRightContentRt, s_tradeRightEmptyText, s_tradeReqMask, false);

            // 3) Sync cash InputFields cleanly when not actively typing
            if (s_tradeOfferCashInput != null && !s_tradeOfferCashInput.isFocused)
            {
                s_suppressTradeInputEvent = true;
                s_tradeOfferCashInput.text = s_tradeOfferCash.ToString(CultureInfo.InvariantCulture);
                s_suppressTradeInputEvent = false;
            }
            if (s_tradeReqCashInput != null && !s_tradeReqCashInput.isFocused)
            {
                s_suppressTradeInputEvent = true;
                s_tradeReqCashInput.text = s_tradeReqCash.ToString(CultureInfo.InvariantCulture);
                s_suppressTradeInputEvent = false;
            }

            // 4) Live two-line «ИТОГ СДЕЛКИ» summary & validity check
            int givePropVal, getPropVal;
            string giveStr = FormatTradeSideSummary(mono, s_tradeOfferMask, s_tradeOfferCash, out givePropVal);
            string getStr = FormatTradeSideSummary(mono, s_tradeReqMask, s_tradeReqCash, out getPropVal);
            s_tradeSummaryGiveText.text = string.Format("<color=#68FFA4><b>ВЫ ОТДАЁТЕ:</b></color> {0}  <color=#B8C0BA>(~{1:N0})</color>", giveStr, givePropVal + s_tradeOfferCash);
            s_tradeSummaryGetText.text = string.Format("<color=#FFD858><b>ВЫ ПОЛУЧАЕТЕ:</b></color> {0}  <color=#B8C0BA>(~{1:N0})</color>", getStr, getPropVal + s_tradeReqCash);

            bool hasAnyTile = (s_tradeOfferMask != 0L || s_tradeReqMask != 0L);
            bool giveNonEmpty = (s_tradeOfferMask != 0L || s_tradeOfferCash > 0);
            bool getNonEmpty = (s_tradeReqMask != 0L || s_tradeReqCash > 0);
            s_tradeSendBtn.interactable = hasAnyTile && giveNonEmpty && getNonEmpty;
        }

        private static long RefreshTradeChecklistColumn(
            CasinoMonopolyEngine mono, int ownerSlot, List<TradePropRowWidget> rows,
            RectTransform contentRt, Text emptyTxt, long currentMask, bool isOfferSide)
        {
            long cleanedMask = currentMask;
            int shown = 0;
            const float rowH = 34f;
            const float gap = 3f;

            for (int t = 0; t < 40; t++)
            {
                if (mono.Board[t].Owner != ownerSlot) continue;
                MonoTileDef d = CasinoMonopolyData.Tiles[t];
                if (!d.IsBuyable) continue;
                if (shown >= rows.Count) break;

                bool housesLock = (d.Kind == MonoTileKind.Street && mono.AnyHousesInGroup(d.ColorGroup));
                bool mortgaged = mono.Board[t].Mortgaged;
                long bit = 1L << t;
                if (housesLock) cleanedMask &= ~bit;
                bool isChecked = (cleanedMask & bit) != 0L;

                TradePropRowWidget r = rows[shown];
                r.BoundTileIdx = t;
                r.Root.SetActive(true);
                r.Root.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -shown * (rowH + gap) - 2f);

                if (d.Kind == MonoTileKind.Street && d.ColorGroup >= 0) r.Swatch.color = CasinoMonopolyData.GroupColors[d.ColorGroup];
                else if (d.Kind == MonoTileKind.Railroad) r.Swatch.color = new Color(0.24f, 0.28f, 0.34f, 1f);
                else r.Swatch.color = new Color(0.22f, 0.56f, 0.78f, 1f);

                r.Btn.interactable = !housesLock;
                if (housesLock)
                {
                    r.Bg.color = new Color(0.14f, 0.14f, 0.16f, 0.65f);
                    r.CheckText.text = "<color=#7E848C>[×]</color>";
                }
                else if (isChecked)
                {
                    r.Bg.color = isOfferSide ? new Color(0.12f, 0.36f, 0.22f, 0.94f) : new Color(0.36f, 0.29f, 0.10f, 0.94f);
                    r.CheckText.text = isOfferSide ? "<color=#68FFA4><b>[✓]</b></color>" : "<color=#FFD858><b>[✓]</b></color>";
                }
                else
                {
                    r.Bg.color = new Color(0.11f, 0.12f, 0.15f, 0.88f);
                    r.CheckText.text = "<color=#9AA2AE>[ ]</color>";
                }

                r.NameText.text = housesLock ? ("<color=#8E949E>" + d.NameRu + "</color>") : d.NameRu;
                int scaledPrice = mono.Scale(d.BasePrice);
                r.PriceText.text = mortgaged ? ("<color=#CFC6B0>" + (scaledPrice / 2).ToString("N0") + "</color>") : scaledPrice.ToString("N0");
                if (housesLock) r.TagText.text = "<color=#FF9078><b>[ДОМА]</b></color>";
                else if (mortgaged) r.TagText.text = "<color=#F0A858><b>[ЗАЛОГ]</b></color>";
                else r.TagText.text = "";

                shown++;
            }

            for (int k = shown; k < rows.Count; k++)
            {
                rows[k].Root.SetActive(false);
                rows[k].BoundTileIdx = -1;
            }

            if (contentRt != null)
            {
                contentRt.sizeDelta = new Vector2(contentRt.sizeDelta.x, Mathf.Max(228f, shown * (rowH + gap) + 8f));
            }
            if (emptyTxt != null)
            {
                emptyTxt.gameObject.SetActive(shown == 0);
            }
            return cleanedMask;
        }

        private static string FormatTradeSideSummary(CasinoMonopolyEngine mono, long mask, int cash, out int propValueSum)
        {
            propValueSum = 0;
            List<string> names = new List<string>();
            for (int t = 0; t < 40; t++)
            {
                if ((mask & (1L << t)) == 0L) continue;
                MonoTileDef d = CasinoMonopolyData.Tiles[t];
                names.Add(d.ShortRu);
                int p = mono.Scale(d.BasePrice);
                propValueSum += mono.Board[t].Mortgaged ? (p / 2) : p;
            }
            if (names.Count == 0 && cash <= 0) return "<color=#9AA2AE>ничего</color>";
            if (names.Count == 0) return string.Format("<b>{0:N0}</b> фишек", cash);
            string list = string.Join(", ", names.ToArray());
            if (cash <= 0) return list;
            return string.Format("{0} + <b>{1:N0}</b> фишек", list, cash);
        }

        private static void RefreshVictoryPlaque(CasinoMonopolyEngine mono)
        {
            bool show = (mono.Stage == MonoMatchStage.VictorySummary);
            s_victoryPanel.SetActive(show);
            if (show)
            {
                s_victoryText.text = mono.StatusBanner;
            }
        }

        private static void RefreshBottomDock(CasinoMonopolyEngine mono, int mySlot, MonoActorState me)
        {
            bool playing = (mono.Stage == MonoMatchStage.Playing);
            s_bottomBar.SetActive(playing);
            if (!playing) return;

            bool iAmActivePlayer = (me != null && me.InMatch && !me.Bankrupt);
            s_btnPause.gameObject.SetActive(iAmActivePlayer);
            s_btnPauseText.text = mono.IsPaused ? "▶ Продолжить" : "⏸ Пауза";

            s_btnLeaveMatch.gameObject.SetActive(iAmActivePlayer);
            s_btnLeaveMatchText.text = "🏳 Покинуть партию";

            s_btnToggle2DBoardText.text = s_show2DBoard ? "Поле 2D: ВКЛ" : "Поле 2D: СКРЫТО";

            bool myTurn = iAmActivePlayer && !mono.IsPaused && (mono.TurnActor == mySlot);
            s_btnOpenTrade.gameObject.SetActive(myTurn && (mono.Step == MonoTurnStep.WaitingForRoll || mono.Step == MonoTurnStep.ReadyToEndTurn));

            s_btnPrimaryAction.gameObject.SetActive(false);
            s_btnSecondaryAction.gameObject.SetActive(false);
            s_btnTertiaryAction.gameObject.SetActive(false);

            if (!myTurn) return;

            if (mono.Step == MonoTurnStep.WaitingForRoll)
            {
                s_btnPrimaryAction.gameObject.SetActive(true);
                s_btnPrimaryAction.interactable = true;
                s_btnPrimaryActionText.text = me.InJail ? "🎲 Бросить на дубль" : "★  🎲 Бросить кубики  ★";

                if (me.InJail)
                {
                    int fine = mono.Scale(50);
                    s_btnSecondaryAction.gameObject.SetActive(true);
                    s_btnSecondaryAction.interactable = me.Cash >= fine;
                    s_btnSecondaryActionText.text = "Штраф (" + fine + ")";

                    if (me.JailFreeCards > 0)
                    {
                        s_btnTertiaryAction.gameObject.SetActive(true);
                        s_btnTertiaryAction.interactable = true;
                        s_btnTertiaryActionText.text = "Карта Амнистии";
                    }
                }
            }
            else if (mono.Step == MonoTurnStep.BuyOrAuctionDecision && mono.PendingTile >= 0)
            {
                int price = mono.Scale(CasinoMonopolyData.Tiles[mono.PendingTile].BasePrice);
                s_btnPrimaryAction.gameObject.SetActive(true);
                s_btnPrimaryAction.interactable = me.Cash >= price;
                s_btnPrimaryActionText.text = string.Format("★  Купить за {0:N0}  ★", price);

                int aucStart = Mathf.Max(mono.Scale(10), Mathf.RoundToInt(price * 1.5f));
                s_btnSecondaryAction.gameObject.SetActive(true);
                s_btnSecondaryAction.interactable = true;
                s_btnSecondaryActionText.text = string.Format("На аукцион ({0:N0})", aucStart);
            }
            else if (mono.Step == MonoTurnStep.DebtSettlement)
            {
                s_btnPrimaryAction.gameObject.SetActive(true);
                s_btnPrimaryAction.interactable = me.Cash >= mono.DebtAmount;
                s_btnPrimaryActionText.text = string.Format("Оплатить долг ({0:N0})", mono.DebtAmount);

                s_btnSecondaryAction.gameObject.SetActive(true);
                s_btnSecondaryAction.interactable = true;
                s_btnSecondaryActionText.text = "Банкрот";
            }
            else if (mono.Step == MonoTurnStep.ReadyToEndTurn)
            {
                s_btnPrimaryAction.gameObject.SetActive(true);
                s_btnPrimaryAction.interactable = true;
                s_btnPrimaryActionText.text = (mono.EndTurnSecondsLeft >= 0)
                    ? string.Format("★  Завершить ход ({0}с)  ★", mono.EndTurnSecondsLeft)
                    : "★  Завершить ход  ★";
            }
        }

        // ====================================================================
        // BUTTON CLICK HANDLERS
        // ====================================================================
        private static CasinoMonopolyEngine GetActiveMono()
        {
            CasinoMultiplayerTable t = CasinoGamesUI.ActiveTable;
            return t != null ? t.GetComponent<CasinoMonopolyEngine>() : null;
        }

        private static void OnLobbyBuyInInputChanged(string raw)
        {
            int val;
            if (int.TryParse(raw != null ? raw.Trim() : "", NumberStyles.Integer, CultureInfo.InvariantCulture, out val))
            {
                s_localDraftBuyIn = Mathf.Clamp(val, CasinoMonopolyData.MinBuyInChips, 10000000);
            }
        }

        private static void SetLobbyBuyInPreset(int amount)
        {
            CasinoMonopolyEngine mono = GetActiveMono();
            if (mono == null || mono.CountPaidLobbyHumans() > 0) return;

            CasinoMusicAndSfx.PlayChipClink();
            s_localDraftBuyIn = Mathf.Max(CasinoMonopolyData.MinBuyInChips, amount);
            if (s_lobbyBuyInInput != null)
            {
                s_lobbyBuyInInput.text = s_localDraftBuyIn.ToString(CultureInfo.InvariantCulture);
            }
            mono.SendAction(CasinoMonopolyEngine.ActSetBuyIn, s_localDraftBuyIn);
        }

        private static void OnLobbyJoinOrCancelClicked()
        {
            CasinoMonopolyEngine mono = GetActiveMono();
            Player local = Player.m_localPlayer;
            if (mono == null || local == null || mono.Stage != MonoMatchStage.Lobby) return;

            int mySlot = mono.FindHumanSlot(local.GetPlayerID());
            if (mySlot >= 0 && mono.Actors[mySlot].PaidBuyIn)
            {
                CasinoMusicAndSfx.PlayChipClink();
                mono.SendAction(CasinoMonopolyEngine.ActRefundLobbyBuyIn);
                return;
            }

            int targetBuyIn = (mono.CountPaidLobbyHumans() > 0)
                ? mono.BuyInChips
                : Mathf.Max(CasinoMonopolyData.MinBuyInChips, s_localDraftBuyIn);

            if (!CasinoChipSystem.TrySpendChips(local, targetBuyIn))
            {
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            CasinoMusicAndSfx.PlayChipClink();
            if (mono.CountPaidLobbyHumans() == 0)
            {
                mono.SendAction(CasinoMonopolyEngine.ActSetBuyIn, targetBuyIn);
            }
            mono.SendAction(CasinoMonopolyEngine.ActPayBuyInAndReady, targetBuyIn);
        }

        private static void OnPrimaryBottomActionClicked()
        {
            CasinoMonopolyEngine mono = GetActiveMono();
            if (mono == null || mono.Stage != MonoMatchStage.Playing || mono.IsPaused) return;

            if (mono.Step == MonoTurnStep.WaitingForRoll)
            {
                CasinoMusicAndSfx.PlayDiceRoll();
                mono.SendAction(CasinoMonopolyEngine.ActRollDice);
            }
            else if (mono.Step == MonoTurnStep.BuyOrAuctionDecision)
            {
                CasinoMusicAndSfx.PlayChipClink();
                mono.SendAction(CasinoMonopolyEngine.ActBuyLandedProperty);
            }
            else if (mono.Step == MonoTurnStep.DebtSettlement)
            {
                CasinoMusicAndSfx.PlayChipClink();
                mono.SendAction(CasinoMonopolyEngine.ActPayPendingDebt);
            }
            else if (mono.Step == MonoTurnStep.ReadyToEndTurn)
            {
                CasinoMusicAndSfx.PlayChipClink();
                mono.SendAction(CasinoMonopolyEngine.ActEndTurn);
            }
        }

        private static int GetAuctionButtonBid(CasinoMonopolyEngine m, int extraBaseAboveStart)
        {
            if (m == null) return 10;
            int minFirst = Mathf.Max(m.Scale(10), m.AuctionStartPrice);
            if (m.AuctionHighBid <= 0)
            {
                return minFirst + (extraBaseAboveStart > 0 ? m.Scale(extraBaseAboveStart) : 0);
            }
            int step = extraBaseAboveStart <= 0 ? 10 : extraBaseAboveStart;
            return m.AuctionHighBid + m.Scale(step);
        }

        private static void SetMonoBtnStyle(Button btn, string spriteName)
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

        private static void OpenActionConfirmModal(string title, string questionHtml, Action onConfirm)
        {
            if (s_actionConfirmModal == null)
            {
                if (onConfirm != null) onConfirm();
                return;
            }
            s_pendingConfirmedAction = onConfirm;
            if (s_actionConfirmTitleText != null) s_actionConfirmTitleText.text = title;
            if (s_actionConfirmBodyText != null) s_actionConfirmBodyText.text = questionHtml;
            CasinoMusicAndSfx.PlayChipClink();
            s_actionConfirmModal.SetActive(true);

            CasinoMonopolyEngine m = GetActiveMono();
            if (m != null && m.Stage == MonoMatchStage.Playing)
            {
                m.SendAction(CasinoMonopolyEngine.ActSetTradeModalOpen, 1);
            }
        }

        private static void CloseActionConfirmModal()
        {
            s_pendingConfirmedAction = null;
            if (s_actionConfirmModal != null) s_actionConfirmModal.SetActive(false);
            CasinoMusicAndSfx.PlayChipClink();

            CasinoMonopolyEngine m = GetActiveMono();
            if (m != null && m.Stage == MonoMatchStage.Playing && (s_tradeModal == null || !s_tradeModal.activeSelf))
            {
                m.SendAction(CasinoMonopolyEngine.ActSetTradeModalOpen, 0);
            }
        }

        private static void OnDeedBuildHouseClicked()
        {
            CasinoMonopolyEngine m = GetActiveMono();
            Player local = Player.m_localPlayer;
            if (m == null || local == null) return;
            int tileIdx = Mathf.Clamp(s_selectedTile, 0, 39);
            int mySlot = m.FindHumanSlot(local.GetPlayerID());
            if (!m.CanBuildHouseOnTile(mySlot, tileIdx)) return;

            MonoTileDef def = CasinoMonopolyData.Tiles[tileIdx];
            int cost = m.Scale(def.BaseHouseCost);
            bool isHotel = (m.Board[tileIdx].Houses == 4);
            string what = isHotel ? "<b>ОТЕЛЬ ★</b>" : ("<b>Дом #" + (m.Board[tileIdx].Houses + 1) + "</b>");
            OpenActionConfirmModal(
                isHotel ? "ПОСТРОИТЬ ОТЕЛЬ?" : "ПОСТРОИТЬ ДОМ?",
                string.Format("Вы точно хотите построить {0} на улице <color=#FFD858>«{1}»</color> за <color=#FFE068><b>{2:N0} фишек</b></color>?",
                    what, def.NameRu, cost),
                () =>
                {
                    CasinoMonopolyEngine mono = GetActiveMono();
                    if (mono != null) mono.SendAction(CasinoMonopolyEngine.ActBuildHouse, tileIdx);
                });
        }

        private static void OnDeedSellHouseClicked()
        {
            CasinoMonopolyEngine m = GetActiveMono();
            Player local = Player.m_localPlayer;
            if (m == null || local == null) return;
            int tileIdx = Mathf.Clamp(s_selectedTile, 0, 39);
            int mySlot = m.FindHumanSlot(local.GetPlayerID());
            if (!m.CanSellHouseOnTile(mySlot, tileIdx)) return;

            MonoTileDef def = CasinoMonopolyData.Tiles[tileIdx];
            int refund = Mathf.Max(1, m.Scale(def.BaseHouseCost) / 2);
            OpenActionConfirmModal(
                "ПРОДАТЬ ПОСТРОЙКУ?",
                string.Format("Вы точно хотите <b>продать постройку</b> на улице <color=#FFD858>«{0}»</color> банку за <color=#68FFA4><b>+{1:N0} фишек</b></color>?",
                    def.NameRu, refund),
                () =>
                {
                    CasinoMonopolyEngine mono = GetActiveMono();
                    if (mono != null) mono.SendAction(CasinoMonopolyEngine.ActSellHouse, tileIdx);
                });
        }

        private static void OnDeedMortgageClicked()
        {
            CasinoMonopolyEngine m = GetActiveMono();
            Player local = Player.m_localPlayer;
            if (m == null || local == null) return;
            int tileIdx = Mathf.Clamp(s_selectedTile, 0, 39);
            int mySlot = m.FindHumanSlot(local.GetPlayerID());
            int delta;
            if (!m.CanToggleMortgage(mySlot, tileIdx, out delta)) return;

            MonoTileDef def = CasinoMonopolyData.Tiles[tileIdx];
            bool currentlyMortgaged = m.Board[tileIdx].Mortgaged;
            int price = m.Scale(def.BasePrice);
            int unmortCost = Mathf.Max(1, Mathf.CeilToInt(price * 0.55f));

            string title = currentlyMortgaged ? "ВЫКУПИТЬ ИЗ ЗАЛОГА?" : "ЗАЛОЖИТЬ ИМУЩЕСТВО?";
            string prompt = currentlyMortgaged
                ? string.Format("Вы точно хотите <b>выкупить</b> поле <color=#FFD858>«{0}»</color> из залога за <color=#FFE068><b>{1:N0} фишек</b></color>?",
                    def.NameRu, Mathf.Abs(delta))
                : string.Format("Вы точно хотите <b>заложить</b> поле <color=#FFD858>«{0}»</color> за <color=#68FFA4><b>+{1:N0} фишек</b></color>?\n<size=13><color=#CFC6B0>(В залоге поле не приносит ренту • Выкуп: {2:N0})</color></size>",
                    def.NameRu, delta, unmortCost);

            OpenActionConfirmModal(title, prompt, () =>
            {
                CasinoMonopolyEngine mono = GetActiveMono();
                if (mono != null) mono.SendAction(CasinoMonopolyEngine.ActToggleMortgage, tileIdx);
            });
        }

        private static void OnSecondaryBottomActionClicked()
        {
            CasinoMonopolyEngine mono = GetActiveMono();
            if (mono == null || mono.Stage != MonoMatchStage.Playing || mono.IsPaused) return;

            if (mono.Step == MonoTurnStep.WaitingForRoll)
            {
                CasinoMusicAndSfx.PlayChipClink();
                mono.SendAction(CasinoMonopolyEngine.ActPayJailFine);
            }
            else if (mono.Step == MonoTurnStep.BuyOrAuctionDecision && mono.PendingTile >= 0)
            {
                MonoTileDef def = CasinoMonopolyData.Tiles[mono.PendingTile];
                int nomPrice = mono.Scale(def.BasePrice);
                int aucStart = Mathf.Max(mono.Scale(10), Mathf.RoundToInt(nomPrice * 1.5f));
                OpenActionConfirmModal(
                    "ВЫСТАВИТЬ НА АУКЦИОН (+50%)?",
                    string.Format("Вы точно хотите выставить <color=#FFD858>«{0}»</color> на аукцион со стартовой ценой <color=#FFE068><b>{1:N0} фишек (+50%)</b></color>?\n<size=13><color=#68FFA4>Если другой участник купит поле на торгах, вся сумма уйдёт вам!</color></size>",
                        def.NameRu, aucStart),
                    () =>
                    {
                        CasinoMonopolyEngine m = GetActiveMono();
                        if (m != null) m.SendAction(CasinoMonopolyEngine.ActDeclineToAuction);
                    });
            }
            else if (mono.Step == MonoTurnStep.DebtSettlement)
            {
                OpenActionConfirmModal(
                    "ОБЪЯВИТЬ БАНКРОТСТВО?",
                    "Вы точно хотите <b>объявить себя банкротом</b> и завершить участие в текущей партии?",
                    () =>
                    {
                        CasinoMonopolyEngine m = GetActiveMono();
                        if (m != null) m.SendAction(CasinoMonopolyEngine.ActDeclareBankruptcy);
                    });
            }
        }

        private static void OnTertiaryBottomActionClicked()
        {
            CasinoMonopolyEngine mono = GetActiveMono();
            if (mono == null || mono.Stage != MonoMatchStage.Playing || mono.IsPaused) return;
            if (mono.Step == MonoTurnStep.WaitingForRoll)
            {
                CasinoMusicAndSfx.PlayChipClink();
                mono.SendAction(CasinoMonopolyEngine.ActUseJailCard);
            }
        }

        private static void OpenTradeModal()
        {
            CasinoMonopolyEngine mono = GetActiveMono();
            Player local = Player.m_localPlayer;
            if (mono == null || local == null) return;
            int mySlot = mono.FindHumanSlot(local.GetPlayerID());
            if (mySlot < 0 || mono.TurnActor != mySlot) return;

            s_tradeOfferMask = 0L;
            s_tradeReqMask = 0L;
            s_tradeOfferCash = 0;
            s_tradeReqCash = 0;
            s_tradeTargetSlot = CasinoMonopolyEngine.DealerSlot;
            EnsureValidTradeSelections(mono, mySlot);

            if (s_tradeOfferCashInput != null)
            {
                s_suppressTradeInputEvent = true;
                s_tradeOfferCashInput.text = "0";
                s_suppressTradeInputEvent = false;
            }
            if (s_tradeReqCashInput != null)
            {
                s_suppressTradeInputEvent = true;
                s_tradeReqCashInput.text = "0";
                s_suppressTradeInputEvent = false;
            }

            CasinoMusicAndSfx.PlayChipClink();
            s_tradeModal.SetActive(true);
            mono.SendAction(CasinoMonopolyEngine.ActSetTradeModalOpen, 1);
        }

        private static void EnsureValidTradeSelections(CasinoMonopolyEngine mono, int mySlot)
        {
            if (s_tradeTargetSlot < 0 || s_tradeTargetSlot >= CasinoMonopolyEngine.TotalActors ||
                s_tradeTargetSlot == mySlot || !mono.Actors[s_tradeTargetSlot].InMatch || mono.Actors[s_tradeTargetSlot].Bankrupt)
            {
                for (int i = 0; i < CasinoMonopolyEngine.TotalActors; i++)
                {
                    if (i != mySlot && mono.Actors[i].InMatch && !mono.Actors[i].Bankrupt)
                    {
                        s_tradeTargetSlot = i;
                        s_tradeReqMask = 0L;
                        s_tradeReqCash = 0;
                        break;
                    }
                }
            }

            for (int t = 0; t < 40; t++)
            {
                long bit = 1L << t;
                if ((s_tradeOfferMask & bit) != 0L && mono.Board[t].Owner != mySlot) s_tradeOfferMask &= ~bit;
                if ((s_tradeReqMask & bit) != 0L && mono.Board[t].Owner != s_tradeTargetSlot) s_tradeReqMask &= ~bit;
            }
            s_tradeOfferCash = Mathf.Clamp(s_tradeOfferCash, 0, mono.Actors[mySlot].Cash);
            s_tradeReqCash = Mathf.Clamp(s_tradeReqCash, 0, mono.Actors[s_tradeTargetSlot].Cash);
        }

        private static void SelectTradePartnerButton(int btnIdx)
        {
            CasinoMonopolyEngine mono = GetActiveMono();
            Player local = Player.m_localPlayer;
            if (mono == null || local == null) return;
            int mySlot = mono.FindHumanSlot(local.GetPlayerID());
            int cand = s_tradePartnerBoundSlots[btnIdx];
            if (cand < 0 || cand >= CasinoMonopolyEngine.TotalActors || cand == mySlot) return;
            if (!mono.Actors[cand].InMatch || mono.Actors[cand].Bankrupt) return;

            if (s_tradeTargetSlot != cand)
            {
                s_tradeTargetSlot = cand;
                s_tradeReqMask = 0L;
                s_tradeReqCash = 0;
                if (s_tradeReqCashInput != null)
                {
                    s_suppressTradeInputEvent = true;
                    s_tradeReqCashInput.text = "0";
                    s_suppressTradeInputEvent = false;
                }
                CasinoMusicAndSfx.PlayChipClink();
            }
        }

        private static void AdjustTradeCash(bool isOfferSide, int mode, int deltaBase)
        {
            CasinoMonopolyEngine mono = GetActiveMono();
            Player local = Player.m_localPlayer;
            if (mono == null || local == null) return;
            int mySlot = mono.FindHumanSlot(local.GetPlayerID());
            if (mySlot < 0) return;

            int maxCash = isOfferSide ? mono.Actors[mySlot].Cash : mono.Actors[s_tradeTargetSlot].Cash;
            int cur = isOfferSide ? s_tradeOfferCash : s_tradeReqCash;
            if (mode == 0) cur = 0;
            else if (mode == 1) cur = Mathf.Clamp(cur + mono.Scale(deltaBase), 0, maxCash);
            else cur = maxCash;

            if (isOfferSide)
            {
                s_tradeOfferCash = cur;
                if (s_tradeOfferCashInput != null)
                {
                    s_suppressTradeInputEvent = true;
                    s_tradeOfferCashInput.text = cur.ToString(CultureInfo.InvariantCulture);
                    s_suppressTradeInputEvent = false;
                }
            }
            else
            {
                s_tradeReqCash = cur;
                if (s_tradeReqCashInput != null)
                {
                    s_suppressTradeInputEvent = true;
                    s_tradeReqCashInput.text = cur.ToString(CultureInfo.InvariantCulture);
                    s_suppressTradeInputEvent = false;
                }
            }
            CasinoMusicAndSfx.PlayChipClink();
        }

        private static void OnTradeCashInputChanged(bool isOfferSide, string raw)
        {
            if (s_suppressTradeInputEvent) return;
            CasinoMonopolyEngine mono = GetActiveMono();
            Player local = Player.m_localPlayer;
            if (mono == null || local == null) return;
            int mySlot = mono.FindHumanSlot(local.GetPlayerID());
            if (mySlot < 0) return;

            int val = 0;
            int.TryParse(raw != null ? raw.Trim() : "", NumberStyles.Integer, CultureInfo.InvariantCulture, out val);
            int maxCash = isOfferSide ? mono.Actors[mySlot].Cash : mono.Actors[s_tradeTargetSlot].Cash;
            val = Mathf.Clamp(val, 0, maxCash);
            if (isOfferSide) s_tradeOfferCash = val;
            else s_tradeReqCash = val;
        }

        private static void OnSendTradeClicked()
        {
            CasinoMonopolyEngine m = GetActiveMono();
            Player p = Player.m_localPlayer;
            if (m == null || p == null) return;
            int mySlot = m.FindHumanSlot(p.GetPlayerID());
            if (mySlot < 0 || m.TurnActor != mySlot) return;

            EnsureValidTradeSelections(m, mySlot);
            bool hasAnyTile = (s_tradeOfferMask != 0L || s_tradeReqMask != 0L);
            bool giveNonEmpty = (s_tradeOfferMask != 0L || s_tradeOfferCash > 0);
            bool getNonEmpty = (s_tradeReqMask != 0L || s_tradeReqCash > 0);
            if (!hasAnyTile || !giveNonEmpty || !getNonEmpty) return;

            int tgtSlot = s_tradeTargetSlot;
            long offMask = s_tradeOfferMask;
            long reqMask = s_tradeReqMask;
            int offCash = s_tradeOfferCash;
            int reqCash = s_tradeReqCash;
            int giveVal, getVal;
            string giveSummary = FormatTradeSideSummary(m, offMask, offCash, out giveVal);
            string getSummary = FormatTradeSideSummary(m, reqMask, reqCash, out getVal);
            string partnerName = m.Actors[tgtSlot].Name;

            OpenActionConfirmModal(
                "ПОДТВЕРЖДЕНИЕ СДЕЛКИ",
                string.Format(
                    "Отправить предложение партнёру <color=#FFD858><b>{0}</b></color>?\n\n" +
                    "<color=#68FFA4><b>ВЫ ОТДАЁТЕ:</b></color> {1}\n" +
                    "<color=#FFD858><b>ВЫ ПОЛУЧАЕТЕ:</b></color> {2}",
                    partnerName, giveSummary, getSummary),
                () =>
                {
                    CasinoMonopolyEngine mono = GetActiveMono();
                    if (mono != null)
                    {
                        mono.SendTradeOffer(tgtSlot, offMask, offCash, reqMask, reqCash);
                    }
                    if (s_tradeModal != null) s_tradeModal.SetActive(false);
                });
        }

        // ====================================================================
        // UI CONSTRUCTION
        // ====================================================================
        private static void BuildTopActorsStrip(Transform root)
        {
            GameObject strip = new GameObject("MonoActorsTopStrip", typeof(RectTransform));
            strip.transform.SetParent(root, false);

            for (int i = 0; i < CasinoMonopolyEngine.TotalActors; i++)
            {
                float x = -475f + i * 190f;
                Vector2 pos = new Vector2(x, 408f);
                Vector2 size = new Vector2(182f, 68f);

                GameObject card = CasinoUiBuilder.CreateOrnatePanel(strip.transform, "MonoActor_" + i, pos, size, false);

                GameObject turnB = new GameObject("TurnGoldFrame", typeof(RectTransform), typeof(Image));
                turnB.transform.SetParent(card.transform, false);
                turnB.GetComponent<RectTransform>().sizeDelta = size + new Vector2(6f, 6f);
                Image tbImg = turnB.GetComponent<Image>();
                tbImg.color = new Color(1.0f, 0.86f, 0.24f, 0.35f);
                tbImg.raycastTarget = false;
                turnB.SetActive(false);

                GameObject dot = CasinoUiBuilder.CreatePanel(card.transform, "TokenDot", new Vector2(12f, 12f), CasinoMonopolyData.ActorTokenColors[i]);
                dot.GetComponent<RectTransform>().anchoredPosition = new Vector2(-74f, 19f);

                Text nm = CasinoUiBuilder.CreateLabel(card.transform, "Name", "", 13, TextAnchor.MiddleLeft,
                    Color.white, new Vector2(8f, 19f), new Vector2(146f, 18f));
                Text cs = CasinoUiBuilder.CreateLabel(card.transform, "Cash", "", 14, TextAnchor.MiddleCenter,
                    Color.white, new Vector2(0f, 0f), new Vector2(168f, 18f));
                Text sb = CasinoUiBuilder.CreateLabel(card.transform, "Sub", "", 11, TextAnchor.MiddleCenter,
                    new Color(0.82f, 0.80f, 0.72f), new Vector2(0f, -19f), new Vector2(168f, 16f));

                s_actorWidgets[i] = new ActorStripWidget
                {
                    Root = card,
                    TurnBorder = turnB,
                    ColorDot = dot.GetComponent<Image>(),
                    NameText = nm,
                    CashText = cs,
                    SubText = sb
                };
            }
        }

        private static void Build2DBoardPanel(Transform root)
        {
            const float BSize = 516f;
            s_board2DPanel = CasinoUiBuilder.CreateOrnatePanel(root, "Mono2DBoardPanel", new Vector2(-652f, -14f), new Vector2(BSize + 24f, BSize + 24f), false);

            GameObject boardImgGo = new GameObject("BoardSprite", typeof(RectTransform), typeof(Image));
            boardImgGo.transform.SetParent(s_board2DPanel.transform, false);
            RectTransform brt = boardImgGo.GetComponent<RectTransform>();
            brt.sizeDelta = new Vector2(BSize, BSize);
            Image bImg = boardImgGo.GetComponent<Image>();
            bImg.sprite = CasinoMonopolyData.GetCleanMaskedBoardSprite();

            for (int t = 0; t < 40; t++)
            {
                int tileIdx = t;
                Rect uv = CasinoMonopolyData.GetTileNormalizedUVRect(t);
                Vector2 cellPos = new Vector2((uv.center.x - 0.5f) * BSize, (uv.center.y - 0.5f) * BSize);
                Vector2 cellSize = new Vector2(uv.width * BSize, uv.height * BSize);

                GameObject cellGo = new GameObject("TileBtn_" + t, typeof(RectTransform), typeof(Image), typeof(Button));
                cellGo.transform.SetParent(boardImgGo.transform, false);
                RectTransform crt = cellGo.GetComponent<RectTransform>();
                crt.anchoredPosition = cellPos;
                crt.sizeDelta = cellSize;

                Image ownerImg = cellGo.GetComponent<Image>();
                ownerImg.color = new Color(0f, 0f, 0f, 0f);

                Button btn = cellGo.GetComponent<Button>();
                btn.targetGraphic = ownerImg;
                btn.onClick.AddListener(() =>
                {
                    s_selectedTile = tileIdx;
                    s_showDeedCard = true;
                    s_showRulesGuide = false;
                    CasinoMusicAndSfx.PlayChipClink();
                });

                GameObject selGo = CasinoUiBuilder.CreatePanel(cellGo.transform, "SelFrame", cellSize, new Color(1f, 0.92f, 0.32f, 0.28f));
                selGo.GetComponent<Image>().raycastTarget = false;
                CasinoUiBuilder.AddGoldOutline(selGo, new Color(1f, 0.88f, 0.24f, 0.96f), 2f);
                selGo.SetActive(false);

                Text hTxt = CasinoUiBuilder.CreateLabel(cellGo.transform, "Houses", "", 11, TextAnchor.MiddleCenter,
                    Color.white, Vector2.zero, cellSize);
                hTxt.fontStyle = FontStyle.Bold;
                hTxt.raycastTarget = false;

                BoardTileWidget bw = new BoardTileWidget
                {
                    Btn = btn,
                    OwnerTint = ownerImg,
                    SelectOutline = selGo,
                    HouseText = hTxt
                };

                for (int a = 0; a < CasinoMonopolyEngine.TotalActors; a++)
                {
                    GameObject tok = CasinoUiBuilder.CreatePanel(cellGo.transform, "Tok_" + a, new Vector2(10f, 10f), CasinoMonopolyData.ActorTokenColors[a]);
                    tok.GetComponent<Image>().raycastTarget = false;
                    CasinoUiBuilder.AddGoldOutline(tok, Color.black, 1f);
                    float ox = ((a % 3) - 1) * 9f;
                    float oy = ((a / 3) - 0.5f) * 9f;
                    tok.GetComponent<RectTransform>().anchoredPosition = new Vector2(ox, oy);
                    tok.SetActive(false);
                    bw.TokenDots[a] = tok.GetComponent<Image>();
                }

                s_tileWidgets[t] = bw;
            }

            // Crisp scaled price labels overlaid directly on the masked outer price rim of the 2D board
            for (int pt = 0; pt < 40; pt++)
            {
                Vector2 uvCenter, uvSize;
                float rotZ;
                if (!CasinoMonopolyData.TryGetTilePriceOverlayUV(pt, out uvCenter, out rotZ, out uvSize)) continue;

                GameObject plGo = new GameObject("Price2D_" + pt, typeof(RectTransform), typeof(Text));
                plGo.transform.SetParent(boardImgGo.transform, false);
                RectTransform prt = plGo.GetComponent<RectTransform>();
                prt.anchoredPosition = new Vector2((uvCenter.x - 0.5f) * BSize, (uvCenter.y - 0.5f) * BSize);
                prt.sizeDelta = new Vector2(uvSize.x * BSize * 2f, uvSize.y * BSize * 2f);
                prt.localRotation = Quaternion.Euler(0f, 0f, rotZ);
                prt.localScale = new Vector3(0.5f, 0.5f, 1f);

                Text pTxt = plGo.GetComponent<Text>();
                pTxt.font = CasinoUiBuilder.GetValheimFont();
                pTxt.fontSize = (pt == 0) ? 10 : 12;
                pTxt.fontStyle = FontStyle.Bold;
                pTxt.alignment = TextAnchor.MiddleCenter;
                pTxt.color = new Color(0.08f, 0.11f, 0.09f, 1f);
                pTxt.supportRichText = false;
                pTxt.raycastTarget = false;
                pTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
                pTxt.verticalOverflow = VerticalWrapMode.Overflow;
                pTxt.text = "";
                s_tileWidgets[pt].PriceLabel = pTxt;
            }
            s_last2DBoardScaledBuyIn = -1;

            // Center Board Live Dice & Scale HUD Plaque
            GameObject centerHud = CasinoUiBuilder.CreatePanel(boardImgGo.transform, "CenterBoardReadout",
                new Vector2(276f, 102f), new Color(0.05f, 0.11f, 0.09f, 0.88f));
            centerHud.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -92f);
            centerHud.GetComponent<Image>().raycastTarget = false;
            CasinoUiBuilder.AddGoldOutline(centerHud, new Color(0.88f, 0.72f, 0.30f, 0.85f), 1.5f);

            s_centerDiceText = CasinoUiBuilder.CreateLabel(centerHud.transform, "DiceTxt", "", 16, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0f, 24f), new Vector2(262f, 28f));
            s_centerDiceText.raycastTarget = false;
            s_centerScaleText = CasinoUiBuilder.CreateLabel(centerHud.transform, "ScaleTxt", "", 12, TextAnchor.MiddleCenter,
                new Color(0.86f, 0.84f, 0.76f), new Vector2(0f, -18f), new Vector2(262f, 44f));
            s_centerScaleText.raycastTarget = false;

            // Drawn Chance / Community Chest Card Popup with Illustrated Card Artwork («ШАНС ?» & «КАЗНА» Treasure Chest)
            s_centerCardPopup = CasinoUiBuilder.CreateOrnatePanel(root, "DrawnCardPopup",
                new Vector2(20f, 184f), new Vector2(536f, 178f), true);
            s_centerCardArtImg = CasinoUiBuilder.CreateSpriteIcon(s_centerCardPopup.transform, "CardArt",
                CasinoAssetAtlas.GetSprite("MonoCard_Chance.png"), new Vector2(-162f, 0f), new Vector2(180f, 118f));
            s_centerCardDeckTag = CasinoUiBuilder.CreateLabel(s_centerCardPopup.transform, "DeckTag", "", 12, TextAnchor.MiddleLeft,
                new Color(1.0f, 0.84f, 0.42f), new Vector2(88f, 58f), new Vector2(316f, 20f));
            s_centerCardTitle = CasinoUiBuilder.CreateLabel(s_centerCardPopup.transform, "CardTitle", "", 18, TextAnchor.MiddleLeft,
                new Color(1.0f, 0.90f, 0.46f), new Vector2(88f, 30f), new Vector2(316f, 28f));
            s_centerCardTitle.fontStyle = FontStyle.Bold;
            s_centerCardBody = CasinoUiBuilder.CreateLabel(s_centerCardPopup.transform, "CardBody", "", 14, TextAnchor.UpperLeft,
                Color.white, new Vector2(88f, -26f), new Vector2(316f, 84f));
            s_centerCardPopup.SetActive(false);
        }

        private static void BuildRightDeedAndRulesPanel(Transform root)
        {
            s_btnTopDownTop = CasinoUiBuilder.CreateStyledButton(root, "BtnMonoTopDownTop", "📷 Вид сверху [V]", 14,
                new Vector2(636f, 426f), new Vector2(188f, 42f), CasinoBtnStyle.Slate,
                () => { CasinoSeatedCamera.ToggleTopDownBoardView(); CasinoMusicAndSfx.PlayChipClink(); });
            s_btnTopDownTopText = s_btnTopDownTop.GetComponentInChildren<Text>();

            s_guideToggleBtn = CasinoUiBuilder.CreateStyledButton(root, "BtnMonoGuideToggle", "? Правила", 15,
                new Vector2(828f, 426f), new Vector2(174f, 42f), CasinoBtnStyle.Gold,
                () =>
                {
                    if (s_showRulesGuide) { s_showRulesGuide = false; s_showDeedCard = true; }
                    else { s_showRulesGuide = true; }
                    CasinoMusicAndSfx.PlayChipClink();
                });
            s_guideToggleText = s_guideToggleBtn.GetComponentInChildren<Text>();

            // Rules Panel
            s_rulesPanel = CasinoUiBuilder.CreateOrnatePanel(root, "MonoRulesPanel",
                new Vector2(724f, 42f), new Vector2(376f, 512f), false);
            s_rulesTitleText = CasinoUiBuilder.CreateLabel(s_rulesPanel.transform, "Title", "", 17, TextAnchor.MiddleCenter,
                new Color(1f, 0.86f, 0.42f), new Vector2(0f, 220f), new Vector2(342f, 28f));
            s_rulesTitleText.fontStyle = FontStyle.Bold;
            s_rulesBodyText = CasinoUiBuilder.CreateLabel(s_rulesPanel.transform, "Body", "", 14, TextAnchor.UpperLeft,
                new Color(0.94f, 0.91f, 0.83f), new Vector2(0f, -16f), new Vector2(340f, 426f));
            s_rulesBodyText.lineSpacing = 1.12f;
            s_rulesPanel.SetActive(false);

            // Authentic Physical White-Stock Hasbro Title Deed Card («КАРТОЧКА СОБСТВЕННИКА»)
            s_deedPanel = CasinoUiBuilder.CreatePanel(root, "MonoTitleDeedPanel",
                new Vector2(372f, 526f), new Color(0.965f, 0.945f, 0.895f, 0.98f));
            s_deedPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(724f, 38f);
            CasinoUiBuilder.AddGoldOutline(s_deedPanel, new Color(0.12f, 0.14f, 0.13f, 1f), 3f);

            // Inner classic thin black printed card border
            GameObject innerBorder = CasinoUiBuilder.CreatePanel(s_deedPanel.transform, "InnerCardFrame",
                new Vector2(354f, 508f), new Color(0.965f, 0.945f, 0.895f, 1f));
            innerBorder.GetComponent<Image>().raycastTarget = false;
            CasinoUiBuilder.AddGoldOutline(innerBorder, new Color(0.14f, 0.16f, 0.15f, 0.92f), 1.5f);

            GameObject hdr = CasinoUiBuilder.CreatePanel(s_deedPanel.transform, "DeedColorHeader",
                new Vector2(338f, 68f), CasinoMonopolyData.GroupColors[7]);
            hdr.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 212f);
            CasinoUiBuilder.AddGoldOutline(hdr, new Color(0.10f, 0.12f, 0.11f, 0.96f), 2f);
            s_deedHeaderBg = hdr.GetComponent<Image>();

            s_deedSubHeaderText = CasinoUiBuilder.CreateLabel(hdr.transform, "DeedSubHdr", "КАРТОЧКА СОБСТВЕННИКА", 11, TextAnchor.MiddleCenter,
                new Color(1f, 0.95f, 0.82f, 0.9f), new Vector2(0f, 19f), new Vector2(304f, 16f));
            s_deedSubHeaderText.fontStyle = FontStyle.Bold;

            s_deedTitleText = CasinoUiBuilder.CreateLabel(hdr.transform, "DeedTitle", "", 17, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0f, -7f), new Vector2(316f, 38f));
            s_deedTitleText.fontStyle = FontStyle.Bold;

            // Small [✕] button to hide the Title Deed card if desired (clicking any square reopens it!)
            CasinoUiBuilder.CreateStyledButton(s_deedPanel.transform, "BtnCloseDeed", "✕", 12,
                new Vector2(152f, 230f), new Vector2(28f, 28f), CasinoBtnStyle.Crimson,
                () => { s_showDeedCard = false; CasinoMusicAndSfx.PlayChipClink(); });

            s_deedOwnerText = CasinoUiBuilder.CreateLabel(s_deedPanel.transform, "DeedOwner", "", 14, TextAnchor.MiddleCenter,
                new Color(0.12f, 0.14f, 0.13f, 1f), new Vector2(0f, 160f), new Vector2(336f, 24f));

            // Highlighted Live Rent / Income Strip
            GameObject yieldStrip = CasinoUiBuilder.CreatePanel(s_deedPanel.transform, "YieldStrip",
                new Vector2(336f, 32f), new Color(0.88f, 0.92f, 0.86f, 1f));
            yieldStrip.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 128f);
            CasinoUiBuilder.AddGoldOutline(yieldStrip, new Color(0.22f, 0.42f, 0.28f, 0.65f), 1f);
            s_deedYieldBoxText = CasinoUiBuilder.CreateLabel(yieldStrip.transform, "YieldTxt", "", 13, TextAnchor.MiddleCenter,
                new Color(0.10f, 0.14f, 0.12f, 1f), Vector2.zero, new Vector2(324f, 28f));

            s_deedBodyText = CasinoUiBuilder.CreateLabel(s_deedPanel.transform, "DeedBody", "", 13, TextAnchor.UpperLeft,
                new Color(0.10f, 0.12f, 0.12f, 1f), new Vector2(4f, -14f), new Vector2(328f, 236f));
            s_deedBodyText.lineSpacing = 1.10f;

            s_deedDeckCardArtImg = CasinoUiBuilder.CreateSpriteIcon(s_deedPanel.transform, "DeedDeckCardArt",
                CasinoAssetAtlas.GetSprite("MonoCard_Chance.png"), new Vector2(0f, -158f), new Vector2(216f, 142f));
            s_deedDeckCardArtImg.gameObject.SetActive(false);

            s_btnBuildHouse = CasinoUiBuilder.CreateStyledButton(s_deedPanel.transform, "BtnBuildHouse", "", 14,
                new Vector2(-84f, -168f), new Vector2(164f, 40f), CasinoBtnStyle.Emerald, OnDeedBuildHouseClicked);
            s_btnBuildHouseText = s_btnBuildHouse.GetComponentInChildren<Text>();

            s_btnSellHouse = CasinoUiBuilder.CreateStyledButton(s_deedPanel.transform, "BtnSellHouse", "", 14,
                new Vector2(84f, -168f), new Vector2(164f, 40f), CasinoBtnStyle.Crimson, OnDeedSellHouseClicked);
            s_btnSellHouseText = s_btnSellHouse.GetComponentInChildren<Text>();

            s_btnMortgage = CasinoUiBuilder.CreateStyledButton(s_deedPanel.transform, "BtnMortgage", "", 14,
                new Vector2(0f, -216f), new Vector2(334f, 40f), CasinoBtnStyle.Slate, OnDeedMortgageClicked);
            s_btnMortgageText = s_btnMortgage.GetComponentInChildren<Text>();
        }

        private static void BuildLobbyPanel(Transform root)
        {
            s_lobbyPanel = CasinoUiBuilder.CreateOrnatePanel(root, "MonoLobbySetupPanel",
                new Vector2(40f, -16f), new Vector2(624f, 438f), false);

            s_lobbyTitleText = CasinoUiBuilder.CreateLabel(s_lobbyPanel.transform, "Title",
                "МОНОПОЛИЯ HASBRO  •  НАСТРОЙКА ПАРТИИ", 20, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.88f, 0.42f), new Vector2(0f, 180f), new Vector2(580f, 32f));
            s_lobbyTitleText.fontStyle = FontStyle.Bold;

            s_lobbyDescText = CasinoUiBuilder.CreateLabel(s_lobbyPanel.transform, "Desc",
                "", 14, TextAnchor.MiddleCenter, new Color(0.92f, 0.89f, 0.80f), new Vector2(0f, 128f), new Vector2(580f, 48f));

            s_lobbyBuyInInput = CasinoUiBuilder.CreateNumericInputField(s_lobbyPanel.transform, "BuyInInput", "1500", 24,
                new Vector2(-150f, 64f), new Vector2(216f, 50f), 8, OnLobbyBuyInInputChanged);
            s_lobbyBuyInInput.text = "1500";

            int[] presets = new int[] { 1500, 3000, 5000, 10000 };
            for (int i = 0; i < presets.Length; i++)
            {
                int val = presets[i];
                CasinoUiBuilder.CreateStyledButton(s_lobbyPanel.transform, "Preset_" + val, val.ToString("N0", CultureInfo.InvariantCulture), 13,
                    new Vector2(20f + i * 86f, 64f), new Vector2(80f, 44f), CasinoBtnStyle.Slate,
                    () => SetLobbyBuyInPreset(val));
            }

            // Independent «Дилер» & «Бот» On/Off Toggles
            s_lobbyToggleDealerBtn = CasinoUiBuilder.CreateStyledButton(s_lobbyPanel.transform, "BtnToggleDealerAi", "✓ Дилер (ИИ): ВКЛ", 14,
                new Vector2(-142f, 8f), new Vector2(268f, 40f), CasinoBtnStyle.Emerald,
                () => { CasinoMonopolyEngine m = GetActiveMono(); if (m != null) { CasinoMusicAndSfx.PlayChipClink(); m.SendAction(CasinoMonopolyEngine.ActToggleLobbyBot, 0); } });
            s_lobbyToggleDealerText = s_lobbyToggleDealerBtn.GetComponentInChildren<Text>();

            s_lobbyToggleBotBtn = CasinoUiBuilder.CreateStyledButton(s_lobbyPanel.transform, "BtnToggleSecondBotAi", "✓ Бот (ИИ): ВКЛ", 14,
                new Vector2(142f, 8f), new Vector2(268f, 40f), CasinoBtnStyle.Emerald,
                () => { CasinoMonopolyEngine m = GetActiveMono(); if (m != null) { CasinoMusicAndSfx.PlayChipClink(); m.SendAction(CasinoMonopolyEngine.ActToggleLobbyBot, 1); } });
            s_lobbyToggleBotText = s_lobbyToggleBotBtn.GetComponentInChildren<Text>();

            GameObject prevBox = CasinoUiBuilder.CreateOrnatePanel(s_lobbyPanel.transform, "ScalePrevBox",
                new Vector2(0f, -56f), new Vector2(576f, 64f), true);
            s_lobbyScalePreviewText = CasinoUiBuilder.CreateLabel(prevBox.transform, "PrevTxt", "", 14, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, new Vector2(556f, 56f));

            s_lobbyJoinBtn = CasinoUiBuilder.CreateStyledButton(s_lobbyPanel.transform, "BtnJoinMono", "", 17,
                new Vector2(0f, -128f), new Vector2(526f, 52f), CasinoBtnStyle.Gold, OnLobbyJoinOrCancelClicked);
            s_lobbyJoinBtnText = s_lobbyJoinBtn.GetComponentInChildren<Text>();

            s_lobbyForceStartBtn = CasinoUiBuilder.CreateStyledButton(s_lobbyPanel.transform, "BtnForceStartMono", "", 14,
                new Vector2(0f, -180f), new Vector2(456f, 38f), CasinoBtnStyle.Emerald,
                () => { CasinoMonopolyEngine m = GetActiveMono(); if (m != null) m.SendAction(CasinoMonopolyEngine.ActForceStartLobby); });
            s_lobbyForceStartBtnText = s_lobbyForceStartBtn.GetComponentInChildren<Text>();
            s_lobbyForceStartBtn.gameObject.SetActive(false);
        }

        private static void BuildAuctionPanel(Transform root)
        {
            s_auctionPanel = CasinoUiBuilder.CreateOrnatePanel(root, "MonoLiveAuctionPanel",
                new Vector2(40f, -210f), new Vector2(584f, 198f), false);

            GameObject bar = CasinoUiBuilder.CreatePanel(s_auctionPanel.transform, "ColorBar", new Vector2(550f, 38f), CasinoMonopolyData.GroupColors[4]);
            bar.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 64f);
            s_aucColorBar = bar.GetComponent<Image>();

            s_aucTitleText = CasinoUiBuilder.CreateLabel(bar.transform, "AucTitle", "", 17, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, new Vector2(536f, 34f));
            s_aucTitleText.fontStyle = FontStyle.Bold;

            s_aucBidInfoText = CasinoUiBuilder.CreateLabel(s_auctionPanel.transform, "AucInfo", "", 16, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0f, 14f), new Vector2(540f, 28f));

            s_aucBid10Btn = CasinoUiBuilder.CreateStyledButton(s_auctionPanel.transform, "BtnBid10", "", 14,
                new Vector2(-206f, -48f), new Vector2(132f, 48f), CasinoBtnStyle.Emerald,
                () => { CasinoMonopolyEngine m = GetActiveMono(); if (m != null) { CasinoMusicAndSfx.PlayChipClink(); m.SendAction(CasinoMonopolyEngine.ActAuctionBid, GetAuctionButtonBid(m, 0)); } });
            s_aucBid10Text = s_aucBid10Btn.GetComponentInChildren<Text>();

            s_aucBid50Btn = CasinoUiBuilder.CreateStyledButton(s_auctionPanel.transform, "BtnBid50", "", 14,
                new Vector2(-68f, -48f), new Vector2(132f, 48f), CasinoBtnStyle.Emerald,
                () => { CasinoMonopolyEngine m = GetActiveMono(); if (m != null) { CasinoMusicAndSfx.PlayChipClink(); m.SendAction(CasinoMonopolyEngine.ActAuctionBid, GetAuctionButtonBid(m, 50)); } });
            s_aucBid50Text = s_aucBid50Btn.GetComponentInChildren<Text>();

            s_aucBid100Btn = CasinoUiBuilder.CreateStyledButton(s_auctionPanel.transform, "BtnBid100", "", 14,
                new Vector2(70f, -48f), new Vector2(132f, 48f), CasinoBtnStyle.Gold,
                () => { CasinoMonopolyEngine m = GetActiveMono(); if (m != null) { CasinoMusicAndSfx.PlayChipClink(); m.SendAction(CasinoMonopolyEngine.ActAuctionBid, GetAuctionButtonBid(m, 100)); } });
            s_aucBid100Text = s_aucBid100Btn.GetComponentInChildren<Text>();

            s_aucPassBtn = CasinoUiBuilder.CreateStyledButton(s_auctionPanel.transform, "BtnBidPass", "Пас", 15,
                new Vector2(208f, -48f), new Vector2(128f, 48f), CasinoBtnStyle.Crimson,
                () => { CasinoMonopolyEngine m = GetActiveMono(); if (m != null) { CasinoMusicAndSfx.PlayChipClink(); m.SendAction(CasinoMonopolyEngine.ActAuctionPass); } });

            s_auctionPanel.SetActive(false);
        }

        private static void BuildvictoryPlaque(Transform root)
        {
            s_victoryPanel = CasinoUiBuilder.CreateOrnatePanel(root, "MonoVictoryPlaque",
                new Vector2(40f, 10f), new Vector2(620f, 150f), true);
            s_victoryText = CasinoUiBuilder.CreateLabel(s_victoryPanel.transform, "VictoryTxt", "", 20, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.92f, 0.48f), Vector2.zero, new Vector2(586f, 126f));
            s_victoryText.fontStyle = FontStyle.Bold;
            s_victoryPanel.SetActive(false);
        }

        private static void BuildBottomActionDock(Transform root)
        {
            s_bottomBar = new GameObject("MonoBottomControls", typeof(RectTransform));
            s_bottomBar.transform.SetParent(root, false);

            s_btnPause = CasinoUiBuilder.CreateStyledButton(s_bottomBar.transform, "BtnMonoPause", "⏸ Пауза", 14,
                new Vector2(-836f, -490f), new Vector2(142f, 52f), CasinoBtnStyle.Slate,
                () => { CasinoMonopolyEngine m = GetActiveMono(); if (m != null) { CasinoMusicAndSfx.PlayChipClink(); m.SendAction(CasinoMonopolyEngine.ActTogglePause); } });
            s_btnPauseText = s_btnPause.GetComponentInChildren<Text>();

            s_btnLeaveMatch = CasinoUiBuilder.CreateStyledButton(s_bottomBar.transform, "BtnMonoLeaveMatch", "🏳 Покинуть партию", 13,
                new Vector2(-668f, -490f), new Vector2(176f, 52f), CasinoBtnStyle.Crimson,
                () =>
                {
                    CasinoMonopolyEngine m = GetActiveMono();
                    Player p = Player.m_localPlayer;
                    if (m == null || p == null) return;
                    int sl = m.FindHumanSlot(p.GetPlayerID());
                    int cashNow = (sl >= 0) ? m.Actors[sl].Cash : 0;
                    int humans = m.CountActiveHumans();
                    s_leaveConfirmText.text = string.Format(
                        "<b>ПОКИНУТЬ ПАРТИЮ МОНОПОЛИИ?</b>\n\n" +
                        "Вы заберёте в инвентарь остаток наличных фишек со стола: <color=#FFD858><b>{0:N0} фишек</b></color> (без бонуса победы).\n" +
                        "{1}",
                        (m.ActiveBotsAtMatchStart == 0) ? Mathf.Min(cashNow, m.BuyInChips) : cashNow,
                        humans >= 2
                            ? (m.ActiveBotsAtMatchStart == 0 && humans == 2
                                ? "Ваш соперник автоматически победит и заберёт оставшийся PvP-банк!"
                                : "Все купленные вами улицы будут автоматически выставлены на <b>Аукцион</b> для оставшихся участников!")
                            : "Так как вы единственный игрок за столом, партия завершится и поле вернётся в первоначальный вид.");
                    CasinoMusicAndSfx.PlayChipClink();
                    s_leaveConfirmModal.SetActive(true);
                });
            s_btnLeaveMatchText = s_btnLeaveMatch.GetComponentInChildren<Text>();

            s_btnTopDownBottom = CasinoUiBuilder.CreateStyledButton(s_bottomBar.transform, "BtnMonoTopDownBot", "📷 Вид сверху [V]", 13,
                new Vector2(-484f, -490f), new Vector2(174f, 52f), CasinoBtnStyle.Gold,
                () => { CasinoSeatedCamera.ToggleTopDownBoardView(); CasinoMusicAndSfx.PlayChipClink(); });
            s_btnTopDownBottomText = s_btnTopDownBottom.GetComponentInChildren<Text>();

            s_btnToggle2DBoard = CasinoUiBuilder.CreateStyledButton(s_bottomBar.transform, "BtnToggle2DBoard", "Поле 2D: СКРЫТО", 13,
                new Vector2(-314f, -490f), new Vector2(150f, 52f), CasinoBtnStyle.Slate,
                () => { s_show2DBoard = !s_show2DBoard; CasinoMusicAndSfx.PlayChipClink(); });
            s_btnToggle2DBoardText = s_btnToggle2DBoard.GetComponentInChildren<Text>();

            s_btnOpenTrade = CasinoUiBuilder.CreateStyledButton(s_bottomBar.transform, "BtnOpenTrade", "⇄ Сделка", 14,
                new Vector2(-160f, -490f), new Vector2(138f, 52f), CasinoBtnStyle.Gold, OpenTradeModal);

            s_btnTertiaryAction = CasinoUiBuilder.CreateStyledButton(s_bottomBar.transform, "BtnMonoTert", "", 15,
                new Vector2(280f, -490f), new Vector2(180f, 54f), CasinoBtnStyle.Slate, OnTertiaryBottomActionClicked);
            s_btnTertiaryActionText = s_btnTertiaryAction.GetComponentInChildren<Text>();

            s_btnSecondaryAction = CasinoUiBuilder.CreateStyledButton(s_bottomBar.transform, "BtnMonoSec", "", 16,
                new Vector2(490f, -490f), new Vector2(210f, 54f), CasinoBtnStyle.Crimson, OnSecondaryBottomActionClicked);
            s_btnSecondaryActionText = s_btnSecondaryAction.GetComponentInChildren<Text>();

            s_btnPrimaryAction = CasinoUiBuilder.CreateStyledButton(s_bottomBar.transform, "BtnMonoPrimary", "", 18,
                new Vector2(768f, -490f), new Vector2(316f, 58f), CasinoBtnStyle.Gold, OnPrimaryBottomActionClicked);
            s_btnPrimaryActionText = s_btnPrimaryAction.GetComponentInChildren<Text>();
        }

        private static void BuildTradeModals(Transform root)
        {
            // Incoming co-op multi-street trade banner
            s_incomingTradePanel = CasinoUiBuilder.CreateOrnatePanel(root, "MonoIncomingTrade",
                new Vector2(40f, 150f), new Vector2(640f, 236f), true);
            s_incomingTradeText = CasinoUiBuilder.CreateLabel(s_incomingTradePanel.transform, "Txt", "", 15, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0f, 34f), new Vector2(604f, 134f));
            CasinoUiBuilder.CreateStyledButton(s_incomingTradePanel.transform, "BtnAcc", "✓ Принять сделку", 15,
                new Vector2(-118f, -76f), new Vector2(210f, 46f), CasinoBtnStyle.Emerald,
                () => { CasinoMonopolyEngine m = GetActiveMono(); if (m != null) { CasinoMusicAndSfx.PlayChipClink(); m.SendAction(CasinoMonopolyEngine.ActRespondTrade, 1); } });
            CasinoUiBuilder.CreateStyledButton(s_incomingTradePanel.transform, "BtnDec", "✕ Отклонить", 15,
                new Vector2(118f, -76f), new Vector2(210f, 46f), CasinoBtnStyle.Crimson,
                () => { CasinoMonopolyEngine m = GetActiveMono(); if (m != null) { CasinoMusicAndSfx.PlayChipClink(); m.SendAction(CasinoMonopolyEngine.ActRespondTrade, 0); } });
            s_incomingTradePanel.SetActive(false);

            // Two-Column Multi-Street Trade Builder Modal («ВЫ ОТДАЁТЕ» | «ВЫ ПОЛУЧАЕТЕ»)
            s_tradeModal = CasinoUiBuilder.CreateOrnatePanel(root, "MonoTradeModal",
                new Vector2(0f, 10f), new Vector2(900f, 616f), false);
            CasinoUiBuilder.CreateLabel(s_tradeModal.transform, "Title", "⇄  ОБМЕН УЛИЦАМИ И ФИШКАМИ", 20, TextAnchor.MiddleCenter,
                new Color(1f, 0.88f, 0.42f), new Vector2(0f, 276f), new Vector2(780f, 30f)).fontStyle = FontStyle.Bold;

            // Partner selection pill bar (up to 5 active rivals)
            for (int p = 0; p < 5; p++)
            {
                int slotIdxBtn = p;
                Button pb = CasinoUiBuilder.CreateStyledButton(s_tradeModal.transform, "PartnerBtn_" + p, "", 12,
                    new Vector2(-340f + p * 170f, 224f), new Vector2(162f, 48f), CasinoBtnStyle.Slate,
                    () => SelectTradePartnerButton(slotIdxBtn));
                s_tradePartnerBtns[p] = pb;
                Text pTxt = pb.GetComponentInChildren<Text>();
                pTxt.alignment = TextAnchor.MiddleCenter;
                pTxt.rectTransform.anchoredPosition = new Vector2(8f, 0f);
                pTxt.rectTransform.sizeDelta = new Vector2(138f, 42f);
                s_tradePartnerTexts[p] = pTxt;

                GameObject dot = CasinoUiBuilder.CreatePanel(pb.transform, "Dot", new Vector2(12f, 12f), Color.white);
                dot.GetComponent<RectTransform>().anchoredPosition = new Vector2(-66f, 0f);
                dot.GetComponent<Image>().raycastTarget = false;
                CasinoUiBuilder.AddGoldOutline(dot, Color.black, 1f);
                s_tradePartnerDots[p] = dot.GetComponent<Image>();
                pb.gameObject.SetActive(false);
            }

            // Left column: ВЫ ОТДАЁТЕ
            BuildTradeSideColumn(s_tradeModal.transform, true, -218f, out s_tradeLeftHeaderText,
                out s_tradeLeftContentRt, out s_tradeLeftEmptyText, s_tradeLeftRows, out s_tradeOfferCashInput);

            // Center exchange arrow divider
            CasinoUiBuilder.CreateLabel(s_tradeModal.transform, "SwapArrow", "⇄", 28, TextAnchor.MiddleCenter,
                new Color(1f, 0.86f, 0.36f, 0.9f), new Vector2(0f, 44f), new Vector2(36f, 48f)).fontStyle = FontStyle.Bold;

            // Right column: ВЫ ПОЛУЧАЕТЕ ОТ [ПАРТНЁР]
            BuildTradeSideColumn(s_tradeModal.transform, false, 218f, out s_tradeRightHeaderText,
                out s_tradeRightContentRt, out s_tradeRightEmptyText, s_tradeRightRows, out s_tradeReqCashInput);

            // Bottom «ИТОГ СДЕЛКИ» live summary box
            GameObject sumBox = CasinoUiBuilder.CreateOrnatePanel(s_tradeModal.transform, "TradeSummaryBox",
                new Vector2(0f, -196f), new Vector2(848f, 68f), true);
            s_tradeSummaryGiveText = CasinoUiBuilder.CreateLabel(sumBox.transform, "GiveSum", "", 13, TextAnchor.MiddleLeft,
                Color.white, new Vector2(0f, 14f), new Vector2(812f, 24f));
            s_tradeSummaryGetText = CasinoUiBuilder.CreateLabel(sumBox.transform, "GetSum", "", 13, TextAnchor.MiddleLeft,
                Color.white, new Vector2(0f, -14f), new Vector2(812f, 24f));

            // Action buttons
            s_tradeSendBtn = CasinoUiBuilder.CreateStyledButton(s_tradeModal.transform, "BtnSendTrade", "★  Предложить сделку  ★", 16,
                new Vector2(-118f, -264f), new Vector2(320f, 50f), CasinoBtnStyle.Gold, OnSendTradeClicked);
            CasinoUiBuilder.CreateStyledButton(s_tradeModal.transform, "BtnCancelTrade", "Закрыть", 15,
                new Vector2(180f, -264f), new Vector2(210f, 50f), CasinoBtnStyle.Crimson,
                () =>
                {
                    CasinoMusicAndSfx.PlayChipClink();
                    s_tradeModal.SetActive(false);
                    CasinoMonopolyEngine m = GetActiveMono();
                    if (m != null) m.SendAction(CasinoMonopolyEngine.ActSetTradeModalOpen, 0);
                });

            s_tradeModal.SetActive(false);
        }

        private static void BuildTradeSideColumn(
            Transform parent, bool isOfferSide, float centerX,
            out Text headerText, out RectTransform contentRt, out Text emptyTxt,
            List<TradePropRowWidget> rowPool, out InputField cashInput)
        {
            GameObject col = CasinoUiBuilder.CreatePanel(parent, isOfferSide ? "TradeColOffer" : "TradeColRequest",
                new Vector2(408f, 340f), new Color(0.06f, 0.07f, 0.09f, 0.90f));
            col.GetComponent<RectTransform>().anchoredPosition = new Vector2(centerX, 22f);
            CasinoUiBuilder.AddGoldOutline(col,
                isOfferSide ? new Color(0.28f, 0.78f, 0.46f, 0.75f) : new Color(0.92f, 0.76f, 0.28f, 0.75f), 1.5f);

            headerText = CasinoUiBuilder.CreateLabel(col.transform, "Hdr", "", 14, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0f, 150f), new Vector2(390f, 26f));

            // ScrollRect + RectMask2D property checklist viewport
            GameObject vp = new GameObject("ScrollViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            vp.transform.SetParent(col.transform, false);
            RectTransform vpRt = vp.GetComponent<RectTransform>();
            vpRt.anchoredPosition = new Vector2(0f, 14f);
            vpRt.sizeDelta = new Vector2(388f, 232f);
            Image vpImg = vp.GetComponent<Image>();
            vpImg.color = new Color(0.04f, 0.05f, 0.06f, 0.70f);

            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(vp.transform, false);
            contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0.5f, 1f);
            contentRt.anchorMax = new Vector2(0.5f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(382f, 232f);

            ScrollRect sr = vp.GetComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 28f;

            emptyTxt = CasinoUiBuilder.CreateLabel(vp.transform, "EmptyTxt", "Нет улиц в собственности", 13, TextAnchor.MiddleCenter,
                new Color(0.62f, 0.66f, 0.70f, 0.9f), Vector2.zero, new Vector2(340f, 36f));
            emptyTxt.raycastTarget = false;

            for (int r = 0; r < 28; r++)
            {
                GameObject rowGo = new GameObject("PropRow_" + r, typeof(RectTransform), typeof(Image), typeof(Button));
                rowGo.transform.SetParent(content.transform, false);
                RectTransform rrt = rowGo.GetComponent<RectTransform>();
                rrt.anchorMin = new Vector2(0.5f, 1f);
                rrt.anchorMax = new Vector2(0.5f, 1f);
                rrt.pivot = new Vector2(0.5f, 1f);
                rrt.sizeDelta = new Vector2(376f, 34f);

                Image rbg = rowGo.GetComponent<Image>();
                rbg.color = new Color(0.11f, 0.12f, 0.15f, 0.88f);

                GameObject sw = CasinoUiBuilder.CreatePanel(rowGo.transform, "Swatch", new Vector2(10f, 26f), Color.white);
                sw.GetComponent<RectTransform>().anchoredPosition = new Vector2(-177f, 0f);
                sw.GetComponent<Image>().raycastTarget = false;

                Text chk = CasinoUiBuilder.CreateLabel(rowGo.transform, "Chk", "[ ]", 13, TextAnchor.MiddleCenter,
                    Color.white, new Vector2(-150f, 0f), new Vector2(34f, 28f));
                chk.raycastTarget = false;

                Text nm = CasinoUiBuilder.CreateLabel(rowGo.transform, "Name", "", 13, TextAnchor.MiddleLeft,
                    Color.white, new Vector2(-39f, 0f), new Vector2(178f, 28f));
                nm.raycastTarget = false;

                Text pr = CasinoUiBuilder.CreateLabel(rowGo.transform, "Price", "", 12, TextAnchor.MiddleRight,
                    new Color(1f, 0.86f, 0.42f), new Vector2(86f, 0f), new Vector2(66f, 28f));
                pr.raycastTarget = false;

                Text tg = CasinoUiBuilder.CreateLabel(rowGo.transform, "Tag", "", 10, TextAnchor.MiddleRight,
                    Color.white, new Vector2(154f, 0f), new Vector2(60f, 24f));
                tg.raycastTarget = false;

                TradePropRowWidget widget = new TradePropRowWidget
                {
                    Root = rowGo,
                    Btn = rowGo.GetComponent<Button>(),
                    Bg = rbg,
                    Swatch = sw.GetComponent<Image>(),
                    CheckText = chk,
                    NameText = nm,
                    PriceText = pr,
                    TagText = tg
                };

                widget.Btn.targetGraphic = rbg;
                widget.Btn.onClick.AddListener(() =>
                {
                    int tIdx = widget.BoundTileIdx;
                    if (tIdx < 0 || tIdx >= 40) return;
                    long bit = 1L << tIdx;
                    if (isOfferSide) s_tradeOfferMask ^= bit;
                    else s_tradeReqMask ^= bit;
                    CasinoMusicAndSfx.PlayChipClink();
                });

                rowGo.SetActive(false);
                rowPool.Add(widget);
            }

            // Cash InputField + quick scaled adjustment buttons
            CasinoUiBuilder.CreateLabel(col.transform, "CashLbl", "Фишки:", 11, TextAnchor.MiddleLeft,
                new Color(0.88f, 0.84f, 0.72f), new Vector2(-174f, -124f), new Vector2(48f, 26f));

            cashInput = CasinoUiBuilder.CreateNumericInputField(col.transform, isOfferSide ? "OfferCashInput" : "ReqCashInput", "0", 15,
                new Vector2(-82f, -124f), new Vector2(124f, 34f), 9,
                (raw) => OnTradeCashInputChanged(isOfferSide, raw));
            cashInput.text = "0";

            CasinoUiBuilder.CreateStyledButton(col.transform, "BtnZero", "0", 11, new Vector2(4f, -124f), new Vector2(36f, 32f),
                CasinoBtnStyle.Slate, () => AdjustTradeCash(isOfferSide, 0, 0));
            CasinoUiBuilder.CreateStyledButton(col.transform, "BtnP50", "+50×", 11, new Vector2(50f, -124f), new Vector2(48f, 32f),
                CasinoBtnStyle.Emerald, () => AdjustTradeCash(isOfferSide, 1, 50));
            CasinoUiBuilder.CreateStyledButton(col.transform, "BtnP200", "+200×", 11, new Vector2(105f, -124f), new Vector2(54f, 32f),
                CasinoBtnStyle.Emerald, () => AdjustTradeCash(isOfferSide, 1, 200));
            CasinoUiBuilder.CreateStyledButton(col.transform, "BtnMax", "МАКС", 11, new Vector2(164f, -124f), new Vector2(56f, 32f),
                CasinoBtnStyle.Gold, () => AdjustTradeCash(isOfferSide, 2, 0));
        }

        private static void BuildLeaveConfirmModal(Transform root)
        {
            s_leaveConfirmModal = CasinoUiBuilder.CreateOrnatePanel(root, "MonoLeaveConfirmModal",
                new Vector2(0f, 10f), new Vector2(590f, 260f), false);
            s_leaveConfirmText = CasinoUiBuilder.CreateLabel(s_leaveConfirmModal.transform, "Txt", "", 16, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0f, 34f), new Vector2(544f, 140f));

            CasinoUiBuilder.CreateStyledButton(s_leaveConfirmModal.transform, "BtnConfirmLeave", "🏳 Да, покинуть партию", 15,
                new Vector2(-128f, -84f), new Vector2(236f, 48f), CasinoBtnStyle.Crimson,
                () =>
                {
                    s_leaveConfirmModal.SetActive(false);
                    CasinoMonopolyEngine m = GetActiveMono();
                    if (m != null)
                    {
                        CasinoMusicAndSfx.PlayChipClink();
                        m.SendAction(CasinoMonopolyEngine.ActLeaveMatch);
                    }
                    CasinoGamesUI.Close();
                });

            CasinoUiBuilder.CreateStyledButton(s_leaveConfirmModal.transform, "BtnCancelLeave", "Остаться в игре", 15,
                new Vector2(128f, -84f), new Vector2(236f, 48f), CasinoBtnStyle.Emerald,
                () => { CasinoMusicAndSfx.PlayChipClink(); s_leaveConfirmModal.SetActive(false); });

            s_leaveConfirmModal.SetActive(false);
        }

        private static void BuildActionConfirmModal(Transform root)
        {
            s_actionConfirmModal = CasinoUiBuilder.CreateOrnatePanel(root, "MonoActionConfirmModal",
                new Vector2(40f, 10f), new Vector2(564f, 246f), false);

            s_actionConfirmTitleText = CasinoUiBuilder.CreateLabel(s_actionConfirmModal.transform, "ConfirmTitle",
                "ПОДТВЕРЖДЕНИЕ ДЕЙСТВИЯ", 18, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.88f, 0.42f), new Vector2(0f, 84f), new Vector2(520f, 28f));
            s_actionConfirmTitleText.fontStyle = FontStyle.Bold;

            s_actionConfirmBodyText = CasinoUiBuilder.CreateLabel(s_actionConfirmModal.transform, "ConfirmBody",
                "", 15, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0f, 12f), new Vector2(516f, 104f));

            CasinoUiBuilder.CreateStyledButton(s_actionConfirmModal.transform, "BtnConfirmYes", "✓ Да, подтвердить", 15,
                new Vector2(-124f, -76f), new Vector2(224f, 46f), CasinoBtnStyle.Emerald,
                () =>
                {
                    Action act = s_pendingConfirmedAction;
                    CloseActionConfirmModal();
                    if (act != null) act();
                });

            CasinoUiBuilder.CreateStyledButton(s_actionConfirmModal.transform, "BtnConfirmNo", "✕ Отмена", 15,
                new Vector2(124f, -76f), new Vector2(224f, 46f), CasinoBtnStyle.Crimson,
                CloseActionConfirmModal);

            s_actionConfirmModal.SetActive(false);
        }
    }
}
