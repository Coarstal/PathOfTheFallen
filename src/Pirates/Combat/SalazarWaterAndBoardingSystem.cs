using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Attached to every Naglfar undead crew member (Raider, Marksman, Boatswain) and Admiral Morgrim:
    /// 1. Suppresses vanilla swimming/sinking so the living ocean surface (Floating.GetLiquidLevel) acts as solid ground (Captain Salazar curse).
    /// 2. Boosts sprint speed across open waves so water-runners overtake swimming players.
    /// 3. Executes live-tracked ballistic parabolic arc leaps between ships and the ocean surface.
    /// 4. Emits zero-GC spectral sea-foam & emerald water ripples under footsteps when sprinting across waves.
    /// </summary>
    public class SalazarWaterRunner : MonoBehaviour
    {
        private static readonly FieldInfo s_bodyField = AccessTools.Field(typeof(Character), "m_body");
        private static readonly FieldInfo s_colliderField = AccessTools.Field(typeof(Character), "m_collider");
        private static readonly FieldInfo s_swimTimerField = AccessTools.Field(typeof(Character), "m_swimTimer");
        private static readonly FieldInfo s_cachedLiquidDepthField = AccessTools.Field(typeof(Character), "m_cashedInLiquidDepth");
        private static readonly FieldInfo s_lastGroundTouchField = AccessTools.Field(typeof(Character), "m_lastGroundTouch");
        private static readonly FieldInfo s_lastGroundNormalField = AccessTools.Field(typeof(Character), "m_lastGroundNormal");
        private static readonly FieldInfo s_lastGroundPointField = AccessTools.Field(typeof(Character), "m_lastGroundPoint");
        private static readonly FieldInfo s_lastGroundBodyField = AccessTools.Field(typeof(Character), "m_lastGroundBody");
        private static readonly FieldInfo s_maxAirAltField = AccessTools.Field(typeof(Character), "m_maxAirAltitude");

        private Character m_char;
        private Humanoid m_humanoid;
        private ZNetView m_nview;
        private Rigidbody m_body;
        private CapsuleCollider m_capsule;
        private NaglfarCrewMember m_crew;
        private AdmiralMorgrimBossController m_boss;
        private Animator m_animator;
        private bool m_checkedJumpParam;
        private bool m_hasJumpTrigger;

        private float m_baseWalkSpeed;
        private float m_baseRunSpeed;
        private bool m_speedsCaptured;

        private bool m_isOnOpenWater;
        private GameObject m_wakeVfxInstance;
        private float m_prevWaveY = 30f;
        private bool m_hasPrevWaveY;
        private float m_rippleTimer;
        private float m_leapCooldown;
        private float m_postLeapFallGuardTimer;
        private float m_waterStuckTimer;
        private bool m_isBoardedOnBoat;
        private float m_boardedBoatGraceTimer;

        // Guided ballistic arc leap state
        private bool m_leapPending;
        private bool m_leapActive;
        private float m_leapDelayTimer;
        private float m_leapElapsed;
        private float m_leapDuration = 0.70f;
        private float m_leapArcLift = 2.35f;
        private Vector3 m_leapStartWorld;
        private Transform m_leapTargetRoot;
        private Vector3 m_leapTargetLocal;
        private Vector3 m_leapFallbackWorld;
        private bool m_leapToOpenWater;
        private bool m_leapCollisionsIgnored;

        public bool IsOnOpenWater
        {
            get { return m_isOnOpenWater && !m_leapActive && !m_leapPending; }
        }

        public bool IsBoardedOnBoat
        {
            get { return m_isBoardedOnBoat && !m_leapActive && !m_leapPending; }
        }

        public bool IsLeapingOrPending
        {
            get { return m_leapActive || m_leapPending; }
        }

        public bool CanStartLeap()
        {
            return !m_leapActive && !m_leapPending && m_leapCooldown <= 0f;
        }

        private void Awake()
        {
            m_char = GetComponent<Character>();
            m_humanoid = GetComponent<Humanoid>();
            m_nview = GetComponent<ZNetView>();
            m_crew = GetComponent<NaglfarCrewMember>();
            m_boss = GetComponent<AdmiralMorgrimBossController>();
            m_body = (m_char != null && s_bodyField != null) ? (Rigidbody)s_bodyField.GetValue(m_char) : GetComponent<Rigidbody>();
            m_capsule = (m_char != null && s_colliderField != null) ? (CapsuleCollider)s_colliderField.GetValue(m_char) : GetComponent<CapsuleCollider>();
            if (m_humanoid != null)
            {
                m_baseWalkSpeed = m_humanoid.m_speed;
                m_baseRunSpeed = m_humanoid.m_runSpeed;
                m_speedsCaptured = true;
            }
        }

        private void OnDestroy()
        {
            RestoreIgnoredLeapCollisions();
            if (m_wakeVfxInstance != null)
            {
                UnityEngine.Object.Destroy(m_wakeVfxInstance);
                m_wakeVfxInstance = null;
            }
        }

        private void SetRunnerWakeActive(bool active, Vector3 waterSurfacePos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (!active)
            {
                if (m_wakeVfxInstance != null && m_wakeVfxInstance.activeSelf)
                {
                    m_wakeVfxInstance.SetActive(false);
                }
                return;
            }
            if (m_wakeVfxInstance == null)
            {
                m_wakeVfxInstance = NativeValheimWaterVfx.CreateContinuousRunnerWake();
            }
            if (m_wakeVfxInstance != null)
            {
                m_wakeVfxInstance.transform.position = waterSurfacePos;
                m_wakeVfxInstance.transform.rotation = transform.rotation;
                if (!m_wakeVfxInstance.activeSelf)
                {
                    m_wakeVfxInstance.SetActive(true);
                }
            }
        }

        public void CancelLeap()
        {
            m_leapPending = false;
            m_leapActive = false;
            m_leapToOpenWater = false;
            RestoreIgnoredLeapCollisions();
        }

        public void BeginArcLeap(Transform targetRoot, Vector3 targetLocalPos, float delaySec, float durationSec, float arcLift)
        {
            BeginArcLeapInternal(targetRoot, targetLocalPos, Vector3.zero, false, delaySec, durationSec, arcLift);
        }

        public void BeginArcLeapToWater(Vector3 targetWaterWorldPos, float delaySec, float durationSec, float arcLift)
        {
            BeginArcLeapInternal(null, Vector3.zero, targetWaterWorldPos, true, delaySec, durationSec, arcLift);
        }

        private void BeginArcLeapInternal(
            Transform targetRoot,
            Vector3 targetLocalPos,
            Vector3 targetWorldPos,
            bool toOpenWater,
            float delaySec,
            float durationSec,
            float arcLift)
        {
            if (m_char == null || m_char.IsDead()) return;
            RestoreIgnoredLeapCollisions();

            m_leapToOpenWater = toOpenWater;
            m_leapTargetRoot = toOpenWater ? null : targetRoot;
            m_leapTargetLocal = targetLocalPos;
            m_leapFallbackWorld = toOpenWater
                ? targetWorldPos
                : ((targetRoot != null) ? targetRoot.TransformPoint(targetLocalPos) : targetLocalPos);
            m_leapDuration = Mathf.Clamp(durationSec, 0.36f, 1.35f);
            m_leapArcLift = Mathf.Clamp(arcLift, 0.85f, 6.20f);
            m_leapElapsed = 0f;
            m_isOnOpenWater = false;
            m_isBoardedOnBoat = false;
            m_boardedBoatGraceTimer = 0f;
            SetRunnerWakeActive(false, Vector3.zero);

            if (delaySec > 0.005f)
            {
                m_leapPending = true;
                m_leapActive = false;
                m_leapDelayTimer = delaySec;
            }
            else
            {
                m_leapPending = false;
                StartLeapImmediate();
            }
        }

        private void StartLeapImmediate()
        {
            if (m_body == null && m_char != null && s_bodyField != null)
            {
                m_body = (Rigidbody)s_bodyField.GetValue(m_char);
            }
            m_leapStartWorld = (m_body != null) ? m_body.position : transform.position;
            if (m_leapToOpenWater)
            {
                float wy = Floating.GetLiquidLevel(m_leapFallbackWorld, 1f, LiquidType.All);
                m_leapFallbackWorld.y = wy - 0.02f;
            }
            else if (m_leapTargetRoot != null)
            {
                m_leapFallbackWorld = m_leapTargetRoot.TransformPoint(m_leapTargetLocal);
            }

            m_leapActive = true;
            m_leapElapsed = 0f;
            m_waterStuckTimer = 0f;

            IgnoreNearbyShipRailCollisionsForLeap();
            TriggerSafeJumpAnim();

            Vector3 dir = m_leapFallbackWorld - m_leapStartWorld;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f && m_char != null)
            {
                m_char.SetLookDir(dir.normalized, 0f);
            }

            float startWaveY = Floating.GetLiquidLevel(m_leapStartWorld, 1f, LiquidType.All);
            if (Mathf.Abs(m_leapStartWorld.y - startWaveY) <= 0.38f)
            {
                SalazarWaterAndBoardingSystem.SpawnWaterRippleBurst(new Vector3(m_leapStartWorld.x, startWaveY, m_leapStartWorld.z), 0.95f);
            }
        }

        private void TriggerSafeJumpAnim()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (!m_checkedJumpParam)
            {
                m_checkedJumpParam = true;
                m_animator = GetComponentInChildren<Animator>();
                if (m_animator != null && m_animator.runtimeAnimatorController != null)
                {
                    AnimatorControllerParameter[] ps = m_animator.parameters;
                    for (int i = 0; i < ps.Length; i++)
                    {
                        if (ps[i].type == AnimatorControllerParameterType.Trigger &&
                            string.Equals(ps[i].name, "jump", StringComparison.Ordinal))
                        {
                            m_hasJumpTrigger = true;
                            break;
                        }
                    }
                }
            }

            if (m_hasJumpTrigger && m_animator != null)
            {
                m_animator.SetTrigger("jump");
            }
        }

        private void IgnoreNearbyShipRailCollisionsForLeap()
        {
            if (m_capsule == null && m_char != null && s_colliderField != null)
            {
                m_capsule = (CapsuleCollider)s_colliderField.GetValue(m_char);
            }
            if (m_capsule != null && m_capsule.enabled)
            {
                // Suppressing the leaping skeleton's capsule throughout the 0.7s guided arc:
                // 1) Prevents mid-air collisions with the player's capsule, Cannoneers, Raiders, masts & gunwales (fixing Photo 1 fall-between-ships!)
                // 2) Eliminates 340+ Physics.IgnoreCollision PhysX broadphase rebuilds per boarding jump (fixing boarding micro-freezes!)
                m_capsule.enabled = false;
                m_leapCollisionsIgnored = true;
            }
        }

        private void RestoreIgnoredLeapCollisions()
        {
            if (!m_leapCollisionsIgnored) return;
            if (m_capsule == null && m_char != null && s_colliderField != null)
            {
                m_capsule = (CapsuleCollider)s_colliderField.GetValue(m_char);
            }
            if (m_capsule != null && !m_capsule.enabled)
            {
                m_capsule.enabled = true;
            }
            m_leapCollisionsIgnored = false;
        }

        private void ApplyWaterRunSpeedBoost(bool onWater)
        {
            if (m_humanoid == null) return;
            if (!m_speedsCaptured)
            {
                m_baseWalkSpeed = m_humanoid.m_speed;
                m_baseRunSpeed = m_humanoid.m_runSpeed;
                m_speedsCaptured = true;
            }
            if (onWater)
            {
                m_humanoid.m_speed = Mathf.Max(m_baseWalkSpeed, 4.4f);
                m_humanoid.m_runSpeed = Mathf.Max(m_baseRunSpeed, 6.6f);
            }
            else
            {
                m_humanoid.m_speed = m_baseWalkSpeed;
                m_humanoid.m_runSpeed = m_baseRunSpeed;
            }
        }

        private void FixedUpdate()
        {
            if (m_char == null || m_char.IsDead())
            {
                if (m_leapCollisionsIgnored) RestoreIgnoredLeapCollisions();
                SetRunnerWakeActive(false, Vector3.zero);
                return;
            }

            if (m_body == null && s_bodyField != null)
            {
                m_body = (Rigidbody)s_bodyField.GetValue(m_char);
            }

            // Always suppress vanilla swimming & water movement drag on ALL machines (owner & clients)
            if (s_swimTimerField != null) s_swimTimerField.SetValue(m_char, 10f);
            if (s_cachedLiquidDepthField != null) s_cachedLiquidDepthField.SetValue(m_char, 0f);

            float dt = Time.fixedDeltaTime;
            if (m_leapCooldown > 0f) m_leapCooldown -= dt;
            if (m_boardedBoatGraceTimer > 0f) m_boardedBoatGraceTimer -= dt;
            if (m_postLeapFallGuardTimer > 0f)
            {
                m_postLeapFallGuardTimer -= dt;
                if (s_maxAirAltField != null) s_maxAirAltField.SetValue(m_char, transform.position.y);
            }

            bool isOwner = (m_nview == null || !m_nview.IsValid() || m_nview.IsOwner());

            // Phase-2 Flying Spirit Morgrim pilots his own high-altitude aerial flight above Naglfar!
            if (m_boss != null && m_boss.IsInWraithPhase)
            {
                m_isOnOpenWater = false;
                SetRunnerWakeActive(false, Vector3.zero);
                if (s_maxAirAltField != null) s_maxAirAltField.SetValue(m_char, transform.position.y);
                return;
            }

            // 3 Summoned Shield-Boatswains at 25% Boss HP stay strictly onboard Naglfar!
            if (m_crew != null && m_crew.IsStrictNaglfarDefender)
            {
                m_isOnOpenWater = false;
                SetRunnerWakeActive(false, Vector3.zero);
                NaglfarShipController activeNag = NaglfarWorldDirector.ActiveShip;
                if (isOwner && activeNag != null && !activeNag.IsSinking() && m_body != null && !m_body.isKinematic)
                {
                    Vector3 lp = activeNag.WorldToDesignLocal(m_body.position);
                    bool clamped = false;
                    if (Mathf.Abs(lp.x) > 9.8f) { lp.x = Mathf.Clamp(lp.x, -9.8f, 9.8f); clamped = true; }
                    if (lp.z < -33.5f || lp.z > 33.0f) { lp.z = Mathf.Clamp(lp.z, -33.5f, 33.0f); clamped = true; }
                    float minSafeY = (lp.z > -15.0f && lp.z < 21.0f && Mathf.Abs(lp.x) <= 6.1f)
                        ? (NaglfarGalleonBuilder.HoldFloorY - 0.15f)
                        : (NaglfarGalleonBuilder.CabinFloorY - 0.1f);
                    if (lp.y < minSafeY) { lp.y = NaglfarGalleonBuilder.MainDeckY + 0.12f; clamped = true; }
                    if (clamped)
                    {
                        Vector3 safePos = activeNag.DesignLocalToWorld(lp);
                        m_body.position = safePos;
                        transform.position = safePos;
                    }
                }
                return;
            }

            // 1. Owner-driven ballistic parabolic arc leap
            if (isOwner && m_leapPending)
            {
                m_leapDelayTimer -= dt;
                if (m_leapDelayTimer <= 0f)
                {
                    m_leapPending = false;
                    StartLeapImmediate();
                }
                else
                {
                    return;
                }
            }

            if (isOwner && m_leapActive)
            {
                TickActiveArcLeap(dt);
                return;
            }

            if (m_body == null || m_body.isKinematic) return;

            // 2. Captain Salazar Ocean Wave-Crest Support
            Vector3 pos = m_body.position;
            float waveY = Floating.GetLiquidLevel(pos, 1f, LiquidType.All);
            float waveVelY = 0f;
            if (m_hasPrevWaveY && dt > 0.0001f)
            {
                waveVelY = Mathf.Clamp((waveY - m_prevWaveY) / dt, -3.5f, 3.5f);
            }
            m_prevWaveY = waveY;
            m_hasPrevWaveY = true;

            NaglfarShipController nag = NaglfarWorldDirector.ActiveShip;
            Ship assignedBoat = (m_crew != null) ? m_crew.GetAssignedBoat() : null;
            if (assignedBoat == null)
            {
                m_isBoardedOnBoat = false;
            }

            Rigidbody lastGroundBody = (s_lastGroundBodyField != null) ? (Rigidbody)s_lastGroundBodyField.GetValue(m_char) : null;
            float lastGroundTouch = (s_lastGroundTouchField != null) ? (float)s_lastGroundTouchField.GetValue(m_char) : 99f;

            bool onAssignedBoatDeck = (assignedBoat != null &&
                                       SalazarWaterAndBoardingSystem.IsCharacterOnBoat(
                                           assignedBoat, lastGroundBody, lastGroundTouch, pos, m_isBoardedOnBoat, m_boardedBoatGraceTimer));
            if (onAssignedBoatDeck)
            {
                m_isBoardedOnBoat = true;
            }
            else if (pos.y <= waveY + 0.14f)
            {
                m_isBoardedOnBoat = false;
            }

            bool onNaglfarDeck = (!onAssignedBoatDeck && nag != null && !nag.IsSinking() && nag.IsPointInsideOnboardVolume(pos));

            if (!onNaglfarDeck && !onAssignedBoatDeck)
            {
                Vector3 vel = m_body.velocity;
                if (pos.y <= waveY + 0.24f && (vel.y <= 0.75f || pos.y < waveY - 0.02f))
                {
                    m_isOnOpenWater = true;
                    ApplyWaterRunSpeedBoost(true);
                    float targetY = waveY - 0.02f;

                    if (isOwner)
                    {
                        pos = SalazarWaterAndBoardingSystem.EnforceWaterHullClearance(nag, assignedBoat, pos);
                        waveY = Floating.GetLiquidLevel(pos, 1f, LiquidType.All);
                        targetY = waveY - 0.02f;

                        pos.y = Mathf.Lerp(pos.y, targetY, 0.75f);
                        if (pos.y < targetY - 0.04f) pos.y = targetY;
                        m_body.position = pos;
                        transform.position = pos;

                        if (vel.y < waveVelY)
                        {
                            vel.y = waveVelY;
                            m_body.velocity = vel;
                        }

                        if (s_lastGroundTouchField != null) s_lastGroundTouchField.SetValue(m_char, 0f);
                        if (s_lastGroundNormalField != null) s_lastGroundNormalField.SetValue(m_char, Vector3.up);
                        if (s_lastGroundPointField != null) s_lastGroundPointField.SetValue(m_char, pos);
                        if (s_lastGroundBodyField != null) s_lastGroundBodyField.SetValue(m_char, null);
                        if (s_maxAirAltField != null) s_maxAirAltField.SetValue(m_char, pos.y);

                        // Extreme emergency unstuck safety ONLY if wedged > 130m away for 25s
                        if (nag != null && !nag.IsSinking())
                        {
                            float distSq = (pos - nag.transform.position).sqrMagnitude;
                            if (distSq > 28900f)
                            {
                                m_waterStuckTimer += dt;
                                if (m_waterStuckTimer >= 8f)
                                {
                                    m_waterStuckTimer = 0f;
                                    RecoverFromExtremeWaterStuck(nag, assignedBoat);
                                }
                            }
                            else
                            {
                                m_waterStuckTimer = 0f;
                            }
                        }
                    }

                    // Subtle native Valheim ankle-level surface wake + light boot droplets while sprinting on waves (NOT cannonball geysers!)
                    Vector3 wakePos = new Vector3(pos.x, waveY + 0.02f, pos.z);
                    SetRunnerWakeActive(true, wakePos);
                    float horizSq = vel.x * vel.x + vel.z * vel.z;
                    if (horizSq > 1.80f)
                    {
                        m_rippleTimer -= dt;
                        if (m_rippleTimer <= 0f)
                        {
                            m_rippleTimer = 0.38f;
                            SalazarWaterAndBoardingSystem.SpawnWaterRippleBurst(wakePos, 0.65f);
                        }
                    }
                }
                else
                {
                    m_isOnOpenWater = false;
                    SetRunnerWakeActive(false, Vector3.zero);
                    ApplyWaterRunSpeedBoost(false);
                }
            }
            else
            {
                m_isOnOpenWater = false;
                m_waterStuckTimer = 0f;
                SetRunnerWakeActive(false, Vector3.zero);
                ApplyWaterRunSpeedBoost(false);

                if (isOwner && onAssignedBoatDeck)
                {
                    SalazarWaterAndBoardingSystem.KeepBoarderInsideBoatRails(assignedBoat, m_body, transform);
                }
            }
        }

        private void TickActiveArcLeap(float dt)
        {
            m_leapElapsed += dt;
            float t = Mathf.Clamp01(m_leapElapsed / Mathf.Max(0.25f, m_leapDuration));

            if (m_leapToOpenWater)
            {
                float liveWaveY = Floating.GetLiquidLevel(m_leapFallbackWorld, 1f, LiquidType.All);
                m_leapFallbackWorld.y = liveWaveY - 0.02f;
            }
            else if (m_leapTargetRoot != null)
            {
                m_leapFallbackWorld = m_leapTargetRoot.TransformPoint(m_leapTargetLocal);
            }
            Vector3 endWorld = m_leapFallbackWorld;

            float prevT = Mathf.Clamp01((m_leapElapsed - dt) / Mathf.Max(0.25f, m_leapDuration));
            Vector3 prevPos = EvaluateArcPoint(m_leapStartWorld, endWorld, m_leapArcLift, prevT);
            Vector3 curPos = EvaluateArcPoint(m_leapStartWorld, endWorld, m_leapArcLift, t);
            Vector3 stepVel = (dt > 0.0001f) ? ((curPos - prevPos) / dt) : Vector3.zero;

            if (m_body != null && !m_body.isKinematic)
            {
                m_body.position = curPos;
                m_body.velocity = stepVel;
            }
            transform.position = curPos;

            Vector3 flatDir = endWorld - m_leapStartWorld;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude > 0.01f && m_char != null)
            {
                m_char.SetLookDir(flatDir.normalized, 0f);
            }

            if (s_maxAirAltField != null)
            {
                s_maxAirAltField.SetValue(m_char, curPos.y);
            }

            if (t >= 1.0f)
            {
                m_leapActive = false;
                m_leapCooldown = 0.95f;
                m_postLeapFallGuardTimer = 0.65f;

                Rigidbody targetRb = (!m_leapToOpenWater && m_leapTargetRoot != null) ? m_leapTargetRoot.GetComponent<Rigidbody>() : null;
                Vector3 carryVel = (targetRb != null && !targetRb.isKinematic)
                    ? targetRb.GetPointVelocity(endWorld)
                    : Vector3.zero;

                if (m_body != null && !m_body.isKinematic)
                {
                    m_body.position = endWorld;
                    m_body.velocity = carryVel;
                }
                transform.position = endWorld;
                RestoreIgnoredLeapCollisions();

                bool landedOnWater = m_leapToOpenWater;
                if (m_leapToOpenWater)
                {
                    m_isOnOpenWater = true;
                    m_isBoardedOnBoat = false;
                    ApplyWaterRunSpeedBoost(true);
                }
                else if (m_leapTargetRoot != null)
                {
                    NaglfarShipController activeNag = NaglfarWorldDirector.ActiveShip;
                    Ship landedShip = m_leapTargetRoot.GetComponent<Ship>();
                    if (landedShip != null && (activeNag == null || landedShip != activeNag.ShipComponent))
                    {
                        m_isBoardedOnBoat = true;
                        m_boardedBoatGraceTimer = 0.85f;
                    }
                }
                m_leapToOpenWater = false;

                if (s_lastGroundTouchField != null) s_lastGroundTouchField.SetValue(m_char, 0f);
                if (s_lastGroundNormalField != null) s_lastGroundNormalField.SetValue(m_char, Vector3.up);
                if (s_lastGroundPointField != null) s_lastGroundPointField.SetValue(m_char, endWorld);
                if (s_lastGroundBodyField != null) s_lastGroundBodyField.SetValue(m_char, targetRb);
                if (s_maxAirAltField != null) s_maxAirAltField.SetValue(m_char, endWorld.y);

                if (landedOnWater)
                {
                    SalazarWaterAndBoardingSystem.SpawnWaterRippleBurst(endWorld, 1.00f);
                }
            }
        }

        private void RecoverFromExtremeWaterStuck(NaglfarShipController nag, Ship assignedBoat)
        {
            if (assignedBoat != null)
            {
                int slot = (m_crew != null) ? m_crew.SlotIndex : 0;
                Vector3 localLand = SalazarWaterAndBoardingSystem.ComputeBoatDeckLandingLocal(assignedBoat, slot, 1);
                BeginArcLeap(assignedBoat.transform, localLand, 0f, 0.65f, 2.30f);
                return;
            }

            int side = (nag.transform.InverseTransformPoint(transform.position).x >= 0f) ? 1 : -1;
            Vector3 nagLand = new Vector3((float)side * 8.20f, NaglfarGalleonBuilder.MainDeckY + 0.12f, 0f);
            BeginArcLeap(nag.transform, nagLand, 0f, 0.86f, 4.25f);
        }

        private static Vector3 EvaluateArcPoint(Vector3 start, Vector3 end, float arcLift, float t)
        {
            Vector3 p = Vector3.Lerp(start, end, t);
            p.y += 4f * arcLift * t * (1f - t);
            return p;
        }
    }

    /// <summary>
    /// Coordinates:
    /// 1. Boat walkable deck bounds & downward raycast landing points across Raft, Karve, Longship, and Ashlands Drakkar.
    /// 2. Relentless Captain Salazar pursuit across open ocean waves & across secondary player boats (up to 115m from Naglfar, stopping only at dry land / surf).
    /// 3. Downward melee sword/axe strikes reaching submerged swimmers in the water and swimmers clinging beneath boat gunwales.
    /// 4. Zero-GC 24-slot ring pool of client-side spectral sea-foam & emerald water-step ripples.
    /// </summary>
    /// <summary>
    /// Extracts & caches non-networked (zero-ZDO, ZNetView-stripped) native Valheim water ParticleSystem & water-ring VFX templates
    /// from vanilla Player, Wood/RoundLog, Karve, and VikingShip prefabs so cannonball splashes and Salazar water-runners
    /// render 100% authentic Valheim water droplets, foam & refraction rings instead of glowing 3D boxes!
    /// </summary>
    public static class NativeValheimWaterVfx
    {
        private class PooledSplashInstance
        {
            public GameObject Root;
            public ParticleSystem[] Systems;
        }

        private const int StepSplashPoolSize = 14;
        private const int CannonSplashPoolSize = 6;

        private static bool s_templatesResolved;
        private static GameObject s_continuousWakeTemplate;
        private static GameObject s_lightImpactSplashTemplate;
        private static GameObject s_heavyCannonSplashTemplate;
        private static PooledSplashInstance[] s_stepPool;
        private static int s_stepCursor;
        private static PooledSplashInstance[] s_cannonPool;
        private static int s_cannonCursor;

        public static void Prewarm()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            EnsureTemplates();
            EnsurePools();
        }

        public static void Shutdown()
        {
            DestroyPool(ref s_stepPool);
            DestroyPool(ref s_cannonPool);

            if (s_continuousWakeTemplate != null) UnityEngine.Object.Destroy(s_continuousWakeTemplate);
            if (s_lightImpactSplashTemplate != null) UnityEngine.Object.Destroy(s_lightImpactSplashTemplate);
            if (s_heavyCannonSplashTemplate != null) UnityEngine.Object.Destroy(s_heavyCannonSplashTemplate);
            s_continuousWakeTemplate = null;
            s_lightImpactSplashTemplate = null;
            s_heavyCannonSplashTemplate = null;
            s_templatesResolved = false;
        }

        private static void DestroyPool(ref PooledSplashInstance[] pool)
        {
            if (pool == null) return;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null && pool[i].Root != null)
                {
                    UnityEngine.Object.Destroy(pool[i].Root);
                }
            }
            pool = null;
        }

        private static GameObject FindDonorPrefab(string name)
        {
            GameObject p = null;
            if (ZNetScene.instance != null) p = ZNetScene.instance.GetPrefab(name);
            if (p == null && Jotunn.Managers.PrefabManager.Instance != null) p = Jotunn.Managers.PrefabManager.Instance.GetPrefab(name);
            return p;
        }

        private static GameObject PickBestParticleEffectFromList(EffectList list)
        {
            if (list == null || list.m_effectPrefabs == null) return null;
            GameObject best = null;
            int bestPsCount = 0;
            for (int i = 0; i < list.m_effectPrefabs.Length; i++)
            {
                EffectList.EffectData ed = list.m_effectPrefabs[i];
                if (ed == null || !ed.m_enabled || ed.m_prefab == null) continue;
                ParticleSystem[] pss = ed.m_prefab.GetComponentsInChildren<ParticleSystem>(true);
                if (pss != null && pss.Length > bestPsCount)
                {
                    bestPsCount = pss.Length;
                    best = ed.m_prefab;
                }
            }
            return best;
        }

        private static GameObject CloneSanitizedTemplate(
            GameObject srcPrefab,
            string templateName,
            bool forceOneShot,
            float sizeMult,
            float speedMult,
            float lifetimeMult)
        {
            if (srcPrefab == null) return null;
            ParticleSystem[] checkPs = srcPrefab.GetComponentsInChildren<ParticleSystem>(true);
            if (checkPs == null || checkPs.Length == 0) return null;

            bool wasActive = srcPrefab.activeSelf;
            if (wasActive) srcPrefab.SetActive(false);
            GameObject clone = null;
            try
            {
                clone = UnityEngine.Object.Instantiate(srcPrefab);
            }
            finally
            {
                if (wasActive) srcPrefab.SetActive(true);
            }
            if (clone == null) return null;

            clone.name = templateName;
            clone.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(clone);

            // Strip ZNetView & all network/audio/physics/timed components while inactive so ZERO ZDOs or audio spam ever occur!
            ZNetView[] nvs = clone.GetComponentsInChildren<ZNetView>(true);
            for (int i = 0; i < nvs.Length; i++) if (nvs[i] != null) UnityEngine.Object.DestroyImmediate(nvs[i]);

            ZSyncTransform[] syncs = clone.GetComponentsInChildren<ZSyncTransform>(true);
            for (int i = 0; i < syncs.Length; i++) if (syncs[i] != null) UnityEngine.Object.DestroyImmediate(syncs[i]);

            TimedDestruction[] tds = clone.GetComponentsInChildren<TimedDestruction>(true);
            for (int i = 0; i < tds.Length; i++) if (tds[i] != null) UnityEngine.Object.DestroyImmediate(tds[i]);

            ZSFX[] zsfx = clone.GetComponentsInChildren<ZSFX>(true);
            for (int i = 0; i < zsfx.Length; i++) if (zsfx[i] != null) UnityEngine.Object.DestroyImmediate(zsfx[i]);

            AudioSource[] auds = clone.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < auds.Length; i++) if (auds[i] != null) UnityEngine.Object.DestroyImmediate(auds[i]);

            Collider[] cols = clone.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) if (cols[i] != null) UnityEngine.Object.DestroyImmediate(cols[i]);

            Rigidbody[] rbs = clone.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rbs.Length; i++) if (rbs[i] != null) UnityEngine.Object.DestroyImmediate(rbs[i]);

            CamShaker[] shakers = clone.GetComponentsInChildren<CamShaker>(true);
            for (int i = 0; i < shakers.Length; i++) if (shakers[i] != null) UnityEngine.Object.DestroyImmediate(shakers[i]);

            ParticleSystem[] pss = clone.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < pss.Length; i++)
            {
                ParticleSystem ps = pss[i];
                if (ps == null) continue;
                ParticleSystem.MainModule main = ps.main;
                main.playOnAwake = true;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                if (sizeMult != 1f) main.startSizeMultiplier *= sizeMult;
                if (speedMult != 1f) main.startSpeedMultiplier *= speedMult;
                if (lifetimeMult != 1f) main.startLifetimeMultiplier *= lifetimeMult;
                if (forceOneShot)
                {
                    main.loop = false;
                }
            }
            return clone;
        }

        private static void EnsureTemplates()
        {
            if (s_templatesResolved) return;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (ZNetScene.instance == null && Jotunn.Managers.PrefabManager.Instance == null) return;

            // 1. Subtle ankle-level water-surface wake ring from vanilla Player.m_waterEffects (toned down so feet skim waves cleanly!)
            if (s_continuousWakeTemplate == null)
            {
                GameObject playerDonor = FindDonorPrefab("Player");
                if (playerDonor != null)
                {
                    Character ch = playerDonor.GetComponent<Character>();
                    if (ch != null)
                    {
                        GameObject src = PickBestParticleEffectFromList(ch.m_waterEffects);
                        s_continuousWakeTemplate = CloneSanitizedTemplate(src, "Naglfar_NativeWaterWake_Tpl", false, 0.58f, 0.45f, 0.75f);
                    }
                }
            }

            // 2. Small, low ankle-height boot-splash droplets for footsteps (0.24x size & 0.25x speed — NEVER a 3m cannonball geyser!)
            GameObject rawImpactSrc = null;
            string[] floatDonors = new string[] { "Wood", "FineWood", "Fish1", "RoundLog", "Barrel", "Karve" };
            for (int i = 0; i < floatDonors.Length && rawImpactSrc == null; i++)
            {
                GameObject d = FindDonorPrefab(floatDonors[i]);
                if (d == null) continue;
                Floating fl = d.GetComponent<Floating>();
                if (fl != null)
                {
                    rawImpactSrc = PickBestParticleEffectFromList(fl.m_impactEffects);
                }
            }
            if (rawImpactSrc == null) rawImpactSrc = FindDonorPrefab("vfx_WaterImpact");

            if (s_lightImpactSplashTemplate == null && rawImpactSrc != null)
            {
                s_lightImpactSplashTemplate = CloneSanitizedTemplate(rawImpactSrc, "Naglfar_NativeWaterStepSplash_Tpl", true, 0.24f, 0.25f, 0.52f);
            }

            // 3. Full-power heavy ship wave-slam ocean geyser exclusively for cannonballs hitting the sea!
            if (s_heavyCannonSplashTemplate == null)
            {
                string[] shipDonors = new string[] { "VikingShip", "VikingShip_Ashlands", "Karve" };
                for (int i = 0; i < shipDonors.Length && s_heavyCannonSplashTemplate == null; i++)
                {
                    GameObject d = FindDonorPrefab(shipDonors[i]);
                    if (d == null) continue;
                    Ship sh = d.GetComponent<Ship>();
                    if (sh != null)
                    {
                        GameObject src = PickBestParticleEffectFromList(sh.m_waterImpactEffect);
                        s_heavyCannonSplashTemplate = CloneSanitizedTemplate(src, "Naglfar_NativeCannonSplash_Tpl", true, 1.15f, 1.20f, 1.0f);
                    }
                }
                if (s_heavyCannonSplashTemplate == null && rawImpactSrc != null)
                {
                    s_heavyCannonSplashTemplate = CloneSanitizedTemplate(rawImpactSrc, "Naglfar_NativeCannonSplash_Tpl", true, 1.25f, 1.25f, 1.0f);
                }
            }

            if (s_lightImpactSplashTemplate == null && s_heavyCannonSplashTemplate != null)
            {
                s_lightImpactSplashTemplate = CloneSanitizedTemplate(s_heavyCannonSplashTemplate, "Naglfar_NativeWaterStepSplash_Tpl", true, 0.22f, 0.22f, 0.50f);
            }

            if (s_lightImpactSplashTemplate != null || s_heavyCannonSplashTemplate != null)
            {
                s_templatesResolved = true;
            }
        }

        public static GameObject CreateContinuousRunnerWake()
        {
            EnsureTemplates();
            if (s_continuousWakeTemplate == null) return null;
            GameObject wake = UnityEngine.Object.Instantiate(s_continuousWakeTemplate);
            wake.name = "Naglfar_SalazarRunnerWake";
            wake.transform.localScale = new Vector3(0.68f, 0.45f, 0.68f);
            return wake;
        }

        private static void EnsurePools()
        {
            if (!s_templatesResolved) return;

            if (s_stepPool == null && s_lightImpactSplashTemplate != null)
            {
                s_stepPool = new PooledSplashInstance[StepSplashPoolSize];
                for (int i = 0; i < StepSplashPoolSize; i++)
                {
                    GameObject inst = UnityEngine.Object.Instantiate(s_lightImpactSplashTemplate);
                    inst.name = "Naglfar_PooledWaterStep_" + i;
                    inst.SetActive(false);
                    UnityEngine.Object.DontDestroyOnLoad(inst);
                    PooledSplashInstance entry = new PooledSplashInstance();
                    entry.Root = inst;
                    entry.Systems = inst.GetComponentsInChildren<ParticleSystem>(true);
                    s_stepPool[i] = entry;
                }
                s_stepCursor = 0;
            }

            if (s_cannonPool == null && s_heavyCannonSplashTemplate != null)
            {
                s_cannonPool = new PooledSplashInstance[CannonSplashPoolSize];
                for (int i = 0; i < CannonSplashPoolSize; i++)
                {
                    GameObject root = new GameObject("Naglfar_PooledCannonSplash_" + i);
                    root.SetActive(false);
                    UnityEngine.Object.DontDestroyOnLoad(root);

                    GameObject heavy = UnityEngine.Object.Instantiate(s_heavyCannonSplashTemplate, root.transform, false);
                    heavy.transform.localPosition = Vector3.zero;
                    heavy.transform.localScale = new Vector3(1.35f, 1.80f, 1.35f);
                    heavy.SetActive(true);

                    PooledSplashInstance entry = new PooledSplashInstance();
                    entry.Root = root;
                    entry.Systems = root.GetComponentsInChildren<ParticleSystem>(true);
                    s_cannonPool[i] = entry;
                }
                s_cannonCursor = 0;
            }
        }

        private static void FirePooledSplash(PooledSplashInstance entry, Vector3 worldPos, Vector3 scale)
        {
            if (entry == null || entry.Root == null) return;
            float waveY = Floating.GetLiquidLevel(worldPos, 1f, LiquidType.All);
            entry.Root.transform.position = new Vector3(worldPos.x, Mathf.Max(worldPos.y, waveY), worldPos.z);
            entry.Root.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            entry.Root.transform.localScale = scale;
            if (!entry.Root.activeSelf)
            {
                entry.Root.SetActive(true);
            }
            if (entry.Systems != null)
            {
                for (int i = 0; i < entry.Systems.Length; i++)
                {
                    ParticleSystem ps = entry.Systems[i];
                    if (ps != null)
                    {
                        ps.Clear(false);
                        ps.Play(false);
                    }
                }
            }
        }

        public static void SpawnFootstepWaterSplash(Vector3 worldPos, float scaleMult)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            EnsureTemplates();
            EnsurePools();
            if (s_stepPool == null || s_stepPool.Length == 0) return;

            PooledSplashInstance entry = s_stepPool[s_stepCursor];
            s_stepCursor = (s_stepCursor + 1) % s_stepPool.Length;
            float s = Mathf.Clamp(scaleMult, 0.45f, 1.05f);
            FirePooledSplash(entry, worldPos, new Vector3(s * 0.55f, s * 0.35f, s * 0.55f));
        }

        public static void SpawnCannonballWaterSplash(Vector3 waterPos)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            EnsureTemplates();
            EnsurePools();
            if (s_cannonPool == null || s_cannonPool.Length == 0) return;

            PooledSplashInstance entry = s_cannonPool[s_cannonCursor];
            s_cannonCursor = (s_cannonCursor + 1) % s_cannonPool.Length;
            FirePooledSplash(entry, waterPos, Vector3.one);
        }
    }

    public static class SalazarWaterAndBoardingSystem
    {
        private struct BoatExtents
        {
            public float HullHalfX;
            public float HullHalfZ;
            public float WalkHalfX;
            public float WalkHalfZ;
            public float DefaultDeckY;
            public float GunwaleTopY;
        }

        public const float MaxSalazarRadiusFromNaglfar = 155.0f;
        private const float MinSalazarWaterDepth = 0.52f;

        private static readonly FieldInfo s_spawnPointField = AccessTools.Field(typeof(BaseAI), "m_spawnPoint");
        internal static readonly FieldInfo TargetCreatureField = AccessTools.Field(typeof(MonsterAI), "m_targetCreature");
        internal static readonly FieldInfo LastKnownTargetPosField = AccessTools.Field(typeof(MonsterAI), "m_lastKnownTargetPos");
        internal static readonly FieldInfo BeenAtLastPosField = AccessTools.Field(typeof(MonsterAI), "m_beenAtLastPos");
        internal static readonly FieldInfo UnableToAttackTimerField = AccessTools.Field(typeof(MonsterAI), "m_unableToAttackTargetTimer");
        internal static readonly FieldInfo TimeSinceAttackingField = AccessTools.Field(typeof(MonsterAI), "m_timeSinceAttacking");
        internal static readonly FieldInfo TimeSinceSensedField = AccessTools.Field(typeof(MonsterAI), "m_timeSinceSensedTargetCreature");

        private static readonly Dictionary<int, BoatExtents> s_boatExtentsCache = new Dictionary<int, BoatExtents>();
        private static readonly RaycastHit[] s_deckRayHits = new RaycastHit[24];

        public static void Shutdown()
        {
            s_boatExtentsCache.Clear();
            NativeValheimWaterVfx.Shutdown();
        }

        public static void SpawnWaterRippleBurst(Vector3 worldPos, float scaleMult)
        {
            NativeValheimWaterVfx.SpawnFootstepWaterSplash(worldPos, scaleMult);
        }

        public static void UpdateClientVisuals()
        {
            // Native Valheim ParticleSystem water wakes & splashes self-animate on Unity's particle job threads with zero custom box updates!
        }

        private static BoatExtents GetBoatExtents(Ship boat)
        {
            BoatExtents ext;
            if (boat == null)
            {
                ext = new BoatExtents();
                ext.HullHalfX = 2.35f;
                ext.HullHalfZ = 8.5f;
                ext.WalkHalfX = 1.45f;
                ext.WalkHalfZ = 4.8f;
                ext.DefaultDeckY = 0.65f;
                ext.GunwaleTopY = 1.80f;
                return ext;
            }

            int id = boat.gameObject.GetInstanceID();
            if (s_boatExtentsCache.TryGetValue(id, out ext)) return ext;

            float hullHalfX = NaglfarBoardingChains.MeasureBoatHullHalfBeam(boat.gameObject);
            float maxHalfZ = 2.1f;
            float maxHullTopY = 1.35f;
            Transform root = boat.transform;
            MeshFilter[] mfs = boat.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i];
                if (!NaglfarBoardingChains.IsStructuralHullMesh(root, mf)) continue;

                Bounds b = mf.sharedMesh.bounds;
                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 lp = new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z);
                            Vector3 sp = root.InverseTransformPoint(mf.transform.TransformPoint(lp));
                            if (sp.y >= -2.0f && sp.y <= 3.35f)
                            {
                                float az = Mathf.Abs(sp.z);
                                if (az > maxHalfZ && az < 22f) maxHalfZ = az;
                                if (Mathf.Abs(sp.z) < 6.0f && sp.y > maxHullTopY && sp.y < 3.25f)
                                {
                                    maxHullTopY = sp.y;
                                }
                            }
                        }
                    }
                }
            }

            string n = boat.gameObject.name;
            float walkX = Mathf.Clamp(hullHalfX * 0.62f, 0.92f, 2.95f);
            float walkZ = Mathf.Clamp(maxHalfZ * 0.76f, 1.55f, 11.90f);
            float defY = 0.65f;
            float gunwaleY = Mathf.Clamp(maxHullTopY, 1.25f, 2.95f);

            if (n.IndexOf("Ashlands", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Drakkar", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                maxHalfZ = Mathf.Max(maxHalfZ, 15.2f);
                walkX = Mathf.Clamp(hullHalfX * 0.60f, 2.45f, 3.00f);
                walkZ = Mathf.Clamp(maxHalfZ * 0.78f, 9.50f, 11.90f);
                defY = 1.28f;
                gunwaleY = Mathf.Max(gunwaleY, 2.65f);
            }
            else if (n.IndexOf("VikingShip", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                maxHalfZ = Mathf.Max(maxHalfZ, 9.5f);
                walkX = Mathf.Clamp(hullHalfX * 0.60f, 1.25f, 1.55f);
                walkZ = Mathf.Clamp(maxHalfZ * 0.78f, 6.80f, 7.65f);
                defY = 0.68f;
                gunwaleY = Mathf.Max(gunwaleY, 1.75f);
            }
            else if (n.IndexOf("Karve", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                maxHalfZ = Mathf.Max(maxHalfZ, 4.4f);
                walkX = Mathf.Clamp(hullHalfX * 0.58f, 0.90f, 1.14f);
                walkZ = Mathf.Clamp(maxHalfZ * 0.76f, 3.00f, 3.45f);
                defY = 0.52f;
                gunwaleY = Mathf.Max(gunwaleY, 1.38f);
            }
            else if (n.IndexOf("Raft", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                maxHalfZ = Mathf.Max(maxHalfZ, 2.2f);
                walkX = 1.25f;
                walkZ = 1.65f;
                defY = 0.22f;
                gunwaleY = 0.75f;
            }

            ext = new BoatExtents();
            ext.HullHalfX = hullHalfX;
            ext.HullHalfZ = maxHalfZ;
            ext.WalkHalfX = walkX;
            ext.WalkHalfZ = walkZ;
            ext.DefaultDeckY = defY;
            ext.GunwaleTopY = gunwaleY;
            s_boatExtentsCache[id] = ext;
            return ext;
        }

        private static Vector3 ClampToTaperedBoatDeck(Vector3 localPos, BoatExtents ext)
        {
            float clampedZ = Mathf.Clamp(localPos.z, -ext.WalkHalfZ, ext.WalkHalfZ);
            float zFrac = Mathf.Clamp01(Mathf.Abs(clampedZ) / Mathf.Max(0.50f, ext.WalkHalfZ));
            // Lens-shaped hull taper: full width across midships, narrowing smoothly into the pointed bow & stern!
            float widthFactor = 1.0f - 0.72f * (zFrac * zFrac);
            float allowedHalfX = Mathf.Max(0.28f, ext.WalkHalfX * widthFactor);
            float clampedX = Mathf.Clamp(localPos.x, -allowedHalfX, allowedHalfX);
            return new Vector3(clampedX, localPos.y, clampedZ);
        }

        /// <summary>
        /// Pure boat-local & physical ground-body check (ZERO waveY comparison!) so storm wave crests washing across a Raft/Karve/Longship
        /// and melee lunges into the pointed bow/stern NEVER flip a boarded skeleton into open-water mode or trigger EnforceWaterHullClearance!
        /// </summary>
        public static bool IsCharacterOnBoat(
            Ship boat,
            Rigidbody lastGroundBody,
            float lastGroundTouch,
            Vector3 worldPos,
            bool wasBoardedOnBoat,
            float graceTimer)
        {
            if (boat == null) return false;
            if (graceTimer > 0f) return true;

            BoatExtents ext = GetBoatExtents(boat);
            Vector3 lp = boat.transform.InverseTransformPoint(worldPos);

            // 1. Direct physics capsule contact with any collider belonging to this boat
            if (lastGroundBody != null && lastGroundTouch < 0.75f && lp.y >= -0.50f)
            {
                Transform bt = boat.transform;
                Transform gt = lastGroundBody.transform;
                if (gt == bt || gt.IsChildOf(bt))
                {
                    return true;
                }
            }

            // 2. While already boarded on this boat, keep the boarder locked to Boat Deck state anywhere inside the full hull contour
            //    (covers hopping over rowing benches, melee attack lunges into the narrow bow/stern tip, and tall storm waves washing over deck!)
            if (wasBoardedOnBoat)
            {
                if (Mathf.Abs(lp.x) <= ext.HullHalfX + 0.42f &&
                    Mathf.Abs(lp.z) <= ext.HullHalfZ + 0.48f &&
                    lp.y >= ext.DefaultDeckY - 0.70f &&
                    lp.y <= 5.40f)
                {
                    return true;
                }
            }

            return false;
        }

        public static void KeepBoarderInsideBoatRails(Ship boat, Rigidbody body, Transform tf)
        {
            if (boat == null || body == null || body.isKinematic) return;
            BoatExtents ext = GetBoatExtents(boat);
            Vector3 worldPos = body.position;
            Vector3 lp = boat.transform.InverseTransformPoint(worldPos);
            if (lp.y > ext.GunwaleTopY + 0.75f) return;

            bool isRaft = boat.gameObject.name.IndexOf("Raft", StringComparison.OrdinalIgnoreCase) >= 0;
            float maxRailZ = isRaft ? (ext.WalkHalfZ + 0.15f) : Mathf.Min(ext.HullHalfZ * 0.90f, ext.WalkHalfZ + 0.65f);
            float zHullFrac = Mathf.Clamp01(Mathf.Abs(lp.z) / Mathf.Max(0.8f, ext.HullHalfZ));
            float maxRailX = isRaft
                ? (ext.WalkHalfX + 0.15f)
                : Mathf.Max(0.38f, ext.HullHalfX * 0.84f * (1.0f - 0.68f * zHullFrac * zHullFrac));

            bool clamped = false;
            if (Mathf.Abs(lp.z) > maxRailZ)
            {
                lp.z = (lp.z >= 0f) ? maxRailZ : -maxRailZ;
                clamped = true;
            }
            if (Mathf.Abs(lp.x) > maxRailX)
            {
                lp.x = (lp.x >= 0f) ? maxRailX : -maxRailX;
                clamped = true;
            }

            if (clamped)
            {
                Vector3 corrected = boat.transform.TransformPoint(lp);
                body.position = corrected;
                if (tf != null) tf.position = corrected;

                Vector3 localVel = boat.transform.InverseTransformDirection(body.velocity);
                if (Mathf.Abs(lp.x) >= maxRailX - 0.01f && (lp.x * localVel.x) > 0f) localVel.x = 0f;
                if (Mathf.Abs(lp.z) >= maxRailZ - 0.01f && (lp.z * localVel.z) > 0f) localVel.z = 0f;
                body.velocity = boat.transform.TransformDirection(localVel);
            }
        }

        public static bool IsPointInsideBoatCombatVolume(Ship boat, Vector3 worldPos)
        {
            if (boat == null) return false;
            BoatExtents ext = GetBoatExtents(boat);
            Vector3 lp = boat.transform.InverseTransformPoint(worldPos);
            if (Mathf.Abs(lp.x) > ext.HullHalfX + 0.45f) return false;
            if (Mathf.Abs(lp.z) > ext.HullHalfZ + 0.75f) return false;
            return lp.y >= -0.35f && lp.y <= 5.80f;
        }

        public static bool IsPointOnBoatDeck(Ship boat, Vector3 worldPos, float waveY)
        {
            if (boat == null) return false;
            BoatExtents ext = GetBoatExtents(boat);
            Vector3 lp = boat.transform.InverseTransformPoint(worldPos);
            if (Mathf.Abs(lp.x) > ext.HullHalfX * 0.88f) return false;
            if (Mathf.Abs(lp.z) > ext.HullHalfZ * 0.90f) return false;
            return lp.y >= ext.DefaultDeckY - 0.38f && lp.y <= 5.20f;
        }

        /// <summary>
        /// Keeps water-running skeletons cleanly outside the outer flared gunwale contour of Naglfar and any nearby player boat!
        /// Crucially treats Naglfar + any docked/adjacent boat as ONE unified envelope so opposing PushOutOfLocalHullBox calls
        /// NEVER push a skeleton into the narrow 22cm boarding gap or underneath Naglfar's hull!
        /// </summary>
        public static Vector3 EnforceWaterHullClearance(NaglfarShipController nag, Ship assignedBoat, Vector3 worldPos)
        {
            const float nagClearX = 14.10f;
            const float nagClearZ = 38.80f;
            Ship sideBoat = (nag != null && nag.HookedShip != null) ? nag.HookedShip : assignedBoat;
            if (nag != null && !nag.IsSinking() && sideBoat != null)
            {
                Vector3 boatInNag = nag.transform.InverseTransformPoint(sideBoat.transform.position);
                if (Mathf.Abs(boatInNag.x) <= 31.0f && Mathf.Abs(boatInNag.z) <= 44.0f)
                {
                    BoatExtents sExt = GetBoatExtents(sideBoat);
                    Vector3 lp = nag.transform.InverseTransformPoint(worldPos);
                    int dockSide = (boatInNag.x >= 0f) ? 1 : -1;
                    float outerCombinedX = Mathf.Abs(boatInNag.x) + sExt.HullHalfX + 0.95f;
                    float minX = (dockSide > 0) ? -nagClearX : -outerCombinedX;
                    float maxX = (dockSide > 0) ? outerCombinedX : nagClearX;
                    float maxZ = Mathf.Max(nagClearZ, Mathf.Abs(boatInNag.z) + sExt.HullHalfZ * 0.95f);

                    if (lp.x > minX && lp.x < maxX && Mathf.Abs(lp.z) < maxZ)
                    {
                        float dToOuter = (dockSide > 0) ? (maxX - lp.x) : (lp.x - minX);
                        float dToOther = (dockSide > 0) ? (lp.x - minX) : (maxX - lp.x);
                        float dToEnd = maxZ - Mathf.Abs(lp.z);
                        // Always eject OUTWARD past the sea-facing outer gunwale (or fore/aft end), NEVER into the gap between ships!
                        if (dToOuter <= dToOther && dToOuter <= dToEnd + 2.5f)
                        {
                            lp.x = (dockSide > 0) ? maxX : minX;
                        }
                        else if (dToOther < dToEnd)
                        {
                            lp.x = (dockSide > 0) ? minX : maxX;
                        }
                        else
                        {
                            lp.z = (lp.z >= 0f) ? maxZ : -maxZ;
                        }
                        Vector3 pushed = nag.transform.TransformPoint(lp);
                        pushed.y = worldPos.y;
                        worldPos = pushed;
                    }
                    if (assignedBoat != null && assignedBoat != sideBoat)
                    {
                        BoatExtents aExt = GetBoatExtents(assignedBoat);
                        worldPos = PushOutOfLocalHullBox(assignedBoat.transform, worldPos, aExt.HullHalfX + 0.95f, aExt.HullHalfZ * 0.92f);
                    }
                    return worldPos;
                }
            }

            if (nag != null && !nag.IsSinking())
            {
                worldPos = PushOutOfLocalHullBox(nag.transform, worldPos, nagClearX, nagClearZ);
                if (nag.HookedShip != null && nag.HookedShip != assignedBoat)
                {
                    BoatExtents hExt = GetBoatExtents(nag.HookedShip);
                    worldPos = PushOutOfLocalHullBox(nag.HookedShip.transform, worldPos, hExt.HullHalfX + 0.95f, hExt.HullHalfZ * 0.92f);
                }
            }
            if (assignedBoat != null)
            {
                BoatExtents bExt = GetBoatExtents(assignedBoat);
                worldPos = PushOutOfLocalHullBox(assignedBoat.transform, worldPos, bExt.HullHalfX + 0.95f, bExt.HullHalfZ * 0.92f);
            }
            return worldPos;
        }

        private static Vector3 PushOutOfLocalHullBox(Transform shipTf, Vector3 worldPos, float minAbsX, float maxAbsZ)
        {
            if (shipTf == null) return worldPos;
            Vector3 lp = shipTf.InverseTransformPoint(worldPos);
            float absX = Mathf.Abs(lp.x);
            float absZ = Mathf.Abs(lp.z);
            if (absX >= minAbsX || absZ >= maxAbsZ) return worldPos;

            float pushToSide = minAbsX - absX;
            float pushToEnd = maxAbsZ - absZ;
            if (pushToSide <= pushToEnd + 1.25f)
            {
                float signX = (lp.x >= 0f) ? 1f : -1f;
                lp.x = signX * minAbsX;
            }
            else
            {
                float signZ = (lp.z >= 0f) ? 1f : -1f;
                lp.z = signZ * maxAbsZ;
            }
            Vector3 pushed = shipTf.TransformPoint(lp);
            pushed.y = worldPos.y;
            return pushed;
        }

        /// <summary>
        /// Lands boarders squarely on the central deck aisle (fore or aft of the mast), automatically sidestepping any player
        /// standing right on the landing spot so re-enabling the capsule on touchdown NEVER ejects the boarder over the gunwale!
        /// </summary>
        public static Vector3 ComputeBoatDeckLandingLocal(Ship boat, int slotIndex, int approachLocalXSign)
        {
            BoatExtents ext = GetBoatExtents(boat);
            float zSign = ((slotIndex & 1) == 0) ? 1f : -1f;
            float maxSafeZ = Mathf.Max(0.95f, ext.WalkHalfZ - 0.35f);
            float lz = zSign * Mathf.Clamp(ext.WalkHalfZ * 0.38f, 1.05f, Mathf.Min(2.65f, maxSafeZ));
            float lx = 0f;

            if (boat != null)
            {
                List<Player> players = Player.GetAllPlayers();
                for (int pIdx = 0; pIdx < players.Count; pIdx++)
                {
                    Player p = players[pIdx];
                    if (p == null || p.IsDead()) continue;
                    Vector3 pl = boat.transform.InverseTransformPoint(p.transform.position);
                    if (Mathf.Abs(pl.x) > ext.HullHalfX + 0.5f || Mathf.Abs(pl.z) > ext.HullHalfZ + 0.5f) continue;

                    float dx = pl.x - lx;
                    float dz = pl.z - lz;
                    if (dx * dx + dz * dz < 0.90f * 0.90f)
                    {
                        // Player is standing right on this landing spot: shift along the central deck aisle away from the player & mast!
                        float candFurther = lz + zSign * 1.15f;
                        float candOpposite = -lz;
                        if (Mathf.Abs(candFurther) <= maxSafeZ)
                        {
                            lz = candFurther;
                        }
                        else if (Mathf.Abs(pl.z - candOpposite) > 0.95f)
                        {
                            lz = candOpposite;
                        }
                        else
                        {
                            lx = (pl.x >= 0f ? -1f : 1f) * Mathf.Min(0.48f, ext.WalkHalfX * 0.45f);
                        }
                    }
                }
            }

            float ly = SampleBoatDeckLocalY(boat, lx, lz, ext.DefaultDeckY);
            return new Vector3(lx, ly + 0.06f, lz);
        }

        /// <summary>
        /// Computes a high, crisp arc lift guaranteed to clear the target boat's carved gunwale rail cleanly at the exact rail-crossing t!
        /// </summary>
        public static float ComputeBoatBoardingArcLift(Ship boat, Vector3 fromWorld, Vector3 targetLocal)
        {
            if (boat == null) return 2.55f;
            BoatExtents ext = GetBoatExtents(boat);
            Vector3 fromLocal = boat.transform.InverseTransformPoint(fromWorld);
            float startAbsX = Mathf.Max(ext.HullHalfX + 0.8f, Mathf.Abs(fromLocal.x));
            float endAbsX = Mathf.Abs(targetLocal.x);
            float denom = Mathf.Max(0.8f, startAbsX - endAbsX);
            float tRail = Mathf.Clamp((startAbsX - ext.HullHalfX) / denom, 0.22f, 0.78f);
            float parabolaFactor = Mathf.Max(0.55f, 4f * tRail * (1f - tRail));

            float chordYAtRail = Mathf.Lerp(fromLocal.y, targetLocal.y, tRail);
            float desiredClearY = ext.GunwaleTopY + 0.68f;
            float neededLift = (desiredClearY - chordYAtRail) / parabolaFactor;
            return Mathf.Clamp(Mathf.Max(2.30f, neededLift), 2.30f, 3.65f);
        }

        private static float SampleBoatDeckLocalY(Ship boat, float localX, float localZ, float fallbackLocalY)
        {
            if (boat == null) return fallbackLocalY;
            Vector3 rayOrigin = boat.transform.TransformPoint(new Vector3(localX, 4.2f, localZ));
            Vector3 rayDir = -boat.transform.up;
            int hitCount = Physics.RaycastNonAlloc(rayOrigin, rayDir, s_deckRayHits, 5.4f);

            float bestLocalY = float.MinValue;
            bool found = false;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = s_deckRayHits[i].collider;
                if (col == null || col.isTrigger) continue;
                if (!col.transform.IsChildOf(boat.transform) && col.transform != boat.transform) continue;
                if (s_deckRayHits[i].normal.y < 0.52f) continue;

                Vector3 hitLocal = boat.transform.InverseTransformPoint(s_deckRayHits[i].point);
                if (hitLocal.y > 2.45f || hitLocal.y < -0.65f) continue;
                if (!found || hitLocal.y > bestLocalY)
                {
                    bestLocalY = hitLocal.y;
                    found = true;
                }
            }
            return found ? bestLocalY : fallbackLocalY;
        }

        public static bool IsForbiddenShoreOrTooFar(NaglfarShipController nag, Vector3 worldPt, float maxRadius)
        {
            if (nag != null)
            {
                Vector3 d = worldPt - nag.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > maxRadius * maxRadius) return true;
            }

            float waveY = Floating.GetLiquidLevel(worldPt, 1f, LiquidType.All);
            float terrainY = GetTerrainHeightFast(worldPt);
            return terrainY >= (waveY - MinSalazarWaterDepth);
        }

        private static float GetTerrainHeightFast(Vector3 worldPt)
        {
            float h;
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(worldPt, out h))
            {
                return h;
            }
            if (WorldGenerator.instance != null)
            {
                return WorldGenerator.instance.GetHeight(worldPt.x, worldPt.z);
            }
            return 0f;
        }

        public static Player FindSwimmingPlayerInCombatWater(NaglfarShipController nag, Vector3 fromPos, float maxSearchDistFromNag)
        {
            if (nag == null || nag.IsSinking()) return null;
            List<Player> players = Player.GetAllPlayers();
            Player best = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode() || p.InDebugFlyMode()) continue;

                Vector3 pPos = p.transform.position;
                if (nag.IsPointInsideOnboardVolume(pPos)) continue;
                if (NaglfarShipController.ResolvePlayerShip(p) != null) continue;

                float waveY = Floating.GetLiquidLevel(pPos, 1f, LiquidType.All);
                if (pPos.y > waveY + 1.15f) continue;
                if (IsForbiddenShoreOrTooFar(nag, pPos, maxSearchDistFromNag)) continue;

                float dSq = (pPos - fromPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>
        /// Finds the nearest living player who is either swimming in the ocean OR standing on ANY player boat (not on Naglfar and not on dry land).
        /// </summary>
        public static Player FindOffNaglfarOceanTarget(NaglfarShipController nag, Vector3 fromPos, out Ship targetBoat)
        {
            targetBoat = null;
            if (nag == null || nag.IsSinking()) return null;
            List<Player> players = Player.GetAllPlayers();
            Player best = null;
            Ship bestBoat = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode() || p.InDebugFlyMode()) continue;

                Vector3 pPos = p.transform.position;
                Ship resolvedShip = NaglfarShipController.ResolvePlayerShip(p);
                if (resolvedShip == nag.ShipComponent) continue;
                if (resolvedShip == null && nag.IsPointInsideOnboardVolume(pPos)) continue;

                if (resolvedShip == null)
                {
                    // Must be in ocean water (not flying high or standing on an island cliff!)
                    float waveY = Floating.GetLiquidLevel(pPos, 1f, LiquidType.All);
                    if (pPos.y > waveY + 1.15f) continue;
                    if (IsForbiddenShoreOrTooFar(nag, pPos, MaxSalazarRadiusFromNaglfar - 1.0f)) continue;
                }
                else
                {
                    // Player is on a player boat (either the harpooned boat OR a second boat nearby!)
                    Vector3 dNag = resolvedShip.transform.position - nag.transform.position;
                    dNag.y = 0f;
                    if (dNag.sqrMagnitude > MaxSalazarRadiusFromNaglfar * MaxSalazarRadiusFromNaglfar) continue;
                }

                float dSq = (pPos - fromPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = p;
                    bestBoat = resolvedShip;
                }
            }

            targetBoat = bestBoat;
            return best;
        }

        public static Player FindPlayerOnSpecificBoat(Ship boat)
        {
            if (boat == null) return null;
            List<Player> players = Player.GetAllPlayers();
            Player best = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode() || p.InDebugFlyMode()) continue;

                bool onThisBoat = boat.IsPlayerInBoat(p);
                if (!onThisBoat)
                {
                    Ship resolved = NaglfarShipController.ResolvePlayerShip(p);
                    onThisBoat = (resolved == boat) ||
                                 (resolved == null && IsPointInsideBoatCombatVolume(boat, p.transform.position));
                }
                if (!onThisBoat) continue;

                float dSq = (p.transform.position - boat.transform.position).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = p;
                }
            }
            return best;
        }

        public static Player FindNearestPlayerOnNaglfar(NaglfarShipController nag, Vector3 fromPos)
        {
            if (nag == null || nag.IsSinking()) return null;
            List<Player> players = Player.GetAllPlayers();
            Player best = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode() || p.InDebugFlyMode()) continue;
                Vector3 pPos = p.transform.position;
                Ship resolved = NaglfarShipController.ResolvePlayerShip(p);
                bool onNag = (resolved == nag.ShipComponent) ||
                             (resolved == null && nag.IsPointInsideOnboardVolume(pPos));
                if (!onNag) continue;

                float dSq = (pPos - fromPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>
        /// Locks MonsterAI onto the active ocean/boat target (preventing boat gunwales or storm waves from breaking LOS),
        /// proactively drives open-water pursuit & return even when MonsterAI skips BaseAI.MoveTo,
        /// and triggers downward melee sword/axe swings against swimmers in the water below!
        /// </summary>
        public static void PostTickMonsterAI(MonsterAI ai, float dt)
        {
            if (ai == null) return;
            NaglfarCrewMember crew = ai.GetComponent<NaglfarCrewMember>();
            AdmiralMorgrimBossController boss = (crew == null) ? ai.GetComponent<AdmiralMorgrimBossController>() : null;
            if (crew == null && boss == null) return;
            if (boss != null && boss.IsInWraithPhase) return;

            ZNetView nv = ai.GetComponent<ZNetView>();
            if (nv != null && nv.IsValid() && !nv.IsOwner()) return;

            Character selfChar = ai.GetComponent<Character>();
            if (selfChar == null || selfChar.IsDead()) return;

            NaglfarShipController nag = NaglfarWorldDirector.ActiveShip;
            if (nag == null || nag.IsSinking()) return;

            if (crew != null && crew.IsStrictNaglfarDefender)
            {
                Player strictTarget = FindNearestPlayerOnNaglfar(nag, selfChar.transform.position);
                if (strictTarget != null) ForceLockMonsterTarget(ai, strictTarget);
                return;
            }

            SalazarWaterRunner runner = ai.GetComponent<SalazarWaterRunner>();
            if (runner != null && runner.IsLeapingOrPending) return;

            bool onWater = (runner != null && runner.IsOnOpenWater);
            bool isDeployedBoarder = (crew != null && (crew.HasAssignedBoat || crew.IsWaterPursuitDeployed));

            // 1. Proactively lock aggro & drive continuous pursuit/return for water-runners and deployed boarders!
            if (onWater || isDeployedBoarder)
            {
                Ship targetBoat;
                Player oceanTarget = FindOffNaglfarOceanTarget(nag, selfChar.transform.position, out targetBoat);
                if (oceanTarget != null)
                {
                    // If the player climbed onto another boat (Screenshot 2!), retarget the boarder to that boat!
                    if (crew != null && targetBoat != null && crew.GetAssignedBoat() != targetBoat)
                    {
                        crew.SetAssignedBoat(targetBoat);
                    }

                    ForceLockMonsterTarget(ai, oceanTarget);

                    bool reached;
                    if (onWater)
                    {
                        Ship assigned = (crew != null) ? crew.GetAssignedBoat() : null;
                        SteerOnOpenWater(nag, ai, runner, crew, assigned, 0.85f, out reached);
                    }
                    else if (crew != null)
                    {
                        Ship curBoat = crew.GetAssignedBoat();
                        if (curBoat != null && ((runner != null && runner.IsBoardedOnBoat) || !nag.IsPointInsideOnboardVolume(selfChar.transform.position)))
                        {
                            SteerOnPlayerBoat(nag, ai, runner, crew, curBoat, oceanTarget.transform.position, 1.15f, true, out reached);
                        }
                    }
                }
                else
                {
                    Player nagDeckTarget = FindNearestPlayerOnNaglfar(nag, selfChar.transform.position);
                    if (nagDeckTarget != null && crew != null)
                    {
                        ForceLockMonsterTarget(ai, nagDeckTarget);
                        bool insideNag = nag.IsPointInsideOnboardVolume(selfChar.transform.position);
                        if (insideNag)
                        {
                            crew.SetAssignedBoat(null);
                            crew.IsWaterPursuitDeployed = false;
                        }
                        else if (onWater)
                        {
                            crew.SetAssignedBoat(null);
                            crew.IsWaterPursuitDeployed = false;
                            bool reached;
                            SteerOnOpenWater(nag, ai, runner, crew, null, 0.85f, out reached);
                        }
                        else if (runner != null && runner.CanStartLeap())
                        {
                            crew.SetAssignedBoat(null);
                            crew.IsWaterPursuitDeployed = false;
                            Vector3 localOnNag = nag.transform.InverseTransformPoint(selfChar.transform.position);
                            float landSide = (localOnNag.x >= 0f) ? 1f : -1f;
                            float landZ = ((crew.SlotIndex & 1) == 0) ? 1.60f : -1.60f;
                            Vector3 nagDeckLand = new Vector3(landSide * 8.20f, NaglfarGalleonBuilder.MainDeckY + 0.12f, landZ);
                            runner.BeginArcLeap(nag.transform, nagDeckLand, 0f, 0.80f, 3.45f);
                            ai.StopMoving();
                            return;
                        }
                    }
                    else
                    {
                        ai.SetHuntPlayer(false);
                        if (onWater)
                        {
                            // No target in water/boat -> sprint across waves back to ship & arc-jump aboard even if MonsterAI is idle!
                            bool reached;
                            Ship assigned = (crew != null) ? crew.GetAssignedBoat() : null;
                            SteerOnOpenWater(nag, ai, runner, crew, assigned, 0.85f, out reached);
                        }
                    }
                }
            }
            else if (crew != null)
            {
                // Onboard crew immediately aggro players on Naglfar; Quarterdeck Vale Masters activate as soon as a player nears (<= 24m, z <= 2.0, or alerted)!
                Player nagDeckTarget = FindNearestPlayerOnNaglfar(nag, selfChar.transform.position);
                if (nagDeckTarget != null)
                {
                    if (crew.Role == NaglfarCrewRole.Marksman && !crew.IsPenaltyBarrelSpawn)
                    {
                        Vector3 pLoc = nag.WorldToDesignLocal(nagDeckTarget.transform.position);
                        float distSq = (nagDeckTarget.transform.position - selfChar.transform.position).sqrMagnitude;
                        if (distSq <= 24.0f * 24.0f || pLoc.z <= 2.0f || ai.IsAlerted())
                        {
                            ForceLockMonsterTarget(ai, nagDeckTarget);
                        }
                    }
                    else
                    {
                        ForceLockMonsterTarget(ai, nagDeckTarget);
                    }
                }
            }

            // 2. Guaranteed downward melee strike whenever a player is swimming right in front of / below this skeleton (on water OR under a boat gunwale!)
            bool isMarksman = (crew != null && crew.Role == NaglfarCrewRole.Marksman);
            if (!isMarksman && !selfChar.InAttack())
            {
                TryTriggerLowSwimmerMeleeAttack(nag, ai, selfChar);
            }
        }

        private static void ForceLockMonsterTarget(MonsterAI ai, Player target)
        {
            if (ai == null || target == null) return;
            ai.Alert();
            ai.SetHuntPlayer(true);
            if (TargetCreatureField != null) TargetCreatureField.SetValue(ai, target);
            if (LastKnownTargetPosField != null) LastKnownTargetPosField.SetValue(ai, target.transform.position);
            if (BeenAtLastPosField != null) BeenAtLastPosField.SetValue(ai, false);
            if (UnableToAttackTimerField != null) UnableToAttackTimerField.SetValue(ai, 0f);
            if (TimeSinceSensedField != null) TimeSinceSensedField.SetValue(ai, 0f);
        }

        private static void TryTriggerLowSwimmerMeleeAttack(NaglfarShipController nag, MonsterAI ai, Character selfChar)
        {
            Humanoid hum = selfChar as Humanoid;
            if (hum == null) return;

            Vector3 myPos = selfChar.transform.position;
            Player swimmer = FindSwimmingPlayerInCombatWater(nag, myPos, MaxSalazarRadiusFromNaglfar);
            if (swimmer == null) return;

            Vector3 sPos = swimmer.transform.position;
            Vector3 flatDelta = sPos - myPos;
            flatDelta.y = 0f;
            float flatDist = flatDelta.magnitude;

            // Reach swimmers up to 1.85m horizontally and up to 2.55m below feet (covers water-to-water AND boat-deck-to-water!)
            float swimmerTopY = swimmer.GetTopPoint().y;
            float vertGap = myPos.y - swimmerTopY;
            if (flatDist > 1.85f || vertGap > 2.45f || vertGap < -1.85f) return;

            ItemDrop.ItemData weapon = hum.GetCurrentWeapon();
            if (weapon == null)
            {
                hum.EquipBestWeapon(swimmer, null, null, null);
                weapon = hum.GetCurrentWeapon();
                if (weapon == null || weapon.m_shared == null) return;
            }

            bool isCrew = (selfChar.GetComponent<NaglfarCrewMember>() != null);
            float interval = Mathf.Max(isCrew ? 0.95f : 0.85f, weapon.m_shared.m_aiAttackInterval);
            if (Time.time - weapon.m_lastAttackTime <= interval) return;
            if (selfChar.GetTimeSinceLastAttack() < Mathf.Max(isCrew ? 0.95f : 0.55f, ai.m_minAttackInterval)) return;

            ForceLockMonsterTarget(ai, swimmer);

            if (flatDist > 0.04f)
            {
                Vector3 lookFlat = flatDelta / flatDist;
                selfChar.SetLookDir(lookFlat, 0f);
                selfChar.transform.rotation = Quaternion.LookRotation(lookFlat, Vector3.up);
            }

            if (hum.StartAttack(swimmer, false))
            {
                weapon.m_lastAttackTime = Time.time;
                if (TimeSinceAttackingField != null) TimeSinceAttackingField.SetValue(ai, 0f);
            }
        }

        public static bool TrySteerSalazarOrPlayerBoat(
            NaglfarShipController nag,
            BaseAI ai,
            Vector3 targetWorldPos,
            float stopDist,
            bool run,
            out bool reached)
        {
            reached = false;
            if (nag == null || ai == null) return false;

            SalazarWaterRunner runner = ai.GetComponent<SalazarWaterRunner>();
            if (runner != null && runner.IsLeapingOrPending)
            {
                ai.StopMoving();
                reached = false;
                return true;
            }

            NaglfarCrewMember crew = ai.GetComponent<NaglfarCrewMember>();
            Ship assignedBoat = (crew != null) ? crew.GetAssignedBoat() : null;

            // DOMAIN A: Running on the living ocean waves (Captain Salazar mode!)
            if (runner != null && runner.IsOnOpenWater)
            {
                return SteerOnOpenWater(nag, ai, runner, crew, assignedBoat, stopDist, out reached);
            }

            // DOMAIN B: Boarder fighting or guarding on a player boat!
            if (assignedBoat != null && ((runner != null && runner.IsBoardedOnBoat) || !nag.IsPointInsideOnboardVolume(ai.transform.position)))
            {
                return SteerOnPlayerBoat(nag, ai, runner, crew, assignedBoat, targetWorldPos, stopDist, run, out reached);
            }

            return false;
        }

        private static bool SteerOnPlayerBoat(
            NaglfarShipController nag,
            BaseAI ai,
            SalazarWaterRunner runner,
            NaglfarCrewMember crew,
            Ship boat,
            Vector3 targetWorldPos,
            float stopDist,
            bool run,
            out bool reached)
        {
            reached = false;
            BoatExtents ext = GetBoatExtents(boat);
            Vector3 myWorld = ai.transform.position;
            Vector3 localMe = boat.transform.InverseTransformPoint(myWorld);

            int slot = (crew != null) ? crew.SlotIndex : 0;
            float guardZ = (((slot & 1) == 0) ? 1f : -1f) * Mathf.Clamp(ext.WalkHalfZ * 0.40f, 0.85f, 2.80f);
            Vector3 guardWorld = boat.transform.TransformPoint(new Vector3(0f, ext.DefaultDeckY + 0.1f, guardZ));
            if (s_spawnPointField != null)
            {
                s_spawnPointField.SetValue(ai, guardWorld);
            }

            // 1. Is a player fighting right here on THIS boat?
            Player boatPlayer = FindPlayerOnSpecificBoat(boat);
            if (boatPlayer != null)
            {
                Vector3 goalWorld = boatPlayer.transform.position;
                Vector3 dxz = goalWorld - myWorld;
                dxz.y = 0f;
                float slotStop = ((slot & 1) == 0) ? 1.20f : 1.50f;
                float thresh = Mathf.Max(stopDist, slotStop);
                if (dxz.magnitude <= thresh && Mathf.Abs(goalWorld.y - myWorld.y) < 2.25f)
                {
                    ai.StopMoving();
                    Character ch = ai.GetComponent<Character>();
                    if (ch != null && dxz.sqrMagnitude > 0.005f) ch.SetLookDir(dxz.normalized, 0f);
                    reached = true;
                    return true;
                }

                Vector3 localGoal = ClampToTaperedBoatDeck(boat.transform.InverseTransformPoint(goalWorld), ext);
                Vector3 localNext = AvoidCentralBoatMast(localMe, localGoal, ext);

                return MoveAlongLocalBoatPoint(ai, boat.transform, myWorld, localNext, true, out reached);
            }

            // 2. Did the player jump into the ocean OR climb onto ANOTHER player boat (Screenshot 2!)?
            //    Immediately leap off this boat onto the ocean waves & sprint across the water after them!
            Ship otherBoat;
            Player offNagTarget = FindOffNaglfarOceanTarget(nag, myWorld, out otherBoat);
            if (offNagTarget != null && runner != null)
            {
                Vector3 tPos = offNagTarget.transform.position;
                float tWaveY = Floating.GetLiquidLevel(tPos, 1f, LiquidType.All);
                bool validOffBoatTarget = (otherBoat != null && otherBoat != boat) ||
                                          (otherBoat == null && tPos.y <= tWaveY + 0.58f && !IsPointInsideBoatCombatVolume(boat, tPos));
                if (validOffBoatTarget)
                {
                    if (crew != null && otherBoat != null && otherBoat != boat)
                    {
                        crew.SetAssignedBoat(otherBoat);
                    }

                    Vector3 tLocal = boat.transform.InverseTransformPoint(tPos);

                    // If the swimmer is clinging right against the gunwale (< 1.75m), step right to the facing rail edge to slash down at them,
                    // then leap onto the waves if they swim out or remain off-boat!
                    Vector3 flatToTarget = tPos - myWorld;
                    flatToTarget.y = 0f;
                    if (otherBoat == null && flatToTarget.magnitude <= 1.65f && !runner.CanStartLeap())
                    {
                        Vector3 railGoal = ClampToTaperedBoatDeck(new Vector3(tLocal.x, localMe.y, tLocal.z), ext);
                        return MoveAlongLocalBoatPoint(ai, boat.transform, myWorld, AvoidCentralBoatMast(localMe, railGoal, ext), true, out reached);
                    }

                    if (runner.CanStartLeap())
                    {
                        Vector3 toNag = nag.transform.position - boat.transform.position;
                        toNag.y = 0f;
                        float nagLocalSide = Vector3.Dot(toNag, boat.transform.right);
                        bool nagClose = toNag.sqrMagnitude <= (ext.HullHalfX + 21.0f) * (ext.HullHalfX + 21.0f);

                        // Pick the side toward the player unless that side is wedged right against Naglfar's 28cm dock gap!
                        float jumpSide = (tLocal.x >= 0f) ? 1f : -1f;
                        if (nagClose && (jumpSide * nagLocalSide) > 0f)
                        {
                            jumpSide = (nagLocalSide >= 0f) ? -1f : 1f;
                        }

                        float dropX = jumpSide * (ext.HullHalfX + 1.40f);
                        float dropZ = Mathf.Clamp(tLocal.z + (((slot & 1) == 0) ? 0.45f : -0.45f), -ext.WalkHalfZ, ext.WalkHalfZ);
                        Vector3 dropWorld = boat.transform.TransformPoint(new Vector3(dropX, 0f, dropZ));
                        if (!IsForbiddenShoreOrTooFar(nag, dropWorld, MaxSalazarRadiusFromNaglfar - 1.0f))
                        {
                            runner.BeginArcLeapToWater(dropWorld, 0f, 0.54f, 1.55f);
                            ai.StopMoving();
                            reached = false;
                            return true;
                        }
                    }
                }
            }

            // 3. Player climbed onto Naglfar -> leap straight back onto Naglfar's facing Main Waist!
            if (nag.HasPlayerOnboard() && runner != null && runner.CanStartLeap())
            {
                if (crew != null)
                {
                    crew.SetAssignedBoat(null);
                    crew.IsWaterPursuitDeployed = false;
                }
                Vector3 localOnNag = nag.transform.InverseTransformPoint(myWorld);
                float landSide = (localOnNag.x >= 0f) ? 1f : -1f;
                float landZ = ((slot & 1) == 0) ? 1.60f : -1.60f;
                Vector3 nagDeckLand = new Vector3(landSide * 8.20f, NaglfarGalleonBuilder.MainDeckY + 0.12f, landZ);
                runner.BeginArcLeap(nag.transform, nagDeckLand, 0f, 0.86f, 4.25f);
                ai.StopMoving();
                reached = false;
                return true;
            }

            // 4. Otherwise (escaped onto dry land): hold & guard the captured player boat in ambush!
            Vector3 localGuard = new Vector3(0f, localMe.y, guardZ);
            Vector3 guardNext = AvoidCentralBoatMast(localMe, localGuard, ext);
            Vector3 guardWorldPt = boat.transform.TransformPoint(guardNext);
            Vector3 gDelta = guardWorldPt - myWorld;
            gDelta.y = 0f;
            if (gDelta.sqrMagnitude <= 0.20f)
            {
                ai.StopMoving();
                Character ch = ai.GetComponent<Character>();
                if (ch != null)
                {
                    Vector3 look = nag.transform.position - myWorld;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f) ch.SetLookDir(look.normalized, 0f);
                }
                reached = true;
                return true;
            }

            return MoveAlongLocalBoatPoint(ai, boat.transform, myWorld, guardNext, false, out reached);
        }

        private static Vector3 AvoidCentralBoatMast(Vector3 me, Vector3 goal, BoatExtents ext)
        {
            bool crossingMastZ = (me.z * goal.z < 0f) || (Mathf.Abs(me.z) < 0.85f) || (Mathf.Abs(goal.z) < 0.72f);
            if (crossingMastZ && Mathf.Abs(me.x) < 0.78f && Mathf.Abs(goal.x) < 0.78f)
            {
                float passSide = (me.x >= 0f) ? 1f : -1f;
                float safeX = passSide * Mathf.Clamp(0.88f, 0.72f, ext.WalkHalfX);
                return new Vector3(safeX, goal.y, Mathf.Lerp(me.z, goal.z, 0.55f));
            }
            return goal;
        }

        private static bool MoveAlongLocalBoatPoint(
            BaseAI ai,
            Transform boatTf,
            Vector3 myWorld,
            Vector3 localSteer,
            bool run,
            out bool reached)
        {
            Vector3 steerWorld = boatTf.TransformPoint(localSteer);
            Vector3 dir = steerWorld - myWorld;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.04f)
            {
                ai.StopMoving();
                reached = true;
                return true;
            }
            dir.Normalize();
            ai.MoveTowards(dir, run);
            reached = false;
            return true;
        }

        private static bool SteerOnOpenWater(
            NaglfarShipController nag,
            BaseAI ai,
            SalazarWaterRunner runner,
            NaglfarCrewMember crew,
            Ship assignedBoat,
            float stopDist,
            out bool reached)
        {
            reached = false;
            Vector3 myPos = ai.transform.position;
            int slot = (crew != null) ? crew.SlotIndex : 0;

            // 1. Check for ANY off-Naglfar ocean target (either swimming in the water OR standing on another player boat!)
            Ship targetBoat;
            Player oceanTarget = FindOffNaglfarOceanTarget(nag, myPos, out targetBoat);

            if (oceanTarget != null && targetBoat == null)
            {
                // Target is SWIMMING in the ocean -> sprint across the waves & flank them at ~0.92m so melee swings slice straight down into them!
                Vector3 sPos = oceanTarget.transform.position;
                Vector3 toSwim = sPos - myPos;
                toSwim.y = 0f;
                float flatDist = toSwim.magnitude;
                bool isMarksman = (crew != null && crew.Role == NaglfarCrewRole.Marksman);
                float engageDist = isMarksman ? 9.0f : 0.92f;

                if (flatDist <= engageDist)
                {
                    ai.StopMoving();
                    Character ch = ai.GetComponent<Character>();
                    if (ch != null && flatDist > 0.04f)
                    {
                        Vector3 look = toSwim / flatDist;
                        ch.SetLookDir(look, 0f);
                    }
                    reached = true;
                    return true;
                }

                // Slight ±24 deg lateral spread when closing inside 4m so two water-runners flank the swimmer instead of stacking in one spot!
                Vector3 approachGoal = sPos;
                if (!isMarksman && flatDist > 0.95f && flatDist < 5.0f)
                {
                    Vector3 fwd = toSwim / flatDist;
                    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                    float sideSign = ((slot & 1) == 0) ? 1f : -1f;
                    approachGoal = sPos - fwd * 0.72f + right * (sideSign * 0.46f);
                }

                Vector3 moveDir = ComputeHullSafeWaterDir(nag, assignedBoat, myPos, approachGoal);
                Vector3 probe = myPos + moveDir * 1.75f;
                if (IsForbiddenShoreOrTooFar(nag, probe, MaxSalazarRadiusFromNaglfar))
                {
                    ai.StopMoving();
                    reached = true;
                    return true;
                }

                ai.MoveTowards(moveDir, true);
                reached = false;
                return true;
            }

            // If target climbed onto a player boat (Screenshot 2!), sprint across the waves to THAT boat and arc-jump aboard it!
            Ship destinationBoat = (oceanTarget != null && targetBoat != null) ? targetBoat : assignedBoat;
            if (crew != null && destinationBoat != null && assignedBoat != destinationBoat)
            {
                crew.SetAssignedBoat(destinationBoat);
            }

            // 2. Sprint across the ocean waves to destinationBoat (or back to Naglfar) & physically arc-jump onto deck!
            if (destinationBoat != null)
            {
                BoatExtents ext = GetBoatExtents(destinationBoat);
                Vector3 toNag = nag.transform.position - destinationBoat.transform.position;
                toNag.y = 0f;
                float nagLocalSide = Vector3.Dot(toNag, destinationBoat.transform.right);
                bool dockedCloseToNag = toNag.sqrMagnitude <= (ext.HullHalfX + 21.0f) * (ext.HullHalfX + 21.0f);

                Vector3 localOnBoat = destinationBoat.transform.InverseTransformPoint(myPos);
                int boardSide = (localOnBoat.x >= 0f) ? 1 : -1;
                // If docked snug alongside Naglfar, always vault over the sea-facing outer gunwale instead of squeezing into the 28cm gap!
                if (dockedCloseToNag && ((float)boardSide * nagLocalSide) > 0f)
                {
                    boardSide = (nagLocalSide >= 0f) ? -1 : 1;
                }

                float pickupZ = (((slot & 1) == 0) ? 1f : -1f) * Mathf.Clamp(ext.WalkHalfZ * 0.34f, 0.95f, 2.35f);
                float pickupAbsX = ext.HullHalfX + 1.70f;
                Vector3 pickupWorld = destinationBoat.transform.TransformPoint(new Vector3((float)boardSide * pickupAbsX, 0f, pickupZ));

                Vector3 toPickup = pickupWorld - myPos;
                toPickup.y = 0f;
                // Only launch once cleanly outside the outer gunwale contour (Mathf.Abs(localOnBoat.x) >= ext.HullHalfX + 0.80f) and aligned with the waist!
                if (toPickup.magnitude <= 1.85f &&
                    Mathf.Abs(localOnBoat.x) >= ext.HullHalfX + 0.80f &&
                    Mathf.Abs(localOnBoat.z) <= ext.WalkHalfZ + 1.15f &&
                    runner.CanStartLeap())
                {
                    Vector3 landLocal = ComputeBoatDeckLandingLocal(destinationBoat, slot, boardSide);
                    float lift = ComputeBoatBoardingArcLift(destinationBoat, myPos, landLocal);
                    float dur = Mathf.Clamp(0.60f + lift * 0.065f, 0.68f, 0.84f);
                    runner.BeginArcLeap(destinationBoat.transform, landLocal, 0f, dur, lift);
                    ai.StopMoving();
                    reached = false;
                    return true;
                }

                Vector3 dir = ComputeHullSafeWaterDir(nag, destinationBoat, myPos, pickupWorld);
                ai.MoveTowards(dir, true);
                reached = false;
                return true;
            }

            // Home ship is Naglfar itself: sprint around hull to nearest clear boarding side & leap smoothly onto the 76m Main Waist!
            Vector3 localOnNag = nag.transform.InverseTransformPoint(myPos);
            int prefSide = (localOnNag.x >= 0f) ? 1 : -1;
            float ladderZ = 0f;

            if (nag.IsChained() && nag.HookedShip != null && prefSide == nag.BridgeSide)
            {
                BoatExtents hookedExt = GetBoatExtents(nag.HookedShip);
                if (hookedExt.HullHalfZ > 14.4f)
                {
                    prefSide = -nag.BridgeSide;
                    ladderZ = 0f;
                }
                else
                {
                    ladderZ = (localOnNag.z >= 0f ? 1f : -1f) * Mathf.Clamp(hookedExt.HullHalfZ + 1.8f, 4.2f, 15.6f);
                }
            }

            Vector3 nagPickupWorld = nag.transform.TransformPoint(new Vector3((float)prefSide * 15.20f, 0f, ladderZ));
            Vector3 toNagPickup = nagPickupWorld - myPos;
            toNagPickup.y = 0f;
            if (toNagPickup.magnitude <= 2.15f && Mathf.Abs(localOnNag.x) >= 13.60f && runner.CanStartLeap())
            {
                if (crew != null) crew.IsWaterPursuitDeployed = false;
                Vector3 nagDeckLand = new Vector3((float)prefSide * 8.20f, NaglfarGalleonBuilder.MainDeckY + 0.12f, ladderZ);
                runner.BeginArcLeap(nag.transform, nagDeckLand, 0f, 0.86f, 4.25f);
                ai.StopMoving();
                reached = false;
                return true;
            }

            Vector3 nagSteerDir = ComputeHullSafeWaterDir(nag, nag.HookedShip, myPos, nagPickupWorld);
            ai.MoveTowards(nagSteerDir, true);
            reached = false;
            return true;
        }

        private static Vector3 ComputeHullSafeWaterDir(
            NaglfarShipController nag,
            Ship extraBoat,
            Vector3 fromWorld,
            Vector3 goalWorld)
        {
            Vector3 steerTarget = goalWorld;

            if (nag != null)
            {
                Vector3 lf = nag.transform.InverseTransformPoint(fromWorld);
                Vector3 lg = nag.transform.InverseTransformPoint(steerTarget);
                const float nagPadX = 14.70f;
                const float nagPadZ = 41.00f;

                bool crossesHullX = (lf.x * lg.x < 0f) && (Mathf.Abs(lf.z) < nagPadZ || Mathf.Abs(lg.z) < nagPadZ);
                bool insideEndCorridor = Mathf.Abs(lf.x) < nagPadX - 0.35f && Mathf.Abs(lf.z) < nagPadZ;
                if (crossesHullX || insideEndCorridor)
                {
                    float goBowOrStern = ((lf.z + lg.z) >= 0f) ? (nagPadZ + 1.5f) : -(nagPadZ + 1.5f);
                    float sideX = (lf.x >= 0f ? 1f : -1f) * (nagPadX + 0.8f);
                    steerTarget = nag.transform.TransformPoint(new Vector3(sideX, 0f, goBowOrStern));
                }
            }

            if (extraBoat != null)
            {
                BoatExtents ext = GetBoatExtents(extraBoat);
                Vector3 bf = extraBoat.transform.InverseTransformPoint(fromWorld);
                Vector3 bg = extraBoat.transform.InverseTransformPoint(steerTarget);
                float padX = ext.HullHalfX + 1.55f;
                float padZ = ext.HullHalfZ + 1.45f;

                bool crossesBoatX = (bf.x * bg.x < 0f) && (Mathf.Abs(bf.z) < padZ || Mathf.Abs(bg.z) < padZ);
                bool insideBoatOverhang = Mathf.Abs(bf.x) < padX - 0.35f && Mathf.Abs(bf.z) < padZ - 0.45f;
                if (crossesBoatX)
                {
                    float endZ = ((bf.z + bg.z) >= 0f) ? (padZ + 0.9f) : -(padZ + 0.9f);
                    float sideX = (bf.x >= 0f ? 1f : -1f) * padX;
                    steerTarget = extraBoat.transform.TransformPoint(new Vector3(sideX, 0f, endZ));
                }
                else if (insideBoatOverhang)
                {
                    float sideX = (bf.x >= 0f ? 1f : -1f) * padX;
                    steerTarget = extraBoat.transform.TransformPoint(new Vector3(sideX, 0f, bf.z));
                }
            }

            Vector3 dir = steerTarget - fromWorld;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return Vector3.forward;
            return dir.normalized;
        }
    }

    /// <summary>
    /// Proactively drives water pursuit, secondary-boat pursuit, and downward swimmer melee attacks every AI tick.
    /// </summary>
    [HarmonyPatch(typeof(MonsterAI), "UpdateAI")]
    public static class Patch_MonsterAI_UpdateAI_SalazarPursuit
    {
        public static void Postfix(MonsterAI __instance, float dt)
        {
            SalazarWaterAndBoardingSystem.PostTickMonsterAI(__instance, dt);
        }
    }

    /// <summary>
    /// Fixes vanilla BaseAI.IsLookingAt failing against submerged swimming players (where MonsterAI aims LookAt at GetTopPoint()
    /// horizontally, then checks IsLookingAt against feet transform.position 1.45m underwater = 74 deg vertical angle > m_aiAttackMaxAngle!).
    /// </summary>
    [HarmonyPatch(typeof(BaseAI), "IsLookingAt")]
    public static class Patch_BaseAI_IsLookingAt_NaglfarWaterPitchFix
    {
        public static void Postfix(BaseAI __instance, Vector3 point, float minAngle, bool inverted, ref bool __result)
        {
            if (__result || __instance == null) return;
            if (__instance.GetComponent<NaglfarCrewMember>() == null &&
                __instance.GetComponent<AdmiralMorgrimBossController>() == null)
            {
                return;
            }

            Vector3 myPos = __instance.transform.position;
            if (Mathf.Abs(point.y - myPos.y) > 3.6f) return;

            Vector3 flatToPoint = point - myPos;
            flatToPoint.y = 0f;
            float flatSq = flatToPoint.sqrMagnitude;
            if (flatSq > 20.25f) return; // <= 4.5m

            if (flatSq < 0.02f)
            {
                __result = !inverted;
                return;
            }

            Vector3 flatFwd = __instance.transform.forward;
            flatFwd.y = 0f;
            if (flatFwd.sqrMagnitude < 0.001f) return;

            float horizAngle = Vector3.Angle(flatFwd.normalized, flatToPoint.normalized);
            bool lookingHoriz = horizAngle <= Mathf.Max(minAngle, 38f);
            __result = inverted ? !lookingHoriz : lookingHoriz;
        }
    }

    /// <summary>
    /// Tilts Naglfar crew & Morgrim melee sword/axe swings diagonally downward through submerged swimming players
    /// (both when standing on the ocean surface above a swimmer AND when slashing down from a boat deck over the gunwale!),
    /// keeping attackOrigin strictly above the swimmer's capsule top so Unity SphereCast never triggers ClosestPoint==Origin dot-0 rejection!
    /// </summary>
    public struct NaglfarMeleeReachState
    {
        public bool Modified;
        public float OrigRange;
        public float OrigHeight;
        public float OrigRayWidth;
        public bool OrigHitThroughWalls;
    }

    [HarmonyPatch(typeof(Attack), "DoMeleeAttack")]
    public static class Patch_Attack_DoMeleeAttack_NaglfarWaterReach
    {
        internal static readonly FieldInfo AttackCharField = AccessTools.Field(typeof(Attack), "m_character");
        internal static readonly FieldInfo HitThroughWallsField = AccessTools.Field(typeof(Attack), "m_hitThroughWalls");

        internal static Character ResolveLowMeleeTarget(Humanoid attacker)
        {
            if (attacker == null) return null;
            if (attacker.GetComponent<NaglfarCrewMember>() == null &&
                attacker.GetComponent<AdmiralMorgrimBossController>() == null)
            {
                return null;
            }

            MonsterAI ai = attacker.GetComponent<MonsterAI>();
            Character target = (ai != null && SalazarWaterAndBoardingSystem.TargetCreatureField != null)
                ? (Character)SalazarWaterAndBoardingSystem.TargetCreatureField.GetValue(ai)
                : null;

            if (target == null || target.IsDead())
            {
                NaglfarShipController nag = NaglfarWorldDirector.ActiveShip;
                if (nag != null)
                {
                    target = SalazarWaterAndBoardingSystem.FindSwimmingPlayerInCombatWater(
                        nag, attacker.transform.position, SalazarWaterAndBoardingSystem.MaxSalazarRadiusFromNaglfar);
                }
            }
            if (target == null || target.IsDead()) return null;

            Vector3 atkPos = attacker.transform.position;
            Vector3 tgtCenter = target.GetCenterPoint();
            Vector3 flat = tgtCenter - atkPos;
            flat.y = 0f;
            if (flat.sqrMagnitude > 11.5f) return null; // <= ~3.4m horizontal reach

            // Apply downward water/gunwale reach whenever target's body center is lower than attacker's chest!
            if (tgtCenter.y < atkPos.y + 0.45f)
            {
                return target;
            }
            return null;
        }

        public static void Prefix(Attack __instance, ref NaglfarMeleeReachState __state)
        {
            __state = new NaglfarMeleeReachState();
            if (__instance == null || AttackCharField == null) return;

            Humanoid attacker = (Humanoid)AttackCharField.GetValue(__instance);
            Character lowTarget = ResolveLowMeleeTarget(attacker);
            if (lowTarget == null) return;

            __state.Modified = true;
            __state.OrigRange = __instance.m_attackRange;
            __state.OrigHeight = __instance.m_attackHeight;
            __state.OrigRayWidth = __instance.m_attackRayWidth;
            __state.OrigHitThroughWalls = (HitThroughWallsField != null) && (bool)HitThroughWallsField.GetValue(__instance);

            // Keep SphereCast origin >= 0.45m ABOVE the swimmer's capsule top so radius 0.36m never starts overlapping inside the capsule!
            float minOriginY = lowTarget.GetTopPoint().y + 0.45f;
            float neededHeight = minOriginY - attacker.transform.position.y;
            __instance.m_attackHeight = Mathf.Clamp(Mathf.Max(__instance.m_attackHeight, neededHeight), 0.55f, 1.45f);
            __instance.m_attackRayWidth = Mathf.Clamp(Mathf.Max(__instance.m_attackRayWidth, 0.35f), 0.30f, 0.38f);

            Vector3 estOrigin = attacker.transform.position + Vector3.up * __instance.m_attackHeight;
            float distToCenter = Vector3.Distance(estOrigin, lowTarget.GetCenterPoint());
            __instance.m_attackRange = Mathf.Clamp(Mathf.Max(__instance.m_attackRange, distToCenter + 1.05f), 2.35f, 3.45f);

            // Allow downward gunwale slashes to reach a swimmer clinging right outside the boat's hull (boats already take 0 crew damage!)
            if (HitThroughWallsField != null)
            {
                HitThroughWallsField.SetValue(__instance, true);
            }
        }

        public static void Postfix(Attack __instance, NaglfarMeleeReachState __state)
        {
            if (!__state.Modified || __instance == null) return;
            __instance.m_attackRange = __state.OrigRange;
            __instance.m_attackHeight = __state.OrigHeight;
            __instance.m_attackRayWidth = __state.OrigRayWidth;
            if (HitThroughWallsField != null)
            {
                HitThroughWallsField.SetValue(__instance, __state.OrigHitThroughWalls);
            }
        }
    }

    [HarmonyPatch(typeof(Attack), "GetMeleeAttackDir")]
    public static class Patch_Attack_GetMeleeAttackDir_NaglfarWaterAim
    {
        public static void Postfix(Attack __instance, ref Transform originJoint, ref Vector3 attackDir)
        {
            if (__instance == null || Patch_Attack_DoMeleeAttack_NaglfarWaterReach.AttackCharField == null) return;

            Humanoid attacker = (Humanoid)Patch_Attack_DoMeleeAttack_NaglfarWaterReach.AttackCharField.GetValue(__instance);
            Character lowTarget = Patch_Attack_DoMeleeAttack_NaglfarWaterReach.ResolveLowMeleeTarget(attacker);
            if (lowTarget == null) return;

            Vector3 basePos = (originJoint != null) ? originJoint.position : attacker.transform.position;
            Vector3 castStart = basePos + Vector3.up * __instance.m_attackHeight;
            Vector3 aimTarget = lowTarget.GetCenterPoint();
            Vector3 dir = aimTarget - castStart;
            if (dir.sqrMagnitude > 0.001f)
            {
                attackDir = dir.normalized;
            }
        }
    }
}
