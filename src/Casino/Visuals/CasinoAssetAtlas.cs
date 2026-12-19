using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Jotunn.Managers;
using UnityEngine;

namespace DvergrCasino
{
    /// <summary>
    /// Loads embedded Nano Banana PNG textures/sprites from PathOfTheFallen.dll and synthesizes
    /// cached 256x384 high-DPI playing card faces (0..51) & 3D ivory die faces (1..6).
    /// </summary>
    public static class CasinoAssetAtlas
    {
        private static readonly Dictionary<string, Texture2D> s_textures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Sprite> s_sprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Sprite> s_nineSliceSprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, Texture2D> s_cardTextures = new Dictionary<int, Texture2D>();
        private static readonly Dictionary<int, Sprite> s_cardSprites = new Dictionary<int, Sprite>();
        private static readonly Dictionary<int, Sprite> s_dieSprites = new Dictionary<int, Sprite>();

        private static Color32[] s_cardFaceBasePixels;
        private static int s_cardBaseW = 256;
        private static int s_cardBaseH = 384;
        private static Texture2D s_dieCubeAtlas;
        private static Shader s_cachedSurfaceShader;
        private static Sprite s_cleanGoldHaloSprite;
        private static readonly Dictionary<int, Sprite> s_blankChipBadgeSprites = new Dictionary<int, Sprite>();

        public static void Shutdown()
        {
            s_textures.Clear();
            s_sprites.Clear();
            s_nineSliceSprites.Clear();
            s_cardTextures.Clear();
            s_cardSprites.Clear();
            s_dieSprites.Clear();
            s_blankChipBadgeSprites.Clear();
            s_cleanGoldHaloSprite = null;
            s_cardFaceBasePixels = null;
            s_dieCubeAtlas = null;
            s_cachedSurfaceShader = null;
        }

        public static Texture2D GetTexture(string resourceName, bool repeatWrap = false, bool generateMipmaps = false)
        {
            if (string.IsNullOrEmpty(resourceName)) return Texture2D.whiteTexture;

            string cacheKey = generateMipmaps ? (resourceName + "#mip") : resourceName;
            Texture2D existing;
            if (s_textures.TryGetValue(cacheKey, out existing) && existing != null)
            {
                return existing;
            }

            try
            {
                Assembly asm = typeof(CasinoAssetAtlas).Assembly;
                using (Stream st = asm.GetManifestResourceStream(resourceName))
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

                        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, generateMipmaps);
                        if (ImageConversion.LoadImage(tex, bytes, false))
                        {
                            tex.name = "CasTex_" + resourceName;
                            tex.wrapMode = repeatWrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                            tex.filterMode = generateMipmaps ? FilterMode.Trilinear : FilterMode.Bilinear;
                            tex.anisoLevel = generateMipmaps ? 9 : 4;
                            s_textures[cacheKey] = tex;
                            return tex;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                CasinoModule.LogWarn("Failed loading embedded texture '" + resourceName + "': " + ex.Message);
            }

            return Texture2D.whiteTexture;
        }

        public static Sprite GetSprite(string resourceName)
        {
            Sprite sp;
            if (s_sprites.TryGetValue(resourceName, out sp) && sp != null)
            {
                return sp;
            }

            Texture2D tex = GetTexture(resourceName, false);
            if (tex == null) return null;

            sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "CasSpr_" + resourceName;
            s_sprites[resourceName] = sp;
            return sp;
        }

        public static Sprite GetNineSliceSprite(string resourceName, float borderPx = 18f)
        {
            Sprite sp;
            if (s_nineSliceSprites.TryGetValue(resourceName, out sp) && sp != null)
            {
                return sp;
            }

            Texture2D tex = GetTexture(resourceName, false);
            if (tex == null) return null;

            sp = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect,
                new Vector4(borderPx, borderPx, borderPx, borderPx));
            sp.name = "Cas9S_" + resourceName;
            s_nineSliceSprites[resourceName] = sp;
            return sp;
        }

        public static Texture2D GetChipTexture(int denom, bool generateMipmaps = false)
        {
            int d = NormalizeChipDenom(denom);
            return GetTexture("Chip_" + d + ".png", false, generateMipmaps);
        }

        public static Sprite GetChipSprite(int denom)
        {
            int d = NormalizeChipDenom(denom);
            return GetSprite("Chip_" + d + ".png");
        }

