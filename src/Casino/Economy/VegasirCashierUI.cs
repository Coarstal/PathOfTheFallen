using System;
using System.Globalization;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace DvergrCasino
{
    /// <summary>
    /// 1st-Floor Cashier Exchange & Personal Chip Vault UI for Vegasir (Casino Owner):
    /// - Tab 0 («Обмен»): 1:1 zero-commission exchange between gold Coins and weightless Casino Chips (default 1 Chip = 10 Coins).
    /// - Tab 1 («Банк»): Safekeeping Vault where players can deposit and withdraw Casino Chips (protected from death & All-In shoves).
    /// </summary>
    public static class VegasirCashierUI
    {
        private static GameObject s_canvasObj;
        private static GameObject s_panelRoot;
        private static bool s_isOpen;
        private static bool s_inputBlocked;
        private static CasinoNpcController s_activeNpc;
        private static int s_activeTab; // 0 = Exchange, 1 = Bank Vault
        private static bool s_customModalForBank;

        private static Text s_titleText;
        private static Text s_subtitleText;

        private static Button s_tabExchangeBtn;
        private static Image s_tabExchangeImg;
        private static Text s_tabExchangeText;
        private static Button s_tabBankBtn;
        private static Image s_tabBankImg;
        private static Text s_tabBankText;

        private static Text s_coinsCountText;
        private static Text s_chipsCountText;
        private static Text s_bankCountText;

        // Tab 0: Exchange Root
        private static GameObject s_exchangeRoot;
        private static Text s_buyHdrText;
        private static Text s_sellHdrText;
        private static Text s_customOpenBtnText;
        private static RectTransform s_exchangeCustomBtnRect;
        private static Button s_buyZakenChartBtn;
        private static Text s_buyZakenChartBtnText;
        private static readonly int[] QuickAmounts = new int[] { 1, 10, 100, 500 };
        private static readonly Text[] s_buyBtnLabels = new Text[5];
        private static readonly Text[] s_sellBtnLabels = new Text[5];

        // Tab 1: Bank Vault Root
        private static GameObject s_bankRoot;
        private static Text s_depHdrText;
        private static Text s_wdrHdrText;
        private static Text s_bankCustomOpenBtnText;
        private static readonly int[] BankQuickAmounts = new int[] { 100, 1000, 10000, 100000 };
        private static readonly Button[] s_depBtns = new Button[5];
        private static readonly Text[] s_depBtnLabels = new Text[5];
        private static readonly Button[] s_wdrBtns = new Button[5];
        private static readonly Text[] s_wdrBtnLabels = new Text[5];

        private static Text s_feedbackText;

        // Shared Custom Amount Modal (Exchange Mode or Bank Mode)
        private static GameObject s_customModalBackdrop;
        private static Text s_customTitleText;
        private static Text s_customHintText;
        private static InputField s_customInput;
        private static Text s_customPreviewText;
        private static Button s_customPrimaryBtn;
        private static Text s_customPrimaryBtnText;
        private static Button s_customSecondaryBtn;
        private static Text s_customSecondaryBtnText;
        private static Text s_customCancelBtnText;
        private static Text s_customLeftMaxPillText;
        private static Text s_customRightMaxPillText;
        private static readonly Text[] s_customStepPillTexts = new Text[4];
        private static readonly int[] ExchangeSteps = new int[] { 25, 100, 500, 1000 };
        private static readonly int[] BankSteps = new int[] { 1000, 10000, 100000, 1000000 };

        public static bool IsOpen
        {
            get { return s_isOpen && s_canvasObj != null && s_canvasObj.activeSelf; }
        }

        public static void Open(CasinoNpcController npc)
        {
            if (Player.m_localPlayer == null) return;
            if (CasinoGamesUI.IsOpen) CasinoGamesUI.Close();
            if (HazardorIdolShopUI.IsOpen) HazardorIdolShopUI.Close();
            if (CasinoNoticeBoardUI.IsOpen) CasinoNoticeBoardUI.Close();

            EnsureBuilt();
            s_activeNpc = npc;
            s_feedbackText.text = "";
            if (s_customModalBackdrop != null) s_customModalBackdrop.SetActive(false);

            s_canvasObj.SetActive(true);
            s_isOpen = true;
            if (!s_inputBlocked)
            {
                s_inputBlocked = true;
                GUIManager.BlockInput(true);
            }

            if (npc != null)
            {
                npc.SayOverhead(CasinoLocalization.Loc("$cas_bark_vegasir_2"));
            }

            RefreshView();
        }

        public static void Close()
        {
            s_activeNpc = null;
            if (s_customModalBackdrop != null) s_customModalBackdrop.SetActive(false);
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
            s_isOpen = false;
            s_activeNpc = null;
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
            if (local == null || local.IsDead() ||
                (s_activeNpc != null && Vector3.Distance(local.transform.position, s_activeNpc.transform.position) > 8.0f))
            {
                Close();
                return;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (s_customModalBackdrop != null && s_customModalBackdrop.activeSelf)
                {
                    CloseCustomModal();
                    return;
                }
                Close();
                return;
            }

            RefreshView();
        }

        private static void SwitchTab(int tabIdx)
        {
            if (s_activeTab == tabIdx) return;
            s_activeTab = tabIdx;
            s_feedbackText.text = "";
            CasinoMusicAndSfx.PlayChipClink();
            RefreshView();
        }

        private static void OpenCustomModal(bool forBank)
        {
            if (s_customModalBackdrop == null) return;
            s_customModalForBank = forBank;
            CasinoMusicAndSfx.PlayChipClink();
            s_customModalBackdrop.SetActive(true);
            if (s_customInput != null)
            {
                if (string.IsNullOrEmpty(s_customInput.text) || ParseCustomAmount() <= 0)
                {
                    s_customInput.text = forBank ? "1000" : "100";
                }
                s_customInput.ActivateInputField();
                s_customInput.Select();
            }
            RefreshView();
        }

        private static void CloseCustomModal()
        {
            if (s_customModalBackdrop != null)
            {
                CasinoMusicAndSfx.PlayChipClink();
                s_customModalBackdrop.SetActive(false);
            }
        }

        private static int ParseCustomAmount()
        {
            if (s_customInput == null || string.IsNullOrEmpty(s_customInput.text)) return 0;
            int val;
            if (!int.TryParse(s_customInput.text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out val))
            {
                return 0;
            }
            return Mathf.Clamp(val, 0, 99999999);
        }

        private static void SetCustomInputAmount(long val)
        {
            if (s_customInput == null) return;
            CasinoMusicAndSfx.PlayChipClink();
            long clamped = Math.Max(0L, Math.Min(99999999L, val));
            s_customInput.text = ((int)clamped).ToString(CultureInfo.InvariantCulture);
        }

        private static void SetTabBtnVisual(Image img, bool active)
        {
            if (img == null) return;
            Sprite sp = CasinoAssetAtlas.GetNineSliceSprite(active ? "Ui_BtnGold.png" : "Ui_BtnSlate.png", 18f);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
            }
        }

        private static void RefreshView()
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            int rate = CasinoConfig.CoinsPerChip != null ? Mathf.Max(1, CasinoConfig.CoinsPerChip.Value) : 10;
            long coins = CasinoChipSystem.CountCoinsLong(local);
            long chips = CasinoChipSystem.CountChipsLong(local);
            long banked = CasinoChipSystem.GetBankedChips(local);

            bool bankMode = (s_activeTab == 1);
            s_titleText.text = CasinoLocalization.Loc(bankMode ? "$cas_cash_bank_title" : "$cas_cash_title");
            s_subtitleText.text = bankMode
                ? CasinoLocalization.Loc("$cas_cash_bank_subtitle")
                : CasinoLocalization.LocFmt("$cas_cash_subtitle", rate);

            if (s_tabExchangeText != null) s_tabExchangeText.text = CasinoLocalization.Loc("$cas_cash_tab_exchange");
            if (s_tabBankText != null) s_tabBankText.text = CasinoLocalization.Loc("$cas_cash_tab_bank");
            SetTabBtnVisual(s_tabExchangeImg, !bankMode);
            SetTabBtnVisual(s_tabBankImg, bankMode);

            s_coinsCountText.text = string.Format("{0}\n<color=#FFD740><size=25><b>{1:N0}</b></size></color>",
                CasinoLocalization.Loc("$cas_ui_coins"), coins);
            s_chipsCountText.text = string.Format("{0}\n<color=#58F0A8><size=25><b>{1:N0}</b></size></color>",
                CasinoLocalization.Loc("$cas_cash_wallet_hand"), chips);
            s_bankCountText.text = string.Format("{0}\n<color=#7CE4FF><size=25><b>{1:N0}</b></size></color>",
                CasinoLocalization.Loc("$cas_cash_wallet_bank"), banked);

            if (s_exchangeRoot != null) s_exchangeRoot.SetActive(!bankMode);
            if (s_bankRoot != null) s_bankRoot.SetActive(bankMode);

            int maxBuy = (int)Math.Min(99999999L, coins / rate);
            int allChipsInt = (int)Math.Min(99999999L, chips);

            if (!bankMode)
            {
                s_buyHdrText.text = CasinoLocalization.Loc("$cas_cash_buy_header");
                s_sellHdrText.text = CasinoLocalization.Loc("$cas_cash_sell_header");
                if (s_customOpenBtnText != null) s_customOpenBtnText.text = CasinoLocalization.Loc("$cas_cash_btn_custom");

                for (int i = 0; i < QuickAmounts.Length; i++)
                {
                    int amt = QuickAmounts[i];
                    if (s_buyBtnLabels[i] != null)
                    {
                        s_buyBtnLabels[i].text = string.Format("{0}\n<size=14><color=#D8C898>({1} {2})</color></size>",
                            CasinoLocalization.LocFmt("$cas_cash_btn_buy", amt), amt * rate, CasinoLocalization.Loc("$cas_ui_coins"));
                    }
                    if (s_sellBtnLabels[i] != null)
                    {
                        s_sellBtnLabels[i].text = string.Format("{0}\n<size=14><color=#D8C898>(+{1} {2})</color></size>",
                            CasinoLocalization.LocFmt("$cas_cash_btn_sell", amt), amt * rate, CasinoLocalization.Loc("$cas_ui_coins"));
                    }
                }

                if (s_buyBtnLabels[4] != null)
                {
                    s_buyBtnLabels[4].text = string.Format("{0}\n<size=14><color=#FFE670>(+{1:N0})</color></size>",
                        CasinoLocalization.Loc("$cas_cash_btn_buy_max"), maxBuy);
                }
                if (s_sellBtnLabels[4] != null)
                {
                    s_sellBtnLabels[4].text = string.Format("{0}\n<size=14><color=#FFE670>(+{1:N0})</color></size>",
                        CasinoLocalization.Loc("$cas_cash_btn_sell_max"), chips * rate);
                }

                bool showChart = FinalMod.Pirates.PiratesModule.IsActive && FinalMod.Pirates.ZakenSeaChartSystem.IsChartUnlockedInWorld();
                if (s_buyZakenChartBtn != null)
                {
                    s_buyZakenChartBtn.gameObject.SetActive(showChart);
                }
                if (s_exchangeCustomBtnRect != null)
                {
                    s_exchangeCustomBtnRect.anchoredPosition = showChart ? new Vector2(-209f, -210f) : new Vector2(0f, -210f);
                    s_exchangeCustomBtnRect.sizeDelta = showChart ? new Vector2(402f, 54f) : new Vector2(440f, 54f);
                }
                if (showChart && s_buyZakenChartBtn != null && s_buyZakenChartBtnText != null)
                {
                    int chartChips = FinalMod.Pirates.ZakenSeaChartSystem.GetCasinoChipPrice(local);
                    s_buyZakenChartBtn.interactable = (chips >= chartChips);
                    string tok = FinalMod.Pirates.ZakenSeaChartSystem.HasLearnedSeaChart(local)
                        ? "$pir_vegasir_chart_owned"
                        : "$pir_vegasir_chart_buy";
                    s_buyZakenChartBtnText.text = FinalMod.Pirates.PiratesLocalization.LocFmt(tok, chartChips);
                }
            }
            else
            {
                s_depHdrText.text = CasinoLocalization.Loc("$cas_cash_dep_header");
                s_wdrHdrText.text = CasinoLocalization.Loc("$cas_cash_wdr_header");
                if (s_bankCustomOpenBtnText != null) s_bankCustomOpenBtnText.text = CasinoLocalization.Loc("$cas_cash_btn_bank_custom");

                for (int i = 0; i < BankQuickAmounts.Length; i++)
                {
                    int amt = BankQuickAmounts[i];
                    if (s_depBtns[i] != null) s_depBtns[i].interactable = (chips >= amt);
                    if (s_depBtnLabels[i] != null)
                    {
                        s_depBtnLabels[i].text = string.Format("{0}\n<size=13><color=#B8EAD0>(+{1:N0})</color></size>",
                            CasinoLocalization.LocFmt("$cas_cash_btn_dep", amt), amt);
                    }

                    if (s_wdrBtns[i] != null) s_wdrBtns[i].interactable = (banked >= amt);
                    if (s_wdrBtnLabels[i] != null)
                    {
                        s_wdrBtnLabels[i].text = string.Format("{0}\n<size=13><color=#D8C898>({1:N0})</color></size>",
                            CasinoLocalization.LocFmt("$cas_cash_btn_wdr", amt), amt);
                    }
                }

                if (s_depBtns[4] != null) s_depBtns[4].interactable = (chips > 0L);
                if (s_depBtnLabels[4] != null)
                {
                    s_depBtnLabels[4].text = string.Format("{0}\n<size=14><color=#FFE670>(+{1:N0})</color></size>",
                        CasinoLocalization.Loc("$cas_cash_btn_dep_all"), chips);
                }

                if (s_wdrBtns[4] != null) s_wdrBtns[4].interactable = (banked > 0L);
                if (s_wdrBtnLabels[4] != null)
                {
                    s_wdrBtnLabels[4].text = string.Format("{0}\n<size=14><color=#FFE670>({1:N0})</color></size>",
                        CasinoLocalization.Loc("$cas_cash_btn_wdr_all"), banked);
                }
            }

            if (s_customModalBackdrop != null && s_customModalBackdrop.activeSelf)
            {
                int enteredChips = ParseCustomAmount();
                int[] stepsArr = s_customModalForBank ? BankSteps : ExchangeSteps;
                for (int i = 0; i < 4; i++)
                {
                    if (s_customStepPillTexts[i] != null)
                    {
                        s_customStepPillTexts[i].text = "+" + CasinoAssetAtlas.FormatChipShortLabel(stepsArr[i]);
                    }
                }

                if (!s_customModalForBank)
                {
                    long coinEquiv = (long)enteredChips * rate;
                    s_customTitleText.text = CasinoLocalization.Loc("$cas_cash_custom_title");
                    s_customHintText.text = CasinoLocalization.Loc("$cas_cash_custom_hint");
                    s_customPreviewText.text = CasinoLocalization.LocFmt("$cas_cash_custom_preview", enteredChips, coinEquiv);

                    s_customLeftMaxPillText.text = CasinoLocalization.Loc("$cas_cash_btn_buy_max") + " (" + maxBuy + ")";
                    s_customRightMaxPillText.text = CasinoLocalization.Loc("$cas_cash_btn_sell_max") + " (" + allChipsInt + ")";

                    s_customPrimaryBtn.interactable = enteredChips > 0 && coinEquiv <= coins;
                    s_customSecondaryBtn.interactable = enteredChips > 0 && enteredChips <= chips;
                    s_customPrimaryBtnText.text = CasinoLocalization.LocFmt("$cas_cash_custom_buy", enteredChips);
                    s_customSecondaryBtnText.text = CasinoLocalization.LocFmt("$cas_cash_custom_sell", enteredChips);
                }
                else
                {
                    s_customTitleText.text = CasinoLocalization.Loc("$cas_cash_bank_custom_title");
                    s_customHintText.text = CasinoLocalization.Loc("$cas_cash_bank_custom_hint");
                    s_customPreviewText.text = CasinoLocalization.LocFmt("$cas_cash_bank_custom_preview", enteredChips, chips, banked);

                    s_customLeftMaxPillText.text = CasinoLocalization.Loc("$cas_cash_bank_pill_hand");
                    s_customRightMaxPillText.text = CasinoLocalization.Loc("$cas_cash_bank_pill_bank");

                    s_customPrimaryBtn.interactable = enteredChips > 0 && enteredChips <= chips;
                    s_customSecondaryBtn.interactable = enteredChips > 0 && enteredChips <= banked;
                    s_customPrimaryBtnText.text = CasinoLocalization.LocFmt("$cas_cash_bank_custom_dep", enteredChips);
                    s_customSecondaryBtnText.text = CasinoLocalization.LocFmt("$cas_cash_bank_custom_wdr", enteredChips);
                }
                s_customCancelBtnText.text = CasinoLocalization.Loc("$cas_ui_cancel");
            }
        }

        private static void ExecuteBuyChips(int chipCount, bool buyMax)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            int rate = CasinoConfig.CoinsPerChip != null ? Mathf.Max(1, CasinoConfig.CoinsPerChip.Value) : 10;
            long coins = CasinoChipSystem.CountCoinsLong(local);
            int targetChips = buyMax ? (int)Math.Min(99999999L, coins / rate) : chipCount;
            long coinCost = (long)targetChips * rate;

            if (targetChips <= 0 || coins < coinCost)
            {
                s_feedbackText.text = "<color=#FF6868>" + CasinoLocalization.Loc("$cas_ui_not_enough_coins") + "</color>";
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_coins");
                return;
            }

            if (!CasinoChipSystem.TrySpendCoinsLong(local, coinCost))
            {
                s_feedbackText.text = "<color=#FF6868>" + CasinoLocalization.Loc("$cas_ui_not_enough_coins") + "</color>";
                return;
            }

            CasinoChipSystem.GiveChips(local, targetChips);
            CasinoMusicAndSfx.PlayChipClink();

            string msg = CasinoLocalization.LocFmt("$cas_cash_bought_msg", targetChips, coinCost);
            s_feedbackText.text = "<color=#60F098>" + msg + "</color>";
            local.Message(MessageHud.MessageType.Center, msg);
        }

        private static void ExecuteSellChips(int chipCount, bool sellAll)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            int rate = CasinoConfig.CoinsPerChip != null ? Mathf.Max(1, CasinoConfig.CoinsPerChip.Value) : 10;
            long chips = CasinoChipSystem.CountChipsLong(local);
            int targetChips = sellAll ? (int)Math.Min(99999999L, chips) : chipCount;

            if (targetChips <= 0 || chips < targetChips)
            {
                s_feedbackText.text = "<color=#FF6868>" + CasinoLocalization.Loc("$cas_ui_not_enough_chips") + "</color>";
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            if (!CasinoChipSystem.TrySpendChips(local, targetChips))
            {
                return;
            }

            long coinsOut = (long)targetChips * rate;
            CasinoChipSystem.GiveCoinsLong(local, coinsOut);
            CasinoMusicAndSfx.PlayWinChime(local.transform.position, false);

            string msg = CasinoLocalization.LocFmt("$cas_cash_sold_msg", targetChips, coinsOut);
            s_feedbackText.text = "<color=#FFD740>" + msg + "</color>";
            local.Message(MessageHud.MessageType.Center, msg);
        }

        private static void ExecuteBankDeposit(long requested, bool depositAll)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            long onHand = CasinoChipSystem.CountChipsLong(local);
            long target = depositAll ? onHand : requested;
            if (target <= 0L || onHand < target)
            {
                s_feedbackText.text = "<color=#FF6868>" + CasinoLocalization.Loc("$cas_ui_not_enough_chips") + "</color>";
                local.Message(MessageHud.MessageType.Center, "$cas_ui_not_enough_chips");
                return;
            }

            if (!CasinoChipSystem.TryDepositChipsToBank(local, target))
            {
                return;
            }

            CasinoMusicAndSfx.PlayChipClink();
            long newBank = CasinoChipSystem.GetBankedChips(local);
            string msg = CasinoLocalization.LocFmt("$cas_cash_bank_dep_msg", target, newBank);
            s_feedbackText.text = "<color=#7CE4FF>" + msg + "</color>";
            local.Message(MessageHud.MessageType.Center, msg);
        }

        private static void ExecuteBankWithdraw(long requested, bool withdrawAll)
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            long inBank = CasinoChipSystem.GetBankedChips(local);
            long target = withdrawAll ? inBank : requested;
            if (target <= 0L || inBank < target)
            {
                string err = CasinoLocalization.Loc("$cas_cash_bank_empty_msg");
                s_feedbackText.text = "<color=#FF6868>" + err + "</color>";
                local.Message(MessageHud.MessageType.Center, err);
                return;
            }

            bool invFilled;
            long withdrawn = CasinoChipSystem.WithdrawChipsFromBankSafe(local, target, out invFilled);
            if (withdrawn <= 0L)
            {
                string fullErr = CasinoLocalization.Loc("$cas_ui_inv_full");
                s_feedbackText.text = "<color=#FF6868>" + fullErr + "</color>";
                local.Message(MessageHud.MessageType.Center, fullErr);
                return;
            }

            CasinoMusicAndSfx.PlayWinChime(local.transform.position, false);
            long remBank = CasinoChipSystem.GetBankedChips(local);
            string msg = invFilled
                ? CasinoLocalization.LocFmt("$cas_cash_bank_wdr_partial_msg", withdrawn, remBank)
                : CasinoLocalization.LocFmt("$cas_cash_bank_wdr_msg", withdrawn, remBank);
            s_feedbackText.text = "<color=#60F098>" + msg + "</color>";
            local.Message(MessageHud.MessageType.Center, msg);
        }

        private static void ExecuteBuyZakenChart()
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            int chartChips = FinalMod.Pirates.ZakenSeaChartSystem.GetCasinoChipPrice(local);
            long chips = CasinoChipSystem.CountChipsLong(local);
            if (chips < chartChips)
            {
                string noChips = CasinoLocalization.Loc("$cas_ui_not_enough_chips");
                s_feedbackText.text = "<color=#FF6868>" + noChips + "</color>";
                local.Message(MessageHud.MessageType.Center, noChips);
                return;
            }

            if (!FinalMod.Pirates.ZakenSeaChartSystem.CanAddChartToPlayer(local))
            {
                string fullMsg = FinalMod.Pirates.PiratesLocalization.Loc("$pir_vegasir_chart_inv_full");
                s_feedbackText.text = "<color=#FF6868>" + fullMsg + "</color>";
                local.Message(MessageHud.MessageType.Center, fullMsg);
                return;
            }

            if (!CasinoChipSystem.TrySpendChipsLong(local, chartChips))
            {
                string noChips = CasinoLocalization.Loc("$cas_ui_not_enough_chips");
                s_feedbackText.text = "<color=#FF6868>" + noChips + "</color>";
                local.Message(MessageHud.MessageType.Center, noChips);
                return;
            }

            FinalMod.Pirates.ZakenSeaChartSystem.GiveSeaChartToPlayer(local, false);
            CasinoMusicAndSfx.PlayWinChime(local.transform.position, false);
            string okMsg = FinalMod.Pirates.PiratesLocalization.LocFmt("$pir_vegasir_chart_bought", chartChips);
            s_feedbackText.text = "<color=#60F098>" + okMsg + "</color>";
            local.Message(MessageHud.MessageType.Center, okMsg);
            RefreshView();
        }

        private static void EnsureBuilt()
        {
            if (s_canvasObj != null) return;

            s_canvasObj = CasinoUiBuilder.CreateFullscreenCanvas("DvergrCasino_CashierCanvas", 61, true);
            s_panelRoot = CasinoUiBuilder.CreateOrnatePanel(s_canvasObj.transform, "CashierPanel", Vector2.zero, new Vector2(936f, 728f), false);

            // Inner emerald-felt header banner
            GameObject hdrPlaque = CasinoUiBuilder.CreateOrnatePanel(s_panelRoot.transform, "HeaderPlaque", new Vector2(0f, 296f), new Vector2(860f, 90f), true);
            s_titleText = CasinoUiBuilder.CreateLabel(hdrPlaque.transform, "Title", "", 26, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.88f, 0.44f), new Vector2(-18f, 16f), new Vector2(746f, 38f));
            s_subtitleText = CasinoUiBuilder.CreateLabel(hdrPlaque.transform, "Subtitle", "", 15, TextAnchor.MiddleCenter,
                new Color(0.86f, 0.90f, 0.82f), new Vector2(-18f, -18f), new Vector2(746f, 28f));

            CasinoUiBuilder.CreateStyledButton(s_panelRoot.transform, "BtnClose", "✕", 20,
                new Vector2(406f, 298f), new Vector2(52f, 48f), CasinoBtnStyle.Crimson, Close);

            // 2 Top Tab Buttons («⇄ Обмен» vs «★ Банк»)
            s_tabExchangeBtn = CasinoUiBuilder.CreateStyledButton(s_panelRoot.transform, "TabExchange", "", 17,
                new Vector2(-216f, 222f), new Vector2(416f, 44f), CasinoBtnStyle.Gold, () => SwitchTab(0));
            s_tabExchangeImg = s_tabExchangeBtn.GetComponent<Image>();
            s_tabExchangeText = s_tabExchangeBtn.GetComponentInChildren<Text>();

            s_tabBankBtn = CasinoUiBuilder.CreateStyledButton(s_panelRoot.transform, "TabBank", "", 17,
                new Vector2(216f, 222f), new Vector2(416f, 44f), CasinoBtnStyle.Slate, () => SwitchTab(1));
            s_tabBankImg = s_tabBankBtn.GetComponent<Image>();
            s_tabBankText = s_tabBankBtn.GetComponentInChildren<Text>();

            // 3 Live Wallet Boxes (Coins | Chips on Hand | Chips in Vegasir's Bank)
            GameObject coinCard = CasinoUiBuilder.CreateOrnatePanel(s_panelRoot.transform, "CoinsWallet", new Vector2(-292f, 138f), new Vector2(274f, 94f), false);
            CasinoUiBuilder.CreateSpriteIcon(coinCard.transform, "CoinIcon", CasinoAssetAtlas.GetSlotSymbolSprite(1), new Vector2(-96f, 0f), new Vector2(54f, 54f));
            s_coinsCountText = CasinoUiBuilder.CreateLabel(coinCard.transform, "CoinsTxt", "", 16, TextAnchor.MiddleCenter, Color.white, new Vector2(26f, 0f), new Vector2(192f, 80f));

            GameObject chipCard = CasinoUiBuilder.CreateOrnatePanel(s_panelRoot.transform, "ChipsWallet", new Vector2(0f, 138f), new Vector2(274f, 94f), true);
            CasinoUiBuilder.CreateSpriteIcon(chipCard.transform, "ChipIcon", CasinoAssetAtlas.GetChipSprite(100), new Vector2(-96f, 0f), new Vector2(54f, 54f));
            s_chipsCountText = CasinoUiBuilder.CreateLabel(chipCard.transform, "ChipsTxt", "", 16, TextAnchor.MiddleCenter, Color.white, new Vector2(26f, 0f), new Vector2(192f, 80f));

            GameObject bankCard = CasinoUiBuilder.CreateOrnatePanel(s_panelRoot.transform, "BankWallet", new Vector2(292f, 138f), new Vector2(274f, 94f), false);
            CasinoUiBuilder.CreateSpriteIcon(bankCard.transform, "BankIcon", CasinoAssetAtlas.GetChipSprite(1000000), new Vector2(-96f, 0f), new Vector2(54f, 54f));
            s_bankCountText = CasinoUiBuilder.CreateLabel(bankCard.transform, "BankTxt", "", 16, TextAnchor.MiddleCenter, Color.white, new Vector2(26f, 0f), new Vector2(192f, 80f));

            // ================================================================
            // TAB 0: EXCHANGE (Coins ⇄ Chips)
            // ================================================================
            s_exchangeRoot = new GameObject("ExchangeTabRoot", typeof(RectTransform));
            s_exchangeRoot.transform.SetParent(s_panelRoot.transform, false);

            s_buyHdrText = CasinoUiBuilder.CreateLabel(s_exchangeRoot.transform, "BuyHdr", "", 18, TextAnchor.MiddleLeft,
                new Color(0.60f, 0.96f, 0.76f), new Vector2(0f, 56f), new Vector2(820f, 28f));

            for (int i = 0; i < 4; i++)
            {
                int amt = QuickAmounts[i];
                Button b = CasinoUiBuilder.CreateStyledButton(s_exchangeRoot.transform, "BtnBuy_" + amt, "", 16,
                    new Vector2(-332f + i * 166f, 2f), new Vector2(156f, 68f), CasinoBtnStyle.Emerald,
                    () => ExecuteBuyChips(amt, false));
                s_buyBtnLabels[i] = b.GetComponentInChildren<Text>();
            }
            Button bMax = CasinoUiBuilder.CreateStyledButton(s_exchangeRoot.transform, "BtnBuyMax", "", 16,
                new Vector2(332f, 2f), new Vector2(156f, 68f), CasinoBtnStyle.Gold,
                () => ExecuteBuyChips(0, true));
            s_buyBtnLabels[4] = bMax.GetComponentInChildren<Text>();

            s_sellHdrText = CasinoUiBuilder.CreateLabel(s_exchangeRoot.transform, "SellHdr", "", 18, TextAnchor.MiddleLeft,
                new Color(1.0f, 0.86f, 0.44f), new Vector2(0f, -66f), new Vector2(820f, 28f));

            for (int i = 0; i < 4; i++)
            {
                int amt = QuickAmounts[i];
                Button b = CasinoUiBuilder.CreateStyledButton(s_exchangeRoot.transform, "BtnSell_" + amt, "", 16,
                    new Vector2(-332f + i * 166f, -120f), new Vector2(156f, 68f), CasinoBtnStyle.Slate,
                    () => ExecuteSellChips(amt, false));
                s_sellBtnLabels[i] = b.GetComponentInChildren<Text>();
            }
            Button sMax = CasinoUiBuilder.CreateStyledButton(s_exchangeRoot.transform, "BtnSellMax", "", 16,
                new Vector2(332f, -120f), new Vector2(156f, 68f), CasinoBtnStyle.Gold,
                () => ExecuteSellChips(0, true));
            s_sellBtnLabels[4] = sMax.GetComponentInChildren<Text>();

            Button btnCustom = CasinoUiBuilder.CreateStyledButton(s_exchangeRoot.transform, "BtnOpenCustomConvert", "", 18,
                new Vector2(0f, -210f), new Vector2(440f, 54f), CasinoBtnStyle.Gold, () => OpenCustomModal(false));
            s_customOpenBtnText = btnCustom.GetComponentInChildren<Text>();
            s_exchangeCustomBtnRect = btnCustom.GetComponent<RectTransform>();

            s_buyZakenChartBtn = CasinoUiBuilder.CreateStyledButton(s_exchangeRoot.transform, "BtnBuyZakenChart", "", 15,
                new Vector2(209f, -210f), new Vector2(402f, 54f), CasinoBtnStyle.Emerald, ExecuteBuyZakenChart);
            s_buyZakenChartBtnText = s_buyZakenChartBtn.GetComponentInChildren<Text>();
            s_buyZakenChartBtn.gameObject.SetActive(false);

            // ================================================================
            // TAB 1: VEGASIR'S BANK VAULT (Deposit & Withdraw Chips)
            // ================================================================
            s_bankRoot = new GameObject("BankVaultTabRoot", typeof(RectTransform));
            s_bankRoot.transform.SetParent(s_panelRoot.transform, false);

            s_depHdrText = CasinoUiBuilder.CreateLabel(s_bankRoot.transform, "DepHdr", "", 18, TextAnchor.MiddleLeft,
                new Color(0.55f, 0.92f, 1.00f), new Vector2(0f, 56f), new Vector2(820f, 28f));

            for (int i = 0; i < 4; i++)
            {
                int amt = BankQuickAmounts[i];
                Button b = CasinoUiBuilder.CreateStyledButton(s_bankRoot.transform, "BtnDep_" + amt, "", 15,
                    new Vector2(-332f + i * 166f, 2f), new Vector2(156f, 68f), CasinoBtnStyle.Emerald,
                    () => ExecuteBankDeposit(amt, false));
                s_depBtns[i] = b;
                s_depBtnLabels[i] = b.GetComponentInChildren<Text>();
            }
            Button depAll = CasinoUiBuilder.CreateStyledButton(s_bankRoot.transform, "BtnDepAll", "", 15,
                new Vector2(332f, 2f), new Vector2(156f, 68f), CasinoBtnStyle.Gold,
                () => ExecuteBankDeposit(0L, true));
            s_depBtns[4] = depAll;
            s_depBtnLabels[4] = depAll.GetComponentInChildren<Text>();

            s_wdrHdrText = CasinoUiBuilder.CreateLabel(s_bankRoot.transform, "WdrHdr", "", 18, TextAnchor.MiddleLeft,
                new Color(1.0f, 0.86f, 0.44f), new Vector2(0f, -66f), new Vector2(820f, 28f));

            for (int i = 0; i < 4; i++)
            {
                int amt = BankQuickAmounts[i];
                Button b = CasinoUiBuilder.CreateStyledButton(s_bankRoot.transform, "BtnWdr_" + amt, "", 15,
                    new Vector2(-332f + i * 166f, -120f), new Vector2(156f, 68f), CasinoBtnStyle.Slate,
                    () => ExecuteBankWithdraw(amt, false));
                s_wdrBtns[i] = b;
                s_wdrBtnLabels[i] = b.GetComponentInChildren<Text>();
            }
            Button wdrAll = CasinoUiBuilder.CreateStyledButton(s_bankRoot.transform, "BtnWdrAll", "", 15,
                new Vector2(332f, -120f), new Vector2(156f, 68f), CasinoBtnStyle.Gold,
                () => ExecuteBankWithdraw(0L, true));
            s_wdrBtns[4] = wdrAll;
            s_wdrBtnLabels[4] = wdrAll.GetComponentInChildren<Text>();

            Button btnBankCustom = CasinoUiBuilder.CreateStyledButton(s_bankRoot.transform, "BtnOpenCustomBank", "", 18,
                new Vector2(0f, -210f), new Vector2(460f, 54f), CasinoBtnStyle.Gold, () => OpenCustomModal(true));
            s_bankCustomOpenBtnText = btnBankCustom.GetComponentInChildren<Text>();

            s_bankRoot.SetActive(false);

            // Bottom Feedback Bar
            GameObject fbBar = CasinoUiBuilder.CreateOrnatePanel(s_panelRoot.transform, "FeedbackBar", new Vector2(0f, -296f), new Vector2(852f, 52f), false);
            s_feedbackText = CasinoUiBuilder.CreateLabel(fbBar.transform, "Feedback", "", 17, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, new Vector2(818f, 40f));

            BuildCustomExchangeModal(s_canvasObj.transform);

            s_canvasObj.SetActive(false);
        }

        private static void BuildCustomExchangeModal(Transform root)
        {
            s_customModalBackdrop = new GameObject("CustomExchangeModalBackdrop", typeof(RectTransform), typeof(Image));
            s_customModalBackdrop.transform.SetParent(root, false);
            RectTransform brt = s_customModalBackdrop.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            s_customModalBackdrop.GetComponent<Image>().color = new Color(0.01f, 0.01f, 0.02f, 0.72f);

            GameObject box = CasinoUiBuilder.CreateOrnatePanel(s_customModalBackdrop.transform, "CustomExchangeBox",
                Vector2.zero, new Vector2(648f, 392f), false);

            GameObject hdr = CasinoUiBuilder.CreateOrnatePanel(box.transform, "Hdr", new Vector2(0f, 140f), new Vector2(598f, 62f), true);
            s_customTitleText = CasinoUiBuilder.CreateLabel(hdr.transform, "Title", "", 22, TextAnchor.MiddleCenter,
                new Color(1.0f, 0.88f, 0.44f), new Vector2(-16f, 0f), new Vector2(506f, 48f));

            CasinoUiBuilder.CreateStyledButton(box.transform, "BtnCloseModal", "✕", 18,
                new Vector2(272f, 140f), new Vector2(44f, 42f), CasinoBtnStyle.Crimson, CloseCustomModal);

            s_customHintText = CasinoUiBuilder.CreateLabel(box.transform, "Hint", "", 15, TextAnchor.MiddleCenter,
                new Color(0.90f, 0.88f, 0.80f), new Vector2(0f, 84f), new Vector2(588f, 28f));

            s_customInput = CasinoUiBuilder.CreateNumericInputField(box.transform, "CustomChipsInput", "100", 26,
                new Vector2(0f, 28f), new Vector2(284f, 58f), 8, (_) => RefreshView());

            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                Button stepBtn = CasinoUiBuilder.CreateStyledButton(box.transform, "BtnStep_" + i, "", 13,
                    new Vector2(-254f + i * 80f, -32f), new Vector2(74f, 36f), CasinoBtnStyle.Slate,
                    () =>
                    {
                        int add = s_customModalForBank ? BankSteps[slotIdx] : ExchangeSteps[slotIdx];
                        SetCustomInputAmount((long)ParseCustomAmount() + add);
                    });
                s_customStepPillTexts[i] = stepBtn.GetComponentInChildren<Text>();
            }

            Button leftMaxPill = CasinoUiBuilder.CreateStyledButton(box.transform, "BtnLeftMaxPill", "", 12,
                new Vector2(96f, -32f), new Vector2(132f, 36f), CasinoBtnStyle.Emerald,
                () =>
                {
                    Player p = Player.m_localPlayer;
                    if (p == null) return;
                    if (s_customModalForBank)
                    {
                        SetCustomInputAmount(CasinoChipSystem.CountChipsLong(p));
                    }
                    else
                    {
                        int r = CasinoConfig.CoinsPerChip != null ? Mathf.Max(1, CasinoConfig.CoinsPerChip.Value) : 10;
                        SetCustomInputAmount(CasinoChipSystem.CountCoinsLong(p) / r);
                    }
                });
            s_customLeftMaxPillText = leftMaxPill.GetComponentInChildren<Text>();

            Button rightMaxPill = CasinoUiBuilder.CreateStyledButton(box.transform, "BtnRightMaxPill", "", 12,
                new Vector2(230f, -32f), new Vector2(124f, 36f), CasinoBtnStyle.Slate,
                () =>
                {
                    Player p = Player.m_localPlayer;
                    if (p == null) return;
                    if (s_customModalForBank)
                    {
                        SetCustomInputAmount(CasinoChipSystem.GetBankedChips(p));
                    }
                    else
                    {
                        SetCustomInputAmount(CasinoChipSystem.CountChipsLong(p));
                    }
                });
            s_customRightMaxPillText = rightMaxPill.GetComponentInChildren<Text>();

            GameObject prevPlaque = CasinoUiBuilder.CreateOrnatePanel(box.transform, "LiveConversionPlaque",
                new Vector2(0f, -86f), new Vector2(592f, 52f), true);
            s_customPreviewText = CasinoUiBuilder.CreateLabel(prevPlaque.transform, "PreviewTxt", "", 18,
                TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(568f, 44f));

            s_customPrimaryBtn = CasinoUiBuilder.CreateStyledButton(box.transform, "BtnConfirmPrimary", "", 17,
                new Vector2(-178f, -150f), new Vector2(214f, 52f), CasinoBtnStyle.Emerald,
                () =>
                {
                    int n = ParseCustomAmount();
                    if (n > 0)
                    {
                        if (s_customModalForBank) ExecuteBankDeposit(n, false);
                        else ExecuteBuyChips(n, false);
                        CloseCustomModal();
                    }
                });
            s_customPrimaryBtnText = s_customPrimaryBtn.GetComponentInChildren<Text>();

            s_customSecondaryBtn = CasinoUiBuilder.CreateStyledButton(box.transform, "BtnConfirmSecondary", "", 17,
                new Vector2(46f, -150f), new Vector2(214f, 52f), CasinoBtnStyle.Gold,
                () =>
                {
                    int n = ParseCustomAmount();
                    if (n > 0)
                    {
                        if (s_customModalForBank) ExecuteBankWithdraw(n, false);
                        else ExecuteSellChips(n, false);
                        CloseCustomModal();
                    }
                });
            s_customSecondaryBtnText = s_customSecondaryBtn.GetComponentInChildren<Text>();

            Button cancelBtn = CasinoUiBuilder.CreateStyledButton(box.transform, "BtnCancelCustom", "", 16,
                new Vector2(230f, -150f), new Vector2(128f, 52f), CasinoBtnStyle.Crimson, CloseCustomModal);
            s_customCancelBtnText = cancelBtn.GetComponentInChildren<Text>();

            s_customModalBackdrop.SetActive(false);
        }
    }
}
