using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;

namespace DvergrCasino
{
    public enum CasinoNpcRole
    {
        Vegasir = 0,  // 1st Floor: Casino Owner & Chip Cashier
        Croupir = 1,  // 2nd Floor: Head Croupier (opens Roulette / comments on wins)
        Hazardor = 2  // 3rd Floor: Sacred Idol Merchant (Blessed & Destruction Idols)
    }

    /// <summary>
    /// Forwards [E] Hover & Interact calls from the counter-friendly child hitbox to the parent CasinoNpcController.
    /// </summary>
    public class CasinoNpcHitboxForwarder : MonoBehaviour, Interactable, Hoverable
    {
        public CasinoNpcController Owner;

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            return Owner != null && Owner.Interact(user, hold, alt);
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            return Owner != null && Owner.UseItem(user, item);
        }

        public string GetHoverText()
        {
            return Owner != null ? Owner.GetHoverText() : "";
        }

        public string GetHoverName()
        {
            return Owner != null ? Owner.GetHoverName() : "";
        }

        public float GetHoverOffset()
        {
            return 0f;
        }
    }

    /// <summary>
    /// Peaceful, immortal, distinct-outfitted Dvergr NPCs for all 3 floors of the Casino:
    /// - Vegasir (1F, DvergerMageSupport golden-emerald suit)
    /// - Croupir (2F, DvergerMageIce sapphire croupier suit)
    /// - Hazardor (3F, DvergerMageFire crimson idol-keeper suit)
    /// </summary>
    public class CasinoNpcController : MonoBehaviour, Interactable, Hoverable
    {
        public const string PrefabVegasir = "CasinoNPC_Vegasir";
        public const string PrefabCroupir = "CasinoNPC_Croupir";
        public const string PrefabHazardor = "CasinoNPC_Hazardor";

        private static readonly List<CasinoNpcController> s_liveNpcs = new List<CasinoNpcController>();
        private static readonly FieldInfo s_humRightItemField = AccessTools.Field(typeof(Humanoid), "m_rightItem");
        private static readonly FieldInfo s_humLeftItemField = AccessTools.Field(typeof(Humanoid), "m_leftItem");
        private static readonly FieldInfo s_humHiddenRightItemField = AccessTools.Field(typeof(Humanoid), "m_hiddenRightItem");
        private static readonly FieldInfo s_humHiddenLeftItemField = AccessTools.Field(typeof(Humanoid), "m_hiddenLeftItem");
        private static readonly FieldInfo s_humAmmoItemField = AccessTools.Field(typeof(Humanoid), "m_ammoItem");

        private static readonly FieldInfo s_visRightInstField = AccessTools.Field(typeof(VisEquipment), "m_rightItemInstance");
        private static readonly FieldInfo s_visLeftInstField = AccessTools.Field(typeof(VisEquipment), "m_leftItemInstance");
        private static readonly FieldInfo s_visRightBackInstField = AccessTools.Field(typeof(VisEquipment), "m_rightBackItemInstance");
        private static readonly FieldInfo s_visLeftBackInstField = AccessTools.Field(typeof(VisEquipment), "m_leftBackItemInstance");
        private static readonly MethodInfo s_visSetRightVisualMethod =
            AccessTools.Method(typeof(VisEquipment), "SetRightItemVisual", new Type[] { typeof(int), typeof(int) });

        private static readonly int s_zdoRightBackHash = StringExtensionMethods.GetStableHashCode("RightBackItem");
        private static readonly int s_zdoLeftBackHash = StringExtensionMethods.GetStableHashCode("LeftBackItem");

        public CasinoNpcRole Role = CasinoNpcRole.Vegasir;
        private Vector3 m_anchorPos;
        private Quaternion m_anchorRot;
        private bool m_anchorCaptured;
        private bool m_alignedToDome;
        private Animator m_cachedAnimator;
        private ZSyncAnimation m_cachedZAnim;
        private bool m_snappedToFloor;
        private float m_animCalmResetTimer;
        private bool m_disarmingNow;

        private float m_barkTimer;
        private int m_barkIndex;
        private CasinoNoticeBoardInteractable m_spawnedNoticeBoard;

        private void Awake()
        {
            StripIncompatibleVanillaNpcComponents(gameObject);
            InferRoleFromName();
            m_cachedAnimator = GetComponentInChildren<Animator>(true);
            m_cachedZAnim = GetComponent<ZSyncAnimation>();
            Humanoid hum = GetComponent<Humanoid>();
            if (hum != null) SanitizeHumanoidItemPools(hum);
            ConfigureStationaryPeacefulCharacter();
            DisarmAndClearWeapons();
            ForceCalmIdleAnimation(true);
            EnsureInteractionHitboxAndAura();
            m_barkTimer = UnityEngine.Random.Range(6f, 14f);
        }

        private void Start()
        {
            m_anchorPos = transform.position;
            m_anchorRot = transform.rotation;
            m_anchorCaptured = true;
            ConfigureStationaryPeacefulCharacter();
            TrySnapAnchorToFloor();
            UpdateLockedStraightRotation();
            DisarmAndClearWeapons();
            ForceCalmIdleAnimation(true);

            if (EnemyHud.instance != null)
            {
                Character ch = GetComponent<Character>();
                if (ch != null) EnemyHud.instance.RemoveCharacterHud(ch);
            }
        }

        private void OnEnable()
        {
            if (!s_liveNpcs.Contains(this))
            {
                s_liveNpcs.Add(this);
            }
        }

        private void OnDisable()
        {
            s_liveNpcs.Remove(this);
        }

        private void OnDestroy()
        {
            s_liveNpcs.Remove(this);
            if (m_spawnedNoticeBoard != null)
            {
                UnityEngine.Object.Destroy(m_spawnedNoticeBoard.gameObject);
                m_spawnedNoticeBoard = null;
            }
        }

        private void Update()
        {
            if (!m_snappedToFloor)
            {
                TrySnapAnchorToFloor();
            }

            if (Role == CasinoNpcRole.Hazardor && m_anchorCaptured && m_spawnedNoticeBoard == null)
            {
                EnsureHazardorCompanionNoticeBoard();
            }

            if (m_anchorCaptured)
            {
                if ((transform.position - m_anchorPos).sqrMagnitude > 0.0004f)
                {
                    transform.position = m_anchorPos;
                }
            }

            // Guarantee NPC Animator never drifts into a walk/fall loop and keep hands unarmed (also clearing stale ZDO state!)
            m_animCalmResetTimer -= Time.deltaTime;
            bool syncZdoNow = false;
            if (m_animCalmResetTimer <= 0f)
            {
                m_animCalmResetTimer = 1.2f;
                syncZdoNow = true;
                DisarmAndClearWeapons();
            }
            ForceCalmIdleAnimation(syncZdoNow);

            // Strictly locked straight forward — never turn toward players so co-op never causes rotation twitching
            UpdateLockedStraightRotation();

            Player local = Player.m_localPlayer;
            if (local == null)
            {
                return;
            }

            float dy = Mathf.Abs(local.transform.position.y - transform.position.y);
            float dist = Vector3.Distance(local.transform.position, transform.position);

            if (dy < 2.6f && dist < 6.5f)
            {
                m_barkTimer -= Time.deltaTime;
                if (m_barkTimer <= 0f)
                {
                    m_barkTimer = UnityEngine.Random.Range(19f, 28f);
                    SayAmbientBark();
                }
            }
        }

        private void LateUpdate()
        {
            if (m_anchorCaptured)
            {
                transform.rotation = m_anchorRot;
            }
        }

        private void UpdateLockedStraightRotation()
        {
            if (!m_alignedToDome)
            {
                Vector3 refPos = m_anchorCaptured ? m_anchorPos : transform.position;
                CasinoSanctuaryDome nearestDome = CasinoSanctuaryDome.GetNearestActiveDome(refPos);
                if (nearestDome != null && (nearestDome.transform.position - refPos).sqrMagnitude < 42f * 42f)
                {
                    Vector3 straightDir;
                    if (Role == CasinoNpcRole.Vegasir)
                    {
                        // Preserve Vegasir's exact approved facing in the NE cashier booth
                        straightDir = -nearestDome.transform.forward;
                    }
                    else
                    {
                        // Hazardor (NW corner) and Croupir (SE corner) face radially inward toward the hall center
                        straightDir = nearestDome.transform.position - refPos;
                        straightDir.y = 0f;
                        if (straightDir.sqrMagnitude < 0.25f)
                        {
                            straightDir = -nearestDome.transform.forward;
                        }
                    }
                    straightDir.y = 0f;
                    if (straightDir.sqrMagnitude > 0.001f)
                    {
                        m_anchorRot = Quaternion.LookRotation(straightDir.normalized, Vector3.up);
                        m_alignedToDome = true;
                    }
                }
                else if (m_anchorCaptured)
                {
                    Vector3 flat = m_anchorRot * Vector3.forward;
                    flat.y = 0f;
                    if (flat.sqrMagnitude > 0.001f)
                    {
                        m_anchorRot = Quaternion.LookRotation(flat.normalized, Vector3.up);
                    }
                }
            }

            if (m_anchorCaptured)
            {
                transform.rotation = m_anchorRot;
                ZNetView nv = GetComponent<ZNetView>();
                if (nv != null && nv.IsValid() && nv.IsOwner())
                {
                    ZDO zdo = nv.GetZDO();
                    if (zdo != null && Quaternion.Angle(zdo.GetRotation(), m_anchorRot) > 0.5f)
                    {
                        zdo.SetRotation(m_anchorRot);
                    }
                }
            }
        }

        private void InferRoleFromName()
        {
            string n = gameObject.name ?? "";
            if (n.IndexOf("Croupir", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Role = CasinoNpcRole.Croupir;
            }
            else if (n.IndexOf("Hazardor", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Role = CasinoNpcRole.Hazardor;
            }
            else
            {
                Role = CasinoNpcRole.Vegasir;
            }
        }

        private void ConfigureStationaryPeacefulCharacter()
        {
            Character ch = GetComponent<Character>();
            if (ch != null)
            {
                ch.m_name = GetTitleToken();
                ch.m_faction = Character.Faction.Players;
                ch.m_boss = false;
                ch.m_health = 999999f;
                ch.m_speed = 0f;
                ch.m_walkSpeed = 0f;
                ch.m_runSpeed = 0f;
                ch.m_turnSpeed = 0f;
            }

            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                // Safe to keep kinematic because Patch_Character_CustomFixedUpdate_CasinoNpc skips Character.UpdateMotion!
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.constraints = RigidbodyConstraints.FreezeAll;
            }
        }

        private void TrySnapAnchorToFloor()
        {
            int mask = LayerMask.GetMask("piece", "Default", "static_solid", "terrain");
            if (mask == 0) return;

            Vector3 origin = (m_anchorCaptured ? m_anchorPos : transform.position) + Vector3.up * 0.85f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 2.2f, mask, QueryTriggerInteraction.Ignore);
            if (hits != null && hits.Length > 0)
            {
                float bestY = float.MinValue;
                bool found = false;
                for (int i = 0; i < hits.Length; i++)
                {
                    if (hits[i].collider == null) continue;
                    if (hits[i].collider.transform.IsChildOf(transform)) continue;
                    if (hits[i].point.y > bestY)
                    {
                        bestY = hits[i].point.y;
                        found = true;
                    }
                }
                if (found)
                {
                    m_anchorPos = new Vector3(origin.x, bestY, origin.z);
                    transform.position = m_anchorPos;
                    m_snappedToFloor = true;
                }
            }
        }

        private void EnsureHazardorCompanionNoticeBoard()
        {
            if (m_spawnedNoticeBoard != null || !gameObject.activeInHierarchy) return;
            ZNetView nv = GetComponent<ZNetView>();
            if (nv != null && !nv.IsValid()) return;

            // Determine facing direction toward approaching players (toward Casino hall center if inside dome, else NPC anchor forward)
            Vector3 frontDir = m_anchorRot * Vector3.forward;
            frontDir.y = 0f;

            CasinoSanctuaryDome nearestDome = CasinoSanctuaryDome.GetNearestActiveDome(m_anchorPos);
            if (nearestDome != null && (nearestDome.transform.position - m_anchorPos).sqrMagnitude < 42f * 42f)
            {
                Vector3 toCenter = nearestDome.transform.position - m_anchorPos;
                toCenter.y = 0f;
                if (toCenter.sqrMagnitude > 0.25f)
                {
                    frontDir = toCenter.normalized;
                }
            }

            if (frontDir.sqrMagnitude < 0.01f) frontDir = Vector3.forward;
            frontDir.Normalize();

            // Place the standing earnings board well clear of Hazardor's idol table & red carpet
            Vector3 sideLeft = -Vector3.Cross(Vector3.up, frontDir).normalized;
            Vector3 candidateA = m_anchorPos + frontDir * 2.15f + sideLeft * 2.85f;
            Vector3 candidateB = m_anchorPos + frontDir * 2.15f - sideLeft * 2.85f;

            int mask = LayerMask.GetMask("piece", "Default", "static_solid", "terrain");
            Vector3 chosenPos = candidateA;
            if (mask != 0 && Physics.CheckSphere(candidateA + Vector3.up * 1.15f, 0.42f, mask, QueryTriggerInteraction.Ignore))
            {
                chosenPos = candidateB;
            }

            if (mask != 0)
            {
                RaycastHit[] hits = Physics.RaycastAll(chosenPos + Vector3.up * 1.4f, Vector3.down, 3.0f, mask, QueryTriggerInteraction.Ignore);
                if (hits != null && hits.Length > 0)
                {
                    float bestY = float.MinValue;
                    bool foundFloor = false;
                    for (int i = 0; i < hits.Length; i++)
                    {
                        if (hits[i].collider == null) continue;
                        if (hits[i].collider.transform.IsChildOf(transform)) continue;
                        if (hits[i].point.y > bestY)
                        {
                            bestY = hits[i].point.y;
                            foundFloor = true;
                        }
                    }
                    if (foundFloor)
                    {
                        chosenPos.y = bestY;
                    }
                }
            }

            Quaternion boardRot = Quaternion.LookRotation(frontDir, Vector3.up);
            m_spawnedNoticeBoard = CasinoNoticeBoardInteractable.CreateStandingBoard(chosenPos, boardRot);
        }

        private void ForceCalmIdleAnimation(bool alsoClearZSync)
        {
            if (m_cachedAnimator == null) m_cachedAnimator = GetComponentInChildren<Animator>(true);
            if (m_cachedAnimator != null && m_cachedAnimator.isInitialized)
            {
                m_cachedAnimator.SetFloat("forward_speed", 0f);
                m_cachedAnimator.SetFloat("sideway_speed", 0f);
                m_cachedAnimator.SetFloat("turn_speed", 0f);
                m_cachedAnimator.SetFloat("statef", 0f);
                m_cachedAnimator.SetInteger("statei", 0);
                m_cachedAnimator.SetBool("blocking", false);
                m_cachedAnimator.SetBool("onGround", true);
                m_cachedAnimator.SetBool("inWater", false);
                m_cachedAnimator.SetBool("encumbered", false);
            }

            if (alsoClearZSync)
            {
                if (m_cachedZAnim == null) m_cachedZAnim = GetComponent<ZSyncAnimation>();
                ZNetView nv = GetComponent<ZNetView>();
                if (m_cachedZAnim != null && (nv == null || !nv.IsValid() || nv.IsOwner()))
                {
                    try
                    {
                        m_cachedZAnim.SetFloat("forward_speed", 0f);
                        m_cachedZAnim.SetFloat("sideway_speed", 0f);
                        m_cachedZAnim.SetFloat("turn_speed", 0f);
                        m_cachedZAnim.SetFloat("statef", 0f);
                        m_cachedZAnim.SetInt("statei", 0);
                        m_cachedZAnim.SetBool("blocking", false);
                        m_cachedZAnim.SetBool("onGround", true);
                        m_cachedZAnim.SetBool("inWater", false);
                    }
                    catch { }
                }
            }
        }

        private static Material s_invisibleWeaponSubmeshMat;

        private static Material GetOrCreateInvisibleSubmeshMaterial()
        {
            if (s_invisibleWeaponSubmeshMat != null) return s_invisibleWeaponSubmeshMat;
            Shader sh = Shader.Find("UI/Default");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh != null)
            {
                s_invisibleWeaponSubmeshMat = new Material(sh);
                s_invisibleWeaponSubmeshMat.name = "CasinoNpcHiddenWeaponSubmesh";
                s_invisibleWeaponSubmeshMat.color = new Color(0f, 0f, 0f, 0f);
            }
            return s_invisibleWeaponSubmeshMat;
        }

        private static bool IsForbiddenWeaponName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return false;
            string n = rawName.ToLowerInvariant();
            return n.IndexOf("staff", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("arbalest", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("crossbow", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("scepter", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("wand", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("mace", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("mistile", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("fireball", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("iceshard", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("weapon", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("attack", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("shield", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("sword", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("axe", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("club", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("bow", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("knife", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("spear", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("torch", StringComparison.Ordinal) >= 0;
        }

        private static void DisableVisualHierarchyUnderSocket(Transform socketRoot)
        {
            if (socketRoot == null) return;
            Component[] comps = socketRoot.GetComponentsInChildren<Component>(true);
            for (int i = 0; i < comps.Length; i++)
            {
                Component c = comps[i];
                if (c == null) continue;
                Renderer rd = c as Renderer;
                if (rd != null)
                {
                    if (rd.enabled) rd.enabled = false;
                    continue;
                }
                ParticleSystem ps = c as ParticleSystem;
                if (ps != null)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    continue;
                }
                Light lt = c as Light;
                if (lt != null && lt.gameObject.name != "CasinoNpcAuraLight")
                {
                    if (lt.enabled) lt.enabled = false;
                }
            }
        }

        private static bool IsHandOrAttachBoneName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return false;
            string n = rawName.ToLowerInvariant();
            return n.IndexOf("righthand", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("lefthand", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("hand_r", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("hand_l", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("r_hand", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("l_hand", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("weapon", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("staff", StringComparison.Ordinal) >= 0 ||
                   n.IndexOf("arbalest", StringComparison.Ordinal) >= 0;
        }

        private void HideAllBakedAndAttachedWeaponVisuals(VisEquipment vis)
        {
            if (vis != null)
            {
                DisableVisualHierarchyUnderSocket(vis.m_rightHand);
                DisableVisualHierarchyUnderSocket(vis.m_leftHand);
                DisableVisualHierarchyUnderSocket(vis.m_backShield);
                DisableVisualHierarchyUnderSocket(vis.m_backMelee);
                DisableVisualHierarchyUnderSocket(vis.m_backTwohandedMelee);
                DisableVisualHierarchyUnderSocket(vis.m_backBow);
                DisableVisualHierarchyUnderSocket(vis.m_backTool);
                DisableVisualHierarchyUnderSocket(vis.m_backAtgeir);
            }

            Transform[] allTr = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTr.Length; i++)
            {
                Transform tr = allTr[i];
                if (tr == null || tr == transform) continue;
                if (IsHandOrAttachBoneName(tr.name))
                {
                    DisableVisualHierarchyUnderSocket(tr);
                }
            }

            SkinnedMeshRenderer bodyModel = vis != null ? vis.m_bodyModel : null;
            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || r == bodyModel) continue;

                string meshName = "";
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) meshName = mf.sharedMesh.name;
                else
                {
                    SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
                    if (smr != null && smr.sharedMesh != null) meshName = smr.sharedMesh.name;
                }

                if (IsForbiddenWeaponName(r.gameObject.name) || IsForbiddenWeaponName(meshName))
                {
                    if (r.enabled) r.enabled = false;
                    ParticleSystem ps = r.GetComponent<ParticleSystem>();
                    if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    Light lt = r.GetComponent<Light>();
                    if (lt != null && lt.gameObject.name != "CasinoNpcAuraLight" && lt.enabled) lt.enabled = false;
                    continue;
                }

                Material[] mats = r.sharedMaterials;
                if (mats != null && mats.Length > 0)
                {
                    int forbiddenCount = 0;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] != null && IsForbiddenWeaponName(mats[m].name))
                        {
                            forbiddenCount++;
                        }
                    }
                    if (forbiddenCount == mats.Length)
                    {
                        if (r.enabled) r.enabled = false;
                    }
                    else if (forbiddenCount > 0)
                    {
                        Material invis = GetOrCreateInvisibleSubmeshMaterial();
                        if (invis != null)
                        {
                            Material[] replaced = new Material[mats.Length];
                            for (int m = 0; m < mats.Length; m++)
                            {
                                replaced[m] = (mats[m] != null && IsForbiddenWeaponName(mats[m].name)) ? invis : mats[m];
                            }
                            r.sharedMaterials = replaced;
                        }
                    }
                }
            }
        }

        private static bool IsAllowedNpcCosmeticItem(ItemDrop.ItemData item)
        {
            if (item == null || item.m_shared == null) return false;
            ItemDrop.ItemData.ItemType it = item.m_shared.m_itemType;
            bool isCosmeticType = (it == ItemDrop.ItemData.ItemType.Helmet ||
                                   it == ItemDrop.ItemData.ItemType.Chest ||
                                   it == ItemDrop.ItemData.ItemType.Legs ||
                                   it == ItemDrop.ItemData.ItemType.Shoulder ||
                                   it == ItemDrop.ItemData.ItemType.Customization);
            if (!isCosmeticType) return false;
            if (IsForbiddenWeaponName(item.m_shared.m_name)) return false;
            if (item.m_dropPrefab != null && IsForbiddenWeaponName(item.m_dropPrefab.name)) return false;
            return true;
        }

        private static bool IsAllowedNpcCosmeticPrefab(GameObject g)
        {
            if (g == null) return false;
            if (IsForbiddenWeaponName(g.name)) return false;
            ItemDrop id = g.GetComponent<ItemDrop>();
            if (id != null && id.m_itemData != null)
            {
                return IsAllowedNpcCosmeticItem(id.m_itemData);
            }
            return false;
        }

        public static void SanitizeHumanoidItemPools(Humanoid hum)
        {
            if (hum == null) return;

            if (hum.m_defaultItems != null)
            {
                List<GameObject> kept = new List<GameObject>();
                for (int i = 0; i < hum.m_defaultItems.Length; i++)
                {
                    if (IsAllowedNpcCosmeticPrefab(hum.m_defaultItems[i]))
                    {
                        kept.Add(hum.m_defaultItems[i]);
                    }
                }
                hum.m_defaultItems = kept.ToArray();
            }

            if (hum.m_randomArmor != null)
            {
                List<GameObject> keptArmor = new List<GameObject>();
                for (int i = 0; i < hum.m_randomArmor.Length; i++)
                {
                    if (IsAllowedNpcCosmeticPrefab(hum.m_randomArmor[i]))
                    {
                        keptArmor.Add(hum.m_randomArmor[i]);
                    }
                }
                hum.m_randomArmor = keptArmor.ToArray();
            }

            hum.m_randomWeapon = new GameObject[0];
            hum.m_randomShield = new GameObject[0];

            if (hum.m_randomSets != null && hum.m_randomSets.Length > 0)
            {
                List<Humanoid.ItemSet> keptSets = new List<Humanoid.ItemSet>();
                for (int s = 0; s < hum.m_randomSets.Length; s++)
                {
                    Humanoid.ItemSet set = hum.m_randomSets[s];
                    if (set == null || set.m_items == null) continue;
                    List<GameObject> keptSetItems = new List<GameObject>();
                    for (int k = 0; k < set.m_items.Length; k++)
                    {
                        if (IsAllowedNpcCosmeticPrefab(set.m_items[k]))
                        {
                            keptSetItems.Add(set.m_items[k]);
                        }
                    }
                    if (keptSetItems.Count > 0)
                    {
                        set.m_items = keptSetItems.ToArray();
                        keptSets.Add(set);
                    }
                }
                hum.m_randomSets = keptSets.ToArray();
            }

            if (hum.m_randomItems != null && hum.m_randomItems.Length > 0)
            {
                List<Humanoid.RandomItem> keptRand = new List<Humanoid.RandomItem>();
                for (int r = 0; r < hum.m_randomItems.Length; r++)
                {
                    Humanoid.RandomItem ri = hum.m_randomItems[r];
                    if (ri != null && IsAllowedNpcCosmeticPrefab(ri.m_prefab))
                    {
                        keptRand.Add(ri);
                    }
                }
                hum.m_randomItems = keptRand.ToArray();
            }
        }

        private static void ClearVisInstanceField(VisEquipment vis, FieldInfo fi)
        {
            if (vis == null || fi == null) return;
            GameObject inst = fi.GetValue(vis) as GameObject;
            if (inst != null)
            {
                UnityEngine.Object.Destroy(inst);
                fi.SetValue(vis, null);
            }
        }

        public void DisarmAndClearWeapons()
        {
            if (m_disarmingNow) return;
            m_disarmingNow = true;
            try
            {
                Humanoid hum = GetComponent<Humanoid>();
                if (hum != null)
                {
                    Inventory inv = hum.GetInventory();
                    if (inv != null)
                    {
                        List<ItemDrop.ItemData> items = inv.GetAllItems();
                        if (items != null)
                        {
                            for (int i = items.Count - 1; i >= 0; i--)
                            {
                                ItemDrop.ItemData it = items[i];
                                if (it != null && !IsAllowedNpcCosmeticItem(it))
                                {
                                    hum.UnequipItem(it, false);
                                    inv.RemoveItem(it);
                                }
                            }
                        }
                    }

                    if (s_humRightItemField != null) s_humRightItemField.SetValue(hum, null);
                    if (s_humLeftItemField != null) s_humLeftItemField.SetValue(hum, null);
                    if (s_humHiddenRightItemField != null) s_humHiddenRightItemField.SetValue(hum, null);
                    if (s_humHiddenLeftItemField != null) s_humHiddenLeftItemField.SetValue(hum, null);
                    if (s_humAmmoItemField != null) s_humAmmoItemField.SetValue(hum, null);
                }

                VisEquipment vis = GetComponent<VisEquipment>();
                if (vis != null)
                {
                    vis.SetRightItem(0, 0);
                    vis.SetLeftItem(0, 0, 0);
                    vis.SetRightBackItem(0, 0);
                    vis.SetLeftBackItem(0, 0, 0);
                    if (s_visSetRightVisualMethod != null)
                    {
                        s_visSetRightVisualMethod.Invoke(vis, new object[] { 0, 0 });
                    }
                    ClearVisInstanceField(vis, s_visRightInstField);
                    ClearVisInstanceField(vis, s_visLeftInstField);
                    ClearVisInstanceField(vis, s_visRightBackInstField);
                    ClearVisInstanceField(vis, s_visLeftBackInstField);
                }

                HideAllBakedAndAttachedWeaponVisuals(vis);

                ZNetView nv = GetComponent<ZNetView>();
                if (nv != null && nv.IsValid() && nv.IsOwner())
                {
                    ZDO zdo = nv.GetZDO();
                    if (zdo != null)
                    {
                        if (zdo.GetInt(ZDOVars.s_rightItem) != 0) zdo.Set(ZDOVars.s_rightItem, 0);
                        if (zdo.GetInt(ZDOVars.s_leftItem) != 0) zdo.Set(ZDOVars.s_leftItem, 0);
                        if (zdo.GetInt(s_zdoRightBackHash) != 0) zdo.Set(s_zdoRightBackHash, 0);
                        if (zdo.GetInt(s_zdoLeftBackHash) != 0) zdo.Set(s_zdoLeftBackHash, 0);
                    }
                }
            }
            finally
            {
                m_disarmingNow = false;
            }
        }

        private static void StripIncompatibleVanillaNpcComponents(GameObject target)
        {
            if (target == null) return;

            NpcTalk[] talks = target.GetComponentsInChildren<NpcTalk>(true);
            for (int i = 0; i < talks.Length; i++) if (talks[i] != null) UnityEngine.Object.DestroyImmediate(talks[i]);

            Tameable[] tames = target.GetComponentsInChildren<Tameable>(true);
            for (int i = 0; i < tames.Length; i++) if (tames[i] != null) UnityEngine.Object.DestroyImmediate(tames[i]);

            Procreation[] procs = target.GetComponentsInChildren<Procreation>(true);
            for (int i = 0; i < procs.Length; i++) if (procs[i] != null) UnityEngine.Object.DestroyImmediate(procs[i]);

            Growup[] grows = target.GetComponentsInChildren<Growup>(true);
            for (int i = 0; i < grows.Length; i++) if (grows[i] != null) UnityEngine.Object.DestroyImmediate(grows[i]);

            BaseAI[] ais = target.GetComponentsInChildren<BaseAI>(true);
            for (int i = 0; i < ais.Length; i++) if (ais[i] != null) UnityEngine.Object.DestroyImmediate(ais[i]);

            ZSyncTransform[] zsts = target.GetComponentsInChildren<ZSyncTransform>(true);
            for (int i = 0; i < zsts.Length; i++) if (zsts[i] != null) UnityEngine.Object.DestroyImmediate(zsts[i]);

            CharacterAnimEvent[] caes = target.GetComponentsInChildren<CharacterAnimEvent>(true);
            for (int i = 0; i < caes.Length; i++)
            {
                if (caes[i] == null) continue;
                caes[i].m_headRotation = false;
                caes[i].m_lookWeight = 0f;
                caes[i].m_bodyLookWeight = 0f;
                caes[i].m_headLookWeight = 0f;
                caes[i].m_eyeLookWeight = 0f;
                caes[i].m_lookAt = null;
            }
        }

        private void EnsureInteractionHitboxAndAura()
        {
            if (transform.Find("CasinoNpcHitbox") == null)
            {
                GameObject hb = new GameObject("CasinoNpcHitbox");
                hb.transform.SetParent(transform, false);
                hb.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                CapsuleCollider cap = hb.AddComponent<CapsuleCollider>();
                cap.radius = 0.62f;
                cap.height = 2.05f;
                cap.isTrigger = false;
                CasinoNpcHitboxForwarder fwd = hb.AddComponent<CasinoNpcHitboxForwarder>();
                fwd.Owner = this;
            }

            if (transform.Find("CasinoNpcAuraLight") == null &&
                SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                GameObject lg = new GameObject("CasinoNpcAuraLight");
                lg.transform.SetParent(transform, false);
                lg.transform.localPosition = new Vector3(0f, 1.45f, 0.25f);
                Light pt = lg.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.shadows = LightShadows.None;
                pt.range = 3.8f;
                pt.intensity = 1.05f;

                switch (Role)
                {
                    case CasinoNpcRole.Vegasir:
                        pt.color = new Color(1.0f, 0.84f, 0.34f, 1f); // Forged gold
                        break;
                    case CasinoNpcRole.Croupir:
                        pt.color = new Color(0.38f, 0.82f, 1.0f, 1f); // Sapphire croupier glow
                        break;
                    case CasinoNpcRole.Hazardor:
                        pt.color = new Color(1.0f, 0.32f, 0.28f, 1f); // Crimson idol sanctum glow
                        break;
                }
            }
        }

        public string GetNameToken()
        {
            switch (Role)
            {
                case CasinoNpcRole.Croupir: return "$cas_npc_croupir";
                case CasinoNpcRole.Hazardor: return "$cas_npc_hazardor";
                default: return "$cas_npc_vegasir";
            }
        }

        public string GetTitleToken()
        {
            switch (Role)
            {
                case CasinoNpcRole.Croupir: return "$cas_npc_croupir_title";
                case CasinoNpcRole.Hazardor: return "$cas_npc_hazardor_title";
                default: return "$cas_npc_vegasir_title";
            }
        }

        public string GetActionToken()
        {
            switch (Role)
            {
                case CasinoNpcRole.Croupir: return "$cas_npc_croupir_action";
                case CasinoNpcRole.Hazardor: return "$cas_npc_hazardor_action";
                default: return "$cas_npc_vegasir_action";
            }
        }

        public string GetHoverName()
        {
            return CasinoLocalization.Loc(GetTitleToken());
        }

        public float GetHoverOffset()
        {
            return 0f;
        }

        public string GetHoverText()
        {
            string baseText = string.Format("{0}\n[<color=yellow><b>$KEY_Use</b></color>] {1}",
                CasinoLocalization.Loc(GetTitleToken()),
                CasinoLocalization.Loc(GetActionToken()))
                .Replace("$KEY_Use", Localization.instance != null ? Localization.instance.Localize("$KEY_Use") : "E");

            if (Role == CasinoNpcRole.Vegasir && Player.m_localPlayer != null)
            {
                long banked = CasinoChipSystem.GetBankedChips(Player.m_localPlayer);
                if (banked > 0L)
                {
                    baseText += string.Format("\n<color=#7CE4FF>{0}: <b>{1:N0}</b></color>",
                        CasinoLocalization.Loc("$cas_cash_wallet_bank"), banked);
                }
            }
            return baseText;
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold) return false;
            Player player = user as Player;
            if (player == null || player != Player.m_localPlayer) return false;

            CasinoMusicAndSfx.PlayChipClink();

            switch (Role)
            {
                case CasinoNpcRole.Vegasir:
                    VegasirCashierUI.Open(this);
                    return true;

                case CasinoNpcRole.Croupir:
                    // Find nearest Roulette table on 2nd floor right in front of Croupir
                    CasinoMultiplayerTable roul = CasinoMultiplayerTable.FindNearestTable(transform.position, CasinoGameKind.Roulette, 8f);
                    if (roul != null)
                    {
                        roul.Interact(player, false, false);
                    }
                    else
                    {
                        SayOverhead(CasinoLocalization.Loc("$cas_bark_croupir_1"));
                    }
                    return true;

                case CasinoNpcRole.Hazardor:
                    HazardorIdolShopUI.Open(this);
                    return true;
            }

            return false;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            return false;
        }

        private void SayAmbientBark()
        {
            m_barkIndex = (m_barkIndex % 3) + 1;
            string prefix = Role == CasinoNpcRole.Croupir
                ? "$cas_bark_croupir_"
                : (Role == CasinoNpcRole.Hazardor ? "$cas_bark_hazardor_" : "$cas_bark_vegasir_");
            SayOverhead(CasinoLocalization.Loc(prefix + m_barkIndex));
        }

        public void SayOverhead(string text)
        {
            if (string.IsNullOrEmpty(text) || Chat.instance == null) return;
            Chat.instance.SetNpcText(
                gameObject,
                Vector3.up * 2.05f,
                16f,
                6.5f,
                CasinoLocalization.Loc(GetNameToken()),
                text,
                false);
        }

        public static void BroadcastCroupirBigWinShout(Vector3 nearPos, string winnerName, int netWinChips, string gameTitle)
        {
            for (int i = 0; i < s_liveNpcs.Count; i++)
            {
                CasinoNpcController npc = s_liveNpcs[i];
                if (npc != null && npc.Role == CasinoNpcRole.Croupir && Vector3.Distance(npc.transform.position, nearPos) < 30f)
                {
                    npc.SayOverhead(CasinoLocalization.LocFmt("$cas_bark_croupir_bigwin", winnerName, netWinChips, gameTitle));
                    break;
                }
            }
        }

        // ====================================================================
        // PREFAB REGISTRATION: 3 DISTINCT DVERGR OUTFITS
        // ====================================================================
        public static void RegisterNpcPrefabs()
        {
            // 1st Floor Owner: DvergerMageSupport (rich golden/emerald robes)
            RegisterSingleDvergrNpc(PrefabVegasir, "DvergerMageSupport", CasinoNpcRole.Vegasir, 1.07f);
            // 2nd Floor Croupier: DvergerMageIce (sapphire-blue croupier robes)
            RegisterSingleDvergrNpc(PrefabCroupir, "DvergerMageIce", CasinoNpcRole.Croupir, 1.02f);
            // 3rd Floor Idol Merchant: DvergerMageFire (crimson-and-dark robes)
            RegisterSingleDvergrNpc(PrefabHazardor, "DvergerMageFire", CasinoNpcRole.Hazardor, 1.05f);
        }

        private static void RegisterSingleDvergrNpc(string newName, string donorName, CasinoNpcRole role, float scale)
        {
            if (PrefabManager.Instance.GetPrefab(newName) != null) return;

            GameObject donor = PrefabManager.Instance.GetPrefab(donorName);
            if (donor == null) donor = PrefabManager.Instance.GetPrefab("DvergerMage");
            if (donor == null) donor = PrefabManager.Instance.GetPrefab("Dverger");
            if (donor == null) donor = PrefabManager.Instance.GetPrefab("Haldor");
            if (donor == null)
            {
                CasinoModule.LogWarn("Could not find Dvergr donor prefab for " + newName);
                return;
            }

            GameObject npc = PrefabManager.Instance.CreateClonedPrefab(newName, donor);
            if (npc == null) return;

            npc.transform.localScale = Vector3.one * scale;

            // Strip combat AI, NpcTalk (which requires MonsterAI), loot drops, and roaming components
            StripIncompatibleVanillaNpcComponents(npc);

            CharacterDrop[] drops = npc.GetComponents<CharacterDrop>();
            for (int i = 0; i < drops.Length; i++) UnityEngine.Object.DestroyImmediate(drops[i]);

            Trader existingTrader = npc.GetComponent<Trader>();
            if (existingTrader != null) UnityEngine.Object.DestroyImmediate(existingTrader);

            Humanoid hum = npc.GetComponent<Humanoid>();
            if (hum != null)
            {
                hum.m_faction = Character.Faction.Players;
                hum.m_health = 999999f;
                hum.m_boss = false;
                hum.m_crouchSpeed = 0f;
                hum.m_walkSpeed = 0f;
                hum.m_speed = 0f;
                hum.m_runSpeed = 0f;

                // Keep only peaceful Dvergr outfits & beards; strip all weapons, staves, arbalests & shields from every pool!
                SanitizeHumanoidItemPools(hum);
            }

            Rigidbody rb = npc.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.constraints = RigidbodyConstraints.FreezeAll;
            }

            ZNetView znv = npc.GetComponent<ZNetView>();
            if (znv != null)
            {
                znv.m_persistent = true;
            }

            CasinoNpcController ctrl = npc.GetComponent<CasinoNpcController>();
            if (ctrl == null) ctrl = npc.AddComponent<CasinoNpcController>();
            ctrl.Role = role;

            if (hum != null)
            {
                hum.m_name = ctrl.GetTitleToken();
            }

            PrefabManager.Instance.AddPrefab(npc);
            CasinoModule.LogInfo(string.Format("Registered Dvergr NPC '{0}' from '{1}' ({2}).", newName, donor.name, role));
        }
    }

    [HarmonyPatch(typeof(Character), "CustomFixedUpdate")]
    public static class Patch_Character_CustomFixedUpdate_CasinoNpc
    {
        public static bool Prefix(Character __instance)
        {
            if (__instance != null && __instance.GetComponent<CasinoNpcController>() != null)
            {
                return false;
            }
            return true;
        }
    }

    // Prevent EnemyHud from creating monster combat healthbars for peaceful Casino NPCs
    // (which have no BaseAI and would otherwise cause EnemyHud.UpdateHuds NullReferenceException!)
    [HarmonyPatch(typeof(EnemyHud), "TestShow")]
    public static class Patch_EnemyHud_TestShow_CasinoNpc
    {
        public static bool Prefix([HarmonyArgument(0)] Character c, ref bool __result)
        {
            if (c != null && c.GetComponent<CasinoNpcController>() != null)
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(EnemyHud), "ShowHud")]
    public static class Patch_EnemyHud_ShowHud_CasinoNpc
    {
        public static bool Prefix([HarmonyArgument(0)] Character c)
        {
            if (c != null && c.GetComponent<CasinoNpcController>() != null)
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Humanoid), "GiveDefaultItems")]
    public static class Patch_Humanoid_GiveDefaultItems_CasinoNpcDisarm
    {
        public static void Prefix(Humanoid __instance)
        {
            if (__instance != null && __instance.GetComponent<CasinoNpcController>() != null)
            {
                CasinoNpcController.SanitizeHumanoidItemPools(__instance);
            }
        }

        public static void Postfix(Humanoid __instance)
        {
            if (__instance == null) return;
            CasinoNpcController npc = __instance.GetComponent<CasinoNpcController>();
            if (npc != null)
            {
                npc.DisarmAndClearWeapons();
            }
        }
    }

    [HarmonyPatch(typeof(Humanoid), "SetupVisEquipment")]
    public static class Patch_Humanoid_SetupVisEquipment_CasinoNpcDisarm
    {
        public static void Postfix(Humanoid __instance)
        {
            if (__instance == null) return;
            CasinoNpcController npc = __instance.GetComponent<CasinoNpcController>();
            if (npc != null)
            {
                npc.DisarmAndClearWeapons();
            }
        }
    }

    [HarmonyPatch(typeof(VisEquipment), "UpdateEquipmentVisuals")]
    public static class Patch_VisEquipment_UpdateEquipmentVisuals_CasinoNpcDisarm
    {
        public static void Postfix(VisEquipment __instance)
        {
            if (__instance == null) return;
            CasinoNpcController npc = __instance.GetComponent<CasinoNpcController>();
            if (npc != null)
            {
                npc.DisarmAndClearWeapons();
            }
        }
    }
}
