using System;
using System.Collections.Generic;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Legacy stub kept ONLY so any old saved Naglfar_ChainAnchor ZDOs from earlier versions deserialize without warnings
    /// and immediately self-destruct (eliminating Jotunn's magenta CreateEmptyPrefab debug cubes forever!).
    /// Active rail winches are now built directly inside Naglfar_VisualRoot.
    /// </summary>
    public class NaglfarChainAnchor : MonoBehaviour
    {
        public const string PrefabName = "Naglfar_ChainAnchor";

        private void Start()
        {
            ZNetView nv = GetComponent<ZNetView>();
            if (nv != null && nv.IsValid() && ((ZNet.instance != null && ZNet.instance.IsServer()) || nv.IsOwner()))
            {
                NaglfarShipController.ForceDestroyNetworkObject(gameObject);
            }
            else
            {
                Renderer[] rends = GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    if (rends[i] != null) rends[i].enabled = false;
                }
            }
        }
    }

    public static class NaglfarBoardingChains
    {
        private const int MaxLinksPerChain = 96;
        private const float LinkSpacing = 0.44f;

        private class ChainVisualRig
        {
            public GameObject Root;
            public Transform[] Links;
            public Transform HarpoonHead;
        }

        private static bool s_prefabRegistered;
        private static Material s_chainIronMat;
        private static Mesh s_smoothLinkMesh;
        private static Mesh s_smoothHarpoonMesh;
        private static readonly System.Reflection.FieldInfo s_shipSpeedField = AccessTools.Field(typeof(Ship), "m_speed");
        private static readonly System.Reflection.FieldInfo s_shipRudderValueField = AccessTools.Field(typeof(Ship), "m_rudderValue");
        private static readonly Dictionary<int, ChainVisualRig[]> s_shipChainRigs = new Dictionary<int, ChainVisualRig[]>();
        private static readonly Dictionary<int, float> s_measuredHullHalfBeams = new Dictionary<int, float>();

        // Dynamic wave-floating rigid coupling state (isKinematic stays FALSE — zero Unity kinematic velocity warnings!)
        private static Ship s_coupledBoatShip;
        private static ZDOID s_coupledBoatZdoid = ZDOID.None;
        private static bool s_coupledSameHeading = true;
        private static bool s_coupledTight;
        private static bool s_rudderDetachNotified;

        public static void Init()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;
        }

        public static void Shutdown()
        {
            ResetCoupledBoatState();
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            s_prefabRegistered = false;
            s_chainIronMat = null;
            if (s_smoothLinkMesh != null)
            {
                UnityEngine.Object.Destroy(s_smoothLinkMesh);
                s_smoothLinkMesh = null;
            }
            if (s_smoothHarpoonMesh != null)
            {
                UnityEngine.Object.Destroy(s_smoothHarpoonMesh);
                s_smoothHarpoonMesh = null;
            }
            s_shipChainRigs.Clear();
            s_measuredHullHalfBeams.Clear();
        }

        public static void ResetCoupledBoatState()
        {
            s_coupledBoatShip = null;
            s_coupledBoatZdoid = ZDOID.None;
            s_coupledTight = false;
            s_rudderDetachNotified = false;
        }

        public static bool IsShipHarpooned(Ship candidate)
        {
            if (candidate == null) return false;
            NaglfarShipController nag = NaglfarWorldDirector.ActiveShip;
            if (nag == null || nag.IsSinking() || nag.NetView == null || !nag.NetView.IsValid()) return false;

            ZDO z = nag.NetView.GetZDO();
            int side = z.GetInt(NaglfarShipController.ZdoKeyChainSide, 0);
            if (side == 0) return false;

            ZDOID hookedId = z.GetZDOID(NaglfarShipController.ZdoKeyHookedBoat);
            if (hookedId.IsNone()) return false;

            ZNetView cnv = candidate.GetComponent<ZNetView>();
            return cnv != null && cnv.IsValid() && cnv.GetZDO().m_uid == hookedId;
        }

        public static bool IsObjectOnHarpoonedBoat(GameObject obj)
        {
            if (obj == null) return false;
            Ship sh = obj.GetComponentInParent<Ship>();
            if (sh == null || sh.GetComponent<NaglfarShipController>() != null) return false;
            return IsShipHarpooned(sh);
        }

        public static bool IsBoatCoupledTight(Ship candidate)
        {
            return candidate != null && s_coupledBoatShip == candidate && s_coupledTight;
        }

        public static bool IsStructuralHullMesh(Transform shipRoot, MeshFilter mf)
        {
            if (mf == null || mf.sharedMesh == null) return false;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled) return false;
            if (mr.sharedMaterial != null && mr.sharedMaterial.renderQueue >= 2800) return false;

            Transform cur = mf.transform;
            int guard = 0;
            while (cur != null && cur != shipRoot && guard++ < 16)
            {
                string nm = cur.name;
                if (!string.IsNullOrEmpty(nm))
                {
                    if (nm.IndexOf("effect", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("mask", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("foam", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("wake", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("splash", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("ripple", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("wave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("spray", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("particle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("vfx", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("sfx", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("sail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("mast", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("yard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("rope", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("line", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("cloth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("flag", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("oar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("paddle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("rudder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("steer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("trail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("trigger", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        nm.IndexOf("onboard", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return false;
                    }
                }
                cur = cur.parent;
            }
            return true;
        }

        /// <summary>
        /// Returns the true physical wooden-hull half-width of ANY vanilla or modded ship!
        /// Vanilla ships use exact calibrated hull half-beams so wide ShipEffects water-wake/foam/oar meshes NEVER inflate Karve or Longship to 5m!
        /// </summary>
        public static float MeasureBoatHullHalfBeam(GameObject boatGo)
        {
            if (boatGo == null) return 2.28f;
            int id = boatGo.GetInstanceID();
            float cached;
            if (s_measuredHullHalfBeams.TryGetValue(id, out cached)) return cached;

            string n = boatGo.name;
            if (n.IndexOf("Ashlands", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Drakkar", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                s_measuredHullHalfBeams[id] = 4.85f;
                return 4.85f;
            }
            if (n.IndexOf("VikingShip", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                s_measuredHullHalfBeams[id] = 2.28f;
                return 2.28f;
            }
            if (n.IndexOf("Karve", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                s_measuredHullHalfBeams[id] = 1.62f;
                return 1.62f;
            }
            if (n.IndexOf("Raft", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                s_measuredHullHalfBeams[id] = 1.50f;
                return 1.50f;
            }

            float maxHalfX = 1.50f;
            Transform root = boatGo.transform;
            MeshFilter[] mfs = boatGo.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i];
                if (!IsStructuralHullMesh(root, mf)) continue;

                Bounds b = mf.sharedMesh.bounds;
                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 localPt = new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z);
                            Vector3 worldPt = mf.transform.TransformPoint(localPt);
                            Vector3 shipPt = root.InverseTransformPoint(worldPt);
                            if (shipPt.y >= -1.8f && shipPt.y <= 3.10f)
                            {
                                float ax = Mathf.Abs(shipPt.x);
                                if (ax > maxHalfX && ax < 8.5f) maxHalfX = ax;
                            }
                        }
                    }
                }
            }

            s_measuredHullHalfBeams[id] = maxHalfX;
            return maxHalfX;
        }

        public static float GetIdealLateralDockOffset(GameObject boatGo)
        {
            float ladderOuterX = 13.328f;
            if (boatGo == null) return ladderOuterX + 2.48f;
            float hullHalfBeam = MeasureBoatHullHalfBeam(boatGo);
            return Mathf.Max(ladderOuterX + 1.51f, ladderOuterX + 0.24f + hullHalfBeam);
        }

        private static float GetGunwaleHalfBeam(GameObject boatGo)
        {
            if (boatGo == null) return 1.98f;
            string n = boatGo.name;
            if (n.IndexOf("Ashlands", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Drakkar", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 4.18f;
            }
            if (n.IndexOf("VikingShip", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1.98f;
            }
            if (n.IndexOf("Karve", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1.46f;
            }
            if (n.IndexOf("Raft", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1.40f;
            }
            float hullHalf = MeasureBoatHullHalfBeam(boatGo);
            return Mathf.Clamp(hullHalf * 0.88f, 1.15f, 4.35f);
        }

        private static float GetGunwaleForeAftSpan(GameObject boatGo)
        {
            if (boatGo == null) return 2.18f;
            string n = boatGo.name;
            if (n.IndexOf("Ashlands", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Drakkar", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 3.35f;
            }
            if (n.IndexOf("VikingShip", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 2.22f;
            }
            if (n.IndexOf("Karve", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1.72f;
            }
            if (n.IndexOf("Raft", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1.24f;
            }
            return 2.10f;
        }

        private static float GetGunwaleVerticalOffset(GameObject boatGo)
        {
            if (boatGo == null) return 0.96f;
            string n = boatGo.name;
            if (n.IndexOf("Ashlands", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Drakkar", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1.42f;
            }
            if (n.IndexOf("VikingShip", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0.98f;
            }
            if (n.IndexOf("Karve", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0.78f;
            }
            if (n.IndexOf("Raft", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0.30f;
            }
            float hullHalf = MeasureBoatHullHalfBeam(boatGo);
            return Mathf.Clamp(0.42f + hullHalf * 0.22f, 0.32f, 1.42f);
        }

        /// <summary>
        /// Checks on all clients if the local player needs to be detached from the harpooned boat's rudder.
        /// </summary>
        public static void CheckLocalRudderDetach(NaglfarShipController nag)
        {
            if (nag == null || nag.IsSinking() || nag.NetView == null || !nag.NetView.IsValid())
            {
                ResetCoupledBoatState();
                return;
            }

            ZDO z = nag.NetView.GetZDO();
            int side = z.GetInt(NaglfarShipController.ZdoKeyChainSide, 0);
            ZDOID hookedId = z.GetZDOID(NaglfarShipController.ZdoKeyHookedBoat);
            if (side == 0 || hookedId.IsNone() || ZNetScene.instance == null)
            {
                ResetCoupledBoatState();
                return;
            }

            GameObject boatGo = ZNetScene.instance.FindInstance(hookedId);
            if (boatGo == null) return;
            Ship boatShip = boatGo.GetComponent<Ship>();

            if (Player.m_localPlayer != null && boatShip != null && Player.m_localPlayer.GetControlledShip() == boatShip)
            {
                Player.m_localPlayer.AttachStop();
                if (!s_rudderDetachNotified)
                {
                    s_rudderDetachNotified = true;
                    Player.m_localPlayer.Message(MessageHud.MessageType.Center, PiratesLocalization.Loc("$pir_msg_rudder_locked"));
                }
            }
        }

        /// <summary>
        /// Runs right AFTER vanilla Ship.CustomFixedUpdate on the harpooned player boat (dynamic Rigidbody, isKinematic == false!):
        /// - Preserves real Valheim ocean wave buoyancy (vel.y & gentle wave roll/pitch) so the boat visibly floats on the waves!
        /// - Locks horizontal (X, Z) position and parallel heading (Yaw) into a rigid coupling with Naglfar!
        /// </summary>
        public static void OnPostPlayerShipCustomFixedUpdate(Ship boatShip, float dt)
        {
            if (boatShip == null) return;
            if (!IsShipHarpooned(boatShip))
            {
                if (s_coupledBoatShip == boatShip)
                {
                    ResetCoupledBoatState();
                }
                return;
            }

            NaglfarShipController nag = NaglfarWorldDirector.ActiveShip;
            if (nag == null || nag.NetView == null || !nag.NetView.IsValid()) return;

            ZNetView bnv = boatShip.GetComponent<ZNetView>();
            if (bnv == null || !bnv.IsValid() || !bnv.IsOwner()) return;

            // Reef sails & zero rudder angle on the owner
            if (s_shipSpeedField != null)
            {
                s_shipSpeedField.SetValue(boatShip, Enum.ToObject(s_shipSpeedField.FieldType, 0));
            }
            if (s_shipRudderValueField != null)
            {
                s_shipRudderValueField.SetValue(boatShip, 0f);
            }

            Rigidbody rb = boatShip.GetComponent<Rigidbody>();
            if (rb == null || rb.isKinematic) return;

            nag.IgnoreCollisionsWithOtherShip(boatShip);

            ZDO z = nag.NetView.GetZDO();
            int side = z.GetInt(NaglfarShipController.ZdoKeyChainSide, 0);
            ZDOID hookedId = z.GetZDOID(NaglfarShipController.ZdoKeyHookedBoat);
            float flightT = z.GetFloat(NaglfarShipController.ZdoKeyChainProgress, 0f);
            if (side == 0 || hookedId.IsNone()) return;

            if (s_coupledBoatShip != boatShip || s_coupledBoatZdoid != hookedId)
            {
                s_coupledBoatShip = boatShip;
                s_coupledBoatZdoid = hookedId;
                s_coupledTight = false;
                Vector3 bf = boatShip.transform.forward;
                bf.y = 0f;
                Vector3 nf = nag.transform.forward;
                nf.y = 0f;
                s_coupledSameHeading = Vector3.Dot(bf, nf) >= 0f;
            }

            // During the 0.55s harpoon flight, gently damp horizontal drift while letting vertical wave buoyancy run freely
            if (flightT < 0.96f)
            {
                Vector3 fv = rb.velocity;
                fv.x = Mathf.Lerp(fv.x, 0f, dt * 3.5f);
                fv.z = Mathf.Lerp(fv.z, 0f, dt * 3.5f);
                rb.velocity = fv;
                return;
            }

            Vector3 nagRight = nag.transform.right;
            nagRight.y = 0f;
            if (nagRight.sqrMagnitude < 0.001f) nagRight = Vector3.right;
            nagRight.Normalize();

            float dockOffset = GetIdealLateralDockOffset(boatShip.gameObject);
            Vector3 berthPos = nag.transform.position + nagRight * ((float)side * dockOffset);
            float targetYaw = s_coupledSameHeading ? nag.transform.eulerAngles.y : (nag.transform.eulerAngles.y + 180f);

            Vector3 curPos = rb.position;
            float dx = berthPos.x - curPos.x;
            float dz = berthPos.z - curPos.z;
            float horizDist = Mathf.Sqrt(dx * dx + dz * dz);
            Vector3 curEul = boatShip.transform.eulerAngles;
            float yawDiff = Mathf.DeltaAngle(curEul.y, targetYaw);

            if (!s_coupledTight && horizDist <= 0.24f && Mathf.Abs(yawDiff) <= 2.5f)
            {
                s_coupledTight = true;
            }

            Vector3 nagVel = (nag.ShipBody != null && !nag.ShipBody.isKinematic) ? nag.ShipBody.velocity : Vector3.zero;
            float nagAvY = (nag.ShipBody != null && !nag.ShipBody.isKinematic) ? nag.ShipBody.angularVelocity.y : 0f;

            Vector3 vel = rb.velocity; // Keep vel.y from vanilla Ship.CustomFixedUpdate wave buoyancy!
            Vector3 av = rb.angularVelocity;

            if (!s_coupledTight)
            {
                // Phase A: Smooth wave-floating reel-in toward parallel berth alongside Naglfar
                Vector3 pullDir = horizDist > 0.001f ? new Vector3(dx / horizDist, 0f, dz / horizDist) : Vector3.zero;
                float pullSpeed = Mathf.Clamp(horizDist * 2.4f + 1.6f, 1.8f, 8.4f);
                if (horizDist < 0.8f) pullSpeed *= (horizDist / 0.8f);
                vel.x = nagVel.x + pullDir.x * pullSpeed;
                vel.z = nagVel.z + pullDir.z * pullSpeed;
                av.y = nagAvY + Mathf.Clamp(yawDiff * 0.095f, -1.35f, 1.35f);
            }
            else
            {
                // Phase B: Pure velocity-driven rigid horizontal + yaw + synchronized wave-heave coupling (ZERO rb.position teleports!)
                vel.x = nagVel.x + Mathf.Clamp(dx * 16.0f, -7.5f, 7.5f);
                vel.z = nagVel.z + Mathf.Clamp(dz * 16.0f, -7.5f, 7.5f);
                // Synchronize vertical ocean-wave bobbing with Naglfar so both coupled hulls heave together without vertical deck shear during jumps!
                vel.y = Mathf.Lerp(vel.y, nagVel.y, 0.65f);
                av.y = nagAvY + Mathf.Clamp(yawDiff * 0.16f, -1.35f, 1.35f);
            }

            // World-space yaw-invariant gentle wave roll & pitch stabilization (~±1.8 deg cap, ZERO transform.rotation snaps!)
            Vector3 boatUp = boatShip.transform.up;
            Vector3 rightingAxis = Vector3.Cross(boatUp, Vector3.up);
            float sinTilt = rightingAxis.magnitude;
            Vector3 horizAv = new Vector3(av.x, 0f, av.z);
            Vector3 desiredTiltAv = rightingAxis * 3.4f;
            if (sinTilt > 0.0314f) // > ~1.8 deg: smoothly boost righting velocity so gunwales never clip Naglfar's 28cm gap
            {
                desiredTiltAv += (rightingAxis / sinTilt) * ((sinTilt - 0.0314f) * 14.0f);
            }
            horizAv = Vector3.Lerp(horizAv, desiredTiltAv, Mathf.Clamp01(dt * 9.0f));
            av.x = horizAv.x;
            av.z = horizAv.z;

            rb.velocity = vel;
            rb.angularVelocity = av;
        }

        private static Material GetForgedChainIronMat()
        {
            if (s_chainIronMat == null)
            {
                s_chainIronMat = NaglfarGalleonBuilder.GetSmoothWroughtIronMaterial();
                if (s_chainIronMat == null)
                {
                    s_chainIronMat = NaglfarGalleonBuilder.CreateSurfaceMaterial(null, new Color(0.17f, 0.19f, 0.21f, 1f), 0.84f, 0.40f, Color.black);
                }
            }
            return s_chainIronMat;
        }

        private static void OnVanillaPrefabsAvailable()
        {
            if (s_prefabRegistered || !PiratesModule.IsActive) return;
            if (PrefabManager.Instance.GetPrefab(NaglfarChainAnchor.PrefabName) != null)
            {
                s_prefabRegistered = true;
                return;
            }

            GameObject root = PrefabManager.Instance.CreateEmptyPrefab(NaglfarChainAnchor.PrefabName, true);
            if (root == null) return;

            // Strip Jotunn's default 1x1x1 hot-pink placeholder Cube MeshRenderer & BoxCollider!
            MeshRenderer mr = root.GetComponent<MeshRenderer>();
            if (mr != null) UnityEngine.Object.DestroyImmediate(mr);
            MeshFilter mf = root.GetComponent<MeshFilter>();
            if (mf != null) UnityEngine.Object.DestroyImmediate(mf);
            Collider bc = root.GetComponent<Collider>();
            if (bc != null) UnityEngine.Object.DestroyImmediate(bc);

            root.AddComponent<NaglfarChainAnchor>();
            PrefabManager.Instance.AddPrefab(root);
            s_prefabRegistered = true;
        }

        private static Mesh BuildSmoothOvalChainLinkMesh()
        {
            if (s_smoothLinkMesh != null) return s_smoothLinkMesh;

            // Smooth 3D oval torus link: outer length ~0.38m along Z, width ~0.18m along X, bar radius 0.030m
            const int pathSegs = 12;
            const int tubeSides = 6;
            const float halfStraight = 0.095f;
            const float ovalR = 0.060f;
            const float tubeR = 0.030f;

            Vector3[] centers = new Vector3[pathSegs];
            Vector3[] tangents = new Vector3[pathSegs];
            for (int i = 0; i < pathSegs; i++)
            {
                float t = ((float)i / (float)pathSegs) * Mathf.PI * 2f;
                float cx = Mathf.Sin(t) * ovalR;
                float cz = Mathf.Cos(t) * ovalR + (Mathf.Cos(t) >= 0f ? halfStraight : -halfStraight);
                // Smooth stadium/oval elongation
                float ang = ((float)i / (float)pathSegs) * Mathf.PI * 2f;
                float ex = Mathf.Sin(ang) * 0.060f;
                float ez = Mathf.Cos(ang) * 0.160f;
                centers[i] = new Vector3(ex, 0f, ez);
                tangents[i] = new Vector3(Mathf.Cos(ang) * 0.060f, 0f, -Mathf.Sin(ang) * 0.160f).normalized;
                float _unused = cx + cz;
            }

            int vertCnt = pathSegs * tubeSides;
            Vector3[] verts = new Vector3[vertCnt];
            Vector3[] norms = new Vector3[vertCnt];
            Vector2[] uvs = new Vector2[vertCnt];
            Color32[] cols = new Color32[vertCnt];
            Color32 white = new Color32(255, 255, 255, 255);
            int[] tris = new int[pathSegs * tubeSides * 6];

            for (int i = 0; i < pathSegs; i++)
            {
                Vector3 T = tangents[i];
                Vector3 B = Vector3.up;
                Vector3 N = Vector3.Cross(B, T).normalized;
                for (int j = 0; j < tubeSides; j++)
                {
                    float phi = ((float)j / (float)tubeSides) * Mathf.PI * 2f;
                    Vector3 radial = N * Mathf.Cos(phi) + B * Mathf.Sin(phi);
                    int vi = i * tubeSides + j;
                    verts[vi] = centers[i] + radial * tubeR;
                    norms[vi] = radial;
                    uvs[vi] = new Vector2((float)i / pathSegs, (float)j / tubeSides);
                    cols[vi] = white;
                }
            }

            int ti = 0;
            for (int i = 0; i < pathSegs; i++)
            {
                int inext = (i + 1) % pathSegs;
                for (int j = 0; j < tubeSides; j++)
                {
                    int jnext = (j + 1) % tubeSides;
                    int a = i * tubeSides + j;
                    int b = i * tubeSides + jnext;
                    int c = inext * tubeSides + j;
                    int d = inext * tubeSides + jnext;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            Mesh m = new Mesh();
            m.name = "NaglfarSmoothChainLink";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.colors32 = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            s_smoothLinkMesh = m;
            return m;
        }

        private static void AppendSmoothTube(
            List<Vector3> verts,
            List<Vector3> norms,
            List<int> tris,
            Vector3 p0,
            Vector3 p1,
            float r0,
            float r1,
            int sides)
        {
            Vector3 axis = p1 - p0;
            float len = axis.magnitude;
            if (len < 1e-4f) return;
            Vector3 fwd = axis / len;
            Vector3 refUp = (Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > 0.92f) ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(refUp, fwd).normalized;
            Vector3 up = Vector3.Cross(fwd, right).normalized;

            int baseIdx = verts.Count;
            for (int s = 0; s < sides; s++)
            {
                float a = ((float)s / (float)sides) * Mathf.PI * 2f;
                Vector3 dir = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                verts.Add(p0 + dir * r0);
                norms.Add(dir);
                verts.Add(p1 + dir * r1);
                norms.Add(dir);
            }
            for (int s = 0; s < sides; s++)
            {
                int s2 = (s + 1) % sides;
                int a = baseIdx + s * 2;
                int b = a + 1;
                int c = baseIdx + s2 * 2;
                int d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        }

        private static Mesh BuildSmoothHarpoonGrappleMesh()
        {
            if (s_smoothHarpoonMesh != null) return s_smoothHarpoonMesh;

            List<Vector3> verts = new List<Vector3>(192);
            List<Vector3> norms = new List<Vector3>(192);
            List<int> tris = new List<int>(384);

            // Tapered forged iron shaft + collar ring + conical armor-piercing head
            AppendSmoothTube(verts, norms, tris, new Vector3(0f, 0f, -0.56f), new Vector3(0f, 0f,  0.04f), 0.042f, 0.048f, 8);
            AppendSmoothTube(verts, norms, tris, new Vector3(0f, 0f, -0.02f), new Vector3(0f, 0f,  0.08f), 0.088f, 0.088f, 10);
            AppendSmoothTube(verts, norms, tris, new Vector3(0f, 0f,  0.08f), new Vector3(0f, 0f,  0.38f), 0.078f, 0.004f, 8);

            // 3 curved forged barbed grapple flukes at 120 deg intervals (pure dark wrought iron!)
            for (int f = 0; f < 3; f++)
            {
                float yaw = f * 120f * Mathf.Deg2Rad;
                Vector3 radDir = new Vector3(Mathf.Cos(yaw), Mathf.Sin(yaw), 0f);
                Vector3 root = new Vector3(0f, 0f, 0.04f) + radDir * 0.055f;
                Vector3 elbow = new Vector3(0f, 0f, -0.10f) + radDir * 0.22f;
                Vector3 tip = new Vector3(0f, 0f, -0.28f) + radDir * 0.28f;
                AppendSmoothTube(verts, norms, tris, root, elbow, 0.040f, 0.030f, 6);
                AppendSmoothTube(verts, norms, tris, elbow, tip, 0.030f, 0.005f, 6);
            }

            Vector2[] uvs = new Vector2[verts.Count];
            Color32[] cols = new Color32[verts.Count];
            Color32 white = new Color32(255, 255, 255, 255);
            for (int i = 0; i < cols.Length; i++) cols[i] = white;

            Mesh m = new Mesh();
            m.name = "NaglfarSmoothHarpoonGrapple";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.uv = uvs;
            m.colors32 = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            s_smoothHarpoonMesh = m;
            return m;
        }

        private static ChainVisualRig BuildSingleChainRig(Transform parent, int index)
        {
            Material matIron = GetForgedChainIronMat();
            Mesh linkMesh = BuildSmoothOvalChainLinkMesh();
            Mesh harpoonMesh = BuildSmoothHarpoonGrappleMesh();

            ChainVisualRig rig = new ChainVisualRig();
            rig.Root = new GameObject("Naglfar3DChainRig_" + index);
            rig.Root.transform.SetParent(parent, false);

            rig.Links = new Transform[MaxLinksPerChain];
            for (int i = 0; i < MaxLinksPerChain; i++)
            {
                GameObject linkGo = new GameObject("ChainLink_" + i);
                linkGo.transform.SetParent(rig.Root.transform, false);
                linkGo.transform.localScale = Vector3.one * 1.30f;
                linkGo.AddComponent<MeshFilter>().sharedMesh = linkMesh;
                MeshRenderer lr = linkGo.AddComponent<MeshRenderer>();
                if (matIron != null) lr.sharedMaterial = matIron;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                rig.Links[i] = linkGo.transform;
            }

            GameObject headGo = new GameObject("HarpoonGrappleHead");
            headGo.transform.SetParent(rig.Root.transform, false);
            headGo.transform.localScale = Vector3.one * 1.30f;
            headGo.AddComponent<MeshFilter>().sharedMesh = harpoonMesh;
            MeshRenderer hr = headGo.AddComponent<MeshRenderer>();
            if (matIron != null) hr.sharedMaterial = matIron;
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hr.receiveShadows = false;
            rig.HarpoonHead = headGo.transform;
            rig.Root.SetActive(false);

            return rig;
        }

        public static void PrewarmChainRigsForShip(NaglfarShipController ship)
        {
            if (ship == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            int key = ship.GetInstanceID();
            ChainVisualRig[] existing;
            if (s_shipChainRigs.TryGetValue(key, out existing) && existing != null) return;

            int count = (ship.PortChainAnchorPts != null && ship.PortChainAnchorPts.Length > 0) ? ship.PortChainAnchorPts.Length : 2;
            ChainVisualRig[] rigs = new ChainVisualRig[count];
            for (int i = 0; i < count; i++)
            {
                rigs[i] = BuildSingleChainRig(ship.transform, i);
            }
            s_shipChainRigs[key] = rigs;
        }

        public static void UpdateClientChainVisuals(NaglfarShipController ship, int side, ZDOID hookedBoatId, float harpoonFlightProg)
        {
            if (ship == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            int key = ship.GetInstanceID();

            if (side == 0 || hookedBoatId.IsNone() || ZNetScene.instance == null)
            {
                SetRigsEnabled(key, false);
                return;
            }

            GameObject boatGo = ZNetScene.instance.FindInstance(hookedBoatId);
            if (boatGo == null)
            {
                SetRigsEnabled(key, false);
                return;
            }

            Transform[] pts = side > 0 ? ship.StarboardChainAnchorPts : ship.PortChainAnchorPts;
            if (pts == null || pts.Length == 0) return;

            ChainVisualRig[] rigs;
            if (!s_shipChainRigs.TryGetValue(key, out rigs) || rigs == null || rigs.Length != pts.Length)
            {
                ClearLocalVisualsForShip(ship);
                rigs = new ChainVisualRig[pts.Length];
                for (int i = 0; i < pts.Length; i++)
                {
                    rigs[i] = BuildSingleChainRig(ship.transform, i);
                }
                s_shipChainRigs[key] = rigs;
            }

            bool sameHeading = Vector3.Dot(boatGo.transform.forward, ship.transform.forward) >= 0f;
            Vector3 toNaglfar = ship.transform.position - boatGo.transform.position;
            toNaglfar.y = 0f;
            float sideDot = Vector3.Dot(toNaglfar, boatGo.transform.right);
            Vector3 facingGunwaleDir = (Mathf.Abs(sideDot) > 0.01f)
                ? (boatGo.transform.right * Mathf.Sign(sideDot))
                : (-ship.transform.right * side);

            float halfBeam = GetGunwaleHalfBeam(boatGo);
            float halfSpanZ = GetGunwaleForeAftSpan(boatGo);
            float gunwaleUpY = GetGunwaleVerticalOffset(boatGo);
            float flightT = Mathf.Clamp01(harpoonFlightProg);

            for (int i = 0; i < rigs.Length; i++)
            {
                ChainVisualRig rig = rigs[i];
                if (rig == null || rig.Root == null || pts[i] == null) continue;
                if (!rig.Root.activeSelf) rig.Root.SetActive(true);

                Vector3 a = pts[i].position + Vector3.up * 0.24f;
                float shipZSign = (i == 0 ? -1f : 1f);
                float boatLocalZ = shipZSign * (sameHeading ? halfSpanZ : -halfSpanZ);
                Vector3 gunwaleTarget = boatGo.transform.position
                                      + boatGo.transform.forward * boatLocalZ
                                      + facingGunwaleDir * halfBeam
                                      + Vector3.up * gunwaleUpY;

                Vector3 b;
                if (flightT < 0.999f)
                {
                    b = Vector3.Lerp(a, gunwaleTarget, flightT);
                    b.y += Mathf.Sin(flightT * Mathf.PI) * 1.10f;
                }
                else
                {
                    b = gunwaleTarget;
                }

                Vector3 span = b - a;
                float totalLen = span.magnitude;
                if (totalLen < 0.25f)
                {
                    rig.Root.SetActive(false);
                    continue;
                }

                float sag = (flightT < 0.999f)
                    ? 0.06f
                    : Mathf.Clamp((totalLen - 1.6f) * 0.045f, 0.06f, 0.34f);

                int activeCount = Mathf.Clamp(Mathf.FloorToInt(totalLen / LinkSpacing), 2, MaxLinksPerChain);
                for (int k = 0; k < MaxLinksPerChain; k++)
                {
                    Transform lk = rig.Links[k];
                    if (lk == null) continue;
                    if (k >= activeCount)
                    {
                        if (lk.gameObject.activeSelf) lk.gameObject.SetActive(false);
                        continue;
                    }
                    if (!lk.gameObject.activeSelf) lk.gameObject.SetActive(true);

                    float t0 = (float)k / activeCount;
                    float t1 = (float)(k + 1) / activeCount;
                    float tm = (t0 + t1) * 0.5f;

                    Vector3 p0 = EvalCatenary(a, b, sag, t0);
                    Vector3 p1 = EvalCatenary(a, b, sag, t1);
                    Vector3 pm = EvalCatenary(a, b, sag, tm);
                    Vector3 dir = (p1 - p0);
                    if (dir.sqrMagnitude < 0.0001f) dir = span.normalized;
                    else dir.Normalize();

                    Quaternion baseRot = Quaternion.LookRotation(dir, Vector3.up);
                    Quaternion linkTwist = Quaternion.Euler(0f, 0f, (k & 1) == 0 ? 15f : 105f);
                    lk.position = pm;
                    lk.rotation = baseRot * linkTwist;
                }

                if (rig.HarpoonHead != null)
                {
                    Vector3 tailP = EvalCatenary(a, b, sag, 0.94f);
                    Vector3 hDir = (b - tailP);
                    if (hDir.sqrMagnitude < 0.0001f) hDir = span.normalized;
                    else hDir.Normalize();
                    rig.HarpoonHead.position = b;
                    rig.HarpoonHead.rotation = Quaternion.LookRotation(hDir, Vector3.up);
                }
            }
        }

        private static Vector3 EvalCatenary(Vector3 a, Vector3 b, float sag, float t)
        {
            Vector3 p = Vector3.Lerp(a, b, t);
            p.y -= Mathf.Sin(t * Mathf.PI) * sag;
            return p;
        }

        private static void SetRigsEnabled(int key, bool enabled)
        {
            ChainVisualRig[] rigs;
            if (!s_shipChainRigs.TryGetValue(key, out rigs) || rigs == null) return;
            for (int i = 0; i < rigs.Length; i++)
            {
                if (rigs[i] != null && rigs[i].Root != null && rigs[i].Root.activeSelf != enabled)
                {
                    rigs[i].Root.SetActive(enabled);
                }
            }
        }

        public static void ClearLocalVisualsForShip(NaglfarShipController ship)
        {
            ResetCoupledBoatState();
            if (ship == null) return;
            int key = ship.GetInstanceID();
            ChainVisualRig[] rigs;
            if (s_shipChainRigs.TryGetValue(key, out rigs) && rigs != null)
            {
                for (int i = 0; i < rigs.Length; i++)
                {
                    if (rigs[i] != null && rigs[i].Root != null)
                    {
                        UnityEngine.Object.Destroy(rigs[i].Root);
                    }
                }
            }
            s_shipChainRigs.Remove(key);
        }
    }

    /// <summary>
    /// Blocks rudder input on any player ship currently harpooned to Naglfar ("Неуправляемое" state).
    /// </summary>
    [HarmonyPatch(typeof(Ship), "UpdateControlls")]
    public static class Patch_Ship_UpdateControlls_HarpoonLock
    {
        public static bool Prefix(Ship __instance)
        {
            if (__instance != null && NaglfarBoardingChains.IsShipHarpooned(__instance))
            {
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Drives live wave-floating rigid coupling right AFTER vanilla Ship.CustomFixedUpdate runs its real ocean wave buoyancy!
    /// Only skips vanilla CustomFixedUpdate during Naglfar's final 14-second underwater sinking descent.
    /// </summary>
    [HarmonyPatch(typeof(Ship), "CustomFixedUpdate")]
    public static class Patch_Ship_CustomFixedUpdate_WaveCoupling
    {
        public static bool Prefix(Ship __instance)
        {
            if (__instance == null) return true;
            NaglfarShipController nag = __instance.GetComponent<NaglfarShipController>();
            if (nag != null && nag.IsSinkingPhysicsFrozen())
            {
                return false;
            }
            return true;
        }

        public static void Postfix(Ship __instance, float fixedDeltaTime)
        {
            if (__instance == null) return;
            NaglfarShipController nag = __instance.GetComponent<NaglfarShipController>();
            if (nag != null)
            {
                nag.OnPostShipCustomFixedUpdate(fixedDeltaTime);
                return;
            }
            NaglfarBoardingChains.OnPostPlayerShipCustomFixedUpdate(__instance, fixedDeltaTime);
        }
    }

    /// <summary>
    /// Guards vanilla Ship.UpdateWaterForce against NullReferenceException when WearNTear (m_destructible)
    /// is stripped on Naglfar_GhostGalleon or while a ship is harpooned to Naglfar.
    /// </summary>
    [HarmonyPatch(typeof(Ship), "UpdateWaterForce")]
    public static class Patch_Ship_UpdateWaterForce_Safe
    {
        private static readonly System.Reflection.FieldInfo s_destructibleField = AccessTools.Field(typeof(Ship), "m_destructible");

        public static bool Prefix(Ship __instance)
        {
            if (__instance == null) return false;
            if (__instance.GetComponent<NaglfarShipController>() != null) return false;
            if (NaglfarBoardingChains.IsShipHarpooned(__instance)) return false;
            if (s_destructibleField != null && s_destructibleField.GetValue(__instance) == null) return false;
            return true;
        }
    }

    /// <summary>
    /// Makes the player's ship 100% invulnerable to ALL damage (collisions, waves, stray arrows, melee swings) while harpooned to Naglfar.
    /// </summary>
    [HarmonyPatch(typeof(WearNTear), "Damage")]
    public static class Patch_WearNTear_Damage_HarpoonedBoatImmunity
    {
        public static bool Prefix(WearNTear __instance)
        {
            if (__instance != null && NaglfarBoardingChains.IsObjectOnHarpoonedBoat(__instance.gameObject))
            {
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Prevents any ImpactEffect crash damage or collision effects involving Naglfar or a harpooned player ship.
    /// </summary>
    [HarmonyPatch(typeof(ImpactEffect), "OnCollisionEnter")]
    public static class Patch_ImpactEffect_OnCollisionEnter_HarpoonImmunity
    {
        public static bool Prefix(ImpactEffect __instance, Collision info)
        {
            if (__instance != null)
            {
                if (__instance.GetComponentInParent<NaglfarShipController>() != null) return false;
                if (NaglfarBoardingChains.IsObjectOnHarpoonedBoat(__instance.gameObject)) return false;
            }
            if (info != null && info.collider != null)
            {
                if (info.collider.GetComponentInParent<NaglfarShipController>() != null) return false;
                if (NaglfarBoardingChains.IsObjectOnHarpoonedBoat(info.collider.gameObject)) return false;
            }
            return true;
        }
    }
}
