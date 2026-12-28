using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;

namespace FinalMod.Pirates
{
    public enum NaglfarCrewRole
    {
        Raider = 0,
        Marksman = 1,
        Boatswain = 2,
        Cannoneer = 3
    }

    public class NaglfarCrewMember : MonoBehaviour
    {
        public NaglfarCrewRole Role = NaglfarCrewRole.Raider;
        public int SlotIndex;
        public int Tier = 1;
        public int EpochId = 1;
        public int BoarderSide; // -1 Port edge waiter, +1 Starboard edge waiter, 0 main deck crew
        public ZDOID AssignedBoatId = ZDOID.None;
        public bool IsWaterPursuitDeployed;
        public bool IsStrictNaglfarDefender; // True for the 3 Summoned Shield-Boatswains at 25% Boss HP!
        public bool IsPenaltyBarrelSpawn; // True for 1* Magma Vale Masters spawned by lighting 3 wrong candle-barrels!
        public bool IsValeMasterVariantA; // True for official Lineage 2 Variant _a magma skin (Некромант Разрушения)

        private Character m_char;
        private Humanoid m_humanoid;
        private ZNetView m_nview;
        private MonsterAI m_ai;
        private SalazarWaterRunner m_waterRunner;
        private CorsairCombatActor m_combatActor;
        private Ship m_cachedAssignedBoat;
        private ZDOID m_cachedAssignedBoatId = ZDOID.None;
        private float m_staleTimer;
        private bool m_scaled;

        public bool HasAssignedBoat
        {
            get { return !AssignedBoatId.IsNone(); }
        }

        private void Awake()
        {
            m_char = GetComponent<Character>();
            m_humanoid = GetComponent<Humanoid>();
            m_nview = GetComponent<ZNetView>();
            m_ai = GetComponent<MonsterAI>();
            m_waterRunner = GetComponent<SalazarWaterRunner>();
            if (m_waterRunner == null)
            {
                m_waterRunner = gameObject.AddComponent<SalazarWaterRunner>();
            }
            m_combatActor = GetComponent<CorsairCombatActor>();
            if (m_combatActor == null)
            {
                m_combatActor = gameObject.AddComponent<CorsairCombatActor>();
            }
        }

        private void Start()
        {
            if (m_nview != null && m_nview.IsValid())
            {
                ZDO z = m_nview.GetZDO();
                Role = (NaglfarCrewRole)z.GetInt("pir_role", (int)Role);
                SlotIndex = z.GetInt("pir_slot", SlotIndex);
                BoarderSide = z.GetInt("pir_bside", BoarderSide);
                AssignedBoatId = z.GetZDOID("pir_pboat");
                IsStrictNaglfarDefender = (z.GetInt("pir_strict", 0) != 0);
                IsPenaltyBarrelSpawn = (z.GetInt("pir_pen", 0) != 0);
                IsValeMasterVariantA = (z.GetInt("pir_vma", 0) != 0) || IsPenaltyBarrelSpawn;
                Tier = Mathf.Clamp(z.GetInt(NaglfarWorldDirector.ZdoKeyTier, Tier), 1, 5);
                EpochId = z.GetInt(NaglfarWorldDirector.ZdoKeyEpoch, EpochId);
            }

            if (ZNet.instance != null && ZNet.instance.IsServer() &&
                (!NaglfarWorldDirector.IsEpochCurrent(EpochId) ||
                 (NaglfarCrewSystem.OnlyZakenAndBoatswainMode && Role != NaglfarCrewRole.Boatswain) ||
                 NaglfarCrewSystem.IsSlotDisabledByRosterReduction(this)))
            {
                NaglfarShipController.ForceDestroyNetworkObject(gameObject);
                return;
            }

            L2CompanionModelId modelId = ResolveCompanionModelId();

            // Official Lineage 2 display names matched per model & skin variant
            if (m_humanoid != null)
            {
                if (Role == NaglfarCrewRole.Boatswain)
                {
                    m_humanoid.m_name = "$pir_crew_boatswain";
                }
                else if (Role == NaglfarCrewRole.Marksman)
                {
                    m_humanoid.m_name = (IsPenaltyBarrelSpawn || IsValeMasterVariantA)
                        ? "$pir_crew_marksman_magma"
                        : "$pir_crew_marksman";
                }
                else if (Role == NaglfarCrewRole.Cannoneer)
                {
                    m_humanoid.m_name = "$pir_crew_cannoneer";
                }
                else if (Role == NaglfarCrewRole.Raider)
                {
                    m_humanoid.m_name = (modelId == L2CompanionModelId.DollBlader)
                        ? "$pir_crew_raider"
                        : "$pir_crew_deckhand";
                }
            }

            Transform spellOrigin;
            CompanionNativeL2Animator.SetupOnCrew(
                gameObject,
                modelId,
                (IsPenaltyBarrelSpawn || IsValeMasterVariantA),
                out spellOrigin);

            if (m_combatActor != null)
            {
                m_combatActor.CrossbowMuzzle = spellOrigin;
            }

            ApplyTierScaling(Tier, false);
        }

        public L2CompanionModelId ResolveCompanionModelId()
        {
            if (Role == NaglfarCrewRole.Boatswain) return L2CompanionModelId.PirateZombieCaptain;
            if (Role == NaglfarCrewRole.Marksman) return L2CompanionModelId.ValeMaster;
            if (Role == NaglfarCrewRole.Cannoneer) return L2CompanionModelId.PirateZombie;
            return (BoarderSide != 0 || (SlotIndex & 1) == 0)
                ? L2CompanionModelId.DollBlader
                : L2CompanionModelId.PirateZombie;
        }

        public void ApplyTierScaling(int tier, bool healFull)
        {
            Tier = Mathf.Clamp(tier, 1, 5);
            NaglfarTierStats stats = PiratesConfig.GetTierStats(Tier);
            float maxHp = stats.RaiderHp;
            if (Role == NaglfarCrewRole.Marksman) maxHp = stats.MarksmanHp;
            else if (Role == NaglfarCrewRole.Boatswain) maxHp = stats.BoatswainHp;
            else if (Role == NaglfarCrewRole.Cannoneer) maxHp = stats.RaiderHp * 0.92f;

            if (PiratesConfig.CrewHealthMultiplier != null)
            {
                maxHp *= Mathf.Max(0.25f, PiratesConfig.CrewHealthMultiplier.Value);
            }

            if (m_char != null)
            {
                int charLvl = Mathf.Max(1, m_char.GetLevel());
                if (IsPenaltyBarrelSpawn && charLvl < 2)
                {
                    m_char.SetLevel(2);
                    charLvl = 2;
                }
                if (charLvl > 1)
                {
                    maxHp *= (1.0f + 0.35f * (charLvl - 1));
                }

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

        public Ship GetAssignedBoat()
        {
            if (IsStrictNaglfarDefender) return null;
            if (m_nview != null && m_nview.IsValid())
            {
                AssignedBoatId = m_nview.GetZDO().GetZDOID("pir_pboat");
            }
            if (AssignedBoatId.IsNone())
            {
                m_cachedAssignedBoat = null;
                m_cachedAssignedBoatId = ZDOID.None;
                return null;
            }
            if (m_cachedAssignedBoat != null && m_cachedAssignedBoatId == AssignedBoatId)
            {
                return m_cachedAssignedBoat;
            }
            GameObject boatGo = NaglfarShipController.FindLoadedInstance(AssignedBoatId);
            m_cachedAssignedBoat = (boatGo != null) ? boatGo.GetComponent<Ship>() : null;
            m_cachedAssignedBoatId = AssignedBoatId;
            return m_cachedAssignedBoat;
        }

        public void SetAssignedBoat(Ship playerBoat)
        {
            if (IsStrictNaglfarDefender) return;
            if (playerBoat == null)
            {
                AssignedBoatId = ZDOID.None;
                m_cachedAssignedBoat = null;
                m_cachedAssignedBoatId = ZDOID.None;
                if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
                {
                    m_nview.GetZDO().Set("pir_pboat", ZDOID.None);
                }
                return;
            }

            ZNetView bnv = playerBoat.GetComponent<ZNetView>();
            if (bnv == null || !bnv.IsValid()) return;
            AssignedBoatId = bnv.GetZDO().m_uid;
            m_cachedAssignedBoat = playerBoat;
            m_cachedAssignedBoatId = AssignedBoatId;
            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                m_nview.GetZDO().Set("pir_pboat", AssignedBoatId);
            }
        }

        public void AssignToPlayerBoatAndLeap(Ship playerBoat, float delaySec)
        {
            if (IsStrictNaglfarDefender) return;
            if (playerBoat == null || m_char == null || m_char.IsDead()) return;
            SetAssignedBoat(playerBoat);
            if (AssignedBoatId.IsNone()) return;

            Vector3 fromOnBoat = playerBoat.transform.InverseTransformPoint(transform.position);
            int approachSign = (fromOnBoat.x >= 0f) ? 1 : -1;
            Vector3 landLocal = SalazarWaterAndBoardingSystem.ComputeBoatDeckLandingLocal(playerBoat, SlotIndex, approachSign);

            if (m_waterRunner == null)
            {
                m_waterRunner = GetComponent<SalazarWaterRunner>();
            }
            if (m_waterRunner != null)
            {
                float lift = SalazarWaterAndBoardingSystem.ComputeBoatBoardingArcLift(playerBoat, transform.position, landLocal);
                float dur = Mathf.Clamp(0.60f + lift * 0.065f, 0.70f, 0.84f);
                m_waterRunner.BeginArcLeap(playerBoat.transform, landLocal, delaySec, dur, lift);
            }
            if (m_ai != null)
            {
                m_ai.Alert();
                m_ai.SetHuntPlayer(true);
            }
        }

        public void DeployToWaterPursuitAndLeap(Vector3 dropWaterWorld, float delaySec)
        {
            if (IsStrictNaglfarDefender) return;
            if (m_char == null || m_char.IsDead()) return;
            IsWaterPursuitDeployed = true;
            if (m_waterRunner == null)
            {
                m_waterRunner = GetComponent<SalazarWaterRunner>();
            }
            if (m_waterRunner != null)
            {
                m_waterRunner.BeginArcLeapToWater(dropWaterWorld, delaySec, 0.62f, 2.10f);
            }
            if (m_ai != null)
            {
                m_ai.Alert();
                m_ai.SetHuntPlayer(true);
            }
        }

        private void Update()
        {
            if (m_nview == null || !m_nview.IsValid()) return;
            if (m_char == null || m_char.IsDead()) return;

            float dt = Time.deltaTime;
            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                m_staleTimer -= dt;
                if (m_staleTimer <= 0f)
                {
                    m_staleTimer = 4f;
                    if (!NaglfarWorldDirector.IsEpochCurrent(EpochId) ||
                        (NaglfarCrewSystem.OnlyZakenAndBoatswainMode && Role != NaglfarCrewRole.Boatswain) ||
                        NaglfarCrewSystem.IsSlotDisabledByRosterReduction(this))
                    {
                        NaglfarShipController.ForceDestroyNetworkObject(gameObject);
                        return;
                    }
                }
            }

            if (!m_nview.IsOwner()) return;

            if (m_ai != null)
            {
                m_ai.m_attackPlayerObjects = false;
            }

            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship == null || ship.IsSinking()) return;

