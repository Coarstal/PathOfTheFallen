using System;
using System.Collections.Generic;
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

        public CasinoNpcRole Role = CasinoNpcRole.Vegasir;
        private Vector3 m_anchorPos;
        private Quaternion m_anchorRot;
        private bool m_anchorCaptured;
        private Animator m_cachedAnimator;
        private ZSyncAnimation m_cachedZAnim;
        private bool m_snappedToFloor;
        private float m_animCalmResetTimer;

        private float m_barkTimer;
        private int m_barkIndex;
        private CasinoNoticeBoardInteractable m_spawnedNoticeBoard;

        private void Awake()
        {
            StripIncompatibleVanillaNpcComponents(gameObject);
            InferRoleFromName();
            m_cachedAnimator = GetComponentInChildren<Animator>(true);
            m_cachedZAnim = GetComponent<ZSyncAnimation>();
            ConfigureStationaryPeacefulCharacter();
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

            // Guarantee NPC Animator never drifts into a walk/fall loop (including clearing any stale ZDO anim floats!)
            m_animCalmResetTimer -= Time.deltaTime;
            bool syncZdoNow = false;
            if (m_animCalmResetTimer <= 0f)
            {
                m_animCalmResetTimer = 1.2f;
                syncZdoNow = true;
            }
            ForceCalmIdleAnimation(syncZdoNow);

            Player local = Player.m_localPlayer;
            if (local == null)
            {
                return;
            }

            float dy = Mathf.Abs(local.transform.position.y - transform.position.y);
            float dist = Vector3.Distance(local.transform.position, transform.position);

            // Smoothly turn toward nearby visitor on the same floor
            if (dy < 2.6f && dist < 6.5f)
            {
                Vector3 dir = local.transform.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.05f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 4.2f);
                }

                m_barkTimer -= Time.deltaTime;
                if (m_barkTimer <= 0f)
                {
                    m_barkTimer = UnityEngine.Random.Range(19f, 28f);
                    SayAmbientBark();
                }
            }
            else if (m_anchorCaptured)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, m_anchorRot, Time.deltaTime * 2.5f);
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
            if (nearestDome != null)
            {
                Vector3 toCenter = nearestDome.transform.position - m_anchorPos;
                toCenter.y = 0f;
                if (toCenter.sqrMagnitude > 1.5f && toCenter.sqrMagnitude < 42f * 42f)
                {
                    frontDir = toCenter.normalized;
                }
            }

            if (frontDir.sqrMagnitude < 0.01f) frontDir = Vector3.forward;
            frontDir.Normalize();

            // Side vector right beside Hazardor's black-marble counter (cleanly clear of table & itemstands!)
            Vector3 sideLeft = -Vector3.Cross(Vector3.up, frontDir).normalized;
            Vector3 candidateA = m_anchorPos + frontDir * 0.88f + sideLeft * 2.15f;
            Vector3 candidateB = m_anchorPos + frontDir * 0.88f - sideLeft * 2.15f;

            int mask = LayerMask.GetMask("piece", "Default", "static_solid", "terrain");
            Vector3 chosenPos = candidateA;
            if (mask != 0 && Physics.CheckSphere(candidateA + Vector3.up * 1.15f, 0.35f, mask, QueryTriggerInteraction.Ignore))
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
                        m_cachedZAnim.SetBool("onGround", true);
                        m_cachedZAnim.SetBool("inWater", false);
                    }
                    catch { }
                }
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

                // Remove offensive attack prefabs from m_defaultItems while keeping Dvergr suits & beards!
                if (hum.m_defaultItems != null && hum.m_defaultItems.Length > 0)
                {
                    List<GameObject> peacefulGear = new List<GameObject>();
                    for (int i = 0; i < hum.m_defaultItems.Length; i++)
                    {
                        GameObject g = hum.m_defaultItems[i];
                        if (g == null) continue;
                        ItemDrop id = g.GetComponent<ItemDrop>();
                        if (id != null && id.m_itemData != null && id.m_itemData.m_shared != null)
                        {
                            ItemDrop.ItemData.ItemType it = id.m_itemData.m_shared.m_itemType;
                            if (it == ItemDrop.ItemData.ItemType.OneHandedWeapon ||
                                it == ItemDrop.ItemData.ItemType.TwoHandedWeapon ||
                                it == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft ||
                                it == ItemDrop.ItemData.ItemType.Bow)
                            {
                                continue;
                            }
                        }
                        peacefulGear.Add(g);
                    }
                    hum.m_defaultItems = peacefulGear.ToArray();
                }

                // Also filter m_randomWeapon out so they never brandish combat staves/arbalests
                hum.m_randomWeapon = new GameObject[0];
                hum.m_randomShield = new GameObject[0];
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
}
