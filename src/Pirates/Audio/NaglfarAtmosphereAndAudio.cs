using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Registers the eerie ghostly cyan storm environment ("NaglfarCursedStorm"), toggles it locally
    /// when near Naglfar, and synthesizes procedural AudioClips (Foghorn, Ship Bell, Cannon, Chain Clang, Geyser).
    /// </summary>
    public static class NaglfarAtmosphereAndAudio
    {
        public const string EnvName = "NaglfarCursedStorm";

        private static readonly FieldInfo s_forceEnvField = AccessTools.Field(typeof(EnvMan), "m_forceEnv");
        private static bool s_envRegistered;
        private static bool s_forcingStorm;

        private static AudioSource s_globalSource;
        private static AudioClip s_clipFoghorn;
        private static AudioClip s_clipCannon;
        private static AudioClip s_clipChain;
        private static AudioClip s_clipGeyser;
        private static AudioClip s_clipWhistle;
        private static AudioClip s_clipTimberHit;
        private static AudioClip s_clipFuse;
        private static AudioClip s_clipFlintClick;
        private static AudioClip s_clipParryGuard;
        private static AudioClip s_clipParryClang;
        private static AudioClip s_clipSabreWhoosh;
        private static AudioClip s_clipAnchorSlam;
        private static AudioClip s_clipWraithScream;
        private static AudioClip s_clipSoulChainSnap;

        public static void Init()
        {
            s_envRegistered = false;
            s_forcingStorm = false;
        }

        public static void Shutdown()
        {
            ClearForcedStorm(false);
            if (s_globalSource != null)
            {
                UnityEngine.Object.Destroy(s_globalSource.gameObject);
                s_globalSource = null;
            }
            s_clipFoghorn = null;
            s_clipCannon = null;
            s_clipChain = null;
            s_clipGeyser = null;
            s_clipWhistle = null;
            s_clipTimberHit = null;
            s_clipFuse = null;
            s_clipFlintClick = null;
            s_clipParryGuard = null;
            s_clipParryClang = null;
            s_clipSabreWhoosh = null;
            s_clipAnchorSlam = null;
            s_clipWraithScream = null;
            s_clipSoulChainSnap = null;
            s_envRegistered = false;
        }

        public static void UpdateTick()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (EnvMan.instance == null || Player.m_localPlayer == null || ZNet.instance == null)
            {
                ClearForcedStorm(false);
                return;
            }

            if (!s_envRegistered)
            {
                TryRegisterStormEnvironment();
                PrewarmCombatAudioAndPools();
            }

            if (PiratesConfig.EnableLocalStormAura != null && !PiratesConfig.EnableLocalStormAura.Value)
            {
                ClearForcedStorm(true);
                return;
            }

            bool shipActiveOnMap = NaglfarMapTracker.IsNaglfarActiveOnMap;
            Vector3 shipPos = NaglfarWorldDirector.ActiveShip != null
                ? NaglfarWorldDirector.ActiveShip.transform.position
                : NaglfarMapTracker.LastKnownPosition;
            bool shipSinking = (NaglfarWorldDirector.ActiveShip != null && NaglfarWorldDirector.ActiveShip.IsSinking());

            float dist = shipActiveOnMap ? Vector3.Distance(Player.m_localPlayer.transform.position, shipPos) : 9999f;

            if (!shipSinking && shipActiveOnMap && dist <= 205f && s_envRegistered)
            {
                if (!s_forcingStorm)
                {
                    EnvMan.instance.SetForceEnvironment(EnvName);
                    s_forcingStorm = true;
                }
            }
            else if (s_forcingStorm && (shipSinking || !shipActiveOnMap || dist >= 230f))
            {
                ClearForcedStorm(true);
            }
        }

        private static void ClearForcedStorm(bool allowLiveEnvRefresh)
        {
            if (s_forcingStorm && EnvMan.instance != null)
            {
                try
                {
                    // During scene unload / quit (when Player.m_localPlayer or GameCamera is already destroyed),
                    // calling SetForceEnvironment("") synchronously runs EnvMan.FixedUpdate() -> EnvMan.SetEnv() on half-destroyed lights/particles and throws NRE!
                    bool canRefreshLive = allowLiveEnvRefresh &&
                                          Player.m_localPlayer != null &&
                                          GameCamera.instance != null &&
                                          ZNet.instance != null &&
                                          EnvMan.instance.m_dirLight != null;
                    if (canRefreshLive)
                    {
                        EnvMan.instance.SetForceEnvironment("");
                    }
                    else if (s_forceEnvField != null)
                    {
                        s_forceEnvField.SetValue(EnvMan.instance, "");
                    }
                }
                catch { }
            }
            s_forcingStorm = false;
        }

        private static EnvSetup FindEnvByName(string name)
        {
            if (EnvMan.instance == null || EnvMan.instance.m_environments == null) return null;
            for (int i = 0; i < EnvMan.instance.m_environments.Count; i++)
            {
                EnvSetup e = EnvMan.instance.m_environments[i];
                if (e != null && string.Equals(e.m_name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return e;
                }
            }
            return null;
        }

        private static void TryRegisterStormEnvironment()
        {
            if (EnvMan.instance == null || EnvMan.instance.m_environments == null) return;
            if (FindEnvByName(EnvName) != null)
            {
                s_envRegistered = true;
                return;
            }

            EnvSetup donor = FindEnvByName("ThunderStorm");
            if (donor == null) donor = FindEnvByName("Misty");
            if (donor == null) return;

            EnvSetup env = donor.Clone();
            env.m_name = EnvName;
            env.m_default = false;
            env.m_isWet = true;
            env.m_fogColorDay = new Color(0.12f, 0.28f, 0.32f, 1f);
            env.m_fogColorMorning = new Color(0.10f, 0.25f, 0.29f, 1f);
            env.m_fogColorEvening = new Color(0.09f, 0.22f, 0.26f, 1f);
            env.m_fogColorNight = new Color(0.07f, 0.18f, 0.22f, 1f);
            env.m_fogDensityDay = 0.012f;
            env.m_fogDensityNight = 0.014f;
            env.m_ambColorDay = new Color(0.50f, 0.62f, 0.65f, 1f);
            env.m_ambColorNight = new Color(0.38f, 0.50f, 0.55f, 1f);
            env.m_sunColorNight = new Color(0.42f, 0.56f, 0.64f, 1f);
            env.m_lightIntensityDay = Mathf.Max(env.m_lightIntensityDay, 1.05f);
            env.m_lightIntensityNight = Mathf.Max(env.m_lightIntensityNight, 0.58f);

            // Keep dark thunderstorm clouds, rain & lightning flashes, but calm down wind & waves (moderate rolling sea, ZERO howling wind streaks!)
            env.m_windMin = 0.22f;
            env.m_windMax = 0.36f;
            if (env.m_psystems != null && env.m_psystems.Length > 0)
            {
                System.Collections.Generic.List<GameObject> filteredPs = new System.Collections.Generic.List<GameObject>(env.m_psystems.Length);
                for (int i = 0; i < env.m_psystems.Length; i++)
                {
                    GameObject ps = env.m_psystems[i];
                    if (ps == null) continue;
                    if (ps.name.IndexOf("wind", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    filteredPs.Add(ps);
                }
                env.m_psystems = filteredPs.ToArray();
            }

            EnvMan.instance.AppendEnvironment(env);
            s_envRegistered = true;
        }

        // ====================================================================
        // PROCEDURAL SFX
        // ====================================================================
        private static AudioSource EnsureGlobalSource()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            if (s_globalSource != null) return s_globalSource;
            GameObject go = new GameObject("NaglfarGlobalAudio");
            UnityEngine.Object.DontDestroyOnLoad(go);
            s_globalSource = go.AddComponent<AudioSource>();
            s_globalSource.spatialBlend = 0f;
            s_globalSource.playOnAwake = false;
            return s_globalSource;
        }

        public static void PlayGlobalFoghorn()
        {
            AudioSource src = EnsureGlobalSource();
            if (src == null) return;
            if (s_clipFoghorn == null) s_clipFoghorn = CreateFoghornClip();
            src.PlayOneShot(s_clipFoghorn, 0.55f);
        }

        public static void PlayGlobalShipBell()
        {
        }

        public static void PlayNearbyCannonBlast(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (s_clipCannon == null) s_clipCannon = CreateCannonBlastClip();
            PlaySpatialLoud(s_clipCannon, pos, 1.00f, 225f);
        }

        public static void PlayNearbyFuseSizzle(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (s_clipFuse == null) s_clipFuse = CreateFuseSizzleClip();
            PlaySpatialLoud(s_clipFuse, pos, 0.52f, 65f);
        }

        public static void PlayNearbyCannonWhistle(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (s_clipWhistle == null) s_clipWhistle = CreateCannonWhistleClip();
            PlaySpatialLoud(s_clipWhistle, pos, 0.66f, 46f);
        }

        public static void PlayNearbyTimberImpact(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (s_clipTimberHit == null) s_clipTimberHit = CreateTimberHullImpactClip();
            PlaySpatialLoud(s_clipTimberHit, pos, 0.96f, 165f);
        }

        public static void PlayNearbyChainClang(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (s_clipChain == null) s_clipChain = CreateHarpoonChainClip();
            PlaySpatialLoud(s_clipChain, pos, 0.78f, 155f);
        }

        public static void PlayNearbyGeyserBurst(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (s_clipGeyser == null) s_clipGeyser = CreateWaterPlumeSplashClip();
            PlaySpatialLoud(s_clipGeyser, pos, 0.78f, 175f);
        }

        public static void PlayNearbyCrossbowTwang(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (s_clipFlintClick == null) s_clipFlintClick = CreateCrossbowTwangClip();
            PlaySpatialLoud(s_clipFlintClick, pos, 0.72f, 68f);
        }

        public static void PlayNearbyParryGuard(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            ZakenOriginalL2Audio.PlayCompanionParryGuard(pos);
        }

        public static void PlayNearbyParryClang(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            ZakenOriginalL2Audio.PlayCompanionParryDeflect(pos);
        }

        public static void PlayNearbySabreWhoosh(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            ZakenOriginalL2Audio.PlayCompanionMeleeSwing(L2CompanionModelId.PirateZombie, CorsairActionId.CrewBasicSlash, pos);
        }

        public static void PlayNearbyAnchorSlam(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            ZakenOriginalL2Audio.PlayCompanionAnchorSlamImpact(pos);
        }

        public static void PlayNearbyWraithScream(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (s_clipWraithScream == null) s_clipWraithScream = CreateWraithScreamClip();
            PlaySpatialLoud(s_clipWraithScream, pos, 0.88f, 150f);
        }

        public static void PlayNearbySoulChainSnap(Vector3 pos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (s_clipSoulChainSnap == null) s_clipSoulChainSnap = CreateSoulChainSnapClip();
            PlaySpatialLoud(s_clipSoulChainSnap, pos, 0.96f, 150f);
        }

        private static void PlaySpatialLoud(AudioClip clip, Vector3 pos, float vol, float maxDist)
        {
            if (clip == null || Player.m_localPlayer == null) return;
            float dist = Vector3.Distance(Player.m_localPlayer.transform.position, pos);
            if (dist > maxDist) return;
            // Smooth curve without Unity PlayClipAtPoint's tiny 1m minDistance double-attenuation!
            float att = Mathf.Clamp01(1.12f - (dist / maxDist) * 0.92f);
            AudioSource src = EnsureGlobalSource();
            if (src != null)
            {
                src.PlayOneShot(clip, vol * att);
            }
        }

        private static AudioClip CreateFoghornClip()
        {
            const int sr = 22050;
            const float dur = 3.2f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Clamp01(t / 0.45f) * Mathf.Clamp01((dur - t) / 1.1f);
                float f = 68f + Mathf.Sin(t * 1.4f) * 2.5f;
                float w = Mathf.Sin(2f * Mathf.PI * f * t) * 0.5f
                        + Mathf.Sin(2f * Mathf.PI * (f * 1.5f) * t) * 0.25f
                        + Mathf.Sin(2f * Mathf.PI * (f * 2.0f) * t) * 0.16f;
                data[i] = w * env * 0.7f;
            }
            AudioClip c = AudioClip.Create("NaglfarFoghorn", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        public static void PrewarmCombatAudioAndPools()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            EnsureGlobalSource();
            if (s_clipFuse == null) s_clipFuse = CreateFuseSizzleClip();
            if (s_clipCannon == null) s_clipCannon = CreateCannonBlastClip();
            if (s_clipWhistle == null) s_clipWhistle = CreateCannonWhistleClip();
            if (s_clipTimberHit == null) s_clipTimberHit = CreateTimberHullImpactClip();
            if (s_clipGeyser == null) s_clipGeyser = CreateWaterPlumeSplashClip();
            if (s_clipChain == null) s_clipChain = CreateHarpoonChainClip();
            if (s_clipFlintClick == null) s_clipFlintClick = CreateCrossbowTwangClip();
            if (s_clipParryGuard == null) s_clipParryGuard = CreateParryGuardClip();
            if (s_clipParryClang == null) s_clipParryClang = CreateParryClangClip();
            if (s_clipSabreWhoosh == null) s_clipSabreWhoosh = CreateSabreWhooshClip();
            if (s_clipAnchorSlam == null) s_clipAnchorSlam = CreateAnchorSlamClip();
            if (s_clipWraithScream == null) s_clipWraithScream = CreateWraithScreamClip();
            if (s_clipSoulChainSnap == null) s_clipSoulChainSnap = CreateSoulChainSnapClip();
            GhostCannonSystem.PrewarmPools();
            NativeValheimWaterVfx.Prewarm();
            CorsairProjectileAndVfxPool.Prewarm();
        }

        private static AudioClip CreateCannonBlastClip()
        {
            const int sr = 22050;
            const float dur = 1.75f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(2707);
            float lpLow = 0f;
            float lpMid = 0f;
            float crackEnv = 1f;
            float crackDecay = Mathf.Exp(-58.0f / sr);
            float punchEnv = 1f;
            float punchDecay = Mathf.Exp(-6.8f / sr);
            float roarEnv = 1f;
            float roarDecay = Mathf.Exp(-3.2f / sr);
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpMid = lpMid * 0.62f + n * 0.38f;
                lpLow = lpLow * 0.88f + n * 0.12f;

                float punchFreq = (t < 0.36f) ? (142f - 300f * t) : 34f;
                phase += (2f * Mathf.PI * punchFreq) / sr;
                float punch = (Mathf.Sin(phase) * 0.72f + Mathf.Sin(phase * 0.5f) * 0.45f) * punchEnv;
                float echoEnv = (t > 0.14f) ? (roarEnv * 0.52f) : 0f;

                float raw = (n * 0.92f * crackEnv)
                          + punch
                          + (lpMid * 0.65f * roarEnv)
                          + (lpLow * 1.35f * (roarEnv + echoEnv));

                float sat = raw / (1.0f + Mathf.Abs(raw) * 0.48f);
                data[i] = Mathf.Clamp(sat * 1.28f, -0.97f, 0.97f);

                crackEnv *= crackDecay;
                punchEnv *= punchDecay;
                roarEnv *= roarDecay;
            }
            AudioClip c = AudioClip.Create("NaglfarCannonBlastV2", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateFuseSizzleClip()
        {
            const int sr = 22050;
            const float dur = 0.26f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(1919);
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = n - prev * 0.82f;
                prev = n;
                float sputter = 0.65f + 0.35f * Mathf.Sin(t * 170f);
                float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 4.5f);
                data[i] = Mathf.Clamp(hp * sputter * env * 0.45f, -0.90f, 0.90f);
            }
            AudioClip c = AudioClip.Create("NaglfarFuseSizzle", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateCannonWhistleClip()
        {
            const int sr = 22050;
            const float dur = 0.58f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(6150);
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float u = t / dur;
                // Doppler aerodynamic shriek of a heavy spinning iron ball cutting past at ~52 m/s
                float freq = Mathf.Lerp(690f, 265f, u * u);
                phase += (2f * Mathf.PI * freq) / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.65f + n * 0.35f;
                float env = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                float tone = Mathf.Sin(phase) * 0.36f + Mathf.Sin(phase * 1.98f) * 0.14f;
                data[i] = Mathf.Clamp((tone + lp * 0.34f) * env * 0.72f, -0.92f, 0.92f);
            }
            AudioClip c = AudioClip.Create("NaglfarBallWhistle", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateTimberHullImpactClip()
        {
            const int sr = 22050;
            const float dur = 0.90f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(8831);
            float lp = 0f;
            float thudEnv = 1f;
            float thudDecay = Mathf.Exp(-11.5f / sr);
            float bodyEnv = 1f;
            float bodyDecay = Mathf.Exp(-5.2f / sr);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + n * 0.28f;

                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(165f, 44f, Mathf.Clamp01(t / 0.22f)) * t) * thudEnv * 0.82f;
                float snap1 = Mathf.Max(0f, 1f - Mathf.Abs(t - 0.015f) * 85f);
                float snap2 = Mathf.Max(0f, 1f - Mathf.Abs(t - 0.075f) * 70f) * 0.75f;
                float snap3 = Mathf.Max(0f, 1f - Mathf.Abs(t - 0.155f) * 60f) * 0.55f;
                float woodCrack = (n * 0.75f + Mathf.Sin(2f * Mathf.PI * 420f * t) * 0.35f) * (snap1 + snap2 + snap3);

                float raw = thud + woodCrack + lp * bodyEnv * 0.62f;
                data[i] = Mathf.Clamp(raw * 1.15f, -0.96f, 0.96f);
                thudEnv *= thudDecay;
                bodyEnv *= bodyDecay;
            }
            AudioClip c = AudioClip.Create("NaglfarTimberHullHit", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateWaterPlumeSplashClip()
        {
            const int sr = 22050;
            const float dur = 1.25f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(5091);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.76f + n * 0.24f;
                float hydroThump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 38f, Mathf.Clamp01(t / 0.28f)) * t) * Mathf.Exp(-t * 8.5f) * 0.68f;
                float sprayEnv = Mathf.Clamp01(t / 0.04f) * Mathf.Exp(-t * 2.3f);
                data[i] = Mathf.Clamp(hydroThump + (lp * 0.62f + n * 0.26f) * sprayEnv, -0.95f, 0.95f);
            }
            AudioClip c = AudioClip.Create("NaglfarWaterPlume", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateHarpoonChainClip()
        {
            const int sr = 22050;
            const float dur = 0.85f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(4242);
            float phase = 0f;
            float bp = 0f;
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Smooth phase-integrated heavy harpoon winch thump + filtered iron chain clatter (zero bell sine rings!)
                float thumpFreq = Mathf.Lerp(125f, 42f, Mathf.Clamp01(t / 0.25f));
                phase += (2f * Mathf.PI * thumpFreq) / sr;
                float thump = Mathf.Sin(phase) * Mathf.Exp(-t * 9.5f) * 0.65f;
                lp = lp * 0.65f + n * 0.35f;
                bp = bp * 0.88f + (n - lp) * 0.12f;
                float rattleGate = Mathf.Max(0f, Mathf.Sin(t * 78f));
                float clatter = (lp * 0.55f + bp * 1.45f) * rattleGate * Mathf.Exp(-t * 6.5f) * 0.72f;
                data[i] = Mathf.Clamp(thump + clatter, -0.95f, 0.95f);
            }
            AudioClip c = AudioClip.Create("NaglfarHarpoonChain", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateNoiseBurstClip(string name, float dur, float lowFreq, float decay)
        {
            const int sr = 22050;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(1337);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * decay);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(lowFreq, lowFreq * 0.35f, t / dur) * t);
                data[i] = (n * 0.55f + boom * 0.45f) * env * 0.75f;
            }
            AudioClip c = AudioClip.Create(name, samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateCrossbowTwangClip()
        {
            const int sr = 22050;
            const float dur = 0.44f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(7202);
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Heavy wooden naval crossbow latch snap + vibrating wet hemp bowstring twang!
                float latch = n * Mathf.Exp(-t * 110f) * 0.65f;
                float freq = Mathf.Lerp(175f, 118f, Mathf.Clamp01(t / 0.25f));
                phase += (2f * Mathf.PI * freq) / sr;
                float stringTwang = (Mathf.Sin(phase) * 0.52f + Mathf.Sin(phase * 2.02f) * 0.26f) * Mathf.Exp(-t * 9.5f);
                data[i] = Mathf.Clamp((latch + stringTwang) * 0.85f, -0.94f, 0.94f);
            }
            AudioClip c = AudioClip.Create("NaglfarCrossbowTwang", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateParryGuardClip()
        {
            const int sr = 22050;
            const float dur = 0.28f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(7104);
            float lp = 0f;
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.58f + n * 0.42f;
                float scrape = (lp - prev * 0.72f) * Mathf.Exp(-t * 14f);
                prev = lp;
                data[i] = Mathf.Clamp(scrape * 0.75f, -0.90f, 0.90f);
            }
            AudioClip c = AudioClip.Create("NaglfarParryGuard", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateParryClangClip()
        {
            const int sr = 22050;
            const float dur = 0.34f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(7105);
            float lp = 0f;
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.48f + n * 0.52f;
                float crunch = (n * 0.65f + (lp - prev * 0.8f) * 0.55f) * Mathf.Exp(-t * 28f);
                prev = lp;
                data[i] = Mathf.Clamp(crunch * 0.88f, -0.94f, 0.94f);
            }
            AudioClip c = AudioClip.Create("NaglfarParryClang", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateSabreWhooshClip()
        {
            const int sr = 22050;
            const float dur = 0.26f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(7106);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float u = t / dur;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float alpha = Mathf.Lerp(0.32f, 0.68f, Mathf.Sin(u * Mathf.PI));
                lp = lp * (1f - alpha) + n * alpha;
                float env = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                data[i] = Mathf.Clamp(lp * env * 0.82f, -0.90f, 0.90f);
            }
            AudioClip c = AudioClip.Create("NaglfarSabreWhoosh", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateAnchorSlamClip()
        {
            const int sr = 22050;
            const float dur = 0.95f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(7107);
            float lp = 0f;
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.78f + n * 0.22f;
                float freq = Mathf.Lerp(118f, 34f, Mathf.Clamp01(t / 0.28f));
                phase += (2f * Mathf.PI * freq) / sr;
                float thud = Mathf.Sin(phase) * Mathf.Exp(-t * 7.8f) * 0.85f;
                float crunch = lp * Mathf.Exp(-t * 14.0f) * 0.58f;
                float splash = lp * Mathf.Exp(-t * 3.6f) * 0.62f;
                data[i] = Mathf.Clamp(thud + crunch + splash, -0.96f, 0.96f);
            }
            AudioClip c = AudioClip.Create("NaglfarAnchorSlam", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateWraithScreamClip()
        {
            const int sr = 22050;
            const float dur = 1.65f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(7108);
            float lp = 0f;
            float p1 = 0f;
            float p2 = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float u = t / dur;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.74f + n * 0.26f;
                float f1 = Mathf.Lerp(195f, 340f, Mathf.Sin(u * Mathf.PI)) + Mathf.Sin(t * 22f) * 8f;
                float f2 = f1 * 1.498f;
                p1 += (2f * Mathf.PI * f1) / sr;
                p2 += (2f * Mathf.PI * f2) / sr;
                float env = Mathf.Clamp01(t / 0.16f) * Mathf.Clamp01((dur - t) / 0.45f);
                float raw = (Mathf.Sin(p1) * 0.38f + Mathf.Sin(p2) * 0.26f + lp * 0.42f) * env;
                data[i] = Mathf.Clamp(raw * 0.86f, -0.94f, 0.94f);
            }
            AudioClip c = AudioClip.Create("NaglfarWraithScream", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip CreateSoulChainSnapClip()
        {
            const int sr = 22050;
            const float dur = 1.05f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(7109);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float crack = n * Mathf.Exp(-t * 55f) * 1.0f;
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(155f, 42f, Mathf.Clamp01(t / 0.30f)) * t) * Mathf.Exp(-t * 6.5f) * 0.72f;
                float shatter = n * Mathf.Exp(-t * 24.0f) * 0.48f;
                data[i] = Mathf.Clamp(crack + sub + shatter, -0.97f, 0.97f);
            }
            AudioClip c = AudioClip.Create("NaglfarSoulChainSnap", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
