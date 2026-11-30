using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Jotunn.Managers;

namespace CoarstalsRPClasses
{
    public static class RPClassTreeUI
    {
        private class NodeWidget
        {
            public RPEvolutionNodeDef Def;
            public RectTransform RootRt;
            public Image GlowHaloImg;
            public Image SelectionRingImg;
            public Image MedallionFrameImg;
            public Image ArtworkImg;
            public Image RibbonBorderImg;
            public Image RibbonBgImg;
            public Text TitleTxt;
            public Vector2 CenterPos;
            public int ShapeKind; // 0 = Round Passive, 1 = Diamond Relic, 2 = Crowned Root/Ult
            public float BaseSize;
        }

        private class EdgeWidget
        {
            public string FromId;
            public string ToId;
            public Image GrooveImg;
            public Image CoreBeamImg;
            public Image MidPipImg;
            public Color BaseUnlockedColor;
            public bool CurrentlyUnlocked;
        }

        private static GameObject s_canvasRootObj;
        private static Canvas s_dedicatedCanvas;
        private static CanvasScaler s_canvasScaler;
        private static GameObject s_rootOverlay;
        private static GameObject s_warriorConstellationRoot;
        private static GameObject s_singleRootModeContainer;
        private static NodeWidget s_singleRootWidget;
        private static Text s_wipNoticeText;

        private static Text s_headerTitleText;
        private static Text s_pointsText;

        // Tree Header Class Progression & Trophy Breakthrough Widgets
        private static GameObject s_progOuterObj;
        private static Image s_progBorderImg;
        private static RectTransform s_progFillRt;
        private static Image s_progFillImg;
        private static Image s_progTrophyIconImg;
        private static Text s_progStatusText;
        private static Button s_progBreakthroughBtn;

        // Right Showcase Inspector Widgets
        private static Image s_inspGlowImg;
        private static Image s_inspFrameImg;
        private static Image s_inspIconImg;
        private static Text s_inspKindText;
        private static Text s_inspTitleText;
        private static Text s_inspSubText;
        private static Text s_inspDescText;
        private static Button s_learnBtn;
        private static Text s_learnBtnText;
        private static Button s_respecBtn;
        private static Text s_respecBtnText;
        private static Button s_closeBtn;
        private static Text s_closeBtnText;

        private static readonly Dictionary<string, NodeWidget> s_nodeWidgets = new Dictionary<string, NodeWidget>(StringComparer.Ordinal);
        private static readonly List<EdgeWidget> s_edgeWidgets = new List<EdgeWidget>();

        private static bool s_isOpen;
        private static bool s_hasInputBlock;
        private static bool s_isPreviewMode;
        private static RPClassType s_displayClass = RPClassType.Warrior;
        private static string s_selectedNodeId = RPClassEvolutionManager.NodeRoot;
        private static string s_lastClickedNodeId = "";
        private static float s_lastClickTime;
        private static float s_ignoreEscapeUntilTime;

        // InventoryGui Tab Button Widgets
        private static GameObject s_invTreeBtnRoot;
        private static Image s_invTreeBtnIcon;
        private static Text s_invTreeBtnLabel;
        private static GameObject s_invTreePointsBadgeObj;
        private static Text s_invTreePointsBadgeText;

        // HUD [Z] Relic Widget beside Forsaken Power [F]
        private static GameObject s_hudRelicRootObj;
        private static RectTransform s_hudRelicRt;
        private static Image s_hudRelicIconImg;
        private static TMP_Text s_hudRelicNameTmp;
        private static TMP_Text s_hudRelicCooldownTmp;

        // HUD HotkeyBar (Slots 1-8) Top Class XP Bar
        private static GameObject s_hotbarXpRootObj;
        private static RectTransform s_hotbarXpRt;
        private static Image s_hotbarXpBorderImg;
        private static RectTransform s_hotbarXpFillRt;
        private static Image s_hotbarXpFillImg;
        private static Text s_hotbarXpLabelText;
        private static int s_lastHotbarLv = -1;
        private static int s_lastHotbarXp = -1;
        private static int s_lastHotbarReq = -1;
        private static string s_lastHotbarKey = "";

        public static bool IsOpen
        {
            get { return s_isOpen && s_rootOverlay != null && s_rootOverlay.activeSelf; }
        }

        private static string Loc(string token)
        {
            if (Localization.instance != null && !string.IsNullOrEmpty(token))
            {
                return Localization.instance.Localize(token);
            }
            return token != null ? token : "";
        }