        /// <summary>
        /// Clean numberless radial golden glow ring placed BEHIND a selected chip button so zero baked digits ever overlap.
        /// </summary>
        public static Sprite GetCleanGoldHaloSprite()
        {
            if (s_cleanGoldHaloSprite != null) return s_cleanGoldHaloSprite;

            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "CasTex_CleanGoldHalo";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] px = new Color[S * S];
            float c = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0f;
                    if (r >= 44f && r <= 62f)
                    {
                        if (r <= 51f)
                        {
                            a = Mathf.SmoothStep(0.0f, 0.95f, (r - 44f) / 7f);
                        }
                        else
                        {
                            a = Mathf.SmoothStep(0.95f, 0.0f, (r - 51f) / 11f);
                        }
                    }
                    bool brightRim = (r >= 49.5f && r <= 53.0f);
                    Color col = brightRim
                        ? new Color(1.0f, 0.93f, 0.52f, a)
                        : new Color(1.0f, 0.80f, 0.22f, a * 0.82f);
                    px[y * S + x] = col;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            s_cleanGoldHaloSprite = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 100f);
            return s_cleanGoldHaloSprite;
        }

        /// <summary>
        /// Clean numberless casino chip token sprite (colored striped outer rim + clean dark center medallion)
        /// used for dynamic bet badges and custom chip amounts so dynamic numbers render crystal-clear with zero double digits.
        /// </summary>
        public static Sprite GetBlankChipBadgeSprite(int amount)
        {
            int tier = NormalizeChipDenom(amount);
            Sprite cached;
            if (s_blankChipBadgeSprites.TryGetValue(tier, out cached) && cached != null)
            {
                return cached;
            }

            Texture2D embeddedBlank = GetTexture("ChipBlank_" + tier + ".png", false, false);
            if (embeddedBlank != null && embeddedBlank != Texture2D.whiteTexture && embeddedBlank.width >= 64)
            {
                Sprite embeddedSp = Sprite.Create(
                    embeddedBlank,
                    new Rect(0f, 0f, embeddedBlank.width, embeddedBlank.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
                embeddedSp.name = "CasSpr_ChipBlank_" + tier;
                s_blankChipBadgeSprites[tier] = embeddedSp;
                return embeddedSp;
            }

            Color rimPrimary;
            Color rimAccent = new Color(0.96f, 0.90f, 0.74f, 1f);
            Color centerFill = new Color(0.10f, 0.10f, 0.13f, 1f);

            if (tier >= 1000000)      { rimPrimary = new Color(0.08f, 0.07f, 0.11f, 1f); rimAccent = new Color(1.00f, 0.84f, 0.30f, 1f); }
            else if (tier >= 100000)  { rimPrimary = new Color(0.91f, 0.87f, 0.78f, 1f); rimAccent = new Color(0.69f, 0.52f, 0.15f, 1f); centerFill = new Color(0.88f, 0.84f, 0.74f, 1f); }
            else if (tier >= 50000)   { rimPrimary = new Color(0.61f, 0.14f, 0.09f, 1f); rimAccent = new Color(0.99f, 0.84f, 0.36f, 1f); }
            else if (tier >= 30000)   { rimPrimary = new Color(0.14f, 0.17f, 0.49f, 1f); rimAccent = new Color(0.96f, 0.77f, 0.53f, 1f); }
            else if (tier >= 15000)   { rimPrimary = new Color(0.07f, 0.44f, 0.36f, 1f); rimAccent = new Color(0.95f, 0.72f, 0.38f, 1f); }
            else if (tier >= 10000)   { rimPrimary = new Color(0.25f, 0.31f, 0.41f, 1f); rimAccent = new Color(0.93f, 0.94f, 0.97f, 1f); }
            else if (tier >= 5000)    { rimPrimary = new Color(0.52f, 0.09f, 0.16f, 1f); rimAccent = new Color(0.96f, 0.79f, 0.38f, 1f); }
            else if (tier >= 2500)    { rimPrimary = new Color(0.09f, 0.50f, 0.61f, 1f); rimAccent = new Color(0.96f, 0.83f, 0.46f, 1f); }
            else if (tier >= 1000)    { rimPrimary = new Color(0.84f, 0.49f, 0.07f, 1f); rimAccent = new Color(0.16f, 0.13f, 0.11f, 1f); }
            else if (tier >= 500)     { rimPrimary = new Color(0.41f, 0.15f, 0.60f, 1f); rimAccent = new Color(0.95f, 0.78f, 0.38f, 1f); }
            else if (tier >= 250)     { rimPrimary = new Color(0.72f, 0.20f, 0.42f, 1f); rimAccent = new Color(0.97f, 0.86f, 0.57f, 1f); }
            else if (tier >= 100)     { rimPrimary = new Color(0.14f, 0.14f, 0.18f, 1f); rimAccent = new Color(0.98f, 0.80f, 0.28f, 1f); }
            else if (tier >= 50)      { rimPrimary = new Color(0.11f, 0.46f, 0.25f, 1f); rimAccent = new Color(0.96f, 0.82f, 0.34f, 1f); }
            else if (tier >= 10)      { rimPrimary = new Color(0.14f, 0.34f, 0.68f, 1f); }
            else if (tier >= 5)       { rimPrimary = new Color(0.72f, 0.14f, 0.17f, 1f); }
            else                      { rimPrimary = new Color(0.84f, 0.80f, 0.72f, 1f); rimAccent = new Color(0.24f, 0.26f, 0.34f, 1f); centerFill = new Color(0.86f, 0.82f, 0.74f, 1f); }

            const int S = 96;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "CasTex_BlankChip_" + tier;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] px = new Color[S * S];
            float c = (S - 1) * 0.5f;
            const float outerR = 45.0f;
            const float stripeInR = 34.5f;
            const float goldRingInR = 31.8f;

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > outerR + 1.2f)
                    {
                        px[y * S + x] = Color.clear;
                        continue;
                    }

                    float aa = Mathf.Clamp01(outerR + 1.0f - r);
                    float ang = Mathf.Atan2(dy, dx);
                    if (ang < 0f) ang += Mathf.PI * 2f;
                    float bevel = Mathf.Clamp01((-dx * 0.65f + dy * 0.65f) / outerR * 0.45f + 0.55f);

                    Color col;
                    if (r >= outerR - 2.2f)
                    {
                        col = new Color(0.94f, 0.78f, 0.34f, 1f) * bevel;
                    }
                    else if (r >= stripeInR)
                    {
                        int sec = Mathf.FloorToInt((ang / (Mathf.PI * 2f)) * 12f) % 12;
                        col = ((sec % 2 == 0) ? rimPrimary : rimAccent) * (0.78f + 0.26f * bevel);
                    }
                    else if (r >= goldRingInR)
                    {
                        col = new Color(0.95f, 0.80f, 0.36f, 1f);
                    }
                    else
                    {
                        col = centerFill * (0.88f + 0.16f * bevel);
                    }

                    col.a = aa;
                    px[y * S + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 100f);
            s_blankChipBadgeSprites[tier] = sp;
            return sp;
        }

        public static int NormalizeChipDenom(int denom)
        {
            if (denom >= 1000000) return 1000000;
            if (denom >= 100000)  return 100000;
            if (denom >= 50000)   return 50000;
            if (denom >= 30000)   return 30000;
            if (denom >= 15000)   return 15000;
            if (denom >= 10000)   return 10000;
            if (denom >= 5000)    return 5000;
            if (denom >= 2500)    return 2500;
            if (denom >= 1000)    return 1000;
            if (denom >= 500)     return 500;
            if (denom >= 250)     return 250;
            if (denom >= 100)     return 100;
            if (denom >= 50)      return 50;
            if (denom >= 10)      return 10;
            if (denom >= 5)       return 5;
            return 1;
        }

        public static string FormatChipShortLabel(int denom)
        {
            if (denom >= 1000000) return (denom / 1000000) + "M";
            if (denom >= 1000)
            {
                if (denom % 1000 == 500) return (denom / 1000) + ".5K";
                return (denom / 1000) + "K";
            }
            return denom.ToString();
        }

        public static Sprite GetSlotSymbolSprite(int sym0To5)
        {
            int s = Mathf.Clamp(sym0To5, 0, 5);
            return GetSprite("SlotSym_" + s + ".png");
        }

        // ====================================================================
        // VALHEIM 1.0 SAFE SHADER & MATERIAL FACTORY
        // ====================================================================
        public static Shader ResolveValheimSurfaceShader()
        {
            if (s_cachedSurfaceShader != null) return s_cachedSurfaceShader;

            string[] donors = new string[] { "Coins", "Ruby", "dvergrprops_table", "blackmarble_1x1" };
            for (int i = 0; i < donors.Length; i++)
            {
                GameObject d = PrefabManager.Instance != null ? PrefabManager.Instance.GetPrefab(donors[i]) : null;
                if (d == null && ZNetScene.instance != null) d = ZNetScene.instance.GetPrefab(donors[i]);
                if (d != null)
                {
                    MeshRenderer mr = d.GetComponentInChildren<MeshRenderer>(true);
                    if (mr != null && mr.sharedMaterial != null && mr.sharedMaterial.shader != null)
                    {
                        s_cachedSurfaceShader = mr.sharedMaterial.shader;
                        return s_cachedSurfaceShader;
                    }
                }
            }

            s_cachedSurfaceShader = Shader.Find("Custom/Piece") ?? Shader.Find("Sprites/Default");
            return s_cachedSurfaceShader;
        }

        public static Material CreateValheimMaterial(Texture2D mainTex, float metallic, float glossiness, Color tint, Color emission)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                return null;
            }

            Shader sh = ResolveValheimSurfaceShader();
            if (sh == null) return null;

            Material mat = new Material(sh);
            Texture2D tex = mainTex != null ? mainTex : Texture2D.whiteTexture;
            mat.mainTexture = tex;
            mat.color = tint;

            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", glossiness);

            if (emission.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
            }
            return mat;
        }

        // ====================================================================
        // HIGH-DPI GRAPHICAL PLAYING CARDS (256x384: CardBack + 52 Card Faces)
        // ====================================================================
        public static Texture2D GetCardTexture(int card)
        {
            if (card < 0)
            {
                return GetTexture("CardBack.png", false);
            }

            int clamped = Mathf.Clamp(card, 0, 51);
            Texture2D tex;
            if (s_cardTextures.TryGetValue(clamped, out tex) && tex != null)
            {
                return tex;
            }

            EnsureCardFaceBaseLoaded();
            Color32[] px = new Color32[s_cardFaceBasePixels.Length];
            Array.Copy(s_cardFaceBasePixels, px, px.Length);

            int rank = CasinoCardEngine.CardRank(clamped); // 0='2' .. 12='A'
            int suit = CasinoCardEngine.CardSuit(clamped); // 0=♠, 1=♥, 2=♦, 3=♣
            bool isRed = (suit == 1 || suit == 2);

            Color inkCol = isRed ? new Color(0.76f, 0.12f, 0.16f, 1f) : new Color(0.10f, 0.11f, 0.15f, 1f);
            Color goldCol = new Color(0.78f, 0.60f, 0.22f, 1f);

            int w = s_cardBaseW;
            int h = s_cardBaseH;

            // Top-Left Index (upright, near top-left: x=33, y=h-42) & Bottom-Right Index (inverted: x=w-33, y=42)
            DrawRankGlyph(px, w, h, 34f, h - 42f, 1.0f, rank, inkCol, false);
            DrawSuitSDF(px, w, h, 34f, h - 82f, 14.5f, suit, inkCol, false);

            DrawRankGlyph(px, w, h, w - 34f, 42f, 1.0f, rank, inkCol, true);
            DrawSuitSDF(px, w, h, w - 34f, 82f, 14.5f, suit, inkCol, true);

            // Center Pips (2..10) or Nordic Court Artwork (J, Q, K, A)
            if (rank <= 8) // 2..10
            {
                int pipCount = rank + 2;
                DrawStandardPipPattern(px, w, h, pipCount, suit, inkCol);
            }
            else if (rank == 12) // Ace — Grand Royal Dvergr Medallion Pip
            {
                DrawSoftRing(px, w, h, w * 0.5f, h * 0.5f, 64f, 2.4f, new Color(0.78f, 0.60f, 0.24f, 0.55f));
                DrawSoftRing(px, w, h, w * 0.5f, h * 0.5f, 56f, 1.4f, new Color(0.78f, 0.60f, 0.24f, 0.38f));
                DrawSuitSDF(px, w, h, w * 0.5f, h * 0.5f, 44f, suit, inkCol, false);
            }
            else // J (9), Q (10), K (11) — Ornate Nordic Court Emblem Frame
            {
                DrawCourtCardCenter(px, w, h, rank, suit, inkCol, goldCol);
            }

            tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "CasCard_" + clamped;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(px);
            tex.Apply(false, false);

            s_cardTextures[clamped] = tex;
            return tex;
        }

        public static Sprite GetCardSprite(int card)
        {
            if (card < 0)
            {
                return GetSprite("CardBack.png");
            }

            int clamped = Mathf.Clamp(card, 0, 51);
            Sprite sp;
            if (s_cardSprites.TryGetValue(clamped, out sp) && sp != null)
            {
                return sp;
            }

            Texture2D tex = GetCardTexture(clamped);
            sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "CasCardSpr_" + clamped;
            s_cardSprites[clamped] = sp;
            return sp;
        }

        private static void EnsureCardFaceBaseLoaded()
        {
            if (s_cardFaceBasePixels != null) return;
            Texture2D baseTex = GetTexture("CardFaceBase.png", false);
            if (baseTex != null && baseTex.width >= 64)
            {
                s_cardBaseW = baseTex.width;
                s_cardBaseH = baseTex.height;
                s_cardFaceBasePixels = baseTex.GetPixels32();
                return;
            }

            s_cardBaseW = 256;
            s_cardBaseH = 384;
            s_cardFaceBasePixels = new Color32[s_cardBaseW * s_cardBaseH];
            Color32 ivory = new Color32(246, 238, 220, 255);
            for (int i = 0; i < s_cardFaceBasePixels.Length; i++) s_cardFaceBasePixels[i] = ivory;
        }

        private static void DrawStandardPipPattern(Color32[] px, int w, int h, int count, int suit, Color col)
        {
            float cx = w * 0.5f;
            float lx = w * 0.33f;
            float rx = w * 0.67f;

            float topY = h * 0.74f;
            float upperMidY = h * 0.62f;
            float midY = h * 0.50f;
            float lowerMidY = h * 0.38f;
            float botY = h * 0.26f;
            float r = 19.5f;

            switch (count)
            {
                case 2:
                    DrawSuitSDF(px, w, h, cx, topY, r, suit, col, false);
                    DrawSuitSDF(px, w, h, cx, botY, r, suit, col, true);
                    break;
                case 3:
                    DrawSuitSDF(px, w, h, cx, topY, r, suit, col, false);
                    DrawSuitSDF(px, w, h, cx, midY, r, suit, col, false);
                    DrawSuitSDF(px, w, h, cx, botY, r, suit, col, true);
                    break;
                case 4:
                    DrawSuitSDF(px, w, h, lx, topY, r, suit, col, false);
                    DrawSuitSDF(px, w, h, rx, topY, r, suit, col, false);
                    DrawSuitSDF(px, w, h, lx, botY, r, suit, col, true);
                    DrawSuitSDF(px, w, h, rx, botY, r, suit, col, true);
                    break;
                case 5:
                    DrawStandardPipPattern(px, w, h, 4, suit, col);
                    DrawSuitSDF(px, w, h, cx, midY, r, suit, col, false);
                    break;
                case 6:
                    DrawStandardPipPattern(px, w, h, 4, suit, col);
                    DrawSuitSDF(px, w, h, lx, midY, r, suit, col, false);
                    DrawSuitSDF(px, w, h, rx, midY, r, suit, col, false);
                    break;
                case 7:
                    DrawStandardPipPattern(px, w, h, 6, suit, col);
                    DrawSuitSDF(px, w, h, cx, upperMidY, r, suit, col, false);
                    break;
                case 8:
                    DrawStandardPipPattern(px, w, h, 7, suit, col);
                    DrawSuitSDF(px, w, h, cx, lowerMidY, r, suit, col, true);
                    break;
                case 9:
                    DrawSuitSDF(px, w, h, lx, topY, 18f, suit, col, false);
                    DrawSuitSDF(px, w, h, rx, topY, 18f, suit, col, false);
                    DrawSuitSDF(px, w, h, lx, h * 0.58f, 18f, suit, col, false);
                    DrawSuitSDF(px, w, h, rx, h * 0.58f, 18f, suit, col, false);
                    DrawSuitSDF(px, w, h, cx, midY, 18.5f, suit, col, false);
                    DrawSuitSDF(px, w, h, lx, h * 0.42f, 18f, suit, col, true);
                    DrawSuitSDF(px, w, h, rx, h * 0.42f, 18f, suit, col, true);
                    DrawSuitSDF(px, w, h, lx, botY, 18f, suit, col, true);
                    DrawSuitSDF(px, w, h, rx, botY, 18f, suit, col, true);
                    break;
                case 10:
                    DrawSuitSDF(px, w, h, lx, topY, 17.5f, suit, col, false);
                    DrawSuitSDF(px, w, h, rx, topY, 17.5f, suit, col, false);
                    DrawSuitSDF(px, w, h, cx, h * 0.66f, 17.5f, suit, col, false);
                    DrawSuitSDF(px, w, h, lx, h * 0.58f, 17.5f, suit, col, false);
                    DrawSuitSDF(px, w, h, rx, h * 0.58f, 17.5f, suit, col, false);
                    DrawSuitSDF(px, w, h, lx, h * 0.42f, 17.5f, suit, col, true);
                    DrawSuitSDF(px, w, h, rx, h * 0.42f, 17.5f, suit, col, true);
                    DrawSuitSDF(px, w, h, cx, h * 0.34f, 17.5f, suit, col, true);
                    DrawSuitSDF(px, w, h, lx, botY, 17.5f, suit, col, true);
                    DrawSuitSDF(px, w, h, rx, botY, 17.5f, suit, col, true);
                    break;
            }
        }

        private static void DrawCourtCardCenter(Color32[] px, int w, int h, int rank, int suit, Color inkCol, Color goldCol)
        {
            // Ornate inner court tapestry rectangle (x: 62..194, y: 76..308)
            float x0 = 62f, x1 = w - 62f, y0 = 78f, y1 = h - 78f;
            Color tintBg = new Color(goldCol.r, goldCol.g, goldCol.b, 0.13f);
            FillSoftBox(px, w, h, x0, y0, x1, y1, tintBg);

            // Double golden border
            DrawLineSegment(px, w, h, x0, y0, x1, y0, 2.2f, goldCol);
            DrawLineSegment(px, w, h, x1, y0, x1, y1, 2.2f, goldCol);
            DrawLineSegment(px, w, h, x1, y1, x0, y1, 2.2f, goldCol);
            DrawLineSegment(px, w, h, x0, y1, x0, y0, 2.2f, goldCol);

            // Corner suits inside court frame
            DrawSuitSDF(px, w, h, x0 + 18f, y1 - 20f, 12f, suit, inkCol, false);
            DrawSuitSDF(px, w, h, x1 - 18f, y0 + 20f, 12f, suit, inkCol, true);

            float cx = w * 0.5f;
            float cy = h * 0.5f;
            DrawSoftRing(px, w, h, cx, cy, 48f, 2.6f, goldCol);

            // Nordic Crown emblem above medallion for King/Queen, Runic Shield/Axe crest for Jack
            if (rank == 11) // King: Forged 3-peak Royal Crown + large center glyph
            {
                DrawCrownMotif(px, w, h, cx, cy + 56f, 28f, goldCol, inkCol, true);
                DrawCrownMotif(px, w, h, cx, cy - 56f, 28f, goldCol, inkCol, false);
            }
            else if (rank == 10) // Queen: Diadem tiara
            {
                DrawCrownMotif(px, w, h, cx, cy + 54f, 22f, goldCol, inkCol, true);
                DrawCrownMotif(px, w, h, cx, cy - 54f, 22f, goldCol, inkCol, false);
            }
            else // Jack: Crossed Dvergr spear/diamond emblem
            {
                DrawLineSegment(px, w, h, cx - 22f, cy + 54f, cx + 22f, cy + 68f, 2.5f, goldCol);
                DrawLineSegment(px, w, h, cx + 22f, cy + 54f, cx - 22f, cy + 68f, 2.5f, goldCol);
                DrawLineSegment(px, w, h, cx - 22f, cy - 54f, cx + 22f, cy - 68f, 2.5f, goldCol);
                DrawLineSegment(px, w, h, cx + 22f, cy - 54f, cx - 22f, cy - 68f, 2.5f, goldCol);
            }

            DrawSuitSDF(px, w, h, cx, cy, 29f, suit, new Color(goldCol.r, goldCol.g, goldCol.b, 0.35f), false);
            DrawRankGlyph(px, w, h, cx, cy, 1.85f, rank, inkCol, false);
        }

        private static void DrawCrownMotif(Color32[] px, int w, int h, float cx, float baseY, float halfW, Color gold, Color gem, bool upright)
        {
            float dir = upright ? 1f : -1f;
            DrawLineSegment(px, w, h, cx - halfW, baseY, cx + halfW, baseY, 3.0f, gold);
            DrawLineSegment(px, w, h, cx - halfW, baseY, cx - halfW * 0.85f, baseY + dir * 18f, 2.4f, gold);
            DrawLineSegment(px, w, h, cx - halfW * 0.85f, baseY + dir * 18f, cx - halfW * 0.35f, baseY + dir * 8f, 2.2f, gold);
            DrawLineSegment(px, w, h, cx - halfW * 0.35f, baseY + dir * 8f, cx, baseY + dir * 23f, 2.5f, gold);
            DrawLineSegment(px, w, h, cx, baseY + dir * 23f, cx + halfW * 0.35f, baseY + dir * 8f, 2.5f, gold);
            DrawLineSegment(px, w, h, cx + halfW * 0.35f, baseY + dir * 8f, cx + halfW * 0.85f, baseY + dir * 18f, 2.2f, gold);
            DrawLineSegment(px, w, h, cx + halfW * 0.85f, baseY + dir * 18f, cx + halfW, baseY, 2.4f, gold);
            DrawSoftDisc(px, w, h, cx, baseY + dir * 24f, 3.2f, gem);
        }

        // ====================================================================
        // ANTI-ALIASED SDF SUIT & VECTOR RANK RENDERERS
        // ====================================================================
        private static void DrawSuitSDF(Color32[] px, int w, int h, float cx, float cy, float size, int suit, Color col, bool inverted)
        {
            int minX = Mathf.Max(4, Mathf.FloorToInt(cx - size * 1.25f));
            int maxX = Mathf.Min(w - 5, Mathf.CeilToInt(cx + size * 1.25f));
            int minY = Mathf.Max(4, Mathf.FloorToInt(cy - size * 1.25f));
            int maxY = Mathf.Min(h - 5, Mathf.CeilToInt(cy + size * 1.25f));

            float invS = 1f / Mathf.Max(1f, size);
            float aa = 1.35f * invS;

            for (int y = minY; y <= maxY; y++)
            {
                float ny = ((y - cy) * invS) * (inverted ? -1f : 1f); // +ny = UP on upright icon
                for (int x = minX; x <= maxX; x++)
                {
                    float nx = (x - cx) * invS;
                    float ax = Mathf.Abs(nx);
                    float d = 1f;

                    if (suit == 2) // ♦ Diamond (classic curved casino diamond)
                    {
                        d = (ax * 1.08f + Mathf.Abs(ny) * 0.84f) - 0.86f;
                    }
                    else if (suit == 1) // ♥ Heart
                    {
                        float dLobe = Vector2.Distance(new Vector2(ax, ny), new Vector2(0.36f, 0.30f)) - 0.43f;
                        // Tapered V bottom from y=0.22 down to tip at (0, -0.86)
                        float t = Mathf.Clamp01((ny + 0.86f) / 1.12f);
                        float halfWidth = t * 0.78f;
                        float dCone = (ny > 0.26f || ny < -0.88f) ? 1f : (ax - halfWidth);
                        d = Mathf.Min(dLobe, dCone);
                    }
                    else if (suit == 0) // ♠ Spade (inverted heart + flaring stem)
                    {
                        float ipy = -ny + 0.10f;
                        float dLobe = Vector2.Distance(new Vector2(ax, ipy), new Vector2(0.36f, 0.28f)) - 0.40f;
                        float t = Mathf.Clamp01((ipy + 0.82f) / 1.08f);
                        float dCone = (ipy > 0.24f || ipy < -0.84f) ? 1f : (ax - t * 0.75f);
                        float dStem = (ny > -0.10f || ny < -0.86f)
                            ? 1f
                            : (ax - Mathf.Lerp(0.08f, 0.30f, Mathf.Clamp01((-ny - 0.10f) / 0.76f)));
                        d = Mathf.Min(Mathf.Min(dLobe, dCone), dStem);
                    }
                    else // ♣ Club (3 round lobes + flaring stem)
                    {
                        float dTop = Vector2.Distance(new Vector2(0f, 0.38f), new Vector2(nx, ny)) - 0.34f;
                        float dSide = Vector2.Distance(new Vector2(0.38f, -0.05f), new Vector2(ax, ny)) - 0.34f;
                        float dCenter = Vector2.Distance(Vector2.zero, new Vector2(nx, ny - 0.06f)) - 0.20f;
                        float dStem = (ny > -0.05f || ny < -0.86f)
                            ? 1f
                            : (ax - Mathf.Lerp(0.08f, 0.30f, Mathf.Clamp01((-ny - 0.05f) / 0.80f)));
                        d = Mathf.Min(Mathf.Min(dTop, dSide), Mathf.Min(dCenter, dStem));
                    }

                    if (d < aa)
                    {
                        float cov = Mathf.Clamp01(0.5f - d / (aa * 1.4f));
                        BlendPixel(px, y * w + x, col, cov);
                    }
                }
            }
        }

        private static void DrawRankGlyph(Color32[] px, int w, int h, float cx, float cy, float scale, int rank, Color col, bool inverted)
        {
            float s = inverted ? -scale : scale;
            float th = 2.7f * scale;
            float hw = 9.0f * s;
            float hh = 13.5f * s;

            if (rank == 8) // "10"
            {
                float c1 = cx - 7.5f * s;
                float c0 = cx + 5.5f * s;
                DrawLineSegment(px, w, h, c1, cy - hh, c1, cy + hh, th, col);
                DrawLineSegment(px, w, h, c1 - 3.5f * s, cy + hh * 0.72f, c1, cy + hh, th * 0.85f, col);
                DrawOvalStroke(px, w, h, c0, cy, 7.2f * scale, Mathf.Abs(hh), th, 0f, 360f, col);
                return;
            }

            switch (rank)
            {
                case 0: // 2
                    DrawArcStroke(px, w, h, cx, cy + hh * 0.45f, Mathf.Abs(hw), Mathf.Abs(hh * 0.55f), th, -20f, 195f, inverted, col);
                    DrawLineSegment(px, w, h, cx + hw * 0.92f, cy + hh * 0.25f, cx - hw, cy - hh, th, col);
                    DrawLineSegment(px, w, h, cx - hw, cy - hh, cx + hw, cy - hh, th, col);
                    break;
                case 1: // 3
                    DrawArcStroke(px, w, h, cx, cy + hh * 0.48f, Mathf.Abs(hw * 0.92f), Mathf.Abs(hh * 0.50f), th, -95f, 165f, inverted, col);
                    DrawArcStroke(px, w, h, cx, cy - hh * 0.48f, Mathf.Abs(hw), Mathf.Abs(hh * 0.52f), th, -165f, 95f, inverted, col);
                    break;
                case 2: // 4
                    DrawLineSegment(px, w, h, cx + hw * 0.45f, cy - hh, cx + hw * 0.45f, cy + hh, th, col);
                    DrawLineSegment(px, w, h, cx + hw * 0.45f, cy + hh, cx - hw, cy - hh * 0.32f, th, col);
                    DrawLineSegment(px, w, h, cx - hw, cy - hh * 0.32f, cx + hw, cy - hh * 0.32f, th, col);
                    break;
                case 3: // 5
                    DrawLineSegment(px, w, h, cx + hw * 0.9f, cy + hh, cx - hw * 0.85f, cy + hh, th, col);
                    DrawLineSegment(px, w, h, cx - hw * 0.85f, cy + hh, cx - hw * 0.90f, cy + hh * 0.08f, th, col);
                    DrawArcStroke(px, w, h, cx - hw * 0.05f, cy - hh * 0.40f, Mathf.Abs(hw), Mathf.Abs(hh * 0.60f), th, -155f, 125f, inverted, col);
                    break;
                case 4: // 6
                    DrawOvalStroke(px, w, h, cx, cy - hh * 0.40f, Mathf.Abs(hw * 0.95f), Mathf.Abs(hh * 0.58f), th, 0f, 360f, col);
                    DrawLineSegment(px, w, h, cx - hw * 0.92f, cy - hh * 0.32f, cx + hw * 0.45f, cy + hh, th, col);
                    break;
                case 5: // 7
                    DrawLineSegment(px, w, h, cx - hw, cy + hh, cx + hw, cy + hh, th, col);
                    DrawLineSegment(px, w, h, cx + hw, cy + hh, cx - hw * 0.30f, cy - hh, th, col);
                    break;
                case 6: // 8
                    DrawOvalStroke(px, w, h, cx, cy + hh * 0.48f, Mathf.Abs(hw * 0.86f), Mathf.Abs(hh * 0.48f), th, 0f, 360f, col);
                    DrawOvalStroke(px, w, h, cx, cy - hh * 0.48f, Mathf.Abs(hw), Mathf.Abs(hh * 0.52f), th, 0f, 360f, col);
                    break;
                case 7: // 9
                    DrawOvalStroke(px, w, h, cx, cy + hh * 0.40f, Mathf.Abs(hw * 0.95f), Mathf.Abs(hh * 0.58f), th, 0f, 360f, col);
                    DrawLineSegment(px, w, h, cx + hw * 0.92f, cy + hh * 0.32f, cx - hw * 0.45f, cy - hh, th, col);
                    break;
                case 9: // J
                    DrawLineSegment(px, w, h, cx - hw * 0.2f, cy + hh, cx + hw * 0.9f, cy + hh, th, col);
                    DrawLineSegment(px, w, h, cx + hw * 0.45f, cy + hh, cx + hw * 0.45f, cy - hh * 0.45f, th, col);
                    DrawArcStroke(px, w, h, cx - hw * 0.18f, cy - hh * 0.45f, Mathf.Abs(hw * 0.64f), Mathf.Abs(hh * 0.52f), th, -180f, 0f, inverted, col);
                    break;
                case 10: // Q
                    DrawOvalStroke(px, w, h, cx, cy + hh * 0.06f, Mathf.Abs(hw * 1.02f), Mathf.Abs(hh * 0.92f), th, 0f, 360f, col);
                    DrawLineSegment(px, w, h, cx + hw * 0.18f, cy - hh * 0.38f, cx + hw * 1.08f, cy - hh * 1.05f, th, col);
                    break;
                case 11: // K
                    DrawLineSegment(px, w, h, cx - hw * 0.85f, cy - hh, cx - hw * 0.85f, cy + hh, th, col);
                    DrawLineSegment(px, w, h, cx + hw * 0.90f, cy + hh, cx - hw * 0.78f, cy + hh * 0.05f, th, col);
                    DrawLineSegment(px, w, h, cx - hw * 0.42f, cy + hh * 0.20f, cx + hw * 0.95f, cy - hh, th, col);
                    break;
                default: // 12 = A
                    DrawLineSegment(px, w, h, cx, cy + hh, cx - hw, cy - hh, th, col);
                    DrawLineSegment(px, w, h, cx, cy + hh, cx + hw, cy - hh, th, col);
                    DrawLineSegment(px, w, h, cx - hw * 0.62f, cy - hh * 0.26f, cx + hw * 0.62f, cy - hh * 0.26f, th * 0.9f, col);
                    break;
            }
        }

        // ====================================================================
        // 3D & 2D IVORY DIE FACES (1..6)
        // ====================================================================
        public static Sprite GetDieFaceSprite(int face1To6)
        {
            int f = Mathf.Clamp(face1To6, 1, 6);
            Sprite sp;
            if (s_dieSprites.TryGetValue(f, out sp) && sp != null) return sp;

            Texture2D atlas = GetDie3DAtlasTexture();
            // Face f (1..6): col = (f - 1) % 3, row = (f - 1) / 3 (each cell 128x128 in 384x256)
            int col = (f - 1) % 3;
            int row = (f - 1) / 3;
            sp = Sprite.Create(atlas, new Rect(col * 128f, row * 128f, 128f, 128f), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "CasDieSpr_" + f;
            s_dieSprites[f] = sp;
            return sp;
        }

        public static Texture2D GetDie3DAtlasTexture()
        {
            if (s_dieCubeAtlas != null) return s_dieCubeAtlas;

            int W = 384, H = 256;
            Color32[] px = new Color32[W * H];
            Color32 ivory = new Color32(246, 239, 222, 255);
            for (int i = 0; i < px.Length; i++) px[i] = ivory;

            Color gold = new Color(0.80f, 0.62f, 0.24f, 0.95f);
            Color crimsonPip = new Color(0.76f, 0.14f, 0.16f, 1f);
            Color obsidianPip = new Color(0.11f, 0.11f, 0.15f, 1f);

            for (int f = 1; f <= 6; f++)
            {
                int col = (f - 1) % 3;
                int row = (f - 1) / 3;
                float x0 = col * 128f;
                float y0 = row * 128f;

                // Subtle golden inset border per face
                DrawLineSegment(px, W, H, x0 + 8f, y0 + 8f, x0 + 120f, y0 + 8f, 2.2f, gold);
                DrawLineSegment(px, W, H, x0 + 120f, y0 + 8f, x0 + 120f, y0 + 120f, 2.2f, gold);
                DrawLineSegment(px, W, H, x0 + 120f, y0 + 120f, x0 + 8f, y0 + 120f, 2.2f, gold);
                DrawLineSegment(px, W, H, x0 + 8f, y0 + 120f, x0 + 8f, y0 + 8f, 2.2f, gold);

                float cx = x0 + 64f;
                float cy = y0 + 64f;
                float d = 31f;
                Color pipCol = (f == 1 || f == 4) ? crimsonPip : obsidianPip;
                float pr = (f == 1) ? 14.5f : 10.2f;

                if (f == 1 || f == 3 || f == 5) DrawSoftDisc(px, W, H, cx, cy, pr, pipCol);
                if (f >= 2)
                {
                    DrawSoftDisc(px, W, H, cx - d, cy + d, pr, pipCol);
                    DrawSoftDisc(px, W, H, cx + d, cy - d, pr, pipCol);
                }
                if (f >= 4)
                {
                    DrawSoftDisc(px, W, H, cx + d, cy + d, pr, pipCol);
                    DrawSoftDisc(px, W, H, cx - d, cy - d, pr, pipCol);
                }
                if (f == 6)
                {
                    DrawSoftDisc(px, W, H, cx - d, cy, pr, pipCol);
                    DrawSoftDisc(px, W, H, cx + d, cy, pr, pipCol);
                }
            }

            s_dieCubeAtlas = new Texture2D(W, H, TextureFormat.RGBA32, false);
            s_dieCubeAtlas.name = "CasDie3DAtlas";
            s_dieCubeAtlas.wrapMode = TextureWrapMode.Clamp;
            s_dieCubeAtlas.filterMode = FilterMode.Bilinear;
            s_dieCubeAtlas.SetPixels32(px);
            s_dieCubeAtlas.Apply(false, false);
            return s_dieCubeAtlas;
        }

        // ====================================================================
        // LOW-LEVEL ANTI-ALIASED PIXEL PRIMITIVES
        // ====================================================================
        private static void DrawLineSegment(Color32[] px, int w, int h, float x0, float y0, float x1, float y1, float radius, Color col)
        {
            int minX = Mathf.Max(2, Mathf.FloorToInt(Mathf.Min(x0, x1) - radius - 2f));
            int maxX = Mathf.Min(w - 3, Mathf.CeilToInt(Mathf.Max(x0, x1) + radius + 2f));
            int minY = Mathf.Max(2, Mathf.FloorToInt(Mathf.Min(y0, y1) - radius - 2f));
            int maxY = Mathf.Min(h - 3, Mathf.CeilToInt(Mathf.Max(y0, y1) + radius + 2f));

            Vector2 a = new Vector2(x0, y0);
            Vector2 b = new Vector2(x1, y1);
            Vector2 ab = b - a;
            float abLenSq = Mathf.Max(0.0001f, ab.sqrMagnitude);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / abLenSq);
                    float dist = Vector2.Distance(p, a + ab * t);
                    if (dist <= radius + 1.0f)
                    {
                        float cov = Mathf.Clamp01(radius + 0.5f - dist);
                        BlendPixel(px, y * w + x, col, cov);
                    }
                }
            }
        }

        private static void DrawOvalStroke(Color32[] px, int w, int h, float cx, float cy, float rx, float ry, float thickness, float degStart, float degEnd, Color col)
        {
            int steps = 28;
            float prevX = 0f, prevY = 0f;
            for (int i = 0; i <= steps; i++)
            {
                float rad = Mathf.Lerp(degStart, degEnd, (float)i / steps) * Mathf.Deg2Rad;
                float x = cx + Mathf.Cos(rad) * rx;
                float y = cy + Mathf.Sin(rad) * ry;
                if (i > 0) DrawLineSegment(px, w, h, prevX, prevY, x, y, thickness * 0.85f, col);
                prevX = x;
                prevY = y;
            }
        }

        private static void DrawArcStroke(Color32[] px, int w, int h, float cx, float cy, float rx, float ry, float thickness, float degStart, float degEnd, bool inverted, Color col)
        {
            int steps = 22;
            float sign = inverted ? -1f : 1f;
            float prevX = 0f, prevY = 0f;
            for (int i = 0; i <= steps; i++)
            {
                float rad = Mathf.Lerp(degStart, degEnd, (float)i / steps) * Mathf.Deg2Rad;
                float x = cx + Mathf.Cos(rad) * rx * sign;
                float y = cy + Mathf.Sin(rad) * ry * sign;
                if (i > 0) DrawLineSegment(px, w, h, prevX, prevY, x, y, thickness * 0.85f, col);
                prevX = x;
                prevY = y;
            }
        }

        private static void DrawSoftDisc(Color32[] px, int w, int h, float cx, float cy, float radius, Color col)
        {
            int minX = Mathf.Max(2, Mathf.FloorToInt(cx - radius - 2f));
            int maxX = Mathf.Min(w - 3, Mathf.CeilToInt(cx + radius + 2f));
            int minY = Mathf.Max(2, Mathf.FloorToInt(cy - radius - 2f));
            int maxY = Mathf.Min(h - 3, Mathf.CeilToInt(cy + radius + 2f));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    if (d <= radius + 1.0f)
                    {
                        BlendPixel(px, y * w + x, col, Mathf.Clamp01(radius + 0.5f - d));
                    }
                }
            }
        }

        private static void DrawSoftRing(Color32[] px, int w, int h, float cx, float cy, float radius, float halfThick, Color col)
        {
            int minX = Mathf.Max(2, Mathf.FloorToInt(cx - radius - halfThick - 2f));
            int maxX = Mathf.Min(w - 3, Mathf.CeilToInt(cx + radius + halfThick + 2f));
            int minY = Mathf.Max(2, Mathf.FloorToInt(cy - radius - halfThick - 2f));
            int maxY = Mathf.Min(h - 3, Mathf.CeilToInt(cy + radius + halfThick + 2f));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) - radius);
                    if (d <= halfThick + 1.0f)
                    {
                        BlendPixel(px, y * w + x, col, Mathf.Clamp01(halfThick + 0.5f - d));
                    }
                }
            }
        }

        private static void FillSoftBox(Color32[] px, int w, int h, float x0, float y0, float x1, float y1, Color col)
        {
            int ix0 = Mathf.Clamp(Mathf.RoundToInt(x0), 2, w - 3);
            int ix1 = Mathf.Clamp(Mathf.RoundToInt(x1), 2, w - 3);
            int iy0 = Mathf.Clamp(Mathf.RoundToInt(y0), 2, h - 3);
            int iy1 = Mathf.Clamp(Mathf.RoundToInt(y1), 2, h - 3);
            for (int y = iy0; y <= iy1; y++)
            {
                for (int x = ix0; x <= ix1; x++)
                {
                    BlendPixel(px, y * w + x, col, 1f);
                }
            }
        }

        private static void BlendPixel(Color32[] px, int idx, Color src, float coverage)
        {
            float a = Mathf.Clamp01(src.a * coverage);
            if (a <= 0.004f) return;
            Color32 dst = px[idx];
            float inv = 1f - a;
            px[idx] = new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(dst.r * inv + src.r * 255f * a), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(dst.g * inv + src.g * 255f * a), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(dst.b * inv + src.b * 255f * a), 0, 255),
                dst.a);
        }
    }
}
