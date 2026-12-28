using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Networking;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Plays 100% authentic original NCSoft Lineage 2 Interlude audio during the Immortal Zaken boss fight:
    /// - Official L2 Grand Boss music: BS01_A (bs01_a.ogg loop) during combat & BS01_D (bs01_d.ogg) on defeat,
    ///   routed through Valheim's MusicMan mixer while claiming LocationMusic silence so vanilla tracks fade out.
    /// - All 56 original L2 WAV SFX (Zaken_anim AnimNotify_Sound + zaken_cast / zaken_shot + L2 steel/armor hits)
    ///   loaded from embedded ZakenL2OriginalSfx.bin.gz with exact frame-synced 14-clip notify timelines.
    /// </summary>
    public static class ZakenOriginalL2Audio
    {
        public const string SfxResourceName = "ZakenL2OriginalSfx.bin.gz";
        public const string MusicCombatResourceName = "ZakenL2_BS01_A.ogg";
        public const string MusicDefeatResourceName = "ZakenL2_BS01_D.ogg";
        private const string SilentMusicName = "zaken_l2_silent";

        private struct AnimNotifyEntry
        {
            public float NormTime;
            public int ClipIdx;
            public float Volume;
        }

        private static readonly FieldInfo s_musicHashesField = AccessTools.Field(typeof(MusicMan), "m_musicHashes");
        private static readonly FieldInfo s_resetMusicTimerField = AccessTools.Field(typeof(MusicMan), "m_resetMusicTimer");
        private static readonly FieldInfo s_locationMusicField = AccessTools.Field(typeof(MusicMan), "m_locationMusic");
        private static readonly FieldInfo s_lastLocationMusicField = AccessTools.Field(typeof(MusicMan), "m_lastLocationMusic");
        private static readonly MethodInfo s_findMusicMethod = AccessTools.Method(typeof(MusicMan), "FindMusic", new Type[] { typeof(string) });
        private static readonly MethodInfo s_getCurrentMusicMethod = AccessTools.Method(typeof(MusicMan), "GetCurrentMusic");
        private static readonly MethodInfo s_stopMusicMethod = AccessTools.Method(typeof(MusicMan), "StopMusic");

        private static bool s_initialized;
        private static bool s_sfxLoadAttempted;
        private static bool s_sfxReady;

        private static AudioClip[] s_clips;
        private static string[] s_clipNames;
        private static Dictionary<string, int> s_clipIndexByName;
        private static float[] s_minIntervalByClip;
        private static float[] s_nextAllowedTimeByClip;
        private static bool[] s_isQuietAmbientLoopByClip;

        private static float[] s_seqDurations;
        private static AnimNotifyEntry[][] s_seqNotifies;

        // Cached SFX lookup indices
        private static int s_idxZakenCast = -1;
        private static int s_idxZakenShot = -1;
        private static int s_idxGhostAtk = -1;
        private static int s_idxCrimdollSpatkSwish = -1;
        private static int s_idxAntarasShock = -1;
        private static int s_idxLightBurstCast = -1;
        private static int s_idxLightBurstShot = -1;
        private static int s_idxFlameBigLoop = -1;
        private static int s_idxFireLoop01 = -1;
        private static int[] s_idxGhostDmg;
        private static int[] s_idxArmorLeather;
        private static int[] s_idxArmorMetalStrong;
        private static int[] s_idxShieldSteel;
        private static int[] s_idxSwordShing;

        // Cached High Five companion weapon, impact, magic, vocal & death SFX
        private static int[] s_idxDaggerSlash;
        private static int s_idxSpearThrust = -1;
        private static int[] s_idxCutlassSlash;
        private static int s_idxZombieHeavySwish = -1;
        private static int[] s_idxCaptainAxeSwing;
        private static int[] s_idxCaptainSpecialSwish;
        private static int[] s_idxValeMeleeSwish;
        private static int[] s_idxArmorMetalAlt;
        private static int[] s_idxArmorBone;
        private static int[] s_idxCaptainAtkVoice;
        private static int s_idxDollAtkVoice = -1;
        private static int s_idxZombieAtkVoice = -1;
        private static int s_idxValeAtkVoice = -1;
        private static int s_idxAntarasBreathShot = -1;
        private static int s_idxSpikeAtkWeap1 = -1;
        private static int s_idxAntarasCrack = -1;
        private static int s_idxAntarasFoot = -1;
        private static int s_idxAntarasFear = -1;
        private static int[] s_idxZombieDmg;
        private static int[] s_idxDollDmg;
        private static int[] s_idxValeDmg;
        private static int s_idxCaptainDeath = -1;
        private static int s_idxDollDeath = -1;
        private static int s_idxZombieDeath = -1;
        private static int s_idxValeDeath = -1;

        // Playback root & sources
        private static GameObject s_audioRoot;
        private static AudioSource[] s_sfxPool;
        private static int s_sfxPoolCursor;
        private static AudioMixerGroup s_sfxMixerGroup;
        private static bool s_sfxMixerResolved;
        private static AudioSource s_musicSource;
        private static AudioSource s_musicBoostSource;
        private static AudioSource s_lanternFlameLoopSrc;
        private static AudioSource s_lanternHarmonicLoopSrc;
        private static float s_lanternFlameVol;
        private static float s_lanternHarmonicVol;

        // OGG music async loading state
        private static bool s_musicLoadStarted;
        private static UnityWebRequest s_uwrCombat;
        private static UnityWebRequest s_uwrDefeat;
        private static AudioClip s_clipBs01A;
        private static AudioClip s_clipBs01D;
        private static bool s_silentTrackRegistered;
        private static AudioClip s_silentClip;
        private static bool s_claimingValheimSilence;

        // Music state machine
        private static float s_musicFadeEnv;
        private static int s_musicActiveTrack; // 0 = none, 1 = BS01_A, 2 = BS01_D
        private static float s_victoryMusicTimer;
        private static Vector3 s_victoryWorldPos;
        private static bool s_victoryStartedPlaying;

        // Independent ClipDeath sound timeline (Valheim destroys Zaken's GameObject on the death frame!)
        private static bool s_deathTimelineActive;
        private static float s_deathTimelineTime;
        private static Vector3 s_deathTimelinePos;
        private static float s_lastDefeatNotifyRealtime = -99f;

        // Anti-spam throttles
        private static float s_nextDamagedTime;
        private static float s_nextHitPlayerTime;
        private static float s_nextShieldBlockTime;
        private static float s_nextSkillShotTime;
        private static float s_nextCompVoiceTime;
        private static float s_nextCompDmgTime;
        private static float s_nextCompHitPlayerTime;
        private static int s_rapierLaunchCounter;
        private static float s_lastRapierLaunchTime = -99f;

        public static bool IsPlayingDeathTimeline
        {
            get { return s_deathTimelineActive; }
        }

        public static void Init()
        {
            s_initialized = true;
            s_victoryMusicTimer = 0f;
            s_victoryStartedPlaying = false;
            s_deathTimelineActive = false;
            s_deathTimelineTime = 0f;
            s_musicFadeEnv = 0f;
            s_musicActiveTrack = 0;
            s_claimingValheimSilence = false;
            s_nextDamagedTime = 0f;
            s_nextHitPlayerTime = 0f;
            s_nextShieldBlockTime = 0f;
            s_nextSkillShotTime = 0f;
            s_nextCompVoiceTime = 0f;
            s_nextCompDmgTime = 0f;
            s_nextCompHitPlayerTime = 0f;
        }

        public static void Prewarm()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            EnsureAudioRoot();
            EnsureSfxLoaded();
            EnsureMusicLoadingStarted();
        }

        public static void Shutdown()
        {
            ReleaseValheimMusicSilence();
            DisposeRequest(ref s_uwrCombat);
            DisposeRequest(ref s_uwrDefeat);
            s_musicLoadStarted = false;

            if (s_musicSource != null)
            {
                s_musicSource.Stop();
                s_musicSource.clip = null;
            }
            if (s_musicBoostSource != null)
            {
                s_musicBoostSource.Stop();
                s_musicBoostSource.clip = null;
            }
            if (s_lanternFlameLoopSrc != null)
            {
                s_lanternFlameLoopSrc.Stop();
                s_lanternFlameLoopSrc.clip = null;
            }
            if (s_lanternHarmonicLoopSrc != null)
            {
                s_lanternHarmonicLoopSrc.Stop();
                s_lanternHarmonicLoopSrc.clip = null;
            }
            if (s_audioRoot != null)
            {
                UnityEngine.Object.Destroy(s_audioRoot);
                s_audioRoot = null;
            }
            s_sfxPool = null;
            s_musicSource = null;
            s_musicBoostSource = null;
            s_lanternFlameLoopSrc = null;
            s_lanternHarmonicLoopSrc = null;
            s_lanternFlameVol = 0f;
            s_lanternHarmonicVol = 0f;
            s_sfxMixerGroup = null;
            s_sfxMixerResolved = false;
            s_silentTrackRegistered = false;
            s_deathTimelineActive = false;
            s_victoryMusicTimer = 0f;
            s_musicFadeEnv = 0f;
            s_musicActiveTrack = 0;
            s_initialized = false;
        }

        private static void DisposeRequest(ref UnityWebRequest uwr)
        {
            if (uwr != null)
            {
                try { uwr.Dispose(); } catch { }
                uwr = null;
            }
        }

        private static void EnsureAudioRoot()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (s_audioRoot != null) return;

            s_audioRoot = new GameObject("ZakenL2AudioRoot");
            UnityEngine.Object.DontDestroyOnLoad(s_audioRoot);

            s_sfxPool = new AudioSource[14];
            for (int i = 0; i < s_sfxPool.Length; i++)
            {
                AudioSource src = s_audioRoot.AddComponent<AudioSource>();
                src.spatialBlend = 0f;
                src.playOnAwake = false;
                src.loop = false;
                src.bypassEffects = true;
                src.bypassListenerEffects = true;
                src.bypassReverbZones = true;
                s_sfxPool[i] = src;
            }

            s_musicSource = s_audioRoot.AddComponent<AudioSource>();
            s_musicSource.spatialBlend = 0f;
            s_musicSource.playOnAwake = false;
            s_musicSource.loop = true;
            s_musicSource.bypassEffects = true;
            s_musicSource.bypassListenerEffects = true;
            s_musicSource.bypassReverbZones = true;
            s_musicSource.volume = 0f;

            s_musicBoostSource = s_audioRoot.AddComponent<AudioSource>();
            s_musicBoostSource.spatialBlend = 0f;
            s_musicBoostSource.playOnAwake = false;
            s_musicBoostSource.loop = true;
            s_musicBoostSource.bypassEffects = true;
            s_musicBoostSource.bypassListenerEffects = true;
            s_musicBoostSource.bypassReverbZones = true;
            s_musicBoostSource.volume = 0f;

            s_lanternFlameLoopSrc = s_audioRoot.AddComponent<AudioSource>();
            s_lanternFlameLoopSrc.spatialBlend = 0f;
            s_lanternFlameLoopSrc.playOnAwake = false;
            s_lanternFlameLoopSrc.loop = true;
            s_lanternFlameLoopSrc.bypassEffects = true;
            s_lanternFlameLoopSrc.bypassListenerEffects = true;
            s_lanternFlameLoopSrc.bypassReverbZones = true;
            s_lanternFlameLoopSrc.volume = 0f;

            s_lanternHarmonicLoopSrc = s_audioRoot.AddComponent<AudioSource>();
            s_lanternHarmonicLoopSrc.spatialBlend = 0f;
            s_lanternHarmonicLoopSrc.playOnAwake = false;
            s_lanternHarmonicLoopSrc.loop = true;
            s_lanternHarmonicLoopSrc.pitch = 1.06f;
            s_lanternHarmonicLoopSrc.bypassEffects = true;
            s_lanternHarmonicLoopSrc.bypassListenerEffects = true;
            s_lanternHarmonicLoopSrc.bypassReverbZones = true;
            s_lanternHarmonicLoopSrc.volume = 0f;
        }

        private static void ResolveSfxMixerIfNeeded()
        {
            if (s_sfxMixerResolved) return;
            if (AudioMan.instance == null || AudioMan.instance.m_masterMixer == null) return;
            s_sfxMixerResolved = true;
            try
            {
                AudioMixerGroup[] groups = AudioMan.instance.m_masterMixer.FindMatchingGroups("SFX");
                if (groups != null && groups.Length > 0)
                {
                    s_sfxMixerGroup = groups[0];
                }
                else
                {
                    groups = AudioMan.instance.m_masterMixer.FindMatchingGroups("Master");
                    if (groups != null && groups.Length > 0)
                    {
                        s_sfxMixerGroup = groups[0];
                    }
                }
            }
            catch { }

            if (s_sfxPool != null && s_sfxMixerGroup != null)
            {
                for (int i = 0; i < s_sfxPool.Length; i++)
                {
                    if (s_sfxPool[i] != null) s_sfxPool[i].outputAudioMixerGroup = s_sfxMixerGroup;
                }
            }
            if (s_lanternFlameLoopSrc != null && s_sfxMixerGroup != null)
            {
                s_lanternFlameLoopSrc.outputAudioMixerGroup = s_sfxMixerGroup;
            }
            if (s_lanternHarmonicLoopSrc != null && s_sfxMixerGroup != null)
            {
                s_lanternHarmonicLoopSrc.outputAudioMixerGroup = s_sfxMixerGroup;
            }
        }

        private static Stream OpenEmbeddedResourceStream(string resourceName)
        {
            Assembly asm = typeof(ZakenOriginalL2Audio).Assembly;
            string[] names = asm.GetManifestResourceNames();
            for (int i = 0; i < names.Length; i++)
            {
                string n = names[i];
                if (n != null && n.EndsWith(resourceName, StringComparison.OrdinalIgnoreCase))
                {
                    return asm.GetManifestResourceStream(n);
                }
            }
            return null;
        }

        private static void EnsureSfxLoaded()
        {
            if (s_sfxLoadAttempted) return;
            s_sfxLoadAttempted = true;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;

            try
            {
                Stream stream = OpenEmbeddedResourceStream(SfxResourceName);
                if (stream == null)
                {
                    PiratesModule.LogError("[ZakenL2Audio] Embedded resource not found: " + SfxResourceName);
                    return;
                }

                byte[] raw;
                using (stream)
                using (GZipStream gz = new GZipStream(stream, CompressionMode.Decompress))
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[16384];
                    int read;
                    while ((read = gz.Read(buf, 0, buf.Length)) > 0)
                    {
                        ms.Write(buf, 0, read);
                    }
                    raw = ms.ToArray();
                }

                using (MemoryStream rms = new MemoryStream(raw))
                using (BinaryReader br = new BinaryReader(rms))
                {
                    if (br.ReadByte() != 'Z' || br.ReadByte() != 'K' || br.ReadByte() != 'S' || br.ReadByte() != 'F')
                    {
                        PiratesModule.LogError("[ZakenL2Audio] Invalid magic header in " + SfxResourceName);
                        return;
                    }

                    int sndCount = br.ReadUInt16();
                    s_clips = new AudioClip[sndCount];
                    s_clipNames = new string[sndCount];
                    s_clipIndexByName = new Dictionary<string, int>(sndCount, StringComparer.OrdinalIgnoreCase);
                    s_minIntervalByClip = new float[sndCount];
                    s_nextAllowedTimeByClip = new float[sndCount];
                    s_isQuietAmbientLoopByClip = new bool[sndCount];

                    const float inv16 = 1.0f / 32768.0f;
                    for (int i = 0; i < sndCount; i++)
                    {
                        int nlen = br.ReadByte();
                        string name = System.Text.Encoding.UTF8.GetString(br.ReadBytes(nlen));
                        int sampleRate = br.ReadInt32();
                        int sampleCount = br.ReadInt32();
                        float[] samples = new float[sampleCount];
                        for (int s = 0; s < sampleCount; s++)
                        {
                            samples[s] = br.ReadInt16() * inv16;
                        }

                        string lowName = (name != null) ? name.ToLowerInvariant() : "";
                        // Apply 120ms equal-power tail->head crossfade on lantern flame loops for click-free looping!
                        if (lowName == "flame_big_loop" || lowName == "fire_loop_01")
                        {
                            int fadeLen = Mathf.Min(samples.Length / 4, (int)(sampleRate * 0.12f));
                            if (fadeLen > 16)
                            {
                                int mainLen = samples.Length - fadeLen;
                                float[] looped = new float[mainLen];
                                Array.Copy(samples, 0, looped, 0, mainLen);
                                for (int k = 0; k < fadeLen; k++)
                                {
                                    float u = (float)k / (float)fadeLen;
                                    float headGain = Mathf.Sin(u * Mathf.PI * 0.5f);
                                    float tailGain = Mathf.Cos(u * Mathf.PI * 0.5f);
                                    looped[k] = samples[k] * headGain + samples[mainLen + k] * tailGain;
                                }
                                samples = looped;
                                sampleCount = mainLen;
                            }
                        }

                        AudioClip clip = AudioClip.Create("L2_" + name, sampleCount, 1, sampleRate, false);
                        clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
                        clip.SetData(samples, 0);

                        s_clips[i] = clip;
                        s_clipNames[i] = name;
                        s_clipIndexByName[name] = i;
                        s_minIntervalByClip[i] = ComputeMinIntervalForSound(name, clip.length);
                        s_nextAllowedTimeByClip[i] = 0f;
                        s_isQuietAmbientLoopByClip[i] =
                            (lowName == "m_vampire_float_loop" ||
                             lowName == "m_weaver_float_loop" ||
                             lowName == "crimdoll_step_loop" ||
                             lowName == "d_horror_08");
                    }

                    int seqCount = br.ReadUInt16();
                    s_seqDurations = new float[seqCount];
                    s_seqNotifies = new AnimNotifyEntry[seqCount][];
                    for (int q = 0; q < seqCount; q++)
                    {
                        float dur = br.ReadSingle();
                        int nc = br.ReadUInt16();
                        s_seqDurations[q] = Mathf.Max(0.03f, dur);
                        AnimNotifyEntry[] arr = new AnimNotifyEntry[nc];
                        for (int e = 0; e < nc; e++)
                        {
                            AnimNotifyEntry ent = new AnimNotifyEntry();
                            ent.NormTime = br.ReadSingle();
                            ent.ClipIdx = br.ReadUInt16();
                            ent.Volume = br.ReadByte() * (1.0f / 255.0f);
                            arr[e] = ent;
                        }
                        s_seqNotifies[q] = arr;
                    }

                    CacheKeySoundIndices();
                    s_sfxReady = true;
                    PiratesModule.LogInfo(string.Format("[ZakenL2Audio] Loaded {0} original Lineage 2 WAV sounds & {1} anim notify timelines.",
                        sndCount, seqCount));
                }
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("[ZakenL2Audio] Failed loading " + SfxResourceName + ": " + ex);
            }
        }

        private static float ComputeMinIntervalForSound(string name, float clipLen)
        {
            string low = (name != null) ? name.ToLowerInvariant() : "";
            if (low == "itemdrop_weapon_sword" || low == "itemdrop_weapon_dagger")
            {
                return 0.04f;
            }
            if (low.Contains("_loop"))
            {
                return Mathf.Max(1.8f, clipLen * 0.92f);
            }
            if (clipLen >= 2.2f &&
                (low.Contains("wait") || low.Contains("idle") || low.Contains("breathe") || low.Contains("d_horror")))
            {
                return Mathf.Max(1.8f, clipLen * 0.92f);
            }
            return 0.06f;
        }

        private static int FindClipIdx(string name)
        {
            if (s_clipIndexByName == null) return -1;
            int idx;
            return s_clipIndexByName.TryGetValue(name, out idx) ? idx : -1;
        }

        private static void CacheKeySoundIndices()
        {
            s_idxZakenCast = FindClipIdx("zaken_cast");
            s_idxZakenShot = FindClipIdx("zaken_shot");
            s_idxGhostAtk = FindClipIdx("h_ghost_atk");
            s_idxCrimdollSpatkSwish = FindClipIdx("crimdoll_spatk_swish");
            s_idxAntarasShock = FindClipIdx("antaras_shock");
            s_idxLightBurstCast = FindClipIdx("light_burst_cast");
            s_idxLightBurstShot = FindClipIdx("light_burst_shot");
            s_idxFlameBigLoop = FindClipIdx("flame_big_loop");
            s_idxFireLoop01 = FindClipIdx("fire_loop_01");
            s_idxGhostDmg = new int[] { FindClipIdx("h_ghost_dmg_1"), FindClipIdx("h_ghost_dmg_2"), FindClipIdx("h_ghost_dmg_3") };
            s_idxArmorLeather = new int[] { FindClipIdx("armor_leather_1"), FindClipIdx("armor_leather_2") };
            s_idxArmorMetalStrong = new int[] { FindClipIdx("armor_metal_strong_1"), FindClipIdx("armor_metal_strong_2"), FindClipIdx("armor_metal_strong_3") };
            s_idxShieldSteel = new int[] { FindClipIdx("shield_steel_1"), FindClipIdx("shield_steel_2"), FindClipIdx("shield_steel_3") };
            s_idxSwordShing = new int[] { FindClipIdx("public_sword_shing_1"), FindClipIdx("public_sword_shing_2"), FindClipIdx("public_sword_shing_3") };

            s_idxDaggerSlash = new int[] { FindClipIdx("dagger_1"), FindClipIdx("dagger_2"), FindClipIdx("dagger_3"), FindClipIdx("catthecat_swish_1"), FindClipIdx("catthecat_swish_2") };
            s_idxSpearThrust = FindClipIdx("spear_3");
            s_idxCutlassSlash = new int[] { FindClipIdx("sword_mid_1"), FindClipIdx("sword_mid_2"), FindClipIdx("sword_mid_3"), FindClipIdx("zombie_swish") };
            s_idxZombieHeavySwish = FindClipIdx("spike_s_atk_weap_2");
            s_idxCaptainAxeSwing = new int[] { FindClipIdx("axe_1"), FindClipIdx("axe_2"), FindClipIdx("axe_3"), FindClipIdx("sword_great_6") };
            s_idxCaptainSpecialSwish = new int[] { FindClipIdx("bloody_q_swish"), FindClipIdx("hungry_spirit_swish") };
            s_idxValeMeleeSwish = new int[] { FindClipIdx("hanged_man_swish"), FindClipIdx("death_blader_swish") };
            s_idxArmorMetalAlt = new int[] { FindClipIdx("armor_metal_alt_1"), FindClipIdx("armor_metal_alt_2") };
            s_idxArmorBone = new int[] { FindClipIdx("armor_bone_1"), FindClipIdx("armor_bone_2") };
            s_idxCaptainAtkVoice = new int[] { FindClipIdx("z_lizard_matriach_atk"), FindClipIdx("hungry_spirit_atk") };
            s_idxDollAtkVoice = FindClipIdx("dryad_atk");
            s_idxZombieAtkVoice = FindClipIdx("zombie_atkwait");
            s_idxValeAtkVoice = FindClipIdx("death_knight_atk");
            s_idxAntarasBreathShot = FindClipIdx("antaras_breath_shot");
            s_idxSpikeAtkWeap1 = FindClipIdx("spike_atk_weap_1");
            s_idxAntarasCrack = FindClipIdx("antaras_crack");
            s_idxAntarasFoot = FindClipIdx("antaras_foot");
            s_idxAntarasFear = FindClipIdx("antaras_fear");
            s_idxZombieDmg = new int[] { FindClipIdx("zombie_dmg_1"), FindClipIdx("zombie_dmg_2") };
            s_idxDollDmg = new int[] { FindClipIdx("elf_ghost_dmg_1"), FindClipIdx("elf_ghost_dmg_3") };
            s_idxValeDmg = new int[] { FindClipIdx("death_knight_dmg_1"), FindClipIdx("death_knight_dmg_2") };
            s_idxCaptainDeath = FindClipIdx("z_lizard_shaman_death");
            s_idxDollDeath = FindClipIdx("elf_ghost_death");
            s_idxZombieDeath = FindClipIdx("zombie_death");
            s_idxValeDeath = FindClipIdx("shadow_death");
        }

        private static string ExtractEmbeddedFileToCache(string resourceName, string cacheDir)
        {
            try
            {
                Stream stream = OpenEmbeddedResourceStream(resourceName);
                if (stream == null)
                {
                    PiratesModule.LogError("[ZakenL2Audio] Embedded music not found: " + resourceName);
                    return null;
                }
                using (stream)
                {
                    string outPath = Path.Combine(cacheDir, resourceName);
                    long expectedLen = stream.Length;
                    if (!File.Exists(outPath) || new FileInfo(outPath).Length != expectedLen)
                    {
                        using (FileStream fs = File.Create(outPath))
                        {
                            byte[] buf = new byte[16384];
                            int r;
                            while ((r = stream.Read(buf, 0, buf.Length)) > 0)
                            {
                                fs.Write(buf, 0, r);
                            }
                        }
                    }
                    return outPath;
                }
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("[ZakenL2Audio] Failed extracting " + resourceName + ": " + ex);
                return null;
            }
        }

        private static void EnsureMusicLoadingStarted()
        {
            if (s_musicLoadStarted) return;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            s_musicLoadStarted = true;

            try
            {
                string cacheDir = Path.Combine(Application.temporaryCachePath, "ZakenShip_L2Audio");
                if (!Directory.Exists(cacheDir)) Directory.CreateDirectory(cacheDir);

                string combatPath = ExtractEmbeddedFileToCache(MusicCombatResourceName, cacheDir);
                if (!string.IsNullOrEmpty(combatPath))
                {
                    string cUri = new Uri(combatPath).AbsoluteUri;
                    DownloadHandlerAudioClip dhC = new DownloadHandlerAudioClip(cUri, AudioType.OGGVORBIS);
                    dhC.compressed = false;
                    dhC.streamAudio = false;
                    s_uwrCombat = new UnityWebRequest(cUri, UnityWebRequest.kHttpVerbGET, dhC, null);
                    s_uwrCombat.SendWebRequest();
                }

                string defeatPath = ExtractEmbeddedFileToCache(MusicDefeatResourceName, cacheDir);
                if (!string.IsNullOrEmpty(defeatPath))
                {
                    string dUri = new Uri(defeatPath).AbsoluteUri;
                    DownloadHandlerAudioClip dhD = new DownloadHandlerAudioClip(dUri, AudioType.OGGVORBIS);
                    dhD.compressed = false;
                    dhD.streamAudio = false;
                    s_uwrDefeat = new UnityWebRequest(dUri, UnityWebRequest.kHttpVerbGET, dhD, null);
                    s_uwrDefeat.SendWebRequest();
                }
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("[ZakenL2Audio] Failed starting OGG load: " + ex);
            }
        }

        private static AudioClip BoostAndSoftLimitMusicClip(AudioClip src, string newName, float targetRms)
        {
            if (src == null) return null;
            try
            {
                int total = src.samples * src.channels;
                if (total <= 0) return src;
                float[] data = new float[total];
                if (!src.GetData(data, 0))
                {
                    src.name = newName;
                    src.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    return src;
                }

                double sumSq = 0.0;
                int activeCount = 0;
                for (int i = 0; i < total; i++)
                {
                    float s = data[i];
                    if (Mathf.Abs(s) > 0.002f)
                    {
                        sumSq += (double)(s * s);
                        activeCount++;
                    }
                }
                float rms = (activeCount > 0) ? Mathf.Sqrt((float)(sumSq / activeCount)) : 0.10f;
                float gain = Mathf.Clamp(targetRms / Mathf.Max(0.02f, rms), 1.45f, 3.60f);

                for (int i = 0; i < total; i++)
                {
                    float v = data[i] * gain;
                    float av = Mathf.Abs(v);
                    if (av > 0.62f)
                    {
                        float excess = av - 0.62f;
                        float comp = 0.62f + (0.35f * excess) / (0.35f + excess * 0.85f);
                        v = (v >= 0f) ? comp : -comp;
                    }
                    data[i] = Mathf.Clamp(v, -0.97f, 0.97f);
                }

                AudioClip boosted = AudioClip.Create(newName, src.samples, src.channels, src.frequency, false);
                boosted.hideFlags = HideFlags.DontUnloadUnusedAsset;
                boosted.SetData(data, 0);
                UnityEngine.Object.Destroy(src);
                return boosted;
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("[ZakenL2Audio] Failed mastering music clip " + newName + ": " + ex);
                src.name = newName;
                src.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return src;
            }
        }

        private static void PollMusicRequests()
        {
            if (s_uwrCombat != null && s_uwrCombat.isDone)
            {
                try
                {
                    if (s_uwrCombat.result == UnityWebRequest.Result.Success)
                    {
                        AudioClip clip = DownloadHandlerAudioClip.GetContent(s_uwrCombat);
                        if (clip != null)
                        {
                            s_clipBs01A = BoostAndSoftLimitMusicClip(clip, "ZakenL2_BS01_A", 0.29f);
                            PiratesModule.LogInfo(string.Format("[ZakenL2Audio] Loaded & boosted original L2 music BS01_A ({0:0.00}s).", s_clipBs01A.length));
                        }
                    }
                    else
                    {
                        PiratesModule.LogError("[ZakenL2Audio] Failed decoding BS01_A.ogg: " + s_uwrCombat.error);
                    }
                }
                catch (Exception ex)
                {
                    PiratesModule.LogError("[ZakenL2Audio] Exception reading BS01_A: " + ex);
                }
                DisposeRequest(ref s_uwrCombat);
            }

            if (s_uwrDefeat != null && s_uwrDefeat.isDone)
            {
                try
                {
                    if (s_uwrDefeat.result == UnityWebRequest.Result.Success)
                    {
                        AudioClip clip = DownloadHandlerAudioClip.GetContent(s_uwrDefeat);
                        if (clip != null)
                        {
                            s_clipBs01D = BoostAndSoftLimitMusicClip(clip, "ZakenL2_BS01_D", 0.29f);
                            PiratesModule.LogInfo(string.Format("[ZakenL2Audio] Loaded & boosted original L2 music BS01_D ({0:0.00}s).", s_clipBs01D.length));
                        }
                    }
                    else
                    {
                        PiratesModule.LogError("[ZakenL2Audio] Failed decoding BS01_D.ogg: " + s_uwrDefeat.error);
                    }
                }
                catch (Exception ex)
                {
                    PiratesModule.LogError("[ZakenL2Audio] Exception reading BS01_D: " + ex);
                }
                DisposeRequest(ref s_uwrDefeat);
            }
        }

        private static void EnsureSilentTrackRegisteredOnMusicMan()
        {
            if (s_silentTrackRegistered || MusicMan.instance == null) return;
            if (MusicMan.instance.m_music == null) return;

            try
            {
                if (s_silentClip == null)
                {
                    s_silentClip = AudioClip.Create("ZakenL2SilentPlaceholder", 22050, 1, 22050, false);
                    s_silentClip.hideFlags = HideFlags.DontUnloadUnusedAsset;
                }

                MusicMan.NamedMusic nm = (s_findMusicMethod != null)
                    ? (MusicMan.NamedMusic)s_findMusicMethod.Invoke(MusicMan.instance, new object[] { SilentMusicName })
                    : null;
                if (nm == null)
                {
                    nm = new MusicMan.NamedMusic();
                    nm.m_name = SilentMusicName;
                    nm.m_clips = new AudioClip[] { s_silentClip };
                    nm.m_volume = 0f;
                    nm.m_fadeInTime = 0.5f;
                    nm.m_alwaysFadeout = true;
                    nm.m_loop = true;
                    nm.m_resume = false;
                    nm.m_enabled = true;
                    nm.m_ambientMusic = false;

                    MusicMan.instance.m_music.Add(nm);
                    Dictionary<int, MusicMan.NamedMusic> hashes =
                        (s_musicHashesField != null)
                            ? (Dictionary<int, MusicMan.NamedMusic>)s_musicHashesField.GetValue(MusicMan.instance)
                            : null;
                    if (hashes != null)
                    {
                        hashes[SilentMusicName.GetStableHashCode()] = nm;
                    }
                }

                if (s_musicSource != null && MusicMan.instance.m_musicMixer != null)
                {
                    s_musicSource.outputAudioMixerGroup = MusicMan.instance.m_musicMixer;
                }
                if (s_musicBoostSource != null && MusicMan.instance.m_musicMixer != null)
                {
                    s_musicBoostSource.outputAudioMixerGroup = MusicMan.instance.m_musicMixer;
                }
                s_silentTrackRegistered = true;
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("[ZakenL2Audio] Failed registering silent MusicMan override: " + ex);
            }
        }

        private static void ClaimValheimMusicSilence()
        {
            if (MusicMan.instance == null) return;
            EnsureSilentTrackRegisteredOnMusicMan();
            if (!s_silentTrackRegistered) return;

            if (s_resetMusicTimerField != null)
            {
                s_resetMusicTimerField.SetValue(MusicMan.instance, 0f);
            }
            MusicMan.instance.LocationMusic(SilentMusicName);
            s_claimingValheimSilence = true;
        }

        private static void ReleaseValheimMusicSilence()
        {
            if (!s_claimingValheimSilence) return;
            s_claimingValheimSilence = false;
            if (MusicMan.instance == null) return;
            try
            {
                if (s_locationMusicField != null)
                {
                    string curLoc = s_locationMusicField.GetValue(MusicMan.instance) as string;
                    if (string.Equals(curLoc, SilentMusicName, StringComparison.Ordinal))
                    {
                        s_locationMusicField.SetValue(MusicMan.instance, null);
                    }
                }
                if (s_lastLocationMusicField != null)
                {
                    string lastLoc = s_lastLocationMusicField.GetValue(MusicMan.instance) as string;
                    if (string.Equals(lastLoc, SilentMusicName, StringComparison.Ordinal))
                    {
                        s_lastLocationMusicField.SetValue(MusicMan.instance, null);
                    }
                }
                string curMusic = (s_getCurrentMusicMethod != null)
                    ? (s_getCurrentMusicMethod.Invoke(MusicMan.instance, null) as string)
                    : null;
                if (string.Equals(curMusic, SilentMusicName, StringComparison.Ordinal) && s_stopMusicMethod != null)
                {
                    s_stopMusicMethod.Invoke(MusicMan.instance, null);
                }
            }
            catch { }
        }

        public static void UpdateTick()
        {
            if (!s_initialized) return;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;

            if (Player.m_localPlayer == null || ZNet.instance == null)
            {
                s_deathTimelineActive = false;
                s_victoryMusicTimer = 0f;
                s_musicFadeEnv = 0f;
                s_musicActiveTrack = 0;
                s_lanternFlameVol = 0f;
                s_lanternHarmonicVol = 0f;
                if (s_musicSource != null && s_musicSource.isPlaying) s_musicSource.Stop();
                if (s_musicBoostSource != null && s_musicBoostSource.isPlaying) s_musicBoostSource.Stop();
                if (s_lanternFlameLoopSrc != null && s_lanternFlameLoopSrc.isPlaying) s_lanternFlameLoopSrc.Stop();
                if (s_lanternHarmonicLoopSrc != null && s_lanternHarmonicLoopSrc.isPlaying) s_lanternHarmonicLoopSrc.Stop();
                ReleaseValheimMusicSilence();
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f);
            EnsureAudioRoot();
            EnsureSfxLoaded();
            EnsureMusicLoadingStarted();
            ResolveSfxMixerIfNeeded();
            PollMusicRequests();

            // 1. Advance independent ClipDeath L2 sound timeline after Zaken's GameObject is destroyed
            if (s_deathTimelineActive && s_seqDurations != null && ZakenNativeL2Animator.ClipDeath < s_seqDurations.Length)
            {
                float deathDur = s_seqDurations[ZakenNativeL2Animator.ClipDeath];
                float prevNorm = Mathf.Clamp01(s_deathTimelineTime / deathDur);
                s_deathTimelineTime += Mathf.Clamp(Time.deltaTime, 0f, 0.08f);
                float curNorm = Mathf.Clamp01(s_deathTimelineTime / deathDur);
                PlayAnimNotifyRange(ZakenNativeL2Animator.ClipDeath, prevNorm, curNorm, false, s_deathTimelinePos, true);
                if (s_deathTimelineTime >= deathDur)
                {
                    s_deathTimelineActive = false;
                }
            }

            // 2. Drive BS01_A / BS01_D music state machine
            UpdateBattleMusic(dt);

            // 3. Drive seamless L2 fire crackle loop for nearest lit Candle Barrel
            UpdateDaylightLanternLoopAudio(dt);
        }

        private static void UpdateDaylightLanternLoopAudio(float dt)
        {
            if (s_lanternFlameLoopSrc == null || s_lanternHarmonicLoopSrc == null) return;
            s_lanternFlameVol = 0f;
            s_lanternHarmonicVol = 0f;
            s_lanternFlameLoopSrc.volume = 0f;
            s_lanternHarmonicLoopSrc.volume = 0f;
            if (s_lanternFlameLoopSrc.isPlaying) s_lanternFlameLoopSrc.Stop();
            if (s_lanternHarmonicLoopSrc.isPlaying) s_lanternHarmonicLoopSrc.Stop();
        }

        private static float ComputeStereoPan(Vector3 worldPos, float dist)
        {
            Camera cam = (Utils.GetMainCamera() != null) ? Utils.GetMainCamera() : Camera.main;
            if (cam != null && dist > 0.25f)
            {
                Vector3 dir = (worldPos - cam.transform.position);
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    return Mathf.Clamp(Vector3.Dot(cam.transform.right, dir.normalized) * 0.45f, -0.55f, 0.55f);
                }
            }
            return 0f;
        }

        private static void UpdateBattleMusic(float dt)
        {
            if (s_musicSource == null) return;
            Player local = Player.m_localPlayer;
            if (local == null) return;

            Vector3 pPos = local.transform.position;
            int desiredTrack = 0;
            float targetVol = 0f;

            if (s_victoryMusicTimer > 0f)
            {
                s_victoryMusicTimer -= dt;
                float distV = Vector3.Distance(pPos, s_victoryWorldPos);
                if (distV <= 165f && s_clipBs01D != null)
                {
                    desiredTrack = 2;
                    float tailFade = (s_victoryMusicTimer < 2.0f) ? Mathf.Clamp01(s_victoryMusicTimer / 2.0f) : 1.0f;
                    targetVol = 1.00f * tailFade;
                    if (s_victoryStartedPlaying && s_musicActiveTrack == 2 && !s_musicSource.isPlaying)
                    {
                        s_victoryMusicTimer = 0f;
                        desiredTrack = 0;
                        targetVol = 0f;
                    }
                }
                else if (distV > 165f)
                {
                    s_victoryMusicTimer = 0f;
                }
            }
            else
            {
                AdmiralMorgrimBossController boss = AdmiralMorgrimBossController.ActiveInstance;
                if (boss != null && boss.gameObject != null && boss.IsEngaged)
                {
                    Character bc = boss.GetComponent<Character>();
                    if (bc != null && !bc.IsDead())
                    {
                        float distB = Vector3.Distance(pPos, boss.transform.position);
                        if (distB <= 140f && s_clipBs01A != null)
                        {
                            desiredTrack = 1;
                            targetVol = 1.00f;
                        }
                    }
                }
            }

            if (desiredTrack != 0)
            {
                ClaimValheimMusicSilence();
                if (MusicMan.instance != null && MusicMan.instance.m_musicMixer != null)
                {
                    if (s_musicSource.outputAudioMixerGroup != MusicMan.instance.m_musicMixer)
                    {
                        s_musicSource.outputAudioMixerGroup = MusicMan.instance.m_musicMixer;
                    }
                    if (s_musicBoostSource != null && s_musicBoostSource.outputAudioMixerGroup != MusicMan.instance.m_musicMixer)
                    {
                        s_musicBoostSource.outputAudioMixerGroup = MusicMan.instance.m_musicMixer;
                    }
                }

                if (desiredTrack != s_musicActiveTrack)
                {
                    s_musicActiveTrack = desiredTrack;
                    AudioClip targetClip = (desiredTrack == 2) ? s_clipBs01D : s_clipBs01A;
                    bool shouldLoop = (desiredTrack == 1);

                    s_musicSource.Stop();
                    s_musicSource.clip = targetClip;
                    s_musicSource.loop = shouldLoop;
                    s_musicSource.time = 0f;
                    s_musicSource.Play();

                    if (s_musicBoostSource != null)
                    {
                        s_musicBoostSource.Stop();
                        s_musicBoostSource.clip = targetClip;
                        s_musicBoostSource.loop = shouldLoop;
                        s_musicBoostSource.time = 0f;
                        s_musicBoostSource.Play();
                    }

                    if (desiredTrack == 2) s_victoryStartedPlaying = true;
                }
                else if (desiredTrack == 1 && !s_musicSource.isPlaying)
                {
                    s_musicSource.Play();
                    if (s_musicBoostSource != null && !s_musicBoostSource.isPlaying)
                    {
                        s_musicBoostSource.time = s_musicSource.time;
                        s_musicBoostSource.Play();
                    }
                }

                float rate = (targetVol > s_musicFadeEnv) ? (dt / 0.9f) : (dt / 1.4f);
                s_musicFadeEnv = Mathf.MoveTowards(s_musicFadeEnv, targetVol, rate);
            }
            else
            {
                s_musicFadeEnv = Mathf.MoveTowards(s_musicFadeEnv, 0f, dt / 1.6f);
                if (s_musicFadeEnv <= 0.001f)
                {
                    if (s_musicSource.isPlaying) s_musicSource.Stop();
                    if (s_musicBoostSource != null && s_musicBoostSource.isPlaying) s_musicBoostSource.Stop();
                    s_musicActiveTrack = 0;
                    s_victoryStartedPlaying = false;
                    ReleaseValheimMusicSilence();
                }
            }

            float rawMaster = Mathf.Clamp01(MusicMan.m_masterMusicVolume);
            float masterCurve = (rawMaster <= 0.001f) ? 0f : Mathf.Pow(rawMaster, 0.50f);
            s_musicSource.volume = Mathf.Clamp01(s_musicFadeEnv * masterCurve);
            if (s_musicBoostSource != null)
            {
                s_musicBoostSource.volume = Mathf.Clamp01(s_musicFadeEnv * masterCurve * 0.68f);
            }
        }

        private static void PlayClipInternal(int clipIdx, Vector3 worldPos, float volumeScale, float maxDist, bool ignoreCooldown)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            EnsureAudioRoot();
            EnsureSfxLoaded();
            ResolveSfxMixerIfNeeded();

            if (!s_sfxReady || s_sfxPool == null || s_clips == null) return;
            if (clipIdx < 0 || clipIdx >= s_clips.Length) return;
            AudioClip clip = s_clips[clipIdx];
            if (clip == null || Player.m_localPlayer == null) return;

            float now = Time.unscaledTime;
            if (!ignoreCooldown && now < s_nextAllowedTimeByClip[clipIdx]) return;

            Vector3 pPos = Player.m_localPlayer.transform.position;
            float dist = Vector3.Distance(pPos, worldPos);
            if (dist > maxDist) return;

            s_nextAllowedTimeByClip[clipIdx] = now + s_minIntervalByClip[clipIdx];

            float att = Mathf.Clamp01(1.12f - (dist / maxDist) * 0.92f);
            float mixerFallback = (s_sfxMixerGroup == null) ? Mathf.Clamp01(AudioMan.GetSFXVolume()) : 1.0f;
            float finalVol = Mathf.Clamp01(volumeScale * att * mixerFallback);
            if (finalVol <= 0.01f) return;

            float pan = 0f;
            Camera cam = (Utils.GetMainCamera() != null) ? Utils.GetMainCamera() : Camera.main;
            if (cam != null && dist > 0.25f)
            {
                Vector3 dir = (worldPos - cam.transform.position);
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    pan = Mathf.Clamp(Vector3.Dot(cam.transform.right, dir.normalized) * 0.45f, -0.55f, 0.55f);
                }
            }

            AudioSource src = s_sfxPool[s_sfxPoolCursor];
            s_sfxPoolCursor = (s_sfxPoolCursor + 1) % s_sfxPool.Length;
            if (src != null)
            {
                src.panStereo = pan;
                src.PlayOneShot(clip, finalVol);
            }
        }

        private static void PlayRandomFrom(int[] indices, Vector3 pos, float vol, float maxDist, bool ignoreCooldown)
        {
            if (indices == null || indices.Length == 0) return;
            int pick = indices[UnityEngine.Random.Range(0, indices.Length)];
            if (pick >= 0)
            {
                PlayClipInternal(pick, pos, vol, maxDist, ignoreCooldown);
            }
        }

        public static void PlayAnimNotifyRange(
            int seqIdx,
            float prevNorm,
            float curNorm,
            bool wrapped,
            Vector3 worldPos,
            bool isEngaged)
        {
            if (!s_sfxReady || s_seqNotifies == null)
            {
                EnsureSfxLoaded();
                if (!s_sfxReady || s_seqNotifies == null) return;
            }
            if (seqIdx < 0 || seqIdx >= s_seqNotifies.Length) return;

            bool isDeath = (seqIdx == ZakenNativeL2Animator.ClipDeath);
            if (!isEngaged && !isDeath)
            {
                // Dormant Zaken before crew is cleared: only quiet ClipWait ambience within 20m
                if (seqIdx != ZakenNativeL2Animator.ClipWait) return;
            }

            float maxDist = (!isEngaged && !isDeath) ? 20f : 68f;
            float volMult = (!isEngaged && !isDeath) ? 0.30f : 0.66f;

            AnimNotifyEntry[] list = s_seqNotifies[seqIdx];
            if (list == null || list.Length == 0) return;

            for (int i = 0; i < list.Length; i++)
            {
                AnimNotifyEntry ent = list[i];
                if (ent.ClipIdx == s_idxAntarasFoot) continue;
                bool fire;
                if (!wrapped)
                {
                    fire = (ent.NormTime > prevNorm && ent.NormTime <= curNorm);
                }
                else
                {
                    fire = (ent.NormTime > prevNorm || ent.NormTime <= curNorm);
                }
                if (fire)
                {
                    float ambScale = (s_isQuietAmbientLoopByClip != null && ent.ClipIdx >= 0 && ent.ClipIdx < s_isQuietAmbientLoopByClip.Length && s_isQuietAmbientLoopByClip[ent.ClipIdx])
                        ? 0.50f
                        : 1.0f;
                    PlayClipInternal(ent.ClipIdx, worldPos, ent.Volume * volMult * ambScale, maxDist, false);
                }
            }
        }

        public static void PlayDaylightLanternIgnite(Vector3 pos)
        {
            PlayClipInternal(s_idxLightBurstShot, pos, 0.98f, 62f, true);
            PlayClipInternal(s_idxLightBurstCast, pos, 0.72f, 55f, true);
        }

        public static void PlayDaylightLanternSnuff(Vector3 pos)
        {
            PlayClipInternal(s_idxLightBurstCast, pos, 0.60f, 42f, true);
        }

        public static void PlayZakenSkillCast(Vector3 pos)
        {
            PlayClipInternal(s_idxZakenCast, pos, 0.92f, 85f, false);
        }

        public static void PlayZakenSkillShot(Vector3 pos)
        {
            float now = Time.unscaledTime;
            if (now < s_nextSkillShotTime) return;
            s_nextSkillShotTime = now + 0.14f;
            PlayClipInternal(s_idxZakenShot, pos, 0.94f, 85f, false);
        }

        public static void PlayZakenFlyingRapierLaunch(Vector3 pos)
        {
            float now = Time.unscaledTime;
            if ((now - s_lastRapierLaunchTime) > 1.2f)
            {
                s_rapierLaunchCounter = 0;
            }
            s_lastRapierLaunchTime = now;

            if (s_rapierLaunchCounter == 0)
            {
                PlayClipInternal(s_idxZakenShot, pos, 0.90f, 82f, false);
            }
            if (s_idxSwordShing != null && s_idxSwordShing.Length > 0)
            {
                int shIdx = s_idxSwordShing[s_rapierLaunchCounter % s_idxSwordShing.Length];
                PlayClipInternal(shIdx, pos, 0.86f, 68f, true);
            }
            s_rapierLaunchCounter++;
        }

        public static void PlayZakenAwakenRoar(Vector3 pos)
        {
            PlayClipInternal(s_idxZakenCast, pos, 0.95f, 110f, true);
            PlayClipInternal(s_idxGhostAtk, pos, 0.95f, 110f, true);
        }

        public static void PlayZakenTeleport(Vector3 pos)
        {
            PlayClipInternal(s_idxZakenShot, pos, 0.90f, 75f, false);
            PlayClipInternal(s_idxCrimdollSpatkSwish, pos, 0.84f, 75f, false);
        }

        public static void PlayZakenDamaged(Vector3 pos)
        {
            float now = Time.unscaledTime;
            if (now < s_nextDamagedTime) return;
            s_nextDamagedTime = now + 0.35f;
            PlayRandomFrom(s_idxGhostDmg, pos, 0.82f, 58f, true);
            PlayRandomFrom(s_idxArmorLeather, pos, 0.74f, 55f, true);
        }

        public static void PlayZakenHitPlayer(Vector3 pos)
        {
            float now = Time.unscaledTime;
            if (now < s_nextHitPlayerTime) return;
            s_nextHitPlayerTime = now + 0.08f;
            PlayRandomFrom(s_idxArmorMetalStrong, pos, 0.88f, 55f, true);
        }

        public static void PlayZakenShieldBlock(Vector3 pos, bool guardCrushed)
        {
            float now = Time.unscaledTime;
            if (now < s_nextShieldBlockTime) return;
            s_nextShieldBlockTime = now + 0.08f;
            PlayRandomFrom(s_idxShieldSteel, pos, 0.90f, 62f, true);
            if (guardCrushed)
            {
                PlayClipInternal(s_idxAntarasShock, pos, 0.72f, 68f, true);
            }
        }

        public static void PlayZakenParryDeflect(Vector3 pos)
        {
            PlayRandomFrom(s_idxSwordShing, pos, 0.90f, 62f, true);
            if (s_idxShieldSteel != null && s_idxShieldSteel.Length > 0)
            {
                PlayClipInternal(s_idxShieldSteel[0], pos, 0.78f, 60f, true);
            }
        }

        // ====================================================================
        // AUTHENTIC LINEAGE 2 HIGH FIVE COMPANION COMBAT AUDIO (ZERO BELLS!)
        // ====================================================================
        public static void PlayCompanionMeleeSwing(L2CompanionModelId modelId, CorsairActionId act, Vector3 pos)
        {
            float now = Time.unscaledTime;
            switch (modelId)
            {
                case L2CompanionModelId.DollBlader:
                    if (act == CorsairActionId.FencingLunge && s_idxSpearThrust >= 0)
                    {
                        PlayClipInternal(s_idxSpearThrust, pos, 0.86f, 48f, true);
                        PlayRandomFrom(s_idxDaggerSlash, pos, 0.72f, 46f, true);
                    }
                    else
                    {
                        PlayRandomFrom(s_idxDaggerSlash, pos, 0.84f, 46f, true);
                    }
                    if (now >= s_nextCompVoiceTime && UnityEngine.Random.value < 0.42f && s_idxDollAtkVoice >= 0)
                    {
                        s_nextCompVoiceTime = now + 1.1f;
                        PlayClipInternal(s_idxDollAtkVoice, pos, 0.72f, 48f, false);
                    }
                    break;

                case L2CompanionModelId.PirateZombieCaptain:
                    if (act == CorsairActionId.AnchorSlam || act == CorsairActionId.AnchorCleave)
                    {
                        PlayRandomFrom(s_idxCaptainSpecialSwish, pos, 0.90f, 56f, true);
                        PlayRandomFrom(s_idxCaptainAxeSwing, pos, 0.88f, 56f, true);
                    }
                    else
                    {
                        PlayRandomFrom(s_idxCaptainAxeSwing, pos, 0.86f, 52f, true);
                    }
                    if (now >= s_nextCompVoiceTime && UnityEngine.Random.value < 0.50f)
                    {
                        s_nextCompVoiceTime = now + 1.2f;
                        PlayRandomFrom(s_idxCaptainAtkVoice, pos, 0.78f, 54f, false);
                    }
                    break;

                case L2CompanionModelId.ValeMaster:
                    PlayRandomFrom(s_idxValeMeleeSwish, pos, 0.84f, 48f, true);
                    if (now >= s_nextCompVoiceTime && UnityEngine.Random.value < 0.45f && s_idxValeAtkVoice >= 0)
                    {
                        s_nextCompVoiceTime = now + 1.2f;
                        PlayClipInternal(s_idxValeAtkVoice, pos, 0.75f, 50f, false);
                    }
                    break;

                case L2CompanionModelId.PirateZombie:
                default:
                    if ((act == CorsairActionId.FencingLunge || act == CorsairActionId.HookSweep) && s_idxZombieHeavySwish >= 0)
                    {
                        PlayClipInternal(s_idxZombieHeavySwish, pos, 0.84f, 48f, true);
                    }
                    PlayRandomFrom(s_idxCutlassSlash, pos, 0.84f, 46f, true);
                    if (now >= s_nextCompVoiceTime && UnityEngine.Random.value < 0.38f && s_idxZombieAtkVoice >= 0)
                    {
                        s_nextCompVoiceTime = now + 1.3f;
                        PlayClipInternal(s_idxZombieAtkVoice, pos, 0.68f, 48f, false);
                    }
                    break;
            }
        }

        public static void PlayCompanionMeleeHitPlayer(L2CompanionModelId modelId, bool heavyHit, Vector3 pos)
        {
            float now = Time.unscaledTime;
            if (now < s_nextCompHitPlayerTime) return;
            s_nextCompHitPlayerTime = now + 0.06f;

            if (modelId == L2CompanionModelId.DollBlader && !heavyHit)
            {
                PlayRandomFrom(s_idxArmorLeather, pos, 0.86f, 48f, true);
            }
            else if (modelId == L2CompanionModelId.PirateZombieCaptain || heavyHit)
            {
                PlayRandomFrom(s_idxArmorMetalStrong, pos, 0.90f, 54f, true);
            }
            else
            {
                PlayRandomFrom(s_idxArmorMetalAlt, pos, 0.86f, 48f, true);
                PlayRandomFrom(s_idxArmorBone, pos, 0.65f, 46f, true);
            }
        }

        public static void PlayCompanionAnchorSlamImpact(Vector3 pos)
        {
            PlayRandomFrom(s_idxArmorMetalStrong, pos, 0.80f, 54f, true);
        }

        public static void PlayCompanionParryGuard(Vector3 pos)
        {
            PlayRandomFrom(s_idxCaptainAxeSwing, pos, 0.78f, 46f, true);
            PlayRandomFrom(s_idxArmorLeather, pos, 0.68f, 44f, true);
        }

        public static void PlayCompanionParryDeflect(Vector3 pos)
        {
            PlayRandomFrom(s_idxSwordShing, pos, 0.88f, 58f, true);
            PlayRandomFrom(s_idxShieldSteel, pos, 0.80f, 58f, true);
        }

        public static void PlayValeMasterCastWindup(Vector3 pos)
        {
            if (s_idxValeAtkVoice >= 0) PlayClipInternal(s_idxValeAtkVoice, pos, 0.78f, 58f, false);
            if (s_idxAntarasFear >= 0) PlayClipInternal(s_idxAntarasFear, pos, 0.55f, 54f, false);
        }

        public static void PlayValeMasterBoltLaunch(Vector3 pos)
        {
            if (s_idxAntarasBreathShot >= 0) PlayClipInternal(s_idxAntarasBreathShot, pos, 0.88f, 68f, true);
            if (s_idxSpikeAtkWeap1 >= 0) PlayClipInternal(s_idxSpikeAtkWeap1, pos, 0.76f, 64f, true);
        }

        public static void PlayValeMasterBoltImpact(Vector3 pos)
        {
            PlayRandomFrom(s_idxArmorBone, pos, 0.78f, 54f, true);
            PlayRandomFrom(s_idxArmorLeather, pos, 0.60f, 48f, true);
        }

        public static void PlayCompanionDamaged(L2CompanionModelId modelId, Vector3 pos)
        {
            float now = Time.unscaledTime;
            if (now < s_nextCompDmgTime) return;
            s_nextCompDmgTime = now + 0.22f;

            switch (modelId)
            {
                case L2CompanionModelId.DollBlader:
                    PlayRandomFrom(s_idxDollDmg, pos, 0.76f, 48f, true);
                    break;
                case L2CompanionModelId.ValeMaster:
                    PlayRandomFrom(s_idxValeDmg, pos, 0.78f, 52f, true);
                    break;
                case L2CompanionModelId.PirateZombieCaptain:
                    PlayRandomFrom(s_idxZombieDmg, pos, 0.82f, 52f, true);
                    PlayRandomFrom(s_idxArmorLeather, pos, 0.68f, 48f, true);
                    break;
                case L2CompanionModelId.PirateZombie:
                default:
                    PlayRandomFrom(s_idxZombieDmg, pos, 0.78f, 48f, true);
                    break;
            }
        }

        public static void PlayCompanionDeath(L2CompanionModelId modelId, Vector3 pos)
        {
            switch (modelId)
            {
                case L2CompanionModelId.PirateZombieCaptain:
                    if (s_idxCaptainDeath >= 0) PlayClipInternal(s_idxCaptainDeath, pos, 0.88f, 64f, true);
                    break;
                case L2CompanionModelId.DollBlader:
                    if (s_idxDollDeath >= 0) PlayClipInternal(s_idxDollDeath, pos, 0.84f, 58f, true);
                    break;
                case L2CompanionModelId.ValeMaster:
                    if (s_idxValeDeath >= 0) PlayClipInternal(s_idxValeDeath, pos, 0.86f, 62f, true);
                    break;
                case L2CompanionModelId.PirateZombie:
                default:
                    if (s_idxZombieDeath >= 0) PlayClipInternal(s_idxZombieDeath, pos, 0.84f, 58f, true);
                    break;
            }
        }

        public static void NotifyZakenDefeated(Vector3 deathWorldPos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            float now = Time.unscaledTime;
            if ((now - s_lastDefeatNotifyRealtime) < 3.0f) return;
            s_lastDefeatNotifyRealtime = now;

            EnsureAudioRoot();
            EnsureSfxLoaded();
            EnsureMusicLoadingStarted();

            s_deathTimelineActive = true;
            s_deathTimelineTime = 0f;
            s_deathTimelinePos = deathWorldPos;

            // Fire t=0.0..0.002 death notifies immediately
            PlayAnimNotifyRange(ZakenNativeL2Animator.ClipDeath, -0.01f, 0.002f, false, deathWorldPos, true);

            // Switch boss soundtrack to official L2 BS01_D defeat theme!
            s_victoryWorldPos = deathWorldPos;
            s_victoryMusicTimer = 36.0f;
            s_victoryStartedPlaying = false;
        }

        private static bool IsPureAudioEffectPrefab(GameObject prefab)
        {
            if (prefab == null) return false;
            if (prefab.name != null && prefab.name.StartsWith("sfx_", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            bool hasAudio = (prefab.GetComponentInChildren<ZSFX>(true) != null) ||
                            (prefab.GetComponentInChildren<AudioSource>(true) != null);
            if (!hasAudio) return false;
            bool hasParticles = (prefab.GetComponentInChildren<ParticleSystem>(true) != null);
            return !hasParticles;
        }

        private static void StripEffectListAudio(EffectList el)
        {
            if (el == null || el.m_effectPrefabs == null || el.m_effectPrefabs.Length == 0) return;
            List<EffectList.EffectData> keep = new List<EffectList.EffectData>(el.m_effectPrefabs.Length);
            for (int i = 0; i < el.m_effectPrefabs.Length; i++)
            {
                EffectList.EffectData ed = el.m_effectPrefabs[i];
                if (ed == null || ed.m_prefab == null) continue;
                if (IsPureAudioEffectPrefab(ed.m_prefab)) continue;
                keep.Add(ed);
            }
            if (keep.Count != el.m_effectPrefabs.Length)
            {
                el.m_effectPrefabs = keep.ToArray();
            }
        }

        public static void StripVanillaBossAudio(GameObject bossGo)
        {
            if (bossGo == null) return;
            Character ch = bossGo.GetComponent<Character>();
            if (ch != null)
            {
                StripEffectListAudio(ch.m_hitEffects);
                StripEffectListAudio(ch.m_critHitEffects);
                StripEffectListAudio(ch.m_backstabHitEffects);
                StripEffectListAudio(ch.m_deathEffects);
            }
            BaseAI ai = bossGo.GetComponent<BaseAI>();
            if (ai != null)
            {
                StripEffectListAudio(ai.m_alertedEffects);
                StripEffectListAudio(ai.m_idleSound);
            }
            FootStep fs = bossGo.GetComponent<FootStep>();
            if (fs != null)
            {
                fs.enabled = false;
            }
        }

        public static void StripWeaponAttackSfx(GameObject weaponPrefab)
        {
            if (weaponPrefab == null) return;
            ItemDrop id = weaponPrefab.GetComponent<ItemDrop>();
            if (id == null || id.m_itemData == null || id.m_itemData.m_shared == null) return;

            ItemDrop.ItemData.SharedData sh = id.m_itemData.m_shared;
            StripEffectListAudio(sh.m_hitEffect);
            StripEffectListAudio(sh.m_blockEffect);
            StripEffectListAudio(sh.m_triggerEffect);
            StripEffectListAudio(sh.m_trailStartEffect);
            if (sh.m_attack != null)
            {
                StripEffectListAudio(sh.m_attack.m_hitEffect);
                StripEffectListAudio(sh.m_attack.m_triggerEffect);
                StripEffectListAudio(sh.m_attack.m_trailStartEffect);
                StripEffectListAudio(sh.m_attack.m_startEffect);
            }
        }
    }
}