        private static string ColorizeStatHighlights(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            if (raw.IndexOf("<color=", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return raw;
            }
            StringBuilder sb = new StringBuilder(raw.Length + 64);
            int i = 0;
            int n = raw.Length;
            while (i < n)
            {
                char c = raw[i];
                if (c == '[')
                {
                    int close = raw.IndexOf(']', i + 1);
                    if (close > i)
                    {
                        sb.Append("<color=#FFD878><b>");
                        sb.Append(raw, i, close - i + 1);
                        sb.Append("</b></color>");
                        i = close + 1;
                        continue;
                    }
                }

                bool startNum = char.IsDigit(c) ||
                                ((c == '+' || c == '-' || c == 'x') && i + 1 < n && char.IsDigit(raw[i + 1]));
                if (startNum)
                {
                    int start = i;
                    i++;
                    while (i < n && (char.IsDigit(raw[i]) || raw[i] == '.' || raw[i] == ',' || raw[i] == '%'))
                    {
                        i++;
                    }
                    sb.Append("<color=#FFD878><b>");
                    sb.Append(raw, start, i - start);
                    sb.Append("</b></color>");
                    continue;
                }

                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        public static void Open()
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            RPClassType cls = RPPlayerClassManager.GetPlayerClass(local);
            if (cls == RPClassType.None) return;

            OpenInternal(cls, previewMode: false);
        }

        /// <summary>
        /// Opens the Skill Tree window in Preview Mode directly over the Class Selection screen!
        /// </summary>
        public static void OpenPreview(RPClassType previewClass)
        {
            if (previewClass == RPClassType.None) return;
            OpenInternal(previewClass, previewMode: true);
        }

        private static void OpenInternal(RPClassType targetClass, bool previewMode)
        {
            if (GUIManager.IsHeadless() || GUIManager.Instance == null || GUIManager.CustomGUIFront == null)
            {
                return;
            }

            EnsureBuilt();
            if (s_rootOverlay == null) return;

            s_isPreviewMode = previewMode;
            s_displayClass = targetClass;
            s_selectedNodeId = RPClassEvolutionManager.NodeRoot;
            s_ignoreEscapeUntilTime = Time.unscaledTime + 0.12f;

            if (!previewMode && InventoryGui.IsVisible() && InventoryGui.instance != null)
            {
                InventoryGui.instance.Hide();
            }

            RefreshAllVisuals();

            s_canvasRootObj.SetActive(true);
            s_rootOverlay.SetActive(true);
            s_isOpen = true;
            Canvas.ForceUpdateCanvases();

            if (!s_hasInputBlock)
            {
                s_hasInputBlock = true;
                GUIManager.BlockInput(true);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public static void Close()
        {
            s_isOpen = false;
            s_isPreviewMode = false;
            if (s_rootOverlay != null) s_rootOverlay.SetActive(false);
            if (s_canvasRootObj != null) s_canvasRootObj.SetActive(false);

            // Always pair every BlockInput(true) with BlockInput(false) — Jotunn uses a reference counter (InputBlockRequests)!
            if (s_hasInputBlock)
            {
                s_hasInputBlock = false;
                GUIManager.BlockInput(false);
            }

            if (RPClassSelectionUI.IsOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public static void DestroyUI()
        {
            s_isOpen = false;
            s_isPreviewMode = false;
            if (s_hasInputBlock)
            {
                s_hasInputBlock = false;
                GUIManager.BlockInput(false);
            }
            if (s_canvasRootObj != null)
            {
                UnityEngine.Object.Destroy(s_canvasRootObj);
                s_canvasRootObj = null;
                s_rootOverlay = null;
            }
            s_nodeWidgets.Clear();
            s_edgeWidgets.Clear();
            s_singleRootWidget = null;
        }

        public static void UpdateTick()
        {
            if (!IsOpen)
            {
                if (s_hasInputBlock)
                {
                    s_hasInputBlock = false;
                    s_isOpen = false;
                    GUIManager.BlockInput(false);
                }
                return;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            float pulse = 0.86f + Mathf.Sin(Time.unscaledTime * 3.2f) * 0.14f;
            float ringScale = 1.0f + Mathf.Sin(Time.unscaledTime * 3.2f) * 0.035f;

            if (!s_isPreviewMode && s_progBorderImg != null && Player.m_localPlayer != null &&
                RPClassProgressionManager.IsAtXpCapWaitingForBreakthrough(Player.m_localPlayer))
            {
                bool hasTrophy = RPClassProgressionManager.CanPerformBreakthrough(Player.m_localPlayer);
                float glow = 0.72f + Mathf.Sin(Time.unscaledTime * 5.0f) * 0.28f;
                s_progBorderImg.color = hasTrophy
                    ? new Color(1.0f, 0.86f, 0.30f, glow)
                    : new Color(0.92f, 0.62f, 0.24f, 0.88f);
            }

            if (RPClassEvolutionManager.IsFullTreeImplementedForClass(s_displayClass))
            {
                NodeWidget selNw;
                if (!string.IsNullOrEmpty(s_selectedNodeId) && s_nodeWidgets.TryGetValue(s_selectedNodeId, out selNw))
                {
                    if (selNw.SelectionRingImg != null && selNw.SelectionRingImg.gameObject.activeSelf)
                    {
                        selNw.SelectionRingImg.rectTransform.localScale = new Vector3(ringScale, ringScale, 1f);
                    }
                }

                for (int i = 0; i < s_edgeWidgets.Count; i++)
                {
                    EdgeWidget ew = s_edgeWidgets[i];
                    if (ew.CurrentlyUnlocked && ew.CoreBeamImg != null)
                    {
                        Color c = ew.BaseUnlockedColor;
                        c.a = Mathf.Clamp01(ew.BaseUnlockedColor.a * pulse);
                        ew.CoreBeamImg.color = c;
                    }
                }
            }
            else if (s_singleRootWidget != null && s_singleRootWidget.SelectionRingImg != null && s_singleRootWidget.SelectionRingImg.gameObject.activeSelf)
            {
                s_singleRootWidget.SelectionRingImg.rectTransform.localScale = new Vector3(ringScale, ringScale, 1f);
            }

            if (Time.unscaledTime >= s_ignoreEscapeUntilTime && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
        }

        /// <summary>
        /// Symmetrically centered Constellation Coordinates inside the carved Yggdrasil Runestone Slab
        /// (top of Root = +314, bottom of Ult ribbons = -314, Relic1 dead-center on Yggdrasil at (0, +2), zero top text banners!).
        /// </summary>
        private static Vector2 GetConstellationNodePosition(string nodeId)
        {
            switch (nodeId)
            {
                case RPClassEvolutionManager.NodeRoot:   return new Vector2(0f, 264f);

                // Left Crescent Wing: Fury Berserker
                case RPClassEvolutionManager.NodeA1:     return new Vector2(-216f, 134f);
                case RPClassEvolutionManager.NodeA2:     return new Vector2(-302f, 2f);
                case RPClassEvolutionManager.NodeA3:     return new Vector2(-252f, -132f);
                case RPClassEvolutionManager.NodeUltA:   return new Vector2(-176f, -252f);

                // Central Runic Pillar: Class Relic Spine (dead-center on Yggdrasil trunk!)
                case RPClassEvolutionManager.NodeRelic1: return new Vector2(0f, 2f);
                case RPClassEvolutionManager.NodeRelic2: return new Vector2(0f, -132f);

                // Right Crescent Wing: Titan Crusher
                case RPClassEvolutionManager.NodeB1:     return new Vector2(216f, 134f);
                case RPClassEvolutionManager.NodeB2:     return new Vector2(302f, 2f);
                case RPClassEvolutionManager.NodeB3:     return new Vector2(252f, -132f);
                case RPClassEvolutionManager.NodeUltB:   return new Vector2(176f, -252f);

                default: return Vector2.zero;
            }
        }

        private static void EnsureBuilt()
        {
            if (s_rootOverlay != null) return;
            RPClassEvolutionManager.EnsureDefinitions();

            s_canvasRootObj = new GameObject("Coarstal_RPClassTreeCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            UnityEngine.Object.DontDestroyOnLoad(s_canvasRootObj);

            if (GUIManager.CustomGUIFront != null)
            {
                s_canvasRootObj.layer = GUIManager.CustomGUIFront.layer;
            }

            s_dedicatedCanvas = s_canvasRootObj.GetComponent<Canvas>();
            s_dedicatedCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            s_dedicatedCanvas.pixelPerfect = true;
            // Higher than RPClassSelectionUI (2500) so OpenPreview renders cleanly right on top of Class Selection!
            s_dedicatedCanvas.sortingOrder = 2525;

            s_canvasScaler = s_canvasRootObj.GetComponent<CanvasScaler>();
            s_canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s_canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
            s_canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Shrink;

            // Dark Vignette Backdrop
            s_rootOverlay = new GameObject("Coarstal_RPClassTreeOverlay", typeof(RectTransform), typeof(Image));
            s_rootOverlay.transform.SetParent(s_canvasRootObj.transform, false);
            RectTransform overlayRt = s_rootOverlay.GetComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;
            s_rootOverlay.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.02f, 0.88f);

            // Main Valheim Woodpanel (1400 x 936)
            GameObject mainPanel = GUIManager.Instance.CreateWoodpanel(
                s_rootOverlay.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                1400f,
                936f,
                false);

            Font norseBold = GUIManager.Instance.NorseBold != null ? GUIManager.Instance.NorseBold : GUIManager.Instance.AveriaSerifBold;
            Font averia = GUIManager.Instance.AveriaSerif != null ? GUIManager.Instance.AveriaSerif : Resources.GetBuiltinResource<Font>("Arial.ttf");
            Font averiaBold = GUIManager.Instance.AveriaSerifBold != null ? GUIManager.Instance.AveriaSerifBold : averia;

            // Header Title
            GameObject titleObj = GUIManager.Instance.CreateText(
                "", mainPanel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(316f, -38f),
                norseBold, 32, new Color(1.0f, 0.84f, 0.40f, 1f), true, Color.black, 560f, 46f, false);
            s_headerTitleText = titleObj.GetComponent<Text>();
            s_headerTitleText.alignment = TextAnchor.MiddleLeft;

            // Center-Right Class Level XP Bar & Trophy Breakthrough Plaque
            GameObject progInner = CreateFramedBox(
                mainPanel.transform,
                new Vector2(142f, 428f),
                new Vector2(456f, 40f),
                new Color(0.08f, 0.07f, 0.06f, 0.96f),
                new Color(0.70f, 0.54f, 0.26f, 0.92f));
            s_progOuterObj = progInner.transform.parent.gameObject;
            s_progBorderImg = s_progOuterObj.GetComponent<Image>();

            GameObject progFillObj = new GameObject("ClassXpFill", typeof(RectTransform), typeof(Image));
            progFillObj.transform.SetParent(progInner.transform, false);
            s_progFillRt = progFillObj.GetComponent<RectTransform>();
            s_progFillRt.anchorMin = new Vector2(0f, 0f);
            s_progFillRt.anchorMax = new Vector2(0f, 1f);
            s_progFillRt.offsetMin = new Vector2(1f, 1f);
            s_progFillRt.offsetMax = new Vector2(-1f, -1f);
            s_progFillImg = progFillObj.GetComponent<Image>();
            s_progFillImg.color = new Color(0.68f, 0.46f, 0.14f, 0.72f);
            s_progFillImg.raycastTarget = false;

            GameObject trophyIconObj = new GameObject("BreakthroughTrophyIcon", typeof(RectTransform), typeof(Image));
            trophyIconObj.transform.SetParent(progInner.transform, false);
            RectTransform tirt = trophyIconObj.GetComponent<RectTransform>();
            tirt.anchorMin = new Vector2(0f, 0.5f);
            tirt.anchorMax = new Vector2(0f, 0.5f);
            tirt.pivot = new Vector2(0f, 0.5f);
            tirt.anchoredPosition = new Vector2(6f, 0f);
            tirt.sizeDelta = new Vector2(30f, 30f);
            s_progTrophyIconImg = trophyIconObj.GetComponent<Image>();
            s_progTrophyIconImg.preserveAspect = true;
            s_progTrophyIconImg.raycastTarget = false;

            s_progStatusText = CreateSimpleLabel(
                progInner.transform,
                new Vector2(16f, 0f),
                new Vector2(404f, 36f),
                averiaBold,
                13,
                new Color(0.98f, 0.93f, 0.82f, 1f),
                TextAnchor.MiddleCenter);
            s_progStatusText.supportRichText = true;

            s_progBreakthroughBtn = progInner.AddComponent<Button>();
            s_progBreakthroughBtn.transition = Selectable.Transition.None;
            s_progBreakthroughBtn.onClick.AddListener(OnBreakthroughClicked);

            // Forged Gold Points / Preview Plaque in Top-Right Header
            GameObject ptsPlaque = CreateFramedBox(
                mainPanel.transform,
                new Vector2(522f, 428f),
                new Vector2(272f, 40f),
                new Color(0.11f, 0.09f, 0.07f, 0.94f),
                new Color(0.76f, 0.58f, 0.28f, 0.92f));
            s_pointsText = CreateSimpleLabel(ptsPlaque.transform, Vector2.zero, new Vector2(258f, 36f), averiaBold, 16, new Color(1.0f, 0.88f, 0.50f, 1f), TextAnchor.MiddleCenter);

            // Left Carved Viking Runestone Board (896 x 776)
            GameObject leftBoard = CreateFramedBox(
                mainPanel.transform,
                new Vector2(-216f, -34f),
                new Vector2(896f, 776f),
                new Color(0.06f, 0.06f, 0.06f, 0.98f),
                new Color(0.64f, 0.48f, 0.24f, 0.94f));

            Sprite stoneBg = RPIcons.GetTreeBoardBgSprite();
            if (stoneBg != null)
            {
                GameObject bgTexObj = new GameObject("YggdrasilRunestoneSlab", typeof(RectTransform), typeof(Image));
                bgTexObj.transform.SetParent(leftBoard.transform, false);
                RectTransform bgRt = bgTexObj.GetComponent<RectTransform>();
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.offsetMin = Vector2.zero;
                bgRt.offsetMax = Vector2.zero;
                Image bgImg = bgTexObj.GetComponent<Image>();
                bgImg.sprite = stoneBg;
                bgImg.color = new Color(0.88f, 0.86f, 0.84f, 0.96f);
                bgImg.raycastTarget = false;
            }

            // A) Full Warrior 11-Node Constellation Container (cleanly centered — NO top text headers!)
            s_warriorConstellationRoot = new GameObject("WarriorConstellationRoot", typeof(RectTransform));
            s_warriorConstellationRoot.transform.SetParent(leftBoard.transform, false);
            RectTransform treeContentRt = s_warriorConstellationRoot.GetComponent<RectTransform>();
            treeContentRt.anchorMin = new Vector2(0.5f, 0.5f);
            treeContentRt.anchorMax = new Vector2(0.5f, 0.5f);
            treeContentRt.sizeDelta = new Vector2(896f, 776f);
            treeContentRt.anchoredPosition = Vector2.zero;

            GameObject edgeLayer = new GameObject("RunicConduitsLayer", typeof(RectTransform));
            edgeLayer.transform.SetParent(s_warriorConstellationRoot.transform, false);

            GameObject nodeLayer = new GameObject("MedallionsLayer", typeof(RectTransform));
            nodeLayer.transform.SetParent(s_warriorConstellationRoot.transform, false);

            s_nodeWidgets.Clear();
            List<RPEvolutionNodeDef> warDefs = RPClassEvolutionManager.GetClassNodes(RPClassType.Warrior);
            if (warDefs != null)
            {
                for (int i = 0; i < warDefs.Count; i++)
                {
                    RPEvolutionNodeDef def = warDefs[i];
                    Vector2 pos = GetConstellationNodePosition(def.Id);
                    NodeWidget nw = CreateMedallionNode(nodeLayer.transform, def, pos, averiaBold);
                    s_nodeWidgets[def.Id] = nw;
                }
            }

            s_edgeWidgets.Clear();
            for (int i = 0; i < RPClassEvolutionManager.StandardTreeEdges.Length; i++)
            {
                string fromId = RPClassEvolutionManager.StandardTreeEdges[i][0];
                string toId = RPClassEvolutionManager.StandardTreeEdges[i][1];
                NodeWidget nFrom;
                NodeWidget nTo;
                if (s_nodeWidgets.TryGetValue(fromId, out nFrom) && s_nodeWidgets.TryGetValue(toId, out nTo))
                {
                    EdgeWidget ew = CreateRunicConduit(edgeLayer.transform, fromId, toId, nFrom.CenterPos, nTo.CenterPos);
                    s_edgeWidgets.Add(ew);
                }
            }

            // B) Root-Passive + WIP Notice Container for the other 5 classes (so their Root Passive is also unlockable for 1 point!)
            s_singleRootModeContainer = new GameObject("SingleRootModeContainer", typeof(RectTransform));
            s_singleRootModeContainer.transform.SetParent(leftBoard.transform, false);
            RectTransform singleRt = s_singleRootModeContainer.GetComponent<RectTransform>();
            singleRt.anchorMin = new Vector2(0.5f, 0.5f);
            singleRt.anchorMax = new Vector2(0.5f, 0.5f);
            singleRt.sizeDelta = new Vector2(896f, 776f);
            singleRt.anchoredPosition = Vector2.zero;

            RPEvolutionNodeDef dummyRoot = new RPEvolutionNodeDef
            {
                Id = RPClassEvolutionManager.NodeRoot,
                Tier = 0,
                Column = 1,
                Kind = RPEvolutionNodeKind.Root,
                TitleToken = "",
                SubtitleToken = "",
                DescToken = "",
                IconKey = "war_root"
            };
            s_singleRootWidget = CreateMedallionNode(s_singleRootModeContainer.transform, dummyRoot, new Vector2(0f, 120f), averiaBold);

            s_wipNoticeText = CreateSimpleLabel(
                s_singleRootModeContainer.transform,
                new Vector2(0f, -72f),
                new Vector2(680f, 130f),
                averiaBold,
                19,
                new Color(0.92f, 0.86f, 0.74f, 1f),
                TextAnchor.MiddleCenter);

            // Right Lore & Forge Showcase Panel (416 x 776)
            GameObject rightPanel = CreateFramedBox(
                mainPanel.transform,
                new Vector2(452f, -34f),
                new Vector2(416f, 776f),
                new Color(0.08f, 0.07f, 0.06f, 0.97f),
                new Color(0.68f, 0.52f, 0.26f, 0.94f));

            CreateCornerPip(rightPanel.transform, new Vector2(-196f, 376f));
            CreateCornerPip(rightPanel.transform, new Vector2(196f, 376f));
            CreateCornerPip(rightPanel.transform, new Vector2(-196f, -376f));
            CreateCornerPip(rightPanel.transform, new Vector2(196f, -376f));

            GameObject inspGlowGo = new GameObject("InspectorGlow", typeof(RectTransform), typeof(Image));
            inspGlowGo.transform.SetParent(rightPanel.transform, false);
            RectTransform igr = inspGlowGo.GetComponent<RectTransform>();
            igr.anchoredPosition = new Vector2(0f, 300f);
            igr.sizeDelta = new Vector2(168f, 168f);
            s_inspGlowImg = inspGlowGo.GetComponent<Image>();
            s_inspGlowImg.sprite = RPIcons.GetRadialGlowSprite();
            s_inspGlowImg.color = new Color(1.0f, 0.62f, 0.22f, 0.34f);
            s_inspGlowImg.raycastTarget = false;

            GameObject inspFrameGo = new GameObject("InspectorMedallionFrame", typeof(RectTransform), typeof(Image));
            inspFrameGo.transform.SetParent(rightPanel.transform, false);
            RectTransform ifr = inspFrameGo.GetComponent<RectTransform>();
            ifr.anchoredPosition = new Vector2(0f, 300f);
            ifr.sizeDelta = new Vector2(108f, 108f);
            s_inspFrameImg = inspFrameGo.GetComponent<Image>();
            s_inspFrameImg.sprite = RPIcons.GetMedallionFrameSprite(2, 2);
            s_inspFrameImg.preserveAspect = true;
            s_inspFrameImg.raycastTarget = false;

            GameObject inspArtGo = new GameObject("InspectorArtwork", typeof(RectTransform), typeof(Image));
            inspArtGo.transform.SetParent(inspFrameGo.transform, false);
            RectTransform iar = inspArtGo.GetComponent<RectTransform>();
            iar.anchoredPosition = Vector2.zero;
            iar.sizeDelta = new Vector2(82f, 82f);
            s_inspIconImg = inspArtGo.GetComponent<Image>();
            s_inspIconImg.preserveAspect = true;
            s_inspIconImg.raycastTarget = false;

            s_inspKindText = CreateSimpleLabel(rightPanel.transform, new Vector2(0f, 226f), new Vector2(372f, 24f), averiaBold, 14, new Color(0.98f, 0.80f, 0.38f, 1f), TextAnchor.MiddleCenter);
            s_inspTitleText = CreateSimpleLabel(rightPanel.transform, new Vector2(0f, 196f), new Vector2(380f, 32f), averiaBold, 21, Color.white, TextAnchor.MiddleCenter);
            s_inspSubText = CreateSimpleLabel(rightPanel.transform, new Vector2(0f, 168f), new Vector2(372f, 24f), averia, 15, new Color(0.80f, 0.74f, 0.64f, 1f), TextAnchor.MiddleCenter);

            GameObject div = new GameObject("NordicDivider", typeof(RectTransform), typeof(Image));
            div.transform.SetParent(rightPanel.transform, false);
            RectTransform divRt = div.GetComponent<RectTransform>();
            divRt.anchoredPosition = new Vector2(0f, 146f);
            divRt.sizeDelta = new Vector2(356f, 2f);
            div.GetComponent<Image>().color = new Color(0.68f, 0.52f, 0.26f, 0.65f);
            CreateCornerPip(rightPanel.transform, new Vector2(0f, 146f));

            s_inspDescText = CreateSimpleLabel(rightPanel.transform, new Vector2(0f, -18f), new Vector2(364f, 292f), averia, 16, new Color(0.94f, 0.91f, 0.85f, 1f), TextAnchor.UpperLeft);
            s_inspDescText.supportRichText = true;
            s_inspDescText.lineSpacing = 1.18f;

            GameObject learnBtnObj = GUIManager.Instance.CreateButton(
                "", rightPanel.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f),
                364f, 48f);
            s_learnBtn = learnBtnObj.GetComponent<Button>();
            s_learnBtnText = learnBtnObj.GetComponentInChildren<Text>();
            if (s_learnBtnText != null) s_learnBtnText.fontSize = 17;
            s_learnBtn.onClick.AddListener(OnLearnClicked);

            GameObject respecBtnObj = GUIManager.Instance.CreateButton(
                "", rightPanel.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 92f),
                364f, 44f);
            s_respecBtn = respecBtnObj.GetComponent<Button>();
            s_respecBtnText = respecBtnObj.GetComponentInChildren<Text>();
            if (s_respecBtnText != null) s_respecBtnText.fontSize = 16;
            s_respecBtn.onClick.AddListener(OnRespecClicked);

            GameObject closeBtnObj = GUIManager.Instance.CreateButton(
                "", rightPanel.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f),
                364f, 42f);
            s_closeBtn = closeBtnObj.GetComponent<Button>();
            s_closeBtnText = closeBtnObj.GetComponentInChildren<Text>();
            if (s_closeBtnText != null) s_closeBtnText.fontSize = 16;
            s_closeBtn.onClick.AddListener(Close);
        }

        private static void CreateCornerPip(Transform parent, Vector2 anchoredPos)
        {
            GameObject pip = new GameObject("RunePip", typeof(RectTransform), typeof(Image));
            pip.transform.SetParent(parent, false);
            RectTransform rt = pip.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(14f, 14f);
            Image img = pip.GetComponent<Image>();
            img.sprite = RPIcons.GetDiamondPipSprite();
            img.raycastTarget = false;
        }

        private static NodeWidget CreateMedallionNode(Transform parent, RPEvolutionNodeDef def, Vector2 centerPos, Font boldFont)
        {
            int shapeKind = 0;
            float medSize = 76f;
            if (def.Kind == RPEvolutionNodeKind.Relic || def.Kind == RPEvolutionNodeKind.RelicUpgrade)
            {
                shapeKind = 1;
                medSize = 84f;
            }
            else if (def.Kind == RPEvolutionNodeKind.Ultimate)
            {
                shapeKind = 2;
                medSize = 94f;
            }
            else if (def.Kind == RPEvolutionNodeKind.Root)
            {
                shapeKind = 2;
                medSize = 90f;
            }

            GameObject rootGo = new GameObject("Medallion_" + def.Id, typeof(RectTransform), typeof(Image), typeof(Button));
            rootGo.transform.SetParent(parent, false);
            RectTransform rootRt = rootGo.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0.5f, 0.5f);
            rootRt.anchorMax = new Vector2(0.5f, 0.5f);
            rootRt.anchoredPosition = centerPos;
            rootRt.sizeDelta = new Vector2(medSize + 24f, medSize + 36f);
            Image hitImg = rootGo.GetComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0.001f);

            GameObject glowGo = new GameObject("GlowHalo", typeof(RectTransform), typeof(Image));
            glowGo.transform.SetParent(rootGo.transform, false);
            RectTransform glowRt = glowGo.GetComponent<RectTransform>();
            glowRt.anchoredPosition = new Vector2(0f, 6f);
            glowRt.sizeDelta = new Vector2(medSize * 1.62f, medSize * 1.62f);
            Image glowImg = glowGo.GetComponent<Image>();
            glowImg.sprite = RPIcons.GetRadialGlowSprite();
            glowImg.raycastTarget = false;

            GameObject selRingGo = new GameObject("SelectionRing", typeof(RectTransform), typeof(Image));
            selRingGo.transform.SetParent(rootGo.transform, false);
            RectTransform selRingRt = selRingGo.GetComponent<RectTransform>();
            selRingRt.anchoredPosition = new Vector2(0f, 6f);
            selRingRt.sizeDelta = new Vector2(medSize + 14f, medSize + 14f);
            Image selRingImg = selRingGo.GetComponent<Image>();
            selRingImg.sprite = RPIcons.GetMedallionFrameSprite(shapeKind, 4);
            selRingImg.color = new Color(1.0f, 0.92f, 0.55f, 0.92f);
            selRingImg.raycastTarget = false;

            GameObject frameGo = new GameObject("MedallionFrame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(rootGo.transform, false);
            RectTransform frameRt = frameGo.GetComponent<RectTransform>();
            frameRt.anchoredPosition = new Vector2(0f, 6f);
            frameRt.sizeDelta = new Vector2(medSize, medSize);
            Image frameImg = frameGo.GetComponent<Image>();
            frameImg.sprite = RPIcons.GetMedallionFrameSprite(shapeKind, 0);
            frameImg.preserveAspect = true;
            frameImg.raycastTarget = false;

            GameObject artGo = new GameObject("Artwork", typeof(RectTransform), typeof(Image));
            artGo.transform.SetParent(frameGo.transform, false);
            RectTransform artRt = artGo.GetComponent<RectTransform>();
            artRt.anchoredPosition = Vector2.zero;
            float artSize = medSize * 0.78f;
            artRt.sizeDelta = new Vector2(artSize, artSize);
            Image artImg = artGo.GetComponent<Image>();
            artImg.sprite = RPIcons.GetEvolutionNodeIcon(def.IconKey);
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;

            float ribbonW = (def.Kind == RPEvolutionNodeKind.Ultimate) ? 196f : 178f;
            float ribbonH = 26f;
            float ribbonY = 6f - (medSize * 0.5f) - 9f;

            GameObject ribBorderGo = new GameObject("RibbonBorder", typeof(RectTransform), typeof(Image));
            ribBorderGo.transform.SetParent(rootGo.transform, false);
            RectTransform ribBorderRt = ribBorderGo.GetComponent<RectTransform>();
            ribBorderRt.anchoredPosition = new Vector2(0f, ribbonY);
            ribBorderRt.sizeDelta = new Vector2(ribbonW, ribbonH);
            Image ribBorderImg = ribBorderGo.GetComponent<Image>();
            ribBorderImg.raycastTarget = false;

            GameObject ribBgGo = new GameObject("RibbonBg", typeof(RectTransform), typeof(Image));
            ribBgGo.transform.SetParent(ribBorderGo.transform, false);
            RectTransform ribBgRt = ribBgGo.GetComponent<RectTransform>();
            ribBgRt.anchorMin = Vector2.zero;
            ribBgRt.anchorMax = Vector2.one;
            ribBgRt.offsetMin = new Vector2(1.5f, 1.5f);
            ribBgRt.offsetMax = new Vector2(-1.5f, -1.5f);
            Image ribBgImg = ribBgGo.GetComponent<Image>();
            ribBgImg.raycastTarget = false;

            Text titleTxt = CreateSimpleLabel(ribBgGo.transform, Vector2.zero, new Vector2(ribbonW - 8f, ribbonH + 6f), boldFont, 12, Color.white, TextAnchor.MiddleCenter);
            titleTxt.supportRichText = true;

            string capturedId = def.Id;
            Button btn = rootGo.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(delegate ()
            {
                OnNodeCardClicked(capturedId);
            });

            return new NodeWidget
            {
                Def = def,
                RootRt = rootRt,
                GlowHaloImg = glowImg,
                SelectionRingImg = selRingImg,
                MedallionFrameImg = frameImg,
                ArtworkImg = artImg,
                RibbonBorderImg = ribBorderImg,
                RibbonBgImg = ribBgImg,
                TitleTxt = titleTxt,
                CenterPos = centerPos + new Vector2(0f, 6f),
                ShapeKind = shapeKind,
                BaseSize = medSize
            };
        }

        private static EdgeWidget CreateRunicConduit(Transform parent, string fromId, string toId, Vector2 p1, Vector2 p2)
        {
            Vector2 diff = p2 - p1;
            float dist = diff.magnitude;
            float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
            Vector2 mid = (p1 + p2) * 0.5f;

            GameObject grooveObj = new GameObject("ConduitGroove", typeof(RectTransform), typeof(Image));
            grooveObj.transform.SetParent(parent, false);
            RectTransform grt = grooveObj.GetComponent<RectTransform>();
            grt.anchorMin = new Vector2(0.5f, 0.5f);
            grt.anchorMax = new Vector2(0.5f, 0.5f);
            grt.anchoredPosition = mid;
            grt.sizeDelta = new Vector2(dist, 9.0f);
            grt.localRotation = Quaternion.Euler(0f, 0f, angle);
            Image grooveImg = grooveObj.GetComponent<Image>();
            grooveImg.color = new Color(0.05f, 0.04f, 0.04f, 0.88f);
            grooveImg.raycastTarget = false;

            GameObject coreObj = new GameObject("ConduitCore", typeof(RectTransform), typeof(Image));
            coreObj.transform.SetParent(parent, false);
            RectTransform crt = coreObj.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.5f);
            crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = mid;
            crt.sizeDelta = new Vector2(dist, 3.8f);
            crt.localRotation = Quaternion.Euler(0f, 0f, angle);
            Image coreImg = coreObj.GetComponent<Image>();
            coreImg.raycastTarget = false;

            GameObject pipObj = new GameObject("ConduitMidPip", typeof(RectTransform), typeof(Image));
            pipObj.transform.SetParent(parent, false);
            RectTransform prt = pipObj.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0.5f);
            prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = mid;
            prt.sizeDelta = new Vector2(14f, 14f);
            Image pipImg = pipObj.GetComponent<Image>();
            pipImg.sprite = RPIcons.GetDiamondPipSprite();
            pipImg.raycastTarget = false;

            return new EdgeWidget
            {
                FromId = fromId,
                ToId = toId,
                GrooveImg = grooveImg,
                CoreBeamImg = coreImg,
                MidPipImg = pipImg
            };
        }

        private static GameObject CreateFramedBox(Transform parent, Vector2 anchoredPos, Vector2 size, Color bgCol, Color borderCol)
        {
            GameObject borderObj = new GameObject("FramedBoxBorder", typeof(RectTransform), typeof(Image));
            borderObj.transform.SetParent(parent, false);
            RectTransform brt = borderObj.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0.5f);
            brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = anchoredPos;
            brt.sizeDelta = size;
            borderObj.GetComponent<Image>().color = borderCol;

            GameObject innerObj = new GameObject("FramedBoxInner", typeof(RectTransform), typeof(Image));
            innerObj.transform.SetParent(borderObj.transform, false);
            RectTransform irt = innerObj.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(2f, 2f);
            irt.offsetMax = new Vector2(-2f, -2f);
            innerObj.GetComponent<Image>().color = bgCol;
            return innerObj;
        }

        private static Text CreateSimpleLabel(Transform parent, Vector2 anchoredPos, Vector2 size, Font font, int fontSize, Color col, TextAnchor anchor)
        {
            GameObject go = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Text txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = col;
            txt.alignment = anchor;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.90f);
            ol.effectDistance = new Vector2(1.1f, -1.1f);
            return txt;
        }

