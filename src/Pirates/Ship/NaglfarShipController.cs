using System;
using System.Collections.Generic;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;

namespace FinalMod.Pirates
{
    public enum NaglfarShipState
    {
        Patrol = 0,
        ChaseAndBroadside = 1,
        ChainedBoarding = 2,
        VictorySinking = 3
    }

    /// <summary>
    /// Interactive Lineage 2 Zaken Candle-Barrel (oak_candle_m00) mounted across Naglfar's open upper decks.
    /// 4 random barrels out of 9 burn Blue (ev_candle_blue); the other 5 burn Orange (ev_candle_red).
    /// Lighting all 4 Blue barrels permanently weakens Zaken until death; lighting a 3rd Orange barrel
    /// holds for 5.0s, extinguishes all lit barrels (keeping the same 4 true positions), and spawns 2x 1* Executioners (max 4 alive).
    /// Zero MessageHud popup messages and zero barrel sounds!
    /// </summary>
    public class ZakenCandleBarrel : MonoBehaviour, Interactable, Hoverable
    {
        public NaglfarShipController Ship;
        public int BarrelIndex;
        public MeshRenderer BarrelMeshRenderer;
        public GameObject FlameRoot;
        public MeshRenderer OuterFlameA;
        public MeshRenderer OuterFlameB;
        public MeshRenderer OuterFlameC;
        public MeshRenderer HaloQuad;
        public ParticleSystem HaloParticles;
        public ParticleSystem VolumeParticles;
        public Light PointLight;

        private int m_lastMode = -1;
        private MaterialPropertyBlock m_mpbA;
        private MaterialPropertyBlock m_mpbB;
        private MaterialPropertyBlock m_mpbC;

        public void EnsureVisualReferences()
        {
            if (BarrelMeshRenderer == null)
            {
                Transform mt = transform.Find("BarrelMesh");
                if (mt != null) BarrelMeshRenderer = mt.GetComponentInChildren<MeshRenderer>(true);
            }
            if (FlameRoot == null)
            {
                Transform ft = transform.Find("FlameRoot");
                if (ft != null) FlameRoot = ft.gameObject;
            }
            if (FlameRoot != null)
            {
                if (OuterFlameA == null) { Transform t = FlameRoot.transform.Find("FlameOuterA"); if (t != null) OuterFlameA = t.GetComponent<MeshRenderer>(); }
                if (OuterFlameB == null) { Transform t = FlameRoot.transform.Find("FlameVolumeB"); if (t != null) OuterFlameB = t.GetComponent<MeshRenderer>(); }
                if (OuterFlameC == null) { Transform t = FlameRoot.transform.Find("FlameVolumeC"); if (t != null) OuterFlameC = t.GetComponent<MeshRenderer>(); }
                if (HaloQuad == null) { Transform t = FlameRoot.transform.Find("FlameHaloQuad"); if (t != null) HaloQuad = t.GetComponent<MeshRenderer>(); }
                if (HaloParticles == null) { Transform t = FlameRoot.transform.Find("CandleHaloParticles"); if (t != null) HaloParticles = t.GetComponent<ParticleSystem>(); }
                if (VolumeParticles == null) { Transform t = FlameRoot.transform.Find("CandleVolumeParticles"); if (t != null) VolumeParticles = t.GetComponent<ParticleSystem>(); }
                if (PointLight == null) { Transform t = FlameRoot.transform.Find("CandlePointLight"); if (t != null) PointLight = t.GetComponent<Light>(); }
            }
        }

        public string GetHoverName()
        {
            return PiratesLocalization.Loc("$pir_barrel_name");
        }

        public float GetHoverOffset()
        {
            return 0.18f;
        }

        public string GetHoverText()
        {
            string title = PiratesLocalization.Loc("$pir_barrel_name");
            if (Ship == null || Ship.IsSinking() || Ship.IsBarrelLit(BarrelIndex) || Ship.IsBarrelPuzzleSolved() || Ship.IsBarrelResetPending())
            {
                return title;
            }
            string prompt = PiratesLocalization.Loc("$pir_barrel_prompt_light");
            if (Localization.instance != null) prompt = Localization.instance.Localize(prompt);
            return title + "\n" + prompt;
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || Ship == null || Ship.IsSinking()) return false;
            if (Ship.IsBarrelLit(BarrelIndex) || Ship.IsBarrelPuzzleSolved() || Ship.IsBarrelResetPending()) return false;
            Ship.RequestIgniteCandleBarrel(BarrelIndex);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            return false;
        }

        public void ApplyVisualMode(int mode, float animTime)
        {
            EnsureVisualReferences();
            if (m_lastMode != mode)
            {
                int prevMode = m_lastMode;
                m_lastMode = mode;

                if (prevMode > 0 && mode == 0)
                {
                    Vector3 wickPos = (FlameRoot != null) ? FlameRoot.transform.position : (transform.position + Vector3.up * 1.25f);
                    CorsairProjectileAndVfxPool.SpawnPowderSmokeBurst(wickPos, Vector3.up, 0.72f);
                }

                bool lit = (mode == 1 || mode == 2);
                if (FlameRoot != null && FlameRoot.activeSelf != lit)
                {
                    FlameRoot.SetActive(lit);
                }
                if (PointLight != null)
                {
                    PointLight.enabled = lit;
                }

                Material matBarrel = NaglfarGalleonBuilder.GetCandleBarrelMeshMaterial(mode);
                if (BarrelMeshRenderer != null && matBarrel != null)
                {
                    BarrelMeshRenderer.sharedMaterial = matBarrel;
                }

                if (lit)
                {
                    bool isBlue = (mode == 1);
                    Material matSheet = NaglfarGalleonBuilder.GetL2FlameSheetMaterial(isBlue);
                    Material matVol = NaglfarGalleonBuilder.GetL2FlameVolumeMaterial(isBlue);
                    Material matHalo = NaglfarGalleonBuilder.GetL2FlameHaloMaterial(isBlue);
                    if (OuterFlameA != null && matSheet != null) OuterFlameA.sharedMaterial = matSheet;
                    if (OuterFlameB != null && matVol != null) OuterFlameB.sharedMaterial = matVol;
                    if (OuterFlameC != null && matVol != null) OuterFlameC.sharedMaterial = matVol;
                    if (HaloQuad != null && matHalo != null) HaloQuad.sharedMaterial = matHalo;

                    if (VolumeParticles != null)
                    {
                        ParticleSystemRenderer vPsr = VolumeParticles.GetComponent<ParticleSystemRenderer>();
                        if (vPsr != null && matVol != null) vPsr.sharedMaterial = matVol;
                        VolumeParticles.Clear();
                        VolumeParticles.Play();
                    }

                    if (HaloParticles != null)
                    {
                        ParticleSystem.MainModule hMain = HaloParticles.main;
                        hMain.startSpeed = isBlue ? 0.075f : 0.012f;
                        hMain.startSize = isBlue ? 0.45f : 0.40f;
                        ParticleSystemRenderer hPsr = HaloParticles.GetComponent<ParticleSystemRenderer>();
                        if (hPsr != null && matHalo != null) hPsr.sharedMaterial = matHalo;
                        HaloParticles.Clear();
                        HaloParticles.Play();
                    }
                    if (PointLight != null)
                    {
                        PointLight.renderMode = LightRenderMode.ForcePixel;
                        PointLight.color = isBlue
                            ? new Color(0.08f, 0.42f, 1.00f, 1f)
                            : new Color(1.00f, 0.44f, 0.05f, 1f);
                        PointLight.range = 3.8f;
                    }
                }
                else
                {
                    if (VolumeParticles != null && VolumeParticles.isPlaying)
                    {
                        VolumeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                    if (HaloParticles != null && HaloParticles.isPlaying)
                    {
                        HaloParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                    if (PointLight != null) PointLight.intensity = 0f;
                }
            }

            if (mode == 1 || mode == 2)
            {
                bool isBlue = (mode == 1);

                // Orient primary laminar flame toward camera with gentle backward pitch compensation for elevated 3rd-person views,
                // keeping volumetric side fins (+58 / -58 deg) aligned on the same wick-anchored axis with phase-offset frames.
                Camera cam = (Utils.GetMainCamera() != null) ? Utils.GetMainCamera() : Camera.main;
                if (HaloQuad != null && FlameRoot != null && cam != null)
                {
                    float fScale = (FlameRoot.transform.lossyScale.y > 0.01f) ? FlameRoot.transform.lossyScale.y : 1.0f;
                    Vector3 haloAnchor = FlameRoot.transform.position + Vector3.up * (0.135f * fScale);
                    Vector3 toCamFull = cam.transform.position - haloAnchor;
                    if (toCamFull.sqrMagnitude > 0.001f)
                    {
                        Vector3 dir = toCamFull.normalized;
                        HaloQuad.transform.position = haloAnchor - dir * 0.025f;
                        HaloQuad.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    }
                }

                if (OuterFlameA != null)
                {
                    if (cam != null)
                    {
                        Vector3 toCam = cam.transform.position - OuterFlameA.transform.position;
                        Vector3 flat = new Vector3(toCam.x, 0f, toCam.z);
                        if (flat.sqrMagnitude > 0.001f)
                        {
                            Quaternion yawRot = Quaternion.LookRotation(flat.normalized, Vector3.up);
                            float elevAngle = Mathf.Atan2(toCam.y, flat.magnitude) * Mathf.Rad2Deg;
                            float pitch = Mathf.Clamp(elevAngle * 0.45f, 0f, 24f);
                            Quaternion baseRot = yawRot * Quaternion.Euler(-pitch, 0f, 0f);
                            OuterFlameA.transform.rotation = baseRot;
                            if (OuterFlameB != null) OuterFlameB.transform.rotation = baseRot * Quaternion.Euler(0f, 58f, 0f);
                            if (OuterFlameC != null) OuterFlameC.transform.rotation = baseRot * Quaternion.Euler(0f, -58f, 0f);
                        }
                    }

                    int f = ((int)(animTime * 10.0f) + BarrelIndex) & 3;
                    if (m_mpbA == null) m_mpbA = new MaterialPropertyBlock();
                    m_mpbA.SetVector("_MainTex_ST", new Vector4(0.25f, 1.0f, f * 0.25f, 0.0f));
                    OuterFlameA.SetPropertyBlock(m_mpbA);

                    if (OuterFlameB != null)
                    {
                        int fb = (f + 1) & 3;
                        if (m_mpbB == null) m_mpbB = new MaterialPropertyBlock();
                        m_mpbB.SetVector("_MainTex_ST", new Vector4(0.25f, 1.0f, fb * 0.25f, 0.0f));
                        OuterFlameB.SetPropertyBlock(m_mpbB);
                    }
                    if (OuterFlameC != null)
                    {
                        int fc = (f + 2) & 3;
                        if (m_mpbC == null) m_mpbC = new MaterialPropertyBlock();
                        m_mpbC.SetVector("_MainTex_ST", new Vector4(0.25f, 1.0f, fc * 0.25f, 0.0f));
                        OuterFlameC.SetPropertyBlock(m_mpbC);
                    }
                }

                float phase = animTime * 6.8f + BarrelIndex * 1.93f;
                float breath = 1.0f + 0.03f * Mathf.Sin(phase) + 0.015f * Mathf.Sin(phase * 2.13f);
                float baseH = isBlue ? 1.10f : 0.95f;
                if (FlameRoot != null)
                {
                    FlameRoot.transform.localScale = new Vector3(1.0f, baseH * breath, 1.0f);
                }
                if (PointLight != null && PointLight.enabled)
                {
                    PointLight.intensity = (isBlue ? 1.35f : 1.25f) * breath;
                }
            }
        }
    }

    public class NaglfarSupplyBarrel : MonoBehaviour
    {
        public int SlotIndex;
        public NaglfarShipController Ship;
        public Container BarrelContainer;
        public int ZdoKeyHash;
        public uint LastRevision = uint.MaxValue;

        public void EnsureKeyHash()
        {
            if (ZdoKeyHash == 0)
            {
                ZdoKeyHash = StringExtensionMethods.GetStableHashCode("pir_sbar_" + SlotIndex);
            }
        }

        public void RequestOpen()
        {
            if (Ship == null) Ship = GetComponentInParent<NaglfarShipController>();
            if (BarrelContainer == null) BarrelContainer = GetComponent<Container>();
            if (Ship == null || BarrelContainer == null) return;

            ZNetView nv = Ship.NetView;
            if (nv == null || !nv.IsValid()) return;

            if (nv.IsOwner())
            {
                Ship.EnsureSupplyBarrelsPopulated();
                LastRevision = uint.MaxValue;
                NaglfarSupplyBarrelPatches.ForceLoad(BarrelContainer);
                if (InventoryGui.instance != null)
                {
                    InventoryGui.instance.Show(BarrelContainer, 1);
                }
            }
            else
            {
                ZDO z = nv.GetZDO();
                if (z != null)
                {
                    nv.InvokeRPC(z.GetOwner(), NaglfarShipController.RpcSupplyBarrelOpenReq, SlotIndex);
                }
            }
        }
    }

    public static class NaglfarSupplyBarrelPatches
    {
        internal static readonly System.Reflection.FieldInfo s_contNviewField = AccessTools.Field(typeof(Container), "m_nview");
        internal static readonly System.Reflection.FieldInfo s_contInvField = AccessTools.Field(typeof(Container), "m_inventory");
        internal static readonly System.Reflection.FieldInfo s_contLoadingField = AccessTools.Field(typeof(Container), "m_loading");
        internal static readonly System.Reflection.MethodInfo s_contOnChangedMethod = AccessTools.Method(typeof(Container), "OnContainerChanged");
        internal static readonly System.Reflection.MethodInfo s_contLoadMethod = AccessTools.Method(typeof(Container), "Load");

        public static void ForceLoad(Container cont)
        {
            if (cont == null || s_contLoadMethod == null) return;
            try { s_contLoadMethod.Invoke(cont, null); } catch { }
        }
    }

    [HarmonyPatch(typeof(Container), "Awake")]
    public static class Patch_Container_Awake_NaglfarSupplyBarrel
    {
        public static bool Prefix(Container __instance)
        {
            if (__instance == null) return true;
            NaglfarSupplyBarrel sbar = __instance.GetComponent<NaglfarSupplyBarrel>();
            if (sbar == null) return true;

            sbar.BarrelContainer = __instance;
            sbar.EnsureKeyHash();
            if (sbar.Ship == null) sbar.Ship = __instance.GetComponentInParent<NaglfarShipController>();

            ZNetView nv = (__instance.m_rootObjectOverride != null) ? __instance.m_rootObjectOverride : __instance.GetComponentInParent<ZNetView>();
            if (NaglfarSupplyBarrelPatches.s_contNviewField != null)
            {
                NaglfarSupplyBarrelPatches.s_contNviewField.SetValue(__instance, nv);
            }
            if (nv == null || nv.GetZDO() == null) return false;

            Inventory inv = new Inventory(__instance.m_name, __instance.m_bkg, __instance.m_width, __instance.m_height);
            if (NaglfarSupplyBarrelPatches.s_contOnChangedMethod != null)
            {
                Action onChanged = (Action)Delegate.CreateDelegate(typeof(Action), __instance, NaglfarSupplyBarrelPatches.s_contOnChangedMethod, false);
                if (onChanged != null)
                {
                    inv.m_onChanged = (Action)Delegate.Combine(inv.m_onChanged, onChanged);
                }
            }
            if (NaglfarSupplyBarrelPatches.s_contInvField != null)
            {
                NaglfarSupplyBarrelPatches.s_contInvField.SetValue(__instance, inv);
            }
            __instance.InvokeRepeating("CheckForChanges", 0f, 1f);
            return false;
        }
    }

    [HarmonyPatch(typeof(Container), "Save")]
    public static class Patch_Container_Save_NaglfarSupplyBarrel
    {
        public static bool Prefix(Container __instance)
        {
            if (__instance == null) return true;
            NaglfarSupplyBarrel sbar = __instance.GetComponent<NaglfarSupplyBarrel>();
            if (sbar == null) return true;

            ZNetView nv = (NaglfarSupplyBarrelPatches.s_contNviewField != null)
                ? (ZNetView)NaglfarSupplyBarrelPatches.s_contNviewField.GetValue(__instance)
                : __instance.m_rootObjectOverride;
            if (nv == null || !nv.IsValid()) return false;
            ZDO zdo = nv.GetZDO();
            Inventory inv = __instance.GetInventory();
            if (zdo == null || inv == null) return false;

            sbar.EnsureKeyHash();
            ZPackage pkg = new ZPackage();
            inv.Save(pkg);
            zdo.Set(sbar.ZdoKeyHash, pkg.GetArray());
            sbar.LastRevision = zdo.DataRevision;
            return false;
        }
    }

    [HarmonyPatch(typeof(Container), "Load")]
    public static class Patch_Container_Load_NaglfarSupplyBarrel
    {
        public static bool Prefix(Container __instance, ref bool __result)
        {
            if (__instance == null) return true;
            NaglfarSupplyBarrel sbar = __instance.GetComponent<NaglfarSupplyBarrel>();
            if (sbar == null) return true;

            ZNetView nv = (NaglfarSupplyBarrelPatches.s_contNviewField != null)
                ? (ZNetView)NaglfarSupplyBarrelPatches.s_contNviewField.GetValue(__instance)
                : __instance.m_rootObjectOverride;
            if (nv == null || !nv.IsValid()) { __result = false; return false; }
            ZDO zdo = nv.GetZDO();
            Inventory inv = __instance.GetInventory();
            if (zdo == null || inv == null) { __result = false; return false; }

            if (zdo.DataRevision == sbar.LastRevision && sbar.LastRevision != uint.MaxValue)
            {
                __result = false;
                return false;
            }
            if (__instance.IsInUse())
            {
                __result = false;
                return false;
            }

            sbar.EnsureKeyHash();
            sbar.LastRevision = zdo.DataRevision;
            byte[] bytes = zdo.GetByteArray(sbar.ZdoKeyHash, (byte[])null);
            if (NaglfarSupplyBarrelPatches.s_contLoadingField != null)
            {
                NaglfarSupplyBarrelPatches.s_contLoadingField.SetValue(__instance, true);
            }
            if (bytes != null && bytes.Length > 0)
            {
                ZPackage pkg = new ZPackage(bytes);
                inv.Load(pkg);
            }
            else
            {
                inv.RemoveAll();
            }
            if (NaglfarSupplyBarrelPatches.s_contLoadingField != null)
            {
                NaglfarSupplyBarrelPatches.s_contLoadingField.SetValue(__instance, false);
            }
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Container), "StackAll")]
    public static class Patch_Container_StackAll_NaglfarSupplyBarrel
    {
        public static bool Prefix(Container __instance)
        {
            if (__instance == null) return true;
            NaglfarSupplyBarrel sbar = __instance.GetComponent<NaglfarSupplyBarrel>();
            if (sbar == null) return true;

            if (Player.m_localPlayer != null && __instance.IsOwner() && __instance.GetInventory() != null)
            {
                __instance.GetInventory().StackAll(Player.m_localPlayer.GetInventory(), true);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Container), "TakeAll")]
    public static class Patch_Container_TakeAll_NaglfarSupplyBarrel
    {
        public static bool Prefix(Container __instance, ref bool __result)
        {
            if (__instance == null) return true;
            NaglfarSupplyBarrel sbar = __instance.GetComponent<NaglfarSupplyBarrel>();
            if (sbar == null) return true;

            if (Player.m_localPlayer != null && __instance.IsOwner() && __instance.GetInventory() != null)
            {
                Player.m_localPlayer.GetInventory().MoveAll(__instance.GetInventory());
            }
            __result = true;
            return false;
        }
    }

    public class NaglfarShipController : MonoBehaviour
    {
        public const string PrefabName = "Naglfar_GhostGalleon";

        public const string ZdoKeyBridgeSide = "pir_bridge";      // 0 none, -1 port, +1 starboard (deployed AFTER boat is reeled in)
        public const string ZdoKeyChainSide = "pir_chain_side";   // 0 none, -1 port, +1 starboard (active immediately on harpoon shot)
        public const string ZdoKeyChainProgress = "pir_chain_t";  // 0..1 harpoon flight progress
        public const string ZdoKeyHookedBoat = "pir_hook_boat";   // ZDOID of hooked player ship
        public const string ZdoKeyState = "pir_state";            // NaglfarShipState int
        public const string ZdoKeySinkFrac = "pir_sink_t";        // 0..1
        public const string ZdoKeyCabinOpen = "pir_cabin_open";   // 0 locked, 1 unlocked & open
        public const string ZdoKeyCabinChestCrumbled = "pir_ch_cr"; // 0 intact, 1 crumbled after emptied
        public const string ZdoKeyChestTouched = "pir_chest_touch"; // 0 waiting, 1 60s timer running
        public const string RpcChestTouched = "PotF_ZakenShip_ChestTouched";
        private const string RpcReqCabinChestCrumble = "PIR_ReqChCrumble";
        private const string RpcCabinChestCrumble = "PIR_ChCrumble";
        public const string ZdoKeySupplyBarrelsInit = "pir_sbars_init";
        public const string RpcSupplyBarrelOpenReq = "PIR_SBarOpenReq";
        public const string RpcSupplyBarrelOpenResp = "PIR_SBarOpenResp";
        public NaglfarSupplyBarrel[] SupplyBarrels;
        public const int CandleBarrelCount = 9;
        public const float BarrelResetDelaySec = 5.0f;
        public const int MaxPenaltyBoatswainsAlive = 2;
        private const string RpcIgniteBarrel = "Pirates_IgniteBarrel";
        private const string ZdoKeyBarrelTrueMask = "pir_btrue";
        private const string ZdoKeyBarrelLitMask = "pir_blit";
        private const string ZdoKeyBarrelSolved = "pir_bsolved";
        private const string ZdoKeyBarrelLockout = "pir_block";

        private static bool s_prefabRegistered;
        private static readonly System.Reflection.FieldInfo s_shipBodyField = AccessTools.Field(typeof(Ship), "m_body");
        private static readonly System.Reflection.FieldInfo s_shipNviewField = AccessTools.Field(typeof(Ship), "m_nview");
        private static readonly System.Reflection.FieldInfo s_shipPlayersField = AccessTools.Field(typeof(Ship), "m_players");
        private static readonly System.Reflection.FieldInfo s_currentShipsField = AccessTools.Field(typeof(Ship), "s_currentShips");
        private static int s_resolvedShipCacheFrame = -1;
        private static Player s_resolvedCachedPlayer0;
        private static Ship s_resolvedCachedShip0;
        private int m_lastOnboardCheckFrame = -1;
        private bool m_cachedHasPlayerOnboard;

        // Populated by NaglfarGalleonBuilder
        public Transform VisualRoot;
        public GameObject PortGate;
        public GameObject StarboardGate;
        public GameObject PortBridge;
        public GameObject StarboardBridge;
        public Transform CabinDoorLeft;
        public Transform CabinDoorRight;
        public Container CabinChestContainer;
        public GameObject ChestCurseSeal;
        public Transform[] PortCannonCarriages;
        public Transform[] StarboardCannonCarriages;
        public Transform[] PortCannonMuzzles;
        public Transform[] StarboardCannonMuzzles;
        public Transform[] PortCannonTouchholes;
        public Transform[] StarboardCannonTouchholes;
        public Transform[] BossAnchors;
        public Transform BoatswainAnchor;
        public Transform[] RaiderAnchors;
        public Transform[] MarksmanAnchors;
        public Transform[] PortEdgeBoarderAnchors;
        public Transform[] StarboardEdgeBoarderAnchors;
        public Transform[] CannoneerAnchors;
        public Transform[] PortChainAnchorPts;
        public Transform[] StarboardChainAnchorPts;

        private Ship m_ship;
        private Rigidbody m_body;
        private ZNetView m_nview;
        private NaglfarShipState m_state = NaglfarShipState.Patrol;
        private int m_tier = 1;
        private int m_epochId = 1;

        private Ship m_targetShip;
        private Player m_targetPlayer;
        private Ship m_hookedShip;
        private int m_bridgeSide; // -1 port, +1 stbd, 0 none
        private float m_cannonCooldown = 2.5f;
        private float m_chainCooldown;
        private float m_combatResetTimer;
        private float m_sinkingTimer;
        private int m_lastSinkCountdownNotice = 999;
        private bool m_cabinChestHadItems;
        private float m_cabinChestEmptyTimer;
        private float m_baseVisualY;
        private bool m_visualReady;
        private float m_staleCheckTimer;
        private float m_doorAnimT;
        private float m_abandonedVictoryTimer;
        private float m_displaySinkT;
        private bool m_sinkingPhysicsFrozen;
        private bool m_visualSinkOffsetApplied;
        private bool m_cabinDoorsInitialized;
        private float m_harpoonFlightT;
        private float m_boardingReelTimer;
        private bool m_boardingPartyLaunched;
        private float m_boardingAlignTimer;
        private int m_preferredFlankSide;
        private int m_preferredHeadingSign;
        private Ship m_lockedManeuverShip;
        private Vector3 m_lockedPlayerRefFwd;
        private Vector3 m_smoothedWhiskerAvoid;
        private bool m_fortressLocked;
        private Vector3 m_fortressAnchorPos;
        private float m_fortressAnchorYaw;
        private float m_immunityScanTimer;
        private Collider[] m_mySolidColliders;
        private Collider[] m_myLadderColliders;
        private Collider[] m_structuralBarrierColliders;
        private readonly HashSet<int> m_ignoredOtherShipIds = new HashSet<int>();
        private readonly HashSet<int> m_ignoredLadderCharIds = new HashSet<int>();
        private Collider m_doorLeftCol;
        private Collider m_doorRightCol;

