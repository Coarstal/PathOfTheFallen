using System;
using System.Collections;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Networking;

namespace DvergrCasino
{
    /// <summary>
    /// Plays "The Witcher 3: Wild Hunt Soundtrack - A Story You Won't Believe (Gwent / Tavern)"
    /// whenever the local player enters the Dvergr Casino sanctuary dome (with smooth fade-in/fade-out,
    /// automatic ducking of vanilla biome music, and optional custom override file support),
    /// plus crisp casino sound effects (chip clink, card deal, roulette wheel click, dice roll, jackpot chime).
    /// </summary>
    public static class CasinoMusicAndSfx
    {
        private const int SfxSampleRate = 22050;
        private const string EmbeddedMusicResourceName = "AStoryYouWontBelieve.mp3";
        private const string CachedMusicFileName = "DvergrCasino_AStoryYouWontBelieve_v1.mp3";

        private static GameObject s_audioRoot;
        private static CasinoAudioLoaderBehaviour s_loaderBehaviour;
        private static AudioSource s_musicSource;
        private static AudioSource s_sfxSource;

        private static AudioClip s_witcherMusicClip;
        private static AudioClip s_fallbackClip;
        private static bool s_musicLoadingStarted;
        private static bool s_musicLoadingFailed;
        private static bool s_mixerBound;

        private static AudioClip s_sfxChip;
        private static AudioClip s_sfxCard;
        private static AudioClip s_sfxTick;
        private static AudioClip s_sfxDice;
        private static AudioClip s_sfxWin;
        private static AudioClip s_sfxJackpot;

        private static float s_fadeFactor;
        private static float s_pauseBetweenReplaysTimer;
        private static bool s_wasInsideCasino;