        private static void OnNodeCardClicked(string nodeId)
        {
            float now = Time.unscaledTime;
            bool isDoubleClick = string.Equals(s_lastClickedNodeId, nodeId, StringComparison.Ordinal) && (now - s_lastClickTime < 0.35f);
            s_lastClickedNodeId = nodeId;
            s_lastClickTime = now;
            s_selectedNodeId = nodeId;

            if (isDoubleClick && !s_isPreviewMode)
            {
                OnLearnClicked();
                return;
            }
            RefreshAllVisuals();
        }

        private static void OnLearnClicked()
        {
            if (s_isPreviewMode) return;
            Player local = Player.m_localPlayer;
            if (local == null) return;
            if (RPClassEvolutionManager.TryUnlockNode(local, s_displayClass, s_selectedNodeId))
            {
                PlayUiFeedbackSfx(local);
            }
            RefreshAllVisuals();
        }

        private static void OnBreakthroughClicked()
        {
            if (s_isPreviewMode) return;
            Player local = Player.m_localPlayer;
            if (local == null) return;
            RPClassProgressionManager.TryPerformBreakthrough(local);
            RefreshAllVisuals();
        }

        private static void OnRespecClicked()
        {
            if (s_isPreviewMode) return;
            Player local = Player.m_localPlayer;
            if (local == null) return;
            if (RPClassEvolutionManager.TryRespecTree(local, s_displayClass, freeRespec: false))
            {
                PlayUiFeedbackSfx(local);
            }
            RefreshAllVisuals();
        }

