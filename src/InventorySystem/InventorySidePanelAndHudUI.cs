using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FinalMod.InventorySystem
{
    /// <summary>
    /// Unified Native Valheim HUD Integration:
    /// 1) Seamless `InventoryGui.m_crafting/Bkg` 236px left extension housing 12 dedicated slots (2x6):
    ///    - Left Column (0..5): Шлем, Броня, Поножи, Плащ, Пояс, Светлячок
    ///    - Right Column (6..11): Дужка + 5 Lineage 2 Jewelry slots (Ожерелье, Серьга I, Серьга II, Кольцо I, Кольцо II)
    /// 2) Native Valheim wood-tab Sort Button positioned cleanly between the Armor and Weight wood-tabs on `m_player`.
    /// 3) High-resolution 128x128 3D-shaded Norse metallic relief watermarks for all 12 empty slots.
    /// 4) Unlockable Wardrobe Collection Catalog HUD in the "Облик" tab:
    ///    - Clicking Helmet / Armor / Legs / Cape opens a scrollable HUD catalog of all Valheim + modded armors for that slot.
    ///    - Never-held armors appear as pitch-black locked silhouettes ("???"); holding an armor once unlocks it permanently!
    /// 5) Clean 2-column "Статистика персонажа" table in authentic Valheim typography.
    /// </summary>
    public static class InventorySidePanelAndHudUI
    {
        private const float WingWidth = 236f;
        private const float SlotDisplaySize = 56f;
        private const int TotalDedicatedSlots = 12;

        private struct VanityAppearanceState
        {
            public string HelmetPrefab;
            public string ChestPrefab;
            public string LegsPrefab;
            public string CapePrefab;
            public int CapeVariant;
            public bool HideHelmet;
            public bool HideCape;
            public bool HideChest;
            public bool HideLegs;

            public string GetPrefab(int slot0To3)
            {
                switch (slot0To3)
                {
                    case 0: return HelmetPrefab;
                    case 1: return ChestPrefab;
                    case 2: return LegsPrefab;
                    case 3: return CapePrefab;
                    default: return "";
                }
            }

            public void SetPrefab(int slot0To3, string prefab, int variant)
            {
                switch (slot0To3)
                {
                    case 0: HelmetPrefab = prefab ?? ""; break;
                    case 1: ChestPrefab = prefab ?? ""; break;
                    case 2: LegsPrefab = prefab ?? ""; break;
                    case 3:
                        CapePrefab = prefab ?? "";
                        CapeVariant = variant;
                        break;
                }
            }

            public bool GetHidden(int slot0To3)
            {
                switch (slot0To3)
                {
                    case 0: return HideHelmet;
                    case 1: return HideChest;
                    case 2: return HideLegs;
                    case 3: return HideCape;
                    default: return false;
                }
            }

            public void SetHidden(int slot0To3, bool hide)
            {
                switch (slot0To3)
                {
                    case 0: HideHelmet = hide; break;
                    case 1: HideChest = hide; break;
                    case 2: HideLegs = hide; break;
                    case 3: HideCape = hide; break;
                }
            }
        }

        private struct WardrobeCatalogEntry
        {
            public string PrefabName;
            public string DisplayName;
            public Sprite Icon;
            public int Variant;
            public float ArmorValue;
        }

        private static readonly FieldInfo s_gridElementsField =
            AccessTools.Field(typeof(InventoryGrid), "m_elements");
        private static readonly FieldInfo s_elemAmountField =
            AccessTools.Field(typeof(InventoryElement), "m_amount");
        private static float s_defaultSlotAmountFontSize = -1f;
        private static readonly FieldInfo s_hotbarElementsField =
            AccessTools.Field(typeof(HotkeyBar), "m_elements");
        private static FieldInfo s_hotbarElemUsedField;
        private static FieldInfo s_hotbarElemGoField;
        private static FieldInfo s_hotbarElemAmountField;
        private static float s_defaultHotbarAmountFontSize = -1f;
        private static readonly Dictionary<int, string> s_hotbarLastFittedText = new Dictionary<int, string>();
        private static readonly FieldInfo s_rightItemField =
            AccessTools.Field(typeof(Humanoid), "m_rightItem");
        private static readonly FieldInfo s_leftItemField =
            AccessTools.Field(typeof(Humanoid), "m_leftItem");
        private static readonly FieldInfo s_equipSpeedModField =
            AccessTools.Field(typeof(Player), "m_equipmentModifierValues");
        private static readonly MethodInfo s_getDamageModifierMethod =
            AccessTools.Method(typeof(Character), "GetDamageModifier", new Type[] { typeof(HitData.DamageType) });

        // Extended Crafting Bkg restoration state
        private static RectTransform s_craftingBkgRt;
        private static Vector2 s_origBkgOffsetMin;
        private static Vector2 s_origBkgSizeDelta;
        private static Vector2 s_origBkgAnchoredPos;
        private static bool s_bkgExtended;
        private static readonly Dictionary<int, Vector3> s_origRepairLocalPos = new Dictionary<int, Vector3>();

        // Unified Left Wing inside m_crafting + right-edge wood-tabs on m_player (Armor, Sort, Weight, Skill Tree)
        private static GameObject s_wingRoot;
        private static GameObject s_sortTabObj;
        private static GameObject s_skillTreeTabObj;
        private static Image s_skillTreeTabIconImg;
        private static GameObject s_skillTreeBadgeObj;
        private static Image s_skillTreeBadgeBgImg;
        private static Text s_skillTreeBadgeText;
        private static RectTransform s_capturedArmorContainer;
        private static RectTransform s_capturedWeightContainer;
        private static Vector3 s_origArmorContainerLocalPos;
        private static Vector3 s_origWeightContainerLocalPos;
        private static Vector2 s_origArmorContainerAnchoredPos;
        private static Vector2 s_origWeightContainerAnchoredPos;
        private static float s_origArmorBoxCenterX;
        private static Vector3 s_origArmorBoxCenterLocal;
        private static Vector3 s_origWeightBoxCenterLocal;
        private static int s_lastAppliedGuiBagRows = -1;
        private static InventoryGui s_lastSizedGui;

        // 12 dedicated slot mounts: 0..5 Left Column, 6..11 Right Column
        private static readonly RectTransform[] s_columnMounts = new RectTransform[TotalDedicatedSlots];
        private static readonly GameObject[] s_columnWatermarks = new GameObject[TotalDedicatedSlots];
        private static readonly Text[] s_columnWatermarkLabels = new Text[TotalDedicatedSlots];

        // Top Tabs ("Броня" | "Облик") + 4 Vanity Slot Selector Cards (0=Helmet, 1=Chest, 2=Legs, 3=Cape)
        private static bool s_isVanityTabActive;
        private static Button s_tabArmorBtn;
        private static Button s_tabVanityBtn;
        private static Image s_tabArmorBg;
        private static Image s_tabVanityBg;

        private static readonly GameObject[] s_vanitySlotCards = new GameObject[4];
        private static readonly Image[] s_vanitySlotCardFrames = new Image[4];
        private static readonly Image[] s_vanitySlotCardIcons = new Image[4];
        private static readonly Text[] s_vanitySlotCardLabels = new Text[4];

        // Wardrobe Collection Catalog HUD Overlay inside m_crafting
        private static GameObject s_wardrobeCatalogRoot;
        private static TMP_Text s_wardrobeHeaderTmp;
        private static Text s_wardrobeHeaderFallback;
        private static RectTransform s_wardrobeGridContent;
        private static Image s_wardrobeBtnNormalBg;
        private static Image s_wardrobeBtnHideBg;
        private static Text s_wardrobeBtnNormalTxt;
        private static Text s_wardrobeBtnHideTxt;
        private static int s_openWardrobeSlot = -1;
        private static Sprite s_cachedValheimSlotBkgSprite;

        // Clean 2-column "Статистика персонажа" table + "Подробнее" button
        private static GameObject s_statsBoxRoot;
        private static TMP_Text s_statsHeaderTmp;
        private static TMP_Text s_statsLabelsTmp;
        private static TMP_Text s_statsValuesTmp;
        private static Text s_statsHeaderFallback;
        private static Text s_statsLabelsFallback;
        private static Text s_statsValuesFallback;
        private static Image s_btnDetailedStatsBg;
        private static Text s_btnDetailedStatsTxt;

        // Scrollable Detailed Character Statistics Overlay inside m_crafting
        private class DetailedSectionWidget
        {
            public GameObject CardObj;
            public TMP_Text HeaderTmp;
            public Text HeaderFallback;
            public RectTransform BodyRt;
            public LayoutElement BodyLayout;
            public TMP_Text LabelsTmp;
            public TMP_Text ValuesTmp;
            public Text LabelsFallback;
            public Text ValuesFallback;
        }

        private const int DetailedSectionCount = 6;
        private static GameObject s_detailedStatsRoot;
        private static TMP_Text s_detailedStatsHeaderTmp;
        private static Text s_detailedStatsHeaderFallback;
        private static RectTransform s_detailedStatsContent;
        private static readonly DetailedSectionWidget[] s_detailedStatsSections = new DetailedSectionWidget[DetailedSectionCount];

        // Procedural crisp Valheim sprites
        private static Sprite s_lockBadgeSprite;
        private static Sprite s_sortIconSprite;
        private static Sprite s_skillTreeTabIconSprite;
        private static Sprite s_skillTreeBadgeCircleSprite;
        private static Sprite s_fallbackWoodTabSprite;
        private static Sprite s_eyeClosedSprite;
        private static readonly Sprite[] s_slotEmblemSprites = new Sprite[TotalDedicatedSlots];
        private static Font s_cachedFont;
        private static float s_statsRefreshTimer;

        // Cached Vanity Appearance state
        private static Player s_vanityOwner;
        private static VanityAppearanceState s_cachedVanity;
        private static bool s_vanityLoaded;

        public static void Shutdown()
        {
            CloseWardrobeCatalog();
            CloseDetailedStatsPanel();
            RestoreCraftingBkg();

            if (s_wardrobeCatalogRoot != null)
            {
                UnityEngine.Object.Destroy(s_wardrobeCatalogRoot);
                s_wardrobeCatalogRoot = null;
            }
            if (s_detailedStatsRoot != null)
            {
                UnityEngine.Object.Destroy(s_detailedStatsRoot);
                s_detailedStatsRoot = null;
            }
            s_detailedStatsHeaderTmp = null;
            s_detailedStatsHeaderFallback = null;
            s_detailedStatsContent = null;
            s_btnDetailedStatsBg = null;
            s_btnDetailedStatsTxt = null;
            for (int i = 0; i < DetailedSectionCount; i++)
            {
                s_detailedStatsSections[i] = null;
            }
            if (s_wingRoot != null)
            {
                UnityEngine.Object.Destroy(s_wingRoot);
                s_wingRoot = null;
            }
            if (s_sortTabObj != null)
            {
                UnityEngine.Object.Destroy(s_sortTabObj);
                s_sortTabObj = null;
            }
            if (s_skillTreeTabObj != null)
            {
                UnityEngine.Object.Destroy(s_skillTreeTabObj);
                s_skillTreeTabObj = null;
            }
            s_skillTreeTabIconImg = null;
            s_skillTreeBadgeObj = null;
            s_skillTreeBadgeBgImg = null;
            s_skillTreeBadgeText = null;
            if (s_capturedArmorContainer != null)
            {
                s_capturedArmorContainer.anchoredPosition = s_origArmorContainerAnchoredPos;
                s_capturedArmorContainer = null;
            }
            if (s_capturedWeightContainer != null)
            {
                s_capturedWeightContainer.anchoredPosition = s_origWeightContainerAnchoredPos;
                s_capturedWeightContainer = null;
            }
            s_lastAppliedGuiBagRows = -1;
            s_lastSizedGui = null;

            for (int i = 0; i < TotalDedicatedSlots; i++)
            {
                s_columnMounts[i] = null;
                s_columnWatermarks[i] = null;
                s_columnWatermarkLabels[i] = null;
                s_slotEmblemSprites[i] = null;
            }
            s_hotbarLastFittedText.Clear();
            for (int i = 0; i < 4; i++)
            {
                s_vanitySlotCards[i] = null;
                s_vanitySlotCardFrames[i] = null;
                s_vanitySlotCardIcons[i] = null;
                s_vanitySlotCardLabels[i] = null;
            }

            s_vanityOwner = null;
            s_vanityLoaded = false;
            s_isVanityTabActive = false;
            s_openWardrobeSlot = -1;
        }

        private static void RestoreCraftingBkg()
        {
            if (s_bkgExtended && s_craftingBkgRt != null)
            {
                bool stretchedX = Mathf.Abs(s_craftingBkgRt.anchorMax.x - s_craftingBkgRt.anchorMin.x) > 0.01f;
                if (stretchedX)
                {
                    s_craftingBkgRt.offsetMin = s_origBkgOffsetMin;
                }
                else
                {
                    s_craftingBkgRt.sizeDelta = s_origBkgSizeDelta;
                    s_craftingBkgRt.anchoredPosition = s_origBkgAnchoredPos;
                }
            }
            s_bkgExtended = false;
            s_craftingBkgRt = null;
            s_origRepairLocalPos.Clear();
        }

        private static void EnsureRepairPanelShiftedLeftOfWing(InventoryGui gui)
        {
            if (gui == null) return;
            List<Transform> candidates = new List<Transform>(3);
            if (gui.m_repairPanel != null) candidates.Add(gui.m_repairPanel);
            if (gui.m_repairPanelSelection != null) candidates.Add(gui.m_repairPanelSelection);
            if (gui.m_repairButton != null && gui.m_repairButton.transform != null) candidates.Add(gui.m_repairButton.transform);

            int nextRepairSiblingIndex = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                Transform tr = candidates[i];
                if (tr == null) continue;
                bool isChildOfOther = false;
                for (int j = 0; j < candidates.Count; j++)
                {
                    if (i == j || candidates[j] == null) continue;
                    if (tr.IsChildOf(candidates[j]))
                    {
                        isChildOfOther = true;
                        break;
                    }
                }
                if (isChildOfOther) continue;

                // Deduplicate identical transform references
                bool duplicate = false;
                for (int k = 0; k < i; k++)
                {
                    if (candidates[k] == tr) { duplicate = true; break; }
                }
                if (duplicate) continue;

                int id = tr.GetInstanceID();
                Vector3 origPos;
                if (!s_origRepairLocalPos.TryGetValue(id, out origPos))
                {
                    origPos = tr.localPosition;
                    s_origRepairLocalPos[id] = origPos;
                }
                Vector3 target = new Vector3(origPos.x - WingWidth, origPos.y, origPos.z);
                if ((tr.localPosition - target).sqrMagnitude > 0.01f)
                {
                    tr.localPosition = target;
                }

                // Keep repair panel behind Bkg & wing/wardrobe/stats overlays so only the hammer button protrudes on the left
                bool sharesParentWithBkgOrCrafting =
                    (s_craftingBkgRt != null && tr.parent == s_craftingBkgRt.parent) ||
                    (gui.m_crafting != null && tr.parent == gui.m_crafting);
                if (sharesParentWithBkgOrCrafting)
                {
                    tr.SetSiblingIndex(nextRepairSiblingIndex++);
                }
            }

            if (s_craftingBkgRt != null && gui.m_crafting != null &&
                s_craftingBkgRt.parent == gui.m_crafting &&
                s_craftingBkgRt.GetSiblingIndex() < nextRepairSiblingIndex)
            {
                s_craftingBkgRt.SetSiblingIndex(nextRepairSiblingIndex);
            }
            if (s_wingRoot != null && gui.m_crafting != null && s_craftingBkgRt != null &&
                s_wingRoot.transform.parent == gui.m_crafting &&
                s_craftingBkgRt.parent == gui.m_crafting &&
                s_wingRoot.transform.GetSiblingIndex() <= s_craftingBkgRt.GetSiblingIndex())
            {
                s_wingRoot.transform.SetSiblingIndex(s_craftingBkgRt.GetSiblingIndex() + 1);
            }
        }

        private static Font GetValheimFont()
        {
            if (s_cachedFont != null) return s_cachedFont;
            if (GUIManager.Instance != null && GUIManager.Instance.AveriaSerifBold != null)
            {
                s_cachedFont = GUIManager.Instance.AveriaSerifBold;
                return s_cachedFont;
            }
            s_cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return s_cachedFont;
        }

        public static void UpdateTick()
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            if (PlayerInventorySystem.IsActive && IsGameplayHotkeyAllowed(local))
            {
                if (IsShortcutPressed(InventorySystemConfig.QuickStackHotkey))
                {
                    PlayerInventorySystem.QuickStackToNearbyChests(local);
                }
            }

            if (InventoryGui.IsVisible() && s_wingRoot != null && s_wingRoot.activeInHierarchy)
            {
                s_statsRefreshTimer += Time.unscaledDeltaTime;
                if (s_statsRefreshTimer >= 0.30f)
                {
                    s_statsRefreshTimer = 0f;
                    RefreshCharacterStatisticsTable(local);
                    if (s_detailedStatsRoot != null && s_detailedStatsRoot.activeInHierarchy)
                    {
                        RefreshDetailedStatsPanel(local);
                    }
                    RefreshSkillTreeWoodTab();
                }
            }
        }

        private static bool IsGameplayHotkeyAllowed(Player local)
        {
            if (local == null || local.IsDead() || local.InCutscene() || local.IsTeleporting()) return false;
            if (InventoryGui.IsVisible() || Menu.IsVisible() || TextInput.IsVisible() || Minimap.IsOpen() || StoreGui.IsVisible()) return false;
            if (Console.instance != null && Console.IsVisible()) return false;
            if (Chat.instance != null && Chat.instance.HasFocus()) return false;
            if (Cursor.visible || DvergrCasino.CasinoGamesUI.IsOpen || WeaponAttributesMod.SoulExtractionUI.IsOpen) return false;
            return true;
        }

        private static bool IsShortcutPressed(ConfigEntry<KeyboardShortcut> entry)
        {
            if (entry == null) return false;
            KeyboardShortcut sc = entry.Value;
            if (sc.MainKey == KeyCode.None) return false;
            return sc.IsDown();
        }

        // ====================================================================
        // 1. BULLETPROOF NATIVE SORT WOOD-TAB NEXT TO ARMOR & WEIGHT
        // ====================================================================
        private static Image FindWoodTabBackgroundImage(Transform tabContainer)
        {
            if (tabContainer == null) return null;
            Image[] imgs = tabContainer.GetComponentsInChildren<Image>(true);
            Image best = null;
            float bestScore = -1f;

            for (int i = 0; i < imgs.Length; i++)
            {
                Image im = imgs[i];
                if (im == null || im.sprite == null) continue;
                float score = im.rectTransform.rect.width * im.rectTransform.rect.height;
                if (im.type == Image.Type.Sliced) score += 50000f;
                if (im.name.IndexOf("bkg", StringComparison.OrdinalIgnoreCase) >= 0) score += 100000f;
                if (im.name.IndexOf("icon", StringComparison.OrdinalIgnoreCase) >= 0) score -= 80000f;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = im;
                }
            }
            return best;
        }

        private static bool IsSkillTreeWoodTabEligible()
        {
            if (FinalModulesConfig.EnableRPClasses == null || !FinalModulesConfig.EnableRPClasses.Value) return false;
            Player local = Player.m_localPlayer;
            if (local == null) return false;
            return CoarstalsRPClasses.RPPlayerClassManager.GetPlayerClass(local) != CoarstalsRPClasses.RPClassType.None;
        }

        private static RectTransform FindPlayerMainBkgRect(InventoryGui gui, Transform armorContainer, Transform weightContainer)
        {
            if (gui == null || gui.m_player == null) return null;
            Transform bkgTr = gui.m_player.Find("Bkg");
            if (bkgTr is RectTransform) return (RectTransform)bkgTr;

            Image[] imgs = gui.m_player.GetComponentsInChildren<Image>(true);
            RectTransform best = null;
            float bestArea = 0f;
            for (int i = 0; i < imgs.Length; i++)
            {
                Image im = imgs[i];
                if (im == null || im.sprite == null || im.type != Image.Type.Sliced) continue;
                Transform tr = im.transform;
                if (armorContainer != null && tr.IsChildOf(armorContainer)) continue;
                if (weightContainer != null && tr.IsChildOf(weightContainer)) continue;
                if (s_sortTabObj != null && tr.IsChildOf(s_sortTabObj.transform)) continue;
                if (s_skillTreeTabObj != null && tr.IsChildOf(s_skillTreeTabObj.transform)) continue;

                float area = im.rectTransform.rect.width * im.rectTransform.rect.height;
                if (area > bestArea)
                {
                    bestArea = area;
                    best = im.rectTransform;
                }
            }
            return best;
        }

        public static void SyncPlayerPanelBagSize(InventoryGui gui, bool forceRefreshTabs)
        {
            if (!PlayerInventorySystem.IsActive || gui == null) return;
            int bagRows = PlayerInventorySystem.GetBagRowCount(Player.m_localPlayer);
            if (gui != s_lastSizedGui || bagRows != s_lastAppliedGuiBagRows || forceRefreshTabs)
            {
                s_lastSizedGui = gui;
                s_lastAppliedGuiBagRows = bagRows;
                gui.SetInventorySize(bagRows);
                if (gui.m_player != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(gui.m_player);
                }
                EnsurePlayerRightEdgeWoodTabs(gui);
            }
        }

        public static void EnsurePlayerRightEdgeWoodTabs(InventoryGui gui)
        {
            if (gui == null || gui.m_armor == null || gui.m_weight == null) return;

            RectTransform armorContainer = gui.m_armor.transform.parent as RectTransform;
            RectTransform weightContainer = gui.m_weight.transform.parent as RectTransform;
            if (armorContainer == null || weightContainer == null) return;

            Transform tabParent = armorContainer.parent != null ? armorContainer.parent : gui.m_player;
            if (tabParent == null) return;

            Image armorBkgImg = FindWoodTabBackgroundImage(armorContainer);
            Image weightBkgImg = FindWoodTabBackgroundImage(weightContainer);

            // Capture vanilla container & box centers strictly once per container instance before shifting Y
            if (s_capturedArmorContainer != armorContainer || s_capturedWeightContainer != weightContainer)
            {
                s_capturedArmorContainer = armorContainer;
                s_capturedWeightContainer = weightContainer;
                s_origArmorContainerLocalPos = armorContainer.localPosition;
                s_origWeightContainerLocalPos = weightContainer.localPosition;
                s_origArmorContainerAnchoredPos = armorContainer.anchoredPosition;
                s_origWeightContainerAnchoredPos = weightContainer.anchoredPosition;

                RectTransform aRefInit = armorBkgImg != null ? armorBkgImg.rectTransform : gui.m_armor.rectTransform;
                RectTransform wRefInit = weightBkgImg != null ? weightBkgImg.rectTransform : gui.m_weight.rectTransform;
                s_origArmorBoxCenterLocal = tabParent.InverseTransformPoint(aRefInit.TransformPoint(aRefInit.rect.center));
                s_origWeightBoxCenterLocal = tabParent.InverseTransformPoint(wRefInit.TransformPoint(wRefInit.rect.center));
                s_origArmorBoxCenterX = s_origArmorBoxCenterLocal.x;
            }

            float tabW = (armorBkgImg != null && armorBkgImg.rectTransform.rect.width > 36f)
                ? armorBkgImg.rectTransform.rect.width
                : 68f;
            float rawH = (armorBkgImg != null && armorBkgImg.rectTransform.rect.height > 30f)
                ? armorBkgImg.rectTransform.rect.height
                : 54f;
            float btnTabH = Mathf.Clamp(rawH * 0.88f, 46f, 53f);

            float panelTopY;
            float panelBotY;
            RectTransform mainBkgRt = FindPlayerMainBkgRect(gui, armorContainer, weightContainer);
            if (mainBkgRt != null)
            {
                Vector3 topW = mainBkgRt.TransformPoint(new Vector3(0f, mainBkgRt.rect.yMax, 0f));
                Vector3 botW = mainBkgRt.TransformPoint(new Vector3(0f, mainBkgRt.rect.yMin, 0f));
                panelTopY = tabParent.InverseTransformPoint(topW).y;
                panelBotY = tabParent.InverseTransformPoint(botW).y;
            }
            else
            {
                panelTopY = s_origArmorBoxCenterLocal.y + rawH * 1.92f;
                panelBotY = s_origWeightBoxCenterLocal.y - rawH * 1.35f;
            }
            if (panelTopY - panelBotY < rawH * 4.5f)
            {
                panelTopY = s_origArmorBoxCenterLocal.y + rawH * 1.92f;
                panelBotY = s_origWeightBoxCenterLocal.y - rawH * 1.35f;
            }

            bool showTreeTab = IsSkillTreeWoodTabEligible();
            float panelH = panelTopY - panelBotY;
            float armorHalfH = rawH * 0.5f;
            float btnHalfH = btnTabH * 0.5f;
            float iconProtrusion = rawH * 0.35f;

            float armorCenterY;
            float sortCenterY;
            float weightCenterY;
            float treeCenterY;

            if (showTreeTab)
            {
                float minSpan = 2f * rawH + 2f * btnTabH + 2f * iconProtrusion;
                float freeSpace = Mathf.Max(20f, panelH - minSpan);
                float gap = Mathf.Clamp(freeSpace * 0.175f, 7f, 22f);
                float remMargins = Mathf.Max(8f, freeSpace - 3f * gap);
                float topMargin = Mathf.Clamp(remMargins * 0.35f, 6f, 18f);

                armorCenterY = panelTopY - topMargin - iconProtrusion - armorHalfH;
                sortCenterY = (armorCenterY - armorHalfH) - gap - btnHalfH;
                treeCenterY = (sortCenterY - btnHalfH) - gap - btnHalfH;
                weightCenterY = (treeCenterY - btnHalfH) - gap - iconProtrusion - armorHalfH;
            }
            else
            {
                float minSpan3 = 2f * rawH + btnTabH + 2f * iconProtrusion;
                float freeSpace3 = Mathf.Max(20f, panelH - minSpan3);
                float gap3 = Mathf.Clamp(freeSpace3 * 0.22f, 10f, 28f);
                float topMargin3 = Mathf.Clamp((freeSpace3 - 2f * gap3) * 0.32f, 6f, 18f);

                armorCenterY = panelTopY - topMargin3 - iconProtrusion - armorHalfH;
                sortCenterY = (armorCenterY - armorHalfH) - gap3 - btnHalfH;
                weightCenterY = (sortCenterY - btnHalfH) - gap3 - iconProtrusion - armorHalfH;
                treeCenterY = (weightCenterY - armorHalfH) - gap3 - btnHalfH;
            }

            // Apply live delta-based Y positions so Armor & Weight wood-tabs stay cleanly aligned across dynamic bag heights (4..9 rows)
            RectTransform aRef = armorBkgImg != null ? armorBkgImg.rectTransform : gui.m_armor.rectTransform;
            RectTransform wRef = weightBkgImg != null ? weightBkgImg.rectTransform : gui.m_weight.rectTransform;
            float curArmorCenterY = tabParent.InverseTransformPoint(aRef.TransformPoint(aRef.rect.center)).y;
            float curWeightCenterY = tabParent.InverseTransformPoint(wRef.TransformPoint(wRef.rect.center)).y;
            if (Mathf.Abs(armorCenterY - curArmorCenterY) > 0.25f)
            {
                armorContainer.localPosition += new Vector3(0f, armorCenterY - curArmorCenterY, 0f);
            }
            if (Mathf.Abs(weightCenterY - curWeightCenterY) > 0.25f)
            {
                weightContainer.localPosition += new Vector3(0f, weightCenterY - curWeightCenterY, 0f);
            }

            int baseSiblingIdx = armorContainer.GetSiblingIndex();

            // 1) Sort Backpack wood-tab (between Armor and Weight)
            if (s_sortTabObj == null)
            {
                s_sortTabObj = new GameObject("PotF_SortBackpackTab", typeof(RectTransform), typeof(Image), typeof(Button));
                s_sortTabObj.transform.SetParent(tabParent, false);
                s_sortTabObj.transform.SetSiblingIndex(baseSiblingIdx);

                RectTransform sortRt = s_sortTabObj.GetComponent<RectTransform>();
                sortRt.anchorMin = new Vector2(0.5f, 0.5f);
                sortRt.anchorMax = new Vector2(0.5f, 0.5f);
                sortRt.pivot = new Vector2(0.5f, 0.5f);
                sortRt.localScale = Vector3.one;

                Image bgImg = s_sortTabObj.GetComponent<Image>();
                ApplyDonorWoodTabSkin(bgImg, armorBkgImg);
                bgImg.raycastTarget = true;

                GameObject iconObj = new GameObject("SortEmblem", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(s_sortTabObj.transform, false);
                RectTransform icRt = iconObj.GetComponent<RectTransform>();
                icRt.anchorMin = new Vector2(0.5f, 0.5f);
                icRt.anchorMax = new Vector2(0.5f, 0.5f);
                icRt.pivot = new Vector2(0.5f, 0.5f);
                icRt.anchoredPosition = new Vector2(1f, 0f);
                icRt.sizeDelta = new Vector2(30f, 30f);

                Image iconImg = iconObj.GetComponent<Image>();
                iconImg.sprite = GetOrCreateSortIconSprite();
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
                iconImg.raycastTarget = false;

                Button btn = s_sortTabObj.GetComponent<Button>();
                btn.targetGraphic = bgImg;
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.22f, 1.16f, 1.04f, 1f);
                cb.pressedColor = new Color(0.82f, 0.78f, 0.70f, 1f);
                btn.colors = cb;
                btn.onClick.AddListener(delegate ()
                {
                    if (Player.m_localPlayer != null)
                    {
                        Player.m_localPlayer.PlayButtonSound();
                        PlayerInventorySystem.SortPlayerBackpack(Player.m_localPlayer);
                    }
                });

                AttachValheimTooltip(gui, s_sortTabObj, "", InventoryLocalization.Loc("$potf_inv_sort_tooltip", "Sort backpack"));
            }
            else if (s_sortTabObj.transform.parent != tabParent)
            {
                s_sortTabObj.transform.SetParent(tabParent, false);
                s_sortTabObj.transform.SetSiblingIndex(baseSiblingIdx);
            }

            RectTransform sRt = s_sortTabObj.GetComponent<RectTransform>();
            if (sRt != null)
            {
                sRt.sizeDelta = new Vector2(tabW, btnTabH);
                sRt.localPosition = new Vector3(s_origArmorBoxCenterX, sortCenterY, 0f);
            }

            // 2) Skill Tree wood-tab (between Sort and Weight)
            if (s_skillTreeTabObj == null)
            {
                s_skillTreeTabObj = new GameObject("PotF_SkillTreeTab", typeof(RectTransform), typeof(Image), typeof(Button));
                s_skillTreeTabObj.transform.SetParent(tabParent, false);
                s_skillTreeTabObj.transform.SetSiblingIndex(baseSiblingIdx);

                RectTransform treeRt = s_skillTreeTabObj.GetComponent<RectTransform>();
                treeRt.anchorMin = new Vector2(0.5f, 0.5f);
                treeRt.anchorMax = new Vector2(0.5f, 0.5f);
                treeRt.pivot = new Vector2(0.5f, 0.5f);
                treeRt.localScale = Vector3.one;

                Image treeBg = s_skillTreeTabObj.GetComponent<Image>();
                ApplyDonorWoodTabSkin(treeBg, armorBkgImg);
                treeBg.raycastTarget = true;

                GameObject treeIconObj = new GameObject("SkillTreeEmblem", typeof(RectTransform), typeof(Image));
                treeIconObj.transform.SetParent(s_skillTreeTabObj.transform, false);
                RectTransform tiRt = treeIconObj.GetComponent<RectTransform>();
                tiRt.anchorMin = new Vector2(0.5f, 0.5f);
                tiRt.anchorMax = new Vector2(0.5f, 0.5f);
                tiRt.pivot = new Vector2(0.5f, 0.5f);
                tiRt.anchoredPosition = new Vector2(0.5f, 0f);
                tiRt.sizeDelta = new Vector2(38f, 38f);

                s_skillTreeTabIconImg = treeIconObj.GetComponent<Image>();
                s_skillTreeTabIconImg.sprite = GetOrCreateSkillTreeTabIconSprite();
                s_skillTreeTabIconImg.preserveAspect = true;
                s_skillTreeTabIconImg.color = Color.white;
                s_skillTreeTabIconImg.raycastTarget = false;

                // Compact top-right badge for unspent skill points or breakthrough "!"
                s_skillTreeBadgeObj = new GameObject("UnspentBadge", typeof(RectTransform), typeof(Image));
                s_skillTreeBadgeObj.transform.SetParent(s_skillTreeTabObj.transform, false);
                RectTransform bRt = s_skillTreeBadgeObj.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(1f, 1f);
                bRt.anchorMax = new Vector2(1f, 1f);
                bRt.pivot = new Vector2(1f, 1f);
                bRt.anchoredPosition = new Vector2(-3f, -3f);
                bRt.sizeDelta = new Vector2(18f, 18f);

                s_skillTreeBadgeBgImg = s_skillTreeBadgeObj.GetComponent<Image>();
                s_skillTreeBadgeBgImg.sprite = GetOrCreateSkillTreeBadgeCircleSprite();
                s_skillTreeBadgeBgImg.color = new Color(0.86f, 0.22f, 0.18f, 0.98f);
                s_skillTreeBadgeBgImg.raycastTarget = false;

                s_skillTreeBadgeText = CreateFallbackText(
                    s_skillTreeBadgeObj.transform, "Count", "", GetValheimFont(), 10,
                    Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(18f, 18f));
                s_skillTreeBadgeText.fontStyle = FontStyle.Bold;
                s_skillTreeBadgeText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                s_skillTreeBadgeText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                s_skillTreeBadgeText.rectTransform.anchoredPosition = Vector2.zero;
                s_skillTreeBadgeObj.SetActive(false);

                Button treeBtn = s_skillTreeTabObj.GetComponent<Button>();
                treeBtn.targetGraphic = treeBg;
                ColorBlock tcb = treeBtn.colors;
                tcb.normalColor = Color.white;
                tcb.highlightedColor = new Color(1.22f, 1.16f, 1.04f, 1f);
                tcb.pressedColor = new Color(0.82f, 0.78f, 0.70f, 1f);
                treeBtn.colors = tcb;
                treeBtn.onClick.AddListener(delegate ()
                {
                    if (Player.m_localPlayer != null) Player.m_localPlayer.PlayButtonSound();
                    CoarstalsRPClasses.RPClassTreeUI.Open();
                });

                string tipText = Localization.instance != null
                    ? Localization.instance.Localize("$rp_tree_hover_tooltip")
                    : "Древо умения";
                AttachValheimTooltip(gui, s_skillTreeTabObj, "", tipText);
            }
            else if (s_skillTreeTabObj.transform.parent != tabParent)
            {
                s_skillTreeTabObj.transform.SetParent(tabParent, false);
                s_skillTreeTabObj.transform.SetSiblingIndex(baseSiblingIdx);
            }

            RectTransform tRt = s_skillTreeTabObj.GetComponent<RectTransform>();
            if (tRt != null)
            {
                tRt.sizeDelta = new Vector2(tabW, btnTabH);
                tRt.localPosition = new Vector3(s_origArmorBoxCenterX, treeCenterY, 0f);
            }
            if (s_skillTreeTabIconImg != null)
            {
                RectTransform tiRefresh = s_skillTreeTabIconImg.rectTransform;
                tiRefresh.anchoredPosition = new Vector2(0.5f, 0f);
                tiRefresh.sizeDelta = new Vector2(38f, 38f);
            }
            s_skillTreeTabObj.SetActive(showTreeTab);

            RefreshSkillTreeWoodTab();
        }

        private static void ApplyDonorWoodTabSkin(Image target, Image donor)
        {
            if (target == null) return;
            if (donor != null && donor.sprite != null)
            {
                target.sprite = donor.sprite;
                target.type = donor.type;
                target.material = donor.material;
                target.color = donor.color;
            }
            else
            {
                target.sprite = GetOrCreateFallbackWoodTabSprite();
                target.type = Image.Type.Sliced;
                target.color = Color.white;
            }
        }

        public static void RefreshSkillTreeWoodTab()
        {
            if (s_skillTreeTabObj == null) return;

            bool showTreeTab = IsSkillTreeWoodTabEligible();
            if (s_skillTreeTabObj.activeSelf != showTreeTab)
            {
                s_skillTreeTabObj.SetActive(showTreeTab);
                if (InventoryGui.instance != null)
                {
                    EnsurePlayerRightEdgeWoodTabs(InventoryGui.instance);
                }
                return;
            }
            if (!showTreeTab) return;

            Player local = Player.m_localPlayer;
            CoarstalsRPClasses.RPClassType cls = CoarstalsRPClasses.RPPlayerClassManager.GetPlayerClass(local);
            int unspent = CoarstalsRPClasses.RPClassEvolutionManager.GetAvailablePoints(local, cls);
            bool canBreakthrough = CoarstalsRPClasses.RPClassProgressionManager.CanPerformBreakthrough(local);

            if (s_skillTreeTabIconImg != null)
            {
                s_skillTreeTabIconImg.color = (unspent > 0 || canBreakthrough)
                    ? new Color(1.05f, 0.92f, 0.60f, 1f)
                    : Color.white;
            }

            if (s_skillTreeBadgeObj != null)
            {
                if (unspent > 0)
                {
                    s_skillTreeBadgeObj.SetActive(true);
                    if (s_skillTreeBadgeBgImg != null) s_skillTreeBadgeBgImg.color = new Color(0.86f, 0.22f, 0.18f, 0.98f);
                    if (s_skillTreeBadgeText != null) s_skillTreeBadgeText.text = unspent.ToString();
                }
                else if (canBreakthrough)
                {
                    s_skillTreeBadgeObj.SetActive(true);
                    if (s_skillTreeBadgeBgImg != null) s_skillTreeBadgeBgImg.color = new Color(0.94f, 0.72f, 0.16f, 0.98f);
                    if (s_skillTreeBadgeText != null) s_skillTreeBadgeText.text = "!";
                }
                else
                {
                    s_skillTreeBadgeObj.SetActive(false);
                }
            }

            UITooltip tip = s_skillTreeTabObj.GetComponent<UITooltip>();
            if (tip != null)
            {
                string hoverLabel = Localization.instance != null
                    ? Localization.instance.Localize("$rp_tree_hover_tooltip")
                    : "Древо умения";
                tip.m_topic = "";
                tip.m_text = hoverLabel;
            }
        }

        private static void AttachValheimTooltip(InventoryGui gui, GameObject target, string topic, string text)
        {
            if (target == null) return;
            UITooltip tip = target.GetComponent<UITooltip>();
            UITooltip donorTip = null;
            if (gui != null)
            {
                if (gui.m_tabCraft != null)
                {
                    donorTip = gui.m_tabCraft.GetComponent<UITooltip>();
                }
                if (donorTip == null)
                {
                    donorTip = gui.GetComponentInChildren<UITooltip>(true);
                }
            }

            if (tip == null && donorTip != null && donorTip.m_tooltipPrefab != null)
            {
                tip = target.AddComponent<UITooltip>();
                tip.m_tooltipPrefab = donorTip.m_tooltipPrefab;
            }

            if (tip != null)
            {
                bool donorTextOnly = (donorTip != null && string.IsNullOrEmpty(donorTip.m_topic) && !string.IsNullOrEmpty(donorTip.m_text));
                if (donorTextOnly && !string.IsNullOrEmpty(topic))
                {
                    tip.m_topic = "";
                    tip.m_text = string.IsNullOrEmpty(text) ? topic : (topic + "\n" + text);
                }
                else
                {
                    tip.m_topic = topic ?? "";
                    tip.m_text = text ?? "";
                }
            }
        }

        // ====================================================================
        // 2. SEAMLESS UNIFIED VALHEIM HUD WINDOW (2x6 Dedicated Slots + Stats)
        // ====================================================================
        public static void EnsureUnifiedCraftingWing(InventoryGui gui)
        {
            if (!PlayerInventorySystem.IsActive || gui == null || gui.m_crafting == null || gui.m_playerGrid == null)
            {
                return;
            }

            InventoryLocalization.Register();
            SyncPlayerPanelBagSize(gui, false);
            EnsurePlayerRightEdgeWoodTabs(gui);
            CacheValheimSlotButtonSprite(gui.m_playerGrid);

            Transform bkgTr = FindCraftingBkgTransform(gui);
            RectTransform bkgRt = bkgTr as RectTransform;
            if (bkgRt != null && (!s_bkgExtended || s_craftingBkgRt != bkgRt))
            {
                s_craftingBkgRt = bkgRt;
                s_origBkgOffsetMin = bkgRt.offsetMin;
                s_origBkgSizeDelta = bkgRt.sizeDelta;
                s_origBkgAnchoredPos = bkgRt.anchoredPosition;

                bool stretchedX = Mathf.Abs(bkgRt.anchorMax.x - bkgRt.anchorMin.x) > 0.01f;
                if (stretchedX)
                {
                    bkgRt.offsetMin = new Vector2(s_origBkgOffsetMin.x - WingWidth, s_origBkgOffsetMin.y);
                }
                else
                {
                    bkgRt.sizeDelta = new Vector2(s_origBkgSizeDelta.x + WingWidth, s_origBkgSizeDelta.y);
                    bkgRt.anchoredPosition = new Vector2(s_origBkgAnchoredPos.x - WingWidth * (1f - bkgRt.pivot.x), s_origBkgAnchoredPos.y);
                }
                s_bkgExtended = true;

                Image bkgImg = bkgRt.GetComponent<Image>();
                if (bkgImg != null) bkgImg.raycastTarget = true;
            }

            EnsureRepairPanelShiftedLeftOfWing(gui);

            if (s_wingRoot != null)
            {
                RefreshTabVisualState();
                RefreshCharacterStatisticsTable(Player.m_localPlayer);
                return;
            }

            Font font = GetValheimFont();

            s_wingRoot = new GameObject("PotF_UnifiedCraftingHudArea", typeof(RectTransform), typeof(Image));
            s_wingRoot.transform.SetParent(gui.m_crafting, false);
            Image hitGuard = s_wingRoot.GetComponent<Image>();
            hitGuard.color = new Color(0f, 0f, 0f, 0f);
            hitGuard.raycastTarget = true;

            RectTransform wRt = s_wingRoot.GetComponent<RectTransform>();
            wRt.anchorMin = new Vector2(0f, 0f);
            wRt.anchorMax = new Vector2(0f, 1f);
            wRt.pivot = new Vector2(1f, 0.5f);
            wRt.anchoredPosition = Vector2.zero;
            wRt.sizeDelta = new Vector2(WingWidth, 0f);

            // Subtle Valheim dark vertical divider between Left Wing and Crafting Recipes
            GameObject sepObj = new GameObject("HudInnerDivider", typeof(RectTransform), typeof(Image));
            sepObj.transform.SetParent(s_wingRoot.transform, false);
            RectTransform sepRt = sepObj.GetComponent<RectTransform>();
            sepRt.anchorMin = new Vector2(1f, 0f);
            sepRt.anchorMax = new Vector2(1f, 1f);
            sepRt.pivot = new Vector2(1f, 0.5f);
            sepRt.offsetMin = new Vector2(-2f, 12f);
            sepRt.offsetMax = new Vector2(0f, -12f);
            Image sepImg = sepObj.GetComponent<Image>();
            sepImg.color = new Color(0f, 0f, 0f, 0.36f);
            sepImg.raycastTarget = false;

            // Top Valheim-styled Tabs above Left Column ("Броня" | "Облик") + "Бижутерия" header above Right Column
            BuildTopHeadersAndVanityTabs(gui, s_wingRoot.transform, font);

            // 12 Dedicated Slots (2 columns x 6 rows):
            // Left Column (0..5): Шлем, Броня, Поножи, Плащ, Пояс, Оберег
            // Right Column (6..11): Светлячок/Дужка, Ожерелье, Серьга I, Серьга II, Кольцо I, Кольцо II
            string[] leftLabels = new string[6]
            {
                InventoryLocalization.Loc("$potf_inv_slot_head", "Шлем"),
                InventoryLocalization.Loc("$potf_inv_slot_chest", "Броня"),
                InventoryLocalization.Loc("$potf_inv_slot_legs", "Поножи"),
                InventoryLocalization.Loc("$potf_inv_slot_cape", "Плащ"),
                InventoryLocalization.Loc("$potf_inv_slot_belt", "Пояс"),
                InventoryLocalization.Loc("$potf_inv_slot_amulet", "Оберег")
            };
            string[] rightLabels = new string[6]
            {
                InventoryLocalization.Loc("$potf_inv_slot_wisp", "Светлячок"),
                InventoryLocalization.Loc("$potf_inv_slot_neck", "Ожерелье"),
                InventoryLocalization.Loc("$potf_inv_slot_ear1", "Серьга I"),
                InventoryLocalization.Loc("$potf_inv_slot_ear2", "Серьга II"),
                InventoryLocalization.Loc("$potf_inv_slot_ring1", "Кольцо I"),
                InventoryLocalization.Loc("$potf_inv_slot_ring2", "Кольцо II")
            };

            for (int row = 0; row < 6; row++)
            {
                float yPos = -67f - row * 60f;
                BuildColumnSlotMount(s_wingRoot.transform, row, new Vector2(-54f, yPos), leftLabels[row], font);
                BuildColumnSlotMount(s_wingRoot.transform, 6 + row, new Vector2(54f, yPos), rightLabels[row], font);
            }

            // Interactive Vanity Selector Cards on rows 0..3 (Helmet, Chest, Legs, Cape) for the "Облик" tab
            for (int vSlot = 0; vSlot < 4; vSlot++)
            {
                BuildVanitySelectorCard(gui, vSlot, s_columnMounts[vSlot].parent, font);
            }

            // Clean recessed Valheim HUD Character Statistics Table ("Статистика персонажа")
            BuildCharacterStatisticsBox(gui, s_wingRoot.transform, font);

            RefreshTabVisualState();
            RefreshCharacterStatisticsTable(Player.m_localPlayer);
        }

        private static Transform FindCraftingBkgTransform(InventoryGui gui)
        {
            if (gui == null || gui.m_crafting == null) return null;
            Transform bkgTr = gui.m_crafting.Find("Bkg");
            if (bkgTr != null) return bkgTr;

            for (int c = 0; c < gui.m_crafting.childCount; c++)
            {
                Transform ch = gui.m_crafting.GetChild(c);
                if (ch != null && ch.GetComponent<Image>() != null && ch.name.IndexOf("bkg", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return ch;
                }
            }
            return null;
        }

        private static void CacheValheimSlotButtonSprite(InventoryGrid grid)
        {
            if (s_cachedValheimSlotBkgSprite != null || grid == null) return;
            GameObject prefab = grid.m_elementPrefab;
            if (prefab != null)
            {
                Image img = prefab.GetComponent<Image>();
                if (img != null && img.sprite != null)
                {
                    s_cachedValheimSlotBkgSprite = img.sprite;
                    return;
                }
            }
            List<InventoryElement> elements = s_gridElementsField != null
                ? s_gridElementsField.GetValue(grid) as List<InventoryElement>
                : null;
            if (elements != null && elements.Count > 0 && elements[0] != null)
            {
                Image img = elements[0].GetComponent<Image>();
                if (img != null && img.sprite != null)
                {
                    s_cachedValheimSlotBkgSprite = img.sprite;
                }
            }
        }

        private static void BuildTopHeadersAndVanityTabs(InventoryGui gui, Transform wingParent, Font font)
        {
            Sprite valheimTabSprite = null;
            if (gui.m_tabCraft != null)
            {
                Image tabImg = gui.m_tabCraft.GetComponent<Image>();
                if (tabImg != null) valheimTabSprite = tabImg.sprite;
            }

            s_tabArmorBtn = CreateValheimTabPill(
                wingParent, "TabArmor",
                InventoryLocalization.Loc("$potf_inv_tab_armor", "Броня"),
                font, valheimTabSprite,
                new Vector2(-82f, -23f), new Vector2(54f, 24f),
                delegate ()
                {
                    if (Player.m_localPlayer != null) Player.m_localPlayer.PlayButtonSound();
                    s_isVanityTabActive = false;
                    CloseWardrobeCatalog();
                    RefreshTabVisualState();
                    if (InventoryGui.instance != null && InventoryGui.instance.m_playerGrid != null)
                    {
                        RefreshGridOverlays(InventoryGui.instance.m_playerGrid);
                    }
                },
                out s_tabArmorBg);

            s_tabVanityBtn = CreateValheimTabPill(
                wingParent, "TabVanity",
                InventoryLocalization.Loc("$potf_inv_tab_vanity", "Облик"),
                font, valheimTabSprite,
                new Vector2(-25f, -23f), new Vector2(54f, 24f),
                delegate ()
                {
                    if (InventorySystemConfig.EnableVanityIllusion != null && !InventorySystemConfig.EnableVanityIllusion.Value) return;
                    if (Player.m_localPlayer != null)
                    {
                        Player.m_localPlayer.PlayButtonSound();
                        PlayerInventorySystem.ScanInventoryForWardrobeUnlocks(Player.m_localPlayer, false);
                    }
                    s_isVanityTabActive = true;
                    RefreshTabVisualState();
                    if (InventoryGui.instance != null && InventoryGui.instance.m_playerGrid != null)
                    {
                        RefreshGridOverlays(InventoryGui.instance.m_playerGrid);
                    }
                },
                out s_tabVanityBg);

            TMP_Text jewTmp = TryCloneValheimTmp(gui, wingParent, "HdrJewelry", new Vector2(54f, -23f), new Vector2(104f, 24f), 14f, TextAlignmentOptions.Center);
            if (jewTmp != null)
            {
                jewTmp.text = InventoryLocalization.Loc("$potf_inv_col_jewelry", "Бижутерия");
                jewTmp.color = new Color(1.0f, 0.72f, 0.24f, 1f);
            }
            else
            {
                CreateFallbackText(wingParent, "HdrJewelry", InventoryLocalization.Loc("$potf_inv_col_jewelry", "Бижутерия"),
                    font, 13, new Color(1.0f, 0.72f, 0.24f, 1f), TextAnchor.MiddleCenter, new Vector2(54f, -23f), new Vector2(104f, 24f));
            }
        }

        private static Button CreateValheimTabPill(Transform parent, string name, string label, Font font, Sprite tabSprite, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, out Image bgImg)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            bgImg = go.GetComponent<Image>();
            if (tabSprite != null)
            {
                bgImg.sprite = tabSprite;
                bgImg.type = Image.Type.Sliced;
            }
            bgImg.color = new Color(0.92f, 0.82f, 0.64f, 1.0f);

            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(1.0f, 0.80f, 0.34f, 0.60f);
            ol.effectDistance = new Vector2(1f, -1f);

            Text txt = CreateFallbackText(go.transform, "Lbl", label, font, 11,
                new Color(1.0f, 0.90f, 0.52f, 1f), TextAnchor.MiddleCenter, Vector2.zero, size);
            txt.fontStyle = FontStyle.Bold;
            txt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            txt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            txt.rectTransform.anchoredPosition = Vector2.zero;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bgImg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.20f, 1.14f, 1.02f, 1f);
            cb.pressedColor = new Color(0.86f, 0.82f, 0.74f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(onClick);
            return btn;
        }

        private static void BuildColumnSlotMount(Transform parent, int colMountIdx, Vector2 topCenterPos, string labelText, Font font)
        {
            GameObject holder = new GameObject("PotF_SlotHolder_" + colMountIdx, typeof(RectTransform));
            holder.transform.SetParent(parent, false);
            RectTransform rt = holder.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = topCenterPos;
            rt.sizeDelta = new Vector2(SlotDisplaySize, SlotDisplaySize);

            GameObject mountObj = new GameObject("ElementMount", typeof(RectTransform));
            mountObj.transform.SetParent(holder.transform, false);
            RectTransform mRt = mountObj.GetComponent<RectTransform>();
            mRt.anchorMin = new Vector2(0.5f, 0.5f);
            mRt.anchorMax = new Vector2(0.5f, 0.5f);
            mRt.pivot = new Vector2(0.5f, 0.5f);
            mRt.anchoredPosition = Vector2.zero;
            mRt.sizeDelta = new Vector2(SlotDisplaySize, SlotDisplaySize);
            s_columnMounts[colMountIdx] = mRt;

            // High-detail 128x128 3D-shaded Norse metallic relief watermark shown when slot is empty
            GameObject wmRoot = new GameObject("EmptyWatermark", typeof(RectTransform));
            wmRoot.transform.SetParent(holder.transform, false);
            RectTransform wmRt = wmRoot.GetComponent<RectTransform>();
            wmRt.anchorMin = Vector2.zero;
            wmRt.anchorMax = Vector2.one;
            wmRt.sizeDelta = Vector2.zero;

            GameObject silObj = new GameObject("Emblem", typeof(RectTransform), typeof(Image));
            silObj.transform.SetParent(wmRoot.transform, false);
            RectTransform silRt = silObj.GetComponent<RectTransform>();
            silRt.anchorMin = new Vector2(0.5f, 0.5f);
            silRt.anchorMax = new Vector2(0.5f, 0.5f);
            silRt.anchoredPosition = new Vector2(0f, 5f);
            silRt.sizeDelta = new Vector2(34f, 34f);
            Image silImg = silObj.GetComponent<Image>();
            silImg.sprite = GetOrCreateAttractiveSlotEmblem(colMountIdx);
            silImg.preserveAspect = true;
            silImg.color = new Color(1f, 1f, 1f, 0.64f);
            silImg.raycastTarget = false;

            Text lbl = CreateFallbackText(wmRoot.transform, "Lbl", labelText, font, 9,
                new Color(0.92f, 0.85f, 0.72f, 0.68f), TextAnchor.MiddleCenter,
                new Vector2(0f, -47f), new Vector2(58f, 14f));
            lbl.horizontalOverflow = HorizontalWrapMode.Overflow;

            s_columnWatermarks[colMountIdx] = wmRoot;
            s_columnWatermarkLabels[colMountIdx] = lbl;
        }

        private static void BuildVanitySelectorCard(InventoryGui gui, int slotType0To3, Transform slotHolder, Font font)
        {
            int capturedSlot = slotType0To3;
            GameObject card = new GameObject("PotF_VanitySelectorCard_" + slotType0To3, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            card.transform.SetParent(slotHolder, false);
            card.transform.SetAsLastSibling();

            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image bg = card.GetComponent<Image>();
            if (s_cachedValheimSlotBkgSprite != null)
            {
                bg.sprite = s_cachedValheimSlotBkgSprite;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;
            }
            else
            {
                bg.color = new Color(0.16f, 0.12f, 0.09f, 0.92f);
            }

            Outline ol = card.GetComponent<Outline>();
            ol.effectColor = new Color(1.0f, 0.74f, 0.24f, 0.45f);
            ol.effectDistance = new Vector2(1f, -1f);

            GameObject icGo = new GameObject("VanityIcon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(card.transform, false);
            RectTransform icRt = icGo.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.5f, 0.5f);
            icRt.anchorMax = new Vector2(0.5f, 0.5f);
            icRt.anchoredPosition = new Vector2(0f, 4f);
            icRt.sizeDelta = new Vector2(38f, 38f);
            Image icImg = icGo.GetComponent<Image>();
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            Text lbl = CreateFallbackText(card.transform, "VanityLbl", "", font, 9,
                new Color(0.95f, 0.86f, 0.68f, 0.92f), TextAnchor.MiddleCenter,
                new Vector2(0f, -47f), new Vector2(56f, 14f));
            lbl.horizontalOverflow = HorizontalWrapMode.Overflow;

            Button btn = card.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(delegate ()
            {
                if (Player.m_localPlayer != null) Player.m_localPlayer.PlayButtonSound();
                if (s_wardrobeCatalogRoot != null && s_wardrobeCatalogRoot.activeSelf && s_openWardrobeSlot == capturedSlot)
                {
                    CloseWardrobeCatalog();
                }
                else
                {
                    OpenWardrobeCatalog(InventoryGui.instance, capturedSlot);
                }
                RefreshVanitySelectorCards();
            });

            card.SetActive(false);
            s_vanitySlotCards[slotType0To3] = card;
            s_vanitySlotCardFrames[slotType0To3] = bg;
            s_vanitySlotCardIcons[slotType0To3] = icImg;
            s_vanitySlotCardLabels[slotType0To3] = lbl;
        }

        private static void RefreshTabVisualState()
        {
            bool vanityEnabled = InventorySystemConfig.EnableVanityIllusion == null || InventorySystemConfig.EnableVanityIllusion.Value;
            if (!vanityEnabled)
            {
                s_isVanityTabActive = false;
                CloseWardrobeCatalog();
            }

            if (s_tabVanityBtn != null) s_tabVanityBtn.gameObject.SetActive(vanityEnabled);

            if (s_tabArmorBg != null)
            {
                s_tabArmorBg.color = !s_isVanityTabActive
                    ? new Color(1.12f, 0.96f, 0.68f, 1.0f)
                    : new Color(0.76f, 0.70f, 0.62f, 0.96f);
            }
            if (s_tabVanityBg != null)
            {
                s_tabVanityBg.color = s_isVanityTabActive
                    ? new Color(1.12f, 0.96f, 0.68f, 1.0f)
                    : new Color(0.76f, 0.70f, 0.62f, 0.96f);
            }

            RefreshVanitySelectorCards();
        }

        private static void RefreshVanitySelectorCards()
        {
            Player local = Player.m_localPlayer;
            VanityAppearanceState vs = GetVanityAppearance(local);
            bool catalogOpen = (s_wardrobeCatalogRoot != null && s_wardrobeCatalogRoot.activeSelf);

            for (int slot = 0; slot < 4; slot++)
            {
                GameObject card = s_vanitySlotCards[slot];
                if (card == null) continue;
                card.SetActive(s_isVanityTabActive);
                if (!s_isVanityTabActive) continue;

                Outline ol = card.GetComponent<Outline>();
                bool isSelectedSlot = catalogOpen && (s_openWardrobeSlot == slot);
                if (ol != null)
                {
                    ol.effectColor = isSelectedSlot
                        ? new Color(1.0f, 0.84f, 0.28f, 1.0f)
                        : new Color(1.0f, 0.72f, 0.24f, 0.35f);
                    ol.effectDistance = isSelectedSlot ? new Vector2(2f, -2f) : new Vector2(1f, -1f);
                }

                Image icImg = s_vanitySlotCardIcons[slot];
                Text lbl = s_vanitySlotCardLabels[slot];
                string prefabName = vs.GetPrefab(slot);
                bool hidden = vs.GetHidden(slot);

                if (hidden)
                {
                    icImg.sprite = GetOrCreateClosedEyeSprite();
                    icImg.color = new Color(1.0f, 0.56f, 0.46f, 0.92f);
                    lbl.text = InventoryLocalization.Loc("$potf_wardrobe_hidden", "Скрыто");
                    lbl.color = new Color(1.0f, 0.68f, 0.58f, 0.92f);
                }
                else if (!string.IsNullOrEmpty(prefabName) && local != null && PlayerInventorySystem.IsArmorUnlockedInWardrobe(local, prefabName))
                {
                    string dispName;
                    Sprite sp = ResolveObjectDbArmorIcon(prefabName, slot == 3 ? vs.CapeVariant : 0, out dispName);
                    if (sp != null)
                    {
                        icImg.sprite = sp;
                        icImg.color = Color.white;
                        lbl.text = ShortenLabel(dispName, 9);
                        lbl.color = new Color(1.0f, 0.86f, 0.48f, 0.98f);
                    }
                    else
                    {
                        icImg.sprite = GetOrCreateAttractiveSlotEmblem(slot);
                        icImg.color = new Color(1f, 1f, 1f, 0.70f);
                        lbl.text = InventoryLocalization.Loc("$potf_wardrobe_default", "Обычный");
                        lbl.color = new Color(0.88f, 0.82f, 0.70f, 0.82f);
                    }
                }
                else
                {
                    icImg.sprite = GetOrCreateAttractiveSlotEmblem(slot);
                    icImg.color = new Color(1f, 1f, 1f, 0.70f);
                    lbl.text = InventoryLocalization.Loc("$potf_wardrobe_default", "Обычный");
                    lbl.color = new Color(0.88f, 0.82f, 0.70f, 0.82f);
                }
            }
        }

        // ====================================================================
        // 3. WARDROBE COLLECTION CATALOG HUD ("Облик" Unlockable Armor Browser)
        // ====================================================================
        public static void CloseWardrobeCatalog()
        {
            s_openWardrobeSlot = -1;
            if (s_wardrobeCatalogRoot != null && s_wardrobeCatalogRoot.activeSelf)
            {
                s_wardrobeCatalogRoot.SetActive(false);
            }
            if (s_isVanityTabActive)
            {
                RefreshVanitySelectorCards();
            }
        }

        private static void EnsureWardrobeCatalogBuilt(InventoryGui gui)
        {
            if (s_wardrobeCatalogRoot != null || gui == null || gui.m_crafting == null) return;

            Font font = GetValheimFont();
            Transform bkgDonor = FindCraftingBkgTransform(gui);
            Image donorImg = bkgDonor != null ? bkgDonor.GetComponent<Image>() : null;

            // Overlay docked over the right (РЕМЕСЛО) area of m_crafting so the 3D Viking & Left Wing stay 100% visible!
            s_wardrobeCatalogRoot = new GameObject("PotF_WardrobeCollectionCatalog", typeof(RectTransform), typeof(Image));
            s_wardrobeCatalogRoot.transform.SetParent(gui.m_crafting, false);
            RectTransform rootRt = s_wardrobeCatalogRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0f, 0f);
            rootRt.anchorMax = new Vector2(1f, 1f);
            rootRt.offsetMin = new Vector2(4f, 6f);
            rootRt.offsetMax = new Vector2(-6f, -6f);

            // Solid dark Valheim backing so underlying crafting widgets never bleed or receive clicks
            Image solidBack = s_wardrobeCatalogRoot.GetComponent<Image>();
            solidBack.color = new Color(0.09f, 0.07f, 0.05f, 0.96f);
            solidBack.raycastTarget = true;

            if (donorImg != null && donorImg.sprite != null)
            {
                GameObject woodLayer = new GameObject("ValheimHudFrame", typeof(RectTransform), typeof(Image));
                woodLayer.transform.SetParent(s_wardrobeCatalogRoot.transform, false);
                RectTransform wlRt = woodLayer.GetComponent<RectTransform>();
                wlRt.anchorMin = Vector2.zero;
                wlRt.anchorMax = Vector2.one;
                wlRt.offsetMin = Vector2.zero;
                wlRt.offsetMax = Vector2.zero;
                Image wlImg = woodLayer.GetComponent<Image>();
                wlImg.sprite = donorImg.sprite;
                wlImg.type = donorImg.type;
                wlImg.color = donorImg.color;
                wlImg.raycastTarget = false;
            }

            // Header Title: "Облик: Шлемы (X/Y)"
            s_wardrobeHeaderTmp = TryCloneValheimTmp(gui, s_wardrobeCatalogRoot.transform, "CatalogTitle",
                new Vector2(-14f, -24f), new Vector2(460f, 30f), 18f, TextAlignmentOptions.Center);
            if (s_wardrobeHeaderTmp != null)
            {
                s_wardrobeHeaderTmp.color = new Color(1.0f, 0.76f, 0.24f, 1f);
            }
            else
            {
                s_wardrobeHeaderFallback = CreateFallbackText(s_wardrobeCatalogRoot.transform, "CatalogTitle", "",
                    font, 16, new Color(1.0f, 0.76f, 0.24f, 1f), TextAnchor.MiddleCenter, new Vector2(-14f, -24f), new Vector2(460f, 30f));
            }

            // Top-right [✕] Close Button
            Sprite tabSp = (gui.m_tabCraft != null && gui.m_tabCraft.GetComponent<Image>() != null)
                ? gui.m_tabCraft.GetComponent<Image>().sprite
                : null;

            GameObject closeGo = new GameObject("BtnCloseCatalog", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            closeGo.transform.SetParent(s_wardrobeCatalogRoot.transform, false);
            RectTransform clRt = closeGo.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(1f, 1f);
            clRt.anchorMax = new Vector2(1f, 1f);
            clRt.pivot = new Vector2(1f, 1f);
            clRt.anchoredPosition = new Vector2(-12f, -10f);
            clRt.sizeDelta = new Vector2(30f, 28f);
            Image clImg = closeGo.GetComponent<Image>();
            if (tabSp != null)
            {
                clImg.sprite = tabSp;
                clImg.type = Image.Type.Sliced;
            }
            clImg.color = new Color(1.04f, 0.52f, 0.44f, 1.0f);
            Outline clOl = closeGo.GetComponent<Outline>();
            clOl.effectColor = new Color(1.0f, 0.76f, 0.54f, 0.72f);
            clOl.effectDistance = new Vector2(1f, -1f);
            Text clTxt = CreateFallbackText(closeGo.transform, "X", "✕", font, 14,
                new Color(1f, 0.96f, 0.88f, 1f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(30f, 28f));
            clTxt.fontStyle = FontStyle.Bold;
            clTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            clTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            clTxt.rectTransform.anchoredPosition = Vector2.zero;
            Button clBtn = closeGo.GetComponent<Button>();
            clBtn.targetGraphic = clImg;
            ColorBlock clCb = clBtn.colors;
            clCb.normalColor = Color.white;
            clCb.highlightedColor = new Color(1.20f, 1.12f, 1.04f, 1f);
            clCb.pressedColor = new Color(0.86f, 0.80f, 0.74f, 1f);
            clBtn.colors = clCb;
            clBtn.onClick.AddListener(delegate ()
            {
                if (Player.m_localPlayer != null) Player.m_localPlayer.PlayButtonSound();
                CloseWardrobeCatalog();
            });

            // Mode Buttons Row: [ Боевой вид ]   [ Скрыть ]
            BuildWardrobeModeButton(s_wardrobeCatalogRoot.transform, "BtnNormalLook",
                new Vector2(-94f, -60f), new Vector2(174f, 28f), tabSp, font,
                delegate ()
                {
                    Player local = Player.m_localPlayer;
                    if (local == null || s_openWardrobeSlot < 0) return;
                    local.PlayButtonSound();
                    VanityAppearanceState vs = GetVanityAppearance(local);
                    vs.SetPrefab(s_openWardrobeSlot, "", 0);
                    vs.SetHidden(s_openWardrobeSlot, false);
                    SaveVanityAppearance(local, vs);
                    PopulateWardrobeCatalogSlot(gui, s_openWardrobeSlot);
                    RefreshVanitySelectorCards();
                },
                out s_wardrobeBtnNormalBg, out s_wardrobeBtnNormalTxt);

            BuildWardrobeModeButton(s_wardrobeCatalogRoot.transform, "BtnHideSlot",
                new Vector2(94f, -60f), new Vector2(174f, 28f), tabSp, font,
                delegate ()
                {
                    Player local = Player.m_localPlayer;
                    if (local == null || s_openWardrobeSlot < 0) return;
                    local.PlayButtonSound();
                    VanityAppearanceState vs = GetVanityAppearance(local);
                    vs.SetPrefab(s_openWardrobeSlot, "", 0);
                    vs.SetHidden(s_openWardrobeSlot, true);
                    SaveVanityAppearance(local, vs);
                    PopulateWardrobeCatalogSlot(gui, s_openWardrobeSlot);
                    RefreshVanitySelectorCards();
                },
                out s_wardrobeBtnHideBg, out s_wardrobeBtnHideTxt);

            // Recessed Scroll Viewport for the Armor Collection Grid
            GameObject scrollGo = new GameObject("CatalogScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(s_wardrobeCatalogRoot.transform, false);
            RectTransform scRt = scrollGo.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0f, 0f);
            scRt.anchorMax = new Vector2(1f, 1f);
            scRt.offsetMin = new Vector2(14f, 34f);
            scRt.offsetMax = new Vector2(-14f, -84f);

            Image scBg = scrollGo.GetComponent<Image>();
            scBg.color = new Color(0f, 0f, 0f, 0.34f);
            scBg.raycastTarget = true;

            GameObject contentGo = new GameObject("GridContent", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            s_wardrobeGridContent = contentGo.GetComponent<RectTransform>();
            s_wardrobeGridContent.anchorMin = new Vector2(0f, 1f);
            s_wardrobeGridContent.anchorMax = new Vector2(1f, 1f);
            s_wardrobeGridContent.pivot = new Vector2(0.5f, 1f);
            s_wardrobeGridContent.anchoredPosition = Vector2.zero;
            s_wardrobeGridContent.sizeDelta = Vector2.zero;

            GridLayoutGroup glg = contentGo.GetComponent<GridLayoutGroup>();
            glg.padding = new RectOffset(10, 10, 10, 12);
            glg.cellSize = new Vector2(80f, 88f);
            glg.spacing = new Vector2(8f, 8f);
            glg.startCorner = GridLayoutGroup.Corner.UpperLeft;
            glg.startAxis = GridLayoutGroup.Axis.Horizontal;
            glg.childAlignment = TextAnchor.UpperCenter;
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 6;

            ContentSizeFitter csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = s_wardrobeGridContent;
            sr.viewport = scRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 34f;

            // Bottom Hint Caption
            GameObject hintGo = new GameObject("CatalogHint", typeof(RectTransform), typeof(Text), typeof(Outline));
            hintGo.transform.SetParent(s_wardrobeCatalogRoot.transform, false);
            RectTransform hRt = hintGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 0f);
            hRt.anchorMax = new Vector2(1f, 0f);
            hRt.pivot = new Vector2(0.5f, 0f);
            hRt.offsetMin = new Vector2(14f, 8f);
            hRt.offsetMax = new Vector2(-14f, 30f);
            Text hTxt = hintGo.GetComponent<Text>();
            hTxt.font = font;
            hTxt.fontSize = 11;
            hTxt.alignment = TextAnchor.MiddleCenter;
            hTxt.color = new Color(0.84f, 0.78f, 0.66f, 0.86f);
            hTxt.raycastTarget = false;
            hTxt.text = InventoryLocalization.Loc("$potf_wardrobe_hint", "Click an unlocked armor to apply its look.");
            Outline hOl = hintGo.GetComponent<Outline>();
            hOl.effectColor = new Color(0f, 0f, 0f, 0.85f);
            hOl.effectDistance = new Vector2(1f, -1f);

            s_wardrobeCatalogRoot.SetActive(false);
        }

        private static void BuildWardrobeModeButton(
            Transform parent,
            string name,
            Vector2 topCenterPos,
            Vector2 size,
            Sprite tabSprite,
            Font font,
            UnityEngine.Events.UnityAction onClick,
            out Image bgImg,
            out Text labelTxt)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = topCenterPos;
            rt.sizeDelta = size;

            bgImg = go.GetComponent<Image>();
            if (tabSprite != null)
            {
                bgImg.sprite = tabSprite;
                bgImg.type = Image.Type.Sliced;
            }
            bgImg.color = new Color(0.92f, 0.82f, 0.64f, 1.0f);

            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(1f, 0.82f, 0.34f, 0.68f);
            ol.effectDistance = new Vector2(1f, -1f);

            labelTxt = CreateFallbackText(go.transform, "Lbl", "", font, 12,
                new Color(1.0f, 0.90f, 0.52f, 1f), TextAnchor.MiddleCenter, Vector2.zero, size);
            labelTxt.fontStyle = FontStyle.Bold;
            labelTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            labelTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            labelTxt.rectTransform.anchoredPosition = Vector2.zero;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bgImg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.20f, 1.14f, 1.02f, 1f);
            cb.pressedColor = new Color(0.86f, 0.82f, 0.74f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(onClick);
        }

        private static void OpenWardrobeCatalog(InventoryGui gui, int slotType0To3)
        {
            if (gui == null || slotType0To3 < 0 || slotType0To3 > 3) return;
            CloseDetailedStatsPanel();
            EnsureWardrobeCatalogBuilt(gui);
            if (s_wardrobeCatalogRoot == null) return;

            if (Player.m_localPlayer != null)
            {
                PlayerInventorySystem.ScanInventoryForWardrobeUnlocks(Player.m_localPlayer, false);
            }

            s_openWardrobeSlot = slotType0To3;
            s_wardrobeCatalogRoot.SetActive(true);
            s_wardrobeCatalogRoot.transform.SetAsLastSibling();

            PopulateWardrobeCatalogSlot(gui, slotType0To3);
        }

        private static void PopulateWardrobeCatalogSlot(InventoryGui gui, int slotType0To3)
        {
            if (s_wardrobeGridContent == null) return;

            for (int i = s_wardrobeGridContent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(s_wardrobeGridContent.GetChild(i).gameObject);
            }

            Player local = Player.m_localPlayer;
            VanityAppearanceState vs = GetVanityAppearance(local);
            string activePrefab = vs.GetPrefab(slotType0To3);
            bool isHidden = vs.GetHidden(slotType0To3);
            bool isNormal = !isHidden && string.IsNullOrEmpty(activePrefab);

            if (s_wardrobeBtnNormalTxt != null)
            {
                s_wardrobeBtnNormalTxt.text = InventoryLocalization.Loc("$potf_wardrobe_btn_normal", "Боевой вид");
            }
            if (s_wardrobeBtnHideTxt != null)
            {
                s_wardrobeBtnHideTxt.text = InventoryLocalization.Loc("$potf_wardrobe_btn_hide", "Скрыть");
            }
            if (s_wardrobeBtnNormalBg != null)
            {
                s_wardrobeBtnNormalBg.color = isNormal
                    ? new Color(1.12f, 0.96f, 0.68f, 1.0f)
                    : new Color(0.76f, 0.70f, 0.62f, 0.96f);
            }
            if (s_wardrobeBtnHideBg != null)
            {
                s_wardrobeBtnHideBg.color = isHidden
                    ? new Color(1.08f, 0.62f, 0.52f, 1.0f)
                    : new Color(0.76f, 0.70f, 0.62f, 0.96f);
            }

            List<WardrobeCatalogEntry> entries = CollectAllArmorsForSlot(slotType0To3);
            Font font = GetValheimFont();

            int unlockedUnique = 0;
            int totalUnique = 0;
            HashSet<string> countedPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < entries.Count; i++)
            {
                WardrobeCatalogEntry entry = entries[i];
                bool unlocked = local != null && PlayerInventorySystem.IsArmorUnlockedInWardrobe(local, entry.PrefabName);
                if (countedPrefabs.Add(entry.PrefabName))
                {
                    totalUnique++;
                    if (unlocked) unlockedUnique++;
                }

                bool isSelected = !isHidden &&
                                  !string.IsNullOrEmpty(activePrefab) &&
                                  string.Equals(activePrefab, entry.PrefabName, StringComparison.OrdinalIgnoreCase) &&
                                  (slotType0To3 != 3 || vs.CapeVariant == entry.Variant);

                BuildWardrobeCatalogCell(gui, entry, slotType0To3, unlocked, isSelected, font);
            }

            string catToken = "$potf_wardrobe_cat_head";
            if (slotType0To3 == 1) catToken = "$potf_wardrobe_cat_chest";
            else if (slotType0To3 == 2) catToken = "$potf_wardrobe_cat_legs";
            else if (slotType0To3 == 3) catToken = "$potf_wardrobe_cat_cape";

            string hdr = string.Format(InventoryLocalization.Loc(catToken, "Appearance ({0}/{1})"), unlockedUnique, totalUnique);
            if (s_wardrobeHeaderTmp != null) s_wardrobeHeaderTmp.text = hdr;
            if (s_wardrobeHeaderFallback != null) s_wardrobeHeaderFallback.text = hdr;
        }

        private static List<WardrobeCatalogEntry> CollectAllArmorsForSlot(int slotType0To3)
        {
            List<WardrobeCatalogEntry> list = new List<WardrobeCatalogEntry>();
            if (ObjectDB.instance == null || ObjectDB.instance.m_items == null) return list;

            ItemDrop.ItemData.ItemType targetType = ItemDrop.ItemData.ItemType.Helmet;
            if (slotType0To3 == 1) targetType = ItemDrop.ItemData.ItemType.Chest;
            else if (slotType0To3 == 2) targetType = ItemDrop.ItemData.ItemType.Legs;
            else if (slotType0To3 == 3) targetType = ItemDrop.ItemData.ItemType.Shoulder;

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<GameObject> dbItems = ObjectDB.instance.m_items;

            for (int i = 0; i < dbItems.Count; i++)
            {
                GameObject go = dbItems[i];
                if (go == null) continue;
                string pName = go.name;
                if (string.IsNullOrEmpty(pName)) continue;

                // Exclude non-player / internal test / ragdoll prefabs
                if (pName[0] == '_' ||
                    pName.EndsWith("_old", StringComparison.OrdinalIgnoreCase) ||
                    pName.IndexOf("ragdoll", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pName.IndexOf("unarmed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pName.IndexOf("dvergerhair", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pName.IndexOf("dvergerbeard", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                ItemDrop id = go.GetComponent<ItemDrop>();
                if (id == null || id.m_itemData == null || id.m_itemData.m_shared == null) continue;
                ItemDrop.ItemData.SharedData sh = id.m_itemData.m_shared;
                if (sh.m_itemType != targetType) continue;
                if (sh.m_icons == null || sh.m_icons.Length == 0 || sh.m_icons[0] == null) continue;
                if (string.IsNullOrEmpty(sh.m_name)) continue;

                string locName = Localization.instance != null ? Localization.instance.Localize(sh.m_name) : sh.m_name;
                if (string.IsNullOrEmpty(locName) || locName[0] == '$') continue;

                int maxVariants = (slotType0To3 == 3 && sh.m_icons.Length > 1) ? Mathf.Min(sh.m_icons.Length, 6) : 1;
                for (int v = 0; v < maxVariants; v++)
                {
                    if (sh.m_icons[v] == null) continue;
                    string key = pName + "#" + v.ToString(CultureInfo.InvariantCulture);
                    if (!seen.Add(key)) continue;

                    WardrobeCatalogEntry e = new WardrobeCatalogEntry();
                    e.PrefabName = pName;
                    e.DisplayName = maxVariants > 1 ? (locName + " #" + (v + 1).ToString(CultureInfo.InvariantCulture)) : locName;
                    e.Icon = sh.m_icons[v];
                    e.Variant = v;
                    e.ArmorValue = sh.m_armor;
                    list.Add(e);
                }
            }

            list.Sort(delegate (WardrobeCatalogEntry a, WardrobeCatalogEntry b)
            {
                int cmpArmor = a.ArmorValue.CompareTo(b.ArmorValue);
                if (cmpArmor != 0) return cmpArmor;
                int cmpName = string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase);
                if (cmpName != 0) return cmpName;
                return a.Variant.CompareTo(b.Variant);
            });

            return list;
        }

        private static void BuildWardrobeCatalogCell(
            InventoryGui gui,
            WardrobeCatalogEntry entry,
            int slotType0To3,
            bool unlocked,
            bool isSelected,
            Font font)
        {
            WardrobeCatalogEntry captured = entry;
            int capturedSlot = slotType0To3;
            bool capturedUnlocked = unlocked;

            GameObject cellGo = new GameObject("ArmorCell_" + entry.PrefabName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            cellGo.transform.SetParent(s_wardrobeGridContent, false);

            Image cellBg = cellGo.GetComponent<Image>();
            if (s_cachedValheimSlotBkgSprite != null)
            {
                cellBg.sprite = s_cachedValheimSlotBkgSprite;
                cellBg.type = Image.Type.Sliced;
            }

            if (isSelected)
            {
                cellBg.color = new Color(0.46f, 0.33f, 0.14f, 1f);
            }
            else if (unlocked)
            {
                cellBg.color = new Color(0.88f, 0.84f, 0.78f, 0.96f);
            }
            else
            {
                cellBg.color = new Color(0.20f, 0.18f, 0.16f, 0.92f);
            }

            Outline ol = cellGo.GetComponent<Outline>();
            if (isSelected)
            {
                ol.effectColor = new Color(1.0f, 0.84f, 0.24f, 1.0f);
                ol.effectDistance = new Vector2(2f, -2f);
            }
            else
            {
                ol.effectColor = unlocked
                    ? new Color(0f, 0f, 0f, 0.65f)
                    : new Color(0f, 0f, 0f, 0.85f);
                ol.effectDistance = new Vector2(1f, -1f);
            }

            // Armor Sprite: Full vivid color when unlocked; solid pitch-black silhouette when locked!
            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(cellGo.transform, false);
            RectTransform icRt = icObj.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.5f, 1f);
            icRt.anchorMax = new Vector2(0.5f, 1f);
            icRt.pivot = new Vector2(0.5f, 1f);
            icRt.anchoredPosition = new Vector2(0f, -6f);
            icRt.sizeDelta = new Vector2(54f, 54f);

            Image icImg = icObj.GetComponent<Image>();
            icImg.sprite = entry.Icon;
            icImg.preserveAspect = true;
            icImg.color = unlocked ? Color.white : new Color(0.02f, 0.02f, 0.02f, 0.97f);
            icImg.raycastTarget = false;

            if (!unlocked)
            {
                GameObject lockObj = new GameObject("LockedBadge", typeof(RectTransform), typeof(Image));
                lockObj.transform.SetParent(cellGo.transform, false);
                RectTransform lRt = lockObj.GetComponent<RectTransform>();
                lRt.anchorMin = new Vector2(1f, 1f);
                lRt.anchorMax = new Vector2(1f, 1f);
                lRt.pivot = new Vector2(1f, 1f);
                lRt.anchoredPosition = new Vector2(-4f, -4f);
                lRt.sizeDelta = new Vector2(14f, 14f);
                Image lImg = lockObj.GetComponent<Image>();
                lImg.sprite = GetOrCreateRunicLockSprite();
                lImg.color = new Color(0.65f, 0.60f, 0.52f, 0.72f);
                lImg.raycastTarget = false;
            }

            string caption = unlocked
                ? ShortenLabel(entry.DisplayName, 12)
                : InventoryLocalization.Loc("$potf_wardrobe_locked_title", "???");
            Color capCol = isSelected
                ? new Color(1.0f, 0.90f, 0.46f, 1f)
                : (unlocked ? new Color(0.95f, 0.90f, 0.80f, 0.96f) : new Color(0.48f, 0.45f, 0.42f, 0.85f));

            Text capTxt = CreateFallbackText(cellGo.transform, "Caption", caption, font, 10,
                capCol, TextAnchor.MiddleCenter, new Vector2(0f, -73f), new Vector2(76f, 24f));
            capTxt.horizontalOverflow = HorizontalWrapMode.Wrap;

            Button btn = cellGo.GetComponent<Button>();
            btn.targetGraphic = cellBg;
            btn.onClick.AddListener(delegate ()
            {
                Player local = Player.m_localPlayer;
                if (local == null) return;

                if (!capturedUnlocked)
                {
                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        InventoryLocalization.Loc("$potf_wardrobe_locked_msg", "Hold this armor in your inventory once to unlock"),
                        0,
                        null);
                    return;
                }

                local.PlayButtonSound();
                VanityAppearanceState vs = GetVanityAppearance(local);
                vs.SetPrefab(capturedSlot, captured.PrefabName, captured.Variant);
                vs.SetHidden(capturedSlot, false);
                SaveVanityAppearance(local, vs);
                PopulateWardrobeCatalogSlot(gui, capturedSlot);
                RefreshVanitySelectorCards();
            });

            string tipTitle = unlocked
                ? entry.DisplayName
                : InventoryLocalization.Loc("$potf_wardrobe_locked_title", "???");
            string tipBody = unlocked
                ? InventoryLocalization.Loc("$potf_inv_tab_vanity", "Облик")
                : InventoryLocalization.Loc("$potf_wardrobe_locked_msg", "Hold this armor in your inventory once to unlock");
            AttachValheimTooltip(gui, cellGo, tipTitle, tipBody);
        }

        private static Sprite ResolveObjectDbArmorIcon(string prefabName, int variant, out string localizedName)
        {
            localizedName = prefabName ?? "";
            if (string.IsNullOrEmpty(prefabName) || ObjectDB.instance == null) return null;
            GameObject go = ObjectDB.instance.GetItemPrefab(prefabName);
            if (go == null) return null;
            ItemDrop id = go.GetComponent<ItemDrop>();
            if (id == null || id.m_itemData == null || id.m_itemData.m_shared == null) return null;
            ItemDrop.ItemData.SharedData sh = id.m_itemData.m_shared;
            localizedName = Localization.instance != null ? Localization.instance.Localize(sh.m_name) : sh.m_name;
            if (sh.m_icons == null || sh.m_icons.Length == 0) return null;
            int idx = Mathf.Clamp(variant, 0, sh.m_icons.Length - 1);
            return sh.m_icons[idx] != null ? sh.m_icons[idx] : sh.m_icons[0];
        }

        private static string ShortenLabel(string s, int maxChars)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= maxChars) return s ?? "";
            return s.Substring(0, maxChars - 1).TrimEnd() + "…";
        }

        // ====================================================================
        // 4. CLEAN VALHEIM HUD CHARACTER STATISTICS TABLE ("Статистика персонажа")
        // ====================================================================
        private static void BuildCharacterStatisticsBox(InventoryGui gui, Transform wingParent, Font font)
        {
            s_statsBoxRoot = new GameObject("CharacterStatsBox", typeof(RectTransform), typeof(Image));
            s_statsBoxRoot.transform.SetParent(wingParent, false);
            RectTransform boxRt = s_statsBoxRoot.GetComponent<RectTransform>();
            boxRt.anchorMin = new Vector2(0f, 0f);
            boxRt.anchorMax = new Vector2(1f, 1f);
            boxRt.offsetMin = new Vector2(12f, 10f);
            boxRt.offsetMax = new Vector2(-12f, -402f);

            Image boxBg = s_statsBoxRoot.GetComponent<Image>();
            boxBg.color = new Color(0f, 0f, 0f, 0.28f);
            boxBg.raycastTarget = false;

            s_statsHeaderTmp = TryCloneValheimTmp(gui, s_statsBoxRoot.transform, "StatsHeader", new Vector2(0f, -15f), new Vector2(WingWidth - 32f, 22f), 14f, TextAlignmentOptions.Center);
            if (s_statsHeaderTmp != null)
            {
                s_statsHeaderTmp.color = new Color(1.0f, 0.72f, 0.22f, 1f);
            }
            else
            {
                s_statsHeaderFallback = CreateFallbackText(s_statsBoxRoot.transform, "StatsHeader", "", font, 13,
                    new Color(1.0f, 0.72f, 0.22f, 1f), TextAnchor.MiddleCenter, new Vector2(0f, -15f), new Vector2(WingWidth - 32f, 22f));
            }

            GameObject div = new GameObject("StatsDivider", typeof(RectTransform), typeof(Image));
            div.transform.SetParent(s_statsBoxRoot.transform, false);
            RectTransform divRt = div.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0f, 1f);
            divRt.anchorMax = new Vector2(1f, 1f);
            divRt.offsetMin = new Vector2(8f, -28f);
            divRt.offsetMax = new Vector2(-8f, -27f);
            div.GetComponent<Image>().color = new Color(1f, 0.85f, 0.60f, 0.16f);
            div.GetComponent<Image>().raycastTarget = false;

            s_statsLabelsTmp = TryCloneValheimTmpStretched(gui, s_statsBoxRoot.transform, "StatsLabelsCol",
                new Vector2(8f, 32f), new Vector2(-8f, -32f), 12.1f, TextAlignmentOptions.TopLeft);
            s_statsValuesTmp = TryCloneValheimTmpStretched(gui, s_statsBoxRoot.transform, "StatsValuesCol",
                new Vector2(8f, 32f), new Vector2(-8f, -32f), 12.1f, TextAlignmentOptions.TopRight);

            if (s_statsLabelsTmp != null) s_statsLabelsTmp.lineSpacing = 4.0f;
            if (s_statsValuesTmp != null) s_statsValuesTmp.lineSpacing = 4.0f;

            if (s_statsLabelsTmp == null || s_statsValuesTmp == null)
            {
                s_statsLabelsFallback = CreateStretchedFallbackText(s_statsBoxRoot.transform, "StatsLabelsCol", font, 11, TextAnchor.UpperLeft, 32f);
                s_statsValuesFallback = CreateStretchedFallbackText(s_statsBoxRoot.transform, "StatsValuesCol", font, 11, TextAnchor.UpperRight, 32f);
            }

            // Centered Valheim "Подробнее" button at the bottom of CharacterStatsBox
            Sprite tabSp = (gui != null && gui.m_tabCraft != null && gui.m_tabCraft.GetComponent<Image>() != null)
                ? gui.m_tabCraft.GetComponent<Image>().sprite
                : null;

            GameObject btnGo = new GameObject("BtnDetailedStats", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.transform.SetParent(s_statsBoxRoot.transform, false);
            RectTransform btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.5f, 0f);
            btnRt.anchorMax = new Vector2(0.5f, 0f);
            btnRt.pivot = new Vector2(0.5f, 0f);
            btnRt.anchoredPosition = new Vector2(0f, 5f);
            btnRt.sizeDelta = new Vector2(146f, 23f);

            s_btnDetailedStatsBg = btnGo.GetComponent<Image>();
            if (tabSp != null)
            {
                s_btnDetailedStatsBg.sprite = tabSp;
                s_btnDetailedStatsBg.type = Image.Type.Sliced;
            }
            s_btnDetailedStatsBg.color = new Color(0.98f, 0.88f, 0.70f, 1.0f);
            s_btnDetailedStatsBg.raycastTarget = true;

            Outline btnOl = btnGo.GetComponent<Outline>();
            btnOl.effectColor = new Color(1.0f, 0.82f, 0.34f, 0.82f);
            btnOl.effectDistance = new Vector2(1f, -1f);

            s_btnDetailedStatsTxt = CreateFallbackText(btnGo.transform, "Lbl",
                InventoryLocalization.Loc("$potf_stats_btn_more", "Подробнее"), font, 12,
                new Color(1.0f, 0.92f, 0.56f, 1f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(146f, 23f));
            s_btnDetailedStatsTxt.fontStyle = FontStyle.Bold;
            s_btnDetailedStatsTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            s_btnDetailedStatsTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            s_btnDetailedStatsTxt.rectTransform.anchoredPosition = Vector2.zero;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = s_btnDetailedStatsBg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.22f, 1.16f, 1.04f, 1f);
            cb.pressedColor = new Color(0.84f, 0.80f, 0.72f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(delegate ()
            {
                if (Player.m_localPlayer != null) Player.m_localPlayer.PlayButtonSound();
                ToggleDetailedStatsPanel(InventoryGui.instance);
            });

            RefreshDetailedStatsButtonVisual();
        }

        private static TMP_Text TryCloneValheimTmp(InventoryGui gui, Transform parent, string name, Vector2 topCenterPos, Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            if (gui == null || gui.m_recipeDecription == null) return null;
            GameObject clone = UnityEngine.Object.Instantiate(gui.m_recipeDecription.gameObject, parent);
            clone.name = name;
            clone.SetActive(true);
            RectTransform rt = clone.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = topCenterPos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;

            TMP_Text tmp = clone.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                tmp.text = "";
                tmp.fontSize = fontSize;
                tmp.enableAutoSizing = false;
                tmp.alignment = align;
                tmp.richText = true;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Overflow;
                tmp.raycastTarget = false;
            }
            return tmp;
        }

        private static TMP_Text TryCloneValheimTmpStretched(InventoryGui gui, Transform parent, string name, Vector2 offsetMin, Vector2 offsetMax, float fontSize, TextAlignmentOptions align)
        {
            if (gui == null || gui.m_recipeDecription == null) return null;
            GameObject clone = UnityEngine.Object.Instantiate(gui.m_recipeDecription.gameObject, parent);
            clone.name = name;
            clone.SetActive(true);
            RectTransform rt = clone.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            rt.localScale = Vector3.one;

            TMP_Text tmp = clone.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                tmp.text = "";
                tmp.fontSize = fontSize;
                tmp.lineSpacing = 5.5f;
                tmp.enableAutoSizing = false;
                tmp.alignment = align;
                tmp.richText = true;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Truncate;
                tmp.raycastTarget = false;
            }
            return tmp;
        }

        private static Text CreateStretchedFallbackText(Transform parent, string name, Font font, int size, TextAnchor align, float bottomOffset = 6f)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(8f, bottomOffset);
            rt.offsetMax = new Vector2(-8f, -32f);
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.lineSpacing = 1.20f;
            t.color = Color.white;
            t.alignment = align;
            t.supportRichText = true;
            t.raycastTarget = false;
            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.85f);
            ol.effectDistance = new Vector2(1f, -1f);
            return t;
        }

        private static void RefreshCharacterStatisticsTable(Player p)
        {
            if (s_statsBoxRoot == null || p == null) return;

            bool showStats = InventorySystemConfig.EnableHeroStatsPanel == null || InventorySystemConfig.EnableHeroStatsPanel.Value;
            s_statsBoxRoot.SetActive(showStats);
            if (!showStats) return;

            string title = InventoryLocalization.Loc("$potf_stats_title", "Статистика персонажа");
            if (s_statsHeaderTmp != null) s_statsHeaderTmp.text = title;
            if (s_statsHeaderFallback != null) s_statsHeaderFallback.text = title;

            StringBuilder sbL = new StringBuilder();
            StringBuilder sbR = new StringBuilder();

            // 1) Class
            string classDisplay = InventoryLocalization.Loc("$potf_stats_noclass", "Странник");
            if (FinalModulesConfig.EnableRPClasses != null && FinalModulesConfig.EnableRPClasses.Value)
            {
                CoarstalsRPClasses.RPClassType cls = CoarstalsRPClasses.RPPlayerClassManager.GetPlayerClass(p);
                if (cls != CoarstalsRPClasses.RPClassType.None)
                {
                    string token = CoarstalsRPClasses.RPClassConfig.GetClassToken(cls);
                    classDisplay = Localization.instance != null ? Localization.instance.Localize(token) : token;
                }
            }
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_class", "Класс"),
                "<color=#FFA726>" + classDisplay + "</color>");

            // 2) Health, Stamina, Eitr
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_hp", "Здоровье"),
                string.Format("<color=#FF8A75>{0:0}</color> / {1:0}", p.GetHealth(), p.GetMaxHealth()));
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_stamina", "Выносливость"),
                string.Format("<color=#FFD56B>{0:0}</color> / {1:0}", p.GetStamina(), p.GetMaxStamina()));
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_eitr", "Эйтр"),
                string.Format("<color=#8AB8FF>{0:0}</color> / {1:0}", p.GetEitr(), p.GetMaxEitr()));

            // 3) Armor, Speed, Weight
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_armor", "Броня"),
                string.Format("<color=#FFA726>{0:0.#}</color>", p.GetBodyArmor()));

            float speedModPct = 0f;
            if (s_equipSpeedModField != null)
            {
                float[] mods = s_equipSpeedModField.GetValue(p) as float[];
                if (mods != null && mods.Length > 0) speedModPct = mods[0] * 100f;
            }
            string speedCol = speedModPct >= -0.05f ? "#FFA726" : "#FF8A65";
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_speed", "Скорость бега"),
                string.Format("<color={0}>{1:+0.#;-0.#;0}%</color>", speedCol, speedModPct));

            float curW = p.GetInventory() != null ? p.GetInventory().GetTotalWeight() : 0f;
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_weight", "Вес"),
                string.Format("<color=#FFA726>{0:0}</color> / {1:0}", curW, p.GetMaxCarryWeight()));

            // 4) Weapon Soul Enchant
            string enchantStr = "<color=#9E9688>" + InventoryLocalization.Loc("$potf_stats_no_enchant", "Нет") + "</color>";
            if (FinalModulesConfig.EnableWeaponAttributes != null && FinalModulesConfig.EnableWeaponAttributes.Value && s_rightItemField != null)
            {
                ItemDrop.ItemData rightWep = s_rightItemField.GetValue(p) as ItemDrop.ItemData;
                if (rightWep != null)
                {
                    int enchLv = WeaponAttributesMod.WeaponAttributesPlugin.GetEnchantLevel(rightWep);
                    if (enchLv > 0)
                    {
                        enchantStr = string.Format("<color=#78E0FF>Ур. {0}</color>", enchLv);
                    }
                }
            }
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_weapon_enchant", "Чары оружия"), enchantStr);

            // 5) Condition / Injuries
            string condStr = "<color=#98E698>" + InventoryLocalization.Loc("$potf_stats_no_injuries", "Здоров") + "</color>";
            SEMan seman = p.GetSEMan();
            if (seman != null)
            {
                List<StatusEffect> effects = seman.GetStatusEffects();
                if (effects != null)
                {
                    int injCount = 0;
                    string firstInj = null;
                    for (int i = 0; i < effects.Count; i++)
                    {
                        StatusEffect se = effects[i];
                        if (se != null && se.name != null && se.name.StartsWith("SE_CEO_Injury", StringComparison.OrdinalIgnoreCase))
                        {
                            injCount++;
                            if (firstInj == null)
                            {
                                firstInj = Localization.instance != null ? Localization.instance.Localize(se.m_name) : se.m_name;
                            }
                        }
                    }
                    if (injCount == 1) condStr = "<color=#FF786E>" + firstInj + "</color>";
                    else if (injCount > 1) condStr = string.Format("<color=#FF786E>{0} (+{1})</color>", firstInj, injCount - 1);
                }
            }
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_injuries", "Состояние"), condStr);

            // 6) Casino Chips & Workshop Chests
            if (DvergrCasino.CasinoModule.IsActive)
            {
                long bagChips = DvergrCasino.CasinoChipSystem.CountChipsLong(p);
                long bankChips = DvergrCasino.CasinoChipSystem.GetBankedChips(p);
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_casino", "Фишки (сумка/банк)"),
                    string.Format("<color=#FFA726>{0:N0}</color> / <color=#82D8FF>{1:N0}</color>", bagChips, bankChips));
            }

            if (WorkshopChestSystem.IsActive)
            {
                int nearCount = WorkshopChestSystem.GetNearbyContainers(p).Count;
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_chests_near", "Сундуков рядом"),
                    string.Format("<color=#FFA726>{0}</color> ({1:0}м)", nearCount, WorkshopChestSystem.SearchRadius), false);
            }

            if (s_statsLabelsTmp != null)
            {
                s_statsLabelsTmp.color = new Color(0.92f, 0.89f, 0.83f, 0.96f);
                s_statsLabelsTmp.text = sbL.ToString();
            }
            if (s_statsValuesTmp != null)
            {
                s_statsValuesTmp.color = Color.white;
                s_statsValuesTmp.text = sbR.ToString();
            }
            if (s_statsLabelsFallback != null) s_statsLabelsFallback.text = sbL.ToString();
            if (s_statsValuesFallback != null) s_statsValuesFallback.text = sbR.ToString();
        }

        private static void AppendStatRow(StringBuilder sbL, StringBuilder sbR, string label, string value, bool newline = true)
        {
            sbL.Append(label);
            sbR.Append(value);
            if (newline)
            {
                sbL.Append('\n');
                sbR.Append('\n');
            }
        }

        // ====================================================================
        // 4b. SCROLLABLE DETAILED CHARACTER STATISTICS OVERLAY
        // ====================================================================
        public static void ToggleDetailedStatsPanel(InventoryGui gui)
        {
            if (s_detailedStatsRoot != null && s_detailedStatsRoot.activeSelf)
            {
                CloseDetailedStatsPanel();
            }
            else
            {
                OpenDetailedStatsPanel(gui);
            }
        }

        public static void OpenDetailedStatsPanel(InventoryGui gui)
        {
            if (gui == null || gui.m_crafting == null) return;
            CloseWardrobeCatalog();
            EnsureDetailedStatsBuilt(gui);
            if (s_detailedStatsRoot == null) return;

            s_detailedStatsRoot.SetActive(true);
            s_detailedStatsRoot.transform.SetAsLastSibling();
            RefreshDetailedStatsButtonVisual();
            RefreshDetailedStatsPanel(Player.m_localPlayer);
        }

        public static void CloseDetailedStatsPanel()
        {
            if (s_detailedStatsRoot != null && s_detailedStatsRoot.activeSelf)
            {
                s_detailedStatsRoot.SetActive(false);
            }
            RefreshDetailedStatsButtonVisual();
        }

        private static void RefreshDetailedStatsButtonVisual()
        {
            bool isOpen = (s_detailedStatsRoot != null && s_detailedStatsRoot.activeSelf);
            if (s_btnDetailedStatsTxt != null)
            {
                s_btnDetailedStatsTxt.text = isOpen
                    ? InventoryLocalization.Loc("$potf_stats_btn_close", "Скрыть")
                    : InventoryLocalization.Loc("$potf_stats_btn_more", "Подробнее");
            }
            if (s_btnDetailedStatsBg != null)
            {
                s_btnDetailedStatsBg.color = isOpen
                    ? new Color(1.18f, 1.02f, 0.68f, 1.0f)
                    : new Color(0.98f, 0.88f, 0.70f, 1.0f);
            }
        }

        private static void EnsureDetailedStatsBuilt(InventoryGui gui)
        {
            if (s_detailedStatsRoot != null || gui == null || gui.m_crafting == null) return;

            Font font = GetValheimFont();
            Transform bkgDonor = FindCraftingBkgTransform(gui);
            Image donorImg = bkgDonor != null ? bkgDonor.GetComponent<Image>() : null;

            s_detailedStatsRoot = new GameObject("PotF_DetailedCharacterStats", typeof(RectTransform), typeof(Image));
            s_detailedStatsRoot.transform.SetParent(gui.m_crafting, false);
            RectTransform rootRt = s_detailedStatsRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0f, 0f);
            rootRt.anchorMax = new Vector2(1f, 1f);
            rootRt.offsetMin = new Vector2(4f, 6f);
            rootRt.offsetMax = new Vector2(-6f, -6f);

            Image solidBack = s_detailedStatsRoot.GetComponent<Image>();
            solidBack.color = new Color(0.09f, 0.07f, 0.05f, 0.96f);
            solidBack.raycastTarget = true;

            if (donorImg != null && donorImg.sprite != null)
            {
                GameObject woodLayer = new GameObject("ValheimHudFrame", typeof(RectTransform), typeof(Image));
                woodLayer.transform.SetParent(s_detailedStatsRoot.transform, false);
                RectTransform wlRt = woodLayer.GetComponent<RectTransform>();
                wlRt.anchorMin = Vector2.zero;
                wlRt.anchorMax = Vector2.one;
                wlRt.offsetMin = Vector2.zero;
                wlRt.offsetMax = Vector2.zero;
                Image wlImg = woodLayer.GetComponent<Image>();
                wlImg.sprite = donorImg.sprite;
                wlImg.type = donorImg.type;
                wlImg.color = donorImg.color;
                wlImg.raycastTarget = false;
            }

            s_detailedStatsHeaderTmp = TryCloneValheimTmp(gui, s_detailedStatsRoot.transform, "DetailedTitle",
                new Vector2(-14f, -24f), new Vector2(460f, 30f), 17f, TextAlignmentOptions.Center);
            if (s_detailedStatsHeaderTmp != null)
            {
                s_detailedStatsHeaderTmp.color = new Color(1.0f, 0.76f, 0.24f, 1f);
            }
            else
            {
                s_detailedStatsHeaderFallback = CreateFallbackText(s_detailedStatsRoot.transform, "DetailedTitle", "",
                    font, 15, new Color(1.0f, 0.76f, 0.24f, 1f), TextAnchor.MiddleCenter, new Vector2(-14f, -24f), new Vector2(460f, 30f));
            }

            Sprite tabSp = (gui.m_tabCraft != null && gui.m_tabCraft.GetComponent<Image>() != null)
                ? gui.m_tabCraft.GetComponent<Image>().sprite
                : null;

            GameObject closeGo = new GameObject("BtnCloseDetailedStats", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            closeGo.transform.SetParent(s_detailedStatsRoot.transform, false);
            RectTransform clRt = closeGo.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(1f, 1f);
            clRt.anchorMax = new Vector2(1f, 1f);
            clRt.pivot = new Vector2(1f, 1f);
            clRt.anchoredPosition = new Vector2(-12f, -10f);
            clRt.sizeDelta = new Vector2(30f, 28f);
            Image clImg = closeGo.GetComponent<Image>();
            if (tabSp != null)
            {
                clImg.sprite = tabSp;
                clImg.type = Image.Type.Sliced;
            }
            clImg.color = new Color(1.04f, 0.52f, 0.44f, 1.0f);
            Outline clOl = closeGo.GetComponent<Outline>();
            clOl.effectColor = new Color(1.0f, 0.76f, 0.54f, 0.72f);
            clOl.effectDistance = new Vector2(1f, -1f);
            Text clTxt = CreateFallbackText(closeGo.transform, "X", "✕", font, 14,
                new Color(1f, 0.96f, 0.88f, 1f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(30f, 28f));
            clTxt.fontStyle = FontStyle.Bold;
            clTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            clTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            clTxt.rectTransform.anchoredPosition = Vector2.zero;
            Button clBtn = closeGo.GetComponent<Button>();
            clBtn.targetGraphic = clImg;
            ColorBlock clCb = clBtn.colors;
            clCb.normalColor = Color.white;
            clCb.highlightedColor = new Color(1.20f, 1.12f, 1.04f, 1f);
            clCb.pressedColor = new Color(0.86f, 0.80f, 0.74f, 1f);
            clBtn.colors = clCb;
            clBtn.onClick.AddListener(delegate ()
            {
                if (Player.m_localPlayer != null) Player.m_localPlayer.PlayButtonSound();
                CloseDetailedStatsPanel();
            });

            // ScrollRect + RectMask2D Viewport
            GameObject scrollGo = new GameObject("DetailedScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(s_detailedStatsRoot.transform, false);
            RectTransform scRt = scrollGo.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0f, 0f);
            scRt.anchorMax = new Vector2(1f, 1f);
            scRt.offsetMin = new Vector2(14f, 14f);
            scRt.offsetMax = new Vector2(-14f, -48f);

            Image scBg = scrollGo.GetComponent<Image>();
            scBg.color = new Color(0f, 0f, 0f, 0.28f);
            scBg.raycastTarget = true;

            GameObject contentGo = new GameObject("SectionsContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            s_detailedStatsContent = contentGo.GetComponent<RectTransform>();
            s_detailedStatsContent.anchorMin = new Vector2(0f, 1f);
            s_detailedStatsContent.anchorMax = new Vector2(1f, 1f);
            s_detailedStatsContent.pivot = new Vector2(0.5f, 1f);
            s_detailedStatsContent.anchoredPosition = Vector2.zero;
            s_detailedStatsContent.sizeDelta = Vector2.zero;

            VerticalLayoutGroup vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 8, 12);
            vlg.spacing = 10f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = s_detailedStatsContent;
            sr.viewport = scRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 36f;

            for (int i = 0; i < DetailedSectionCount; i++)
            {
                s_detailedStatsSections[i] = BuildDetailedSectionCard(gui, s_detailedStatsContent, i, font);
            }

            s_detailedStatsRoot.SetActive(false);
        }

        private static DetailedSectionWidget BuildDetailedSectionCard(InventoryGui gui, Transform parent, int idx, Font font)
        {
            DetailedSectionWidget w = new DetailedSectionWidget();

            GameObject cardGo = new GameObject("DetSec_" + idx, typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(Outline));
            cardGo.transform.SetParent(parent, false);
            Image bg = cardGo.GetComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.32f);
            bg.raycastTarget = false;

            Outline ol = cardGo.GetComponent<Outline>();
            ol.effectColor = new Color(1.0f, 0.80f, 0.42f, 0.16f);
            ol.effectDistance = new Vector2(1f, -1f);

            VerticalLayoutGroup cardVlg = cardGo.GetComponent<VerticalLayoutGroup>();
            cardVlg.padding = new RectOffset(10, 10, 7, 8);
            cardVlg.spacing = 4f;
            cardVlg.childAlignment = TextAnchor.UpperLeft;
            cardVlg.childControlWidth = true;
            cardVlg.childForceExpandWidth = true;
            cardVlg.childControlHeight = true;
            cardVlg.childForceExpandHeight = false;

            // Header
            GameObject hdrGo = new GameObject("SecHeader", typeof(RectTransform), typeof(LayoutElement));
            hdrGo.transform.SetParent(cardGo.transform, false);
            LayoutElement hdrLe = hdrGo.GetComponent<LayoutElement>();
            hdrLe.preferredHeight = 20f;
            hdrLe.minHeight = 20f;

            w.HeaderTmp = TryCloneValheimTmpStretched(gui, hdrGo.transform, "HdrTmp", Vector2.zero, Vector2.zero, 14.5f, TextAlignmentOptions.Left);
            if (w.HeaderTmp != null)
            {
                w.HeaderTmp.color = new Color(1.0f, 0.76f, 0.28f, 1f);
                w.HeaderTmp.lineSpacing = 0f;
                w.HeaderTmp.overflowMode = TextOverflowModes.Overflow;
            }
            else
            {
                w.HeaderFallback = CreateStretchedFallbackText(hdrGo.transform, "HdrTxt", font, 13, TextAnchor.MiddleLeft, 0f);
                w.HeaderFallback.rectTransform.offsetMin = Vector2.zero;
                w.HeaderFallback.rectTransform.offsetMax = Vector2.zero;
                w.HeaderFallback.color = new Color(1.0f, 0.76f, 0.28f, 1f);
            }

            // 1px Divider
            GameObject divGo = new GameObject("SecDiv", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            divGo.transform.SetParent(cardGo.transform, false);
            divGo.GetComponent<Image>().color = new Color(1f, 0.85f, 0.60f, 0.18f);
            divGo.GetComponent<Image>().raycastTarget = false;
            LayoutElement divLe = divGo.GetComponent<LayoutElement>();
            divLe.preferredHeight = 1f;
            divLe.minHeight = 1f;

            // Body container hosting 2-column Labels/Values TMP texts
            GameObject bodyGo = new GameObject("SecBody", typeof(RectTransform), typeof(LayoutElement));
            bodyGo.transform.SetParent(cardGo.transform, false);
            w.BodyRt = bodyGo.GetComponent<RectTransform>();
            w.BodyLayout = bodyGo.GetComponent<LayoutElement>();
            w.BodyLayout.preferredHeight = 40f;
            w.BodyLayout.minHeight = 20f;

            w.LabelsTmp = TryCloneValheimTmpStretched(gui, bodyGo.transform, "LabelsCol", Vector2.zero, Vector2.zero, 12.8f, TextAlignmentOptions.TopLeft);
            w.ValuesTmp = TryCloneValheimTmpStretched(gui, bodyGo.transform, "ValuesCol", Vector2.zero, Vector2.zero, 12.8f, TextAlignmentOptions.TopRight);

            if (w.LabelsTmp != null && w.ValuesTmp != null)
            {
                w.LabelsTmp.lineSpacing = 5.0f;
                w.ValuesTmp.lineSpacing = 5.0f;
                w.LabelsTmp.color = new Color(0.92f, 0.89f, 0.83f, 0.96f);
                w.ValuesTmp.color = Color.white;
                w.LabelsTmp.overflowMode = TextOverflowModes.Overflow;
                w.ValuesTmp.overflowMode = TextOverflowModes.Overflow;
            }
            else
            {
                w.LabelsFallback = CreateStretchedFallbackText(bodyGo.transform, "LabelsCol", font, 12, TextAnchor.UpperLeft, 0f);
                w.ValuesFallback = CreateStretchedFallbackText(bodyGo.transform, "ValuesCol", font, 12, TextAnchor.UpperRight, 0f);
                w.LabelsFallback.rectTransform.offsetMin = Vector2.zero;
                w.LabelsFallback.rectTransform.offsetMax = Vector2.zero;
                w.ValuesFallback.rectTransform.offsetMin = Vector2.zero;
                w.ValuesFallback.rectTransform.offsetMax = Vector2.zero;
                w.LabelsFallback.lineSpacing = 1.22f;
                w.ValuesFallback.lineSpacing = 1.22f;
            }

            w.CardObj = cardGo;
            return w;
        }

        private static void ApplyDetailedSectionData(int idx, string header, StringBuilder sbL, StringBuilder sbR)
        {
            if (idx < 0 || idx >= DetailedSectionCount) return;
            DetailedSectionWidget w = s_detailedStatsSections[idx];
            if (w == null) return;

            string textL = sbL.ToString().TrimEnd('\n');
            string textR = sbR.ToString().TrimEnd('\n');

            if (w.HeaderTmp != null) w.HeaderTmp.text = header;
            if (w.HeaderFallback != null) w.HeaderFallback.text = header;

            float prefH = 24f;
            if (w.LabelsTmp != null && w.ValuesTmp != null)
            {
                w.LabelsTmp.text = textL;
                w.ValuesTmp.text = textR;
                float hL = w.LabelsTmp.GetPreferredValues(textL).y;
                float hR = w.ValuesTmp.GetPreferredValues(textR).y;
                prefH = Mathf.Max(hL, hR) + 4f;
            }
            else if (w.LabelsFallback != null && w.ValuesFallback != null)
            {
                w.LabelsFallback.text = textL;
                w.ValuesFallback.text = textR;
                int lines = 1;
                for (int i = 0; i < textL.Length; i++)
                {
                    if (textL[i] == '\n') lines++;
                }
                prefH = lines * 18.5f + 4f;
            }

            if (w.BodyLayout != null)
            {
                w.BodyLayout.preferredHeight = Mathf.Max(18f, prefH);
            }
        }

        private static void RefreshDetailedStatsPanel(Player p)
        {
            if (s_detailedStatsRoot == null || p == null) return;

            string title = InventoryLocalization.Loc("$potf_det_title", "Подробная статистика персонажа");
            if (s_detailedStatsHeaderTmp != null) s_detailedStatsHeaderTmp.text = title;
            if (s_detailedStatsHeaderFallback != null) s_detailedStatsHeaderFallback.text = title;

            StringBuilder sbL = new StringBuilder(256);
            StringBuilder sbR = new StringBuilder(256);

            SEMan seman = p.GetSEMan();
            Inventory inv = p.GetInventory();
            ItemDrop.ItemData rightWep = s_rightItemField != null ? (s_rightItemField.GetValue(p) as ItemDrop.ItemData) : null;
            ItemDrop.ItemData leftItem = s_leftItemField != null ? (s_leftItemField.GetValue(p) as ItemDrop.ItemData) : null;

            // ----------------------------------------------------------------
            // SECTION 0: Класс и развитие
            // ----------------------------------------------------------------
            sbL.Length = 0;
            sbR.Length = 0;

            CoarstalsRPClasses.RPClassType cls = CoarstalsRPClasses.RPClassType.None;
            string classDisplay = InventoryLocalization.Loc("$potf_stats_noclass", "Странник");
            bool rpEnabled = (FinalModulesConfig.EnableRPClasses != null && FinalModulesConfig.EnableRPClasses.Value);
            if (rpEnabled)
            {
                cls = CoarstalsRPClasses.RPPlayerClassManager.GetPlayerClass(p);
                if (cls != CoarstalsRPClasses.RPClassType.None)
                {
                    string token = CoarstalsRPClasses.RPClassConfig.GetClassToken(cls);
                    classDisplay = Localization.instance != null ? Localization.instance.Localize(token) : token;
                }
            }
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_class", "Класс"),
                "<color=#FFA726>" + classDisplay + "</color>");

            if (rpEnabled && cls != CoarstalsRPClasses.RPClassType.None)
            {
                int lv = CoarstalsRPClasses.RPClassProgressionManager.GetClassLevel(p);
                int maxLv = CoarstalsRPClasses.RPClassProgressionManager.MaxClassLevel;
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_evo_lv", "Уровень эволюции"),
                    string.Format("<color=#FFD56B>{0}</color> / {1}", lv, maxLv));

                string xpVal;
                if (lv >= maxLv)
                {
                    xpVal = "<color=#98E698>" + InventoryLocalization.Loc("$potf_det_xp_max", "МАКС.") + "</color>";
                }
                else
                {
                    int curXp = CoarstalsRPClasses.RPClassProgressionManager.GetCurrentXp(p);
                    int reqXp = Mathf.Max(1, CoarstalsRPClasses.RPClassProgressionManager.GetRequiredXpForNextLevel(lv));
                    float pct = Mathf.Clamp01((float)curXp / reqXp) * 100f;
                    bool waitBt = CoarstalsRPClasses.RPClassProgressionManager.IsAtXpCapWaitingForBreakthrough(p);
                    if (waitBt)
                    {
                        xpVal = string.Format("<color=#FFD56B>{0}/{1}</color> ({2})",
                            curXp, reqXp, InventoryLocalization.Loc("$potf_det_breakthrough", "Готов прорыв"));
                    }
                    else
                    {
                        xpVal = string.Format("<color=#78E0FF>{0}</color> / {1} ({2:0}%)", curXp, reqXp, pct);
                    }
                }
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_class_xp", "Опыт класса"), xpVal);

                int spentPts = CoarstalsRPClasses.RPClassEvolutionManager.GetSpentPoints(p, cls);
                int freePts = CoarstalsRPClasses.RPClassEvolutionManager.GetAvailablePoints(p, cls);
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_talents", "Таланты (изуч. / своб.)"),
                    string.Format("<color=#FFA726>{0}</color> / <color=#98E698>{1}</color>", spentPts, freePts));

                string masteryStr = BuildClassWeaponMasterySummary(p, cls);
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_mastery", "Опыт владения оружием"), masteryStr);
            }

            StatusEffect gpSe;
            float gpCd;
            p.GetGuardianPowerHUD(out gpSe, out gpCd);
            string gpVal;
            if (gpSe == null)
            {
                gpVal = "<color=#9E9688>" + InventoryLocalization.Loc("$potf_det_none", "Нет") + "</color>";
            }
            else
            {
                string gpName = Localization.instance != null ? Localization.instance.Localize(gpSe.m_name) : gpSe.m_name;
                if (gpCd > 0.5f)
                {
                    gpVal = string.Format("<color=#FFD56B>{0}</color> ({1})", gpName, FormatTimeMMSS(gpCd));
                }
                else
                {
                    gpVal = string.Format("<color=#98E698>{0}</color> ({1})", gpName, InventoryLocalization.Loc("$potf_det_ready", "Готово"));
                }
            }
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_forsaken", "Сила Падших [F]"), gpVal, false);
            ApplyDetailedSectionData(0, InventoryLocalization.Loc("$potf_det_sec_class", "Класс и развитие"), sbL, sbR);

            // ----------------------------------------------------------------
            // SECTION 1: Жизненные силы и регенерация
            // ----------------------------------------------------------------
            sbL.Length = 0;
            sbR.Length = 0;

            float hpRegenMult = 1f;
            float stamRegenMult = 1f;
            float eitrRegenMult = 1f;
            if (seman != null)
            {
                seman.ModifyHealthRegen(ref hpRegenMult);
                seman.ModifyStaminaRegen(ref stamRegenMult);
                seman.ModifyEitrRegen(ref eitrRegenMult);
            }
            float eqEitrMod = p.GetEquipmentEitrRegenModifier();
            float foodHpRegen = 0f;
            List<Player.Food> foods = p.GetFoods();
            if (foods != null)
            {
                for (int i = 0; i < foods.Count; i++)
                {
                    Player.Food f = foods[i];
                    if (f != null && f.m_time > 0f && f.m_item != null && f.m_item.m_shared != null)
                    {
                        foodHpRegen += f.m_item.m_shared.m_foodRegen;
                    }
                }
            }

            float shieldHpRegen = (WeaponAttributesMod.SacredIdolsSystem.IsShieldItem(leftItem) &&
                                   leftItem.m_quality >= WeaponAttributesMod.SacredIdolsSystem.MaxArmorForgeQuality)
                ? 10f
                : 0f;

            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_hp", "Здоровье"),
                string.Format("<color=#FF8A75>{0:0}</color> / {1:0}", p.GetHealth(), p.GetMaxHealth()));
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_regen_hp", "Реген. здоровья"),
                string.Format("<color=#FF9E8A>{0:0.#}/10с</color> ({1:0}%)", (foodHpRegen + shieldHpRegen) * hpRegenMult, hpRegenMult * 100f));
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_stamina", "Выносливость"),
                string.Format("<color=#FFD56B>{0:0}</color> / {1:0}", p.GetStamina(), p.GetMaxStamina()));
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_regen_stam", "Реген. выносл."),
                string.Format("<color={0}>{1:0}%</color>", stamRegenMult >= 1f ? "#98E698" : "#FF8A65", stamRegenMult * 100f));
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_eitr", "Эйтр"),
                string.Format("<color=#8AB8FF>{0:0}</color> / {1:0}", p.GetEitr(), p.GetMaxEitr()));
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_regen_eitr", "Реген. эйтра"),
                string.Format("<color=#8AB8FF>{0:0}%</color> (снаряж. {1:+0;-0;0}%)", eitrRegenMult * 100f, eqEitrMod * 100f));
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_adrenaline", "Адреналин"),
                string.Format("<color=#FFAB40>{0:0}</color> / {1:0}", p.GetAdrenaline(), p.GetMaxAdrenaline()));
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_comfort", "Уют"),
                string.Format("<color=#FFD56B>{0}</color>", p.GetComfortLevel()));

            int activeFoods = 0;
            StringBuilder foodNamesSb = new StringBuilder();
            string minShort = InventoryLocalization.Loc("$potf_det_min_short", "м");
            if (foods != null)
            {
                for (int i = 0; i < foods.Count; i++)
                {
                    Player.Food f = foods[i];
                    if (f == null || f.m_time <= 0f || f.m_item == null || f.m_item.m_shared == null) continue;
                    activeFoods++;
                    string fn = Localization.instance != null ? Localization.instance.Localize(f.m_item.m_shared.m_name) : f.m_item.m_shared.m_name;
                    int mins = Mathf.CeilToInt(f.m_time / 60f);
                    if (foodNamesSb.Length > 0) foodNamesSb.Append(", ");
                    foodNamesSb.Append(ShortenLabel(fn, 14)).Append(" (").Append(mins).Append(minShort).Append(")");
                }
            }
            AppendStatRow(sbL, sbR, string.Format("{0} ({1}/3)", InventoryLocalization.Loc("$potf_det_foods", "Еда"), activeFoods),
                activeFoods > 0
                    ? "<color=#EED8A8>" + foodNamesSb.ToString() + "</color>"
                    : "<color=#9E9688>" + InventoryLocalization.Loc("$potf_det_none", "Нет") + "</color>",
                false);
            ApplyDetailedSectionData(1, InventoryLocalization.Loc("$potf_det_sec_vitals", "Жизненные силы и регенерация"), sbL, sbR);

            // ----------------------------------------------------------------
            // SECTION 2: Атака и зачарование оружия
            // ----------------------------------------------------------------
            sbL.Length = 0;
            sbR.Length = 0;

            if (rightWep != null && rightWep.m_shared != null)
            {
                string wepName = Localization.instance != null ? Localization.instance.Localize(rightWep.m_shared.m_name) : rightWep.m_shared.m_name;
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_weapon", "Оружие"),
                    string.Format("<color=#FFA726>{0}</color> ★{1}", ShortenLabel(wepName, 22), rightWep.m_quality));

                float maxDur = rightWep.GetMaxDurability();
                if (rightWep.m_shared.m_useDurability && maxDur > 0f)
                {
                    float durPct = (rightWep.m_durability / maxDur) * 100f;
                    string durCol = durPct > 35f ? "#E8E2D4" : "#FF786E";
                    AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_durability", "Прочность"),
                        string.Format("<color={0}>{1:0}</color> / {2:0} ({3:0}%)", durCol, rightWep.m_durability, maxDur, durPct));
                }

                float thiefPoisonBonus = CoarstalsRPClasses.RPThiefEvolutionCombat.GetHeldWeaponThiefPoisonBonus(p, rightWep, 0);
                HitData.DamageTypes dmg = rightWep.GetDamage();
                AppendDamageRowIfPositive(sbL, sbR, InventoryLocalization.Loc("$potf_det_dmg_blunt", "Дробящий"), dmg.m_blunt, "#E8D0A8");
                AppendDamageRowIfPositive(sbL, sbR, InventoryLocalization.Loc("$potf_det_dmg_slash", "Рубящий"), dmg.m_slash, "#E8D0A8");
                AppendDamageRowIfPositive(sbL, sbR, InventoryLocalization.Loc("$potf_det_dmg_pierce", "Колющий"), dmg.m_pierce, "#E8D0A8");
                AppendDamageRowIfPositive(sbL, sbR, InventoryLocalization.Loc("$potf_det_dmg_fire", "Огонь"), dmg.m_fire, "#FF7A52");
                AppendDamageRowIfPositive(sbL, sbR, InventoryLocalization.Loc("$potf_det_dmg_frost", "Мороз"), dmg.m_frost, "#7AD8FF");
                AppendDamageRowIfPositive(sbL, sbR, InventoryLocalization.Loc("$potf_det_dmg_lightning", "Молния"), dmg.m_lightning, "#FFE066");
                if (thiefPoisonBonus > 0.05f)
                {
                    string thiefTag = WeaponAttributesMod.WeaponAttributesLocalization.Loc("$wa_thief_poison_tag");
                    AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_dmg_poison", "Яд"),
                        string.Format("<color=#82E87A>{0:0.#}</color> <color=#A8E6A0>(+{1:0.#} {2})</color>",
                            dmg.m_poison + thiefPoisonBonus, thiefPoisonBonus, thiefTag));
                }
                else
                {
                    AppendDamageRowIfPositive(sbL, sbR, InventoryLocalization.Loc("$potf_det_dmg_poison", "Яд"), dmg.m_poison, "#82E87A");
                }
                AppendDamageRowIfPositive(sbL, sbR, InventoryLocalization.Loc("$potf_det_dmg_spirit", "Дух"), dmg.m_spirit, "#C2F5FF");

                float atkSpdBonus = 0f;
                if (WeaponAttributesMod.SacredIdolsSystem.HasPlus16WeaponSpeedBonus(rightWep))
                {
                    atkSpdBonus += 0.10f;
                }
                if (CoarstalsRPClasses.RPPlayerClassManager.GetPlayerClass(p) == CoarstalsRPClasses.RPClassType.Warrior &&
                    CoarstalsRPClasses.RPClassEvolutionManager.IsRootPassiveUnlocked(p, CoarstalsRPClasses.RPClassType.Warrior) &&
                    !CoarstalsRPClasses.SE_RPClass.IsRangedSkill(rightWep.m_shared.m_skillType))
                {
                    int wStacks = CoarstalsRPClasses.SE_RPBraveHeart.GetActiveStacks();
                    if (wStacks > 0 && CoarstalsRPClasses.RPClassConfig.WarriorBloodlustAttackSpeedPerStack != null)
                    {
                        atkSpdBonus += wStacks * CoarstalsRPClasses.RPClassConfig.WarriorBloodlustAttackSpeedPerStack.Value;
                    }
                    if (CoarstalsRPClasses.RPWarriorEvolutionCombat.HasBerserkerRageActive(p)) atkSpdBonus += 0.25f;
                    if (CoarstalsRPClasses.RPWarriorEvolutionCombat.HasImmortalRageActive(p)) atkSpdBonus += 0.35f;
                }
                if (atkSpdBonus > 0.001f)
                {
                    AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_atk_speed", "Скорость атаки"),
                        string.Format("<color=#68FFA4>+{0:0.#}%</color>", atkSpdBonus * 100f));
                }
            }
            else
            {
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_weapon", "Оружие"),
                    "<color=#9E9688>" + InventoryLocalization.Loc("$potf_det_unarmed", "Без оружия") + "</color>");
            }

            string soulEnchantStr = "<color=#9E9688>" + InventoryLocalization.Loc("$potf_stats_no_enchant", "Нет") + "</color>";
            if (FinalModulesConfig.EnableWeaponAttributes != null && FinalModulesConfig.EnableWeaponAttributes.Value && rightWep != null)
            {
                int enchLv = WeaponAttributesMod.WeaponAttributesPlugin.GetEnchantLevel(rightWep);
                if (enchLv > 0)
                {
                    string bossKey = WeaponAttributesMod.WeaponAttributesPlugin.GetEnchantBossKey(rightWep);
                    string lvStr = string.Format(InventoryLocalization.Loc("$potf_det_lv_fmt", "Ур. {0}"), enchLv);
                    if (!string.IsNullOrEmpty(bossKey))
                    {
                        string bossName = LocalizeEnchantBossKey(bossKey);
                        string bossCol = WeaponAttributesMod.WeaponAttributesPlugin.GetBossEnchantColor(bossKey, null);
                        if (string.IsNullOrEmpty(bossCol)) bossCol = "#78E0FF";
                        soulEnchantStr = string.Format("<color=#78E0FF>{0}</color> (<color={1}>{2}</color>)", lvStr, bossCol, bossName);
                    }
                    else
                    {
                        soulEnchantStr = "<color=#78E0FF>" + lvStr + "</color>";
                    }
                }
            }
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_enchant", "Чары души"), soulEnchantStr);

            ItemDrop.ItemData blocker = (leftItem != null && leftItem.m_shared != null && leftItem.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield)
                ? leftItem
                : rightWep;
            if (blocker != null && blocker.m_shared != null)
            {
                float blockVal = blocker.GetBlockPower(p.GetSkillFactor(Skills.SkillType.Blocking));
                float parryMult = blocker.m_shared.m_timedBlockBonus;
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_block", "Блок / Парир."),
                    string.Format("<color=#FFD56B>{0:0.#}</color> / <color=#82D8FF>×{1:0.#}</color>", blockVal, parryMult));
            }
            if (rightWep != null && rightWep.m_shared != null)
            {
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_knockback", "Отбрас. / В спину"),
                    string.Format("<color=#E8E2D4>{0:0}</color> / <color=#FFA726>×{1:0.#}</color>",
                        rightWep.m_shared.m_attackForce, rightWep.m_shared.m_backstabBonus));
            }
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_atk_blk_stam", "Выносл. атаки / блока"),
                string.Format("{0} / {1}", FormatSignedPct(p.GetEquipmentAttackStaminaModifier(), true), FormatSignedPct(p.GetEquipmentBlockStaminaModifier(), true)),
                false);
            ApplyDetailedSectionData(2, InventoryLocalization.Loc("$potf_det_sec_offense", "Атака и зачарование оружия"), sbL, sbR);

            // ----------------------------------------------------------------
            // SECTION 3: Защита, сопротивления и подвижность
            // ----------------------------------------------------------------
            sbL.Length = 0;
            sbR.Length = 0;

            float headA = GetEquippedArmorAtSlot(inv, PlayerInventorySystem.SlotHelmet);
            float chestA = GetEquippedArmorAtSlot(inv, PlayerInventorySystem.SlotChest);
            float legsA = GetEquippedArmorAtSlot(inv, PlayerInventorySystem.SlotLegs);
            float capeA = GetEquippedArmorAtSlot(inv, PlayerInventorySystem.SlotCape);

            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_armor", "Броня"),
                string.Format("<color=#FFA726>{0:0.#}</color>", p.GetBodyArmor()));
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_armor_slots", "Броня (Ш/Н/П/Пл)"),
                string.Format("{0:0} / {1:0} / {2:0} / {3:0}", headA, chestA, legsA, capeA));

            bool anySpecialRes = false;
            HitData.DamageType[] checkTypes = new HitData.DamageType[8]
            {
                HitData.DamageType.Blunt,
                HitData.DamageType.Slash,
                HitData.DamageType.Pierce,
                HitData.DamageType.Fire,
                HitData.DamageType.Frost,
                HitData.DamageType.Lightning,
                HitData.DamageType.Poison,
                HitData.DamageType.Spirit
            };
            for (int i = 0; i < checkTypes.Length; i++)
            {
                HitData.DamageModifier dm = HitData.DamageModifier.Normal;
                if (s_getDamageModifierMethod != null)
                {
                    object res = s_getDamageModifierMethod.Invoke(p, new object[] { checkTypes[i] });
                    if (res is HitData.DamageModifier) dm = (HitData.DamageModifier)res;
                }
                if (dm == HitData.DamageModifier.Normal) continue;
                anySpecialRes = true;
                AppendStatRow(sbL, sbR, LocalizeDamageType(checkTypes[i]), FormatDamageModifier(dm));
            }
            if (!anySpecialRes)
            {
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_resist", "Сопротивления"),
                    "<color=#9E9688>" + InventoryLocalization.Loc("$potf_det_resist_base", "Базовые (100%)") + "</color>");
            }

            float speedModPct = 0f;
            if (s_equipSpeedModField != null)
            {
                float[] mods = s_equipSpeedModField.GetValue(p) as float[];
                if (mods != null && mods.Length > 0) speedModPct = mods[0] * 100f;
            }
            else
            {
                speedModPct = p.GetEquipmentMovementModifier() * 100f;
            }
            string spCol = speedModPct >= -0.05f ? "#98E698" : "#FF8A65";
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_speed", "Скорость бега"),
                string.Format("<color={0}>{1:+0.#;-0.#;0}%</color>", spCol, speedModPct));

            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_stam_move", "Бег / Прыжок / Перекат"),
                string.Format("{0} / {1} / {2}",
                    FormatSignedPct(p.GetEquipmentRunStaminaModifier(), true),
                    FormatSignedPct(p.GetEquipmentJumpStaminaModifier(), true),
                    FormatSignedPct(p.GetEquipmentDodgeStaminaModifier(), true)));
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_stam_misc", "Плавание / Скрытн. / Жар"),
                string.Format("{0} / {1} / {2}",
                    FormatSignedPct(p.GetEquipmentSwimStaminaModifier(), true),
                    FormatSignedPct(p.GetEquipmentSneakStaminaModifier(), true),
                    FormatSignedPct(p.GetEquipmentHeatResistanceModifier(), false)));

            float curW = inv != null ? inv.GetTotalWeight() : 0f;
            float maxW = Mathf.Max(1f, p.GetMaxCarryWeight());
            float wPct = (curW / maxW) * 100f;
            string wCol = wPct >= 99.5f ? "#FF786E" : "#FFA726";
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_weight", "Вес"),
                string.Format("<color={0}>{1:0}</color> / {2:0} ({3:0}%)", wCol, curW, maxW, wPct));

            string condStr = "<color=#98E698>" + InventoryLocalization.Loc("$potf_stats_no_injuries", "Здоров") + "</color>";
            int effCount = 0;
            StringBuilder effNamesSb = new StringBuilder();
            if (seman != null)
            {
                List<StatusEffect> effects = seman.GetStatusEffects();
                if (effects != null)
                {
                    int injCount = 0;
                    string firstInj = null;
                    for (int i = 0; i < effects.Count; i++)
                    {
                        StatusEffect se = effects[i];
                        if (se == null) continue;
                        effCount++;
                        string seLoc = Localization.instance != null ? Localization.instance.Localize(se.m_name) : se.m_name;
                        if (se.name != null && se.name.StartsWith("SE_CEO_Injury", StringComparison.OrdinalIgnoreCase))
                        {
                            injCount++;
                            if (firstInj == null) firstInj = seLoc;
                        }
                        else if (effNamesSb.Length < 44 && !string.IsNullOrEmpty(seLoc))
                        {
                            if (effNamesSb.Length > 0) effNamesSb.Append(", ");
                            effNamesSb.Append(ShortenLabel(seLoc, 14));
                        }
                    }
                    if (injCount == 1) condStr = "<color=#FF786E>" + firstInj + "</color>";
                    else if (injCount > 1) condStr = string.Format("<color=#FF786E>{0} (+{1})</color>", firstInj, injCount - 1);
                }
            }
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_injuries", "Состояние"), condStr);
            string effSummary = effCount > 0
                ? string.Format("<color=#82D8FF>{0}</color>{1}", effCount, effNamesSb.Length > 0 ? (" (" + effNamesSb.ToString() + ")") : "")
                : "<color=#9E9688>0</color>";
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_effects", "Эффекты"), effSummary, false);
            ApplyDetailedSectionData(3, InventoryLocalization.Loc("$potf_det_sec_defense", "Защита, сопротивления и подвижность"), sbL, sbR);

            // ----------------------------------------------------------------
            // SECTION 4: Мир, хозяйство и экономика
            // ----------------------------------------------------------------
            sbL.Length = 0;
            sbR.Length = 0;

            int curDay = EnvMan.instance != null ? EnvMan.instance.GetDay() : 0;
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_day", "День мира"),
                string.Format("<color=#FFD56B>{0}</color>", curDay));

            int coins = inv != null ? inv.CountItems("$item_coins") : 0;
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_coins", "Золото"),
                string.Format("<color=#FFD56B>{0:N0}</color>", coins));

            if (DvergrCasino.CasinoModule.IsActive)
            {
                long bagChips = DvergrCasino.CasinoChipSystem.CountChipsLong(p);
                long bankChips = DvergrCasino.CasinoChipSystem.GetBankedChips(p);
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_casino", "Фишки (сумка/банк)"),
                    string.Format("<color=#FFA726>{0:N0}</color> / <color=#82D8FF>{1:N0}</color>", bagChips, bankChips));
            }

            if (WorkshopChestSystem.IsActive)
            {
                int nearCount = WorkshopChestSystem.GetNearbyContainers(p).Count;
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_stats_chests_near", "Сундуков рядом"),
                    string.Format("<color=#FFA726>{0}</color> ({1:0}м)", nearCount, WorkshopChestSystem.SearchRadius));
            }

            int unlockedLooks = CountUniqueUnlockedWardrobeLooks(p);
            AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_wardrobe", "Открыто обликов"),
                string.Format("<color=#98E698>{0}</color>", unlockedLooks), false);
            ApplyDetailedSectionData(4, InventoryLocalization.Loc("$potf_det_sec_world", "Мир, хозяйство и экономика"), sbL, sbR);

            // ----------------------------------------------------------------
            // SECTION 5: Летопись подвигов (PlayerProfile.GetStat)
            // ----------------------------------------------------------------
            sbL.Length = 0;
            sbR.Length = 0;

            PlayerProfile prof = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
            if (prof != null)
            {
                DifficultyRequirement dr = (DifficultyRequirement)0;
                int kills = Mathf.RoundToInt(prof.GetStat(PlayerStatType.EnemyKills, dr));
                int bosses = Mathf.RoundToInt(prof.GetStat(PlayerStatType.BossKills, dr));
                int deaths = Mathf.RoundToInt(prof.GetStat(PlayerStatType.Deaths, dr));
                int streak = Mathf.RoundToInt(prof.GetStat(PlayerStatType.ConsecutiveDaysSurvived, dr));
                int streakMax = Mathf.RoundToInt(prof.GetStat(PlayerStatType.ConsecutiveDaysSurvivedMax, dr));
                float distKm = prof.GetStat(PlayerStatType.DistanceTraveled, dr) / 1000f;
                float sailKm = prof.GetStat(PlayerStatType.DistanceSail, dr) / 1000f;
                int crafts = Mathf.RoundToInt(prof.GetStat(PlayerStatType.Crafts, dr));
                int builds = Mathf.RoundToInt(prof.GetStat(PlayerStatType.Builds, dr));
                int trees = Mathf.RoundToInt(prof.GetStat(PlayerStatType.Tree, dr));
                int mines = Mathf.RoundToInt(prof.GetStat(PlayerStatType.Mines, dr));

                string kmStr = InventoryLocalization.Loc("$potf_det_km", "км");
                string dStr = InventoryLocalization.Loc("$potf_det_days_short", "дн.");

                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_kills", "Враги / Боссы убито"),
                    string.Format("<color=#FF9E8A>{0:N0}</color> / <color=#FFD56B>{1:N0}</color>", kills, bosses));
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_deaths_streak", "Смерти / Серия (макс.)"),
                    string.Format("<color=#FF786E>{0:N0}</color> / <color=#98E698>{1}{2}</color> ({3}{2})", deaths, streak, dStr, streakMax));
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_distance", "Путь (всего / море)"),
                    string.Format("<color=#82D8FF>{0:0.1} {1}</color> / {2:0.1} {1}", distKm, kmStr, sailKm));
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_craft_build", "Создано / Построено"),
                    string.Format("<color=#FFA726>{0:N0}</color> / {1:N0}", crafts, builds));
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_gather", "Деревья / Руда"),
                    string.Format("<color=#98E698>{0:N0}</color> / <color=#D8C8B0>{1:N0}</color>", trees, mines), false);
            }
            else
            {
                AppendStatRow(sbL, sbR, InventoryLocalization.Loc("$potf_det_kills", "Враги / Боссы убито"), "0 / 0", false);
            }
            ApplyDetailedSectionData(5, InventoryLocalization.Loc("$potf_det_sec_chronicle", "Летопись подвигов"), sbL, sbR);
        }

        private static string BuildClassWeaponMasterySummary(Player p, CoarstalsRPClasses.RPClassType cls)
        {
            float bonusPct = CoarstalsRPClasses.RPClassConfig.BranchWeaponMasteryXPBonus != null
                ? Mathf.Max(0f, CoarstalsRPClasses.RPClassConfig.BranchWeaponMasteryXPBonus.Value) * 100f
                : 100f;

            if (cls == CoarstalsRPClasses.RPClassType.Beggar)
            {
                if (CoarstalsRPClasses.RPClassEvolutionManager.HasBeggarNode(p, CoarstalsRPClasses.RPClassEvolutionManager.NodeA3))
                {
                    return string.Format("<color=#98E698>+{0:0}%</color> ({1})",
                        bonusPct, InventoryLocalization.Loc("$potf_det_mast_beggar_ok", "Пробуждено (всё)"));
                }
                float penPct = CoarstalsRPClasses.RPClassConfig.BeggarSkillXPPenalty != null
                    ? CoarstalsRPClasses.RPClassConfig.BeggarSkillXPPenalty.Value * 100f
                    : 75f;
                return string.Format("<color=#FF786E>-{0:0}%</color> ({1})",
                    penPct, InventoryLocalization.Loc("$potf_det_mast_beggar_bad", "Бездарность"));
            }

            bool hasA = false;
            bool hasB = false;
            string desc = "";

            switch (cls)
            {
                case CoarstalsRPClasses.RPClassType.Warrior:
                    hasA = CoarstalsRPClasses.RPClassEvolutionManager.HasWarriorNode(p, CoarstalsRPClasses.RPClassEvolutionManager.NodeA1);
                    hasB = CoarstalsRPClasses.RPClassEvolutionManager.HasWarriorNode(p, CoarstalsRPClasses.RPClassEvolutionManager.NodeB1);
                    desc = InventoryLocalization.Loc("$potf_det_mast_warrior", "Ближний бой");
                    break;
                case CoarstalsRPClasses.RPClassType.Knight:
                    hasA = CoarstalsRPClasses.RPClassEvolutionManager.HasKnightNode(p, CoarstalsRPClasses.RPClassEvolutionManager.NodeA1);
                    hasB = CoarstalsRPClasses.RPClassEvolutionManager.HasKnightNode(p, CoarstalsRPClasses.RPClassEvolutionManager.NodeB1);
                    desc = InventoryLocalization.Loc("$potf_det_mast_knight", "Блок / Булавы / Мечи / Топоры");
                    break;
                case CoarstalsRPClasses.RPClassType.Thief:
                    hasA = CoarstalsRPClasses.RPClassEvolutionManager.HasThiefNode(p, CoarstalsRPClasses.RPClassEvolutionManager.NodeA1);
                    hasB = CoarstalsRPClasses.RPClassEvolutionManager.HasThiefNode(p, CoarstalsRPClasses.RPClassEvolutionManager.NodeB1);
                    desc = InventoryLocalization.Loc("$potf_det_mast_thief", "Ножи / Кулаки / Скрытн.");
                    break;
                case CoarstalsRPClasses.RPClassType.Hunter:
                    hasA = CoarstalsRPClasses.RPClassEvolutionManager.HasHunterNode(p, CoarstalsRPClasses.RPClassEvolutionManager.NodeA1);
                    hasB = CoarstalsRPClasses.RPClassEvolutionManager.HasHunterNode(p, CoarstalsRPClasses.RPClassEvolutionManager.NodeB1);
                    if (hasA && hasB) desc = InventoryLocalization.Loc("$potf_det_mast_hunter_ab", "Лук / Арбалет / Копьё");
                    else if (hasB) desc = InventoryLocalization.Loc("$potf_det_mast_hunter_b", "Копьё / Алебарда");
                    else desc = InventoryLocalization.Loc("$potf_det_mast_hunter_a", "Лук / Арбалет");
                    break;
                case CoarstalsRPClasses.RPClassType.Sorcerer:
                    hasA = CoarstalsRPClasses.RPClassEvolutionManager.HasSorcererNode(p, CoarstalsRPClasses.RPClassEvolutionManager.NodeA1);
                    hasB = CoarstalsRPClasses.RPClassEvolutionManager.HasSorcererNode(p, CoarstalsRPClasses.RPClassEvolutionManager.NodeB1);
                    desc = InventoryLocalization.Loc("$potf_det_mast_sorcerer", "Стихии / Магия крови");
                    break;
            }

            if (hasA || hasB)
            {
                return string.Format("<color=#98E698>+{0:0}%</color> ({1})", bonusPct, desc);
            }
            return "<color=#9E9688>" + InventoryLocalization.Loc("$potf_det_mast_locked", "Нужна ветка A1/B1") + "</color>";
        }

        private static float GetEquippedArmorAtSlot(Inventory inv, int specialSlotIdx)
        {
            if (inv == null) return 0f;
            Vector2i pos = PlayerInventorySystem.GetSpecialSlotGridPos(specialSlotIdx);
            ItemDrop.ItemData it = inv.GetItemAt(pos.x, pos.y);
            if (it == null || !it.m_equipped) return 0f;
            return it.GetArmor();
        }

        private static int CountUniqueUnlockedWardrobeLooks(Player p)
        {
            if (p == null || p.m_customData == null) return 0;
            string raw;
            if (!p.m_customData.TryGetValue(PlayerInventorySystem.CustomDataUnlockedWardrobe, out raw) || string.IsNullOrEmpty(raw))
            {
                return 0;
            }
            HashSet<string> unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] parts = raw.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string trimmed = parts[i].Trim();
                if (!string.IsNullOrEmpty(trimmed)) unique.Add(trimmed);
            }
            return unique.Count;
        }

        private static void AppendDamageRowIfPositive(StringBuilder sbL, StringBuilder sbR, string label, float val, string colorHex)
        {
            if (val <= 0.05f) return;
            AppendStatRow(sbL, sbR, label, string.Format("<color={0}>{1:0.#}</color>", colorHex, val));
        }

        private static string FormatSignedPct(float frac, bool lowerIsBetter)
        {
            float pct = frac * 100f;
            if (Mathf.Abs(pct) < 0.05f) return "<color=#CFC9BC>0%</color>";
            bool good = lowerIsBetter ? (pct < 0f) : (pct > 0f);
            string col = good ? "#98E698" : "#FF8A65";
            return string.Format("<color={0}>{1:+0;-0;0}%</color>", col, pct);
        }

        private static string FormatTimeMMSS(float seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
            int mins = total / 60;
            int secs = total % 60;
            return string.Format("{0:00}:{1:00}", mins, secs);
        }

        private static string LocalizeDamageType(HitData.DamageType dt)
        {
            switch (dt)
            {
                case HitData.DamageType.Blunt: return InventoryLocalization.Loc("$potf_det_dmg_blunt", "Дробящий");
                case HitData.DamageType.Slash: return InventoryLocalization.Loc("$potf_det_dmg_slash", "Рубящий");
                case HitData.DamageType.Pierce: return InventoryLocalization.Loc("$potf_det_dmg_pierce", "Колющий");
                case HitData.DamageType.Fire: return InventoryLocalization.Loc("$potf_det_dmg_fire", "Огонь");
                case HitData.DamageType.Frost: return InventoryLocalization.Loc("$potf_det_dmg_frost", "Мороз");
                case HitData.DamageType.Lightning: return InventoryLocalization.Loc("$potf_det_dmg_lightning", "Молния");
                case HitData.DamageType.Poison: return InventoryLocalization.Loc("$potf_det_dmg_poison", "Яд");
                case HitData.DamageType.Spirit: return InventoryLocalization.Loc("$potf_det_dmg_spirit", "Дух");
                default: return dt.ToString();
            }
        }

        private static string FormatDamageModifier(HitData.DamageModifier dm)
        {
            switch (dm)
            {
                case HitData.DamageModifier.Resistant: return "<color=#98E698>" + InventoryLocalization.Loc("$potf_det_mod_res", "Сопр.") + " (50%)</color>";
                case HitData.DamageModifier.VeryResistant: return "<color=#66F08A>" + InventoryLocalization.Loc("$potf_det_mod_vres", "С.Сопр.") + " (25%)</color>";
                case HitData.DamageModifier.SlightlyResistant: return "<color=#B5E8B5>" + InventoryLocalization.Loc("$potf_det_mod_sres", "Сл.Сопр.") + " (75%)</color>";
                case HitData.DamageModifier.Immune: return "<color=#78E0FF>" + InventoryLocalization.Loc("$potf_det_mod_imm", "Иммун.") + " (0%)</color>";
                case HitData.DamageModifier.Ignore: return "<color=#9E9688>" + InventoryLocalization.Loc("$potf_det_mod_ign", "Игнор") + " (0%)</color>";
                case HitData.DamageModifier.Weak: return "<color=#FF786E>" + InventoryLocalization.Loc("$potf_det_mod_weak", "Уязв.") + " (150%)</color>";
                case HitData.DamageModifier.VeryWeak: return "<color=#FF5248>" + InventoryLocalization.Loc("$potf_det_mod_vweak", "С.Уязв.") + " (200%)</color>";
                case HitData.DamageModifier.SlightlyWeak: return "<color=#FFAA80>" + InventoryLocalization.Loc("$potf_det_mod_sweak", "Сл.Уязв.") + " (125%)</color>";
                default: return "100%";
            }
        }

        private static string LocalizeEnchantBossKey(string bossKey)
        {
            string k = bossKey.Trim().ToLowerInvariant();
            switch (k)
            {
                case "eikthyr": return InventoryLocalization.Loc("$potf_det_boss_eikthyr", "Эйктюр");
                case "elder": return InventoryLocalization.Loc("$potf_det_boss_elder", "Древний");
                case "bonemass": return InventoryLocalization.Loc("$potf_det_boss_bonemass", "Масса костей");
                case "moder": return InventoryLocalization.Loc("$potf_det_boss_moder", "Модер");
                case "yagluth": return InventoryLocalization.Loc("$potf_det_boss_yagluth", "Яглут");
                case "queen": return InventoryLocalization.Loc("$potf_det_boss_queen", "Королева");
                case "fader": return InventoryLocalization.Loc("$potf_det_boss_fader", "Фейдер");
                default: return bossKey;
            }
        }

        // ====================================================================
        // 5. GRID OVERLAYS: 12 Dedicated Slots (2x6), Vanity Mode & Runic Locks
        // ====================================================================
        public static void RefreshGridOverlays(InventoryGrid grid)
        {
            if (!PlayerInventorySystem.IsActive || grid == null || InventoryGui.instance == null) return;
            if (grid != InventoryGui.instance.m_playerGrid) return;

            SyncPlayerPanelBagSize(InventoryGui.instance, false);
            EnsureUnifiedCraftingWing(InventoryGui.instance);

            List<InventoryElement> elements = s_gridElementsField != null
                ? s_gridElementsField.GetValue(grid) as List<InventoryElement>
                : null;
            if (elements == null || elements.Count == 0) return;

            Player local = Player.m_localPlayer;
            int bagRows = PlayerInventorySystem.GetBagRowCount(local); // Dynamic 4..9 Haldor bag rows!
            int width = PlayerInventorySystem.BagWidth;                 // 8
            int mainBagCellCount = bagRows * width;

            if (grid.m_gridRoot != null)
            {
                float targetGridH = bagRows * grid.m_elementSpace;
                if (Mathf.Abs(grid.m_gridRoot.sizeDelta.y - targetGridH) > 0.5f)
                {
                    grid.m_gridRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, targetGridH);
                }
                if (Mathf.Abs(grid.m_gridRoot.anchoredPosition.y) > 0.5f)
                {
                    grid.m_gridRoot.anchoredPosition = new Vector2(grid.m_gridRoot.anchoredPosition.x, 0f);
                }
            }

            Vector2 cellSize = new Vector2(64f, 64f);
            RectTransform refRt = elements[0] != null ? elements[0].transform as RectTransform : null;
            if (refRt != null && refRt.rect.width > 16f && refRt.rect.height > 16f)
            {
                cellSize = new Vector2(refRt.rect.width, refRt.rect.height);
            }

            Inventory inv = local != null ? local.GetInventory() : null;

            // Mount all 12 dedicated slots (0..5 Left Column, 6..11 Right Column -> flat mainBagCellCount + 0..11)
            for (int spIdx = 0; spIdx < TotalDedicatedSlots; spIdx++)
            {
                int elemIdx = mainBagCellCount + spIdx;
                bool coveredByVanitySelector = s_isVanityTabActive && (spIdx >= 0 && spIdx < 4);

                if (coveredByVanitySelector)
                {
                    if (elemIdx >= 0 && elemIdx < elements.Count && elements[elemIdx] != null && elements[elemIdx].gameObject.activeSelf)
                    {
                        elements[elemIdx].gameObject.SetActive(false);
                    }
                    if (s_columnWatermarks[spIdx] != null && s_columnWatermarks[spIdx].activeSelf)
                    {
                        s_columnWatermarks[spIdx].SetActive(false);
                    }
                }
                else
                {
                    MountAndSyncSpecialElement(elements, elemIdx, s_columnMounts[spIdx], s_columnWatermarks[spIdx], inv, spIdx, bagRows, cellSize);
                }
            }

            if (s_isVanityTabActive)
            {
                RefreshVanitySelectorCards();
            }

            // Hide the 4 unused padding cells on row 5 (flat 44..47)
            int padStart = mainBagCellCount + PlayerInventorySystem.TotalSpecialSlotCount;
            for (int pIdx = padStart; pIdx < elements.Count; pIdx++)
            {
                if (elements[pIdx] != null && elements[pIdx].gameObject.activeSelf)
                {
                    elements[pIdx].gameObject.SetActive(false);
                }
            }

            // Golden Runic Lock badges on original 8x4 main-bag cells (indices 0..31)
            int maxBagIdx = Mathf.Min(mainBagCellCount, elements.Count);
            for (int idx = 0; idx < maxBagIdx; idx++)
            {
                InventoryElement el = elements[idx];
                if (el == null) continue;

                int x = idx % width;
                int y = idx / width;
                bool locked = local != null && PlayerInventorySystem.IsSlotLocked(local, new Vector2i(x, y));

                Transform badgeTr = el.transform.Find("PotF_RunicLockBadge");
                if (locked)
                {
                    if (badgeTr == null)
                    {
                        GameObject bObj = new GameObject("PotF_RunicLockBadge", typeof(RectTransform), typeof(Image));
                        bObj.transform.SetParent(el.transform, false);
                        bObj.transform.SetAsLastSibling();
                        RectTransform bRt = bObj.GetComponent<RectTransform>();
                        bRt.anchorMin = new Vector2(1f, 1f);
                        bRt.anchorMax = new Vector2(1f, 1f);
                        bRt.pivot = new Vector2(1f, 1f);
                        bRt.anchoredPosition = new Vector2(-2f, -2f);
                        bRt.sizeDelta = new Vector2(15f, 15f);
                        Image bImg = bObj.GetComponent<Image>();
                        bImg.sprite = GetOrCreateRunicLockSprite();
                        bImg.raycastTarget = false;
                    }
                    else
                    {
                        badgeTr.gameObject.SetActive(true);
                        badgeTr.SetAsLastSibling();
                    }
                }
                else if (badgeTr != null)
                {
                    badgeTr.gameObject.SetActive(false);
                }
            }
        }

        private static void MountAndSyncSpecialElement(
            List<InventoryElement> elements,
            int elemIdx,
            RectTransform mount,
            GameObject watermarkObj,
            Inventory inv,
            int specialIdx,
            int bagRows,
            Vector2 cellSize)
        {
            if (elemIdx < 0 || elemIdx >= elements.Count || mount == null) return;
            InventoryElement el = elements[elemIdx];
            if (el == null) return;

            if (!el.gameObject.activeSelf)
            {
                el.gameObject.SetActive(true);
            }

            RectTransform elRt = el.transform as RectTransform;
            if (elRt != null)
            {
                if (elRt.parent != mount)
                {
                    elRt.SetParent(mount, false);
                }
                elRt.anchorMin = new Vector2(0.5f, 0.5f);
                elRt.anchorMax = new Vector2(0.5f, 0.5f);
                elRt.pivot = new Vector2(0.5f, 0.5f);
                elRt.sizeDelta = cellSize;
                elRt.anchoredPosition = Vector2.zero;
                float scale = SlotDisplaySize / Mathf.Max(32f, cellSize.x);
                elRt.localScale = new Vector3(scale, scale, 1f);
            }

            if (watermarkObj != null)
            {
                Vector2i cellPos = PlayerInventorySystem.GetSpecialSlotGridPos(specialIdx, bagRows);
                ItemDrop.ItemData itemInCell = inv != null ? inv.GetItemAt(cellPos.x, cellPos.y) : null;
                bool isEmpty = (itemInCell == null && !el.m_used);
                if (watermarkObj.activeSelf != isEmpty)
                {
                    watermarkObj.SetActive(isEmpty);
                }
            }
        }

        // ====================================================================
        // 6. WARDROBE VANITY PERSISTENCE & VisEquipment APPLICATION
        // ====================================================================
        private static VanityAppearanceState GetVanityAppearance(Player p)
        {
            if (p == null) return default(VanityAppearanceState);
            if (s_vanityLoaded && s_vanityOwner == p) return s_cachedVanity;

            s_vanityOwner = p;
            s_vanityLoaded = true;
            s_cachedVanity = default(VanityAppearanceState);

            if (p.m_customData == null) return s_cachedVanity;
            string raw;
            if (!p.m_customData.TryGetValue(PlayerInventorySystem.CustomDataVanity, out raw) || string.IsNullOrEmpty(raw))
            {
                return s_cachedVanity;
            }

            string[] parts = raw.Split('|');
            if (parts.Length >= 7)
            {
                s_cachedVanity.HelmetPrefab = parts[0] ?? "";
                s_cachedVanity.ChestPrefab = parts[1] ?? "";
                s_cachedVanity.LegsPrefab = parts[2] ?? "";
                s_cachedVanity.CapePrefab = parts[3] ?? "";
                int cv;
                s_cachedVanity.CapeVariant = int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out cv) ? cv : 0;
                s_cachedVanity.HideHelmet = (parts[5] == "1");
                s_cachedVanity.HideCape = (parts[6] == "1");
                if (parts.Length >= 9)
                {
                    s_cachedVanity.HideChest = (parts[7] == "1");
                    s_cachedVanity.HideLegs = (parts[8] == "1");
                }
            }
            return s_cachedVanity;
        }

        private static void SaveVanityAppearance(Player p, VanityAppearanceState vs)
        {
            if (p == null) return;
            if (p.m_customData == null) p.m_customData = new Dictionary<string, string>();

            s_vanityOwner = p;
            s_cachedVanity = vs;
            s_vanityLoaded = true;

            p.m_customData[PlayerInventorySystem.CustomDataVanity] = string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}",
                vs.HelmetPrefab ?? "",
                vs.ChestPrefab ?? "",
                vs.LegsPrefab ?? "",
                vs.CapePrefab ?? "",
                vs.CapeVariant,
                vs.HideHelmet ? "1" : "0",
                vs.HideCape ? "1" : "0",
                vs.HideChest ? "1" : "0",
                vs.HideLegs ? "1" : "0");

            ForceRefreshPlayerVisuals(p);
        }

        public static void ForceRefreshPlayerVisuals(Player p)
        {
            if (p == null) return;
            VisEquipment vis = p.GetComponent<VisEquipment>();
            MethodInfo setupVis = AccessTools.Method(typeof(Player), "SetupVisEquipment", new Type[] { typeof(VisEquipment), typeof(bool) });
            if (vis != null && setupVis != null)
            {
                setupVis.Invoke(p, new object[] { vis, false });
            }
        }

        internal static void ApplyVanityToVisEquipment(Player player, VisEquipment visEq)
        {
            if (!PlayerInventorySystem.IsActive || player == null || visEq == null) return;
            if (player != Player.m_localPlayer && ZNet.instance != null) return;
            if (InventorySystemConfig.EnableVanityIllusion != null && !InventorySystemConfig.EnableVanityIllusion.Value) return;

            VanityAppearanceState vs = GetVanityAppearance(player);

            if (vs.HideHelmet)
            {
                visEq.SetHelmetItem(0);
            }
            else if (!string.IsNullOrEmpty(vs.HelmetPrefab) && PlayerInventorySystem.IsArmorUnlockedInWardrobe(player, vs.HelmetPrefab))
            {
                visEq.SetHelmetItem(StringExtensionMethods.GetStableHashCode(vs.HelmetPrefab));
            }

            if (vs.HideChest)
            {
                visEq.SetChestItem(0);
            }
            else if (!string.IsNullOrEmpty(vs.ChestPrefab) && PlayerInventorySystem.IsArmorUnlockedInWardrobe(player, vs.ChestPrefab))
            {
                visEq.SetChestItem(StringExtensionMethods.GetStableHashCode(vs.ChestPrefab));
            }

            if (vs.HideLegs)
            {
                visEq.SetLegItem(0);
            }
            else if (!string.IsNullOrEmpty(vs.LegsPrefab) && PlayerInventorySystem.IsArmorUnlockedInWardrobe(player, vs.LegsPrefab))
            {
                visEq.SetLegItem(StringExtensionMethods.GetStableHashCode(vs.LegsPrefab));
            }

            if (vs.HideCape)
            {
                visEq.SetShoulderItem(0, 0, 1);
            }
            else if (!string.IsNullOrEmpty(vs.CapePrefab) && PlayerInventorySystem.IsArmorUnlockedInWardrobe(player, vs.CapePrefab))
            {
                visEq.SetShoulderItem(StringExtensionMethods.GetStableHashCode(vs.CapePrefab), vs.CapeVariant, 1);
            }
        }

        // ====================================================================
        // 7. HIGH-RES 128x128 3D-SHADED NORSE SLOT EMBLEMS & UI ICONS
        // ====================================================================
        private static float SdSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float pax = px - ax;
            float pay = py - ay;
            float bax = bx - ax;
            float bay = by - ay;
            float denom = bax * bax + bay * bay;
            float h = denom > 1e-6f ? Mathf.Clamp01((pax * bax + pay * bay) / denom) : 0f;
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static float SdBox(float px, float py, float bx, float by)
        {
            float dx = Mathf.Abs(px) - bx;
            float dy = Mathf.Abs(py) - by;
            float ox = Mathf.Max(dx, 0f);
            float oy = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f);
        }

        private static float SdCircle(float px, float py, float r)
        {
            return Mathf.Sqrt(px * px + py * py) - r;
        }

        private static float Smin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        /// <summary>
        /// Evaluates signed distance (< 0 inside) and decorative surface ridge detail for each of the 12 Norse gear emblems.
        /// Coordinates nx, ny in [-1..+1], ny > 0 is UP.
        /// </summary>
        private static float EvaluateNorseSlotSdf(int slotIdx, float nx, float ny, out float ridgeBoost)
        {
            ridgeBoost = 0f;
            float ax = Mathf.Abs(nx);

            switch (slotIdx)
            {
                case 0: // 0: Шлем — Viking Gjermundbu Spectacle Helmet
                    {
                        float dome = SdCircle(nx, ny - 0.12f, 0.56f);
                        dome = Mathf.Max(dome, -(ny + 0.04f)); // dome above brow
                        float browBand = SdBox(nx, ny + 0.02f, 0.60f, 0.085f) - 0.03f;
                        float crest = SdSegment(nx, ny, 0f, -0.46f, 0f, 0.72f) - 0.075f;
                        float cheek = SdSegment(ax, ny, 0.50f, -0.02f, 0.36f, -0.60f) - 0.115f;
                        float maskRim = SdCircle(ax - 0.24f, ny + 0.18f, 0.20f);
                        float eyeHole = SdCircle(ax - 0.24f, ny + 0.18f, 0.105f);

                        float d = Smin(dome, browBand, 0.05f);
                        d = Mathf.Min(d, crest);
                        d = Smin(d, cheek, 0.04f);
                        d = Smin(d, maskRim, 0.04f);
                        d = Mathf.Max(d, -eyeHole); // carve dark spectacle eye holes!

                        if (Mathf.Abs(ny + 0.02f) < 0.07f || ax < 0.07f) ridgeBoost = 0.24f;
                        return d;
                    }

                case 1: // 1: Броня — Viking Layered Pauldron Cuirass
                    {
                        float torsoW = Mathf.Lerp(0.35f, 0.50f, Mathf.Clamp01((ny + 0.72f) / 1.25f));
                        float torso = SdBox(nx, ny + 0.06f, torsoW, 0.66f) - 0.05f;
                        float pauldron = SdCircle(ax - 0.48f, ny - 0.36f, 0.27f);
                        pauldron = Mathf.Max(pauldron, -(ny - 0.06f));
                        float neckCut = SdCircle(nx, ny - 0.68f, 0.25f);
                        float skirtCut = SdCircle(nx, ny + 0.92f, 0.24f);

                        float d = Smin(torso, pauldron, 0.06f);
                        d = Mathf.Max(d, -neckCut);
                        d = Mathf.Max(d, -skirtCut);

                        // Belt cinch, center breastplate ridge & pauldron trim
                        if (Mathf.Abs(ny + 0.24f) < 0.065f || ax < 0.045f || Mathf.Abs(SdCircle(ax - 0.48f, ny - 0.36f, 0.21f)) < 0.035f)
                        {
                            ridgeBoost = 0.26f;
                        }
                        return d;
                    }

                case 2: // 2: Поножи — Viking Plated Greaves & Knee Poleyns
                    {
                        float girdle = SdBox(nx, ny - 0.56f, 0.48f, 0.10f) - 0.03f;
                        float legUpper = SdSegment(ax, ny, 0.28f, 0.46f, 0.26f, 0.02f) - 0.165f;
                        float kneeCap = SdBox(ax - 0.26f, ny + 0.03f, 0.17f, 0.13f) - 0.04f;
                        float shin = SdSegment(ax, ny, 0.26f, -0.06f, 0.23f, -0.66f) - 0.135f;

                        float d = Smin(girdle, legUpper, 0.04f);
                        d = Smin(d, kneeCap, 0.04f);
                        d = Smin(d, shin, 0.04f);

                        if (Mathf.Abs(ny - 0.56f) < 0.05f || (Mathf.Abs(ax - 0.26f) + Mathf.Abs(ny + 0.03f)) < 0.16f)
                        {
                            ridgeBoost = 0.25f;
                        }
                        return d;
                    }

                case 3: // 3: Плащ — Norse Jarl Cloak with Twin Fibula Brooches
                    {
                        float t = Mathf.Clamp01((0.66f - ny) / 1.40f);
                        float cloakW = Mathf.Lerp(0.40f, 0.72f, t);
                        float cloak = SdBox(nx, ny + 0.04f, cloakW, 0.68f) - 0.05f;
                        float mantle = SdBox(nx, ny - 0.48f, 0.54f, 0.16f) - 0.08f;
                        float neckCut = SdCircle(nx, ny - 0.72f, 0.24f);
                        float brooch = SdCircle(ax - 0.30f, ny - 0.38f, 0.105f);

                        float d = Smin(cloak, mantle, 0.06f);
                        d = Mathf.Max(d, -neckCut);
                        d = Mathf.Min(d, brooch);

                        // Vertical fabric folds & twin round Viking brooches
                        float fold = Mathf.Cos(nx * 13.5f) * 0.12f * t;
                        ridgeBoost = fold + (brooch < 0.02f ? 0.30f : 0f);
                        return d;
                    }

                case 4: // 4: Пояс — Megingjord Rune Belt
                    {
                        float curveY = ny + nx * nx * 0.10f;
                        float strap = SdBox(nx, curveY, 0.78f, 0.17f) - 0.04f;
                        float buckleOuter = SdBox(nx, ny, 0.26f, 0.28f) - 0.06f;
                        float buckleHole = SdBox(nx, ny, 0.12f, 0.14f) - 0.02f;
                        float prong = SdSegment(nx, ny, -0.02f, 0f, 0.18f, 0f) - 0.045f;

                        float buckle = Mathf.Min(Mathf.Max(buckleOuter, -buckleHole), prong);
                        float d = Mathf.Min(strap, buckle);

                        if (buckleOuter < 0.02f || Mathf.Abs(Mathf.Abs(curveY) - 0.13f) < 0.03f || Mathf.Abs(ax - 0.56f) < 0.045f)
                        {
                            ridgeBoost = 0.28f;
                        }
                        return d;
                    }

                case 5: // 5: Оберег — Norse Wolf's-Eye Cloak Brooch ("Брошка — Волчье око")
                    {
                        // Diagonal fibula cloak pin behind/across the brooch
                        float pin = SdSegment(nx, ny, -0.58f, -0.52f, 0.56f, 0.54f) - 0.036f;
                        float pinHead = SdCircle(nx - 0.56f, ny - 0.54f, 0.085f);
                        float pinTip = SdCircle(nx + 0.58f, ny + 0.52f, 0.030f);

                        // Ornate oval Norse brooch bezel (wide Viking fibula frame)
                        float ex = nx / 0.68f;
                        float ey = ny / 0.46f;
                        float ellR = Mathf.Sqrt(ex * ex + ey * ey);
                        float broochOuter = (ellR - 1.0f) * 0.55f;

                        // 4 cardinal forged rivet bosses around the brooch rim
                        float rivL = SdCircle(nx + 0.66f, ny, 0.072f);
                        float rivR = SdCircle(nx - 0.66f, ny, 0.072f);
                        float rivT = SdCircle(nx, ny - 0.46f, 0.068f);
                        float rivB = SdCircle(nx, ny + 0.46f, 0.068f);
                        float rivets = Mathf.Min(Mathf.Min(rivL, rivR), Mathf.Min(rivT, rivB));

                        // Pointed almond eye socket cutout inside the brooch
                        float eyeHalfH = 0.27f * Mathf.Max(0f, 1f - (nx / 0.49f) * (nx / 0.49f));
                        float eyeSocket = (ax < 0.49f) ? (Mathf.Abs(ny) - eyeHalfH) : (ax - 0.49f);
                        float bezel = Mathf.Max(broochOuter, -(eyeSocket - 0.01f));

                        // Raised Wolf's Eye iris with sharp vertical slit pupil cutout
                        float iris = SdCircle(nx, ny, 0.215f);
                        float slit = SdBox(nx, ny, 0.042f, 0.155f) - 0.010f;
                        // Slightly taper top & bottom of pupil slit for fierce lupine look
                        float slitTaper = SdBox(nx, ny, 0.042f * Mathf.Clamp01(1.12f - Mathf.Abs(ny) / 0.18f), 0.165f);
                        float pupil = Mathf.Min(slit, slitTaper);
                        float wolfEye = Mathf.Max(iris, -pupil);

                        // Crisp raised rim highlights on brooch frame, rivets, and iris ring
                        if ((broochOuter > -0.11f && broochOuter < 0.02f) || rivets < 0.02f || Mathf.Abs(iris) < 0.045f)
                        {
                            ridgeBoost = 0.34f;
                        }

                        float dBrooch = Smin(bezel, rivets, 0.025f);
                        float dPin = Mathf.Min(pin, Mathf.Min(pinHead, pinTip));
                        float d = Mathf.Min(dBrooch, wolfEye);
                        // Keep the diagonal fibula pin strictly behind/outside the eye socket hole
                        if (eyeSocket < 0.02f)
                        {
                            return d;
                        }
                        return Mathf.Min(d, dPin);
                    }

                case 6: // 6: Светлячок/Дужка — Bound Wisplight Spirit & Starlight
                    {
                        float core = SdCircle(nx, ny, 0.25f);
                        // Two swirling spirit arcs orbiting the core
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float ang = Mathf.Atan2(ny, nx);
                        float swirl = Mathf.Abs(r - (0.48f + 0.08f * Mathf.Sin(ang * 2f))) - 0.055f;
                        swirl = Mathf.Max(swirl, -(Mathf.Sin(ang * 2f + 0.6f) + 0.35f) * 0.25f);
                        // 4-point starlight rays
                        float rayH = SdSegment(nx, ny, -0.74f, 0f, 0.74f, 0f) - Mathf.Lerp(0.065f, 0.008f, Mathf.Clamp01(ax / 0.74f));
                        float rayV = SdSegment(nx, ny, 0f, -0.74f, 0f, 0.74f) - Mathf.Lerp(0.065f, 0.008f, Mathf.Clamp01(Mathf.Abs(ny) / 0.74f));

                        float d = Smin(core, Mathf.Min(rayH, rayV), 0.05f);
                        d = Mathf.Min(d, swirl);
                        if (core < 0.04f) ridgeBoost = 0.32f;
                        return d;
                    }

                case 7: // 7: Ожерелье — Norse Braided Torc & Diamond Rune Pendant
                    {
                        float chainDist = Mathf.Abs(SdCircle(nx, ny - 0.34f, 0.50f)) - 0.062f;
                        chainDist = Mathf.Max(chainDist, ny - 0.62f);
                        // Diamond pendant at (0, -0.44)
                        float px = ax * 1.25f + Mathf.Abs(ny + 0.44f) * 0.95f;
                        float pendant = px - 0.28f;
                        float bail = SdCircle(nx, ny + 0.16f, 0.075f);

                        float d = Smin(chainDist, bail, 0.03f);
                        d = Mathf.Min(d, pendant);
                        if (px < 0.16f) ridgeBoost = 0.30f;
                        return d;
                    }

                case 8: // 8 & 9: Серьга I / II — Norse Filigree Drop Earring
                case 9:
                    {
                        float hook = Mathf.Abs(SdCircle(nx, ny - 0.44f, 0.22f)) - 0.052f;
                        if (nx < -0.06f && ny > 0.22f && ny < 0.42f) hook = 1f;
                        float bead = SdCircle(nx, ny - 0.15f, 0.085f);
                        // Faceted teardrop pendant
                        float t = Mathf.Clamp01((0.04f - ny) / 0.72f);
                        float dropR = Mathf.Lerp(0.05f, 0.25f, Mathf.Sin(t * 2.45f));
                        float drop = SdSegment(nx, ny, 0f, 0.02f, 0f, -0.56f) - Mathf.Max(0.04f, dropR);

                        float d = Smin(hook, bead, 0.03f);
                        d = Smin(d, drop, 0.03f);
                        if (ax < 0.09f && ny < -0.15f && ny > -0.52f) ridgeBoost = 0.28f;
                        return d;
                    }

                default: // 10 & 11: Кольцо I / II — Forged Norse Gemmed Signet Ring
                    {
                        float band = Mathf.Abs(SdCircle(nx, ny + 0.14f, 0.44f)) - 0.095f;
                        // Crown bezel + diamond-cut gemstone at top (0, 0.48)
                        float gem = (ax * 1.15f + Mathf.Abs(ny - 0.50f) * 1.25f) - 0.26f;
                        float prong = SdBox(nx, ny - 0.34f, 0.20f, 0.06f) - 0.02f;

                        float d = Smin(band, prong, 0.04f);
                        d = Mathf.Min(d, gem);
                        if ((ax * 1.15f + Mathf.Abs(ny - 0.50f) * 1.25f) < 0.15f) ridgeBoost = 0.34f;
                        return d;
                    }
            }
        }

        private static float SampleSlotHeight(int slotIdx, float nx, float ny)
        {
            float ridge;
            float d = EvaluateNorseSlotSdf(slotIdx, nx, ny, out ridge);
            if (d >= 0.02f) return 0f;
            float bevel = Mathf.Clamp01(-d / 0.14f);
            bevel = Mathf.SmoothStep(0f, 1f, bevel);
            return bevel * 0.78f + bevel * ridge;
        }

        private static Sprite GetOrCreateAttractiveSlotEmblem(int slotIdx)
        {
            if (slotIdx < 0 || slotIdx >= s_slotEmblemSprites.Length) return null;
            if (s_slotEmblemSprites[slotIdx] != null) return s_slotEmblemSprites[slotIdx];

            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[S * S];
            Vector3 lightDir = new Vector3(-0.46f, 0.66f, 0.59f).normalized;
            const float eps = 2.0f / S;

            Color shadowBronze = new Color(0.28f, 0.20f, 0.12f, 1f);
            Color midBronze = new Color(0.76f, 0.60f, 0.38f, 1f);
            Color brightGold = new Color(1.00f, 0.89f, 0.64f, 1f);

            for (int y = 0; y < S; y++)
            {
                float ny = (y + 0.5f) / (S * 0.5f) - 1.0f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (x + 0.5f) / (S * 0.5f) - 1.0f;

                    float ridge;
                    float sdf = EvaluateNorseSlotSdf(slotIdx, nx, ny, out ridge);

                    // Soft dark engraved outer shadow so emblem stands out crisply against dark wood slot
                    float shadowAlpha = Mathf.Clamp01((0.055f - sdf) / 0.050f) * 0.72f;
                    float bodyAlpha = Mathf.Clamp01((0.012f - sdf) / 0.024f);

                    if (shadowAlpha <= 0.002f && bodyAlpha <= 0.002f)
                    {
                        px[y * S + x] = Color.clear;
                        continue;
                    }

                    if (bodyAlpha <= 0.002f)
                    {
                        px[y * S + x] = new Color(0.05f, 0.03f, 0.02f, shadowAlpha);
                        continue;
                    }

                    // 3D normal-mapped metallic relief lighting
                    float hL = SampleSlotHeight(slotIdx, nx - eps, ny);
                    float hR = SampleSlotHeight(slotIdx, nx + eps, ny);
                    float hD = SampleSlotHeight(slotIdx, nx, ny - eps);
                    float hU = SampleSlotHeight(slotIdx, nx, ny + eps);

                    Vector3 normal = new Vector3((hL - hR) * 3.4f, (hD - hU) * 3.4f, 1.0f).normalized;
                    float ndotl = Mathf.Clamp01(Vector3.Dot(normal, lightDir));
                    float spec = Mathf.Pow(ndotl, 5f) * 0.38f;
                    float lit = Mathf.Clamp01(ndotl * 0.85f + 0.15f + ridge * 0.35f);

                    Color metal = lit < 0.5f
                        ? Color.Lerp(shadowBronze, midBronze, lit * 2f)
                        : Color.Lerp(midBronze, brightGold, (lit - 0.5f) * 2f);
                    metal.r = Mathf.Clamp01(metal.r + spec);
                    metal.g = Mathf.Clamp01(metal.g + spec * 0.92f);
                    metal.b = Mathf.Clamp01(metal.b + spec * 0.72f);

                    Color finalCol = Color.Lerp(new Color(0.05f, 0.03f, 0.02f, 1f), metal, bodyAlpha);
                    finalCol.a = Mathf.Max(shadowAlpha, bodyAlpha);
                    px[y * S + x] = finalCol;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 128f);
            s_slotEmblemSprites[slotIdx] = sp;
            return sp;
        }

        private static Sprite GetOrCreateSortIconSprite()
        {
            if (s_sortIconSprite != null) return s_sortIconSprite;

            // High-res 64x64 3D stone/iron beveled Sort emblem with dark Valheim outline matching Shield & Weight icons!
            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = (y + 0.5f) / (S * 0.5f) - 1.0f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (x + 0.5f) / (S * 0.5f) - 1.0f;

                    // Left double-headed vertical sort arrow
                    float shaft = SdSegment(nx, ny, -0.44f, -0.52f, -0.44f, 0.52f) - 0.085f;
                    float topL = SdSegment(nx, ny, -0.44f, 0.68f, -0.70f, 0.36f) - 0.080f;
                    float topR = SdSegment(nx, ny, -0.44f, 0.68f, -0.18f, 0.36f) - 0.080f;
                    float botL = SdSegment(nx, ny, -0.44f, -0.68f, -0.70f, -0.36f) - 0.080f;
                    float botR = SdSegment(nx, ny, -0.44f, -0.68f, -0.18f, -0.36f) - 0.080f;

                    // Right 3 descending horizontal bars
                    float bar1 = SdSegment(nx, ny, 0.02f, 0.46f, 0.72f, 0.46f) - 0.095f;
                    float bar2 = SdSegment(nx, ny, 0.02f, 0.00f, 0.52f, 0.00f) - 0.095f;
                    float bar3 = SdSegment(nx, ny, 0.02f, -0.46f, 0.32f, -0.46f) - 0.095f;

                    float d = Mathf.Min(shaft, Mathf.Min(Mathf.Min(topL, topR), Mathf.Min(botL, botR)));
                    d = Mathf.Min(d, Mathf.Min(bar1, Mathf.Min(bar2, bar3)));

                    float outlineA = Mathf.Clamp01((0.085f - d) / 0.045f);
                    float fillA = Mathf.Clamp01((0.020f - d) / 0.038f);

                    if (outlineA <= 0.002f)
                    {
                        px[y * S + x] = Color.clear;
                        continue;
                    }

                    // Valheim stone-iron gradient matching Shield & Weight tab icons
                    float t = (float)y / S;
                    float bevel = Mathf.Clamp01(-d / 0.09f);
                    float shade = Mathf.Lerp(0.56f, 0.92f, t) * Mathf.Lerp(0.84f, 1.06f, bevel);
                    Color iron = new Color(Mathf.Clamp01(shade), Mathf.Clamp01(shade * 0.96f), Mathf.Clamp01(shade * 0.88f), 1f);
                    Color darkRim = new Color(0.12f, 0.09f, 0.07f, 1f);

                    Color c = Color.Lerp(darkRim, iron, fillA);
                    c.a = outlineA;
                    px[y * S + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            s_sortIconSprite = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 64f);
            return s_sortIconSprite;
        }

        private static Sprite GetOrCreateSkillTreeTabIconSprite()
        {
            if (s_skillTreeTabIconSprite != null) return s_skillTreeTabIconSprite;

            try
            {
                Assembly asm = typeof(InventorySidePanelAndHudUI).Assembly;
                using (System.IO.Stream st = asm.GetManifestResourceStream("RPIcon_skill_tree_tab.png"))
                {
                    if (st != null)
                    {
                        byte[] bytes = new byte[st.Length];
                        int read = 0;
                        while (read < bytes.Length)
                        {
                            int n = st.Read(bytes, read, bytes.Length - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        Texture2D pngTex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                        if (ImageConversion.LoadImage(pngTex, bytes, false))
                        {
                            pngTex.name = "RPIcon_skill_tree_tab";
                            pngTex.filterMode = FilterMode.Trilinear;
                            pngTex.mipMapBias = -0.35f;
                            pngTex.wrapMode = TextureWrapMode.Clamp;
                            s_skillTreeTabIconSprite = Sprite.Create(
                                pngTex,
                                new Rect(0f, 0f, pngTex.width, pngTex.height),
                                new Vector2(0.5f, 0.5f),
                                128f);
                            return s_skillTreeTabIconSprite;
                        }
                    }
                }
            }
            catch
            {
            }

            // Fallback: 128x128 3D beveled stone-iron Yggdrasil Skill Tree emblem matching Shield, Sort & Weight tab icons
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = (y + 0.5f) / (S * 0.5f) - 1.0f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (x + 0.5f) / (S * 0.5f) - 1.0f;

                    float trunk = SdSegment(nx, ny, 0f, -0.42f, 0f, 0.48f) - 0.070f;
                    float rootL = SdSegment(nx, ny, 0f, -0.40f, -0.34f, -0.66f) - 0.056f;
                    float rootC = SdSegment(nx, ny, 0f, -0.40f, 0f, -0.68f) - 0.056f;
                    float rootR = SdSegment(nx, ny, 0f, -0.40f, 0.34f, -0.66f) - 0.056f;
                    float brLowL = SdSegment(nx, ny, 0f, -0.10f, -0.50f, 0.15f) - 0.054f;
                    float brLowR = SdSegment(nx, ny, 0f, -0.10f, 0.50f, 0.15f) - 0.054f;
                    float brUpL = SdSegment(nx, ny, 0f, 0.18f, -0.38f, 0.46f) - 0.050f;
                    float brUpR = SdSegment(nx, ny, 0f, 0.18f, 0.38f, 0.46f) - 0.050f;

                    float orbLowL = SdCircle(nx + 0.50f, ny - 0.15f, 0.125f);
                    float orbLowR = SdCircle(nx - 0.50f, ny - 0.15f, 0.125f);
                    float orbUpL = SdCircle(nx + 0.38f, ny - 0.46f, 0.120f);
                    float orbUpR = SdCircle(nx - 0.38f, ny - 0.46f, 0.120f);
                    float orbTop = SdCircle(nx, ny - 0.58f, 0.145f);

                    float d = Mathf.Min(trunk, Mathf.Min(rootL, Mathf.Min(rootC, rootR)));
                    d = Mathf.Min(d, Mathf.Min(brLowL, Mathf.Min(brLowR, Mathf.Min(brUpL, brUpR))));
                    d = Mathf.Min(d, Mathf.Min(orbLowL, Mathf.Min(orbLowR, Mathf.Min(orbUpL, Mathf.Min(orbUpR, orbTop)))));

                    float outlineA = Mathf.Clamp01((0.068f - d) / 0.036f);
                    float fillA = Mathf.Clamp01((0.015f - d) / 0.030f);
                    if (outlineA <= 0.002f)
                    {
                        px[y * S + x] = Color.clear;
                        continue;
                    }

                    float t = (float)y / S;
                    float bevel = Mathf.Clamp01(-d / 0.085f);
                    float shade = Mathf.Lerp(0.56f, 0.94f, t) * Mathf.Lerp(0.84f, 1.07f, bevel);
                    Color iron = new Color(Mathf.Clamp01(shade), Mathf.Clamp01(shade * 0.96f), Mathf.Clamp01(shade * 0.88f), 1f);
                    Color darkRim = new Color(0.12f, 0.09f, 0.07f, 1f);

                    Color c = Color.Lerp(darkRim, iron, fillA);
                    c.a = outlineA;
                    px[y * S + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            s_skillTreeTabIconSprite = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 128f);
            return s_skillTreeTabIconSprite;
        }

        private static Sprite GetOrCreateSkillTreeBadgeCircleSprite()
        {
            if (s_skillTreeBadgeCircleSprite != null) return s_skillTreeBadgeCircleSprite;

            const int S = 32;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[S * S];
            float c = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(14.5f - r);
                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            s_skillTreeBadgeCircleSprite = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 32f);
            return s_skillTreeBadgeCircleSprite;
        }

        private static Sprite GetOrCreateFallbackWoodTabSprite()
        {
            if (s_fallbackWoodTabSprite != null) return s_fallbackWoodTabSprite;

            const int S = 32;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float nx = (x + 0.5f) / 16f - 1f;
                    float ny = (y + 0.5f) / 16f - 1f;
                    float d = SdBox(nx, ny, 0.82f, 0.82f) - 0.14f;
                    float a = Mathf.Clamp01(-d * 14f);
                    float grain = 0.24f + 0.04f * Mathf.Sin(y * 0.9f);
                    px[y * S + x] = new Color(grain, grain * 0.72f, grain * 0.48f, a * 0.96f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            s_fallbackWoodTabSprite = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect, new Vector4(8f, 8f, 8f, 8f));
            return s_fallbackWoodTabSprite;
        }

        private static Sprite GetOrCreateClosedEyeSprite()
        {
            if (s_eyeClosedSprite != null) return s_eyeClosedSprite;

            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = (y + 0.5f) / 32f - 1f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (x + 0.5f) / 32f - 1f;
                    float arch = 0.44f * Mathf.Max(0f, 1f - (nx / 0.82f) * (nx / 0.82f));
                    float dLid = Mathf.Abs(Mathf.Abs(ny) - arch) - 0.065f;
                    if (Mathf.Abs(nx) > 0.84f) dLid = 1f;
                    float dPupil = Mathf.Abs(SdCircle(nx, ny, 0.19f)) - 0.055f;
                    float dSlash = SdSegment(nx, ny, -0.66f, 0.62f, 0.66f, -0.62f) - 0.070f;

                    float d = Mathf.Min(dLid, Mathf.Min(dPupil, dSlash));
                    float a = Mathf.Clamp01((0.025f - d) / 0.045f);
                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            s_eyeClosedSprite = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 64f);
            return s_eyeClosedSprite;
        }

        private static Sprite GetOrCreateRunicLockSprite()
        {
            if (s_lockBadgeSprite != null) return s_lockBadgeSprite;

            const int S = 32;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[S * S];
            Color gold = new Color(1.0f, 0.84f, 0.32f, 1f);
            Color dark = new Color(0.14f, 0.10f, 0.05f, 0.95f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = x - 15.5f;
                    float dy = y - 15.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 14.5f)
                    {
                        px[y * S + x] = Color.clear;
                        continue;
                    }

                    bool isRim = r >= 12.2f;
                    bool isBody = (x >= 9 && x <= 22 && y >= 6 && y <= 16);
                    float shDx = x - 15.5f;
                    float shDy = y - 17.0f;
                    float shR = Mathf.Sqrt(shDx * shDx + shDy * shDy);
                    bool isShackle = (y >= 16 && shR >= 4.0f && shR <= 6.6f);
                    bool isKeyhole = (Mathf.Abs(x - 15.5f) <= 1.4f && y >= 9 && y <= 13);

                    Color c = dark;
                    if (isRim || ((isBody || isShackle) && !isKeyhole))
                    {
                        c = gold;
                    }
                    c.a = Mathf.Clamp01(14.8f - r);
                    px[y * S + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            s_lockBadgeSprite = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 32f);
            return s_lockBadgeSprite;
        }

        /// <summary>
        /// Shrinks oversized stack labels (e.g. "945/999999", "36/999999") so they fit neatly inside their slot square,
        /// while keeping standard stacks (e.g. "1/20", "50/50") at the exact native Valheim font size.
        /// </summary>
        public static void FitGridStackAmountsToSlotSquares(InventoryGrid grid)
        {
            if (grid == null) return;

            List<InventoryElement> elements = s_gridElementsField != null
                ? s_gridElementsField.GetValue(grid) as List<InventoryElement>
                : null;
            if (elements == null || elements.Count == 0) return;

            float slotW = 64f;
            RectTransform refRt = elements[0] != null ? elements[0].transform as RectTransform : null;
            if (refRt != null && refRt.rect.width > 16f)
            {
                slotW = refRt.rect.width;
            }
            float maxTextWidth = Mathf.Max(36f, slotW - 7f);

            for (int i = 0; i < elements.Count; i++)
            {
                InventoryElement el = elements[i];
                if (el == null || !el.m_used) continue;

                TMP_Text amtTmp = s_elemAmountField != null
                    ? (s_elemAmountField.GetValue(el) as TMP_Text)
                    : null;
                if (amtTmp == null)
                {
                    Transform tr = el.transform.Find("amount");
                    if (tr != null) amtTmp = tr.GetComponent<TMP_Text>();
                }
                if (amtTmp == null || !amtTmp.gameObject.activeSelf) continue;

                if (s_defaultSlotAmountFontSize <= 0f)
                {
                    s_defaultSlotAmountFontSize = (amtTmp.fontSize > 6f) ? amtTmp.fontSize : 16f;
                }

                amtTmp.enableAutoSizing = false;
                amtTmp.textWrappingMode = TextWrappingModes.NoWrap;
                amtTmp.overflowMode = TextOverflowModes.Overflow;

                string txt = amtTmp.text;
                if (!string.IsNullOrEmpty(txt) && txt.Length > 7 && txt.IndexOf(" / ", StringComparison.Ordinal) >= 0)
                {
                    txt = txt.Replace(" / ", "/");
                    amtTmp.text = txt;
                }
                if (string.IsNullOrEmpty(txt) || txt.Length <= 6)
                {
                    if (Mathf.Abs(amtTmp.fontSize - s_defaultSlotAmountFontSize) > 0.05f)
                    {
                        amtTmp.fontSize = s_defaultSlotAmountFontSize;
                    }
                    continue;
                }

                amtTmp.fontSize = s_defaultSlotAmountFontSize;
                Vector2 pref = amtTmp.GetPreferredValues(txt);
                if (pref.x > maxTextWidth && pref.x > 1f)
                {
                    float fitted = Mathf.Floor((s_defaultSlotAmountFontSize * (maxTextWidth / pref.x)) * 2f) * 0.5f;
                    amtTmp.fontSize = Mathf.Max(7.5f, fitted);
                }
            }
        }

        /// <summary>
        /// Compacts and shrinks oversized stack counts on the HUD HotkeyBar (slots 1..8), e.g. "52138 / 999999" -> "52138/999999",
        /// so they stay neatly inside their slot square without bleeding into neighboring slots.
        /// </summary>
        public static void FitHotkeyBarStackAmounts(HotkeyBar bar)
        {
            if (bar == null || s_hotbarElementsField == null) return;

            System.Collections.IList elements = s_hotbarElementsField.GetValue(bar) as System.Collections.IList;
            if (elements == null || elements.Count == 0) return;

            if (s_hotbarElemAmountField == null || s_hotbarElemUsedField == null || s_hotbarElemGoField == null)
            {
                Type elemType = elements[0] != null ? elements[0].GetType() : null;
                if (elemType == null) return;
                s_hotbarElemUsedField = AccessTools.Field(elemType, "m_used");
                s_hotbarElemGoField = AccessTools.Field(elemType, "m_go");
                s_hotbarElemAmountField = AccessTools.Field(elemType, "m_amount");
                if (s_hotbarElemUsedField == null || s_hotbarElemGoField == null || s_hotbarElemAmountField == null) return;
            }

            float slotW = 64f;
            if (bar.m_elementPrefab != null)
            {
                RectTransform pRt = bar.m_elementPrefab.transform as RectTransform;
                if (pRt != null && pRt.rect.width > 16f) slotW = pRt.rect.width;
            }
            if (slotW <= 16f && elements[0] != null)
            {
                GameObject go0 = s_hotbarElemGoField.GetValue(elements[0]) as GameObject;
                RectTransform gRt = go0 != null ? (go0.transform as RectTransform) : null;
                if (gRt != null && gRt.rect.width > 16f) slotW = gRt.rect.width;
            }
            float maxTextWidth = Mathf.Max(36f, slotW - 7f);

            for (int i = 0; i < elements.Count; i++)
            {
                object el = elements[i];
                if (el == null) continue;
                bool used = (bool)s_hotbarElemUsedField.GetValue(el);
                if (!used) continue;

                TMP_Text amtTmp = s_hotbarElemAmountField.GetValue(el) as TMP_Text;
                if (amtTmp == null || !amtTmp.gameObject.activeSelf) continue;

                if (s_defaultHotbarAmountFontSize <= 0f)
                {
                    s_defaultHotbarAmountFontSize = (amtTmp.fontSize > 6f) ? amtTmp.fontSize : 16f;
                }

                string txt = amtTmp.text ?? "";
                if (txt.Length > 7 && txt.IndexOf(" / ", StringComparison.Ordinal) >= 0)
                {
                    txt = txt.Replace(" / ", "/");
                    amtTmp.text = txt;
                }

                int id = amtTmp.GetInstanceID();
                string prevTxt;
                if (s_hotbarLastFittedText.TryGetValue(id, out prevTxt) && string.Equals(prevTxt, txt, StringComparison.Ordinal))
                {
                    continue;
                }
                s_hotbarLastFittedText[id] = txt;

                amtTmp.enableAutoSizing = false;
                amtTmp.textWrappingMode = TextWrappingModes.NoWrap;
                amtTmp.overflowMode = TextOverflowModes.Overflow;

                if (txt.Length <= 6)
                {
                    amtTmp.fontSize = s_defaultHotbarAmountFontSize;
                }
                else
                {
                    amtTmp.fontSize = s_defaultHotbarAmountFontSize;
                    Vector2 pref = amtTmp.GetPreferredValues(txt);
                    if (pref.x > maxTextWidth && pref.x > 1f)
                    {
                        float fitted = Mathf.Floor((s_defaultHotbarAmountFontSize * (maxTextWidth / pref.x)) * 2f) * 0.5f;
                        amtTmp.fontSize = Mathf.Max(7.5f, fitted);
                    }
                }
            }
        }

        private static Text CreateFallbackText(Transform parent, string name, string content, Font font, int size, Color col, TextAnchor align, Vector2 pos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;

            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = col;
            t.alignment = align;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = content;

            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.85f);
            ol.effectDistance = new Vector2(1f, -1f);
            return t;
        }
    }

    // ========================================================================
    // HARMONY PATCHES: InventoryGui Show/Hide, InventoryGrid UpdateGui & VisEquipment
    // ========================================================================
    [HarmonyPatch(typeof(InventoryGui), "Show", new Type[] { typeof(Container), typeof(int) })]
    public static class Patch_InventoryGui_Show_UnifiedCraftingWing
    {
        public static void Postfix(InventoryGui __instance)
        {
            if (!PlayerInventorySystem.IsActive || __instance == null) return;
            InventorySidePanelAndHudUI.EnsureUnifiedCraftingWing(__instance);
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "Hide", new Type[0])]
    public static class Patch_InventoryGui_Hide_CloseWardrobeCatalog
    {
        public static void Postfix()
        {
            InventorySidePanelAndHudUI.CloseWardrobeCatalog();
            InventorySidePanelAndHudUI.CloseDetailedStatsPanel();
        }
    }

    [HarmonyPatch(typeof(InventoryGrid), "UpdateGui", new Type[] { typeof(Player), typeof(ItemDrop.ItemData) })]
    public static class Patch_InventoryGrid_UpdateGui_UnifiedWingAndLocks
    {
        [HarmonyPriority(Priority.High)]
        public static void Prefix(InventoryGrid __instance, Player player)
        {
            if (!PlayerInventorySystem.IsActive || __instance == null || InventoryGui.instance == null) return;
            if (__instance != InventoryGui.instance.m_playerGrid) return;

            Player targetPlayer = player != null ? player : Player.m_localPlayer;
            if (targetPlayer != null)
            {
                PlayerInventorySystem.EnsureEquippedGearSynchronized(targetPlayer, targetPlayer.GetInventory());
            }
        }

        [HarmonyPriority(Priority.Low)]
        public static void Postfix(InventoryGrid __instance)
        {
            if (__instance != null)
            {
                InventorySidePanelAndHudUI.FitGridStackAmountsToSlotSquares(__instance);
            }
            if (!PlayerInventorySystem.IsActive || __instance == null) return;
            InventorySidePanelAndHudUI.RefreshGridOverlays(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "SetupVisEquipment", new Type[] { typeof(VisEquipment), typeof(bool) })]
    public static class Patch_Player_SetupVisEquipment_ValkyrieIllusion
    {
        public static void Postfix(Player __instance, VisEquipment visEq, bool isRagdoll)
        {
            if (isRagdoll || !PlayerInventorySystem.IsActive) return;
            InventorySidePanelAndHudUI.ApplyVanityToVisEquipment(__instance, visEq);
        }
    }

    [HarmonyPatch(typeof(HotkeyBar), "UpdateIcons", new Type[] { typeof(Player) })]
    public static class Patch_HotkeyBar_UpdateIcons_FitStackAmounts
    {
        public static void Postfix(HotkeyBar __instance)
        {
            if (__instance != null)
            {
                InventorySidePanelAndHudUI.FitHotkeyBarStackAmounts(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "UpdateCharacterStats", new Type[] { typeof(Player) })]
    public static class Patch_InventoryGui_UpdateCharacterStats_RoundArmor
    {
        public static void Postfix(InventoryGui __instance, Player player)
        {
            if (__instance == null || __instance.m_armor == null || player == null) return;
            __instance.m_armor.text = string.Format("{0:0.#}", player.GetBodyArmor());
        }
    }
}
