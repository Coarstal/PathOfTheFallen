using System;
using System.Collections.Generic;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Bridges Admiral Morgrim's attacks directly into PathOfTheFallen's 6 Combat Injury debuffs
    /// (SE_CEO_Injury_Bleeding, Hamstrung, ArmorSunder, Winded, EitrBurn, Rot),
    /// with standalone fallback StatusEffects under the exact same stable names when Pirates runs standalone.
    /// Also registers SE_Naglfar_HookSlow (-30% move speed for 2.6s) for the Drowned Boarder's Iron Hook sweep.
    /// </summary>
    public static class PathOfTheFallenDebuffBridge
    {
        public const string EffectBleeding = "SE_CEO_Injury_Bleeding";
        public const string EffectHamstrung = "SE_CEO_Injury_Hamstrung";
        public const string EffectArmorSunder = "SE_CEO_Injury_ArmorSunder";
        public const string EffectWinded = "SE_CEO_Injury_Winded";
        public const string EffectEitrBurn = "SE_CEO_Injury_EitrBurn";
        public const string EffectRot = "SE_CEO_Injury_Rot";
        public const string EffectHookSlow = "SE_Naglfar_HookSlow";

        private static readonly int[] s_potfDebuffHashes = new int[]
        {
            EffectBleeding.GetStableHashCode(),
            EffectHamstrung.GetStableHashCode(),
            EffectArmorSunder.GetStableHashCode(),
            EffectWinded.GetStableHashCode(),
            EffectEitrBurn.GetStableHashCode(),
            EffectRot.GetStableHashCode()
        };

        private static readonly int s_hookSlowHash = EffectHookSlow.GetStableHashCode();
        private static readonly Dictionary<string, Sprite> s_iconCache = new Dictionary<string, Sprite>();

        public static void EnsureRegisteredInObjectDB(ObjectDB odb)
        {
            if (odb == null || odb.m_StatusEffects == null) return;

            if (odb.GetStatusEffect(s_hookSlowHash) == null)
            {
                SE_PirateHookSlow hookSe = ScriptableObject.CreateInstance<SE_PirateHookSlow>();
                hookSe.name = EffectHookSlow;
                hookSe.m_name = "$pir_se_hook_slow";
                hookSe.m_tooltip = "$pir_se_hook_slow_tip";
                hookSe.m_icon = GetOrCreateDebuffIcon("hook", new Color(0.55f, 0.78f, 0.74f, 1f));
                hookSe.m_ttl = 2.6f;
                hookSe.m_flashIcon = true;
                hookSe.m_cooldownIcon = true;
                odb.m_StatusEffects.Add(hookSe);
            }

            RegisterFallbackIfMissing<SE_PirateFallbackBleeding>(odb, EffectBleeding, s_potfDebuffHashes[0],
                "$pir_potf_bleed", "$pir_potf_bleed_tip", 10f, new Color(0.88f, 0.18f, 0.22f, 1f));
            RegisterFallbackIfMissing<SE_PirateFallbackHamstrung>(odb, EffectHamstrung, s_potfDebuffHashes[1],
                "$pir_potf_hamstrung", "$pir_potf_hamstrung_tip", 8f, new Color(0.88f, 0.56f, 0.20f, 1f));
            RegisterFallbackIfMissing<SE_PirateFallbackArmorSunder>(odb, EffectArmorSunder, s_potfDebuffHashes[2],
                "$pir_potf_sunder", "$pir_potf_sunder_tip", 14f, new Color(0.72f, 0.76f, 0.84f, 1f));
            RegisterFallbackIfMissing<SE_PirateFallbackWinded>(odb, EffectWinded, s_potfDebuffHashes[3],
                "$pir_potf_winded", "$pir_potf_winded_tip", 11f, new Color(0.32f, 0.78f, 0.88f, 1f));
            RegisterFallbackIfMissing<SE_PirateFallbackEitrBurn>(odb, EffectEitrBurn, s_potfDebuffHashes[4],
                "$pir_potf_eitrburn", "$pir_potf_eitrburn_tip", 10f, new Color(0.66f, 0.30f, 0.92f, 1f));
            RegisterFallbackIfMissing<SE_PirateFallbackRot>(odb, EffectRot, s_potfDebuffHashes[5],
                "$pir_potf_rot", "$pir_potf_rot_tip", 14f, new Color(0.34f, 0.76f, 0.28f, 1f));
        }

        private static void RegisterFallbackIfMissing<T>(
            ObjectDB odb,
            string effectName,
            int effectHash,
            string nameToken,
            string tipToken,
            float ttl,
            Color accent) where T : StatusEffect
        {
            if (odb.GetStatusEffect(effectHash) != null) return;
            T se = ScriptableObject.CreateInstance<T>();
            se.name = effectName;
            se.m_name = nameToken;
            se.m_tooltip = tipToken;
            se.m_icon = GetOrCreateDebuffIcon(effectName, accent);
            se.m_ttl = ttl;
            se.m_flashIcon = true;
            se.m_cooldownIcon = true;
            se.m_category = "PotFCombatInjury";
            se.m_startMessageType = MessageHud.MessageType.TopLeft;
            se.m_startMessage = nameToken;
            odb.m_StatusEffects.Add(se);
        }

        public static void InflictRandomMorgrimDebuff(Player target)
        {
            if (target == null || target.IsDead()) return;

            NaglfarShipController activeShip = NaglfarWorldDirector.ActiveShip;
            bool weakenedByBarrels = (activeShip != null && activeShip.IsBossWeakenedByBarrels());
            float debuffChance = weakenedByBarrels ? 0.25f : 0.50f;
            if (UnityEngine.Random.value >= debuffChance) return;

            if (ObjectDB.instance != null) EnsureRegisteredInObjectDB(ObjectDB.instance);

            SEMan seman = target.GetSEMan();
            if (seman == null) return;

            int startIdx = UnityEngine.Random.Range(0, s_potfDebuffHashes.Length);
            int chosenHash = s_potfDebuffHashes[startIdx];
            for (int i = 0; i < s_potfDebuffHashes.Length; i++)
            {
                int candidate = s_potfDebuffHashes[(startIdx + i) % s_potfDebuffHashes.Length];
                if (!seman.HaveStatusEffect(candidate))
                {
                    chosenHash = candidate;
                    break;
                }
            }
            seman.AddStatusEffect(chosenHash, true, 0, 0f);
        }

        public static void InflictBoarderHookSlow(Player target)
        {
            if (target == null || target.IsDead()) return;
            if (ObjectDB.instance != null) EnsureRegisteredInObjectDB(ObjectDB.instance);

            SEMan seman = target.GetSEMan();
            if (seman != null)
            {
                seman.AddStatusEffect(s_hookSlowHash, true, 0, 0f);
            }
        }

        private static Sprite GetOrCreateDebuffIcon(string key, Color accent)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            Sprite cached;
            if (s_iconCache.TryGetValue(key, out cached) && cached != null) return cached;

            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color bg = new Color(0.06f, 0.09f, 0.10f, 0.92f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - 31.5f) / 30f;
                    float dy = (y - 31.5f) / 30f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 0.96f) tex.SetPixel(x, y, clear);
                    else if (r > 0.84f) tex.SetPixel(x, y, accent);
                    else
                    {
                        bool glyph = (Mathf.Abs(dx + dy * 0.65f) < 0.14f && r < 0.64f) ||
                                     (Mathf.Abs(dx - dy * 0.65f) < 0.10f && dy < 0.15f && r < 0.56f);
                        tex.SetPixel(x, y, glyph ? accent : bg);
                    }
                }
            }
            tex.Apply();
            Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 100f);
            s_iconCache[key] = sp;
            return sp;
        }
    }

    public class SE_PirateHookSlow : StatusEffect
    {
        public override void ModifySpeed(float baseSpeed, ref float speed, Character character, Vector3 dir)
        {
            speed = Mathf.Max(0.75f, speed - baseSpeed * 0.30f);
        }
    }

    public class SE_PirateFallbackBleeding : StatusEffect
    {
        private float m_tick = 1.0f;
        public override void UpdateStatusEffect(float dt)
        {
            base.UpdateStatusEffect(dt);
            if (m_character == null || m_character.IsDead()) return;
            Player p = m_character as Player;
            if (p != null && p != Player.m_localPlayer) return;

            m_tick -= dt;
            if (m_tick <= 0f)
            {
                m_tick = 1.0f;
                float loss = 2.5f + m_character.GetMaxHealth() * 0.012f;
                if (m_character.IsRunning() || m_character.InDodge()) loss *= 1.75f;
                float cur = m_character.GetHealth();
                if (cur > loss + 1f)
                {
                    m_character.SetHealth(cur - loss);
                    if (DamageText.instance != null)
                        DamageText.instance.ShowText(DamageText.TextType.Normal, m_character.GetTopPoint(), loss, true);
                }
            }
        }
    }

    public class SE_PirateFallbackHamstrung : StatusEffect
    {
        public override void ModifySpeed(float baseSpeed, ref float speed, Character character, Vector3 dir)
        {
            speed = Mathf.Max(0.6f, speed - baseSpeed * 0.25f);
        }
        public override void ModifyJumpStaminaUsage(float baseStaminaUse, ref float staminaUse)
        {
            staminaUse += baseStaminaUse * 0.30f;
        }
        public override void ModifyDodgeStaminaUsage(float baseStaminaUse, ref float staminaUse)
        {
            staminaUse += baseStaminaUse * 0.30f;
        }
    }

    public class SE_PirateFallbackArmorSunder : StatusEffect
    {
        public override void ModifyArmorMods(ref float armor) { armor *= 0.70f; }
    }

    public class SE_PirateFallbackWinded : StatusEffect
    {
        public override void ModifyStaminaRegen(ref float staminaRegen) { staminaRegen *= 0.50f; }
    }

    public class SE_PirateFallbackEitrBurn : StatusEffect
    {
        public override void ModifyEitrRegen(ref float eitrRegen) { eitrRegen *= 0.60f; }
    }

    public class SE_PirateFallbackRot : StatusEffect
    {
        public override void ModifyHealthRegen(ref float regenMultiplier) { regenMultiplier *= 0.50f; }
    }

    [HarmonyPatch(typeof(ObjectDB), "Awake")]
    public static class Patch_ObjectDB_Awake_PiratesDebuffs
    {
        public static void Postfix(ObjectDB __instance)
        {
            if (PiratesModule.IsActive) PathOfTheFallenDebuffBridge.EnsureRegisteredInObjectDB(__instance);
        }
    }

    [HarmonyPatch(typeof(ObjectDB), "CopyOtherDB")]
    public static class Patch_ObjectDB_CopyOtherDB_PiratesDebuffs
    {
        public static void Postfix(ObjectDB __instance)
        {
            if (PiratesModule.IsActive) PathOfTheFallenDebuffBridge.EnsureRegisteredInObjectDB(__instance);
        }
    }

    /// <summary>
    /// Locks any bone-attached 3D weapon, shield, crossbow, or back-halo prop to exact real-world meter proportions,
    /// completely immune to Valheim's 100x centimeter FBX Armature bone scaling (lossyScale ~105..145 on Skeleton/Draugr rigs),
    /// rotated parent bones, or negative mirrored bone axes.
    /// </summary>
    public class CorsairBoneScaleNormalizer : MonoBehaviour
    {
        public float BaseVisualScale = 1.0f;
        public Vector3 BaseAxisScale = Vector3.one;

        private Transform m_charRoot;

        private void Awake()
        {
            ApplyNormalizedScale();
        }

        private void OnEnable()
        {
            ApplyNormalizedScale();
        }

        private void OnTransformParentChanged()
        {
            m_charRoot = null;
            ApplyNormalizedScale();
        }

        private void Start()
        {
            ApplyNormalizedScale();
        }

        private void LateUpdate()
        {
            ApplyNormalizedScale();
        }

        public void ApplyNormalizedScale()
        {
            if (transform.parent == null) return;

            if (m_charRoot == null)
            {
                Character ch = GetComponentInParent<Character>();
                if (ch != null) m_charRoot = ch.transform;
            }
            // Do not mutate un-instantiated ItemDrop prefabs outside a live Character hierarchy
            if (m_charRoot == null) return;

            float charScale = Mathf.Clamp(Mathf.Abs(m_charRoot.localScale.y), 0.65f, 2.50f);
            float targetX = Mathf.Max(0.005f, charScale * BaseVisualScale * Mathf.Abs(BaseAxisScale.x));
            float targetY = Mathf.Max(0.005f, charScale * BaseVisualScale * Mathf.Abs(BaseAxisScale.y));
            float targetZ = Mathf.Max(0.005f, charScale * BaseVisualScale * Mathf.Abs(BaseAxisScale.z));

            Vector3 curLocal = transform.localScale;
            if (Mathf.Abs(curLocal.x) < 1e-6f || Mathf.Abs(curLocal.y) < 1e-6f || Mathf.Abs(curLocal.z) < 1e-6f)
            {
                curLocal = Vector3.one;
                transform.localScale = curLocal;
            }

            float worldX = transform.TransformVector(Vector3.right).magnitude;
            float worldY = transform.TransformVector(Vector3.up).magnitude;
            float worldZ = transform.TransformVector(Vector3.forward).magnitude;

            if (worldX > 1e-6f && worldY > 1e-6f && worldZ > 1e-6f)
            {
                if (Mathf.Abs(worldX - targetX) > targetX * 0.025f ||
                    Mathf.Abs(worldY - targetY) > targetY * 0.025f ||
                    Mathf.Abs(worldZ - targetZ) > targetZ * 0.025f)
                {
                    transform.localScale = new Vector3(
                        Mathf.Abs(curLocal.x) * (targetX / worldX),
                        Mathf.Abs(curLocal.y) * (targetY / worldY),
                        Mathf.Abs(curLocal.z) * (targetZ / worldZ));
                }
            }
        }
    }

    /// <summary>
    /// Swaps Zaken's Phase-1 and Phase-2 Awakened meshes IN-PLACE on the Character's original SkinnedMeshRenderer
    /// so Unity's Animator NEVER disables or culls its bound SkinnedMeshRenderer (100% immune to T-Pose culling!).
    /// </summary>
    public class ZakenPhaseMeshSwapper : MonoBehaviour
    {
        public SkinnedMeshRenderer TargetSmr;
        public Mesh Phase1Mesh;
        public Material[] Phase1Materials;
        public Mesh Phase2Mesh;
        public Material[] Phase2Materials;
        private bool m_poseLogged;
        private float m_spawnTime;

        private void OnEnable()
        {
            m_spawnTime = Time.time;
        }

        private void LateUpdate()
        {
            if (m_poseLogged || Time.time - m_spawnTime < 0.8f || TargetSmr == null || TargetSmr.bones == null) return;
            m_poseLogged = true;
            try
            {
                string[] want = new string[] { "Hips", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot", "LeftArm", "RightArm" };
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.Append("[ZakenPoseDiag] localPos ");
                Transform root = transform;
                for (int w = 0; w < want.Length; w++)
                {
                    Transform bt = CorsairWeaponAndCostumeBuilder.FindBone(root, want[w]);
                    if (bt != null)
                    {
                        Vector3 lp = root.InverseTransformPoint(bt.position);
                        sb.Append(want[w]).Append("=(").Append(lp.x.ToString("F2")).Append(",").Append(lp.y.ToString("F2")).Append(",").Append(lp.z.ToString("F2")).Append(") ");
                    }
                }
                PiratesModule.LogInfo(sb.ToString());
            }
            catch (Exception) { }
        }

        public void SetAwakenedPhase(bool awakened)
        {
            if (TargetSmr == null) return;
            Mesh desiredMesh = awakened ? Phase2Mesh : Phase1Mesh;
            Material[] desiredMats = awakened ? Phase2Materials : Phase1Materials;
            if (desiredMesh != null && TargetSmr.sharedMesh != desiredMesh)
            {
                TargetSmr.sharedMesh = desiredMesh;
                if (desiredMats != null) TargetSmr.sharedMaterials = desiredMats;
            }
            if (!TargetSmr.enabled) TargetSmr.enabled = true;
        }
    }

    /// <summary>
    /// Live critically-damped secondary cloth physics & automatic leg-capsule collision clearance
    /// for Zaken's 3-bone swallowtail frock coat (CoatUpper, CoatTailL, CoatTailR).
    /// Keeps every sculpted silver button perfectly round while flowing organically in storm wind,
    /// turns, and combat strides with zero calf/boot clipping.
    /// </summary>
    public class ZakenCoatPhysics : MonoBehaviour
    {
        public Transform Hips;
        public Transform KneeL;
        public Transform FootL;
        public Transform KneeR;
        public Transform FootR;

        public Transform CoatUpper;
        public Transform CoatTailL;
        public Transform CoatTailR;

        public Vector3 HipsRight = Vector3.right;
        public Vector3 HipsUp = Vector3.up;
        public Vector3 HipsFwd = Vector3.forward;
        public Vector3 CoatUpperLocalPos;
        public float UnitsPerMeter = 1.0f;

        private float m_upPitch, m_upPitchVel;
        private float m_tlPitch, m_tlPitchVel;
        private float m_trPitch, m_trPitchVel;
        private float m_swayYaw, m_swayYawVel;
        private float m_flareL, m_flareLVel;
        private float m_flareR, m_flareRVel;
        private Vector3 m_prevPos;
        private float m_prevYaw;
        private bool m_hasPrev;
        private float m_phase;

        private void Awake()
        {
            m_phase = UnityEngine.Random.Range(0f, 6.28318f);
        }

        private float ComputeReqBackDeg(Transform legBone, float restDeg, float radiusMeters, float extraDownMeters)
        {
            if (legBone == null || Hips == null) return 0f;
            Vector3 pInHips = Hips.InverseTransformPoint(legBone.position);
            Vector3 rel = (pInHips - CoatUpperLocalPos) / Mathf.Max(1e-5f, UnitsPerMeter);
            float yDown = Mathf.Max(0.10f, -Vector3.Dot(rel, HipsUp) + extraDownMeters);
            float zBack = -Vector3.Dot(rel, HipsFwd) + radiusMeters;
            if (zBack <= 0.01f) return 0f;
            return Mathf.Max(0f, Mathf.Atan2(zBack, yDown) * Mathf.Rad2Deg - restDeg);
        }

        private float ComputeReqBackDegMid(Transform a, Transform b, float t, float restDeg, float radiusMeters)
        {
            if (a == null || b == null || Hips == null) return 0f;
            Vector3 wp = Vector3.Lerp(a.position, b.position, t);
            Vector3 pInHips = Hips.InverseTransformPoint(wp);
            Vector3 rel = (pInHips - CoatUpperLocalPos) / Mathf.Max(1e-5f, UnitsPerMeter);
            float yDown = Mathf.Max(0.10f, -Vector3.Dot(rel, HipsUp));
            float zBack = -Vector3.Dot(rel, HipsFwd) + radiusMeters;
            if (zBack <= 0.01f) return 0f;
            return Mathf.Max(0f, Mathf.Atan2(zBack, yDown) * Mathf.Rad2Deg - restDeg);
        }

        private static void StepSpring(ref float val, ref float vel, float target, float stiffness, float damping, float dt)
        {
            float acc = (target - val) * stiffness - vel * damping;
            vel += acc * dt;
            val += vel * dt;
        }

        private void LateUpdate()
        {
            if (Hips == null || CoatUpper == null || CoatTailL == null || CoatTailR == null) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.045f);
            float t = Time.time + m_phase;

            // Live movement & turn-rate inertia so the coat trails naturally when Zaken charges or pivots!
            Vector3 curPos = transform.position;
            float curYaw = transform.eulerAngles.y;
            float fwdSpeed = 0f;
            float yawRate = 0f;
            if (m_hasPrev)
            {
                Vector3 velW = (curPos - m_prevPos) / dt;
                fwdSpeed = Mathf.Clamp(Vector3.Dot(velW, transform.forward), -6f, 8f);
                yawRate = Mathf.Clamp(Mathf.DeltaAngle(m_prevYaw, curYaw) / dt, -260f, 260f);
            }
            m_prevPos = curPos;
            m_prevYaw = curYaw;
            m_hasPrev = true;

            // Storm-deck wind gusting (organic alive billowing on the cursed galleon!)
            float windBase = 5.0f + 3.2f * Mathf.Sin(t * 1.95f) + 1.6f * Mathf.Sin(t * 4.30f + 1.1f);
            float moveLift = Mathf.Clamp(fwdSpeed * 2.4f, 0f, 15.0f);
            float windYaw = 3.6f * Mathf.Sin(t * 1.45f + 0.7f) + Mathf.Clamp(-yawRate * 0.06f, -12f, 12f);

            // Automatic leg-capsule clearance behind knees, calves & boots (zero poke-through!)
            float reqUpL = Mathf.Max(
                ComputeReqBackDeg(KneeL, 28f, 0.21f, 0f),
                ComputeReqBackDegMid(KneeL, FootL, 0.45f, 30f, 0.23f));
            float reqUpR = Mathf.Max(
                ComputeReqBackDeg(KneeR, 28f, 0.21f, 0f),
                ComputeReqBackDegMid(KneeR, FootR, 0.45f, 30f, 0.23f));
            float targetUp = Mathf.Clamp(Mathf.Max(Mathf.Max(reqUpL, reqUpR), windBase * 0.65f + moveLift * 0.60f), 0f, 38f);

            float reqTL = Mathf.Max(
                ComputeReqBackDegMid(KneeL, FootL, 0.45f, 30f, 0.24f),
                ComputeReqBackDeg(FootL, 30f, 0.24f, -0.02f));
            float reqTR = Mathf.Max(
                ComputeReqBackDegMid(KneeR, FootR, 0.45f, 30f, 0.24f),
                ComputeReqBackDeg(FootR, 30f, 0.24f, -0.02f));

            float waveL = 3.2f * Mathf.Sin(t * 2.65f) + 1.4f * Mathf.Sin(t * 5.10f);
            float waveR = 3.2f * Mathf.Sin(t * 2.65f + 1.85f) + 1.4f * Mathf.Sin(t * 5.10f + 2.3f);
            float targetTL = Mathf.Clamp(Mathf.Max(reqTL - targetUp, windBase * 0.45f + moveLift * 0.45f + waveL), -6f, 36f);
            float targetTR = Mathf.Clamp(Mathf.Max(reqTR - targetUp, windBase * 0.45f + moveLift * 0.45f + waveR), -6f, 36f);
            float targetFlareL = Mathf.Clamp(-1.5f - targetTL * 0.16f + 2.0f * Mathf.Sin(t * 2.1f), -12f, 4f);
            float targetFlareR = Mathf.Clamp( 1.5f + targetTR * 0.16f + 2.0f * Mathf.Sin(t * 2.1f + 1.4f), -4f, 12f);

            // Critically damped springs (stiff enough to clear fast kicks instantly, smooth enough to look like heavy leather!)
            StepSpring(ref m_upPitch, ref m_upPitchVel, targetUp, 110f, 17f, dt);
            StepSpring(ref m_tlPitch, ref m_tlPitchVel, targetTL, 92f, 14f, dt);
            StepSpring(ref m_trPitch, ref m_trPitchVel, targetTR, 92f, 14f, dt);
            StepSpring(ref m_swayYaw, ref m_swayYawVel, windYaw, 48f, 10f, dt);
            StepSpring(ref m_flareL, ref m_flareLVel, targetFlareL, 64f, 12f, dt);
            StepSpring(ref m_flareR, ref m_flareRVel, targetFlareR, 64f, 12f, dt);

            CoatUpper.localRotation = Quaternion.AngleAxis(m_upPitch, HipsRight) * Quaternion.AngleAxis(m_swayYaw * 0.45f, HipsUp);
            CoatTailL.localRotation = Quaternion.AngleAxis(m_tlPitch, HipsRight) * Quaternion.AngleAxis(m_flareL, HipsFwd) * Quaternion.AngleAxis(m_swayYaw * 0.55f, HipsUp);
            CoatTailR.localRotation = Quaternion.AngleAxis(m_trPitch, HipsRight) * Quaternion.AngleAxis(m_flareR, HipsFwd) * Quaternion.AngleAxis(m_swayYaw * 0.55f, HipsUp);
        }
    }

    // ====================================================================
    // 100% FULL-BODY SKINNED 3D PIRATE CHARACTERS & WEAPONS (ZERO SKELETONS, ZERO DRAUGRS, ZERO MUSKETS!)
    // ====================================================================
    public static class CorsairWeaponAndCostumeBuilder
    {
        public const string WpnCutlass = "Naglfar_Wpn_Cutlass";
        public const string WpnAdmiralSabre = "Naglfar_Wpn_AdmiralSabre";
        public const string WpnParryingDagger = "Naglfar_Wpn_ParryingDagger";
        public const string WpnBuckler = "Naglfar_Wpn_Buckler";
        public const string WpnCleaver = "Naglfar_Wpn_Cleaver";
        public const string WpnAnchorAxe = "Naglfar_Wpn_AnchorAxe";

        public const string ResCutlass = "CorsairCutlassMesh.bin.gz";
        public const string ResAdmiralSabre = "AdmiralSabreMesh.bin.gz";
        public const string ResParryingDagger = "CorsairDaggerMesh.bin.gz";
        public const string ResBuckler = "CorsairBucklerMesh.bin.gz";
        public const string ResCleaver = "CorsairCleaverMesh.bin.gz";
        public const string ResHarpoonCrossbow = "CorsairHarpoonCrossbowMesh.bin.gz";
        public const string ResAnchorAxe = "BoatswainAnchorAxeMesh.bin.gz";
        public const string ResWraithCrescent = "WraithCrescentMesh.bin.gz";
        public const string ResAbyssalHarpoon = "AbyssalHarpoonMesh.bin.gz";
        public const string ResZakenBackSwords = "ZakenBackSwordsMesh.bin.gz";
        public const string ResZakenBackSwordsAwakened = "ZakenBackSwordsAwakenedMesh.bin.gz";
        public const string ResZakenL2RigAndAnims = "ZakenL2RigAndAnims.bin.gz";

        // Full-body 3D Pirate Character Meshes (head-to-toe replacement!)
        public const string ResCharBoarder = "CharBoarderBodyMesh.bin.gz";
        public const string ResCharBoarderPegLeg = "CharBoarderPegLegBodyMesh.bin.gz";
        public const string ResCharDeckhand = "CharDeckhandBodyMesh.bin.gz";
        public const string ResCharHarpooner = "CharHarpoonerBodyMesh.bin.gz";
        public const string ResCharCannoneer = "CharCannoneerBodyMesh.bin.gz";
        public const string ResCharBoatswain = "CharBoatswainBodyMesh.bin.gz";
        public const string ResCharAdmiralMorgrim = "CharAdmiralMorgrimBodyMesh.bin.gz";
        public const string ResCharAdmiralWraith = "CharAdmiralWraithBodyMesh.bin.gz";

        private class CachedSkinnedPirateAsset
        {
            public Mesh SkinnedMesh;
            public Material[] Materials;
        }

        private struct RetargetSegment
        {
            public int BoneIdx;
            public Vector3 CanonA;
            public Vector3 CanonB;
            public Vector3 BindA;
            public Vector3 BindB;
            public int Group; // 0 = Spine/Head, 1 = LeftArm, 2 = RightArm, 3 = LeftLeg, 4 = RightLeg
        }

        private static readonly Dictionary<string, CachedSkinnedPirateAsset> s_skinnedMeshCache =
            new Dictionary<string, CachedSkinnedPirateAsset>(16);
        private static bool s_weaponsRegistered;

        public static void Shutdown()
        {
            s_weaponsRegistered = false;
            s_skinnedMeshCache.Clear();
        }

        public static void EnsureWeaponsRegistered()
        {
            if (s_weaponsRegistered || PrefabManager.Instance == null) return;

            RegisterClonedBladeWeapon(WpnCutlass, "skeleton_sword", ResCutlass, 0.96f, 2.05f, 38f, 0f, 0.72f);
            ZakenOriginalL2Audio.StripWeaponAttackSfx(PrefabManager.Instance.GetPrefab(WpnCutlass));
            RegisterClonedBladeWeapon(WpnAdmiralSabre, "skeleton_sword", ResAdmiralSabre, 0.95f, 2.55f, 52f, 0f, 0.62f);
            ZakenOriginalL2Audio.StripWeaponAttackSfx(PrefabManager.Instance.GetPrefab(WpnAdmiralSabre));
            RegisterClonedBladeWeapon(WpnParryingDagger, "skeleton_sword", ResParryingDagger, 0.96f, 1.65f, 26f, 0f, 0.60f);
            ZakenOriginalL2Audio.StripWeaponAttackSfx(PrefabManager.Instance.GetPrefab(WpnParryingDagger));
            RegisterClonedBladeWeapon(WpnCleaver, "skeleton_sword", ResCleaver, 0.98f, 1.95f, 34f, 0f, 0.78f);
            ZakenOriginalL2Audio.StripWeaponAttackSfx(PrefabManager.Instance.GetPrefab(WpnCleaver));
            RegisterClonedBladeWeapon(WpnAnchorAxe, "skeleton_sword", ResAnchorAxe, 0.88f, 2.75f, 68f, 18f, 1.35f);
            ZakenOriginalL2Audio.StripWeaponAttackSfx(PrefabManager.Instance.GetPrefab(WpnAnchorAxe));
            RegisterClonedShield(WpnBuckler, "skeleton_shield", ResBuckler, 0.96f);

            s_weaponsRegistered = true;
        }

        private static void RegisterClonedBladeWeapon(
            string newName,
            string donorName,
            string meshResource,
            float visualScale,
            float attackRange,
            float slashOrChopDmg,
            float bluntDmg,
            float aiInterval)
        {
            if (PrefabManager.Instance.GetPrefab(newName) != null) return;
            GameObject donor = PrefabManager.Instance.GetPrefab(donorName);
            if (donor == null) donor = PrefabManager.Instance.GetPrefab("skeleton_sword");
            if (donor == null) return;

            GameObject wpn = PrefabManager.Instance.CreateClonedPrefab(newName, donor);
            if (wpn == null) return;

            ItemDrop id = wpn.GetComponent<ItemDrop>();
            if (id != null && id.m_itemData != null && id.m_itemData.m_shared != null)
            {
                ItemDrop.ItemData.SharedData sh = id.m_itemData.m_shared;
                sh.m_aiAttackInterval = aiInterval;
                sh.m_aiAttackRange = attackRange;
                sh.m_aiAttackRangeMin = 0f;
                sh.m_damages = new HitData.DamageTypes();
                sh.m_damages.m_slash = slashOrChopDmg;
                sh.m_damages.m_blunt = bluntDmg;
                if (sh.m_attack != null)
                {
                    sh.m_attack.m_attackRange = attackRange;
                }
            }

            ReplaceWeaponAttachMesh(wpn, meshResource, visualScale, false);
            Jotunn.Entities.CustomItem ci = new Jotunn.Entities.CustomItem(wpn, false);
            ItemManager.Instance.AddItem(ci);
        }

        private static void RegisterClonedShield(string newName, string donorName, string meshResource, float visualScale)
        {
            if (PrefabManager.Instance.GetPrefab(newName) != null) return;
            GameObject donor = PrefabManager.Instance.GetPrefab(donorName);
            if (donor == null) donor = PrefabManager.Instance.GetPrefab("ShieldWood");
            if (donor == null) return;

            GameObject shGo = PrefabManager.Instance.CreateClonedPrefab(newName, donor);
            if (shGo == null) return;

            ReplaceWeaponAttachMesh(shGo, meshResource, visualScale, true);
            Jotunn.Entities.CustomItem ci = new Jotunn.Entities.CustomItem(shGo, false);
            ItemManager.Instance.AddItem(ci);
        }

        private static void ReplaceWeaponAttachMesh(GameObject weaponPrefab, string meshResource, float visualScale, bool isShieldDisc)
        {
            Transform attach = weaponPrefab.transform.Find("attach");
            if (attach == null)
            {
                for (int i = 0; i < weaponPrefab.transform.childCount; i++)
                {
                    Transform c = weaponPrefab.transform.GetChild(i);
                    if (c.name.StartsWith("attach", StringComparison.OrdinalIgnoreCase))
                    {
                        attach = c;
                        break;
                    }
                }
            }
            if (attach == null) return;

            Vector3 bladeDir = Vector3.up;
            Vector3 edgeDir = Vector3.forward;
            Vector3 discNormal = Vector3.forward;
            Vector3 discCenter = Vector3.zero;

            MeshFilter[] donorMfs = attach.GetComponentsInChildren<MeshFilter>(true);
            Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;

            for (int i = 0; i < donorMfs.Length; i++)
            {
                MeshFilter mf = donorMfs[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 ptInAttach = attach.InverseTransformPoint(
                                mf.transform.TransformPoint(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z)));
                            if (!hasBounds) { combined = new Bounds(ptInAttach, Vector3.zero); hasBounds = true; }
                            else combined.Encapsulate(ptInAttach);
                        }
                    }
                }
            }

            if (hasBounds)
            {
                discCenter = combined.center;
                Vector3 sz = combined.size;
                if (isShieldDisc)
                {
                    if (sz.x <= sz.y && sz.x <= sz.z) discNormal = (combined.center.x >= 0f) ? Vector3.right : Vector3.left;
                    else if (sz.y <= sz.x && sz.y <= sz.z) discNormal = (combined.center.y >= 0f) ? Vector3.up : Vector3.down;
                    else discNormal = (combined.center.z >= 0f) ? Vector3.forward : Vector3.back;
                }
                else
                {
                    if (sz.z >= sz.y && sz.z >= sz.x)
                    {
                        bladeDir = (combined.center.z >= 0f) ? Vector3.forward : Vector3.back;
                        edgeDir = (sz.y >= sz.x) ? Vector3.up : Vector3.right;
                    }
                    else if (sz.x >= sz.y && sz.x >= sz.z)
                    {
                        bladeDir = (combined.center.x >= 0f) ? Vector3.right : Vector3.left;
                        edgeDir = (sz.z >= sz.y) ? Vector3.forward : Vector3.up;
                    }
                    else
                    {
                        bladeDir = (combined.center.y >= 0f) ? Vector3.up : Vector3.down;
                        edgeDir = (sz.z >= sz.x) ? Vector3.forward : Vector3.right;
                    }
                }
            }

            MeshRenderer[] mrs = attach.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++) if (mrs[i] != null) mrs[i].enabled = false;
            SkinnedMeshRenderer[] smrs = attach.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++) if (smrs[i] != null) smrs[i].enabled = false;

            GameObject customVisual = new GameObject("CorsairWeapon3D");
            customVisual.transform.SetParent(attach, false);
            if (isShieldDisc)
            {
                Vector3 upRef = (Mathf.Abs(Vector3.Dot(discNormal, Vector3.up)) > 0.9f) ? Vector3.forward : Vector3.up;
                customVisual.transform.localPosition = discCenter;
                customVisual.transform.localRotation = Quaternion.LookRotation(discNormal, upRef);
            }
            else
            {
                Vector3 orthoEdge = Vector3.ProjectOnPlane(edgeDir, bladeDir);
                if (orthoEdge.sqrMagnitude < 0.001f) orthoEdge = Vector3.forward;
                customVisual.transform.localPosition = Vector3.zero;
                customVisual.transform.localRotation = Quaternion.LookRotation(orthoEdge.normalized, bladeDir.normalized);
            }
            customVisual.transform.localScale = Vector3.one * visualScale;
            NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(customVisual.transform, meshResource);
            CorsairBoneScaleNormalizer norm = customVisual.AddComponent<CorsairBoneScaleNormalizer>();
            norm.BaseVisualScale = visualScale;
        }

        // ====================================================================
        // BONE FINDER & FULL-BODY 18-SEGMENT SKINNED MESH REPLACEMENT
        // ====================================================================
        public static Transform FindBone(Transform root, params string[] candidateNames)
        {
            if (root == null || candidateNames == null) return null;
            for (int c = 0; c < candidateNames.Length; c++)
            {
                Transform exact = FindBoneRecursiveExact(root, candidateNames[c]);
                if (exact != null) return exact;
            }
            for (int c = 0; c < candidateNames.Length; c++)
            {
                Transform sub = FindBoneRecursiveContains(root, candidateNames[c]);
                if (sub != null) return sub;
            }
            return null;
        }

        private static Transform FindBoneRecursiveExact(Transform cur, string target)
        {
            if (string.Equals(cur.name, target, StringComparison.OrdinalIgnoreCase)) return cur;
            for (int i = 0; i < cur.childCount; i++)
            {
                Transform f = FindBoneRecursiveExact(cur.GetChild(i), target);
                if (f != null) return f;
            }
            return null;
        }

        private static Transform FindBoneRecursiveContains(Transform cur, string sub)
        {
            if (cur.name.IndexOf(sub, StringComparison.OrdinalIgnoreCase) >= 0) return cur;
            for (int i = 0; i < cur.childCount; i++)
            {
                Transform f = FindBoneRecursiveContains(cur.GetChild(i), sub);
                if (f != null) return f;
            }
            return null;
        }

        private static int FindBoneIndex(Transform[] bones, int fallback, params string[] names)
        {
            if (bones == null) return fallback;
            for (int n = 0; n < names.Length; n++)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] != null && string.Equals(bones[i].name, names[n], StringComparison.OrdinalIgnoreCase))
                        return i;
                }
            }
            for (int n = 0; n < names.Length; n++)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] != null && bones[i].name.IndexOf(names[n], StringComparison.OrdinalIgnoreCase) >= 0)
                        return i;
                }
            }
            return fallback;
        }

        public static void AttachCrewFullBodyModel(
            GameObject charGo,
            NaglfarCrewRole role,
            bool isEdgeBoarder,
            int visualSeed,
            out Transform crossbowMuzzleOut)
        {
            crossbowMuzzleOut = null;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || charGo == null) return;
            if (charGo.transform.Find("__CorsairFullBodyReplaced") != null) return;

            GameObject marker = new GameObject("__CorsairFullBodyReplaced");
            marker.transform.SetParent(charGo.transform, false);

            string bodyRes = ResCharDeckhand;
            if (isEdgeBoarder)
            {
                bool pegVariant = ((Mathf.Abs(visualSeed) % 3) == 1);
                bodyRes = pegVariant ? ResCharBoarderPegLeg : ResCharBoarder;
            }
            else if (role == NaglfarCrewRole.Marksman)
            {
                bodyRes = ResCharHarpooner;
            }
            else if (role == NaglfarCrewRole.Cannoneer)
            {
                bodyRes = ResCharCannoneer;
            }
            else if (role == NaglfarCrewRole.Boatswain)
            {
                bodyRes = ResCharBoatswain;
            }

            string rigKey = "HumanoidRig";
            SkinnedMeshRenderer customSmr;
            ReplaceWithFullBodySkinnedPirate(charGo, rigKey, bodyRes, false, out customSmr);

            // L2 Boarders carry an Ornate Silver Parrying Main-Gauche Dagger in LeftHand (replacing old cartoon hook!)
            if (isEdgeBoarder)
            {
                AttachClonedWeaponVisualToSocket(charGo, WpnParryingDagger, "CorsairParryingDagger3D");
            }

            // Attach Gothic Silver Crossbow to Sharpshooter's RightHand (NO MUSKETS!)
            if (role == NaglfarCrewRole.Marksman)
            {
                VisEquipment ve = charGo.GetComponent<VisEquipment>();
                Transform handR = (ve != null && ve.m_rightHand != null) ? ve.m_rightHand : FindBone(charGo.transform, "RightHand");
                if (handR != null)
                {
                    float sc = Mathf.Max(0.85f, charGo.transform.localScale.x);
                    Transform xbow = new GameObject("CorsairHarpoonCrossbow3D").transform;
                    xbow.position = handR.position + charGo.transform.forward * (0.08f * sc);
                    xbow.rotation = Quaternion.LookRotation(charGo.transform.up, charGo.transform.forward);
                    xbow.localScale = Vector3.one * (sc * 0.92f);
                    NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(xbow, ResHarpoonCrossbow);

                    GameObject muz = new GameObject("CrossbowMuzzleAnchor");
                    muz.transform.SetParent(xbow, false);
                    muz.transform.localPosition = new Vector3(0f, 0.78f, 0.024f);
                    crossbowMuzzleOut = muz.transform;

                    xbow.SetParent(handR, true);
                    CorsairBoneScaleNormalizer xbowNorm = xbow.gameObject.AddComponent<CorsairBoneScaleNormalizer>();
                    xbowNorm.BaseVisualScale = 0.92f;
                    xbowNorm.ApplyNormalizedScale();
                }
            }
        }

        public static void AttachClonedWeaponVisualToSocket(GameObject charGo, string weaponPrefabName, string instanceName)
        {
            if (charGo == null || PrefabManager.Instance == null) return;
            VisEquipment ve = charGo.GetComponent<VisEquipment>();
            Transform handL = (ve != null && ve.m_leftHand != null) ? ve.m_leftHand : FindBone(charGo.transform, "LeftHand");
            if (handL == null || handL.Find(instanceName) != null) return;

            GameObject wpnPrefab = PrefabManager.Instance.GetPrefab(weaponPrefabName);
            Transform srcAttach = (wpnPrefab != null) ? wpnPrefab.transform.Find("attach") : null;
            if (srcAttach != null)
            {
                // Match VisEquipment.AttachItem: instantiate at world root FIRST, then SetParent(handL, worldPositionStays: true)
                // so Valheim's 100x..145x FBX Armature bone lossyScale NEVER inflates the offhand weapon to 100+ meters!
                GameObject inst = UnityEngine.Object.Instantiate(srcAttach.gameObject);
                inst.name = instanceName;
                inst.SetActive(true);
                inst.transform.SetParent(handL, true);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;

                Transform equipOffset = wpnPrefab.transform.Find("equipoffset");
                if (equipOffset != null)
                {
                    inst.transform.localPosition += equipOffset.position;
                    inst.transform.localRotation *= equipOffset.rotation;
                }

                CorsairBoneScaleNormalizer[] norms = inst.GetComponentsInChildren<CorsairBoneScaleNormalizer>(true);
                for (int i = 0; i < norms.Length; i++)
                {
                    if (norms[i] != null) norms[i].ApplyNormalizedScale();
                }

                // Fix Valheim Skeleton LeftHand mirrored orientation so offhand blades (Cutlass / Parrying Dagger)
                // point cleanly forward/upward instead of upside-down or backward into the elbow!
                if (!string.Equals(weaponPrefabName, WpnBuckler, StringComparison.Ordinal))
                {
                    Transform wpn3D = inst.transform.Find("CorsairWeapon3D");
                    if (wpn3D != null)
                    {
                        Vector3 bladeInChar = charGo.transform.InverseTransformDirection(wpn3D.up);
                        if (bladeInChar.z < 0.05f || bladeInChar.y < -0.25f)
                        {
                            inst.transform.localRotation = inst.transform.localRotation * Quaternion.Euler(180f, 0f, 0f);
                            bladeInChar = charGo.transform.InverseTransformDirection(wpn3D.up);
                            if (bladeInChar.z < -0.15f)
                            {
                                inst.transform.localRotation = inst.transform.localRotation * Quaternion.Euler(0f, 180f, 0f);
                            }
                        }
                    }
                }
            }
        }

        public static void AttachMorgrimFullBodyModel(
            GameObject bossGo,
            out SkinnedMeshRenderer phase1SmrOut,
            out SkinnedMeshRenderer phase2WraithSmrOut)
        {
            phase1SmrOut = null;
            phase2WraithSmrOut = null;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || bossGo == null) return;

            // Authentic Lineage 2 Interlude 105-bone Zaken rig + 14 native animations + dual L2 weapon sockets!
            if (ZakenNativeL2Animator.SetupOnBoss(bossGo, out phase1SmrOut, out phase2WraithSmrOut))
            {
                return;
            }

            // Fallback: replace donorSmr IN-PLACE so Unity's Animator NEVER culls bone updates into T-Pose
            ReplaceWithFullBodySkinnedPirate(bossGo, "ZakenRig_P1", ResCharAdmiralMorgrim, false, out phase1SmrOut);
            phase2WraithSmrOut = phase1SmrOut;

            if (phase1SmrOut != null && phase1SmrOut.sharedMesh != null)
            {
                Vector3 smrLocalFwd = phase1SmrOut.transform.InverseTransformDirection(bossGo.transform.forward);
                // Reuse the exact extended bones + bindposes (including 3 living Coat bones!) from Phase 1!
                Transform[] baseBones = phase1SmrOut.bones;
                Matrix4x4[] baseBindposes = phase1SmrOut.sharedMesh.bindposes;
                CachedSkinnedPirateAsset p2Asset = GetOrBuildSkinnedPirateAsset(
                    smrLocalFwd,
                    baseBones,
                    baseBindposes,
                    "ZakenRig_P2:" + ResCharAdmiralWraith,
                    ResCharAdmiralWraith,
                    false);
                if (p2Asset != null && p2Asset.SkinnedMesh != null)
                {
                    ZakenPhaseMeshSwapper swapper = bossGo.GetComponent<ZakenPhaseMeshSwapper>();
                    if (swapper == null) swapper = bossGo.AddComponent<ZakenPhaseMeshSwapper>();
                    swapper.TargetSmr = phase1SmrOut;
                    swapper.Phase1Mesh = phase1SmrOut.sharedMesh;
                    swapper.Phase1Materials = phase1SmrOut.sharedMaterials;
                    swapper.Phase2Mesh = p2Asset.SkinnedMesh;
                    swapper.Phase2Materials = p2Asset.Materials;
                }
            }

            // Subtle royal moonlight-sapphire presence illumination so Zaken's crimson crest, silver filigree & face pop in night storms!
            if (bossGo.transform.Find("ZakenPresenceLight") == null)
            {
                GameObject lightGo = new GameObject("ZakenPresenceLight");
                lightGo.transform.SetParent(bossGo.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 1.38f, 0.36f);
                Light l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.72f, 0.82f, 1.00f, 1f);
                l.range = 5.2f;
                l.intensity = 0.62f;
                l.shadows = LightShadows.None;
            }

            // Dual Ornate Silver Basket-Hilt Rapiers: attach second identical Zaken Rapier to LeftHand!
            AttachClonedWeaponVisualToSocket(bossGo, WpnAdmiralSabre, "CorsairZakenLeftRapier3D");

            // Mount Zaken's iconic 5-Rapier Star Halo rigidly onto his upper back (Spine2) — zero rubber bending!
            Transform spine2 = FindBone(bossGo.transform, "Spine2", "Spine1", "Spine");
            if (spine2 != null && spine2.Find("CorsairZakenBackHaloRoot") == null)
            {
                float rootSc = Mathf.Max(0.85f, bossGo.transform.localScale.x);
                Transform haloRoot = new GameObject("CorsairZakenBackHaloRoot").transform;
                haloRoot.position = spine2.position;
                haloRoot.rotation = Quaternion.LookRotation(bossGo.transform.forward, bossGo.transform.up);
                haloRoot.localScale = Vector3.one * rootSc;

                GameObject p1Halo = new GameObject("ZakenBackSwordsP1");
                p1Halo.transform.SetParent(haloRoot, false);
                NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(p1Halo.transform, ResZakenBackSwords);

                GameObject p2Halo = new GameObject("ZakenBackSwordsP2");
                p2Halo.transform.SetParent(haloRoot, false);
                NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(p2Halo.transform, ResZakenBackSwordsAwakened);
                p2Halo.SetActive(false);

                haloRoot.SetParent(spine2, true);
                haloRoot.localPosition = Vector3.zero;
                CorsairBoneScaleNormalizer haloNorm = haloRoot.gameObject.AddComponent<CorsairBoneScaleNormalizer>();
                haloNorm.BaseVisualScale = 0.94f;
                haloNorm.ApplyNormalizedScale();
            }
        }

        public static void SetMorgrimWraithFormVisual(
            SkinnedMeshRenderer phase1Smr,
            SkinnedMeshRenderer phase2WraithSmr,
            bool wraithActive)
        {
            Transform root = (phase1Smr != null) ? phase1Smr.transform.root : ((phase2WraithSmr != null) ? phase2WraithSmr.transform.root : null);
            if (root != null)
            {
                ZakenPhaseMeshSwapper swapper = root.GetComponent<ZakenPhaseMeshSwapper>();
                if (swapper != null)
                {
                    swapper.SetAwakenedPhase(wraithActive);
                }

                ZakenNativeL2Animator l2 = root.GetComponent<ZakenNativeL2Animator>();
                if (l2 != null)
                {
                    l2.SetAwakenedVisual(wraithActive);
                }

                Transform haloRoot = FindBone(root, "CorsairZakenBackHaloRoot");
                if (haloRoot != null)
                {
                    Transform p1 = haloRoot.Find("ZakenBackSwordsP1");
                    Transform p2 = haloRoot.Find("ZakenBackSwordsP2");
                    if (p1 != null && p1.gameObject.activeSelf == wraithActive) p1.gameObject.SetActive(!wraithActive);
                    if (p2 != null && p2.gameObject.activeSelf != wraithActive) p2.gameObject.SetActive(wraithActive);
                }
            }
        }

        public static void StripVanillaRagdollDeathEffects(Character ch)
        {
            if (ch == null || ch.m_deathEffects == null || ch.m_deathEffects.m_effectPrefabs == null) return;
            EffectList.EffectData[] orig = ch.m_deathEffects.m_effectPrefabs;
            List<EffectList.EffectData> kept = new List<EffectList.EffectData>(orig.Length);
            for (int i = 0; i < orig.Length; i++)
            {
                EffectList.EffectData ed = orig[i];
                if (ed == null || ed.m_prefab == null) continue;
                if (ed.m_prefab.GetComponent<Ragdoll>() != null ||
                    ed.m_prefab.GetComponentInChildren<Ragdoll>(true) != null ||
                    ed.m_prefab.name.IndexOf("ragdoll", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }
                kept.Add(ed);
            }
            ch.m_deathEffects.m_effectPrefabs = kept.ToArray();
        }

        private static void ReplaceWithFullBodySkinnedPirate(
            GameObject charGo,
            string rigCachePrefix,
            string bodyMeshResource,
            bool isLeglessWraith,
            out SkinnedMeshRenderer createdSmr)
        {
            createdSmr = null;
            StripVanillaRagdollDeathEffects(charGo.GetComponent<Character>());

            // CRITICAL FIX: Force AlwaysAnimate on ALL Animators and replace donorSmr IN-PLACE so Unity's C++ Animator
            // NEVER culls bone updates into a frozen T-Pose when its original SkinnedMeshRenderer is disabled!
            Animator[] anims = charGo.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < anims.Length; i++)
            {
                if (anims[i] != null)
                {
                    anims[i].cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    anims[i].enabled = true;
                }
            }

            VisEquipment ve = charGo.GetComponent<VisEquipment>();
            SkinnedMeshRenderer donorSmr = (ve != null && ve.m_bodyModel != null) ? ve.m_bodyModel : null;
            if (donorSmr == null)
            {
                SkinnedMeshRenderer[] allSmrs = charGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < allSmrs.Length; i++)
                {
                    if (allSmrs[i] != null && allSmrs[i].sharedMesh != null && allSmrs[i].bones != null && allSmrs[i].bones.Length >= 8)
                    {
                        donorSmr = allSmrs[i];
                        break;
                    }
                }
            }
            if (donorSmr == null || donorSmr.sharedMesh == null) return;

            Transform[] donorBones = donorSmr.bones;
            Transform donorRootBone = donorSmr.rootBone;
            Matrix4x4[] donorBindposes = donorSmr.sharedMesh.bindposes;

            // Compute character forward directly in donorSmr's static bind-mesh space (NEVER corrupted by live animated Hips rotation!)
            Vector3 smrLocalForward = donorSmr.transform.InverseTransformDirection(charGo.transform.forward);

            // Lock VisEquipment so it never overwrites our custom materials, and disable ONLY extra eye/hair renderers!
            if (ve != null)
            {
                ve.m_models = new VisEquipment.PlayerModel[0];
                ve.m_hairPrefabCount = 0;
                ve.m_beardPrefabCount = 0;
                ve.m_bodyModel = null;
            }

            Transform keepHandR = (ve != null) ? ve.m_rightHand : null;
            Transform keepHandL = (ve != null) ? ve.m_leftHand : null;

            Renderer[] allRends = charGo.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < allRends.Length; i++)
            {
                Renderer r = allRends[i];
                if (r == null || r == donorSmr) continue;
                if (keepHandR != null && r.transform.IsChildOf(keepHandR)) continue;
                if (keepHandL != null && r.transform.IsChildOf(keepHandL)) continue;
                if (r.gameObject.name.StartsWith("Corsair", StringComparison.Ordinal)) continue;

                SkinnedMeshRenderer oldSmr = r as SkinnedMeshRenderer;
                if (oldSmr != null)
                {
                    oldSmr.sharedMesh = null;
                }
                r.enabled = false;
            }

            bool isZakenRig = string.Equals(bodyMeshResource, ResCharAdmiralMorgrim, StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(bodyMeshResource, ResCharAdmiralWraith, StringComparison.OrdinalIgnoreCase);
            Transform[] activeBones = donorBones;
            Matrix4x4[] activeBindposes = donorBindposes;

            if (isZakenRig)
            {
                SetupZakenCoatSpringBones(charGo, smrLocalForward, donorBones, donorBindposes, out activeBones, out activeBindposes);
            }

            CachedSkinnedPirateAsset asset = GetOrBuildSkinnedPirateAsset(
                smrLocalForward, activeBones, activeBindposes, rigCachePrefix + ":" + bodyMeshResource, bodyMeshResource, isLeglessWraith);
            if (asset == null || asset.SkinnedMesh == null) return;

            donorSmr.gameObject.SetActive(true);
            donorSmr.bones = activeBones;
            donorSmr.rootBone = donorRootBone;
            donorSmr.sharedMesh = asset.SkinnedMesh;
            donorSmr.sharedMaterials = asset.Materials;
            donorSmr.updateWhenOffscreen = true;
            donorSmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            donorSmr.receiveShadows = true;
            donorSmr.enabled = true;
            createdSmr = donorSmr;
        }

        private static void SetupZakenCoatSpringBones(
            GameObject charGo,
            Vector3 smrLocalForward,
            Transform[] donorBones,
            Matrix4x4[] donorBindposes,
            out Transform[] outBones,
            out Matrix4x4[] outBindposes)
        {
            outBones = donorBones;
            outBindposes = donorBindposes;
            if (donorBones == null || donorBindposes == null || donorBones.Length < 8) return;

            int bHips = FindBoneIndex(donorBones, 0, "Hips", "Pelvis");
            int bHead = FindBoneIndex(donorBones, bHips, "Head");
            int bArmL = FindBoneIndex(donorBones, bHips, "LeftArm");
            int bArmR = FindBoneIndex(donorBones, bHips, "RightArm");
            int bLegL = FindBoneIndex(donorBones, bHips, "LeftLeg", "LeftCalf");
            int bFootL = FindBoneIndex(donorBones, bLegL, "LeftFoot");
            int bLegR = FindBoneIndex(donorBones, bHips, "RightLeg", "RightCalf");
            int bFootR = FindBoneIndex(donorBones, bLegR, "RightFoot");

            Transform hipsTr = donorBones[bHips];
            if (hipsTr == null) return;

            Vector3 pFootMid = (GetBindOrigin(donorBindposes, bFootL) + GetBindOrigin(donorBindposes, bFootR)) * 0.5f;
            Vector3 pHead = GetBindOrigin(donorBindposes, bHead);
            Vector3 pArmL = GetBindOrigin(donorBindposes, bArmL);
            Vector3 pArmR = GetBindOrigin(donorBindposes, bArmR);
            Vector3 pUpLegL = GetBindOrigin(donorBindposes, FindBoneIndex(donorBones, bHips, "LeftUpLeg", "LeftThigh"));
            Vector3 pUpLegR = GetBindOrigin(donorBindposes, FindBoneIndex(donorBones, bHips, "RightUpLeg", "RightThigh"));
            Vector3 hipCenter = (pUpLegL + pUpLegR) * 0.5f;

            Vector3 bindUp = pHead - pFootMid;
            float headToAnkle = bindUp.magnitude;
            float unitsPerMeter = (headToAnkle > 1e-5f) ? (headToAnkle / 1.49f) : 1.0f;
            float uSq = unitsPerMeter * unitsPerMeter;
            bindUp = (headToAnkle > 1e-5f) ? (bindUp / headToAnkle) : Vector3.up;

            Vector3 bindRight = Vector3.ProjectOnPlane(pArmR - pArmL, bindUp);
            if (bindRight.sqrMagnitude < 0.01f * uSq) bindRight = Vector3.right;
            bindRight.Normalize();

            Vector3 bindFwd = Vector3.ProjectOnPlane(smrLocalForward, bindUp);
            if (bindFwd.sqrMagnitude < 1e-6f) bindFwd = Vector3.Cross(bindRight, bindUp);
            bindFwd.Normalize();

            // Exact algebraic bind-pose pivots relative to Hips (zero distortion across ANY 100x FBX scale or spawn animation frame!):
            // pCoatUpper=(0, 0.88, -0.078), pTailL=(-0.125, 0.44, -0.340), pTailR=(+0.125, 0.44, -0.340) vs hipCenter=(0, 0.93, 0.058)
            Vector3 dUpperBind = (bindUp * -0.050f + bindFwd * -0.136f) * unitsPerMeter;
            Vector3 dTailLBind = (bindRight * -0.125f + bindUp * -0.440f + bindFwd * -0.262f) * unitsPerMeter;
            Vector3 dTailRBind = (bindRight *  0.125f + bindUp * -0.440f + bindFwd * -0.262f) * unitsPerMeter;

            Matrix4x4 hipsBind = donorBindposes[bHips];
            Vector3 pUpperLocal = hipsBind.MultiplyPoint3x4(hipCenter + dUpperBind);
            Vector3 pTailLLocal = hipsBind.MultiplyVector(dTailLBind);
            Vector3 pTailRLocal = hipsBind.MultiplyVector(dTailRBind);

            Transform tUpper = hipsTr.Find("CorsairZakenCoatUpper");
            if (tUpper == null)
            {
                tUpper = new GameObject("CorsairZakenCoatUpper").transform;
                tUpper.SetParent(hipsTr, false);
            }
            tUpper.localPosition = pUpperLocal;
            tUpper.localRotation = Quaternion.identity;
            tUpper.localScale = Vector3.one;

            Transform tTailL = tUpper.Find("CorsairZakenCoatTailL");
            if (tTailL == null)
            {
                tTailL = new GameObject("CorsairZakenCoatTailL").transform;
                tTailL.SetParent(tUpper, false);
            }
            tTailL.localPosition = pTailLLocal;
            tTailL.localRotation = Quaternion.identity;
            tTailL.localScale = Vector3.one;

            Transform tTailR = tUpper.Find("CorsairZakenCoatTailR");
            if (tTailR == null)
            {
                tTailR = new GameObject("CorsairZakenCoatTailR").transform;
                tTailR.SetParent(tUpper, false);
            }
            tTailR.localPosition = pTailRLocal;
            tTailR.localRotation = Quaternion.identity;
            tTailR.localScale = Vector3.one;

            int n = donorBones.Length;
            outBones = new Transform[n + 3];
            outBindposes = new Matrix4x4[n + 3];
            Array.Copy(donorBones, outBones, n);
            Array.Copy(donorBindposes, outBindposes, n);
            outBones[n + 0] = tUpper;
            outBones[n + 1] = tTailL;
            outBones[n + 2] = tTailR;
            // M_coat_world * B_coat == M_hips_world * B_hips identically at rest!
            Matrix4x4 bCoatUpper = Matrix4x4.Translate(-pUpperLocal) * hipsBind;
            outBindposes[n + 0] = bCoatUpper;
            outBindposes[n + 1] = Matrix4x4.Translate(-pTailLLocal) * bCoatUpper;
            outBindposes[n + 2] = Matrix4x4.Translate(-pTailRLocal) * bCoatUpper;

            ZakenCoatPhysics phys = charGo.GetComponent<ZakenCoatPhysics>();
            if (phys == null) phys = charGo.AddComponent<ZakenCoatPhysics>();
            phys.Hips = hipsTr;
            phys.KneeL = donorBones[bLegL];
            phys.FootL = donorBones[bFootL];
            phys.KneeR = donorBones[bLegR];
            phys.FootR = donorBones[bFootR];
            phys.CoatUpper = tUpper;
            phys.CoatTailL = tTailL;
            phys.CoatTailR = tTailR;
            phys.HipsRight = hipsBind.MultiplyVector(bindRight).normalized;
            phys.HipsUp = hipsBind.MultiplyVector(bindUp).normalized;
            phys.HipsFwd = hipsBind.MultiplyVector(bindFwd).normalized;
            phys.CoatUpperLocalPos = pUpperLocal;
            phys.UnitsPerMeter = Mathf.Max(1e-5f, hipsBind.MultiplyVector(bindUp * unitsPerMeter).magnitude);
        }

        private static CachedSkinnedPirateAsset GetOrBuildSkinnedPirateAsset(
            Vector3 smrLocalForward,
            Transform[] bones,
            Matrix4x4[] bindposes,
            string cacheKey,
            string resourceName,
            bool isLeglessWraith)
        {
            CachedSkinnedPirateAsset cached;
            if (s_skinnedMeshCache.TryGetValue(cacheKey, out cached) && cached != null && cached.SkinnedMesh != null)
            {
                return cached;
            }

            NaglfarGalleonBuilder.SubmeshData[] subs = NaglfarGalleonBuilder.LoadOrGetParsedMesh(resourceName);
            if (subs == null || subs.Length == 0 || bones == null || bindposes == null || bones.Length == 0) return null;

            int bHips = FindBoneIndex(bones, 0, "Hips", "Pelvis");
            int bSpine = FindBoneIndex(bones, bHips, "Spine");
            int bSpine1 = FindBoneIndex(bones, bSpine, "Spine1");
            int bSpine2 = FindBoneIndex(bones, bSpine1, "Spine2");
            int bNeck = FindBoneIndex(bones, bSpine2, "Neck");
            int bHead = FindBoneIndex(bones, bNeck, "Head");

            int bArmL = FindBoneIndex(bones, bSpine2, "LeftArm");
            int bForeL = FindBoneIndex(bones, bArmL, "LeftForeArm");
            int bHandL = FindBoneIndex(bones, bForeL, "LeftHand");

            int bArmR = FindBoneIndex(bones, bSpine2, "RightArm");
            int bForeR = FindBoneIndex(bones, bArmR, "RightForeArm");
            int bHandR = FindBoneIndex(bones, bForeR, "RightHand");

            int bUpLegL = FindBoneIndex(bones, bHips, "LeftUpLeg", "LeftThigh");
            int bLegL = FindBoneIndex(bones, bUpLegL, "LeftLeg", "LeftCalf");
            int bFootL = FindBoneIndex(bones, bLegL, "LeftFoot");

            int bUpLegR = FindBoneIndex(bones, bHips, "RightUpLeg", "RightThigh");
            int bLegR = FindBoneIndex(bones, bUpLegR, "RightLeg", "RightCalf");
            int bFootR = FindBoneIndex(bones, bLegR, "RightFoot");

            Vector3 pHips = GetBindOrigin(bindposes, bHips);
            Vector3 pSpine = GetBindOrigin(bindposes, bSpine);
            Vector3 pSpine1 = GetBindOrigin(bindposes, bSpine1);
            Vector3 pSpine2 = GetBindOrigin(bindposes, bSpine2);
            Vector3 pNeck = GetBindOrigin(bindposes, bNeck);
            Vector3 pHead = GetBindOrigin(bindposes, bHead);

            Vector3 pArmL = GetBindOrigin(bindposes, bArmL);
            Vector3 pForeL = GetBindOrigin(bindposes, bForeL);
            Vector3 pHandL = GetBindOrigin(bindposes, bHandL);

            Vector3 pArmR = GetBindOrigin(bindposes, bArmR);
            Vector3 pForeR = GetBindOrigin(bindposes, bForeR);
            Vector3 pHandR = GetBindOrigin(bindposes, bHandR);

            Vector3 pUpLegL = GetBindOrigin(bindposes, bUpLegL);
            Vector3 pLegL = GetBindOrigin(bindposes, bLegL);
            Vector3 pFootL = GetBindOrigin(bindposes, bFootL);

            Vector3 pUpLegR = GetBindOrigin(bindposes, bUpLegR);
            Vector3 pLegR = GetBindOrigin(bindposes, bLegR);
            Vector3 pFootR = GetBindOrigin(bindposes, bFootR);

            Vector3 pFootMid = (pFootL + pFootR) * 0.5f;
            Vector3 hipCenter = (pUpLegL + pUpLegR) * 0.5f;
            Vector3 shoulderCenter = (pArmL + pArmR) * 0.5f;
            Vector3 bindUp = pHead - pFootMid;
            float headToAnkle = bindUp.magnitude;
            float unitsPerMeter = (headToAnkle > 1e-5f) ? (headToAnkle / 1.49f) : 1.0f;
            float uSq = unitsPerMeter * unitsPerMeter;
            bindUp = (headToAnkle > 1e-5f) ? (bindUp / headToAnkle) : Vector3.up;

            // Scale-invariant thresholds! Valheim's Skeleton FBX bindposes run at ~0.008 units/meter (uSq ~ 6.4e-5).
            // Old hardcoded 0.0001f threshold ALWAYS failed on Skeleton and forced bindRight = Vector3.right,
            // mirroring torso against LeftArm/RightArm & stretching upper-back jacket 43cm across the shoulders!
            Vector3 bindRight = Vector3.ProjectOnPlane(pArmR - pArmL, bindUp);
            if (bindRight.sqrMagnitude < 0.01f * uSq) bindRight = Vector3.right;
            bindRight.Normalize();

            // Pure bind-mesh forward direction (100% deterministic, immune to live Animator Hips pose!)
            Vector3 bindFwd = Vector3.ProjectOnPlane(smrLocalForward, bindUp);
            if (bindFwd.sqrMagnitude < 1e-6f) bindFwd = Vector3.Cross(bindRight, bindUp);
            bindFwd.Normalize();

            bool flipWinding = (Vector3.Dot(Vector3.Cross(bindRight, bindUp), bindFwd) < 0f);

            Vector3 dirHandL = ((pHandL - pForeL).sqrMagnitude > 0.0025f * uSq) ? (pHandL - pForeL).normalized : -bindRight;
            Vector3 dirHandR = ((pHandR - pForeR).sqrMagnitude > 0.0025f * uSq) ? (pHandR - pForeR).normalized : bindRight;

            bool isZakenGlb = string.Equals(resourceName, ResCharAdmiralMorgrim, StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(resourceName, ResCharAdmiralWraith, StringComparison.OrdinalIgnoreCase);

            // Safety check: detect if donor rig's UpLegL/UpLegR sides are inverted relative to true bindRight
            bool swapZakenLegSide = isZakenGlb && (Vector3.Dot(pUpLegR - pUpLegL, bindRight) < 0f);
            if (isZakenGlb)
            {
                PiratesModule.LogInfo(string.Format(
                    "[ZakenRigDiag] {0} flipWinding={1} swapLegs={2} uPerM={3:F5} | ArmL=({4:F5},{5:F5},{6:F5}) ArmR=({7:F5},{8:F5},{9:F5}) | bRight=({10:F3},{11:F3},{12:F3}) bFwd=({13:F3},{14:F3},{15:F3}) | UL=({16:F5},{17:F5},{18:F5}) UR=({19:F5},{20:F5},{21:F5}) | bNames=[{22},{23},{24},{25},{26},{27}]",
                    resourceName, flipWinding, swapZakenLegSide, unitsPerMeter,
                    pArmL.x, pArmL.y, pArmL.z, pArmR.x, pArmR.y, pArmR.z,
                    bindRight.x, bindRight.y, bindRight.z, bindFwd.x, bindFwd.y, bindFwd.z,
                    pUpLegL.x, pUpLegL.y, pUpLegL.z, pUpLegR.x, pUpLegR.y, pUpLegR.z,
                    bones[bUpLegL] != null ? bones[bUpLegL].name : "null",
                    bones[bLegL] != null ? bones[bLegL].name : "null",
                    bones[bFootL] != null ? bones[bFootL].name : "null",
                    bones[bUpLegR] != null ? bones[bUpLegR].name : "null",
                    bones[bLegR] != null ? bones[bLegR].name : "null",
                    bones[bFootR] != null ? bones[bFootR].name : "null"));
            }

            // True measured torso/pelvis/waist Z centerline of Zaken's model.glb (diag_torso_z.py: Y=0.93..1.43 z_mid=+0.058..+0.073)
            float zakenCenterZ = isZakenGlb ? 0.058f : 0.0f;
            float bindHipHalfW = isZakenGlb
                ? Mathf.Clamp(Mathf.Abs(Vector3.Dot(pUpLegR - pUpLegL, bindRight)) * 0.5f / unitsPerMeter, 0.085f, 0.145f)
                : 0.108f;
            float bindShoulderHalfW = isZakenGlb
                ? Mathf.Clamp(Mathf.Abs(Vector3.Dot(pArmR - pArmL, bindRight)) * 0.5f / unitsPerMeter, 0.165f, 0.245f)
                : 0.19f;

            float minBoneSq = 0.0004f * uSq;
            List<RetargetSegment> segList = new List<RetargetSegment>(18);
            AddSeg(segList, bHips,   new Vector3(0f, 0.86f, zakenCenterZ), new Vector3(0f, 1.02f, zakenCenterZ), pHips - bindUp * (0.08f * unitsPerMeter), (pSpine - pHips).sqrMagnitude > minBoneSq ? pSpine : (pHips + bindUp * (0.08f * unitsPerMeter)), 0);
            AddSeg(segList, bSpine,  new Vector3(0f, 1.02f, zakenCenterZ), new Vector3(0f, 1.18f, zakenCenterZ), pSpine,  (pSpine1 - pSpine).sqrMagnitude > minBoneSq ? pSpine1 : (pSpine + bindUp * (0.14f * unitsPerMeter)), 0);
            AddSeg(segList, bSpine1, new Vector3(0f, 1.18f, zakenCenterZ), new Vector3(0f, 1.33f, zakenCenterZ), pSpine1, (pSpine2 - pSpine1).sqrMagnitude > minBoneSq ? pSpine2 : (pSpine1 + bindUp * (0.14f * unitsPerMeter)), 0);
            AddSeg(segList, bSpine2, new Vector3(0f, 1.33f, zakenCenterZ), new Vector3(0f, 1.48f, zakenCenterZ), pSpine2, (pNeck - pSpine2).sqrMagnitude > minBoneSq ? pNeck : (pSpine2 + bindUp * (0.14f * unitsPerMeter)), 0);
            AddSeg(segList, bNeck,   new Vector3(0f, 1.48f, zakenCenterZ), new Vector3(0f, 1.57f, zakenCenterZ), pNeck,   (pHead - pNeck).sqrMagnitude > minBoneSq ? pHead : (pNeck + bindUp * (0.09f * unitsPerMeter)), 0);
            AddSeg(segList, bHead,   new Vector3(0f, 1.57f, zakenCenterZ), new Vector3(0f, 1.84f, zakenCenterZ), pHead,   pHead + bindUp * (0.27f * unitsPerMeter), 0);

            if (isZakenGlb)
            {
                // Exact 0.000mm-continuous A-Pose arm sockets locked to Skeleton's bindposes!
                AddSeg(segList, bArmL,  new Vector3(-bindShoulderHalfW, 1.43f, zakenCenterZ), new Vector3(-0.339f, 1.22f, 0.010f), pArmL,  pForeL, 1);
                AddSeg(segList, bForeL, new Vector3(-0.339f, 1.22f, 0.010f),                  new Vector3(-0.408f, 0.96f, 0.015f), pForeL, pHandL, 1);
                AddSeg(segList, bHandL, new Vector3(-0.408f, 0.96f, 0.015f),                  new Vector3(-0.435f, 0.89f, 0.020f), pHandL, pHandL + dirHandL * (0.12f * unitsPerMeter), 1);

                AddSeg(segList, bArmR,  new Vector3(bindShoulderHalfW, 1.43f, zakenCenterZ),  new Vector3(0.339f, 1.22f, 0.010f),  pArmR,  pForeR, 2);
                AddSeg(segList, bForeR, new Vector3(0.339f, 1.22f, 0.010f),                   new Vector3(0.408f, 0.96f, 0.015f),  pForeR, pHandR, 2);
                AddSeg(segList, bHandR, new Vector3(0.408f, 0.96f, 0.015f),                   new Vector3(0.435f, 0.89f, 0.020f),  pHandR, pHandR + dirHandR * (0.12f * unitsPerMeter), 2);
            }
            else
            {
                AddSeg(segList, bArmL,  new Vector3(-0.19f, 1.43f, 0f),     new Vector3(-0.47f, 1.43f, -0.01f), pArmL,  pForeL, 1);
                AddSeg(segList, bForeL, new Vector3(-0.47f, 1.43f, -0.01f), new Vector3(-0.73f, 1.43f, 0f),     pForeL, pHandL, 1);
                AddSeg(segList, bHandL, new Vector3(-0.73f, 1.43f, 0f),     new Vector3(-0.90f, 1.43f, 0f),     pHandL, pHandL + dirHandL * (0.17f * unitsPerMeter), 1);

                AddSeg(segList, bArmR,  new Vector3(0.19f, 1.43f, 0f),     new Vector3(0.47f, 1.43f, -0.01f), pArmR,  pForeR, 2);
                AddSeg(segList, bForeR, new Vector3(0.47f, 1.43f, -0.01f), new Vector3(0.73f, 1.43f, 0f),     pForeR, pHandR, 2);
                AddSeg(segList, bHandR, new Vector3(0.73f, 1.43f, 0f),     new Vector3(0.90f, 1.43f, 0f),     pHandR, pHandR + dirHandR * (0.17f * unitsPerMeter), 2);
            }

            if (!isLeglessWraith)
            {
                Vector3 toeVec = (bindFwd * 0.17f - bindUp * 0.07f) * unitsPerMeter;
                if (isZakenGlb)
                {
                    float ls = swapZakenLegSide ? -1f : 1f;
                    // Exact 0.000mm-continuous hip sockets locked to Skeleton bindHipHalfW & zakenCenterZ (fixes pinched waist & twisted legs!)
                    AddSeg(segList, bUpLegL, new Vector3(-bindHipHalfW * ls, 0.93f, zakenCenterZ), new Vector3(-0.172f * ls, 0.54f, 0.035f), pUpLegL, pLegL, 3);
                    AddSeg(segList, bLegL,   new Vector3(-0.172f * ls, 0.54f, 0.035f),             new Vector3(-0.178f * ls, 0.12f, -0.005f), pLegL,   pFootL, 3);
                    AddSeg(segList, bFootL,  new Vector3(-0.178f * ls, 0.12f, -0.005f),            new Vector3(-0.178f * ls, 0.02f, 0.165f),  pFootL,  pFootL + toeVec, 3);

                    AddSeg(segList, bUpLegR, new Vector3(bindHipHalfW * ls, 0.93f, zakenCenterZ),  new Vector3(0.172f * ls, 0.54f, 0.035f),  pUpLegR, pLegR, 4);
                    AddSeg(segList, bLegR,   new Vector3(0.172f * ls, 0.54f, 0.035f),              new Vector3(0.178f * ls, 0.12f, -0.005f), pLegR,   pFootR, 4);
                    AddSeg(segList, bFootR,  new Vector3(0.178f * ls, 0.12f, -0.005f),             new Vector3(0.178f * ls, 0.02f, 0.165f),  pFootR,  pFootR + toeVec, 4);
                }
                else
                {
                    AddSeg(segList, bUpLegL, new Vector3(-0.108f, 0.93f, 0f),   new Vector3(-0.115f, 0.50f, 0.01f), pUpLegL, pLegL, 3);
                    AddSeg(segList, bLegL,   new Vector3(-0.115f, 0.50f, 0.01f),new Vector3(-0.115f, 0.09f, 0f),    pLegL,   pFootL, 3);
                    AddSeg(segList, bFootL,  new Vector3(-0.115f, 0.09f, 0f),   new Vector3(-0.115f, 0.02f, 0.17f), pFootL,  pFootL + toeVec, 3);

                    AddSeg(segList, bUpLegR, new Vector3(0.108f, 0.93f, 0f),    new Vector3(0.115f, 0.50f, 0.01f),  pUpLegR, pLegR, 4);
                    AddSeg(segList, bLegR,   new Vector3(0.115f, 0.50f, 0.01f), new Vector3(0.115f, 0.09f, 0f),     pLegR,   pFootR, 4);
                    AddSeg(segList, bFootR,  new Vector3(0.115f, 0.09f, 0f),    new Vector3(0.115f, 0.02f, 0.17f),  pFootR,  pFootR + toeVec, 4);
                }
            }

            // Append 3 living Coat spring-bones (segments 18=CoatUpper, 19=CoatTailL, 20=CoatTailR) for Zaken!
            bool hasCoatBones = false;
            if (isZakenGlb && !isLeglessWraith && bones.Length >= 3 &&
                bones[bones.Length - 3] != null && bones[bones.Length - 3].name == "CorsairZakenCoatUpper")
            {
                int bCoatU = bones.Length - 3;
                int bCoatL = bones.Length - 2;
                int bCoatR = bones.Length - 1;
                Vector3 pCU = GetBindOrigin(bindposes, bCoatU);
                Vector3 pCL = GetBindOrigin(bindposes, bCoatL);
                Vector3 pCR = GetBindOrigin(bindposes, bCoatR);
                AddSeg(segList, bCoatU, new Vector3(0f, 0.88f, -0.078f),     new Vector3(0f, 0.44f, -0.340f),     pCU, (pCL + pCR) * 0.5f, 0);
                AddSeg(segList, bCoatL, new Vector3(-0.125f, 0.44f, -0.340f), new Vector3(-0.165f, 0.16f, -0.49f), pCL, pCL - bindUp * (0.28f * unitsPerMeter), 0);
                AddSeg(segList, bCoatR, new Vector3( 0.125f, 0.44f, -0.340f), new Vector3( 0.165f, 0.16f, -0.49f), pCR, pCR - bindUp * (0.28f * unitsPerMeter), 0);
                hasCoatBones = true;
            }

            RetargetSegment[] segs = segList.ToArray();
            Quaternion[] segRots = new Quaternion[segs.Length];
            float[] segLenRatios = new float[segs.Length];
            Vector3[] segCanonDirs = new Vector3[segs.Length];

            for (int s = 0; s < segs.Length; s++)
            {
                Vector3 cVec = segs[s].CanonB - segs[s].CanonA;
                float cLen = Mathf.Max(0.02f, cVec.magnitude);
                segCanonDirs[s] = cVec / cLen;

                Vector3 cInBind = ToBindVec(cVec, bindRight, bindUp, bindFwd, unitsPerMeter);
                Vector3 bVec = segs[s].BindB - segs[s].BindA;
                float bLen = bVec.magnitude;
                if (bLen > 0.005f * unitsPerMeter && cInBind.sqrMagnitude > 0.0001f * uSq)
                {
                    segRots[s] = Quaternion.FromToRotation(cInBind.normalized, bVec / bLen);
                    float minR = (segs[s].Group == 0) ? 0.94f : 0.78f;
                    float maxR = (segs[s].Group == 0) ? 1.06f : 1.25f;
                    segLenRatios[s] = Mathf.Clamp(bLen / cInBind.magnitude, minR, maxR);
                }
                else
                {
                    segRots[s] = Quaternion.identity;
                    segLenRatios[s] = 1.0f;
                }
            }

            // Combine all submeshes into a single multi-material Unity Mesh with smooth 3-bone BoneWeights!
            int totalVerts = 0;
            for (int i = 0; i < subs.Length; i++) totalVerts += subs[i].Verts.Length;

            Vector3[] outVerts = new Vector3[totalVerts];
            Vector3[] outNorms = new Vector3[totalVerts];
            Vector2[] outUvs = new Vector2[totalVerts];
            Vector2[] outUv2 = new Vector2[totalVerts];
            Color32[] outCols = new Color32[totalVerts];
            BoneWeight[] outWeights = new BoneWeight[totalVerts];
            Material[] outMats = new Material[subs.Length];
            int[][] subTris = new int[subs.Length][];

            Color32 black = new Color32(0, 0, 0, 255);
            int vCursor = 0;

            for (int subIdx = 0; subIdx < subs.Length; subIdx++)
            {
                NaglfarGalleonBuilder.SubmeshData sd = subs[subIdx];
                outMats[subIdx] = NaglfarGalleonBuilder.GetPBRMaterial(sd.MatName);

                int baseVertex = vCursor;
                int vc = sd.Verts.Length;
                for (int v = 0; v < vc; v++)
                {
                    Vector3 cv = sd.Verts[v];
                    Vector3 cn = sd.Norms[v];

                    int best0 = 0, best1 = -1, best2 = -1;
                    float w0 = 0f, w1 = 0f, w2 = 0f;

                    // 100% smooth C1 anatomical skinning for Zaken's GLB (zero hard boolean cuts on back, shoulders, sleeves, or legs!)
                    if (isZakenGlb && !isLeglessWraith && segs.Length >= 18)
                    {
                        float absX = Mathf.Abs(cv.x);
                        // Continuous measured torso-arm gap midpoint (diag_back_neck.py):
                        // Y=1.40 -> 0.156, Y=1.32 -> 0.169, Y=1.20 -> 0.196, Y=1.04 -> 0.236, Y=0.96 -> 0.277
                        float gapMidX;
                        if (cv.y >= 1.32f) gapMidX = Mathf.Lerp(0.169f, 0.156f, Mathf.Clamp01((cv.y - 1.32f) / 0.08f));
                        else if (cv.y >= 1.20f) gapMidX = Mathf.Lerp(0.196f, 0.169f, (cv.y - 1.20f) / 0.12f);
                        else if (cv.y >= 1.04f) gapMidX = Mathf.Lerp(0.236f, 0.196f, (cv.y - 1.04f) / 0.16f);
                        else gapMidX = Mathf.Lerp(0.277f, 0.236f, Mathf.Clamp01((cv.y - 0.96f) / 0.08f));

                        // Smooth blend of transition width (narrow inside empty air gap below Y=1.38, wide across shoulder blade Y>=1.38)
                        float shBlend = SmoothStep01(1.34f, 1.43f, cv.y);
                        float armInner = Mathf.Lerp(gapMidX - 0.015f, 0.145f, shBlend);
                        float armOuter = Mathf.Lerp(gapMidX + 0.015f, 0.250f, shBlend);
                        float armX = SmoothStep01(armInner, armOuter, absX);
                        float armYLow = SmoothStep01(0.83f, 0.885f, cv.y);
                        float armYHigh = 1.0f - SmoothStep01(1.44f, 1.52f, cv.y);
                        float armZ = SmoothStep01(-0.21f, -0.10f, cv.z);
                        float armAmt = armX * armYLow * armYHigh * armZ;

                        if (armAmt > 0.005f)
                        {
                            // Smooth shoulder/upper-arm/forearm/hand blending with Spine2 (zero tearing on shoulder blades or cuffs!)
                            int bTorso = (cv.y >= 1.33f) ? 3 : 2;
                            bool isLeftArm = (cv.x < 0f);
                            int idxUpArm = isLeftArm ? 6 : 9;
                            int idxFore = isLeftArm ? 7 : 10;
                            int idxHand = isLeftArm ? 8 : 11;
                            float torsoAmt = 1.0f - armAmt;

                            if (cv.y < 1.02f)
                            {
                                float handT = SmoothStep01(1.00f, 0.92f, cv.y);
                                best0 = idxFore;  w0 = (1.0f - handT) * armAmt;
                                best1 = idxHand;  w1 = handT * armAmt;
                                best2 = bTorso;   w2 = torsoAmt;
                            }
                            else
                            {
                                float elbowT = SmoothStep01(1.27f, 1.15f, cv.y);
                                best0 = idxUpArm; w0 = (1.0f - elbowT) * armAmt;
                                best1 = idxFore;  w1 = elbowT * armAmt;
                                best2 = bTorso;   w2 = torsoAmt;
                            }
                            if (w1 > w0) { int tb = best0; best0 = best1; best1 = tb; float tw = w0; w0 = w1; w1 = tw; }
                            if (w2 > w0) { int tb = best0; best0 = best2; best2 = tb; float tw = w0; w0 = w2; w2 = tw; }
                        }
                        else if (cv.y < 0.94f)
                        {
                            // Exact measured back-coat separation curve (diag_coat_vs_legs.py)
                            float coatEdgeZ;
                            if (cv.y >= 0.72f) coatEdgeZ = Mathf.Lerp(-0.075f, -0.055f, (cv.y - 0.72f) / 0.14f);
                            else if (cv.y >= 0.50f) coatEdgeZ = Mathf.Lerp(-0.195f, -0.075f, (cv.y - 0.50f) / 0.22f);
                            else coatEdgeZ = Mathf.Lerp(-0.275f, -0.195f, Mathf.Clamp01((cv.y - 0.20f) / 0.30f));

                            float backCoat = SmoothStep01(coatEdgeZ + 0.020f, coatEdgeZ - 0.032f, cv.z);
                            // Completely smooth 3D sideCoat — NEVER reaches forward onto puffy front/outer thighs!
                            float sideCoat = SmoothStep01(coatEdgeZ + 0.018f, coatEdgeZ - 0.032f, cv.z)
                                           * SmoothStep01(0.88f, 0.78f, cv.y)
                                           * SmoothStep01(0.255f, 0.305f, absX);
                            float coatFactor = Mathf.Max(backCoat, sideCoat);

                            float hipBlend = SmoothStep01(0.92f, 0.74f, cv.y);
                            float crotchPin = (1.0f - SmoothStep01(0.015f, 0.060f, absX)) * SmoothStep01(0.72f, 0.86f, cv.y);
                            float legAmt = (1.0f - coatFactor) * hipBlend * (1.0f - crotchPin);

                            bool useLeftLeg = swapZakenLegSide ? (cv.x >= 0f) : (cv.x < 0f);
                            int idxUpLeg = useLeftLeg ? 12 : 15;
                            int idxKnee = useLeftLeg ? 13 : 16;
                            int idxFoot = useLeftLeg ? 14 : 17;

                            if (hasCoatBones && coatFactor > 0.01f)
                            {
                                // Living 3-bone heavy-leather swallowtail coat:
                                // Above Y=0.40 (ALL center silver buttons!): 100% unified bCoatUpper (ZERO teardrop buttons, ZERO slit tear!)
                                // Below Y=0.40 (real open swallowtail slit): splits cleanly into independent CoatTailL (19) & CoatTailR (20)!
                                float coatAmt = coatFactor * SmoothStep01(0.92f, 0.76f, cv.y);
                                float hipAmt = Mathf.Max(0f, 1.0f - legAmt - coatAmt);
                                float tailSplit = SmoothStep01(0.46f, 0.34f, cv.y) * SmoothStep01(0.005f, 0.055f, absX);
                                // tTailL is placed strictly at -bindRight (matches cv.x < 0 unconditionally!)
                                bool useLeftTail = (cv.x < 0f);
                                int idxTail = useLeftTail ? 19 : 20;

                                if (legAmt > 0.02f)
                                {
                                    int bLegDom = (cv.y < 0.52f) ? idxKnee : idxUpLeg;
                                    int bCoatDom = (tailSplit > 0.5f) ? idxTail : 18;
                                    best0 = bCoatDom; w0 = coatAmt;
                                    best1 = bLegDom;  w1 = legAmt;
                                    best2 = 0;        w2 = hipAmt;
                                }
                                else
                                {
                                    best0 = 18;      w0 = coatAmt * (1.0f - tailSplit);
                                    best1 = idxTail; w1 = coatAmt * tailSplit;
                                    best2 = 0;       w2 = hipAmt;
                                }
                            }
                            else
                            {
                                float hipAmt = 1.0f - legAmt;
                                if (legAmt <= 0.01f)
                                {
                                    best0 = 0; w0 = 1.0f;
                                }
                                else if (cv.y < 0.22f)
                                {
                                    float ankleT = SmoothStep01(0.18f, 0.08f, cv.y);
                                    best0 = idxKnee; w0 = (1.0f - ankleT) * legAmt;
                                    best1 = idxFoot; w1 = ankleT * legAmt;
                                    best2 = 0;       w2 = hipAmt;
                                }
                                else
                                {
                                    float kneeT = SmoothStep01(0.61f, 0.45f, cv.y);
                                    best0 = idxUpLeg; w0 = (1.0f - kneeT) * legAmt;
                                    best1 = idxKnee;  w1 = kneeT * legAmt;
                                    best2 = 0;        w2 = hipAmt;
                                }
                            }

                            if (w1 > w0) { int tb = best0; best0 = best1; best1 = tb; float tw = w0; w0 = w1; w1 = tw; }
                            if (w2 > w0) { int tb = best0; best0 = best2; best2 = tb; float tw = w0; w0 = w2; w2 = tw; }
                        }
                        else
                        {
                            // Smooth upper torso / chest / waist / neck / head (Group 0 strictly!)
                            for (int s = 0; s < 6; s++)
                            {
                                float d = DistancePointToSegment(cv, segs[s].CanonA, segs[s].CanonB);
                                float w = 1.0f / Mathf.Pow(d + 0.056f, 2.6f);
                                if (w > w0) { best2 = best1; w2 = w1; best1 = best0; w1 = w0; best0 = s; w0 = w; }
                                else if (w > w1) { best2 = best1; w2 = w1; best1 = s; w1 = w; }
                                else if (w > w2) { best2 = s; w2 = w; }
                            }
                        }
                    }
                    else
                    {
                        for (int s = 0; s < segs.Length; s++)
                        {
                            int grp = segs[s].Group;
                            if (!isZakenGlb)
                            {
                                // Strict anatomical T-pose domain separation for Undead Crew
                                if (grp == 1 && (cv.x > -0.175f || cv.y < 1.355f)) continue;
                                if (grp == 2 && (cv.x <  0.175f || cv.y < 1.355f)) continue;
                                if (grp == 3 && cv.x >  0.015f) continue;
                                if (grp == 4 && cv.x < -0.015f) continue;
                                if (grp == 0 && Mathf.Abs(cv.x) > 0.25f && cv.y > 1.355f && cv.y < 1.52f) continue;
                            }

                            float d = DistancePointToSegment(cv, segs[s].CanonA, segs[s].CanonB);
                            float smoothRad = isZakenGlb ? 0.056f : 0.034f;
                            float smoothPow = isZakenGlb ? 2.6f : 3.2f;
                            float w = 1.0f / Mathf.Pow(d + smoothRad, smoothPow);

                            if (w > w0)
                            {
                                best2 = best1; w2 = w1;
                                best1 = best0; w1 = w0;
                                best0 = s; w0 = w;
                            }
                            else if (w > w1)
                            {
                                best2 = best1; w2 = w1;
                                best1 = s; w1 = w;
                            }
                            else if (w > w2)
                            {
                                best2 = s; w2 = w;
                            }
                        }
                    }

                    if (w1 < w0 * 0.04f) { w1 = 0f; best1 = -1; }
                    if (w2 < w0 * 0.04f) { w2 = 0f; best2 = -1; }
                    float wSum = Mathf.Max(1e-6f, w0 + w1 + w2);
                    w0 /= wSum; w1 /= wSum; w2 /= wSum;

                    Vector3 bv = MapBodyOrLimbVertexToBind(cv, segs[best0], segCanonDirs[best0], segRots[best0], segLenRatios[best0], hipCenter, shoulderCenter, bindRight, bindUp, bindFwd, unitsPerMeter, zakenCenterZ) * w0;
                    Vector3 bn = MapBodyOrLimbNormalToBind(cn, segs[best0].Group, segRots[best0], bindRight, bindUp, bindFwd) * w0;

                    if (best1 >= 0 && w1 > 0f)
                    {
                        bv += MapBodyOrLimbVertexToBind(cv, segs[best1], segCanonDirs[best1], segRots[best1], segLenRatios[best1], hipCenter, shoulderCenter, bindRight, bindUp, bindFwd, unitsPerMeter, zakenCenterZ) * w1;
                        bn += MapBodyOrLimbNormalToBind(cn, segs[best1].Group, segRots[best1], bindRight, bindUp, bindFwd) * w1;
                    }
                    if (best2 >= 0 && w2 > 0f)
                    {
                        bv += MapBodyOrLimbVertexToBind(cv, segs[best2], segCanonDirs[best2], segRots[best2], segLenRatios[best2], hipCenter, shoulderCenter, bindRight, bindUp, bindFwd, unitsPerMeter, zakenCenterZ) * w2;
                        bn += MapBodyOrLimbNormalToBind(cn, segs[best2].Group, segRots[best2], bindRight, bindUp, bindFwd) * w2;
                    }

                    outVerts[vCursor] = bv;
                    outNorms[vCursor] = (bn.sqrMagnitude > 1e-6f) ? bn.normalized : Vector3.up;
                    outUvs[vCursor] = sd.Uvs[v];
                    outUv2[vCursor] = new Vector2((cv.x + cv.z) * 8.0f, cv.y * 8.0f);
                    outCols[vCursor] = black;
                    outWeights[vCursor] = PackBoneWeight(
                        segs[best0].BoneIdx, w0,
                        best1 >= 0 ? segs[best1].BoneIdx : 0, w1,
                        best2 >= 0 ? segs[best2].BoneIdx : 0, w2);

                    vCursor++;
                }

                int[] srcTris = sd.Tris;
                int[] dstTris = new int[srcTris.Length];
                for (int t = 0; t < srcTris.Length; t += 3)
                {
                    dstTris[t + 0] = baseVertex + srcTris[t + 0];
                    if (flipWinding)
                    {
                        dstTris[t + 1] = baseVertex + srcTris[t + 2];
                        dstTris[t + 2] = baseVertex + srcTris[t + 1];
                    }
                    else
                    {
                        dstTris[t + 1] = baseVertex + srcTris[t + 1];
                        dstTris[t + 2] = baseVertex + srcTris[t + 2];
                    }
                }
                subTris[subIdx] = dstTris;
            }

            Mesh m = new Mesh();
            m.name = "NaglfarSkinnedPirate_" + resourceName;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            if (totalVerts > 65000)
            {
                m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }
            m.vertices = outVerts;
            m.normals = outNorms;
            m.uv = outUvs;
            m.uv2 = outUv2;
            m.colors32 = outCols;
            m.boneWeights = outWeights;
            m.bindposes = bindposes;
            m.subMeshCount = subs.Length;
            for (int subIdx = 0; subIdx < subs.Length; subIdx++)
            {
                m.SetTriangles(subTris[subIdx], subIdx);
            }
            m.RecalculateBounds();
            m.RecalculateTangents();

            CachedSkinnedPirateAsset built = new CachedSkinnedPirateAsset();
            built.SkinnedMesh = m;
            built.Materials = outMats;
            s_skinnedMeshCache[cacheKey] = built;
            return built;
        }

        private static void AddSeg(List<RetargetSegment> list, int boneIdx, Vector3 canonA, Vector3 canonB, Vector3 bindA, Vector3 bindB, int grp)
        {
            RetargetSegment s = new RetargetSegment();
            s.BoneIdx = boneIdx;
            s.CanonA = canonA;
            s.CanonB = canonB;
            s.BindA = bindA;
            s.BindB = bindB;
            s.Group = grp;
            list.Add(s);
        }

        private static Vector3 GetBindOrigin(Matrix4x4[] bindposes, int idx)
        {
            if (idx < 0 || idx >= bindposes.Length) return Vector3.zero;
            return bindposes[idx].inverse.MultiplyPoint3x4(Vector3.zero);
        }

        private static Vector3 ToBindVec(Vector3 v, Vector3 bRight, Vector3 bUp, Vector3 bFwd, float scale)
        {
            return (bRight * v.x + bUp * v.y + bFwd * v.z) * scale;
        }

        private static float DistancePointToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            float t = (lenSq > 1e-6f) ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            float t = (Mathf.Abs(denom) > 1e-6f) ? Mathf.Clamp01((x - edge0) / denom) : 0f;
            return t * t * (3f - 2f * t);
        }

        private static Vector3 MapBodyOrLimbVertexToBind(
            Vector3 cv,
            RetargetSegment seg,
            Vector3 canonDir,
            Quaternion segRot,
            float lenRatio,
            Vector3 hipCenter,
            Vector3 shoulderCenter,
            Vector3 bRight,
            Vector3 bUp,
            Vector3 bFwd,
            float unitsPerMeter,
            float centerZOffset)
        {
            // Group 0 (Torso, Stomach, Belt, Chest, Neck, Head & Hat):
            // Anchor directly along the straight anatomical plumline from hip-socket midpoint (y=0.93) to shoulder midpoint (y=1.43)
            // using centerZOffset so Zaken's Group 0 matches UpLegL/R and ArmL/R sockets to 0.000mm!
            if (seg.Group == 0)
            {
                float tAxis = Mathf.Clamp01((cv.y - 0.93f) / 0.50f);
                Vector3 axisOrigin = Vector3.Lerp(hipCenter, shoulderCenter, tAxis);
                float canonOriginY = Mathf.Lerp(0.93f, 1.43f, tAxis);
                Vector3 offsetMeters = new Vector3(cv.x, cv.y - canonOriginY, cv.z - centerZOffset);
                return axisOrigin + ToBindVec(offsetMeters, bRight, bUp, bFwd, unitsPerMeter);
            }

            Vector3 rel = cv - seg.CanonA;
            float along = Vector3.Dot(rel, canonDir);
            Vector3 perp = rel - canonDir * along;
            Vector3 scaledLocal = canonDir * (along * lenRatio) + perp;
            Vector3 localInBind = ToBindVec(scaledLocal, bRight, bUp, bFwd, unitsPerMeter);
            return seg.BindA + (segRot * localInBind);
        }

        private static Vector3 MapBodyOrLimbNormalToBind(
            Vector3 cn,
            int group,
            Quaternion segRot,
            Vector3 bRight,
            Vector3 bUp,
            Vector3 bFwd)
        {
            Vector3 nInBind = bRight * cn.x + bUp * cn.y + bFwd * cn.z;
            if (group == 0) return nInBind;
            return segRot * nInBind;
        }

        private static BoneWeight PackBoneWeight(int b0, float w0, int b1, float w1, int b2, float w2)
        {
            if (b1 == b0) { w0 += w1; w1 = 0f; }
            if (b2 == b0) { w0 += w2; w2 = 0f; }
            else if (b2 == b1 && w1 > 0f) { w1 += w2; w2 = 0f; }

            if (w1 == 0f && w2 > 0f)
            {
                b1 = b2; w1 = w2; w2 = 0f;
            }
            if (w1 > w0)
            {
                int tb = b0; b0 = b1; b1 = tb;
                float tw = w0; w0 = w1; w1 = tw;
            }
            if (w2 > w1)
            {
                int tb = b1; b1 = b2; b2 = tb;
                float tw = w1; w1 = w2; w2 = tw;
            }

            float sum = Mathf.Max(1e-6f, w0 + w1 + w2);
            BoneWeight bw = new BoneWeight();
            bw.boneIndex0 = b0;
            bw.weight0 = w0 / sum;
            bw.boneIndex1 = (w1 > 0f) ? b1 : b0;
            bw.weight1 = w1 / sum;
            bw.boneIndex2 = (w2 > 0f) ? b2 : b0;
            bw.weight2 = w2 / sum;
            bw.boneIndex3 = 0;
            bw.weight3 = 0f;
            return bw;
        }

        private static void ClampLossyScale(Transform t, float desiredWorldScale)
        {
            float lx = Mathf.Abs(t.lossyScale.x);
            if (lx > desiredWorldScale * 2.2f && lx > 0.01f)
            {
                t.localScale *= (desiredWorldScale / lx);
            }
        }
    }
}