        internal static readonly FieldInfo MusicManSourceField =
            typeof(MusicMan).GetField("m_musicSource", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo s_musicManMixerField =
            typeof(MusicMan).GetField("m_musicMixer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo s_masterMusicVolField =
            typeof(MusicMan).GetField("m_masterMusicVolume", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        public static float CurrentFadeFactor
        {
            get { return s_fadeFactor; }
        }

        public static void Init()
        {
            // Lazy-initialized once local player / client audio device is active
        }

        public static void Shutdown()
        {
            if (s_audioRoot != null)
            {
                UnityEngine.Object.Destroy(s_audioRoot);
                s_audioRoot = null;
                s_loaderBehaviour = null;
                s_musicSource = null;
                s_sfxSource = null;
            }
            if (s_witcherMusicClip != null)
            {
                UnityEngine.Object.Destroy(s_witcherMusicClip);
                s_witcherMusicClip = null;
            }
            s_fallbackClip = null;
            s_musicLoadingStarted = false;
            s_musicLoadingFailed = false;
            s_mixerBound = false;
            s_fadeFactor = 0f;
            s_wasInsideCasino = false;
        }

        private static void EnsureInitialized()
        {
            if (s_audioRoot != null) return;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;

            s_audioRoot = new GameObject("DvergrCasino_AudioRoot");
            UnityEngine.Object.DontDestroyOnLoad(s_audioRoot);

            s_musicSource = s_audioRoot.AddComponent<AudioSource>();
            s_musicSource.loop = false;
            s_musicSource.playOnAwake = false;
            s_musicSource.spatialBlend = 0f; // Rich 2D stereo mix throughout the 3-story casino dome
            s_musicSource.priority = 32;
            s_musicSource.volume = 0f;

            s_sfxSource = s_audioRoot.AddComponent<AudioSource>();
            s_sfxSource.loop = false;
            s_sfxSource.playOnAwake = false;
            s_sfxSource.spatialBlend = 0f;
            s_sfxSource.volume = 0.65f;

            BuildSfxClips();

            s_loaderBehaviour = s_audioRoot.AddComponent<CasinoAudioLoaderBehaviour>();
            if (!s_musicLoadingStarted)
            {
                s_musicLoadingStarted = true;
                s_loaderBehaviour.StartCoroutine(LoadCasinoSoundtrackCoroutine());
            }
        }

        private static void TryBindValheimMusicMixer()
        {
            if (s_mixerBound || s_musicSource == null || MusicMan.instance == null || s_musicManMixerField == null) return;
            try
            {
                AudioMixerGroup mixer = s_musicManMixerField.GetValue(MusicMan.instance) as AudioMixerGroup;
                if (mixer != null)
                {
                    s_musicSource.outputAudioMixerGroup = mixer;
                    s_mixerBound = true;
                }
            }
            catch
            {
                s_mixerBound = true;
            }
        }

        public static void UpdateTick()
        {
            Player local = Player.m_localPlayer;
            if (local == null) return;

            // Pre-warm audio root & decode MP3 in the background so playback is instant on entering the dome
            EnsureInitialized();
            if (s_musicSource == null) return;
            TryBindValheimMusicMixer();

            bool musicEnabled = CasinoConfig.EnableCasinoMusic == null || CasinoConfig.EnableCasinoMusic.Value;
            // Small 1.5m exit hysteresis so standing right on the dome threshold never flickers the music
            float margin = s_wasInsideCasino ? 1.5f : 0f;
            bool insideDome = musicEnabled && CasinoBarrierAndProtection.IsPositionInsideAnyCasinoDome(local.transform.position, margin);

            if (!insideDome && s_fadeFactor <= 0.001f)
            {
                if (s_musicSource.isPlaying)
                {
                    s_musicSource.Stop();
                }
                s_fadeFactor = 0f;
                s_wasInsideCasino = false;
                return;
            }

            AudioClip activeClip = s_witcherMusicClip != null ? s_witcherMusicClip : (s_musicLoadingFailed ? GetOrBuildFallbackClip() : null);
            if (activeClip == null) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float targetFade = insideDome ? 1f : 0f;
            float fadeSpeed = insideDome ? 0.62f : 0.50f; // ~1.6s lively fade-in, ~2.0s smooth fade-out
            s_fadeFactor = Mathf.MoveTowards(s_fadeFactor, targetFade, dt * fadeSpeed);

            if (insideDome && !s_wasInsideCasino)
            {
                s_wasInsideCasino = true;
                // Start immediately upon crossing into the Casino dome
                s_pauseBetweenReplaysTimer = 0f;
            }
            else if (!insideDome)
            {
                s_wasInsideCasino = false;
            }

            // If we loaded the real Witcher 3 clip while a fallback clip happened to be assigned, swap immediately
            if (s_witcherMusicClip != null && s_musicSource.clip != null && s_musicSource.clip != s_witcherMusicClip)
            {
                s_musicSource.Stop();
                s_musicSource.clip = s_witcherMusicClip;
                s_pauseBetweenReplaysTimer = 0f;
            }

            if (insideDome && !s_musicSource.isPlaying)
            {
                s_pauseBetweenReplaysTimer -= dt;
                if (s_pauseBetweenReplaysTimer <= 0f)
                {
                    s_musicSource.clip = activeClip;
                    s_musicSource.time = 0f;
                    s_musicSource.Play();
                    // Short 1.8s natural tavern breath after the 1m38s song finishes before replaying
                    s_pauseBetweenReplaysTimer = 1.8f;
                }
            }

            float masterMusicVol = 1f;
            if (s_masterMusicVolField != null)
            {
                try { masterMusicVol = Mathf.Clamp01((float)s_masterMusicVolField.GetValue(null)); } catch { }
            }
            float cfgVol = CasinoConfig.CasinoMusicVolume != null ? Mathf.Clamp01(CasinoConfig.CasinoMusicVolume.Value) : 0.50f;
            // Balanced gain curve so both fresh configs (0.50) and pre-existing configs (0.32) sound crisp and lively
            float effectiveCfgVol = Mathf.Clamp01(cfgVol * 1.25f);
            s_musicSource.volume = s_fadeFactor * effectiveCfgVol * masterMusicVol;
        }

        // ====================================================================
        // SOUNDTRACK EXTRACTION & UNITYWEBREQUEST AUDIO LOADER
        // ====================================================================
        private static IEnumerator LoadCasinoSoundtrackCoroutine()
        {
            string targetFilePath = null;
            AudioType targetAudioType = AudioType.MPEG;

            // 1. Optional custom override in BepInEx\config\DvergrCasino_Music.(ogg|mp3|wav)
            try
            {
                string cfgDir = Paths.ConfigPath;
                if (!string.IsNullOrEmpty(cfgDir) && Directory.Exists(cfgDir))
                {
                    string customOgg = Path.Combine(cfgDir, "DvergrCasino_Music.ogg");
                    string customMp3 = Path.Combine(cfgDir, "DvergrCasino_Music.mp3");
                    string customWav = Path.Combine(cfgDir, "DvergrCasino_Music.wav");
                    if (File.Exists(customOgg))
                    {
                        targetFilePath = customOgg;
                        targetAudioType = AudioType.OGGVORBIS;
                    }
                    else if (File.Exists(customMp3))
                    {
                        targetFilePath = customMp3;
                        targetAudioType = AudioType.MPEG;
                    }
                    else if (File.Exists(customWav))
                    {
                        targetFilePath = customWav;
                        targetAudioType = AudioType.WAV;
                    }
                }
            }
            catch { }

            // 2. Default: extract embedded "A Story You Won't Believe" MP3 into BepInEx\cache\
            if (string.IsNullOrEmpty(targetFilePath))
            {
                targetFilePath = ExtractEmbeddedSoundtrackToCache();
                targetAudioType = AudioType.MPEG;
            }

            if (string.IsNullOrEmpty(targetFilePath) || !File.Exists(targetFilePath))
            {
                Jotunn.Logger.LogWarning("[Dvergr Casino] Could not locate embedded casino soundtrack; using acoustic fallback.");
                s_musicLoadingFailed = true;
                yield break;
            }

            Uri fileUri;
            try
            {
                fileUri = new Uri(targetFilePath);
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning("[Dvergr Casino] Invalid soundtrack URI: " + ex.Message);
                s_musicLoadingFailed = true;
                yield break;
            }

            using (UnityWebRequest uwr = UnityWebRequestMultimedia.GetAudioClip(fileUri, targetAudioType))
            {
                DownloadHandlerAudioClip dh = uwr.downloadHandler as DownloadHandlerAudioClip;
                if (dh != null)
                {
                    dh.streamAudio = false; // Decode full 1m38s stereo clip into memory once for stutter-free playback
                }

                yield return uwr.SendWebRequest();

                if (uwr.result == UnityWebRequest.Result.Success)
                {
                    AudioClip loaded = null;
                    try
                    {
                        loaded = DownloadHandlerAudioClip.GetContent(uwr);
                    }
                    catch (Exception ex)
                    {
                        Jotunn.Logger.LogWarning("[Dvergr Casino] AudioClip decode exception: " + ex.Message);
                    }

                    if (loaded != null && loaded.length > 1f)
                    {
                        loaded.name = "Witcher3_AStoryYouWontBelieve";
                        s_witcherMusicClip = loaded;
                        Jotunn.Logger.LogInfo(string.Format(
                            "[Dvergr Casino] Loaded casino music: The Witcher 3 - A Story You Won't Believe ({0:F1}s, {1}Hz, {2}ch).",
                            loaded.length, loaded.frequency, loaded.channels));
                        yield break;
                    }
                }

                Jotunn.Logger.LogWarning("[Dvergr Casino] Failed to load MP3 soundtrack (" + uwr.error + "); using acoustic fallback.");
                s_musicLoadingFailed = true;
            }
        }

        private static string ExtractEmbeddedSoundtrackToCache()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                Stream resStream = asm.GetManifestResourceStream(EmbeddedMusicResourceName);
                if (resStream == null)
                {
                    string[] names = asm.GetManifestResourceNames();
                    for (int i = 0; i < names.Length; i++)
                    {
                        if (names[i].EndsWith(EmbeddedMusicResourceName, StringComparison.OrdinalIgnoreCase))
                        {
                            resStream = asm.GetManifestResourceStream(names[i]);
                            break;
                        }
                    }
                }

                if (resStream == null) return null;

                using (resStream)
                {
                    string cacheDir = null;
                    try
                    {
                        cacheDir = Paths.CachePath;
                        if (!string.IsNullOrEmpty(cacheDir) && !Directory.Exists(cacheDir))
                        {
                            Directory.CreateDirectory(cacheDir);
                        }
                    }
                    catch
                    {
                        cacheDir = null;
                    }

                    if (string.IsNullOrEmpty(cacheDir) || !Directory.Exists(cacheDir))
                    {
                        cacheDir = Path.GetTempPath();
                    }

                    string outPath = Path.Combine(cacheDir, CachedMusicFileName);
                    long expectedLen = resStream.Length;

                    bool needsWrite = true;
                    if (File.Exists(outPath))
                    {
                        FileInfo fi = new FileInfo(outPath);
                        if (fi.Length == expectedLen)
                        {
                            needsWrite = false;
                        }
                    }

                    if (needsWrite)
                    {
                        byte[] buffer = new byte[expectedLen];
                        int offset = 0;
                        while (offset < buffer.Length)
                        {
                            int read = resStream.Read(buffer, offset, buffer.Length - offset);
                            if (read <= 0) break;
                            offset += read;
                        }
                        File.WriteAllBytes(outPath, buffer);
                    }

                    return outPath;
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning("[Dvergr Casino] Failed to extract embedded soundtrack: " + ex.Message);
                return null;
            }
        }

        private class CasinoAudioLoaderBehaviour : MonoBehaviour
        {
        }

        // ====================================================================
        // CASINO SOUND EFFECTS + VANILLA COIN SFX
        // ====================================================================
        public static void PlayChipClink()
        {
            if (!IsSfxEnabled()) return;
            EnsureInitialized();
            if (s_sfxSource != null && s_sfxChip != null) s_sfxSource.PlayOneShot(s_sfxChip, 0.55f);
        }

        public static void PlayCardDeal()
        {
            if (!IsSfxEnabled()) return;
            EnsureInitialized();
            if (s_sfxSource != null && s_sfxCard != null) s_sfxSource.PlayOneShot(s_sfxCard, 0.50f);
        }

        public static void PlayWheelOrReelTick(float pitch = 1f)
        {
            if (!IsSfxEnabled()) return;
            EnsureInitialized();
            if (s_sfxSource != null && s_sfxTick != null)
            {
                s_sfxSource.pitch = Mathf.Clamp(pitch, 0.75f, 1.35f);
                s_sfxSource.PlayOneShot(s_sfxTick, 0.38f);
                s_sfxSource.pitch = 1f;
            }
        }

        public static void PlayDiceRoll()
        {
            if (!IsSfxEnabled()) return;
            EnsureInitialized();
            if (s_sfxSource != null && s_sfxDice != null) s_sfxSource.PlayOneShot(s_sfxDice, 0.60f);
        }

        public static void PlayWinChime(Vector3 worldPos, bool bigJackpot)
        {
            if (!IsSfxEnabled()) return;
            EnsureInitialized();
            if (s_sfxSource != null)
            {
                AudioClip clip = bigJackpot ? s_sfxJackpot : s_sfxWin;
                if (clip != null) s_sfxSource.PlayOneShot(clip, bigJackpot ? 0.78f : 0.58f);
            }

            // Also trigger vanilla Valheim coin-pile placement sound & gold VFX in 3D space if loaded
            if (ZNetScene.instance != null && worldPos != Vector3.zero)
            {
                GameObject sfxCoins = ZNetScene.instance.GetPrefab(bigJackpot ? "sfx_coins_pile_placed" : "sfx_coins_placed");
                if (sfxCoins != null) UnityEngine.Object.Instantiate(sfxCoins, worldPos, Quaternion.identity);

                if (bigJackpot)
                {
                    GameObject vfxCoins = ZNetScene.instance.GetPrefab("vfx_coin_pile_destroyed");
                    if (vfxCoins != null) UnityEngine.Object.Instantiate(vfxCoins, worldPos + Vector3.up * 1.15f, Quaternion.identity);
                }
            }
        }

        private static bool IsSfxEnabled()
        {
            return CasinoConfig.EnableCasinoSfx == null || CasinoConfig.EnableCasinoSfx.Value;
        }

        private static AudioClip GetOrBuildFallbackClip()
        {
            if (s_fallbackClip != null) return s_fallbackClip;

            // Minimal acoustic D-minor 6/8 tavern lute fallback only if OS lacks MPEG audio decoder
            float[] notes = new float[]
            {
                293.66f, 440.00f, 466.16f, 440.00f, 392.00f, 349.23f,
                392.00f, 440.00f, 349.23f, 329.63f, 293.66f, 0f
            };
            float beat = 0.24f;
            float dur = notes.Length * beat + 1.0f;
            int samples = Mathf.CeilToInt(dur * SfxSampleRate);
            float[] buf = new float[samples];
            for (int n = 0; n < notes.Length; n++)
            {
                float hz = notes[n];
                if (hz <= 10f) continue;
                int i0 = Mathf.RoundToInt(n * beat * SfxSampleRate);
                int len = Mathf.Min(samples - i0, Mathf.RoundToInt(0.9f * SfxSampleRate));
                for (int i = 0; i < len; i++)
                {
                    float t = (float)i / SfxSampleRate;
                    float env = Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * 4.0f);
                    buf[i0 + i] += (Mathf.Sin(2f * Mathf.PI * hz * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * hz * t)) * 0.22f * env;
                }
            }
            s_fallbackClip = AudioClip.Create("CasinoFallbackLute", samples, 1, SfxSampleRate, false);
            s_fallbackClip.SetData(buf, 0);
            return s_fallbackClip;
        }

        private static void BuildSfxClips()
        {
            // 1. Chip clink (two crisp ceramic-gold double-clinks)
            s_sfxChip = BuildSimpleClip("CasinoSfx_Chip", 0.16f, (t) =>
            {
                float c1 = Mathf.Exp(-t * 42f) * (Mathf.Sin(2f * Mathf.PI * 1840f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 2920f * t) * 0.4f);
                float t2 = Mathf.Max(0f, t - 0.045f);
                float c2 = (t >= 0.045f) ? Mathf.Exp(-t2 * 48f) * (Mathf.Sin(2f * Mathf.PI * 2180f * t2) * 0.5f + Mathf.Sin(2f * Mathf.PI * 3310f * t2) * 0.35f) : 0f;
                return (c1 + c2) * 0.55f;
            });

            // 2. Card deal (soft parchment slide)
            System.Random rng = new System.Random(777);
            s_sfxCard = BuildSimpleClip("CasinoSfx_Card", 0.11f, (t) =>
            {
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.11f) * Mathf.PI) * Mathf.Exp(-t * 14f);
                return n * env * 0.35f;
            });

