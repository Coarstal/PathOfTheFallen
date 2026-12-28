using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.Pirates
{
    public enum CorsairActionId
    {
        None = 0,
        FencingCombo = 1,
        FencingLunge = 2,
        EvasiveBackstep = 3,
        HookSweep = 4,
        CrossbowAim = 5,
        CrossbowFire = 6,
        CrossbowReload = 7,
        CannoneerMelee = 8,
        AnchorSlam = 9,
        AnchorCleave = 10,
        ParryStance = 11,
        ParryRiposte = 12,
        WraithCrescentCast = 14,
        WraithHarpoonBarrage = 15,
        WraithGeyserCast = 16,
        ZakenCrossWave = 17,
        ZakenVampiricSpin = 18,
        ZakenShadowTeleport = 19,
        ZakenVampiricAbsorb = 20,
        ZakenAwakeningTaunt = 21,
        CrewBasicSlash = 22
    }

    /// <summary>
    /// Prewarmed zero-GC pool for:
    /// 1. Balanced 21.5 m/s Naval Crossbow Sea-Harpoon bolts (NO OP hitscan muskets, NO synchronized firing squads!).
    /// 2. Steel Parry sparks & guard glint.
    /// 3. Phase-2 Flying Spirit Morgrim projectiles: Spectral Sabre Crescents, 4-Harpoon Abyssal Fans, and 1.8s Boiling Water Soul-Geysers!
    /// </summary>
    public static class CorsairProjectileAndVfxPool
    {
        private struct HarpoonBoltSlot
        {
            public bool Active;
            public GameObject Root;
            public Vector3 Pos;
            public Vector3 Vel;
            public float Life;
            public float Damage;
            public Character Shooter;
        }

        private struct WraithCrescentSlot
        {
            public bool Active;
            public GameObject Root;
            public TrailRenderer[] Trails;
            public ParticleSystem WakePs;
            public Light GlowLight;
            public Vector3 Pos;
            public Vector3 Vel;
            public float Life;
            public float Damage;
            public Character Caster;
        }

        private struct AbyssalHarpoonSlot
        {
            public bool Active;
            public bool Launched;
            public GameObject Root;
            public Transform SigilQuad;
            public TrailRenderer TipTrail;
            public ParticleSystem MotePs;
            public Transform HoverOwner;
            public Vector3 HoverOffsetLocal;
            public float LaunchDelay;
            public Vector3 Pos;
            public Vector3 Vel;
            public float Life;
            public float Damage;
            public Character Caster;
        }

        private struct SoulGeyserSlot
        {
            public bool Active;
            public bool Erupted;
            public GameObject RingRoot;
            public Transform OuterSeal;
            public Transform InnerSeal;
            public ParticleSystem ChargeSwirlPs;
            public ParticleSystem EruptPlumePs;
            public Transform VortexSpire;
            public Material SpireMat;
            public Light GlowLight;
            public Transform TargetDeckRoot;
            public Vector3 LocalPos;
            public Vector3 WorldPos;
            public float Timer;
            public float Damage;
            public Character Caster;
        }

        private struct TimedVisualBurst
        {
            public bool Active;
            public GameObject Root;
            public ParticleSystem BurstPs;
            public float Timer;
            public float Duration;
        }

        private struct ShockwaveRingSlot
        {
            public bool Active;
            public GameObject Root;
            public Material RingMat;
            public Transform FollowRoot;
            public Vector3 WorldPos;
            public float Timer;
            public float Duration;
            public float StartDiameter;
            public float EndDiameter;
        }

        private struct ValeDarkBoltSlot
        {
            public bool Active;
            public bool IsMagma;
            public GameObject Root;
            public Transform SkullCore;
            public Transform InnerOrb;
            public Transform VortexOuter;
            public Transform VortexInner;
            public Transform RearCorona;
            public Transform CorkscrewSpinner;
            public MeshRenderer SkullRend;
            public MeshRenderer OrbRend;
            public MeshRenderer VortexOuterRend;
            public MeshRenderer VortexInnerRend;
            public MeshRenderer CoronaRend;
            public TrailRenderer[] HelixTrails;
            public ParticleSystem ShadowSmokePs;
            public ParticleSystem EmberWakePs;
            public Light GlowLight;
            public Vector3 Pos;
            public Vector3 Vel;
            public float Life;
            public float Age;
            public float Damage;
            public Character Caster;
        }

        private const int MaxHarpoonBolts = 10;
        private const int MaxWraithCrescents = 12;
        private const int MaxValeDarkBolts = 10;
        private const int MaxAbyssalHarpoons = 12;
        private const int MaxSoulGeysers = 4;
        private const int MaxVisualBursts = 20;
        private const int MaxPulseRings = 4;
        public const short PirateNoShakeHitVariant = 948;
        public const short ZakenLightHitVariant = 949;
        public const short ZakenHeavyGuardCrushVariant = 950;
        private static readonly Dictionary<int, float> s_lastCrescentHitTimeByPlayer = new Dictionary<int, float>(8);

        private static HarpoonBoltSlot[] s_bolts;
        private static int s_boltCursor;

        private static WraithCrescentSlot[] s_crescents;
        private static int s_crescentCursor;

        private static ValeDarkBoltSlot[] s_valeBolts;
        private static int s_valeBoltCursor;

        private static AbyssalHarpoonSlot[] s_harpoons;
        private static int s_harpoonCursor;

        private static SoulGeyserSlot[] s_geysers;
        private static int s_geyserCursor;

        private static TimedVisualBurst[] s_bursts;
        private static int s_burstCursor;

        private static ShockwaveRingSlot[] s_pulseRings;
        private static int s_pulseRingCursor;

        private static bool s_poolsBuilt;

        private static Texture2D s_texRadialGlow;
        private static Texture2D s_texRibbonTrail;
        private static Texture2D s_texArcaneSigil;
        private static Texture2D s_texShockwaveRing;
        private static Texture2D s_texSoftCloud;
        private static Texture2D s_texValeFlameAbyss;
        private static Texture2D s_texValeFlameMagma;
        private static Texture2D s_texValeCoronaAbyss;
        private static Texture2D s_texValeCoronaMagma;
        private static Texture2D s_texValeShadowSmoke;
        private static Mesh s_meshCrescentCore;
        private static Mesh s_meshCrescentAura;
        private static Mesh s_meshFlatHorizQuad;
        private static Mesh s_meshFlatVertQuad;
        private static Mesh s_meshVortexSpire;
        private static Mesh s_meshValeSkullSpike;
        private static Mesh s_meshValeSoulOrb;
        private static Mesh s_meshValeVortexOuter;
        private static Mesh s_meshValeVortexInner;
        private static Mesh s_meshValeCoronaQuad;

        private static Material s_matValeSkullAbyss;
        private static Material s_matValeSkullMagma;
        private static Material s_matValeOrbAbyss;
        private static Material s_matValeOrbMagma;
        private static Material s_matValeVortexOuterAbyss;
        private static Material s_matValeVortexOuterMagma;
        private static Material s_matValeVortexInnerAbyss;
        private static Material s_matValeVortexInnerMagma;
        private static Material s_matValeCoronaAbyss;
        private static Material s_matValeCoronaMagma;
        private static Material s_matValeTrailAbyss;
        private static Material s_matValeTrailMagma;
        private static Material s_matValeSmoke;
        private static Material s_matValeEmberAbyss;
        private static Material s_matValeEmberMagma;
        private static Gradient s_gradValeAbyss;
        private static Gradient s_gradValeMagma;
        private static Gradient s_gradValeSmoke;

        private struct ParriedStaggerEntry
        {
            public Character Victim;
            public float Remaining;
        }
        private static readonly List<ParriedStaggerEntry> s_parriedStaggers = new List<ParriedStaggerEntry>(4);
        private static readonly FieldInfo s_staggerTimerField = AccessTools.Field(typeof(Character), "m_staggerTimer");

        // ====================================================================
        // UNITY-6-SAFE UNLIT VFX MATERIALS, VALE MASTER 3D DARK-MAGIC ASSETS
        // ====================================================================
        private static Material CreateSafeUnlitVfxMaterial(Texture2D tex, Color tint, int renderQueue)
        {
            Shader sh = Shader.Find("UI/Default");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = NaglfarGalleonBuilder.ResolveSurfaceShader();
            if (sh == null) return null;

            Material mat = new Material(sh);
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

            string sname = sh.name ?? "";
            if (sname.IndexOf("UI/", StringComparison.OrdinalIgnoreCase) < 0 &&
                sname.IndexOf("Sprites/", StringComparison.OrdinalIgnoreCase) < 0)
            {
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

        private static Material CreateLitObsidianEmissiveMaterial(Color baseAlbedo, Color emissionCol, float gloss)
        {
            Shader sh = NaglfarGalleonBuilder.ResolveSurfaceShader();
            if (sh == null) return CreateSafeUnlitVfxMaterial(Texture2D.whiteTexture, emissionCol, 3208);

            Material mat = new Material(sh);
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            mat.mainTexture = Texture2D.whiteTexture;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", Texture2D.whiteTexture);
            mat.color = baseAlbedo;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseAlbedo);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.52f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", gloss);
            if (mat.HasProperty("_AddSnow")) mat.SetFloat("_AddSnow", 0f);
            if (mat.HasProperty("_AddRain")) mat.SetFloat("_AddRain", 0f);
            if (mat.HasProperty("_Moss")) mat.SetFloat("_Moss", 0f);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Back);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionCol);
            return mat;
        }

        private static Color EvalValeMultiStopColor(bool isMagma, float heat)
        {
            float h = Mathf.Clamp01(heat);
            if (!isMagma)
            {
                // 0* Vale Master: grave-miasma dark edge -> swamp-rot emerald -> undead necrotic green -> pale ectoplasm core
                Color s0 = new Color(0.02f, 0.06f, 0.03f, 1f);
                Color s1 = new Color(0.04f, 0.30f, 0.11f, 1f);
                Color s2 = new Color(0.15f, 0.84f, 0.32f, 1f);
                Color s3 = new Color(0.74f, 1.00f, 0.68f, 1f);
                if (h < 0.36f) return Color.Lerp(s0, s1, h / 0.36f);
                if (h < 0.72f) return Color.Lerp(s1, s2, (h - 0.36f) / 0.36f);
                return Color.Lerp(s2, s3, (h - 0.72f) / 0.28f);
            }
            else
            {
                // 1* Necromancer of Destruction: dark shadow-green -> deep bile emerald -> blazing cursed fel-green -> bright lime-ivory core
                Color s0 = new Color(0.02f, 0.07f, 0.02f, 1f);
                Color s1 = new Color(0.08f, 0.38f, 0.09f, 1f);
                Color s2 = new Color(0.26f, 0.94f, 0.22f, 1f);
                Color s3 = new Color(0.86f, 1.00f, 0.56f, 1f);
                if (h < 0.35f) return Color.Lerp(s0, s1, h / 0.35f);
                if (h < 0.70f) return Color.Lerp(s1, s2, (h - 0.35f) / 0.35f);
                return Color.Lerp(s2, s3, (h - 0.70f) / 0.30f);
            }
        }

        private static Texture2D GetValeDarkFlameStreamTex(bool isMagma)
        {
            Texture2D cached = isMagma ? s_texValeFlameMagma : s_texValeFlameAbyss;
            if (cached != null) return cached;

            const int W = 256;
            const int H = 128;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float seed = isMagma ? 19.3f : 4.7f;

            for (int y = 0; y < H; y++)
            {
                float v = (float)y / (float)(H - 1); // 0 = front hugging skull, 1 = wispy tail
                float vEnv = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.16f)) *
                             Mathf.Pow(Mathf.Clamp01(1f - v), 1.05f);
                if (y == 0 || y == H - 1) vEnv = 0f;

                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / (float)(W - 1);
                    float ang = u * Mathf.PI * 2f;
                    // Seamless periodic cylindrical sampling in 2D Perlin noise (zero UV seam, zero star spokes!)
                    float cu = Mathf.Cos(ang);
                    float su = Mathf.Sin(ang);

                    float n1 = Mathf.PerlinNoise(cu * 1.45f + 5.2f + seed, su * 1.45f + v * 3.6f + 3.1f);
                    float n2 = Mathf.PerlinNoise(cu * 3.10f + 11.7f + seed, su * 3.10f + v * 7.2f + 8.4f);
                    float n3 = Mathf.PerlinNoise(cu * 5.80f + 21.1f + seed, su * 5.80f + v * 12.5f + 2.3f);

                    float miasma = n1 * 0.54f + n2 * 0.30f + n3 * 0.16f;
                    float wispy = Mathf.Clamp01((miasma - 0.22f) / 0.68f);
                    float heat = Mathf.Clamp01((1f - v * 0.78f) * (0.24f + 0.85f * wispy));
                    float alpha = Mathf.Clamp01(vEnv * (0.10f + 0.88f * wispy * wispy));
                    float tailFade = Mathf.Clamp01((miasma - v * 0.45f + 0.26f) * 2.1f);
                    alpha *= Mathf.Lerp(1f, tailFade, Mathf.SmoothStep(0.30f, 1.0f, v));
                    if (alpha < 0.01f) alpha = 0f;

                    Color col = EvalValeMultiStopColor(isMagma, heat);
                    col.a = alpha;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            if (isMagma) s_texValeFlameMagma = tex;
            else s_texValeFlameAbyss = tex;
            return tex;
        }

        private static Texture2D GetValeDarkCoronaTex(bool isMagma)
        {
            Texture2D cached = isMagma ? s_texValeCoronaMagma : s_texValeCoronaAbyss;
            if (cached != null) return cached;

            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = (S - 1) * 0.5f;
            float seed = isMagma ? 14.2f : 0.0f;

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.95f)
                    {
                        tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                        continue;
                    }
                    // Pure cloudy non-radial Perlin haze (ZERO periodic angular sin spokes / ZERO star silhouette!)
                    float n1 = Mathf.PerlinNoise(nx * 2.6f + 4.1f + seed, ny * 2.6f + 7.3f);
                    float n2 = Mathf.PerlinNoise(nx * 5.1f + 9.4f, ny * 5.1f + 2.8f + seed);
                    float haze = 0.58f + (n1 * 0.65f + n2 * 0.35f) * 0.55f;
                    float vig = Mathf.Clamp01((0.95f - r) / 0.95f);
                    float a = Mathf.Clamp01(vig * vig * vig * haze * 0.36f);
                    float heat = Mathf.Clamp01(Mathf.Exp(-r * r * 5.6f) * 0.95f + (1f - r) * 0.18f);
                    Color col = EvalValeMultiStopColor(isMagma, heat);
                    col.a = a;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            if (isMagma) s_texValeCoronaMagma = tex;
            else s_texValeCoronaAbyss = tex;
            return tex;
        }

        private static Texture2D GetValeShadowSmokePuffTex()
        {
            if (s_texValeShadowSmoke != null) return s_texValeShadowSmoke;
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = (S - 1) * 0.5f;

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float n1 = Mathf.PerlinNoise(nx * 2.4f + 3.7f, ny * 2.4f + 6.1f);
                    float n2 = Mathf.PerlinNoise(nx * 4.9f + 12.2f, ny * 4.9f + 1.9f);
                    float n3 = Mathf.PerlinNoise(nx * 9.5f + 5.5f, ny * 9.5f + 14.3f);
                    float warp = (n1 * 0.55f + n2 * 0.30f + n3 * 0.15f) - 0.5f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny) + warp * 0.42f;
                    if (r >= 0.94f)
                    {
                        tex.SetPixel(x, y, new Color(0.03f, 0.08f, 0.04f, 0f));
                        continue;
                    }
                    float fall = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Max(0f, r) / 0.94f), 1.65f);
                    float a = Mathf.Clamp01(fall * (0.68f + n2 * 0.32f) * 0.72f);
                    float tint = Mathf.Clamp01(n1 * 0.65f + (1f - Mathf.Clamp01(r)) * 0.35f);
                    tex.SetPixel(x, y, new Color(0.03f + tint * 0.04f, 0.08f + tint * 0.10f, 0.04f + tint * 0.04f, a));
                }
            }
            tex.Apply();
            s_texValeShadowSmoke = tex;
            return tex;
        }

        private static Mesh Build3DUndeadCraniumSkullMesh()
        {
            // True smooth 3D anatomical undead cranium + jaw silhouette facing upright along +Z (ZERO spikes, ZERO star shapes!)
            const int lonSegs = 16;
            const int latSegs = 12;
            int cols = lonSegs + 1;
            int vertCnt = (latSegs + 1) * cols;
            Vector3[] verts = new Vector3[vertCnt];
            Vector2[] uvs = new Vector2[vertCnt];
            Color32[] colsArr = new Color32[vertCnt];
            Color32 white = new Color32(255, 255, 255, 255);
            int[] tris = new int[latSegs * lonSegs * 6];

            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = (float)lat / (float)latSegs;
                float phi = v * Mathf.PI; // 0 = top crown (+Y), PI = chin (-Y)
                float sinP = Mathf.Sin(phi);
                float cosP = Mathf.Cos(phi);

                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = (float)lon / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    // Align theta=0 toward +Z (front face of skull)
                    float sx = Mathf.Sin(theta) * sinP;
                    float sy = cosP;
                    float sz = Mathf.Cos(theta) * sinP;

                    // Base cranium ellipsoid: width 0.13m, height 0.175m, depth 0.165m
                    float px = sx * 0.132f;
                    float py = sy * 0.172f;
                    float pz = sz * 0.165f;

                    // Narrow cheeks & lower jaw smoothly for lower hemisphere (sy < -0.10)
                    if (sy < -0.10f)
                    {
                        float jawT = Mathf.Clamp01((-sy - 0.10f) / 0.85f);
                        px *= Mathf.Lerp(1.0f, 0.56f, jawT);
                        if (sz > 0f) pz += 0.032f * jawT * (1f - jawT * 0.45f);
                        else pz *= Mathf.Lerp(1.0f, 0.52f, jawT);
                    }
                    else
                    {
                        // Full rounded cranium dome toward top-rear
                        if (sz < 0f && sy > 0.1f) pz -= 0.025f * sy;
                    }

                    // Prominent brow ridge across upper front (sy ~ 0.34, sz > 0.45)
                    float browBand = Mathf.Exp(-Mathf.Pow((sy - 0.34f) / 0.14f, 2f));
                    if (sz > 0.35f)
                    {
                        pz += 0.028f * browBand * Mathf.Clamp01((sz - 0.35f) / 0.55f);
                    }

                    // Two deeply recessed hollow eye sockets at front (x ~ +-0.055, y ~ +0.015, z > 0.08)
                    if (pz > 0.06f)
                    {
                        float dEyeL = Mathf.Sqrt(Mathf.Pow((px + 0.054f) / 0.034f, 2f) + Mathf.Pow((py - 0.018f) / 0.036f, 2f));
                        float dEyeR = Mathf.Sqrt(Mathf.Pow((px - 0.054f) / 0.034f, 2f) + Mathf.Pow((py - 0.018f) / 0.036f, 2f));
                        float eyeSink = Mathf.Max(
                            Mathf.Clamp01(1f - dEyeL * dEyeL),
                            Mathf.Clamp01(1f - dEyeR * dEyeR));
                        pz -= eyeSink * 0.048f;
                    }

                    // Slight nasal cavity recess below brow center
                    if (pz > 0.08f)
                    {
                        float dNose = Mathf.Sqrt(Mathf.Pow(px / 0.020f, 2f) + Mathf.Pow((py + 0.032f) / 0.028f, 2f));
                        float noseSink = Mathf.Clamp01(1f - dNose * dNose);
                        pz -= noseSink * 0.024f;
                    }

                    int vi = lat * cols + lon;
                    verts[vi] = new Vector3(px, py, pz);
                    uvs[vi] = new Vector2(u, v);
                    colsArr[vi] = white;
                }
            }

            int ti = 0;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = lat * cols + lon;
                    int b = a + 1;
                    int c = a + cols;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            Mesh m = new Mesh();
            m.name = "ValeUndeadCraniumSkull3D";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = verts;
            m.uv = uvs;
            m.colors32 = colsArr;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh Build3DSoulSphereMesh(float radius, int lonSegs, int latSegs)
        {
            int colsPerRow = lonSegs + 1;
            int vertCnt = (latSegs + 1) * colsPerRow;
            Vector3[] verts = new Vector3[vertCnt];
            Vector2[] uvs = new Vector2[vertCnt];
            Color32[] cols = new Color32[vertCnt];
            Color32 white = new Color32(255, 255, 255, 255);
            int[] tris = new int[latSegs * lonSegs * 6];

            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = (float)lat / (float)latSegs;
                float phi = v * Mathf.PI;
                float sinP = Mathf.Sin(phi);
                float cosP = Mathf.Cos(phi);
                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = (float)lon / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    int vi = lat * colsPerRow + lon;
                    verts[vi] = new Vector3(
                        Mathf.Cos(theta) * sinP * radius,
                        cosP * radius,
                        Mathf.Sin(theta) * sinP * radius);
                    uvs[vi] = new Vector2(u, v);
                    cols[vi] = white;
                }
            }

            int ti = 0;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = lat * colsPerRow + lon;
                    int b = a + 1;
                    int c = a + colsPerRow;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
            }

            Mesh m = new Mesh();
            m.name = "ValeDarkSoulOrb3D";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = verts;
            m.uv = uvs;
            m.colors32 = cols;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildSmoothNecroticCometShroudMesh(float rFront, float rMid, float rTail, float zFront, float zTail, float twistTurns, int radialSegs, int ringSegs)
        {
            // Strictly circular smooth cross-section (lobe = 1.0f — ZERO star petals head-on!) with rounded nose cap
            int rowVerts = radialSegs + 1;
            int vertCnt = (ringSegs + 1) * rowVerts;
            Vector3[] verts = new Vector3[vertCnt];
            Vector2[] uvs = new Vector2[vertCnt];
            Color32[] cols = new Color32[vertCnt];
            int[] tris = new int[ringSegs * radialSegs * 12]; // double-sided

            for (int ri = 0; ri <= ringSegs; ri++)
            {
                float v = (float)ri / (float)ringSegs;
                float z = Mathf.Lerp(zFront, zTail, v);
                float baseR = (v < 0.24f)
                    ? Mathf.Lerp(rFront, rMid, Mathf.Sin((v / 0.24f) * (Mathf.PI * 0.5f)))
                    : Mathf.Lerp(rMid, rTail, (v - 0.24f) / 0.76f);
                float twistRad = v * twistTurns * Mathf.PI * 2f;
                byte aByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.16f)) * Mathf.Pow(1f - v, 0.85f)) * 255f);
                Color32 c = new Color32(255, 255, 255, aByte);

                for (int si = 0; si <= radialSegs; si++)
                {
                    float u = (float)si / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f + twistRad;
                    int vi = ri * rowVerts + si;
                    verts[vi] = new Vector3(Mathf.Cos(ang) * baseR, Mathf.Sin(ang) * baseR, z);
                    uvs[vi] = new Vector2(u, v);
                    cols[vi] = c;
                }
            }

            int ti = 0;
            for (int ri = 0; ri < ringSegs; ri++)
            {
                for (int si = 0; si < radialSegs; si++)
                {
                    int a = ri * rowVerts + si;
                    int b = a + 1;
                    int c = a + rowVerts;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
            }

            Mesh m = new Mesh();
            m.name = "ValeNecroticCometShroud3D";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = verts;
            m.uv = uvs;
            m.colors32 = cols;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildValeCoronaQuadMesh(float size)
        {
            float h = size * 0.5f;
            Mesh m = new Mesh();
            m.name = "ValeDarkCoronaQuad";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = new Vector3[]
            {
                new Vector3(-h, -h, 0f), new Vector3( h, -h, 0f), new Vector3( h,  h, 0f), new Vector3(-h,  h, 0f),
                new Vector3(-h, -h, 0f), new Vector3( h, -h, 0f), new Vector3( h,  h, 0f), new Vector3(-h,  h, 0f)
            };
            m.uv = new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            Color32 w = new Color32(255, 255, 255, 255);
            m.colors32 = new Color32[] { w, w, w, w, w, w, w, w };
            m.triangles = new int[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Gradient BuildValeTrailGradient(bool isMagma)
        {
            Gradient g = new Gradient();
            if (!isMagma)
            {
                g.SetKeys(
                    new GradientColorKey[]
                    {
                        new GradientColorKey(new Color(0.74f, 1.00f, 0.68f), 0.00f),
                        new GradientColorKey(new Color(0.15f, 0.84f, 0.32f), 0.32f),
                        new GradientColorKey(new Color(0.04f, 0.30f, 0.11f), 0.72f),
                        new GradientColorKey(new Color(0.02f, 0.06f, 0.03f), 1.00f)
                    },
                    new GradientAlphaKey[]
                    {
                        new GradientAlphaKey(0.86f, 0.00f),
                        new GradientAlphaKey(0.58f, 0.42f),
                        new GradientAlphaKey(0.00f, 1.00f)
                    });
            }
            else
            {
                g.SetKeys(
                    new GradientColorKey[]
                    {
                        new GradientColorKey(new Color(0.86f, 1.00f, 0.56f), 0.00f),
                        new GradientColorKey(new Color(0.26f, 0.94f, 0.22f), 0.32f),
                        new GradientColorKey(new Color(0.08f, 0.38f, 0.09f), 0.72f),
                        new GradientColorKey(new Color(0.02f, 0.07f, 0.02f), 1.00f)
                    },
                    new GradientAlphaKey[]
                    {
                        new GradientAlphaKey(0.90f, 0.00f),
                        new GradientAlphaKey(0.62f, 0.42f),
                        new GradientAlphaKey(0.00f, 1.00f)
                    });
            }
            return g;
        }

        private static void EnsureValeAssetsReady()
        {
            if (s_meshValeSkullSpike == null) s_meshValeSkullSpike = Build3DUndeadCraniumSkullMesh();
            if (s_meshValeSoulOrb == null) s_meshValeSoulOrb = Build3DSoulSphereMesh(0.105f, 12, 8);
            if (s_meshValeVortexOuter == null) s_meshValeVortexOuter = BuildSmoothNecroticCometShroudMesh(0.01f, 0.20f, 0.05f, 0.22f, -0.92f, 0.65f, 16, 10);
            if (s_meshValeVortexInner == null) s_meshValeVortexInner = BuildSmoothNecroticCometShroudMesh(0.01f, 0.145f, 0.03f, 0.18f, -0.72f, -0.50f, 14, 8);
            if (s_meshValeCoronaQuad == null) s_meshValeCoronaQuad = BuildValeCoronaQuadMesh(0.68f);

            Texture2D flameAbyss = GetValeDarkFlameStreamTex(false);
            Texture2D flameMagma = GetValeDarkFlameStreamTex(true);
            Texture2D coronaAbyss = GetValeDarkCoronaTex(false);
            Texture2D coronaMagma = GetValeDarkCoronaTex(true);
            Texture2D smokeTex = GetValeShadowSmokePuffTex();

            if (s_matValeSkullAbyss == null) s_matValeSkullAbyss = CreateLitObsidianEmissiveMaterial(new Color(0.16f, 0.20f, 0.15f, 1f), new Color(0.06f, 0.28f, 0.11f, 1f), 0.28f);
            if (s_matValeSkullMagma == null) s_matValeSkullMagma = CreateLitObsidianEmissiveMaterial(new Color(0.14f, 0.19f, 0.12f, 1f), new Color(0.12f, 0.42f, 0.09f, 1f), 0.30f);
            if (s_matValeOrbAbyss == null) s_matValeOrbAbyss = CreateSafeUnlitVfxMaterial(Texture2D.whiteTexture, new Color(0.64f, 1.00f, 0.56f, 0.96f), 3220);
            if (s_matValeOrbMagma == null) s_matValeOrbMagma = CreateSafeUnlitVfxMaterial(Texture2D.whiteTexture, new Color(0.80f, 1.00f, 0.44f, 0.98f), 3220);
            if (s_matValeVortexOuterAbyss == null) s_matValeVortexOuterAbyss = CreateSafeUnlitVfxMaterial(flameAbyss, new Color(1f, 1f, 1f, 0.72f), 3212);
            if (s_matValeVortexOuterMagma == null) s_matValeVortexOuterMagma = CreateSafeUnlitVfxMaterial(flameMagma, new Color(1f, 1f, 1f, 0.76f), 3212);
            if (s_matValeVortexInnerAbyss == null) s_matValeVortexInnerAbyss = CreateSafeUnlitVfxMaterial(flameAbyss, new Color(1f, 1f, 1f, 0.86f), 3216);
            if (s_matValeVortexInnerMagma == null) s_matValeVortexInnerMagma = CreateSafeUnlitVfxMaterial(flameMagma, new Color(1f, 1f, 1f, 0.88f), 3216);
            if (s_matValeCoronaAbyss == null) s_matValeCoronaAbyss = CreateSafeUnlitVfxMaterial(coronaAbyss, new Color(1f, 1f, 1f, 0.52f), 3192);
            if (s_matValeCoronaMagma == null) s_matValeCoronaMagma = CreateSafeUnlitVfxMaterial(coronaMagma, new Color(1f, 1f, 1f, 0.58f), 3192);
            if (s_matValeTrailAbyss == null) s_matValeTrailAbyss = CreateSafeUnlitVfxMaterial(flameAbyss, new Color(1f, 1f, 1f, 0.78f), 3210);
            if (s_matValeTrailMagma == null) s_matValeTrailMagma = CreateSafeUnlitVfxMaterial(flameMagma, new Color(1f, 1f, 1f, 0.82f), 3210);
            if (s_matValeSmoke == null) s_matValeSmoke = CreateSafeUnlitVfxMaterial(smokeTex, new Color(1f, 1f, 1f, 0.76f), 3185);
            if (s_matValeEmberAbyss == null) s_matValeEmberAbyss = CreateSafeUnlitVfxMaterial(coronaAbyss, new Color(1f, 1f, 1f, 0.92f), 3222);
            if (s_matValeEmberMagma == null) s_matValeEmberMagma = CreateSafeUnlitVfxMaterial(coronaMagma, new Color(1f, 1f, 1f, 0.95f), 3222);

            if (s_gradValeAbyss == null) s_gradValeAbyss = BuildValeTrailGradient(false);
            if (s_gradValeMagma == null) s_gradValeMagma = BuildValeTrailGradient(true);
            if (s_gradValeSmoke == null)
            {
                s_gradValeSmoke = new Gradient();
                s_gradValeSmoke.SetKeys(
                    new GradientColorKey[]
                    {
                        new GradientColorKey(new Color(0.06f, 0.22f, 0.08f), 0.00f),
                        new GradientColorKey(new Color(0.02f, 0.06f, 0.03f), 1.00f)
                    },
                    new GradientAlphaKey[]
                    {
                        new GradientAlphaKey(0.66f, 0.00f),
                        new GradientAlphaKey(0.38f, 0.55f),
                        new GradientAlphaKey(0.00f, 1.00f)
                    });
            }
        }

        internal static GameObject BuildValeCastChargeOrb(Transform parent, bool isMagma)
        {
            if (parent == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            EnsureValeAssetsReady();

            GameObject root = new GameObject("ValeCastChargeOrb");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localScale = Vector3.one * 0.16f;

            GameObject orbGo = new GameObject("ChargeSoulOrb");
            orbGo.transform.SetParent(root.transform, false);
            orbGo.AddComponent<MeshFilter>().sharedMesh = s_meshValeSoulOrb;
            MeshRenderer omr = orbGo.AddComponent<MeshRenderer>();
            omr.sharedMaterial = isMagma ? s_matValeOrbMagma : s_matValeOrbAbyss;
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            omr.receiveShadows = false;

            GameObject vGo = new GameObject("ChargeVortexShell");
            vGo.transform.SetParent(root.transform, false);
            vGo.transform.localScale = Vector3.one * 1.15f;
            vGo.AddComponent<MeshFilter>().sharedMesh = s_meshValeVortexInner;
            MeshRenderer vmr = vGo.AddComponent<MeshRenderer>();
            vmr.sharedMaterial = isMagma ? s_matValeVortexInnerMagma : s_matValeVortexInnerAbyss;
            vmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vmr.receiveShadows = false;

            GameObject lGo = new GameObject("ChargeLight");
            lGo.transform.SetParent(root.transform, false);
            Light l = lGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = isMagma ? new Color(0.24f, 0.94f, 0.24f, 1f) : new Color(0.16f, 0.88f, 0.34f, 1f);
            l.range = 3.2f;
            l.intensity = 0.55f;
            l.shadows = LightShadows.None;

            root.SetActive(false);
            return root;
        }

        // ====================================================================
        // PROCEDURAL DARK-FANTASY VFX TEXTURES, MATERIALS & 3D MESHES
        // ====================================================================
        private static Shader ResolveVfxShader(bool additive)
        {
            Shader sh = Shader.Find("Particles/Standard Unlit");
            if (sh != null) return sh;
            if (additive)
            {
                sh = Shader.Find("Legacy Shaders/Particles/Additive");
                if (sh != null) return sh;
            }
            else
            {
                sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (sh != null) return sh;
            }
            sh = Shader.Find("UI/Default");
            if (sh != null) return sh;
            return Shader.Find("Sprites/Default");
        }

        private static Material CreateVfxMaterial(Texture2D tex, Color tint, bool additive)
        {
            Shader sh = ResolveVfxShader(additive);
            Material mat = new Material(sh);
            Texture2D useTex = (tex != null) ? tex : Texture2D.whiteTexture;
            mat.mainTexture = useTex;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", useTex);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", 0);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", additive
                ? (int)UnityEngine.Rendering.BlendMode.One
                : (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_BlendOp")) mat.SetInt("_BlendOp", (int)UnityEngine.Rendering.BlendOp.Add);
            if (mat.HasProperty("_ColorMode")) mat.SetInt("_ColorMode", 0);
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", additive ? 4f : 2f);
            mat.DisableKeyword("_ALPHATEST_ON");
            if (additive)
            {
                mat.EnableKeyword("_ALPHABLEND_ON");
            }
            mat.renderQueue = 3100;
            return mat;
        }

        private static Texture2D GetRadialSoftGlowTex()
        {
            if (s_texRadialGlow != null) return s_texRadialGlow;
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 0.98f)
                    {
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0f));
                    }
                    else
                    {
                        float core = Mathf.Exp(-r * r * 9.5f);
                        float corona = Mathf.Pow(Mathf.Clamp01(1f - r / 0.98f), 2.2f);
                        float a = Mathf.Clamp01(core * 0.85f + corona * 0.72f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
            }
            tex.Apply();
            s_texRadialGlow = tex;
            return tex;
        }

        private static Texture2D GetRibbonTrailTex()
        {
            if (s_texRibbonTrail != null) return s_texRibbonTrail;
            const int W = 128;
            const int H = 64;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < H; y++)
            {
                float v = (float)y / (float)(H - 1);
                float cross = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 1.8f);
                if (y == 0 || y == H - 1) cross = 0f;
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / (float)(W - 1);
                    float along = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.16f)) *
                                  Mathf.Pow(Mathf.Clamp01(1f - u), 0.75f);
                    if (x == 0 || x == W - 1) along = 0f;
                    float streak = 0.78f + 0.22f * Mathf.Sin(u * 26f + v * 12f);
                    float a = Mathf.Clamp01(cross * along * streak);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            s_texRibbonTrail = tex;
            return tex;
        }

        private static Texture2D GetArcaneSigilTex()
        {
            if (s_texArcaneSigil != null) return s_texArcaneSigil;
            const int S = 256;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.96f)
                    {
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0f));
                        continue;
                    }
                    float ang = Mathf.Atan2(ny, nx);
                    float outerRing = Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / 0.032f);
                    float midRing = Mathf.Clamp01(1f - Mathf.Abs(r - 0.72f) / 0.018f) * 0.82f;
                    float innerRing = Mathf.Clamp01(1f - Mathf.Abs(r - 0.42f) / 0.020f) * 0.78f;
                    float coreGlow = Mathf.Exp(-r * r * 14f) * 0.55f;

                    // 8-pointed gothic star (2 rotated inscribed squares inside r = 0.70)
                    float sqA = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                    float rx = (nx + ny) * 0.70710678f;
                    float ry = (nx - ny) * 0.70710678f;
                    float sqB = Mathf.Max(Mathf.Abs(rx), Mathf.Abs(ry));
                    float starA = (r <= 0.73f) ? Mathf.Clamp01(1f - Mathf.Abs(sqA - 0.495f) / 0.018f) * 0.85f : 0f;
                    float starB = (r <= 0.73f) ? Mathf.Clamp01(1f - Mathf.Abs(sqB - 0.495f) / 0.018f) * 0.85f : 0f;

                    // Radial rune glyphs between midRing and outerRing
                    float runeBand = (r > 0.735f && r < 0.845f) ? 1f : 0f;
                    float ticks = runeBand * Mathf.Clamp01((Mathf.Abs(Mathf.Sin(ang * 12f)) - 0.65f) * 3.5f) * 0.78f;
                    float outerTicks = (r > 0.87f && r < 0.94f)
                        ? Mathf.Clamp01((Mathf.Abs(Mathf.Cos(ang * 4f)) - 0.92f) * 14f) * 0.70f
                        : 0f;

                    float a = Mathf.Max(Mathf.Max(outerRing, midRing), Mathf.Max(innerRing, coreGlow));
                    a = Mathf.Max(a, Mathf.Max(starA, starB));
                    a = Mathf.Max(a, Mathf.Max(ticks, outerTicks));
                    a += Mathf.Clamp01(1f - r / 0.94f) * 0.08f;
                    float edgeFade = Mathf.Clamp01((0.96f - r) / 0.06f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a * edgeFade)));
                }
            }
            tex.Apply();
            s_texArcaneSigil = tex;
            return tex;
        }

        private static Texture2D GetShockwaveRingTex()
        {
            if (s_texShockwaveRing != null) return s_texShockwaveRing;
            const int S = 256;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.97f)
                    {
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0f));
                        continue;
                    }
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.87f) / 0.055f);
                    float wake = (r < 0.87f) ? Mathf.Pow(Mathf.Clamp01(r / 0.87f), 3.6f) * 0.62f : 0f;
                    float ang = Mathf.Atan2(ny, nx);
                    float wisps = 0.80f + 0.20f * Mathf.Sin(ang * 10f + r * 14f);
                    float outerFade = Mathf.Clamp01((0.97f - r) / 0.06f);
                    float a = Mathf.Clamp01(Mathf.Max(rim, wake) * wisps * outerFade);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            s_texShockwaveRing = tex;
            return tex;
        }

        private static Texture2D GetSoftCloudPuffTex()
        {
            if (s_texSoftCloud != null) return s_texSoftCloud;
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.96f)
                    {
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0f));
                        continue;
                    }
                    float n1 = Mathf.Sin(nx * 5.2f + ny * 3.1f) * 0.14f;
                    float n2 = Mathf.Cos(nx * 9.7f - ny * 8.3f) * 0.08f;
                    float baseFalloff = Mathf.Pow(Mathf.Clamp01(1f - r / 0.96f), 1.65f);
                    float a = Mathf.Clamp01(baseFalloff * (0.85f + n1 + n2));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            s_texSoftCloud = tex;
            return tex;
        }

        private static Mesh BuildFlatHorizontalQuadMesh(float size)
        {
            float h = size * 0.5f;
            Mesh m = new Mesh();
            m.name = "VfxFlatHorizQuad";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = new Vector3[]
            {
                new Vector3(-h, 0f, -h),
                new Vector3( h, 0f, -h),
                new Vector3( h, 0f,  h),
                new Vector3(-h, 0f,  h)
            };
            m.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new int[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildFlatVerticalQuadMesh(float width, float height)
        {
            float hw = width * 0.5f;
            float hh = height * 0.5f;
            Mesh m = new Mesh();
            m.name = "VfxFlatVertQuad";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = new Vector3[]
            {
                new Vector3(-hw, -hh, 0f),
                new Vector3( hw, -hh, 0f),
                new Vector3( hw,  hh, 0f),
                new Vector3(-hw,  hh, 0f)
            };
            m.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new int[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildTaperedCrescentArcMesh(float radius, float arcDeg, float maxChord)
        {
            const int segs = 28;
            int vertCnt = (segs + 1) * 2;
            Vector3[] verts = new Vector3[vertCnt];
            Vector2[] uvs = new Vector2[vertCnt];
            int[] tris = new int[segs * 12]; // double-sided

            float halfRad = (arcDeg * 0.5f) * Mathf.Deg2Rad;
            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / (float)segs;
                float ang = Mathf.Lerp(-halfRad, halfRad, u);
                float sinA = Mathf.Sin(ang);
                float cosA = Mathf.Cos(ang);
                float chord = maxChord * Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.35f);

                // Curved vertical blade arc facing +Z (apex at (0,0,radius), tips swept back & tapered to 0.00m)
                float leadY = sinA * radius;
                float leadZ = cosA * radius;
                float trailY = sinA * (radius - chord * 0.28f);
                float trailZ = cosA * (radius - chord);

                int vi = i * 2;
                verts[vi] = new Vector3(0f, trailY, trailZ);
                verts[vi + 1] = new Vector3(0f, leadY, leadZ);
                uvs[vi] = new Vector2(u, 0f);
                uvs[vi + 1] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                // Side 1
                tris[ti++] = a; tris[ti++] = b; tris[ti++] = d;
                tris[ti++] = a; tris[ti++] = d; tris[ti++] = c;
                // Side 2
                tris[ti++] = a; tris[ti++] = d; tris[ti++] = b;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = d;
            }

            Mesh m = new Mesh();
            m.name = "VfxTaperedCrescentArc";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildOpenTaperedCylinderMesh(float rBot, float rTop, float height, int sides)
        {
            int vc = (sides + 1) * 2;
            Vector3[] verts = new Vector3[vc];
            Vector2[] uvs = new Vector2[vc];
            int[] tris = new int[sides * 12]; // double-sided

            for (int i = 0; i <= sides; i++)
            {
                float u = (float)i / (float)sides;
                float ang = u * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang);
                float cz = Mathf.Sin(ang);
                int vi = i * 2;
                verts[vi] = new Vector3(cx * rBot, 0f, cz * rBot);
                verts[vi + 1] = new Vector3(cx * rTop, height, cz * rTop);
                uvs[vi] = new Vector2(u, 0f);
                uvs[vi + 1] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int i = 0; i < sides; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris[ti++] = a; tris[ti++] = b; tris[ti++] = d;
                tris[ti++] = a; tris[ti++] = d; tris[ti++] = c;
                tris[ti++] = a; tris[ti++] = d; tris[ti++] = b;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = d;
            }

            Mesh m = new Mesh();
            m.name = "VfxVortexSpire";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static TrailRenderer AddRibbonTrail(Transform parent, string name, Vector3 localPos, float time, float startWidth, Material mat, Gradient grad)
        {
            GameObject tGo = new GameObject(name);
            tGo.transform.SetParent(parent, false);
            tGo.transform.localPosition = localPos;
            TrailRenderer tr = tGo.AddComponent<TrailRenderer>();
            tr.time = time;
            tr.startWidth = startWidth;
            tr.endWidth = 0f;
            tr.minVertexDistance = 0.08f;
            tr.numCornerVertices = 2;
            tr.numCapVertices = 2;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.sharedMaterial = mat;
            tr.colorGradient = grad;
            tr.emitting = true;
            return tr;
        }

        private static Gradient BuildSapphireEnergyGradient(float headAlpha)
        {
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.76f, 0.94f, 1.00f), 0.00f),
                    new GradientColorKey(new Color(0.22f, 0.58f, 1.00f), 0.35f),
                    new GradientColorKey(new Color(0.24f, 0.14f, 0.68f), 1.00f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(headAlpha, 0.00f),
                    new GradientAlphaKey(headAlpha * 0.55f, 0.40f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            return g;
        }

        private static void AddMeshChild(Transform parent, string name, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Mesh mesh, Material mat)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localEulerAngles = localEuler;
            g.transform.localScale = localScale;
            MeshFilter mf = g.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static ParticleSystem CreateWorldWakePs(Transform parent, string name, Material mat, float rate, float life, float size, float speed, Gradient grad)
        {
            GameObject pGo = new GameObject(name);
            pGo.transform.SetParent(parent, false);
            pGo.transform.localPosition = Vector3.zero;
            ParticleSystem ps = pGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.startSize = size;
            main.maxParticles = 48;

            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = true;
            em.rateOverTime = rate;

            ParticleSystem.ShapeModule sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.25f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystemRenderer psr = pGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        public static void Prewarm()
        {
            if (s_poolsBuilt) return;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;

            Texture2D texGlow = GetRadialSoftGlowTex();
            Texture2D texRibbon = GetRibbonTrailTex();
            Texture2D texSigil = GetArcaneSigilTex();
            Texture2D texRing = GetShockwaveRingTex();
            Texture2D texCloud = GetSoftCloudPuffTex();

            if (s_meshCrescentCore == null) s_meshCrescentCore = BuildTaperedCrescentArcMesh(1.15f, 138f, 0.52f);
            if (s_meshCrescentAura == null) s_meshCrescentAura = BuildTaperedCrescentArcMesh(1.18f, 146f, 0.66f);
            if (s_meshFlatHorizQuad == null) s_meshFlatHorizQuad = BuildFlatHorizontalQuadMesh(1.0f);
            if (s_meshFlatVertQuad == null) s_meshFlatVertQuad = BuildFlatVerticalQuadMesh(1.0f, 1.0f);
            if (s_meshVortexSpire == null) s_meshVortexSpire = BuildOpenTaperedCylinderMesh(1.45f, 0.35f, 3.8f, 12);

            Material matGlowParticle = CreateVfxMaterial(texGlow, Color.white, true);
            Material matRibbonTrail = CreateVfxMaterial(texRibbon, Color.white, true);
            Material matCloudParticle = CreateVfxMaterial(texCloud, Color.white, false);
            Material matCrescentCore = CreateVfxMaterial(texRibbon, new Color(0.70f, 0.90f, 1.00f, 0.92f), true);
            Material matCrescentAura = CreateVfxMaterial(texRibbon, new Color(0.20f, 0.54f, 1.00f, 0.68f), true);
            Material matRapierSigil = CreateVfxMaterial(texSigil, new Color(0.32f, 0.72f, 1.00f, 0.88f), true);
            Material matRapierSheath = CreateVfxMaterial(texRibbon, new Color(0.38f, 0.72f, 1.00f, 0.55f), true);
            Material matGeyserOuter = CreateVfxMaterial(texSigil, new Color(0.14f, 0.88f, 0.76f, 0.86f), true);
            Material matGeyserInner = CreateVfxMaterial(texRing, new Color(0.28f, 0.74f, 1.00f, 0.92f), true);

            Gradient gradSapphire = BuildSapphireEnergyGradient(0.92f);
            Gradient gradSilver = BuildSapphireEnergyGradient(0.78f);

            s_bolts = new HarpoonBoltSlot[MaxHarpoonBolts];
            for (int i = 0; i < MaxHarpoonBolts; i++)
            {
                GameObject go = new GameObject("Naglfar_CrossbowHarpoonBolt_" + i);
                NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(go.transform, CorsairWeaponAndCostumeBuilder.ResAbyssalHarpoon);
                go.transform.localScale = Vector3.one * 0.82f;
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.SetActive(false);
                s_bolts[i].Root = go;
            }

            s_crescents = new WraithCrescentSlot[MaxWraithCrescents];
            for (int i = 0; i < MaxWraithCrescents; i++)
            {
                GameObject go = new GameObject("Naglfar_WraithCrescent_" + i);
                AddMeshChild(go.transform, "BladeCore", Vector3.zero, Vector3.zero, Vector3.one, s_meshCrescentCore, matCrescentCore);
                AddMeshChild(go.transform, "BladeAura", Vector3.zero, Vector3.zero, Vector3.one * 1.08f, s_meshCrescentAura, matCrescentAura);

                TrailRenderer[] trails = new TrailRenderer[3];
                trails[0] = AddRibbonTrail(go.transform, "TrailCenter", new Vector3(0f, 0f, 1.15f), 0.26f, 0.42f, matRibbonTrail, gradSapphire);
                trails[1] = AddRibbonTrail(go.transform, "TrailUpper",  new Vector3(0f, 1.04f, 0.42f), 0.22f, 0.18f, matRibbonTrail, gradSapphire);
                trails[2] = AddRibbonTrail(go.transform, "TrailLower",  new Vector3(0f, -1.04f, 0.42f), 0.22f, 0.18f, matRibbonTrail, gradSapphire);

                ParticleSystem wakePs = CreateWorldWakePs(go.transform, "WakePs", matGlowParticle, 55f, 0.30f, 0.16f, 0.8f, gradSapphire);

                GameObject lg = new GameObject("CrescentGlowLight");
                lg.transform.SetParent(go.transform, false);
                lg.transform.localPosition = new Vector3(0f, 0f, 0.80f);
                Light l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.26f, 0.62f, 1.00f, 1f);
                l.range = 4.2f;
                l.intensity = 0.72f;
                l.shadows = LightShadows.None;

                UnityEngine.Object.DontDestroyOnLoad(go);
                go.SetActive(false);
                s_crescents[i].Root = go;
                s_crescents[i].Trails = trails;
                s_crescents[i].WakePs = wakePs;
                s_crescents[i].GlowLight = l;
            }

            EnsureValeAssetsReady();
            s_valeBolts = new ValeDarkBoltSlot[MaxValeDarkBolts];
            for (int i = 0; i < MaxValeDarkBolts; i++)
            {
                GameObject go = new GameObject("Naglfar_ValeDarkBolt_" + i);

                GameObject skullGo = new GameObject("SkullSpikeCore");
                skullGo.transform.SetParent(go.transform, false);
                skullGo.AddComponent<MeshFilter>().sharedMesh = s_meshValeSkullSpike;
                MeshRenderer skullMr = skullGo.AddComponent<MeshRenderer>();
                skullMr.sharedMaterial = s_matValeSkullAbyss;
                skullMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                skullMr.receiveShadows = false;

                // Two glowing undead green soul-fire eye-socket orbs glaring straight at the target!
                GameObject eyeL = new GameObject("EyeOrbL");
                eyeL.transform.SetParent(skullGo.transform, false);
                eyeL.transform.localPosition = new Vector3(-0.058f, 0.022f, 0.145f);
                eyeL.transform.localScale = Vector3.one * 0.30f;
                eyeL.AddComponent<MeshFilter>().sharedMesh = s_meshValeSoulOrb;
                MeshRenderer eyeLMr = eyeL.AddComponent<MeshRenderer>();
                eyeLMr.sharedMaterial = s_matValeOrbAbyss;
                eyeLMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                eyeLMr.receiveShadows = false;

                GameObject eyeR = new GameObject("EyeOrbR");
                eyeR.transform.SetParent(skullGo.transform, false);
                eyeR.transform.localPosition = new Vector3(0.058f, 0.022f, 0.145f);
                eyeR.transform.localScale = Vector3.one * 0.30f;
                eyeR.AddComponent<MeshFilter>().sharedMesh = s_meshValeSoulOrb;
                MeshRenderer eyeRMr = eyeR.AddComponent<MeshRenderer>();
                eyeRMr.sharedMaterial = s_matValeOrbAbyss;
                eyeRMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                eyeRMr.receiveShadows = false;

                GameObject orbGo = new GameObject("InnerSoulOrb");
                orbGo.transform.SetParent(go.transform, false);
                orbGo.transform.localPosition = new Vector3(0f, 0f, 0.02f);
                orbGo.AddComponent<MeshFilter>().sharedMesh = s_meshValeSoulOrb;
                MeshRenderer orbMr = orbGo.AddComponent<MeshRenderer>();
                orbMr.sharedMaterial = s_matValeOrbAbyss;
                orbMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                orbMr.receiveShadows = false;

                GameObject voGo = new GameObject("VortexShellOuter");
                voGo.transform.SetParent(go.transform, false);
                voGo.AddComponent<MeshFilter>().sharedMesh = s_meshValeVortexOuter;
                MeshRenderer voMr = voGo.AddComponent<MeshRenderer>();
                voMr.sharedMaterial = s_matValeVortexOuterAbyss;
                voMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                voMr.receiveShadows = false;

                GameObject viGo = new GameObject("VortexShellInner");
                viGo.transform.SetParent(go.transform, false);
                viGo.AddComponent<MeshFilter>().sharedMesh = s_meshValeVortexInner;
                MeshRenderer viMr = viGo.AddComponent<MeshRenderer>();
                viMr.sharedMaterial = s_matValeVortexInnerAbyss;
                viMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                viMr.receiveShadows = false;

                GameObject corGo = new GameObject("RearCoronaBillboard");
                corGo.transform.SetParent(go.transform, false);
                corGo.transform.localPosition = new Vector3(0f, 0f, -0.08f);
                corGo.AddComponent<MeshFilter>().sharedMesh = s_meshValeCoronaQuad;
                MeshRenderer corMr = corGo.AddComponent<MeshRenderer>();
                corMr.sharedMaterial = s_matValeCoronaAbyss;
                corMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                corMr.receiveShadows = false;

                GameObject spinGo = new GameObject("CorkscrewSpinner");
                spinGo.transform.SetParent(go.transform, false);
                TrailRenderer[] helixTrails = new TrailRenderer[2];
                helixTrails[0] = AddRibbonTrail(spinGo.transform, "HelixTrailA", new Vector3( 0.16f, 0f, -0.04f), 0.24f, 0.14f, s_matValeTrailAbyss, s_gradValeAbyss);
                helixTrails[1] = AddRibbonTrail(spinGo.transform, "HelixTrailB", new Vector3(-0.16f, 0f, -0.04f), 0.24f, 0.14f, s_matValeTrailAbyss, s_gradValeAbyss);

                ParticleSystem smokePs = CreateWorldWakePs(go.transform, "ShadowSmokeWakePs", s_matValeSmoke, 32f, 0.45f, 0.34f, 0.55f, s_gradValeSmoke);
                ParticleSystem.MainModule smMain = smokePs.main;
                smMain.maxParticles = 64;
                smMain.gravityModifier = -0.08f;

                ParticleSystem emberPs = CreateWorldWakePs(go.transform, "SoulEmberWakePs", s_matValeEmberAbyss, 38f, 0.26f, 0.11f, 1.35f, s_gradValeAbyss);
                ParticleSystemRenderer emPsr = emberPs.GetComponent<ParticleSystemRenderer>();
                if (emPsr != null)
                {
                    emPsr.renderMode = ParticleSystemRenderMode.Stretch;
                    emPsr.lengthScale = 2.2f;
                    emPsr.velocityScale = 0.08f;
                }

                GameObject vlGo = new GameObject("ValeBoltLight");
                vlGo.transform.SetParent(go.transform, false);
                vlGo.transform.localPosition = new Vector3(0f, 0f, 0.05f);
                Light vl = vlGo.AddComponent<Light>();
                vl.type = LightType.Point;
                vl.color = new Color(0.16f, 0.88f, 0.34f, 1f);
                vl.range = 4.0f;
                vl.intensity = 0.65f;
                vl.shadows = LightShadows.None;

                UnityEngine.Object.DontDestroyOnLoad(go);
                go.SetActive(false);

                s_valeBolts[i].Root = go;
                s_valeBolts[i].SkullCore = skullGo.transform;
                s_valeBolts[i].InnerOrb = orbGo.transform;
                s_valeBolts[i].VortexOuter = voGo.transform;
                s_valeBolts[i].VortexInner = viGo.transform;
                s_valeBolts[i].RearCorona = corGo.transform;
                s_valeBolts[i].CorkscrewSpinner = spinGo.transform;
                s_valeBolts[i].SkullRend = skullMr;
                s_valeBolts[i].OrbRend = orbMr;
                s_valeBolts[i].VortexOuterRend = voMr;
                s_valeBolts[i].VortexInnerRend = viMr;
                s_valeBolts[i].CoronaRend = corMr;
                s_valeBolts[i].HelixTrails = helixTrails;
                s_valeBolts[i].ShadowSmokePs = smokePs;
                s_valeBolts[i].EmberWakePs = emberPs;
                s_valeBolts[i].GlowLight = vl;
            }

            s_harpoons = new AbyssalHarpoonSlot[MaxAbyssalHarpoons];
            for (int i = 0; i < MaxAbyssalHarpoons; i++)
            {
                // Zaken's Telekinetic Flying Ornate Silver Basket-Hilt Rapiers (blade rotated +90° X so needle tip points forward +Z)!
                GameObject go = new GameObject("Naglfar_ZakenFlyingRapier_" + i);
                GameObject bladePivot = new GameObject("RapierForwardPivot");
                bladePivot.transform.SetParent(go.transform, false);
                bladePivot.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(bladePivot.transform, CorsairWeaponAndCostumeBuilder.ResAdmiralSabre);

                GameObject sigilGo = new GameObject("SummonSigilQuad");
                sigilGo.transform.SetParent(go.transform, false);
                sigilGo.transform.localPosition = new Vector3(0f, 0f, -0.18f);
                sigilGo.transform.localScale = new Vector3(0.95f, 0.95f, 1f);
                MeshFilter smf = sigilGo.AddComponent<MeshFilter>();
                smf.sharedMesh = s_meshFlatVertQuad;
                MeshRenderer smr = sigilGo.AddComponent<MeshRenderer>();
                smr.sharedMaterial = matRapierSigil;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                smr.receiveShadows = false;

                AddMeshChild(go.transform, "BladeEnergySheathA", new Vector3(0f, 0f, 0.56f), new Vector3(0f, 90f, 0f), new Vector3(1.18f, 0.26f, 1f), s_meshFlatVertQuad, matRapierSheath);
                AddMeshChild(go.transform, "BladeEnergySheathB", new Vector3(0f, 0f, 0.56f), new Vector3(90f, 90f, 0f), new Vector3(1.18f, 0.26f, 1f), s_meshFlatVertQuad, matRapierSheath);
                TrailRenderer tipTrail = AddRibbonTrail(go.transform, "TipCometTrail", new Vector3(0f, 0f, 1.05f), 0.22f, 0.22f, matRibbonTrail, gradSilver);
                ParticleSystem motePs = CreateWorldWakePs(go.transform, "MotePs", matGlowParticle, 24f, 0.28f, 0.11f, 0.45f, gradSilver);

                UnityEngine.Object.DontDestroyOnLoad(go);
                go.SetActive(false);
                s_harpoons[i].Root = go;
                s_harpoons[i].SigilQuad = sigilGo.transform;
                s_harpoons[i].TipTrail = tipTrail;
                s_harpoons[i].MotePs = motePs;
            }

            s_geysers = new SoulGeyserSlot[MaxSoulGeysers];
            for (int i = 0; i < MaxSoulGeysers; i++)
            {
                GameObject go = new GameObject("Naglfar_SoulGeyserRing_" + i);

                GameObject outerGo = new GameObject("OuterSealQuad");
                outerGo.transform.SetParent(go.transform, false);
                outerGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                outerGo.transform.localScale = new Vector3(4.6f, 1f, 4.6f);
                MeshFilter omf = outerGo.AddComponent<MeshFilter>();
                omf.sharedMesh = s_meshFlatHorizQuad;
                MeshRenderer omr = outerGo.AddComponent<MeshRenderer>();
                omr.sharedMaterial = matGeyserOuter;
                omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                omr.receiveShadows = false;

                GameObject innerGo = new GameObject("InnerSealQuad");
                innerGo.transform.SetParent(go.transform, false);
                innerGo.transform.localPosition = new Vector3(0f, 0.07f, 0f);
                innerGo.transform.localScale = new Vector3(2.9f, 1f, 2.9f);
                MeshFilter imf = innerGo.AddComponent<MeshFilter>();
                imf.sharedMesh = s_meshFlatHorizQuad;
                MeshRenderer imr = innerGo.AddComponent<MeshRenderer>();
                imr.sharedMaterial = matGeyserInner;
                imr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                imr.receiveShadows = false;

                // ChargeSwirlPs: rising cyan-sapphire motes around the 2.05m circle during 1.80s telegraph
                GameObject cGo = new GameObject("ChargeSwirlPs");
                cGo.transform.SetParent(go.transform, false);
                cGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                cGo.transform.localEulerAngles = new Vector3(-90f, 0f, 0f);
                ParticleSystem chargePs = cGo.AddComponent<ParticleSystem>();
                chargePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule cm = chargePs.main;
                cm.loop = true; cm.playOnAwake = false;
                cm.simulationSpace = ParticleSystemSimulationSpace.World;
                cm.startLifetime = 0.70f; cm.startSpeed = 1.65f; cm.startSize = 0.18f; cm.maxParticles = 48;
                ParticleSystem.EmissionModule ce = chargePs.emission; ce.enabled = true; ce.rateOverTime = 36f;
                ParticleSystem.ShapeModule cs = chargePs.shape; cs.enabled = true; cs.shapeType = ParticleSystemShapeType.Circle; cs.radius = 2.05f;
                ParticleSystem.ColorOverLifetimeModule cc = chargePs.colorOverLifetime; cc.enabled = true; cc.color = new ParticleSystem.MinMaxGradient(gradSapphire);
                ParticleSystemRenderer cr = cGo.GetComponent<ParticleSystemRenderer>();
                cr.sharedMaterial = matGlowParticle; cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; cr.receiveShadows = false;

                // EruptPlumePs: upward eruption burst emitted at 1.80s
                GameObject eGo = new GameObject("EruptPlumePs");
                eGo.transform.SetParent(go.transform, false);
                eGo.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                eGo.transform.localEulerAngles = new Vector3(-90f, 0f, 0f);
                ParticleSystem eruptPs = eGo.AddComponent<ParticleSystem>();
                eruptPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule emm = eruptPs.main;
                emm.loop = false; emm.playOnAwake = false;
                emm.simulationSpace = ParticleSystemSimulationSpace.World;
                emm.startLifetime = 0.55f;
                emm.startSpeed = new ParticleSystem.MinMaxCurve(6.5f, 11.5f);
                emm.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
                emm.gravityModifier = 0.45f; emm.maxParticles = 80;
                ParticleSystem.EmissionModule eem = eruptPs.emission; eem.enabled = false;
                ParticleSystem.ShapeModule esh = eruptPs.shape; esh.enabled = true; esh.shapeType = ParticleSystemShapeType.Cone; esh.angle = 22f; esh.radius = 0.65f;
                ParticleSystem.ColorOverLifetimeModule eco = eruptPs.colorOverLifetime; eco.enabled = true; eco.color = new ParticleSystem.MinMaxGradient(gradSapphire);
                ParticleSystemRenderer epr = eGo.GetComponent<ParticleSystemRenderer>();
                epr.sharedMaterial = matGlowParticle; epr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; epr.receiveShadows = false;

                Material spireMat = CreateVfxMaterial(texRibbon, new Color(0.22f, 0.82f, 1.00f, 0.90f), true);
                GameObject spGo = new GameObject("VortexSpireMesh");
                spGo.transform.SetParent(go.transform, false);
                spGo.transform.localPosition = Vector3.zero;
                MeshFilter spmf = spGo.AddComponent<MeshFilter>(); spmf.sharedMesh = s_meshVortexSpire;
                MeshRenderer spmr = spGo.AddComponent<MeshRenderer>(); spmr.sharedMaterial = spireMat;
                spmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; spmr.receiveShadows = false;
                spGo.SetActive(false);

                GameObject glGo = new GameObject("GeyserGlowLight");
                glGo.transform.SetParent(go.transform, false);
                glGo.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                Light gl = glGo.AddComponent<Light>();
                gl.type = LightType.Point; gl.color = new Color(0.16f, 0.85f, 0.82f, 1f);
                gl.range = 5.5f; gl.intensity = 0.4f; gl.shadows = LightShadows.None;

                UnityEngine.Object.DontDestroyOnLoad(go);
                go.SetActive(false);
                s_geysers[i].RingRoot = go;
                s_geysers[i].OuterSeal = outerGo.transform;
                s_geysers[i].InnerSeal = innerGo.transform;
                s_geysers[i].ChargeSwirlPs = chargePs;
                s_geysers[i].EruptPlumePs = eruptPs;
                s_geysers[i].VortexSpire = spGo.transform;
                s_geysers[i].SpireMat = spireMat;
                s_geysers[i].GlowLight = gl;
            }

            s_bursts = new TimedVisualBurst[MaxVisualBursts];
            for (int i = 0; i < MaxVisualBursts; i++)
            {
                bool isSpark = (i < 10);
                GameObject go = new GameObject("Naglfar_CombatBurst_" + i);
                ParticleSystem ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule pm = ps.main;
                pm.loop = false;
                pm.playOnAwake = false;
                pm.simulationSpace = ParticleSystemSimulationSpace.World;
                ParticleSystem.EmissionModule pe = ps.emission;
                pe.enabled = false;
                ParticleSystem.ShapeModule psh = ps.shape;
                psh.enabled = true;
                psh.shapeType = ParticleSystemShapeType.Sphere;
                psh.radius = isSpark ? 0.14f : 0.28f;

                ParticleSystem.ColorOverLifetimeModule pc = ps.colorOverLifetime;
                pc.enabled = true;
                ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psr.receiveShadows = false;

                if (isSpark)
                {
                    pm.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
                    pm.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 6.2f);
                    pm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
                    pm.gravityModifier = 0.65f;
                    pm.maxParticles = 32;
                    Gradient sg = new Gradient();
                    sg.SetKeys(
                        new GradientColorKey[] { new GradientColorKey(new Color(1.00f, 0.96f, 0.80f), 0f), new GradientColorKey(new Color(0.55f, 0.80f, 1.00f), 1f) },
                        new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                    pc.color = new ParticleSystem.MinMaxGradient(sg);
                    psr.renderMode = ParticleSystemRenderMode.Stretch;
                    psr.lengthScale = 2.4f;
                    psr.velocityScale = 0.10f;
                    psr.sharedMaterial = matGlowParticle;
                }
                else
                {
                    pm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.82f);
                    pm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
                    pm.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
                    pm.gravityModifier = -0.06f;
                    pm.maxParticles = 24;
                    Gradient mg = new Gradient();
                    mg.SetKeys(
                        new GradientColorKey[] { new GradientColorKey(new Color(0.12f, 0.22f, 0.26f), 0f), new GradientColorKey(new Color(0.06f, 0.10f, 0.14f), 1f) },
                        new GradientAlphaKey[] { new GradientAlphaKey(0.60f, 0f), new GradientAlphaKey(0.32f, 0.5f), new GradientAlphaKey(0f, 1f) });
                    pc.color = new ParticleSystem.MinMaxGradient(mg);
                    psr.sharedMaterial = matCloudParticle;
                }

                UnityEngine.Object.DontDestroyOnLoad(go);
                go.SetActive(false);
                s_bursts[i].Root = go;
                s_bursts[i].BurstPs = ps;
            }

            s_pulseRings = new ShockwaveRingSlot[MaxPulseRings];
            for (int i = 0; i < MaxPulseRings; i++)
            {
                GameObject go = new GameObject("Naglfar_ZakenPulseRing_" + i);
                Material ringMat = CreateVfxMaterial(texRing, new Color(0.24f, 0.72f, 1.00f, 0.90f), true);
                MeshFilter rmf = go.AddComponent<MeshFilter>();
                rmf.sharedMesh = s_meshFlatHorizQuad;
                MeshRenderer rmr = go.AddComponent<MeshRenderer>();
                rmr.sharedMaterial = ringMat;
                rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rmr.receiveShadows = false;
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.SetActive(false);
                s_pulseRings[i].Root = go;
                s_pulseRings[i].RingMat = ringMat;
            }

            s_poolsBuilt = true;
        }

        public static void Shutdown()
        {
            s_parriedStaggers.Clear();
            s_lastCrescentHitTimeByPlayer.Clear();
            if (s_bolts != null)
            {
                for (int i = 0; i < s_bolts.Length; i++) if (s_bolts[i].Root != null) UnityEngine.Object.Destroy(s_bolts[i].Root);
                s_bolts = null;
            }
            if (s_crescents != null)
            {
                for (int i = 0; i < s_crescents.Length; i++) if (s_crescents[i].Root != null) UnityEngine.Object.Destroy(s_crescents[i].Root);
                s_crescents = null;
            }
            if (s_valeBolts != null)
            {
                for (int i = 0; i < s_valeBolts.Length; i++) if (s_valeBolts[i].Root != null) UnityEngine.Object.Destroy(s_valeBolts[i].Root);
                s_valeBolts = null;
            }
            if (s_harpoons != null)
            {
                for (int i = 0; i < s_harpoons.Length; i++) if (s_harpoons[i].Root != null) UnityEngine.Object.Destroy(s_harpoons[i].Root);
                s_harpoons = null;
            }
            if (s_geysers != null)
            {
                for (int i = 0; i < s_geysers.Length; i++) if (s_geysers[i].RingRoot != null) UnityEngine.Object.Destroy(s_geysers[i].RingRoot);
                s_geysers = null;
            }
            if (s_bursts != null)
            {
                for (int i = 0; i < s_bursts.Length; i++) if (s_bursts[i].Root != null) UnityEngine.Object.Destroy(s_bursts[i].Root);
                s_bursts = null;
            }
            if (s_pulseRings != null)
            {
                for (int i = 0; i < s_pulseRings.Length; i++) if (s_pulseRings[i].Root != null) UnityEngine.Object.Destroy(s_pulseRings[i].Root);
                s_pulseRings = null;
            }
            s_poolsBuilt = false;
        }

        public static void SpawnDeckPulseRing(Transform followRoot, Vector3 worldPos, float startDiameter, float endDiameter, float duration)
        {
            Prewarm();
            if (s_pulseRings == null) return;
            int idx = s_pulseRingCursor;
            s_pulseRingCursor = (s_pulseRingCursor + 1) % s_pulseRings.Length;
            ShockwaveRingSlot slot = s_pulseRings[idx];
            slot.Active = true;
            slot.FollowRoot = followRoot;
            slot.WorldPos = worldPos;
            slot.Timer = 0f;
            slot.Duration = Mathf.Max(0.12f, duration);
            slot.StartDiameter = startDiameter;
            slot.EndDiameter = endDiameter;
            if (slot.Root != null)
            {
                slot.Root.transform.position = worldPos;
                slot.Root.transform.rotation = Quaternion.identity;
                slot.Root.transform.localScale = new Vector3(startDiameter, 1f, startDiameter);
                if (slot.RingMat != null && slot.RingMat.HasProperty("_Color"))
                {
                    slot.RingMat.SetColor("_Color", new Color(0.24f, 0.72f, 1.00f, 0.90f));
                }
                slot.Root.SetActive(true);
            }
            s_pulseRings[idx] = slot;
        }

        public static void SpawnSparkBurst(Vector3 pos, float scale)
        {
            Prewarm();
            if (s_bursts == null) return;
            int idx = s_burstCursor % 10;
            s_burstCursor = (s_burstCursor + 1) % 10;
            ActivateBurst(idx, pos, scale, 0.36f, 20);
        }

        public static void SpawnPowderSmokeBurst(Vector3 pos, Vector3 dir, float scale)
        {
            Prewarm();
            if (s_bursts == null) return;
            int idx = 10 + (s_burstCursor % 10);
            s_burstCursor = (s_burstCursor + 1) % 10;
            ActivateBurst(idx, pos, scale, 0.85f, 12);
        }

        private static void ActivateBurst(int idx, Vector3 pos, float scale, float dur, int emitCount)
        {
            TimedVisualBurst b = s_bursts[idx];
            if (b.Root == null) return;
            b.Active = true;
            b.Timer = 0f;
            b.Duration = dur;
            b.Root.transform.position = pos;
            b.Root.transform.rotation = Quaternion.identity;
            b.Root.transform.localScale = Vector3.one * Mathf.Clamp(scale, 0.4f, 2.5f);
            b.Root.SetActive(true);
            if (b.BurstPs != null)
            {
                b.BurstPs.Clear(true);
                b.BurstPs.Emit(emitCount);
            }
            s_bursts[idx] = b;
        }

        private static void ResetCrescentVisuals(WraithCrescentSlot slot, Vector3 pos, Quaternion rot, float scale)
        {
            if (slot.Root == null) return;
            slot.Root.transform.position = pos;
            slot.Root.transform.rotation = rot;
            slot.Root.transform.localScale = Vector3.one * scale;
            slot.Root.SetActive(true);
            if (slot.Trails != null)
            {
                for (int t = 0; t < slot.Trails.Length; t++)
                {
                    if (slot.Trails[t] != null) slot.Trails[t].Clear();
                }
            }
            if (slot.WakePs != null)
            {
                slot.WakePs.Clear(true);
                slot.WakePs.Play(true);
            }
        }

        private static void DeactivateCrescent(ref WraithCrescentSlot c)
        {
            c.Active = false;
            if (c.WakePs != null) c.WakePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (c.Trails != null)
            {
                for (int t = 0; t < c.Trails.Length; t++)
                {
                    if (c.Trails[t] != null) c.Trails[t].Clear();
                }
            }
            if (c.Root != null) c.Root.SetActive(false);
        }

        /// <summary>
        /// Fair, clearly visible 21.5 m/s Naval Crossbow Sea-Harpoon Bolt with slight ballistic arc (easily dodgeable & shield-blockable!).
        /// </summary>
        public static void SpawnCrossbowHarpoonBolt(Character shooter, Vector3 origin, Vector3 aimTarget, float baseDamage)
        {
            Prewarm();
            NaglfarAtmosphereAndAudio.PlayNearbyCrossbowTwang(origin);
            if (s_bolts == null) return;

            Vector3 delta = aimTarget - origin;
            float dist = delta.magnitude;
            // Slight upward compensation for -3.2 m/s^2 gravity arc over travel time
            float flightT = dist / 21.5f;
            Vector3 dir = (delta + Vector3.up * (0.5f * 3.2f * flightT * flightT));
            if (dir.sqrMagnitude < 0.01f) dir = (shooter != null) ? shooter.transform.forward : Vector3.forward;
            dir.Normalize();

            int idx = s_boltCursor;
            s_boltCursor = (s_boltCursor + 1) % s_bolts.Length;
            HarpoonBoltSlot slot = s_bolts[idx];
            slot.Active = true;
            slot.Pos = origin;
            slot.Vel = dir * 21.5f;
            slot.Life = 2.8f;
            slot.Damage = baseDamage;
            slot.Shooter = shooter;
            if (slot.Root != null)
            {
                slot.Root.transform.position = origin;
                slot.Root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                slot.Root.transform.localScale = Vector3.one * 0.85f;
                slot.Root.SetActive(true);
            }
            s_bolts[idx] = slot;
        }

        public static void SpawnWraithCrescentFan(Character caster, Vector3 origin, Vector3 targetPos, int count, float damage)
        {
            Prewarm();
            if (caster != null && caster.GetComponent<AdmiralMorgrimBossController>() != null)
            {
                ZakenOriginalL2Audio.PlayZakenSkillShot(origin);
            }
            else
            {
                NaglfarAtmosphereAndAudio.PlayNearbySabreWhoosh(origin);
            }
            if (s_crescents == null) return;

            Vector3 baseDir = (targetPos - origin);
            if (baseDir.sqrMagnitude < 0.01f) baseDir = Vector3.forward;
            baseDir.Normalize();

            int n = Mathf.Clamp(count, 2, 3);
            for (int i = 0; i < n; i++)
            {
                float spreadDeg = (n == 2) ? ((i == 0) ? -9f : 9f) : ((i - 1) * 12f);
                Vector3 dir = (Quaternion.AngleAxis(spreadDeg, Vector3.up) * baseDir).normalized;

                int idx = s_crescentCursor;
                s_crescentCursor = (s_crescentCursor + 1) % s_crescents.Length;
                WraithCrescentSlot slot = s_crescents[idx];
                slot.Active = true;
                slot.Pos = origin + dir * 0.65f;
                slot.Vel = dir * 21.5f;
                slot.Life = 3.4f;
                slot.Damage = damage;
                slot.Caster = caster;
                ResetCrescentVisuals(slot, slot.Pos, Quaternion.LookRotation(dir, Quaternion.AngleAxis((i - 1) * 24f, dir) * Vector3.up), 1.15f);
                s_crescents[idx] = slot;
            }
        }

        public static void SpawnSingleZakenWave(Character caster, Vector3 origin, Vector3 targetPos, float damage)
        {
            Prewarm();
            ZakenOriginalL2Audio.PlayZakenSkillShot(origin);
            if (s_crescents == null) return;

            Vector3 dir = (targetPos - origin);
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();

            int idx = s_crescentCursor;
            s_crescentCursor = (s_crescentCursor + 1) % s_crescents.Length;
            WraithCrescentSlot slot = s_crescents[idx];
            slot.Active = true;
            slot.Pos = origin + dir * 0.25f;
            slot.Vel = dir * 23.0f;
            slot.Life = 2.6f;
            slot.Damage = damage;
            slot.Caster = caster;
            ResetCrescentVisuals(slot, slot.Pos, Quaternion.LookRotation(dir, Vector3.up), 1.32f);
            s_crescents[idx] = slot;
        }

        private static void DeactivateValeDarkBolt(ref ValeDarkBoltSlot v)
        {
            v.Active = false;
            if (v.ShadowSmokePs != null) v.ShadowSmokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (v.EmberWakePs != null) v.EmberWakePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (v.HelixTrails != null)
            {
                for (int t = 0; t < v.HelixTrails.Length; t++)
                {
                    if (v.HelixTrails[t] != null) v.HelixTrails[t].Clear();
                }
            }
            if (v.Root != null) v.Root.SetActive(false);
        }

        public static void SpawnValeMasterBolt(Character caster, Vector3 origin, Vector3 targetPos, float damage)
        {
            Prewarm();
            ZakenOriginalL2Audio.PlayValeMasterBoltLaunch(origin);
            SpawnPowderSmokeBurst(origin, Vector3.up, 0.72f);
            SpawnSparkBurst(origin, 0.62f);
            if (s_valeBolts == null) return;

            NaglfarCrewMember cm = (caster != null) ? caster.GetComponent<NaglfarCrewMember>() : null;
            bool isMagma = (cm != null && (cm.IsValeMasterVariantA || cm.IsPenaltyBarrelSpawn));

            Vector3 dir = (targetPos - origin);
            if (dir.sqrMagnitude < 0.01f) dir = (caster != null) ? caster.transform.forward : Vector3.forward;
            dir.Normalize();

            int idx = s_valeBoltCursor;
            s_valeBoltCursor = (s_valeBoltCursor + 1) % s_valeBolts.Length;
            ValeDarkBoltSlot v = s_valeBolts[idx];
            v.Active = true;
            v.IsMagma = isMagma;
            v.Pos = origin + dir * 0.25f;
            v.Vel = dir * 17.2f;
            v.Life = 3.1f;
            v.Age = 0f;
            v.Damage = damage;
            v.Caster = caster;

            if (v.SkullRend != null) v.SkullRend.sharedMaterial = isMagma ? s_matValeSkullMagma : s_matValeSkullAbyss;
            if (v.OrbRend != null) v.OrbRend.sharedMaterial = isMagma ? s_matValeOrbMagma : s_matValeOrbAbyss;
            if (v.VortexOuterRend != null) v.VortexOuterRend.sharedMaterial = isMagma ? s_matValeVortexOuterMagma : s_matValeVortexOuterAbyss;
            if (v.VortexInnerRend != null) v.VortexInnerRend.sharedMaterial = isMagma ? s_matValeVortexInnerMagma : s_matValeVortexInnerAbyss;
            if (v.CoronaRend != null) v.CoronaRend.sharedMaterial = isMagma ? s_matValeCoronaMagma : s_matValeCoronaAbyss;
            if (v.GlowLight != null)
            {
                v.GlowLight.color = isMagma ? new Color(0.24f, 0.94f, 0.24f, 1f) : new Color(0.16f, 0.88f, 0.34f, 1f);
                v.GlowLight.intensity = 0.65f;
            }

            Gradient tGrad = isMagma ? s_gradValeMagma : s_gradValeAbyss;
            Material tMat = isMagma ? s_matValeTrailMagma : s_matValeTrailAbyss;
            if (v.HelixTrails != null)
            {
                for (int t = 0; t < v.HelixTrails.Length; t++)
                {
                    if (v.HelixTrails[t] != null)
                    {
                        v.HelixTrails[t].sharedMaterial = tMat;
                        v.HelixTrails[t].colorGradient = tGrad;
                        v.HelixTrails[t].Clear();
                    }
                }
            }

            if (v.EmberWakePs != null)
            {
                ParticleSystemRenderer er = v.EmberWakePs.GetComponent<ParticleSystemRenderer>();
                if (er != null) er.sharedMaterial = isMagma ? s_matValeEmberMagma : s_matValeEmberAbyss;
                ParticleSystem.ColorOverLifetimeModule ec = v.EmberWakePs.colorOverLifetime;
                ec.color = new ParticleSystem.MinMaxGradient(tGrad);
                v.EmberWakePs.Clear(true);
                v.EmberWakePs.Play(true);
            }
            if (v.ShadowSmokePs != null)
            {
                v.ShadowSmokePs.Clear(true);
                v.ShadowSmokePs.Play(true);
            }

            if (v.Root != null)
            {
                v.Root.transform.position = v.Pos;
                v.Root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                v.Root.transform.localScale = Vector3.one * (isMagma ? 1.12f : 1.00f);
                v.Root.SetActive(true);
            }
            s_valeBolts[idx] = v;
        }

        public static void SpawnZakenCrossWave(Character caster, Vector3 origin, Vector3 targetPos, float damage)
        {
            Prewarm();
            ZakenOriginalL2Audio.PlayZakenSkillShot(origin);
            if (s_crescents == null) return;

            Vector3 dir = (targetPos - origin);
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();

            // Intersecting Lineage-2 Zaken 'X' Twin Sapphire Blade Waves (+38° & -38° roll)!
            for (int i = 0; i < 2; i++)
            {
                float rollDeg = (i == 0) ? 38f : -38f;
                int idx = s_crescentCursor;
                s_crescentCursor = (s_crescentCursor + 1) % s_crescents.Length;
                WraithCrescentSlot slot = s_crescents[idx];
                slot.Active = true;
                slot.Pos = origin + dir * 0.20f;
                slot.Vel = dir * 22.5f;
                slot.Life = 2.8f;
                slot.Damage = damage;
                slot.Caster = caster;
                ResetCrescentVisuals(slot, slot.Pos, Quaternion.LookRotation(dir, Quaternion.AngleAxis(rollDeg, dir) * Vector3.up), 1.42f);
                s_crescents[idx] = slot;
            }
        }

        public static bool HasActiveUnlaunchedHarpoonsFor(Character caster)
        {
            if (caster == null || s_harpoons == null) return false;
            for (int i = 0; i < s_harpoons.Length; i++)
            {
                if (s_harpoons[i].Active && !s_harpoons[i].Launched && s_harpoons[i].Caster == caster)
                {
                    return true;
                }
            }
            return false;
        }

        public static void SpawnAbyssalHarpoonFan(Character caster, float damage)
        {
            Prewarm();
            if (caster == null || s_harpoons == null) return;
            ZakenOriginalL2Audio.PlayZakenSkillCast(caster.transform.position);

            // Zaken summons a Star-Crown of 5 Hovering Silver Basket-Hilt Rapiers matching his 5 back-swords!
            Vector3[] offsets = new Vector3[]
            {
                new Vector3(-1.48f, 1.65f, 0.15f),
                new Vector3(-0.84f, 2.25f, 0.22f),
                new Vector3( 0.00f, 2.55f, 0.26f),
                new Vector3( 0.84f, 2.25f, 0.22f),
                new Vector3( 1.48f, 1.65f, 0.15f)
            };

            for (int i = 0; i < 5; i++)
            {
                int idx = s_harpoonCursor;
                s_harpoonCursor = (s_harpoonCursor + 1) % s_harpoons.Length;
                AbyssalHarpoonSlot slot = s_harpoons[idx];
                slot.Active = true;
                slot.Launched = false;
                slot.HoverOwner = caster.transform;
                slot.HoverOffsetLocal = offsets[i];
                slot.LaunchDelay = 0.48f + i * 0.15f;
                slot.Pos = caster.transform.TransformPoint(offsets[i]);
                slot.Vel = caster.transform.forward;
                slot.Life = 4.2f;
                slot.Damage = damage;
                slot.Caster = caster;
                if (slot.Root != null)
                {
                    slot.Root.transform.position = slot.Pos;
                    slot.Root.transform.rotation = Quaternion.LookRotation(caster.transform.forward, Vector3.up);
                    slot.Root.transform.localScale = Vector3.one * 1.15f;
                    slot.Root.SetActive(true);
                }
                if (slot.SigilQuad != null)
                {
                    slot.SigilQuad.gameObject.SetActive(true);
                    slot.SigilQuad.localScale = new Vector3(0.95f, 0.95f, 1f);
                }
                if (slot.TipTrail != null) slot.TipTrail.Clear();
                if (slot.MotePs != null)
                {
                    slot.MotePs.Clear(true);
                    slot.MotePs.Play(true);
                }
                s_harpoons[idx] = slot;
            }
        }

        public static void SpawnBoilingSoulGeyser(Character caster, Player targetPlayer, float damage)
        {
            Prewarm();
            if (targetPlayer == null || s_geysers == null) return;

            Vector3 worldPt = targetPlayer.transform.position;
            Ship onShip = NaglfarShipController.ResolvePlayerShip(targetPlayer);
            Transform deckTf = null;
            if (onShip != null)
            {
                deckTf = onShip.transform;
            }
            else if (NaglfarWorldDirector.ActiveShip != null && NaglfarWorldDirector.ActiveShip.IsPointInsideOnboardVolume(worldPt))
            {
                deckTf = NaglfarWorldDirector.ActiveShip.transform;
            }

            int idx = s_geyserCursor;
            s_geyserCursor = (s_geyserCursor + 1) % s_geysers.Length;
            SoulGeyserSlot slot = s_geysers[idx];
            slot.Active = true;
            slot.Erupted = false;
            slot.TargetDeckRoot = deckTf;
            slot.WorldPos = worldPt;
            slot.LocalPos = (deckTf != null) ? deckTf.InverseTransformPoint(worldPt) : worldPt;
            slot.Timer = 0f;
            slot.Damage = damage;
            slot.Caster = caster;
            if (slot.RingRoot != null)
            {
                slot.RingRoot.transform.position = worldPt;
                slot.RingRoot.transform.rotation = Quaternion.identity;
                slot.RingRoot.transform.localScale = Vector3.one;
                slot.RingRoot.SetActive(true);
            }
            if (slot.OuterSeal != null)
            {
                slot.OuterSeal.gameObject.SetActive(true);
                slot.OuterSeal.localScale = new Vector3(1.8f, 1f, 1.8f);
            }
            if (slot.InnerSeal != null)
            {
                slot.InnerSeal.gameObject.SetActive(true);
                slot.InnerSeal.localScale = new Vector3(1.2f, 1f, 1.2f);
            }
            if (slot.VortexSpire != null) slot.VortexSpire.gameObject.SetActive(false);
            if (slot.ChargeSwirlPs != null)
            {
                slot.ChargeSwirlPs.Clear(true);
                slot.ChargeSwirlPs.Play(true);
            }
            if (slot.EruptPlumePs != null) slot.EruptPlumePs.Clear(true);
            if (slot.GlowLight != null) slot.GlowLight.intensity = 0.30f;
            s_geysers[idx] = slot;
            if (caster != null && caster.GetComponent<AdmiralMorgrimBossController>() != null)
            {
                ZakenOriginalL2Audio.PlayZakenSkillCast(worldPt);
            }
            else
            {
                NaglfarAtmosphereAndAudio.PlayNearbyFuseSizzle(worldPt);
            }
        }

        public static void RegisterParriedQuickStagger(Character victim, float maxDurationSec)
        {
            if (victim == null) return;
            for (int i = 0; i < s_parriedStaggers.Count; i++)
            {
                if (s_parriedStaggers[i].Victim == victim)
                {
                    ParriedStaggerEntry e = s_parriedStaggers[i];
                    e.Remaining = maxDurationSec;
                    s_parriedStaggers[i] = e;
                    return;
                }
            }
            ParriedStaggerEntry entry = new ParriedStaggerEntry();
            entry.Victim = victim;
            entry.Remaining = maxDurationSec;
            s_parriedStaggers.Add(entry);
        }

        internal static bool TryHitShipStructure(Vector3 fromWorld, Vector3 toWorld, out Vector3 hitPoint)
        {
            NaglfarShipController activeNag = NaglfarWorldDirector.ActiveShip;
            if (activeNag != null)
            {
                return activeNag.TryRaycastShipStructure(fromWorld, toWorld, out hitPoint);
            }
            hitPoint = toWorld;
            return false;
        }

        internal static bool IsLineBlockedByShipStructure(Vector3 fromWorld, Vector3 toWorld)
        {
            Vector3 dummy;
            return TryHitShipStructure(fromWorld, toWorld, out dummy);
        }

        internal static Player FindBestVisibleTarget(NaglfarShipController nag, Vector3 fromPos, float eyeHeightOffset, float maxDist, float maxVertDiff)
        {
            List<Player> players = Player.GetAllPlayers();
            Player best = null;
            float bestSq = maxDist * maxDist;
            Vector3 origin = fromPos + Vector3.up * eyeHeightOffset;
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode() || p.InDebugFlyMode()) continue;
                if (maxVertDiff > 0f && Mathf.Abs(p.transform.position.y - fromPos.y) > maxVertDiff) continue;
                float dSq = (p.transform.position - fromPos).sqrMagnitude;
                if (dSq > bestSq) continue;
                if (IsLineBlockedByShipStructure(origin, p.GetCenterPoint())) continue;
                bestSq = dSq;
                best = p;
            }
            return best;
        }

        internal static Player FindBestRangedTarget(NaglfarShipController nag, Vector3 fromPos, float maxDist)
        {
            List<Player> players = Player.GetAllPlayers();
            Player best = null;
            float bestSq = maxDist * maxDist;
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode() || p.InDebugFlyMode()) continue;
                float dSq = (p.transform.position - fromPos).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = p;
                }
            }
            return best;
        }

        public static void UpdateTick(float dt)
        {
            UpdateQuickStaggerClamps(dt);
            UpdateVisualBursts(dt);
            UpdatePulseRings(dt);
            UpdateHarpoonBolts(dt);
            UpdateWraithCrescents(dt);
            UpdateValeDarkBolts(dt);
            UpdateAbyssalHarpoons(dt);
            UpdateSoulGeysers(dt);
        }

        private static void UpdatePulseRings(float dt)
        {
            if (s_pulseRings == null) return;
            for (int i = 0; i < s_pulseRings.Length; i++)
            {
                if (!s_pulseRings[i].Active) continue;
                ShockwaveRingSlot r = s_pulseRings[i];
                r.Timer += dt;
                if (r.Timer >= r.Duration || r.Root == null)
                {
                    r.Active = false;
                    if (r.Root != null) r.Root.SetActive(false);
                    s_pulseRings[i] = r;
                    continue;
                }
                float u = Mathf.Clamp01(r.Timer / r.Duration);
                float eased = 1f - (1f - u) * (1f - u);
                float diam = Mathf.Lerp(r.StartDiameter, r.EndDiameter, eased);
                if (r.FollowRoot != null)
                {
                    r.WorldPos = r.FollowRoot.position + Vector3.up * 0.06f;
                }
                r.Root.transform.position = r.WorldPos;
                r.Root.transform.localScale = new Vector3(diam, 1f, diam);
                r.Root.transform.Rotate(0f, dt * 135f, 0f, Space.Self);
                if (r.RingMat != null && r.RingMat.HasProperty("_Color"))
                {
                    float alpha = Mathf.Clamp01((1f - u) * 0.92f);
                    r.RingMat.SetColor("_Color", new Color(0.24f, 0.72f, 1.00f, alpha));
                }
                s_pulseRings[i] = r;
            }
        }

        private static void UpdateQuickStaggerClamps(float dt)
        {
            for (int i = s_parriedStaggers.Count - 1; i >= 0; i--)
            {
                ParriedStaggerEntry e = s_parriedStaggers[i];
                if (e.Victim == null || e.Victim.IsDead())
                {
                    s_parriedStaggers.RemoveAt(i);
                    continue;
                }
                e.Remaining -= dt;
                if (e.Remaining <= 0f)
                {
                    if (s_staggerTimerField != null && e.Victim.IsStaggering())
                    {
                        s_staggerTimerField.SetValue(e.Victim, 99f);
                    }
                    s_parriedStaggers.RemoveAt(i);
                }
                else
                {
                    s_parriedStaggers[i] = e;
                }
            }
        }

        private static void UpdateVisualBursts(float dt)
        {
            if (s_bursts == null) return;
            for (int i = 0; i < s_bursts.Length; i++)
            {
                if (!s_bursts[i].Active) continue;
                TimedVisualBurst b = s_bursts[i];
                b.Timer += dt;
                if (b.Timer >= b.Duration || b.Root == null)
                {
                    b.Active = false;
                    if (b.BurstPs != null) b.BurstPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (b.Root != null) b.Root.SetActive(false);
                    s_bursts[i] = b;
                    continue;
                }
                s_bursts[i] = b;
            }
        }

        private static void UpdateHarpoonBolts(float dt)
        {
            if (s_bolts == null) return;
            for (int i = 0; i < s_bolts.Length; i++)
            {
                if (!s_bolts[i].Active) continue;
                HarpoonBoltSlot b = s_bolts[i];
                b.Life -= dt;
                if (b.Life <= 0f)
                {
                    b.Active = false;
                    if (b.Root != null) b.Root.SetActive(false);
                    s_bolts[i] = b;
                    continue;
                }

                b.Vel.y -= 3.2f * dt;
                Vector3 nextPos = b.Pos + b.Vel * dt;
                Vector3 wallHitPt;
                bool hitStructure = TryHitShipStructure(b.Pos, nextPos, out wallHitPt);
                Vector3 segEnd = hitStructure ? wallHitPt : nextPos;
                Player hitPlayer = CheckSegmentPlayerHit(b.Pos, segEnd, 0.42f);
                if (hitPlayer != null)
                {
                    if (!hitPlayer.InDodge())
                    {
                        ApplyProjectileHitToPlayer(hitPlayer, b.Shooter, b.Pos, b.Vel.normalized, b.Damage, 0f, false);
                    }
                    SpawnSparkBurst(hitPlayer.GetCenterPoint(), 0.70f);
                    b.Active = false;
                    if (b.Root != null) b.Root.SetActive(false);
                    s_bolts[i] = b;
                    continue;
                }
                if (hitStructure)
                {
                    SpawnSparkBurst(wallHitPt, 0.85f);
                    b.Active = false;
                    if (b.Root != null) b.Root.SetActive(false);
                    s_bolts[i] = b;
                    continue;
                }

                float waveY = Floating.GetLiquidLevel(nextPos, 1f, LiquidType.All);
                if (nextPos.y < waveY - 0.1f)
                {
                    NativeValheimWaterVfx.SpawnFootstepWaterSplash(new Vector3(nextPos.x, waveY, nextPos.z), 0.75f);
                    b.Active = false;
                    if (b.Root != null) b.Root.SetActive(false);
                    s_bolts[i] = b;
                    continue;
                }

                b.Pos = nextPos;
                if (b.Root != null)
                {
                    b.Root.transform.position = b.Pos;
                    if (b.Vel.sqrMagnitude > 0.01f) b.Root.transform.rotation = Quaternion.LookRotation(b.Vel.normalized, Vector3.up);
                }
                s_bolts[i] = b;
            }
        }

        private static void UpdateWraithCrescents(float dt)
        {
            if (s_crescents == null) return;
            for (int i = 0; i < s_crescents.Length; i++)
            {
                if (!s_crescents[i].Active) continue;
                WraithCrescentSlot c = s_crescents[i];
                c.Life -= dt;
                if (c.Life <= 0f)
                {
                    DeactivateCrescent(ref c);
                    s_crescents[i] = c;
                    continue;
                }

                Vector3 nextPos = c.Pos + c.Vel * dt;
                Vector3 wallHitPt;
                bool hitStructure = TryHitShipStructure(c.Pos, nextPos, out wallHitPt);
                Vector3 segEnd = hitStructure ? wallHitPt : nextPos;
                Player hitPlayer = CheckSegmentPlayerHit(c.Pos, segEnd, 0.95f);
                if (hitPlayer != null)
                {
                    int pid = hitPlayer.GetInstanceID();
                    float lastHitT;
                    bool recentlyHitByCross = s_lastCrescentHitTimeByPlayer.TryGetValue(pid, out lastHitT) &&
                                              (Time.time - lastHitT) < 0.22f;
                    if (!recentlyHitByCross)
                    {
                        s_lastCrescentHitTimeByPlayer[pid] = Time.time;
                        if (!hitPlayer.InDodge())
                        {
                            bool isBossWave = (c.Caster != null && c.Caster.GetComponent<AdmiralMorgrimBossController>() != null);
                            ApplyProjectileHitToPlayer(hitPlayer, c.Caster, c.Pos, c.Vel.normalized, c.Damage * 0.65f, c.Damage * 0.35f, isBossWave);
                        }
                        SpawnSparkBurst(hitPlayer.GetCenterPoint(), 1.15f);
                    }
                    DeactivateCrescent(ref c);
                    s_crescents[i] = c;
                    continue;
                }
                if (hitStructure)
                {
                    SpawnSparkBurst(wallHitPt, 0.85f);
                    DeactivateCrescent(ref c);
                    s_crescents[i] = c;
                    continue;
                }
                float waveY = Floating.GetLiquidLevel(nextPos, 1f, LiquidType.All);
                if (nextPos.y < waveY - 0.15f)
                {
                    NativeValheimWaterVfx.SpawnFootstepWaterSplash(new Vector3(nextPos.x, waveY, nextPos.z), 0.90f);
                    DeactivateCrescent(ref c);
                    s_crescents[i] = c;
                    continue;
                }

                c.Pos = nextPos;
                if (c.Root != null) c.Root.transform.position = c.Pos;
                s_crescents[i] = c;
            }
        }

        private static void UpdateValeDarkBolts(float dt)
        {
            if (s_valeBolts == null) return;
            Camera mainCam = Camera.main;
            for (int i = 0; i < s_valeBolts.Length; i++)
            {
                if (!s_valeBolts[i].Active) continue;
                ValeDarkBoltSlot v = s_valeBolts[i];
                v.Life -= dt;
                v.Age += dt;
                if (v.Life <= 0f)
                {
                    DeactivateValeDarkBolt(ref v);
                    s_valeBolts[i] = v;
                    continue;
                }

                Vector3 nextPos = v.Pos + v.Vel * dt;
                Vector3 wallHitPt;
                bool hitStructure = TryHitShipStructure(v.Pos, nextPos, out wallHitPt);
                Vector3 segEnd = hitStructure ? wallHitPt : nextPos;
                Player hitPlayer = CheckSegmentPlayerHit(v.Pos, segEnd, 0.54f);
                if (hitPlayer != null)
                {
                    Vector3 impactPos = hitPlayer.GetCenterPoint();
                    if (!hitPlayer.InDodge())
                    {
                        ApplyProjectileHitToPlayer(hitPlayer, v.Caster, v.Pos, v.Vel.normalized, v.Damage * 0.60f, v.Damage * 0.40f, false);
                    }
                    SpawnPowderSmokeBurst(impactPos, Vector3.up, 1.15f);
                    SpawnSparkBurst(impactPos, 1.15f);
                    ZakenOriginalL2Audio.PlayValeMasterBoltImpact(impactPos);
                    DeactivateValeDarkBolt(ref v);
                    s_valeBolts[i] = v;
                    continue;
                }
                if (hitStructure)
                {
                    SpawnPowderSmokeBurst(wallHitPt, Vector3.up, 0.95f);
                    SpawnSparkBurst(wallHitPt, 0.95f);
                    ZakenOriginalL2Audio.PlayValeMasterBoltImpact(wallHitPt);
                    DeactivateValeDarkBolt(ref v);
                    s_valeBolts[i] = v;
                    continue;
                }

                float waveY = Floating.GetLiquidLevel(nextPos, 1f, LiquidType.All);
                if (nextPos.y < waveY - 0.15f)
                {
                    Vector3 splashPt = new Vector3(nextPos.x, waveY, nextPos.z);
                    NativeValheimWaterVfx.SpawnFootstepWaterSplash(splashPt, 0.95f);
                    SpawnPowderSmokeBurst(splashPt, Vector3.up, 0.80f);
                    DeactivateValeDarkBolt(ref v);
                    s_valeBolts[i] = v;
                    continue;
                }

                v.Pos = nextPos;
                if (v.Root != null) v.Root.transform.position = v.Pos;
                // Keep undead cranium upright facing forward with a menacing subtle weave (NO 360° rolling!)
                if (v.SkullCore != null)
                {
                    v.SkullCore.localEulerAngles = new Vector3(
                        Mathf.Sin(v.Age * 7.5f) * 5f,
                        Mathf.Cos(v.Age * 6.0f) * 6f,
                        Mathf.Sin(v.Age * 5.0f) * 4f);
                }
                if (v.InnerOrb != null)
                {
                    float pulse = 0.88f + 0.14f * Mathf.Sin(v.Age * 15f);
                    v.InnerOrb.localScale = new Vector3(pulse, pulse, pulse);
                }
                if (v.VortexOuter != null) v.VortexOuter.Rotate(0f, 0f, dt * 185f, Space.Self);
                if (v.VortexInner != null) v.VortexInner.Rotate(0f, 0f, dt * -145f, Space.Self);
                if (v.CorkscrewSpinner != null) v.CorkscrewSpinner.Rotate(0f, 0f, dt * 260f, Space.Self);
                if (v.RearCorona != null && mainCam != null)
                {
                    v.RearCorona.rotation = mainCam.transform.rotation;
                }
                s_valeBolts[i] = v;
            }
        }

        private static void UpdateAbyssalHarpoons(float dt)
        {
            if (s_harpoons == null) return;
            for (int i = 0; i < s_harpoons.Length; i++)
            {
                if (!s_harpoons[i].Active) continue;
                AbyssalHarpoonSlot h = s_harpoons[i];

                if (!h.Launched)
                {
                    if (h.HoverOwner == null || (h.Caster != null && h.Caster.IsDead()))
                    {
                        h.Active = false;
                        if (h.MotePs != null) h.MotePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        if (h.TipTrail != null) h.TipTrail.Clear();
                        if (h.Root != null) h.Root.SetActive(false);
                        s_harpoons[i] = h;
                        continue;
                    }

                    h.Pos = h.HoverOwner.TransformPoint(h.HoverOffsetLocal);
                    Player aimP = FindBestVisibleTarget(NaglfarWorldDirector.ActiveShip, h.Pos, 0f, 60f, 30f);
                    Vector3 aimDir = (aimP != null) ? (aimP.GetCenterPoint() - h.Pos).normalized : h.HoverOwner.forward;
                    if (aimDir.sqrMagnitude < 0.01f) aimDir = Vector3.forward;

                    if (h.Root != null)
                    {
                        h.Root.transform.position = h.Pos;
                        h.Root.transform.rotation = Quaternion.LookRotation(aimDir, Vector3.up);
                    }
                    if (h.SigilQuad != null)
                    {
                        h.SigilQuad.Rotate(0f, 0f, dt * 180f, Space.Self);
                    }

                    h.LaunchDelay -= dt;
                    if (h.LaunchDelay <= 0f)
                    {
                        h.Launched = true;
                        h.Vel = aimDir * 28.0f;
                        if (h.SigilQuad != null) h.SigilQuad.gameObject.SetActive(false);
                        if (h.TipTrail != null) h.TipTrail.Clear();
                        ZakenOriginalL2Audio.PlayZakenFlyingRapierLaunch(h.Pos);
                    }
                    s_harpoons[i] = h;
                    continue;
                }

                h.Life -= dt;
                if (h.Life <= 0f)
                {
                    h.Active = false;
                    if (h.MotePs != null) h.MotePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (h.TipTrail != null) h.TipTrail.Clear();
                    if (h.Root != null) h.Root.SetActive(false);
                    s_harpoons[i] = h;
                    continue;
                }

                Vector3 nextPos = h.Pos + h.Vel * dt;
                Vector3 wallHitPt;
                bool hitStructure = TryHitShipStructure(h.Pos, nextPos, out wallHitPt);
                Vector3 segEnd = hitStructure ? wallHitPt : nextPos;
                Player hitPlayer = CheckSegmentPlayerHit(h.Pos, segEnd, 0.55f);
                if (hitPlayer != null)
                {
                    if (!hitPlayer.InDodge())
                    {
                        ApplyProjectileHitToPlayer(hitPlayer, h.Caster, h.Pos, h.Vel.normalized, h.Damage * 0.75f, h.Damage * 0.25f, true);
                    }
                    SpawnSparkBurst(hitPlayer.GetCenterPoint(), 0.95f);
                    h.Active = false;
                    if (h.MotePs != null) h.MotePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (h.TipTrail != null) h.TipTrail.Clear();
                    if (h.Root != null) h.Root.SetActive(false);
                    s_harpoons[i] = h;
                    continue;
                }
                if (hitStructure)
                {
                    SpawnSparkBurst(wallHitPt, 0.85f);
                    h.Active = false;
                    if (h.MotePs != null) h.MotePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (h.TipTrail != null) h.TipTrail.Clear();
                    if (h.Root != null) h.Root.SetActive(false);
                    s_harpoons[i] = h;
                    continue;
                }

                float waveY = Floating.GetLiquidLevel(nextPos, 1f, LiquidType.All);
                if (nextPos.y < waveY - 0.1f)
                {
                    NativeValheimWaterVfx.SpawnFootstepWaterSplash(new Vector3(nextPos.x, waveY, nextPos.z), 1.0f);
                    h.Active = false;
                    if (h.MotePs != null) h.MotePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (h.TipTrail != null) h.TipTrail.Clear();
                    if (h.Root != null) h.Root.SetActive(false);
                    s_harpoons[i] = h;
                    continue;
                }

                h.Pos = nextPos;
                if (h.Root != null) h.Root.transform.position = h.Pos;
                s_harpoons[i] = h;
            }
        }

        private static void UpdateSoulGeysers(float dt)
        {
            if (s_geysers == null) return;
            for (int i = 0; i < s_geysers.Length; i++)
            {
                if (!s_geysers[i].Active) continue;
                SoulGeyserSlot g = s_geysers[i];
                g.Timer += dt;

                if (g.TargetDeckRoot != null)
                {
                    g.WorldPos = g.TargetDeckRoot.TransformPoint(g.LocalPos);
                }

                if (g.RingRoot != null)
                {
                    g.RingRoot.transform.position = g.WorldPos;
                }

                if (!g.Erupted)
                {
                    float uC = Mathf.Clamp01(g.Timer / 1.80f);
                    float outerDiam = Mathf.Lerp(1.8f, 4.6f, Mathf.SmoothStep(0f, 1f, uC));
                    float innerDiam = Mathf.Lerp(1.2f, 3.0f, uC);
                    if (g.OuterSeal != null)
                    {
                        g.OuterSeal.localScale = new Vector3(outerDiam, 1f, outerDiam);
                        g.OuterSeal.Rotate(0f, dt * 62f, 0f, Space.Self);
                    }
                    if (g.InnerSeal != null)
                    {
                        g.InnerSeal.localScale = new Vector3(innerDiam, 1f, innerDiam);
                        g.InnerSeal.Rotate(0f, -dt * 115f, 0f, Space.Self);
                    }
                    if (g.GlowLight != null)
                    {
                        g.GlowLight.intensity = Mathf.Lerp(0.30f, 0.85f, uC);
                    }
                }
                else
                {
                    float eu = Mathf.Clamp01((g.Timer - 1.80f) / 0.55f);
                    if (g.OuterSeal != null) g.OuterSeal.localScale = new Vector3(Mathf.Lerp(4.6f, 5.4f, eu), 1f, Mathf.Lerp(4.6f, 5.4f, eu));
                    if (g.InnerSeal != null) g.InnerSeal.gameObject.SetActive(false);
                    if (g.VortexSpire != null)
                    {
                        g.VortexSpire.Rotate(0f, dt * 210f, 0f, Space.Self);
                        float wScale = Mathf.Lerp(1.05f, 0.25f, eu);
                        float hScale = Mathf.Lerp(0.35f, 1.25f, Mathf.Clamp01(eu * 2.2f));
                        g.VortexSpire.localScale = new Vector3(wScale, hScale, wScale);
                    }
                    if (g.SpireMat != null && g.SpireMat.HasProperty("_Color"))
                    {
                        g.SpireMat.SetColor("_Color", new Color(0.22f, 0.82f, 1.00f, Mathf.Clamp01((1f - eu) * 0.95f)));
                    }
                    if (g.GlowLight != null)
                    {
                        g.GlowLight.intensity = Mathf.Lerp(1.40f, 0f, eu);
                    }
                }

                if (!g.Erupted && g.Timer >= 1.80f)
                {
                    g.Erupted = true;
                    if (g.ChargeSwirlPs != null) g.ChargeSwirlPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    if (g.EruptPlumePs != null) g.EruptPlumePs.Emit(48);
                    if (g.VortexSpire != null) g.VortexSpire.gameObject.SetActive(true);
                    if (g.Caster != null && g.Caster.GetComponent<AdmiralMorgrimBossController>() != null)
                    {
                        ZakenOriginalL2Audio.PlayZakenSkillShot(g.WorldPos);
                    }
                    else
                    {
                        NaglfarAtmosphereAndAudio.PlayNearbyGeyserBurst(g.WorldPos);
                    }
                    NativeValheimWaterVfx.SpawnCannonballWaterSplash(g.WorldPos);
                    SpawnSparkBurst(g.WorldPos + Vector3.up * 1.1f, 1.6f);

                    if (ZNet.instance != null && ZNet.instance.IsServer())
                    {
                        List<Player> players = Player.GetAllPlayers();
                        for (int pIdx = 0; pIdx < players.Count; pIdx++)
                        {
                            Player p = players[pIdx];
                            if (p == null || p.IsDead() || p.InDodge()) continue;
                            Vector3 d = p.transform.position - g.WorldPos;
                            if (d.y >= -0.65f && d.y <= 2.25f && (d.x * d.x + d.z * d.z) <= 2.35f * 2.35f &&
                                !IsLineBlockedByShipStructure(g.WorldPos + Vector3.up * 0.35f, p.GetCenterPoint()))
                            {
                                ApplyProjectileHitToPlayer(p, g.Caster, g.WorldPos, Vector3.up, g.Damage * 0.55f, g.Damage * 0.45f, true);
                            }
                        }
                    }
                }

                if (g.Timer >= 2.35f)
                {
                    g.Active = false;
                    if (g.ChargeSwirlPs != null) g.ChargeSwirlPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (g.EruptPlumePs != null) g.EruptPlumePs.Clear(true);
                    if (g.VortexSpire != null) g.VortexSpire.gameObject.SetActive(false);
                    if (g.RingRoot != null) g.RingRoot.SetActive(false);
                }
                s_geysers[i] = g;
            }
        }

        private static Player CheckSegmentPlayerHit(Vector3 p0, Vector3 p1, float radius)
        {
            List<Player> players = Player.GetAllPlayers();
            Vector3 seg = p1 - p0;
            float segLenSq = seg.sqrMagnitude;
            float rSq = radius * radius;

            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode()) continue;
                Vector3 center = p.GetCenterPoint();
                float t = (segLenSq > 0.0001f) ? Mathf.Clamp01(Vector3.Dot(center - p0, seg) / segLenSq) : 0f;
                Vector3 closest = p0 + seg * t;
                Vector3 diff = center - closest;
                diff.y *= 0.55f;
                if (diff.sqrMagnitude <= rSq)
                {
                    if (IsLineBlockedByShipStructure(closest, center)) continue;
                    return p;
                }
            }
            return null;
        }

        private static void ApplyProjectileHitToPlayer(
            Player victim,
            Character attacker,
            Vector3 hitPt,
            Vector3 hitDir,
            float pierceOrSlashDmg,
            float frostOrSpiritDmg,
            bool isMorgrimBossAttack)
        {
            if (victim == null || victim.IsDead()) return;
            if (ZNet.instance != null && !ZNet.instance.IsServer()) return;

            HitData hit = new HitData();
            hit.m_point = hitPt;
            hit.m_dir = hitDir;
            hit.m_pushForce = 2.5f;
            hit.m_blockable = true;
            hit.m_dodgeable = true;
            hit.m_damage.m_pierce = pierceOrSlashDmg;
            hit.m_damage.m_frost = frostOrSpiritDmg;
            hit.m_variant = isMorgrimBossAttack ? ZakenHeavyGuardCrushVariant : PirateNoShakeHitVariant;
            if (attacker != null) hit.SetAttacker(attacker);
            float preHp = victim.GetHealth();
            victim.Damage(hit);
            float hpLost = preHp - victim.GetHealth();
            if (isMorgrimBossAttack && hpLost > 0.25f)
            {
                if (attacker == null && hpLost > 0.45f)
                {
                    PathOfTheFallenDebuffBridge.InflictRandomMorgrimDebuff(victim);
                }
                ZakenOriginalL2Audio.PlayZakenHitPlayer(hitPt);
            }
        }
    }

    public class CorsairCombatActor : MonoBehaviour
    {
        private static readonly FieldInfo s_bodyField = AccessTools.Field(typeof(Character), "m_body");

        private Character m_char;
        private Humanoid m_humanoid;
        private Animator m_animator;
        private MonsterAI m_ai;
        private ZNetView m_nview;
        private Rigidbody m_body;
        private NaglfarCrewMember m_crew;
        private AdmiralMorgrimBossController m_boss;
        private SalazarWaterRunner m_waterRunner;
        private ZakenNativeL2Animator m_zakenL2Anim;
        private CompanionNativeL2Animator m_companionL2Anim;

        private bool m_bonesResolved;
        private Transform m_spine1;
        private Transform m_head;
        private Transform m_rightArm;
        private Transform m_rightForeArm;
        private Transform m_leftArm;
        private Transform m_leftForeArm;
        private Transform m_handR;
        private Transform m_handL;
        private string m_validAttackTrigger;
        private bool m_hasBlockingBool;
        private bool m_wasBlockingAnim;
        private bool m_secondComboAnimFired;
        private bool m_zakenHit2Triggered;
        private bool m_zakenVfxBeatDone;
        private bool m_clientRingFired;
        private bool m_harpoonBarrageSpawned;
        private bool m_backRapiersHiddenByBarrage;
        private bool m_currentHitIsLightZaken;
        private bool m_tpVanishDone;
        private bool m_tpJumpDone;
        private bool m_absorbBurstDone;
        private Vector3 m_teleportDest;
        private bool m_hasTeleportDest;
        private float m_spinPrevAngle;

        public Transform CrossbowMuzzle;
        private GameObject m_cannoneerCleaverVisual;
        private GameObject m_parryGleamVisual;
        private GameObject m_valeCastChargeVisual;
        private Transform m_valeCastChargeInner;
        private Transform m_valeCastChargeOuter;

        private CorsairActionId m_action = CorsairActionId.None;
        private int m_actionSeq;
        private float m_actionTimer;
        private float m_actionDuration;
        private bool m_actionHitTriggered;
        private Vector3 m_lungeDir;

        private float m_cdSpecialA;
        private float m_cdSpecialB;
        private float m_cdParry;
        private float m_cdBackstep;
        private float m_crewAttackRecovery;
        private float m_crossbowFireTimer;
        private Player m_aimedTarget;

        public bool IsInParryStance
        {
            get { return m_action == CorsairActionId.ParryStance && m_actionTimer < m_actionDuration; }
        }

        public bool HasHyperArmor
        {
            get
            {
                return m_action == CorsairActionId.AnchorSlam ||
                       m_action == CorsairActionId.AnchorCleave ||
                       m_action == CorsairActionId.ParryStance ||
                       m_action == CorsairActionId.ParryRiposte ||
                       m_action == CorsairActionId.ZakenCrossWave ||
                       m_action == CorsairActionId.ZakenVampiricSpin ||
                       m_action == CorsairActionId.ZakenShadowTeleport ||
                       m_action == CorsairActionId.ZakenVampiricAbsorb ||
                       m_action == CorsairActionId.ZakenAwakeningTaunt;
            }
        }

        public bool IsZakenInSacredDaylight(NaglfarShipController ship)
        {
            if (m_boss == null) return false;
            NaglfarShipController s = (ship != null) ? ship : NaglfarWorldDirector.ActiveShip;
            return s != null && s.IsWithinLitDaylightLantern(transform.position);
        }

        public float GetZakenDaylightDamageFactor(NaglfarShipController ship)
        {
            return IsZakenInSacredDaylight(ship) ? 0.70f : 1.0f;
        }

        public bool IsBusyInCustomAction
        {
            get { return m_action != CorsairActionId.None && m_actionTimer < m_actionDuration; }
        }

        private void Awake()
        {
            m_char = GetComponent<Character>();
            m_humanoid = GetComponent<Humanoid>();
            m_ai = GetComponent<MonsterAI>();
            m_nview = GetComponent<ZNetView>();
            m_crew = GetComponent<NaglfarCrewMember>();
            m_boss = GetComponent<AdmiralMorgrimBossController>();
            m_waterRunner = GetComponent<SalazarWaterRunner>();
            m_zakenL2Anim = GetComponent<ZakenNativeL2Animator>();
            m_companionL2Anim = GetComponent<CompanionNativeL2Animator>();
            m_body = (m_char != null && s_bodyField != null) ? (Rigidbody)s_bodyField.GetValue(m_char) : GetComponent<Rigidbody>();
            // Stagger individual Vale Master casts
            m_crossbowFireTimer = UnityEngine.Random.Range(1.0f, 2.4f);
        }

        private void EnsureBones()
        {
            if (m_bonesResolved) return;
            m_bonesResolved = true;
            VisEquipment ve = GetComponent<VisEquipment>();
            m_animator = GetComponentInChildren<Animator>();
            if (m_animator != null)
            {
                m_animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                m_animator.enabled = true;
                ResolveAnimatorAttackParameters();
            }

            m_spine1 = CorsairWeaponAndCostumeBuilder.FindBone(transform, "Spine1", "Spine2", "Spine");
            m_head = CorsairWeaponAndCostumeBuilder.FindBone(transform, "Head");
            m_rightArm = CorsairWeaponAndCostumeBuilder.FindBone(transform, "RightArm");
            m_rightForeArm = CorsairWeaponAndCostumeBuilder.FindBone(transform, "RightForeArm");
            m_leftArm = CorsairWeaponAndCostumeBuilder.FindBone(transform, "LeftArm");
            m_leftForeArm = CorsairWeaponAndCostumeBuilder.FindBone(transform, "LeftForeArm");
            m_handR = (ve != null && ve.m_rightHand != null) ? ve.m_rightHand : CorsairWeaponAndCostumeBuilder.FindBone(transform, "RightHand");
            m_handL = (ve != null && ve.m_leftHand != null) ? ve.m_leftHand : CorsairWeaponAndCostumeBuilder.FindBone(transform, "LeftHand");

            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Material emberMat = NaglfarGalleonBuilder.GetPBRMaterial("Mat_LanternEmber");
                if (m_companionL2Anim == null && GetComponent<CompanionNativeL2Animator>() == null &&
                    m_crew != null && m_crew.Role == NaglfarCrewRole.Cannoneer && m_handR != null && m_cannoneerCleaverVisual == null)
                {
                    m_cannoneerCleaverVisual = new GameObject("CannoneerDrawnCleaver3D");
                    m_cannoneerCleaverVisual.transform.position = m_handR.position;
                    m_cannoneerCleaverVisual.transform.rotation = Quaternion.LookRotation(transform.forward, transform.up);
                    m_cannoneerCleaverVisual.transform.localScale = Vector3.one * Mathf.Max(0.9f, transform.localScale.x);
                    NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(m_cannoneerCleaverVisual.transform, CorsairWeaponAndCostumeBuilder.ResCleaver);
                    m_cannoneerCleaverVisual.transform.SetParent(m_handR, true);
                    m_cannoneerCleaverVisual.transform.localPosition = Vector3.zero;
                    CorsairBoneScaleNormalizer cleaverNorm = m_cannoneerCleaverVisual.AddComponent<CorsairBoneScaleNormalizer>();
                    cleaverNorm.BaseVisualScale = 0.98f;
                    cleaverNorm.ApplyNormalizedScale();
                    m_cannoneerCleaverVisual.SetActive(false);
                }
            }
        }

        public void StartBossChoreography(CorsairActionId act, float duration, Vector3 dir)
        {
            m_hasTeleportDest = false;
            StartSyncedAction(act, duration, dir);
        }

        public void StartBossBasicSlash(Vector3 dir, float duration)
        {
            StartBossChoreography(CorsairActionId.FencingCombo, duration, dir);
        }

        public void StartBossShadowTeleport(Vector3 destWorldPos, Vector3 faceDirAfterArrival)
        {
            m_teleportDest = destWorldPos;
            m_hasTeleportDest = true;
            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                ZDO z = m_nview.GetZDO();
                z.Set("pir_tppos", destWorldPos);
                z.Set("pir_tpdir", faceDirAfterArrival);
            }
            StartSyncedAction(CorsairActionId.ZakenShadowTeleport, 1.45f, faceDirAfterArrival);
        }

        public void BreakParryStance()
        {
            if (m_action == CorsairActionId.ParryStance)
            {
                StartSyncedAction(CorsairActionId.None, 0f, transform.forward);
                m_cdParry = 7.5f;
                CorsairProjectileAndVfxPool.SpawnSparkBurst(transform.position + Vector3.up * 1.3f, 1.25f);
            }
        }

        private L2CompanionModelId GetCompanionModelId()
        {
            if (m_companionL2Anim == null && m_crew != null)
            {
                m_companionL2Anim = GetComponent<CompanionNativeL2Animator>();
            }
            if (m_companionL2Anim != null) return m_companionL2Anim.ModelId;
            return L2CompanionModelId.PirateZombie;
        }

        private bool IsDollBlader()
        {
            if (m_companionL2Anim == null && m_crew != null)
            {
                m_companionL2Anim = GetComponent<CompanionNativeL2Animator>();
            }
            return m_companionL2Anim != null && m_companionL2Anim.ModelId == L2CompanionModelId.DollBlader;
        }

        public void HandleCrewStartAttackFromAI(Character aiTarget)
        {
            if (m_crew == null || m_boss != null) return;
            if (IsBusyInCustomAction || m_crewAttackRecovery > 0f) return;

            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            Player p = (aiTarget as Player);
            if (p == null || p.IsDead() || p.InGhostMode())
            {
                p = ResolveNearestValidMeleeTarget(ship);
            }
            if (p == null || p.IsDead())
            {
                List<Player> players = Player.GetAllPlayers();
                float bestSq = 3.6f * 3.6f;
                for (int i = 0; i < players.Count; i++)
                {
                    Player cand = players[i];
                    if (cand == null || cand.IsDead() || cand.InGhostMode()) continue;
                    if (Mathf.Abs(cand.transform.position.y - transform.position.y) > 2.65f) continue;
                    Vector3 fd = cand.transform.position - transform.position;
                    fd.y = 0f;
                    if (fd.sqrMagnitude < bestSq)
                    {
                        bestSq = fd.sqrMagnitude;
                        p = cand;
                    }
                }
            }
            if (p == null || p.IsDead()) return;

            Vector3 toP = p.transform.position - transform.position;
            toP.y = 0f;
            float flatDist = toP.magnitude;
            Vector3 dir = (flatDist > 0.02f) ? (toP / flatDist) : transform.forward;

            L2CompanionModelId mid = GetCompanionModelId();
            float maxStartDist = 1.98f;
            float slashDur = 1.70f;
            if (mid == L2CompanionModelId.DollBlader)
            {
                maxStartDist = 1.58f;
                slashDur = 1.95f;
            }
            else if (mid == L2CompanionModelId.PirateZombieCaptain)
            {
                maxStartDist = 2.28f;
                slashDur = 1.80f;
            }
            else if (mid == L2CompanionModelId.ValeMaster)
            {
                maxStartDist = 2.05f;
                slashDur = 1.65f;
            }

            if (flatDist > maxStartDist)
            {
                if (m_ai != null) m_ai.MoveTowards(dir, true);
                return;
            }

            FaceTargetFlat(p.transform.position);
            StartSyncedAction(CorsairActionId.CrewBasicSlash, slashDur, dir);
        }

        public void TriggerParryRiposte(Character attacker)
        {
            m_cdParry = 7.5f;
            Vector3 dir = (attacker != null) ? (attacker.transform.position - transform.position) : transform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            dir.Normalize();
            FaceTargetFlat(transform.position + dir);
            StartSyncedAction(CorsairActionId.ParryRiposte, (m_zakenL2Anim != null) ? 0.88f : ((m_boss == null) ? 1.25f : 0.44f), dir);
        }

        private void ResolveAnimatorAttackParameters()
        {
            if (m_animator == null || m_animator.runtimeAnimatorController == null) return;

            string preferred = null;
            if (m_humanoid != null)
            {
                ItemDrop.ItemData wpn = m_humanoid.GetCurrentWeapon();
                if (wpn != null && wpn.m_shared != null && wpn.m_shared.m_attack != null &&
                    !string.IsNullOrEmpty(wpn.m_shared.m_attack.m_attackAnimation))
                {
                    preferred = wpn.m_shared.m_attack.m_attackAnimation;
                }
            }

            AnimatorControllerParameter[] ps = m_animator.parameters;
            string[] candidates = new string[] { preferred, "swing_longsword", "slash", "swing_axe", "attack", "unarmed_attack" };

            for (int i = 0; i < ps.Length; i++)
            {
                if (ps[i].type == AnimatorControllerParameterType.Bool &&
                    string.Equals(ps[i].name, "blocking", StringComparison.OrdinalIgnoreCase))
                {
                    m_hasBlockingBool = true;
                }
            }

            for (int c = 0; c < candidates.Length; c++)
            {
                if (string.IsNullOrEmpty(candidates[c])) continue;
                for (int i = 0; i < ps.Length; i++)
                {
                    if (ps[i].type == AnimatorControllerParameterType.Trigger &&
                        string.Equals(ps[i].name, candidates[c], StringComparison.OrdinalIgnoreCase))
                    {
                        m_validAttackTrigger = ps[i].name;
                        return;
                    }
                }
            }

            for (int i = 0; i < ps.Length; i++)
            {
                if (ps[i].type == AnimatorControllerParameterType.Trigger)
                {
                    string nl = ps[i].name.ToLowerInvariant();
                    if (nl.Contains("swing") || nl.Contains("slash") || nl.Contains("attack"))
                    {
                        m_validAttackTrigger = ps[i].name;
                        return;
                    }
                }
            }
        }

        private void FireNativeAnimatorForAction(CorsairActionId act)
        {
            if (m_zakenL2Anim == null && m_boss != null)
            {
                m_zakenL2Anim = GetComponent<ZakenNativeL2Animator>();
            }
            if (m_companionL2Anim == null && m_crew != null)
            {
                m_companionL2Anim = GetComponent<CompanionNativeL2Animator>();
            }
            if (m_companionL2Anim != null)
            {
                m_companionL2Anim.PlayActionForCorsairMove(act, m_actionDuration);
                return;
            }
            if (m_zakenL2Anim != null)
            {
                switch (act)
                {
                    case CorsairActionId.None:
                        m_zakenL2Anim.ClearActionClip();
                        break;
                    case CorsairActionId.FencingCombo:
                        m_zakenL2Anim.PlayActionClip(ZakenNativeL2Animator.ClipAtk01, m_actionDuration, false, 0f);
                        break;
                    case CorsairActionId.ParryRiposte:
                        m_zakenL2Anim.PlayActionClip(ZakenNativeL2Animator.ClipAtk01, m_actionDuration, false, 0.28f);
                        break;
                    case CorsairActionId.ZakenShadowTeleport:
                        m_zakenL2Anim.PlayActionClip(ZakenNativeL2Animator.ClipAtk01, m_actionDuration, false, 0.05f);
                        break;
                    case CorsairActionId.FencingLunge:
                        m_zakenL2Anim.PlayActionClip(ZakenNativeL2Animator.ClipSpAtk01, m_actionDuration, false, 0f);
                        break;
                    case CorsairActionId.ParryStance:
                        // Smooth aristocratic rapier flourish instead of snapping 0.50s SpWait01 loop!
                        m_zakenL2Anim.PlayActionClip(ZakenNativeL2Animator.ClipSocial02, m_actionDuration, false, 0.12f);
                        break;
                    case CorsairActionId.ZakenCrossWave:
                        m_zakenL2Anim.PlayActionClip(ZakenNativeL2Animator.ClipSpAtk03, m_actionDuration, false, 0.10f);
                        break;
                    case CorsairActionId.WraithHarpoonBarrage:
                    case CorsairActionId.WraithCrescentCast:
                        m_zakenL2Anim.PlayActionClip(ZakenNativeL2Animator.ClipSpAtk03, m_actionDuration, false, 0f);
                        break;
                    case CorsairActionId.ZakenVampiricSpin:
                        m_zakenL2Anim.PlayActionClip(ZakenNativeL2Animator.ClipSpAtk04, m_actionDuration, false, 0f);
                        break;
                    case CorsairActionId.ZakenVampiricAbsorb:
                        m_zakenL2Anim.PlayActionClip(ZakenNativeL2Animator.ClipSpAtk02, m_actionDuration, false, 0f);
                        break;
                    case CorsairActionId.WraithGeyserCast:
                        m_zakenL2Anim.PlayActionClip(ZakenNativeL2Animator.ClipSocial01, m_actionDuration, false, 0f);
                        break;
                    case CorsairActionId.ZakenAwakeningTaunt:
                        m_zakenL2Anim.PlayActionClip(ZakenNativeL2Animator.ClipSocial02, m_actionDuration, false, 0.15f);
                        break;
                }
                return;
            }

            if (m_animator == null) return;
            m_animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (string.IsNullOrEmpty(m_validAttackTrigger))
            {
                ResolveAnimatorAttackParameters();
            }

            bool wantBlock = (act == CorsairActionId.ParryStance);
            if (m_hasBlockingBool && m_wasBlockingAnim != wantBlock)
            {
                m_wasBlockingAnim = wantBlock;
                m_animator.SetBool("blocking", wantBlock);
            }

            switch (act)
            {
                case CorsairActionId.None:
                    m_animator.speed = 1.0f;
                    break;
                case CorsairActionId.FencingCombo:
                case CorsairActionId.FencingLunge:
                case CorsairActionId.ParryRiposte:
                case CorsairActionId.ZakenCrossWave:
                case CorsairActionId.ZakenVampiricSpin:
                    m_animator.speed = 1.28f;
                    if (!string.IsNullOrEmpty(m_validAttackTrigger)) m_animator.SetTrigger(m_validAttackTrigger);
                    break;
                case CorsairActionId.HookSweep:
                case CorsairActionId.CannoneerMelee:
                case CorsairActionId.WraithCrescentCast:
                    m_animator.speed = 1.15f;
                    if (!string.IsNullOrEmpty(m_validAttackTrigger)) m_animator.SetTrigger(m_validAttackTrigger);
                    break;
                case CorsairActionId.AnchorSlam:
                case CorsairActionId.AnchorCleave:
                    m_animator.speed = 0.88f;
                    if (!string.IsNullOrEmpty(m_validAttackTrigger)) m_animator.SetTrigger(m_validAttackTrigger);
                    break;
                default:
                    m_animator.speed = 1.0f;
                    break;
            }
        }

        private void StartSyncedAction(CorsairActionId act, float duration, Vector3 dir)
        {
            m_action = act;
            m_actionTimer = 0f;
            m_actionDuration = duration;
            m_actionHitTriggered = false;
            m_secondComboAnimFired = false;
            m_zakenHit2Triggered = false;
            m_zakenVfxBeatDone = false;
            m_clientRingFired = false;
            m_harpoonBarrageSpawned = false;
            m_tpVanishDone = false;
            m_tpJumpDone = false;
            m_absorbBurstDone = false;
            m_spinPrevAngle = 0f;
            m_lungeDir = (dir.sqrMagnitude > 0.001f) ? dir.normalized : transform.forward;
            m_actionSeq++;

            FireNativeAnimatorForAction(act);

            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                ZDO z = m_nview.GetZDO();
                z.Set("pir_act", (int)m_action);
                z.Set("pir_aseq", m_actionSeq);
                z.Set("pir_adur", m_actionDuration);
            }
        }

        private static float GetDefaultActionDuration(CorsairActionId act)
        {
            switch (act)
            {
                case CorsairActionId.FencingCombo: return 0.86f;
                case CorsairActionId.FencingLunge: return 0.62f;
                case CorsairActionId.EvasiveBackstep: return 0.28f;
                case CorsairActionId.HookSweep: return 1.75f;
                case CorsairActionId.CrossbowAim: return 1.12f;
                case CorsairActionId.CrossbowFire: return 1.13f;
                case CorsairActionId.CrossbowReload: return 1.20f;
                case CorsairActionId.CannoneerMelee: return 1.70f;
                case CorsairActionId.AnchorSlam: return 2.05f;
                case CorsairActionId.AnchorCleave: return 1.80f;
                case CorsairActionId.ParryStance: return 1.65f;
                case CorsairActionId.ParryRiposte: return 0.44f;
                case CorsairActionId.CrewBasicSlash: return 1.75f;
                case CorsairActionId.WraithCrescentCast: return 1.60f;
                case CorsairActionId.WraithHarpoonBarrage: return 1.85f;
                case CorsairActionId.WraithGeyserCast: return 1.95f;
                case CorsairActionId.ZakenCrossWave: return 1.75f;
                case CorsairActionId.ZakenVampiricSpin: return 2.15f;
                case CorsairActionId.ZakenShadowTeleport: return 1.45f;
                case CorsairActionId.ZakenVampiricAbsorb: return 2.10f;
                case CorsairActionId.ZakenAwakeningTaunt: return 1.85f;
                default: return 0f;
            }
        }

        private void Update()
        {
            if (m_char == null || m_char.IsDead())
            {
                if (m_backRapiersHiddenByBarrage && m_zakenL2Anim != null)
                {
                    m_backRapiersHiddenByBarrage = false;
                    m_zakenL2Anim.SetFloatingBackRapiersVisible(true);
                }
                SetToggleVisuals(false, false);
                if (m_valeCastChargeVisual != null && m_valeCastChargeVisual.activeSelf)
                {
                    m_valeCastChargeVisual.SetActive(false);
                }
                return;
            }

            EnsureBones();
            if (m_animator != null && m_animator.cullingMode != AnimatorCullingMode.AlwaysAnimate)
            {
                m_animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            float dt = Time.deltaTime;
            bool isOwner = (m_nview == null || !m_nview.IsValid() || m_nview.IsOwner());

            if (!isOwner && m_nview != null && m_nview.IsValid())
            {
                ZDO z = m_nview.GetZDO();
                int netSeq = z.GetInt("pir_aseq", 0);
                if (netSeq != m_actionSeq)
                {
                    m_actionSeq = netSeq;
                    m_action = (CorsairActionId)z.GetInt("pir_act", 0);
                    m_actionTimer = 0f;
                    m_actionDuration = z.GetFloat("pir_adur", GetDefaultActionDuration(m_action));
                    m_actionHitTriggered = false;
                    m_secondComboAnimFired = false;
                    m_zakenHit2Triggered = false;
                    m_zakenVfxBeatDone = false;
                    m_harpoonBarrageSpawned = false;
                    m_tpVanishDone = false;
                    m_tpJumpDone = false;
                    m_absorbBurstDone = false;
                    m_spinPrevAngle = 0f;
                    if (m_action == CorsairActionId.ZakenShadowTeleport)
                    {
                        m_teleportDest = z.GetVec3("pir_tppos", transform.position);
                        m_lungeDir = z.GetVec3("pir_tpdir", transform.forward);
                        m_hasTeleportDest = true;
                    }
                    FireNativeAnimatorForAction(m_action);
                }
            }

            if (m_zakenL2Anim != null)
            {
                bool hideBack = CorsairProjectileAndVfxPool.HasActiveUnlaunchedHarpoonsFor(m_char);
                if (hideBack != m_backRapiersHiddenByBarrage)
                {
                    m_backRapiersHiddenByBarrage = hideBack;
                    m_zakenL2Anim.SetFloatingBackRapiersVisible(!hideBack);
                }
            }

            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            bool showCleaver = (m_crew != null && m_crew.Role == NaglfarCrewRole.Cannoneer && ship != null && ship.HasPlayerOnboard());
            bool showParryGleam = (m_action == CorsairActionId.ParryStance);
            SetToggleVisuals(showCleaver, showParryGleam);

            if (m_cdSpecialA > 0f) m_cdSpecialA -= dt;
            if (m_cdSpecialB > 0f) m_cdSpecialB -= dt;
            if (m_cdParry > 0f) m_cdParry -= dt;
            if (m_cdBackstep > 0f) m_cdBackstep -= dt;
            if (m_crewAttackRecovery > 0f && m_action == CorsairActionId.None && (m_char == null || !m_char.InAttack()))
            {
                m_crewAttackRecovery -= dt;
            }
            UpdateValeCastChargeVisual(dt);

            if (m_action != CorsairActionId.None)
            {
                m_actionTimer += dt;
                if (m_zakenL2Anim == null && m_companionL2Anim == null && m_action == CorsairActionId.FencingCombo && !m_secondComboAnimFired && m_actionTimer >= 0.42f)
                {
                    m_secondComboAnimFired = true;
                    FireNativeAnimatorForAction(CorsairActionId.FencingCombo);
                }
                if (m_action == CorsairActionId.ZakenShadowTeleport)
                {
                    TickClientShadowTeleportVfx();
                }
                if (m_action == CorsairActionId.ZakenVampiricAbsorb || m_action == CorsairActionId.ZakenAwakeningTaunt)
                {
                    TickClientZakenCastVfx();
                }
                if (isOwner) TickOwnerActiveAction(dt, ship);
                else if (m_actionTimer >= m_actionDuration)
                {
                    m_action = CorsairActionId.None;
                    FireNativeAnimatorForAction(CorsairActionId.None);
                }
                return;
            }

            if (!isOwner) return;
            if (m_waterRunner != null && m_waterRunner.IsLeapingOrPending) return;
            if (m_boss != null || m_crew == null) return;

            TickCrewRoleCombatDecision(dt, ship);
        }

        private void SetToggleVisuals(bool cleaver, bool parryGleam)
        {
            if (m_cannoneerCleaverVisual != null && m_cannoneerCleaverVisual.activeSelf != cleaver)
            {
                m_cannoneerCleaverVisual.SetActive(cleaver);
            }
            if (m_parryGleamVisual != null && m_parryGleamVisual.activeSelf != parryGleam)
            {
                m_parryGleamVisual.SetActive(parryGleam);
            }
        }

        private void UpdateValeCastChargeVisual(float dt)
        {
            bool wantCharge = (m_crew != null && m_crew.Role == NaglfarCrewRole.Marksman && m_action == CorsairActionId.CrossbowAim);
            if (!wantCharge)
            {
                if (m_valeCastChargeVisual != null && m_valeCastChargeVisual.activeSelf)
                {
                    m_valeCastChargeVisual.SetActive(false);
                }
                return;
            }
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (m_valeCastChargeVisual == null)
            {
                Transform anchor = (CrossbowMuzzle != null) ? CrossbowMuzzle : transform;
                bool isMagma = (m_crew.IsValeMasterVariantA || m_crew.IsPenaltyBarrelSpawn);
                m_valeCastChargeVisual = CorsairProjectileAndVfxPool.BuildValeCastChargeOrb(anchor, isMagma);
                if (m_valeCastChargeVisual != null)
                {
                    if (anchor == transform)
                    {
                        m_valeCastChargeVisual.transform.localPosition = new Vector3(0f, 1.48f, 0.55f);
                    }
                    m_valeCastChargeInner = m_valeCastChargeVisual.transform.Find("ChargeSoulOrb");
                    m_valeCastChargeOuter = m_valeCastChargeVisual.transform.Find("ChargeVortexShell");
                }
            }
            if (m_valeCastChargeVisual == null) return;
            if (!m_valeCastChargeVisual.activeSelf) m_valeCastChargeVisual.SetActive(true);
            float u = Mathf.Clamp01(m_actionTimer / Mathf.Max(0.25f, m_actionDuration));
            float sc = Mathf.Lerp(0.16f, 1.05f, u * u * (3f - 2f * u));
            m_valeCastChargeVisual.transform.localScale = Vector3.one * sc;
            if (m_valeCastChargeInner != null) m_valeCastChargeInner.Rotate(dt * 120f, dt * 210f, 0f, Space.Self);
            if (m_valeCastChargeOuter != null) m_valeCastChargeOuter.Rotate(0f, 0f, dt * -420f, Space.Self);
        }

        private void TickCrewRoleCombatDecision(float dt, NaglfarShipController ship)
        {
            if (ship == null || ship.IsSinking()) return;

            // 1. VALE MASTER / NECROMANCER OF DESTRUCTION (walks into melee while weaving undead green skull bolts)
            if (m_crew.Role == NaglfarCrewRole.Marksman)
            {
                Player meleeTarget = ResolveNearestValidMeleeTarget(ship);
                if (meleeTarget != null && m_cdSpecialA <= 0f && m_crewAttackRecovery <= 0f)
                {
                    Vector3 toM = meleeTarget.transform.position - transform.position;
                    float mVert = Mathf.Abs(toM.y);
                    toM.y = 0f;
                    float mFlat = toM.magnitude;
                    if (mFlat <= 2.15f && mVert <= 1.85f &&
                        !CorsairProjectileAndVfxPool.IsLineBlockedByShipStructure(transform.position + Vector3.up * 1.20f, meleeTarget.GetCenterPoint()))
                    {
                        m_cdSpecialA = 1.65f;
                        FaceTargetFlat(meleeTarget.transform.position);
                        StartSyncedAction(CorsairActionId.CrewBasicSlash, 1.65f, (mFlat > 0.02f) ? (toM / mFlat) : transform.forward);
                        return;
                    }
                }

                Player pTarget = CorsairProjectileAndVfxPool.FindBestVisibleTarget(ship, transform.position, 1.40f, 38f, 18f);
                if (pTarget == null) return;

                Vector3 toPT = pTarget.transform.position - transform.position;
                float dSq = toPT.sqrMagnitude;
                if (!ship.IsChained() && !ship.HasPlayerOnboard() && dSq > 784f) return;
                if (ship.HasPlayerOnboard() && !m_crew.IsPenaltyBarrelSpawn && (m_ai == null || !m_ai.IsAlerted()) && dSq > 24f * 24f) return;

                FaceTargetFlat(pTarget.transform.position);

                toPT.y = 0f;
                float flatCastDist = toPT.magnitude;
                m_crossbowFireTimer -= dt;
                if (m_crossbowFireTimer <= 0f)
                {
                    m_crossbowFireTimer = (flatCastDist <= 8.5f)
                        ? UnityEngine.Random.Range(3.8f, 4.8f)
                        : UnityEngine.Random.Range(2.2f, 3.1f);
                    m_aimedTarget = pTarget;
                    ZakenOriginalL2Audio.PlayValeMasterCastWindup(transform.position + Vector3.up * 1.4f);
                    StartSyncedAction(CorsairActionId.CrossbowAim, 0.98f, (flatCastDist > 0.02f) ? (toPT / flatCastDist) : transform.forward);
                }
                return;
            }

            Player target = ResolveNearestValidMeleeTarget(ship);
            if (target == null) return;

            Vector3 toTarget = target.transform.position - transform.position;
            float vertDiff = Mathf.Abs(toTarget.y);
            toTarget.y = 0f;
            float flatDist = toTarget.magnitude;
            bool tgtInWater = target.IsSwimming() || target.InWater();
            if (vertDiff > (tgtInWater ? 2.65f : 1.75f)) return;
            if (!(tgtInWater && m_waterRunner != null && (m_waterRunner.IsOnOpenWater || m_waterRunner.IsBoardedOnBoat)) &&
                CorsairProjectileAndVfxPool.IsLineBlockedByShipStructure(transform.position + Vector3.up * 1.20f, target.GetCenterPoint())) return;
            Vector3 dir = (flatDist > 0.02f) ? (toTarget / flatDist) : transform.forward;

            if (m_char.InAttack()) return;

            // 2. POWDER CANNONEER (Pirate Zombie)
            if (m_crew.Role == NaglfarCrewRole.Cannoneer)
            {
                if (!ship.HasPlayerOnboard()) return;
                if (flatDist <= 1.98f && m_cdSpecialA <= 0f && m_crewAttackRecovery <= 0f)
                {
                    m_cdSpecialA = 0.85f;
                    FaceTargetFlat(target.transform.position);
                    StartSyncedAction(CorsairActionId.CannoneerMelee, 1.70f, dir);
                }
                return;
            }

            // 3. ABYSSAL BOATSWAIN BRUTE (Pirate Zombie Captain): Parry Stance + Anchor Slam & Cleave
            if (m_crew.Role == NaglfarCrewRole.Boatswain)
            {
                if (flatDist <= 2.85f && m_cdParry <= 0f && target.InAttack())
                {
                    m_cdParry = 7.5f;
                    FaceTargetFlat(target.transform.position);
                    ZakenOriginalL2Audio.PlayCompanionParryGuard(transform.position + Vector3.up * 1.4f);
                    CorsairProjectileAndVfxPool.SpawnSparkBurst(transform.position + Vector3.up * 1.35f + dir * 0.55f, 1.05f);
                    StartSyncedAction(CorsairActionId.ParryStance, 1.35f, dir);
                    return;
                }
                if (m_crewAttackRecovery > 0f) return;
                if (flatDist <= 3.10f && m_cdSpecialA <= 0f)
                {
                    m_cdSpecialA = 5.8f;
                    FaceTargetFlat(target.transform.position);
                    StartSyncedAction(CorsairActionId.AnchorSlam, 2.05f, dir);
                    return;
                }
                if (flatDist <= 2.65f && m_cdSpecialB <= 0f)
                {
                    m_cdSpecialB = 4.8f;
                    FaceTargetFlat(target.transform.position);
                    StartSyncedAction(CorsairActionId.AnchorCleave, 1.80f, dir);
                }
                return;
            }

            // 4. DROWNED BOARDER (Doll Blader) & DECKHAND (Pirate Zombie)
            if (m_crewAttackRecovery > 0f) return;

            bool isDoll = IsDollBlader();
            bool isEdgeBoarder = (m_crew.BoarderSide != 0);
            if (isEdgeBoarder && flatDist <= (isDoll ? 1.62f : 2.05f) && m_cdSpecialB <= 0f)
            {
                m_cdSpecialB = 4.6f;
                FaceTargetFlat(target.transform.position);
                StartSyncedAction(CorsairActionId.HookSweep, isDoll ? 1.75f : 2.00f, dir);
                return;
            }

            float lungeMin = isDoll ? 1.62f : 2.00f;
            float lungeMax = isDoll ? 2.85f : 3.55f;
            if (flatDist >= lungeMin && flatDist <= lungeMax && m_cdSpecialA <= 0f)
            {
                m_cdSpecialA = 4.4f;
                FaceTargetFlat(target.transform.position);
                StartSyncedAction(CorsairActionId.FencingLunge, isDoll ? 2.20f : 2.00f, dir);
                return;
            }

            if (flatDist <= (isDoll ? 1.75f : 2.10f) && m_cdSpecialA <= 1.5f && m_cdBackstep <= 0f && UnityEngine.Random.value < 0.35f)
            {
                m_cdBackstep = 6.2f;
                FaceTargetFlat(target.transform.position);
                StartSyncedAction(CorsairActionId.EvasiveBackstep, 0.34f, -dir);
                return;
            }

            if (flatDist <= (isDoll ? 1.58f : 2.00f) && m_cdSpecialB <= 0f && UnityEngine.Random.value < 0.22f)
            {
                m_cdSpecialB = 2.6f;
                FaceTargetFlat(target.transform.position);
                StartSyncedAction(CorsairActionId.FencingCombo, isDoll ? 2.00f : 1.70f, dir);
            }
        }

        private Player ResolveNearestValidMeleeTarget(NaglfarShipController ship)
        {
            Ship assignedBoat = (m_crew != null) ? m_crew.GetAssignedBoat() : null;
            if (assignedBoat != null && m_waterRunner != null && m_waterRunner.IsBoardedOnBoat)
            {
                return SalazarWaterAndBoardingSystem.FindPlayerOnSpecificBoat(assignedBoat);
            }

            bool onWater = (m_waterRunner != null && m_waterRunner.IsOnOpenWater);
            List<Player> players = Player.GetAllPlayers();
            Player best = null;
            float bestSq = 64f;
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode()) continue;
                if (!onWater && !ship.IsPointInsideOnboardVolume(p.transform.position)) continue;
                float dSq = (p.transform.position - transform.position).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = p;
                }
            }
            return best;
        }

        private void TickOwnerActiveAction(float dt, NaglfarShipController ship)
        {
            if (m_ai != null) m_ai.StopMoving();

            int tier = (m_boss != null) ? m_boss.Tier : ((m_crew != null) ? m_crew.Tier : 1);
            NaglfarTierStats stats = PiratesConfig.GetTierStats(tier);
            float dmgMult = (m_boss != null) ? (stats.BossDamageScale * GetZakenDaylightDamageFactor(ship)) : stats.CrewDamageScale;
            bool inSacredLight = IsZakenInSacredDaylight(ship);
            m_currentHitIsLightZaken = false;

            switch (m_action)
            {
                case CorsairActionId.CrossbowAim:
                    if (m_aimedTarget == null || m_aimedTarget.IsDead())
                    {
                        m_aimedTarget = CorsairProjectileAndVfxPool.FindBestVisibleTarget(ship, transform.position, 1.40f, 42f, 18f);
                    }
                    if (m_aimedTarget != null) FaceTargetFlat(m_aimedTarget.transform.position);
                    if (m_actionTimer >= m_actionDuration)
                    {
                        Vector3 muzPos = (CrossbowMuzzle != null)
                            ? CrossbowMuzzle.position
                            : (transform.position + Vector3.up * 1.40f + transform.forward * 0.75f);
                        Vector3 aimPt = (m_aimedTarget != null)
                            ? m_aimedTarget.GetCenterPoint()
                            : (muzPos + transform.forward * 18f);
                        // Vale Master fires a dark-magic energy crescent instead of a physical iron harpoon bolt
                        bool isL2Comp = (m_companionL2Anim != null || GetComponent<CompanionNativeL2Animator>() != null);
                        if (isL2Comp)
                        {
                            CorsairProjectileAndVfxPool.SpawnValeMasterBolt(m_char, muzPos, aimPt, 25f * dmgMult);
                            StartSyncedAction(CorsairActionId.CrossbowFire, 0.55f, transform.forward);
                        }
                        else
                        {
                            CorsairProjectileAndVfxPool.SpawnCrossbowHarpoonBolt(m_char, muzPos, aimPt, 25f * dmgMult);
                            StartSyncedAction(CorsairActionId.CrossbowFire, 1.13f, transform.forward);
                        }
                    }
                    return;

                case CorsairActionId.CrossbowFire:
                    if (m_actionTimer >= m_actionDuration)
                    {
                        bool isL2CompFire = (m_companionL2Anim != null || GetComponent<CompanionNativeL2Animator>() != null);
                        if (isL2CompFire)
                        {
                            StartSyncedAction(CorsairActionId.None, 0f, transform.forward);
                        }
                        else
                        {
                            StartSyncedAction(CorsairActionId.CrossbowReload, 1.20f, transform.forward);
                        }
                    }
                    return;

                case CorsairActionId.CrewBasicSlash:
                {
                    float durB = Mathf.Max(0.25f, m_actionDuration);
                    float uB = m_actionTimer / durB;
                    L2CompanionModelId mid = GetCompanionModelId();
                    float hitU = 0.69f;
                    float reach = 2.05f;
                    float cone = 95f;
                    float baseDmg = 35f;
                    if (mid == L2CompanionModelId.DollBlader)
                    {
                        hitU = 0.48f;
                        reach = 1.62f;
                        cone = 85f;
                        baseDmg = 34f;
                    }
                    else if (mid == L2CompanionModelId.PirateZombieCaptain)
                    {
                        hitU = 0.73f;
                        reach = 2.35f;
                        cone = 105f;
                        baseDmg = 46f;
                    }
                    else if (mid == L2CompanionModelId.ValeMaster)
                    {
                        hitU = 0.70f;
                    }
                    if (!m_actionHitTriggered && uB >= hitU)
                    {
                        m_actionHitTriggered = true;
                        ZakenOriginalL2Audio.PlayCompanionMeleeSwing(mid, m_action, transform.position + Vector3.up * 1.15f);
                        DealConeMeleeStrike(reach, cone, baseDmg * dmgMult, 0f, 0f, false);
                    }
                    break;
                }

                case CorsairActionId.FencingLunge:
                {
                    float durL = Mathf.Max(0.25f, m_actionDuration);
                    float uL = m_actionTimer / durL;
                    if (m_zakenL2Anim != null)
                    {
                        // 2-beat L2 spatk01 sword-dance lunge (f24 right thrust + f50 dual slash)
                        if (uL >= 0.14f && uL <= 0.34f)
                        {
                            MoveStepClampedToSafeDeck(ship, m_lungeDir * (6.2f * dt));
                        }
                        else if (uL >= 0.42f && uL <= 0.54f)
                        {
                            MoveStepClampedToSafeDeck(ship, m_lungeDir * (3.4f * dt));
                        }
                        if (!m_actionHitTriggered && uL >= 0.24f)
                        {
                            m_actionHitTriggered = true;
                            CorsairProjectileAndVfxPool.SpawnSparkBurst(m_zakenL2Anim.GetRapierTipWorldPos(true), 0.95f);
                            DealConeMeleeStrike(2.95f, 80f, 66f * dmgMult, 0f, 0f, false);
                        }
                        if (!m_zakenHit2Triggered && uL >= 0.50f)
                        {
                            m_zakenHit2Triggered = true;
                            CorsairProjectileAndVfxPool.SpawnSparkBurst(m_zakenL2Anim.GetRapierTipWorldPos(false), 1.05f);
                            DealConeMeleeStrike(3.05f, 100f, 68f * dmgMult, 0f, 0f, false);
                        }
                    }
                    else if (m_boss == null && IsDollBlader())
                    {
                        if (uL >= 0.18f && uL <= 0.46f)
                        {
                            MoveStepClampedToSafeDeck(ship, m_lungeDir * (1.8f * dt));
                        }
                        if (!m_actionHitTriggered && uL >= 0.50f)
                        {
                            m_actionHitTriggered = true;
                            ZakenOriginalL2Audio.PlayCompanionMeleeSwing(GetCompanionModelId(), m_action, transform.position + Vector3.up * 1.15f);
                            DealConeMeleeStrike(1.68f, 75f, 38f * dmgMult, 0f, 0f, false);
                        }
                    }
                    else if (m_boss == null)
                    {
                        if (uL >= 0.16f && uL <= 0.42f)
                        {
                            MoveStepClampedToSafeDeck(ship, m_lungeDir * (2.4f * dt));
                        }
                        if (!m_actionHitTriggered && uL >= 0.45f)
                        {
                            m_actionHitTriggered = true;
                            ZakenOriginalL2Audio.PlayCompanionMeleeSwing(GetCompanionModelId(), m_action, transform.position + Vector3.up * 1.15f);
                            DealConeMeleeStrike(2.15f, 80f, 38f * dmgMult, 0f, 0f, false);
                        }
                    }
                    else
                    {
                        if (uL >= 0.22f && uL <= 0.48f)
                        {
                            MoveStepClampedToSafeDeck(ship, m_lungeDir * (7.8f * dt));
                        }
                        if (!m_actionHitTriggered && uL >= 0.45f)
                        {
                            m_actionHitTriggered = true;
                            DealConeMeleeStrike(2.85f, 75f, 58f * dmgMult, 0f, 0f, false);
                        }
                    }
                    break;
                }

                case CorsairActionId.EvasiveBackstep:
                    MoveStepClampedToSafeDeck(ship, m_lungeDir * (((m_boss == null) ? 4.0f : 5.2f) * dt));
                    break;

                case CorsairActionId.FencingCombo:
                {
                    float durC = Mathf.Max(0.25f, m_actionDuration);
                    float uC = m_actionTimer / durC;
                    if (m_zakenL2Anim != null)
                    {
                        if (uC < 0.25f)
                        {
                            Player aimC = CorsairProjectileAndVfxPool.FindBestVisibleTarget(ship, transform.position, 1.25f, 8f, 1.75f);
                            if (aimC != null) FaceTargetFlat(aimC.transform.position);
                        }
                        if (!m_actionHitTriggered && uC >= 0.45f)
                        {
                            m_actionHitTriggered = true;
                            m_currentHitIsLightZaken = true;
                            CorsairProjectileAndVfxPool.SpawnSparkBurst(m_zakenL2Anim.GetRapierTipWorldPos(true), 0.90f);
                            DealConeMeleeStrike(2.80f, 95f, 52f * dmgMult, 0f, 0f, false);
                        }
                        if (!m_zakenHit2Triggered && uC >= 0.64f)
                        {
                            m_zakenHit2Triggered = true;
                            m_currentHitIsLightZaken = true;
                            CorsairProjectileAndVfxPool.SpawnSparkBurst(m_zakenL2Anim.GetRapierTipWorldPos(false), 0.95f);
                            DealConeMeleeStrike(2.85f, 110f, 52f * dmgMult, 0f, 0f, false);
                        }
                    }
                    else if (m_boss == null && IsDollBlader())
                    {
                        float hit1T = durC * 0.48f;
                        float hit2T = durC * 0.61f;
                        if (!m_actionHitTriggered && m_actionTimer >= hit1T)
                        {
                            m_actionHitTriggered = true;
                            ZakenOriginalL2Audio.PlayCompanionMeleeSwing(GetCompanionModelId(), m_action, transform.position + Vector3.up * 1.15f);
                            DealConeMeleeStrike(1.65f, 85f, 34f * dmgMult, 0f, 0f, false);
                        }
                        if (m_actionTimer >= hit2T && m_actionTimer - dt < hit2T)
                        {
                            ZakenOriginalL2Audio.PlayCompanionMeleeSwing(GetCompanionModelId(), m_action, transform.position + Vector3.up * 1.15f);
                            DealConeMeleeStrike(1.68f, 95f, 36f * dmgMult, 0f, 0f, false);
                        }
                    }
                    else if (m_boss == null)
                    {
                        float hit1T = durC * 0.31f;
                        float hit2T = durC * 0.69f;
                        if (!m_actionHitTriggered && m_actionTimer >= hit1T)
                        {
                            m_actionHitTriggered = true;
                            ZakenOriginalL2Audio.PlayCompanionMeleeSwing(GetCompanionModelId(), m_action, transform.position + Vector3.up * 1.15f);
                            DealConeMeleeStrike(2.05f, 95f, 34f * dmgMult, 0f, 0f, false);
                        }
                        if (m_actionTimer >= hit2T && m_actionTimer - dt < hit2T)
                        {
                            ZakenOriginalL2Audio.PlayCompanionMeleeSwing(GetCompanionModelId(), m_action, transform.position + Vector3.up * 1.15f);
                            DealConeMeleeStrike(2.10f, 100f, 36f * dmgMult, 0f, 0f, false);
                        }
                    }
                    else
                    {
                        float hit1T = durC * 0.32f;
                        float hit2T = durC * 0.68f;
                        if (!m_actionHitTriggered && m_actionTimer >= hit1T)
                        {
                            m_actionHitTriggered = true;
                            DealConeMeleeStrike(2.65f, 95f, 50f * dmgMult, 0f, 0f, false);
                        }
                        if (m_actionTimer >= hit2T && m_actionTimer - dt < hit2T)
                        {
                            DealConeMeleeStrike(2.75f, 105f, 54f * dmgMult, 0f, 0f, false);
                        }
                    }
                    break;
                }

                case CorsairActionId.HookSweep:
                {
                    float uH = m_actionTimer / Mathf.Max(0.25f, m_actionDuration);
                    if (m_boss == null)
                    {
                        bool isDoll = IsDollBlader();
                        if (!m_actionHitTriggered && uH >= (isDoll ? 0.71f : 0.45f))
                        {
                            m_actionHitTriggered = true;
                            ZakenOriginalL2Audio.PlayCompanionMeleeSwing(GetCompanionModelId(), m_action, transform.position + Vector3.up * 1.15f);
                            DealConeMeleeStrike(isDoll ? 1.68f : 2.10f, 95f, 30f * dmgMult, 0f, 0f, true);
                        }
                    }
                    else if (!m_actionHitTriggered && m_actionTimer >= 0.32f)
                    {
                        m_actionHitTriggered = true;
                        DealConeMeleeStrike(2.35f, 105f, 30f * dmgMult, 0f, 0f, true);
                    }
                    break;
                }

                case CorsairActionId.CannoneerMelee:
                {
                    float uCan = m_actionTimer / Mathf.Max(0.25f, m_actionDuration);
                    if (m_boss == null)
                    {
                        if (!m_actionHitTriggered && uCan >= 0.69f)
                        {
                            m_actionHitTriggered = true;
                            ZakenOriginalL2Audio.PlayCompanionMeleeSwing(GetCompanionModelId(), m_action, transform.position + Vector3.up * 1.15f);
                            DealConeMeleeStrike(2.05f, 90f, 32f * dmgMult, 0f, 14f * dmgMult, false);
                        }
                    }
                    else if (!m_actionHitTriggered && m_actionTimer >= 0.30f)
                    {
                        m_actionHitTriggered = true;
                        DealConeMeleeStrike(2.20f, 90f, 32f * dmgMult, 0f, 14f * dmgMult, false);
                    }
                    break;
                }

                case CorsairActionId.AnchorSlam:
                {
                    float uSlam = m_actionTimer / Mathf.Max(0.25f, m_actionDuration);
                    bool readySlam = (m_boss == null) ? (uSlam >= 0.55f) : (m_actionTimer >= 0.82f);
                    if (!m_actionHitTriggered && readySlam)
                    {
                        m_actionHitTriggered = true;
                        Vector3 slamPt = transform.position + transform.forward * ((m_boss == null) ? 1.35f : 1.55f);
                        Vector3 hitWall;
                        if (CorsairProjectileAndVfxPool.TryHitShipStructure(transform.position + Vector3.up * 0.90f, slamPt + Vector3.up * 0.90f, out hitWall))
                        {
                            slamPt = new Vector3(hitWall.x, transform.position.y, hitWall.z);
                        }
                        ZakenOriginalL2Audio.PlayCompanionMeleeSwing(L2CompanionModelId.PirateZombieCaptain, CorsairActionId.AnchorSlam, slamPt + Vector3.up * 0.8f);
                        ZakenOriginalL2Audio.PlayCompanionAnchorSlamImpact(slamPt);
                        NativeValheimWaterVfx.SpawnFootstepWaterSplash(slamPt, 1.05f);
                        CorsairProjectileAndVfxPool.SpawnSparkBurst(slamPt + Vector3.up * 0.25f, 1.35f);
                        DealRadialDeckShockwave(slamPt, (m_boss == null) ? 2.65f : 3.45f, 44f * dmgMult, 32f * dmgMult);
                    }
                    break;
                }

                case CorsairActionId.AnchorCleave:
                {
                    float uCl = m_actionTimer / Mathf.Max(0.25f, m_actionDuration);
                    bool readyCl = (m_boss == null) ? (uCl >= 0.48f) : (m_actionTimer >= 0.64f);
                    if (!m_actionHitTriggered && readyCl)
                    {
                        m_actionHitTriggered = true;
                        if (m_boss == null) ZakenOriginalL2Audio.PlayCompanionMeleeSwing(GetCompanionModelId(), m_action, transform.position + Vector3.up * 1.2f);
                        DealConeMeleeStrike((m_boss == null) ? 2.60f : 3.05f, (m_boss == null) ? 205f : 250f, 54f * dmgMult, 20f * dmgMult, 0f, false);
                    }
                    break;
                }

                case CorsairActionId.ParryRiposte:
                {
                    float uRip = m_actionTimer / Mathf.Max(0.25f, m_actionDuration);
                    bool readyRip = (m_zakenL2Anim != null)
                        ? (m_actionTimer >= 0.24f)
                        : ((m_boss == null) ? (uRip >= 0.66f) : (m_actionTimer >= 0.18f));
                    if (!m_actionHitTriggered && readyRip)
                    {
                        m_actionHitTriggered = true;
                        m_currentHitIsLightZaken = (m_boss != null);
                        if (m_boss == null) ZakenOriginalL2Audio.PlayCompanionMeleeSwing(GetCompanionModelId(), m_action, transform.position + Vector3.up * 1.3f);
                        DealConeMeleeStrike((m_boss == null) ? 2.35f : 2.85f, 115f, 56f * dmgMult, 0f, 0f, false);
                    }
                    break;
                }

                case CorsairActionId.ZakenCrossWave:
                {
                    float uW = m_actionTimer / Mathf.Max(0.25f, m_actionDuration);
                    if (uW < 0.22f)
                    {
                        Player trackTgt = CorsairProjectileAndVfxPool.FindBestVisibleTarget(ship, transform.position, 1.30f, 42f, 25f);
                        if (trackTgt != null)
                        {
                            FaceTargetFlat(trackTgt.transform.position);
                            Vector3 td = trackTgt.transform.position - transform.position;
                            td.y = 0f;
                            if (td.sqrMagnitude > 0.01f) m_lungeDir = td.normalized;
                        }
                    }
                    if (!m_zakenVfxBeatDone && uW >= 0.24f)
                    {
                        m_zakenVfxBeatDone = true;
                        Vector3 leadOrig = transform.position + Vector3.up * 1.30f + transform.forward * 0.45f;
                        Player leadTgt = CorsairProjectileAndVfxPool.FindBestVisibleTarget(ship, transform.position, 1.30f, 42f, 25f);
                        Vector3 leadAim = (leadTgt != null) ? leadTgt.GetCenterPoint() : (leadOrig + transform.forward * 14f);
                        CorsairProjectileAndVfxPool.SpawnSparkBurst(leadOrig, 1.15f);
                        CorsairProjectileAndVfxPool.SpawnSingleZakenWave(m_char, leadOrig, leadAim, 62f * dmgMult);
                    }
                    if (!m_actionHitTriggered && uW >= 0.64f)
                    {
                        m_actionHitTriggered = true;
                        Vector3 waveOrig = transform.position + Vector3.up * 1.30f + transform.forward * 0.45f;
                        Player waveTgt = CorsairProjectileAndVfxPool.FindBestVisibleTarget(ship, transform.position, 1.30f, 42f, 25f);
                        Vector3 waveAim = (waveTgt != null) ? waveTgt.GetCenterPoint() : (waveOrig + transform.forward * 14f);
                        CorsairProjectileAndVfxPool.SpawnSparkBurst(waveOrig, 1.45f);
                        CorsairProjectileAndVfxPool.SpawnZakenCrossWave(m_char, waveOrig, waveAim, 68f * dmgMult);
                        DealConeMeleeStrike(2.55f, 110f, 64f * dmgMult, 0f, 0f, false);
                    }
                    break;
                }

                case CorsairActionId.ZakenVampiricSpin:
                {
                    // Native L2 spatk04 already performs the leap & full -360° spin on Bip01!
                    // Only apply manual transform spin if falling back without ZakenNativeL2Animator.
                    if (m_zakenL2Anim == null)
                    {
                        float spinU = Mathf.Clamp01((m_actionTimer - 0.08f) / 0.56f);
                        float curSpinDeg = Mathf.SmoothStep(0f, 360f, spinU);
                        float deltaDeg = curSpinDeg - m_spinPrevAngle;
                        m_spinPrevAngle = curSpinDeg;
                        if (Mathf.Abs(deltaDeg) > 0.01f)
                        {
                            transform.rotation = Quaternion.AngleAxis(deltaDeg, Vector3.up) * transform.rotation;
                        }
                    }
                    float uS = m_actionTimer / Mathf.Max(0.25f, m_actionDuration);
                    if (!m_actionHitTriggered && uS >= 0.46f)
                    {
                        m_actionHitTriggered = true;
                        CorsairProjectileAndVfxPool.SpawnSparkBurst(transform.position + Vector3.up * 1.45f, 1.95f);
                        int drained = DealConeMeleeStrikeWithHitCount(3.55f, 360f, 70f * dmgMult, 0f, 0f, false);
                        if (!inSacredLight && drained > 0 && m_char != null && !m_char.IsDead())
                        {
                            float heal = m_char.GetMaxHealth() * 0.015f;
                            m_char.SetHealth(Mathf.Min(m_char.GetMaxHealth(), m_char.GetHealth() + heal));
                        }
                    }
                    if (!m_zakenVfxBeatDone && uS >= 0.71f)
                    {
                        m_zakenVfxBeatDone = true;
                        CorsairProjectileAndVfxPool.SpawnSparkBurst(transform.position + Vector3.up * 0.35f, 1.25f);
                    }
                    break;
                }

                case CorsairActionId.ZakenShadowTeleport:
                {
                    if (!m_actionHitTriggered && m_actionTimer >= 0.62f)
                    {
                        m_actionHitTriggered = true;
                        CorsairProjectileAndVfxPool.SpawnSparkBurst(transform.position + Vector3.up * 1.15f + transform.forward * 0.6f, 1.55f);
                        DealConeMeleeStrike(2.95f, 120f, 70f * dmgMult, 0f, 0f, false);
                    }
                    break;
                }

                case CorsairActionId.ZakenVampiricAbsorb:
                {
                    float uA = m_actionTimer / Mathf.Max(0.25f, m_actionDuration);
                    if (!m_absorbBurstDone && uA >= 0.08f)
                    {
                        m_absorbBurstDone = true;
                        ZakenOriginalL2Audio.PlayZakenSkillCast(transform.position);
                        CorsairProjectileAndVfxPool.SpawnPowderSmokeBurst(transform.position + Vector3.up * 1.0f, Vector3.up, 2.0f);
                    }
                    if (!m_actionHitTriggered && uA >= 0.50f)
                    {
                        m_actionHitTriggered = true;
                        ZakenOriginalL2Audio.PlayZakenSkillShot(transform.position);
                        int drainedCnt = DealVampiricAbsorbDrain(5.2f, 44f * dmgMult, 24f * dmgMult);
                        if (!inSacredLight && drainedCnt > 0 && m_char != null && !m_char.IsDead())
                        {
                            float healPct = Mathf.Min(0.075f, drainedCnt * 0.025f);
                            float heal = m_char.GetMaxHealth() * healPct;
                            m_char.SetHealth(Mathf.Min(m_char.GetMaxHealth(), m_char.GetHealth() + heal));
                        }
                        CorsairProjectileAndVfxPool.SpawnDeckPulseRing(transform, transform.position + Vector3.up * 0.06f, 10.4f, 11.2f, 0.28f);
                        CorsairProjectileAndVfxPool.SpawnSparkBurst(transform.position + Vector3.up * 1.85f, 2.1f);
                    }
                    break;
                }

                case CorsairActionId.WraithHarpoonBarrage:
                {
                    float uH = m_actionTimer / Mathf.Max(0.25f, m_actionDuration);
                    if (uH < 0.14f)
                    {
                        Player hTgt = CorsairProjectileAndVfxPool.FindBestVisibleTarget(ship, transform.position, 1.30f, 42f, 25f);
                        if (hTgt != null) FaceTargetFlat(hTgt.transform.position);
                    }
                    if (!m_harpoonBarrageSpawned && uH >= 0.12f)
                    {
                        m_harpoonBarrageSpawned = true;
                        CorsairProjectileAndVfxPool.SpawnAbyssalHarpoonFan(m_char, 62f * dmgMult);
                    }
                    break;
                }

                case CorsairActionId.ZakenAwakeningTaunt:
                {
                    float uT = m_actionTimer / Mathf.Max(0.25f, m_actionDuration);
                    if (!m_actionHitTriggered && uT >= 0.45f)
                    {
                        m_actionHitTriggered = true;
                        DealRadialDeckShockwave(transform.position, 4.6f, 64f * dmgMult, 0f);
                        CorsairProjectileAndVfxPool.SpawnSparkBurst(transform.position + Vector3.up * 1.35f, 2.2f);
                    }
                    break;
                }

                case CorsairActionId.WraithGeyserCast:
                    break;
            }

            if (m_actionTimer >= m_actionDuration)
            {
                if (m_boss == null && m_crew != null)
                {
                    if (m_action == CorsairActionId.FencingCombo ||
                        m_action == CorsairActionId.FencingLunge ||
                        m_action == CorsairActionId.HookSweep ||
                        m_action == CorsairActionId.CannoneerMelee ||
                        m_action == CorsairActionId.AnchorSlam ||
                        m_action == CorsairActionId.AnchorCleave ||
                        m_action == CorsairActionId.ParryRiposte ||
                        m_action == CorsairActionId.CrewBasicSlash)
                    {
                        m_crewAttackRecovery = (m_crew.Role == NaglfarCrewRole.Boatswain) ? 0.38f : 0.28f;
                    }
                }
                StartSyncedAction(CorsairActionId.None, 0f, transform.forward);
            }
        }

        private void MoveStepClampedToSafeDeck(NaglfarShipController ship, Vector3 worldDelta)
        {
            if (m_body == null || m_body.isKinematic) return;
            Vector3 next = m_body.position + worldDelta;

            Ship boat = (m_crew != null) ? m_crew.GetAssignedBoat() : null;
            if (boat != null && m_waterRunner != null && m_waterRunner.IsBoardedOnBoat)
            {
                m_body.position = next;
                transform.position = next;
                SalazarWaterAndBoardingSystem.KeepBoarderInsideBoatRails(boat, m_body, transform);
                return;
            }

            if (ship != null && ship.IsPointInsideOnboardVolume(m_body.position))
            {
                Vector3 curLocal = ship.WorldToDesignLocal(m_body.position);
                Vector3 lp = ship.WorldToDesignLocal(next);
                if (curLocal.y < 3.10f && curLocal.z < -15.0f)
                {
                    // Inside sunken Captain's Cabin: keep clear of furniture & breached starboard stern cliff
                    lp.x = Mathf.Clamp(lp.x, -4.60f, 5.20f);
                    float minCabZ = (lp.x > 1.6f) ? -29.0f : -33.2f;
                    lp.z = Mathf.Clamp(lp.z, minCabZ, -17.8f);
                }
                else if (curLocal.z > 20.8f && curLocal.y >= 3.55f)
                {
                    // Tapered Forecastle / V-Bow clamp
                    lp.z = Mathf.Clamp(lp.z, 21.6f, 37.2f);
                    float maxBowX = (lp.z > 23.0f) ? Mathf.Max(1.1f, 7.6f - (lp.z - 23.0f) * 0.44f) : 7.6f;
                    lp.x = Mathf.Clamp(lp.x, -maxBowX, maxBowX);
                }
                else if (curLocal.y < 4.10f && curLocal.z >= -14.8f)
                {
                    // Prevent lunging/backstepping from Main Deck down into the cabin stairwell
                    lp.x = Mathf.Clamp(lp.x, -9.6f, 9.6f);
                    lp.z = Mathf.Clamp(lp.z, -14.2f, 20.2f);
                }
                else if (curLocal.y >= 4.10f && curLocal.y < 6.40f)
                {
                    // Keep Quarterdeck lunges safely between front & aft railings
                    lp.x = Mathf.Clamp(lp.x, -9.6f, 9.6f);
                    lp.z = Mathf.Clamp(lp.z, -27.2f, -15.8f);
                }
                else
                {
                    lp.x = Mathf.Clamp(lp.x, -9.6f, 9.6f);
                    lp.z = Mathf.Clamp(lp.z, -33.5f, 32.0f);
                }
                next = ship.DesignLocalToWorld(lp);
                next.y = m_body.position.y;
                m_body.position = next;
                transform.position = next;
            }
        }

        private void DealConeMeleeStrike(float reach, float fullConeDeg, float slashDmg, float bluntDmg, float fireDmg, bool applyHookSlow)
        {
            DealConeMeleeStrikeWithHitCount(reach, fullConeDeg, slashDmg, bluntDmg, fireDmg, applyHookSlow);
        }

        private int DealConeMeleeStrikeWithHitCount(float reach, float fullConeDeg, float slashDmg, float bluntDmg, float fireDmg, bool applyHookSlow)
        {
            int unblockedHits = 0;
            float halfCone = fullConeDeg * 0.5f;
            List<Player> players = Player.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode() || p.InDodge()) continue;
                Vector3 delta = p.transform.position - transform.position;
                bool targetInWater = p.IsSwimming() || p.InWater();
                float maxVert = targetInWater ? 2.65f : 1.75f;
                if (Mathf.Abs(delta.y) > maxVert) continue;
                bool bypassGunwale = targetInWater && m_waterRunner != null && (m_waterRunner.IsOnOpenWater || m_waterRunner.IsBoardedOnBoat);
                if (!bypassGunwale && CorsairProjectileAndVfxPool.IsLineBlockedByShipStructure(transform.position + Vector3.up * 1.15f, p.GetCenterPoint())) continue;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > reach) continue;
                if (fullConeDeg < 355f && dist > 0.25f && Vector3.Angle(transform.forward, delta / dist) > halfCone) continue;

                HitData hit = new HitData();
                hit.m_point = p.GetCenterPoint();
                hit.m_dir = (dist > 0.05f) ? (delta / dist) : transform.forward;
                hit.m_pushForce = 2.5f;
                hit.m_staggerMultiplier = 1.0f;
                hit.m_blockable = true;
                hit.m_dodgeable = true;
                hit.m_damage.m_slash = slashDmg;
                hit.m_damage.m_blunt = bluntDmg;
                hit.m_damage.m_fire = fireDmg;
                hit.m_variant = (m_boss != null)
                    ? (m_currentHitIsLightZaken ? CorsairProjectileAndVfxPool.ZakenLightHitVariant : CorsairProjectileAndVfxPool.ZakenHeavyGuardCrushVariant)
                    : CorsairProjectileAndVfxPool.PirateNoShakeHitVariant;
                hit.SetAttacker(m_char);

                float preHp = p.GetHealth();
                p.Damage(hit);
                if ((preHp - p.GetHealth()) > 0.25f)
                {
                    unblockedHits++;
                    if (m_boss != null)
                    {
                        ZakenOriginalL2Audio.PlayZakenHitPlayer(p.GetCenterPoint());
                    }
                    else
                    {
                        bool heavyCompHit = (m_action == CorsairActionId.AnchorSlam || m_action == CorsairActionId.AnchorCleave || m_action == CorsairActionId.ParryRiposte);
                        ZakenOriginalL2Audio.PlayCompanionMeleeHitPlayer(GetCompanionModelId(), heavyCompHit, p.GetCenterPoint());
                    }
                    if (applyHookSlow)
                    {
                        PathOfTheFallenDebuffBridge.InflictBoarderHookSlow(p);
                    }
                }
            }
            return unblockedHits;
        }

        private void DealRadialDeckShockwave(Vector3 center, float radius, float slashDmg, float bluntDmg)
        {
            List<Player> players = Player.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode() || p.InDodge()) continue;
                Vector3 delta = p.transform.position - center;
                if (Mathf.Abs(delta.y) > 1.45f) continue;
                if (CorsairProjectileAndVfxPool.IsLineBlockedByShipStructure(center + Vector3.up * 0.90f, p.GetCenterPoint())) continue;
                delta.y = 0f;
                if (delta.sqrMagnitude > radius * radius) continue;

                HitData hit = new HitData();
                hit.m_point = p.GetCenterPoint();
                hit.m_dir = (delta.sqrMagnitude > 0.01f) ? delta.normalized : transform.forward;
                hit.m_pushForce = 0f;
                hit.m_blockable = true;
                hit.m_dodgeable = true;
                hit.m_damage.m_slash = slashDmg;
                hit.m_damage.m_blunt = bluntDmg;
                hit.m_variant = (m_boss != null) ? CorsairProjectileAndVfxPool.ZakenHeavyGuardCrushVariant : CorsairProjectileAndVfxPool.PirateNoShakeHitVariant;
                hit.SetAttacker(m_char);
                float preHpR = p.GetHealth();
                p.Damage(hit);
                if (m_boss != null && (preHpR - p.GetHealth()) > 0.25f)
                {
                    ZakenOriginalL2Audio.PlayZakenHitPlayer(p.GetCenterPoint());
                }
                else if (m_boss == null && (preHpR - p.GetHealth()) > 0.25f)
                {
                    ZakenOriginalL2Audio.PlayCompanionMeleeHitPlayer(GetCompanionModelId(), true, p.GetCenterPoint());
                }
            }
        }

        private void TickClientZakenCastVfx()
        {
            if (m_clientRingFired || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            float u = m_actionTimer / Mathf.Max(0.25f, m_actionDuration);
            if (m_action == CorsairActionId.ZakenVampiricAbsorb && u >= 0.08f)
            {
                m_clientRingFired = true;
                CorsairProjectileAndVfxPool.SpawnDeckPulseRing(transform, transform.position + Vector3.up * 0.06f, 1.4f, 10.4f, 0.92f);
            }
            else if (m_action == CorsairActionId.ZakenAwakeningTaunt && u >= 0.45f)
            {
                m_clientRingFired = true;
                CorsairProjectileAndVfxPool.SpawnDeckPulseRing(transform, transform.position + Vector3.up * 0.06f, 1.2f, 9.6f, 0.45f);
            }
        }

        private void TickClientShadowTeleportVfx()
        {
            if (!m_tpVanishDone && m_actionTimer >= 0.05f)
            {
                m_tpVanishDone = true;
                ZakenOriginalL2Audio.PlayZakenTeleport(transform.position);
                SpawnShadowBatsAndMistBurst(transform.position + Vector3.up * 1.1f);
            }
            if (!m_tpJumpDone && m_actionTimer >= 0.22f)
            {
                m_tpJumpDone = true;
                if (m_hasTeleportDest)
                {
                    if (m_body != null && !m_body.isKinematic)
                    {
                        m_body.position = m_teleportDest;
                        m_body.velocity = Vector3.zero;
                    }
                    transform.position = m_teleportDest;
                    Vector3 flatDir = m_lungeDir;
                    flatDir.y = 0f;
                    if (flatDir.sqrMagnitude > 0.001f)
                    {
                        FaceTargetFlat(transform.position + flatDir.normalized);
                    }
                }
                SpawnShadowBatsAndMistBurst(transform.position + Vector3.up * 1.1f);
            }
        }

        public static void SpawnShadowBatsAndMistBurst(Vector3 center)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            CorsairProjectileAndVfxPool.SpawnPowderSmokeBurst(center, Vector3.up, 2.2f);
            CorsairProjectileAndVfxPool.SpawnPowderSmokeBurst(center + Vector3.right * 0.45f, (Vector3.right + Vector3.up * 0.7f), 1.3f);
            CorsairProjectileAndVfxPool.SpawnPowderSmokeBurst(center - Vector3.right * 0.45f, (-Vector3.right + Vector3.up * 0.7f), 1.3f);
            CorsairProjectileAndVfxPool.SpawnSparkBurst(center + Vector3.up * 0.25f, 1.4f);
        }

        private int DealVampiricAbsorbDrain(float radius, float slashDmg, float frostDmg)
        {
            int hits = 0;
            List<Player> players = Player.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode() || p.InDodge()) continue;
                Vector3 delta = p.transform.position - transform.position;
                if (Mathf.Abs(delta.y) > 1.75f) continue;
                if (CorsairProjectileAndVfxPool.IsLineBlockedByShipStructure(transform.position + Vector3.up * 1.15f, p.GetCenterPoint())) continue;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > radius) continue;

                HitData hit = new HitData();
                hit.m_point = p.GetCenterPoint();
                hit.m_dir = (dist > 0.05f) ? (delta / dist) : transform.forward;
                hit.m_pushForce = 1.5f;
                hit.m_blockable = true;
                hit.m_dodgeable = true;
                hit.m_damage.m_slash = slashDmg;
                hit.m_damage.m_frost = frostDmg;
                hit.m_variant = (m_boss != null) ? CorsairProjectileAndVfxPool.ZakenHeavyGuardCrushVariant : CorsairProjectileAndVfxPool.PirateNoShakeHitVariant;
                hit.SetAttacker(m_char);

                float preHp = p.GetHealth();
                p.Damage(hit);
                if ((preHp - p.GetHealth()) > 0.25f)
                {
                    hits++;
                    if (m_boss != null)
                    {
                        ZakenOriginalL2Audio.PlayZakenHitPlayer(p.GetCenterPoint());
                    }
                    Vector3 toBoss = (transform.position - p.transform.position);
                    toBoss.y = 0.25f;
                    CorsairProjectileAndVfxPool.SpawnPowderSmokeBurst(p.GetCenterPoint(), toBoss.normalized, 1.35f);
                    CorsairProjectileAndVfxPool.SpawnSparkBurst(p.GetCenterPoint(), 1.2f);
                }
            }
            return hits;
        }

        private void FaceTargetFlat(Vector3 targetPos)
        {
            Vector3 d = targetPos - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f)
            {
                Vector3 n = d.normalized;
                if (m_char != null) m_char.SetLookDir(n, 0f);
                transform.rotation = Quaternion.LookRotation(n, Vector3.up);
            }
        }

        private void LateUpdate()
        {
            if (m_char == null || m_char.IsDead()) return;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            // Zaken and his 4 companions are driven 100% by native L2 skeletons & animations (zero procedural arm IK!)
            if (m_zakenL2Anim != null || (m_boss != null && GetComponent<ZakenNativeL2Animator>() != null) ||
                m_companionL2Anim != null || GetComponent<CompanionNativeL2Animator>() != null)
            {
                return;
            }
            EnsureBones();

            Vector3 rAx = transform.right;
            Vector3 uAx = transform.up;
            Vector3 fAx = transform.forward;

            // Twist-free shortest-arc arm IK ONLY for crossbow carry/aim, Phase-2 Zaken flight guard, and offhand dual-blade slashes!
            // Primary sword/axe swings & locomotion are driven 100% by Valheim's real full-body Humanoid Animator!
            if (m_action == CorsairActionId.None)
            {
                if (m_crew != null && m_crew.Role == NaglfarCrewRole.Marksman)
                {
                    // Natural waist/chest crossbow carry: upper arms hang DOWN along ribs (-0.86 up), forearms bend forward!
                    PoseArmChainTwistFree(
                        m_rightArm, m_rightForeArm, m_handR,
                        rAx * 0.26f - uAx * 0.88f + fAx * 0.34f,
                        -rAx * 0.14f - uAx * 0.12f + fAx * 0.96f,
                        0.58f);
                    PoseArmChainTwistFree(
                        m_leftArm, m_leftForeArm, m_handL,
                        -rAx * 0.24f - uAx * 0.84f + fAx * 0.44f,
                        rAx * 0.34f - uAx * 0.06f + fAx * 0.92f,
                        0.58f);
                }
                else if (m_boss != null && m_boss.IsInWraithPhase)
                {
                    float hover = Mathf.Sin(Time.time * 2.2f) * 0.08f;
                    PoseArmChainTwistFree(
                        m_rightArm, m_rightForeArm, m_handR,
                        rAx * 0.42f - uAx * (0.78f - hover) + fAx * 0.26f,
                        rAx * 0.14f - uAx * 0.18f + fAx * 0.94f,
                        0.68f);
                    PoseArmChainTwistFree(
                        m_leftArm, m_leftForeArm, m_handL,
                        -rAx * 0.42f - uAx * (0.78f + hover) + fAx * 0.26f,
                        -rAx * 0.14f - uAx * 0.18f + fAx * 0.94f,
                        0.68f);
                }
                return;
            }

            float u = Mathf.Clamp01(m_actionTimer / Mathf.Max(0.10f, m_actionDuration));
            float env = Mathf.Sin(u * Mathf.PI);
            float blend = Mathf.Clamp01(Mathf.Min(u / 0.15f, (1f - u) / 0.18f));

            switch (m_action)
            {
                case CorsairActionId.CrossbowAim:
                    // Sighted shoulder-level gothic crossbow aim: elbows bent naturally below shoulder line, stock aimed forward
                    PoseArmChainTwistFree(
                        m_rightArm, m_rightForeArm, m_handR,
                        rAx * 0.28f - uAx * 0.48f + fAx * 0.82f,
                        -rAx * 0.10f + uAx * 0.04f + fAx * 0.98f,
                        0.88f * blend);
                    PoseArmChainTwistFree(
                        m_leftArm, m_leftForeArm, m_handL,
                        -rAx * 0.20f - uAx * 0.44f + fAx * 0.86f,
                        rAx * 0.28f + uAx * 0.06f + fAx * 0.94f,
                        0.88f * blend);
                    break;

                case CorsairActionId.CrossbowFire:
                    PoseArmChainTwistFree(
                        m_rightArm, m_rightForeArm, m_handR,
                        rAx * 0.28f - uAx * (0.44f - 0.16f * env) + fAx * 0.82f,
                        -rAx * 0.10f + uAx * (0.06f + 0.18f * env) + fAx * 0.95f,
                        0.90f);
                    PoseArmChainTwistFree(
                        m_leftArm, m_leftForeArm, m_handL,
                        -rAx * 0.20f - uAx * (0.40f - 0.14f * env) + fAx * 0.85f,
                        rAx * 0.28f + uAx * (0.08f + 0.16f * env) + fAx * 0.92f,
                        0.90f);
                    break;

                case CorsairActionId.CrossbowReload:
                    float draw = Mathf.Sin(u * Mathf.PI);
                    PoseArmChainTwistFree(
                        m_leftArm, m_leftForeArm, m_handL,
                        -rAx * 0.24f - uAx * 0.72f + fAx * 0.58f,
                        rAx * 0.26f - uAx * 0.22f + fAx * 0.92f,
                        0.72f * blend);
                    PoseArmChainTwistFree(
                        m_rightArm, m_rightForeArm, m_handR,
                        rAx * 0.30f - uAx * (0.68f - 0.22f * draw) + fAx * (0.42f - 0.25f * draw),
                        -rAx * 0.18f + uAx * (0.12f * draw) + fAx * (0.86f - 0.20f * draw),
                        0.72f * blend);
                    break;

                case CorsairActionId.HookSweep:
                    // Crisp horizontal left-hand Main-Gauche parrying dagger slash across waist/ribs (while native Animator moves body!)
                    float sweep = Mathf.Lerp(-0.75f, 0.85f, Mathf.SmoothStep(0f, 1f, u));
                    PoseArmChainTwistFree(
                        m_leftArm, m_leftForeArm, m_handL,
                        -rAx * (0.35f - 0.45f * Mathf.Max(0f, sweep)) - uAx * 0.52f + fAx * 0.75f,
                        rAx * sweep - uAx * 0.08f + fAx * 0.88f,
                        0.85f * blend);
                    break;

                case CorsairActionId.FencingCombo:
                    // Second strike of combo brings the Left-Hand Rapier / Dagger across in a clean dual-wield follow-up!
                    if (u >= 0.36f && (m_boss != null || (m_crew != null && m_crew.Role == NaglfarCrewRole.Raider)))
                    {
                        float offU = Mathf.Clamp01((u - 0.36f) / 0.64f);
                        float offArc = Mathf.Lerp(-0.70f, 0.80f, Mathf.SmoothStep(0f, 1f, offU));
                        float offW = Mathf.Sin(offU * Mathf.PI) * 0.85f;
                        PoseArmChainTwistFree(
                            m_leftArm, m_leftForeArm, m_handL,
                            -rAx * (0.32f - 0.40f * Mathf.Max(0f, offArc)) - uAx * 0.46f + fAx * 0.78f,
                            rAx * offArc - uAx * 0.12f + fAx * 0.86f,
                            offW);
                    }
                    break;

                case CorsairActionId.ParryStance:
                    // Aristocratic Crossed-Rapiers 'X' High Guard in front of chest (paired with Animator blocking = true!)
                    PoseArmChainTwistFree(
                        m_rightArm, m_rightForeArm, m_handR,
                        rAx * 0.24f - uAx * 0.46f + fAx * 0.82f,
                        -rAx * 0.58f + uAx * 0.52f + fAx * 0.62f,
                        0.78f * blend);
                    if (m_boss != null)
                    {
                        PoseArmChainTwistFree(
                            m_leftArm, m_leftForeArm, m_handL,
                            -rAx * 0.24f - uAx * 0.46f + fAx * 0.82f,
                            rAx * 0.58f + uAx * 0.52f + fAx * 0.62f,
                            0.78f * blend);
                    }
                    break;

                case CorsairActionId.ZakenCrossWave:
                case CorsairActionId.ParryRiposte:
                case CorsairActionId.WraithCrescentCast:
                    // Cross-to-Outward Dual-Rapier Cleave!
                    if (m_boss != null)
                    {
                        float open = (u < 0.35f)
                            ? Mathf.Lerp(0.10f, 0.55f, u / 0.35f)
                            : Mathf.Lerp(0.55f, -0.78f, Mathf.SmoothStep(0f, 1f, (u - 0.35f) / 0.65f));
                        PoseArmChainTwistFree(
                            m_leftArm, m_leftForeArm, m_handL,
                            -rAx * (0.30f - 0.35f * open) - uAx * 0.45f + fAx * 0.80f,
                            rAx * open - uAx * 0.10f + fAx * 0.88f,
                            0.85f * blend);
                    }
                    break;

                case CorsairActionId.ZakenVampiricSpin:
                    // Extended low-chest Dual-Rapier Hurricane Guard during 360° Vampiric Spin!
                    PoseArmChainTwistFree(
                        m_leftArm, m_leftForeArm, m_handL,
                        -rAx * 0.72f - uAx * 0.42f + fAx * 0.52f,
                        -rAx * 0.48f - uAx * 0.10f + fAx * 0.86f,
                        0.85f * blend);
                    break;

                case CorsairActionId.WraithHarpoonBarrage:
                case CorsairActionId.WraithGeyserCast:
                    // Regal upward dual-rapier invocation gesture (bent elbows, zero straight-arm windmill!)
                    PoseArmChainTwistFree(
                        m_rightArm, m_rightForeArm, m_handR,
                        rAx * 0.48f + uAx * (0.28f * env - 0.30f) + fAx * 0.65f,
                        rAx * 0.16f + uAx * (0.72f * env) + fAx * 0.68f,
                        0.82f * blend);
                    PoseArmChainTwistFree(
                        m_leftArm, m_leftForeArm, m_handL,
                        -rAx * 0.48f + uAx * (0.28f * env - 0.30f) + fAx * 0.65f,
                        -rAx * 0.16f + uAx * (0.72f * env) + fAx * 0.68f,
                        0.82f * blend);
                    break;
            }
        }

        /// <summary>
        /// Twist-free, idempotent shortest-arc 2-bone arm alignment (Quaternion.FromToRotation).
        /// NEVER accumulates across frames, NEVER spins arms in 360-degree circles, and NEVER twists sleeves!
        /// </summary>
        private static void PoseArmChainTwistFree(
            Transform upperArm,
            Transform foreArm,
            Transform hand,
            Vector3 desiredUpperDirWorld,
            Vector3 desiredForeDirWorld,
            float weight)
        {
            if (weight <= 0.001f || upperArm == null || foreArm == null) return;
            float w = Mathf.Clamp01(weight);

            Vector3 curUpper = foreArm.position - upperArm.position;
            if (curUpper.sqrMagnitude > 1e-5f && desiredUpperDirWorld.sqrMagnitude > 1e-5f)
            {
                Quaternion swingU = Quaternion.FromToRotation(curUpper.normalized, desiredUpperDirWorld.normalized);
                upperArm.rotation = Quaternion.Slerp(Quaternion.identity, swingU, w) * upperArm.rotation;
            }

            if (hand != null)
            {
                Vector3 curFore = hand.position - foreArm.position;
                if (curFore.sqrMagnitude > 1e-5f && desiredForeDirWorld.sqrMagnitude > 1e-5f)
                {
                    Quaternion swingF = Quaternion.FromToRotation(curFore.normalized, desiredForeDirWorld.normalized);
                    foreArm.rotation = Quaternion.Slerp(Quaternion.identity, swingF, w) * foreArm.rotation;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Humanoid), "StartAttack")]
    public static class Patch_Humanoid_StartAttack_ZakenNative
    {
        public static bool Prefix(Humanoid __instance, Character target, ref bool __result)
        {
            if (__instance == null) return true;
            AdmiralMorgrimBossController boss = __instance.GetComponent<AdmiralMorgrimBossController>();
            if (boss == null)
            {
                NaglfarCrewMember crew = __instance.GetComponent<NaglfarCrewMember>();
                if (crew != null)
                {
                    CorsairCombatActor crewActor = __instance.GetComponent<CorsairCombatActor>();
                    if (crewActor != null)
                    {
                        crewActor.HandleCrewStartAttackFromAI(target);
                    }
                    __result = false;
                    return false;
                }
                return true;
            }
            if (__instance.GetComponent<ZakenNativeL2Animator>() == null) return true;

            CorsairCombatActor actor = __instance.GetComponent<CorsairCombatActor>();
            if (actor != null && !actor.IsBusyInCustomAction && !boss.IsSoulShieldInvulnerable)
            {
                NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
                Player p = CorsairProjectileAndVfxPool.FindBestVisibleTarget(ship, __instance.transform.position, 1.25f, 3.2f, 1.75f);
                if (p != null)
                {
                    Vector3 dir = p.transform.position - __instance.transform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.001f) dir = __instance.transform.forward;
                    dir.Normalize();
                    __instance.SetLookDir(dir, 0f);
                    __instance.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    actor.StartBossBasicSlash(dir, boss.IsInWraithPhase ? 1.30f : 1.50f);
                }
            }

            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Character), "Stagger")]
    public static class Patch_Character_Stagger_PiratesHyperArmor
    {
        public static bool Prefix(Character __instance)
        {
            if (__instance == null) return true;
            if (__instance.GetComponent<AdmiralMorgrimBossController>() != null) return false;
            CorsairCombatActor actor = __instance.GetComponent<CorsairCombatActor>();
            if (actor != null && actor.HasHyperArmor) return false;

            return true;
        }
    }
}