        public const string ZdoKeyInitialCrewAlive = "pir_crew_alive";

        private readonly HashSet<Character> m_trackedTriggerChars = new HashSet<Character>();
        private readonly HashSet<Player> m_trackedTriggerPlayers = new HashSet<Player>();
        private ZDOID m_bossZdoid = ZDOID.None;
        private readonly List<ZDOID> m_crewZdoids = new List<ZDOID>(16);
        private readonly List<ZDOID> m_edgeBoarderZdoids = new List<ZDOID>(4);
        private readonly ZDOID[] m_cannoneerZdoids = new ZDOID[4];
        private readonly float[] m_cannoneerRespawnTimers = new float[4];
        private bool m_crewInitialized;
        private bool m_ensuredMarksmanPair;
        private float m_crewAlivePollTimer;
        private int m_lastSyncedCrewAlive = -1;
        private readonly float[] m_cannonRecoilTimers = new float[4];
        private readonly Vector3[] m_cannonBaseLocalPos = new Vector3[4];
        private bool m_cannonBasesCaptured;
        private const float CannoneerRespawnDelaySeconds = 38.0f;
        private const float CannonRecoilAnimDuration = 1.85f;
        private readonly List<ZDOID> m_chainAnchorZdoids = new List<ZDOID>(4);
        public ZakenCandleBarrel[] CandleBarrels;
        private int m_barrelTrueMask;
        private int m_barrelLitMask;
        private bool m_barrelSolved;
        private float m_barrelResetTimer;
        private readonly List<ZDOID> m_penaltyBoatswainZdoids = new List<ZDOID>(4);

        public Ship ShipComponent
        {
            get { return m_ship; }
        }

        public NaglfarShipState State
        {
            get { return m_state; }
        }

        public int Tier
        {
            get { return m_tier; }
        }

        public int BridgeSide
        {
            get { return m_bridgeSide; }
        }

        public Ship HookedShip
        {
            get { return m_hookedShip; }
        }

        public ZNetView NetView
        {
            get { return m_nview; }
        }

        public Rigidbody ShipBody
        {
            get { return m_body; }
        }

        public Vector3 WorldToDesignLocal(Vector3 worldPos)
        {
            return transform.InverseTransformPoint(worldPos) / NaglfarGalleonBuilder.ShipScale;
        }

        public Vector3 DesignLocalToWorld(Vector3 designLocalPos)
        {
            return transform.TransformPoint(designLocalPos * NaglfarGalleonBuilder.ShipScale);
        }

        public static void Init()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;
        }