            if (!IsStrictNaglfarDefender)
            {
                Ship assignedBoat = GetAssignedBoat();
                if (!AssignedBoatId.IsNone() && assignedBoat == null)
                {
                    AssignedBoatId = ZDOID.None;
                    m_nview.GetZDO().Set("pir_pboat", ZDOID.None);
                }

                if (assignedBoat != null || IsWaterPursuitDeployed || (m_waterRunner != null && (m_waterRunner.IsOnOpenWater || m_waterRunner.IsLeapingOrPending)))
                {
                    if (m_ai != null) m_ai.m_randomMoveRange = 0f;
                    return;
                }
            }

            Vector3 station;
            if (IsStrictNaglfarDefender)
            {
                float sx = (SlotIndex == 0) ? -2.60f : 2.60f;
                float sz = 10.50f;
                station = ship.DesignLocalToWorld(new Vector3(sx, NaglfarGalleonBuilder.MainDeckY + 0.12f, sz));
            }
            else if (IsPenaltyBarrelSpawn)
            {
                float px = ((SlotIndex & 1) == 0) ? -2.20f : 2.20f;
                station = ship.DesignLocalToWorld(new Vector3(px, NaglfarGalleonBuilder.MainDeckY + 0.12f, 11.20f));
            }
            else if (BoarderSide != 0)
            {
                station = ship.GetEdgeBoarderStationWorldPos(BoarderSide, SlotIndex);
            }
            else
            {
                station = ship.GetCrewStationWorldPos(Role, SlotIndex);
            }

            NaglfarDeckNavigator.MaintainShipAiState(ship, m_ai, station);

            // Waiting edge boarders & gun-deck Cannoneers face their sea/cannon post until a player boards Naglfar!
            if (!ship.HasPlayerOnboard() &&
                (m_waterRunner == null || (!m_waterRunner.IsOnOpenWater && !m_waterRunner.IsLeapingOrPending)))
            {
                if (BoarderSide != 0)
                {
                    Vector3 seaLook = ship.transform.right * (float)BoarderSide;
                    seaLook.y = 0f;
                    if (seaLook.sqrMagnitude > 0.01f)
                    {
                        m_char.SetLookDir(seaLook.normalized, 0f);
                    }
                }
                else if (Role == NaglfarCrewRole.Cannoneer)
                {
                    Vector3 gunLook = ship.GetCannoneerLookWorldDir(SlotIndex, transform.position);
                    if (gunLook.sqrMagnitude > 0.01f)
                    {
                        m_char.SetLookDir(gunLook, 0f);
                    }
                }
            }
        }

        public void TriggerTorchIgnitionGesture(Vector3 touchholeWorldPos)
        {
            if (m_char == null || m_char.IsDead()) return;
            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship != null && ship.HasPlayerOnboard()) return;

