using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Subtle warm amber-gold breathing light for Immortal Zaken's Earring on the ground or Item Stand.
    /// Never added to ear-worn instances so it cannot wash out the player's face.
    /// </summary>
    public class ZakenEarringWorldGlow : MonoBehaviour
    {
        private Light m_light;
        private float m_phase;

        private void Awake()
        {
            m_light = GetComponentInChildren<Light>(true);
            m_phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            if (m_light != null)
            {
                m_light.intensity = 0.40f + 0.12f * Mathf.Sin(Time.time * 2.3f + m_phase);
            }
        }
    }

    /// <summary>
    /// 2-DOF damped gravity + head-acceleration spring-pendulum simulating real weight
    /// on articulated ear-worn Zaken earrings (static earlobe sag + 0.18x hoop / 0.82x pendant swing).
    /// </summary>
    public class ZakenEarWornPendulum : MonoBehaviour
    {
        public Transform HoopRoot;
        public Transform PendantRoot;
        public Transform HeadBone;
        public float EarSide = 1f;     // +1 = Right ear, -1 = Left ear
        public float RollSideSign = 1f; // Guards jaw-clearance roll clamp on mirrored rigs
        public float MassScale = 1.0f; // 1.0f = Zaken (0.3 kg), 1.18f = Immortal Zaken (0.4 kg)

        private const float StaticSagLocalY = -0.005f; // ~ -0.7 mm at 0.135x scale
        private const float MinOutwardRollDeg = 7.5f;
        private const float MaxOutwardRollDeg = 30f;
        private const float BaseOmega = 16.5f;
        private const float DampingRatio = 0.34f;
        private const float HeadAccelFactor = 0.42f;
        private const float GravityMetersPerSec2 = 9.81f;

        private Vector3 m_prevPos;
        private Vector3 m_prevVel;
        private bool m_hasPrev;
        private float m_pitchDeg;
        private float m_rollDeg;
        private float m_pitchVel;
        private float m_rollVel;

        private void OnEnable()
        {
            m_hasPrev = false;
            m_prevVel = Vector3.zero;
            m_pitchDeg = 0f;
            m_rollDeg = 0f;
            m_pitchVel = 0f;
            m_rollVel = 0f;
        }

        private void LateUpdate()
        {
            if (HoopRoot == null || PendantRoot == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;
            if (dt > 0.05f) dt = 0.05f;

            Vector3 curPos = transform.position;
            Vector3 accel = Vector3.zero;
            float effSide = (HeadBone != null)
                ? ((Vector3.Dot(transform.right, curPos - HeadBone.position) >= 0f) ? 1f : -1f)
                : (EarSide * ((RollSideSign < 0f) ? -1f : 1f));

            if (!m_hasPrev || (curPos - m_prevPos).sqrMagnitude > 4.0f)
            {
                m_prevPos = curPos;
                m_prevVel = Vector3.zero;
                m_pitchVel = 0f;
                m_rollVel = 0f;
                m_rollDeg = MinOutwardRollDeg * effSide;
                m_hasPrev = true;
            }
            else
            {
                Vector3 instVel = (curPos - m_prevPos) / dt;
                Vector3 rawAccel = (instVel - m_prevVel) / dt;
                if (rawAccel.sqrMagnitude > 2025f)
                {
                    rawAccel = rawAccel.normalized * 45f;
                }
                accel = rawAccel;
                m_prevVel = Vector3.Lerp(m_prevVel, instVel, Mathf.Clamp01(dt * 18f));
                m_prevPos = curPos;
            }

            // Effective gravity vector in world space (downward minus inertial lag from head acceleration)
            Vector3 effDownWorld = Vector3.down - accel * (HeadAccelFactor / GravityMetersPerSec2);
            Vector3 localDown = transform.InverseTransformDirection(effDownWorld);
            if (localDown.sqrMagnitude < 1e-4f)
            {
                localDown = Vector3.down;
            }

            float targetPitch = Mathf.Atan2(-localDown.z, -localDown.y) * Mathf.Rad2Deg;
            float targetRoll = Mathf.Atan2(localDown.x, -localDown.y) * Mathf.Rad2Deg;
            targetPitch = Mathf.Clamp(targetPitch, -32f, 32f);

            float targetOutRoll = Mathf.Clamp(targetRoll * effSide, MinOutwardRollDeg, MaxOutwardRollDeg);
            targetRoll = targetOutRoll * effSide;

            float omega = BaseOmega / Mathf.Sqrt(Mathf.Max(0.5f, MassScale));
            float k = omega * omega;
            float c = 2f * DampingRatio * omega;

            m_pitchVel += ((targetPitch - m_pitchDeg) * k - m_pitchVel * c) * dt;
            m_rollVel += ((targetRoll - m_rollDeg) * k - m_rollVel * c) * dt;
            m_pitchDeg += m_pitchVel * dt;
            m_rollDeg += m_rollVel * dt;

            if (m_pitchDeg < -32f)
            {
                m_pitchDeg = -32f;
                if (m_pitchVel < 0f) m_pitchVel *= -0.15f;
            }
            else if (m_pitchDeg > 32f)
            {
                m_pitchDeg = 32f;
                if (m_pitchVel > 0f) m_pitchVel *= -0.15f;
            }

            float outRoll = m_rollDeg * effSide;
            if (outRoll < MinOutwardRollDeg)
            {
                m_rollDeg = MinOutwardRollDeg * effSide;
                if (m_rollVel * effSide < 0f) m_rollVel *= -0.15f;
            }
            else if (outRoll > MaxOutwardRollDeg)
            {
                m_rollDeg = MaxOutwardRollDeg * effSide;
                if (m_rollVel * effSide > 0f) m_rollVel *= -0.15f;
            }

            // Coupled 2-part articulated swing: 0.18x hoop tilt + 0.82x pendant swing around hinge axle
            Quaternion yawQ = Quaternion.Euler(0f, EarSide * -68f, 0f);
            Quaternion hoopSwing = Quaternion.Euler(m_pitchDeg * 0.18f, 0f, m_rollDeg * 0.18f);
            Quaternion pendSwing = Quaternion.Euler(m_pitchDeg * 0.82f, 0f, m_rollDeg * 0.82f);

            HoopRoot.localPosition = new Vector3(0f, StaticSagLocalY, 0f);
            HoopRoot.localRotation = hoopSwing * yawQ;
            PendantRoot.localRotation = Quaternion.Inverse(yawQ) * pendSwing * yawQ;
        }
    }

    /// <summary>
    /// Attaches equipped Zaken Earrings directly to the player's Head bone using exact bindpose basis algebra
    /// (matching CorsairDebuffAndVisualSystem across Valheim's 100x FBX skeleton scale).
    /// Syncs Earring I (Right Ear) and Earring II (Left Ear) over ZDO for multiplayer visibility.
    /// </summary>
    public class ZakenPlayerEarController : MonoBehaviour
    {
        private const string ZdoKeyRightEar = "pir_ear_r";
        private const string ZdoKeyLeftEar = "pir_ear_l";
        private const float PollInterval = 0.20f;
        private const float EarUpMeters = 0.076f;
        private const float EarFwdMeters = 0.039f;
        private const float EarDefaultSideMeters = 0.076f;
        private const float EarWorldScale = 0.135f;

        private Player m_player;
        private VisEquipment m_vis;
        private ZNetView m_nview;
        private float m_pollTimer;

        private Transform m_headBone;
        private Vector3 m_headLocalRight = Vector3.right;
        private Vector3 m_headLocalUp = Vector3.up;
        private Vector3 m_headLocalFwd = Vector3.forward;
        private float m_oneMeterLocal = 1.0f;
        private float m_earRightMeters = EarDefaultSideMeters;
        private float m_rollSideSign = 1.0f;
        private bool m_basisResolved;

        private int m_rightKind = -1;
        private int m_leftKind = -1;
        private GameObject m_rightMount;
        private GameObject m_leftMount;

        private void Awake()
        {
            m_player = GetComponent<Player>();
            m_vis = GetComponent<VisEquipment>();
            m_nview = GetComponent<ZNetView>();
            m_pollTimer = 0.05f;
        }

        private void OnDestroy()
        {
            DestroyMount(ref m_rightMount);
            DestroyMount(ref m_leftMount);
        }

        private static void DestroyMount(ref GameObject mount)
        {
            if (mount != null)
            {
                UnityEngine.Object.Destroy(mount);
                mount = null;
            }
        }

        private void Update()
        {
            if (m_player == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                return;
            }

            m_pollTimer -= Time.deltaTime;
            if (m_pollTimer > 0f) return;
            m_pollTimer = PollInterval;

            if (m_vis == null) m_vis = GetComponent<VisEquipment>();
            if (m_nview == null) m_nview = GetComponent<ZNetView>();

            int wantRight = 0;
            int wantLeft = 0;
            bool isLocal = (m_player == Player.m_localPlayer);

            if (isLocal)
            {
                ItemDrop.ItemData rightItem;
                ItemDrop.ItemData leftItem;
                ZakenEarringItems.ReadLocalEquippedItems(m_player, out rightItem, out leftItem);
                wantRight = ZakenEarringItems.GetEarringKind(rightItem);
                wantLeft = ZakenEarringItems.GetEarringKind(leftItem);

                int activeKind;
                int activeQuality;
                ZakenEarringStats.TryGetActiveEarring(m_player, out activeKind, out activeQuality);

                if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
                {
                    ZDO zdo = m_nview.GetZDO();
                    if (zdo != null)
                    {
                        if (zdo.GetInt(ZdoKeyRightEar, 0) != wantRight)
                        {
                            zdo.Set(ZdoKeyRightEar, wantRight);
                        }
                        if (zdo.GetInt(ZdoKeyLeftEar, 0) != wantLeft)
                        {
                            zdo.Set(ZdoKeyLeftEar, wantLeft);
                        }
                        if (zdo.GetInt(ZakenEarringStats.ZdoKeyQuality, 1) != activeQuality)
                        {
                            zdo.Set(ZakenEarringStats.ZdoKeyQuality, activeQuality);
                        }
                    }
                }

                ZakenEarringStats.EnsureUpgradeRecipesKnown(m_player);
                ZakenEarringStats.SyncPlayerStatusEffect(m_player);
            }
            else if (m_nview != null && m_nview.IsValid())
            {
                ZDO zdo = m_nview.GetZDO();
                if (zdo != null)
                {
                    wantRight = zdo.GetInt(ZdoKeyRightEar, 0);
                    wantLeft = zdo.GetInt(ZdoKeyLeftEar, 0);
                }
            }

            if (wantRight == 0 && wantLeft == 0)
            {
                if (m_rightKind != 0)
                {
                    DestroyMount(ref m_rightMount);
                    m_rightKind = 0;
                }
                if (m_leftKind != 0)
                {
                    DestroyMount(ref m_leftMount);
                    m_leftKind = 0;
                }
                return;
            }

            if (!m_basisResolved || m_headBone == null)
            {
                TryResolveHeadBasis();
            }
            if (m_headBone == null) return;

            if (wantRight != m_rightKind || (wantRight > 0 && (m_rightMount == null || m_rightMount.transform.parent != m_headBone)))
            {
                RebuildEar(true, wantRight);
                m_rightKind = wantRight;
            }
            if (wantLeft != m_leftKind || (wantLeft > 0 && (m_leftMount == null || m_leftMount.transform.parent != m_headBone)))
            {
                RebuildEar(false, wantLeft);
                m_leftKind = wantLeft;
            }
        }

        private void RebuildEar(bool isRight, int kind)
        {
            if (isRight) DestroyMount(ref m_rightMount);
            else DestroyMount(ref m_leftMount);

            if (kind <= 0 || m_headBone == null) return;

            float side = isRight ? 1f : -1f;
            bool isImmortal = (kind == 2);

            GameObject mount = new GameObject(isRight ? "ZakenEar_Right" : "ZakenEar_Left");
            mount.transform.SetParent(m_headBone, false);
            mount.transform.localPosition =
                m_headLocalRight * (side * m_earRightMeters * m_oneMeterLocal) +
                m_headLocalUp * (EarUpMeters * m_oneMeterLocal) +
                m_headLocalFwd * (EarFwdMeters * m_oneMeterLocal);
            mount.transform.localRotation = Quaternion.LookRotation(m_headLocalFwd, m_headLocalUp);
            mount.transform.localScale = Vector3.one * (EarWorldScale * m_oneMeterLocal);

            Transform hoopRoot;
            Transform pendantRoot;
            ZakenEarringItems.AssembleArticulatedEarringVisual(mount.transform, isImmortal, out hoopRoot, out pendantRoot, false);

            if (hoopRoot != null && pendantRoot != null)
            {
                hoopRoot.localRotation = Quaternion.Euler(0f, side * -68f, 0f);
                ZakenEarWornPendulum pend = mount.AddComponent<ZakenEarWornPendulum>();
                pend.HoopRoot = hoopRoot;
                pend.PendantRoot = pendantRoot;
                pend.HeadBone = m_headBone;
                pend.EarSide = side;
                pend.RollSideSign = m_rollSideSign;
                pend.MassScale = isImmortal ? 1.18f : 1.0f;
            }

            if (isRight) m_rightMount = mount;
            else m_leftMount = mount;
        }

        private void TryResolveHeadBasis()
        {
            m_basisResolved = false;
            m_headBone = null;

            SkinnedMeshRenderer smr = (m_vis != null) ? m_vis.m_bodyModel : null;
            if (smr == null)
            {
                SkinnedMeshRenderer[] all = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].sharedMesh != null && all[i].bones != null && all[i].bones.Length >= 8)
                    {
                        smr = all[i];
                        break;
                    }
                }
            }

            Transform[] bones = (smr != null) ? smr.bones : null;
            Matrix4x4[] bindposes = (smr != null && smr.sharedMesh != null) ? smr.sharedMesh.bindposes : null;
            bool hasBind = (bones != null && bindposes != null && bindposes.Length == bones.Length && bones.Length >= 8);

            int bHips = -1;
            int bHead = -1;
            if (hasBind)
            {
                bHips = FindBoneIndex(bones, 0, "Hips", "Pelvis");
                int bSpine = FindBoneIndex(bones, bHips, "Spine");
                int bSpine1 = FindBoneIndex(bones, bSpine, "Spine1");
                int bSpine2 = FindBoneIndex(bones, bSpine1, "Spine2");
                int bNeck = FindBoneIndex(bones, bSpine2, "Neck");
                bHead = FindBoneIndex(bones, bNeck, "Head");
                if (bHead >= 0 && bHead < bones.Length && bones[bHead] != null)
                {
                    m_headBone = bones[bHead];
                }
            }

            if (m_headBone == null)
            {
                if (m_vis != null && m_vis.m_helmet != null) m_headBone = m_vis.m_helmet;
                else m_headBone = FindBoneRecursive(transform, "Head");
            }
            if (m_headBone == null) return;

            float playerScale = (m_player != null) ? Mathf.Max(0.1f, Mathf.Abs(m_player.transform.lossyScale.y)) : 1.0f;
            float headLossy = Mathf.Max(1e-4f, Mathf.Abs(m_headBone.lossyScale.y));
            m_oneMeterLocal = playerScale / headLossy;

            bool gotAxes = false;
            if (m_vis != null && m_vis.m_helmet != null)
            {
                Vector3 hr = m_headBone.InverseTransformDirection(m_vis.m_helmet.right);
                Vector3 hu = m_headBone.InverseTransformDirection(m_vis.m_helmet.up);
                Vector3 hf = m_headBone.InverseTransformDirection(m_vis.m_helmet.forward);
                if (hr.sqrMagnitude > 1e-8f && hu.sqrMagnitude > 1e-8f && hf.sqrMagnitude > 1e-8f)
                {
                    m_headLocalRight = hr.normalized;
                    m_headLocalUp = hu.normalized;
                    m_headLocalFwd = hf.normalized;
                    gotAxes = true;
                }
            }

            if (!gotAxes && hasBind && bHead >= 0 && bHead < bindposes.Length)
            {
                int bArmL = FindBoneIndex(bones, bHips, "LeftArm");
                int bArmR = FindBoneIndex(bones, bHips, "RightArm");
                int bLegL = FindBoneIndex(bones, bHips, "LeftLeg", "LeftCalf");
                int bFootL = FindBoneIndex(bones, bLegL, "LeftFoot");
                int bLegR = FindBoneIndex(bones, bHips, "RightLeg", "RightCalf");
                int bFootR = FindBoneIndex(bones, bLegR, "RightFoot");

                Vector3 pHead = GetBindOrigin(bindposes, bHead);
                Vector3 pFootMid = (GetBindOrigin(bindposes, bFootL) + GetBindOrigin(bindposes, bFootR)) * 0.5f;
                Vector3 pArmL = GetBindOrigin(bindposes, bArmL);
                Vector3 pArmR = GetBindOrigin(bindposes, bArmR);

                Vector3 bindUp = pHead - pFootMid;
                float headToAnkle = bindUp.magnitude;
                float unitsPerMeter = (headToAnkle > 1e-5f) ? (headToAnkle / 1.49f) : 1.0f;
                bindUp = (headToAnkle > 1e-5f) ? (bindUp / headToAnkle) : Vector3.up;

                Vector3 bindRight = Vector3.ProjectOnPlane(pArmR - pArmL, bindUp);
                if (bindRight.sqrMagnitude < 1e-6f * unitsPerMeter * unitsPerMeter)
                {
                    bindRight = Vector3.right;
                }
                bindRight.Normalize();

                Vector3 bindFwd = Vector3.Cross(bindRight, bindUp);
                if (bindFwd.sqrMagnitude < 1e-6f)
                {
                    bindFwd = Vector3.forward;
                }
                bindFwd.Normalize();

                if (smr != null && m_player != null)
                {
                    Vector3 smrLocalFwd = smr.transform.InverseTransformDirection(m_player.transform.forward);
                    if (Vector3.Dot(bindFwd, smrLocalFwd) < 0f)
                    {
                        bindFwd = -bindFwd;
                    }
                }

                Matrix4x4 headBind = bindposes[bHead];
                Vector3 hlRight = headBind.MultiplyVector(bindRight);
                Vector3 hlUp = headBind.MultiplyVector(bindUp);
                Vector3 hlFwd = headBind.MultiplyVector(bindFwd);
                if (hlRight.sqrMagnitude > 1e-8f && hlUp.sqrMagnitude > 1e-8f && hlFwd.sqrMagnitude > 1e-8f)
                {
                    m_headLocalRight = hlRight.normalized;
                    m_headLocalUp = hlUp.normalized;
                    m_headLocalFwd = hlFwd.normalized;
                    gotAxes = true;
                }
            }

            if (!gotAxes) return;

            m_rollSideSign = (Vector3.Dot(Vector3.Cross(m_headLocalUp, m_headLocalFwd), m_headLocalRight) < 0f) ? -1f : 1f;
            m_earRightMeters = EarDefaultSideMeters;
            m_basisResolved = true;
        }

        private static Transform FindBoneRecursive(Transform root, string exactName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, exactName, StringComparison.OrdinalIgnoreCase)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform hit = FindBoneRecursive(root.GetChild(i), exactName);
                if (hit != null) return hit;
            }
            return null;
        }

        private static int FindBoneIndex(Transform[] bones, int fallback, params string[] keys)
        {
            for (int k = 0; k < keys.Length; k++)
            {
                string key = keys[k];
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] != null && string.Equals(bones[i].name, key, StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                }
            }
            for (int k = 0; k < keys.Length; k++)
            {
                string key = keys[k];
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] != null && bones[i].name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return i;
                    }
                }
            }
            return Mathf.Clamp(fallback, 0, Math.Max(0, bones.Length - 1));
        }

        private static Vector3 GetBindOrigin(Matrix4x4[] bindposes, int idx)
        {
            if (idx < 0 || idx >= bindposes.Length) return Vector3.zero;
            Matrix4x4 inv = bindposes[idx].inverse;
            return new Vector3(inv.m03, inv.m13, inv.m23);
        }
    }

    /// <summary>
    /// Registers articulated 3D models, subtly distinguished Lineage 2 High Five icons,
    /// weight/pendulum ear-wear rendering, and Valheim ItemDrop prefabs for:
    ///   - PotF_Earring_Zaken          ("Серьга Закена", 0.3)
    ///   - PotF_Earring_ImmortalZaken  ("Серьга Бессмертного Закена", 0.4)
    /// Models, ear-worn visuals, and physical weight only — no combat stats, buffs,
    /// StatusEffects, crafting recipes, or boss loot table entries yet.
    /// </summary>
    public static class ZakenEarringItems
    {
        public const string PrefabZakenEarring = "PotF_Earring_Zaken";
        public const string PrefabImmortalZakenEarring = "PotF_Earring_ImmortalZaken";
        public const string CustomDataJewelryType = "PotF_JewelryType";
        public const string CustomDataStandaloneEar = "pir_ear_eq";

        public const string ResHoopZaken = "ZakenEarringHoopMesh.bin.gz";
        public const string ResPendantZaken = "ZakenEarringPendantMesh.bin.gz";
        public const string ResHoopImmortal = "ImmortalZakenEarringHoopMesh.bin.gz";
        public const string ResPendantImmortal = "ImmortalZakenEarringPendantMesh.bin.gz";

        private static bool s_registered;
        private static Sprite s_zakenIcon;
        private static Sprite s_immortalZakenIcon;

        private static readonly MethodInfo s_invChangedMethod =
            AccessTools.Method(typeof(Inventory), "Changed");

        public static void Init()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= RegisterAll;
            PrefabManager.OnVanillaPrefabsAvailable += RegisterAll;
        }

        public static void Shutdown()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= RegisterAll;
            s_registered = false;
        }

        public static bool IsZakenEarring(ItemDrop.ItemData item)
        {
            return GetEarringKind(item) > 0;
        }

        public static int GetEarringKind(ItemDrop.ItemData item)
        {
            if (item == null) return 0;
            if (item.m_dropPrefab != null)
            {
                string pn = item.m_dropPrefab.name;
                if (string.Equals(pn, PrefabZakenEarring, StringComparison.OrdinalIgnoreCase)) return 1;
                if (string.Equals(pn, PrefabImmortalZakenEarring, StringComparison.OrdinalIgnoreCase)) return 2;
            }
            if (item.m_shared != null)
            {
                string sn = item.m_shared.m_name;
                if (string.Equals(sn, "$pir_item_zaken_earring", StringComparison.Ordinal)) return 1;
                if (string.Equals(sn, "$pir_item_immortal_zaken_earring", StringComparison.Ordinal)) return 2;
            }
            return 0;
        }

        public static void AssembleArticulatedEarringVisual(
            Transform parent,
            bool isImmortal,
            out Transform hoopRoot,
            out Transform pendantRoot,
            bool castShadows)
        {
            GameObject hoopGo = new GameObject("HoopRoot");
            hoopGo.transform.SetParent(parent, false);
            hoopGo.transform.localPosition = Vector3.zero;
            hoopGo.transform.localRotation = Quaternion.identity;
            hoopGo.transform.localScale = Vector3.one;
            hoopRoot = hoopGo.transform;

            NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(
                hoopRoot,
                isImmortal ? ResHoopImmortal : ResHoopZaken);

            GameObject pendGo = new GameObject("PendantRoot");
            pendGo.transform.SetParent(hoopRoot, false);
            pendGo.transform.localPosition = new Vector3(0f, -0.088f, 0f);
            pendGo.transform.localRotation = Quaternion.identity;
            pendGo.transform.localScale = Vector3.one;
            pendantRoot = pendGo.transform;

            NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(
                pendantRoot,
                isImmortal ? ResPendantImmortal : ResPendantZaken);

            if (!castShadows)
            {
                MeshRenderer[] mrs = hoopGo.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    if (mrs[i] != null)
                    {
                        mrs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mrs[i].receiveShadows = false;
                    }
                }
            }
        }

        public static void EnsureControllerAttached(Player player)
        {
            if (player == null) return;
            if (player.GetComponent<ZakenPlayerEarController>() == null)
            {
                player.gameObject.AddComponent<ZakenPlayerEarController>();
            }
        }

        internal static Sprite GetIconForKind(int kind)
        {
            return (kind == 2) ? s_immortalZakenIcon : s_zakenIcon;
        }

        internal static void ReadLocalEquippedItems(Player p, out ItemDrop.ItemData rightItem, out ItemDrop.ItemData leftItem)
        {
            rightItem = null;
            leftItem = null;
            if (p == null) return;
            Inventory inv = p.GetInventory();
            if (inv == null) return;

            if (inv.GetWidth() == 8 && inv.GetHeight() >= 6)
            {
                int bagRows = inv.GetHeight() - 2;
                ItemDrop.ItemData rCand = inv.GetItemAt(0, bagRows + 1); // Серьга I -> Right Ear
                ItemDrop.ItemData lCand = inv.GetItemAt(1, bagRows + 1); // Серьга II -> Left Ear
                if (GetEarringKind(rCand) > 0) rightItem = rCand;
                if (GetEarringKind(lCand) > 0) leftItem = lCand;
                return;
            }

            // Standalone fallback (when PathOfTheFallen extended inventory is absent)
            List<ItemDrop.ItemData> items = inv.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData it = items[i];
                if (it == null || it.m_customData == null) continue;
                int k = GetEarringKind(it);
                if (k <= 0) continue;
                string eq;
                if (it.m_customData.TryGetValue(CustomDataStandaloneEar, out eq))
                {
                    if (eq == "R" && rightItem == null) rightItem = it;
                    else if (eq == "L" && leftItem == null) leftItem = it;
                }
            }
        }

        internal static void ReadLocalEquippedKinds(Player p, out int rightKind, out int leftKind)
        {
            ItemDrop.ItemData rItem;
            ItemDrop.ItemData lItem;
            ReadLocalEquippedItems(p, out rItem, out lItem);
            rightKind = GetEarringKind(rItem);
            leftKind = GetEarringKind(lItem);
        }

        private static Sprite LoadEmbeddedIconSprite(string resourceName, string spriteName)
        {
            try
            {
                Assembly asm = typeof(ZakenEarringItems).Assembly;
                using (Stream st = asm.GetManifestResourceStream(resourceName))
                {
                    if (st == null)
                    {
                        PiratesModule.LogError("Missing embedded earring icon: " + resourceName);
                        return null;
                    }
                    using (MemoryStream ms = new MemoryStream())
                    {
                        byte[] buf = new byte[8192];
                        int r;
                        while ((r = st.Read(buf, 0, buf.Length)) > 0)
                        {
                            ms.Write(buf, 0, r);
                        }
                        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                        if (ImageConversion.LoadImage(tex, ms.ToArray(), false))
                        {
                            tex.name = spriteName + "_Tex";
                            tex.wrapMode = TextureWrapMode.Clamp;
                            tex.filterMode = FilterMode.Bilinear;
                            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                            Sprite sp = Sprite.Create(
                                tex,
                                new Rect(0f, 0f, tex.width, tex.height),
                                new Vector2(0.5f, 0.5f),
                                100f);
                            sp.name = spriteName;
                            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
                            return sp;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("Failed loading earring icon " + resourceName + ": " + ex.Message);
            }
            return null;
        }

        private static void RegisterAll()
        {
            if (s_registered || !PiratesModule.IsActive) return;

            GameObject donor = PrefabManager.Instance.GetPrefab("Ruby");
            if (donor == null && ZNetScene.instance != null)
            {
                donor = ZNetScene.instance.GetPrefab("Ruby");
            }
            if (donor == null) return;

            if (s_zakenIcon == null)
            {
                s_zakenIcon = LoadEmbeddedIconSprite("ZakenEarringIcon.png", "Spr_ZakenEarring");
            }
            if (s_immortalZakenIcon == null)
            {
                s_immortalZakenIcon = LoadEmbeddedIconSprite("ImmortalZakenEarringIcon.png", "Spr_ImmortalZakenEarring");
            }

            RegisterSingleEarring(
                donor,
                PrefabZakenEarring,
                "$pir_item_zaken_earring",
                "$pir_item_zaken_earring_desc",
                s_zakenIcon,
                0.3f,
                new Color(1.00f, 0.56f, 0.18f, 1f),
                0.65f,
                0.18f,
                false);

            RegisterSingleEarring(
                donor,
                PrefabImmortalZakenEarring,
                "$pir_item_immortal_zaken_earring",
                "$pir_item_immortal_zaken_earring_desc",
                s_immortalZakenIcon,
                0.4f,
                new Color(1.00f, 0.38f, 0.16f, 1f),
                1.20f,
                0.40f,
                true);

            s_registered = true;
            PiratesModule.LogInfo("Registered articulated Zaken earring prefabs: " + PrefabZakenEarring + ", " + PrefabImmortalZakenEarring);
        }

        private static void RegisterSingleEarring(
            GameObject donor,
            string prefabName,
            string nameToken,
            string descToken,
            Sprite icon,
            float itemWeight,
            Color lightColor,
            float lightRange,
            float lightIntensity,
            bool isImmortal)
        {
            if (PrefabManager.Instance.GetPrefab(prefabName) != null)
            {
                return;
            }

            GameObject go = PrefabManager.Instance.CreateClonedPrefab(prefabName, donor);
            if (go == null) return;

            for (int i = go.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
            }

            MeshRenderer rootMr = go.GetComponent<MeshRenderer>();
            if (rootMr != null) UnityEngine.Object.DestroyImmediate(rootMr);
            MeshFilter rootMf = go.GetComponent<MeshFilter>();
            if (rootMf != null) UnityEngine.Object.DestroyImmediate(rootMf);
            Collider[] oldCols = go.GetComponents<Collider>();
            for (int i = 0; i < oldCols.Length; i++)
            {
                if (oldCols[i] != null) UnityEngine.Object.DestroyImmediate(oldCols[i]);
            }
            ParticleSystem rootPs = go.GetComponent<ParticleSystem>();
            if (rootPs != null) UnityEngine.Object.DestroyImmediate(rootPs);
            Light rootLt = go.GetComponent<Light>();
            if (rootLt != null) UnityEngine.Object.DestroyImmediate(rootLt);

            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.147f, 0f);
            box.size = new Vector3(0.16f, 0.294f, 0.14f);

            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.mass = 1.4f;
                rb.drag = 0.8f;
                rb.angularDrag = 2.5f;
                rb.centerOfMass = new Vector3(0f, 0.04f, 0f);
            }

            GameObject attachGo = new GameObject("attach");
            attachGo.transform.SetParent(go.transform, false);
            attachGo.transform.localPosition = Vector3.zero;
            attachGo.transform.localRotation = Quaternion.identity;
            attachGo.transform.localScale = Vector3.one;

            Transform hoopRoot;
            Transform pendantRoot;
            AssembleArticulatedEarringVisual(attachGo.transform, isImmortal, out hoopRoot, out pendantRoot, true);
            if (hoopRoot != null)
            {
                hoopRoot.localPosition = new Vector3(0f, 0.291f, 0f);
            }

            GameObject lightGo = new GameObject("EarringGlow");
            lightGo.transform.SetParent(attachGo.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.06f, 0.04f);
            Light pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = lightColor;
            pt.range = lightRange;
            pt.intensity = lightIntensity;
            pt.shadows = LightShadows.None;

            if (isImmortal)
            {
                attachGo.AddComponent<ZakenEarringWorldGlow>();
            }

            ItemDrop drop = go.GetComponent<ItemDrop>();
            if (drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null)
            {
                drop.m_itemData.m_dropPrefab = go;
                ItemDrop.ItemData.SharedData sh = drop.m_itemData.m_shared;
                sh.m_name = nameToken;
                sh.m_description = descToken;
                sh.m_itemType = ItemDrop.ItemData.ItemType.Utility;
                sh.m_maxStackSize = 1;
                sh.m_maxQuality = ZakenEarringStats.MaxForgeQuality;
                sh.m_armor = isImmortal ? 10f : 5f;
                sh.m_armorPerLevel = isImmortal ? 1.5f : 1.0f;
                sh.m_weight = itemWeight;
                sh.m_value = 0;
                sh.m_teleportable = true;
                sh.m_equipStatusEffect = null;
                sh.m_movementModifier = 0f;
                if (icon != null)
                {
                    sh.m_icons = new Sprite[] { icon };
                }
                if (drop.m_itemData.m_customData == null)
                {
                    drop.m_itemData.m_customData = new Dictionary<string, string>();
                }
                drop.m_itemData.m_customData[CustomDataJewelryType] = "Earring";
            }

            ItemConfig cfg = new ItemConfig();
            cfg.Name = nameToken;
            cfg.Description = descToken;
            cfg.Enabled = false;
            if (icon != null)
            {
                cfg.Icons = new Sprite[] { icon };
            }

            ItemManager.Instance.AddItem(new CustomItem(go, false, cfg));
        }

        internal static void NotifyInventoryChanged(Inventory inv)
        {
            if (inv != null && s_invChangedMethod != null)
            {
                s_invChangedMethod.Invoke(inv, null);
            }
        }

        internal static bool TryRouteEarringInExtendedInventory(Player p, ItemDrop.ItemData item)
        {
            if (p == null || item == null) return false;
            EnsureControllerAttached(p);
            Inventory inv = p.GetInventory();
            if (inv == null || !inv.ContainsItem(item)) return false;

            // Detect PathOfTheFallen extended L2 Jewelry inventory (width == 8, height >= 6)
            if (inv.GetWidth() != 8 || inv.GetHeight() < 6)
            {
                // Standalone toggle fallback so players can test ear-worn physics without PathOfTheFallen
                if (item.m_customData == null)
                {
                    item.m_customData = new Dictionary<string, string>();
                }
                string cur;
                if (item.m_customData.TryGetValue(CustomDataStandaloneEar, out cur) && !string.IsNullOrEmpty(cur))
                {
                    item.m_customData.Remove(CustomDataStandaloneEar);
                    return true;
                }
                int rKind;
                int lKind;
                ReadLocalEquippedKinds(p, out rKind, out lKind);
                if (rKind == 0)
                {
                    item.m_customData[CustomDataStandaloneEar] = "R";
                }
                else if (lKind == 0)
                {
                    item.m_customData[CustomDataStandaloneEar] = "L";
                }
                else
                {
                    List<ItemDrop.ItemData> all = inv.GetAllItems();
                    for (int i = 0; i < all.Count; i++)
                    {
                        ItemDrop.ItemData it = all[i];
                        if (it != null && it.m_customData != null)
                        {
                            string eq;
                            if (it.m_customData.TryGetValue(CustomDataStandaloneEar, out eq) && eq == "R")
                            {
                                it.m_customData.Remove(CustomDataStandaloneEar);
                            }
                        }
                    }
                    item.m_customData[CustomDataStandaloneEar] = "R";
                }
                return true;
            }

            int bagRows = inv.GetHeight() - 2;
            Vector2i ear1 = new Vector2i(0, bagRows + 1); // flat bagRows*8 + 8 -> Right Ear
            Vector2i ear2 = new Vector2i(1, bagRows + 1); // flat bagRows*8 + 9 -> Left Ear

            if (item.m_gridPos == ear1 || item.m_gridPos == ear2)
            {
                Vector2i freeCell = FindFirstEmptyBagCell(inv, bagRows);
                if (freeCell.x >= 0)
                {
                    item.m_gridPos = freeCell;
                    NotifyInventoryChanged(inv);
                }
                return true;
            }

            ItemDrop.ItemData at1 = inv.GetItemAt(ear1.x, ear1.y);
            if (at1 == null)
            {
                item.m_gridPos = ear1;
                NotifyInventoryChanged(inv);
                return true;
            }

            ItemDrop.ItemData at2 = inv.GetItemAt(ear2.x, ear2.y);
            if (at2 == null)
            {
                item.m_gridPos = ear2;
                NotifyInventoryChanged(inv);
                return true;
            }

            // Both earring slots occupied: swap with Earring I
            Vector2i oldPos = item.m_gridPos;
            at1.m_gridPos = oldPos;
            item.m_gridPos = ear1;
            NotifyInventoryChanged(inv);
            return true;
        }

        private static Vector2i FindFirstEmptyBagCell(Inventory inv, int bagRows)
        {
            for (int y = 0; y < bagRows; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    if (inv.GetItemAt(x, y) == null)
                    {
                        return new Vector2i(x, y);
                    }
                }
            }
            return new Vector2i(-1, -1);
        }

        public static string SpawnTestPairNearPlayer(Player player)
        {
            if (player == null) return "No local player found.";
            if (ZNetScene.instance == null) return "ZNetScene not ready.";

            EnsureControllerAttached(player);

            GameObject p1 = ZNetScene.instance.GetPrefab(PrefabZakenEarring);
            GameObject p2 = ZNetScene.instance.GetPrefab(PrefabImmortalZakenEarring);
            if (p1 == null || p2 == null) return "Zaken earring prefabs are not registered yet.";

            Vector3 fwd = player.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            Vector3 pos1 = player.transform.position + fwd * 1.35f - right * 0.25f + Vector3.up * 0.65f;
            Vector3 pos2 = player.transform.position + fwd * 1.35f + right * 0.25f + Vector3.up * 0.65f;

            UnityEngine.Object.Instantiate(p1, pos1, Quaternion.LookRotation(-fwd));
            UnityEngine.Object.Instantiate(p2, pos2, Quaternion.LookRotation(-fwd));
            return "Spawned PotF_Earring_Zaken and PotF_Earring_ImmortalZaken in front of player.";
        }
    }

    /// <summary>
    /// Ensures every player receives a ZakenPlayerEarController (including remote peers for ZDO sync).
    /// </summary>
    [HarmonyPatch(typeof(Player), "Awake")]
    public static class Patch_Player_Awake_ZakenEarrings
    {
        public static void Postfix(Player __instance)
        {
            ZakenEarringItems.EnsureControllerAttached(__instance);
        }
    }

    /// <summary>
    /// Routes right-click equip for Zaken's Earrings into PathOfTheFallen's Earring I/II slots
    /// (or standalone R/L ear toggle) and prevents vanilla Humanoid.EquipItem from overwriting
    /// Megingjord / Wisplight / Wishbone.
    /// </summary>
    [HarmonyPatch(typeof(Humanoid), "EquipItem", new Type[] { typeof(ItemDrop.ItemData), typeof(bool) })]
    public static class Patch_Humanoid_EquipItem_ZakenEarrings
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(Humanoid __instance, ItemDrop.ItemData item, ref bool __result)
        {
            if (!ZakenEarringItems.IsZakenEarring(item))
            {
                return true;
            }

            Player p = __instance as Player;
            if (p != null && p == Player.m_localPlayer)
            {
                ZakenEarringItems.TryRouteEarringInExtendedInventory(p, item);
            }

            __result = false;
            return false;
        }
    }
}
