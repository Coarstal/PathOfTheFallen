using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HarmonyLib;
using Jotunn.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DvergrCasino
{
    public struct CasinoPlayerLedgerEntry
    {
        public string PlayerName;
        public long CasinoEarnedChips; // >0 = player lost chips (Casino profited), <0 = player beat the Casino
    }

    /// <summary>
    /// Server-synced persistent ledger tracking how many Casino Chips the House has earned on each player
    /// across Roulette, Blackjack, Poker, Dice, and Eitr Slots.
    /// Stored in lowercase-safe UTF-8 hex ZoneSystem GlobalKeys ("cas_earn_<utf8hex>_<p|m><amount>")
    /// so Cyrillic & Latin nicknames survive ZoneSystem.SetGlobalKey lowercasing with 100% fidelity.
    /// </summary>
    public static class CasinoLedgerSystem
    {
        public const string GlobalKeyEarnPrefix = "cas_earn_";
        public const string RpcRecordLedgerDelta = "CAS_RecordLedgerDelta";

        private static ZRoutedRpc s_registeredRpcInstance;
        private static readonly System.Reflection.MethodInfo s_getServerPeerId =
            AccessTools.Method(typeof(ZRoutedRpc), "GetServerPeerID");

        public static void Shutdown()
        {
            s_registeredRpcInstance = null;
        }

        public static void EnsureRoutedRpcsRegistered()
        {
            if (ZRoutedRpc.instance == null || s_registeredRpcInstance == ZRoutedRpc.instance) return;
            try
            {
                ZRoutedRpc.instance.Register<string, int>(RpcRecordLedgerDelta, OnServerReceiveRecordLedgerDelta);
                s_registeredRpcInstance = ZRoutedRpc.instance;
            }
            catch (Exception ex)
            {
                CasinoModule.LogWarn("Ledger RoutedRPC registration note: " + ex.Message);
            }
        }

        private static long ResolveServerPeerId()
        {
            long serverPeer = ZRoutedRpc.Everybody;
            if (s_getServerPeerId != null && ZRoutedRpc.instance != null)
            {
                try { serverPeer = (long)s_getServerPeerId.Invoke(ZRoutedRpc.instance, null); } catch { }
            }
            return serverPeer;
        }

        /// <summary>
        /// Records a settled game outcome into the Casino's world ledger.
        /// Pass casinoEarnedDelta = (chipsWagered - chipsReturned) = -playerNetProfitChips.
        /// Positive delta means the Casino earned chips off this player; negative means the player won chips from the Casino.
        /// </summary>
        public static void RecordCasinoDelta(string playerName, int casinoEarnedDelta)
        {
            if (casinoEarnedDelta == 0 || string.IsNullOrEmpty(playerName)) return;
            string cleanName = playerName.Trim();
            if (cleanName.Length == 0) return;

            EnsureRoutedRpcsRegistered();
            if (ZNet.instance != null && !ZNet.instance.IsServer() && ZRoutedRpc.instance != null)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(ResolveServerPeerId(), RpcRecordLedgerDelta, cleanName, casinoEarnedDelta);
            }
            else
            {
                ApplyDeltaOnServer(cleanName, casinoEarnedDelta);
            }
        }

        private static void OnServerReceiveRecordLedgerDelta(long senderPeer, string playerName, int casinoEarnedDelta)
        {
            if (ZNet.instance != null && !ZNet.instance.IsServer()) return;
            ApplyDeltaOnServer(playerName, casinoEarnedDelta);
        }

        public static void ApplyDeltaOnServer(string playerName, int casinoEarnedDelta)
        {
            if (ZoneSystem.instance == null || string.IsNullOrEmpty(playerName) || casinoEarnedDelta == 0) return;

            string cleanName = playerName.Trim();
            if (cleanName.Length > 20) cleanName = cleanName.Substring(0, 20);

            string hexName = EncodeNameLowerHex(cleanName);
            if (string.IsNullOrEmpty(hexName)) return;

            string playerPrefix = GlobalKeyEarnPrefix + hexName + "_";
            long currentEarned = 0L;

            List<string> keys = ZoneSystem.instance.GetGlobalKeys();
            if (keys != null)
            {
                for (int i = keys.Count - 1; i >= 0; i--)
                {
                    string k = keys[i];
                    if (k != null && k.StartsWith(playerPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        long parsed;
                        if (TryParseSignedTag(k.Substring(playerPrefix.Length), out parsed))
                        {
                            currentEarned = parsed;
                        }
                        ZoneSystem.instance.RemoveGlobalKey(k);
                    }
                }
            }

            long updated = currentEarned + casinoEarnedDelta;
            string signTag = updated >= 0
                ? ("p" + updated.ToString(CultureInfo.InvariantCulture))
                : ("m" + (-updated).ToString(CultureInfo.InvariantCulture));

            ZoneSystem.instance.SetGlobalKey(playerPrefix + signTag);
        }

        public static List<CasinoPlayerLedgerEntry> ReadAllEntriesSorted(out long totalCasinoEarnedChips)
        {
            totalCasinoEarnedChips = 0L;
            List<CasinoPlayerLedgerEntry> result = new List<CasinoPlayerLedgerEntry>();
            if (ZoneSystem.instance == null) return result;

            List<string> keys = ZoneSystem.instance.GetGlobalKeys();
            if (keys == null || keys.Count == 0) return result;

            Dictionary<string, long> latestByName = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < keys.Count; i++)
            {
                string k = keys[i];
                if (string.IsNullOrEmpty(k) || !k.StartsWith(GlobalKeyEarnPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string rest = k.Substring(GlobalKeyEarnPrefix.Length);
                int us = rest.LastIndexOf('_');
                if (us <= 0 || us >= rest.Length - 1) continue;

                string hexPart = rest.Substring(0, us);
                string valPart = rest.Substring(us + 1);

                string decodedName = DecodeNameLowerHex(hexPart);
                long signedVal;
                if (!string.IsNullOrEmpty(decodedName) && TryParseSignedTag(valPart, out signedVal))
                {
                    latestByName[decodedName] = signedVal;
                }
            }

            foreach (KeyValuePair<string, long> kv in latestByName)
            {
                totalCasinoEarnedChips += kv.Value;
                result.Add(new CasinoPlayerLedgerEntry
                {
                    PlayerName = kv.Key,
                    CasinoEarnedChips = kv.Value
                });
            }

            // Sort descending: who left the most chips in the Casino at the top!
            result.Sort((a, b) =>
            {
                int cmp = b.CasinoEarnedChips.CompareTo(a.CasinoEarnedChips);
                return cmp != 0 ? cmp : string.Compare(a.PlayerName, b.PlayerName, StringComparison.OrdinalIgnoreCase);
            });

            return result;
        }

        private static bool TryParseSignedTag(string tag, out long value)
        {
            value = 0L;
            if (string.IsNullOrEmpty(tag) || tag.Length < 2) return false;
            char sign = char.ToLowerInvariant(tag[0]);
            long mag;
            if (!long.TryParse(tag.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out mag))
            {
                return false;
            }
            if (sign == 'p') { value = mag; return true; }
            if (sign == 'm') { value = -mag; return true; }
            return false;
        }

        private static string EncodeNameLowerHex(string name)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(name);
            StringBuilder sb = new StringBuilder(utf8.Length * 2);
            const string hex = "0123456789abcdef";
            for (int i = 0; i < utf8.Length; i++)
            {
                byte b = utf8[i];
                sb.Append(hex[(b >> 4) & 0xF]);
                sb.Append(hex[b & 0xF]);
            }
            return sb.ToString();
        }

        private static string DecodeNameLowerHex(string hex)
        {
            if (string.IsNullOrEmpty(hex) || (hex.Length % 2) != 0) return "";
            int len = hex.Length / 2;
            byte[] bytes = new byte[len];
            for (int i = 0; i < len; i++)
            {
                int hi = HexNibble(hex[i * 2]);
                int lo = HexNibble(hex[i * 2 + 1]);
                if (hi < 0 || lo < 0) return "";
                bytes[i] = (byte)((hi << 4) | lo);
            }
            try
            {
                return Encoding.UTF8.GetString(bytes);
            }
            catch
            {
                return "";
            }
        }

        private static int HexNibble(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return 10 + (c - 'a');
            if (c >= 'A' && c <= 'F') return 10 + (c - 'A');
            return -1;
        }
    }

    // ========================================================================
    // 3D INTERACTIVE STANDING CASINO EARNINGS NOTICE BOARD BESIDE HAZARDOR
    // ========================================================================
    public class CasinoNoticeBoardInteractable : MonoBehaviour, Interactable, Hoverable
    {
        private GameObject m_worldCanvasGo;
        private TMP_Text m_boardHeaderTmp;
        private TMP_Text m_boardBodyTmp;
        private UnityEngine.UI.Text m_boardHeaderText;
        private UnityEngine.UI.Text m_boardBodyText;
        private static Material s_depthTestedSdfTextMat;
        private static Material s_depthTestedUiTextMat;
        private string m_lastHeaderRendered = "";
        private string m_lastBodyRendered = "";
        private bool m_canvasCurrentlyVisible = true;
        private float m_refreshTimer;

        public static CasinoNoticeBoardInteractable CreateStandingBoard(Vector3 worldPos, Quaternion worldRot)
        {
            GameObject root = new GameObject("DvergrCasino_NoticeBoard3D");
            root.transform.position = worldPos;
            root.transform.rotation = worldRot;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.16f, 0f);
            col.size = new Vector3(1.18f, 2.24f, 0.34f);

            CasinoNoticeBoardInteractable comp = root.AddComponent<CasinoNoticeBoardInteractable>();
            comp.BuildVisuals();
            comp.Refresh3DText();
            return comp;
        }

        private void Update()
        {
            m_refreshTimer -= Time.deltaTime;
            if (m_refreshTimer <= 0f)
            {
                m_refreshTimer = 1.25f;
                Refresh3DText();
            }
        }

        private void LateUpdate()
        {
            if (m_worldCanvasGo == null) return;
            Camera cam = Utils.GetMainCamera();
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            Vector3 boardFacePos = transform.TransformPoint(new Vector3(0f, 1.38f, 0.064f));
            Vector3 toCam = cam.transform.position - boardFacePos;
            float distSq = toCam.sqrMagnitude;

            float maxDist = m_canvasCurrentlyVisible ? 16.6f : 16.0f;
            float minDot = m_canvasCurrentlyVisible ? -0.02f : 0.02f;

            // Hysteresis prevents rapid toggling at the edge; per-pixel ZTest LessEqual handles walls & doors!
            bool visible = distSq <= (maxDist * maxDist) &&
                           (distSq < 0.001f || Vector3.Dot(toCam.normalized, transform.forward) > minDot);
            if (m_canvasCurrentlyVisible != visible || m_worldCanvasGo.activeSelf != visible)
            {
                m_canvasCurrentlyVisible = visible;
                m_worldCanvasGo.SetActive(visible);
            }
        }

        private void BuildVisuals()
        {
            Material matMarble = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Tex_BlackMarble.png", true), 0.35f, 0.65f, Color.white, Color.black);
            Material matWood = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Tex_CarvedOak.png", true), 0.08f, 0.36f, Color.white, Color.black);
            Material matBrass = CasinoAssetAtlas.CreateValheimMaterial(
                CasinoAssetAtlas.GetTexture("Tex_HammeredBrass.png", true), 0.82f, 0.72f, Color.white, Color.black);
            Material matSlateFace = CasinoAssetAtlas.CreateValheimMaterial(
                Texture2D.whiteTexture, 0.0f, 0.04f, new Color(0.07f, 0.09f, 0.09f, 1f), Color.black);

            // Stepped Black-Marble & Brass Plinth Base
            AddBoxPart("PlinthLower", new Vector3(0f, 0.06f, 0f), new Vector3(1.16f, 0.12f, 0.44f), matMarble);
            AddBoxPart("PlinthBrassTrim", new Vector3(0f, 0.13f, 0f), new Vector3(1.08f, 0.024f, 0.38f), matBrass);

            // Twin Carved-Oak Upright Posts & Brass Sphere Finials
            AddBoxPart("PostLeft", new Vector3(-0.48f, 1.08f, 0f), new Vector3(0.10f, 1.92f, 0.10f), matWood);
            AddBoxPart("PostRight", new Vector3(0.48f, 1.08f, 0f), new Vector3(0.10f, 1.92f, 0.10f), matWood);
            AddMeshPart("FinialLeft", new Vector3(-0.48f, 2.09f, 0f), Casino3DFurnitureBuilder.BuildUVSphereMesh(0.065f, 12, 10), matBrass);
            AddMeshPart("FinialRight", new Vector3(0.48f, 2.09f, 0f), Casino3DFurnitureBuilder.BuildUVSphereMesh(0.065f, 12, 10), matBrass);

            // Main Notice Board Backing & Dark Ledger Slate
            AddBoxPart("BoardOakBacking", new Vector3(0f, 1.38f, 0f), new Vector3(0.92f, 1.02f, 0.07f), matWood);
            AddBoxPart("BoardLedgerSlate", new Vector3(0f, 1.38f, 0.032f), new Vector3(0.84f, 0.92f, 0.016f), matSlateFace);

            // Hammered-Brass Top/Bottom/Side Framing Bars & Crown Crest
            AddBoxPart("BrassTopBar", new Vector3(0f, 1.90f, 0.02f), new Vector3(1.04f, 0.055f, 0.11f), matBrass);
            AddBoxPart("BrassBotBar", new Vector3(0f, 0.86f, 0.02f), new Vector3(1.04f, 0.055f, 0.11f), matBrass);
            AddBoxPart("BrassCrownCrest", new Vector3(0f, 1.98f, 0.02f), new Vector3(0.46f, 0.11f, 0.08f), matMarble);
            AddBoxPart("BrassCrownCap", new Vector3(0f, 2.045f, 0.02f), new Vector3(0.52f, 0.026f, 0.095f), matBrass);

            // Soft Warm Lantern Glow on Front of Board
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                GameObject lg = new GameObject("BoardWarmLight");
                lg.transform.SetParent(transform, false);
                lg.transform.localPosition = new Vector3(0f, 1.72f, 0.34f);
                Light pt = lg.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.shadows = LightShadows.None;
                pt.color = new Color(1.0f, 0.84f, 0.42f, 1f);
                pt.range = 2.6f;
                pt.intensity = 0.82f;
            }

            // Depth-tested World-Space UI Canvas on the Front Slate (ZTest LessEqual — occluded by walls & doors!)
            BuildDepthTestedWorldCanvas();
        }

        private void AddBoxPart(string name, Vector3 localPos, Vector3 size, Material mat)
        {
            AddMeshPart(name, localPos, Casino3DFurnitureBuilder.BuildCleanBoxMesh(size), mat);
        }

        private void AddMeshPart(string name, Vector3 localPos, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
        }

        private static Material GetDepthTestedWorldTextMaterial()
        {
            if (s_depthTestedUiTextMat != null) return s_depthTestedUiTextMat;

            Shader sh = Shader.Find("UI/Default");
            Material baseMat = Canvas.GetDefaultCanvasMaterial();
            if (baseMat != null)
            {
                s_depthTestedUiTextMat = new Material(baseMat);
            }
            else if (sh != null)
            {
                s_depthTestedUiTextMat = new Material(sh);
            }

            if (s_depthTestedUiTextMat != null)
            {
                s_depthTestedUiTextMat.name = "CasinoBoardDepthTestedUIText";
                s_depthTestedUiTextMat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
                if (s_depthTestedUiTextMat.HasProperty("_ZTest"))
                {
                    s_depthTestedUiTextMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
                }
            }
            return s_depthTestedUiTextMat;
        }

        internal static TMP_Text ResolveDonorSdfTmpText()
        {
            GameObject signPrefab = null;
            if (ZNetScene.instance != null) signPrefab = ZNetScene.instance.GetPrefab("sign");
            if (signPrefab == null && PrefabManager.Instance != null) signPrefab = PrefabManager.Instance.GetPrefab("sign");
            if (signPrefab != null)
            {
                TMP_Text signTmp = signPrefab.GetComponentInChildren<TMP_Text>(true);
                if (signTmp != null) return signTmp;
            }
            if (InventoryGui.instance != null && InventoryGui.instance.m_recipeDecription != null)
            {
                return InventoryGui.instance.m_recipeDecription;
            }
            return null;
        }

        internal static Material GetOrCreateDepthTestedSdfMaterial(TMP_Text donorTmp)
        {
            if (s_depthTestedSdfTextMat != null) return s_depthTestedSdfTextMat;
            if (donorTmp == null || donorTmp.fontSharedMaterial == null) return null;

            s_depthTestedSdfTextMat = new Material(donorTmp.fontSharedMaterial);
            s_depthTestedSdfTextMat.name = "CasinoBoardDepthTestedSDFText";
            if (s_depthTestedSdfTextMat.HasProperty("_FaceColor"))
            {
                s_depthTestedSdfTextMat.SetColor("_FaceColor", Color.white);
            }
            if (s_depthTestedSdfTextMat.HasProperty("unity_GUIZTestMode"))
            {
                s_depthTestedSdfTextMat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
            }
            if (s_depthTestedSdfTextMat.HasProperty("_ZTest"))
            {
                s_depthTestedSdfTextMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
            }
            if (s_depthTestedSdfTextMat.HasProperty("_Sharpness"))
            {
                s_depthTestedSdfTextMat.SetFloat("_Sharpness", 0f);
            }
            return s_depthTestedSdfTextMat;
        }

        private static void StripExtraUiBehaviours(GameObject go)
        {
            if (go == null) return;
            MonoBehaviour[] mbs = go.GetComponents<MonoBehaviour>();
            for (int i = 0; i < mbs.Length; i++)
            {
                MonoBehaviour mb = mbs[i];
                if (mb == null || mb is TMP_Text) continue;
                UnityEngine.Object.DestroyImmediate(mb);
            }
        }

        private void BuildDepthTestedWorldCanvas()
        {
            // Slate is 0.84m x 0.92m centered at (0, 1.38, 0.032), front face at z = 0.040.
            // Place WorldSpace Canvas 24mm forward (z = 0.064, inside z = 0.075 brass bar overhang) rotated Y=180 so UI faces +Z!
            m_worldCanvasGo = new GameObject("BoardWorldCanvas");
            m_worldCanvasGo.transform.SetParent(transform, false);
            m_worldCanvasGo.transform.localPosition = new Vector3(0f, 1.38f, 0.064f);
            m_worldCanvasGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            m_worldCanvasGo.transform.localScale = new Vector3(0.002f, 0.002f, 0.002f); // 400x440 px -> 0.80m x 0.88m

            RectTransform canvasRt = m_worldCanvasGo.AddComponent<RectTransform>();
            canvasRt.sizeDelta = new Vector2(400f, 440f);

            Canvas canvas = m_worldCanvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 0;

            TMP_Text donorTmp = ResolveDonorSdfTmpText();
            Material sdfMat = GetOrCreateDepthTestedSdfMaterial(donorTmp);

            if (donorTmp != null && sdfMat != null)
            {
                // Crisp SDF TextMeshPro header (analytical AA + per-pixel ZTest LessEqual wall occlusion)
                GameObject hdrGo = UnityEngine.Object.Instantiate(donorTmp.gameObject, m_worldCanvasGo.transform);
                hdrGo.name = "BoardHeaderTmp";
                hdrGo.SetActive(true);
                StripExtraUiBehaviours(hdrGo);
                RectTransform hdrRt = hdrGo.GetComponent<RectTransform>();
                hdrRt.anchorMin = new Vector2(0f, 1f);
                hdrRt.anchorMax = new Vector2(1f, 1f);
                hdrRt.pivot = new Vector2(0.5f, 1f);
                hdrRt.anchoredPosition = new Vector2(0f, -14f);
                hdrRt.sizeDelta = new Vector2(-20f, 64f);
                hdrRt.localScale = Vector3.one;

                m_boardHeaderTmp = hdrGo.GetComponent<TMP_Text>();
                m_boardHeaderTmp.fontSharedMaterial = sdfMat;
                m_boardHeaderTmp.enableAutoSizing = false;
                m_boardHeaderTmp.fontSize = 31f;
                m_boardHeaderTmp.fontStyle = FontStyles.Bold;
                m_boardHeaderTmp.alignment = TextAlignmentOptions.Center;
                m_boardHeaderTmp.color = new Color(1.0f, 0.86f, 0.38f, 1f);
                m_boardHeaderTmp.richText = true;
                m_boardHeaderTmp.extraPadding = true;
                m_boardHeaderTmp.raycastTarget = false;
                m_boardHeaderTmp.textWrappingMode = TextWrappingModes.Normal;
                m_boardHeaderTmp.overflowMode = TextOverflowModes.Overflow;
                m_boardHeaderTmp.text = "";

                // Crisp SDF TextMeshPro body occupying lower slate
                GameObject bodyGo = UnityEngine.Object.Instantiate(donorTmp.gameObject, m_worldCanvasGo.transform);
                bodyGo.name = "BoardBodyTmp";
                bodyGo.SetActive(true);
                StripExtraUiBehaviours(bodyGo);
                RectTransform bodyRt = bodyGo.GetComponent<RectTransform>();
                bodyRt.anchorMin = new Vector2(0f, 0f);
                bodyRt.anchorMax = new Vector2(1f, 1f);
                bodyRt.pivot = new Vector2(0.5f, 0.5f);
                bodyRt.offsetMin = new Vector2(12f, 14f);
                bodyRt.offsetMax = new Vector2(-12f, -78f);
                bodyRt.localScale = Vector3.one;

                m_boardBodyTmp = bodyGo.GetComponent<TMP_Text>();
                m_boardBodyTmp.fontSharedMaterial = sdfMat;
                m_boardBodyTmp.enableAutoSizing = false;
                m_boardBodyTmp.fontSize = 26f;
                m_boardBodyTmp.fontStyle = FontStyles.Normal;
                m_boardBodyTmp.alignment = TextAlignmentOptions.Top;
                m_boardBodyTmp.color = new Color(0.95f, 0.92f, 0.84f, 1f);
                m_boardBodyTmp.richText = true;
                m_boardBodyTmp.extraPadding = true;
                m_boardBodyTmp.raycastTarget = false;
                m_boardBodyTmp.lineSpacing = 4f;
                m_boardBodyTmp.textWrappingMode = TextWrappingModes.Normal;
                m_boardBodyTmp.overflowMode = TextOverflowModes.Truncate;
                m_boardBodyTmp.text = "";
                return;
            }

            // Fallback legacy UI.Text if no SDF TMP_Text donor exists
            Font valFont = CasinoUiBuilder.GetValheimFont();
            Material depthMat = GetDepthTestedWorldTextMaterial();

            GameObject fbHdrGo = new GameObject("BoardHeaderText", typeof(RectTransform));
            fbHdrGo.transform.SetParent(m_worldCanvasGo.transform, false);
            RectTransform fbHdrRt = fbHdrGo.GetComponent<RectTransform>();
            fbHdrRt.anchorMin = new Vector2(0f, 1f);
            fbHdrRt.anchorMax = new Vector2(1f, 1f);
            fbHdrRt.pivot = new Vector2(0.5f, 1f);
            fbHdrRt.anchoredPosition = new Vector2(0f, -14f);
            fbHdrRt.sizeDelta = new Vector2(-20f, 64f);

            m_boardHeaderText = fbHdrGo.AddComponent<UnityEngine.UI.Text>();
            if (valFont != null) m_boardHeaderText.font = valFont;
            if (depthMat != null) m_boardHeaderText.material = depthMat;
            m_boardHeaderText.fontSize = 31;
            m_boardHeaderText.fontStyle = FontStyle.Bold;
            m_boardHeaderText.alignment = TextAnchor.MiddleCenter;
            m_boardHeaderText.color = new Color(1.0f, 0.86f, 0.38f, 1f);
            m_boardHeaderText.supportRichText = true;
            m_boardHeaderText.raycastTarget = false;
            m_boardHeaderText.horizontalOverflow = HorizontalWrapMode.Wrap;
            m_boardHeaderText.verticalOverflow = VerticalWrapMode.Overflow;

            GameObject fbBodyGo = new GameObject("BoardBodyText", typeof(RectTransform));
            fbBodyGo.transform.SetParent(m_worldCanvasGo.transform, false);
            RectTransform fbBodyRt = fbBodyGo.GetComponent<RectTransform>();
            fbBodyRt.anchorMin = new Vector2(0f, 0f);
            fbBodyRt.anchorMax = new Vector2(1f, 1f);
            fbBodyRt.offsetMin = new Vector2(12f, 14f);
            fbBodyRt.offsetMax = new Vector2(-12f, -78f);

            m_boardBodyText = fbBodyGo.AddComponent<UnityEngine.UI.Text>();
            if (valFont != null) m_boardBodyText.font = valFont;
            if (depthMat != null) m_boardBodyText.material = depthMat;
            m_boardBodyText.fontSize = 26;
            m_boardBodyText.fontStyle = FontStyle.Normal;
            m_boardBodyText.alignment = TextAnchor.UpperCenter;
            m_boardBodyText.color = new Color(0.95f, 0.92f, 0.84f, 1f);
            m_boardBodyText.supportRichText = true;
            m_boardBodyText.raycastTarget = false;
            m_boardBodyText.lineSpacing = 1.08f;
            m_boardBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            m_boardBodyText.verticalOverflow = VerticalWrapMode.Truncate;
        }

        public void Refresh3DText()
        {
            if (m_boardHeaderTmp == null && m_boardHeaderText == null) return;

            long totalChips;
            List<CasinoPlayerLedgerEntry> list = CasinoLedgerSystem.ReadAllEntriesSorted(out totalChips);
            int rate = CasinoConfig.CoinsPerChip != null ? Mathf.Max(1, CasinoConfig.CoinsPerChip.Value) : 10;
            long totalCoins = totalChips * rate;

            string hdrText = CasinoLocalization.Loc("$cas_board_3d_hdr");

            StringBuilder sb = new StringBuilder(256);
            string totalSign = totalChips >= 0 ? "+" : "-";
            string totalHex = totalChips >= 0 ? "#FFD748" : "#58FF98";
            sb.AppendFormat("<color={0}><b>{1}{2:N0}</b></color> {3}\n<size=22><color=#C8BEA4>({1}{4:N0} {5})</color></size>\n",
                totalHex, totalSign, Math.Abs(totalChips), CasinoLocalization.Loc("$cas_ui_chips"),
                Math.Abs(totalCoins), CasinoLocalization.Loc("$cas_ui_coins"));

            int showCount = Mathf.Min(4, list.Count);
            if (showCount == 0)
            {
                sb.Append("\n<size=22><color=#B8B09C>—</color></size>");
            }
            else
            {
                sb.Append('\n');
                for (int i = 0; i < showCount; i++)
                {
                    CasinoPlayerLedgerEntry e = list[i];
                    string shortName = e.PlayerName.Length > 12 ? e.PlayerName.Substring(0, 12) : e.PlayerName;
                    if (e.CasinoEarnedChips >= 0)
                    {
                        sb.AppendFormat("<size=23>{0}. {1}: <color=#FF7C6E>+{2:N0}</color></size>\n",
                            i + 1, shortName, e.CasinoEarnedChips);
                    }
                    else
                    {
                        sb.AppendFormat("<size=23>{0}. {1}: <color=#58FF98>{2:N0}</color></size>\n",
                            i + 1, shortName, e.CasinoEarnedChips);
                    }
                }
            }

            string bodyText = sb.ToString().TrimEnd();

            if (!string.Equals(m_lastHeaderRendered, hdrText, StringComparison.Ordinal))
            {
                m_lastHeaderRendered = hdrText;
                if (m_boardHeaderTmp != null) m_boardHeaderTmp.text = hdrText;
                if (m_boardHeaderText != null) m_boardHeaderText.text = hdrText;
            }

            if (!string.Equals(m_lastBodyRendered, bodyText, StringComparison.Ordinal))
            {
                m_lastBodyRendered = bodyText;
                if (m_boardBodyTmp != null) m_boardBodyTmp.text = bodyText;
                if (m_boardBodyText != null) m_boardBodyText.text = bodyText;
            }
        }

        public string GetHoverName()
        {
            return CasinoLocalization.Loc("$cas_board_hover_title");
        }

        public float GetHoverOffset()
        {
            return 0f;
        }

        public string GetHoverText()
        {
            long totalChips;
            CasinoLedgerSystem.ReadAllEntriesSorted(out totalChips);
            int rate = CasinoConfig.CoinsPerChip != null ? Mathf.Max(1, CasinoConfig.CoinsPerChip.Value) : 10;
            string sign = totalChips >= 0 ? "+" : "-";
            string keyUse = Localization.instance != null ? Localization.instance.Localize("$KEY_Use") : "E";

            return string.Format("{0}\n{1}: <color=#FFD748><b>{2}{3:N0}</b></color> ({2}{4:N0} {5})\n[<color=yellow><b>{6}</b></color>] {7}",
                CasinoLocalization.Loc("$cas_board_hover_title"),
                CasinoLocalization.Loc("$cas_board_hover_earned"),
                sign,
                Math.Abs(totalChips),
                Math.Abs(totalChips * rate),
                CasinoLocalization.Loc("$cas_ui_coins"),
                keyUse,
                CasinoLocalization.Loc("$cas_board_hover_open"));
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold) return false;
            Player p = user as Player;
            if (p == null || p != Player.m_localPlayer) return false;

            CasinoMusicAndSfx.PlayChipClink();
            CasinoNoticeBoardUI.Open(this);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            return false;
        }
    }

    // ========================================================================
    // FULL ORNATE CASINO EARNINGS NOTICE BOARD UI WINDOW
    // ========================================================================
    public static class CasinoNoticeBoardUI
    {
        private const int MaxVisibleRows = 10;

        private static GameObject s_canvasObj;
        private static bool s_isOpen;
        private static bool s_inputBlocked;
        private static CasinoNoticeBoardInteractable s_activeBoard;

        private static Text s_titleText;
        private static Text s_subtitleText;
        private static Text s_totalSummaryText;
        private static Text s_colLeftHdrText;
        private static Text s_colRightHdrText;
        private static Text s_emptyStateText;
        private static readonly GameObject[] s_rowObjects = new GameObject[MaxVisibleRows];
        private static readonly Image[] s_rowBgs = new Image[MaxVisibleRows];
        private static readonly Text[] s_rowNameTexts = new Text[MaxVisibleRows];
        private static readonly Text[] s_rowValueTexts = new Text[MaxVisibleRows];

        public static bool IsOpen
        {
            get { return s_isOpen && s_canvasObj != null && s_canvasObj.activeSelf; }
        }

        public static void Open(CasinoNoticeBoardInteractable board)
        {
            if (Player.m_localPlayer == null) return;
            if (VegasirCashierUI.IsOpen) VegasirCashierUI.Close();
            if (HazardorIdolShopUI.IsOpen) HazardorIdolShopUI.Close();
            if (CasinoGamesUI.IsOpen) CasinoGamesUI.Close();

            CasinoLedgerSystem.EnsureRoutedRpcsRegistered();
            EnsureBuilt();
            s_activeBoard = board;

            s_canvasObj.SetActive(true);
            s_isOpen = true;
            if (!s_inputBlocked)
            {
                s_inputBlocked = true;
                GUIManager.BlockInput(true);
            }

            RefreshView();
        }

        public static void Close()
        {
            s_activeBoard = null;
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
            s_activeBoard = null;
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
                (s_activeBoard != null && Vector3.Distance(local.transform.position, s_activeBoard.transform.position) > 8.5f))
            {
                Close();
                return;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }

            RefreshView();
        }

        private static void RefreshView()
        {
            long totalEarnedChips;
            List<CasinoPlayerLedgerEntry> entries = CasinoLedgerSystem.ReadAllEntriesSorted(out totalEarnedChips);
            int rate = CasinoConfig.CoinsPerChip != null ? Mathf.Max(1, CasinoConfig.CoinsPerChip.Value) : 10;
            long totalEarnedCoins = totalEarnedChips * rate;

            s_titleText.text = CasinoLocalization.Loc("$cas_board_ui_title");
            s_subtitleText.text = CasinoLocalization.Loc("$cas_board_ui_subtitle");
            s_colLeftHdrText.text = CasinoLocalization.Loc("$cas_board_col_player");
            s_colRightHdrText.text = CasinoLocalization.Loc("$cas_board_col_result");

            if (totalEarnedChips >= 0)
            {
                s_totalSummaryText.text = CasinoLocalization.LocFmt("$cas_board_total_pos_fmt", totalEarnedChips, totalEarnedCoins);
            }
            else
            {
                s_totalSummaryText.text = CasinoLocalization.LocFmt("$cas_board_total_neg_fmt", -totalEarnedChips, -totalEarnedCoins);
            }

            bool isEmpty = (entries.Count == 0);
            s_emptyStateText.gameObject.SetActive(isEmpty);
            if (isEmpty)
            {
                s_emptyStateText.text = CasinoLocalization.Loc("$cas_board_empty");
            }

            string localName = (Player.m_localPlayer != null) ? (Player.m_localPlayer.GetPlayerName() ?? "") : "";

            for (int i = 0; i < MaxVisibleRows; i++)
            {
                if (i >= entries.Count)
                {
                    s_rowObjects[i].SetActive(false);
                    continue;
                }

                s_rowObjects[i].SetActive(true);
                CasinoPlayerLedgerEntry e = entries[i];
                bool isLocal = !string.IsNullOrEmpty(localName) &&
                               string.Equals(e.PlayerName, localName, StringComparison.OrdinalIgnoreCase);

                s_rowBgs[i].color = isLocal
                    ? new Color(0.32f, 0.24f, 0.08f, 0.88f)
                    : new Color(0.08f, 0.10f, 0.13f, (i % 2 == 0) ? 0.80f : 0.56f);

                string medal = (i == 0 && e.CasinoEarnedChips > 0) ? "👑 " : "";
                string nameCol = isLocal ? "#FFE878" : "#F4EFE4";
                s_rowNameTexts[i].text = string.Format("<color=#C8B894>{0}.</color>  {1}<color={2}><b>{3}</b></color>",
                    i + 1, medal, nameCol, e.PlayerName);

                long coinsEquiv = Math.Abs(e.CasinoEarnedChips) * rate;
                if (e.CasinoEarnedChips > 0)
                {
                    s_rowValueTexts[i].text = CasinoLocalization.LocFmt("$cas_board_row_burned_fmt", e.CasinoEarnedChips, coinsEquiv);
                }
                else if (e.CasinoEarnedChips < 0)
                {
                    s_rowValueTexts[i].text = CasinoLocalization.LocFmt("$cas_board_row_beating_fmt", -e.CasinoEarnedChips, coinsEquiv);
                }
                else
                {
                    s_rowValueTexts[i].text = CasinoLocalization.Loc("$cas_board_row_even");
                }
            }
        }

        private static void EnsureBuilt()
        {
            if (s_canvasObj != null) return;

            s_canvasObj = CasinoUiBuilder.CreateFullscreenCanvas("DvergrCasino_NoticeBoardCanvas", 63, true);
            GameObject panel = CasinoUiBuilder.CreateOrnatePanel(s_canvasObj.transform, "NoticeBoardPanel",
                Vector2.zero, new Vector2(920f, 704f), false);

            // Header Plaque
            GameObject hdr = CasinoUiBuilder.CreateOrnatePanel(panel.transform, "HeaderPlaque",
                new Vector2(0f, 290f), new Vector2(860f, 78f), false);
            CasinoUiBuilder.CreateSpriteIcon(hdr.transform, "ChipCrest", CasinoAssetAtlas.GetChipSprite(100),
                new Vector2(-386f, 0f), new Vector2(50f, 50f));

            s_titleText = CasinoUiBuilder.CreateLabel(hdr.transform, "Title", "", 24, TextAnchor.MiddleLeft,
                new Color(1.0f, 0.86f, 0.42f), new Vector2(-10f, 12f), new Vector2(680f, 32f));
            s_subtitleText = CasinoUiBuilder.CreateLabel(hdr.transform, "Subtitle", "", 14, TextAnchor.MiddleLeft,
                new Color(0.86f, 0.82f, 0.74f), new Vector2(-10f, -14f), new Vector2(680f, 22f));

            CasinoUiBuilder.CreateStyledButton(hdr.transform, "BtnClose", "✕", 20,
                new Vector2(392f, 0f), new Vector2(48f, 44f), CasinoBtnStyle.Crimson, Close);

            // Grand Total Casino Earnings Banner
            GameObject totalBanner = CasinoUiBuilder.CreateOrnatePanel(panel.transform, "TotalEarningsBanner",
                new Vector2(0f, 206f), new Vector2(860f, 68f), true);
            s_totalSummaryText = CasinoUiBuilder.CreateLabel(totalBanner.transform, "TotalTxt", "", 21, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, new Vector2(820f, 54f));

            // Column Headers
            GameObject colBar = CasinoUiBuilder.CreatePanel(panel.transform, "ColHeaderBar",
                new Vector2(852f, 34f), new Color(0.14f, 0.12f, 0.08f, 0.92f));
            colBar.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 144f);
            CasinoUiBuilder.AddGoldOutline(colBar, new Color(0.86f, 0.68f, 0.28f, 0.75f), 1.2f);

            s_colLeftHdrText = CasinoUiBuilder.CreateLabel(colBar.transform, "ColLeft", "", 15, TextAnchor.MiddleLeft,
                new Color(1.0f, 0.88f, 0.52f), new Vector2(-210f, 0f), new Vector2(390f, 30f));
            s_colLeftHdrText.fontStyle = FontStyle.Bold;

            s_colRightHdrText = CasinoUiBuilder.CreateLabel(colBar.transform, "ColRight", "", 15, TextAnchor.MiddleRight,
                new Color(1.0f, 0.88f, 0.52f), new Vector2(180f, 0f), new Vector2(450f, 30f));
            s_colRightHdrText.fontStyle = FontStyle.Bold;

            // Player Rows (up to 10)
            for (int i = 0; i < MaxVisibleRows; i++)
            {
                float ry = 100f - i * 44f;
                GameObject rowGo = CasinoUiBuilder.CreatePanel(panel.transform, "LedgerRow_" + i,
                    new Vector2(852f, 40f), new Color(0.08f, 0.10f, 0.13f, 0.78f));
                rowGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, ry);
                CasinoUiBuilder.AddGoldOutline(rowGo, new Color(0.75f, 0.60f, 0.24f, 0.35f), 1.0f);

                s_rowObjects[i] = rowGo;
                s_rowBgs[i] = rowGo.GetComponent<Image>();
                s_rowNameTexts[i] = CasinoUiBuilder.CreateLabel(rowGo.transform, "PlayerName", "", 17, TextAnchor.MiddleLeft,
                    Color.white, new Vector2(-220f, 0f), new Vector2(370f, 36f));
                s_rowValueTexts[i] = CasinoUiBuilder.CreateLabel(rowGo.transform, "PlayerVal", "", 16, TextAnchor.MiddleRight,
                    Color.white, new Vector2(165f, 0f), new Vector2(480f, 36f));
            }

            s_emptyStateText = CasinoUiBuilder.CreateLabel(panel.transform, "EmptyState", "", 18, TextAnchor.MiddleCenter,
                new Color(0.80f, 0.76f, 0.68f), new Vector2(0f, -60f), new Vector2(760f, 80f));

            s_canvasObj.SetActive(false);
        }
    }
}
