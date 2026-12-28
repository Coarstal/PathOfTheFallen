using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Epic Boss: «Моргрим, Адмирал Утопших» / "Morgrim, Admiral of the Drowned" (v1.4.0 Three-Stage Overhaul):
    /// - Unblocked attacks have a 50% chance (25% when weakened by the 4 Blue candle barrels) to inflict 1 random PathOfTheFallen Combat Injury debuff (Bleeding, Hamstrung, ArmorSunder, Winded, EitrBurn, Rot).
    /// - Stage 1 (100% -> 50% HP): Physical Undead Admiral Sabre Duelist on deck (3-hit sabre flurry, piercing lunge, 1.5s Parry Stance + instant Riposte, commander whistle for Musketeers). No pistol.
    /// - Stage 2 (50% -> 0% HP): Transforms into a legless dark-emerald Wraith Spirit with a swirling black-mist vortex tail, flying high around Naglfar (ranged phase) with 3 attacks:
    ///     1) 2-3 Spectral Sabre Crescents
    ///     2) Fan of 4 Abyssal Harpoons
    ///     3) 1.8s Boiling Water Circle -> Soul Geyser
    /// - 25% HP Milestone: Enters an Immortal Runic Soul-Shield Dome above Main Deck and summons 3 Brute Boatswains in a tight group at the Cargo Hold Grate (staying strictly onboard Naglfar), tethered by 3 visible Spectral Soul-Chains that snap one by one as each Boatswain is slain!
    /// </summary>
    public class AdmiralMorgrimBossController : MonoBehaviour
    {
        public const string PrefabName = "Naglfar_AdmiralMorgrim";

        private const string ZdoKeyWraith = "pir_wraith";
        private const string ZdoKeyShieldActive = "pir_shield";
        private const string ZdoKeyShieldDone = "pir_shdone";
        private const string ZdoKeySummon0 = "pir_sb0";
        private const string ZdoKeySummon1 = "pir_sb1";
        private const string ZdoKeySummon2 = "pir_sb2";
        private const string ZdoKeyEngaged = "pir_engaged";
        private const string RpcEngageZaken = "PirEngageZaken";

        private static readonly FieldInfo s_bodyField = AccessTools.Field(typeof(Character), "m_body");
        private static readonly FieldInfo s_maxAirAltField = AccessTools.Field(typeof(Character), "m_maxAirAltitude");
        private static readonly MethodInfo s_setAlertedMethod = AccessTools.Method(typeof(BaseAI), "SetAlerted", new Type[] { typeof(bool) });
        private static readonly MethodInfo s_setTargetMethod = AccessTools.Method(typeof(MonsterAI), "SetTarget", new Type[] { typeof(Character) });
        private static bool s_prefabRegistered;

        public static AdmiralMorgrimBossController ActiveInstance { get; private set; }

        public int Tier = 1;
        public int EpochId = 1;

        private Character m_char;
        private Humanoid m_humanoid;
        private ZNetView m_nview;
        private MonsterAI m_ai;
        private Rigidbody m_body;
        private SalazarWaterRunner m_waterRunner;
        private CorsairCombatActor m_combatActor;

        // Full-body SkinnedMeshRenderers (Phase 1 Physical Admiral vs Phase 2 Legless Flying Wraith)
        private SkinnedMeshRenderer m_phase1Smr;
        private SkinnedMeshRenderer m_phase2WraithSmr;
        private bool m_isWraithPhase;
        private bool m_appliedWraithVisual;
        private bool m_shieldInvulnerable;
        private bool m_shieldMilestoneTriggered;
        private readonly ZDOID[] m_summonedBoatswains = new ZDOID[3];
        private readonly bool[] m_chainWasAlive = new bool[3];

        // 3D Soul-Shield Dome & 3 Tethered Soul-Chain Beams
        private GameObject m_shieldDomeVisual;
        private readonly GameObject[] m_tetherChainVisuals = new GameObject[3];

        // Combat & Phase-2 grounded L2 timers
        private float m_phase1SpecialCd = 2.2f;
        private float m_phase1CrossWaveCd = 5.5f;
        private float m_phase1ParryCd = 4.0f;
        private int m_phase1MeleeCycle;
        private float m_p2TeleportCd = 3.5f;
        private float m_p2AbsorbCd = 6.0f;
        private float m_p2RangedCd = 4.2f;
        private int m_p2RangedCycle;
        private float m_wraithAttackTimer = 2.4f;
        private float m_wraithSmokeTimer;

        private bool m_scaled;
        private bool m_deathHandled;
        private bool m_isEngaged;
        private bool m_pendingShieldBoatswainSpawn;
        private float m_staleTimer;
        private Vector3 m_stuckCheckPos;
        private bool m_stuckPosInitialized;
        private float m_stuckTimer;
        private float m_waterPunishCd = 2.8f;
        private Light m_presenceLight;
        private int m_patrolIndex;
        private float m_patrolPauseTimer = 1.6f;
        private float m_patrolLegTimer;

        private struct CaptainDeckWaypoint
        {
            public Vector3 LocalPos;
            public float PauseSec;
            public Vector3 LookLocalDir;
            public CaptainDeckWaypoint(Vector3 pos, float pause, Vector3 look)
            {
                LocalPos = pos;
                PauseSec = pause;
                LookLocalDir = look;
            }
        }

        // Obstacle-free 9-node patrol route across 76m Poop Deck & Quarterdeck via StairP_Port (X=-5.20, bypasses Helm Z=-17.25 & Mizzen Z=-23.4)
        private static readonly CaptainDeckWaypoint[] s_dormantPatrolWaypoints = new CaptainDeckWaypoint[]
        {
            new CaptainDeckWaypoint(new Vector3(-1.20f, NaglfarGalleonBuilder.PoopDeckY + 0.12f, -30.50f), 3.4f, new Vector3( 0.00f, 0f, 1.00f)),
            new CaptainDeckWaypoint(new Vector3(-6.20f, NaglfarGalleonBuilder.PoopDeckY + 0.12f, -32.20f), 3.0f, new Vector3(-0.82f, 0f, 0.57f)),
            new CaptainDeckWaypoint(new Vector3(-5.20f, NaglfarGalleonBuilder.PoopDeckY + 0.12f, -28.40f), 0.0f, new Vector3( 0.00f, 0f, 1.00f)),
            new CaptainDeckWaypoint(new Vector3(-5.20f, NaglfarGalleonBuilder.QuarterDeckY + 0.12f, -23.60f), 0.0f, new Vector3(0.00f, 0f, 1.00f)),
            new CaptainDeckWaypoint(new Vector3(-4.10f, NaglfarGalleonBuilder.QuarterDeckY + 0.12f, -18.20f), 3.5f, new Vector3( 0.00f, 0f, 1.00f)),
            new CaptainDeckWaypoint(new Vector3( 0.00f, NaglfarGalleonBuilder.QuarterDeckY + 0.12f, -20.20f), 0.0f, new Vector3( 1.00f, 0f, 0.00f)),
            new CaptainDeckWaypoint(new Vector3( 4.10f, NaglfarGalleonBuilder.QuarterDeckY + 0.12f, -18.20f), 3.2f, new Vector3( 0.38f, 0f, 0.92f)),
            new CaptainDeckWaypoint(new Vector3(-5.20f, NaglfarGalleonBuilder.QuarterDeckY + 0.12f, -23.20f), 0.0f, new Vector3(0.00f, 0f, -1.00f)),
            new CaptainDeckWaypoint(new Vector3(-5.20f, NaglfarGalleonBuilder.PoopDeckY + 0.12f, -28.40f), 0.0f, new Vector3( 0.70f, 0f, -0.70f))
        };

        public bool IsInWraithPhase
        {
            get { return m_isWraithPhase; }
        }

        public bool IsSoulShieldInvulnerable
        {
            get { return false; }
        }

        public bool HasTriggered25PercentShield
        {
            get { return m_shieldMilestoneTriggered; }
        }

        public bool IsEngaged
        {
            get { return m_isEngaged; }
        }

        public static void Init()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;
        }

        public static void Shutdown()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            s_prefabRegistered = false;
        }

        private static void OnVanillaPrefabsAvailable()
        {
            if (s_prefabRegistered || !PiratesModule.IsActive) return;
            try
            {
                CorsairWeaponAndCostumeBuilder.EnsureWeaponsRegistered();
                RegisterBossPrefab();
                s_prefabRegistered = true;
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("Failed registering Immortal Zaken prefab: " + ex);
            }
        }

        private static void ConfigureBossCapsuleCollider(GameObject go)
        {
            if (go == null) return;
            CapsuleCollider cap = go.GetComponent<CapsuleCollider>();
            if (cap != null)
            {
                // World height = 1.38 * 1.34 = 1.849m (< 1.98m cabin doorway opening), radius = 0.33 * 1.34 = 0.442m.
                cap.height = 1.38f;
                cap.radius = 0.33f;
                cap.center = new Vector3(0f, 0.69f, 0f);
            }
        }

        private static void RegisterBossPrefab()
        {
            if (PrefabManager.Instance.GetPrefab(PrefabName) != null) return;
            // Clone from upright Humanoid "Skeleton" rig (tall aristocratic Lineage-2 Zaken posture, zero zombie hunch!)
            GameObject donor = PrefabManager.Instance.GetPrefab("Skeleton");
            if (donor == null) donor = PrefabManager.Instance.GetPrefab("Draugr_Elite");
            if (donor == null) return;

            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, donor);
            if (go == null) return;
            go.transform.localScale = Vector3.one * 1.34f;
            ConfigureBossCapsuleCollider(go);

            CharacterDrop[] drops = go.GetComponents<CharacterDrop>();
            for (int i = 0; i < drops.Length; i++) UnityEngine.Object.DestroyImmediate(drops[i]);

            Humanoid hum = go.GetComponent<Humanoid>();
            if (hum != null)
            {
                hum.m_name = "$pir_boss_morgrim";
                hum.m_faction = Character.Faction.Undead;
                hum.m_boss = true;
                hum.m_bossEvent = "";
                hum.m_dontHideBossHud = true;
                hum.m_staggerWhenBlocked = false;
                hum.m_tolerateWater = true;
                hum.m_canSwim = false;
                hum.m_swimDepth = 999f;
                hum.m_speed = 3.5f;
                hum.m_runSpeed = 5.2f;
                hum.m_flySlowSpeed = 5.5f;
                hum.m_flyFastSpeed = 7.2f;
                hum.m_flyTurnSpeed = 8.0f;

                hum.m_randomWeapon = new GameObject[0];
                hum.m_randomShield = new GameObject[0];
                hum.m_randomArmor = new GameObject[0];
                hum.m_randomSets = new Humanoid.ItemSet[0];

                GameObject sabre = PrefabManager.Instance.GetPrefab(CorsairWeaponAndCostumeBuilder.WpnAdmiralSabre);
                if (sabre != null)
                {
                    hum.m_defaultItems = new GameObject[] { sabre };
                }
                CorsairWeaponAndCostumeBuilder.StripVanillaRagdollDeathEffects(hum);
            }
            ZakenOriginalL2Audio.StripVanillaBossAudio(go);

            MonsterAI ai = go.GetComponent<MonsterAI>();
            if (ai != null)
            {
                ai.m_attackPlayerObjects = false;
                ai.m_afraidOfFire = false;
                ai.m_viewRange = 115f;
                ai.m_hearRange = 115f;
                ai.m_fleeIfLowHealth = 0f;
            }

            ZNetView znv = go.GetComponent<ZNetView>();
            if (znv != null) znv.m_persistent = true;

            go.AddComponent<AdmiralMorgrimBossController>();
            if (go.GetComponent<SalazarWaterRunner>() == null) go.AddComponent<SalazarWaterRunner>();
            if (go.GetComponent<CorsairCombatActor>() == null) go.AddComponent<CorsairCombatActor>();

            PrefabManager.Instance.AddPrefab(go);
            PiratesModule.LogInfo("Registered Epic Boss prefab (Immortal Zaken).");
        }

        public static ZDOID SpawnOnShip(NaglfarShipController ship, Vector3 worldPos, int tier, int epochId)
        {
            if (ZNetScene.instance == null) return ZDOID.None;
            GameObject prefab = ZNetScene.instance.GetPrefab(PrefabName);
            if (prefab == null) return ZDOID.None;

            GameObject go = UnityEngine.Object.Instantiate(prefab, worldPos, ship.transform.rotation);
            ZNetView nv = go.GetComponent<ZNetView>();
            AdmiralMorgrimBossController ctrl = go.GetComponent<AdmiralMorgrimBossController>();
            if (ctrl != null)
            {
                ctrl.Tier = tier;
                ctrl.EpochId = epochId;
            }
            if (nv != null && nv.IsValid())
            {
                nv.GetZDO().Set(NaglfarWorldDirector.ZdoKeyTier, tier);
                nv.GetZDO().Set(NaglfarWorldDirector.ZdoKeyEpoch, epochId);
                return nv.GetZDO().m_uid;
            }
            return ZDOID.None;
        }

        private void Awake()
        {
            ConfigureBossCapsuleCollider(gameObject);
            ZakenOriginalL2Audio.StripVanillaBossAudio(gameObject);
            ActiveInstance = this;
            m_char = GetComponent<Character>();
            if (m_char != null)
            {
                m_char.m_staggerWhenBlocked = false;
                m_char.m_dontHideBossHud = true;
            }
            m_humanoid = GetComponent<Humanoid>();
            m_nview = GetComponent<ZNetView>();
            m_ai = GetComponent<MonsterAI>();
            m_body = (m_char != null && s_bodyField != null) ? (Rigidbody)s_bodyField.GetValue(m_char) : GetComponent<Rigidbody>();
            m_waterRunner = GetComponent<SalazarWaterRunner>();
            if (m_waterRunner == null) m_waterRunner = gameObject.AddComponent<SalazarWaterRunner>();
            m_combatActor = GetComponent<CorsairCombatActor>();
            if (m_combatActor == null) m_combatActor = gameObject.AddComponent<CorsairCombatActor>();

            if (m_char != null)
            {
                m_char.m_onDeath += OnBossDeath;
            }
        }

        private void Start()
        {
            CorsairWeaponAndCostumeBuilder.AttachMorgrimFullBodyModel(
                gameObject, out m_phase1Smr, out m_phase2WraithSmr);
            BuildShieldAndTetherVisuals();

            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.Register<bool>(RpcEngageZaken, RPC_OnEngageZaken);
                ZDO z = m_nview.GetZDO();
                Tier = Mathf.Clamp(z.GetInt(NaglfarWorldDirector.ZdoKeyTier, Tier), 1, 5);
                EpochId = z.GetInt(NaglfarWorldDirector.ZdoKeyEpoch, EpochId);
                m_isWraithPhase = (z.GetInt(ZdoKeyWraith, 0) != 0);
                m_shieldInvulnerable = false;
                if (m_nview.IsOwner() && z.GetInt(ZdoKeyShieldActive, 0) != 0)
                {
                    z.Set(ZdoKeyShieldActive, 0);
                }
                m_shieldMilestoneTriggered = (z.GetInt(ZdoKeyShieldDone, 0) != 0);
                m_isEngaged = (z.GetInt(ZdoKeyEngaged, 0) != 0);
                m_summonedBoatswains[0] = z.GetZDOID(ZdoKeySummon0);
                m_summonedBoatswains[1] = z.GetZDOID(ZdoKeySummon1);
                m_summonedBoatswains[2] = z.GetZDOID(ZdoKeySummon2);
            }

            if (ZNet.instance != null && ZNet.instance.IsServer() && !NaglfarWorldDirector.IsEpochCurrent(EpochId))
            {
                NaglfarShipController.ForceDestroyNetworkObject(gameObject);
                return;
            }

            ApplyTierScaling(Tier, false);
            SyncFlightAndVisualState();
            if (!m_isEngaged)
            {
                ClearBossAlertAndHud();
            }
        }

        private void ClearBossAlertAndHud()
        {
            m_stuckTimer = 0f;
            m_stuckPosInitialized = false;
            if (m_ai != null)
            {
                m_ai.SetHuntPlayer(false);
                m_ai.StopMoving();
                if (s_setAlertedMethod != null) s_setAlertedMethod.Invoke(m_ai, new object[] { false });
                if (s_setTargetMethod != null) s_setTargetMethod.Invoke(m_ai, new object[] { null });
            }
            if (m_combatActor != null && m_combatActor.IsBusyInCustomAction)
            {
                m_combatActor.StartBossChoreography(CorsairActionId.None, 0f, transform.forward);
            }
            if (EnemyHud.instance != null && m_char != null)
            {
                EnemyHud.instance.RemoveCharacterHud(m_char);
            }
        }

        public void RequestEngageBoss(bool forcedByDirectHit)
        {
            if (m_isEngaged || m_char == null || m_char.IsDead()) return;
            if (m_nview != null && m_nview.IsValid())
            {
                if (m_nview.IsOwner())
                {
                    EngageBossAuthoritative(forcedByDirectHit, null);
                }
                else
                {
                    m_nview.InvokeRPC(m_nview.GetZDO().GetOwner(), RpcEngageZaken, forcedByDirectHit);
                }
            }
            else
            {
                EngageBossAuthoritative(forcedByDirectHit, null);
            }
        }

        private void RPC_OnEngageZaken(long sender, bool forcedByDirectHit)
        {
            if (m_nview != null && m_nview.IsValid() && !m_nview.IsOwner()) return;
            EngageBossAuthoritative(forcedByDirectHit, null);
        }

        public void EngageBossAuthoritative(bool forcedByDirectHit, Character attacker)
        {
            if (m_isEngaged || m_char == null || m_char.IsDead()) return;
            m_isEngaged = true;
            m_stuckTimer = 0f;
            m_stuckPosInitialized = false;

            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                m_nview.GetZDO().Set(ZdoKeyEngaged, 1);
            }

            Character tgt = attacker;
            if (tgt == null)
            {
                tgt = CorsairProjectileAndVfxPool.FindBestRangedTarget(NaglfarWorldDirector.ActiveShip, transform.position, 105f);
            }

            if (m_ai != null)
            {
                m_ai.Alert();
                m_ai.SetHuntPlayer(true);
                if (tgt != null && s_setTargetMethod != null)
                {
                    s_setTargetMethod.Invoke(m_ai, new object[] { tgt });
                }
            }

            if (tgt != null)
            {
                Vector3 toTgt = tgt.transform.position - transform.position;
                toTgt.y = 0f;
                if (toTgt.sqrMagnitude > 0.01f) FaceDirectionFlat(toTgt.normalized);
            }

            ZakenOriginalL2Audio.PlayZakenAwakenRoar(transform.position);
            CorsairCombatActor.SpawnShadowBatsAndMistBurst(transform.position + Vector3.up * 1.10f);
            if (!forcedByDirectHit && m_combatActor != null)
            {
                m_combatActor.StartBossChoreography(CorsairActionId.ZakenAwakeningTaunt, 1.20f, transform.forward);
            }
            else
            {
                m_phase1SpecialCd = Mathf.Min(m_phase1SpecialCd, 0.55f);
            }

            ShoutOverhead("$pir_bark_engage");
            BroadcastLocalAreaMessage(forcedByDirectHit ? "$pir_msg_zaken_awaken_hit" : "$pir_msg_zaken_awaken_crew");
        }

        private void OnDestroy()
        {
            if (ActiveInstance == this) ActiveInstance = null;
            if (m_char != null)
            {
                m_char.m_onDeath -= OnBossDeath;
            }
            for (int i = 0; i < 3; i++)
            {
                if (m_tetherChainVisuals[i] != null)
                {
                    UnityEngine.Object.Destroy(m_tetherChainVisuals[i]);
                    m_tetherChainVisuals[i] = null;
                }
            }
        }

        private void BuildShieldAndTetherVisuals()
        {
        }

        public void ApplyTierScaling(int tier, bool healFull)
        {
            Tier = Mathf.Clamp(tier, 1, 5);
            NaglfarTierStats stats = PiratesConfig.GetTierStats(Tier);
            float maxHp = stats.BossMaxHp;
            if (PiratesConfig.BossHealthMultiplier != null)
            {
                maxHp *= Mathf.Max(0.25f, PiratesConfig.BossHealthMultiplier.Value);
            }

            if (m_char != null)
            {
                float oldMax = Mathf.Max(1f, m_char.GetMaxHealth());
                float pct = m_scaled ? Mathf.Clamp01(m_char.GetHealth() / oldMax) : 1f;
                m_char.SetMaxHealth(maxHp);
                if (healFull || !m_scaled) m_char.SetHealth(maxHp);
                else m_char.SetHealth(Mathf.Max(1f, maxHp * pct));
            }
            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                m_nview.GetZDO().Set(NaglfarWorldDirector.ZdoKeyTier, Tier);
            }
            m_scaled = true;
        }

        public void ResetBossToPhaseOne()
        {
            for (int i = 0; i < 3; i++)
            {
                if (!m_summonedBoatswains[i].IsNone())
                {
                    GameObject bGo = NaglfarShipController.FindLoadedInstance(m_summonedBoatswains[i]);
                    if (bGo != null) NaglfarShipController.ForceDestroyNetworkObject(bGo);
                    m_summonedBoatswains[i] = ZDOID.None;
                }
                m_chainWasAlive[i] = false;
            }

            m_isWraithPhase = false;
            m_shieldInvulnerable = false;
            m_shieldMilestoneTriggered = false;
            m_isEngaged = false;
            m_pendingShieldBoatswainSpawn = false;
            m_patrolIndex = 0;
            m_patrolPauseTimer = 1.6f;
            m_patrolLegTimer = 0f;

            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                ZDO z = m_nview.GetZDO();
                z.Set(ZdoKeyWraith, 0);
                z.Set(ZdoKeyShieldActive, 0);
                z.Set(ZdoKeyShieldDone, 0);
                z.Set(ZdoKeyEngaged, 0);
                z.Set(ZdoKeySummon0, ZDOID.None);
                z.Set(ZdoKeySummon1, ZDOID.None);
                z.Set(ZdoKeySummon2, ZDOID.None);
            }

            ClearBossAlertAndHud();
            SyncFlightAndVisualState();
            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship != null)
            {
                ship.ResetAllCandleBarrels(false);
            }
            if (ship != null && m_body != null && !m_body.isKinematic)
            {
                Vector3 anchor = ship.GetBossAnchorWorldPos(0);
                m_body.position = anchor;
                m_body.velocity = Vector3.zero;
                transform.position = anchor;
            }
            if (m_char != null && !m_char.IsDead())
            {
                m_char.SetHealth(m_char.GetMaxHealth());
            }
        }

        public void NotifyReached25PercentThreshold()
        {
            if (m_shieldMilestoneTriggered || m_char == null || m_char.IsDead()) return;
            if (m_nview != null && m_nview.IsValid() && !m_nview.IsOwner()) return;

            if (!m_isWraithPhase)
            {
                EnterWraithPhaseAuthoritative();
            }
            Enter25PercentSoulShieldAuthoritative();
        }

        private void EnterWraithPhaseAuthoritative()
        {
            if (m_isWraithPhase) return;
            m_isWraithPhase = true;
            m_p2TeleportCd = 2.8f;
            m_p2AbsorbCd = 5.5f;
            m_p2RangedCd = 4.2f;
            m_p2RangedCycle = 0;

            if (m_humanoid != null)
            {
                m_humanoid.m_speed = 4.2f;
                m_humanoid.m_runSpeed = 6.4f;
            }

            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                m_nview.GetZDO().Set(ZdoKeyWraith, 1);
            }

            SyncFlightAndVisualState();
            ZakenOriginalL2Audio.PlayZakenAwakenRoar(transform.position);
            CorsairCombatActor.SpawnShadowBatsAndMistBurst(transform.position + Vector3.up * 1.15f);
            if (m_combatActor != null)
            {
                m_combatActor.StartBossChoreography(CorsairActionId.ZakenAwakeningTaunt, 1.85f, transform.forward);
            }
            ShoutOverhead("$pir_bark_wraith_phase");
            BroadcastLocalAreaMessage("$pir_msg_wraith_phase");
        }

        private void Enter25PercentSoulShieldAuthoritative()
        {
            if (m_shieldMilestoneTriggered) return;
            m_shieldMilestoneTriggered = true;
            m_shieldInvulnerable = false;

            // Defer spawning the 2 Pirate Zombie Captains to Update() so Instantiate() -> Character.Awake() -> s_characters.Add()
            // never mutates Character.GetAllCharacters() during enumeration (e.g. Terminal `killenemies` / AOE loops).
            for (int i = 0; i < 3; i++)
            {
                m_summonedBoatswains[i] = ZDOID.None;
                m_chainWasAlive[i] = false;
            }
            m_pendingShieldBoatswainSpawn = true;

            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                ZDO z = m_nview.GetZDO();
                z.Set(ZdoKeyShieldDone, 1);
                z.Set(ZdoKeyShieldActive, 0);
                z.Set(ZdoKeySummon0, m_summonedBoatswains[0]);
                z.Set(ZdoKeySummon1, m_summonedBoatswains[1]);
                z.Set(ZdoKeySummon2, m_summonedBoatswains[2]);
            }

            CorsairCombatActor.SpawnShadowBatsAndMistBurst(transform.position + Vector3.up * 1.0f);
            ZakenOriginalL2Audio.PlayZakenSkillCast(transform.position);
            ShoutOverhead("$pir_bark_shield_summon");
            BroadcastLocalAreaMessage("$pir_msg_shield_summon");
        }

        private void SpawnPendingShieldBoatswains(NaglfarShipController ship)
        {
            m_pendingShieldBoatswainSpawn = false;
            if (m_char == null || m_char.IsDead()) return;
            if (ship != null && ship.IsSinking()) return;

            Vector3[] localSpawns = new Vector3[]
            {
                new Vector3(-2.60f, NaglfarGalleonBuilder.MainDeckY + 0.12f, 10.50f),
                new Vector3( 2.60f, NaglfarGalleonBuilder.MainDeckY + 0.12f, 10.50f)
            };

            m_summonedBoatswains[2] = ZDOID.None;
            m_chainWasAlive[2] = false;
            for (int i = 0; i < 2; i++)
            {
                Vector3 wp = (ship != null)
                    ? ship.DesignLocalToWorld(localSpawns[i])
                    : (transform.position + ((i == 0) ? -transform.right : transform.right) * 2.1f + Vector3.up * 0.15f);
                m_summonedBoatswains[i] = NaglfarCrewSystem.SpawnSummonedShieldBoatswain(ship, wp, Tier, EpochId, i);
                m_chainWasAlive[i] = !m_summonedBoatswains[i].IsNone();
            }

            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                ZDO z = m_nview.GetZDO();
                z.Set(ZdoKeySummon0, m_summonedBoatswains[0]);
                z.Set(ZdoKeySummon1, m_summonedBoatswains[1]);
                z.Set(ZdoKeySummon2, m_summonedBoatswains[2]);
            }
        }

        private void SyncFlightAndVisualState()
        {
            // Grounded L2 Canon: Zaken ALWAYS fights on his feet on Naglfar's decks (never flies into the sky)!
            if (m_char != null)
            {
                m_char.m_flying = false;
            }
            if (m_body != null && !m_body.isKinematic)
            {
                m_body.useGravity = true;
            }
            if (m_humanoid != null)
            {
                m_humanoid.m_speed = m_isEngaged ? (m_isWraithPhase ? 4.2f : 3.5f) : 2.05f;
                m_humanoid.m_runSpeed = m_isWraithPhase ? 6.4f : 5.2f;
            }
            if (m_appliedWraithVisual != m_isWraithPhase)
            {
                m_appliedWraithVisual = m_isWraithPhase;
                CorsairWeaponAndCostumeBuilder.SetMorgrimWraithFormVisual(
                    m_phase1Smr, m_phase2WraithSmr, m_isWraithPhase);
            }
        }

        private void OnBossDeath()
        {
            if (m_deathHandled) return;
            m_deathHandled = true;
            ZakenOriginalL2Audio.NotifyZakenDefeated(transform.position);
            ShoutOverhead("$pir_bark_death");

            // Clean up any surviving summoned shield-boatswains & hide tether beams
            for (int i = 0; i < 3; i++)
            {
                if (m_tetherChainVisuals[i] != null) m_tetherChainVisuals[i].SetActive(false);
                if (ZNet.instance != null && ZNet.instance.IsServer() && !m_summonedBoatswains[i].IsNone())
                {
                    GameObject bGo = NaglfarShipController.FindLoadedInstance(m_summonedBoatswains[i]);
                    if (bGo != null) NaglfarShipController.ForceDestroyNetworkObject(bGo);
                    m_summonedBoatswains[i] = ZDOID.None;
                }
            }
            if (m_shieldDomeVisual != null) m_shieldDomeVisual.SetActive(false);

            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
                if (ship != null)
                {
                    ship.OnAdmiralDefeated(transform.position);
                }
                else
                {
                    PirateLootRegistry.SpawnFloatingCaptainChest(transform.position + Vector3.up * 0.5f, Tier);
                    NaglfarWorldDirector.OnAdmiralDefeated(transform.position, Tier);
                }
            }
        }

        private void FixedUpdate()
        {
            // Grounded L2 Canon: Zaken stays firmly on deck gravity in both Phase 1 and Phase 2!
            if (m_char == null || m_char.IsDead()) return;
            if (m_body != null && !m_body.isKinematic && !m_body.useGravity)
            {
                m_body.useGravity = true;
            }
        }

        private void Update()
        {
            if (m_nview == null || !m_nview.IsValid()) return;
            if (m_char == null || m_char.IsDead()) return;
            ActiveInstance = this;

            float dt = Time.deltaTime;
            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                m_staleTimer -= dt;
                if (m_staleTimer <= 0f)
                {
                    m_staleTimer = 4f;
                    if (!NaglfarWorldDirector.IsEpochCurrent(EpochId))
                    {
                        NaglfarShipController.ForceDestroyNetworkObject(gameObject);
                        return;
                    }
                }
            }

            bool isOwner = m_nview.IsOwner();
            if (!isOwner)
            {
                ZDO z = m_nview.GetZDO();
                m_isWraithPhase = (z.GetInt(ZdoKeyWraith, 0) != 0);
                m_shieldInvulnerable = false;
                m_shieldMilestoneTriggered = (z.GetInt(ZdoKeyShieldDone, 0) != 0);
                bool prevEngaged = m_isEngaged;
                m_isEngaged = (z.GetInt(ZdoKeyEngaged, 0) != 0);
                if (prevEngaged && !m_isEngaged) ClearBossAlertAndHud();
                m_summonedBoatswains[0] = z.GetZDOID(ZdoKeySummon0);
                m_summonedBoatswains[1] = z.GetZDOID(ZdoKeySummon1);
                m_summonedBoatswains[2] = z.GetZDOID(ZdoKeySummon2);
            }

            SyncFlightAndVisualState();
            UpdateClientWraithAndShieldVisuals(dt);

            if (!isOwner) return;

            if (m_ai != null)
            {
                m_ai.m_attackPlayerObjects = false;
            }

            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship != null && ship.IsSinking())
            {
                m_pendingShieldBoatswainSpawn = false;
                return;
            }

            if (!m_isEngaged)
            {
                if (ship != null)
                {
                    TickDormantCaptainDeckPatrol(dt, ship);

                    if (ship.IsInitialCrewCleared() && (ship.HasPlayerOnboard() || ship.IsInCombat() || ship.HasLivingPlayerWithin(105f)))
                    {
                        EngageBossAuthoritative(false, null);
                    }
                }
                else if (m_ai != null)
                {
                    m_ai.StopMoving();
                }
                return;
            }

            float hpPct = m_char.GetHealth() / Mathf.Max(1f, m_char.GetMaxHealth());

            // Check Phase Transitions (50% HP -> Wraith Ascension; 25% HP -> Immortal Soul-Shield & 3 Boatswains)
            if (!m_isWraithPhase && hpPct <= 0.50f)
            {
                EnterWraithPhaseAuthoritative();
            }
            if (!m_shieldMilestoneTriggered && hpPct <= 0.255f)
            {
                Enter25PercentSoulShieldAuthoritative();
            }

            if (m_pendingShieldBoatswainSpawn)
            {
                SpawnPendingShieldBoatswains(ship);
            }

            // Monitor the 3 Summoned Boatswains while Soul-Shield is active!
            if (m_shieldInvulnerable)
            {
                UpdateAuthoritativeSoulShieldTethers();
            }

            if (ship == null) return;

            TickAntiStuckWatchdog(dt, ship);

            if (!m_isWraithPhase)
            {
                TickStage1SabreDuelist(dt, ship);
            }
            else
            {
                TickStage2AwakenedDeckZaken(dt, ship);
            }
        }

        private void TickDormantCaptainDeckPatrol(float dt, NaglfarShipController ship)
        {
            if (m_ai == null || ship == null) return;

            Vector3 localMe = ship.WorldToDesignLocal(transform.position);
            // Safety recovery only if Zaken ever leaves Captain's Deck entirely
            if (localMe.z > -13.5f || localMe.z < -36.5f || Mathf.Abs(localMe.x) > 10.8f || localMe.y < NaglfarGalleonBuilder.QuarterDeckY - 0.8f)
            {
                Vector3 resetPt = ship.DesignLocalToWorld(s_dormantPatrolWaypoints[0].LocalPos);
                if (m_body != null && !m_body.isKinematic)
                {
                    m_body.position = resetPt;
                    m_body.velocity = ship.GetHorizontalPointVelocity(resetPt);
                }
                transform.position = resetPt;
                m_patrolIndex = 0;
                m_patrolPauseTimer = 2.0f;
                m_patrolLegTimer = 0f;
                m_ai.StopMoving();
                return;
            }

            CaptainDeckWaypoint wp = s_dormantPatrolWaypoints[m_patrolIndex % s_dormantPatrolWaypoints.Length];
            if (m_patrolPauseTimer > 0f)
            {
                m_patrolPauseTimer -= dt;
                m_ai.StopMoving();
                Vector3 lookWorld = ship.transform.TransformDirection(wp.LookLocalDir);
                lookWorld.y = 0f;
                if (lookWorld.sqrMagnitude > 0.001f)
                {
                    lookWorld.Normalize();
                    Quaternion targetRot = Quaternion.LookRotation(lookWorld, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(dt * 5.0f));
                    if (m_char != null) m_char.SetLookDir(lookWorld, 0f);
                }
                return;
            }

            Vector3 worldGoal = ship.DesignLocalToWorld(wp.LocalPos);
            Vector3 flatDelta = worldGoal - transform.position;
            flatDelta.y = 0f;
            float dist = flatDelta.magnitude;

            if (dist <= 0.48f || m_patrolLegTimer > 12.5f)
            {
                float reachedPause = wp.PauseSec;
                m_patrolIndex = (m_patrolIndex + 1) % s_dormantPatrolWaypoints.Length;
                m_patrolPauseTimer = reachedPause;
                m_patrolLegTimer = 0f;
                if (reachedPause > 0f)
                {
                    m_ai.StopMoving();
                }
                return;
            }

            m_patrolLegTimer += dt;
            Vector3 moveDir = flatDelta / Mathf.Max(0.001f, dist);
            Quaternion walkRot = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, walkRot, Mathf.Clamp01(dt * 5.5f));
            if (m_char != null) m_char.SetLookDir(moveDir, 0f);
            m_ai.MoveTowards(moveDir, false);
        }

        private void TickAntiStuckWatchdog(float dt, NaglfarShipController ship)
        {
            if (m_shieldInvulnerable || ship == null || (m_combatActor != null && m_combatActor.IsBusyInCustomAction))
            {
                m_stuckTimer = 0f;
                m_stuckPosInitialized = false;
                return;
            }

            Vector3 myWorld = transform.position;
            Player nearP = CorsairProjectileAndVfxPool.FindBestRangedTarget(ship, myWorld, 105f);
            if (!m_stuckPosInitialized)
            {
                m_stuckCheckPos = myWorld;
                m_stuckPosInitialized = true;
                m_stuckTimer = 0f;
            }
            else
            {
                Vector3 moved = myWorld - m_stuckCheckPos;
                moved.y = 0f;
                if (moved.sqrMagnitude >= 0.35f * 0.35f)
                {
                    m_stuckCheckPos = myWorld;
                    m_stuckTimer = 0f;
                }
                else if (nearP != null && ship.IsPointInsideOnboardVolume(nearP.transform.position))
                {
                    Vector3 myLoc = ship.WorldToDesignLocal(myWorld);
                    Vector3 pLoc = ship.WorldToDesignLocal(nearP.transform.position);
                    bool waitingAtBowForBowsprit = (myLoc.z >= 36.0f && pLoc.z >= 37.5f);
                    Vector3 toP = nearP.transform.position - myWorld;
                    toP.y = 0f;
                    if (!waitingAtBowForBowsprit && toP.sqrMagnitude > 3.8f * 3.8f)
                    {
                        m_stuckTimer += dt;
                    }
                    else
                    {
                        m_stuckTimer = 0f;
                    }
                }
                else
                {
                    m_stuckTimer = 0f;
                }
            }

            if (m_stuckTimer > 3.6f && nearP != null && ship.IsPointInsideOnboardVolume(nearP.transform.position))
            {
                m_stuckTimer = 0f;
                m_stuckPosInitialized = false;

                Vector3 dest;
                Vector3 faceDir;
                ComputeSafeDeckTeleportPoint(ship, nearP, out dest, out faceDir);

                CorsairCombatActor.SpawnShadowBatsAndMistBurst(myWorld + Vector3.up * 1.1f);
                if (m_body != null && !m_body.isKinematic)
                {
                    m_body.position = dest;
                    m_body.velocity = Vector3.zero;
                }
                transform.position = dest;
                FaceDirectionFlat(faceDir);
                CorsairCombatActor.SpawnShadowBatsAndMistBurst(dest + Vector3.up * 1.1f);
                ZakenOriginalL2Audio.PlayZakenTeleport(dest);
            }
        }

        private void UpdateAuthoritativeSoulShieldTethers()
        {
            if (m_pendingShieldBoatswainSpawn) return;
            int aliveCount = 0;
            for (int i = 0; i < 3; i++)
            {
                bool alive = IsSummonedBoatswainAlive(m_summonedBoatswains[i]);
                if (alive)
                {
                    aliveCount++;
                    m_chainWasAlive[i] = true;
                }
                else if (m_chainWasAlive[i])
                {
                    m_chainWasAlive[i] = false;
                    m_summonedBoatswains[i] = ZDOID.None;
                    ZakenOriginalL2Audio.PlayZakenSkillShot(transform.position);
                    CorsairProjectileAndVfxPool.SpawnSparkBurst(transform.position + Vector3.up * 1.1f, 1.75f);
                }
            }

            if (aliveCount == 0)
            {
                m_shieldInvulnerable = false;
                if (m_nview != null && m_nview.IsValid())
                {
                    m_nview.GetZDO().Set(ZdoKeyShieldActive, 0);
                }
                ZakenOriginalL2Audio.PlayZakenSkillShot(transform.position);
                CorsairProjectileAndVfxPool.SpawnPowderSmokeBurst(transform.position + Vector3.up * 1.1f, Vector3.up, 2.5f);
                CorsairProjectileAndVfxPool.SpawnSparkBurst(transform.position + Vector3.up * 1.2f, 2.2f);
                BroadcastLocalAreaMessage("$pir_msg_shield_broken");
                m_wraithAttackTimer = 1.5f;
            }
        }

        private static bool IsSummonedBoatswainAlive(ZDOID id)
        {
            if (id.IsNone()) return false;
            GameObject go = NaglfarShipController.FindLoadedInstance(id);
            if (go != null)
            {
                Character c = go.GetComponent<Character>();
                return c != null && !c.IsDead() && c.GetHealth() > 0f;
            }
            if (ZDOMan.instance != null)
            {
                ZDO z = ZDOMan.instance.GetZDO(id);
                return z != null && z.GetFloat(ZDOVars.s_health, 100f) > 0f;
            }
            return false;
        }

        private void UpdateClientWraithAndShieldVisuals(float dt)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;

            if (m_presenceLight == null)
            {
                Transform ltf = transform.Find("ZakenPresenceLight");
                if (ltf != null) m_presenceLight = ltf.GetComponent<Light>();
            }
            if (m_presenceLight != null)
            {
                NaglfarShipController activeShip = NaglfarWorldDirector.ActiveShip;
                bool weakened = (activeShip != null && activeShip.IsBossWeakenedByBarrels());
                m_presenceLight.color = weakened
                    ? new Color(0.32f, 0.76f, 1.00f, 1f)
                    : new Color(0.72f, 0.82f, 1.00f, 1f);
                m_presenceLight.intensity = weakened ? 0.85f : 0.62f;
            }

            if (m_isWraithPhase)
            {
                m_wraithSmokeTimer -= dt;
                if (m_wraithSmokeTimer <= 0f)
                {
                    m_wraithSmokeTimer = 0.28f;
                    CorsairProjectileAndVfxPool.SpawnPowderSmokeBurst(transform.position + Vector3.up * 0.15f, Vector3.down * 0.4f, 0.72f);
                }
            }

            if (m_shieldDomeVisual != null)
            {
                if (m_shieldDomeVisual.activeSelf != m_shieldInvulnerable)
                {
                    m_shieldDomeVisual.SetActive(m_shieldInvulnerable);
                }
                if (m_shieldInvulnerable)
                {
                    m_shieldDomeVisual.transform.Rotate(dt * 42f, dt * 95f, dt * 28f, Space.Self);
                }
            }

            // Update 3 live 3D Spectral Soul-Chain Tethers from Morgrim's dome to each living Summoned Boatswain!
            Vector3 domeOrigin = transform.position + Vector3.up * 1.05f;
            for (int i = 0; i < 3; i++)
            {
                GameObject beam = m_tetherChainVisuals[i];
                if (beam == null) continue;
                if (!m_shieldInvulnerable || m_summonedBoatswains[i].IsNone())
                {
                    if (beam.activeSelf) beam.SetActive(false);
                    continue;
                }

                GameObject boatGo = NaglfarShipController.FindLoadedInstance(m_summonedBoatswains[i]);
                Character bChar = (boatGo != null) ? boatGo.GetComponent<Character>() : null;
                if (bChar == null || bChar.IsDead())
                {
                    if (beam.activeSelf) beam.SetActive(false);
                    continue;
                }

                Vector3 targetChest = bChar.transform.position + Vector3.up * 1.25f;
                Vector3 span = targetChest - domeOrigin;
                float len = span.magnitude;
                if (len < 0.25f)
                {
                    if (beam.activeSelf) beam.SetActive(false);
                    continue;
                }

                if (!beam.activeSelf) beam.SetActive(true);
                beam.transform.position = domeOrigin;
                beam.transform.rotation = Quaternion.LookRotation(span / len, Vector3.up);
                float pulse = 0.85f + 0.30f * Mathf.Sin(Time.time * 7.5f + i * 2.1f);
                beam.transform.localScale = new Vector3(pulse, pulse, len);
            }
        }

        private void TickStage1SabreDuelist(float dt, NaglfarShipController ship)
        {
            Vector3 homeStation = ship.GetBossAnchorWorldPos(0);
            if (m_ai != null) m_ai.SetHuntPlayer(true);
            NaglfarDeckNavigator.MaintainShipAiState(ship, m_ai, homeStation);

            if (m_combatActor == null || m_combatActor.IsBusyInCustomAction) return;

            if (m_phase1SpecialCd > 0f) m_phase1SpecialCd -= dt;
            if (m_phase1CrossWaveCd > 0f) m_phase1CrossWaveCd -= dt;
            if (m_phase1ParryCd > 0f) m_phase1ParryCd -= dt;
            if (m_waterPunishCd > 0f) m_waterPunishCd -= dt;

            Player target = CorsairProjectileAndVfxPool.FindBestRangedTarget(ship, transform.position, 105f);
            if (target == null) return;

            Vector3 castOrigin = transform.position + Vector3.up * 1.30f;
            bool hasClearLoS = !CorsairProjectileAndVfxPool.IsLineBlockedByShipStructure(castOrigin, target.GetCenterPoint());

            Vector3 delta = target.transform.position - transform.position;
            float vertDiff = Mathf.Abs(delta.y);
            delta.y = 0f;
            float flatDist = delta.magnitude;
            Vector3 dir = (flatDist > 0.02f) ? (delta / flatDist) : transform.forward;

            // Player is swimming in water or on another boat nearby -> stand at the rail & punish with Cross-Wave!
            if (!ship.IsPointInsideOnboardVolume(target.transform.position))
            {
                if (hasClearLoS && flatDist <= 38f && m_waterPunishCd <= 0f)
                {
                    m_waterPunishCd = 4.2f;
                    FaceDirectionFlat(dir);
                    m_combatActor.StartBossChoreography(CorsairActionId.ZakenCrossWave, 1.75f, dir);
                }
                else if (flatDist <= 38f)
                {
                    FaceDirectionFlat(dir);
                }
                return;
            }

            // Never cast skills or melee through walls or deck floors!
            if (!hasClearLoS) return;

            // 1. Zaken's Signature Cross-Wave ("Крест Закена") at mid/long deck range OR across deck elevation!
            if (flatDist <= 28.0f && (flatDist >= 4.20f || vertDiff > 2.2f) && m_phase1CrossWaveCd <= 0f)
            {
                m_phase1CrossWaveCd = 7.2f;
                m_phase1SpecialCd = Mathf.Max(m_phase1SpecialCd, 2.2f);
                FaceDirectionFlat(dir);
                m_combatActor.StartBossChoreography(CorsairActionId.ZakenCrossWave, 1.75f, dir);
                return;
            }

            if (vertDiff > 1.75f) return;

            // 3. Piercing Dual-Rapier Lunge across deck (2.5m .. 5.5m)
            if (flatDist >= 2.50f && flatDist <= 5.50f && m_phase1SpecialCd <= 0f)
            {
                m_phase1SpecialCd = 4.1f;
                FaceDirectionFlat(dir);
                m_combatActor.StartBossChoreography(CorsairActionId.FencingLunge, 2.20f, dir);
                return;
            }

            // 4. Close-Quarters Lineage 2 Zaken Swordsmanship: alternates Dual-Rapier Flurry & 360° Leaping Hurricane Spin!
            if (flatDist <= 2.85f && m_phase1SpecialCd <= 0f)
            {
                m_phase1MeleeCycle++;
                FaceDirectionFlat(dir);
                if ((m_phase1MeleeCycle % 2) == 0)
                {
                    m_phase1SpecialCd = 3.8f;
                    m_combatActor.StartBossChoreography(CorsairActionId.ZakenVampiricSpin, 2.15f, dir);
                }
                else
                {
                    m_phase1SpecialCd = 2.9f;
                    m_combatActor.StartBossChoreography(CorsairActionId.FencingCombo, 1.50f, dir);
                }
            }
        }

        private void TickStage2AwakenedDeckZaken(float dt, NaglfarShipController ship)
        {
            Vector3 homeStation = ship.GetBossAnchorWorldPos(0);

            // While 25% HP Soul-Shield is active: hold grounded ritual stance on the deck inside the runic dome!
            if (m_shieldInvulnerable)
            {
                if (m_ai != null) m_ai.StopMoving();
                Player shieldTarget = CorsairProjectileAndVfxPool.FindBestVisibleTarget(ship, transform.position, 1.35f, 48f, 48f);
                if (shieldTarget != null)
                {
                    Vector3 lookS = shieldTarget.transform.position - transform.position;
                    lookS.y = 0f;
                    if (lookS.sqrMagnitude > 0.01f) FaceDirectionFlat(lookS.normalized);
                }

                m_wraithAttackTimer -= dt;
                if (m_wraithAttackTimer <= 0f && shieldTarget != null)
                {
                    m_wraithAttackTimer = 10.0f;
                    NaglfarTierStats statsS = PiratesConfig.GetTierStats(Tier);
                    float dmgMultS = statsS.BossDamageScale;
                    if (PiratesConfig.BossDamageMultiplier != null) dmgMultS *= Mathf.Max(0.25f, PiratesConfig.BossDamageMultiplier.Value);
                    if (m_combatActor != null)
                    {
                        m_combatActor.StartBossChoreography(CorsairActionId.WraithGeyserCast, 1.95f, transform.forward);
                    }
                    CorsairProjectileAndVfxPool.SpawnBoilingSoulGeyser(m_char, shieldTarget, 54f * dmgMultS);
                }
                return;
            }

            // Grounded Awakened Phase 2: pursue players on deck with authentic L2 Zaken skills!
            if (m_ai != null) m_ai.SetHuntPlayer(true);
            NaglfarDeckNavigator.MaintainShipAiState(ship, m_ai, homeStation);
            if (m_combatActor == null || m_combatActor.IsBusyInCustomAction) return;

            if (m_phase1SpecialCd > 0f) m_phase1SpecialCd -= dt;
            if (m_phase1ParryCd > 0f) m_phase1ParryCd -= dt;
            if (m_p2TeleportCd > 0f) m_p2TeleportCd -= dt;
            if (m_p2AbsorbCd > 0f) m_p2AbsorbCd -= dt;
            if (m_p2RangedCd > 0f) m_p2RangedCd -= dt;
            if (m_waterPunishCd > 0f) m_waterPunishCd -= dt;

            Player target = CorsairProjectileAndVfxPool.FindBestRangedTarget(ship, transform.position, 105f);
            if (target == null) return;

            Vector3 castOrigin = transform.position + Vector3.up * 1.30f;
            bool hasClearLoS = !CorsairProjectileAndVfxPool.IsLineBlockedByShipStructure(castOrigin, target.GetCenterPoint());

            Vector3 delta = target.transform.position - transform.position;
            float vertDiff = Mathf.Abs(delta.y);
            delta.y = 0f;
            float flatDist = delta.magnitude;
            Vector3 dir = (flatDist > 0.02f) ? (delta / flatDist) : transform.forward;

            // Player in water or on a boat near Naglfar -> punish from the rail with Cross-Wave, 5 Flying Rapiers, or Boiling Geyser!
            if (!ship.IsPointInsideOnboardVolume(target.transform.position))
            {
                if (hasClearLoS && flatDist <= 38f && m_waterPunishCd <= 0f)
                {
                    m_waterPunishCd = 4.0f;
                    FaceDirectionFlat(dir);
                    int wCycle = m_p2RangedCycle % 3;
                    m_p2RangedCycle++;
                    if (wCycle == 0)
                    {
                        m_combatActor.StartBossChoreography(CorsairActionId.ZakenCrossWave, 1.60f, dir);
                    }
                    else if (wCycle == 1)
                    {
                        m_combatActor.StartBossChoreography(CorsairActionId.WraithHarpoonBarrage, 1.85f, dir);
                    }
                    else
                    {
                        NaglfarTierStats statsW = PiratesConfig.GetTierStats(Tier);
                        float geyserDmg = 46f * statsW.BossDamageScale * m_combatActor.GetZakenDaylightDamageFactor(ship);
                        m_combatActor.StartBossChoreography(CorsairActionId.WraithGeyserCast, 1.85f, dir);
                        CorsairProjectileAndVfxPool.SpawnBoilingSoulGeyser(m_char, target, geyserDmg);
                    }
                }
                else if (flatDist <= 38f)
                {
                    FaceDirectionFlat(dir);
                }
                return;
            }

            // 1. Shadow-Bats Teleport Ambush (closes distance on kiters/archers OR relocates onto blocked player's deck!)
            if (m_p2TeleportCd <= 0f && (flatDist >= 5.5f || vertDiff > 1.8f || !hasClearLoS || UnityEngine.Random.value < 0.012f))
            {
                m_p2TeleportCd = 7.2f;
                m_phase1SpecialCd = Mathf.Max(m_phase1SpecialCd, 1.8f);
                Vector3 tpDest;
                Vector3 faceDir;
                ComputeSafeDeckTeleportPoint(ship, target, out tpDest, out faceDir);
                m_combatActor.StartBossShadowTeleport(tpDest, faceDir);
                return;
            }

            // Never cast skills or melee through walls or deck floors!
            if (!hasClearLoS) return;

            // 2. Mass Vampiric Absorb HP AoE Drain (5.2m radius, heals 2.5% HP per player hit up to 7.5%!)
            if (flatDist <= 4.6f && vertDiff <= 1.65f && m_p2AbsorbCd <= 0f)
            {
                m_p2AbsorbCd = 9.5f;
                m_phase1SpecialCd = Mathf.Max(m_phase1SpecialCd, 2.0f);
                FaceDirectionFlat(dir);
                m_combatActor.StartBossChoreography(CorsairActionId.ZakenVampiricAbsorb, 2.10f, dir);
                return;
            }

            // 3. Anti-Archer Ranged Pressure: alternates Cross-Wave ('X') & 5 Hovering Silver Rapiers!
            if (flatDist >= 4.8f && flatDist <= 24.0f && m_p2RangedCd <= 0f)
            {
                m_p2RangedCd = 5.8f;
                m_phase1SpecialCd = Mathf.Max(m_phase1SpecialCd, 1.8f);
                FaceDirectionFlat(dir);
                if ((m_p2RangedCycle % 2) == 0)
                {
                    m_combatActor.StartBossChoreography(CorsairActionId.ZakenCrossWave, 1.60f, dir);
                }
                else
                {
                    m_combatActor.StartBossChoreography(CorsairActionId.WraithHarpoonBarrage, 1.85f, dir);
                }
                m_p2RangedCycle++;
                return;
            }

            if (vertDiff > 1.75f) return;

            // 4. Fast Awakened Dual-Rapier Combo / 360° Leaping Hurricane Spin / Thrust Lunge!
            if (flatDist <= 3.2f && m_phase1SpecialCd <= 0f)
            {
                m_phase1MeleeCycle++;
                FaceDirectionFlat(dir);
                int cycle = m_phase1MeleeCycle % 3;
                if (cycle == 0)
                {
                    m_phase1SpecialCd = 2.8f;
                    m_combatActor.StartBossChoreography(CorsairActionId.ZakenVampiricSpin, 1.90f, dir);
                }
                else if (cycle == 1)
                {
                    m_phase1SpecialCd = 2.1f;
                    m_combatActor.StartBossChoreography(CorsairActionId.FencingCombo, 1.30f, dir);
                }
                else
                {
                    m_phase1SpecialCd = 2.5f;
                    m_combatActor.StartBossChoreography(CorsairActionId.FencingLunge, 1.95f, dir);
                }
            }
            else if (flatDist > 3.2f && flatDist <= 5.5f && m_phase1SpecialCd <= 0f)
            {
                m_phase1SpecialCd = 2.8f;
                FaceDirectionFlat(dir);
                m_combatActor.StartBossChoreography(CorsairActionId.FencingLunge, 1.95f, dir);
            }
        }

        private static void ComputeSafeDeckTeleportPoint(NaglfarShipController ship, Player target, out Vector3 destWorld, out Vector3 faceDirWorld)
        {
            Vector3 tgtPos = target.transform.position;
            Vector3 tgtFwd = target.transform.forward;
            tgtFwd.y = 0f;
            if (tgtFwd.sqrMagnitude < 0.001f) tgtFwd = Vector3.forward;
            tgtFwd.Normalize();

            Vector3 tgtLocal = ship.WorldToDesignLocal(tgtPos);
            // Prefer 2.10m behind target; fall back to 2.10m in front if behind would push outside deck rails
            Vector3 behindLocal = ship.WorldToDesignLocal(tgtPos - tgtFwd * 2.10f);
            bool behindSafe = (behindLocal.x >= -8.8f && behindLocal.x <= 8.8f && behindLocal.z >= -34.0f && behindLocal.z <= 32.0f);
            Vector3 chosenLocal = behindSafe ? behindLocal : ship.WorldToDesignLocal(tgtPos + tgtFwd * 2.10f);

            // Classify target's 76m deck tier — including the Captain's Cabin so it is NEVER a safe zone!
            if (tgtLocal.z >= 20.8f && tgtLocal.y >= 3.55f)
            {
                // Forecastle & tapered V-bow peak (bypass Foremast Z=24.4 & Fife Rail Z=25.55)
                chosenLocal.z = Mathf.Clamp(chosenLocal.z, 21.8f, 37.0f);
                float maxBowX = (chosenLocal.z > 23.0f) ? Mathf.Max(1.1f, 7.3f - (chosenLocal.z - 23.0f) * 0.44f) : 7.3f;
                chosenLocal.x = Mathf.Clamp(chosenLocal.x, -maxBowX, maxBowX);
                if (chosenLocal.z > 23.2f && chosenLocal.z < 26.8f && Mathf.Abs(chosenLocal.x) < 1.85f)
                {
                    chosenLocal.x = (chosenLocal.x >= 0f) ? 2.40f : -2.40f;
                }
                chosenLocal.y = NaglfarGalleonBuilder.ForecastleY + 0.08f;
            }
            else if (tgtLocal.z < -15.1f && tgtLocal.y < 4.10f)
            {
                // Sunken Captain's Cabin interior (stay clear of furniture & breached starboard stern cliff!)
                chosenLocal.x = Mathf.Clamp(chosenLocal.x, -4.4f, 4.8f);
                float minCabZ = (chosenLocal.x > 1.6f) ? -28.6f : -30.8f;
                chosenLocal.z = Mathf.Clamp(chosenLocal.z, minCabZ, -19.2f);
                chosenLocal.y = NaglfarGalleonBuilder.CabinFloorY + 0.08f;
            }
            else if (tgtLocal.z > -15.0f && tgtLocal.z < 21.0f && tgtLocal.y < NaglfarGalleonBuilder.MainDeckY - 0.55f)
            {
                // Deeper, narrower Lower Cargo Hold interior (stay clear of stanchions, brig walls, stairwell locker, Mainmast & hoisted crate!)
                chosenLocal.x = Mathf.Clamp(chosenLocal.x, -2.55f, 2.55f);
                chosenLocal.z = Mathf.Clamp(chosenLocal.z, -13.2f, 18.8f);
                if (Mathf.Abs(chosenLocal.x) < 1.55f && chosenLocal.z > -10.3f && chosenLocal.z < -2.1f)
                {
                    chosenLocal.x = (chosenLocal.x >= 0f) ? 2.15f : -2.15f;
                }
                if (Mathf.Abs(chosenLocal.x) < 1.35f && chosenLocal.z > 0.6f && chosenLocal.z < 3.4f)
                {
                    chosenLocal.x = (chosenLocal.x >= 0f) ? 2.15f : -2.15f;
                }
                if (Mathf.Abs(chosenLocal.x) < 1.45f && chosenLocal.z > 13.0f && chosenLocal.z < 15.6f)
                {
                    chosenLocal.x = (chosenLocal.x >= 0f) ? 2.15f : -2.15f;
                }
                chosenLocal.y = NaglfarGalleonBuilder.HoldFloorY + 0.08f;
            }
            else if (tgtLocal.z <= -27.8f && tgtLocal.y >= 6.40f)
            {
                // Poop Deck (avoid breached starboard stern cliff!)
                chosenLocal.x = Mathf.Clamp(chosenLocal.x, -7.2f, 1.6f);
                chosenLocal.z = Mathf.Clamp(chosenLocal.z, -34.5f, -28.8f);
                chosenLocal.y = NaglfarGalleonBuilder.PoopDeckY + 0.08f;
            }
            else if (tgtLocal.z <= -14.8f && tgtLocal.y >= 4.10f)
            {
                // Quarterdeck
                chosenLocal.x = Mathf.Clamp(chosenLocal.x, -9.2f, 9.2f);
                chosenLocal.z = Mathf.Clamp(chosenLocal.z, -26.8f, -16.2f);
                chosenLocal.y = NaglfarGalleonBuilder.QuarterDeckY + 0.08f;
            }
            else
            {
                // Main Deck
                chosenLocal.x = Mathf.Clamp(chosenLocal.x, -9.2f, 9.2f);
                chosenLocal.z = Mathf.Clamp(chosenLocal.z, -13.8f, 19.5f);
                chosenLocal.y = NaglfarGalleonBuilder.MainDeckY + 0.08f;
                // Avoid Anchor Windlass collider at (0, 2.35, 8.70)
                if (Mathf.Abs(chosenLocal.x) < 2.6f && chosenLocal.z > 7.4f && chosenLocal.z < 10.0f)
                {
                    chosenLocal.x = (chosenLocal.x >= 0f) ? 3.2f : -3.2f;
                }
            }

            destWorld = ship.DesignLocalToWorld(chosenLocal);
            faceDirWorld = (tgtPos - destWorld);
            faceDirWorld.y = 0f;
            if (faceDirWorld.sqrMagnitude < 0.001f) faceDirWorld = tgtFwd;
            faceDirWorld.Normalize();
        }

        private void FaceDirectionFlat(Vector3 flatDir)
        {
            if (flatDir.sqrMagnitude < 0.001f) return;
            if (m_char != null) m_char.SetLookDir(flatDir, 0f);
            transform.rotation = Quaternion.LookRotation(flatDir, Vector3.up);
        }

        private void ShoutOverhead(string token)
        {
            if (Chat.instance == null) return;
            Chat.instance.SetNpcText(
                gameObject,
                Vector3.up * 3.1f,
                48f,
                5.5f,
                PiratesLocalization.Loc("$pir_boss_morgrim"),
                PiratesLocalization.Loc(token),
                false);
        }

        private void BroadcastLocalAreaMessage(string token)
        {
            List<Player> players = Player.GetAllPlayers();
            string msg = PiratesLocalization.Loc(token);
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead()) continue;
                if ((p.transform.position - transform.position).sqrMagnitude <= 14400f)
                {
                    p.Message(MessageHud.MessageType.Center, msg);
                }
            }
        }
    }

    [HarmonyPatch(typeof(EnemyHud), "TestShow")]
    public static class Patch_EnemyHud_TestShow_ZakenGate
    {
        public static bool Prefix(Character c, ref bool __result)
        {
            if (c == null) return true;
            AdmiralMorgrimBossController boss = c.GetComponent<AdmiralMorgrimBossController>();
            if (boss == null) return true;
            if (!boss.IsEngaged || c.IsDead() || Player.m_localPlayer == null)
            {
                __result = false;
                return false;
            }
            float sqrDist = (Player.m_localPlayer.transform.position - c.transform.position).sqrMagnitude;
            __result = (sqrDist <= 135f * 135f);
            return false;
        }
    }

    [HarmonyPatch(typeof(MonsterAI), "UpdateAI")]
    public static class Patch_MonsterAI_UpdateAI_ZakenDormant
    {
        public static bool Prefix(MonsterAI __instance, ref bool __result)
        {
            if (__instance != null)
            {
                AdmiralMorgrimBossController boss = __instance.GetComponent<AdmiralMorgrimBossController>();
                if (boss != null && !boss.IsEngaged)
                {
                    __result = true;
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(BaseAI), "Alert")]
    public static class Patch_BaseAI_Alert_ZakenDormant
    {
        public static bool Prefix(BaseAI __instance)
        {
            if (__instance != null)
            {
                AdmiralMorgrimBossController boss = __instance.GetComponent<AdmiralMorgrimBossController>();
                if (boss != null && !boss.IsEngaged)
                {
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(BaseAI), "SetAggravated")]
    public static class Patch_BaseAI_SetAggravated_ZakenDormant
    {
        public static bool Prefix(BaseAI __instance, bool aggro)
        {
            if (aggro && __instance != null)
            {
                AdmiralMorgrimBossController boss = __instance.GetComponent<AdmiralMorgrimBossController>();
                if (boss != null && !boss.IsEngaged)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