        private static void PlayUiFeedbackSfx(Player local)
        {
            if (ZNetScene.instance == null || local == null) return;
            GameObject sfx = ZNetScene.instance.GetPrefab("sfx_gui_craftitem_cauldron_end");
            if (sfx == null) sfx = ZNetScene.instance.GetPrefab("sfx_coins_placed");
            if (sfx != null)
            {
                UnityEngine.Object.Instantiate(sfx, local.transform.position, Quaternion.identity);
            }
        }

        private static void ApplyMedallionVisualState(
            NodeWidget nw,
            RPEvolutionNodeDef def,
            bool unlocked,
            bool canUnlock,
            bool selected,
            bool previewMode,
            string relicKeyStr)
        {
            bool isRelic = def.Kind == RPEvolutionNodeKind.Relic || def.Kind == RPEvolutionNodeKind.RelicUpgrade;
            bool isBranchB = def.Column == 2;
            bool isKnight = s_displayClass == RPClassType.Knight;
            bool isThief = s_displayClass == RPClassType.Thief;
            bool isHunter = s_displayClass == RPClassType.Hunter;
            bool isSorcerer = s_displayClass == RPClassType.Sorcerer;
            bool isBeggar = s_displayClass == RPClassType.Beggar;

            int frameState = 0;
            if (unlocked)
            {
                if (isRelic) frameState = 4;
                else if (isBeggar) frameState = isBranchB ? 4 : 6;
                else if (isSorcerer) frameState = isBranchB ? 2 : 7;
                else if (isHunter) frameState = 6;
                else if (isThief) frameState = isBranchB ? 6 : 5;
                else if (isKnight) frameState = isBranchB ? 4 : 3;
                else frameState = isBranchB ? 3 : 2;
            }
            else if (canUnlock || previewMode)
            {
                frameState = 1; // Bronze showcase frame in preview or when available!
            }

            nw.MedallionFrameImg.sprite = RPIcons.GetMedallionFrameSprite(nw.ShapeKind, frameState);
            nw.ArtworkImg.sprite = RPIcons.GetEvolutionNodeIcon(def.IconKey);
            nw.SelectionRingImg.gameObject.SetActive(selected);

            if (unlocked)
            {
                nw.GlowHaloImg.gameObject.SetActive(true);
                if (isRelic)
                {
                    nw.GlowHaloImg.color = new Color(1.0f, 0.78f, 0.28f, 0.36f);
                }
                else if (isSorcerer)
                {
                    nw.GlowHaloImg.color = isBranchB
                        ? new Color(0.96f, 0.24f, 0.34f, 0.36f)
                        : new Color(0.24f, 0.86f, 1.0f, 0.38f);
                }
                else if (isBeggar)
                {
                    nw.GlowHaloImg.color = isBranchB
                        ? new Color(1.0f, 0.82f, 0.28f, 0.38f)
                        : new Color(0.38f, 0.96f, 0.56f, 0.36f);
                }
                else if (isHunter)
                {
                    nw.GlowHaloImg.color = isBranchB
                        ? new Color(0.24f, 0.96f, 0.78f, 0.34f)
                        : new Color(0.36f, 0.96f, 0.44f, 0.36f);
                }
                else if (isThief)
                {
                    nw.GlowHaloImg.color = isBranchB
                        ? new Color(0.32f, 0.96f, 0.44f, 0.34f)
                        : new Color(0.74f, 0.42f, 1.0f, 0.38f);
                }
                else if (isKnight)
                {
                    nw.GlowHaloImg.color = isBranchB
                        ? new Color(1.0f, 0.84f, 0.36f, 0.36f)
                        : new Color(0.68f, 0.86f, 1.0f, 0.34f);
                }
                else
                {
                    nw.GlowHaloImg.color = isBranchB
                        ? new Color(0.72f, 0.86f, 1.0f, 0.28f)
                        : new Color(0.98f, 0.30f, 0.18f, 0.38f);
                }

                nw.ArtworkImg.color = Color.white;
                if (isRelic)
                {
                    nw.RibbonBorderImg.color = new Color(0.88f, 0.68f, 0.28f, 0.96f);
                }
                else if (isThief)
                {
                    nw.RibbonBorderImg.color = isBranchB
                        ? new Color(0.36f, 0.78f, 0.42f, 0.94f)
                        : new Color(0.66f, 0.44f, 0.92f, 0.96f);
                }
                else if (isBeggar)
                {
                    nw.RibbonBorderImg.color = isBranchB
                        ? new Color(0.92f, 0.72f, 0.24f, 0.96f)
                        : new Color(0.34f, 0.80f, 0.48f, 0.94f);
                }
                else
                {
                    nw.RibbonBorderImg.color = isBranchB
                        ? new Color(0.68f, 0.76f, 0.88f, 0.94f)
                        : new Color(0.82f, 0.44f, 0.24f, 0.96f);
                }
                nw.RibbonBgImg.color = new Color(0.14f, 0.10f, 0.08f, 0.96f);

                string prefix = def.Kind == RPEvolutionNodeKind.Relic
                    ? "<color=#FFD878>[" + relicKeyStr + "] </color>"
                    : "<color=#7EE878>✓ </color>";
                nw.TitleTxt.text = prefix + Loc(def.TitleToken);
                nw.TitleTxt.color = new Color(1.0f, 0.96f, 0.88f, 1f);
            }
            else if (canUnlock || previewMode)
            {
                nw.GlowHaloImg.gameObject.SetActive(selected);
                nw.GlowHaloImg.color = new Color(0.96f, 0.78f, 0.36f, 0.26f);

                nw.ArtworkImg.color = previewMode ? Color.white : new Color(0.90f, 0.88f, 0.86f, 0.94f);
                nw.RibbonBorderImg.color = new Color(0.58f, 0.46f, 0.26f, 0.88f);
                nw.RibbonBgImg.color = new Color(0.10f, 0.09f, 0.08f, 0.94f);

                string prefix = (previewMode && def.Kind == RPEvolutionNodeKind.Relic)
                    ? "<color=#FFD878>[" + relicKeyStr + "] </color>"
                    : "";
                nw.TitleTxt.text = prefix + Loc(def.TitleToken);
                nw.TitleTxt.color = new Color(0.94f, 0.88f, 0.74f, 1f);
            }
            else
            {
                nw.GlowHaloImg.gameObject.SetActive(false);
                nw.ArtworkImg.color = new Color(0.42f, 0.40f, 0.40f, 0.72f);
                nw.RibbonBorderImg.color = new Color(0.24f, 0.22f, 0.21f, 0.78f);
                nw.RibbonBgImg.color = new Color(0.06f, 0.06f, 0.06f, 0.90f);
                nw.TitleTxt.text = Loc(def.TitleToken);
                nw.TitleTxt.color = new Color(0.56f, 0.53f, 0.50f, 0.84f);
            }
        }

