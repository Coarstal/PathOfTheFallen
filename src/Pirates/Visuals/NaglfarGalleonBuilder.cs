using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Loads Blender 5.3-sculpted .bin.gz 3D meshes into Unity with Shader.Find("Standard") PBR materials,
    /// initialized vertex colors (Color32(0,0,0,255)) and uv2=zero (preventing Valheim bloom/highlight bugs),
    /// procedural wood/canvas/iron albedo + bump maps, invisible walkable physics colliders matching the
    /// 38m x 13.4m three-masted Naglfar War Galleon, and soft low-intensity accent lights.
    /// Zero Sprites/Default shaders or glowing particle squares anywhere.
    /// </summary>
    public static class NaglfarGalleonBuilder
    {
        public const float HoldFloorY = -2.15f;
        public const float CabinFloorY = 1.05f;
        public const float MainDeckY = 2.35f;
        public const float ForecastleY = 4.55f;
        public const float QuarterDeckY = 5.35f;
        public const float PoopDeckY = 7.45f;
        public const float HalfBeamWidth = 12.0f;
        public const float ShipScale = 1.0f;
        public const float CandleBarrelWorldScale = 1.15f;
        public const float CabinChestWorldScale = 1.22f;

        private const string ResGalleon = "NaglfarGalleonMesh.bin.gz";
        private const string ResCannon = "NaglfarCannonMesh.bin.gz";
        private const string ResCabinDoor = "NaglfarCabinDoorMesh.bin.gz";
        private const string ResGate = "NaglfarGateMesh.bin.gz";
        private const string ResBridge = "NaglfarBridgeMesh.bin.gz";
        private const string ResChest = "NaglfarCaptainChestMesh.bin.gz";
        private const string ResTricorn = "MorgrimTricornMesh.bin.gz";
        private const string ResLantern = "MorgrimLanternMesh.bin.gz";
        private const string ResCandleBarrel = "ZakenCandleBarrelMesh.bin.gz";
        private const string ResSupplyBarrel = "NaglfarSupplyBarrelMesh.bin.gz";

        public static readonly Vector3[] SupplyBarrelPositions = new Vector3[]
        {
            // Main Deck (4)
            new Vector3(-7.80f, MainDeckY,     19.80f),
            new Vector3( 7.80f, MainDeckY,     19.80f),
            new Vector3(-8.45f, MainDeckY,    -13.55f),
            new Vector3( 8.45f, MainDeckY,    -13.55f),
            // Forecastle & Quarterdeck (2)
            new Vector3(-3.80f, ForecastleY,   21.85f),
            new Vector3( 3.20f, QuarterDeckY, -27.15f),
            // Zaken's Great Cabin (4)
            new Vector3( 7.10f, CabinFloorY,  -16.70f),
            new Vector3( 6.20f, CabinFloorY,  -16.85f),
            new Vector3(-6.90f, CabinFloorY,  -31.30f),
            new Vector3(-7.25f, CabinFloorY,  -26.80f),
            // Lower Cargo Hold (10)
            new Vector3(-4.82f, HoldFloorY,    -3.50f),
            new Vector3(-4.82f, HoldFloorY,    -2.10f),
            new Vector3( 4.82f, HoldFloorY,    -3.50f),
            new Vector3( 4.82f, HoldFloorY,    -2.10f),
            new Vector3(-4.82f, HoldFloorY,     4.80f),
            new Vector3(-4.82f, HoldFloorY,     6.20f),
            new Vector3( 4.82f, HoldFloorY,     4.80f),
            new Vector3( 4.82f, HoldFloorY,     6.20f),
            new Vector3(-4.55f, HoldFloorY,    15.10f),
            new Vector3( 4.55f, HoldFloorY,    15.10f)
        };

        public static readonly Vector3[] CandleBarrelPositions = new Vector3[]
        {
            // Main Deck (4 barrels — right beside the 4 active broadside cannons at Z=-5.80/+5.80, clear of all stairs!)
            new Vector3(-9.85f, MainDeckY,     -4.15f), // Beside Aft Port Cannon (-10.54, -5.80)
            new Vector3( 9.85f, MainDeckY,     -4.15f), // Beside Aft Starboard Cannon (+10.54, -5.80)
            new Vector3(-9.95f, MainDeckY,      7.45f), // Beside Forward Port Cannon (-10.60, +5.80)
            new Vector3( 9.95f, MainDeckY,      7.45f), // Beside Forward Starboard Cannon (+10.60, +5.80)
            // Quarterdeck & Poop Deck (3 barrels — open rails, completely clear of StairP Z=-24.55..-28.00)
            new Vector3(-9.40f, QuarterDeckY, -18.80f),
            new Vector3( 9.40f, QuarterDeckY, -18.80f),
            new Vector3(-6.80f, PoopDeckY,    -34.20f),
            // Forecastle (2 barrels — open Forecastle rails)
            new Vector3(-7.10f, ForecastleY,   27.50f),
            new Vector3( 7.10f, ForecastleY,   27.50f)
        };

        internal class SubmeshData
        {
            public string MatName;
            public Vector3[] Verts;
            public Vector3[] Norms;
            public Vector2[] Uvs;
            public Vector2[] ZeroUV2;
            public Color32[] ZeroCols;
            public int[] Tris;
            public Mesh CachedMesh;
        }

        private static Texture2D s_corsairBakedAlbedo;
        private static Texture2D s_corsairBakedNormal;
        private static Texture2D s_corsairMetalGloss;
        private static Texture2D s_corsairOcclusion;
        private static Texture2D s_corsairMicroNormal;
        private static Texture2D s_corsairVampireFaces;
        private static Texture2D s_corsairFaceEmission;
        private static Texture2D s_zakenHeroAlbedo;
        private static Texture2D s_zakenJewelryAlbedo;
        private static Texture2D s_zakenJewelryNormal;
        private static Texture2D s_zakenJewelryMetalGloss;
        private static Texture2D s_zakenCompassDialAlbedo;
        private static Texture2D s_zakenCompassDialEmission;
        private static Texture2D s_zakenHeroNormal;
        private static Texture2D s_zakenHeroMetalGloss;
        private static Texture2D s_zakenHeroOcclusion;
        private static Texture2D s_zakenHeroEmission;
        private static Texture2D s_rapierBladeAlbedo;
        private static Texture2D s_rapierBladeNormal;
        private static Texture2D s_rapierGuardAlbedo;
        private static Texture2D s_rapierGuardNormal;
        private static Texture2D s_rapierGuardMetalGloss;

        private static readonly Dictionary<string, SubmeshData[]> s_meshCache =
            new Dictionary<string, SubmeshData[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Material> s_matCache =
            new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        private static Shader s_standardShader;
        private static Material s_l2CutoutDonorMat;
        private static bool s_l2CutoutDonorSearched;
        private static Texture2D s_woodTex;
        private static Texture2D s_woodBump;
        private static Texture2D s_canvasTex;
        private static Texture2D s_ironTex;
        private static Texture2D s_runeRingTex;
        private static Texture2D s_zakenCandleBarrelAlbedo;
        private static Texture2D s_candleBarrelBlueEmit;
        private static Texture2D s_candleBarrelOrangeEmit;
        private static Texture2D s_l2FlameBlueSheet;
        private static Texture2D s_l2FlameOrangeSheet;
        private static Texture2D s_l2FlameHaloTex;
        private static Texture2D s_cloudPuffTex;
        private static Texture2D s_seaGlassTex;
        private static Texture2D s_seaGlassBump;
        private static Sprite s_mapIconSprite;
        private static PhysicsMaterial s_glideWallMat;

        private static PhysicsMaterial GetWallGlideMaterial()
        {
            if (s_glideWallMat == null)
            {
                s_glideWallMat = new PhysicsMaterial("Naglfar_WallGlide");
                s_glideWallMat.dynamicFriction = 0.04f;
                s_glideWallMat.staticFriction = 0.04f;
                s_glideWallMat.bounciness = 0f;
                s_glideWallMat.frictionCombine = PhysicsMaterialCombine.Minimum;
                s_glideWallMat.bounceCombine = PhysicsMaterialCombine.Minimum;
            }
            return s_glideWallMat;
        }

        private static bool IsWalkableFloorColliderName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.StartsWith("Deck_", StringComparison.Ordinal) ||
                   name.StartsWith("StairQ_", StringComparison.Ordinal) ||
                   name.StartsWith("StairP_", StringComparison.Ordinal) ||
                   name.StartsWith("StairF_", StringComparison.Ordinal) ||
                   name.StartsWith("StairH_", StringComparison.Ordinal) ||
                   name.StartsWith("Bow_Peak", StringComparison.Ordinal) ||
                   name.StartsWith("Bow_Bowsprit", StringComparison.Ordinal) ||
                   name.StartsWith("NestFloor", StringComparison.Ordinal) ||
                   name.StartsWith("NestEntry", StringComparison.Ordinal) ||
                   name.StartsWith("Yard_", StringComparison.Ordinal);
        }

        public static void Shutdown()
        {
            s_matCache.Clear();
            s_standardShader = null;
            s_l2CutoutDonorMat = null;
            s_l2CutoutDonorSearched = false;
            s_glideWallMat = null;
            s_woodTex = null;
            s_woodBump = null;
            s_canvasTex = null;
            s_ironTex = null;
            s_runeRingTex = null;
            s_zakenCandleBarrelAlbedo = null;
            s_candleBarrelBlueEmit = null;
            s_candleBarrelOrangeEmit = null;
            s_l2FlameBlueSheet = null;
            s_l2FlameOrangeSheet = null;
            s_l2FlameHaloTex = null;
            s_cloudPuffTex = null;
            s_mapIconSprite = null;
            s_corsairBakedAlbedo = null;
            s_corsairBakedNormal = null;
            s_corsairMetalGloss = null;
            s_corsairOcclusion = null;
            s_corsairMicroNormal = null;
            s_corsairVampireFaces = null;
            s_corsairFaceEmission = null;
            s_zakenHeroAlbedo = null;
            s_zakenHeroNormal = null;
            s_zakenHeroMetalGloss = null;
            s_zakenHeroOcclusion = null;
            s_zakenHeroEmission = null;
            s_rapierBladeAlbedo = null;
            s_rapierBladeNormal = null;
            s_rapierGuardAlbedo = null;
            s_rapierGuardNormal = null;
            s_rapierGuardMetalGloss = null;
        }

        public static Shader ResolveSurfaceShader()
        {
            if (s_standardShader != null) return s_standardShader;
            // Weapon/item prefabs use Custom/Piece (NO Custom/StaticRock upward-normal white snow/moss overlay!)
            string[] donors = new string[] { "AxeIron", "SwordIron", "MaceIron", "Coins", "piece_workbench", "wood_wall" };
            for (int i = 0; i < donors.Length; i++)
            {
                GameObject d = Jotunn.Managers.PrefabManager.Instance != null ? Jotunn.Managers.PrefabManager.Instance.GetPrefab(donors[i]) : null;
                if (d == null && ZNetScene.instance != null) d = ZNetScene.instance.GetPrefab(donors[i]);
                if (d == null) continue;

                MeshRenderer[] mrs = d.GetComponentsInChildren<MeshRenderer>(true);
                for (int r = 0; r < mrs.Length; r++)
                {
                    MeshRenderer mr = mrs[r];
                    if (mr == null || mr.sharedMaterial == null || mr.sharedMaterial.shader == null) continue;
                    string sname = mr.sharedMaterial.shader.name ?? "";
                    string sl = sname.ToLowerInvariant();
                    if (sl.Contains("staticrock") || sl.Contains("rock") || sl.Contains("water") ||
                        sl.Contains("mask") || sl.Contains("particle") || sl.Contains("alpha") ||
                        sl.Contains("decal") || sl.Contains("grass") || sl.Contains("vegetation"))
                    {
                        continue;
                    }
                    s_standardShader = mr.sharedMaterial.shader;
                    PiratesModule.LogInfo("Resolved Zaken's Ship surface shader: " + s_standardShader.name + " (from " + donors[i] + ")");
                    return s_standardShader;
                }
            }
            s_standardShader = Shader.Find("Custom/Piece");
            if (s_standardShader == null) s_standardShader = Shader.Find("Standard");
            if (s_standardShader == null) s_standardShader = Shader.Find("UI/Default");
            if (s_standardShader != null)
            {
                PiratesModule.LogInfo("Resolved Zaken's Ship surface shader (fallback): " + s_standardShader.name);
            }
            return s_standardShader;
        }

        private static Material ResolveL2CutoutDonorMaterial()
        {
            if (s_l2CutoutDonorSearched) return s_l2CutoutDonorMat;
            s_l2CutoutDonorSearched = true;

            string[] donors = new string[] {
                "piece_banner01", "piece_banner02", "TrophyDeer", "TrophyBoar",
                "Abomination", "TrophyAbomination", "Root", "Greydwarf"
            };
            for (int i = 0; i < donors.Length; i++)
            {
                GameObject d = Jotunn.Managers.PrefabManager.Instance != null ? Jotunn.Managers.PrefabManager.Instance.GetPrefab(donors[i]) : null;
                if (d == null && ZNetScene.instance != null) d = ZNetScene.instance.GetPrefab(donors[i]);
                if (d == null) continue;

                Renderer[] rends = d.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < rends.Length; r++)
                {
                    Renderer ren = rends[r];
                    if (ren == null || ren.sharedMaterials == null) continue;
                    for (int mIdx = 0; mIdx < ren.sharedMaterials.Length; mIdx++)
                    {
                        Material sm = ren.sharedMaterials[mIdx];
                        if (sm == null || sm.shader == null) continue;
                        string sl = (sm.shader.name ?? "").ToLowerInvariant();
                        if (sl.Contains("staticrock") || sl.Contains("water") || sl.Contains("grass") ||
                            sl.Contains("particle") || sl.Contains("decal") || sl.Contains("vegetation"))
                        {
                            continue;
                        }
                        if (sm.HasProperty("_EmissionColor") && sm.GetColor("_EmissionColor").maxColorComponent > 0.05f)
                        {
                            continue;
                        }
                        if (sm.HasProperty("_Cutoff") && sm.GetFloat("_Cutoff") > 0.05f &&
                            (sl.Contains("creature") || sl.Contains("piece") || sl.Contains("standard")))
                        {
                            s_l2CutoutDonorMat = sm;
                            PiratesModule.LogInfo("[CompanionsL2] Resolved cutout shader donor: " + sm.shader.name + " from " + donors[i]);
                            return s_l2CutoutDonorMat;
                        }
                    }
                }
            }
            return null;
        }

        public static Material GetL2CompanionMaterial(string tag, bool masked, bool hasEmission)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            string cacheKey = "Mat_L2Comp_" + tag;
            Material cached;
            if (s_matCache.TryGetValue(cacheKey, out cached) && cached != null) return cached;

            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = ResolveSurfaceShader();
            if (sh == null) return null;

            Material m = new Material(sh);
            m.name = cacheKey;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;

            bool isWeaponMat = string.Equals(tag, "knife", StringComparison.OrdinalIgnoreCase);

            Texture2D alb = LoadEmbeddedTextureRaw("L2Comp_" + tag + "_alb.png", true, false);
            Color[] albPx = null;
            int albW = 0;
            int albH = 0;
            if (alb != null)
            {
                // Gentle shadow lift + soft highlight roll-off + subtle sea-damp patina to match the ship & candle barrel
                float gamma = hasEmission ? 0.85f : 0.86f;
                float gain = hasEmission ? 1.08f : 1.06f;
                bool tintSeaPatina = (!hasEmission && !isWeaponMat);
                albW = alb.width;
                albH = alb.height;
                albPx = alb.GetPixels();
                for (int pi = 0; pi < albPx.Length; pi++)
                {
                    Color c = albPx[pi];
                    float cr = Mathf.Pow(Mathf.Max(0f, c.r), gamma) * gain;
                    float cg = Mathf.Pow(Mathf.Max(0f, c.g), gamma) * gain;
                    float cb = Mathf.Pow(Mathf.Max(0f, c.b), gamma) * gain;
                    // Soft shoulder compression prevents pale hair/cloth/skulls from blowing out to 1.0 white
                    cr = cr / (1f + 0.24f * cr);
                    cg = cg / (1f + 0.24f * cg);
                    cb = cb / (1f + 0.24f * cb);
                    if (tintSeaPatina)
                    {
                        cr *= 0.95f;
                        cg *= 0.99f;
                        cb *= 0.93f;
                    }
                    c.r = Mathf.Clamp(cr, 0f, 0.78f);
                    c.g = Mathf.Clamp(cg, 0f, 0.78f);
                    c.b = Mathf.Clamp(cb, 0f, 0.78f);
                    albPx[pi] = c;
                }
                alb.SetPixels(albPx);
                alb.Apply(true, true);
                alb.wrapMode = TextureWrapMode.Repeat;
                alb.filterMode = FilterMode.Bilinear;
                alb.anisoLevel = 8;
                m.mainTexture = alb;
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", alb);
            }
            Texture2D nrm = LoadEmbeddedTextureRaw("L2Comp_" + tag + "_nrm.png", true, true);
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                nrm.wrapMode = TextureWrapMode.Repeat;
                nrm.filterMode = FilterMode.Bilinear;
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", nrm);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.05f);
            }
            Texture2D mg = isWeaponMat ? LoadEmbeddedTextureRaw("L2Comp_" + tag + "_mg.png", true, true) : null;
            if (mg != null && m.HasProperty("_MetallicGlossMap"))
            {
                mg.wrapMode = TextureWrapMode.Repeat;
                mg.filterMode = FilterMode.Bilinear;
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetTexture("_MetallicGlossMap", mg);
            }

            m.color = Color.white;
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", isWeaponMat ? 0.32f : 0.04f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", isWeaponMat ? 0.52f : 0.22f);
            if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1.0f);

            if (masked)
            {
                if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 1f);
                if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.38f);
                if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 1);
                m.EnableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHABLEND_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 2450;
            }

            if (hasEmission)
            {
                Texture2D em = LoadEmbeddedTextureRaw("L2Comp_" + tag + "_em.png", true, false);
                if (em != null && m.HasProperty("_EmissionMap"))
                {
                    if (albPx != null && albW > 0 && albH > 0)
                    {
                        int emW = em.width;
                        int emH = em.height;
                        Color[] emPx = em.GetPixels();
                        for (int ey = 0; ey < emH; ey++)
                        {
                            int ay = Mathf.Clamp((ey * albH) / emH, 0, albH - 1);
                            int eRow = ey * emW;
                            int aRow = ay * albW;
                            for (int ex = 0; ex < emW; ex++)
                            {
                                int ax = Mathf.Clamp((ex * albW) / emW, 0, albW - 1);
                                Color ec = emPx[eRow + ex];
                                Color ac = albPx[aRow + ax];
                                ec.r = Mathf.Max(ec.r, ac.r * 0.06f);
                                ec.g = Mathf.Max(ec.g, ac.g * 0.06f);
                                ec.b = Mathf.Max(ec.b, ac.b * 0.06f);
                                emPx[eRow + ex] = ec;
                            }
                        }
                        em.SetPixels(emPx);
                        em.Apply(true, true);
                    }
                    em.wrapMode = TextureWrapMode.Repeat;
                    em.filterMode = FilterMode.Bilinear;
                    m.EnableKeyword("_EMISSION");
                    m.SetTexture("_EmissionMap", em);
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(1.08f, 0.90f, 0.76f, 1f));
                }
            }
            else if (alb != null && m.HasProperty("_EmissionMap"))
            {
                // Subtle ~2% dark shadow floor prevents pure 0.00 black crush while letting ship lanterns drive lighting
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", alb);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(0.075f, 0.078f, 0.072f, 1f));
            }
            else if (m.HasProperty("_EmissionColor"))
            {
                m.SetColor("_EmissionColor", Color.black);
            }

            s_matCache[cacheKey] = m;
            return m;
        }

        // ====================================================================
        // VALHEIM LIT SHADER MATERIALS (NO STATICROCK SNOW, CRISP 256x256 ALBEDO)
        // ====================================================================
        public static Material GetPBRMaterial(string matName)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            if (string.IsNullOrEmpty(matName)) matName = "Mat_DarkHullPlanks";

            Material cached;
            if (s_matCache.TryGetValue(matName, out cached) && cached != null) return cached;

            // Authentic Lineage 2 High Five Zaken Candle-Barrel (oak_candle_m00 + 512x512 oak_candle_t00..t03 cutout atlas)
            if (string.Equals(matName, "Mat_ZakenCandleBarrel", StringComparison.OrdinalIgnoreCase))
            {
                Shader bSh = Shader.Find("Standard");
                if (bSh == null) bSh = ResolveSurfaceShader();
                if (bSh != null)
                {
                    if (s_zakenCandleBarrelAlbedo == null)
                    {
                        s_zakenCandleBarrelAlbedo = LoadEmbeddedTextureRaw("ZakenCandleBarrelAlbedo.png", false, false);
                        if (s_zakenCandleBarrelAlbedo != null)
                        {
                            s_zakenCandleBarrelAlbedo.wrapMode = TextureWrapMode.Clamp;
                            s_zakenCandleBarrelAlbedo.filterMode = FilterMode.Bilinear;
                        }
                    }
                    Material bm = new Material(bSh);
                    bm.name = "Mat_ZakenCandleBarrel";
                    bm.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    Texture2D bTex = s_zakenCandleBarrelAlbedo != null ? s_zakenCandleBarrelAlbedo : Texture2D.whiteTexture;
                    bm.mainTexture = bTex;
                    bm.color = Color.white;
                    if (bm.HasProperty("_MainTex")) bm.SetTexture("_MainTex", bTex);
                    if (bm.HasProperty("_Color")) bm.SetColor("_Color", Color.white);
                    if (bm.HasProperty("_Metallic")) bm.SetFloat("_Metallic", 0.04f);
                    if (bm.HasProperty("_Glossiness")) bm.SetFloat("_Glossiness", 0.22f);
                    if (bm.HasProperty("_Mode")) bm.SetFloat("_Mode", 1f);
                    if (bm.HasProperty("_Cutoff")) bm.SetFloat("_Cutoff", 0.38f);
                    if (bm.HasProperty("_SrcBlend")) bm.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    if (bm.HasProperty("_DstBlend")) bm.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                    if (bm.HasProperty("_ZWrite")) bm.SetInt("_ZWrite", 1);
                    bm.EnableKeyword("_ALPHATEST_ON");
                    bm.DisableKeyword("_ALPHABLEND_ON");
                    bm.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    bm.renderQueue = 2450;
                    if (bm.HasProperty("_EmissionColor")) bm.SetColor("_EmissionColor", Color.black);
                    s_matCache[matName] = bm;
                    return bm;
                }
            }

            // Frosted leaded emerald sea-glass panes for cabin windows & double-sided stern poop-lanterns!
            if (string.Equals(matName, "Mat_SeaGlassSubtle", StringComparison.OrdinalIgnoreCase))
            {
                Texture2D glassBump;
                Texture2D glassTex = GetFrostedSeaGlassTexture(out glassBump);
                Material glassMat = CreateGhostGlowMaterial(new Color(0.30f, 0.58f, 0.46f, 0.52f), glassTex);
                if (glassMat != null)
                {
                    glassMat.name = matName;
                    if (glassMat.HasProperty("_Cull")) glassMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                    if (glassBump != null && glassMat.HasProperty("_BumpMap"))
                    {
                        glassMat.EnableKeyword("_NORMALMAP");
                        glassMat.SetTexture("_BumpMap", glassBump);
                        if (glassMat.HasProperty("_BumpScale")) glassMat.SetFloat("_BumpScale", 0.55f);
                    }
                    if (glassMat.HasProperty("_Glossiness")) glassMat.SetFloat("_Glossiness", 0.72f);
                    if (glassMat.HasProperty("_Metallic")) glassMat.SetFloat("_Metallic", 0.08f);
                    if (glassMat.HasProperty("_EmissionColor")) glassMat.SetColor("_EmissionColor", new Color(0.055f, 0.200f, 0.115f, 1f));
                    s_matCache[matName] = glassMat;
                }
                return glassMat;
            }

            // Lineage 2 Zaken (Human Face) + Undead Crew (3 Necrotic Faces with Dim Ghostly Teal Eye Glow) 1024x1024 Native Atlas!
            if (string.Equals(matName, "Mat_CorsairFacePBR", StringComparison.OrdinalIgnoreCase))
            {
                Shader fSh = Shader.Find("Standard");
                if (fSh == null) fSh = ResolveSurfaceShader();
                if (fSh != null)
                {
                    if (s_corsairVampireFaces == null)
                    {
                        Texture2D rawFaces = LoadEmbeddedTextureRaw("CorsairVampireFaces.jpg", false, false);
                        if (rawFaces != null)
                        {
                            int fw = rawFaces.width;
                            int fh = rawFaces.height;
                            int halfW = fw / 2;
                            int halfH = fh / 2;
                            Color32[] fpx = rawFaces.GetPixels32();
                            Color32[] emPx = new Color32[fpx.Length];
                            Color32 blackPx = new Color32(0, 0, 0, 255);

                            for (int y = 0; y < fh; y++)
                            {
                                bool topHalf = (y >= halfH);
                                for (int x = 0; x < fw; x++)
                                {
                                    int idx = y * fw + x;
                                    bool isZakenHumanQuad = (x < halfW && topHalf);
                                    if (isZakenHumanQuad)
                                    {
                                        emPx[idx] = blackPx;
                                        continue;
                                    }

                                    // Detect dim ghostly teal-turquoise pupils inside the 3 Undead Crew quadrants!
                                    Color32 c = fpx[idx];
                                    int tealExcess = Mathf.Min((int)c.g, (int)c.b) - (int)c.r;
                                    if (tealExcess > 14 && c.g > 52 && c.b > 56)
                                    {
                                        float str = Mathf.Clamp01((tealExcess - 14f) / 42f);
                                        emPx[idx] = new Color32(
                                            (byte)(36f * str),
                                            (byte)(148f * str),
                                            (byte)(142f * str),
                                            255);
                                    }
                                    else
                                    {
                                        emPx[idx] = blackPx;
                                    }
                                }
                            }

                            rawFaces.Apply(true, true);
                            s_corsairVampireFaces = rawFaces;

                            s_corsairFaceEmission = new Texture2D(fw, fh, TextureFormat.RGBA32, true, false);
                            s_corsairFaceEmission.name = "CorsairUndeadEyeGlow";
                            s_corsairFaceEmission.wrapMode = TextureWrapMode.Clamp;
                            s_corsairFaceEmission.filterMode = FilterMode.Bilinear;
                            s_corsairFaceEmission.SetPixels32(emPx);
                            s_corsairFaceEmission.Apply(true, true);
                        }
                    }
                    Material faceMat = new Material(fSh);
                    faceMat.name = "Mat_CorsairFacePBR";
                    faceMat.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    Texture2D fTex = s_corsairVampireFaces != null ? s_corsairVampireFaces : Texture2D.whiteTexture;
                    faceMat.mainTexture = fTex;
                    faceMat.color = Color.white;
                    if (faceMat.HasProperty("_MainTex")) faceMat.SetTexture("_MainTex", fTex);
                    if (faceMat.HasProperty("_Color")) faceMat.SetColor("_Color", Color.white);
                    if (faceMat.HasProperty("_Metallic")) faceMat.SetFloat("_Metallic", 0.02f);
                    if (faceMat.HasProperty("_Glossiness")) faceMat.SetFloat("_Glossiness", 0.22f);
                    if (s_corsairFaceEmission != null && faceMat.HasProperty("_EmissionMap"))
                    {
                        faceMat.EnableKeyword("_EMISSION");
                        faceMat.SetTexture("_EmissionMap", s_corsairFaceEmission);
                        if (faceMat.HasProperty("_EmissionColor")) faceMat.SetColor("_EmissionColor", Color.white);
                    }
                    else if (faceMat.HasProperty("_EmissionColor"))
                    {
                        faceMat.SetColor("_EmissionColor", Color.black);
                    }
                    s_matCache[matName] = faceMat;
                    return faceMat;
                }
            }

            // Lineage 2 Zaken glowing Sapphire Chest Gem & Awakened Phase-2 Magic Blades!
            if (string.Equals(matName, "Mat_ZakenSapphireGlow", StringComparison.OrdinalIgnoreCase))
            {
                Shader sSh = Shader.Find("Standard");
                if (sSh == null) sSh = ResolveSurfaceShader();
                if (sSh != null)
                {
                    Material saphMat = new Material(sSh);
                    saphMat.name = "Mat_ZakenSapphireGlow";
                    saphMat.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    Color sCol = new Color(0.24f, 0.72f, 1.00f, 1f);
                    saphMat.color = sCol;
                    if (saphMat.HasProperty("_Color")) saphMat.SetColor("_Color", sCol);
                    if (saphMat.HasProperty("_Metallic")) saphMat.SetFloat("_Metallic", 0.55f);
                    if (saphMat.HasProperty("_Glossiness")) saphMat.SetFloat("_Glossiness", 0.88f);
                    saphMat.EnableKeyword("_EMISSION");
                    if (saphMat.HasProperty("_EmissionColor")) saphMat.SetColor("_EmissionColor", new Color(0.20f, 0.66f, 1.05f, 1f));
                    s_matCache[matName] = saphMat;
                    return saphMat;
                }
            }

            // 3D Cursed Compass of Zaken: Runic Dial Face & Glowing Magnetic Cyan Needle
            if (string.Equals(matName, "Mat_ZakenCompassDial", StringComparison.OrdinalIgnoreCase))
            {
                Shader dSh = Shader.Find("Standard");
                if (dSh == null) dSh = ResolveSurfaceShader();
                if (dSh != null)
                {
                    if (s_zakenCompassDialAlbedo == null)
                    {
                        s_zakenCompassDialAlbedo = LoadEmbeddedTextureRaw("ZakenCompassDialAlbedo.png", false, false);
                        if (s_zakenCompassDialAlbedo != null)
                        {
                            s_zakenCompassDialAlbedo.wrapMode = TextureWrapMode.Clamp;
                            s_zakenCompassDialAlbedo.filterMode = FilterMode.Bilinear;
                            s_zakenCompassDialAlbedo.hideFlags = HideFlags.DontUnloadUnusedAsset;
                        }
                    }
                    if (s_zakenCompassDialEmission == null)
                    {
                        s_zakenCompassDialEmission = LoadEmbeddedTextureRaw("ZakenCompassDialEmission.png", false, false);
                        if (s_zakenCompassDialEmission != null)
                        {
                            s_zakenCompassDialEmission.wrapMode = TextureWrapMode.Clamp;
                            s_zakenCompassDialEmission.filterMode = FilterMode.Bilinear;
                            s_zakenCompassDialEmission.hideFlags = HideFlags.DontUnloadUnusedAsset;
                        }
                    }

                    Material dm = new Material(dSh);
                    dm.name = "Mat_ZakenCompassDial";
                    dm.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    Texture2D alb = s_zakenCompassDialAlbedo != null ? s_zakenCompassDialAlbedo : Texture2D.whiteTexture;
                    dm.mainTexture = alb;
                    dm.mainTextureScale = Vector2.one;
                    dm.color = Color.white;
                    if (dm.HasProperty("_MainTex"))
                    {
                        dm.SetTexture("_MainTex", alb);
                        dm.SetTextureScale("_MainTex", Vector2.one);
                    }
                    if (dm.HasProperty("_Color")) dm.SetColor("_Color", Color.white);
                    if (dm.HasProperty("_Metallic")) dm.SetFloat("_Metallic", 0.25f);
                    if (dm.HasProperty("_Glossiness")) dm.SetFloat("_Glossiness", 0.48f);
                    if (s_zakenCompassDialEmission != null && dm.HasProperty("_EmissionMap"))
                    {
                        dm.EnableKeyword("_EMISSION");
                        dm.SetTexture("_EmissionMap", s_zakenCompassDialEmission);
                        if (dm.HasProperty("_EmissionColor")) dm.SetColor("_EmissionColor", Color.white);
                    }
                    s_matCache[matName] = dm;
                    return dm;
                }
            }

            if (string.Equals(matName, "Mat_ZakenCompassCyanGlow", StringComparison.OrdinalIgnoreCase))
            {
                Shader cSh = Shader.Find("Standard");
                if (cSh == null) cSh = ResolveSurfaceShader();
                if (cSh != null)
                {
                    Material cm = new Material(cSh);
                    cm.name = "Mat_ZakenCompassCyanGlow";
                    cm.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    Color cCol = new Color(0.20f, 0.95f, 0.82f, 1f);
                    cm.color = cCol;
                    if (cm.HasProperty("_Color")) cm.SetColor("_Color", cCol);
                    if (cm.HasProperty("_Metallic")) cm.SetFloat("_Metallic", 0.35f);
                    if (cm.HasProperty("_Glossiness")) cm.SetFloat("_Glossiness", 0.86f);
                    cm.EnableKeyword("_EMISSION");
                    if (cm.HasProperty("_EmissionColor")) cm.SetColor("_EmissionColor", new Color(0.18f, 0.92f, 0.78f, 1f));
                    s_matCache[matName] = cm;
                    return cm;
                }
            }

            // Dedicated 5-region 512x512 authentic L2 PBR jewelry materials for Zaken's Earring & Immortal Zaken's Earring
            if (string.Equals(matName, "Mat_ZakenSilverFiligree", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(matName, "Mat_ZakenDarkNiello", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(matName, "Mat_ZakenGoldFiligree", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(matName, "Mat_ZakenAmberGem", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(matName, "Mat_ZakenImmortalAmberGem", StringComparison.OrdinalIgnoreCase))
            {
                Material jm = BuildZakenJewelryMaterial(matName);
                if (jm != null) { s_matCache[matName] = jm; return jm; }
            }

            // Dedicated forged-Damascus & engraved baroque gothic-filigree PBR materials for Zaken's 7 rapiers (ZERO plastic sheen!)
            if (string.Equals(matName, "Mat_ZakenRapierBlade", StringComparison.OrdinalIgnoreCase))
            {
                Material rb = BuildZakenRapierBladeMaterial();
                if (rb != null) { s_matCache[matName] = rb; return rb; }
            }
            if (string.Equals(matName, "Mat_ZakenRapierGuard", StringComparison.OrdinalIgnoreCase))
            {
                Material rg = BuildZakenRapierGuardMaterial();
                if (rg != null) { s_matCache[matName] = rg; return rg; }
            }
            if (string.Equals(matName, "Mat_ZakenRapierGrip", StringComparison.OrdinalIgnoreCase))
            {
                Material rgr = BuildZakenRapierGripMaterial();
                if (rgr != null) { s_matCache[matName] = rgr; return rgr; }
            }

            // Dedicated 2048x2048 Hero PBR material for Lineage 2 Zaken (high-poly normal map + multi-view albedo + sapphire brooch emission!)
            if (string.Equals(matName, "Mat_ZakenHeroPBR", StringComparison.OrdinalIgnoreCase))
            {
                Material zakenMat = BuildZakenHeroPBRMaterial();
                if (zakenMat != null)
                {
                    s_matCache[matName] = zakenMat;
                    return zakenMat;
                }
            }

            // Cycles-baked 2048x2048 dark-fantasy PBR Character & Weapon Atlas (Albedo + Normal + Metallic/Smoothness + Raytraced AO + UV2 Micro-Normal)!
            if (string.Equals(matName, "Mat_CorsairBakedPBR", StringComparison.OrdinalIgnoreCase))
            {
                Material corsairMat = BuildCorsairBakedPBRMaterial();
                if (corsairMat != null)
                {
                    s_matCache[matName] = corsairMat;
                    return corsairMat;
                }
            }

            // Phase-2 Flying Spirit Morgrim translucent dark-emerald abyssal phantom shroud!
            if (string.Equals(matName, "Mat_WraithMist", StringComparison.OrdinalIgnoreCase))
            {
                Material wraithMat = CreateGhostGlowMaterial(new Color(0.045f, 0.220f, 0.165f, 0.64f), null);
                if (wraithMat != null)
                {
                    wraithMat.name = matName;
                    if (wraithMat.HasProperty("_Glossiness")) wraithMat.SetFloat("_Glossiness", 0.18f);
                    if (wraithMat.HasProperty("_Metallic")) wraithMat.SetFloat("_Metallic", 0.05f);
                    if (wraithMat.HasProperty("_EmissionColor"))
                    {
                        wraithMat.EnableKeyword("_EMISSION");
                        wraithMat.SetColor("_EmissionColor", new Color(0.035f, 0.240f, 0.160f, 1f));
                    }
                    s_matCache[matName] = wraithMat;
                }
                return wraithMat;
            }

            bool isReflectiveMetal = (string.Equals(matName, "Mat_ForgedIron", StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(matName, "Mat_AgedBrass", StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(matName, "Mat_ZakenCompassDarkIron", StringComparison.OrdinalIgnoreCase));

            // Use Unity Standard PBR shader on all ship materials so hull, deck, and wood shade consistently with Mat_ZakenCandleBarrel
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = ResolveSurfaceShader();
            if (sh == null) return null;

            Material m = new Material(sh);
            m.name = matName;

            Color baseCol = new Color(0.16f, 0.14f, 0.11f, 1f);
            float metallic = 0.02f;
            float gloss = 0.08f;
            Color emission = Color.black;
            bool hasEmission = false;

            switch (matName)
            {
                case "Mat_DarkHullPlanks":
                    baseCol = new Color(0.272f, 0.252f, 0.198f, 1f);
                    metallic = 0.04f;
                    gloss = 0.19f;
                    break;
                case "Mat_HullWaleStrakes":
                    baseCol = new Color(0.212f, 0.198f, 0.156f, 1f);
                    metallic = 0.04f;
                    gloss = 0.20f;
                    break;
                case "Mat_BarnacleKeel":
                    baseCol = new Color(0.196f, 0.248f, 0.166f, 1f);
                    metallic = 0.04f;
                    gloss = 0.18f;
                    break;
                case "Mat_WeatheredDeck":
                    baseCol = new Color(0.308f, 0.288f, 0.226f, 1f);
                    metallic = 0.04f;
                    gloss = 0.20f;
                    break;
                case "Mat_CarvedRailWood":
                    baseCol = new Color(0.262f, 0.242f, 0.190f, 1f);
                    metallic = 0.04f;
                    gloss = 0.20f;
                    break;
                case "Mat_MastWood":
                    baseCol = new Color(0.280f, 0.258f, 0.202f, 1f);
                    metallic = 0.04f;
                    gloss = 0.19f;
                    break;
                case "Mat_TatteredSailCanvas":
                    baseCol = new Color(0.296f, 0.310f, 0.262f, 1f);
                    metallic = 0.0f;
                    gloss = 0.08f;
                    hasEmission = false;
                    break;
                case "Mat_RiggingRope":
                    baseCol = new Color(0.244f, 0.226f, 0.182f, 1f);
                    metallic = 0.0f;
                    gloss = 0.09f;
                    break;
                case "Mat_ForgedIron":
                    // Neutral-warm weathered wrought iron (no blue skybox tint!)
                    baseCol = new Color(0.465f, 0.455f, 0.435f, 1f);
                    metallic = 0.56f;
                    gloss = 0.40f;
                    break;
                case "Mat_AgedBrass":
                    baseCol = new Color(0.800f, 0.650f, 0.340f, 1f);
                    metallic = 0.74f;
                    gloss = 0.54f;
                    break;
                case "Mat_ZakenCompassDarkIron":
                    baseCol = new Color(0.155f, 0.160f, 0.170f, 1f);
                    metallic = 0.64f;
                    gloss = 0.42f;
                    break;
                case "Mat_AgedBone":
                    baseCol = new Color(0.565f, 0.518f, 0.415f, 1f);
                    metallic = 0.02f;
                    gloss = 0.14f;
                    break;
                case "Mat_TatteredCowl":
                    baseCol = new Color(0.022f, 0.022f, 0.022f, 1f);
                    metallic = 0.02f;
                    gloss = 0.02f;
                    break;
                case "Mat_RotMoss":
                    baseCol = new Color(0.185f, 0.292f, 0.146f, 1f);
                    metallic = 0.0f;
                    gloss = 0.10f;
                    break;
                case "Mat_SeaLiana":
                    baseCol = new Color(0.208f, 0.194f, 0.148f, 1f);
                    metallic = 0.02f;
                    gloss = 0.10f;
                    break;
                case "Mat_LanternEmber":
                    baseCol = new Color(0.140f, 0.900f, 0.360f, 1f);
                    metallic = 0.04f;
                    gloss = 0.32f;
                    emission = new Color(0.160f, 0.880f, 0.360f, 1f);
                    hasEmission = true;
                    break;
                case "Mat_DrownedFleshBone":
                    baseCol = new Color(0.285f, 0.272f, 0.228f, 1f);
                    metallic = 0.02f;
                    gloss = 0.12f;
                    break;
                case "Mat_NavalCoatDark":
                    baseCol = new Color(0.072f, 0.094f, 0.092f, 1f);
                    metallic = 0.01f;
                    gloss = 0.06f;
                    break;
                case "Mat_CrimsonTatter":
                    baseCol = new Color(0.225f, 0.068f, 0.060f, 1f);
                    metallic = 0.01f;
                    gloss = 0.06f;
                    break;
                case "Mat_SaltLeather":
                    baseCol = new Color(0.142f, 0.102f, 0.072f, 1f);
                    metallic = 0.03f;
                    gloss = 0.16f;
                    break;
                case "Mat_CoralCrust":
                    baseCol = new Color(0.255f, 0.224f, 0.180f, 1f);
                    metallic = 0.02f;
                    gloss = 0.10f;
                    break;
            }

            Texture2D bumpTex;
            Texture2D metalGlossTex = null;
            Texture2D bakedTex = CreateBakedAlbedoAndMaps(matName, baseCol, metallic, gloss, out bumpTex, out metalGlossTex);
            m.mainTexture = bakedTex;
            Vector2 tileScale = new Vector2(1.5f, 1.5f);
            m.mainTextureScale = tileScale;
            m.color = Color.white;
            if (m.HasProperty("_MainTex"))
            {
                m.SetTexture("_MainTex", bakedTex);
                m.SetTextureScale("_MainTex", tileScale);
            }
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1.0f);

            if (bumpTex != null && m.HasProperty("_BumpMap"))
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", bumpTex);
                m.SetTextureScale("_BumpMap", tileScale);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", isReflectiveMetal ? 0.65f : 0.85f);
            }
            if (isReflectiveMetal && metalGlossTex != null)
            {
                if (m.HasProperty("_MetallicGlossMap"))
                {
                    m.EnableKeyword("_METALLICGLOSSMAP");
                    m.SetTexture("_MetallicGlossMap", metalGlossTex);
                    m.SetTextureScale("_MetallicGlossMap", tileScale);
                }
                if (m.HasProperty("_MetalTex"))
                {
                    m.SetTexture("_MetalTex", metalGlossTex);
                }
            }

            // Double-lock against Valheim snow/moss/rain glare overlays!
            if (m.HasProperty("_AddSnow")) m.SetFloat("_AddSnow", 0f);
            if (m.HasProperty("_AddRain")) m.SetFloat("_AddRain", 0f);
            if (m.HasProperty("_Moss")) m.SetFloat("_Moss", 0f);
            if (m.HasProperty("_MossBlend")) m.SetFloat("_MossBlend", 0f);
            if (m.HasProperty("_MossTransition")) m.SetFloat("_MossTransition", 0f);
            if (m.HasProperty("_MossTex")) m.SetTexture("_MossTex", bakedTex);

            if (hasEmission)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
                if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", emission);
            }
            else if (!string.Equals(matName, "Mat_TatteredCowl", StringComparison.OrdinalIgnoreCase) && m.HasProperty("_EmissionMap"))
            {
                // Subtle ~2% shadow floor matching L2 companions so exterior hull undersides never crush to pure 0.00 black
                Color floorEm = new Color(0.065f, 0.068f, 0.060f, 1f);
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", bakedTex);
                m.SetTextureScale("_EmissionMap", tileScale);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", floorEm);
                if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", floorEm);
            }
            else
            {
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", Color.black);
            }

            s_matCache[matName] = m;
            return m;
        }

        private static float PixelHash01(int x, int y, int seed)
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            h = h ^ (h >> 16);
            return ((h & 0x7FFF) / 32767.0f);
        }

        private static Texture2D CreateBakedAlbedoAndMaps(
            string matName,
            Color baseCol,
            float baseMetal,
            float baseGloss,
            out Texture2D bumpTex,
            out Texture2D metalGlossTex)
        {
            // Authentic Valheim 128x128 FilterMode.Point Pixel-Art Texture (Photo 12 Swamp Ancient-Tree Bark & Polished Steel!)
            // ZERO Mathf.Sin wavy stripes!
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "NagTex_" + matName;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;

            bool isWood = (matName.Contains("Hull") || matName.Contains("Deck") || matName.Contains("Rail") ||
                           matName.Contains("Mast") || matName.Contains("Keel"));
            bool isBone = (matName.Contains("Bone") || matName.Contains("Coral"));
            bool isMossOrVine = (matName.Contains("Moss") || matName.Contains("Liana"));
            bool isCanvas = (matName.Contains("Sail") || matName.Contains("Rope") ||
                             matName.Contains("Coat") || matName.Contains("Tatter") || matName.Contains("Leather"));
            bool isSoot = matName.Contains("Cowl");
            bool isIron = matName.Contains("Iron");
            bool isBrass = matName.Contains("Brass");
            bool isDeck = matName.Contains("Deck");
            bool isKeel = matName.Contains("Keel");

            float[,] heights = new float[S, S];
            Color[] metalPixels = (isIron || isBrass) ? new Color[S * S] : null;

            for (int y = 0; y < S; y++)
            {
                int py = y / 2; // Crisp 2x2 Valheim pixel-art texel blocks (64x64 logical pixels!)
                for (int x = 0; x < S; x++)
                {
                    int px = x / 2;
                    float r = baseCol.r;
                    float g = baseCol.g;
                    float b = baseCol.b;
                    float hVal = 0.5f;
                    float mVal = baseMetal;
                    float gVal = baseGloss;

                    if (isWood && isDeck)
                    {
                        // Straight pixel-art mossy swamp-oak deck boards (UV: X across planks, Y along ship length)
                        int boardCol = (px / 8) & 7;
                        int inBoardX = px % 8;
                        int jointY = (py + boardCol * 19) & 31;
                        bool seam = (inBoardX == 0 || jointY == 0);
                        float boardTone = 0.84f + 0.30f * PixelHash01(boardCol, (py + boardCol * 19) / 32, 17);
                        float fiber = 0.88f + 0.24f * PixelHash01(px, py / 4, 29) + 0.08f * (PixelHash01(px, py, 41) - 0.5f);

                        if (seam)
                        {
                            r *= 0.50f; g *= 0.48f; b *= 0.45f;
                            hVal = 0.12f;
                        }
                        else
                        {
                            float f = Mathf.Clamp(boardTone * fiber, 0.72f, 1.20f);
                            r *= f; g *= f; b *= f;
                            hVal = 0.52f + (f - 0.9f) * 0.35f;
                        }

                        // Damp olive-moss tint blended over weathered deck planks (matches ZakenCandleBarrel tone)
                        float mossMacro = PixelHash01(px / 5, py / 5, 71) * 0.55f
                                        + PixelHash01(px / 2, py / 2, 83) * 0.45f;
                        if (mossMacro > (seam ? 0.62f : 0.75f))
                        {
                            float mp = PixelHash01(px, py, 97);
                            float mr = Mathf.Lerp(0.185f, 0.265f, mp);
                            float mg = Mathf.Lerp(0.255f, 0.355f, mp);
                            float mb = Mathf.Lerp(0.140f, 0.195f, mp);
                            r = Mathf.Lerp(r, mr, 0.44f);
                            g = Mathf.Lerp(g, mg, 0.44f);
                            b = Mathf.Lerp(b, mb, 0.44f);
                            hVal = 0.74f + mp * 0.18f;
                        }
                    }
                    else if (isWood)
                    {
                        // Photo 12 Valheim Swamp Ancient-Tree Bark: chunky cellular dark bark plates + rich swamp-green moss pixels!
                        // Multi-scale integer cellular hash -> isotropic organic bark blocks (ZERO sine waves on any axis!)
                        int cellX = (px + ((py / 3) & 1)) / 3;
                        int cellY = (py + ((px / 4) & 1)) / 4;
                        float plateTone = PixelHash01(cellX, cellY, 101);
                        float subScale = PixelHash01(px / 2, py / 2, 131);
                        float finePix = PixelHash01(px, py, 157);

                        // Bark fissure cracks at boundaries between dissimilar bark plates
                        float neighborX = PixelHash01(cellX + 1, cellY, 101);
                        float neighborY = PixelHash01(cellX, cellY + 1, 101);
                        bool barkFissure = ((px % 3 == 0 && Mathf.Abs(plateTone - neighborX) > 0.36f) ||
                                            (py % 4 == 0 && Mathf.Abs(plateTone - neighborY) > 0.42f));

                        if (barkFissure)
                        {
                            r *= 0.52f; g *= 0.50f; b *= 0.46f;
                            hVal = 0.10f;
                        }
                        else
                        {
                            float f = Mathf.Clamp(0.76f + plateTone * 0.34f + (subScale - 0.5f) * 0.18f + (finePix - 0.5f) * 0.12f, 0.62f, 1.22f);
                            r *= f; g *= f; b *= f;
                            hVal = 0.42f + f * 0.35f;
                        }

                        // Weathered olive sea-moss clusters blended softly into timber plates
                        int mx0 = px / 6;
                        int my0 = py / 6;
                        float mossCluster = PixelHash01(mx0, my0, 211) * 0.46f
                                          + PixelHash01((px + 2) / 3, (py + 1) / 3, 229) * 0.34f
                                          + finePix * 0.20f;
                        float mossThresh = isKeel ? 0.46f : 0.62f;
                        if (mossCluster > mossThresh)
                        {
                            float mossBlend = isKeel ? 0.60f : 0.44f;
                            float mr = Mathf.Lerp(0.175f, 0.265f, finePix);
                            float mg = Mathf.Lerp(0.255f, 0.365f, finePix);
                            float mb = Mathf.Lerp(0.130f, 0.190f, finePix);
                            r = Mathf.Lerp(r, mr, mossBlend);
                            g = Mathf.Lerp(g, mg, mossBlend);
                            b = Mathf.Lerp(b, mb, mossBlend);
                            hVal = 0.78f + finePix * 0.20f;
                        }
                    }
                    else if (isSoot)
                    {
                        r = 0.020f; g = 0.020f; b = 0.022f;
                        hVal = 0.20f;
                    }
                    else if (isBone)
                    {
                        float pit = (PixelHash01(px, py, 307) - 0.5f) * 0.18f;
                        float stain = (PixelHash01(px / 4, py / 4, 313) - 0.5f) * 0.20f;
                        float f = Mathf.Clamp(0.94f + pit + stain, 0.62f, 1.14f);
                        r *= f; g *= f; b *= f;
                        hVal = 0.50f + pit;
                    }
                    else if (isMossOrVine)
                    {
                        float clump = PixelHash01(px / 3, py / 3, 401) * 0.6f + PixelHash01(px, py, 419) * 0.4f;
                        float f = Mathf.Clamp(0.68f + clump * 0.68f, 0.52f, 1.35f);
                        r *= f; g *= (f * 1.08f); b *= f;
                        hVal = 0.45f + clump * 0.45f;
                    }
                    else if (isCanvas)
                    {
                        bool seamPanel = (px % 16 == 0);
                        float weave = (((px + py) & 1) == 0) ? 0.04f : -0.04f;
                        float grime = (PixelHash01(px / 4, py / 4, 503) - 0.5f) * 0.28f;
                        float f = seamPanel ? 0.58f : Mathf.Clamp(0.94f + weave + grime, 0.52f, 1.16f);
                        r *= f; g *= f; b *= f;
                        hVal = seamPanel ? 0.25f : (0.50f + weave * 2.0f);
                    }
                    else if (isIron)
                    {
                        // Neutral weathered wrought iron with hammered facets, subtle rivets & dark seam bevels (zero blue glare!)
                        bool seam = (px % 16 == 0 || py % 16 == 0);
                        bool rivet = ((px % 16 == 2 || px % 16 == 14) && (py % 16 == 2 || py % 16 == 14));
                        float facet = PixelHash01(px / 2, py / 2, 601) * 0.6f + PixelHash01(px, py, 617) * 0.4f;
                        if (rivet)
                        {
                            r = 0.64f; g = 0.63f; b = 0.60f;
                            mVal = 0.64f; gVal = 0.48f; hVal = 0.92f;
                        }
                        else if (seam)
                        {
                            r *= 0.42f; g *= 0.41f; b *= 0.39f;
                            mVal = 0.38f; gVal = 0.28f; hVal = 0.14f;
                        }
                        else
                        {
                            float f = Mathf.Clamp(0.84f + (facet - 0.5f) * 0.34f, 0.68f, 1.18f);
                            r *= f; g *= f; b *= f;
                            mVal = 0.56f;
                            gVal = Mathf.Clamp(0.38f + (facet - 0.5f) * 0.14f, 0.30f, 0.46f);
                            hVal = 0.52f + (facet - 0.5f) * 0.32f;

                            // Small weathered rust pit accents
                            float rustPatch = PixelHash01(px / 5, py / 5, 641) * 0.65f + facet * 0.35f;
                            if (rustPatch > 0.78f)
                            {
                                r = 0.36f; g = 0.18f; b = 0.10f;
                                mVal = 0.28f; gVal = 0.24f; hVal = 0.34f;
                            }
                        }
                    }
                    else if (isBrass)
                    {
                        float facet = PixelHash01(px / 2, py / 2, 701) * 0.6f + PixelHash01(px, py, 719) * 0.4f;
                        float f = Mathf.Clamp(0.88f + (facet - 0.5f) * 0.28f, 0.72f, 1.18f);
                        r *= f; g *= f; b *= f;
                        mVal = 0.92f; gVal = 0.78f; hVal = 0.55f + (facet - 0.5f) * 0.25f;
                        if (PixelHash01(px / 4, py / 4, 733) > 0.80f)
                        {
                            r = 0.18f; g = 0.38f; b = 0.29f;
                            mVal = 0.38f; gVal = 0.34f; hVal = 0.38f;
                        }
                    }

                    heights[x, y] = hVal;
                    if (metalPixels != null)
                    {
                        metalPixels[y * S + x] = new Color(mVal, mVal, mVal, gVal);
                    }
                    tex.SetPixel(x, y, new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1.0f));
                }
            }
            tex.Apply();

            // Build matching 128x128 tangent-space Normal Map so bark scales & hammered steel catch crisp 3D highlights!
            bumpTex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            bumpTex.name = "NagBump_" + matName;
            bumpTex.wrapMode = TextureWrapMode.Repeat;
            bumpTex.filterMode = FilterMode.Bilinear;
            float bumpStrength = (isIron || isBrass) ? 1.6f : 1.8f;
            for (int y = 0; y < S; y++)
            {
                int ym = (y - 1 + S) % S;
                int yp = (y + 1) % S;
                for (int x = 0; x < S; x++)
                {
                    int xm = (x - 1 + S) % S;
                    int xp = (x + 1) % S;
                    float dx = (heights[xm, y] - heights[xp, y]) * bumpStrength;
                    float dy = (heights[x, ym] - heights[x, yp]) * bumpStrength;
                    Vector3 n = new Vector3(dx, dy, 1.0f).normalized;
                    // Unity DXT5nm / RGBA32 runtime normal format: R=X (and A=X compatibility), G=Y, B=Z
                    float nx = n.x * 0.5f + 0.5f;
                    float ny = n.y * 0.5f + 0.5f;
                    float nz = n.z * 0.5f + 0.5f;
                    bumpTex.SetPixel(x, y, new Color(nx, ny, nz, nx));
                }
            }
            bumpTex.Apply();

            if (metalPixels != null)
            {
                metalGlossTex = new Texture2D(S, S, TextureFormat.RGBA32, false);
                metalGlossTex.name = "NagMetal_" + matName;
                metalGlossTex.wrapMode = TextureWrapMode.Repeat;
                metalGlossTex.filterMode = FilterMode.Point;
                metalGlossTex.SetPixels(metalPixels);
                metalGlossTex.Apply();
            }
            else
            {
                metalGlossTex = null;
            }

            return tex;
        }

        private static Texture2D GetFrostedSeaGlassTexture(out Texture2D bumpTex)
        {
            if (s_seaGlassTex != null && s_seaGlassBump != null)
            {
                bumpTex = s_seaGlassBump;
                return s_seaGlassTex;
            }
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "NagTex_FrostedSeaGlass";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            float[,] h = new float[S, S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    int dA = (x + y) % 32;
                    int dB = ((x - y) % 32 + 32) % 32;
                    bool leadCame = (dA < 2 || dA >= 31 || dB < 2 || dB >= 31);
                    float edgeDist = Mathf.Min(Mathf.Min(dA, 32 - dA), Mathf.Min(dB, 32 - dB)) / 16f;
                    float frost = PixelHash01(x / 4, y / 4, 821) * 0.55f + PixelHash01(x / 2, y / 2, 829) * 0.30f + PixelHash01(x, y, 839) * 0.15f;
                    if (leadCame)
                    {
                        tex.SetPixel(x, y, new Color(0.16f, 0.16f, 0.15f, 0.96f));
                        h[x, y] = 0.92f;
                    }
                    else
                    {
                        float bevel = 0.78f + 0.22f * Mathf.Clamp01(edgeDist * 1.6f);
                        float cr = (0.34f + frost * 0.20f) * bevel;
                        float cg = (0.64f + frost * 0.22f) * bevel;
                        float cb = (0.50f + frost * 0.18f) * bevel;
                        float ca = Mathf.Clamp01(0.46f + frost * 0.24f + (1f - edgeDist) * 0.16f);
                        tex.SetPixel(x, y, new Color(cr, cg, cb, ca));
                        h[x, y] = 0.35f + frost * 0.22f + (1f - edgeDist) * 0.14f;
                    }
                }
            }
            tex.Apply();

            Texture2D bTex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            bTex.name = "NagBump_FrostedSeaGlass";
            bTex.wrapMode = TextureWrapMode.Repeat;
            bTex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < S; y++)
            {
                int ym = (y - 1 + S) % S;
                int yp = (y + 1) % S;
                for (int x = 0; x < S; x++)
                {
                    int xm = (x - 1 + S) % S;
                    int xp = (x + 1) % S;
                    Vector3 n = new Vector3((h[xm, y] - h[xp, y]) * 1.8f, (h[x, ym] - h[x, yp]) * 1.8f, 1f).normalized;
                    float nx = n.x * 0.5f + 0.5f;
                    bTex.SetPixel(x, y, new Color(nx, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, nx));
                }
            }
            bTex.Apply();

            s_seaGlassTex = tex;
            s_seaGlassBump = bTex;
            bumpTex = bTex;
            return tex;
        }

        public static Material CreateSurfaceMaterial(Texture2D tex, Color tint, float metallic, float gloss, Color emission)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            Shader sh = ResolveSurfaceShader();
            if (sh == null) return null;

            Material mat = new Material(sh);
            Texture2D useTex = tex != null ? tex : Texture2D.whiteTexture;
            mat.mainTexture = useTex;
            mat.color = tint;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", useTex);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", gloss);
            if (emission.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            }
            return mat;
        }

        /// <summary>
        /// Transparent Fade-mode Standard material for telegraphs, chains, projectiles & thin beacon.
        /// Never uses Sprites/Default so nothing blasts white bloom squares.
        /// </summary>
        public static Material CreateGhostGlowMaterial(Color color, Texture2D tex)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = ResolveSurfaceShader();
            if (sh == null) return null;

            Material mat = new Material(sh);
            Texture2D useTex = tex != null ? tex : Texture2D.whiteTexture;
            mat.mainTexture = useTex;
            mat.color = color;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", useTex);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.0f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.15f);

            // Standard Fade transparency
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;

            Color em = new Color(color.r, color.g, color.b, 1f) * 0.42f;
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", em);
            return mat;
        }

        public static Material CreateRingTelegraphMaterial(Color color)
        {
            return CreateGhostGlowMaterial(color, GetRuneRingTexture());
        }

        /// <summary>
        /// Soft non-emissive (or lightly lit) Standard Fade material with procedural cloudy alpha falloff
        /// for black-powder cannon smoke & white ocean spray plumes (never glows neon in the dark!).
        /// </summary>
        public static Material CreateSoftCloudMaterial(Color color, float emissionMult)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = ResolveSurfaceShader();
            if (sh == null) return null;

            Material mat = new Material(sh);
            Texture2D cloudTex = GetSoftCloudPuffTexture();
            mat.mainTexture = cloudTex;
            mat.color = color;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", cloudTex);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.0f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.08f);

            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3005;

            if (emissionMult > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                Color em = new Color(color.r, color.g, color.b, 1f) * emissionMult;
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", em);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }
            return mat;
        }

        public static Texture2D GetSoftCloudPuffTexture()
        {
            if (s_cloudPuffTex != null) return s_cloudPuffTex;
            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Vector2 ctr = new Vector2(0.5f, 0.5f);
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    Vector2 uv = new Vector2((float)x / (S - 1), (float)y / (S - 1));
                    float d = Vector2.Distance(uv, ctr) * 2.0f;
                    float n1 = Mathf.PerlinNoise(uv.x * 4.2f + 3.1f, uv.y * 4.2f + 7.4f) - 0.5f;
                    float n2 = Mathf.PerlinNoise(uv.x * 8.6f + 11.3f, uv.y * 8.6f + 5.7f) - 0.5f;
                    float billow = n1 * 0.22f + n2 * 0.10f;
                    float falloff = Mathf.Clamp01(1.0f - (d + billow * d));
                    float a = falloff * falloff * (3f - 2f * falloff);
                    float shade = Mathf.Lerp(0.76f, 1.0f, falloff);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            }
            tex.Apply();
            s_cloudPuffTex = tex;
            return tex;
        }

        // ====================================================================
        // PROCEDURAL TEXTURES & NORMAL MAPS
        // ====================================================================
        private static Texture2D GetWoodTexture()
        {
            if (s_woodTex != null) return s_woodTex;
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < S; y++)
            {
                int row = y / 16;
                bool seamY = (y % 16 == 0);
                for (int x = 0; x < S; x++)
                {
                    bool seamX = ((x + row * 43) % 64 == 0);
                    float grain = 0.09f * Mathf.Sin(x * 0.22f + row * 2.1f)
                                + 0.05f * Mathf.Sin(y * 1.3f + x * 0.05f);
                    float n = ((((x * 37 + y * 131 + row * 17) & 255) / 255f) - 0.5f) * 0.08f;
                    float v = (seamY || seamX) ? 0.58f : Mathf.Clamp(0.92f + grain + n, 0.72f, 1.15f);
                    tex.SetPixel(x, y, new Color(v, v * 0.99f, v * 0.96f, 1f));
                }
            }
            tex.Apply();
            s_woodTex = tex;
            return tex;
        }

        private static Texture2D GetWoodNormalMap()
        {
            if (s_woodBump != null) return s_woodBump;
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < S; y++)
            {
                int row = y / 16;
                int ry = y % 16;
                for (int x = 0; x < S; x++)
                {
                    float dx = 0f;
                    float dy = 0f;
                    if (ry == 0) dy = -0.45f;
                    else if (ry == 1) dy = 0.35f;
                    int rx = (x + row * 43) % 64;
                    if (rx == 0) dx = -0.35f;
                    else if (rx == 1) dx = 0.28f;
                    dx += 0.08f * Mathf.Cos(x * 0.22f + row * 2.1f);
                    Vector3 n = new Vector3(dx, dy, 1.0f).normalized;
                    tex.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
                }
            }
            tex.Apply();
            s_woodBump = tex;
            return tex;
        }

        private static Texture2D GetCanvasTexture()
        {
            if (s_canvasTex != null) return s_canvasTex;
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float weave = ((x % 4 == 0) ? -0.05f : 0f) + ((y % 4 == 0) ? -0.04f : 0f);
                    float stain = 0.08f * Mathf.Sin(x * 0.09f) * Mathf.Cos(y * 0.11f);
                    float seam = (x % 32 == 0) ? -0.14f : 0f;
                    float v = Mathf.Clamp(0.95f + weave + stain + seam, 0.62f, 1.08f);
                    tex.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            }
            tex.Apply();
            s_canvasTex = tex;
            return tex;
        }

        private static Texture2D GetIronTexture()
        {
            if (s_ironTex != null) return s_ironTex;
            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float n = ((((x * 73 + y * 151) & 255) / 255f) - 0.5f) * 0.12f;
                    bool rivet = ((x % 16 == 3 || x % 16 == 4) && (y % 16 == 3 || y % 16 == 4));
                    float v = rivet ? 1.15f : Mathf.Clamp(0.92f + n, 0.72f, 1.08f);
                    tex.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            }
            tex.Apply();
            s_ironTex = tex;
            return tex;
        }

        public static Texture2D GetRuneRingTexture()
        {
            if (s_runeRingTex != null) return s_runeRingTex;
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Vector2 center = new Vector2(0.5f, 0.5f);
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    Vector2 uv = new Vector2((float)x / (S - 1), (float)y / (S - 1));
                    float d = Vector2.Distance(uv, center);
                    float outerRing = Mathf.Clamp01(1f - Mathf.Abs(d - 0.44f) / 0.042f);
                    float innerRing = Mathf.Clamp01(1f - Mathf.Abs(d - 0.30f) / 0.022f) * 0.65f;
                    float fill = d < 0.44f ? Mathf.Lerp(0.10f, 0.24f, d / 0.44f) : 0f;
                    float ang = Mathf.Atan2(uv.y - 0.5f, uv.x - 0.5f);
                    float runeTicks = (d > 0.30f && d < 0.44f && Mathf.Abs(Mathf.Sin(ang * 8f)) > 0.86f) ? 0.50f : 0f;
                    float a = Mathf.Clamp01(Mathf.Max(Mathf.Max(outerRing, innerRing), fill + runeTicks));
                    tex.SetPixel(x, y, new Color(0.24f, 0.90f, 0.78f, a));
                }
            }
            tex.Apply();
            s_runeRingTex = tex;
            return tex;
        }

        public static Sprite GetMapIconSprite()
        {
            if (s_mapIconSprite != null) return s_mapIconSprite;

            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "NaglfarMapIcon";
            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                    tex.SetPixel(x, y, clear);

            Color outline = new Color(0.06f, 0.14f, 0.16f, 0.95f);
            Color cyan = new Color(0.28f, 0.98f, 0.84f, 1f);
            Color hull = new Color(0.16f, 0.24f, 0.28f, 1f);
            Color gold = new Color(0.95f, 0.82f, 0.42f, 1f);

            Vector2 ctr = new Vector2(32f, 32f);
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), ctr);
                    if (d <= 29f && d >= 25.5f) tex.SetPixel(x, y, cyan);
                    else if (d < 25.5f) tex.SetPixel(x, y, outline);
                }
            }

            for (int y = 14; y <= 25; y++)
            {
                int half = Mathf.Min(19, (y - 14) + 9);
                for (int x = 32 - half; x <= 32 + half; x++)
                    tex.SetPixel(x, y, y == 25 ? gold : hull);
            }
            for (int y = 25; y <= 50; y++) { tex.SetPixel(31, y, gold); tex.SetPixel(32, y, gold); }
            for (int y = 29; y <= 47; y++)
            {
                float ny = (float)(y - 29) / 18f;
                int left = 19 + (int)(Mathf.Sin(ny * Mathf.PI) * -3f);
                int right = 45 + (int)(Mathf.Sin(ny * Mathf.PI) * 3f);
                for (int x = left; x <= right; x++)
                {
                    if (y < 33 && ((x % 7 == 0) || (x % 7 == 1))) continue;
                    tex.SetPixel(x, y, cyan);
                }
            }
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    tex.SetPixel(27 + dx, 40 + dy, outline);
                    tex.SetPixel(37 + dx, 40 + dy, outline);
                }

            tex.Apply();
            s_mapIconSprite = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 100f);
            return s_mapIconSprite;
        }

        private static Texture2D LoadEmbeddedTextureRaw(string resourceName, bool mipChain, bool linear)
        {
            try
            {
                Assembly asm = typeof(NaglfarGalleonBuilder).Assembly;
                using (Stream st = asm.GetManifestResourceStream(resourceName))
                {
                    if (st == null)
                    {
                        PiratesModule.LogError("Missing embedded PBR texture: " + resourceName);
                        return null;
                    }
                    using (MemoryStream ms = new MemoryStream())
                    {
                        byte[] buf = new byte[32768];
                        int r;
                        while ((r = st.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, r);
                        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain, linear);
                        if (ImageConversion.LoadImage(tex, ms.ToArray(), false))
                        {
                            tex.name = resourceName;
                            tex.wrapMode = TextureWrapMode.Clamp;
                            tex.filterMode = FilterMode.Bilinear;
                            tex.anisoLevel = 8;
                            return tex;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("Failed loading embedded PBR texture " + resourceName + ": " + ex.Message);
            }
            return null;
        }

        private static Texture2D GetOrCreateCorsairMicroDetailNormal()
        {
            if (s_corsairMicroNormal != null) return s_corsairMicroNormal;
            const int S = 128;
            float[,] h = new float[S, S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float weave = (((x + y) & 1) == 0) ? 0.16f : -0.16f;
                    float pore = (PixelHash01(x, y, 911) - 0.5f) * 0.55f;
                    float grain = (PixelHash01(x / 2, y / 2, 929) - 0.5f) * 0.45f;
                    h[x, y] = weave + pore + grain;
                }
            }
            Texture2D bmp = new Texture2D(S, S, TextureFormat.RGBA32, true, true);
            bmp.name = "CorsairMicroDetailNormal";
            bmp.wrapMode = TextureWrapMode.Repeat;
            bmp.filterMode = FilterMode.Bilinear;
            bmp.anisoLevel = 4;
            Color32[] cols = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                int ym = (y - 1 + S) % S;
                int yp = (y + 1) % S;
                for (int x = 0; x < S; x++)
                {
                    int xm = (x - 1 + S) % S;
                    int xp = (x + 1) % S;
                    float dx = (h[xm, y] - h[xp, y]) * 0.85f;
                    float dy = (h[x, ym] - h[x, yp]) * 0.85f;
                    Vector3 n = new Vector3(dx, dy, 1f).normalized;
                    byte nx = (byte)Mathf.Clamp((int)((n.x * 0.5f + 0.5f) * 255f), 0, 255);
                    byte ny = (byte)Mathf.Clamp((int)((n.y * 0.5f + 0.5f) * 255f), 0, 255);
                    byte nz = (byte)Mathf.Clamp((int)((n.z * 0.5f + 0.5f) * 255f), 0, 255);
                    cols[y * S + x] = new Color32(nx, ny, nz, nx);
                }
            }
            bmp.SetPixels32(cols);
            bmp.Apply(true, false);
            s_corsairMicroNormal = bmp;
            return bmp;
        }

        private static Material BuildCorsairBakedPBRMaterial()
        {
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = ResolveSurfaceShader();
            if (sh == null) return null;

            if (s_corsairBakedAlbedo == null)
            {
                Texture2D rawAlb = LoadEmbeddedTextureRaw("CorsairBakedAlbedo.jpg", false, false);
                if (rawAlb != null)
                {
                    // Gamma-safe shadow lift so rich burgundy velvet, quilted indigo breeches & silver filigree
                    // stay crisp and readable in Valheim's dark ocean thunderstorms (preventing black crush)!
                    Color32[] px = rawAlb.GetPixels32();
                    for (int i = 0; i < px.Length; i++)
                    {
                        Color32 c = px[i];
                        float rf = Mathf.Pow(c.r / 255f, 0.80f) * 1.16f;
                        float gf = Mathf.Pow(c.g / 255f, 0.80f) * 1.15f;
                        float bf = Mathf.Pow(c.b / 255f, 0.80f) * 1.18f;
                        px[i] = new Color32(
                            (byte)Mathf.Clamp((int)(rf * 255f), 0, 255),
                            (byte)Mathf.Clamp((int)(gf * 255f), 0, 255),
                            (byte)Mathf.Clamp((int)(bf * 255f), 0, 255),
                            255);
                    }
                    rawAlb.SetPixels32(px);
                    rawAlb.Apply(true, true);
                    s_corsairBakedAlbedo = rawAlb;
                }
            }
            if (s_corsairBakedNormal == null)
            {
                s_corsairBakedNormal = LoadEmbeddedTextureRaw("CorsairBakedNormal.png", true, true);
            }
            if (s_corsairMetalGloss == null || s_corsairOcclusion == null)
            {
                Texture2D rawMask = LoadEmbeddedTextureRaw("CorsairBakedPbrMask.png", false, true);
                if (rawMask != null)
                {
                    int w = rawMask.width;
                    int h = rawMask.height;
                    Color32[] src = rawMask.GetPixels32();
                    Color32[] mg = new Color32[src.Length];
                    Color32[] occ = new Color32[src.Length];
                    for (int i = 0; i < src.Length; i++)
                    {
                        Color32 p = src[i];
                        // Cap runtime Metallic at ~0.44 while keeping high Smoothness on silver filigree & rapier blades:
                        // prevents Unity Standard shader from turning 0.95-metallic silver pitch-black under dark storm skies!
                        byte stormSafeMetal = (byte)Mathf.Clamp((int)(p.r * 0.46f), 0, 115);
                        byte crispSmooth = (byte)Mathf.Clamp(Mathf.Max((int)p.b, (int)(p.r * 0.86f)), 14, 238);
                        mg[i] = new Color32(stormSafeMetal, stormSafeMetal, stormSafeMetal, crispSmooth);
                        occ[i] = new Color32(p.g, p.g, p.g, 255);
                    }
                    s_corsairMetalGloss = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
                    s_corsairMetalGloss.name = "CorsairMetalGloss";
                    s_corsairMetalGloss.wrapMode = TextureWrapMode.Clamp;
                    s_corsairMetalGloss.filterMode = FilterMode.Bilinear;
                    s_corsairMetalGloss.SetPixels32(mg);
                    s_corsairMetalGloss.Apply(true, true);

                    s_corsairOcclusion = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
                    s_corsairOcclusion.name = "CorsairOcclusion";
                    s_corsairOcclusion.wrapMode = TextureWrapMode.Clamp;
                    s_corsairOcclusion.filterMode = FilterMode.Bilinear;
                    s_corsairOcclusion.SetPixels32(occ);
                    s_corsairOcclusion.Apply(true, true);

                    UnityEngine.Object.Destroy(rawMask);
                }
            }

            Material m = new Material(sh);
            m.name = "Mat_CorsairBakedPBR";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Texture2D alb = s_corsairBakedAlbedo != null ? s_corsairBakedAlbedo : Texture2D.whiteTexture;
            m.mainTexture = alb;
            m.color = Color.white;
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", alb);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1.0f);

            if (s_corsairBakedNormal != null && m.HasProperty("_BumpMap"))
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", s_corsairBakedNormal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.15f);
            }
            if (s_corsairMetalGloss != null && m.HasProperty("_MetallicGlossMap"))
            {
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetTexture("_MetallicGlossMap", s_corsairMetalGloss);
            }
            if (s_corsairOcclusion != null && m.HasProperty("_OcclusionMap"))
            {
                m.SetTexture("_OcclusionMap", s_corsairOcclusion);
                // Cycles AO is already baked into CorsairBakedAlbedo; keep runtime AO subtle (0.28) to avoid double-darkening!
                if (m.HasProperty("_OcclusionStrength")) m.SetFloat("_OcclusionStrength", 0.28f);
            }

            Texture2D microNrm = GetOrCreateCorsairMicroDetailNormal();
            if (microNrm != null && m.HasProperty("_DetailNormalMap"))
            {
                m.EnableKeyword("_DETAIL_MULX2");
                m.SetTexture("_DetailNormalMap", microNrm);
                if (m.HasProperty("_DetailNormalMapScale")) m.SetFloat("_DetailNormalMapScale", 0.42f);
                if (m.HasProperty("_UVSec")) m.SetFloat("_UVSec", 1.0f);
            }

            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        private static Material BuildZakenHeroPBRMaterial()
        {
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = ResolveSurfaceShader();
            if (sh == null) return null;

            if (s_zakenHeroAlbedo == null)
            {
                Texture2D rawAlb = LoadEmbeddedTextureRaw("ZakenBakedAlbedo.jpg", false, false);
                if (rawAlb != null)
                {
                    Color32[] px = rawAlb.GetPixels32();
                    for (int i = 0; i < px.Length; i++)
                    {
                        Color32 c = px[i];
                        float rf = Mathf.Pow(c.r / 255f, 0.88f) * 1.08f;
                        float gf = Mathf.Pow(c.g / 255f, 0.88f) * 1.06f;
                        float bf = Mathf.Pow(c.b / 255f, 0.88f) * 1.08f;
                        px[i] = new Color32(
                            (byte)Mathf.Clamp((int)(rf * 255f), 0, 255),
                            (byte)Mathf.Clamp((int)(gf * 255f), 0, 255),
                            (byte)Mathf.Clamp((int)(bf * 255f), 0, 255),
                            255);
                    }
                    rawAlb.SetPixels32(px);
                    rawAlb.Apply(true, true);
                    s_zakenHeroAlbedo = rawAlb;
                }
            }
            if (s_zakenHeroNormal == null)
            {
                s_zakenHeroNormal = LoadEmbeddedTextureRaw("ZakenBakedNormal.png", true, true);
            }
            if (s_zakenHeroMetalGloss == null || s_zakenHeroOcclusion == null)
            {
                Texture2D rawMask = LoadEmbeddedTextureRaw("ZakenBakedPbrMask.png", false, true);
                if (rawMask != null)
                {
                    int w = rawMask.width;
                    int h = rawMask.height;
                    Color32[] src = rawMask.GetPixels32();
                    Color32[] mg = new Color32[src.Length];
                    Color32[] occ = new Color32[src.Length];
                    for (int i = 0; i < src.Length; i++)
                    {
                        Color32 p = src[i];
                        byte stormSafeMetal = (byte)Mathf.Clamp((int)(p.r * 0.48f), 0, 122);
                        byte crispSmooth = (byte)Mathf.Clamp(Mathf.Max((int)p.b, (int)(p.r * 0.82f)), 18, 226);
                        mg[i] = new Color32(stormSafeMetal, stormSafeMetal, stormSafeMetal, crispSmooth);
                        occ[i] = new Color32(p.g, p.g, p.g, 255);
                    }
                    s_zakenHeroMetalGloss = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
                    s_zakenHeroMetalGloss.name = "ZakenHeroMetalGloss";
                    s_zakenHeroMetalGloss.wrapMode = TextureWrapMode.Clamp;
                    s_zakenHeroMetalGloss.filterMode = FilterMode.Bilinear;
                    s_zakenHeroMetalGloss.SetPixels32(mg);
                    s_zakenHeroMetalGloss.Apply(true, true);

                    s_zakenHeroOcclusion = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
                    s_zakenHeroOcclusion.name = "ZakenHeroOcclusion";
                    s_zakenHeroOcclusion.wrapMode = TextureWrapMode.Clamp;
                    s_zakenHeroOcclusion.filterMode = FilterMode.Bilinear;
                    s_zakenHeroOcclusion.SetPixels32(occ);
                    s_zakenHeroOcclusion.Apply(true, true);

                    UnityEngine.Object.Destroy(rawMask);
                }
            }
            if (s_zakenHeroEmission == null)
            {
                s_zakenHeroEmission = LoadEmbeddedTextureRaw("ZakenEmission.png", false, false);
            }

            Material m = new Material(sh);
            m.name = "Mat_ZakenHeroPBR";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Texture2D alb = s_zakenHeroAlbedo != null ? s_zakenHeroAlbedo : Texture2D.whiteTexture;
            m.mainTexture = alb;
            m.color = Color.white;
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", alb);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1.0f);

            if (s_zakenHeroNormal != null && m.HasProperty("_BumpMap"))
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", s_zakenHeroNormal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.15f);
            }
            if (s_zakenHeroMetalGloss != null && m.HasProperty("_MetallicGlossMap"))
            {
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetTexture("_MetallicGlossMap", s_zakenHeroMetalGloss);
            }
            if (s_zakenHeroOcclusion != null && m.HasProperty("_OcclusionMap"))
            {
                m.SetTexture("_OcclusionMap", s_zakenHeroOcclusion);
                if (m.HasProperty("_OcclusionStrength")) m.SetFloat("_OcclusionStrength", 0.35f);
            }
            if (s_zakenHeroEmission != null && m.HasProperty("_EmissionMap"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", s_zakenHeroEmission);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(1.0f, 1.0f, 1.0f, 1.0f));
            }
            else if (m.HasProperty("_EmissionColor"))
            {
                m.SetColor("_EmissionColor", Color.black);
            }
            return m;
        }

        private static Material BuildZakenRapierBladeMaterial()
        {
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = ResolveSurfaceShader();
            if (sh == null) return null;

            if (s_rapierBladeAlbedo == null)
            {
                s_rapierBladeAlbedo = LoadEmbeddedTextureRaw("RapierBladeAlbedo.jpg", false, false);
                if (s_rapierBladeAlbedo != null) s_rapierBladeAlbedo.wrapMode = TextureWrapMode.Repeat;
            }
            if (s_rapierBladeNormal == null)
            {
                s_rapierBladeNormal = LoadEmbeddedTextureRaw("RapierBladeNormal.png", true, true);
                if (s_rapierBladeNormal != null) s_rapierBladeNormal.wrapMode = TextureWrapMode.Repeat;
            }

            Material m = new Material(sh);
            m.name = "Mat_ZakenRapierBlade";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Texture2D alb = s_rapierBladeAlbedo != null ? s_rapierBladeAlbedo : Texture2D.grayTexture;
            m.mainTexture = alb;
            m.color = new Color(0.94f, 0.97f, 1.04f, 1f);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", alb);
            if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(0.94f, 0.97f, 1.04f, 1f));
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.78f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.86f);
            if (s_rapierBladeNormal != null && m.HasProperty("_BumpMap"))
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", s_rapierBladeNormal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.25f);
            }
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        private static Material BuildZakenRapierGuardMaterial()
        {
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = ResolveSurfaceShader();
            if (sh == null) return null;

            if (s_rapierGuardAlbedo == null)
            {
                s_rapierGuardAlbedo = LoadEmbeddedTextureRaw("RapierGuardAlbedo.jpg", false, false);
                if (s_rapierGuardAlbedo != null) s_rapierGuardAlbedo.wrapMode = TextureWrapMode.Repeat;
            }
            if (s_rapierGuardNormal == null)
            {
                s_rapierGuardNormal = LoadEmbeddedTextureRaw("RapierGuardNormal.png", true, true);
                if (s_rapierGuardNormal != null) s_rapierGuardNormal.wrapMode = TextureWrapMode.Repeat;
            }
            if (s_rapierGuardMetalGloss == null)
            {
                s_rapierGuardMetalGloss = LoadEmbeddedTextureRaw("RapierGuardMetalGloss.png", false, true);
                if (s_rapierGuardMetalGloss != null) s_rapierGuardMetalGloss.wrapMode = TextureWrapMode.Repeat;
            }

            Material m = new Material(sh);
            m.name = "Mat_ZakenRapierGuard";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Texture2D alb = s_rapierGuardAlbedo != null ? s_rapierGuardAlbedo : Texture2D.grayTexture;
            m.mainTexture = alb;
            m.color = Color.white;
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", alb);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1.0f);
            if (s_rapierGuardMetalGloss != null && m.HasProperty("_MetallicGlossMap"))
            {
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetTexture("_MetallicGlossMap", s_rapierGuardMetalGloss);
            }
            else
            {
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.72f);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.72f);
            }
            if (s_rapierGuardNormal != null && m.HasProperty("_BumpMap"))
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", s_rapierGuardNormal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.75f);
            }
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        private static Material BuildZakenJewelryMaterial(string matName)
        {
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = ResolveSurfaceShader();
            if (sh == null) return null;

            if (s_zakenJewelryAlbedo == null)
            {
                s_zakenJewelryAlbedo = LoadEmbeddedTextureRaw("ZakenJewelryAlbedo.png", true, false);
                if (s_zakenJewelryAlbedo != null)
                {
                    s_zakenJewelryAlbedo.wrapMode = TextureWrapMode.Clamp;
                    s_zakenJewelryAlbedo.hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
            }
            if (s_zakenJewelryNormal == null)
            {
                s_zakenJewelryNormal = LoadEmbeddedTextureRaw("ZakenJewelryNormal.png", true, true);
                if (s_zakenJewelryNormal != null)
                {
                    s_zakenJewelryNormal.wrapMode = TextureWrapMode.Clamp;
                    s_zakenJewelryNormal.hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
            }
            if (s_zakenJewelryMetalGloss == null)
            {
                s_zakenJewelryMetalGloss = LoadEmbeddedTextureRaw("ZakenJewelryMetalGloss.png", true, true);
                if (s_zakenJewelryMetalGloss != null)
                {
                    s_zakenJewelryMetalGloss.wrapMode = TextureWrapMode.Clamp;
                    s_zakenJewelryMetalGloss.hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
            }

            bool isGem = (string.Equals(matName, "Mat_ZakenAmberGem", StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(matName, "Mat_ZakenImmortalAmberGem", StringComparison.OrdinalIgnoreCase));
            bool isImmortalGem = string.Equals(matName, "Mat_ZakenImmortalAmberGem", StringComparison.OrdinalIgnoreCase);
            bool isNiello = string.Equals(matName, "Mat_ZakenDarkNiello", StringComparison.OrdinalIgnoreCase);
            bool isGold = string.Equals(matName, "Mat_ZakenGoldFiligree", StringComparison.OrdinalIgnoreCase);

            Material m = new Material(sh);
            m.name = matName;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Texture2D alb = s_zakenJewelryAlbedo != null ? s_zakenJewelryAlbedo : Texture2D.whiteTexture;
            m.mainTexture = alb;
            m.color = Color.white;
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", alb);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1.0f);

            if (s_zakenJewelryMetalGloss != null && m.HasProperty("_MetallicGlossMap"))
            {
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetTexture("_MetallicGlossMap", s_zakenJewelryMetalGloss);
            }
            else
            {
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", isGem ? 0.08f : (isNiello ? 0.42f : (isGold ? 0.74f : 0.70f)));
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", isGem ? 0.96f : (isNiello ? 0.36f : 0.85f));
            }

            if (s_zakenJewelryNormal != null && m.HasProperty("_BumpMap"))
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", s_zakenJewelryNormal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", isImmortalGem ? 0.90f : (isGem ? 0.85f : 0.55f));
            }

            if (m.HasProperty("_AddSnow")) m.SetFloat("_AddSnow", 0f);
            if (m.HasProperty("_AddRain")) m.SetFloat("_AddRain", 0f);
            if (m.HasProperty("_Moss")) m.SetFloat("_Moss", 0f);

            if (isImmortalGem)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(0.56f, 0.11f, 0.030f, 1f));
            }
            else if (isGem)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(0.24f, 0.095f, 0.016f, 1f));
            }
            else
            {
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            }
            return m;
        }

        private static Material BuildZakenRapierGripMaterial()
        {
            Shader sh = Shader.Find("Standard");
            if (sh == null) sh = ResolveSurfaceShader();
            if (sh == null) return null;

            Material m = new Material(sh);
            m.name = "Mat_ZakenRapierGrip";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Color gripCol = new Color(0.11f, 0.036f, 0.030f, 1f);
            m.color = gripCol;
            if (m.HasProperty("_Color")) m.SetColor("_Color", gripCol);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.10f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.44f);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        // ====================================================================
        // EMBEDDED .BIN.GZ MESH LOADER (EXACT WEAPONATTRIBUTES FORMAT)
        // ====================================================================
        internal static SubmeshData[] LoadOrGetParsedMesh(string resourceName)
        {
            SubmeshData[] existing;
            if (s_meshCache.TryGetValue(resourceName, out existing) && existing != null)
            {
                return existing;
            }

            Assembly asm = typeof(NaglfarGalleonBuilder).Assembly;
            byte[] rawBytes;
            using (Stream st = asm.GetManifestResourceStream(resourceName))
            {
                if (st == null)
                {
                    PiratesModule.LogError("Embedded 3D resource not found: " + resourceName);
                    return null;
                }
                using (GZipStream gz = new GZipStream(st, CompressionMode.Decompress))
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[32768];
                    int read;
                    while ((read = gz.Read(buf, 0, buf.Length)) > 0)
                    {
                        ms.Write(buf, 0, read);
                    }
                    rawBytes = ms.ToArray();
                }
            }

            int pos = 0;
            uint subCount = BitConverter.ToUInt32(rawBytes, pos);
            pos += 4;
            SubmeshData[] parsed = new SubmeshData[subCount];
            Color32 blackCol = new Color32(0, 0, 0, 255);

            for (int s = 0; s < subCount; s++)
            {
                byte nameLen = rawBytes[pos++];
                string matName = Encoding.UTF8.GetString(rawBytes, pos, nameLen);
                pos += nameLen;

                uint vCount = BitConverter.ToUInt32(rawBytes, pos); pos += 4;
                uint tCount = BitConverter.ToUInt32(rawBytes, pos); pos += 4;

                Vector3[] verts = new Vector3[vCount];
                Vector3[] norms = new Vector3[vCount];
                Vector2[] uvs = new Vector2[vCount];
                Vector2[] zeroUV2 = new Vector2[vCount];
                Color32[] zeroCols = new Color32[vCount];
                int[] tris = new int[tCount];

                bool isCorsairBaked = string.Equals(matName, "Mat_CorsairBakedPBR", StringComparison.OrdinalIgnoreCase);
                for (int v = 0; v < vCount; v++)
                {
                    Vector3 vp = new Vector3(
                        BitConverter.ToSingle(rawBytes, pos),
                        BitConverter.ToSingle(rawBytes, pos + 4),
                        BitConverter.ToSingle(rawBytes, pos + 8));
                    verts[v] = vp;
                    pos += 12;
                    zeroCols[v] = blackCol;
                    if (isCorsairBaked)
                    {
                        zeroUV2[v] = new Vector2((vp.x + vp.z) * 8.0f, vp.y * 8.0f);
                    }
                }
                for (int v = 0; v < vCount; v++)
                {
                    norms[v] = new Vector3(
                        BitConverter.ToSingle(rawBytes, pos),
                        BitConverter.ToSingle(rawBytes, pos + 4),
                        BitConverter.ToSingle(rawBytes, pos + 8));
                    pos += 12;
                }
                for (int v = 0; v < vCount; v++)
                {
                    uvs[v] = new Vector2(
                        BitConverter.ToSingle(rawBytes, pos),
                        BitConverter.ToSingle(rawBytes, pos + 4));
                    pos += 8;
                }
                for (int t = 0; t < tCount; t++)
                {
                    tris[t] = (int)BitConverter.ToUInt16(rawBytes, pos);
                    pos += 2;
                }

                SubmeshData item = new SubmeshData();
                item.MatName = matName;
                item.Verts = verts;
                item.Norms = norms;
                item.Uvs = uvs;
                item.ZeroUV2 = zeroUV2;
                item.ZeroCols = zeroCols;
                item.Tris = tris;
                parsed[s] = item;
            }

            s_meshCache[resourceName] = parsed;
            return parsed;
        }

        public static void LoadEmbeddedMeshIntoRoot(Transform parent, string resourceName)
        {
            SubmeshData[] subs = LoadOrGetParsedMesh(resourceName);
            if (subs == null) return;

            for (int i = 0; i < subs.Length; i++)
            {
                SubmeshData sub = subs[i];
                if (sub == null) continue;

                GameObject part = new GameObject("Part_" + sub.MatName + "_" + i);
                part.transform.SetParent(parent, false);
                part.transform.localPosition = Vector3.zero;
                part.transform.localRotation = Quaternion.identity;
                part.transform.localScale = Vector3.one;

                if (sub.CachedMesh == null)
                {
                    Mesh m = new Mesh();
                    m.name = "NaglfarMesh_" + sub.MatName + "_" + i;
                    m.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    m.vertices = sub.Verts;
                    m.normals = sub.Norms;
                    m.uv = sub.Uvs;
                    m.uv2 = sub.ZeroUV2;
                    m.colors32 = sub.ZeroCols;
                    m.triangles = sub.Tris;
                    m.RecalculateBounds();
                    m.RecalculateTangents();
                    sub.CachedMesh = m;
                }

                MeshFilter mf = part.AddComponent<MeshFilter>();
                mf.sharedMesh = sub.CachedMesh;

                MeshRenderer mr = part.AddComponent<MeshRenderer>();
                Material mat = GetPBRMaterial(sub.MatName);
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                mr.receiveShadows = true;
            }
        }

        // ====================================================================
        // MAIN 38m BLENDER WAR GALLEON HIERARCHY, COLLIDERS & ANCHORS
        // ====================================================================
        public static void BuildGalleonHierarchy(GameObject root, NaglfarShipController ctrl)
        {
            if (root == null) return;

            Transform visualRoot = new GameObject("Naglfar_VisualRoot").transform;
            visualRoot.SetParent(root.transform, false);
            visualRoot.localScale = Vector3.one;
            ctrl.VisualRoot = visualRoot;

            // 1. Load sculpted 76m x 26.8m human-scale 3-Masted War Galleon model from Blender!
            LoadEmbeddedMeshIntoRoot(visualRoot, ResGalleon);

            // 2. Invisible walkable physics colliders matching exact 1:1 Blender coordinates (Unity: X right, Y up, Z forward)
            BuildGalleonPhysicsColliders(visualRoot);

            // 3. Removable Gangway Gates (4.04m x 1.12m carved wooden rail plugging midship Z=-2.16..+2.16 opening when unchained)
            GameObject portGate = new GameObject("GatePort");
            portGate.transform.SetParent(visualRoot, false);
            portGate.transform.localPosition = new Vector3(-11.55f, MainDeckY, 0.0f);
            LoadEmbeddedMeshIntoRoot(portGate.transform, ResGate);
            AddInvisibleCollider(portGate.transform, "Col", new Vector3(0f, 0.56f, 0f), Vector3.zero, new Vector3(0.34f, 1.12f, 4.15f));
            ctrl.PortGate = portGate;

            GameObject stbdGate = new GameObject("GateStbd");
            stbdGate.transform.SetParent(visualRoot, false);
            stbdGate.transform.localPosition = new Vector3(11.55f, MainDeckY, 0.0f);
            LoadEmbeddedMeshIntoRoot(stbdGate.transform, ResGate);
            AddInvisibleCollider(stbdGate.transform, "Col", new Vector3(0f, 0.56f, 0f), Vector3.zero, new Vector3(0.34f, 1.12f, 4.15f));
            ctrl.StarboardGate = stbdGate;

            // (Wooden BoardingBridges removed — docked players climb directly up the hull's forged-iron Jacob's boarding ladders!)
            ctrl.PortBridge = null;
            ctrl.StarboardBridge = null;

            // 4b. Permanently Open / Askew Battered Admiral's Cabin Double Doors (2.64m x 2.75m human/boss opening at Z=-15.16!)
            GameObject doorLeft = new GameObject("CabinDoor_Left");
            doorLeft.transform.SetParent(visualRoot, false);
            doorLeft.transform.localPosition = new Vector3(-1.31f, MainDeckY + 0.01f, -14.88f);
            doorLeft.transform.localEulerAngles = new Vector3(0f, -96f, 0f);
            LoadEmbeddedMeshIntoRoot(doorLeft.transform, ResCabinDoor);
            ctrl.CabinDoorLeft = doorLeft.transform;

            GameObject doorRight = new GameObject("CabinDoor_Right");
            doorRight.transform.SetParent(visualRoot, false);
            doorRight.transform.localPosition = new Vector3(1.31f, MainDeckY + 0.01f, -14.88f);
            doorRight.transform.localEulerAngles = new Vector3(4.5f, 180f + 82f, -5.0f);
            LoadEmbeddedMeshIntoRoot(doorRight.transform, ResCabinDoor);
            ctrl.CabinDoorRight = doorRight.transform;

            // 4c. Bolted Captain's Chest inside the Sunken Admiral's Cabin (cursed & sealed until Morgrim is slain!)
            GameObject cabinChest = new GameObject("CabinChest_Bolted");
            cabinChest.transform.SetParent(visualRoot, false);
            cabinChest.transform.localPosition = new Vector3(0f, CabinFloorY + 0.14f, -32.0f);
            cabinChest.transform.localEulerAngles = Vector3.zero;
            cabinChest.transform.localScale = Vector3.one * CabinChestWorldScale;
            BuildCaptainChestVisual(cabinChest);
            // Visual Cursed Binding Seal (shatters/hides when Morgrim dies!)
            GameObject curseSeal = new GameObject("ChestCurseSeal");
            curseSeal.transform.SetParent(cabinChest.transform, false);
            Material sealMat = CreateGhostGlowMaterial(new Color(0.20f, 0.58f, 0.36f, 0.52f), null);
            CreateBox(curseSeal.transform, "SealBand_A", new Vector3(0f, 0.52f, 0f), new Vector3(0f, 32f, 0f), new Vector3(1.62f, 0.08f, 0.12f), sealMat, false);
            CreateBox(curseSeal.transform, "SealBand_B", new Vector3(0f, 0.52f, 0f), new Vector3(0f, -32f, 0f), new Vector3(1.62f, 0.08f, 0.12f), sealMat, false);
            CreateBox(curseSeal.transform, "SealLock", new Vector3(0f, 0.62f, 0.56f), new Vector3(0f, 0f, 45f), new Vector3(0.26f, 0.26f, 0.08f), sealMat, false);
            ctrl.ChestCurseSeal = curseSeal;

            BoxCollider chestBox = cabinChest.AddComponent<BoxCollider>();
            chestBox.center = new Vector3(0f, 0.45f, 0f);
            chestBox.size = new Vector3(1.45f, 0.96f, 0.98f);
            Container cabinCont = cabinChest.AddComponent<Container>();
            cabinCont.m_name = "$pir_captain_chest";
            cabinCont.m_width = 6;
            cabinCont.m_height = 3;
            cabinCont.m_privacy = Container.PrivacySetting.Public;
            cabinCont.m_autoDestroyEmpty = false;
            cabinCont.m_checkGuardStone = false;
            cabinCont.m_rootObjectOverride = root.GetComponent<ZNetView>();
            ctrl.CabinChestContainer = cabinCont;

            // 5. Full-Ship Broadband Seafoam-Moonlight Ghost Lighting + Overhead Moon Fill (1:1 76m world ranges 24m..48m!)
            AddSubtleLight(visualRoot, "Light_BowJaws",        new Vector3( 0.00f,  5.60f,  42.00f), 32.0f, 1.35f);
            AddSubtleLight(visualRoot, "Light_Forecastle",     new Vector3( 0.00f,  7.80f,  28.40f), 32.0f, 1.35f);
            AddSubtleLight(visualRoot, "Light_CargoHoldGrate", new Vector3( 0.00f,  2.05f,  14.30f), 22.0f, 1.30f);
            AddSubtleLight(visualRoot, "Light_HoldAft",        new Vector3( 0.00f,  0.45f, -10.80f), 22.0f, 1.30f);
            AddSubtleLight(visualRoot, "Light_HoldMid",        new Vector3( 0.00f,  0.45f,   1.80f), 24.0f, 1.30f);
            AddSubtleLight(visualRoot, "Light_HoldFwd",        new Vector3( 0.00f,  0.45f,  14.80f), 22.0f, 1.30f);
            AddSubtleLight(visualRoot, "Light_WaistPort",      new Vector3(-8.80f,  5.60f,   3.60f), 30.0f, 1.30f);
            AddSubtleLight(visualRoot, "Light_WaistStbd",      new Vector3( 8.80f,  5.60f,   3.60f), 30.0f, 1.30f);
            AddSubtleLight(visualRoot, "Light_WaistAft",       new Vector3( 0.00f,  5.80f,  -8.80f), 30.0f, 1.30f);
            AddSubtleLight(visualRoot, "Light_QuarterHelm",    new Vector3( 0.00f,  8.80f, -19.20f), 32.0f, 1.35f);
            AddSubtleLight(visualRoot, "Light_CabinInterior",  new Vector3( 0.00f,  4.25f, -24.40f), 28.0f, 1.45f);
            AddSubtleLight(visualRoot, "Light_SternCresset",   new Vector3( 0.00f, 10.35f, -38.55f), 36.0f, 1.50f);
            AddSubtleLight(visualRoot, "Light_ForeSails",      new Vector3( 0.00f, 25.00f,  25.20f), 44.0f, 1.35f);
            AddSubtleLight(visualRoot, "Light_MainSails",      new Vector3( 0.00f, 28.50f,   2.80f), 48.0f, 1.45f);
            AddSubtleLight(visualRoot, "Light_MizzenSails",    new Vector3( 0.00f, 26.50f, -22.80f), 40.0f, 1.35f);
            AddDeckFillLight(visualRoot, "Light_MainDeckMoonFill", new Vector3(0.00f, 11.80f,   2.40f), new Color(0.78f, 0.90f, 0.94f, 1f), 48.0f, 1.30f);
            AddDeckFillLight(visualRoot, "Light_AftDeckMoonFill",  new Vector3(0.00f, 13.80f, -23.50f), new Color(0.78f, 0.90f, 0.94f, 1f), 42.0f, 1.25f);
            AddDeckFillLight(visualRoot, "Light_HullBroadsidePort", new Vector3(-21.00f, 5.20f, -2.00f), new Color(0.66f, 0.84f, 0.82f, 1f), 48.0f, 0.72f);
            AddDeckFillLight(visualRoot, "Light_HullBroadsideStbd", new Vector3( 21.00f, 5.20f, -2.00f), new Color(0.66f, 0.84f, 0.82f, 1f), 48.0f, 0.72f);

            // 6. Symmetric Active Movable Wheeled Broadside Cannons flanking midships (Z=-5.80 & +5.80, calibrated from Blender [CALIB]!)
            float[] cannonZs = new float[] { -5.80f, 5.80f };
            float[] cannonAbsXs = new float[] { 10.616f, 10.680f };
            Transform[] portCarriages = new Transform[2];
            Transform[] stbdCarriages = new Transform[2];
            Transform[] portMuzzles = new Transform[2];
            Transform[] stbdMuzzles = new Transform[2];
            Transform[] portTouchholes = new Transform[2];
            Transform[] stbdTouchholes = new Transform[2];

            for (int i = 0; i < 2; i++)
            {
                float cz = cannonZs[i];
                float cx = cannonAbsXs[i];

                GameObject portRig = new GameObject("CannonRig_Port_" + i);
                portRig.transform.SetParent(visualRoot, false);
                portRig.transform.localPosition = new Vector3(-cx, MainDeckY, cz);
                portRig.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
                LoadEmbeddedMeshIntoRoot(portRig.transform, ResCannon);
                Transform pMuz = CreateAnchor(portRig.transform, "Muzzle", new Vector3(2.02f, 0.82f, 0f));
                pMuz.localEulerAngles = new Vector3(0f, 90f, 0f);
                Transform pTouch = CreateAnchor(portRig.transform, "Touchhole", new Vector3(-0.72f, 1.13f, 0f));
                portCarriages[i] = portRig.transform;
                portMuzzles[i] = pMuz;
                portTouchholes[i] = pTouch;

                GameObject stbdRig = new GameObject("CannonRig_Stbd_" + i);
                stbdRig.transform.SetParent(visualRoot, false);
                stbdRig.transform.localPosition = new Vector3(cx, MainDeckY, cz);
                stbdRig.transform.localEulerAngles = Vector3.zero;
                LoadEmbeddedMeshIntoRoot(stbdRig.transform, ResCannon);
                Transform sMuz = CreateAnchor(stbdRig.transform, "Muzzle", new Vector3(2.02f, 0.82f, 0f));
                sMuz.localEulerAngles = new Vector3(0f, 90f, 0f);
                Transform sTouch = CreateAnchor(stbdRig.transform, "Touchhole", new Vector3(-0.72f, 1.13f, 0f));
                stbdCarriages[i] = stbdRig.transform;
                stbdMuzzles[i] = sMuz;
                stbdTouchholes[i] = sTouch;
            }
            ctrl.PortCannonCarriages = portCarriages;
            ctrl.StarboardCannonCarriages = stbdCarriages;
            ctrl.PortCannonMuzzles = portMuzzles;
            ctrl.StarboardCannonMuzzles = stbdMuzzles;
            ctrl.PortCannonTouchholes = portTouchholes;
            ctrl.StarboardCannonTouchholes = stbdTouchholes;

            // 7. Nine Interactive Lineage 2 Zaken Candle-Barrels (4 random blue weaken Zaken; 3 wrong -> 5s + extinguish + 1x 1* Vale Master!)
            BuildZakenCandleBarrels(visualRoot, ctrl);

            // 7b. Twenty Interactive Wooden Supply Barrels (openable loot containers across all decks & Hold!)
            BuildSupplyBarrels(visualRoot, root, ctrl);

            // 7. Single Central Exterior Forged-Iron Jacob's Boarding Ladder per side ("штормтрап", Z = 0.0, [CALIB] water_x = 13.328!)
            BuildLadderInteractable(visualRoot, "Ladder_Port_Mid", new Vector3(-13.328f, -1.10f, 0.0f), -1f);
            BuildLadderInteractable(visualRoot, "Ladder_Stbd_Mid", new Vector3( 13.328f, -1.10f, 0.0f),  1f);

            // 8. Boss, Crew & Grappling Chain Anchors (76m human-scale open decks!)
            ctrl.BossAnchors = new Transform[]
            {
                CreateAnchor(visualRoot, "BossAnchor_PoopCommand", new Vector3(-2.50f, PoopDeckY + 0.12f, -31.60f)),
                CreateAnchor(visualRoot, "BossAnchor_QuarterPort", new Vector3(-7.60f, QuarterDeckY + 0.12f, -21.00f)),
                CreateAnchor(visualRoot, "BossAnchor_QuarterStbd", new Vector3( 7.60f, QuarterDeckY + 0.12f, -21.00f)),
                CreateAnchor(visualRoot, "BossAnchor_Forecastle", new Vector3(0f, ForecastleY + 0.12f, 28.40f))
            };

            ctrl.BoatswainAnchor = CreateAnchor(visualRoot, "CrewAnchor_Boatswain", new Vector3(0f, MainDeckY + 0.10f, -12.30f));
            ctrl.RaiderAnchors = new Transform[]
            {
                CreateAnchor(visualRoot, "CrewAnchor_Raider0", new Vector3(-5.20f, MainDeckY + 0.10f,  1.60f)),
                CreateAnchor(visualRoot, "CrewAnchor_Raider1", new Vector3( 5.20f, MainDeckY + 0.10f,  1.60f)),
                CreateAnchor(visualRoot, "CrewAnchor_Raider2", new Vector3(-6.40f, MainDeckY + 0.10f, 10.40f)),
                CreateAnchor(visualRoot, "CrewAnchor_Raider3", new Vector3( 6.40f, MainDeckY + 0.10f, 10.40f)),
                CreateAnchor(visualRoot, "CrewAnchor_Raider4", new Vector3( 0.00f, MainDeckY + 0.10f, -1.20f))
            };
            ctrl.MarksmanAnchors = new Transform[]
            {
                CreateAnchor(visualRoot, "CrewAnchor_Marks0", new Vector3(-6.80f, QuarterDeckY + 0.10f, -16.35f)),
                CreateAnchor(visualRoot, "CrewAnchor_Marks1", new Vector3( 6.80f, QuarterDeckY + 0.10f, -16.35f)),
                CreateAnchor(visualRoot, "CrewAnchor_Marks2", new Vector3(-6.80f, ForecastleY + 0.10f,  24.40f)),
                CreateAnchor(visualRoot, "CrewAnchor_Marks3", new Vector3( 6.80f, ForecastleY + 0.10f,  24.40f))
            };
            ctrl.PortEdgeBoarderAnchors = new Transform[]
            {
                CreateAnchor(visualRoot, "EdgeBoarder_Port_0", new Vector3(-10.10f, MainDeckY + 0.10f, 0.0f)),
                CreateAnchor(visualRoot, "EdgeBoarder_Port_1", new Vector3(-10.10f, MainDeckY + 0.10f, 1.85f))
            };
            ctrl.StarboardEdgeBoarderAnchors = new Transform[]
            {
                CreateAnchor(visualRoot, "EdgeBoarder_Stbd_0", new Vector3( 10.10f, MainDeckY + 0.10f, 0.0f)),
                CreateAnchor(visualRoot, "EdgeBoarder_Stbd_1", new Vector3( 10.10f, MainDeckY + 0.10f, 1.85f))
            };
            // 4 Dedicated Torch-Bearing Cannoneer Posts standing behind the active Z=-5.80 & +5.80 guns!
            ctrl.CannoneerAnchors = new Transform[]
            {
                CreateAnchor(visualRoot, "CrewAnchor_Cannoneer_Port0", new Vector3(-8.55f, MainDeckY + 0.10f, -5.80f)),
                CreateAnchor(visualRoot, "CrewAnchor_Cannoneer_Port1", new Vector3(-8.60f, MainDeckY + 0.10f,  5.80f)),
                CreateAnchor(visualRoot, "CrewAnchor_Cannoneer_Stbd0", new Vector3( 8.55f, MainDeckY + 0.10f, -5.80f)),
                CreateAnchor(visualRoot, "CrewAnchor_Cannoneer_Stbd1", new Vector3( 8.60f, MainDeckY + 0.10f,  5.80f))
            };

            ctrl.PortChainAnchorPts = new Transform[]
            {
                BuildBuiltInRailChainWinch(visualRoot, "ChainPt_Port_0", new Vector3(-11.45f, MainDeckY + 1.08f, -2.35f)),
                BuildBuiltInRailChainWinch(visualRoot, "ChainPt_Port_1", new Vector3(-11.45f, MainDeckY + 1.08f,  2.35f))
            };
            ctrl.StarboardChainAnchorPts = new Transform[]
            {
                BuildBuiltInRailChainWinch(visualRoot, "ChainPt_Stbd_0", new Vector3( 11.45f, MainDeckY + 1.08f, -2.35f)),
                BuildBuiltInRailChainWinch(visualRoot, "ChainPt_Stbd_1", new Vector3( 11.45f, MainDeckY + 1.08f,  2.35f))
            };
        }

        public static Material GetSmoothWroughtIronMaterial()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            const string key = "Mat_SmoothWroughtIron";
            Material cached;
            if (s_matCache.TryGetValue(key, out cached) && cached != null) return cached;

            Shader sh = ResolveSurfaceShader();
            if (sh == null) return null;

            Material m = new Material(sh);
            m.name = key;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.mainTexture = Texture2D.whiteTexture;
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", Texture2D.whiteTexture);
            Color ironCol = new Color(0.27f, 0.265f, 0.255f, 1f);
            m.color = ironCol;
            if (m.HasProperty("_Color")) m.SetColor("_Color", ironCol);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.54f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.38f);
            if (m.HasProperty("_AddSnow")) m.SetFloat("_AddSnow", 0f);
            if (m.HasProperty("_AddRain")) m.SetFloat("_AddRain", 0f);
            if (m.HasProperty("_Moss")) m.SetFloat("_Moss", 0f);
            if (m.HasProperty("_MossBlend")) m.SetFloat("_MossBlend", 0f);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            s_matCache[key] = m;
            return m;
        }

        private static Mesh CreateSmoothCylinderMesh(float radius, float height, int sides)
        {
            float hh = height * 0.5f;
            int ringVerts = sides + 1;
            int vertCnt = ringVerts * 2 + 2 + ringVerts * 2;
            Vector3[] verts = new Vector3[vertCnt];
            Vector3[] norms = new Vector3[vertCnt];
            Vector2[] uvs = new Vector2[vertCnt];
            Color32[] cols = new Color32[vertCnt];
            Color32 white = new Color32(255, 255, 255, 255);
            int[] tris = new int[sides * 6 + sides * 6];

            int idx = 0;
            // Side wall
            for (int r = 0; r < 2; r++)
            {
                float y = (r == 0) ? -hh : hh;
                for (int s = 0; s <= sides; s++)
                {
                    float u = (float)s / (float)sides;
                    float ang = u * Mathf.PI * 2f;
                    float cx = Mathf.Cos(ang);
                    float cz = Mathf.Sin(ang);
                    verts[idx] = new Vector3(cx * radius, y, cz * radius);
                    norms[idx] = new Vector3(cx, 0f, cz);
                    uvs[idx] = new Vector2(u, (float)r);
                    cols[idx] = white;
                    idx++;
                }
            }
            int topCenter = idx;
            verts[idx] = new Vector3(0f, hh, 0f); norms[idx] = Vector3.up; uvs[idx] = new Vector2(0.5f, 0.5f); cols[idx] = white; idx++;
            int botCenter = idx;
            verts[idx] = new Vector3(0f, -hh, 0f); norms[idx] = Vector3.down; uvs[idx] = new Vector2(0.5f, 0.5f); cols[idx] = white; idx++;
            int topRing = idx;
            for (int s = 0; s <= sides; s++)
            {
                float ang = ((float)s / (float)sides) * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang);
                float cz = Mathf.Sin(ang);
                verts[idx] = new Vector3(cx * radius, hh, cz * radius);
                norms[idx] = Vector3.up;
                uvs[idx] = new Vector2(0.5f + cx * 0.5f, 0.5f + cz * 0.5f);
                cols[idx] = white;
                idx++;
            }
            int botRing = idx;
            for (int s = 0; s <= sides; s++)
            {
                float ang = ((float)s / (float)sides) * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang);
                float cz = Mathf.Sin(ang);
                verts[idx] = new Vector3(cx * radius, -hh, cz * radius);
                norms[idx] = Vector3.down;
                uvs[idx] = new Vector2(0.5f + cx * 0.5f, 0.5f + cz * 0.5f);
                cols[idx] = white;
                idx++;
            }

            int ti = 0;
            for (int s = 0; s < sides; s++)
            {
                int a = s;
                int b = s + 1;
                int c = ringVerts + s;
                int d = ringVerts + s + 1;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }
            for (int s = 0; s < sides; s++)
            {
                tris[ti++] = topCenter; tris[ti++] = topRing + s + 1; tris[ti++] = topRing + s;
                tris[ti++] = botCenter; tris[ti++] = botRing + s;     tris[ti++] = botRing + s + 1;
            }

            Mesh m = new Mesh();
            m.name = "NaglfarSmoothCylinder";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.colors32 = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static GameObject CreateSmoothCylinder(Transform parent, string name, Vector3 pos, float radius, float height, int sides, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = CreateSmoothCylinderMesh(radius, height, sides);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private static Transform BuildBuiltInRailChainWinch(Transform parent, string name, Vector3 localPos)
        {
            Transform anchor = CreateAnchor(parent, name, localPos);
            GameObject winchVis = new GameObject("WinchVisual");
            winchVis.transform.SetParent(anchor, false);
            Material matIron = GetSmoothWroughtIronMaterial();
            CreateSmoothCylinder(winchVis.transform, "WinchBase",  new Vector3(0f, -0.04f, 0f), 0.25f, 0.10f, 12, matIron);
            CreateSmoothCylinder(winchVis.transform, "WinchPost",  new Vector3(0f,  0.26f, 0f), 0.13f, 0.54f, 12, matIron);
            CreateSmoothCylinder(winchVis.transform, "WinchCap",   new Vector3(0f,  0.56f, 0f), 0.20f, 0.08f, 12, matIron);
            CreateSmoothCylinder(winchVis.transform, "ChainCoilA", new Vector3(0f,  0.20f, 0f), 0.185f, 0.09f, 12, matIron);
            CreateSmoothCylinder(winchVis.transform, "ChainCoilB", new Vector3(0f,  0.34f, 0f), 0.185f, 0.09f, 12, matIron);
            winchVis.SetActive(false);
            return anchor;
        }

        private static void BuildGalleonPhysicsColliders(Transform parent)
        {
            Transform colRoot = new GameObject("PhysicsColliders").transform;
            colRoot.SetParent(parent, false);

            // Walkable Decks — monolithic 76m human-scale slabs matching 1:1 Blender coordinates (ZERO exterior tumblehome ledges!)
            // 1) Main Waist floor split cleanly around the Hold Stairwell (X = -1.28..+1.28, Z = -10.10..-2.30) + Doorway Sill + Cabin Companionway
            AddInvisibleCollider(colRoot, "Deck_Main_Fwd",       new Vector3( 0.00f, MainDeckY - 0.14f,   9.35f), Vector3.zero, new Vector3(21.9f, 0.28f, 23.30f));
            AddInvisibleCollider(colRoot, "Deck_Main_Aft",       new Vector3( 0.00f, MainDeckY - 0.14f, -12.55f), Vector3.zero, new Vector3(21.9f, 0.28f,  4.90f));
            AddInvisibleCollider(colRoot, "Deck_Main_HatchPort", new Vector3(-6.115f, MainDeckY - 0.14f, -6.20f), Vector3.zero, new Vector3(9.67f, 0.28f,  7.80f));
            AddInvisibleCollider(colRoot, "Deck_Main_HatchStbd", new Vector3( 6.115f, MainDeckY - 0.14f, -6.20f), Vector3.zero, new Vector3(9.67f, 0.28f,  7.80f));

            // Central Hold Companionway Staircase (Z=-2.30 MainDeckY -> Z=-10.00 HoldFloorY=-2.15f) + Sloped Under-Stair Support + 3-Sided Hatch Rails
            BuildSmoothEasedStairRamp(colRoot, "StairH_Center", 0f, -10.00f, HoldFloorY, -2.30f, MainDeckY, 2.48f);
            AddTopSurfaceSlab(colRoot, "Hold_StairUnderSlope", 0f, -9.85f, HoldFloorY + 0.02f, -2.30f, MainDeckY - 0.26f, 2.26f, 0.52f);
            AddInvisibleCollider(colRoot, "Hold_StairTopSupport", new Vector3(0f, -0.45f, -2.85f), Vector3.zero, new Vector3(2.26f, 3.40f, 1.05f));
            AddInvisibleCollider(colRoot, "HoldRail_Port", new Vector3(-1.34f, MainDeckY + 0.58f, -6.23f), Vector3.zero, new Vector3(0.20f, 1.18f, 7.98f));
            AddInvisibleCollider(colRoot, "HoldRail_Stbd", new Vector3( 1.34f, MainDeckY + 0.58f, -6.23f), Vector3.zero, new Vector3(0.20f, 1.18f, 7.98f));
            AddInvisibleCollider(colRoot, "HoldRail_Aft",  new Vector3( 0.00f, MainDeckY + 0.58f, -10.16f), Vector3.zero, new Vector3(2.86f, 1.18f, 0.20f));

            // Deeper, Narrower Walkable Lower Cargo Hold (Z = -14.60 .. +20.80, X = -5.80 .. +5.80, HoldFloorY = -2.15f -> 4.26m headroom!)
            AddInvisibleCollider(colRoot, "Deck_HoldMain", new Vector3(0f, HoldFloorY - 0.14f, 3.10f), Vector3.zero, new Vector3(12.0f, 0.28f, 35.6f));
            AddInvisibleCollider(colRoot, "Hold_SideWall_Port", new Vector3(-6.75f, 0.10f,  3.10f), Vector3.zero, new Vector3(1.80f, 4.80f, 35.8f));
            AddInvisibleCollider(colRoot, "Hold_SideWall_Stbd", new Vector3( 6.75f, 0.10f,  3.10f), Vector3.zero, new Vector3(1.80f, 4.80f, 35.8f));
            AddInvisibleCollider(colRoot, "Hold_Wall_Aft", new Vector3(0f, 0.10f, -14.68f), Vector3.zero, new Vector3(12.6f, 4.80f, 0.44f));
            AddInvisibleCollider(colRoot, "Hold_Wall_Fwd", new Vector3(0f, 0.10f,  20.88f), Vector3.zero, new Vector3(12.6f, 4.80f, 0.44f));
            AddInvisibleCollider(colRoot, "Hold_MastMainLower", new Vector3(0f, 0.10f, 2.00f), Vector3.zero, new Vector3(1.60f, 4.70f, 1.60f));
            AddInvisibleCollider(colRoot, "Hold_HoistCrate", new Vector3(0f, HoldFloorY + 1.45f, 14.30f), new Vector3(0f, -16.0f, 0f), new Vector3(1.36f, 0.96f, 1.11f));
            AddInvisibleCollider(colRoot, "Hold_SpareAnchor", new Vector3(0f, HoldFloorY + 1.15f, 20.42f), Vector3.zero, new Vector3(2.15f, 2.30f, 0.56f));
            float[] holdStanchionZs = new float[] { -12.0f, -6.2f, 0.2f, 6.2f, 12.0f, 17.8f };
            for (int hs = 0; hs < holdStanchionZs.Length; hs++)
            {
                AddInvisibleCollider(colRoot, "Hold_StanchionP_" + hs, new Vector3(-3.10f, 0.10f, holdStanchionZs[hs]), Vector3.zero, new Vector3(0.36f, 4.65f, 0.36f));
                AddInvisibleCollider(colRoot, "Hold_StanchionS_" + hs, new Vector3( 3.10f, 0.10f, holdStanchionZs[hs]), Vector3.zero, new Vector3(0.36f, 4.65f, 0.36f));
            }
            // 2 Tall Aft Brig Prisoner Cages (X=±3.22..±5.76) & Hold Crate Colliders (wooden barrels are interactive SupplyBarrels!)
            AddInvisibleCollider(colRoot, "Hold_BrigFront_Port", new Vector3(-4.49f, 0.10f, -10.85f), Vector3.zero, new Vector3(2.60f, 4.60f, 0.22f));
            AddInvisibleCollider(colRoot, "Hold_BrigSide_Port",  new Vector3(-3.22f, 0.10f, -12.65f), Vector3.zero, new Vector3(0.22f, 4.60f, 3.68f));
            AddInvisibleCollider(colRoot, "Hold_BrigFront_Stbd", new Vector3( 4.49f, 0.10f, -10.85f), Vector3.zero, new Vector3(2.60f, 4.60f, 0.22f));
            AddInvisibleCollider(colRoot, "Hold_BrigSide_Stbd",  new Vector3( 3.22f, 0.10f, -12.65f), Vector3.zero, new Vector3(0.22f, 4.60f, 3.68f));
            AddInvisibleCollider(colRoot, "Hold_CrateMid_Port", new Vector3(-4.85f, HoldFloorY + 0.42f,  8.60f), Vector3.zero, new Vector3(1.18f, 0.84f, 1.28f));
            AddInvisibleCollider(colRoot, "Hold_CrateMid_Stbd", new Vector3( 4.85f, HoldFloorY + 0.42f,  8.60f), Vector3.zero, new Vector3(1.18f, 0.84f, 1.28f));
            AddInvisibleCollider(colRoot, "Hold_CrateFwd_Port", new Vector3(-4.65f, HoldFloorY + 0.42f, 16.55f), Vector3.zero, new Vector3(1.28f, 0.84f, 1.16f));
            AddInvisibleCollider(colRoot, "Hold_CrateFwd_Stbd", new Vector3( 4.65f, HoldFloorY + 0.42f, 16.55f), Vector3.zero, new Vector3(1.28f, 0.84f, 1.16f));
            AddInvisibleCollider(colRoot, "Hold_CargoChests_Port",  new Vector3(-4.50f, HoldFloorY + 0.44f, 19.15f), Vector3.zero, new Vector3(1.80f, 0.88f, 1.95f));
            AddInvisibleCollider(colRoot, "Hold_CargoChests_Stbd",  new Vector3( 4.50f, HoldFloorY + 0.44f, 19.15f), Vector3.zero, new Vector3(1.80f, 0.88f, 1.95f));

            AddInvisibleCollider(colRoot, "Deck_CabinDoorSill", new Vector3(0f, MainDeckY - 0.14f, -15.26f), Vector3.zero, new Vector3(2.92f, 0.28f, 0.72f));
            BuildSmoothEasedStairRamp(colRoot, "Deck_CabinEntryStairs", 0f, -17.65f, CabinFloorY, -15.65f, MainDeckY, 2.24f);
            AddTopSurfaceSlab(colRoot, "Cabin_StairUnderSlope", 0f, -17.55f, CabinFloorY + 0.02f, -15.65f, MainDeckY - 0.24f, 2.18f, 0.48f);
            AddInvisibleCollider(colRoot, "Cabin_StairSillSupport", new Vector3(0f, 1.56f, -15.30f), Vector3.zero, new Vector3(2.22f, 1.02f, 0.52f));
            AddInvisibleCollider(colRoot, "CabinStairRail_Port", new Vector3(-1.18f, 2.18f, -16.60f), new Vector3(-33.0f, 0f, 0f), new Vector3(0.18f, 1.05f, 2.38f));
            AddInvisibleCollider(colRoot, "CabinStairRail_Stbd", new Vector3( 1.18f, 2.18f, -16.60f), new Vector3(-33.0f, 0f, 0f), new Vector3(0.18f, 1.05f, 2.38f));

            // Midships-only boarding sill & bevels strictly spanning the open Z = -2.16 .. +2.16 gateway (prevents stepping into hull belly!)
            AddInvisibleCollider(colRoot, "Deck_MidshipsGatewaySill", new Vector3(0f, MainDeckY - 0.14f, 0.0f), Vector3.zero, new Vector3(23.2f, 0.28f, 4.32f));
            AddInvisibleCollider(colRoot, "Deck_BoardingBevel_Port", new Vector3(-11.78f, MainDeckY - 0.21f, 0.0f), new Vector3(0f, 0f,  26.0f), new Vector3(0.68f, 0.24f, 4.30f));
            AddInvisibleCollider(colRoot, "Deck_BoardingBevel_Stbd", new Vector3( 11.78f, MainDeckY - 0.21f, 0.0f), new Vector3(0f, 0f, -26.0f), new Vector3(0.68f, 0.24f, 4.30f));
            // Solid lower hull fill under the midships gateway (top 2.32 < MainDeckY 2.35) + 4 transverse full-thickness gateway jamb blockers
            AddInvisibleCollider(colRoot, "HullWall_MidGateLow_Port", new Vector3(-12.25f, 0.86f, 0.0f), Vector3.zero, new Vector3(2.10f, 2.92f, 4.44f));
            AddInvisibleCollider(colRoot, "HullWall_MidGateLow_Stbd", new Vector3( 12.25f, 0.86f, 0.0f), Vector3.zero, new Vector3(2.10f, 2.92f, 4.44f));
            AddInvisibleCollider(colRoot, "Bulwark_Jamb_PortAft", new Vector3(-12.10f, 1.85f, -2.38f), Vector3.zero, new Vector3(2.30f, 3.50f, 0.48f));
            AddInvisibleCollider(colRoot, "Bulwark_Jamb_StbdAft", new Vector3( 12.10f, 1.85f, -2.38f), Vector3.zero, new Vector3(2.30f, 3.50f, 0.48f));
            AddInvisibleCollider(colRoot, "Bulwark_Jamb_PortFwd", new Vector3(-12.10f, 1.85f,  2.38f), Vector3.zero, new Vector3(2.30f, 3.50f, 0.48f));
            AddInvisibleCollider(colRoot, "Bulwark_Jamb_StbdFwd", new Vector3( 12.10f, 1.85f,  2.38f), Vector3.zero, new Vector3(2.30f, 3.50f, 0.48f));

            // Sunken Admiral's Great Cabin Floor (CabinFloorY = 1.05f -> full seamless coverage up to starboard stern hull breach!)
            AddInvisibleCollider(colRoot, "Deck_CabinMain", new Vector3(0f, CabinFloorY - 0.14f, -22.80f), Vector3.zero, new Vector3(18.4f, 0.28f, 15.60f));
            AddInvisibleCollider(colRoot, "Deck_Cabin_AftPort", new Vector3(-2.95f, CabinFloorY - 0.14f, -33.55f), Vector3.zero, new Vector3(12.00f, 0.28f, 6.10f));
            AddInvisibleCollider(colRoot, "Deck_Cabin_Diag", new Vector3(3.45f, CabinFloorY - 0.14f, -31.75f), new Vector3(0f, 42.0f, 0f), new Vector3(5.60f, 0.28f, 7.40f));

            // 2) Beveled Low-Profile Cargo Hold Grate (X=-2.40..2.40, Z=12.00..16.60)
            float grateTopY = MainDeckY + 0.18f;
            AddInvisibleCollider(colRoot, "Deck_CargoGrateCore", new Vector3(0f, grateTopY - 0.14f, 14.30f), Vector3.zero, new Vector3(4.80f, 0.28f, 4.60f));
            AddTopSurfaceSlab(colRoot, "Deck_CargoGrateBevelFwd", 0f, 16.60f, grateTopY, 17.30f, MainDeckY, 4.80f, 0.22f);
            AddTopSurfaceSlab(colRoot, "Deck_CargoGrateBevelAft", 0f, 11.30f, MainDeckY, 12.00f, grateTopY, 4.80f, 0.22f);
            AddInvisibleCollider(colRoot, "Deck_CargoGrateBevelPort", new Vector3(-2.72f, MainDeckY - 0.02f, 14.30f), new Vector3(0f, 0f, -13.5f), new Vector3(0.76f, 0.22f, 4.70f));
            AddInvisibleCollider(colRoot, "Deck_CargoGrateBevelStbd", new Vector3( 2.72f, MainDeckY - 0.02f, 14.30f), new Vector3(0f, 0f,  13.5f), new Vector3(0.76f, 0.22f, 4.70f));

            // 3) Upper Walkable Decks — tapered strictly inside hull rails (zero overhanging air-decks!)
            AddInvisibleCollider(colRoot, "Deck_Forecastle_Aft",  new Vector3(0f, ForecastleY - 0.14f, 23.90f), Vector3.zero, new Vector3(18.8f, 0.28f, 5.80f));
            AddInvisibleCollider(colRoot, "Deck_Forecastle_Mid",  new Vector3(0f, ForecastleY - 0.14f, 29.60f), Vector3.zero, new Vector3(13.8f, 0.28f, 5.60f));
            AddInvisibleCollider(colRoot, "Deck_Forecastle_Fwd1", new Vector3(0f, ForecastleY - 0.14f, 33.90f), Vector3.zero, new Vector3( 8.2f, 0.28f, 3.00f));
            AddInvisibleCollider(colRoot, "Deck_Forecastle_Fwd2", new Vector3(0f, ForecastleY - 0.14f, 36.50f), Vector3.zero, new Vector3( 4.4f, 0.28f, 2.20f));
            AddInvisibleCollider(colRoot, "Deck_Quarter_Fwd", new Vector3(0f, QuarterDeckY - 0.14f, -18.25f), Vector3.zero, new Vector3(20.6f, 0.28f, 6.50f));
            AddInvisibleCollider(colRoot, "Deck_Quarter_Aft", new Vector3(0f, QuarterDeckY - 0.14f, -24.75f), Vector3.zero, new Vector3(18.8f, 0.28f, 6.50f));
            AddInvisibleCollider(colRoot, "Deck_Poop_FullFwd", new Vector3(0f, PoopDeckY - 0.14f, -29.02f), Vector3.zero, new Vector3(18.1f, 0.28f, 2.04f));
            AddInvisibleCollider(colRoot, "Deck_Poop_Port", new Vector3(-3.80f, PoopDeckY - 0.14f, -33.00f), Vector3.zero, new Vector3(10.20f, 0.28f, 8.00f));
            AddInvisibleCollider(colRoot, "Deck_Poop_Diag", new Vector3(2.74f, PoopDeckY - 0.14f, -30.80f), new Vector3(0f, 42.0f, 0f), new Vector3(6.10f, 0.28f, 9.60f));
            // Lower Keel collider kept strictly BELOW HoldFloorY (-2.15f) + outer submerged flanks strictly OUTSIDE |X| <= 6.20 Hold!
            AddInvisibleCollider(colRoot, "Hull_LowerKeel_Main",    new Vector3( 0.00f, -4.15f,   2.40f), Vector3.zero, new Vector3(19.6f, 3.44f, 64.0f));
            AddInvisibleCollider(colRoot, "Hull_LowerKeel_AftPort", new Vector3(-3.76f, -2.50f, -33.00f), Vector3.zero, new Vector3(10.5f, 6.60f,  6.80f));
            AddInvisibleCollider(colRoot, "Hull_LowerFlank_Port",   new Vector3(-9.15f, -1.10f,   3.10f), Vector3.zero, new Vector3( 4.90f, 2.80f, 36.4f));
            AddInvisibleCollider(colRoot, "Hull_LowerFlank_Stbd",   new Vector3( 9.15f, -1.10f,   3.10f), Vector3.zero, new Vector3( 4.90f, 2.80f, 36.4f));
            AddInvisibleCollider(colRoot, "Hull_LowerFwd_Solid",    new Vector3( 0.00f, -1.10f,  27.60f), Vector3.zero, new Vector3(15.0f,  2.80f, 13.4f));
            AddInvisibleCollider(colRoot, "Hull_LowerAft_Solid",    new Vector3( 0.00f, -0.80f, -22.20f), Vector3.zero, new Vector3(18.4f,  3.30f, 15.0f));

            // Bulkhead Walls capped ~0.18m BELOW upper deck top surfaces so top edges never poke through stair landings!
            AddInvisibleCollider(colRoot, "Wall_GreatCabin_Port", new Vector3(-6.26f, 3.09f, -15.16f), Vector3.zero, new Vector3(9.88f, 4.16f, 0.42f));
            AddInvisibleCollider(colRoot, "Wall_GreatCabin_Stbd", new Vector3( 6.26f, 3.09f, -15.16f), Vector3.zero, new Vector3(9.88f, 4.16f, 0.42f));
            AddInvisibleCollider(colRoot, "Wall_GreatCabin_Header", new Vector3(0f, 5.14f, -15.16f), Vector3.zero, new Vector3(2.68f, 0.18f, 0.42f));
            AddInvisibleCollider(colRoot, "Wall_PoopFront", new Vector3(0f, 6.31f, -28.18f), Vector3.zero, new Vector3(17.9f, 1.92f, 0.44f));
            AddInvisibleCollider(colRoot, "Wall_ForeBulkhead", new Vector3(0f, 3.36f, 21.18f), Vector3.zero, new Vector3(20.6f, 2.02f, 0.44f));
            AddInvisibleCollider(colRoot, "Wall_SternTransom", new Vector3(-3.80f, 4.25f, -36.60f), Vector3.zero, new Vector3(10.6f, 6.45f, 0.52f));

            // Sunken Admiral's Cabin Full-Thickness Wing Walls (seals entire cavity between X=+-9.00 and outer hull!) & Furniture
            AddInvisibleCollider(colRoot, "Cabin_WingWall_Port", new Vector3(-10.62f, 2.95f, -21.20f), Vector3.zero, new Vector3(3.28f, 4.70f, 12.48f));
            AddInvisibleCollider(colRoot, "Cabin_RearWall_Port", new Vector3(-9.75f, 3.20f, -32.00f), new Vector3(0f, -4.5f, 0f), new Vector3(2.65f, 4.90f, 9.45f));
            AddInvisibleCollider(colRoot, "Cabin_WingWall_Stbd", new Vector3( 10.50f, 2.95f, -22.02f), Vector3.zero, new Vector3(3.05f, 4.70f, 14.04f));
            AddInvisibleCollider(colRoot, "Cabin_WingStump_Stbd", new Vector3( 9.95f, 2.05f, -30.45f), Vector3.zero, new Vector3(1.85f, 2.30f, 2.85f));
            AddInvisibleCollider(colRoot, "Cabin_WarTable_Port", new Vector3(-5.60f, CabinFloorY + 0.47f, -23.50f), Vector3.zero, new Vector3(1.58f, 0.94f, 3.15f));
            AddInvisibleCollider(colRoot, "Cabin_Armchair_Port", new Vector3(-6.85f, CabinFloorY + 0.80f, -23.50f), new Vector3(0f, 10.0f, 0f), new Vector3(0.74f, 1.60f, 0.74f));
            AddInvisibleCollider(colRoot, "Cabin_OfficerChair_0", new Vector3(-4.35f, CabinFloorY + 0.58f, -22.60f), Vector3.zero, new Vector3(0.58f, 1.16f, 0.58f));
            AddInvisibleCollider(colRoot, "Cabin_OfficerChair_1", new Vector3(-4.35f, CabinFloorY + 0.58f, -24.40f), Vector3.zero, new Vector3(0.58f, 1.16f, 0.58f));
            AddInvisibleCollider(colRoot, "Cabin_Sideboard_Port", new Vector3(-8.35f, CabinFloorY + 0.50f, -20.20f), Vector3.zero, new Vector3(0.92f, 1.00f, 2.40f));
            AddInvisibleCollider(colRoot, "Cabin_Bookcase_0", new Vector3(8.35f, CabinFloorY + 1.18f, -19.10f), Vector3.zero, new Vector3(0.78f, 2.36f, 1.70f));
            AddInvisibleCollider(colRoot, "Cabin_Bookcase_1", new Vector3(8.35f, CabinFloorY + 1.18f, -25.10f), Vector3.zero, new Vector3(0.78f, 2.36f, 1.70f));
            AddInvisibleCollider(colRoot, "Cabin_Crate_0", new Vector3(6.90f, CabinFloorY + 0.36f, -26.70f), new Vector3(0f, -10.3f, 0f), new Vector3(0.90f, 0.72f, 1.12f));
            AddInvisibleCollider(colRoot, "Cabin_Crate_1", new Vector3(6.20f, CabinFloorY + 0.32f, -22.20f), new Vector3(0f, 8.0f, 0f), new Vector3(0.80f, 0.64f, 0.96f));

            // 6 Smooth Human-Scale Exterior Staircase Ramps (0.20m-equivalent gentle slope, zero snags!)
            BuildSmoothEasedStairRamp(colRoot, "StairQ_Port", -6.80f, -10.30f, MainDeckY, -15.00f, QuarterDeckY, 2.25f);
            BuildSmoothEasedStairRamp(colRoot, "StairQ_Stbd",  6.80f, -10.30f, MainDeckY, -15.00f, QuarterDeckY, 2.25f);
            BuildSmoothEasedStairRamp(colRoot, "StairP_Port", -5.20f, -24.55f, QuarterDeckY, -28.00f, PoopDeckY, 1.98f);
            BuildSmoothEasedStairRamp(colRoot, "StairP_Stbd",  5.20f, -24.55f, QuarterDeckY, -28.00f, PoopDeckY, 1.98f);
            BuildSmoothEasedStairRamp(colRoot, "StairF_Port", -6.00f,  17.45f, MainDeckY,  21.00f, ForecastleY, 2.12f);
            BuildSmoothEasedStairRamp(colRoot, "StairF_Stbd",  6.00f,  17.45f, MainDeckY,  21.00f, ForecastleY, 2.12f);

            // Waist Inner Bulwarks (clean vertical inner face at +-11.20..11.40, top 3.52) + Exact Sloped Tumblehome Hull Walls + Lower Belly Blocks
            // Completely seals the 1.9m hollow tumblehome pocket between inner rail and outer belly skin (open doorway Z = -2.16..+2.16)!
            AddInvisibleCollider(colRoot, "Bulwark_PortAft",  new Vector3(-11.20f, 2.01f, -8.60f), new Vector3(0f, -2.5f, 0f), new Vector3(0.48f, 3.02f, 12.88f));
            AddInvisibleCollider(colRoot, "Bulwark_StbdAft",  new Vector3( 11.20f, 2.01f, -8.60f), new Vector3(0f,  2.5f, 0f), new Vector3(0.48f, 3.02f, 12.88f));
            AddTumblehomeHullSegment(colRoot, "HullWall_Slope_PortAft", -8.60f, 12.88f, -2.5f, -1f, 11.25f, 3.54f, 13.05f, 0.70f, 1.65f);
            AddTumblehomeHullSegment(colRoot, "HullWall_Slope_StbdAft", -8.60f, 12.88f,  2.5f,  1f, 11.25f, 3.54f, 13.05f, 0.70f, 1.65f);
            AddInvisibleCollider(colRoot, "HullWall_WaistBelly_PortAft", new Vector3(-12.05f, 0.40f, -8.60f), new Vector3(0f, -2.5f, 0f), new Vector3(2.05f, 1.50f, 12.88f));
            AddInvisibleCollider(colRoot, "HullWall_WaistBelly_StbdAft", new Vector3( 12.05f, 0.40f, -8.60f), new Vector3(0f,  2.5f, 0f), new Vector3(2.05f, 1.50f, 12.88f));

            AddInvisibleCollider(colRoot, "Bulwark_PortFwd1", new Vector3(-11.40f, 2.01f,  7.45f), new Vector3(0f,  1.8f, 0f), new Vector3(0.48f, 3.02f, 10.60f));
            AddInvisibleCollider(colRoot, "Bulwark_StbdFwd1", new Vector3( 11.40f, 2.01f,  7.45f), new Vector3(0f, -1.8f, 0f), new Vector3(0.48f, 3.02f, 10.60f));
            AddTumblehomeHullSegment(colRoot, "HullWall_Slope_PortFwd1", 7.45f, 10.60f,  1.8f, -1f, 11.45f, 3.52f, 13.25f, 0.70f, 1.65f);
            AddTumblehomeHullSegment(colRoot, "HullWall_Slope_StbdFwd1", 7.45f, 10.60f, -1.8f,  1f, 11.45f, 3.52f, 13.25f, 0.70f, 1.65f);
            AddInvisibleCollider(colRoot, "HullWall_WaistBelly_PortFwd1", new Vector3(-12.22f, 0.40f, 7.45f), new Vector3(0f,  1.8f, 0f), new Vector3(2.05f, 1.50f, 10.60f));
            AddInvisibleCollider(colRoot, "HullWall_WaistBelly_StbdFwd1", new Vector3( 12.22f, 0.40f, 7.45f), new Vector3(0f, -1.8f, 0f), new Vector3(2.05f, 1.50f, 10.60f));

            AddInvisibleCollider(colRoot, "Bulwark_PortFwd2", new Vector3(-10.95f, 2.02f, 16.90f), new Vector3(0f,  3.8f, 0f), new Vector3(0.48f, 3.04f,  8.55f));
            AddInvisibleCollider(colRoot, "Bulwark_StbdFwd2", new Vector3( 10.95f, 2.02f, 16.90f), new Vector3(0f, -3.8f, 0f), new Vector3(0.48f, 3.04f,  8.55f));
            AddTumblehomeHullSegment(colRoot, "HullWall_Slope_PortFwd2", 16.90f, 8.55f,  3.8f, -1f, 11.00f, 3.58f, 12.70f, 0.70f, 1.65f);
            AddTumblehomeHullSegment(colRoot, "HullWall_Slope_StbdFwd2", 16.90f, 8.55f, -3.8f,  1f, 11.00f, 3.58f, 12.70f, 0.70f, 1.65f);
            AddInvisibleCollider(colRoot, "HullWall_WaistBelly_PortFwd2", new Vector3(-11.80f, 0.40f, 16.90f), new Vector3(0f,  3.8f, 0f), new Vector3(2.05f, 1.50f, 8.55f));
            AddInvisibleCollider(colRoot, "HullWall_WaistBelly_StbdFwd2", new Vector3( 11.80f, 0.40f, 16.90f), new Vector3(0f, -3.8f, 0f), new Vector3(2.05f, 1.50f, 8.55f));

            // Curved Forecastle & Bow Hull Walls (full 1.25m thickness from below waterline up to cap rail!)
            AddInvisibleCollider(colRoot, "Bow_Port_1", new Vector3(-10.04f, 2.70f, 24.00f), new Vector3(0f,  16.6f, 0f), new Vector3(1.25f, 6.25f, 6.96f));
            AddInvisibleCollider(colRoot, "Bow_Stbd_1", new Vector3( 10.04f, 2.70f, 24.00f), new Vector3(0f, -16.6f, 0f), new Vector3(1.25f, 6.25f, 6.96f));
            AddInvisibleCollider(colRoot, "Bow_Port_2", new Vector3( -7.66f, 2.70f, 29.70f), new Vector3(0f,  28.9f, 0f), new Vector3(1.25f, 6.25f, 6.86f));
            AddInvisibleCollider(colRoot, "Bow_Stbd_2", new Vector3(  7.66f, 2.70f, 29.70f), new Vector3(0f, -28.9f, 0f), new Vector3(1.25f, 6.25f, 6.86f));
            AddInvisibleCollider(colRoot, "Bow_Port_3", new Vector3( -4.62f, 2.70f, 34.40f), new Vector3(0f,  37.8f, 0f), new Vector3(1.25f, 6.25f, 5.76f));
            AddInvisibleCollider(colRoot, "Bow_Stbd_3", new Vector3(  4.62f, 2.70f, 34.40f), new Vector3(0f, -37.8f, 0f), new Vector3(1.25f, 6.25f, 5.76f));
            AddInvisibleCollider(colRoot, "Bow_Port_4", new Vector3( -1.85f, 2.15f, 37.30f), new Vector3(0f,  46.9f, 0f), new Vector3(1.25f, 4.85f, 4.20f));
            AddInvisibleCollider(colRoot, "Bow_Stbd_4", new Vector3(  1.85f, 2.15f, 37.30f), new Vector3(0f, -46.9f, 0f), new Vector3(1.25f, 4.85f, 4.20f));

            // Walkable Bow Peak & Tangent-Continuous Bowsprit Ramp (Z=37.0..57.0, Y=ForecastleY..12.10!)
            AddInvisibleCollider(colRoot, "Bow_PeakFlush", new Vector3(0f, ForecastleY - 0.14f, 38.40f), Vector3.zero, new Vector3(3.40f, 0.28f, 3.60f));
            AddInvisibleCollider(colRoot, "Bow_StemUnderDeck", new Vector3(0f, 1.85f, 38.60f), Vector3.zero, new Vector3(3.20f, 4.20f, 5.20f));
            AddInvisibleCollider(colRoot, "Bow_DutchmanJaws", new Vector3(0f, 2.80f, 43.20f), new Vector3(-18.0f, 0f, 0f), new Vector3(3.60f, 2.80f, 9.60f));
            AddTopSurfaceSlab(colRoot, "Bow_BowspritEase",    0f, 37.00f, ForecastleY, 38.80f,  5.18f, 1.45f, 0.34f);
            AddTopSurfaceSlab(colRoot, "Bow_BowspritWalkway", 0f, 38.80f, 5.18f,       57.00f, 12.10f, 1.05f, 0.34f);

            // Quarterdeck, Poop Deck & Port Quarter-Gallery (tapered along exact hull top edge!)
            AddInvisibleCollider(colRoot, "Rail_QPort", new Vector3(-9.98f, 3.60f, -21.50f), new Vector3(0f, -6.45f, 0f), new Vector3(0.55f, 5.95f, 13.15f));
            AddInvisibleCollider(colRoot, "Rail_QStbd", new Vector3( 9.98f, 3.60f, -21.50f), new Vector3(0f,  6.45f, 0f), new Vector3(0.55f, 5.95f, 13.15f));
            AddInvisibleCollider(colRoot, "Rail_PPort", new Vector3(-9.15f, 4.55f, -32.40f), new Vector3(0f, -6.5f, 0f), new Vector3(1.35f, 8.20f, 8.95f));
            AddInvisibleCollider(colRoot, "Rail_PStbd_Fwd", new Vector3(9.02f, PoopDeckY + 0.62f, -29.05f), new Vector3(0f, 6.5f, 0f), new Vector3(0.42f, 1.24f, 2.15f));
            AddInvisibleCollider(colRoot, "Rail_PStern", new Vector3(-2.80f, PoopDeckY + 0.64f, -36.80f), Vector3.zero, new Vector3(10.80f, 1.28f, 0.36f));
            AddInvisibleCollider(colRoot, "Rail_PSternArch_Upper", new Vector3(-3.10f, PoopDeckY + 1.95f, -36.88f), Vector3.zero, new Vector3(10.20f, 1.55f, 0.42f));
            AddInvisibleCollider(colRoot, "Prop_SternSkullCrest", new Vector3(0.00f, PoopDeckY + 1.95f, -37.38f), Vector3.zero, new Vector3(2.40f, 1.75f, 0.65f));
            AddInvisibleCollider(colRoot, "Prop_SternLantern_Center", new Vector3(0.00f, 11.75f, -38.55f), Vector3.zero, new Vector3(1.32f, 2.75f, 1.32f));
            AddInvisibleCollider(colRoot, "Prop_SternLanternArm_Center", new Vector3(0.00f, 10.15f, -37.75f), Vector3.zero, new Vector3(0.38f, 1.50f, 1.55f));
            AddInvisibleCollider(colRoot, "Prop_SternLantern_Port", new Vector3(-5.80f, 10.35f, -38.15f), Vector3.zero, new Vector3(1.04f, 1.95f, 1.04f));
            AddInvisibleCollider(colRoot, "Prop_SternLanternArm_Port", new Vector3(-5.80f, 9.15f, -37.55f), Vector3.zero, new Vector3(0.34f, 1.30f, 1.20f));
            AddInvisibleCollider(colRoot, "Prop_SternLantern_SmallPort", new Vector3(-6.20f, 8.58f, -37.55f), Vector3.zero, new Vector3(0.56f, 0.78f, 0.56f));
            AddInvisibleCollider(colRoot, "QuarterGallery_Port", new Vector3(-10.10f, 3.40f, -31.60f), Vector3.zero, new Vector3(2.40f, 4.20f, 9.16f));

            // Upper-Deck Front/Rear Balustrades around Stair Openings
            AddInvisibleCollider(colRoot, "Rail_ForeRearCenter", new Vector3( 0.00f, ForecastleY + 0.60f, 21.00f), Vector3.zero, new Vector3(9.70f, 1.20f, 0.32f));
            AddInvisibleCollider(colRoot, "Rail_ForeRearPort",   new Vector3(-8.98f, ForecastleY + 0.60f, 21.00f), Vector3.zero, new Vector3(3.65f, 1.20f, 0.32f));
            AddInvisibleCollider(colRoot, "Rail_ForeRearStbd",   new Vector3( 8.98f, ForecastleY + 0.60f, 21.00f), Vector3.zero, new Vector3(3.65f, 1.20f, 0.32f));
            AddInvisibleCollider(colRoot, "Prop_Belfry", new Vector3(0f, ForecastleY + 0.90f, 21.45f), Vector3.zero, new Vector3(1.70f, 1.85f, 0.52f));

            AddInvisibleCollider(colRoot, "Rail_QFrontCenter", new Vector3( 0.00f, QuarterDeckY + 0.60f, -15.00f), Vector3.zero, new Vector3(11.20f, 1.20f, 0.32f));
            AddInvisibleCollider(colRoot, "Rail_QFrontPort",   new Vector3(-9.36f, QuarterDeckY + 0.60f, -15.00f), Vector3.zero, new Vector3(2.72f, 1.20f, 0.32f));
            AddInvisibleCollider(colRoot, "Rail_QFrontStbd",   new Vector3( 9.36f, QuarterDeckY + 0.60f, -15.00f), Vector3.zero, new Vector3(2.72f, 1.20f, 0.32f));

            AddInvisibleCollider(colRoot, "Rail_PFrontCenter", new Vector3( 0.00f, PoopDeckY + 0.60f, -28.00f), Vector3.zero, new Vector3(8.20f, 1.20f, 0.32f));
            AddInvisibleCollider(colRoot, "Rail_PFrontPort",   new Vector3(-7.75f, PoopDeckY + 0.60f, -28.00f), Vector3.zero, new Vector3(2.90f, 1.20f, 0.32f));
            AddInvisibleCollider(colRoot, "Rail_PFrontStbd",   new Vector3( 7.75f, PoopDeckY + 0.60f, -28.00f), Vector3.zero, new Vector3(2.90f, 1.20f, 0.32f));

            // 12 Angled Staircase Side Handrails (1.00m height, trimmed clear of upper landing corners!)
            AddInvisibleCollider(colRoot, "StairRail_QP_Out", new Vector3(-8.00f, 4.30f, -12.50f), new Vector3(32.5f, 0f, 0f), new Vector3(0.20f, 1.00f, 5.20f));
            AddInvisibleCollider(colRoot, "StairRail_QP_In",  new Vector3(-5.60f, 4.30f, -12.50f), new Vector3(32.5f, 0f, 0f), new Vector3(0.20f, 1.00f, 5.20f));
            AddInvisibleCollider(colRoot, "StairRail_QS_In",  new Vector3( 5.60f, 4.30f, -12.50f), new Vector3(32.5f, 0f, 0f), new Vector3(0.20f, 1.00f, 5.20f));
            AddInvisibleCollider(colRoot, "StairRail_QS_Out", new Vector3( 8.00f, 4.30f, -12.50f), new Vector3(32.5f, 0f, 0f), new Vector3(0.20f, 1.00f, 5.20f));

            AddInvisibleCollider(colRoot, "StairRail_PP_Out", new Vector3(-6.27f, 6.80f, -26.15f), new Vector3(31.3f, 0f, 0f), new Vector3(0.20f, 1.00f, 3.70f));
            AddInvisibleCollider(colRoot, "StairRail_PP_In",  new Vector3(-4.13f, 6.80f, -26.15f), new Vector3(31.3f, 0f, 0f), new Vector3(0.20f, 1.00f, 3.70f));
            AddInvisibleCollider(colRoot, "StairRail_PS_In",  new Vector3( 4.13f, 6.80f, -26.15f), new Vector3(31.3f, 0f, 0f), new Vector3(0.20f, 1.00f, 3.70f));
            AddInvisibleCollider(colRoot, "StairRail_PS_Out", new Vector3( 6.27f, 6.80f, -26.15f), new Vector3(31.3f, 0f, 0f), new Vector3(0.20f, 1.00f, 3.70f));

            AddInvisibleCollider(colRoot, "StairRail_FP_Out", new Vector3(-7.14f, 3.88f, 19.10f), new Vector3(-31.8f, 0f, 0f), new Vector3(0.20f, 1.00f, 3.85f));
            AddInvisibleCollider(colRoot, "StairRail_FP_In",  new Vector3(-4.86f, 3.88f, 19.10f), new Vector3(-31.8f, 0f, 0f), new Vector3(0.20f, 1.00f, 3.85f));
            AddInvisibleCollider(colRoot, "StairRail_FS_In",  new Vector3( 4.86f, 3.88f, 19.10f), new Vector3(-31.8f, 0f, 0f), new Vector3(0.20f, 1.00f, 3.85f));
            AddInvisibleCollider(colRoot, "StairRail_FS_Out", new Vector3( 7.14f, 3.88f, 19.10f), new Vector3(-31.8f, 0f, 0f), new Vector3(0.20f, 1.00f, 3.85f));

            // Solid Deck Props (1.15x Helm & Binnacle, 1.25x Anchor Windlass at Z=8.70, Fife Rails, Skylight, Capstan, Bilge Pumps, Spars)
            AddInvisibleCollider(colRoot, "Prop_HelmBinnacle", new Vector3(0f, QuarterDeckY + 0.80f, -17.15f), Vector3.zero, new Vector3(1.65f, 1.60f, 1.35f));
            AddInvisibleCollider(colRoot, "Prop_CabinSkylight", new Vector3(0f, QuarterDeckY + 0.42f, -20.40f), Vector3.zero, new Vector3(1.84f, 0.84f, 2.42f));
            AddInvisibleCollider(colRoot, "Prop_FifeMizzen", new Vector3(0f, QuarterDeckY + 0.52f, -22.35f), Vector3.zero, new Vector3(2.05f, 1.05f, 0.34f));
            AddInvisibleCollider(colRoot, "Prop_BowCapstan", new Vector3(0f, ForecastleY + 0.65f, 31.20f), Vector3.zero, new Vector3(1.60f, 1.30f, 1.60f));
            AddInvisibleCollider(colRoot, "Prop_AnchorWindlass", new Vector3(0f, MainDeckY + 0.72f, 8.70f), Vector3.zero, new Vector3(4.00f, 1.44f, 1.35f));
            AddInvisibleCollider(colRoot, "Prop_BilgePump_Port", new Vector3(-1.95f, MainDeckY + 0.74f, 0.65f), Vector3.zero, new Vector3(0.62f, 1.48f, 0.52f));
            AddInvisibleCollider(colRoot, "Prop_BilgePump_Stbd", new Vector3( 1.95f, MainDeckY + 0.74f, 0.65f), Vector3.zero, new Vector3(0.62f, 1.48f, 0.52f));
            AddInvisibleCollider(colRoot, "Prop_SpareSpars_Port", new Vector3(-9.76f, MainDeckY + 0.24f, 10.80f), Vector3.zero, new Vector3(0.76f, 0.48f, 6.10f));
            AddInvisibleCollider(colRoot, "Prop_SpareSpars_Stbd", new Vector3( 9.76f, MainDeckY + 0.24f, 10.80f), Vector3.zero, new Vector3(0.76f, 0.48f, 6.10f));
            AddInvisibleCollider(colRoot, "Prop_FifeMain", new Vector3(0f, MainDeckY + 0.58f, 3.15f), Vector3.zero, new Vector3(2.45f, 1.18f, 0.36f));
            AddInvisibleCollider(colRoot, "Prop_FifeFore", new Vector3(0f, ForecastleY + 0.58f, 25.55f), Vector3.zero, new Vector3(2.10f, 1.18f, 0.36f));
            AddInvisibleCollider(colRoot, "Prop_FwdCrate_Port", new Vector3(-8.65f, MainDeckY + 0.34f, 19.85f), Vector3.zero, new Vector3(0.82f, 0.68f, 0.94f));
            AddInvisibleCollider(colRoot, "Prop_FwdCrate_Stbd", new Vector3( 8.65f, MainDeckY + 0.34f, 19.85f), Vector3.zero, new Vector3(0.82f, 0.68f, 0.94f));

            // Full-Height 49m Mast Trunks, Walkable 1.85m-radius Crow's Nests, Yardarms & Shroud Parkour Steps
            AddInvisibleCollider(colRoot, "Mast_Fore_Lower",   new Vector3(0f, 13.68f,  24.4f), Vector3.zero, new Vector3(1.12f, 18.25f, 1.12f));
            AddInvisibleCollider(colRoot, "Mast_Main_Lower",   new Vector3(0f, 13.88f,   2.0f), Vector3.zero, new Vector3(1.36f, 23.05f, 1.36f));
            AddInvisibleCollider(colRoot, "Mast_Mizzen_Lower", new Vector3(0f, 14.48f, -23.4f), Vector3.zero, new Vector3(1.00f, 18.25f, 1.00f));

            BuildCrowsNestAndShroudParkour(colRoot, "Fore",    24.4f, 22.8f, 11.003f, 4.800f, 23.450f, 3.500f,  23.740f, 22);
            BuildCrowsNestAndShroudParkour(colRoot, "Main",     2.0f, 25.4f, 11.889f, 3.500f, -8.600f, 3.100f,   1.340f, 26);
            BuildCrowsNestAndShroudParkour(colRoot, "Mizzen", -23.4f, 23.6f,  9.959f, 5.600f, -24.800f, 3.500f, -24.060f, 22);

            // Walkable Yardarm Balance-Beam Colliders across all 3 masts
            AddInvisibleCollider(colRoot, "Yard_Fore_Lower",   new Vector3(0f, 19.2f,  25.12f), Vector3.zero, new Vector3(24.0f, 0.44f, 0.72f));
            AddInvisibleCollider(colRoot, "Yard_Fore_Upper",   new Vector3(0f, 32.0f,  25.02f), Vector3.zero, new Vector3(18.4f, 0.40f, 0.64f));
            AddInvisibleCollider(colRoot, "Yard_Main_Lower",   new Vector3(0f, 21.0f,   2.80f), Vector3.zero, new Vector3(28.4f, 0.46f, 0.76f));
            AddInvisibleCollider(colRoot, "Yard_Main_Upper",   new Vector3(0f, 36.0f,   2.68f), Vector3.zero, new Vector3(22.8f, 0.42f, 0.68f));
            AddInvisibleCollider(colRoot, "Yard_Mizzen_Upper", new Vector3(0f, 31.2f, -22.82f), Vector3.zero, new Vector3(16.8f, 0.40f, 0.64f));

            // 10 Broadside Cannons: 4 Active Movable (±5.80) + 6 Baked Static Auxiliary (-11.40, +11.40, +15.60)
            float[] activeCannonZs = new float[] { -5.80f, 5.80f };
            float[] activeCannonXs = new float[] { 10.616f, 10.680f };
            for (int i = 0; i < activeCannonZs.Length; i++)
            {
                float cz = activeCannonZs[i];
                float cx = activeCannonXs[i];
                AddInvisibleCollider(colRoot, "Cannon_Port_" + i, new Vector3(-cx, MainDeckY + 0.60f, cz), Vector3.zero, new Vector3(2.05f, 1.25f, 1.30f));
                AddInvisibleCollider(colRoot, "Cannon_Stbd_" + i, new Vector3( cx, MainDeckY + 0.60f, cz), Vector3.zero, new Vector3(2.05f, 1.25f, 1.30f));
            }
            float[] auxCannonZs = new float[] { -11.40f, 11.40f, 15.60f };
            float[] auxCannonXs = new float[] { 10.30f, 10.20f, 9.70f };
            for (int i = 0; i < auxCannonZs.Length; i++)
            {
                float cz = auxCannonZs[i];
                float cx = auxCannonXs[i];
                AddInvisibleCollider(colRoot, "CannonAux_Port_" + i, new Vector3(-cx, MainDeckY + 0.60f, cz), Vector3.zero, new Vector3(2.05f, 1.25f, 1.30f));
                AddInvisibleCollider(colRoot, "CannonAux_Stbd_" + i, new Vector3( cx, MainDeckY + 0.60f, cz), Vector3.zero, new Vector3(2.05f, 1.25f, 1.30f));
            }

            // Solid Physics Capsule Colliders for the 9 interactive Lineage 2 Zaken Candle-Barrels (1:1 CandleBarrelWorldScale)
            for (int i = 0; i < CandleBarrelPositions.Length; i++)
            {
                AddInvisibleCapsuleCollider(
                    colRoot,
                    "CandleBarrelCol_" + i,
                    CandleBarrelPositions[i] + new Vector3(0f, 0.47f * CandleBarrelWorldScale, 0f),
                    0.36f * CandleBarrelWorldScale,
                    0.94f * CandleBarrelWorldScale);
            }
        }

        private static void BuildCrowsNestAndShroudParkour(
            Transform colRoot,
            string label,
            float mastZ,
            float nestBaseY,
            float cwAbsX,
            float cwY,
            float cwCenterZ,
            float cwSpanZ,
            float topShroudCenterZ,
            int stepCount)
        {
            // Beveled Octagonal Walkable Crow's Nest Floor (radius <= 1.85m matching 1:1 human-scale nest!)
            AddInvisibleCollider(colRoot, "NestFloorA_" + label, new Vector3(0f, nestBaseY + 0.14f, mastZ), Vector3.zero, new Vector3(3.40f, 0.24f, 2.46f));
            AddInvisibleCollider(colRoot, "NestFloorB_" + label, new Vector3(0f, nestBaseY + 0.14f, mastZ), Vector3.zero, new Vector3(2.46f, 0.24f, 3.40f));
            AddInvisibleCollider(colRoot, "NestFloorC_" + label, new Vector3(0f, nestBaseY + 0.14f, mastZ), new Vector3(0f, 45f, 0f), new Vector3(3.40f, 0.24f, 2.46f));
            AddInvisibleCollider(colRoot, "MastUpper_" + label, new Vector3(0f, nestBaseY + 8.5f, mastZ), Vector3.zero, new Vector3(0.76f, 17.0f, 0.76f));

            // Curved 1.14m Handrail Colliders around 1.85m platform leaving wide boarding doorways
            float rNest = 1.85f;
            for (int c = 0; c < 5; c++)
            {
                float a0 = (7f + 166f * (float)c / 5f) * Mathf.Deg2Rad;
                float a1 = (7f + 166f * (float)(c + 1) / 5f) * Mathf.Deg2Rad;
                AddNestArcChordCollider(colRoot, "NestRailFwd_" + label + "_" + c, mastZ, nestBaseY, rNest, a0, a1);
            }
            for (int c = 0; c < 3; c++)
            {
                float a0 = (227f + 86f * (float)c / 3f) * Mathf.Deg2Rad;
                float a1 = (227f + 86f * (float)(c + 1) / 3f) * Mathf.Deg2Rad;
                AddNestArcChordCollider(colRoot, "NestRailAft_" + label + "_" + c, mastZ, nestBaseY, rNest, a0, a1);
            }
            float[] gateDegs = new float[] { 7f, -47f, 173f, 227f };
            for (int gi = 0; gi < gateDegs.Length; gi++)
            {
                float ga = gateDegs[gi] * Mathf.Deg2Rad;
                float gx = Mathf.Cos(ga) * (rNest + 0.16f);
                float gz = mastZ + Mathf.Sin(ga) * (rNest + 0.16f);
                AddInvisibleCollider(colRoot, "NestGrabRail_" + label + "_" + gi,
                    new Vector3(gx, nestBaseY + 0.72f, gz), Vector3.zero, new Vector3(0.16f, 1.14f, 0.16f));
            }

            // Outboard-aligned shroud parkour rungs calibrated 1:1 to Blender [CALIB] ropes so ropes stay under boots, never inside torso!
            const float rungWidthX = 0.74f;
            bool isMainMast = string.Equals(label, "Main", StringComparison.Ordinal);
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                float side = (sideIdx == 0) ? -1f : 1f;
                string sTag = (side < 0f) ? "Port" : "Stbd";
                AddInvisibleCollider(colRoot, "ShroudMount_" + label + "_" + sTag,
                    new Vector3(side * (cwAbsX - 0.42f), cwY + 0.45f, cwCenterZ),
                    Vector3.zero,
                    new Vector3(0.76f, 0.20f, cwSpanZ * 0.85f));
                int totalRungs = stepCount + 2;
                for (int k = 1; k < totalRungs; k++)
                {
                    float t = (float)k / (float)(totalRungs - 1);
                    float ropeAbsX = Mathf.Lerp(cwAbsX, 1.78f, t);
                    float ropeTopY = Mathf.Lerp(cwY, nestBaseY + 0.12f, t);
                    float sx = side * (ropeAbsX + 0.36f);
                    float sz = Mathf.Lerp(cwCenterZ, topShroudCenterZ, t);
                    float spanZ = Mathf.Lerp(cwSpanZ, 1.35f, t);
                    if (isMainMast && ropeTopY < 9.5f)
                    {
                        float fwdEdge = sz + spanZ * 0.5f;
                        if (fwdEdge > -2.50f)
                        {
                            float trim = fwdEdge - (-2.50f);
                            spanZ = Mathf.Max(1.05f, spanZ - trim);
                            sz = -2.50f - spanZ * 0.5f;
                        }
                    }
                    AddInvisibleCollider(colRoot, "ShroudStep_" + label + "_" + sTag + "_" + k,
                        new Vector3(sx, ropeTopY - 0.09f, sz), Vector3.zero, new Vector3(rungWidthX, 0.18f, spanZ));
                }
                AddInvisibleCollider(colRoot, "NestEntryBevel_" + label + "_" + sTag,
                    new Vector3(side * 1.56f, nestBaseY + 0.135f, Mathf.Lerp(mastZ, topShroudCenterZ, 0.5f)),
                    new Vector3(0f, 0f, side * 8.0f),
                    new Vector3(0.84f, 0.22f, 1.35f));
            }
        }

        private static void BuildSmoothEasedStairRamp(
            Transform colRoot,
            string prefix,
            float centerX,
            float zLow,
            float yLow,
            float zHigh,
            float yHigh,
            float width)
        {
            float dirZ = (zHigh >= zLow) ? 1f : -1f;
            float run = Mathf.Abs(zHigh - zLow);
            float rise = yHigh - yLow;
            float thickness = 0.26f;

            // 4 tangent-continuous convex top-surface slabs (~32 deg -> ~25 deg -> ~14 deg -> 0 deg flush landing)
            float z0 = zLow - dirZ * 0.14f;
            float y0 = yLow - (rise / run) * 0.14f;
            float z1 = zLow + dirZ * (run * 0.76f);
            float y1 = yLow + rise * 0.83f;
            float z2 = zLow + dirZ * (run * 0.92f);
            float y2 = yLow + rise * 0.965f;
            float z3 = zHigh;
            float y3 = yHigh;
            float z4 = zHigh + dirZ * 0.48f;
            float y4 = yHigh;

            AddTopSurfaceSlab(colRoot, prefix + "_RampMain",  centerX, z0, y0, z1, y1, width, thickness);
            AddTopSurfaceSlab(colRoot, prefix + "_RampEase1", centerX, z1, y1, z2, y2, width, thickness);
            AddTopSurfaceSlab(colRoot, prefix + "_RampEase2", centerX, z2, y2, z3, y3, width, thickness);
            AddTopSurfaceSlab(colRoot, prefix + "_RampTop",   centerX, z3, y3, z4, y4, width, thickness);
        }

        private static void AddTopSurfaceSlab(
            Transform colRoot,
            string name,
            float centerX,
            float zA,
            float yA,
            float zB,
            float yB,
            float width,
            float thickness)
        {
            float zMinPt = (zA <= zB) ? zA : zB;
            float yAtZMin = (zA <= zB) ? yA : yB;
            float zMaxPt = (zA <= zB) ? zB : zA;
            float yAtZMax = (zA <= zB) ? yB : yA;

            float dZ = Mathf.Max(0.01f, zMaxPt - zMinPt);
            float dY = yAtZMax - yAtZMin;
            float len = Mathf.Sqrt(dZ * dZ + dY * dY);
            Vector3 upNormal = new Vector3(0f, dZ / len, -dY / len);
            float pitchDeg = -Mathf.Atan2(dY, dZ) * Mathf.Rad2Deg;
            Vector3 midTop = new Vector3(centerX, 0.5f * (yA + yB), 0.5f * (zA + zB));
            Vector3 center = midTop - upNormal * (thickness * 0.5f);

            AddInvisibleCollider(colRoot, name, center, new Vector3(pitchDeg, 0f, 0f), new Vector3(width, thickness, len));
        }

        private static void AddNestArcChordCollider(Transform colRoot, string name, float mastZ, float nestBaseY, float radius, float a0, float a1)
        {
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, nestBaseY + 0.72f, mastZ + Mathf.Sin(a0) * radius);
            Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, nestBaseY + 0.72f, mastZ + Mathf.Sin(a1) * radius);
            Vector3 mid = (p0 + p1) * 0.5f;
            Vector3 d = p1 - p0;
            float len = d.magnitude;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            AddInvisibleCollider(colRoot, name, mid, new Vector3(0f, yaw, 0f), new Vector3(0.18f, 1.02f, len + 0.08f));
        }

        private static void BuildLadderInteractable(Transform parent, string name, Vector3 pos, float sideSign)
        {
            GameObject g = new GameObject(name);
            int nonSolidLayer = LayerMask.NameToLayer("piece_nonsolid");
            if (nonSolidLayer >= 0) g.layer = nonSolidLayer;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;

            BoxCollider col = g.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.55f, 0f);
            col.size = new Vector3(0.65f, 6.20f, 1.85f);
            col.isTrigger = false;

            // Land cleanly at (sideSign * 9.60, MainDeckY + 0.10, 0.0) in the open midships gateway, facing inward!
            Transform deckExit = CreateAnchor(g.transform, "DeckExit", new Vector3(-sideSign * (Mathf.Abs(pos.x) - 9.60f), MainDeckY - pos.y + 0.10f, 0.0f));
            deckExit.localEulerAngles = new Vector3(0f, sideSign > 0f ? -90f : 90f, 0f);

            Ladder ladder = g.AddComponent<Ladder>();
            ladder.m_name = "$pir_boarding_ladder";
            ladder.m_targetPos = deckExit;
            ladder.m_useDistance = 8.5f;
            ladder.m_hoverOffset = 0.25f;
        }

        public static Texture2D GetL2FlameSheetTexture(bool isBlue)
        {
            if (isBlue)
            {
                if (s_l2FlameBlueSheet == null)
                {
                    s_l2FlameBlueSheet = LoadEmbeddedTextureRaw("ZakenL2FlameBlueSheet.png", false, false);
                    if (s_l2FlameBlueSheet != null)
                    {
                        s_l2FlameBlueSheet.wrapMode = TextureWrapMode.Clamp;
                        s_l2FlameBlueSheet.filterMode = FilterMode.Bilinear;
                    }
                }
                return s_l2FlameBlueSheet;
            }
            if (s_l2FlameOrangeSheet == null)
            {
                s_l2FlameOrangeSheet = LoadEmbeddedTextureRaw("ZakenL2FlameOrangeSheet.png", false, false);
                if (s_l2FlameOrangeSheet != null)
                {
                    s_l2FlameOrangeSheet.wrapMode = TextureWrapMode.Clamp;
                    s_l2FlameOrangeSheet.filterMode = FilterMode.Bilinear;
                }
            }
            return s_l2FlameOrangeSheet;
        }

        public static Texture2D GetL2FlameHaloTexture()
        {
            if (s_l2FlameHaloTex == null)
            {
                s_l2FlameHaloTex = LoadEmbeddedTextureRaw("ZakenL2FlameHalo.png", false, false);
                if (s_l2FlameHaloTex != null)
                {
                    s_l2FlameHaloTex.wrapMode = TextureWrapMode.Clamp;
                    s_l2FlameHaloTex.filterMode = FilterMode.Bilinear;
                }
            }
            return s_l2FlameHaloTex;
        }

        private static Texture2D BuildCandleBarrelEmissionTexture(bool isBlue)
        {
            if (isBlue && s_candleBarrelBlueEmit != null) return s_candleBarrelBlueEmit;
            if (!isBlue && s_candleBarrelOrangeEmit != null) return s_candleBarrelOrangeEmit;

            if (s_zakenCandleBarrelAlbedo == null)
            {
                GetPBRMaterial("Mat_ZakenCandleBarrel");
            }
            if (s_zakenCandleBarrelAlbedo == null) return null;

            int w = s_zakenCandleBarrelAlbedo.width;
            int h = s_zakenCandleBarrelAlbedo.height;
            Color32[] src = s_zakenCandleBarrelAlbedo.GetPixels32();
            Color32[] dst = new Color32[src.Length];
            Color lightCol = isBlue
                ? new Color(0.14f, 0.52f, 1.05f, 1f)
                : new Color(1.05f, 0.52f, 0.09f, 1f);

            int halfW = w / 2;
            int halfH = h / 2;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float weight;
                    if (x < halfW && y >= halfH)
                    {
                        // t02: wax candle cylinder (brightest near wick)
                        weight = 0.46f + 0.18f * Mathf.Clamp01((y - 272f) / 140f);
                    }
                    else if (x >= halfW && y >= halfH)
                    {
                        // t03: draped tallow cover centered at (384, 384)
                        float dx = (x - 384f) / 112f;
                        float dy = (y - 384f) / 112f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float falloff = Mathf.Clamp01(1f - r * 0.78f);
                        weight = 0.14f + 0.30f * falloff * falloff;
                    }
                    else if (x >= halfW && y < halfH)
                    {
                        // t01: top barrel lid centered at (384, 128)
                        float dx = (x - 384f) / 112f;
                        float dy = (y - 128f) / 112f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float falloff = Mathf.Clamp01(1f - r * 0.80f);
                        weight = 0.12f + 0.22f * falloff;
                    }
                    else
                    {
                        // t00: oak barrel staves (y=16 bottom -> y=240 top)
                        float hFrac = Mathf.Clamp01((y - 16f) / 224f);
                        weight = 0.04f + 0.20f * hFrac * hFrac;
                    }

                    weight *= 0.78f;

                    int idx = y * w + x;
                    Color32 sc = src[idx];
                    float er = (sc.r / 255f) * lightCol.r * weight;
                    float eg = (sc.g / 255f) * lightCol.g * weight;
                    float eb = (sc.b / 255f) * lightCol.b * weight;
                    dst[idx] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(er * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(eg * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(eb * 255f), 0, 255),
                        255);
                }
            }

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.name = isBlue ? "ZakenCandleBarrelEmit_Blue" : "ZakenCandleBarrelEmit_Orange";
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(dst);
            tex.Apply(false, false);

            if (isBlue) s_candleBarrelBlueEmit = tex;
            else s_candleBarrelOrangeEmit = tex;
            return tex;
        }

        public static Material GetCandleBarrelMeshMaterial(int mode)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            if (mode == 0) return GetPBRMaterial("Mat_ZakenCandleBarrel");

            bool isBlue = (mode == 1);
            string key = isBlue ? "Mat_ZakenCandleBarrel_Blue" : "Mat_ZakenCandleBarrel_Orange";
            Material cached;
            if (s_matCache.TryGetValue(key, out cached) && cached != null) return cached;

            Material baseMat = GetPBRMaterial("Mat_ZakenCandleBarrel");
            if (baseMat == null) return null;

            Material m = new Material(baseMat);
            m.name = key;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Color tint = isBlue
                ? new Color(0.58f, 0.78f, 1.12f, 1f)
                : new Color(1.12f, 0.78f, 0.52f, 1f);
            m.color = tint;
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 1f);
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.38f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 2450;

            Texture2D emTex = BuildCandleBarrelEmissionTexture(isBlue);
            if (emTex != null && m.HasProperty("_EmissionMap"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", emTex);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.white);
            }
            s_matCache[key] = m;
            return m;
        }

        private static Material CreateUnlitCandleVfxMaterial(string key, Texture2D tex, Color tint, bool additive, int renderQueue)
        {
            Shader sh = Shader.Find("UI/Default");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = ResolveSurfaceShader();
            if (sh == null) return null;

            Material mat = new Material(sh);
            mat.name = key;
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Texture2D useTex = (tex != null) ? tex : Texture2D.whiteTexture;
            mat.mainTexture = useTex;
            mat.color = tint;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", useTex);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            if (mat.HasProperty("_TextureSampleAdd")) mat.SetVector("_TextureSampleAdd", Vector4.zero);
            if (mat.HasProperty("_ColorMask")) mat.SetFloat("_ColorMask", 15f);
            if (mat.HasProperty("_StencilComp")) mat.SetFloat("_StencilComp", 8f);
            if (mat.HasProperty("unity_GUIZTestMode")) mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);

            // Only touch Standard/Creature surface properties if fallback surface shader was used; never enable stripped keywords on UI/Default!
            string sname = sh.name ?? "";
            if (sname.IndexOf("UI/", StringComparison.OrdinalIgnoreCase) < 0 &&
                sname.IndexOf("Sprites/", StringComparison.OrdinalIgnoreCase) < 0)
            {
                Color blackAlpha = new Color(0f, 0f, 0f, tint.a);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", blackAlpha);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0f);
                if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", useTex);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(tint.r, tint.g, tint.b, 1f));
            }

            mat.renderQueue = renderQueue;
            return mat;
        }

        public static Material GetL2FlameSheetMaterial(bool isBlue)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            string key = isBlue ? "Mat_L2CandleSheet_Blue" : "Mat_L2CandleSheet_Orange";
            Material cached;
            if (s_matCache.TryGetValue(key, out cached) && cached != null) return cached;

            Material mat = CreateUnlitCandleVfxMaterial(key, GetL2FlameSheetTexture(isBlue), new Color(1.0f, 1.0f, 1.0f, 0.98f), false, 3210);
            if (mat != null) s_matCache[key] = mat;
            return mat;
        }

        public static Material GetL2FlameVolumeMaterial(bool isBlue)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            string key = isBlue ? "Mat_L2CandleVol_Blue" : "Mat_L2CandleVol_Orange";
            Material cached;
            if (s_matCache.TryGetValue(key, out cached) && cached != null) return cached;

            // Premultiplied alpha-blended UI/Default so overlapping fins/wisps add 3D volume without summing RGB above 1.0 to white!
            Material mat = CreateUnlitCandleVfxMaterial(key, GetL2FlameSheetTexture(isBlue), new Color(1.0f, 1.0f, 1.0f, 0.50f), false, 3215);
            if (mat != null) s_matCache[key] = mat;
            return mat;
        }

        public static Material GetL2FlameHaloMaterial(bool isBlue)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            string key = isBlue ? "Mat_L2CandleHalo_Blue" : "Mat_L2CandleHalo_Orange";
            Material cached;
            if (s_matCache.TryGetValue(key, out cached) && cached != null) return cached;

            Color tint = isBlue
                ? new Color(0.07f, 0.34f, 0.82f, 0.16f)
                : new Color(0.84f, 0.40f, 0.06f, 0.14f);
            // Soft aura strictly BEHIND flame core (renderQueue 3195 < 3210)
            Material mat = CreateUnlitCandleVfxMaterial(key, GetL2FlameHaloTexture(), tint, true, 3195);
            if (mat != null) s_matCache[key] = mat;
            return mat;
        }

        private static Mesh CreateCenteredQuadMesh(float width, float height)
        {
            float hw = width * 0.5f;
            float hh = height * 0.5f;
            Vector3[] verts = new Vector3[]
            {
                new Vector3(-hw, -hh, 0f), new Vector3( hw, -hh, 0f), new Vector3( hw,  hh, 0f), new Vector3(-hw,  hh, 0f),
                new Vector3(-hw, -hh, 0f), new Vector3( hw, -hh, 0f), new Vector3( hw,  hh, 0f), new Vector3(-hw,  hh, 0f)
            };
            Vector3[] norms = new Vector3[]
            {
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward
            };
            Vector2[] uvs = new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            Vector2[] uv2 = new Vector2[8];
            Color32[] cols = new Color32[8];
            Color32 wht = new Color32(255, 255, 255, 255);
            for (int v = 0; v < 8; v++) cols[v] = wht;
            int[] tris = new int[]
            {
                0, 2, 1, 0, 3, 2,
                4, 5, 6, 4, 6, 7
            };
            Mesh m = new Mesh();
            m.name = "CandleHaloCenteredQuad";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.uv2 = uv2;
            m.colors32 = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateVerticalFlameQuadMesh(float width, float height)
        {
            float hw = width * 0.5f;
            Vector3[] verts = new Vector3[]
            {
                new Vector3(-hw, 0f,     0f), new Vector3( hw, 0f,     0f), new Vector3( hw, height, 0f), new Vector3(-hw, height, 0f),
                new Vector3(-hw, 0f,     0f), new Vector3( hw, 0f,     0f), new Vector3( hw, height, 0f), new Vector3(-hw, height, 0f)
            };
            Vector3[] norms = new Vector3[]
            {
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward
            };
            Vector2[] uvs = new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            Vector2[] uv2 = new Vector2[8];
            Color32[] cols = new Color32[8];
            Color32 wht = new Color32(255, 255, 255, 255);
            for (int v = 0; v < 8; v++) cols[v] = wht;
            int[] tris = new int[]
            {
                0, 2, 1, 0, 3, 2,
                4, 5, 6, 4, 6, 7
            };
            Mesh m = new Mesh();
            m.name = "CandleFlameCrossQuad";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.uv2 = uv2;
            m.colors32 = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static void BuildZakenCandleBarrels(Transform visualRoot, NaglfarShipController ctrl)
        {
            int nonSolidLayer = LayerMask.NameToLayer("piece_nonsolid");
            Mesh needleQuad = CreateVerticalFlameQuadMesh(0.125f, 0.225f);
            Mesh volQuad = CreateVerticalFlameQuadMesh(0.105f, 0.205f);
            Mesh haloQuadMesh = CreateCenteredQuadMesh(0.42f, 0.42f);
            Material matBlueSheet = GetL2FlameSheetMaterial(true);
            Material matBlueVol = GetL2FlameVolumeMaterial(true);
            Material matBlueHalo = GetL2FlameHaloMaterial(true);

            Gradient haloGrad = new Gradient();
            haloGrad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.55f, 0.30f),
                    new GradientAlphaKey(0.45f, 0.72f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });

            Gradient volGrad = new Gradient();
            volGrad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.65f, 0.25f),
                    new GradientAlphaKey(0.50f, 0.68f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });

            ZakenCandleBarrel[] arr = new ZakenCandleBarrel[CandleBarrelPositions.Length];
            for (int i = 0; i < CandleBarrelPositions.Length; i++)
            {
                GameObject g = new GameObject("CandleBarrel_" + i);
                if (nonSolidLayer >= 0) g.layer = nonSolidLayer;
                g.transform.SetParent(visualRoot, false);
                g.transform.localPosition = CandleBarrelPositions[i];
                g.transform.localRotation = Quaternion.identity;
                g.transform.localScale = Vector3.one * CandleBarrelWorldScale;

                // Generous non-solid [E] interaction trigger box (solid body collision lives on PhysicsColliders/CandleBarrelCol_i)
                BoxCollider col = g.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.62f, 0f);
                col.size = new Vector3(0.86f, 1.24f, 0.86f);
                col.isTrigger = false;

                GameObject meshHolder = new GameObject("BarrelMesh");
                meshHolder.transform.SetParent(g.transform, false);
                meshHolder.transform.localPosition = Vector3.zero;
                meshHolder.transform.localEulerAngles = new Vector3(0f, (i * 53f) % 360f, 0f);
                LoadEmbeddedMeshIntoRoot(meshHolder.transform, ResCandleBarrel);
                MeshRenderer barrelMr = meshHolder.GetComponentInChildren<MeshRenderer>(true);

                GameObject flameRoot = new GameObject("FlameRoot");
                flameRoot.transform.SetParent(g.transform, false);
                flameRoot.transform.localPosition = new Vector3(0f, 1.098f, 0f);

                MeshRenderer outerA = null;
                MeshRenderer volB = null;
                MeshRenderer volC = null;
                MeshRenderer haloQuad = null;
                ParticleSystem haloPs = null;
                ParticleSystem volPs = null;
                Light lt = null;

                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    // Static camera-facing halo billboard behind the flame core (renders at queue 3195 before flame core 3210)
                    GameObject hqGo = new GameObject("FlameHaloQuad");
                    hqGo.transform.SetParent(flameRoot.transform, false);
                    hqGo.transform.localPosition = new Vector3(0f, 0.135f, 0f);
                    hqGo.AddComponent<MeshFilter>().sharedMesh = haloQuadMesh;
                    haloQuad = hqGo.AddComponent<MeshRenderer>();
                    haloQuad.sharedMaterial = matBlueHalo;
                    haloQuad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    haloQuad.receiveShadows = false;

                    // Primary camera-facing laminar candle flame (alpha-blend prevents center blow-out)
                    GameObject oaGo = new GameObject("FlameOuterA");
                    oaGo.transform.SetParent(flameRoot.transform, false);
                    oaGo.AddComponent<MeshFilter>().sharedMesh = needleQuad;
                    outerA = oaGo.AddComponent<MeshRenderer>();
                    outerA.sharedMaterial = matBlueSheet;
                    outerA.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    outerA.receiveShadows = false;

                    // Soft low-opacity additive volumetric side fins (+58 / -58 deg) for 3D roundness from elevated views
                    GameObject vbGo = new GameObject("FlameVolumeB");
                    vbGo.transform.SetParent(flameRoot.transform, false);
                    vbGo.transform.localEulerAngles = new Vector3(0f, 58f, 0f);
                    vbGo.AddComponent<MeshFilter>().sharedMesh = volQuad;
                    volB = vbGo.AddComponent<MeshRenderer>();
                    volB.sharedMaterial = matBlueVol;
                    volB.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    volB.receiveShadows = false;

                    GameObject vcGo = new GameObject("FlameVolumeC");
                    vcGo.transform.SetParent(flameRoot.transform, false);
                    vcGo.transform.localEulerAngles = new Vector3(0f, -58f, 0f);
                    vcGo.AddComponent<MeshFilter>().sharedMesh = volQuad;
                    volC = vcGo.AddComponent<MeshRenderer>();
                    volC.sharedMaterial = matBlueVol;
                    volC.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    volC.receiveShadows = false;

                    // Rising billboard volumetric wisps adding subtle 3D body without widening the candle flame silhouette
                    GameObject vpGo = new GameObject("CandleVolumeParticles");
                    vpGo.transform.SetParent(flameRoot.transform, false);
                    vpGo.transform.localPosition = new Vector3(0f, 0.09f, 0f);
                    volPs = vpGo.AddComponent<ParticleSystem>();
                    ParticleSystem.MainModule vMain = volPs.main;
                    vMain.loop = true;
                    vMain.playOnAwake = true;
                    vMain.simulationSpace = ParticleSystemSimulationSpace.Local;
                    vMain.startLifetime = 0.52f;
                    vMain.startSpeed = 0.055f;
                    vMain.startSize = 0.145f;
                    vMain.maxParticles = 4;
                    vMain.startColor = Color.white;
                    ParticleSystem.EmissionModule vEm = volPs.emission;
                    vEm.rateOverTime = 5.5f;
                    ParticleSystem.ShapeModule vSh = volPs.shape;
                    vSh.shapeType = ParticleSystemShapeType.Cone;
                    vSh.radius = 0.008f;
                    vSh.angle = 6f;
                    ParticleSystem.TextureSheetAnimationModule vTsa = volPs.textureSheetAnimation;
                    vTsa.enabled = true;
                    vTsa.numTilesX = 4;
                    vTsa.numTilesY = 1;
                    vTsa.animation = ParticleSystemAnimationType.WholeSheet;
                    vTsa.cycleCount = 1;
                    ParticleSystem.ColorOverLifetimeModule vCol = volPs.colorOverLifetime;
                    vCol.enabled = true;
                    vCol.color = new ParticleSystem.MinMaxGradient(volGrad);
                    ParticleSystemRenderer vPsr = vpGo.GetComponent<ParticleSystemRenderer>();
                    if (vPsr != null)
                    {
                        vPsr.renderMode = ParticleSystemRenderMode.Billboard;
                        vPsr.sharedMaterial = matBlueVol;
                        vPsr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        vPsr.receiveShadows = false;
                    }

                    // Soft velvety atmospheric aura halo matching L2 Photos 1 & 2
                    GameObject hpGo = new GameObject("CandleHaloParticles");
                    hpGo.transform.SetParent(flameRoot.transform, false);
                    hpGo.transform.localPosition = new Vector3(0f, 0.135f, 0f);
                    haloPs = hpGo.AddComponent<ParticleSystem>();
                    ParticleSystem.MainModule hMain = haloPs.main;
                    hMain.loop = true;
                    hMain.playOnAwake = true;
                    hMain.simulationSpace = ParticleSystemSimulationSpace.Local;
                    hMain.startLifetime = 1.35f;
                    hMain.startSpeed = 0.03f;
                    hMain.startSize = 0.42f;
                    hMain.maxParticles = 2;
                    hMain.startColor = Color.white;
                    ParticleSystem.EmissionModule hEm = haloPs.emission;
                    hEm.rateOverTime = 1.4f;
                    ParticleSystem.ShapeModule hSh = haloPs.shape;
                    hSh.shapeType = ParticleSystemShapeType.Cone;
                    hSh.radius = 0.01f;
                    hSh.angle = 8f;
                    ParticleSystem.ColorOverLifetimeModule hCol = haloPs.colorOverLifetime;
                    hCol.enabled = true;
                    hCol.color = new ParticleSystem.MinMaxGradient(haloGrad);
                    ParticleSystemRenderer hPsr = hpGo.GetComponent<ParticleSystemRenderer>();
                    if (hPsr != null)
                    {
                        hPsr.renderMode = ParticleSystemRenderMode.Billboard;
                        hPsr.sharedMaterial = matBlueHalo;
                        hPsr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        hPsr.receiveShadows = false;
                    }

                    // Close-range wick light illuminating the pale wax stub & barrel top
                    GameObject lgo = new GameObject("CandlePointLight");
                    lgo.transform.SetParent(flameRoot.transform, false);
                    lgo.transform.localPosition = new Vector3(0f, 0.095f, 0f);
                    lt = lgo.AddComponent<Light>();
                    lt.type = LightType.Point;
                    lt.renderMode = LightRenderMode.ForcePixel;
                    lt.shadows = LightShadows.None;
                    lt.color = new Color(0.08f, 0.42f, 1.00f, 1f);
                    lt.range = 3.8f;
                    lt.intensity = 0f;
                    lt.enabled = false;
                }

                flameRoot.SetActive(false);

                ZakenCandleBarrel comp = g.AddComponent<ZakenCandleBarrel>();
                comp.Ship = ctrl;
                comp.BarrelIndex = i;
                comp.BarrelMeshRenderer = barrelMr;
                comp.FlameRoot = flameRoot;
                comp.OuterFlameA = outerA;
                comp.OuterFlameB = volB;
                comp.OuterFlameC = volC;
                comp.HaloQuad = haloQuad;
                comp.HaloParticles = haloPs;
                comp.VolumeParticles = volPs;
                comp.PointLight = lt;
                arr[i] = comp;
            }
            ctrl.CandleBarrels = arr;
        }

        private static void BuildSupplyBarrels(Transform visualRoot, GameObject root, NaglfarShipController ctrl)
        {
            ZNetView rootNview = root.GetComponent<ZNetView>();
            NaglfarSupplyBarrel[] arr = new NaglfarSupplyBarrel[SupplyBarrelPositions.Length];
            for (int i = 0; i < SupplyBarrelPositions.Length; i++)
            {
                GameObject g = new GameObject("SupplyBarrel_" + i);
                g.transform.SetParent(visualRoot, false);
                g.transform.localPosition = SupplyBarrelPositions[i];
                g.transform.localEulerAngles = new Vector3(0f, (i * 47f) % 360f, 0f);
                g.transform.localScale = Vector3.one;

                LoadEmbeddedMeshIntoRoot(g.transform, ResSupplyBarrel);

                BoxCollider bc = g.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.44f, 0f);
                bc.size = new Vector3(0.74f, 0.88f, 0.74f);
                bc.isTrigger = false;

                NaglfarSupplyBarrel sbar = g.AddComponent<NaglfarSupplyBarrel>();
                sbar.SlotIndex = i;
                sbar.Ship = ctrl;
                sbar.EnsureKeyHash();

                Container cont = g.AddComponent<Container>();
                cont.m_name = "$pir_supply_barrel";
                cont.m_width = 4;
                cont.m_height = 2;
                cont.m_privacy = Container.PrivacySetting.Public;
                cont.m_autoDestroyEmpty = false;
                cont.m_checkGuardStone = false;
                cont.m_rootObjectOverride = rootNview;
                sbar.BarrelContainer = cont;
                arr[i] = sbar;
            }
            ctrl.SupplyBarrels = arr;
        }

        private static void AddSubtleLight(Transform parent, string name, Vector3 localPos, float range, float intensity)
        {
            AddDeckFillLight(parent, name, localPos, new Color(0.58f, 0.98f, 0.80f, 1f), range, intensity);
        }

        private static void AddDeckFillLight(Transform parent, string name, Vector3 localPos, Color col, float range, float intensity)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            Light lt = g.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.shadows = LightShadows.None;
            lt.color = col;
            lt.range = range * ShipScale;
            lt.intensity = intensity;
        }

        private static void AddInvisibleCollider(Transform parent, string name, Vector3 pos, Vector3 euler, Vector3 size)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localEulerAngles = euler;
            BoxCollider bc = g.AddComponent<BoxCollider>();
            bc.size = size;
            bc.center = Vector3.zero;
            if (!IsWalkableFloorColliderName(name))
            {
                bc.sharedMaterial = GetWallGlideMaterial();
            }
        }

        private static void AddTumblehomeHullSegment(
            Transform parent,
            string name,
            float zCenter,
            float zLen,
            float yawDeg,
            float sideSign,
            float xInnerTop,
            float yTop,
            float xOuterBot,
            float yBot,
            float wallThickness)
        {
            float dx = sideSign * (xInnerTop - xOuterBot);
            float dy = yTop - yBot;
            float segLen = Mathf.Sqrt(dx * dx + dy * dy);
            float rollDeg = Mathf.Atan2(-dx, dy) * Mathf.Rad2Deg;
            Vector3 midOuter = new Vector3(sideSign * 0.5f * (xInnerTop + xOuterBot), 0.5f * (yTop + yBot), zCenter);
            Quaternion rot = Quaternion.Euler(0f, yawDeg, rollDeg);
            Vector3 center = midOuter + rot * new Vector3(-sideSign * (wallThickness * 0.5f), 0f, 0f);
            AddInvisibleCollider(parent, name, center, new Vector3(0f, yawDeg, rollDeg), new Vector3(wallThickness, segLen, zLen));
        }

        private static void AddInvisibleCapsuleCollider(Transform parent, string name, Vector3 pos, float radius, float height)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            CapsuleCollider cc = g.AddComponent<CapsuleCollider>();
            cc.radius = radius;
            cc.height = height;
            cc.direction = 1;
            cc.center = Vector3.zero;
            cc.sharedMaterial = GetWallGlideMaterial();
        }

        // ====================================================================
        // ADMIRAL MORGRIM REGALIA & FLOATING CAPTAIN'S CHEST
        // ====================================================================
        public static void AttachAdmiralOutfit(GameObject bossRoot)
        {
            if (bossRoot == null) return;
            if (bossRoot.transform.Find("MorgrimOutfitAttached") != null) return;

            GameObject marker = new GameObject("MorgrimOutfitAttached");
            marker.transform.SetParent(bossRoot.transform, false);

            float rootScale = Mathf.Clamp(bossRoot.transform.lossyScale.y, 0.5f, 2.5f);
            VisEquipment ve = bossRoot.GetComponent<VisEquipment>();

            // Valheim FBX Armature bones carry 100x centimeter scaling (lossyScale ~145 on a 1.45x boss)!
            // Configure hat & lantern in world space BEFORE SetParent(bone, true) and clamp lossyScale afterwards.
            Transform head = (ve != null && ve.m_helmet != null) ? ve.m_helmet : FindBoneRecursive(bossRoot.transform, "Head");
            if (head != null)
            {
                Transform hat = new GameObject("AdmiralTricorn").transform;
                hat.position = head.position + bossRoot.transform.up * (0.16f * rootScale);
                hat.rotation = Quaternion.LookRotation(bossRoot.transform.forward, bossRoot.transform.up);
                hat.localScale = Vector3.one * rootScale;
                LoadEmbeddedMeshIntoRoot(hat, ResTricorn);
                hat.SetParent(head, true);
                if (hat.lossyScale.x > 3.0f)
                {
                    hat.localScale *= (rootScale / hat.lossyScale.x);
                }
            }

            Transform handL = (ve != null && ve.m_leftHand != null) ? ve.m_leftHand : FindBoneRecursive(bossRoot.transform, "LeftHand");
            if (handL != null)
            {
                Transform lantern = new GameObject("SoulLantern").transform;
                lantern.position = handL.position - bossRoot.transform.up * (0.22f * rootScale);
                lantern.rotation = Quaternion.LookRotation(bossRoot.transform.forward, bossRoot.transform.up);
                lantern.localScale = Vector3.one * rootScale;
                LoadEmbeddedMeshIntoRoot(lantern, ResLantern);
                AddSubtleLight(lantern, "LanternGlow", Vector3.zero, 4.0f, 0.45f);
                lantern.SetParent(handL, true);
                if (lantern.lossyScale.x > 3.0f)
                {
                    lantern.localScale *= (rootScale / lantern.lossyScale.x);
                }
            }
        }

        public static void BuildCaptainChestVisual(GameObject root)
        {
            LoadEmbeddedMeshIntoRoot(root.transform, ResChest);

            // Compact rune diamond & soft glow sized cleanly below the Admiral's Cabin ceiling beams
            Material matMark = CreateGhostGlowMaterial(new Color(0.24f, 0.85f, 0.72f, 0.48f), null);
            CreateBox(root.transform, "ChestRuneMarker", new Vector3(0f, 1.32f, 0f), new Vector3(45f, 45f, 0f), new Vector3(0.24f, 0.24f, 0.24f), matMark, false);
            AddSubtleLight(root.transform, "ChestSoftGlow", new Vector3(0f, 1.15f, 0f), 4.5f, 0.38f);
        }

        public static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material mat, bool solidCollider)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = CreateScaledBoxMesh(scale);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;

            if (solidCollider)
            {
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.size = scale;
                bc.center = Vector3.zero;
            }
            return go;
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 localPos)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            return g.transform;
        }

        private static Transform FindBoneRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, targetName, StringComparison.OrdinalIgnoreCase)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindBoneRecursive(root.GetChild(i), targetName);
                if (f != null) return f;
            }
            return null;
        }

        private static Mesh CreateScaledBoxMesh(Vector3 size)
        {
            float hx = size.x * 0.5f;
            float hy = size.y * 0.5f;
            float hz = size.z * 0.5f;

            Vector3[] verts = new Vector3[]
            {
                new Vector3(-hx,-hy, hz), new Vector3( hx,-hy, hz), new Vector3( hx, hy, hz), new Vector3(-hx, hy, hz),
                new Vector3( hx,-hy,-hz), new Vector3(-hx,-hy,-hz), new Vector3(-hx, hy,-hz), new Vector3( hx, hy,-hz),
                new Vector3(-hx,-hy,-hz), new Vector3(-hx,-hy, hz), new Vector3(-hx, hy, hz), new Vector3(-hx, hy,-hz),
                new Vector3( hx,-hy, hz), new Vector3( hx,-hy,-hz), new Vector3( hx, hy,-hz), new Vector3( hx, hy, hz),
                new Vector3(-hx, hy, hz), new Vector3( hx, hy, hz), new Vector3( hx, hy,-hz), new Vector3(-hx, hy,-hz),
                new Vector3(-hx,-hy,-hz), new Vector3( hx,-hy,-hz), new Vector3( hx,-hy, hz), new Vector3(-hx,-hy, hz)
            };

            Vector2[] uvs = new Vector2[24];
            Vector2[] uv2 = new Vector2[24];
            Color32[] cols = new Color32[24];
            Color32 blk = new Color32(0, 0, 0, 255);
            for (int v = 0; v < 24; v++) cols[v] = blk;
            for (int f = 0; f < 6; f++)
            {
                int b = f * 4;
                uvs[b + 0] = new Vector2(0f, 0f);
                uvs[b + 1] = new Vector2(1f, 0f);
                uvs[b + 2] = new Vector2(1f, 1f);
                uvs[b + 3] = new Vector2(0f, 1f);
            }

            int[] tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                int vi = f * 4;
                int ti = f * 6;
                tris[ti + 0] = vi + 0; tris[ti + 1] = vi + 2; tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi + 0; tris[ti + 4] = vi + 3; tris[ti + 5] = vi + 2;
            }

            Mesh m = new Mesh();
            m.vertices = verts;
            m.uv = uvs;
            m.uv2 = uv2;
            m.colors32 = cols;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }
    }
}