            // 3. Wheel / Slot reel wooden-brass tick
            s_sfxTick = BuildSimpleClip("CasinoSfx_Tick", 0.045f, (t) =>
            {
                return Mathf.Exp(-t * 95f) * Mathf.Sin(2f * Mathf.PI * 980f * t) * 0.55f;
            });

            // 4. Dice roll rattle on oak table
            s_sfxDice = BuildSimpleClip("CasinoSfx_Dice", 0.34f, (t) =>
            {
                float sum = 0f;
                float[] hits = new float[] { 0.0f, 0.08f, 0.15f, 0.21f, 0.26f };
                for (int h = 0; h < hits.Length; h++)
                {
                    if (t >= hits[h])
                    {
                        float dt = t - hits[h];
                        sum += Mathf.Exp(-dt * 65f) * Mathf.Sin(2f * Mathf.PI * (620f + h * 110f) * dt) * (0.55f - h * 0.08f);
                    }
                }
                return sum;
            });

            // 5. Win arpeggio (D5 - F#5 - A5 - D6)
            s_sfxWin = BuildSimpleClip("CasinoSfx_Win", 0.75f, (t) =>
            {
                float[] notes = new float[] { 587.33f, 739.99f, 880.0f, 1174.66f };
                float sum = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float st = n * 0.085f;
                    if (t >= st)
                    {
                        float dt = t - st;
                        sum += Mathf.Exp(-dt * 5.5f) * (Mathf.Sin(2f * Mathf.PI * notes[n] * dt) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[n] * dt)) * 0.24f;
                    }
                }
                return sum;
            });

            // 6. Big Jackpot Fanfare (warm Nordic horn + golden chime chord)
            s_sfxJackpot = BuildSimpleClip("CasinoSfx_Jackpot", 1.55f, (t) =>
            {
                float[] notes = new float[] { 293.66f, 440.0f, 587.33f, 739.99f, 880.0f, 1174.66f };
                float sum = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float st = n * 0.09f;
                    if (t >= st)
                    {
                        float dt = t - st;
                        sum += Mathf.Exp(-dt * 2.6f) * (Mathf.Sin(2f * Mathf.PI * notes[n] * dt) + 0.35f * Mathf.Sin(4f * Mathf.PI * notes[n] * dt)) * 0.20f;
                    }
                }
                return Mathf.Clamp(sum, -0.85f, 0.85f);
            });
        }

        private static AudioClip BuildSimpleClip(string name, float durSec, Func<float, float> sampleFn)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(durSec * SfxSampleRate));
            float[] data = new float[samples];
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float raw = sampleFn((float)i / SfxSampleRate);
                lp += (raw - lp) * 0.55f;
                data[i] = Mathf.Clamp(lp, -0.9f, 0.9f);
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, SfxSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    /// <summary>
    /// Smoothly ducks vanilla Valheim MusicMan background music after MusicMan.Update()
    /// while the player is inside the Dvergr Casino dome so Mistlands ambience never clashes with Gwent music.
    /// </summary>
    [HarmonyPatch(typeof(MusicMan), "Update")]
    internal static class Patch_MusicMan_Update_CasinoDuck
    {
        private static void Postfix(MusicMan __instance)
        {
            float fade = CasinoMusicAndSfx.CurrentFadeFactor;
            if (fade <= 0.01f || __instance == null || CasinoMusicAndSfx.MusicManSourceField == null) return;

            AudioSource vanSrc = CasinoMusicAndSfx.MusicManSourceField.GetValue(__instance) as AudioSource;
            if (vanSrc != null && vanSrc.isPlaying)
            {
                vanSrc.volume *= Mathf.Clamp01(1f - fade);
            }
        }
    }
}