        public static void RefreshAllVisuals()
        {
            if (s_rootOverlay == null) return;
            Player local = Player.m_localPlayer;

            RPClassType cls = s_displayClass;
            string clsName = Loc(RPClassConfig.GetClassToken(cls));
            s_headerTitleText.text = string.Format(Loc("$rp_tree_title"), clsName.ToUpperInvariant());

            if (s_isPreviewMode)
            {
                s_pointsText.text = Loc("$rp_tree_preview_mode");
                s_closeBtnText.text = Loc("$rp_tree_back_btn");
                if (s_progOuterObj != null) s_progOuterObj.SetActive(false);
            }
            else
            {
                int availPts = local != null ? RPClassEvolutionManager.GetAvailablePoints(local, cls) : 0;
                int maxPts = RPClassEvolutionManager.GetTotalMaxPoints(local);
                s_pointsText.text = string.Format(Loc("$rp_tree_points_fmt"), availPts, maxPts);
                s_closeBtnText.text = Loc("$rp_tree_close_btn");
                RefreshHeaderProgressionBar(local, cls);
            }

            int respecCost = RPClassConfig.TreeRespecCoinCost != null ? Mathf.Max(0, RPClassConfig.TreeRespecCoinCost.Value) : 250;
            s_respecBtnText.text = respecCost > 0
                ? string.Format(Loc("$rp_tree_respec_btn"), respecCost)
                : Loc("$rp_tree_respec_free_btn");

            string relicKeyStr = RPClassConfig.ClassRelicHotkey != null ? RPClassConfig.ClassRelicHotkey.Value.ToString() : "Z";

            bool fullTree = RPClassEvolutionManager.IsFullTreeImplementedForClass(cls);
            s_warriorConstellationRoot.SetActive(fullTree);
            s_singleRootModeContainer.SetActive(!fullTree);

            if (fullTree)
            {
                foreach (KeyValuePair<string, NodeWidget> kv in s_nodeWidgets)
                {
                    NodeWidget nw = kv.Value;
                    RPEvolutionNodeDef def = RPClassEvolutionManager.GetNodeDef(cls, kv.Key);
                    if (def == null) continue;
                    nw.Def = def;

                    bool unlocked = !s_isPreviewMode && local != null && RPClassEvolutionManager.IsNodeUnlocked(local, cls, def.Id);
                    string reason;
                    bool canUnlock = !s_isPreviewMode && local != null && RPClassEvolutionManager.CanUnlockNode(local, cls, def.Id, out reason);
                    bool selected = string.Equals(def.Id, s_selectedNodeId, StringComparison.Ordinal);

                    ApplyMedallionVisualState(nw, def, unlocked, canUnlock, selected, s_isPreviewMode, relicKeyStr);
                }

                for (int i = 0; i < s_edgeWidgets.Count; i++)
                {
                    EdgeWidget ew = s_edgeWidgets[i];
                    bool uFrom = !s_isPreviewMode && local != null && RPClassEvolutionManager.IsNodeUnlocked(local, cls, ew.FromId);
                    bool uTo = !s_isPreviewMode && local != null && RPClassEvolutionManager.IsNodeUnlocked(local, cls, ew.ToId);

                    bool isRelicEdge = ew.ToId.StartsWith("relic", StringComparison.Ordinal) || ew.FromId.StartsWith("relic", StringComparison.Ordinal);
                    bool isRightEdge = ew.ToId.StartsWith("b", StringComparison.Ordinal) || ew.ToId == RPClassEvolutionManager.NodeUltB;

                    if (uFrom && uTo)
                    {
                        ew.CurrentlyUnlocked = true;
                        Color activeCol;
                        if (isRelicEdge)
                        {
                            activeCol = new Color(1.0f, 0.82f, 0.34f, 0.96f);
                        }
                        else if (cls == RPClassType.Sorcerer)
                        {
                            activeCol = isRightEdge
                                ? new Color(0.98f, 0.28f, 0.38f, 0.96f)
                                : new Color(0.26f, 0.88f, 1.0f, 0.96f);
                        }
                        else if (cls == RPClassType.Beggar)
                        {
                            activeCol = isRightEdge
                                ? new Color(1.0f, 0.84f, 0.32f, 0.96f)
                                : new Color(0.42f, 0.96f, 0.58f, 0.96f);
                        }
                        else if (cls == RPClassType.Hunter)
                        {
                            activeCol = isRightEdge
                                ? new Color(0.28f, 0.96f, 0.78f, 0.96f)
                                : new Color(0.42f, 0.98f, 0.48f, 0.96f);
                        }
                        else if (cls == RPClassType.Thief)
                        {
                            activeCol = isRightEdge
                                ? new Color(0.36f, 0.96f, 0.46f, 0.96f)
                                : new Color(0.78f, 0.48f, 1.0f, 0.96f);
                        }
                        else if (cls == RPClassType.Knight)
                        {
                            activeCol = isRightEdge
                                ? new Color(1.0f, 0.86f, 0.42f, 0.96f)
                                : new Color(0.68f, 0.84f, 1.0f, 0.96f);
                        }
                        else
                        {
                            activeCol = isRightEdge
                                ? new Color(0.84f, 0.92f, 1.0f, 0.94f)
                                : new Color(1.0f, 0.42f, 0.24f, 0.96f);
                        }
                        ew.BaseUnlockedColor = activeCol;
                        ew.CoreBeamImg.color = activeCol;
                        ew.MidPipImg.gameObject.SetActive(true);
                        ew.MidPipImg.color = Color.white;
                    }
                    else if (uFrom || s_isPreviewMode)
                    {
                        ew.CurrentlyUnlocked = false;
                        ew.CoreBeamImg.color = new Color(0.68f, 0.54f, 0.30f, 0.50f);
                        ew.MidPipImg.gameObject.SetActive(true);
                        ew.MidPipImg.color = new Color(0.75f, 0.65f, 0.45f, 0.55f);
                    }
                    else
                    {
                        ew.CurrentlyUnlocked = false;
                        ew.CoreBeamImg.color = new Color(0.24f, 0.22f, 0.21f, 0.42f);
                        ew.MidPipImg.gameObject.SetActive(false);
                    }
                }
            }
            else
            {
                RPEvolutionNodeDef rootDef = RPClassEvolutionManager.GetNodeDef(cls, RPClassEvolutionManager.NodeRoot);
                s_selectedNodeId = RPClassEvolutionManager.NodeRoot;
                if (rootDef != null && s_singleRootWidget != null)
                {
                    s_singleRootWidget.Def = rootDef;
                    bool unlocked = !s_isPreviewMode && local != null && RPClassEvolutionManager.IsNodeUnlocked(local, cls, rootDef.Id);
                    string reason;
                    bool canUnlock = !s_isPreviewMode && local != null && RPClassEvolutionManager.CanUnlockNode(local, cls, rootDef.Id, out reason);
                    ApplyMedallionVisualState(s_singleRootWidget, rootDef, unlocked, canUnlock, true, s_isPreviewMode, relicKeyStr);
                }
                s_wipNoticeText.text = Loc("$rp_tree_wip_notice");
            }

            // Update Right Showcase Inspector
            RPEvolutionNodeDef selDef = RPClassEvolutionManager.GetNodeDef(cls, s_selectedNodeId);
            if (selDef == null) selDef = RPClassEvolutionManager.GetNodeDef(cls, RPClassEvolutionManager.NodeRoot);

            if (selDef != null)
            {
                bool selUnlocked = !s_isPreviewMode && local != null && RPClassEvolutionManager.IsNodeUnlocked(local, cls, selDef.Id);
                string blockReason = "";
                bool selCanUnlock = !s_isPreviewMode && local != null && RPClassEvolutionManager.CanUnlockNode(local, cls, selDef.Id, out blockReason);

                bool selRelic = selDef.Kind == RPEvolutionNodeKind.Relic || selDef.Kind == RPEvolutionNodeKind.RelicUpgrade;
                bool selBranchB = selDef.Column == 2;
                int selShape = selRelic ? 1 : ((selDef.Kind == RPEvolutionNodeKind.Ultimate || selDef.Kind == RPEvolutionNodeKind.Root) ? 2 : 0);
                int selFrameState = 1;
                if (selUnlocked)
                {
                    if (selRelic) selFrameState = 4;
                    else if (cls == RPClassType.Beggar) selFrameState = selBranchB ? 4 : 6;
                    else if (cls == RPClassType.Sorcerer) selFrameState = selBranchB ? 2 : 7;
                    else if (cls == RPClassType.Hunter) selFrameState = 6;
                    else if (cls == RPClassType.Thief) selFrameState = selBranchB ? 6 : 5;
                    else if (cls == RPClassType.Knight) selFrameState = selBranchB ? 4 : 3;
                    else selFrameState = selBranchB ? 3 : 2;
                }

                s_inspFrameImg.sprite = RPIcons.GetMedallionFrameSprite(selShape, selFrameState);
                s_inspIconImg.sprite = RPIcons.GetEvolutionNodeIcon(selDef.IconKey);
                s_inspIconImg.color = Color.white;

                if (selRelic)
                {
                    s_inspGlowImg.color = new Color(1.0f, 0.80f, 0.30f, 0.34f);
                }
                else if (cls == RPClassType.Sorcerer)
                {
                    s_inspGlowImg.color = selBranchB
                        ? new Color(0.96f, 0.24f, 0.34f, 0.36f)
                        : new Color(0.24f, 0.86f, 1.0f, 0.38f);
                }
                else if (cls == RPClassType.Beggar)
                {
                    s_inspGlowImg.color = selBranchB
                        ? new Color(1.0f, 0.82f, 0.28f, 0.36f)
                        : new Color(0.38f, 0.96f, 0.56f, 0.34f);
                }
                else if (cls == RPClassType.Hunter)
                {
                    s_inspGlowImg.color = selBranchB
                        ? new Color(0.24f, 0.96f, 0.78f, 0.34f)
                        : new Color(0.36f, 0.96f, 0.44f, 0.36f);
                }
                else if (cls == RPClassType.Thief)
                {
                    s_inspGlowImg.color = selBranchB
                        ? new Color(0.32f, 0.96f, 0.44f, 0.32f)
                        : new Color(0.76f, 0.44f, 1.0f, 0.36f);
                }
                else
                {
                    s_inspGlowImg.color = selBranchB
                        ? new Color(0.68f, 0.84f, 1.0f, 0.28f)
                        : new Color(0.98f, 0.34f, 0.20f, 0.34f);
                }

                s_inspKindText.text = GetKindLabel(selDef.Kind, relicKeyStr);
                s_inspTitleText.text = Loc(selDef.TitleToken);
                s_inspSubText.text = Loc(selDef.SubtitleToken);
                s_inspDescText.text = ColorizeStatHighlights(Loc(selDef.DescToken));

                if (s_isPreviewMode)
                {
                    s_learnBtn.gameObject.SetActive(true);
                    s_learnBtn.interactable = false;
                    s_learnBtnText.text = Loc("$rp_tree_preview_mode");
                    s_respecBtn.gameObject.SetActive(false);
                }
                else
                {
                    s_learnBtn.gameObject.SetActive(true);
                    s_respecBtn.gameObject.SetActive(true);
                    s_respecBtn.interactable = local != null && RPClassEvolutionManager.GetSpentPoints(local, cls) > 0;

                    if (selUnlocked)
                    {
                        s_learnBtn.interactable = false;
                        s_learnBtnText.text = "✓ " + Loc("$rp_tree_learned_badge");
                    }
                    else if (selCanUnlock)
                    {
                        s_learnBtn.interactable = true;
                        s_learnBtnText.text = Loc("$rp_tree_learn_btn");
                    }
                    else
                    {
                        s_learnBtn.interactable = false;
                        s_learnBtnText.text = !string.IsNullOrEmpty(blockReason) ? Loc(blockReason) : Loc("$rp_tree_locked_req");
                    }
                }
            }
        }