            Vector3 toBreech = touchholeWorldPos - transform.position;
            toBreech.y = 0f;
            if (toBreech.sqrMagnitude > 0.01f)
            {
                Vector3 dir = toBreech.normalized;
                m_char.SetLookDir(dir, 0f);
                transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }
            CompanionNativeL2Animator compAnim = GetComponent<CompanionNativeL2Animator>();
            if (compAnim != null)
            {
                compAnim.PlayCannonIgniteGesture();
                return;
            }
            Humanoid hum = m_char as Humanoid;
            if (hum != null && !hum.InAttack())
            {
                if (hum.GetCurrentWeapon() == null)
                {
                    hum.EquipBestWeapon(null, null, null, null);
                }
                hum.StartAttack(null, false);
            }
        }
    }

    public static class NaglfarDeckNavigator
    {
        private static readonly FieldInfo s_spawnPointField = AccessTools.Field(typeof(BaseAI), "m_spawnPoint");

        private const int ZoneMainWaist = 0;
        private const int ZoneForecastle = 1;
        private const int ZoneQuarterdeck = 2;
        private const int ZonePoopDeck = 3;
        private const int ZoneCabin = 4;
        private const int ZoneHold = 5;

        public static void MaintainShipAiState(NaglfarShipController ship, MonsterAI ai, Vector3 movingStationWorld)
        {
            if (ship == null || ai == null) return;

            if (s_spawnPointField != null)
            {
                s_spawnPointField.SetValue(ai, movingStationWorld);
            }

            bool playerOnDeck = ship.HasPlayerOnboard();
            ai.m_randomMoveRange = (playerOnDeck && ai.IsAlerted()) ? 1.8f : 0f;
            if (!playerOnDeck && !ship.IsChained())
            {
                ai.StopMoving();
            }
        }

        private static int ClassifyDeckZone(Vector3 localPos)
        {
            if (localPos.z >= 20.8f && localPos.y >= 3.55f) return ZoneForecastle;
            if (localPos.z <= -27.8f && localPos.y >= 6.40f) return ZonePoopDeck;
            if (localPos.z <= -14.8f && localPos.y >= 4.10f) return ZoneQuarterdeck;
            if (localPos.z <= -15.0f && localPos.y < 4.10f) return ZoneCabin;
            if (localPos.z > -15.0f && localPos.z < 21.0f && localPos.y < NaglfarGalleonBuilder.MainDeckY - 0.55f) return ZoneHold;
            return ZoneMainWaist;
        }

        public static bool TrySteerOnShip(NaglfarShipController ship, BaseAI ai, Vector3 targetWorldPos, float stopDist, bool run, out bool reached)
        {
            reached = false;
            if (ship == null || ai == null) return false;

            // Hold ground steering only during 25% HP Soul-Shield ritual (grounded Phase-2 Zaken navigates stairs/cabin normally!).
            AdmiralMorgrimBossController boss = ai.GetComponent<AdmiralMorgrimBossController>();
            if (boss != null && boss.IsSoulShieldInvulnerable)
            {
                ai.StopMoving();
                reached = true;
                return true;
            }

            // Pause ground steering during custom lunges, musket aims, parries, or heavy anchor slams
            CorsairCombatActor combatActor = ai.GetComponent<CorsairCombatActor>();
            if (combatActor != null && combatActor.IsBusyInCustomAction)
            {
                ai.StopMoving();
                reached = false;
                return true;
            }

            bool playerOnDeck = ship.HasPlayerOnboard();
            NaglfarCrewMember crewComp = ai.GetComponent<NaglfarCrewMember>();
            bool isMarksman = (crewComp != null && crewComp.Role == NaglfarCrewRole.Marksman);

            // Vale Masters wait at their Quarterdeck stair posts until a player approaches within 24m (or hits them),
            // then walk down the stairs & across decks into melee while weaving dark-magic bolts!
            if (isMarksman)
            {
                if (!playerOnDeck && (!ship.IsChained() || ship.BridgeSide == 0))
                {
                    ai.StopMoving();
                    reached = true;
                    return true;
                }
                if (playerOnDeck && !crewComp.IsPenaltyBarrelSpawn && !ai.IsAlerted())
                {
                    Vector3 dWait = targetWorldPos - ai.transform.position;
                    dWait.y = 0f;
                    if (dWait.sqrMagnitude > 24.0f * 24.0f)
                    {
                        ai.StopMoving();
                        reached = true;
                        return true;
                    }
                }
            }

            if (!playerOnDeck)
            {
                if (!ship.IsChained() || !isMarksman || ship.BridgeSide == 0)
                {
                    ai.StopMoving();
                    reached = true;
                    return true;
                }
            }

            Vector3 myWorld = ai.transform.position;
            Vector3 localMe = ship.WorldToDesignLocal(myWorld);
            Vector3 localGoal = ship.WorldToDesignLocal(targetWorldPos);
            int myZone = ClassifyDeckZone(localMe);
            int goalZone = ClassifyDeckZone(localGoal);
            Vector3 dxz = targetWorldPos - myWorld;
            dxz.y = 0f;
            float flatDist = dxz.magnitude;
            CompanionNativeL2Animator compAnim = ai.GetComponent<CompanionNativeL2Animator>();
            float effStop = (compAnim != null && compAnim.ModelId == L2CompanionModelId.DollBlader)
                ? Mathf.Min(stopDist, 1.25f)
                : (isMarksman ? Mathf.Min(stopDist, 1.85f) : stopDist);
            float thresh = Mathf.Max(effStop, run ? 1.15f : 0.55f);
            if (playerOnDeck && myZone == goalZone && flatDist <= thresh &&
                Mathf.Abs(targetWorldPos.y - myWorld.y) < 2.25f &&
                !ship.IsLineBlockedByShipStructure(myWorld + Vector3.up * 1.15f, targetWorldPos + Vector3.up * 1.05f))
            {
                ai.StopMoving();
                reached = true;
                return true;
            }

            if (!ship.IsPointInsideOnboardVolume(targetWorldPos))
            {
                if (ship.IsChained() && isMarksman && ship.BridgeSide != 0)
                {
                    int myMarksZone = ClassifyDeckZone(localMe);
                    float railX = (float)ship.BridgeSide * ((myMarksZone == ZoneForecastle) ? 7.80f : 9.10f);
                    float railY = (myMarksZone == ZoneForecastle) ? NaglfarGalleonBuilder.ForecastleY : NaglfarGalleonBuilder.QuarterDeckY;
                    float railZ = (myMarksZone == ZoneForecastle)
                        ? Mathf.Clamp(localMe.z, 22.4f, 29.0f)
                        : Mathf.Clamp(localMe.z, -25.2f, -16.4f);
                    localGoal = new Vector3(railX, railY, railZ);
                }
                else if (boss != null)
                {
                    // Move Immortal Zaken cleanly to the facing gunwale rail to punish swimmers / boat kiters from above
                    float railSide = (localGoal.x >= 0f) ? 8.90f : -8.90f;
                    localGoal = new Vector3(railSide, NaglfarGalleonBuilder.MainDeckY, Mathf.Clamp(localGoal.z, -12.0f, 18.4f));
                    Vector3 railDelta = localGoal - localMe;
                    railDelta.y = 0f;
                    if (ClassifyDeckZone(localMe) == ZoneMainWaist && railDelta.sqrMagnitude <= 1.15f * 1.15f)
                    {
                        ai.StopMoving();
                        reached = true;
                        return true;
                    }
                }
                else if (playerOnDeck || (crewComp != null && crewComp.IsStrictNaglfarDefender))
                {
                    localGoal = new Vector3(Mathf.Clamp(localGoal.x, -9.2f, 9.2f), NaglfarGalleonBuilder.MainDeckY, Mathf.Clamp(localGoal.z, -12.8f, 18.4f));
                }
                else
                {
                    ai.StopMoving();
                    reached = true;
                    return true;
                }
            }

            myZone = ClassifyDeckZone(localMe);
            goalZone = ClassifyDeckZone(localGoal);
            Vector3 localSteer = ComputeNextLocalWaypoint(localMe, myZone, localGoal, goalZone);

            Vector3 worldSteer = ship.DesignLocalToWorld(localSteer);
            Vector3 moveDir = worldSteer - myWorld;
            moveDir.y = 0f;
            if (moveDir.sqrMagnitude < 0.04f)
            {
                ai.StopMoving();
                reached = true;
                return true;
            }

            moveDir.Normalize();
            ai.MoveTowards(moveDir, run);
            reached = false;
            return true;
        }

        private static Vector3 ComputeNextLocalWaypoint(Vector3 me, int myZone, Vector3 goal, int goalZone)
        {
            if (myZone == goalZone)
            {
                // Bypass Mainmast (Z=2.0), Anchor Windlass (Z=8.70) & Cargo Grate (Z=14.3)
                if (myZone == ZoneMainWaist && Mathf.Abs(me.x) < 2.8f && Mathf.Abs(goal.x) < 2.8f && (me.z - 8.7f) * (goal.z - 8.7f) < 0f)
                {
                    float side = (me.x >= 0f) ? 4.20f : -4.20f;
                    return new Vector3(side, NaglfarGalleonBuilder.MainDeckY, Mathf.Lerp(me.z, goal.z, 0.5f));
                }
                if (myZone == ZoneMainWaist && Mathf.Abs(me.x) < 1.6f && Mathf.Abs(goal.x) < 1.6f && (me.z - 2.0f) * (goal.z - 2.0f) < 0f)
                {
                    float side = (me.x >= 0f) ? 3.20f : -3.20f;
                    return new Vector3(side, NaglfarGalleonBuilder.MainDeckY, Mathf.Lerp(me.z, goal.z, 0.5f));
                }
                if (myZone == ZoneForecastle)
                {
                    goal.z = Mathf.Min(goal.z, 37.2f);
                    float maxBowX = (goal.z > 23.0f) ? Mathf.Max(1.1f, 7.6f - (goal.z - 23.0f) * 0.44f) : 7.6f;
                    goal.x = Mathf.Clamp(goal.x, -maxBowX, maxBowX);
                    // Bypass Foremast (Z=24.4) & Fife Rail (Z=25.55)
                    if (Mathf.Abs(me.x) < 2.0f && Mathf.Abs(goal.x) < 2.0f && (me.z - 25.0f) * (goal.z - 25.0f) < 0f)
                    {
                        return new Vector3((me.x >= 0f) ? 3.60f : -3.60f, NaglfarGalleonBuilder.ForecastleY, 25.0f);
                    }
                }
                if (myZone == ZoneQuarterdeck)
                {
                    // Bypass Helm (Z=-17.25) & Mizzen Mast (Z=-23.4)
                    if (Mathf.Abs(me.x) < 2.0f && Mathf.Abs(goal.x) < 2.0f && (me.z - (-20.4f)) * (goal.z - (-20.4f)) < 0f)
                    {
                        return new Vector3((me.x >= 0f) ? 3.80f : -3.80f, NaglfarGalleonBuilder.QuarterDeckY, -20.4f);
                    }
                }
                if (myZone == ZoneCabin)
                {
                    // Stay safely on cabin floor away from desk/shelves & breached starboard stern cliff
                    goal.x = Mathf.Clamp(goal.x, -4.60f, 5.20f);
                    float minCabZ = (goal.x > 1.6f) ? -29.0f : -33.2f;
                    goal.z = Mathf.Clamp(goal.z, minCabZ, -17.8f);
                    if (me.z > -18.8f && Mathf.Abs(me.x) > 1.6f && (me.x * goal.x) < 0f)
                    {
                        return new Vector3(0f, NaglfarGalleonBuilder.CabinFloorY, -19.2f);
                    }
                }
                if (myZone == ZoneHold)
                {
                    // Stay strictly inside clear narrower Lower Hold central hall (X=-2.65..+2.65, Z=-13.4..+18.8)
                    goal.x = Mathf.Clamp(goal.x, -2.65f, 2.65f);
                    goal.z = Mathf.Clamp(goal.z, -13.40f, 18.80f);
                    if (Mathf.Abs(me.x) < 1.3f && Mathf.Abs(goal.x) < 1.3f && (me.z - 2.0f) * (goal.z - 2.0f) < 0f)
                    {
                        return new Vector3((me.x >= 0f) ? 2.15f : -2.15f, NaglfarGalleonBuilder.HoldFloorY, 2.0f);
                    }
                    if (Mathf.Abs(me.x) < 1.3f && Mathf.Abs(goal.x) < 1.3f && (me.z - 14.3f) * (goal.z - 14.3f) < 0f)
                    {
                        return new Vector3((me.x >= 0f) ? 2.15f : -2.15f, NaglfarGalleonBuilder.HoldFloorY, 14.3f);
                    }
                }
                if (myZone == ZoneMainWaist)
                {
                    // Bypass open Hold stairwell coaming (X=-1.34..+1.34, Z=-10.16..-2.30) when walking horizontally across Main Deck
                    if (Mathf.Abs(me.x) < 1.75f && Mathf.Abs(goal.x) < 1.75f &&
                        me.z < -2.00f && goal.z < -2.00f && ((me.z + 6.20f) * (goal.z + 6.20f) < 0f))
                    {
                        return new Vector3((me.x >= 0f) ? 2.75f : -2.75f, NaglfarGalleonBuilder.MainDeckY, -6.20f);
                    }
                }
                return goal;
            }

            if (myZone == ZoneHold)
            {
                // Climb out via central Hold Companionway Staircase (Z=-10.00 Hold -> Z=-2.30 MainDeck)
                if (me.z > -9.60f && Mathf.Abs(me.x) > 1.25f)
                    return new Vector3((me.x >= 0f) ? 2.25f : -2.25f, NaglfarGalleonBuilder.HoldFloorY, -10.80f);
                if (Mathf.Abs(me.x) > 0.70f)
                    return new Vector3(0f, NaglfarGalleonBuilder.HoldFloorY, -10.80f);
                return new Vector3(0f, NaglfarGalleonBuilder.MainDeckY, -1.45f);
            }

            if (myZone == ZonePoopDeck)
            {
                float sx = (me.x > 2.4f) ? 5.20f : -5.20f;
                if (me.z < -28.4f && Mathf.Abs(me.x - sx) > 1.2f)
                    return new Vector3(sx, NaglfarGalleonBuilder.PoopDeckY, -28.0f);
                return new Vector3(sx, NaglfarGalleonBuilder.QuarterDeckY, -23.8f);
            }

            if (myZone == ZoneQuarterdeck)
            {
                if (goalZone == ZonePoopDeck)
                {
                    float sx = -5.20f;
                    if (me.z > -24.2f && Mathf.Abs(me.x - sx) > 1.2f)
                        return new Vector3(sx, NaglfarGalleonBuilder.QuarterDeckY, -24.2f);
                    return new Vector3(sx, NaglfarGalleonBuilder.PoopDeckY, -28.6f);
                }
                else
                {
                    float sx = (me.x >= 0f) ? 6.80f : -6.80f;
                    if (me.z < -15.4f && Mathf.Abs(me.x - sx) > 1.3f)
                        return new Vector3(sx, NaglfarGalleonBuilder.QuarterDeckY, -15.0f);
                    return new Vector3(sx, NaglfarGalleonBuilder.MainDeckY, -9.6f);
                }
            }

            if (myZone == ZoneForecastle)
            {
                float sx = (me.x >= 0f) ? 6.00f : -6.00f;
                if (me.z > 21.4f && Mathf.Abs(me.x - sx) > 1.3f)
                    return new Vector3(sx, NaglfarGalleonBuilder.ForecastleY, 21.0f);
                return new Vector3(sx, NaglfarGalleonBuilder.MainDeckY, 16.8f);
            }

            if (myZone == ZoneCabin)
            {
                if (Mathf.Abs(me.x) > 1.8f && me.z > -18.8f)
                    return new Vector3((me.x >= 0f) ? 2.1f : -2.1f, NaglfarGalleonBuilder.CabinFloorY, -19.2f);
                if (Mathf.Abs(me.x) > 0.6f)
                    return new Vector3(0f, NaglfarGalleonBuilder.CabinFloorY, -18.8f);
                return new Vector3(0f, NaglfarGalleonBuilder.MainDeckY, -14.2f);
            }

            if (goalZone == ZoneForecastle)
            {
                float sx = (me.x >= 0f) ? 6.00f : -6.00f;
                if (me.z < 17.2f && Mathf.Abs(me.x - sx) > 1.3f)
                    return new Vector3(sx, NaglfarGalleonBuilder.MainDeckY, 17.0f);
                return new Vector3(sx, NaglfarGalleonBuilder.ForecastleY, 21.6f);
            }

            if (goalZone == ZoneCabin)
            {
                if (me.z < -14.8f && Mathf.Abs(me.x) > 0.8f)
                    return new Vector3((me.x >= 0f) ? 2.1f : -2.1f, NaglfarGalleonBuilder.MainDeckY, -13.8f);
                if (Mathf.Abs(me.x) > 0.6f)
                    return new Vector3(0f, NaglfarGalleonBuilder.MainDeckY, -14.0f);
                return new Vector3(0f, NaglfarGalleonBuilder.CabinFloorY, -18.8f);
            }

            if (goalZone == ZoneHold)
            {
                if (me.z < -2.0f && Mathf.Abs(me.x) > 1.6f)
                    return new Vector3((me.x >= 0f) ? 2.75f : -2.75f, NaglfarGalleonBuilder.MainDeckY, -1.45f);
                if (Mathf.Abs(me.x) > 0.70f)
                    return new Vector3(0f, NaglfarGalleonBuilder.MainDeckY, -1.45f);
                return new Vector3(0f, NaglfarGalleonBuilder.HoldFloorY, -10.80f);
            }

            float qx = (me.x >= 0f) ? 6.80f : -6.80f;
            if (me.z > -10.0f && Mathf.Abs(me.x - qx) > 1.3f)
                return new Vector3(qx, NaglfarGalleonBuilder.MainDeckY, -9.8f);
            return new Vector3(qx, NaglfarGalleonBuilder.QuarterDeckY, -15.6f);
        }
    }

    [HarmonyPatch(typeof(BaseAI), "MoveTo")]
    public static class Patch_BaseAI_MoveTo_NaglfarDeckRouter
    {
        public static bool Prefix(BaseAI __instance, Vector3 point, float dist, bool run, ref bool __result)
        {
            if (__instance == null) return true;
            if (__instance.GetComponent<NaglfarCrewMember>() == null &&
                __instance.GetComponent<AdmiralMorgrimBossController>() == null)
            {
                return true;
            }

            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship == null) return true;

            bool reached;
            if (SalazarWaterAndBoardingSystem.TrySteerSalazarOrPlayerBoat(ship, __instance, point, dist, run, out reached))
            {
                __result = reached;
                return false;
            }
            if (NaglfarDeckNavigator.TrySteerOnShip(ship, __instance, point, dist, run, out reached))
            {
                __result = reached;
                return false;
            }
            return true;
        }
    }

    public static class NaglfarCrewSystem
    {
        public const string PrefabRaider = "Naglfar_Raider";
        public const string PrefabMarksman = "Naglfar_Marksman";
        public const string PrefabBoatswain = "Naglfar_Boatswain";
        public const string PrefabCannoneer = "Naglfar_Cannoneer";

        // Full authentic Lineage 2 companion roster active (Captain, Doll Blader, Pirate Zombie, Vale Master)
        public const bool OnlyZakenAndBoatswainMode = false;

        public static bool IsSlotDisabledByRosterReduction(NaglfarCrewMember cm)
        {
            if (cm == null || cm.IsPenaltyBarrelSpawn) return false;
            if (cm.IsStrictNaglfarDefender) return cm.SlotIndex >= 2;
            if (cm.BoarderSide != 0) return cm.SlotIndex >= 1;
            if (cm.Role == NaglfarCrewRole.Cannoneer) return (cm.SlotIndex == 1 || cm.SlotIndex == 3 || cm.SlotIndex >= 4);
            if (cm.Role == NaglfarCrewRole.Raider) return cm.SlotIndex >= 2;
            if (cm.Role == NaglfarCrewRole.Marksman) return cm.SlotIndex >= 2;
            if (cm.Role == NaglfarCrewRole.Boatswain) return cm.SlotIndex >= 1;
            return false;
        }

        private static bool s_prefabsRegistered;
        private static float s_shroudMsgCooldown;

        public static void Init()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;
        }

        public static void Shutdown()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            s_prefabsRegistered = false;
        }

        private static void OnVanillaPrefabsAvailable()
        {
            if (s_prefabsRegistered || !PiratesModule.IsActive) return;
            try
            {
                CorsairWeaponAndCostumeBuilder.EnsureWeaponsRegistered();

                RegisterCrewPrefab(PrefabRaider, "Skeleton", NaglfarCrewRole.Raider, "$pir_crew_raider", 1.0f, "skeleton_sword");
                RegisterCrewPrefab(PrefabMarksman, "Skeleton", NaglfarCrewRole.Marksman, "$pir_crew_marksman", 1.0f, "skeleton_sword");
                RegisterCrewPrefab(PrefabBoatswain, "Skeleton", NaglfarCrewRole.Boatswain, "$pir_crew_boatswain", 1.0f, "skeleton_sword");
                RegisterCrewPrefab(PrefabCannoneer, "Skeleton", NaglfarCrewRole.Cannoneer, "$pir_crew_cannoneer", 1.0f, "skeleton_sword");
                s_prefabsRegistered = true;
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("Failed registering Zaken's Ship crew prefabs: " + ex);
            }
        }

        private static void RegisterCrewPrefab(
            string prefabName,
            string donorName,
            NaglfarCrewRole role,
            string locName,
            float scale,
            string defaultWeaponPrefabName)
        {
            if (PrefabManager.Instance.GetPrefab(prefabName) != null) return;
            GameObject donor = PrefabManager.Instance.GetPrefab(donorName);
            if (donor == null) donor = PrefabManager.Instance.GetPrefab("Draugr");
            if (donor == null) donor = PrefabManager.Instance.GetPrefab("Skeleton");
            if (donor == null) return;

            GameObject go = PrefabManager.Instance.CreateClonedPrefab(prefabName, donor);
            if (go == null) return;
            go.transform.localScale = Vector3.one * scale;

            if (role == NaglfarCrewRole.Boatswain)
            {
                CapsuleCollider cap = go.GetComponent<CapsuleCollider>();
                if (cap != null)
                {
                    cap.height = 1.42f;
                    cap.radius = 0.36f;
                    cap.center = new Vector3(0f, 0.71f, 0f);
                }
            }

            CharacterDrop[] drops = go.GetComponents<CharacterDrop>();
            for (int i = 0; i < drops.Length; i++) UnityEngine.Object.DestroyImmediate(drops[i]);

            Humanoid hum = go.GetComponent<Humanoid>();
            if (hum != null)
            {
                hum.m_name = locName;
                hum.m_faction = Character.Faction.Undead;
                hum.m_boss = false;
                hum.m_tolerateWater = true;
                hum.m_canSwim = false;
                hum.m_swimDepth = 999f;
                hum.m_speed = (role == NaglfarCrewRole.Boatswain) ? 3.2f : 3.7f;
                hum.m_runSpeed = (role == NaglfarCrewRole.Boatswain) ? 4.8f : 5.7f;

                hum.m_randomWeapon = new GameObject[0];
                hum.m_randomShield = new GameObject[0];
                hum.m_randomArmor = new GameObject[0];
                hum.m_randomSets = new Humanoid.ItemSet[0];

                if (!string.IsNullOrEmpty(defaultWeaponPrefabName))
                {
                    GameObject wpn = PrefabManager.Instance.GetPrefab(defaultWeaponPrefabName);
                    if (wpn == null) wpn = PrefabManager.Instance.GetPrefab("skeleton_sword");
                    hum.m_defaultItems = (wpn != null) ? new GameObject[] { wpn } : new GameObject[0];
                }
                else
                {
                    // Drowned Harpooner fires exclusively via CorsairCombatActor naval harpoon crossbow!
                    hum.m_defaultItems = new GameObject[0];
                }
                CorsairWeaponAndCostumeBuilder.StripVanillaRagdollDeathEffects(hum);
            }

            MonsterAI ai = go.GetComponent<MonsterAI>();
            if (ai != null)
            {
                ai.m_attackPlayerObjects = false;
                ai.m_afraidOfFire = false;
                ai.m_viewRange = 120f;
                ai.m_hearRange = 95f;
                ai.m_alertRange = 95f;
                ai.m_fleeIfLowHealth = 0f;
                ai.m_minAttackInterval = (role == NaglfarCrewRole.Boatswain) ? 0.95f : 0.75f;
            }

            ZNetView znv = go.GetComponent<ZNetView>();
            if (znv != null) znv.m_persistent = true;

            ZakenOriginalL2Audio.StripVanillaBossAudio(go);

            NaglfarCrewMember cm = go.AddComponent<NaglfarCrewMember>();
            cm.Role = role;
            if (go.GetComponent<SalazarWaterRunner>() == null) go.AddComponent<SalazarWaterRunner>();
            if (go.GetComponent<CorsairCombatActor>() == null) go.AddComponent<CorsairCombatActor>();

            PrefabManager.Instance.AddPrefab(go);
            PiratesModule.LogInfo("Registered Zaken's Ship crew prefab (" + role + ").");
        }

        public static ZDOID SpawnCrewMember(NaglfarShipController ship, NaglfarCrewRole role, Vector3 pos, int tier, int epochId, int slotIndex)
        {
            return SpawnCrewMemberInternal(ship, role, pos, ship.transform.rotation, tier, epochId, slotIndex, 0, false);
        }

        public static ZDOID SpawnEdgeBoarder(NaglfarShipController ship, int boarderSide, Vector3 pos, int tier, int epochId, int slotIndex)
        {
            Vector3 outward = ship.transform.right * (float)(boarderSide >= 0 ? 1 : -1);
            outward.y = 0f;
            Quaternion rot = outward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(outward.normalized, Vector3.up) : ship.transform.rotation;
            return SpawnCrewMemberInternal(ship, NaglfarCrewRole.Raider, pos, rot, tier, epochId, slotIndex, boarderSide >= 0 ? 1 : -1, false);
        }

        public static ZDOID SpawnCannoneer(NaglfarShipController ship, int cannonSlot03, Vector3 pos, int tier, int epochId)
        {
            Vector3 look = ship.GetCannoneerLookWorldDir(cannonSlot03, pos);
            Quaternion rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look, Vector3.up) : ship.transform.rotation;
            return SpawnCrewMemberInternal(ship, NaglfarCrewRole.Cannoneer, pos, rot, tier, epochId, cannonSlot03, 0, false);
        }

        public static ZDOID SpawnSummonedShieldBoatswain(NaglfarShipController ship, Vector3 pos, int tier, int epochId, int summonSlot)
        {
            Quaternion rot = (ship != null) ? ship.transform.rotation : Quaternion.identity;
            NativeValheimWaterVfx.SpawnCannonballWaterSplash(pos);
            NaglfarAtmosphereAndAudio.PlayNearbyGeyserBurst(pos);
            return SpawnCrewMemberInternal(ship, NaglfarCrewRole.Boatswain, pos, rot, tier, epochId, summonSlot, 0, true, false);
        }

        public static ZDOID SpawnPenaltyOneStarBoatswain(NaglfarShipController ship, Vector3 pos, int tier, int epochId, int slot)
        {
            Quaternion rot = (ship != null) ? ship.transform.rotation : Quaternion.identity;
            CorsairCombatActor.SpawnShadowBatsAndMistBurst(pos + Vector3.up * 1.0f);
            return SpawnCrewMemberInternal(ship, NaglfarCrewRole.Boatswain, pos, rot, tier, epochId, slot, 0, false, true, false);
        }

        public static ZDOID SpawnPenaltyOneStarValeMaster(NaglfarShipController ship, Vector3 pos, int tier, int epochId, int slot)
        {
            Quaternion rot = (ship != null) ? ship.transform.rotation : Quaternion.identity;
            CorsairCombatActor.SpawnShadowBatsAndMistBurst(pos + Vector3.up * 1.1f);
            return SpawnCrewMemberInternal(ship, NaglfarCrewRole.Marksman, pos, rot, tier, epochId, slot, 0, false, true, true);
        }

        private static ZDOID SpawnCrewMemberInternal(
            NaglfarShipController ship,
            NaglfarCrewRole role,
            Vector3 pos,
            Quaternion rot,
            int tier,
            int epochId,
            int slotIndex,
            int boarderSide,
            bool strictNaglfarDefender,
            bool penaltyBarrelSpawn = false,
            bool valeVariantA = false)
        {
            if (OnlyZakenAndBoatswainMode && role != NaglfarCrewRole.Boatswain)
            {
                return ZDOID.None;
            }
            if (ZNetScene.instance == null) return ZDOID.None;
            string pName = PrefabRaider;
            if (role == NaglfarCrewRole.Marksman) pName = PrefabMarksman;
            else if (role == NaglfarCrewRole.Boatswain) pName = PrefabBoatswain;
            else if (role == NaglfarCrewRole.Cannoneer) pName = PrefabCannoneer;

            GameObject prefab = ZNetScene.instance.GetPrefab(pName);
            if (prefab == null) return ZDOID.None;

            GameObject go = UnityEngine.Object.Instantiate(prefab, pos, rot);
            ZNetView nv = go.GetComponent<ZNetView>();
            NaglfarCrewMember cm = go.GetComponent<NaglfarCrewMember>();
            Character ch = go.GetComponent<Character>();
            MonsterAI ai = go.GetComponent<MonsterAI>();
            if (cm != null)
            {
                cm.Role = role;
                cm.SlotIndex = slotIndex;
                cm.BoarderSide = boarderSide;
                cm.AssignedBoatId = ZDOID.None;
                cm.IsStrictNaglfarDefender = strictNaglfarDefender;
                cm.IsPenaltyBarrelSpawn = penaltyBarrelSpawn;
                cm.IsValeMasterVariantA = valeVariantA || penaltyBarrelSpawn;
                cm.Tier = tier;
                cm.EpochId = epochId;
            }
            if (penaltyBarrelSpawn)
            {
                if (ch != null) ch.SetLevel(2);
                if (cm != null) cm.ApplyTierScaling(tier, true);
                if (ai != null)
                {
                    ai.Alert();
                    ai.SetHuntPlayer(true);
                }
            }
            if (strictNaglfarDefender && ai != null)
            {
                ai.Alert();
                ai.SetHuntPlayer(true);
            }
            if (nv != null && nv.IsValid())
            {
                ZDO z = nv.GetZDO();
                z.Set("pir_role", (int)role);
                z.Set("pir_slot", slotIndex);
                z.Set("pir_bside", boarderSide);
                z.Set("pir_pboat", ZDOID.None);
                z.Set("pir_strict", strictNaglfarDefender ? 1 : 0);
                z.Set("pir_pen", penaltyBarrelSpawn ? 1 : 0);
                z.Set("pir_vma", (valeVariantA || penaltyBarrelSpawn) ? 1 : 0);
                if (penaltyBarrelSpawn) z.Set(ZDOVars.s_level, 2);
                z.Set(NaglfarWorldDirector.ZdoKeyTier, tier);
                z.Set(NaglfarWorldDirector.ZdoKeyEpoch, epochId);
                return z.m_uid;
            }
            return ZDOID.None;
        }

        public static bool ApplyCursedShroudIfNeeded(Character target, HitData hit)
        {
            if (target == null || hit == null) return false;
            NaglfarCrewMember cm = target.GetComponent<NaglfarCrewMember>();
            AdmiralMorgrimBossController boss = target.GetComponent<AdmiralMorgrimBossController>();
            if (cm == null && boss == null) return false;

            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship == null) return false;

            if (ship.IsChained()) return false;

            Character attacker = hit.GetAttacker();
            if (attacker == null) return false;
            if (ship.IsPointInsideOnboardVolume(attacker.transform.position)) return false;

            float distToShip = Vector3.Distance(attacker.transform.position, ship.transform.position);
            bool onLand = (attacker.transform.position.y > 31.8f && attacker.GetStandingOnShip() == null);

            if (distToShip > 48f || onLand)
            {
                hit.ApplyModifier(0.08f);
                if (attacker is Player && Time.time >= s_shroudMsgCooldown)
                {
                    s_shroudMsgCooldown = Time.time + 3.5f;
                    ((Player)attacker).Message(MessageHud.MessageType.TopLeft, PiratesLocalization.Loc("$pir_msg_shroud_block"));
                }
                return true;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(WearNTear), "Damage")]
    public static class Patch_WearNTear_Damage_NaglfarNoBoatDmg
    {
        public static bool Prefix(WearNTear __instance, HitData hit)
        {
            if (hit == null) return true;
            if (hit.HaveAttacker())
            {
                Character atk = hit.GetAttacker();
                if (atk != null && (atk.GetComponent<NaglfarCrewMember>() != null || atk.GetComponent<AdmiralMorgrimBossController>() != null))
                {
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Character), "OnDeath")]
    public static class Patch_Character_OnDeath_CorsairAbyssalDissolve
    {
        public static void Prefix(Character __instance)
        {
            if (__instance == null) return;
            if (__instance.GetComponent<NaglfarCrewMember>() == null &&
                __instance.GetComponent<AdmiralMorgrimBossController>() == null)
            {
                return;
            }
            CorsairWeaponAndCostumeBuilder.StripVanillaRagdollDeathEffects(__instance);
            if (__instance.GetComponent<AdmiralMorgrimBossController>() != null)
            {
                ZakenOriginalL2Audio.NotifyZakenDefeated(__instance.transform.position);
            }
            else
            {
                NaglfarCrewMember cmDeath = __instance.GetComponent<NaglfarCrewMember>();
                if (cmDeath != null)
                {
                    ZakenOriginalL2Audio.PlayCompanionDeath(cmDeath.ResolveCompanionModelId(), __instance.transform.position);
                }
            }
            CorsairProjectileAndVfxPool.SpawnPowderSmokeBurst(__instance.GetCenterPoint(), Vector3.up, 1.35f);
            NativeValheimWaterVfx.SpawnCannonballWaterSplash(__instance.transform.position);
        }
    }

    /// <summary>
    /// Central damage pipeline for Naglfar Corsairs & Admiral Morgrim:
    /// 1. 25% HP Morgrim Soul-Shield complete invulnerability while any of the 3 Summoned Boatswains live (+ threshold clamp so big crits never skip 25%!).
    /// 2. Boatswain & Phase-1 Morgrim Parry Stance: front normal melee hits -> sparks + clang + 0.7s player stagger + instant Riposte;
    ///    heavy secondary attacks or backstabs shatter the parry stance; arrows ricochet harmlessly!
    /// 3. Outgoing damage scaling & zero overboard knockback.
    /// 4. Every unblocked hit dealt by Admiral Morgrim inflicts 1 random PathOfTheFallen Combat Injury debuff!
    /// </summary>
    [HarmonyPatch(typeof(Character), "RPC_Damage")]
    public static class Patch_Character_RPC_Damage_Naglfar
    {
        private static readonly FieldInfo s_secondaryAttackField = AccessTools.Field(typeof(Humanoid), "m_currentAttackIsSecondary");
        private static float s_shieldNoticeCooldown;

        private static bool IsHeavyGuardBreakerAttack(Character attacker, HitData hit)
        {
            if (hit != null && hit.m_staggerMultiplier >= 1.90f) return true;
            Humanoid hum = attacker as Humanoid;
            if (hum != null && s_secondaryAttackField != null)
            {
                bool isSec = (bool)s_secondaryAttackField.GetValue(hum);
                if (isSec) return true;
            }
            return false;
        }

        public static bool Prefix(Character __instance, HitData hit, out float __state)
        {
            __state = (__instance != null) ? __instance.GetHealth() : 0f;
            if (__instance == null || hit == null) return true;

            AdmiralMorgrimBossController targetBoss = __instance.GetComponent<AdmiralMorgrimBossController>();

            // 0. Forced early aggro if a player hits dormant Immortal Zaken while crew mobs are still alive
            if (targetBoss != null && !targetBoss.IsEngaged)
            {
                Character rawAtk = hit.GetAttacker();
                bool friendlyPirate = (rawAtk != null &&
                    (rawAtk.GetComponent<NaglfarCrewMember>() != null ||
                     rawAtk.GetComponent<AdmiralMorgrimBossController>() != null));
                if (friendlyPirate)
                {
                    return false;
                }
                if (hit.GetTotalDamage() > 0.01f)
                {
                    targetBoss.EngageBossAuthoritative(true, rawAtk);
                }
            }

            // 1. Morgrim 25% HP Invulnerability Soul-Shield while any of the 3 Summoned Boatswains live!
            if (targetBoss != null && targetBoss.IsSoulShieldInvulnerable)
            {
                CorsairProjectileAndVfxPool.SpawnSparkBurst(hit.m_point.sqrMagnitude > 0.1f ? hit.m_point : __instance.GetCenterPoint(), 1.25f);
                ZakenOriginalL2Audio.PlayZakenShieldBlock(__instance.transform.position, false);
                Character atk = hit.GetAttacker();
                if (atk is Player && Time.time >= s_shieldNoticeCooldown)
                {
                    s_shieldNoticeCooldown = Time.time + 2.5f;
                    ((Player)atk).Message(MessageHud.MessageType.TopLeft, PiratesLocalization.Loc("$pir_msg_shield_boatswains"));
                }
                return false;
            }

            // 2. Boatswain & Phase-1 Morgrim 1.5s Parry Stance!
            CorsairCombatActor defenderActor = __instance.GetComponent<CorsairCombatActor>();
            if (defenderActor != null && defenderActor.IsInParryStance)
            {
                Character attacker = hit.GetAttacker();
                Vector3 defPos = __instance.transform.position;
                if (attacker == null)
                {
                    CorsairProjectileAndVfxPool.SpawnSparkBurst(defPos + Vector3.up * 1.3f, 0.9f);
                    if (targetBoss != null) ZakenOriginalL2Audio.PlayZakenParryDeflect(defPos);
                    else NaglfarAtmosphereAndAudio.PlayNearbyParryClang(defPos);
                    return false;
                }

                Vector3 toAtk = attacker.transform.position - defPos;
                toAtk.y = 0f;
                float flatDist = toAtk.magnitude;
                Vector3 toAtkDir = (flatDist > 0.02f) ? (toAtk / flatDist) : __instance.transform.forward;

                // Ranged projectile (> 3.4m): deflected cleanly off the blade with sparks & ricochet clang!
                if (flatDist > 3.45f)
                {
                    CorsairProjectileAndVfxPool.SpawnSparkBurst(defPos + Vector3.up * 1.35f + toAtkDir * 0.45f, 0.95f);
                    if (targetBoss != null) ZakenOriginalL2Audio.PlayZakenParryDeflect(defPos);
                    else NaglfarAtmosphereAndAudio.PlayNearbyParryClang(defPos);
                    return false;
                }

                // Backstab (behind defender) OR Heavy Middle-Click Secondary Attack -> SHATTERS PARRY STANCE!
                bool fromBehind = (Vector3.Dot(__instance.transform.forward, toAtkDir) < -0.15f);
                if (fromBehind || IsHeavyGuardBreakerAttack(attacker, hit))
                {
                    defenderActor.BreakParryStance();
                }
                else
                {
                    // Front normal melee strike into Parry Stance -> SPARKS + 0.7s STAGGER + INSTANT RIPOSTE!
                    CorsairProjectileAndVfxPool.SpawnSparkBurst(defPos + Vector3.up * 1.30f + toAtkDir * 0.55f, 1.35f);
                    if (targetBoss != null) ZakenOriginalL2Audio.PlayZakenParryDeflect(defPos);
                    else NaglfarAtmosphereAndAudio.PlayNearbyParryClang(defPos);
                    attacker.Stagger(-toAtkDir);
                    CorsairProjectileAndVfxPool.RegisterParriedQuickStagger(attacker, 0.70f);
                    defenderActor.TriggerParryRiposte(attacker);
                    return false;
                }
            }

            // 3. Cursed Shroud anti-cheese mitigation from land / extreme range
            NaglfarCrewSystem.ApplyCursedShroudIfNeeded(__instance, hit);

            // 3b. Weakened Immortal Zaken (all 4 blue candle-barrels lit) takes +25% incoming damage!
            if (targetBoss != null && !targetBoss.IsSoulShieldInvulnerable)
            {
                NaglfarShipController activeNagBoss = NaglfarWorldDirector.ActiveShip;
                if (activeNagBoss != null && activeNagBoss.IsBossWeakenedByBarrels())
                {
                    hit.ApplyModifier(1.25f);
                }
            }

            // 4. Outgoing damage scaling from Naglfar crew & Immortal Zaken (skip already-scaled custom hits to prevent double multiplication!)
            if (hit.HaveAttacker())
            {
                Character atk = hit.GetAttacker();
                if (atk != null)
                {
                    bool alreadyScaledCustomHit =
                        (hit.m_variant == CorsairProjectileAndVfxPool.PirateNoShakeHitVariant ||
                         hit.m_variant == CorsairProjectileAndVfxPool.ZakenLightHitVariant ||
                         hit.m_variant == CorsairProjectileAndVfxPool.ZakenHeavyGuardCrushVariant);

                    NaglfarCrewMember cm = atk.GetComponent<NaglfarCrewMember>();
                    if (cm != null)
                    {
                        if (!alreadyScaledCustomHit)
                        {
                            NaglfarTierStats st = PiratesConfig.GetTierStats(cm.Tier);
                            float mult = st.CrewDamageScale;
                            if (cm.IsPenaltyBarrelSpawn) mult *= 1.15f;
                            if (PiratesConfig.CrewDamageMultiplier != null) mult *= Mathf.Max(0.25f, PiratesConfig.CrewDamageMultiplier.Value);
                            hit.ApplyModifier(mult);
                        }
                        if (cm.Role == NaglfarCrewRole.Boatswain) hit.m_pushForce = 0f;
                        else hit.m_pushForce *= 0.18f;
                    }
                    else
                    {
                        AdmiralMorgrimBossController bossAtk = atk.GetComponent<AdmiralMorgrimBossController>();
                        if (bossAtk != null)
                        {
                            if (!alreadyScaledCustomHit)
                            {
                                NaglfarTierStats st = PiratesConfig.GetTierStats(bossAtk.Tier);
                                float mult = st.BossDamageScale;
                                if (PiratesConfig.BossDamageMultiplier != null) mult *= Mathf.Max(0.25f, PiratesConfig.BossDamageMultiplier.Value);
                                NaglfarShipController activeNag = NaglfarWorldDirector.ActiveShip;
                                if (activeNag != null && activeNag.IsWithinLitDaylightLantern(bossAtk.transform.position))
                                {
                                    mult *= 0.70f;
                                }
                                hit.ApplyModifier(mult);
                            }
                            hit.m_pushForce = 0f;
                        }
                    }
                }
            }

            return true;
        }

        public static void Postfix(Character __instance, HitData hit, float __state)
        {
            if (__instance == null || __instance.IsDead() || hit == null) return;

            // 1. Original L2 damage cry & leather impact + clamp Morgrim at 25% HP so he ALWAYS triggers his 3-Boatswain Soul-Shield!
            AdmiralMorgrimBossController targetBoss = __instance.GetComponent<AdmiralMorgrimBossController>();
            if (targetBoss != null)
            {
                if ((__state - __instance.GetHealth()) > 0.25f)
                {
                    ZakenOriginalL2Audio.PlayZakenDamaged(__instance.transform.position);
                }
                if (!targetBoss.HasTriggered25PercentShield)
                {
                    float floor25 = Mathf.Max(1f, __instance.GetMaxHealth() * 0.25f);
                    if (__instance.GetHealth() <= floor25 + 0.5f)
                    {
                        targetBoss.NotifyReached25PercentThreshold();
                    }
                }
            }
            else
            {
                NaglfarCrewMember targetCrew = __instance.GetComponent<NaglfarCrewMember>();
                if (targetCrew != null && (__state - __instance.GetHealth()) > 0.25f)
                {
                    ZakenOriginalL2Audio.PlayCompanionDamaged(targetCrew.ResolveCompanionModelId(), __instance.transform.position);
                }
            }

            // 2. Unblocked hits from Immortal Zaken that deal real HP loss roll a 50% chance (25% when weakened by the 4 Blue barrels) for 1 random Combat Injury debuff!
            Player victimPlayer = __instance as Player;
            if (victimPlayer != null && (__state - victimPlayer.GetHealth()) > 0.45f && hit.HaveAttacker())
            {
                Character atk = hit.GetAttacker();
                if (atk != null && atk.GetComponent<AdmiralMorgrimBossController>() != null)
                {
                    PathOfTheFallenDebuffBridge.InflictRandomMorgrimDebuff(victimPlayer);
                }
            }
        }
    }

    internal static class PirateCameraShakeSuppressor
    {
        internal static int SuppressDepth;

        public static bool IsPirateCharacter(Character ch)
        {
            return ch != null &&
                   (ch.GetComponent<NaglfarCrewMember>() != null ||
                    ch.GetComponent<AdmiralMorgrimBossController>() != null);
        }

        public static bool IsPirateHit(HitData hit)
        {
            if (hit == null) return false;
            if (hit.m_variant == GhostCannonSystem.CannonHitVariant ||
                hit.m_variant == CorsairProjectileAndVfxPool.PirateNoShakeHitVariant ||
                hit.m_variant == CorsairProjectileAndVfxPool.ZakenLightHitVariant ||
                hit.m_variant == CorsairProjectileAndVfxPool.ZakenHeavyGuardCrushVariant)
            {
                return true;
            }
            if (hit.HaveAttacker())
            {
                return IsPirateCharacter(hit.GetAttacker());
            }
            return false;
        }

        public static void DisableSpawnedCamShakers(GameObject[] spawned)
        {
            if (spawned == null) return;
            for (int i = 0; i < spawned.Length; i++)
            {
                GameObject go = spawned[i];
                if (go == null) continue;
                CamShaker[] shakers = go.GetComponentsInChildren<CamShaker>(true);
                if (shakers == null) continue;
                for (int j = 0; j < shakers.Length; j++)
                {
                    CamShaker cs = shakers[j];
                    if (cs == null) continue;
                    cs.m_strength = 0f;
                    cs.m_continous = false;
                    cs.CancelInvoke();
                    cs.StopAllCoroutines();
                    cs.enabled = false;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Player), "DoDamageCameraShake")]
    public static class Patch_Player_DoDamageCameraShake_NoPirateShake
    {
        public static bool Prefix(HitData hit)
        {
            if (PiratesModule.IsActive && PirateCameraShakeSuppressor.IsPirateHit(hit))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Character), "RPC_Damage")]
    public static class Patch_Character_RPC_Damage_NoPirateShake
    {
        public static void Prefix(Character __instance, HitData hit, out bool __state)
        {
            __state = false;
            if (PiratesModule.IsActive && (__instance is Player) && PirateCameraShakeSuppressor.IsPirateHit(hit))
            {
                PirateCameraShakeSuppressor.SuppressDepth++;
                __state = true;
            }
        }

        public static Exception Finalizer(Exception __exception, bool __state)
        {
            if (__state && PirateCameraShakeSuppressor.SuppressDepth > 0)
            {
                PirateCameraShakeSuppressor.SuppressDepth--;
            }
            return __exception;
        }
    }

    [HarmonyPatch(typeof(Attack), "OnAttackTrigger")]
    public static class Patch_Attack_OnAttackTrigger_NoPirateShake
    {
        private static readonly FieldInfo s_characterField = AccessTools.Field(typeof(Attack), "m_character");

        public static void Prefix(Attack __instance, out bool __state)
        {
            __state = false;
            if (!PiratesModule.IsActive || __instance == null || s_characterField == null) return;
            Character ch = s_characterField.GetValue(__instance) as Character;
            if (PirateCameraShakeSuppressor.IsPirateCharacter(ch))
            {
                PirateCameraShakeSuppressor.SuppressDepth++;
                __state = true;
            }
        }

        public static Exception Finalizer(Exception __exception, bool __state)
        {
            if (__state && PirateCameraShakeSuppressor.SuppressDepth > 0)
            {
                PirateCameraShakeSuppressor.SuppressDepth--;
            }
            return __exception;
        }
    }

    [HarmonyPatch(typeof(EffectList), "Create")]
    public static class Patch_EffectList_Create_NoPirateShake
    {
        public static void Postfix(GameObject[] __result)
        {
            if (PirateCameraShakeSuppressor.SuppressDepth > 0 && __result != null)
            {
                PirateCameraShakeSuppressor.DisableSpawnedCamShakers(__result);
            }
        }
    }

    /// <summary>
    /// Zaken CANNOT be parried or cleanly blocked: attempting to block/parry any Zaken attack
    /// absorbs only base (non-parry) block power, drains 100% of player stamina, and throws
    /// the player into full Stagger (stun) without staggering Zaken.
    /// </summary>
    [HarmonyPatch(typeof(Humanoid), "BlockAttack")]
    public static class Patch_Humanoid_BlockAttack_ZakenUnparriable
    {
        private static readonly FieldInfo s_staggerDamageField = AccessTools.Field(typeof(Character), "m_staggerDamage");
        private static readonly MethodInfo s_getCurrentBlockerMethod = AccessTools.Method(typeof(Humanoid), "GetCurrentBlocker");
        private static readonly MethodInfo s_clearActionQueueMethod = AccessTools.Method(typeof(Humanoid), "ClearActionQueue");
        private static readonly MethodInfo s_getStaggerTresholdMethod = AccessTools.Method(typeof(Character), "GetStaggerTreshold");

        public static bool Prefix(Humanoid __instance, HitData hit, Character attacker, ref bool __result)
        {
            Player defender = __instance as Player;
            if (defender == null || hit == null) return true;

            bool isZaken = (attacker != null && attacker.GetComponent<AdmiralMorgrimBossController>() != null) ||
                           (hit.m_variant == CorsairProjectileAndVfxPool.ZakenLightHitVariant) ||
                           (hit.m_variant == CorsairProjectileAndVfxPool.ZakenHeavyGuardCrushVariant);
            if (!isZaken) return true;

            // Inside a lit Lantern of Daylight (within 4m), Immortal Zaken's normal rapier strikes can be blocked normally (still never parry-staggered!).
            NaglfarShipController activeShip = NaglfarWorldDirector.ActiveShip;
            bool inSacredLight = (activeShip != null) &&
                                 ((attacker != null)
                                     ? activeShip.IsWithinLitDaylightLantern(attacker.transform.position)
                                     : activeShip.IsBossWeakenedByDaylight());
            bool isLightStrike = (hit.m_variant == CorsairProjectileAndVfxPool.ZakenLightHitVariant);
            if (inSacredLight && isLightStrike)
            {
                ZakenOriginalL2Audio.PlayZakenShieldBlock(defender.GetCenterPoint(), false);
                return true;
            }

            // Only trigger if hit comes from the front blocking hemisphere and player has a blocker
            if (Vector3.Dot(hit.m_dir, defender.transform.forward) > 0f)
            {
                __result = false;
                return false;
            }
            ItemDrop.ItemData blocker = (s_getCurrentBlockerMethod != null)
                ? (ItemDrop.ItemData)s_getCurrentBlockerMethod.Invoke(defender, null)
                : null;
            if (blocker == null)
            {
                __result = false;
                return false;
            }

            // 1. Absorb only raw base block power (ZERO timed-parry bonus!) so guard shatters without instant-killing from full HP
            float skillFactor = defender.GetSkillFactor(Skills.SkillType.Blocking);
            float baseBlockPower = blocker.GetBlockPower(skillFactor);
            HitData.DamageTypes afterBlock = hit.m_damage.Clone();
            afterBlock.ApplyArmor(baseBlockPower);
            float before = hit.GetTotalBlockableDamage();
            float after = afterBlock.GetTotalBlockableDamage();
            float blocked = Mathf.Max(0f, before - after);
            if (blocked > 0f)
            {
                hit.BlockDamage(blocked);
                if (DamageText.instance != null)
                {
                    DamageText.instance.ShowText(DamageText.TextType.Blocked, hit.m_point + Vector3.up * 0.5f, blocked, false);
                }
            }

            // 2. Knock out 100% of player's stamina!
            float curStam = defender.GetStamina();
            if (curStam > 0f)
            {
                defender.UseStamina(curStam + 25f);
            }

            // 3. Fill stagger bar, flash HUD stagger gauge, drop block & throw player into full Stagger (stun)!
            if (s_clearActionQueueMethod != null)
            {
                s_clearActionQueueMethod.Invoke(defender, null);
            }
            if (s_staggerDamageField != null && s_getStaggerTresholdMethod != null)
            {
                float threshold = (float)s_getStaggerTresholdMethod.Invoke(defender, null);
                s_staggerDamageField.SetValue(defender, threshold);
            }
            Vector3 stagDir = hit.m_dir;
            stagDir.y = 0f;
            if (stagDir.sqrMagnitude < 0.001f) stagDir = -defender.transform.forward;
            else stagDir.Normalize();
            defender.Stagger(stagDir);
            if (Hud.instance != null)
            {
                Hud.instance.StaggerBarFlash();
            }

            // 4. Guard-shatter clang & sparks (ZERO stagger on Zaken, ZERO perfect-parry bonus!)
            Vector3 fxPos = (hit.m_point.sqrMagnitude > 0.1f) ? hit.m_point : defender.GetCenterPoint();
            CorsairProjectileAndVfxPool.SpawnSparkBurst(fxPos, 1.55f);
            ZakenOriginalL2Audio.PlayZakenShieldBlock(fxPos, true);

            __result = true;
            return false;
        }
    }
}