        public static void Shutdown()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            SmoothShipCameraTracker.Reset();
            s_prefabRegistered = false;
        }

        private static void OnVanillaPrefabsAvailable()
        {
            if (s_prefabRegistered || !PiratesModule.IsActive) return;
            try
            {
                RegisterGalleonPrefab();
                s_prefabRegistered = true;
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("Failed registering Zaken's Ship prefab: " + ex);
            }
        }

        private static void RegisterGalleonPrefab()
        {
            if (PrefabManager.Instance.GetPrefab(PrefabName) != null) return;

            GameObject donor = PrefabManager.Instance.GetPrefab("VikingShip");
            if (donor == null) donor = PrefabManager.Instance.GetPrefab("Karve");
            if (donor == null)
            {
                PiratesModule.LogError("Vanilla VikingShip donor prefab not found!");
                return;
            }

            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, donor);
            if (go == null) return;

            // Hide ALL vanilla Longship visual renderers (hull, sails, shields, watermask, etc.) before adding Naglfar_VisualRoot
            MeshRenderer[] vanillaMeshRends = go.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < vanillaMeshRends.Length; i++)
            {
                if (vanillaMeshRends[i] != null) vanillaMeshRends[i].enabled = false;
            }
            SkinnedMeshRenderer[] vanillaSkinRends = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < vanillaSkinRends.Length; i++)
            {
                if (vanillaSkinRends[i] != null) vanillaSkinRends[i].enabled = false;
            }

            // Remove vanilla Longship LineAttach / LineRenderer mast ropes, RopeAttachments & Chair benches (Photo 11 teleport & rope fix!)
            LineAttach[] oldLineAttaches = go.GetComponentsInChildren<LineAttach>(true);
            for (int i = 0; i < oldLineAttaches.Length; i++) UnityEngine.Object.DestroyImmediate(oldLineAttaches[i]);

            RopeAttachment[] oldRopeAtts = go.GetComponentsInChildren<RopeAttachment>(true);
            for (int i = 0; i < oldRopeAtts.Length; i++) UnityEngine.Object.DestroyImmediate(oldRopeAtts[i]);

            LineRenderer[] oldLines = go.GetComponentsInChildren<LineRenderer>(true);
            for (int i = 0; i < oldLines.Length; i++) UnityEngine.Object.DestroyImmediate(oldLines[i]);

            Chair[] oldChairs = go.GetComponentsInChildren<Chair>(true);
            for (int i = 0; i < oldChairs.Length; i++) UnityEngine.Object.DestroyImmediate(oldChairs[i]);

            // Disable vanilla ship ladders / storage containers / control colliders
            Container[] containers = go.GetComponentsInChildren<Container>(true);
            for (int i = 0; i < containers.Length; i++) UnityEngine.Object.DestroyImmediate(containers[i]);

            Ladder[] oldLadders = go.GetComponentsInChildren<Ladder>(true);
            for (int i = 0; i < oldLadders.Length; i++) UnityEngine.Object.DestroyImmediate(oldLadders[i]);

            // Remove vanilla WearNTear, Piece & ImpactEffect so players cannot damage Naglfar OR get hit/pushed back by ship deck collisions!
            WearNTear[] wnts = go.GetComponentsInChildren<WearNTear>(true);
            for (int i = 0; i < wnts.Length; i++) UnityEngine.Object.DestroyImmediate(wnts[i]);

            Piece[] pieces = go.GetComponentsInChildren<Piece>(true);
            for (int i = 0; i < pieces.Length; i++) UnityEngine.Object.DestroyImmediate(pieces[i]);

            ImpactEffect[] impacts = go.GetComponentsInChildren<ImpactEffect>(true);
            for (int i = 0; i < impacts.Length; i++) UnityEngine.Object.DestroyImmediate(impacts[i]);

            // Disable ALL donor non-float colliders (including tiny 4.2m x 22m vanilla Longship OnboardTrigger boxes that used localScale
            // and caused repeated Ship.OnTriggerExit "Player over board" velocity-loss rubberbanding across our 12.6m x 48m galleon!)
            Ship ship = go.GetComponent<Ship>();
            BoxCollider floatCol = ship != null ? ship.m_floatCollider : null;
            int onboardTriggerLayer = go.layer;
            bool foundNamedOnboard = false;
            Collider[] allCols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < allCols.Length; i++)
            {
                Collider col = allCols[i];
                if (col == null) continue;
                if (col == floatCol) continue;
                if (col.isTrigger)
                {
                    if (col.name.IndexOf("Onboard", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        onboardTriggerLayer = col.gameObject.layer;
                        foundNamedOnboard = true;
                    }
                    else if (!foundNamedOnboard)
                    {
                        onboardTriggerLayer = col.gameObject.layer;
                    }
                }
                col.enabled = false;
            }

            // Create ONE clean, unscaled deck-above OnboardTrigger (bottom Y = +0.55m covering both MainDeckY=1.75m and Sunken CabinFloorY=0.80m,
            // width 12.4m = ±6.20m strictly inside Naglfar's hull, while HandleTriggerEnter rejects non-cabin local.y < 1.30m & players on boats!)
            GameObject onboardTrigGo = new GameObject("OnboardTrigger_Naglfar");
            onboardTrigGo.layer = onboardTriggerLayer;
            onboardTrigGo.transform.SetParent(go.transform, false);
            onboardTrigGo.transform.localPosition = Vector3.zero;
            onboardTrigGo.transform.localRotation = Quaternion.identity;
            onboardTrigGo.transform.localScale = Vector3.one;
            BoxCollider onboardBox = onboardTrigGo.AddComponent<BoxCollider>();
            onboardBox.isTrigger = true;
            onboardBox.center = new Vector3(0f, 25.0f, 4.0f);
            onboardBox.size = new Vector3(25.2f, 57.6f, 108.0f);

            if (ship != null)
            {
                if (floatCol != null)
                {
                    floatCol.transform.localPosition = new Vector3(0f, -0.40f, 0.0f);
                    floatCol.transform.localRotation = Quaternion.identity;
                    floatCol.transform.localScale = Vector3.one;
                    floatCol.center = Vector3.zero;
                    floatCol.size = new Vector3(25.2f, 2.2f, 69.0f);
                    floatCol.isTrigger = true;
                }
                ship.m_waterLevelOffset = 0.0f;
                ship.m_force = 3.2f;
                ship.m_forceDistance = 2.4f;
                ship.m_damping = 0.58f;
                ship.m_dampingSideway = 0.78f;
                ship.m_dampingForward = 0.35f;
                ship.m_angularDamping = 0.80f;
                ship.m_upsideDownDmg = 0f;
                ship.m_waterImpactDamage = 0f;
                ship.m_minWaterImpactForce = 999999f;
                ship.m_waterImpactEffect = new EffectList();
                ship.m_hasSail = false;
                ship.m_sailObject = null;
                System.Reflection.FieldInfo sailClothField = AccessTools.Field(typeof(Ship), "m_sailCloth");
                if (sailClothField != null) sailClothField.SetValue(ship, null);

                // Keep m_shipControlls non-null (Ship.HaveControllingPlayer checks it) but disable its interaction collider
                if (ship.m_shipControlls != null)
                {
                    Collider cc = ship.m_shipControlls.GetComponent<Collider>();
                    if (cc != null) cc.enabled = false;
                }
            }

            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.mass = 5500f;
                rb.drag = 0.65f;
                rb.angularDrag = 2.0f;
                rb.centerOfMass = new Vector3(0f, -4.4f, 0f);
                rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            }

            ZNetView znv = go.GetComponent<ZNetView>();
            if (znv != null) znv.m_persistent = true;

            NaglfarShipController ctrl = go.AddComponent<NaglfarShipController>();
            NaglfarGalleonBuilder.BuildGalleonHierarchy(go, ctrl);

            PrefabManager.Instance.AddPrefab(go);
            PiratesModule.LogInfo("Registered custom 3D Zaken's Ship prefab.");
        }

        private void Awake()
        {
            m_ship = GetComponent<Ship>();
            if (m_ship != null)
            {
                m_ship.m_waterImpactDamage = 0f;
                m_ship.m_minWaterImpactForce = 999999f;
            }
            m_body = s_shipBodyField != null ? (Rigidbody)s_shipBodyField.GetValue(m_ship) : GetComponent<Rigidbody>();
            m_nview = s_shipNviewField != null ? (ZNetView)s_shipNviewField.GetValue(m_ship) : GetComponent<ZNetView>();

            // Ensure prefab-cloned child references exist on instances
            EnsureHierarchyReferences();
            if (VisualRoot != null)
            {
                m_baseVisualY = VisualRoot.localPosition.y;
                m_visualReady = true;
            }
            if (m_body != null)
            {
                m_body.centerOfMass = new Vector3(0f, -4.4f, 0f);
                m_body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            }
            CacheOwnSolidColliders();
        }

        private void Start()
        {
            if (m_ship != null)
            {
                // Keep ZDO ownership permanently on the server so Ship.UpdateOwner never bounces ownership every 2s
                m_ship.CancelInvoke("UpdateOwner");
            }
            if (m_body != null)
            {
                m_body.centerOfMass = new Vector3(0f, -4.4f, 0f);
                m_body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            }
            EnsureHierarchyReferences();
            CacheOwnSolidColliders();
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.Register(RpcChestTouched, new Action<long>(RPC_OnChestTouched));
                m_nview.Register(RpcReqCabinChestCrumble, new Action<long>(RPC_OnReqCabinChestCrumble));
                m_nview.Register(RpcCabinChestCrumble, new Action<long>(RPC_OnCabinChestCrumble));
                m_nview.Register<int>(RpcIgniteBarrel, new Action<long, int>(RPC_OnIgniteBarrel));
                m_nview.Register<int>(RpcSupplyBarrelOpenReq, new Action<long, int>(RPC_SupplyBarrelOpenReq));
                m_nview.Register<int, bool>(RpcSupplyBarrelOpenResp, new Action<long, int, bool>(RPC_SupplyBarrelOpenResp));
                m_barrelTrueMask = m_nview.GetZDO().GetInt(ZdoKeyBarrelTrueMask, 0);
                m_barrelLitMask = m_nview.GetZDO().GetInt(ZdoKeyBarrelLitMask, 0);
                m_barrelSolved = (m_nview.GetZDO().GetInt(ZdoKeyBarrelSolved, 0) != 0);
                int validBarrelMask = (1 << CandleBarrelCount) - 1;
                m_barrelLitMask &= validBarrelMask;
                if (m_barrelTrueMask != 0 && ((m_barrelTrueMask & (~validBarrelMask)) != 0 || CountBits12(m_barrelTrueMask) != 4))
                {
                    m_barrelTrueMask = RollRandomTrueBarrelMask();
                    if (m_nview.IsOwner())
                    {
                        m_nview.GetZDO().Set(ZdoKeyBarrelTrueMask, m_barrelTrueMask);
                        m_nview.GetZDO().Set(ZdoKeyBarrelLitMask, m_barrelLitMask);
                    }
                }
                m_epochId = m_nview.GetZDO().GetInt(NaglfarWorldDirector.ZdoKeyEpoch, 1);
                m_tier = Mathf.Clamp(m_nview.GetZDO().GetInt(NaglfarWorldDirector.ZdoKeyTier, 1), 1, 5);
                m_state = (NaglfarShipState)m_nview.GetZDO().GetInt(ZdoKeyState, 0);
                m_doorAnimT = (m_nview.GetZDO().GetInt(ZdoKeyCabinOpen, 0) != 0) ? 1f : 0f;
            }

            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                if (!NaglfarWorldDirector.IsEpochCurrent(m_epochId))
                {
                    ForceDestroyNetworkObject(gameObject);
                    return;
                }
            }
            NaglfarWorldDirector.RegisterActiveShip(this);
            NaglfarBoardingChains.PrewarmChainRigsForShip(this);
        }

        private void OnDestroy()
        {
            CleanupTrackedTriggerOccupants();
            NaglfarWorldDirector.UnregisterActiveShip(this);
            NaglfarBoardingChains.ClearLocalVisualsForShip(this);
        }

        public void HandleTriggerEnter(Collider collider)
        {
            if (collider == null || m_ship == null) return;
            Character ch = collider.GetComponent<Character>();
            if (ch == null) return;

            Player pl = ch as Player;
            if (pl != null)
            {
                // Ignore players who are currently steering, seated on, or standing on ANOTHER boat alongside Naglfar!
                Ship otherShip = ResolvePlayerShip(pl);
                if (otherShip != null && otherShip != m_ship) return;

                Vector3 local = WorldToDesignLocal(pl.transform.position);
                float minEnterY = (local.z <= -14.85f && Mathf.Abs(local.x) <= 9.60f)
                    ? (NaglfarGalleonBuilder.CabinFloorY - 0.25f)
                    : ((local.z >= -14.85f && local.z <= 21.00f && Mathf.Abs(local.x) <= 6.20f)
                        ? (NaglfarGalleonBuilder.HoldFloorY - 0.40f)
                        : (NaglfarGalleonBuilder.MainDeckY - 0.45f));
                if (local.y < minEnterY) return;

                if (m_trackedTriggerPlayers.Add(pl))
                {
                    List<Player> shipPlayers = s_shipPlayersField != null ? (List<Player>)s_shipPlayersField.GetValue(m_ship) : null;
                    if (shipPlayers != null && !shipPlayers.Contains(pl)) shipPlayers.Add(pl);

                    if (pl == Player.m_localPlayer && s_currentShipsField != null)
                    {
                        List<Ship> curShips = (List<Ship>)s_currentShipsField.GetValue(null);
                        if (curShips != null && !curShips.Contains(m_ship)) curShips.Add(m_ship);
                    }
                }
            }

            if (m_trackedTriggerChars.Add(ch))
            {
                ch.InNumShipVolumes = ch.InNumShipVolumes + 1;
            }
        }

        public void HandleTriggerExit(Collider collider)
        {
            if (collider == null || m_ship == null) return;
            Character ch = collider.GetComponent<Character>();
            if (ch == null) return;

            Player pl = ch as Player;
            if (pl != null && m_trackedTriggerPlayers.Remove(pl))
            {
                List<Player> shipPlayers = s_shipPlayersField != null ? (List<Player>)s_shipPlayersField.GetValue(m_ship) : null;
                if (shipPlayers != null) shipPlayers.Remove(pl);

                if (pl == Player.m_localPlayer && s_currentShipsField != null)
                {
                    List<Ship> curShips = (List<Ship>)s_currentShipsField.GetValue(null);
                    if (curShips != null) curShips.Remove(m_ship);
                }
            }

            if (m_trackedTriggerChars.Remove(ch))
            {
                ch.InNumShipVolumes = Mathf.Max(0, ch.InNumShipVolumes - 1);
            }
        }

        private void CleanupTrackedTriggerOccupants()
        {
            if (m_ship != null)
            {
                List<Player> shipPlayers = s_shipPlayersField != null ? (List<Player>)s_shipPlayersField.GetValue(m_ship) : null;
                if (shipPlayers != null) shipPlayers.Clear();

                if (s_currentShipsField != null)
                {
                    List<Ship> curShips = (List<Ship>)s_currentShipsField.GetValue(null);
                    if (curShips != null) curShips.Remove(m_ship);
                }
            }
            foreach (Character ch in m_trackedTriggerChars)
            {
                if (ch != null)
                {
                    ch.InNumShipVolumes = Mathf.Max(0, ch.InNumShipVolumes - 1);
                }
            }
            m_trackedTriggerChars.Clear();
            m_trackedTriggerPlayers.Clear();
        }

        private void EnsureHierarchyReferences()
        {
            if (VisualRoot == null) VisualRoot = transform.Find("Naglfar_VisualRoot");
            if (VisualRoot == null) return;

            if (PortGate == null) { Transform t = VisualRoot.Find("GatePort"); if (t != null) PortGate = t.gameObject; }
            if (StarboardGate == null) { Transform t = VisualRoot.Find("GateStbd"); if (t != null) StarboardGate = t.gameObject; }
            if (PortBridge == null) { Transform t = VisualRoot.Find("BoardingBridge_Port"); if (t != null) PortBridge = t.gameObject; }
            if (StarboardBridge == null) { Transform t = VisualRoot.Find("BoardingBridge_Stbd"); if (t != null) StarboardBridge = t.gameObject; }

            if (CabinDoorLeft == null) CabinDoorLeft = VisualRoot.Find("CabinDoor_Left");
            if (CabinDoorRight == null) CabinDoorRight = VisualRoot.Find("CabinDoor_Right");
            if (CabinDoorLeft != null && m_doorLeftCol == null) m_doorLeftCol = CabinDoorLeft.GetComponentInChildren<Collider>(true);
            if (CabinDoorRight != null && m_doorRightCol == null) m_doorRightCol = CabinDoorRight.GetComponentInChildren<Collider>(true);
            if (CabinChestContainer == null)
            {
                Transform ct = VisualRoot.Find("CabinChest_Bolted");
                if (ct != null) CabinChestContainer = ct.GetComponent<Container>();
            }
            if (CabinChestContainer != null)
            {
                if (m_nview != null) CabinChestContainer.m_rootObjectOverride = m_nview;
                if (ChestCurseSeal == null)
                {
                    Transform st = CabinChestContainer.transform.Find("ChestCurseSeal");
                    if (st != null) ChestCurseSeal = st.gameObject;
                }
            }

            if (BossAnchors == null || BossAnchors.Length == 0)
            {
                BossAnchors = FindTransforms(VisualRoot, new string[] {
                    "BossAnchor_PoopCommand", "BossAnchor_QuarterPort", "BossAnchor_QuarterStbd", "BossAnchor_Forecastle"
                });
            }
            if (BoatswainAnchor == null) BoatswainAnchor = VisualRoot.Find("CrewAnchor_Boatswain");
            if (RaiderAnchors == null || RaiderAnchors.Length == 0)
            {
                RaiderAnchors = FindTransforms(VisualRoot, new string[] {
                    "CrewAnchor_Raider0", "CrewAnchor_Raider1", "CrewAnchor_Raider2", "CrewAnchor_Raider3", "CrewAnchor_Raider4"
                });
            }
            if (MarksmanAnchors == null || MarksmanAnchors.Length == 0)
            {
                MarksmanAnchors = FindTransforms(VisualRoot, new string[] {
                    "CrewAnchor_Marks0", "CrewAnchor_Marks1", "CrewAnchor_Marks2", "CrewAnchor_Marks3"
                });
            }
            if (PortEdgeBoarderAnchors == null || PortEdgeBoarderAnchors.Length == 0)
            {
                PortEdgeBoarderAnchors = FindTransforms(VisualRoot, new string[] { "EdgeBoarder_Port_0", "EdgeBoarder_Port_1" });
            }
            if (StarboardEdgeBoarderAnchors == null || StarboardEdgeBoarderAnchors.Length == 0)
            {
                StarboardEdgeBoarderAnchors = FindTransforms(VisualRoot, new string[] { "EdgeBoarder_Stbd_0", "EdgeBoarder_Stbd_1" });
            }
            if (CannoneerAnchors == null || CannoneerAnchors.Length == 0)
            {
                CannoneerAnchors = FindTransforms(VisualRoot, new string[] {
                    "CrewAnchor_Cannoneer_Port0", "CrewAnchor_Cannoneer_Port1",
                    "CrewAnchor_Cannoneer_Stbd0", "CrewAnchor_Cannoneer_Stbd1"
                });
            }
            if (PortChainAnchorPts == null || PortChainAnchorPts.Length == 0)
            {
                PortChainAnchorPts = FindTransforms(VisualRoot, new string[] { "ChainPt_Port_0", "ChainPt_Port_1" });
            }
            if (StarboardChainAnchorPts == null || StarboardChainAnchorPts.Length == 0)
            {
                StarboardChainAnchorPts = FindTransforms(VisualRoot, new string[] { "ChainPt_Stbd_0", "ChainPt_Stbd_1" });
            }
            if (PortCannonCarriages == null || PortCannonCarriages.Length == 0)
            {
                PortCannonCarriages = FindTransforms(VisualRoot, new string[] { "CannonRig_Port_0", "CannonRig_Port_1" });
            }
            if (StarboardCannonCarriages == null || StarboardCannonCarriages.Length == 0)
            {
                StarboardCannonCarriages = FindTransforms(VisualRoot, new string[] { "CannonRig_Stbd_0", "CannonRig_Stbd_1" });
            }
            if ((PortCannonMuzzles == null || PortCannonMuzzles.Length == 0) && PortCannonCarriages != null && PortCannonCarriages.Length == 2)
            {
                PortCannonMuzzles = FindChildAnchors(PortCannonCarriages, "Muzzle");
                PortCannonTouchholes = FindChildAnchors(PortCannonCarriages, "Touchhole");
            }
            if ((StarboardCannonMuzzles == null || StarboardCannonMuzzles.Length == 0) && StarboardCannonCarriages != null && StarboardCannonCarriages.Length == 2)
            {
                StarboardCannonMuzzles = FindChildAnchors(StarboardCannonCarriages, "Muzzle");
                StarboardCannonTouchholes = FindChildAnchors(StarboardCannonCarriages, "Touchhole");
            }
            CaptureCannonCarriageBasePoses();
            if (CandleBarrels == null || CandleBarrels.Length == 0)
            {
                List<ZakenCandleBarrel> bList = new List<ZakenCandleBarrel>(CandleBarrelCount);
                for (int i = 0; i < CandleBarrelCount; i++)
                {
                    Transform bt = VisualRoot.Find("CandleBarrel_" + i);
                    if (bt != null)
                    {
                        ZakenCandleBarrel bc = bt.GetComponent<ZakenCandleBarrel>();
                        if (bc != null)
                        {
                            bc.Ship = this;
                            bc.BarrelIndex = i;
                            bc.EnsureVisualReferences();
                            bList.Add(bc);
                        }
                    }
                }
                if (bList.Count > 0) CandleBarrels = bList.ToArray();
            }
            else
            {
                for (int i = 0; i < CandleBarrels.Length; i++)
                {
                    ZakenCandleBarrel bc = CandleBarrels[i];
                    if (bc != null)
                    {
                        bc.Ship = this;
                        bc.BarrelIndex = i;
                        bc.EnsureVisualReferences();
                    }
                }
            }

            List<NaglfarSupplyBarrel> sList = new List<NaglfarSupplyBarrel>(NaglfarGalleonBuilder.SupplyBarrelPositions.Length);
            for (int i = 0; i < NaglfarGalleonBuilder.SupplyBarrelPositions.Length; i++)
            {
                Transform sbt = VisualRoot.Find("SupplyBarrel_" + i);
                if (sbt != null)
                {
                    NaglfarSupplyBarrel sb = sbt.GetComponent<NaglfarSupplyBarrel>();
                    if (sb != null)
                    {
                        sb.Ship = this;
                        sb.SlotIndex = i;
                        sb.EnsureKeyHash();
                        if (sb.BarrelContainer == null) sb.BarrelContainer = sbt.GetComponent<Container>();
                        if (sb.BarrelContainer != null && m_nview != null)
                        {
                            sb.BarrelContainer.m_rootObjectOverride = m_nview;
                        }
                        sList.Add(sb);
                    }
                }
            }
            if (sList.Count > 0) SupplyBarrels = sList.ToArray();
        }

        public void EnsureSupplyBarrelsPopulated()
        {
            if (m_nview == null || !m_nview.IsValid() || !m_nview.IsOwner()) return;
            ZDO zdo = m_nview.GetZDO();
            if (zdo == null || zdo.GetInt(ZdoKeySupplyBarrelsInit, 0) != 0) return;
            if (ObjectDB.instance == null || ObjectDB.instance.m_items == null || ObjectDB.instance.m_items.Count == 0) return;
            if (SupplyBarrels == null || SupplyBarrels.Length == 0) return;

            for (int i = 0; i < SupplyBarrels.Length; i++)
            {
                NaglfarSupplyBarrel sb = SupplyBarrels[i];
                if (sb == null || sb.BarrelContainer == null || sb.BarrelContainer.GetInventory() == null) continue;
                PirateLootRegistry.PopulateSupplyBarrelInventory(sb.BarrelContainer, m_tier, i);
            }
            zdo.Set(ZdoKeySupplyBarrelsInit, 1);
            PiratesModule.LogInfo("Populated " + SupplyBarrels.Length + " Zaken's Ship supply barrels [Tier " + m_tier + "].");
        }

        private void RPC_SupplyBarrelOpenReq(long uid, int slot)
        {
            if (m_nview == null || !m_nview.IsValid() || !m_nview.IsOwner()) return;
            EnsureSupplyBarrelsPopulated();
            ZDO zdo = m_nview.GetZDO();
            if (zdo != null && ZDOMan.instance != null && uid != ZDOMan.GetSessionID())
            {
                ZDOMan.instance.ForceSendZDO(uid, zdo.m_uid);
                zdo.SetOwner(uid);
            }
            m_nview.InvokeRPC(uid, RpcSupplyBarrelOpenResp, slot, true);
        }

        private void RPC_SupplyBarrelOpenResp(long uid, int slot, bool granted)
        {
            if (Player.m_localPlayer == null || !granted) return;
            if (SupplyBarrels == null || slot < 0 || slot >= SupplyBarrels.Length) return;
            NaglfarSupplyBarrel sb = SupplyBarrels[slot];
            if (sb == null || sb.BarrelContainer == null || InventoryGui.instance == null) return;
            sb.LastRevision = uint.MaxValue;
            NaglfarSupplyBarrelPatches.ForceLoad(sb.BarrelContainer);
            InventoryGui.instance.Show(sb.BarrelContainer, 1);
        }

        private static int CountBits12(int mask)
        {
            int c = 0;
            for (int i = 0; i < CandleBarrelCount; i++)
            {
                if (((mask >> i) & 1) != 0) c++;
            }
            return c;
        }

        private static int RollRandomTrueBarrelMask()
        {
            int[] idx = new int[CandleBarrelCount];
            for (int i = 0; i < CandleBarrelCount; i++) idx[i] = i;
            for (int i = CandleBarrelCount - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                int tmp = idx[i];
                idx[i] = idx[j];
                idx[j] = tmp;
            }
            int mask = 0;
            for (int k = 0; k < 4; k++)
            {
                mask |= (1 << idx[k]);
            }
            return mask;
        }

        public void RequestIgniteCandleBarrel(int idx)
        {
            if (idx < 0 || idx >= CandleBarrelCount) return;
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.InvokeRPC(RpcIgniteBarrel, idx);
            }
            else
            {
                RPC_OnIgniteBarrel(0L, idx);
            }
        }

        private void RPC_OnIgniteBarrel(long sender, int idx)
        {
            if (idx < 0 || idx >= CandleBarrelCount) return;
            if (m_nview != null && m_nview.IsValid() && !m_nview.IsOwner()) return;
            if (IsSinking() || m_barrelSolved || m_barrelResetTimer > 0f) return;

            if (CountBits12(m_barrelTrueMask) != 4)
            {
                m_barrelTrueMask = RollRandomTrueBarrelMask();
                if (m_nview != null && m_nview.IsValid())
                {
                    m_nview.GetZDO().Set(ZdoKeyBarrelTrueMask, m_barrelTrueMask);
                }
            }

            if (((m_barrelLitMask >> idx) & 1) != 0) return;

            // Lighting any barrel while Zaken is dormant immediately aggros him!
            AdmiralMorgrimBossController bossCtrl = null;
            if (!m_bossZdoid.IsNone())
            {
                GameObject bgo = FindLoadedInstance(m_bossZdoid);
                if (bgo != null) bossCtrl = bgo.GetComponent<AdmiralMorgrimBossController>();
            }
            if (bossCtrl == null) bossCtrl = AdmiralMorgrimBossController.ActiveInstance;
            if (bossCtrl != null && !bossCtrl.IsEngaged)
            {
                bossCtrl.EngageBossAuthoritative(true, null);
            }

            m_barrelLitMask |= (1 << idx);
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.GetZDO().Set(ZdoKeyBarrelLitMask, m_barrelLitMask);
            }

            Vector3 wickPos = (CandleBarrels != null && idx < CandleBarrels.Length && CandleBarrels[idx] != null)
                ? (CandleBarrels[idx].FlameRoot != null ? CandleBarrels[idx].FlameRoot.transform.position : CandleBarrels[idx].transform.position + Vector3.up * 1.25f)
                : transform.position + Vector3.up * 2.5f;
            CorsairProjectileAndVfxPool.SpawnSparkBurst(wickPos, 0.55f);

            int blueLit = CountBits12(m_barrelLitMask & m_barrelTrueMask);
            int wrongLit = CountBits12(m_barrelLitMask & (~m_barrelTrueMask) & ((1 << CandleBarrelCount) - 1));
            if (blueLit >= 4)
            {
                m_barrelSolved = true;
                m_barrelResetTimer = 0f;
                m_barrelLitMask = m_barrelTrueMask;
                if (m_nview != null && m_nview.IsValid())
                {
                    ZDO z = m_nview.GetZDO();
                    z.Set(ZdoKeyBarrelSolved, 1);
                    z.Set(ZdoKeyBarrelLockout, 0);
                    z.Set(ZdoKeyBarrelLitMask, m_barrelLitMask);
                }
            }
            else if (wrongLit >= 3)
            {
                m_barrelResetTimer = BarrelResetDelaySec;
                if (m_nview != null && m_nview.IsValid())
                {
                    m_nview.GetZDO().Set(ZdoKeyBarrelLockout, 1);
                }
            }
        }

        private void ClearPenaltyBoatswains()
        {
            for (int i = 0; i < m_penaltyBoatswainZdoids.Count; i++)
            {
                DestroyZdoidObject(m_penaltyBoatswainZdoids[i]);
            }
            m_penaltyBoatswainZdoids.Clear();
        }

        public void ResetAllCandleBarrels(bool rerollTruePositions)
        {
            m_barrelLitMask = 0;
            m_barrelSolved = false;
            m_barrelResetTimer = 0f;
            if (rerollTruePositions || CountBits12(m_barrelTrueMask) != 4)
            {
                m_barrelTrueMask = RollRandomTrueBarrelMask();
            }
            ClearPenaltyBoatswains();
            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                ZDO z = m_nview.GetZDO();
                z.Set(ZdoKeyBarrelTrueMask, m_barrelTrueMask);
                z.Set(ZdoKeyBarrelLitMask, 0);
                z.Set(ZdoKeyBarrelSolved, 0);
                z.Set(ZdoKeyBarrelLockout, 0);
            }
        }

        public int GetBarrelTrueMask()
        {
            if (m_nview != null && m_nview.IsValid() && !m_nview.IsOwner())
            {
                return m_nview.GetZDO().GetInt(ZdoKeyBarrelTrueMask, 0);
            }
            return m_barrelTrueMask;
        }

        public int GetBarrelLitMask()
        {
            if (m_nview != null && m_nview.IsValid() && !m_nview.IsOwner())
            {
                return m_nview.GetZDO().GetInt(ZdoKeyBarrelLitMask, 0);
            }
            return m_barrelLitMask;
        }

        public bool IsBarrelLit(int idx)
        {
            if (idx < 0 || idx >= CandleBarrelCount) return false;
            return ((GetBarrelLitMask() >> idx) & 1) != 0;
        }

        public bool IsBarrelTrue(int idx)
        {
            if (idx < 0 || idx >= CandleBarrelCount) return false;
            return ((GetBarrelTrueMask() >> idx) & 1) != 0;
        }

        public bool IsBarrelPuzzleSolved()
        {
            if (m_nview != null && m_nview.IsValid() && !m_nview.IsOwner())
            {
                return m_nview.GetZDO().GetInt(ZdoKeyBarrelSolved, 0) != 0;
            }
            return m_barrelSolved;
        }

        public bool IsBarrelResetPending()
        {
            if (m_nview != null && m_nview.IsValid() && !m_nview.IsOwner())
            {
                return m_nview.GetZDO().GetInt(ZdoKeyBarrelLockout, 0) != 0;
            }
            return m_barrelResetTimer > 0f;
        }

        public bool IsBossWeakenedByBarrels()
        {
            return IsBarrelPuzzleSolved();
        }

        public bool IsWithinLitDaylightLantern(Vector3 worldPos, float radius = 10.0f)
        {
            return IsBossWeakenedByBarrels();
        }

        public bool IsBossWeakenedByDaylight()
        {
            return IsBossWeakenedByBarrels();
        }

        private void UpdateCandleBarrelVisuals()
        {
            if (CandleBarrels == null) return;
            int trueMask = GetBarrelTrueMask();
            int litMask = GetBarrelLitMask();
            float now = Time.time;
            for (int i = 0; i < CandleBarrels.Length && i < CandleBarrelCount; i++)
            {
                ZakenCandleBarrel b = CandleBarrels[i];
                if (b == null) continue;
                bool lit = ((litMask >> i) & 1) != 0;
                int mode = !lit ? 0 : ((((trueMask >> i) & 1) != 0) ? 1 : 2);
                b.ApplyVisualMode(mode, now);
            }
        }

        private static Transform[] FindChildAnchors(Transform[] parents, string childName)
        {
            if (parents == null) return new Transform[0];
            Transform[] res = new Transform[parents.Length];
            for (int i = 0; i < parents.Length; i++)
            {
                if (parents[i] != null) res[i] = parents[i].Find(childName);
            }
            return res;
        }

        private void CaptureCannonCarriageBasePoses()
        {
            if (m_cannonBasesCaptured) return;
            if (PortCannonCarriages == null || PortCannonCarriages.Length < 2 ||
                StarboardCannonCarriages == null || StarboardCannonCarriages.Length < 2)
            {
                return;
            }
            m_cannonBaseLocalPos[0] = PortCannonCarriages[0] != null ? PortCannonCarriages[0].localPosition : new Vector3(-10.616f, NaglfarGalleonBuilder.MainDeckY, -5.80f);
            m_cannonBaseLocalPos[1] = PortCannonCarriages[1] != null ? PortCannonCarriages[1].localPosition : new Vector3(-10.680f, NaglfarGalleonBuilder.MainDeckY,  5.80f);
            m_cannonBaseLocalPos[2] = StarboardCannonCarriages[0] != null ? StarboardCannonCarriages[0].localPosition : new Vector3(10.616f, NaglfarGalleonBuilder.MainDeckY, -5.80f);
            m_cannonBaseLocalPos[3] = StarboardCannonCarriages[1] != null ? StarboardCannonCarriages[1].localPosition : new Vector3(10.680f, NaglfarGalleonBuilder.MainDeckY,  5.80f);
            m_cannonBasesCaptured = true;
        }

        private static Transform[] FindTransforms(Transform root, string[] names)
        {
            List<Transform> list = new List<Transform>(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                Transform t = root.Find(names[i]);
                if (t != null) list.Add(t);
            }
            return list.ToArray();
        }

        private static Transform[] FindCannonMuzzles(Transform root, string prefix)
        {
            List<Transform> list = new List<Transform>(5);
            for (int i = 0; i < 5; i++)
            {
                Transform m = root.Find(prefix + i);
                if (m != null) list.Add(m);
            }
            return list.ToArray();
        }

        public bool IsInCombat()
        {
            return m_state == NaglfarShipState.ChaseAndBroadside || m_state == NaglfarShipState.ChainedBoarding;
        }

        public bool IsSinking()
        {
            return m_state == NaglfarShipState.VictorySinking;
        }

        public bool IsChained()
        {
            return m_state == NaglfarShipState.ChainedBoarding;
        }

        public bool IsCrewInitialized
        {
            get { return m_crewInitialized; }
        }

        public bool HasLivingPlayerWithin(float range)
        {
            return HasAnyLivingPlayerWithin(range);
        }

        private static bool IsCrewZdoidAlive(ZDOID id)
        {
            if (id.IsNone()) return false;
            GameObject loaded = FindLoadedInstance(id);
            if (loaded != null)
            {
                Character ch = loaded.GetComponent<Character>();
                return ch != null && !ch.IsDead() && ch.GetHealth() > 0f;
            }
            if (ZDOMan.instance != null)
            {
                ZDO z = ZDOMan.instance.GetZDO(id);
                return z != null && z.GetFloat(ZDOVars.s_health, 100f) > 0f;
            }
            return false;
        }

        private static bool HasAnyLoadedLivingInitialCrew(int epochId)
        {
            List<Character> chars = Character.GetAllCharacters();
            if (chars == null) return false;
            for (int i = 0; i < chars.Count; i++)
            {
                Character ch = chars[i];
                if (ch == null || ch.IsDead() || ch.GetHealth() <= 0f) continue;
                NaglfarCrewMember cm = ch.GetComponent<NaglfarCrewMember>();
                if (cm != null && !cm.IsStrictNaglfarDefender && !cm.IsPenaltyBarrelSpawn && (epochId <= 0 || cm.EpochId == epochId))
                {
                    return true;
                }
            }
            return false;
        }

        public bool HasAnyLivingInitialCrewAuthoritative()
        {
            for (int i = 0; i < m_crewZdoids.Count; i++)
            {
                if (IsCrewZdoidAlive(m_crewZdoids[i])) return true;
            }
            for (int i = 0; i < m_edgeBoarderZdoids.Count; i++)
            {
                if (IsCrewZdoidAlive(m_edgeBoarderZdoids[i])) return true;
            }
            for (int c = 0; c < 4; c++)
            {
                if (IsCrewZdoidAlive(m_cannoneerZdoids[c])) return true;
            }
            if (HasAnyLoadedLivingInitialCrew(m_epochId)) return true;
            return false;
        }

        public bool IsInitialCrewCleared()
        {
            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                return m_crewInitialized && !HasAnyLivingInitialCrewAuthoritative();
            }
            if (m_nview == null || !m_nview.IsValid()) return false;
            if (m_nview.GetZDO().GetInt(ZdoKeyInitialCrewAlive, 1) != 0) return false;
            return !HasAnyLoadedLivingInitialCrew(m_epochId);
        }

        public bool IsBossEngaged()
        {
            if (!m_bossZdoid.IsNone())
            {
                GameObject bgo = FindLoadedInstance(m_bossZdoid);
                if (bgo != null)
                {
                    AdmiralMorgrimBossController bc = bgo.GetComponent<AdmiralMorgrimBossController>();
                    if (bc != null) return bc.IsEngaged;
                }
            }
            List<Character> chars = Character.GetAllCharacters();
            if (chars != null)
            {
                for (int i = 0; i < chars.Count; i++)
                {
                    Character ch = chars[i];
                    if (ch == null) continue;
                    AdmiralMorgrimBossController bc = ch.GetComponent<AdmiralMorgrimBossController>();
                    if (bc != null) return bc.IsEngaged;
                }
            }
            return false;
        }

        private void TickInitialCrewAndBossWake(float dt)
        {
            m_crewAlivePollTimer -= dt;
            if (m_crewAlivePollTimer > 0f && m_lastSyncedCrewAlive >= 0) return;
            m_crewAlivePollTimer = 0.15f;

            bool anyAlive = HasAnyLivingInitialCrewAuthoritative();
            int flag = anyAlive ? 1 : 0;
            if (m_nview != null && m_nview.IsValid() && m_lastSyncedCrewAlive != flag)
            {
                m_lastSyncedCrewAlive = flag;
                m_nview.GetZDO().Set(ZdoKeyInitialCrewAlive, flag);
            }

            if (m_crewInitialized && !anyAlive && (HasPlayerOnboard() || IsInCombat() || HasAnyLivingPlayerWithin(105f)))
            {
                GameObject bossGo = FindLoadedInstance(m_bossZdoid);
                if (bossGo != null)
                {
                    AdmiralMorgrimBossController bossCtrl = bossGo.GetComponent<AdmiralMorgrimBossController>();
                    if (bossCtrl != null && !bossCtrl.IsEngaged)
                    {
                        bossCtrl.RequestEngageBoss(false);
                    }
                }
            }

            // Auto-complete the symmetrical Vale Master pair on existing saves/ships if only 1 was previously spawned
            if (!m_ensuredMarksmanPair && anyAlive && m_state != NaglfarShipState.VictorySinking && !IsBossEngaged() &&
                MarksmanAnchors != null && MarksmanAnchors.Length >= 2)
            {
                bool hasSlot0 = false;
                bool hasSlot1 = false;
                int marksCount = 0;
                List<Character> chars = Character.GetAllCharacters();
                if (chars != null)
                {
                    for (int i = 0; i < chars.Count; i++)
                    {
                        Character ch = chars[i];
                        if (ch == null || ch.IsDead() || ch.GetHealth() <= 0f) continue;
                        NaglfarCrewMember cm = ch.GetComponent<NaglfarCrewMember>();
                        if (cm != null && cm.Role == NaglfarCrewRole.Marksman && !cm.IsPenaltyBarrelSpawn &&
                            (m_epochId <= 0 || cm.EpochId == m_epochId))
                        {
                            marksCount++;
                            if (cm.SlotIndex == 0) hasSlot0 = true;
                            else if (cm.SlotIndex == 1) hasSlot1 = true;
                        }
                    }
                }
                if (marksCount > 0 && marksCount < 2)
                {
                    m_ensuredMarksmanPair = true;
                    int missingSlot = !hasSlot0 ? 0 : (!hasSlot1 ? 1 : -1);
                    if (missingSlot >= 0 && MarksmanAnchors[missingSlot] != null)
                    {
                        ZDOID mz = NaglfarCrewSystem.SpawnCrewMember(this, NaglfarCrewRole.Marksman, MarksmanAnchors[missingSlot].position, m_tier, m_epochId, missingSlot);
                        if (!mz.IsNone()) m_crewZdoids.Add(mz);
                    }
                }
                else if (marksCount >= 2)
                {
                    m_ensuredMarksmanPair = true;
                }
            }
        }

        public void ServerInitializeCrewAndBoss(int tier, int epochId)
        {
            m_tier = Mathf.Clamp(tier, 1, 5);
            m_epochId = epochId;
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.GetZDO().Set(NaglfarWorldDirector.ZdoKeyEpoch, m_epochId);
                m_nview.GetZDO().Set(NaglfarWorldDirector.ZdoKeyTier, m_tier);
                m_nview.GetZDO().Set(ZdoKeyState, (int)NaglfarShipState.Patrol);
                m_nview.GetZDO().Set(ZdoKeyBridgeSide, 0);
                m_nview.GetZDO().Set(ZdoKeyChainSide, 0);
                m_nview.GetZDO().Set(ZdoKeyChainProgress, 0f);
                m_nview.GetZDO().Set(ZdoKeySinkFrac, 0f);
                m_nview.GetZDO().Set(ZdoKeyCabinOpen, 0);
                m_nview.GetZDO().Set(ZdoKeyChestTouched, 0);
            }

            ServerCleanupCrewAndChains();
            ResetAllCandleBarrels(true);
            NaglfarTierStats stats = PiratesConfig.GetTierStats(m_tier);

            // Spawn Admiral Morgrim on Quarterdeck center
            if (BossAnchors != null && BossAnchors.Length > 0)
            {
                m_bossZdoid = AdmiralMorgrimBossController.SpawnOnShip(this, BossAnchors[0].position, m_tier, m_epochId);
            }

            // Spawn Boatswain at Quarterdeck stairs
            if (BoatswainAnchor != null && stats.BoatswainCount > 0)
            {
                ZDOID bz = NaglfarCrewSystem.SpawnCrewMember(this, NaglfarCrewRole.Boatswain, BoatswainAnchor.position, m_tier, m_epochId, 0);
                if (!bz.IsNone()) m_crewZdoids.Add(bz);
            }

            if (!NaglfarCrewSystem.OnlyZakenAndBoatswainMode)
            {
                // Spawn Raiders
                for (int i = 0; i < stats.RaiderCount; i++)
                {
                    Vector3 pos = (RaiderAnchors != null && RaiderAnchors.Length > 0)
                        ? RaiderAnchors[i % RaiderAnchors.Length].position
                        : transform.position + Vector3.up * 2f;
                    ZDOID rz = NaglfarCrewSystem.SpawnCrewMember(this, NaglfarCrewRole.Raider, pos, m_tier, m_epochId, i);
                    if (!rz.IsNone()) m_crewZdoids.Add(rz);
                }

                // Spawn Marksmen
                for (int i = 0; i < stats.MarksmanCount; i++)
                {
                    Vector3 pos = (MarksmanAnchors != null && MarksmanAnchors.Length > 0)
                        ? MarksmanAnchors[i % MarksmanAnchors.Length].position
                        : transform.position + Vector3.up * 2f;
                    ZDOID mz = NaglfarCrewSystem.SpawnCrewMember(this, NaglfarCrewRole.Marksman, pos, m_tier, m_epochId, i);
                    if (!mz.IsNone()) m_crewZdoids.Add(mz);
                }

                // Spawn 2 Port + 2 Starboard dedicated waiting Edge Boarders facing out to sea
                ServerRespawnEdgeBoarders();

                // Spawn all 4 torch-bearing Cannoneers at the 4 broadside guns (slots 0..1 Port, 2..3 Starboard)
                ServerRespawnAllCannoneers();
            }

            m_crewInitialized = true;
            int initAlive = HasAnyLivingInitialCrewAuthoritative() ? 1 : 0;
            m_lastSyncedCrewAlive = initAlive;
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.GetZDO().Set(ZdoKeyInitialCrewAlive, initAlive);
            }
        }

        private void ServerRespawnAllCannoneers()
        {
            EnsureHierarchyReferences();
            for (int c = 0; c < 4; c++)
            {
                DestroyZdoidObject(m_cannoneerZdoids[c]);
                m_cannoneerZdoids[c] = ZDOID.None;
                m_cannoneerRespawnTimers[c] = 0f;
                if (NaglfarCrewSystem.OnlyZakenAndBoatswainMode) continue;
                if (c == 1 || c == 3) continue;
                Vector3 pos = GetCannoneerStationWorldPos(c);
                m_cannoneerZdoids[c] = NaglfarCrewSystem.SpawnCannoneer(this, c, pos, m_tier, m_epochId);
            }
        }

        private void TickCannoneerRespawns(float dt)
        {
            if (NaglfarCrewSystem.OnlyZakenAndBoatswainMode) return;
            if ((HasPlayerOnboard() || IsChained()) && !IsBossEngaged()) return;
            for (int c = 0; c < 4; c++)
            {
                if (c == 1 || c == 3) continue;
                bool alive = false;
                ZDOID id = m_cannoneerZdoids[c];
                if (!id.IsNone())
                {
                    GameObject loaded = FindLoadedInstance(id);
                    if (loaded != null)
                    {
                        Character ch = loaded.GetComponent<Character>();
                        alive = (ch != null && !ch.IsDead());
                    }
                    else if (ZDOMan.instance != null && ZDOMan.instance.GetZDO(id) != null)
                    {
                        alive = true;
                    }
                }

                if (alive)
                {
                    m_cannoneerRespawnTimers[c] = 0f;
                    continue;
                }

                // Gun c is silenced for 38s while its Cannoneer is dead!
                m_cannoneerZdoids[c] = ZDOID.None;
                m_cannoneerRespawnTimers[c] += dt;
                if (m_cannoneerRespawnTimers[c] >= CannoneerRespawnDelaySeconds)
                {
                    m_cannoneerRespawnTimers[c] = 0f;
                    Vector3 pos = GetCannoneerStationWorldPos(c);
                    m_cannoneerZdoids[c] = NaglfarCrewSystem.SpawnCannoneer(this, c, pos, m_tier, m_epochId);
                }
            }
        }

        public static int GetCannonSlotIndex(int sideSign, int gunIndex01)
        {
            int g = Mathf.Clamp(gunIndex01, 0, 1);
            return (sideSign < 0) ? g : (2 + g);
        }

        public Transform GetCannonTouchholeTransform(int sideSign, int gunIndex01)
        {
            EnsureHierarchyReferences();
            Transform[] arr = (sideSign < 0) ? PortCannonTouchholes : StarboardCannonTouchholes;
            if (arr != null && gunIndex01 >= 0 && gunIndex01 < arr.Length) return arr[gunIndex01];
            return null;
        }

        public bool IsCannonMannedAndReady(int sideSign, int gunIndex01, out NaglfarCrewMember cannoneer)
        {
            cannoneer = null;
            if (NaglfarCrewSystem.OnlyZakenAndBoatswainMode)
            {
                return !HasPlayerOnboard();
            }
            int slot = (sideSign < 0) ? 0 : 2;
            ZDOID id = m_cannoneerZdoids[slot];
            if (id.IsNone()) return false;

            GameObject go = FindLoadedInstance(id);
            if (go == null) return false;
            Character ch = go.GetComponent<Character>();
            if (ch == null || ch.IsDead()) return false;
            SalazarWaterRunner sr = go.GetComponent<SalazarWaterRunner>();
            if (sr != null && (sr.IsOnOpenWater || sr.IsLeapingOrPending)) return false;
            if (!IsPointInsideOnboardVolume(go.transform.position)) return false;

            cannoneer = go.GetComponent<NaglfarCrewMember>();
            return cannoneer != null;
        }

        public void TriggerCannonRecoil(int sideSign, int gunIndex01)
        {
            EnsureHierarchyReferences();
            int slot = GetCannonSlotIndex(sideSign, gunIndex01);
            m_cannonRecoilTimers[slot] = 0.0001f;
        }

        private void UpdateCannonCarriageRecoils(float dt)
        {
            if (!m_cannonBasesCaptured) CaptureCannonCarriageBasePoses();
            if (!m_cannonBasesCaptured) return;

            for (int slot = 0; slot < 4; slot++)
            {
                float t = m_cannonRecoilTimers[slot];
                if (t <= 0f) continue;

                t += dt;
                Transform rig = (slot < 2)
                    ? ((PortCannonCarriages != null && slot < PortCannonCarriages.Length) ? PortCannonCarriages[slot] : null)
                    : ((StarboardCannonCarriages != null && (slot - 2) < StarboardCannonCarriages.Length) ? StarboardCannonCarriages[slot - 2] : null);
                if (rig == null)
                {
                    m_cannonRecoilTimers[slot] = 0f;
                    continue;
                }

                float sideSign = (slot < 2) ? -1f : 1f;
                float baseYaw = (slot < 2) ? 180f : 0f;

                if (t >= CannonRecoilAnimDuration)
                {
                    m_cannonRecoilTimers[slot] = 0f;
                    rig.localPosition = m_cannonBaseLocalPos[slot];
                    rig.localEulerAngles = new Vector3(0f, baseYaw, 0f);
                    continue;
                }

                m_cannonRecoilTimers[slot] = t;

                // 0..0.11s: sharp violent black-powder kickback (0.68m inboard), 0.11..0.30s: breeching hold, 0.30..1.85s: heavy wheel roll-out!
                float kickFrac;
                float hopDeg = 0f;
                if (t < 0.11f)
                {
                    float u = t / 0.11f;
                    kickFrac = 1f - (1f - u) * (1f - u);
                    hopDeg = Mathf.Sin(u * Mathf.PI) * 2.6f;
                }
                else if (t < 0.30f)
                {
                    kickFrac = 1f;
                }
                else
                {
                    float u = Mathf.Clamp01((t - 0.30f) / (CannonRecoilAnimDuration - 0.30f));
                    float smooth = u * u * (3f - 2f * u);
                    kickFrac = 1f - smooth;
                }

                Vector3 basePos = m_cannonBaseLocalPos[slot];
                // Inboard recoil shifts -sideSign along ship local X
                rig.localPosition = new Vector3(basePos.x - sideSign * (0.68f * kickFrac), basePos.y, basePos.z);
                rig.localEulerAngles = new Vector3(0f, baseYaw, hopDeg);
            }
        }

        private void ServerRespawnEdgeBoarders()
        {
            EnsureHierarchyReferences();
            for (int i = 0; i < m_edgeBoarderZdoids.Count; i++)
            {
                DestroyZdoidObject(m_edgeBoarderZdoids[i]);
            }
            m_edgeBoarderZdoids.Clear();

            if (NaglfarCrewSystem.OnlyZakenAndBoatswainMode) return;

            for (int i = 0; i < 1; i++)
            {
                Vector3 portPos = GetEdgeBoarderStationWorldPos(-1, i);
                ZDOID pz = NaglfarCrewSystem.SpawnEdgeBoarder(this, -1, portPos, m_tier, m_epochId, i);
                if (!pz.IsNone()) m_edgeBoarderZdoids.Add(pz);

                Vector3 stbdPos = GetEdgeBoarderStationWorldPos(1, i);
                ZDOID sz = NaglfarCrewSystem.SpawnEdgeBoarder(this, 1, stbdPos, m_tier, m_epochId, i);
                if (!sz.IsNone()) m_edgeBoarderZdoids.Add(sz);
            }
        }

        public void ApplyTierUpgrade(int newTier)
        {
            m_tier = Mathf.Clamp(newTier, 1, 5);
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.GetZDO().Set(NaglfarWorldDirector.ZdoKeyTier, m_tier);
            }

            GameObject bossGo = FindLoadedInstance(m_bossZdoid);
            if (bossGo != null)
            {
                AdmiralMorgrimBossController boss = bossGo.GetComponent<AdmiralMorgrimBossController>();
                if (boss != null) boss.ApplyTierScaling(m_tier, true);
            }

            for (int i = 0; i < m_crewZdoids.Count; i++)
            {
                GameObject cgo = FindLoadedInstance(m_crewZdoids[i]);
                if (cgo != null)
                {
                    NaglfarCrewMember cm = cgo.GetComponent<NaglfarCrewMember>();
                    if (cm != null) cm.ApplyTierScaling(m_tier, true);
                }
            }

            for (int i = 0; i < m_edgeBoarderZdoids.Count; i++)
            {
                GameObject ego = FindLoadedInstance(m_edgeBoarderZdoids[i]);
                if (ego != null)
                {
                    NaglfarCrewMember ecm = ego.GetComponent<NaglfarCrewMember>();
                    if (ecm != null) ecm.ApplyTierScaling(m_tier, true);
                }
            }

            for (int c = 0; c < 4; c++)
            {
                GameObject kgo = FindLoadedInstance(m_cannoneerZdoids[c]);
                if (kgo != null)
                {
                    NaglfarCrewMember kcm = kgo.GetComponent<NaglfarCrewMember>();
                    if (kcm != null) kcm.ApplyTierScaling(m_tier, true);
                }
            }
        }

        public void ServerCleanupCrewAndChains()
        {
            DestroyZdoidObject(m_bossZdoid);
            m_bossZdoid = ZDOID.None;

            for (int i = 0; i < m_crewZdoids.Count; i++) DestroyZdoidObject(m_crewZdoids[i]);
            m_crewZdoids.Clear();

            for (int i = 0; i < m_edgeBoarderZdoids.Count; i++) DestroyZdoidObject(m_edgeBoarderZdoids[i]);
            m_edgeBoarderZdoids.Clear();

            for (int c = 0; c < 4; c++)
            {
                DestroyZdoidObject(m_cannoneerZdoids[c]);
                m_cannoneerZdoids[c] = ZDOID.None;
                m_cannoneerRespawnTimers[c] = 0f;
            }
            ClearPenaltyBoatswains();

            ClearChainAnchors();
            m_crewInitialized = false;
            m_ensuredMarksmanPair = false;
            m_lastSyncedCrewAlive = -1;
        }

        public bool IsFortressLocked()
        {
            return m_fortressLocked;
        }

        public bool IsSinkingPhysicsFrozen()
        {
            return m_sinkingPhysicsFrozen;
        }

        private static bool IsStructuralBarrierColliderName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            return n.StartsWith("Deck_", StringComparison.Ordinal) ||
                   n.StartsWith("Wall_", StringComparison.Ordinal) ||
                   n.StartsWith("Cabin_SideWall_", StringComparison.Ordinal) ||
                   n.StartsWith("QuarterGallery_", StringComparison.Ordinal) ||
                   n.StartsWith("StairQ_", StringComparison.Ordinal) ||
                   n.StartsWith("StairP_", StringComparison.Ordinal) ||
                   n.StartsWith("StairF_", StringComparison.Ordinal) ||
                   n.StartsWith("StairH_", StringComparison.Ordinal) ||
                   n.StartsWith("Bulwark_", StringComparison.Ordinal) ||
                   n.StartsWith("HullWall_", StringComparison.Ordinal) ||
                   n.StartsWith("Hold_", StringComparison.Ordinal) ||
                   n.StartsWith("Cabin_WingWall_", StringComparison.Ordinal) ||
                   n.StartsWith("Cabin_RearWall_", StringComparison.Ordinal) ||
                   string.Equals(n, "Cabin_StairSolidBase", StringComparison.Ordinal) ||
                   n.StartsWith("Bow_", StringComparison.Ordinal) ||
                   n.StartsWith("Hull_LowerKeel_", StringComparison.Ordinal) ||
                   n.StartsWith("NestFloor", StringComparison.Ordinal) ||
                   n.StartsWith("NestEntryBevel_", StringComparison.Ordinal) ||
                   n.StartsWith("Mast_", StringComparison.Ordinal) ||
                   n.StartsWith("MastUpper_", StringComparison.Ordinal) ||
                   n.StartsWith("Yard_", StringComparison.Ordinal) ||
                   string.Equals(n, "Rail_QPort", StringComparison.Ordinal) ||
                   string.Equals(n, "Rail_QStbd", StringComparison.Ordinal) ||
                   string.Equals(n, "Rail_PPort", StringComparison.Ordinal);
        }

        private void CacheOwnSolidColliders()
        {
            Collider[] all = GetComponentsInChildren<Collider>(true);
            List<Collider> solids = new List<Collider>(all.Length);
            List<Collider> ladders = new List<Collider>(4);
            List<Collider> barriers = new List<Collider>(64);
            for (int i = 0; i < all.Length; i++)
            {
                Collider c = all[i];
                if (c != null && !c.isTrigger)
                {
                    solids.Add(c);
                    if (c.GetComponent<Ladder>() != null)
                    {
                        ladders.Add(c);
                    }
                    if (IsStructuralBarrierColliderName(c.gameObject.name))
                    {
                        barriers.Add(c);
                    }
                }
            }
            m_mySolidColliders = solids.ToArray();
            m_myLadderColliders = ladders.ToArray();
            m_structuralBarrierColliders = barriers.ToArray();
        }

        public bool TryRaycastShipStructure(Vector3 fromWorld, Vector3 toWorld, out Vector3 hitPoint)
        {
            hitPoint = toWorld;
            if (m_structuralBarrierColliders == null || m_structuralBarrierColliders.Length == 0)
            {
                CacheOwnSolidColliders();
            }
            if (m_structuralBarrierColliders == null || m_structuralBarrierColliders.Length == 0)
            {
                return false;
            }

            Vector3 seg = toWorld - fromWorld;
            float dist = seg.magnitude;
            if (dist < 0.02f) return false;

            Vector3 dir = seg / dist;
            Ray rayFwd = new Ray(fromWorld, dir);
            Ray rayRev = new Ray(toWorld, -dir);
            float bestDist = dist;
            bool hitAny = false;

            for (int i = 0; i < m_structuralBarrierColliders.Length; i++)
            {
                Collider col = m_structuralBarrierColliders[i];
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;

                RaycastHit hit;
                if (col.Raycast(rayFwd, out hit, bestDist))
                {
                    bestDist = hit.distance;
                    hitPoint = hit.point;
                    hitAny = true;
                }
                else if (col.Raycast(rayRev, out hit, dist))
                {
                    float fwdDist = dist - hit.distance;
                    if (fwdDist >= 0f && fwdDist < bestDist)
                    {
                        bestDist = fwdDist;
                        hitPoint = hit.point;
                        hitAny = true;
                    }
                }
            }
            return hitAny;
        }

        public bool IsLineBlockedByShipStructure(Vector3 fromWorld, Vector3 toWorld)
        {
            Vector3 dummy;
            return TryRaycastShipStructure(fromWorld, toWorld, out dummy);
        }

        public void IgnoreCollisionsWithOtherShip(Ship otherShip)
        {
            if (otherShip == null || otherShip == m_ship) return;
            int otherId = otherShip.GetInstanceID();
            if (!m_ignoredOtherShipIds.Add(otherId)) return;

            if (m_mySolidColliders == null || m_mySolidColliders.Length == 0)
            {
                CacheOwnSolidColliders();
            }
            if (m_mySolidColliders == null) return;

            Collider[] otherCols = otherShip.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < otherCols.Length; i++)
            {
                Collider oc = otherCols[i];
                if (oc == null || oc.isTrigger) continue;
                for (int j = 0; j < m_mySolidColliders.Length; j++)
                {
                    Collider mc = m_mySolidColliders[j];
                    if (mc != null)
                    {
                        Physics.IgnoreCollision(mc, oc, true);
                    }
                }
            }
        }

        private void MaintainShipToShipCollisionImmunity(float dt)
        {
            m_immunityScanTimer -= dt;
            if (m_immunityScanTimer > 0f) return;
            m_immunityScanTimer = 0.60f;

            // Zero-allocation Ship.Instances + Character.GetAllCharacters() scan (replaces 75m OverlapSphere + 128x GetComponentInParent!)
            List<IMonoUpdater> ships = Ship.Instances;
            if (ships != null)
            {
                for (int i = 0; i < ships.Count; i++)
                {
                    Ship sh = ships[i] as Ship;
                    if (sh != null && sh != m_ship)
                    {
                        IgnoreCollisionsWithOtherShip(sh);
                    }
                }
            }

            if (m_myLadderColliders != null && m_myLadderColliders.Length > 0)
            {
                List<Character> chars = Character.GetAllCharacters();
                if (chars != null)
                {
                    for (int i = 0; i < chars.Count; i++)
                    {
                        Character ch = chars[i];
                        if (ch == null) continue;
                        if ((ch.transform.position - transform.position).sqrMagnitude > 16900f) continue;
                        if (m_ignoredLadderCharIds.Add(ch.GetInstanceID()))
                        {
                            Collider[] charCols = ch.GetComponentsInChildren<Collider>(true);
                            for (int ci = 0; ci < charCols.Length; ci++)
                            {
                                Collider cc = charCols[ci];
                                if (cc == null || cc.isTrigger) continue;
                                for (int li = 0; li < m_myLadderColliders.Length; li++)
                                {
                                    if (m_myLadderColliders[li] != null)
                                    {
                                        Physics.IgnoreCollision(m_myLadderColliders[li], cc, true);
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        private void EnforceStrictUprightRotation()
        {
            if (m_sinkingPhysicsFrozen) return;
            float yaw = (m_body != null) ? m_body.rotation.eulerAngles.y : transform.eulerAngles.y;
            Quaternion upright = Quaternion.Euler(0f, yaw, 0f);

            if (m_body != null && !m_body.isKinematic)
            {
                Vector3 av = m_body.angularVelocity;
                if (av.x != 0f || av.z != 0f)
                {
                    av.x = 0f;
                    av.z = 0f;
                    m_body.angularVelocity = av;
                }

                Vector3 be = m_body.rotation.eulerAngles;
                if (Mathf.Abs(Mathf.DeltaAngle(be.x, 0f)) > 0.01f || Mathf.Abs(Mathf.DeltaAngle(be.z, 0f)) > 0.01f)
                {
                    m_body.rotation = upright;
                    transform.rotation = upright;
                    // Re-seat PhysX D6 freeze-rotation reference frame at exact 0 pitch / 0 roll for current yaw!
                    m_body.constraints = RigidbodyConstraints.None;
                    m_body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                }
            }
            else
            {
                Vector3 te = transform.eulerAngles;
                if (Mathf.Abs(Mathf.DeltaAngle(te.x, 0f)) > 0.01f || Mathf.Abs(Mathf.DeltaAngle(te.z, 0f)) > 0.01f)
                {
                    transform.rotation = upright;
                }
            }
        }

        private void LockAsFloatingFortress()
        {
            EnforceStrictUprightRotation();
            if (m_fortressLocked) return;
            m_fortressLocked = true;
            m_fortressAnchorPos = transform.position;
            m_fortressAnchorYaw = transform.eulerAngles.y;
            // Stay a DYNAMIC Rigidbody (isKinematic == false!) so Naglfar floats naturally on Valheim's ocean waves
            // and Unity NEVER logs "Setting linear/angular velocity of a kinematic body is not supported"!
        }

        private void UnlockFloatingFortress()
        {
            m_fortressLocked = false;
        }

        /// <summary>
        /// Runs right AFTER vanilla Ship.CustomFixedUpdate on Naglfar:
        /// - Preserves real vertical ocean-wave buoyancy (vel.y) so Naglfar visibly rises & falls with passing swells!
        /// - Keeps physics pitch/roll locked at 0 deg (FreezeRotationX | FreezeRotationZ) so upper decks & Crow's Nests NEVER suffer lever-arm whip when jumping!
        /// - When anchored in ChainedBoarding / post-victory loot grace, holds horizontal (X, Z) & Yaw steady on the anchor point!
        /// </summary>
        public void OnPostShipCustomFixedUpdate(float dt)
        {
            if (m_body == null || m_body.isKinematic || m_sinkingPhysicsFrozen) return;
            if (m_nview == null || !m_nview.IsValid() || !m_nview.IsOwner()) return;

            m_body.centerOfMass = new Vector3(0f, -4.4f, 0f);
            if (m_body.constraints != (RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ))
            {
                m_body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            }

            // Always keep Naglfar 100% upright (0 deg pitch & 0 deg roll) in Patrol, Chase, Broadside, and ChainedBoarding!
            EnforceStrictUprightRotation();
            Vector3 eul = m_body.rotation.eulerAngles;

            if (m_fortressLocked)
            {
                Vector3 pos = m_body.position;
                float dx = m_fortressAnchorPos.x - pos.x;
                float dz = m_fortressAnchorPos.z - pos.z;
                Vector3 vel = m_body.velocity; // Keep vel.y untouched so Naglfar rises & falls smoothly on real ocean waves!
                vel.x = Mathf.Clamp(dx * 4.5f, -4.5f, 4.5f);
                vel.z = Mathf.Clamp(dz * 4.5f, -4.5f, 4.5f);
                m_body.velocity = vel;

                Vector3 av = m_body.angularVelocity;
                float yawErr = Mathf.DeltaAngle(eul.y, m_fortressAnchorYaw);
                av.x = 0f;
                av.z = 0f;
                av.y = Mathf.Clamp(yawErr * 0.085f, -0.65f, 0.65f);
                m_body.angularVelocity = av;
            }
        }

        public void ClearChainAnchors(bool keepDoorwayGateOpen = false)
        {
            for (int i = 0; i < m_chainAnchorZdoids.Count; i++) DestroyZdoidObject(m_chainAnchorZdoids[i]);
            m_chainAnchorZdoids.Clear();
            int gateSideToKeep = keepDoorwayGateOpen ? m_bridgeSide : 0;
            m_bridgeSide = gateSideToKeep;
            m_hookedShip = null;
            m_harpoonFlightT = 0f;
            m_boardingReelTimer = 0f;
            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                m_nview.GetZDO().Set(ZdoKeyBridgeSide, gateSideToKeep);
                m_nview.GetZDO().Set(ZdoKeyChainSide, 0);
                m_nview.GetZDO().Set(ZdoKeyChainProgress, 0f);
                m_nview.GetZDO().Set(ZdoKeyHookedBoat, ZDOID.None);
            }
        }

        public int CountDeadCrewSlots()
        {
            NaglfarTierStats stats = PiratesConfig.GetTierStats(m_tier);
            int targetTotal = NaglfarCrewSystem.OnlyZakenAndBoatswainMode
                ? stats.BoatswainCount
                : (stats.BoatswainCount + stats.RaiderCount + stats.MarksmanCount);
            int alive = 0;
            for (int i = m_crewZdoids.Count - 1; i >= 0; i--)
            {
                if (ZDOMan.instance != null && ZDOMan.instance.GetZDO(m_crewZdoids[i]) != null)
                {
                    alive++;
                }
                else
                {
                    m_crewZdoids.RemoveAt(i);
                }
            }
            return Mathf.Max(0, targetTotal - alive);
        }

        public void ServerResurrectCrew(int count)
        {
            NaglfarTierStats stats = PiratesConfig.GetTierStats(m_tier);
            int boatswains = 0;
            int raiders = 0;
            int marksmen = 0;
            for (int i = 0; i < m_crewZdoids.Count; i++)
            {
                ZDO z = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(m_crewZdoids[i]) : null;
                if (z == null) continue;
                int role = z.GetInt("pir_role", 0);
                if (role == (int)NaglfarCrewRole.Boatswain) boatswains++;
                else if (role == (int)NaglfarCrewRole.Raider) raiders++;
                else if (role == (int)NaglfarCrewRole.Marksman) marksmen++;
            }

            int spawned = 0;
            while (spawned < count && boatswains < stats.BoatswainCount)
            {
                Vector3 pos = (BoatswainAnchor != null)
                    ? BoatswainAnchor.position
                    : transform.position + Vector3.up * 2f;
                ZDOID id = NaglfarCrewSystem.SpawnCrewMember(this, NaglfarCrewRole.Boatswain, pos, m_tier, m_epochId, boatswains);
                if (!id.IsNone()) { m_crewZdoids.Add(id); boatswains++; spawned++; }
                else break;
            }
            if (NaglfarCrewSystem.OnlyZakenAndBoatswainMode) return;

            while (spawned < count && (raiders < stats.RaiderCount || marksmen < stats.MarksmanCount))
            {
                if (raiders < stats.RaiderCount)
                {
                    Vector3 pos = (RaiderAnchors != null && RaiderAnchors.Length > 0)
                        ? RaiderAnchors[raiders % RaiderAnchors.Length].position
                        : transform.position + Vector3.up * 2f;
                    ZDOID id = NaglfarCrewSystem.SpawnCrewMember(this, NaglfarCrewRole.Raider, pos, m_tier, m_epochId, raiders);
                    if (!id.IsNone()) { m_crewZdoids.Add(id); raiders++; spawned++; }
                    else break;
                }
                if (spawned >= count) break;
                if (marksmen < stats.MarksmanCount)
                {
                    bool hasSlot0 = false;
                    for (int zi = 0; zi < m_crewZdoids.Count; zi++)
                    {
                        ZDO zm = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(m_crewZdoids[zi]) : null;
                        if (zm != null && zm.GetInt("pir_role", 0) == (int)NaglfarCrewRole.Marksman && zm.GetInt("pir_slot", 0) == 0)
                        {
                            hasSlot0 = true;
                            break;
                        }
                    }
                    int missingSlot = !hasSlot0 ? 0 : 1;
                    Vector3 pos = (MarksmanAnchors != null && MarksmanAnchors.Length > 0)
                        ? MarksmanAnchors[missingSlot % MarksmanAnchors.Length].position
                        : transform.position + Vector3.up * 2f;
                    ZDOID id = NaglfarCrewSystem.SpawnCrewMember(this, NaglfarCrewRole.Marksman, pos, m_tier, m_epochId, missingSlot);
                    if (!id.IsNone()) { m_crewZdoids.Add(id); marksmen++; spawned++; }
                    else break;
                }
            }
        }

        public Vector3 GetCrewStationWorldPos(NaglfarCrewRole role, int slotIndex)
        {
            if (role == NaglfarCrewRole.Cannoneer) return GetCannoneerStationWorldPos(slotIndex);
            if (role == NaglfarCrewRole.Boatswain && BoatswainAnchor != null) return BoatswainAnchor.position;
            if (role == NaglfarCrewRole.Marksman && MarksmanAnchors != null && MarksmanAnchors.Length > 0)
                return MarksmanAnchors[slotIndex % MarksmanAnchors.Length].position;
            if (RaiderAnchors != null && RaiderAnchors.Length > 0)
                return RaiderAnchors[slotIndex % RaiderAnchors.Length].position;
            return transform.position + Vector3.up * ((NaglfarGalleonBuilder.MainDeckY + 0.1f) * NaglfarGalleonBuilder.ShipScale);
        }

        public Vector3 GetCannoneerStationWorldPos(int cannonSlot03)
        {
            EnsureHierarchyReferences();
            int c = Mathf.Clamp(cannonSlot03, 0, 3);
            if (CannoneerAnchors != null && c < CannoneerAnchors.Length && CannoneerAnchors[c] != null)
            {
                return CannoneerAnchors[c].position;
            }
            float lx = (c < 2) ? ((c == 0) ? -8.55f : -8.60f) : ((c == 2) ? 8.55f : 8.60f);
            float lz = ((c & 1) == 0) ? -5.80f : 5.80f;
            return DesignLocalToWorld(new Vector3(lx, NaglfarGalleonBuilder.MainDeckY + 0.10f, lz));
        }

        public Vector3 GetCannoneerLookWorldDir(int cannonSlot03, Vector3 fromWorldPos)
        {
            int c = Mathf.Clamp(cannonSlot03, 0, 3);
            int sideSign = (c < 2) ? -1 : 1;
            int gunIdx = (c & 1);
            Transform touch = GetCannonTouchholeTransform(sideSign, gunIdx);
            if (touch != null)
            {
                Vector3 d = touch.position - fromWorldPos;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) return d.normalized;
            }
            Vector3 sea = transform.right * (float)sideSign;
            sea.y = 0f;
            return sea.sqrMagnitude > 0.01f ? sea.normalized : transform.forward;
        }

        public Vector3 GetEdgeBoarderStationWorldPos(int boarderSide, int slotIndex)
        {
            Transform[] arr = (boarderSide < 0) ? PortEdgeBoarderAnchors : StarboardEdgeBoarderAnchors;
            if (arr != null && arr.Length > 0)
            {
                Transform t = arr[Mathf.Abs(slotIndex) % arr.Length];
                if (t != null) return t.position;
            }
            float lx = (boarderSide < 0 ? -10.10f : 10.10f);
            float lz = (slotIndex == 0) ? 0.0f : 1.85f;
            return DesignLocalToWorld(new Vector3(lx, NaglfarGalleonBuilder.MainDeckY + 0.10f, lz));
        }

        public Vector3 GetBossAnchorWorldPos(int index)
        {
            if (BossAnchors != null && BossAnchors.Length > 0)
            {
                return BossAnchors[Mathf.Abs(index) % BossAnchors.Length].position;
            }
            return transform.position + Vector3.up * ((NaglfarGalleonBuilder.QuarterDeckY + 0.1f) * NaglfarGalleonBuilder.ShipScale);
        }

        public void OnAdmiralDefeated(Vector3 deathPos)
        {
            if (m_state == NaglfarShipState.VictorySinking) return;
            SetState(NaglfarShipState.VictorySinking);
            m_sinkingTimer = 0f;
            m_abandonedVictoryTimer = 0f;
            m_lastSinkCountdownNotice = 999;

            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                m_nview.GetZDO().Set(ZdoKeyCabinOpen, 1);
                m_nview.GetZDO().Set(ZdoKeyChestTouched, 0);
            }

            // Shatter the cursed grappling chains & free the player's ship helm, keeping the midships railing gate open to hop back aboard!
            ClearChainAnchors(true);
            LockAsFloatingFortress();

            // Disintegrate remaining undead crew, cannoneers & any surviving boat boarders
            for (int i = 0; i < m_crewZdoids.Count; i++) DestroyZdoidObject(m_crewZdoids[i]);
            m_crewZdoids.Clear();
            for (int i = 0; i < m_edgeBoarderZdoids.Count; i++) DestroyZdoidObject(m_edgeBoarderZdoids[i]);
            m_edgeBoarderZdoids.Clear();
            for (int c = 0; c < 4; c++)
            {
                DestroyZdoidObject(m_cannoneerZdoids[c]);
                m_cannoneerZdoids[c] = ZDOID.None;
                m_cannoneerRespawnTimers[c] = 0f;
            }
            ClearPenaltyBoatswains();

            // Unlock Admiral's Cabin & populate the bolted Captain's Chest inside!
            EnsureHierarchyReferences();
            if (CabinChestContainer != null)
            {
                PirateLootRegistry.PopulateCaptainChestInventory(CabinChestContainer, m_tier);
                m_cabinChestHadItems = true;
            }
            else
            {
                Vector3 chestPos = transform.position + transform.forward * 2.5f + transform.right * 1.0f;
                PirateLootRegistry.SpawnFloatingCaptainChest(chestPos, m_tier);
            }
            NaglfarAtmosphereAndAudio.PlayNearbyChainClang(transform.position);

            // Notify World Director (starts 2-hour respawn timer + victory broadcast)
            NaglfarWorldDirector.OnAdmiralDefeated(deathPos, m_tier);
        }

        private void RPC_OnChestTouched(long sender)
        {
            if (m_nview == null || !m_nview.IsValid() || !m_nview.IsOwner()) return;
            NotifyCabinChestTouched();
        }

        public void RequestCrumbleCabinChestIfEmpty()
        {
            if (m_nview == null || !m_nview.IsValid()) return;
            if (!m_nview.IsOwner())
            {
                m_nview.InvokeRPC(RpcReqCabinChestCrumble);
                return;
            }
            TryCrumbleCabinChestOnOwner();
        }

        private void RPC_OnReqCabinChestCrumble(long sender)
        {
            if (m_nview == null || !m_nview.IsValid() || !m_nview.IsOwner()) return;
            TryCrumbleCabinChestOnOwner();
        }

        private void TryCrumbleCabinChestOnOwner()
        {
            ZDO zdo = m_nview != null && m_nview.IsValid() ? m_nview.GetZDO() : null;
            if (zdo == null) return;
            if (zdo.GetInt(ZdoKeyCabinOpen, 0) == 0) return;
            if (zdo.GetInt(ZdoKeyCabinChestCrumbled, 0) != 0) return;

            EnsureHierarchyReferences();
            if (CabinChestContainer == null) return;
            try
            {
                System.Reflection.MethodInfo loadMethod = HarmonyLib.AccessTools.Method(typeof(Container), "Load");
                if (loadMethod != null) loadMethod.Invoke(CabinChestContainer, null);
            }
            catch { }

            Inventory inv = CabinChestContainer.GetInventory();
            if (inv == null || inv.NrOfItems() > 0) return;

            zdo.Set(ZdoKeyCabinChestCrumbled, 1);
            m_nview.InvokeRPC(ZNetView.Everybody, RpcCabinChestCrumble);
        }

        private void RPC_OnCabinChestCrumble(long sender)
        {
            EnsureHierarchyReferences();
            if (CabinChestContainer != null && CabinChestContainer.gameObject.activeSelf)
            {
                PirateLootRegistry.SpawnChestCrumbleEffect(CabinChestContainer.transform.position, CabinChestContainer.transform.rotation);
                CabinChestContainer.gameObject.SetActive(false);
            }
        }

        public void NotifyCabinChestTouched()
        {
            if (m_nview == null || !m_nview.IsValid()) return;
            if (!m_nview.IsOwner())
            {
                m_nview.InvokeRPC(RpcChestTouched);
                return;
            }
            if (m_state != NaglfarShipState.VictorySinking) return;
            if (m_nview.GetZDO().GetInt(ZdoKeyChestTouched, 0) != 0) return;

            m_nview.GetZDO().Set(ZdoKeyChestTouched, 1);
            m_sinkingTimer = 0f;
            float grace = PiratesConfig.SinkingGraceSeconds != null ? PiratesConfig.SinkingGraceSeconds.Value : 60f;
            int startSec = Mathf.RoundToInt(grace);
            m_lastSinkCountdownNotice = startSec;
            BroadcastNearbyNotice(NoticeKind.SinkingCountdown, startSec);
            NaglfarAtmosphereAndAudio.PlayNearbyChainClang(transform.position);
            PiratesModule.LogInfo("Bolted Zaken's Chest touched — starting " + startSec + "s Zaken's Ship sinking countdown!");
        }

        public void OnChainAnchorDestroyed(ZDOID anchorId)
        {
            if (m_state != NaglfarShipState.ChainedBoarding) return;
            m_chainAnchorZdoids.Remove(anchorId);

            int aliveAnchors = 0;
            for (int i = m_chainAnchorZdoids.Count - 1; i >= 0; i--)
            {
                if (ZDOMan.instance != null && ZDOMan.instance.GetZDO(m_chainAnchorZdoids[i]) != null) aliveAnchors++;
                else m_chainAnchorZdoids.RemoveAt(i);
            }

            if (aliveAnchors <= 0)
            {
                ClearChainAnchors();
                m_chainCooldown = 25.0f;
                SetState(NaglfarShipState.ChaseAndBroadside);
                BroadcastNearbyNotice(NaglfarShipController.NoticeKind.ChainsBroken, 0);
            }
        }

        public enum NoticeKind { Chained = 1, ChainsBroken = 2, SinkingCountdown = 3, SinkingNow = 4 }

        private void BroadcastNearbyNotice(NoticeKind kind, int value)
        {
            string msg = "";
            switch (kind)
            {
                case NoticeKind.Chained: msg = PiratesLocalization.Loc("$pir_msg_chained"); break;
                case NoticeKind.ChainsBroken: msg = PiratesLocalization.Loc("$pir_msg_chains_broken"); break;
                case NoticeKind.SinkingCountdown: msg = PiratesLocalization.LocFmt("$pir_msg_sinking_countdown", value); break;
                case NoticeKind.SinkingNow: msg = PiratesLocalization.Loc("$pir_msg_sinking_now"); break;
            }
            if (string.IsNullOrEmpty(msg)) return;
            List<Player> players = Player.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p != null && Vector3.Distance(p.transform.position, transform.position) <= 240f)
                {
                    p.Message(MessageHud.MessageType.Center, msg);
                }
            }
        }

        private void SetState(NaglfarShipState newState)
        {
            m_state = newState;
            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner())
            {
                m_nview.GetZDO().Set(ZdoKeyState, (int)newState);
            }
        }

        private void Update()
        {
            // Apply ZDO-replicated bridge/gate visibility, cabin doors, and sinking visual offset on ALL clients
            if (m_nview != null && m_nview.IsValid())
            {
                int side = m_nview.GetZDO().GetInt(ZdoKeyBridgeSide, 0);
                UpdateBridgeVisuals(side);

                bool cabinOpen = m_nview.GetZDO().GetInt(ZdoKeyCabinOpen, 0) != 0;
                UpdateCabinDoorVisuals(cabinOpen);

                float targetSinkT = m_nview.GetZDO().GetFloat(ZdoKeySinkFrac, 0f);
                if (m_visualReady && VisualRoot != null)
                {
                    if (targetSinkT > 0.001f)
                    {
                        FreezePhysicsForSmoothSinking();

                        // Frame-rate independent smooth advance so 120-144 FPS rendering NEVER stutters on 10-50 Hz ZDO ticks!
                        if (m_displaySinkT < targetSinkT)
                        {
                            float catchupRate = (1.0f / 13.8f) + Mathf.Max(0f, targetSinkT - m_displaySinkT) * 2.2f;
                            m_displaySinkT = Mathf.MoveTowards(m_displaySinkT, targetSinkT, Time.deltaTime * catchupRate);
                        }
                        else
                        {
                            m_displaySinkT = targetSinkT;
                        }

                        float s = Mathf.Clamp01(m_displaySinkT);
                        float ease = s * s * (2.2f - 1.2f * s);
                        VisualRoot.localPosition = new Vector3(0f, m_baseVisualY - ease * 50.0f, 0f);
                        VisualRoot.localEulerAngles = new Vector3(ease * 20.0f, 0f, ease * 14.0f);
                        m_visualSinkOffsetApplied = true;
                    }
                    else if (m_visualSinkOffsetApplied)
                    {
                        // Only touch VisualRoot once if resetting — NEVER dirty compound collider transforms every Update() frame!
                        m_displaySinkT = 0f;
                        VisualRoot.localPosition = new Vector3(0f, m_baseVisualY, 0f);
                        VisualRoot.localEulerAngles = Vector3.zero;
                        m_visualSinkOffsetApplied = false;
                    }
                }

                // Update built-in rail winches & 3D forged-iron harpoon chains toward hooked player boat on all clients
                int chainSide = m_nview.GetZDO().GetInt(ZdoKeyChainSide, 0);
                float chainProg = m_nview.GetZDO().GetFloat(ZdoKeyChainProgress, 1f);
                ZDOID hookedId = m_nview.GetZDO().GetZDOID(ZdoKeyHookedBoat);
                UpdateRailChainWinchVisuals(chainSide);
                NaglfarBoardingChains.UpdateClientChainVisuals(this, chainSide, hookedId, chainProg);
            }
            UpdateCandleBarrelVisuals();
            UpdateCannonCarriageRecoils(Time.deltaTime);
        }

        private void UpdateRailChainWinchVisuals(int chainSide)
        {
            SetWinchArrayActive(PortChainAnchorPts, chainSide < 0);
            SetWinchArrayActive(StarboardChainAnchorPts, chainSide > 0);
        }

        private static void SetWinchArrayActive(Transform[] pts, bool active)
        {
            if (pts == null) return;
            for (int i = 0; i < pts.Length; i++)
            {
                if (pts[i] == null) continue;
                Transform w = pts[i].Find("WinchVisual");
                if (w != null && w.gameObject.activeSelf != active)
                {
                    w.gameObject.SetActive(active);
                }
            }
        }

        private void FreezePhysicsForSmoothSinking()
        {
            if (m_sinkingPhysicsFrozen) return;
            m_sinkingPhysicsFrozen = true;

            // Stop ZSyncTransform velocity sync & vanilla Ship water-buoyancy impulses before switching kinematic for final 14s descent!
            ZSyncTransform zst = GetComponent<ZSyncTransform>();
            if (zst != null)
            {
                zst.m_syncBodyVelocity = false;
                zst.enabled = false;
            }
            if (m_ship != null)
            {
                m_ship.enabled = false;
                if (m_ship.m_floatCollider != null) m_ship.m_floatCollider.enabled = false;
            }
            if (m_body != null)
            {
                if (!m_body.isKinematic)
                {
                    m_body.velocity = Vector3.zero;
                    m_body.angularVelocity = Vector3.zero;
                    m_body.isKinematic = true;
                }
            }

            // Disable deep underwater keel colliders immediately so nothing ever touches seabed rocks or player hulls
            if (VisualRoot != null)
            {
                Transform colRoot = VisualRoot.Find("PhysicsColliders");
                if (colRoot != null)
                {
                    Transform kMain = colRoot.Find("Hull_LowerKeel_Main");
                    if (kMain != null) kMain.gameObject.SetActive(false);
                    Transform kAft = colRoot.Find("Hull_LowerKeel_AftPort");
                    if (kAft != null) kAft.gameObject.SetActive(false);
                }
            }
        }

        private void UpdateBridgeVisuals(int side)
        {
            bool portOpen = (side < 0);
            bool stbdOpen = (side > 0);
            if (PortBridge != null && PortBridge.activeSelf != portOpen) PortBridge.SetActive(portOpen);
            if (PortGate != null && PortGate.activeSelf == portOpen) PortGate.SetActive(!portOpen);
            if (StarboardBridge != null && StarboardBridge.activeSelf != stbdOpen) StarboardBridge.SetActive(stbdOpen);
            if (StarboardGate != null && StarboardGate.activeSelf == stbdOpen) StarboardGate.SetActive(!stbdOpen);
        }

        private void UpdateCabinDoorVisuals(bool chestUnlocked)
        {
            // Cabin doors stand permanently burst-open & askew; initialize pose once so child transforms aren't dirtied every Update() frame!
            if (!m_cabinDoorsInitialized)
            {
                if (CabinDoorLeft != null) CabinDoorLeft.localEulerAngles = new Vector3(0f, -96f, 0f);
                if (CabinDoorRight != null) CabinDoorRight.localEulerAngles = new Vector3(4.5f, 180f + 82f, -5.0f);
                if (m_doorLeftCol != null && m_doorLeftCol.enabled) m_doorLeftCol.enabled = false;
                if (m_doorRightCol != null && m_doorRightCol.enabled) m_doorRightCol.enabled = false;
                if (CabinDoorLeft != null || CabinDoorRight != null) m_cabinDoorsInitialized = true;
            }
            if (ChestCurseSeal != null && ChestCurseSeal.activeSelf == chestUnlocked)
            {
                ChestCurseSeal.SetActive(!chestUnlocked);
            }
            bool crumbled = (m_nview != null && m_nview.IsValid() && m_nview.GetZDO().GetInt(ZdoKeyCabinChestCrumbled, 0) != 0);
            if (CabinChestContainer != null && CabinChestContainer.gameObject.activeSelf == crumbled)
            {
                CabinChestContainer.gameObject.SetActive(!crumbled);
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;

            // Runs on ALL machines (server & clients):
            // 0. Guarantee Naglfar never tilts in pitch or roll under wave or crew forces
            // 1. Keep Naglfar 100% physically immune to collisions with any player boat / mast
            // 2. Detach any player holding the rudder of a harpooned boat
            EnforceStrictUprightRotation();
            MaintainShipToShipCollisionImmunity(dt);
            NaglfarBoardingChains.CheckLocalRudderDetach(this);

            if (m_nview == null || !m_nview.IsValid()) return;
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;

            // Server stale/duplicate purge MUST run even on distant unowned ZDOs (m_distant=true, 3..5 zones away where IsOwner()==false!)
            // claiming ZDO ownership first so ZDOMan permanently deletes the ZDO instead of re-instantiating 50+ galleons every frame!
            if (NaglfarWorldDirector.ActiveShip != null && NaglfarWorldDirector.ActiveShip != this)
            {
                ServerCleanupCrewAndChains();
                ForceDestroyNetworkObject(gameObject);
                return;
            }

            m_staleCheckTimer -= dt;
            if (m_staleCheckTimer <= 0f)
            {
                m_staleCheckTimer = 5f;
                if (!NaglfarWorldDirector.IsEpochCurrent(m_epochId))
                {
                    ServerCleanupCrewAndChains();
                    ForceDestroyNetworkObject(gameObject);
                    return;
                }
            }

            if (!m_nview.IsOwner())
            {
                m_nview.ClaimOwnership();
                if (!m_nview.IsOwner()) return;
            }

            EnsureSupplyBarrelsPopulated();
            if (m_chainCooldown > 0f) m_chainCooldown -= dt;

            // Tick 5.0-second extinguish delay after lighting the 3rd wrong (orange) candle-barrel
            if (m_barrelResetTimer > 0f)
            {
                m_barrelResetTimer -= dt;
                if (m_barrelResetTimer <= 0f)
                {
                    m_barrelResetTimer = 0f;
                    m_barrelLitMask = 0;
                    ZDO bZdo = m_nview.GetZDO();
                    bZdo.Set(ZdoKeyBarrelLitMask, 0);
                    bZdo.Set(ZdoKeyBarrelLockout, 0);

                    // Prune dead penalty 1* Executioners and spawn up to 2 new ones (capped at 4 alive)
                    for (int pi = m_penaltyBoatswainZdoids.Count - 1; pi >= 0; pi--)
                    {
                        if (!IsCrewZdoidAlive(m_penaltyBoatswainZdoids[pi]))
                        {
                            m_penaltyBoatswainZdoids.RemoveAt(pi);
                        }
                    }
                    int canSpawn = Mathf.Min(1, MaxPenaltyBoatswainsAlive - m_penaltyBoatswainZdoids.Count);
                    for (int s = 0; s < canSpawn; s++)
                    {
                        int slotNum = m_penaltyBoatswainZdoids.Count;
                        float sx = ((slotNum & 1) == 0) ? -2.20f : 2.20f;
                        Vector3 spPos = DesignLocalToWorld(new Vector3(sx, NaglfarGalleonBuilder.MainDeckY + 0.14f, 11.20f));
                        ZDOID pid = NaglfarCrewSystem.SpawnPenaltyOneStarValeMaster(this, spPos, m_tier, m_epochId, slotNum);
                        if (!pid.IsNone()) m_penaltyBoatswainZdoids.Add(pid);
                    }
                }
            }

            if (m_state == NaglfarShipState.VictorySinking)
            {
                TickVictorySinking(dt);
                return;
            }

            // Tick 38-second respawn timers for any slain broadside Cannoneers (silencing unmanned guns while dead!)
            TickCannoneerRespawns(dt);
            TickInitialCrewAndBossWake(dt);

            // Detect valid ocean target within AggroRange
            FindBestOceanTarget();

            if (m_state == NaglfarShipState.Patrol)
            {
                if (m_targetPlayer != null)
                {
                    SetState(NaglfarShipState.ChaseAndBroadside);
                    m_combatResetTimer = 0f;
                    m_cannonCooldown = 2.0f;
                }
                else
                {
                    Vector3 wp = NaglfarWorldDirector.GetCurrentWaypointWorldPos();
                    float speed = PiratesConfig.PatrolSpeed != null ? PiratesConfig.PatrolSpeed.Value : 8.5f;
                    SteerTowardPoint(wp, speed, dt);
                }
            }
            else if (m_state == NaglfarShipState.ChaseAndBroadside)
            {
                TickChaseAndBroadside(dt);
            }
            else if (m_state == NaglfarShipState.ChainedBoarding)
            {
                TickChainedBoarding(dt);
            }
        }

        private void TickChaseAndBroadside(float dt)
        {
            if (m_targetPlayer == null)
            {
                m_combatResetTimer += dt;
                if (m_combatResetTimer > 8.0f)
                {
                    ExitCombatAndResetCrew();
                }
                else
                {
                    DampShipMotion(dt, 0.85f);
                }
                return;
            }

            m_combatResetTimer = 0f;
            Vector3 targetPos = m_targetShip != null ? m_targetShip.transform.position : m_targetPlayer.transform.position;
            Vector3 toTarget = targetPos - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            float aggroRange = PiratesConfig.AggroRange != null ? PiratesConfig.AggroRange.Value : 140f;
            if (dist > 280f)
            {
                ExitCombatAndResetCrew();
                return;
            }

            // If any player is already fighting onboard Naglfar's deck, cancel any sea volleys & hold the galleon steady!
            if (HasPlayerOnboard())
            {
                GhostCannonSystem.CancelAllActiveShots();
                DampShipMotion(dt, 2.8f);
                return;
            }

            // If a player is swimming in deep water within 56m of Naglfar (without a boat or after jumping overboard),
            // launch the 2 facing waiting Edge Boarders onto the ocean waves to sprint after the swimmer!
            Player nearbySwimmer = SalazarWaterAndBoardingSystem.FindSwimmingPlayerInCombatWater(this, transform.position, 56f);
            if (nearbySwimmer != null)
            {
                TryDeployEdgeBoardersToWater(nearbySwimmer);
            }

            // Launch grappling harpoons AFTER maneuvering parallel alongside the player's ship!
            float chainRange = PiratesConfig.BoardingChainRange != null ? PiratesConfig.BoardingChainRange.Value : 32f;
            float chaseSpeed = PiratesConfig.ChaseSpeed != null ? PiratesConfig.ChaseSpeed.Value : 11.5f;
            bool usedParallelManeuver = false;

            if (m_targetShip != null && m_chainCooldown <= 0f)
            {
                Vector3 pPos = m_targetShip.transform.position;
                Vector3 pFwd = m_targetShip.transform.forward;
                pFwd.y = 0f;
                if (pFwd.sqrMagnitude < 0.001f) pFwd = Vector3.forward;
                pFwd.Normalize();
                Vector3 pRight = Vector3.Cross(Vector3.up, pFwd).normalized;

                Vector3 nFwd = transform.forward;
                nFwd.y = 0f;
                if (nFwd.sqrMagnitude < 0.001f) nFwd = Vector3.forward;
                nFwd.Normalize();

                float minDock = NaglfarBoardingChains.GetIdealLateralDockOffset(m_targetShip.gameObject);
                float effectiveChainRange = Mathf.Max(chainRange + 14f, minDock + 22f);
                Vector3 localShip = WorldToDesignLocal(pPos);
                float absParallelDot = Mathf.Abs(Vector3.Dot(nFwd, pFwd));
                bool alongsideFlank = dist <= effectiveChainRange && Mathf.Abs(localShip.z) <= 35.0f && Mathf.Abs(localShip.x) >= 8.0f;

                if (alongsideFlank)
                {
                    m_boardingAlignTimer += dt;
                    bool parallelReady = absParallelDot >= 0.85f;
                    bool timeoutReady = (absParallelDot >= 0.62f && m_boardingAlignTimer >= 2.8f) || (m_boardingAlignTimer >= 4.8f);
                    if (parallelReady || timeoutReady)
                    {
                        m_boardingAlignTimer = 0f;
                        BeginChainedBoarding(m_targetShip);
                        return;
                    }
                }
                else
                {
                    m_boardingAlignTimer = Mathf.Max(0f, m_boardingAlignTimer - dt * 0.5f);
                }

                // Commit to ONE steady flank side & ONE parallel heading sign without feedback oscillation!
                Vector3 relFromPlayer = transform.position - pPos;
                relFromPlayer.y = 0f;
                float latOnPlayer = Vector3.Dot(relFromPlayer, pRight);
                float fwdOnPlayer = Vector3.Dot(relFromPlayer, pFwd);

                if (m_lockedManeuverShip != m_targetShip)
                {
                    m_lockedManeuverShip = m_targetShip;
                    m_preferredFlankSide = 0;
                    m_preferredHeadingSign = 0;
                }

                // Choose flank side once; only switch if the player's ship crosses > 18m onto the opposite side!
                if (m_preferredFlankSide == 0 || (latOnPlayer * (float)m_preferredFlankSide) < -18.0f)
                {
                    if (Mathf.Abs(latOnPlayer) > 1.5f)
                    {
                        m_preferredFlankSide = (latOnPlayer >= 0f) ? 1 : -1;
                    }
                    else
                    {
                        m_preferredFlankSide = (Vector3.Dot(nFwd, pRight) >= 0f) ? 1 : -1;
                    }
                }

                // Choose parallel heading from relative position (NOT nFwd, which turns toward entryPt and would cause negative-feedback snake oscillation!),
                // and lock it unless the player's boat itself U-turns > 115 degrees!
                if (m_preferredHeadingSign == 0 || Vector3.Dot(pFwd, m_lockedPlayerRefFwd) < -0.42f)
                {
                    Vector3 toPlayerDir = dist > 0.5f ? (toTarget / dist) : nFwd;
                    float approachDot = Vector3.Dot(toPlayerDir, pFwd);
                    if (Mathf.Abs(approachDot) > 0.22f)
                    {
                        m_preferredHeadingSign = (approachDot >= 0f) ? 1 : -1;
                    }
                    else
                    {
                        m_preferredHeadingSign = (Vector3.Dot(nFwd, pFwd) >= 0f) ? 1 : -1;
                    }
                    m_lockedPlayerRefFwd = pFwd;
                }

                if (dist <= effectiveChainRange + 42f)
                {
                    Vector3 parallelFwd = pFwd * (float)m_preferredHeadingSign;
                    float lateralLane = minDock + 1.65f;
                    if (Mathf.Abs(fwdOnPlayer) > 8.5f && Mathf.Abs(latOnPlayer) < minDock)
                    {
                        lateralLane = minDock + 3.8f;
                    }

                    Vector3 berthGoal = pPos + pRight * ((float)m_preferredFlankSide * lateralLane);
                    SteerIntoParallelBroadside(berthGoal, parallelFwd, m_targetShip, chaseSpeed, dt);
                    usedParallelManeuver = true;
                }
                else
                {
                    // Steady single-tack approach toward the committed flank lane (ZERO Mathf.Sin snake zig-zagging!)
                    Vector3 steadyFlankGoal = pPos + pRight * ((float)m_preferredFlankSide * (minDock + 6.0f));
                    SteerTowardPoint(steadyFlankGoal, chaseSpeed, dt);
                    usedParallelManeuver = true;
                }
            }
            else
            {
                m_boardingAlignTimer = 0f;
                m_lockedManeuverShip = null;
                m_preferredFlankSide = 0;
                m_preferredHeadingSign = 0;
            }

            if (!usedParallelManeuver)
            {
                // Steady direct dreadnought course (removed old Mathf.Sin(m_broadsidePhase)*34f S-curve oscillation!)
                SteerTowardPoint(targetPos, chaseSpeed, dt);
            }

            // Fire telegraphed broadside ghost cannon volleys ONLY inside Photo 3's Port/Starboard broadside sectors (50..130 deg, >=32m)!
            m_cannonCooldown -= dt;
            float maxCannonRange = Mathf.Min(155f, Mathf.Max(135f, aggroRange));
            if (m_cannonCooldown <= 0f && GhostCannonSystem.IsInBroadsideFiringArc(transform, targetPos, maxCannonRange))
            {
                m_cannonCooldown = PiratesConfig.CannonIntervalSeconds != null ? PiratesConfig.CannonIntervalSeconds.Value : 5.5f;
                GhostCannonSystem.FireVolley(this, targetPos, m_targetShip, m_tier);
            }
        }

        private void BeginChainedBoarding(Ship playerShip)
        {
            GhostCannonSystem.CancelAllActiveShots();
            IgnoreCollisionsWithOtherShip(playerShip);
            m_hookedShip = playerShip;
            Vector3 localOffset = transform.InverseTransformPoint(playerShip.transform.position);
            m_bridgeSide = localOffset.x >= 0f ? 1 : -1;
            m_harpoonFlightT = 0.05f;
            m_boardingReelTimer = 0f;
            m_boardingPartyLaunched = false;

            SetState(NaglfarShipState.ChainedBoarding);
            if (m_nview != null && m_nview.IsValid())
            {
                // Open the facing midships railing gate directly above the central boarding ladder (no wooden bridge!)
                m_nview.GetZDO().Set(ZdoKeyBridgeSide, m_bridgeSide);
                m_nview.GetZDO().Set(ZdoKeyChainSide, m_bridgeSide);
                m_nview.GetZDO().Set(ZdoKeyChainProgress, m_harpoonFlightT);
                ZNetView pnv = playerShip.GetComponent<ZNetView>();
                m_nview.GetZDO().Set(ZdoKeyHookedBoat, (pnv != null && pnv.IsValid()) ? pnv.GetZDO().m_uid : ZDOID.None);
            }

            // Built-in rail winches on Naglfar_VisualRoot activate automatically via ZdoKeyChainSide (zero separate ZDO cubes!)
            m_chainAnchorZdoids.Clear();

            NaglfarAtmosphereAndAudio.PlayNearbyCannonBlast(transform.position + transform.right * (m_bridgeSide * 11.6f));
            NaglfarAtmosphereAndAudio.PlayNearbyChainClang(transform.position);
            BroadcastNearbyNotice(NoticeKind.Chained, 0);
        }

        private void TickChainedBoarding(float dt)
        {
            if (!m_fortressLocked)
            {
                DampShipMotion(dt, 9.0f);
            }

            // Validate hooked boat still exists and living players remain within arena range (chains CANNOT be broken until Morgrim dies!)
            if (m_hookedShip == null || !HasAnyLivingPlayerWithin(280f))
            {
                ClearChainAnchors(false);
                ExitCombatAndResetCrew();
                return;
            }

            IgnoreCollisionsWithOtherShip(m_hookedShip);

            // Phase 1 (0..0.55s): Forged-iron grappling harpoons fly out across the water to strike the player's gunwale!
            if (m_harpoonFlightT < 1.0f)
            {
                m_harpoonFlightT = Mathf.MoveTowards(m_harpoonFlightT, 1.0f, dt / 0.55f);
                if (m_nview != null && m_nview.IsValid())
                {
                    m_nview.GetZDO().Set(ZdoKeyChainProgress, m_harpoonFlightT);
                }
                if (m_harpoonFlightT >= 1.0f)
                {
                    LockAsFloatingFortress();
                    NaglfarAtmosphereAndAudio.PlayNearbyChainClang(m_hookedShip.transform.position);
                }
                return;
            }

            // Phase 2: Naglfar stands motionless & level as a floating fortress-arena while the player's boat is welded alongside its boarding ladder!
            LockAsFloatingFortress();
            m_boardingReelTimer += dt;

            // Once the harpooned boat has been reeled snug alongside Naglfar, launch the 2 waiting Edge Boarders on m_bridgeSide ONCE!
            if (!m_boardingPartyLaunched && IsHookedBoatDockedTight())
            {
                m_boardingPartyLaunched = true;
                LaunchEdgeBoardingSquad(m_hookedShip, m_bridgeSide);
            }
        }

        public bool IsHookedBoatDockedTight()
        {
            if (m_hookedShip == null || m_bridgeSide == 0 || m_harpoonFlightT < 1.0f) return false;
            if (NaglfarBoardingChains.IsBoatCoupledTight(m_hookedShip)) return true;

            Vector3 nagRight = transform.right;
            nagRight.y = 0f;
            if (nagRight.sqrMagnitude < 0.001f) nagRight = Vector3.right;
            nagRight.Normalize();

            float dockOffset = NaglfarBoardingChains.GetIdealLateralDockOffset(m_hookedShip.gameObject);
            Vector3 berthPos = transform.position + nagRight * ((float)m_bridgeSide * dockOffset);
            Vector3 boatPos = m_hookedShip.transform.position;
            float dx = berthPos.x - boatPos.x;
            float dz = berthPos.z - boatPos.z;
            float horizDist = Mathf.Sqrt(dx * dx + dz * dz);

            bool sameHeading = Vector3.Dot(m_hookedShip.transform.forward, transform.forward) >= 0f;
            float targetYaw = sameHeading ? transform.eulerAngles.y : (transform.eulerAngles.y + 180f);
            float yawDiff = Mathf.Abs(Mathf.DeltaAngle(m_hookedShip.transform.eulerAngles.y, targetYaw));

            return (horizDist <= 0.55f && yawDiff <= 6.0f) || (m_boardingReelTimer >= 2.35f && horizDist <= 2.25f);
        }

        private void LaunchEdgeBoardingSquad(Ship hookedBoat, int side)
        {
            if (hookedBoat == null || side == 0) return;
            int launched = 0;
            for (int i = 0; i < m_edgeBoarderZdoids.Count; i++)
            {
                GameObject ego = FindLoadedInstance(m_edgeBoarderZdoids[i]);
                if (ego == null) continue;
                NaglfarCrewMember cm = ego.GetComponent<NaglfarCrewMember>();
                Character ch = ego.GetComponent<Character>();
                if (cm == null || ch == null || ch.IsDead()) continue;
                if (cm.BoarderSide != side) continue;

                float staggerDelay = (launched == 0) ? 0.05f : 0.30f;
                cm.AssignToPlayerBoatAndLeap(hookedBoat, staggerDelay);
                launched++;
                if (launched >= 2) break;
            }
        }

        private void TryDeployEdgeBoardersToWater(Player swimmer)
        {
            if (swimmer == null) return;
            int activeOffShip = 0;
            for (int i = 0; i < m_edgeBoarderZdoids.Count; i++)
            {
                GameObject ego = FindLoadedInstance(m_edgeBoarderZdoids[i]);
                if (ego == null) continue;
                NaglfarCrewMember cm = ego.GetComponent<NaglfarCrewMember>();
                Character ch = ego.GetComponent<Character>();
                SalazarWaterRunner sr = ego.GetComponent<SalazarWaterRunner>();
                if (cm == null || ch == null || ch.IsDead()) continue;
                if (cm.IsWaterPursuitDeployed || cm.HasAssignedBoat || (sr != null && (sr.IsOnOpenWater || sr.IsLeapingOrPending)))
                {
                    activeOffShip++;
                }
            }
            if (activeOffShip >= 2) return;

            Vector3 localSwimmer = transform.InverseTransformPoint(swimmer.transform.position);
            int targetSide = (localSwimmer.x >= 0f) ? 1 : -1;
            int deployedNow = 0;
            for (int i = 0; i < m_edgeBoarderZdoids.Count; i++)
            {
                GameObject ego = FindLoadedInstance(m_edgeBoarderZdoids[i]);
                if (ego == null) continue;
                NaglfarCrewMember cm = ego.GetComponent<NaglfarCrewMember>();
                Character ch = ego.GetComponent<Character>();
                if (cm == null || ch == null || ch.IsDead()) continue;
                if (cm.BoarderSide != targetSide) continue;
                if (cm.IsWaterPursuitDeployed || cm.HasAssignedBoat) continue;

                float lz = ((deployedNow == 0) ? -2.2f : 2.2f);
                Vector3 dropWorld = DesignLocalToWorld(new Vector3((float)targetSide * 14.90f, 0f, lz));
                if (SalazarWaterAndBoardingSystem.IsForbiddenShoreOrTooFar(this, dropWorld, SalazarWaterAndBoardingSystem.MaxSalazarRadiusFromNaglfar - 2f))
                {
                    continue;
                }
                cm.DeployToWaterPursuitAndLeap(dropWorld, (deployedNow == 0) ? 0.05f : 0.30f);
                deployedNow++;
                if (activeOffShip + deployedNow >= 2) break;
            }
        }

        private void TickVictorySinking(float dt)
        {
            if (!m_sinkingPhysicsFrozen)
            {
                DampShipMotion(dt, 2.5f);
            }

            // Check if the unlocked cabin chest has been emptied & closed -> crumble it immediately
            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner() &&
                CabinChestContainer != null && CabinChestContainer.gameObject.activeSelf)
            {
                ZDO czdo = m_nview.GetZDO();
                if (czdo != null && czdo.GetInt(ZdoKeyCabinOpen, 0) != 0 && czdo.GetInt(ZdoKeyCabinChestCrumbled, 0) == 0)
                {
                    m_cabinChestEmptyTimer += dt;
                    if (m_cabinChestEmptyTimer >= 0.25f)
                    {
                        m_cabinChestEmptyTimer = 0f;
                        Inventory cinv = CabinChestContainer.GetInventory();
                        if (cinv != null && cinv.NrOfItems() > 0)
                        {
                            m_cabinChestHadItems = true;
                        }
                        else if (m_cabinChestHadItems && cinv != null && cinv.NrOfItems() == 0 && !CabinChestContainer.IsInUse())
                        {
                            RequestCrumbleCabinChestIfEmpty();
                        }
                    }
                }
            }

            // Hold afloat indefinitely until a player first touches/interacts with the bolted Captain's Chest!
            bool chestTouched = (m_nview != null && m_nview.IsValid() && m_nview.GetZDO().GetInt(ZdoKeyChestTouched, 0) != 0);
            if (!chestTouched)
            {
                if (!HasAnyLivingPlayerWithin(300f))
                {
                    m_abandonedVictoryTimer += dt;
                    if (m_abandonedVictoryTimer >= 180f)
                    {
                        ForceDestroyNetworkObject(gameObject);
                    }
                }
                else
                {
                    m_abandonedVictoryTimer = 0f;
                }
                return;
            }

            m_sinkingTimer += dt;

            float grace = PiratesConfig.SinkingGraceSeconds != null ? PiratesConfig.SinkingGraceSeconds.Value : 60f;
            float remaining = grace - m_sinkingTimer;

            if (remaining > 0f)
            {
                if (remaining <= 60f && m_lastSinkCountdownNotice > 60)
                {
                    m_lastSinkCountdownNotice = 60;
                    BroadcastNearbyNotice(NoticeKind.SinkingCountdown, 60);
                }
                else if (remaining <= 30f && m_lastSinkCountdownNotice > 30)
                {
                    m_lastSinkCountdownNotice = 30;
                    BroadcastNearbyNotice(NoticeKind.SinkingCountdown, 30);
                }
                else if (remaining <= 10f && m_lastSinkCountdownNotice > 10)
                {
                    m_lastSinkCountdownNotice = 10;
                    BroadcastNearbyNotice(NoticeKind.SinkingCountdown, 10);
                }
                return;
            }

            if (m_lastSinkCountdownNotice > 0)
            {
                m_lastSinkCountdownNotice = 0;
                BroadcastNearbyNotice(NoticeKind.SinkingNow, 0);
            }

            float sinkDuration = 14.0f;
            float sinkT = Mathf.Clamp01((m_sinkingTimer - grace) / sinkDuration);
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.GetZDO().Set(ZdoKeySinkFrac, sinkT);
            }

            if (sinkT >= 1.0f)
            {
                EnsureHierarchyReferences();
                if (CabinChestContainer != null)
                {
                    PirateLootRegistry.RescueRemainingChestToWater(CabinChestContainer.transform.position, CabinChestContainer);
                }
                ForceDestroyNetworkObject(gameObject);
            }
        }

        private void ExitCombatAndResetCrew()
        {
            ClearChainAnchors(false);
            ResetAllCandleBarrels(false);
            UnlockFloatingFortress();
            SetState(NaglfarShipState.Patrol);
            m_targetPlayer = null;
            m_targetShip = null;
            m_combatResetTimer = 0f;

            // Heal & reset Admiral Morgrim back to Phase 1 on deck & restore fallen crew
            GameObject bossGo = FindLoadedInstance(m_bossZdoid);
            if (bossGo != null)
            {
                AdmiralMorgrimBossController bossCtrl = bossGo.GetComponent<AdmiralMorgrimBossController>();
                if (bossCtrl != null)
                {
                    bossCtrl.ResetBossToPhaseOne();
                }
                else
                {
                    Character ch = bossGo.GetComponent<Character>();
                    if (ch != null && !ch.IsDead()) ch.SetHealth(ch.GetMaxHealth());
                }
            }

            int dead = CountDeadCrewSlots();
            if (dead > 0) ServerResurrectCrew(dead);

            // Reset all 2 + 2 waiting Edge Boarders & all 4 torch-bearing Cannoneers back onto Naglfar's deck
            ServerRespawnEdgeBoarders();
            ServerRespawnAllCannoneers();

            m_crewInitialized = true;
            int initAlive = HasAnyLivingInitialCrewAuthoritative() ? 1 : 0;
            m_lastSyncedCrewAlive = initAlive;
            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.GetZDO().Set(ZdoKeyInitialCrewAlive, initAlive);
            }
        }

        private void SteerTowardPoint(Vector3 goal, float targetSpeed, float dt)
        {
            if (m_body == null || m_body.isKinematic) return;

            Vector3 desired = goal - transform.position;
            desired.y = 0f;
            if (desired.sqrMagnitude < 1f) desired = transform.forward;
            desired.Normalize();

            Vector3 flatFwd = transform.forward;
            flatFwd.y = 0f;
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = desired;
            flatFwd.Normalize();

            // Tangential detour around spawned Leviathans (chitin floating islands) sitting over deep ocean water
            Vector3 levPos;
            float levDist;
            bool hasLevThreat = OceanRouteNavigator.TryGetThreateningLeviathan(
                transform.position, desired, 72f, 130f, 64f, out levPos, out levDist);
            if (!hasLevThreat)
            {
                hasLevThreat = OceanRouteNavigator.TryGetThreateningLeviathan(
                    transform.position, flatFwd, 72f, 118f, 62f, out levPos, out levDist);
            }

            Vector3 levOutward = Vector3.zero;
            if (hasLevThreat)
            {
                Vector3 fromLev = transform.position - levPos;
                fromLev.y = 0f;
                levOutward = fromLev.sqrMagnitude > 0.01f ? fromLev.normalized : -desired;
                Vector3 tanA = new Vector3(-levOutward.z, 0f, levOutward.x);
                Vector3 tanB = new Vector3(levOutward.z, 0f, -levOutward.x);
                Vector3 tanDir = (Vector3.Dot(tanA, desired) >= Vector3.Dot(tanB, desired)) ? tanA : tanB;

                // Prefer the deep-water side if one side of the Leviathan is near shallow coast
                Vector3 checkPreferred = levPos + tanDir * 74f;
                Vector3 checkAlternate = levPos - tanDir * 74f;
                if (!OceanRouteNavigator.IsDeepWater(checkPreferred.x, checkPreferred.z, 22.0f) &&
                    OceanRouteNavigator.IsDeepWater(checkAlternate.x, checkAlternate.z, 22.0f))
                {
                    tanDir = -tanDir;
                }

                Vector3 bypassPt = levPos + (levOutward * 0.55f + tanDir * 0.85f).normalized * 74f;
                Vector3 bypassDir = bypassPt - transform.position;
                bypassDir.y = 0f;
                if (bypassDir.sqrMagnitude > 0.01f)
                {
                    bypassDir.Normalize();
                    float closePush = Mathf.Clamp01((72f - levDist) / 18f);
                    desired = (bypassDir + levOutward * (closePush * 1.35f)).normalized;
                }
            }

            // 5-whisker deep-water & Leviathan avoidance (keep > 7m depth below 30f sea level and clear of chitin shells)
            float[] whiskerAngles = new float[] { 0f, -26f, 26f, -58f, 58f };
            float[] whiskerWeights = new float[] { 1.6f, 1.2f, 1.2f, 0.85f, 0.85f };
            Vector3 avoid = Vector3.zero;
            bool blocked = false;
            for (int i = 0; i < whiskerAngles.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, whiskerAngles[i], 0f) * transform.forward;
                Vector3 sampleNear = transform.position + dir * 36f;
                Vector3 sampleA = transform.position + dir * 58f;
                Vector3 sampleB = transform.position + dir * 92f;
                if (!OceanRouteNavigator.IsClearOceanWater(sampleNear.x, sampleNear.z, 22.0f, 62.0f) ||
                    !OceanRouteNavigator.IsClearOceanWater(sampleA.x, sampleA.z, 22.0f, 62.0f) ||
                    !OceanRouteNavigator.IsClearOceanWater(sampleB.x, sampleB.z, 22.0f, 62.0f))
                {
                    blocked = true;
                    avoid -= dir * whiskerWeights[i];
                }
            }

            if (blocked && avoid.sqrMagnitude > 0.01f)
            {
                avoid.y = 0f;
                m_smoothedWhiskerAvoid = Vector3.Lerp(m_smoothedWhiskerAvoid, avoid.normalized, dt * 2.4f);
            }
            else
            {
                m_smoothedWhiskerAvoid = Vector3.Lerp(m_smoothedWhiskerAvoid, Vector3.zero, dt * 2.0f);
            }

            if (m_smoothedWhiskerAvoid.sqrMagnitude > 0.01f)
            {
                desired = (desired * 0.45f + m_smoothedWhiskerAvoid * 1.25f).normalized;
            }

            // Heavy dreadnought yaw steering (zero rapid fishtailing)
            float desiredYaw = Mathf.Atan2(desired.x, desired.z) * Mathf.Rad2Deg;
            float currentYaw = transform.eulerAngles.y;
            float deltaYaw = Mathf.DeltaAngle(currentYaw, desiredYaw);
            float turnRate = Mathf.Clamp(deltaYaw * 0.038f, -0.48f, 0.48f);

            Vector3 av = m_body.angularVelocity;
            av.y = Mathf.Lerp(av.y, turnRate, dt * 2.2f);
            m_body.angularVelocity = av;

            // Smooth horizontal forward drive without fighting vertical wave buoyancy
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            fwd.Normalize();
            float speedScale = blocked ? 0.65f : Mathf.Lerp(0.45f, 1.0f, 1f - Mathf.Clamp01(Mathf.Abs(deltaYaw) / 110f));
            Vector3 targetVel = fwd * (targetSpeed * speedScale);
            Vector3 vel = m_body.velocity;
            vel.x = Mathf.Lerp(vel.x, targetVel.x, dt * 2.2f);
            vel.z = Mathf.Lerp(vel.z, targetVel.z, dt * 2.2f);

            if (hasLevThreat && levDist < 58f && levOutward.sqrMagnitude > 0.01f)
            {
                float inward = Vector3.Dot(vel, -levOutward);
                if (inward > 0f)
                {
                    vel += levOutward * inward;
                }
                float push = Mathf.Clamp01((58f - levDist) / 10f) * 3.2f;
                vel.x += levOutward.x * push;
                vel.z += levOutward.z * push;
            }

            m_body.velocity = vel;
        }

        private void SteerIntoParallelBroadside(Vector3 berthGoal, Vector3 parallelFwd, Ship playerShip, float maxSpeed, float dt)
        {
            if (m_body == null || m_body.isKinematic) return;

            // 5-whisker deep-water & Leviathan safety check so Naglfar never runs aground or onto chitin while maneuvering alongside
            float[] whiskerAngles = new float[] { 0f, -26f, 26f, -58f, 58f };
            float[] whiskerWeights = new float[] { 1.6f, 1.2f, 1.2f, 0.85f, 0.85f };
            Vector3 avoid = Vector3.zero;
            bool blocked = OceanRouteNavigator.IsNearAnyLeviathan(transform.position.x, transform.position.z, 68f);
            for (int i = 0; i < whiskerAngles.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, whiskerAngles[i], 0f) * transform.forward;
                Vector3 sampleNear = transform.position + dir * 34f;
                Vector3 sampleA = transform.position + dir * 52f;
                Vector3 sampleB = transform.position + dir * 78f;
                if (!OceanRouteNavigator.IsClearOceanWater(sampleNear.x, sampleNear.z, 22.0f, 62.0f) ||
                    !OceanRouteNavigator.IsClearOceanWater(sampleA.x, sampleA.z, 22.0f, 62.0f) ||
                    !OceanRouteNavigator.IsClearOceanWater(sampleB.x, sampleB.z, 22.0f, 62.0f))
                {
                    blocked = true;
                    avoid -= dir * whiskerWeights[i];
                }
            }
            if (blocked)
            {
                SteerTowardPoint(berthGoal, maxSpeed * 0.80f, dt);
                return;
            }

            Vector3 toBerth = berthGoal - transform.position;
            toBerth.y = 0f;
            float berthDist = toBerth.magnitude;

            // Continuous SmoothStep lead-point & heading blend (ZERO jump discontinuity at 26m!)
            float leadBack = Mathf.Clamp((berthDist - 6.0f) * 0.38f, 0f, 15.0f);
            Vector3 aimPt = berthGoal - parallelFwd * leadBack;
            Vector3 toAim = aimPt - transform.position;
            toAim.y = 0f;
            Vector3 approachDir = toAim.sqrMagnitude > 0.25f ? toAim.normalized : parallelFwd;

            float rawAlign = 1f - Mathf.Clamp01((berthDist - 4.5f) / 21.0f);
            float alignWeight = rawAlign * rawAlign * (3f - 2f * rawAlign);
            Vector3 desiredHeading = Vector3.Lerp(approachDir, parallelFwd, alignWeight);
            if (desiredHeading.sqrMagnitude < 0.01f) desiredHeading = parallelFwd;
            desiredHeading.Normalize();

            float desiredYaw = Mathf.Atan2(desiredHeading.x, desiredHeading.z) * Mathf.Rad2Deg;
            float currentYaw = transform.eulerAngles.y;
            float deltaYaw = Mathf.DeltaAngle(currentYaw, desiredYaw);
            float turnRate = Mathf.Clamp(deltaYaw * 0.044f, -0.55f, 0.55f);

            Vector3 av = m_body.angularVelocity;
            av.y = Mathf.Lerp(av.y, turnRate, dt * 2.4f);
            m_body.angularVelocity = av;

            Vector3 nFwd = transform.forward;
            nFwd.y = 0f;
            if (nFwd.sqrMagnitude < 0.001f) nFwd = Vector3.forward;
            nFwd.Normalize();
            Vector3 nRight = new Vector3(nFwd.z, 0f, -nFwd.x);

            Vector3 playerVel = Vector3.zero;
            if (playerShip != null)
            {
                Rigidbody prb = playerShip.GetComponent<Rigidbody>();
                if (prb != null)
                {
                    playerVel = prb.velocity;
                    playerVel.y = 0f;
                }
            }

            float alongErr = Vector3.Dot(toBerth, nFwd);
            float sideErr = Vector3.Dot(toBerth, nRight);
            float playerAlongSpeed = Vector3.Dot(playerVel, nFwd);

            // Slow forward surge when turning sharply so Naglfar pivots tightly into parallel alignment instead of wide-circling
            float turnSlow = Mathf.Lerp(0.35f, 1.0f, 1f - Mathf.Clamp01(Mathf.Abs(deltaYaw) / 95f));
            float targetFwdSpeed = Mathf.Clamp(playerAlongSpeed + alongErr * 0.58f * turnSlow, -4.5f, maxSpeed * 1.15f);
            float targetSideSpeed = Mathf.Clamp(Vector3.Dot(playerVel, nRight) + sideErr * 0.45f, -3.8f, 3.8f);

            Vector3 targetVel = nFwd * targetFwdSpeed + nRight * targetSideSpeed;

            // Soft hull anti-ramming cushion scaled to the actual player ship beam (supports massive Ashlands Drakkar!)
            if (playerShip != null)
            {
                float safeSep = NaglfarBoardingChains.GetIdealLateralDockOffset(playerShip.gameObject) + 0.35f;
                Vector3 away = transform.position - playerShip.transform.position;
                away.y = 0f;
                float sep = away.magnitude;
                if (sep > 0.1f && sep < safeSep)
                {
                    targetVel += (away / sep) * ((safeSep - sep) * 1.5f);
                }
            }

            Vector3 vel = m_body.velocity;
            vel.x = Mathf.Lerp(vel.x, targetVel.x, dt * 2.8f);
            vel.z = Mathf.Lerp(vel.z, targetVel.z, dt * 2.8f);
            m_body.velocity = vel;
        }

        private void DampShipMotion(float dt, float strength)
        {
            if (m_body == null || m_body.isKinematic) return;
            Vector3 vel = m_body.velocity;
            vel.x = Mathf.Lerp(vel.x, 0f, dt * strength);
            vel.z = Mathf.Lerp(vel.z, 0f, dt * strength);
            m_body.velocity = vel;

            Vector3 av = m_body.angularVelocity;
            av.y = Mathf.Lerp(av.y, 0f, dt * strength);
            m_body.angularVelocity = av;
        }

        public static Ship ResolvePlayerShip(Player p)
        {
            if (p == null) return null;

            int curFrame = Time.frameCount;
            if (curFrame == s_resolvedShipCacheFrame && p == s_resolvedCachedPlayer0)
            {
                return s_resolvedCachedShip0;
            }

            Ship res = ResolvePlayerShipUncached(p);
            if (p == Player.m_localPlayer || s_resolvedShipCacheFrame != curFrame)
            {
                s_resolvedShipCacheFrame = curFrame;
                s_resolvedCachedPlayer0 = p;
                s_resolvedCachedShip0 = res;
            }
            return res;
        }

        private static Ship ResolvePlayerShipUncached(Player p)
        {
            // 1. Rudder control
            Ship controlled = p.GetControlledShip();
            if (controlled != null) return controlled;

            // 2. Seated on any ship bench, stool, or rudder attach point
            if (p.IsAttached())
            {
                Transform attachPt = p.GetAttachPoint();
                if (attachPt != null)
                {
                    Ship attachedShip = attachPt.GetComponentInParent<Ship>();
                    if (attachedShip != null) return attachedShip;
                }
            }

            // 3. Standing/walking on deck
            Ship standing = p.GetStandingOnShip();
            if (standing != null) return standing;

            // 4. Zero-PhysX spatial hull fallback via Ship.Instances (eliminates 9,000 OverlapSphere + 50,000 GetComponentInParent calls/sec!)
            Vector3 pPos = p.transform.position;
            NaglfarShipController activeNag = NaglfarWorldDirector.ActiveShip;
            if (activeNag != null)
            {
                Vector3 nagLp = activeNag.WorldToDesignLocal(pPos);
                float minNagY = (nagLp.z <= -14.85f && Mathf.Abs(nagLp.x) <= 9.60f)
                    ? (NaglfarGalleonBuilder.CabinFloorY - 0.25f)
                    : ((nagLp.z >= -14.85f && nagLp.z <= 21.00f && Mathf.Abs(nagLp.x) <= 6.20f)
                        ? (NaglfarGalleonBuilder.HoldFloorY - 0.40f)
                        : (NaglfarGalleonBuilder.MainDeckY - 0.25f));
                if (Mathf.Abs(nagLp.x) <= 12.90f && nagLp.y >= minNagY &&
                    nagLp.z >= -41.0f && nagLp.z <= 44.0f)
                {
                    return null;
                }
            }

            if (pPos.y >= 28.0f && pPos.y <= 38.0f)
            {
                List<IMonoUpdater> ships = Ship.Instances;
                if (ships != null)
                {
                    for (int i = 0; i < ships.Count; i++)
                    {
                        Ship nearby = ships[i] as Ship;
                        if (nearby == null || (activeNag != null && nearby == activeNag.ShipComponent)) continue;
                        if (nearby.IsPlayerInBoat(p)) return nearby;
                        if ((nearby.transform.position - pPos).sqrMagnitude > 484f) continue;

                        if (SalazarWaterAndBoardingSystem.IsPointInsideBoatCombatVolume(nearby, pPos))
                        {
                            return nearby;
                        }
                    }
                }
            }
            return null;
        }

        private void FindBestOceanTarget()
        {
            float aggroRange = PiratesConfig.AggroRange != null ? PiratesConfig.AggroRange.Value : 140f;
            float bestDist = aggroRange;
            Player bestPlayer = null;
            Ship bestShip = null;

            List<Player> players = Player.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode()) continue;

                float dist = Vector3.Distance(p.transform.position, transform.position);
                if (dist > bestDist) continue;

                Ship resolvedShip = ResolvePlayerShip(p);
                bool onNaglfar = (resolvedShip == m_ship) ||
                                 (resolvedShip == null && IsPointInsideOnboardVolume(p.transform.position));
                Ship playerBoat = (resolvedShip != null && resolvedShip != m_ship) ? resolvedShip : null;

                // Prefer players on boats, swimming in ocean water, or fighting onboard Naglfar itself
                bool inOcean = (p.transform.position.y <= 31.8f);
                if (!onNaglfar && playerBoat == null && !inOcean) continue;

                bestDist = dist;
                bestPlayer = p;
                bestShip = playerBoat;
            }

            m_targetPlayer = bestPlayer;
            m_targetShip = bestShip;
        }

        public bool IsPointInsideProtectedInterior(Vector3 worldPos)
        {
            Vector3 local = WorldToDesignLocal(worldPos);
            // Deeper, narrower Lower Cargo Hold (Z=-14.85..+21.00, X=-6.20..+6.20, Y=HoldFloorY-0.40..MainDeckY+0.15)
            if (local.z >= -14.85f && local.z <= 21.00f && Mathf.Abs(local.x) <= 6.20f &&
                local.y >= NaglfarGalleonBuilder.HoldFloorY - 0.40f && local.y <= NaglfarGalleonBuilder.MainDeckY + 0.15f)
            {
                return true;
            }
            // Sunken Admiral's Cabin (Z=-36.40..-14.85, X=-9.30..+9.30, Y=CabinFloorY-0.35..QuarterDeckY-0.15)
            if (local.z >= -36.40f && local.z < -14.85f && Mathf.Abs(local.x) <= 9.30f &&
                local.y >= NaglfarGalleonBuilder.CabinFloorY - 0.35f && local.y <= NaglfarGalleonBuilder.QuarterDeckY - 0.15f)
            {
                return true;
            }
            return false;
        }

        public bool IsPointInsideOnboardVolume(Vector3 worldPos)
        {
            Vector3 local = WorldToDesignLocal(worldPos);
            float minY = (local.z <= -14.85f && Mathf.Abs(local.x) <= 9.60f)
                ? (NaglfarGalleonBuilder.CabinFloorY - 0.25f)
                : ((local.z >= -14.85f && local.z <= 21.00f && Mathf.Abs(local.x) <= 6.20f)
                    ? (NaglfarGalleonBuilder.HoldFloorY - 0.40f)
                    : (NaglfarGalleonBuilder.MainDeckY - 0.45f));
            if (local.y < minY || local.y > 54.0f) return false;
            if (local.z < -51.0f || local.z > 59.0f) return false;
            return Mathf.Abs(local.x) <= 12.90f;
        }

        public bool HasPlayerOnboard()
        {
            int curFrame = Time.frameCount;
            if (m_lastOnboardCheckFrame == curFrame)
            {
                return m_cachedHasPlayerOnboard;
            }

            bool result = false;
            List<Player> players = Player.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead() || p.InGhostMode()) continue;

                // Never treat a player steering/riding their own boat alongside Naglfar as already onboard Naglfar!
                Ship ps = ResolvePlayerShip(p);
                if (ps != null && ps != m_ship) continue;

                if (IsPointInsideOnboardVolume(p.transform.position))
                {
                    result = true;
                    break;
                }
            }
            m_lastOnboardCheckFrame = curFrame;
            m_cachedHasPlayerOnboard = result;
            return result;
        }

        public bool TryGetStairCrestInfo(Vector3 worldPos, out float deckTopLocalY, out float downDirZ, out bool onUpperFlat)
        {
            Vector3 local = WorldToDesignLocal(worldPos);
            float absX = Mathf.Abs(local.x);

            // 1. Grand Quarterdeck stairs (X = ±6.80, Z = -10.30 .. -15.00, top QuarterDeckY = 5.35f, +Z goes down)
            if (absX >= 5.20f && absX <= 8.40f && local.z >= -16.80f && local.z <= -13.10f && local.y >= 4.20f && local.y <= 6.50f)
            {
                deckTopLocalY = NaglfarGalleonBuilder.QuarterDeckY;
                downDirZ = 1f;
                onUpperFlat = (local.z <= -14.88f);
                return true;
            }
            // 1b. Sunken Admiral's Cabin 6-step entry companionway (X = 0, Z = -17.65 .. -15.65, top MainDeckY = 2.35f, -Z goes down)
            if (absX <= 1.45f && local.z >= -16.80f && local.z <= -14.50f && local.y >= 1.55f && local.y <= 3.25f)
            {
                deckTopLocalY = NaglfarGalleonBuilder.MainDeckY;
                downDirZ = -1f;
                onUpperFlat = (local.z >= -15.60f);
                return true;
            }
            // 1c. Central Hold Companionway staircase (X = 0, Z = -10.00 .. -2.30, top MainDeckY = 2.35f, -Z goes down)
            if (absX <= 1.45f && local.z >= -3.80f && local.z <= -1.40f && local.y >= 1.45f && local.y <= 3.25f)
            {
                deckTopLocalY = NaglfarGalleonBuilder.MainDeckY;
                downDirZ = -1f;
                onUpperFlat = (local.z >= -2.25f);
                return true;
            }
            // 2. Companionway Poop stairs (X = ±5.20, Z = -24.55 .. -28.00, top PoopDeckY = 7.45f, +Z goes down)
            if (absX >= 3.80f && absX <= 6.60f && local.z >= -29.60f && local.z <= -26.20f && local.y >= 6.20f && local.y <= 8.60f)
            {
                deckTopLocalY = NaglfarGalleonBuilder.PoopDeckY;
                downDirZ = 1f;
                onUpperFlat = (local.z <= -27.90f);
                return true;
            }
            // 3. Forecastle stairs (X = ±6.00, Z = 17.45 .. 21.00, top ForecastleY = 4.55f, -Z goes down)
            if (absX >= 4.50f && absX <= 7.50f && local.z >= 19.30f && local.z <= 22.80f && local.y >= 3.45f && local.y <= 5.60f)
            {
                deckTopLocalY = NaglfarGalleonBuilder.ForecastleY;
                downDirZ = -1f;
                onUpperFlat = (local.z >= 20.90f);
                return true;
            }

            deckTopLocalY = 0f;
            downDirZ = 0f;
            onUpperFlat = false;
            return false;
        }

        public Vector3 GetHorizontalPointVelocity(Vector3 worldPos)
        {
            if (m_body == null || m_body.isKinematic || m_sinkingPhysicsFrozen) return Vector3.zero;
            Vector3 lin = m_body.velocity;
            lin.y = 0f;
            float yawRad = m_body.angularVelocity.y;
            if (Mathf.Abs(yawRad) > 0.0001f)
            {
                Vector3 r = worldPos - m_body.position;
                r.y = 0f;
                lin += Vector3.Cross(new Vector3(0f, yawRad, 0f), r);
            }
            return lin;
        }

        private bool HasAnyLivingPlayerWithin(float range)
        {
            List<Player> players = Player.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p != null && !p.IsDead() && Vector3.Distance(p.transform.position, transform.position) <= range)
                {
                    return true;
                }
            }
            return false;
        }

        public static GameObject FindLoadedInstance(ZDOID id)
        {
            if (id.IsNone() || ZNetScene.instance == null) return null;
            return ZNetScene.instance.FindInstance(id);
        }

        /// <summary>
        /// Claims ZDO ownership (SetOwner(ZDOMan.GetSessionID())) BEFORE calling ZNetScene.Destroy / ZDOMan.DestroyZDO!
        /// Vanilla Valheim's ZDOMan.DestroyZDO(z) begins with `if (!z.IsOwner()) return;` — without claiming ownership first,
        /// unowned startup/distant ZDOs (m_distant=true, 3..5 zones away) are NEVER removed from ZDOMan and get re-instantiated every single frame!
        /// </summary>
        public static void ForceDestroyNetworkObject(GameObject go)
        {
            if (go == null) return;
            ZNetView nv = go.GetComponent<ZNetView>();
            if (nv != null)
            {
                ZDO z = nv.GetZDO();
                if (z != null && ZDOMan.instance != null)
                {
                    if (!z.IsOwner())
                    {
                        z.SetOwner(ZDOMan.GetSessionID());
                    }
                    if (ZNetScene.instance != null)
                    {
                        ZNetScene.instance.Destroy(go);
                        return;
                    }
                    ZDOMan.instance.DestroyZDO(z);
                }
            }
            if (ZNetScene.instance != null) ZNetScene.instance.Destroy(go);
            else UnityEngine.Object.Destroy(go);
        }

        public static void DestroyZdoidObject(ZDOID id)
        {
            if (id.IsNone()) return;
            if (ZDOMan.instance != null)
            {
                ZDO zClaim = ZDOMan.instance.GetZDO(id);
                if (zClaim != null && !zClaim.IsOwner())
                {
                    zClaim.SetOwner(ZDOMan.GetSessionID());
                }
            }
            if (ZNetScene.instance != null)
            {
                GameObject go = ZNetScene.instance.FindInstance(id);
                if (go != null)
                {
                    ZNetScene.instance.Destroy(go);
                    return;
                }
            }
            if (ZDOMan.instance != null)
            {
                ZDO zdo = ZDOMan.instance.GetZDO(id);
                if (zdo != null) ZDOMan.instance.DestroyZDO(zdo);
            }
        }
    }

    // Helper extension on NaglfarWorldDirector via static call
    public static class NaglfarShipWaypointsHelper
    {
        // Kept minimal; waypoint fetch lives directly in NaglfarWorldDirector
    }

    [HarmonyPatch(typeof(ShipControlls), "Interact")]
    public static class Patch_ShipControlls_Interact_Naglfar
    {
        public static bool Prefix(ShipControlls __instance, Humanoid character, bool repeat, ref bool __result)
        {
            if (__instance == null || __instance.m_ship == null) return true;
            if (__instance.m_ship.GetComponent<NaglfarShipController>() != null)
            {
                __result = false;
                return false;
            }
            if (NaglfarBoardingChains.IsShipHarpooned(__instance.m_ship))
            {
                if (character != null && !repeat)
                {
                    character.Message(MessageHud.MessageType.Center, PiratesLocalization.Loc("$pir_msg_rudder_locked"));
                }
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ShipControlls), "GetHoverText")]
    public static class Patch_ShipControlls_Hover_Naglfar
    {
        public static bool Prefix(ShipControlls __instance, ref string __result)
        {
            if (__instance == null || __instance.m_ship == null) return true;
            if (__instance.m_ship.GetComponent<NaglfarShipController>() != null)
            {
                __result = "";
                return false;
            }
            if (NaglfarBoardingChains.IsShipHarpooned(__instance.m_ship))
            {
                __result = PiratesLocalization.Loc("$pir_rudder_locked_hover");
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Container), "Interact")]
    public static class Patch_Container_Interact_NaglfarCabinChest
    {
        public static bool Prefix(Container __instance, Humanoid character, bool hold, ref bool __result)
        {
            if (__instance == null) return true;
            NaglfarSupplyBarrel sbar = __instance.GetComponent<NaglfarSupplyBarrel>();
            if (sbar != null)
            {
                if (hold)
                {
                    __result = false;
                    return false;
                }
                sbar.RequestOpen();
                __result = true;
                return false;
            }

            NaglfarShipController ctrl = __instance.GetComponentInParent<NaglfarShipController>();
            if (ctrl == null) return true;
            if (__instance != ctrl.CabinChestContainer) return true;

            bool cabinOpen = (ctrl.NetView != null && ctrl.NetView.IsValid() &&
                              ctrl.NetView.GetZDO().GetInt(NaglfarShipController.ZdoKeyCabinOpen, 0) != 0);
            if (!cabinOpen)
            {
                if (character != null && !hold)
                {
                    character.Message(MessageHud.MessageType.Center, PiratesLocalization.Loc("$pir_msg_cabin_locked"));
                }
                __result = false;
                return false;
            }

            if (!hold)
            {
                ctrl.NotifyCabinChestTouched();
            }
            return true;
        }
    }

    /// <summary>
    /// Allows players standing anywhere on their docked boat (even high on an Ashlands Drakkar gunwale!) or swimming in the sea
    /// to press E on Naglfar's central Jacob's boarding ladder, and executes a clean physics-synced transfer that clears
    /// stale boat `m_lastAttachBody` / `m_lastGroundBody` references so Character.ApplyGroundForce NEVER yanks the player back toward their boat!
    /// </summary>
    [HarmonyPatch(typeof(Ladder), "Interact")]
    public static class Patch_Ladder_Interact_NaglfarWaterOnly
    {
        private static readonly System.Reflection.FieldInfo s_bodyField = AccessTools.Field(typeof(Character), "m_body");
        private static readonly System.Reflection.FieldInfo s_lastAttachBodyField = AccessTools.Field(typeof(Character), "m_lastAttachBody");
        private static readonly System.Reflection.FieldInfo s_lastGroundBodyField = AccessTools.Field(typeof(Character), "m_lastGroundBody");
        private static readonly System.Reflection.FieldInfo s_lastGroundTouchField = AccessTools.Field(typeof(Character), "m_lastGroundTouch");
        private static readonly System.Reflection.FieldInfo s_groundForceTimerField = AccessTools.Field(typeof(Character), "m_groundForceTimer");
        private static readonly System.Reflection.FieldInfo s_currentVelField = AccessTools.Field(typeof(Character), "m_currentVel");
        private static readonly System.Reflection.FieldInfo s_maxAirAltField = AccessTools.Field(typeof(Character), "m_maxAirAltitude");

        public static bool CanUseExteriorLadder(NaglfarShipController ctrl, Character ch)
        {
            if (ctrl == null || ch == null) return true;
            Player pl = ch as Player;
            if (pl != null)
            {
                Ship ps = NaglfarShipController.ResolvePlayerShip(pl);
                if (ps != null && ps != ctrl.ShipComponent)
                {
                    return true;
                }
            }
            Vector3 local = ctrl.WorldToDesignLocal(ch.transform.position);
            if (Mathf.Abs(local.x) > 10.90f || (Mathf.Abs(local.z) < 12.0f && local.y < NaglfarGalleonBuilder.MainDeckY - 0.12f))
            {
                return true;
            }
            return false;
        }

        public static bool Prefix(Ladder __instance, Humanoid character, ref bool __result)
        {
            if (__instance == null || character == null) return true;
            NaglfarShipController ctrl = __instance.GetComponentInParent<NaglfarShipController>();
            if (ctrl == null) return true;

            if (!CanUseExteriorLadder(ctrl, character) || __instance.m_targetPos == null)
            {
                __result = false;
                return false;
            }

            if (character.IsAttached())
            {
                character.AttachStop();
            }

            Vector3 dst = __instance.m_targetPos.position;
            Quaternion dstRot = __instance.m_targetPos.rotation;
            Vector3 dstVel = ctrl.GetHorizontalPointVelocity(dst);

            character.transform.position = dst;
            character.transform.rotation = dstRot;
            character.SetLookDir(__instance.m_targetPos.forward, 0f);

            Rigidbody body = s_bodyField != null ? (Rigidbody)s_bodyField.GetValue(character) : null;
            if (body != null && !body.isKinematic)
            {
                body.position = dst;
                body.rotation = dstRot;
                body.velocity = dstVel;
                body.angularVelocity = Vector3.zero;
            }

            if (s_lastAttachBodyField != null) s_lastAttachBodyField.SetValue(character, null);
            if (s_lastGroundBodyField != null) s_lastGroundBodyField.SetValue(character, ctrl.ShipBody);
            if (s_lastGroundTouchField != null) s_lastGroundTouchField.SetValue(character, 0f);
            if (s_groundForceTimerField != null) s_groundForceTimerField.SetValue(character, 0f);
            if (s_currentVelField != null) s_currentVelField.SetValue(character, Vector3.zero);
            if (s_maxAirAltField != null) s_maxAirAltField.SetValue(character, dst.y);

            NaglfarJumpTracker.MarkBoarded(character);
            Physics.SyncTransforms();

            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Ladder), "GetHoverText")]
    public static class Patch_Ladder_Hover_NaglfarWaterOnly
    {
        public static bool Prefix(Ladder __instance, ref string __result)
        {
            if (__instance == null || Player.m_localPlayer == null) return true;
            NaglfarShipController ctrl = __instance.GetComponentInParent<NaglfarShipController>();
            if (ctrl == null) return true;

            if (!Patch_Ladder_Interact_NaglfarWaterOnly.CanUseExteriorLadder(ctrl, Player.m_localPlayer))
            {
                __result = "";
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Prevents vanilla Ship.UpdateOwner (every 2s) and third-party network mods from reassigning Naglfar's ZDO ownership away from the server.
    /// </summary>
    [HarmonyPatch(typeof(Ship), "UpdateOwner")]
    public static class Patch_Ship_UpdateOwner_LockNaglfarToServer
    {
        public static bool Prefix(Ship __instance)
        {
            if (__instance != null && __instance.GetComponent<NaglfarShipController>() != null)
            {
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Handles Naglfar's OnboardTrigger cleanly without vanilla ZLog.Log("Player onboard / Player over board") console spam
    /// and ignores players who are steering or riding their own boat alongside Naglfar.
    /// </summary>
    [HarmonyPatch(typeof(Ship), "OnTriggerEnter")]
    public static class Patch_Ship_OnTriggerEnter_Naglfar
    {
        public static bool Prefix(Ship __instance, Collider collider)
        {
            if (__instance == null) return true;
            NaglfarShipController ctrl = __instance.GetComponent<NaglfarShipController>();
            if (ctrl == null) return true;

            ctrl.HandleTriggerEnter(collider);
            return false;
        }
    }

    [HarmonyPatch(typeof(Ship), "OnTriggerExit")]
    public static class Patch_Ship_OnTriggerExit_Naglfar
    {
        public static bool Prefix(Ship __instance, Collider collider)
        {
            if (__instance == null) return true;
            NaglfarShipController ctrl = __instance.GetComponent<NaglfarShipController>();
            if (ctrl == null) return true;

            ctrl.HandleTriggerExit(collider);
            return false;
        }
    }

    /// <summary>
    /// Tracks active Spacebar jumps & [E] boarding-ladder transfers so stair-crest slope glue and ship attach-position locking
    /// NEVER yank or clamp a jumping or newly boarded player!
    /// </summary>
    public static class NaglfarJumpTracker
    {
        private static readonly Dictionary<int, float> s_activeJumpStartById = new Dictionary<int, float>(16);
        private static readonly Dictionary<int, float> s_boardedStartById = new Dictionary<int, float>(16);

        public static void MarkJumped(Character ch)
        {
            if (ch == null) return;
            s_activeJumpStartById[ch.GetInstanceID()] = Time.time;
        }

        public static void MarkBoarded(Character ch)
        {
            if (ch == null) return;
            s_boardedStartById[ch.GetInstanceID()] = Time.time;
        }

        public static bool IsRecentlyBoarded(Character ch)
        {
            if (ch == null) return false;
            int id = ch.GetInstanceID();
            float startTime;
            if (!s_boardedStartById.TryGetValue(id, out startTime)) return false;
            if (Time.time - startTime > 0.80f)
            {
                s_boardedStartById.Remove(id);
                return false;
            }
            return true;
        }

        public static bool IsActivelyJumping(Character ch, bool isOnGround, float relVelY)
        {
            if (ch == null) return false;
            int id = ch.GetInstanceID();
            float startTime;
            if (!s_activeJumpStartById.TryGetValue(id, out startTime)) return false;

            float elapsed = Time.time - startTime;
            // Keep jump protection active across full 0.9s-1.2s Drakkar-to-Naglfar arcs and only clear after truly settling on flat ground!
            if (elapsed > 2.5f || (isOnGround && elapsed > 0.45f && Mathf.Abs(relVelY) <= 0.08f))
            {
                s_activeJumpStartById.Remove(id);
                return false;
            }
            return true;
        }

        public static bool HasRecentJumpWithin(Character ch, float windowSeconds)
        {
            if (ch == null) return false;
            float startTime;
            if (!s_activeJumpStartById.TryGetValue(ch.GetInstanceID(), out startTime)) return false;
            return (Time.time - startTime) <= windowSeconds;
        }

        public static void ClearAll()
        {
            s_activeJumpStartById.Clear();
            s_boardedStartById.Clear();
        }
    }

    [HarmonyPatch(typeof(Character), "ForceJump")]
    public static class Patch_Character_ForceJump_NaglfarTrack
    {
        public static void Postfix(Character __instance)
        {
            if (__instance != null && __instance.IsPlayer())
            {
                NaglfarJumpTracker.MarkJumped(__instance);
            }
        }
    }

    /// <summary>
    /// 1. Fixes vanilla Valheim's Character.ApplyGroundForce `m_lastAttachPos` rubberband bug:
    ///    Vanilla locks `m_lastAttachPos` on the very first frame you release WASD even while landing from a jump or decelerating from a sprint,
    ///    then yanks you backward at -10x speed (or hard-teleports `m_body.position` on non-owner clients!) to where your toe first grazed the ledge!
    ///    Clearing `m_lastAttachBody` until the player has genuinely come to rest (< 0.20 m/s relative speed, >= 0.75s after jumping) eliminates 100% of jump/landing teleports!
    /// 2. Preserves Naglfar's horizontal velocity frame whenever airborne or stepping across deck height levels.
    /// </summary>
    [HarmonyPatch(typeof(Character), "ApplyGroundForce")]
    public static class Patch_Character_ApplyGroundForce_NaglfarAirCarry
    {
        private static readonly System.Reflection.FieldInfo s_bodyField = AccessTools.Field(typeof(Character), "m_body");
        private static readonly System.Reflection.FieldInfo s_jumpTimerField = AccessTools.Field(typeof(Character), "m_jumpTimer");
        private static readonly System.Reflection.FieldInfo s_lastGroundBodyField = AccessTools.Field(typeof(Character), "m_lastGroundBody");
        private static readonly System.Reflection.FieldInfo s_lastAttachBodyField = AccessTools.Field(typeof(Character), "m_lastAttachBody");
        private static readonly System.Reflection.FieldInfo s_groundForceTimerField = AccessTools.Field(typeof(Character), "m_groundForceTimer");

        private static bool IsNearActiveNaglfar(Character ch, float maxDist)
        {
            if (ch == null) return false;
            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship == null || ship.IsSinking()) return false;
            return (ch.transform.position - ship.transform.position).sqrMagnitude <= (maxDist * maxDist);
        }

        private static bool ShouldSuppressShipAttachSnap(Character ch)
        {
            if (ch == null) return false;
            bool isShipActor = ch.IsPlayer() ||
                               ch.GetComponent<AdmiralMorgrimBossController>() != null ||
                               ch.GetComponent<NaglfarCrewMember>() != null;
            if (!isShipActor) return false;
            if (!ch.IsPlayer())
            {
                return IsNearActiveNaglfar(ch, 96f);
            }
            // Near Naglfar (whether on a harpooned boat, jumping across, or fighting on deck), NEVER allow vanilla m_lastAttachPos
            // to lock onto interpolated Ship transforms or rail edges and micro-teleport / -10x yank the player!
            if (IsNearActiveNaglfar(ch, 86f)) return true;
            if (!ch.IsOnGround()) return true;
            if (NaglfarJumpTracker.IsRecentlyBoarded(ch)) return true;

            float jumpTimer = s_jumpTimerField != null ? (float)s_jumpTimerField.GetValue(ch) : 2f;
            if (jumpTimer < 1.35f) return true;

            Rigidbody body = s_bodyField != null ? (Rigidbody)s_bodyField.GetValue(ch) : null;
            if (body == null) return false;

            Rigidbody groundBody = s_lastGroundBodyField != null ? (Rigidbody)s_lastGroundBodyField.GetValue(ch) : null;
            Vector3 refVel = (groundBody != null && !groundBody.isKinematic)
                ? groundBody.GetPointVelocity(body.position)
                : Vector3.zero;
            Vector3 rel = body.velocity - refVel;
            if (NaglfarJumpTracker.IsActivelyJumping(ch, true, rel.y)) return true;

            Vector3 horizRel = new Vector3(rel.x, 0f, rel.z);
            // Suppress m_lastAttachPos locking while still landing, climbing, or decelerating (> 0.20 m/s horizontal or > 0.20 m/s vertical)
            return horizRel.sqrMagnitude > 0.04f || Mathf.Abs(rel.y) > 0.20f;
        }

        public static void Prefix(Character __instance)
        {
            if (__instance == null) return;
            if (s_lastAttachBodyField != null && ShouldSuppressShipAttachSnap(__instance))
            {
                s_lastAttachBodyField.SetValue(__instance, null);
            }
        }

        public static void Postfix(Character __instance, ref Vector3 vel)
        {
            if (__instance == null) return;
            if (s_lastAttachBodyField != null && ShouldSuppressShipAttachSnap(__instance))
            {
                s_lastAttachBodyField.SetValue(__instance, null);
            }

            bool isRelevant = __instance.IsPlayer() ||
                              __instance.GetComponent<NaglfarCrewMember>() != null ||
                              __instance.GetComponent<AdmiralMorgrimBossController>() != null;
            if (!isRelevant) return;

            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship == null || ship.IsSinking() || ship.ShipBody == null) return;

            Player pl = __instance as Player;
            if (pl != null)
            {
                Ship ps = NaglfarShipController.ResolvePlayerShip(pl);
                if (ps != null && ps != ship.ShipComponent) return;
            }
            else
            {
                NaglfarCrewMember cm = __instance.GetComponent<NaglfarCrewMember>();
                if (cm != null && (cm.HasAssignedBoat || cm.IsWaterPursuitDeployed)) return;
                SalazarWaterRunner runner = __instance.GetComponent<SalazarWaterRunner>();
                if (runner != null && (runner.IsOnOpenWater || runner.IsLeapingOrPending)) return;
            }

            if (!ship.IsPointInsideOnboardVolume(__instance.transform.position)) return;

            if (__instance.InNumShipVolumes <= 0)
            {
                __instance.InNumShipVolumes = 1;
            }

            Rigidbody lastBody = s_lastGroundBodyField != null ? (Rigidbody)s_lastGroundBodyField.GetValue(__instance) : null;
            float gfTimer = s_groundForceTimerField != null ? (float)s_groundForceTimerField.GetValue(__instance) : 0f;
            bool vanillaAddedGroundVel = __instance.IsOnGround() && lastBody != null && gfTimer <= 0f;
            if (!vanillaAddedGroundVel)
            {
                vel += ship.GetHorizontalPointVelocity(__instance.transform.position);
            }
            else if (lastBody != ship.ShipBody && !lastBody.isKinematic)
            {
                Vector3 otherVel = lastBody.GetPointVelocity(__instance.transform.position);
                otherVel.y = 0f;
                vel += (ship.GetHorizontalPointVelocity(__instance.transform.position) - otherVel);
            }
        }
    }

    /// <summary>
    /// Fixes two vanilla Valheim mid-jump micro-teleport bugs when jumping between a boat gunwale and Naglfar's rail/deck:
    /// 1. Vanilla Character.OnCollisionStay only ignores contacts for 0.10s, flips negative overhang normals (`normal.y *= -1`),
    ///    and accepts any 84-degree vertical wall (`abs(normal.y) > 0.1`) as ground — setting `IsOnGround() = true` mid-jump,
    ///    chopping upward `vel.y` to 3.0 m/s, and firing a 20 m/s ground `VelocityChange` snap against the wall normal!
    /// 2. Vanilla Character.UpdateBodyFriction sets `frictionCombine = Maximum` (0.8 friction), making grazed rails grab the capsule.
    /// </summary>
    [HarmonyPatch(typeof(Character), "OnCollisionStay")]
    public static class Patch_Character_OnCollisionStay_NaglfarJumpGlide
    {
        private static readonly System.Reflection.FieldInfo s_bodyField = AccessTools.Field(typeof(Character), "m_body");
        private static readonly System.Reflection.FieldInfo s_jumpTimerField = AccessTools.Field(typeof(Character), "m_jumpTimer");
        private static readonly System.Reflection.FieldInfo s_colliderField = AccessTools.Field(typeof(Character), "m_collider");

        public static bool Prefix(Character __instance, Collision __0)
        {
            if (__instance == null || __0 == null || !__instance.IsPlayer()) return true;

            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship == null || ship.IsSinking()) return true;

            Vector3 charPos = __instance.transform.position;
            if ((charPos - ship.transform.position).sqrMagnitude > 5776f) return true; // > 76m

            float jumpTimer = s_jumpTimerField != null ? (float)s_jumpTimerField.GetValue(__instance) : 2f;
            bool recentJump = (jumpTimer < 1.25f) || NaglfarJumpTracker.HasRecentJumpWithin(__instance, 1.35f);
            if (!recentJump) return true;

            Rigidbody body = s_bodyField != null ? (Rigidbody)s_bodyField.GetValue(__instance) : null;
            float shipVy = (ship.ShipBody != null && !ship.ShipBody.isKinematic) ? ship.ShipBody.velocity.y : 0f;
            float relVy = (body != null && !body.isKinematic) ? (body.velocity.y - shipVy) : 0f;

            // During initial upward takeoff (first 0.22s while rising fast), never let a brushed gunwale lip re-ground & chop jump height!
            if (jumpTimer < 0.22f && relVy > 0.65f)
            {
                return false;
            }

            CapsuleCollider cap = s_colliderField != null ? (CapsuleCollider)s_colliderField.GetValue(__instance) : null;
            float maxFootHeight = (cap != null ? cap.radius : 0.5f) * 0.72f; // strictly bottom foot hemisphere (~0.36m), not waist/shins!

            int contactCount = __0.contactCount;
            bool hasTrueWalkableFootContact = false;
            for (int i = 0; i < contactCount; i++)
            {
                ContactPoint cp = __0.GetContact(i);
                float dy = cp.point.y - charPos.y;
                // Require a genuinely walkable foot surface (<= ~58 deg slope under the boots; NEVER 70-90 deg vertical walls or grazed shin edges!)
                if ((cp.normal.y >= 0.52f && dy <= maxFootHeight) ||
                    (dy <= 0.20f && Mathf.Abs(cp.normal.y) >= 0.68f && relVy <= 0.25f))
                {
                    hasTrueWalkableFootContact = true;
                    break;
                }
            }

            if (!hasTrueWalkableFootContact)
            {
                // Pure vertical rail, hull side, or underside lip grazed mid-jump: glide smoothly without triggering false ground VelocityChange snaps!
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Character), "UpdateBodyFriction")]
    public static class Patch_Character_UpdateBodyFriction_NaglfarGlide
    {
        private static readonly System.Reflection.FieldInfo s_colliderField = AccessTools.Field(typeof(Character), "m_collider");
        private static readonly System.Reflection.FieldInfo s_jumpTimerField = AccessTools.Field(typeof(Character), "m_jumpTimer");

        public static void Postfix(Character __instance)
        {
            if (__instance == null || !__instance.IsPlayer() || __instance.IsDead()) return;
            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship == null || ship.IsSinking()) return;
            if ((__instance.transform.position - ship.transform.position).sqrMagnitude > 5776f) return;

            float jumpTimer = s_jumpTimerField != null ? (float)s_jumpTimerField.GetValue(__instance) : 2f;
            if (!__instance.IsOnGround() || jumpTimer < 1.15f || NaglfarJumpTracker.HasRecentJumpWithin(__instance, 1.15f))
            {
                CapsuleCollider cap = s_colliderField != null ? (CapsuleCollider)s_colliderField.GetValue(__instance) : null;
                if (cap != null && cap.material != null)
                {
                    cap.material.frictionCombine = PhysicsMaterialCombine.Minimum;
                }
            }
        }
    }

    /// <summary>
    /// Eliminates stair-crest ski-jump airtime when sprinting ON FOOT up or down Naglfar's 6 deck staircases
    /// (strictly bypassed whenever the player pressed Spacebar to jump!), while carrying airborne characters smoothly with the ship.
    /// </summary>
    [HarmonyPatch(typeof(Character), "UpdateWalking")]
    public static class Patch_Character_UpdateWalking_NaglfarStairAndAirFix
    {
        private static readonly System.Reflection.FieldInfo s_bodyField = AccessTools.Field(typeof(Character), "m_body");
        private static readonly System.Reflection.FieldInfo s_jumpTimerField = AccessTools.Field(typeof(Character), "m_jumpTimer");
        private static readonly System.Reflection.FieldInfo s_lastGroundTouchField = AccessTools.Field(typeof(Character), "m_lastGroundTouch");
        private static readonly System.Reflection.FieldInfo s_lastGroundBodyField = AccessTools.Field(typeof(Character), "m_lastGroundBody");
        private static readonly Dictionary<int, Vector3> s_prevShipVelById = new Dictionary<int, Vector3>(32);
        private static int s_cleanupTick;

        public static void Postfix(Character __instance)
        {
            if (__instance == null) return;
            bool isRelevant = __instance.IsPlayer() ||
                              __instance.GetComponent<NaglfarCrewMember>() != null ||
                              __instance.GetComponent<AdmiralMorgrimBossController>() != null;
            if (!isRelevant) return;

            s_cleanupTick++;
            if (s_cleanupTick >= 2500)
            {
                s_cleanupTick = 0;
                s_prevShipVelById.Clear();
                NaglfarJumpTracker.ClearAll();
            }

            int id = __instance.GetInstanceID();
            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship == null || ship.IsSinking() || ship.ShipBody == null)
            {
                s_prevShipVelById.Remove(id);
                return;
            }

            Player pl = __instance as Player;
            if (pl != null)
            {
                Ship ps = NaglfarShipController.ResolvePlayerShip(pl);
                if (ps != null && ps != ship.ShipComponent)
                {
                    s_prevShipVelById.Remove(id);
                    return;
                }
            }
            else
            {
                NaglfarCrewMember cm = __instance.GetComponent<NaglfarCrewMember>();
                SalazarWaterRunner runner = __instance.GetComponent<SalazarWaterRunner>();
                if ((cm != null && (cm.HasAssignedBoat || cm.IsWaterPursuitDeployed)) || (runner != null && (runner.IsOnOpenWater || runner.IsLeapingOrPending)))
                {
                    s_prevShipVelById.Remove(id);
                    return;
                }
            }

            Vector3 pos = __instance.transform.position;
            if (!ship.IsPointInsideOnboardVolume(pos))
            {
                s_prevShipVelById.Remove(id);
                return;
            }

            Rigidbody body = s_bodyField != null ? (Rigidbody)s_bodyField.GetValue(__instance) : null;
            if (body == null || body.isKinematic) return;

            // Use pure horizontal translation + yaw velocity (ZERO vertical pitch/roll lever-arm whip!)
            Vector3 shipHorizVel = ship.GetHorizontalPointVelocity(pos);
            float shipVertVel = !ship.ShipBody.isKinematic ? ship.ShipBody.velocity.y : 0f;

            Vector3 prevShipHorizVel;
            bool hadPrev = s_prevShipVelById.TryGetValue(id, out prevShipHorizVel);
            s_prevShipVelById[id] = shipHorizVel;

            bool onGround = __instance.IsOnGround();

            // 1. If genuinely airborne (e.g. player pressed Jump), propagate horizontal delta-V of the moving/turning ship 1:1
            if (!onGround && hadPrev)
            {
                Vector3 deltaShip = shipHorizVel - prevShipHorizVel;
                if (deltaShip.sqrMagnitude > 0.00001f && deltaShip.sqrMagnitude < 25f)
                {
                    body.velocity += deltaShip;
                }
            }

            // 2. Keep sprinting players glued smoothly across all 6 staircase top crests ONLY when running ON FOOT (NEVER during a Spacebar jump!)
            if (pl != null && !pl.IsAttached())
            {
                Vector3 v = body.velocity;
                float relVy = v.y - shipVertVel;
                bool activelyJumping = NaglfarJumpTracker.IsActivelyJumping(__instance, onGround, relVy);
                float jumpTimer = s_jumpTimerField != null ? (float)s_jumpTimerField.GetValue(__instance) : 1f;

                if (onGround && !activelyJumping && jumpTimer > 0.85f)
                {
                    float deckTopY;
                    float downDirZ;
                    bool onUpperFlat;
                    if (ship.TryGetStairCrestInfo(pos, out deckTopY, out downDirZ, out onUpperFlat))
                    {
                        Vector3 localPos = ship.WorldToDesignLocal(pos);
                        Vector3 relHoriz = new Vector3(v.x - shipHorizVel.x, 0f, v.z - shipHorizVel.z);
                        float localVelZ = Vector3.Dot(relHoriz, ship.transform.forward);
                        float climbSpeed = -localVelZ * downDirZ;

                        if (climbSpeed > 0.25f && (onUpperFlat || localPos.y >= deckTopY - 0.14f))
                        {
                            if (v.y > shipVertVel + 0.06f)
                            {
                                v.y = shipVertVel - 0.25f;
                                body.velocity = v;
                            }
                            if (s_lastGroundTouchField != null) s_lastGroundTouchField.SetValue(__instance, 0f);
                            if (s_lastGroundBodyField != null) s_lastGroundBodyField.SetValue(__instance, ship.ShipBody);
                        }
                        else if (climbSpeed < -1.2f && !onUpperFlat)
                        {
                            float downSpeed = -climbSpeed;
                            float targetVy = shipVertVel - downSpeed * 0.58f - 0.30f;
                            if (v.y > targetVy)
                            {
                                v.y = targetVy;
                                body.velocity = v;
                            }
                            if (s_lastGroundTouchField != null) s_lastGroundTouchField.SetValue(__instance, 0f);
                            if (s_lastGroundBodyField != null) s_lastGroundBodyField.SetValue(__instance, ship.ShipBody);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Prevents Valheim's 38-degree slope-slide trigger from ever pulling players backward on Naglfar's stairs, shroud rungs, bowsprit,
    /// OR on the curved 40-50 degree wooden gunwales/ribs of a docked Ashlands Drakkar / Longship alongside Naglfar!
    /// </summary>
    [HarmonyPatch(typeof(Character), "GetSlideAngle")]
    public static class Patch_Character_GetSlideAngle_NaglfarNoStairSlide
    {
        public static void Postfix(Character __instance, ref float __result)
        {
            if (__instance == null || !__instance.IsPlayer()) return;
            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship == null || ship.IsSinking()) return;

            Vector3 pos = __instance.transform.position;
            if (ship.IsPointInsideOnboardVolume(pos) || (pos - ship.transform.position).sqrMagnitude <= 4624f)
            {
                __result = 80f;
            }
        }
    }

    /// <summary>
    /// Fixes vanilla Valheim's 1-frame ~1.0m camera/character snap on ALL ships (VikingShip, VikingShip_Ashlands, Karve, Raft & Naglfar):
    /// In vanilla GameCamera.GetOffsetedEyePos(), when `GetStandingOnShip() != null || IsAttached()` is true, Valheim returns raw
    /// `localPlayer.transform.position`, whereas the instant `IsOnGround()` becomes false (every jump, stair crest, bench/rib step, or ship-to-ship leap!)
    /// `GetStandingOnShip()` returns null and GameCamera hard-switches in 1 single frame to `m_playerPos` (which trails ~0.8-1.2m behind while running!),
    /// then hard-snaps ~0.8-1.2m forward again on landing!
    /// Carrying `m_playerPos` and `m_playerVel` smoothly in the active ship's local frame during UpdateBaseOffset and always reading `m_playerPos`
    /// in GetOffsetedEyePos gives 0.000mm sailing/wave lag AND 100% C1-continuous, snap-free running, stair sprinting, and ship-to-ship jumping!
    /// </summary>
    public static class SmoothShipCameraTracker
    {
        internal static readonly System.Reflection.FieldInfo PlayerPosField = AccessTools.Field(typeof(GameCamera), "m_playerPos");
        internal static readonly System.Reflection.FieldInfo PlayerVelField = AccessTools.Field(typeof(GameCamera), "m_playerVel");

        private static Ship s_lastShip;
        private static float s_airborneHoldTimer;
        private static Transform s_prevRefTransform;
        private static Transform s_currentRefTransform;
        private static Vector3 s_prevLocalPos;
        private static Vector3 s_prevLocalVel;
        private static Vector3 s_prevWorldPos;
        private static Vector3 s_lastFrameRefVel;
        private static bool s_hasPrevLocal;

        public static void Reset()
        {
            s_lastShip = null;
            s_airborneHoldTimer = 0f;
            s_prevRefTransform = null;
            s_currentRefTransform = null;
            s_hasPrevLocal = false;
            s_lastFrameRefVel = Vector3.zero;
        }

        private static Transform ResolveReferenceTransform(Player player, float dt)
        {
            if (player == null) return null;

            if (player.IsAttached())
            {
                Ship ctrlShip = player.GetControlledShip();
                if (ctrlShip != null)
                {
                    s_lastShip = ctrlShip;
                    s_airborneHoldTimer = 0f;
                    return ctrlShip.transform;
                }
                Transform att = player.GetAttachPoint();
                if (att != null)
                {
                    Ship attShip = att.GetComponentInParent<Ship>();
                    if (attShip != null)
                    {
                        s_lastShip = attShip;
                        s_airborneHoldTimer = 0f;
                        return attShip.transform;
                    }
                    return att;
                }
            }

            Ship standing = player.GetStandingOnShip();
            if (standing != null)
            {
                s_lastShip = standing;
                s_airborneHoldTimer = 0f;
                return standing.transform;
            }

            if (s_lastShip != null)
            {
                s_airborneHoldTimer += dt;
                if ((player.InNumShipVolumes > 0 || s_airborneHoldTimer < 1.25f) &&
                    (player.transform.position - s_lastShip.transform.position).sqrMagnitude <= 12100f)
                {
                    return s_lastShip.transform;
                }
                s_lastShip = null;
            }

            s_airborneHoldTimer = 0f;
            return null;
        }

        public static void OnPreUpdateBaseOffset(GameCamera cam, Player player, float dt)
        {
            if (cam == null || player == null || PlayerPosField == null || PlayerVelField == null) return;

            Transform refTf = ResolveReferenceTransform(player, dt);
            s_currentRefTransform = refTf;

            if (s_hasPrevLocal && s_prevRefTransform != null)
            {
                Vector3 movedWorldPos = s_prevRefTransform.TransformPoint(s_prevLocalPos);
                if (dt > 0.0001f)
                {
                    s_lastFrameRefVel = (movedWorldPos - s_prevWorldPos) / dt;
                }

                Vector3 prevRelWorldVel = s_prevRefTransform.TransformDirection(s_prevLocalVel);
                if (refTf == s_prevRefTransform)
                {
                    PlayerPosField.SetValue(cam, movedWorldPos);
                    PlayerVelField.SetValue(cam, prevRelWorldVel);
                }
                else if (refTf == null)
                {
                    // Seamless C1 velocity handoff when leaping from a moving ship onto land or open sea!
                    PlayerPosField.SetValue(cam, movedWorldPos);
                    PlayerVelField.SetValue(cam, prevRelWorldVel + s_lastFrameRefVel);
                }
                else
                {
                    // Seamless C1 velocity handoff when leaping from one ship (e.g. Ashlands Drakkar) onto another (Naglfar)!
                    Rigidbody newRb = refTf.GetComponentInParent<Rigidbody>();
                    Vector3 newShipVel = (newRb != null && !newRb.isKinematic) ? newRb.GetPointVelocity(movedWorldPos) : Vector3.zero;
                    PlayerPosField.SetValue(cam, movedWorldPos);
                    PlayerVelField.SetValue(cam, (prevRelWorldVel + s_lastFrameRefVel) - newShipVel);
                }
            }
            else if (refTf != null)
            {
                // Entering a ship frame from world space (e.g. jumping from land/water onto a moving ship): convert world vel to ship-relative vel!
                Vector3 curPos = (Vector3)PlayerPosField.GetValue(cam);
                Vector3 curVel = (Vector3)PlayerVelField.GetValue(cam);
                Rigidbody newRb = refTf.GetComponentInParent<Rigidbody>();
                Vector3 newShipVel = (newRb != null && !newRb.isKinematic) ? newRb.GetPointVelocity(curPos) : Vector3.zero;
                PlayerVelField.SetValue(cam, curVel - newShipVel);
            }
        }

        public static void OnPostUpdateBaseOffset(GameCamera cam, Player player)
        {
            if (cam == null || player == null || PlayerPosField == null || PlayerVelField == null) return;

            Transform refTf = s_currentRefTransform;
            if (refTf != null)
            {
                Vector3 newPos = (Vector3)PlayerPosField.GetValue(cam);
                Vector3 newVel = (Vector3)PlayerVelField.GetValue(cam);
                s_prevRefTransform = refTf;
                s_prevWorldPos = newPos;
                s_prevLocalPos = refTf.InverseTransformPoint(newPos);
                s_prevLocalVel = refTf.InverseTransformDirection(newVel);
                s_hasPrevLocal = true;
            }
            else
            {
                s_prevRefTransform = null;
                s_hasPrevLocal = false;
                s_lastFrameRefVel = Vector3.zero;
            }
        }
    }

    [HarmonyPatch(typeof(GameCamera), "UpdateBaseOffset")]
    public static class Patch_GameCamera_UpdateBaseOffset_SmoothShip
    {
        public static void Prefix(GameCamera __instance, Player __0, float __1)
        {
            SmoothShipCameraTracker.OnPreUpdateBaseOffset(__instance, __0, __1);
        }

        public static void Postfix(GameCamera __instance, Player __0)
        {
            SmoothShipCameraTracker.OnPostUpdateBaseOffset(__instance, __0);
        }
    }

    [HarmonyPatch(typeof(GameCamera), "GetOffsetedEyePos")]
    public static class Patch_GameCamera_GetOffsetedEyePos_SmoothShip
    {
        public static void Postfix(GameCamera __instance, ref Vector3 __result)
        {
            if (__instance == null || SmoothShipCameraTracker.PlayerPosField == null) return;
            Player localPlayer = Player.m_localPlayer;
            if (localPlayer == null) return;

            // Whenever vanilla bypassed m_playerPos (because GetStandingOnShip() != null || IsAttached()),
            // replace raw localPlayer.transform.position with our ship-frame-carried m_playerPos so jumping/landing NEVER snaps!
            if (localPlayer.GetStandingOnShip() != null || localPlayer.IsAttached())
            {
                Vector3 smoothPos = (Vector3)SmoothShipCameraTracker.PlayerPosField.GetValue(__instance);
                __result += (smoothPos - localPlayer.transform.position);
            }
        }
    }

    /// <summary>
    /// Keeps anyone standing inside Naglfar's Lower Hold or Sunken Admiral's Cabin completely dry
    /// even when storm ocean waves surge beneath or past the hull exterior.
    /// </summary>
    [HarmonyPatch(typeof(Character), "SetLiquidLevel")]
    public static class Patch_Character_SetLiquidLevel_NaglfarDryInterior
    {
        public static void Prefix(Character __instance, ref float level)
        {
            if (__instance == null || level <= -9000f) return;
            NaglfarShipController nag = NaglfarWorldDirector.ActiveShip;
            if (nag == null || nag.IsSinking()) return;
            if (nag.IsPointInsideProtectedInterior(__instance.transform.position))
            {
                level = -10000f;
            }
        }
    }

    [HarmonyPatch(typeof(Character), "UpdateWater")]
    public static class Patch_Character_UpdateWater_NaglfarDryInterior
    {
        public static void Prefix(Character __instance)
        {
            if (__instance == null) return;
            NaglfarShipController nag = NaglfarWorldDirector.ActiveShip;
            if (nag == null || nag.IsSinking()) return;
            if (nag.IsPointInsideProtectedInterior(__instance.transform.position) && __instance.GetLiquidLevel() > -9000f)
            {
                __instance.SetLiquidLevel(-10000f, LiquidType.Water, null);
            }
        }
    }
}