        private static string GetKindLabel(RPEvolutionNodeKind kind, string relicKeyStr)
        {
            switch (kind)
            {
                case RPEvolutionNodeKind.Root: return Loc("$rp_tree_root_badge");
                case RPEvolutionNodeKind.Relic: return string.Format(Loc("$rp_tree_kind_relic"), relicKeyStr);
                case RPEvolutionNodeKind.RelicUpgrade: return Loc("$rp_tree_kind_relic_up");
                case RPEvolutionNodeKind.Ultimate: return Loc("$rp_tree_kind_ult");
                default: return Loc("$rp_tree_kind_passive");
            }
        }

        // ====================================================================
        // 1. INVENTORY GUI (TAB) — CLASS TREE BUTTON BESIDE TOP-RIGHT INFO PANEL
        // ====================================================================
        [HarmonyPatch(typeof(InventoryGui), "Show")]
        public static class Patch_InventoryGui_Show_ClassTreeBtn
        {
            private static readonly FieldInfo s_infoField = typeof(InventoryGui).GetField("m_info", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            public static void Postfix(InventoryGui __instance)
            {
                if (__instance == null || s_infoField == null || GUIManager.Instance == null) return;
                RectTransform infoRt = s_infoField.GetValue(__instance) as RectTransform;
                if (infoRt == null) return;

                EnsureInventoryTreeButton(infoRt);
                RefreshInventoryTreeButton();
            }

            private static void EnsureInventoryTreeButton(RectTransform infoRt)
            {
                if (s_invTreeBtnRoot != null) return;

                Font averiaBold = GUIManager.Instance.AveriaSerifBold != null
                    ? GUIManager.Instance.AveriaSerifBold
                    : Resources.GetBuiltinResource<Font>("Arial.ttf");

                s_invTreeBtnRoot = GUIManager.Instance.CreateWoodpanel(
                    infoRt,
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(-10f, 0f),
                    192f,
                    66f,
                    false);
                RectTransform rt = s_invTreeBtnRoot.GetComponent<RectTransform>();
                rt.pivot = new Vector2(1f, 0.5f);
                rt.anchoredPosition = new Vector2(-10f, 0f);

                Button btn = s_invTreeBtnRoot.AddComponent<Button>();
                btn.onClick.AddListener(delegate ()
                {
                    Open();
                });

                GameObject iconObj = new GameObject("ClassEmblem", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(s_invTreeBtnRoot.transform, false);
                RectTransform iconRt = iconObj.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0f, 0.5f);
                iconRt.anchorMax = new Vector2(0f, 0.5f);
                iconRt.pivot = new Vector2(0f, 0.5f);
                iconRt.anchoredPosition = new Vector2(10f, 0f);
                iconRt.sizeDelta = new Vector2(46f, 46f);
                s_invTreeBtnIcon = iconObj.GetComponent<Image>();
                s_invTreeBtnIcon.preserveAspect = true;
                s_invTreeBtnIcon.raycastTarget = false;

                s_invTreeBtnLabel = CreateSimpleLabel(
                    s_invTreeBtnRoot.transform,
                    new Vector2(24f, 0f),
                    new Vector2(124f, 48f),
                    averiaBold,
                    14,
                    new Color(1.0f, 0.86f, 0.48f, 1f),
                    TextAnchor.MiddleCenter);

                s_invTreePointsBadgeObj = new GameObject("UnspentBadge", typeof(RectTransform), typeof(Image));
                s_invTreePointsBadgeObj.transform.SetParent(s_invTreeBtnRoot.transform, false);
                RectTransform badgeRt = s_invTreePointsBadgeObj.GetComponent<RectTransform>();
                badgeRt.anchorMin = new Vector2(1f, 1f);
                badgeRt.anchorMax = new Vector2(1f, 1f);
                badgeRt.pivot = new Vector2(0.5f, 0.5f);
                badgeRt.anchoredPosition = new Vector2(-6f, -6f);
                badgeRt.sizeDelta = new Vector2(24f, 24f);
                Image badgeImg = s_invTreePointsBadgeObj.GetComponent<Image>();
                badgeImg.color = new Color(0.84f, 0.24f, 0.18f, 0.98f);
                badgeImg.raycastTarget = false;

                s_invTreePointsBadgeText = CreateSimpleLabel(
                    s_invTreePointsBadgeObj.transform,
                    Vector2.zero,
                    new Vector2(24f, 24f),
                    averiaBold,
                    13,
                    Color.white,
                    TextAnchor.MiddleCenter);
            }

            private static void RefreshInventoryTreeButton()
            {
                if (s_invTreeBtnRoot == null) return;
                Player local = Player.m_localPlayer;
                if (local == null)
                {
                    s_invTreeBtnRoot.SetActive(false);
                    return;
                }

                RPClassType cls = RPPlayerClassManager.GetPlayerClass(local);
                if (cls == RPClassType.None)
                {
                    s_invTreeBtnRoot.SetActive(false);
                    return;
                }

                s_invTreeBtnRoot.SetActive(true);
                s_invTreeBtnIcon.sprite = RPIcons.GetClassIcon(cls);

                KeyCode hk = RPClassConfig.OpenClassTreeHotkey != null ? RPClassConfig.OpenClassTreeHotkey.Value : KeyCode.K;
                string hkSuffix = hk != KeyCode.None ? "\n<size=11><color=#D8C8A8>[" + hk.ToString() + "]</color></size>" : "";
                s_invTreeBtnLabel.supportRichText = true;
                s_invTreeBtnLabel.text = Loc("$rp_tree_btn_label") + hkSuffix;

                int unspent = RPClassEvolutionManager.GetAvailablePoints(local, cls);
                bool canBreakthrough = RPClassProgressionManager.CanPerformBreakthrough(local);
                Image badgeBg = s_invTreePointsBadgeObj.GetComponent<Image>();
                if (unspent > 0)
                {
                    s_invTreePointsBadgeObj.SetActive(true);
                    if (badgeBg != null) badgeBg.color = new Color(0.84f, 0.24f, 0.18f, 0.98f);
                    s_invTreePointsBadgeText.text = unspent.ToString();
                }
                else if (canBreakthrough)
                {
                    s_invTreePointsBadgeObj.SetActive(true);
                    if (badgeBg != null) badgeBg.color = new Color(0.92f, 0.70f, 0.16f, 0.98f);
                    s_invTreePointsBadgeText.text = "!";
                }
                else
                {
                    s_invTreePointsBadgeObj.SetActive(false);
                }
            }
        }

        // ====================================================================
        // 2. HUD CLASS RELIC [Z] ICON TUCKED SNUGLY BESIDE EIKTHYR / FORSAKEN POWER [F]
        // ====================================================================
        [HarmonyPatch(typeof(Hud), "UpdateGuardianPower")]
        public static class Patch_Hud_UpdateGuardianPower_ClassRelic
        {
            private static readonly FieldInfo s_gpRootField = typeof(Hud).GetField("m_gpRoot", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            private static readonly FieldInfo s_gpIconField = typeof(Hud).GetField("m_gpIcon", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            private static readonly FieldInfo s_gpNameField = typeof(Hud).GetField("m_gpName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            private static readonly FieldInfo s_gpCooldownField = typeof(Hud).GetField("m_gpCooldown", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            public static void Postfix(Hud __instance, Player player)
            {
                if (__instance == null || player == null || s_gpRootField == null) return;

                RectTransform gpRoot = s_gpRootField.GetValue(__instance) as RectTransform;
                if (gpRoot == null) return;

                RPClassType cls = RPPlayerClassManager.GetPlayerClass(player);
                bool showWarriorRelic = cls == RPClassType.Warrior &&
                                        RPClassEvolutionManager.HasWarriorNode(player, RPClassEvolutionManager.NodeRelic1);
                bool showKnightRelic = cls == RPClassType.Knight &&
                                       RPClassEvolutionManager.HasKnightNode(player, RPClassEvolutionManager.NodeRelic1);
                bool showThiefRelic = cls == RPClassType.Thief &&
                                      RPClassEvolutionManager.HasThiefNode(player, RPClassEvolutionManager.NodeRelic1);
                bool showHunterRelic = cls == RPClassType.Hunter &&
                                       RPClassEvolutionManager.HasHunterNode(player, RPClassEvolutionManager.NodeRelic1);
                bool showSorcererRelic = cls == RPClassType.Sorcerer &&
                                         RPClassEvolutionManager.HasSorcererNode(player, RPClassEvolutionManager.NodeRelic1);
                bool showBeggarRelic = cls == RPClassType.Beggar &&
                                       RPClassEvolutionManager.HasBeggarNode(player, RPClassEvolutionManager.NodeRelic1);

                if (!showWarriorRelic && !showKnightRelic && !showThiefRelic && !showHunterRelic && !showSorcererRelic && !showBeggarRelic)
                {
                    if (s_hudRelicRootObj != null && s_hudRelicRootObj.activeSelf)
                    {
                        s_hudRelicRootObj.SetActive(false);
                    }
                    return;
                }

                EnsureHudRelicClone(__instance, gpRoot);
                if (s_hudRelicRootObj == null || s_hudRelicRt == null) return;

                if (!s_hudRelicRootObj.activeSelf)
                {
                    s_hudRelicRootObj.SetActive(true);
                }

                Vector2 baseGpPos = gpRoot.anchoredPosition;
                Vector2 targetPos = gpRoot.gameObject.activeSelf
                    ? new Vector2(baseGpPos.x + 76f, baseGpPos.y)
                    : baseGpPos;

                if ((s_hudRelicRt.anchoredPosition - targetPos).sqrMagnitude > 0.05f)
                {
                    s_hudRelicRt.anchoredPosition = targetPos;
                }

                Sprite relicSprite;
                string hudTitleToken;
                float cdRem;
                float activeStanceRem = 0f;

                if (showBeggarRelic)
                {
                    bool begAwakened = RPClassEvolutionManager.HasBeggarNode(player, RPClassEvolutionManager.NodeRelic2);
                    relicSprite = RPIcons.GetEvolutionNodeIcon(begAwakened ? "beggar_relic2" : "beggar_relic1");
                    hudTitleToken = "$rp_beg_relic1_hud";
                    cdRem = RPBeggarEvolutionCombat.RelicCooldownRemaining;
                    activeStanceRem = 0f;
                }
                else if (showSorcererRelic)
                {
                    bool srcAwakened = RPClassEvolutionManager.HasSorcererNode(player, RPClassEvolutionManager.NodeRelic2);
                    relicSprite = RPIcons.GetEvolutionNodeIcon(srcAwakened ? "sorcerer_relic2" : "sorcerer_relic1");
                    hudTitleToken = "$rp_src_relic1_hud";
                    cdRem = RPSorcererEvolutionCombat.RelicCooldownRemaining;
                    activeStanceRem = RPSorcererEvolutionCombat.GetActiveArcaneShieldRemaining(player);
                }
                else if (showHunterRelic)
                {
                    bool hntAwakened = RPClassEvolutionManager.HasHunterNode(player, RPClassEvolutionManager.NodeRelic2);
                    relicSprite = RPIcons.GetEvolutionNodeIcon(hntAwakened ? "hunter_relic2" : "hunter_relic1");
                    hudTitleToken = "$rp_hnt_relic1_hud";
                    cdRem = RPHunterEvolutionCombat.RelicCooldownRemaining;
                    activeStanceRem = RPHunterEvolutionCombat.GetActiveDeadEyeRemaining(player);
                }
                else if (showThiefRelic)
                {
                    bool thfAwakened = RPClassEvolutionManager.HasThiefNode(player, RPClassEvolutionManager.NodeRelic2);
                    relicSprite = RPIcons.GetEvolutionNodeIcon(thfAwakened ? "thief_relic2" : "thief_relic1");
                    hudTitleToken = "$rp_thf_relic1_hud";
                    cdRem = RPThiefEvolutionCombat.RelicCooldownRemaining;
                    activeStanceRem = RPThiefEvolutionCombat.GetActiveUltimateEvasionRemaining(player);
                }
                else if (showKnightRelic)
                {
                    bool kntAwakened = RPClassEvolutionManager.HasKnightNode(player, RPClassEvolutionManager.NodeRelic2);
                    relicSprite = RPIcons.GetEvolutionNodeIcon(kntAwakened ? "knight_relic2" : "knight_relic1");
                    hudTitleToken = "$rp_knt_relic1_hud";
                    cdRem = RPKnightEvolutionCombat.RelicCooldownRemaining;
                    activeStanceRem = RPKnightEvolutionCombat.GetActiveUltimateDefenseRemaining(player);
                }
                else
                {
                    bool warAwakened = RPClassEvolutionManager.HasWarriorNode(player, RPClassEvolutionManager.NodeRelic2);
                    relicSprite = RPIcons.GetEvolutionNodeIcon(warAwakened ? "war_relic2" : "war_relic1");
                    hudTitleToken = "$rp_war_relic1_hud";
                    cdRem = RPWarriorEvolutionCombat.RelicCooldownRemaining;
                    activeStanceRem = RPWarriorEvolutionCombat.GetActiveBerserkerRageRemaining(player);
                }

                bool isStanceActive = activeStanceRem > 0.05f;
                bool ready = !isStanceActive && cdRem <= 0.05f;

                if (s_hudRelicIconImg != null)
                {
                    s_hudRelicIconImg.sprite = relicSprite;
                    s_hudRelicIconImg.preserveAspect = true;
                    s_hudRelicIconImg.color = (ready || isStanceActive)
                        ? Color.white
                        : new Color(0.45f, 0.44f, 0.44f, 0.78f);
                }

                if (s_hudRelicNameTmp != null)
                {
                    string keyLabel = RPClassConfig.ClassRelicHotkey != null ? RPClassConfig.ClassRelicHotkey.Value.ToString() : "Z";
                    s_hudRelicNameTmp.textWrappingMode = TextWrappingModes.NoWrap;
                    s_hudRelicNameTmp.overflowMode = TextOverflowModes.Overflow;
                    s_hudRelicNameTmp.text = "[" + keyLabel + "] " + Loc(hudTitleToken);
                }

                if (s_hudRelicCooldownTmp != null)
                {
                    if (isStanceActive)
                    {
                        s_hudRelicCooldownTmp.text = StatusEffect.GetTimeString(activeStanceRem, false, false);
                        s_hudRelicCooldownTmp.color = new Color(0.48f, 0.94f, 1.0f, 1f);
                    }
                    else if (ready)
                    {
                        s_hudRelicCooldownTmp.text = Loc("$rp_hud_relic_ready");
                        s_hudRelicCooldownTmp.color = new Color(1.0f, 0.80f, 0.38f, 1f);
                    }
                    else
                    {
                        s_hudRelicCooldownTmp.text = StatusEffect.GetTimeString(cdRem, false, false);
                        s_hudRelicCooldownTmp.color = new Color(0.88f, 0.88f, 0.88f, 0.95f);
                    }
                }
            }

            private static void EnsureHudRelicClone(Hud hud, RectTransform gpRoot)
            {
                if (s_hudRelicRootObj != null) return;
                if (gpRoot.parent == null) return;

                Image origIcon = s_gpIconField != null ? s_gpIconField.GetValue(hud) as Image : null;
                TMP_Text origName = s_gpNameField != null ? s_gpNameField.GetValue(hud) as TMP_Text : null;
                TMP_Text origCd = s_gpCooldownField != null ? s_gpCooldownField.GetValue(hud) as TMP_Text : null;

                s_hudRelicRootObj = UnityEngine.Object.Instantiate(gpRoot.gameObject, gpRoot.parent);
                s_hudRelicRootObj.name = "Coarstal_HudClassRelicRoot";
                s_hudRelicRt = s_hudRelicRootObj.GetComponent<RectTransform>();

                UIInputHandler[] handlers = s_hudRelicRootObj.GetComponentsInChildren<UIInputHandler>(true);
                for (int i = 0; i < handlers.Length; i++)
                {
                    UnityEngine.Object.Destroy(handlers[i]);
                }

                Transform[] allChildren = s_hudRelicRootObj.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allChildren.Length; i++)
                {
                    Transform tr = allChildren[i];
                    if (tr == null || tr == s_hudRelicRootObj.transform) continue;
                    string low = tr.name.ToLowerInvariant();
                    if (low.Contains("key") || low.Contains("hint") || low.Contains("hotkey"))
                    {
                        tr.gameObject.SetActive(false);
                    }
                }

                if (origIcon != null)
                {
                    Transform t = FindMirrorTransform(gpRoot, s_hudRelicRootObj.transform, origIcon.transform);
                    if (t != null) s_hudRelicIconImg = t.GetComponent<Image>();
                }
                if (origName != null)
                {
                    Transform t = FindMirrorTransform(gpRoot, s_hudRelicRootObj.transform, origName.transform);
                    if (t != null) s_hudRelicNameTmp = t.GetComponent<TMP_Text>();
                }
                if (origCd != null)
                {
                    Transform t = FindMirrorTransform(gpRoot, s_hudRelicRootObj.transform, origCd.transform);
                    if (t != null) s_hudRelicCooldownTmp = t.GetComponent<TMP_Text>();
                }
            }

            private static Transform FindMirrorTransform(Transform origRoot, Transform cloneRoot, Transform origTarget)
            {
                if (origTarget == origRoot) return cloneRoot;
                List<int> siblingIndices = new List<int>();
                Transform cur = origTarget;
                while (cur != null && cur != origRoot)
                {
                    siblingIndices.Add(cur.GetSiblingIndex());
                    cur = cur.parent;
                }
                if (cur != origRoot) return null;

                Transform result = cloneRoot;
                for (int i = siblingIndices.Count - 1; i >= 0; i--)
                {
                    int idx = siblingIndices[i];
                    if (idx < 0 || idx >= result.childCount) return null;
                    result = result.GetChild(idx);
                }
                return result;
            }
        }

        private static void RefreshHeaderProgressionBar(Player local, RPClassType cls)
        {
            if (s_progOuterObj == null) return;
            if (local == null || !RPClassProgressionManager.IsProgressionEnabled)
            {
                s_progOuterObj.SetActive(false);
                return;
            }

            s_progOuterObj.SetActive(true);
            int lv = RPClassProgressionManager.GetClassLevel(local);
            if (lv >= RPClassProgressionManager.MaxClassLevel)
            {
                s_progFillRt.anchorMax = new Vector2(1f, 1f);
                s_progFillImg.color = new Color(0.76f, 0.56f, 0.18f, 0.65f);
                s_progBorderImg.color = new Color(0.92f, 0.74f, 0.30f, 0.94f);
                s_progTrophyIconImg.sprite = RPIcons.GetClassIcon(cls);
                s_progTrophyIconImg.color = Color.white;
                s_progStatusText.text = string.Format(Loc("$rp_prog_tree_max"), RPClassProgressionManager.MaxClassLevel);
                s_progBreakthroughBtn.interactable = false;
                return;
            }

            int curXp = RPClassProgressionManager.GetCurrentXp(local);
            int reqXp = Mathf.Max(1, RPClassProgressionManager.GetRequiredXpForNextLevel(lv));
            float frac = Mathf.Clamp01((float)curXp / reqXp);
            s_progFillRt.anchorMax = new Vector2(frac, 1f);

            string trophyPrefab = RPClassProgressionManager.GetRequiredTrophyPrefabForNextLevel(lv);
            string trophyName = RPClassProgressionManager.GetLocalizedTrophyName(trophyPrefab);
            int haveTrophy = RPClassProgressionManager.CountTrophyInInventory(local, trophyPrefab);
            bool hasEnoughTrophy = local.NoCostCheat() || haveTrophy >= 1;

            Sprite trSprite = RPClassProgressionManager.GetTrophyIcon(trophyPrefab);
            s_progTrophyIconImg.sprite = trSprite != null ? trSprite : RPIcons.GetClassIcon(cls);
            s_progTrophyIconImg.color = hasEnoughTrophy ? Color.white : new Color(0.65f, 0.65f, 0.65f, 0.85f);

            if (curXp >= reqXp)
            {
                s_progBreakthroughBtn.interactable = true;
                if (hasEnoughTrophy)
                {
                    s_progFillImg.color = new Color(0.86f, 0.62f, 0.14f, 0.86f);
                    s_progStatusText.text = string.Format(Loc("$rp_prog_tree_btn_ready"), lv + 1, trophyName, Mathf.Min(99, haveTrophy));
                }
                else
                {
                    s_progFillImg.color = new Color(0.54f, 0.36f, 0.14f, 0.78f);
                    s_progStatusText.text = string.Format(Loc("$rp_prog_tree_need_trophy"), lv + 1, trophyName);
                }
            }
            else
            {
                s_progBreakthroughBtn.interactable = false;
                s_progBorderImg.color = new Color(0.68f, 0.52f, 0.26f, 0.90f);
                s_progFillImg.color = new Color(0.58f, 0.42f, 0.14f, 0.72f);
                string countTag = hasEnoughTrophy ? "<color=#80E878>1/1</color>" : "<color=#FF8878>0/1</color>";
                s_progStatusText.text = string.Format(Loc("$rp_prog_tree_filling"), lv, RPClassProgressionManager.MaxClassLevel, curXp, reqXp, trophyName, countTag);
            }
        }

        // ====================================================================
        // 3. HOTBAR CLASS XP BAR ABOVE SLOTS 1–8 (AUTO-HIDES AT MAX LEVEL 7)
        // ====================================================================
        [HarmonyPatch(typeof(HotkeyBar), "Update")]
        public static class Patch_HotkeyBar_Update_ClassXpBar
        {
            private static readonly FieldInfo s_elementsField = typeof(HotkeyBar).GetField("m_elements", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            private static readonly Type s_elemType = typeof(HotkeyBar).GetNestedType("ElementData", BindingFlags.NonPublic | BindingFlags.Public);
            private static readonly FieldInfo s_elemGoField = s_elemType != null ? s_elemType.GetField("m_go", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) : null;

            public static void Postfix(HotkeyBar __instance)
            {
                if (__instance == null || Hud.instance == null || Hud.instance.m_rootObject == null) return;
                if (!string.Equals(__instance.gameObject.name, "HotKeyBar", StringComparison.Ordinal)) return;
                if (!__instance.transform.IsChildOf(Hud.instance.m_rootObject.transform)) return;

                Player local = Player.m_localPlayer;
                if (local == null || local.IsDead() || !RPClassProgressionManager.IsProgressionEnabled)
                {
                    if (s_hotbarXpRootObj != null && s_hotbarXpRootObj.activeSelf) s_hotbarXpRootObj.SetActive(false);
                    return;
                }

                RPClassType cls = RPPlayerClassManager.GetPlayerClass(local);
                int lv = RPClassProgressionManager.GetClassLevel(local);
                if (cls == RPClassType.None || lv >= RPClassProgressionManager.MaxClassLevel)
                {
                    if (s_hotbarXpRootObj != null && s_hotbarXpRootObj.activeSelf) s_hotbarXpRootObj.SetActive(false);
                    return;
                }

                if (s_elementsField == null || s_elemGoField == null) return;
                System.Collections.IList elems = s_elementsField.GetValue(__instance) as System.Collections.IList;
                if (elems == null || elems.Count == 0)
                {
                    if (s_hotbarXpRootObj != null && s_hotbarXpRootObj.activeSelf) s_hotbarXpRootObj.SetActive(false);
                    return;
                }

                object firstElem = elems[0];
                object lastElem = elems[Mathf.Min(7, elems.Count - 1)];
                if (firstElem == null || lastElem == null) return;

                GameObject go0 = s_elemGoField.GetValue(firstElem) as GameObject;
                GameObject go7 = s_elemGoField.GetValue(lastElem) as GameObject;
                if (go0 == null || go7 == null) return;

                RectTransform rt0 = go0.GetComponent<RectTransform>();
                RectTransform rt7 = go7.GetComponent<RectTransform>();
                if (rt0 == null || rt7 == null) return;

                EnsureHotbarXpBarBuilt(__instance.transform);
                if (s_hotbarXpRootObj == null || s_hotbarXpRt == null) return;

                if (!s_hotbarXpRootObj.activeSelf) s_hotbarXpRootObj.SetActive(true);

                float leftX = rt0.localPosition.x + rt0.rect.xMin;
                float rightX = rt7.localPosition.x + rt7.rect.xMax;
                float topY = rt0.localPosition.y + rt0.rect.yMax;
                float barW = Mathf.Max(120f, rightX - leftX);

                Vector3 targetLocalPos = new Vector3(leftX, topY + 4f, 0f);
                if ((s_hotbarXpRt.localPosition - targetLocalPos).sqrMagnitude > 0.05f)
                {
                    s_hotbarXpRt.localPosition = targetLocalPos;
                }
                Vector2 targetSize = new Vector2(barW, 15f);
                if ((s_hotbarXpRt.sizeDelta - targetSize).sqrMagnitude > 0.05f)
                {
                    s_hotbarXpRt.sizeDelta = targetSize;
                }

                int curXp = RPClassProgressionManager.GetCurrentXp(local);
                int reqXp = Mathf.Max(1, RPClassProgressionManager.GetRequiredXpForNextLevel(lv));
                bool atCap = curXp >= reqXp;
                float frac = Mathf.Clamp01((float)curXp / reqXp);
                s_hotbarXpFillRt.anchorMax = new Vector2(frac, 1f);

                if (atCap)
                {
                    float pulse = 0.76f + Mathf.Sin(Time.time * 4.5f) * 0.24f;
                    s_hotbarXpBorderImg.color = new Color(1.0f, 0.86f, 0.32f, pulse);
                    s_hotbarXpFillImg.color = new Color(0.92f, 0.68f, 0.16f, 0.92f);
                }
                else
                {
                    s_hotbarXpBorderImg.color = new Color(0.68f, 0.52f, 0.26f, 0.88f);
                    s_hotbarXpFillImg.color = new Color(0.76f, 0.52f, 0.16f, 0.86f);
                }

                string keyStr = RPClassConfig.OpenClassTreeHotkey != null ? RPClassConfig.OpenClassTreeHotkey.Value.ToString() : "K";
                if (s_lastHotbarLv != lv || s_lastHotbarXp != curXp || s_lastHotbarReq != reqXp || !string.Equals(s_lastHotbarKey, keyStr, StringComparison.Ordinal))
                {
                    s_lastHotbarLv = lv;
                    s_lastHotbarXp = curXp;
                    s_lastHotbarReq = reqXp;
                    s_lastHotbarKey = keyStr;

                    if (atCap)
                    {
                        s_hotbarXpLabelText.text = string.Format(Loc("$rp_prog_hotbar_ready"), keyStr);
                        s_hotbarXpLabelText.color = new Color(1.0f, 0.94f, 0.64f, 1f);
                    }
                    else
                    {
                        s_hotbarXpLabelText.text = string.Format(Loc("$rp_prog_hotbar_fmt"), lv, curXp, reqXp);
                        s_hotbarXpLabelText.color = new Color(0.98f, 0.94f, 0.84f, 0.98f);
                    }
                }
            }

            private static void EnsureHotbarXpBarBuilt(Transform hotbarTransform)
            {
                if (s_hotbarXpRootObj != null)
                {
                    if (s_hotbarXpRootObj.transform.parent != hotbarTransform)
                    {
                        s_hotbarXpRootObj.transform.SetParent(hotbarTransform, false);
                    }
                    return;
                }

                Font averiaBold = (GUIManager.Instance != null && GUIManager.Instance.AveriaSerifBold != null)
                    ? GUIManager.Instance.AveriaSerifBold
                    : Resources.GetBuiltinResource<Font>("Arial.ttf");

                s_hotbarXpRootObj = new GameObject("Coarstal_HotbarClassXpBar", typeof(RectTransform), typeof(Image));
                s_hotbarXpRootObj.transform.SetParent(hotbarTransform, false);
                s_hotbarXpRt = s_hotbarXpRootObj.GetComponent<RectTransform>();
                s_hotbarXpRt.anchorMin = new Vector2(0.5f, 0.5f);
                s_hotbarXpRt.anchorMax = new Vector2(0.5f, 0.5f);
                s_hotbarXpRt.pivot = new Vector2(0f, 0f);
                s_hotbarXpRt.sizeDelta = new Vector2(550f, 15f);

                s_hotbarXpBorderImg = s_hotbarXpRootObj.GetComponent<Image>();
                s_hotbarXpBorderImg.color = new Color(0.68f, 0.52f, 0.26f, 0.88f);
                s_hotbarXpBorderImg.raycastTarget = false;

                GameObject bgObj = new GameObject("XpTrackBg", typeof(RectTransform), typeof(Image));
                bgObj.transform.SetParent(s_hotbarXpRootObj.transform, false);
                RectTransform bgRt = bgObj.GetComponent<RectTransform>();
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.offsetMin = new Vector2(1.5f, 1.5f);
                bgRt.offsetMax = new Vector2(-1.5f, -1.5f);
                Image bgImg = bgObj.GetComponent<Image>();
                bgImg.color = new Color(0.06f, 0.06f, 0.07f, 0.90f);
                bgImg.raycastTarget = false;

                GameObject fillObj = new GameObject("XpTrackFill", typeof(RectTransform), typeof(Image));
                fillObj.transform.SetParent(bgObj.transform, false);
                s_hotbarXpFillRt = fillObj.GetComponent<RectTransform>();
                s_hotbarXpFillRt.anchorMin = new Vector2(0f, 0f);
                s_hotbarXpFillRt.anchorMax = new Vector2(0f, 1f);
                s_hotbarXpFillRt.offsetMin = Vector2.zero;
                s_hotbarXpFillRt.offsetMax = Vector2.zero;
                s_hotbarXpFillImg = fillObj.GetComponent<Image>();
                s_hotbarXpFillImg.color = new Color(0.76f, 0.52f, 0.16f, 0.86f);
                s_hotbarXpFillImg.raycastTarget = false;

                GameObject txtObj = new GameObject("XpBarLabel", typeof(RectTransform), typeof(Text), typeof(Outline));
                txtObj.transform.SetParent(s_hotbarXpRootObj.transform, false);
                RectTransform trt = txtObj.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;

                s_hotbarXpLabelText = txtObj.GetComponent<Text>();
                s_hotbarXpLabelText.font = averiaBold;
                s_hotbarXpLabelText.fontSize = 11;
                s_hotbarXpLabelText.alignment = TextAnchor.MiddleCenter;
                s_hotbarXpLabelText.horizontalOverflow = HorizontalWrapMode.Overflow;
                s_hotbarXpLabelText.verticalOverflow = VerticalWrapMode.Overflow;
                s_hotbarXpLabelText.raycastTarget = false;

                Outline ol = txtObj.GetComponent<Outline>();
                ol.effectColor = new Color(0f, 0f, 0f, 0.95f);
                ol.effectDistance = new Vector2(1.0f, -1.0f);

                s_lastHotbarLv = -1;
            }
        }
    }
}
