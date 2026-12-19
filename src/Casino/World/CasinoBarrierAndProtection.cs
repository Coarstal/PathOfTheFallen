using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DvergrCasino
{
    /// <summary>
    /// Golden-runic sanctuary dome surrounding the 3-story Mistlands Dvergr Casino:
    /// - Clears all Mistlands purple fog inside via Demister + ParticleSystemForceField
    /// - Repels all hostile monsters and clears their aggro toward players inside
    /// - Vaporizes incoming projectiles (Gjall fireballs, Seeker spit, arrows) at the dome boundary
    /// - Makes the entire house, props, 3 NPCs, and players inside 100% immune to damage & PvP
    /// - Prevents player building or dismantling inside the dome (portals can be built right outside!)
    /// </summary>
    public class CasinoSanctuaryDome : MonoBehaviour
    {
        private static readonly List<CasinoSanctuaryDome> s_activeDomes = new List<CasinoSanctuaryDome>();
        private static readonly System.Reflection.MethodInfo s_setAlertedMethod =
            AccessTools.Method(typeof(BaseAI), "SetAlerted", new Type[] { typeof(bool) });
        private static readonly System.Reflection.MethodInfo s_pokeHeightmapsMethod =
            AccessTools.Method(typeof(TerrainModifier), "PokeHeightmaps");
        private static readonly System.Reflection.MethodInfo s_heightmapPokeMethod =
            AccessTools.Method(typeof(Heightmap), "Poke");

        private static GameObject s_cachedVanillaForceFieldTemplate;
        private static float s_cachedVanillaForceFieldBaseRadius = 12.5f;
        private static GameObject s_templateHolder;

        private float m_repelTimer;
        private float m_envPurgeTimer;
        private int m_fastPurgePassesRemaining = 4;
        private float m_configuredRadius = 23f;

        public float Radius
        {
            get
            {
                return CasinoConfig.BarrierRadius != null
                    ? Mathf.Clamp(CasinoConfig.BarrierRadius.Value, 18f, 40f)
                    : m_configuredRadius;
            }
        }

        public static IReadOnlyList<CasinoSanctuaryDome> ActiveDomes
        {
            get { return s_activeDomes; }
        }

        public static bool IsPositionInsideAnyCasinoDome(Vector3 worldPos, float extraMargin = 0f)
        {
            for (int i = s_activeDomes.Count - 1; i >= 0; i--)
            {
                CasinoSanctuaryDome d = s_activeDomes[i];
                if (d == null)
                {
                    s_activeDomes.RemoveAt(i);
                    continue;
                }

                Vector3 c = d.transform.position;
                float r = d.Radius + extraMargin;
                float dx = worldPos.x - c.x;
                float dz = worldPos.z - c.z;
                float dy = worldPos.y - c.y;
                if (dx * dx + dz * dz <= r * r && dy >= -8f && dy <= r + 10f)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Checks whether `worldPos` lies inside the physical 3-story Casino building footprint
        /// (blueprint bounds X=[-12.37..+12.38], Z=[-12.41..+12.39], Y=[-4..+17.50]),
        /// leaving the outer 12.9m..23.0m Sanctuary Dome courtyard open for player portals & chests.
        /// </summary>
        public static bool IsPositionInsideAnyCasinoBuilding(Vector3 worldPos, float extraMargin = 0.45f)
        {
            float halfExtent = 12.45f + extraMargin;
            for (int i = s_activeDomes.Count - 1; i >= 0; i--)
            {
                CasinoSanctuaryDome d = s_activeDomes[i];
                if (d == null)
                {
                    s_activeDomes.RemoveAt(i);
                    continue;
                }

                Vector3 local = Quaternion.Inverse(d.transform.rotation) * (worldPos - d.transform.position);
                if (Mathf.Abs(local.x) <= halfExtent &&
                    Mathf.Abs(local.z) <= halfExtent &&
                    local.y >= -6.0f &&
                    local.y <= 19.5f)
                {
                    return true;
                }
            }
            return false;
        }

        public static CasinoSanctuaryDome GetNearestActiveDome(Vector3 fromPos)
        {
            CasinoSanctuaryDome best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < s_activeDomes.Count; i++)
            {
                CasinoSanctuaryDome d = s_activeDomes[i];
                if (d == null) continue;
                float sq = (d.transform.position - fromPos).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = d;
                }
            }
            return best;
        }

        private void Awake()
        {
            m_configuredRadius = CasinoConfig.BarrierRadius != null ? CasinoConfig.BarrierRadius.Value : 23f;
            Location loc = GetComponent<Location>();
            if (loc != null)
            {
                loc.m_noBuild = false;
            }
            BuildDomeVisualsAndDemister();
        }

        private void Start()
        {
            EnsureFullDomeTerrainFlattened();
            PurgeEnvironmentAroundDome();
            if (gameObject.scene.IsValid() && ZNet.instance != null && transform.position.sqrMagnitude > 1f)
            {
                CasinoBuildingGenerator.BroadcastAndLockCasinoPosition(transform.position);
            }
        }

        private void OnEnable()
        {
            if (!s_activeDomes.Contains(this))
            {
                s_activeDomes.Add(this);
            }
        }

        private void OnDisable()
        {
            s_activeDomes.Remove(this);
        }

        private void OnDestroy()
        {
            s_activeDomes.Remove(this);
        }

        private void FixedUpdate()
        {
            m_repelTimer += Time.fixedDeltaTime;
            if (m_repelTimer >= 0.15f)
            {
                m_repelTimer = 0f;
                RepelHostileMonsters();
            }

            m_envPurgeTimer += Time.fixedDeltaTime;
            float nextPurgeInterval = m_fastPurgePassesRemaining > 0 ? 1.1f : 3.5f;
            if (m_envPurgeTimer >= nextPurgeInterval)
            {
                m_envPurgeTimer = 0f;
                if (m_fastPurgePassesRemaining > 0) m_fastPurgePassesRemaining--;
                PurgeEnvironmentAroundDome();
            }
        }

        /// <summary>
        /// Upgrades or attaches the non-player TerrainModifier so the entire circular barrier dome (Radius + 1m)
        /// flattens surrounding Mistlands hills/mountains down to courtyard level, even in already-spawned saves!
        /// </summary>
        private void EnsureFullDomeTerrainFlattened()
        {
            try
            {
                CasinoBuildingGenerator.AddCourtyardTerrainLeveler(transform);
                TerrainModifier[] tms = GetComponentsInChildren<TerrainModifier>(true);
                float targetLevelR = Mathf.Max(Radius + 1.0f, 24.0f);
                float targetSmoothR = targetLevelR + 7.0f;

                for (int i = 0; i < tms.Length; i++)
                {
                    TerrainModifier tm = tms[i];
                    if (tm == null) continue;
                    tm.m_level = true;
                    tm.m_levelRadius = targetLevelR;
                    tm.m_levelOffset = 0f;
                    tm.m_square = false;
                    tm.m_smooth = true;
                    tm.m_smoothRadius = targetSmoothR;
                    tm.m_smoothPower = 3f;
                    tm.m_paintCleared = true;
                    tm.m_paintType = TerrainModifier.PaintType.Paved;
                    tm.m_paintRadius = 16.0f;
                    tm.m_playerModifiction = false;

                    if (s_pokeHeightmapsMethod != null)
                    {
                        var ps = s_pokeHeightmapsMethod.GetParameters();
                        if (ps.Length == 0)
                        {
                            s_pokeHeightmapsMethod.Invoke(tm, null);
                        }
                        else if (ps.Length == 2 && ps[0].ParameterType == typeof(Vector3) && ps[1].ParameterType == typeof(float))
                        {
                            s_pokeHeightmapsMethod.Invoke(tm, new object[] { transform.position, targetSmoothR + 4f });
                        }
                    }
                }

                if (s_heightmapPokeMethod != null)
                {
                    List<Heightmap> hmaps = new List<Heightmap>();
                    Heightmap.FindHeightmap(transform.position, targetSmoothR + 6f, hmaps);
                    var hps = s_heightmapPokeMethod.GetParameters();
                    for (int i = 0; i < hmaps.Count; i++)
                    {
                        if (hmaps[i] == null) continue;
                        if (hps.Length == 1 && hps[0].ParameterType == typeof(bool))
                        {
                            s_heightmapPokeMethod.Invoke(hmaps[i], new object[] { false });
                        }
                        else if (hps.Length == 2 && hps[0].ParameterType == typeof(int) && hps[1].ParameterType == typeof(bool))
                        {
                            s_heightmapPokeMethod.Invoke(hmaps[i], new object[] { 0, false });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                CasinoModule.LogWarn("EnsureFullDomeTerrainFlattened note: " + ex.Message);
            }
        }

        /// <summary>
        /// Destroys all natural Mistlands obstacles (Yggdrasil roots, giant rock cliffs/crags, boulders, trees, shoots,
        /// bushes, ancient ruins, and monster spawners) touching or entering the Casino barrier field (Radius + 4.5m).
        /// </summary>
        public void PurgeEnvironmentAroundDome()
        {
            if (ZNet.instance != null && !ZNet.instance.IsServer())
            {
                // Clients only clean non-networked local clutter; server owns authoritative ZDO destruction
                PurgeObstaclesInternal(false);
                return;
            }
            PurgeObstaclesInternal(true);
        }

        private void PurgeObstaclesInternal(bool destroyNetworkedZdos)
        {
            Vector3 center = transform.position;
            float clearRadius = Radius + 4.5f;
            float clearRadiusSq = clearRadius * clearRadius;

            HashSet<int> processedIds = new HashSet<int>();

            // Pass 1: Physics.OverlapSphere catches giant 45m Mistlands cliffs (MineRock5) and 35m Yggdrasil roots (ResourceRoot)
            // even when their root pivot is 40m outside the dome!
            Collider[] cols = Physics.OverlapSphere(center, clearRadius, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null) continue;
                GameObject rootGo = ResolveObstacleRoot(c.gameObject);
                if (rootGo == null) continue;
                if (!processedIds.Add(rootGo.GetInstanceID())) continue;

                TryDestroyObstacleRoot(rootGo, center, destroyNetworkedZdos);
            }

            // Pass 2: Renderer-bounds check for oversized YggdrasilRoots & MineRock5 cliffs whose colliders may still be initializing
            ResourceRoot[] roots = UnityEngine.Object.FindObjectsByType<ResourceRoot>(FindObjectsSortMode.None);
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null) continue;
                GameObject rootGo = ResolveObstacleRoot(roots[i].gameObject);
                if (rootGo == null || !processedIds.Add(rootGo.GetInstanceID())) continue;
                if (DoesObjectTouchSphere(rootGo, center, clearRadius, clearRadiusSq))
                {
                    TryDestroyObstacleRoot(rootGo, center, destroyNetworkedZdos);
                }
            }

            MineRock5[] cliffs = UnityEngine.Object.FindObjectsByType<MineRock5>(FindObjectsSortMode.None);
            for (int i = 0; i < cliffs.Length; i++)
            {
                if (cliffs[i] == null) continue;
                GameObject rootGo = ResolveObstacleRoot(cliffs[i].gameObject);
                if (rootGo == null || !processedIds.Add(rootGo.GetInstanceID())) continue;
                if (DoesObjectTouchSphere(rootGo, center, clearRadius, clearRadiusSq))
                {
                    TryDestroyObstacleRoot(rootGo, center, destroyNetworkedZdos);
                }
            }
        }

        private GameObject ResolveObstacleRoot(GameObject go)
        {
            if (go == null) return null;
            if (go == gameObject || go.transform.IsChildOf(transform) || transform.IsChildOf(go.transform))
            {
                return null;
            }

            ZNetView znv = go.GetComponentInParent<ZNetView>();
            if (znv != null)
            {
                if (znv.gameObject == gameObject || znv.transform.IsChildOf(transform) || transform.IsChildOf(znv.transform))
                {
                    return null;
                }
                return znv.gameObject;
            }

            Transform top = go.transform;
            while (top.parent != null &&
                   top.parent.GetComponent<Location>() == null &&
                   top.parent.GetComponent<LocationProxy>() == null &&
                   top.parent.GetComponent<CasinoSanctuaryDome>() == null)
            {
                top = top.parent;
            }
            if (top.gameObject == gameObject || top.IsChildOf(transform) || transform.IsChildOf(top))
            {
                return null;
            }
            return top.gameObject;
        }

        private static bool DoesObjectTouchSphere(GameObject go, Vector3 center, float radius, float radiusSq)
        {
            if ((go.transform.position - center).sqrMagnitude <= radiusSq) return true;
            if (Utils.DistanceXZ(go.transform.position, center) > radius + 48f) return false;

            Renderer[] rends = go.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                Vector3 closest = r.bounds.ClosestPoint(center);
                if ((closest - center).sqrMagnitude <= radiusSq)
                {
                    return true;
                }
            }
            return false;
        }

        private void TryDestroyObstacleRoot(GameObject target, Vector3 domeCenter, bool destroyNetworkedZdos)
        {
            if (target == null) return;
            if (target == gameObject || target.transform.IsChildOf(transform) || transform.IsChildOf(target.transform)) return;

            // Strictly protect players, Casino NPCs, Casino tables, drops, graves, vehicles, and terrain/zone systems!
            if (target.GetComponent<Character>() != null) return;
            if (target.GetComponent<CasinoNpcController>() != null) return;
            if (target.GetComponent<CasinoMultiplayerTable>() != null) return;
            if (target.GetComponent<CasinoSanctuaryDome>() != null) return;
            if (target.GetComponent<ItemDrop>() != null) return;
            if (target.GetComponent<TombStone>() != null) return;
            if (target.GetComponent<Ship>() != null) return;
            if (target.GetComponent<Vagon>() != null) return;
            if (target.GetComponent<Heightmap>() != null) return;
            if (target.GetComponent<TerrainComp>() != null) return;
            if (target.GetComponent<TerrainModifier>() != null) return;
            if (target.GetComponent<Location>() != null) return;
            if (target.GetComponent<LocationProxy>() != null) return;
            if (target.GetComponent<EnvZone>() != null) return;
            if (target.GetComponent<WaterVolume>() != null) return;

            string prefabName = Utils.GetPrefabName(target) ?? target.name ?? "";
            if (prefabName.StartsWith("Casino", StringComparison.OrdinalIgnoreCase) ||
                prefabName.IndexOf("DvergrCasino", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return;
            }

            // Protect our 4 Casino hexagonal entrance doors
            if (prefabName.IndexOf("hexagonal_door", StringComparison.OrdinalIgnoreCase) >= 0 &&
                Utils.DistanceXZ(target.transform.position, domeCenter) <= 14f)
            {
                return;
            }

            bool isNaturalRockRootOrTree =
                target.GetComponent<ResourceRoot>() != null ||
                target.GetComponent<MineRock5>() != null ||
                target.GetComponent<MineRock>() != null ||
                target.GetComponent<TreeBase>() != null ||
                target.GetComponent<TreeLog>() != null ||
                target.GetComponentInChildren<ResourceRoot>(false) != null ||
                target.GetComponentInChildren<MineRock5>(false) != null ||
                target.GetComponentInChildren<MineRock>(false) != null;

            // Protect player-built Hammer/Cultivator pieces and any player-created ZDOs in the courtyard
            if (!isNaturalRockRootOrTree && target.GetComponent<Piece>() != null)
            {
                return;
            }
            ZNetView creatorCheckNv = target.GetComponent<ZNetView>();
            if (creatorCheckNv != null && creatorCheckNv.IsValid() && creatorCheckNv.GetZDO() != null &&
                creatorCheckNv.GetZDO().GetLong(ZDOVars.s_creator, 0L) != 0L)
            {
                return;
            }

            bool isWorldObstacle =
                isNaturalRockRootOrTree ||
                target.GetComponent<Destructible>() != null ||
                target.GetComponent<Pickable>() != null ||
                target.GetComponent<CreatureSpawner>() != null ||
                target.GetComponent<SpawnArea>() != null ||
                prefabName.IndexOf("yggdrasil", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("root", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("cliff", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("rock", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("stone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("shoot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("stubbe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("bush", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("shrub", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("fern", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("ribcage", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("cranium", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("mistlands_", StringComparison.OrdinalIgnoreCase) >= 0;

            if (!isWorldObstacle) return;

            ZNetView znv = target.GetComponent<ZNetView>();
            if (znv != null && znv.IsValid())
            {
                if (!destroyNetworkedZdos || ZNetScene.instance == null) return;
                if (!znv.IsOwner())
                {
                    znv.ClaimOwnership();
                }
                ZNetScene.instance.Destroy(target);
            }
            else
            {
                UnityEngine.Object.Destroy(target);
            }
        }

        private void RepelHostileMonsters()
        {
            List<Character> chars = Character.GetAllCharacters();
            if (chars == null || chars.Count == 0) return;

            Vector3 center = transform.position;
            float rKeepOut = Radius + 1.8f;
            float rKeepOutSq = rKeepOut * rKeepOut;

            for (int i = 0; i < chars.Count; i++)
            {
                Character ch = chars[i];
                if (ch == null || ch.IsPlayer()) continue;
                if (ch.GetComponent<CasinoNpcController>() != null) continue;

                Vector3 pos = ch.transform.position;
                float dx = pos.x - center.x;
                float dz = pos.z - center.z;
                float distSq = dx * dx + dz * dz;
                if (distSq > (rKeepOut + 6f) * (rKeepOut + 6f)) continue;

                // Clear AI aggro if its target is inside our sanctuary dome
                BaseAI ai = ch.GetBaseAI();
                if (ai != null)
                {
                    Character targetCreature = ai.GetTargetCreature();
                    if (targetCreature != null && IsPositionInsideAnyCasinoDome(targetCreature.transform.position, 0.5f))
                    {
                        if (s_setAlertedMethod != null)
                        {
                            try { s_setAlertedMethod.Invoke(ai, new object[] { false }); } catch { }
                        }
                    }
                }

                if (distSq < rKeepOutSq)
                {
                    float dist = Mathf.Sqrt(Mathf.Max(0.001f, distSq));
                    Vector3 outDir = dist > 0.05f
                        ? new Vector3(dx / dist, 0f, dz / dist)
                        : Vector3.forward;

                    Vector3 pushedPos = new Vector3(
                        center.x + outDir.x * (rKeepOut + 0.6f),
                        pos.y,
                        center.z + outDir.z * (rKeepOut + 0.6f));

                    ZNetView nv = ch.GetComponent<ZNetView>();
                    if (nv == null || !nv.IsValid() || nv.IsOwner())
                    {
                        ch.transform.position = pushedPos;
                        Rigidbody rb = ch.GetComponent<Rigidbody>();
                        if (rb != null && !rb.isKinematic)
                        {
                            rb.linearVelocity = outDir * 6.5f + Vector3.up * 0.5f;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Extracts Haldor & Hildir's authentic vanilla ForceField magic dome visual from Vendor_BlackForest / Hildir_camp
        /// once locations are available, keeping a clean inactive template ready to scale to our 20m Casino radius!
        /// </summary>
        public static void TryCaptureVanillaTraderForceField()
        {
            if (s_cachedVanillaForceFieldTemplate != null) return;
            if (Jotunn.Managers.ZoneManager.Instance == null) return;

            string[] donorLocs = new string[] { "Hildir_camp", "Vendor_BlackForest" };
            for (int i = 0; i < donorLocs.Length; i++)
            {
                ZoneSystem.ZoneLocation zl = Jotunn.Managers.ZoneManager.Instance.GetZoneLocation(donorLocs[i]);
                if (zl == null || !zl.m_prefab.IsValid) continue;

                try
                {
                    if (!zl.m_prefab.IsLoaded)
                    {
                        zl.m_prefab.Load();
                    }
                    // Hold reference so Unity never unloads the Trader ForceField shader/textures while in Mistlands!
                    zl.m_prefab.HoldReference();

                    GameObject locAsset = zl.m_prefab.Asset;
                    if (locAsset == null) continue;

                    Transform found = FindForceFieldChild(locAsset.transform);
                    if (found == null) continue;

                    if (s_templateHolder == null)
                    {
                        s_templateHolder = new GameObject("DvergrCasino_ForceFieldTemplateHolder");
                        UnityEngine.Object.DontDestroyOnLoad(s_templateHolder);
                        s_templateHolder.SetActive(false);
                    }

                    bool prevDisableInit = ZNetView.m_forceDisableInit;
                    ZNetView.m_forceDisableInit = true;
                    GameObject clone;
                    try
                    {
                        clone = UnityEngine.Object.Instantiate(found.gameObject, s_templateHolder.transform);
                    }
                    finally
                    {
                        ZNetView.m_forceDisableInit = prevDisableInit;
                    }
                    clone.name = "VanillaTraderForceFieldVisual";
                    clone.transform.localPosition = Vector3.zero;
                    clone.transform.localRotation = Quaternion.identity;

                    // Measure natural radius of the vanilla Trader dome (typically ~12.5m radius / 25m diameter)
                    float measuredRadius = EstimateLocalSphereRadius(clone);
                    s_cachedVanillaForceFieldBaseRadius = (measuredRadius > 1.0f) ? measuredRadius : 12.5f;

                    // Strip network/random components & any solid non-trigger colliders so players walk freely through the barrier
                    ZNetView[] nvs = clone.GetComponentsInChildren<ZNetView>(true);
                    for (int k = 0; k < nvs.Length; k++) if (nvs[k] != null) UnityEngine.Object.DestroyImmediate(nvs[k]);

                    RandomSpawn[] rss = clone.GetComponentsInChildren<RandomSpawn>(true);
                    for (int k = 0; k < rss.Length; k++) if (rss[k] != null) UnityEngine.Object.DestroyImmediate(rss[k]);

                    Collider[] cols = clone.GetComponentsInChildren<Collider>(true);
                    for (int k = 0; k < cols.Length; k++)
                    {
                        if (cols[k] != null && !cols[k].isTrigger)
                        {
                            UnityEngine.Object.DestroyImmediate(cols[k]);
                        }
                    }

                    s_cachedVanillaForceFieldTemplate = clone;
                    CasinoModule.LogInfo(string.Format(
                        "Captured authentic vanilla Trader ForceField dome from '{0}' (baseRadius={1:F2}m).",
                        donorLocs[i], s_cachedVanillaForceFieldBaseRadius));
                    return;
                }
                catch (Exception ex)
                {
                    CasinoModule.LogWarn("Note probing ForceField from " + donorLocs[i] + ": " + ex.Message);
                }
            }
        }

        private static Transform FindForceFieldChild(Transform root)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            // Pass 1: exact or partial "ForceField" object name (used in both Vendor_BlackForest and Hildir_camp!)
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name.IndexOf("ForceField", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return all[i];
                }
            }
            // Pass 2: material/shader named ForceField
            MeshRenderer[] mrs = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                MeshRenderer mr = mrs[i];
                if (mr == null || mr.sharedMaterial == null) continue;
                string mn = mr.sharedMaterial.name ?? "";
                string sn = mr.sharedMaterial.shader != null ? mr.sharedMaterial.shader.name : "";
                if (mn.IndexOf("ForceField", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sn.IndexOf("ForceField", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return mr.transform;
                }
            }
            return null;
        }

        private static float EstimateLocalSphereRadius(GameObject clone)
        {
            MeshFilter mf = clone.GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null)
            {
                float meshExt = Mathf.Max(mf.sharedMesh.bounds.extents.x, mf.sharedMesh.bounds.extents.z);
                float worldScale = Mathf.Max(
                    Mathf.Abs(mf.transform.lossyScale.x),
                    Mathf.Abs(mf.transform.lossyScale.z));
                if (worldScale < 0.01f) worldScale = Mathf.Max(mf.transform.localScale.x, clone.transform.localScale.x);
                float est = meshExt * worldScale;
                if (est > 1.0f) return est;
            }
            SphereCollider sc = clone.GetComponentInChildren<SphereCollider>(true);
            if (sc != null)
            {
                float est = sc.radius * Mathf.Max(sc.transform.localScale.x, clone.transform.localScale.x);
                if (est > 1.0f) return est;
            }
            return 12.5f;
        }

        private void BuildDomeVisualsAndDemister()
        {
            if (transform.Find("CasinoGoldenDomeVisual") != null) return;

            float r = Radius;

            // 1) Demister ForceField clearing 100% of Mistlands fog inside the entire dome + entrance margin
            if (transform.Find("CasinoDemisterField") == null)
            {
                GameObject demisterObj = new GameObject("CasinoDemisterField");
                demisterObj.transform.SetParent(transform, false);
                demisterObj.transform.localPosition = new Vector3(0f, 3.5f, 0f);

                ParticleSystemForceField psff = demisterObj.AddComponent<ParticleSystemForceField>();
                psff.shape = ParticleSystemForceFieldShape.Sphere;
                psff.startRange = 0f;
                psff.endRange = r + 8f;
                psff.gravity = -1.25f;

                Demister dem = demisterObj.AddComponent<Demister>();
                dem.m_forceField = psff;
            }

            // 2) Authentic Haldor / Hildir Vanilla ForceField Magic Dome Visual!
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                TryCaptureVanillaTraderForceField();

                if (s_cachedVanillaForceFieldTemplate != null)
                {
                    GameObject domeGo = UnityEngine.Object.Instantiate(s_cachedVanillaForceFieldTemplate, transform);
                    domeGo.name = "CasinoGoldenDomeVisual";
                    domeGo.transform.localPosition = Vector3.zero;
                    domeGo.transform.localRotation = Quaternion.identity;

                    float scaleRatio = r / Mathf.Max(1f, s_cachedVanillaForceFieldBaseRadius);
                    domeGo.transform.localScale = s_cachedVanillaForceFieldTemplate.transform.localScale * scaleRatio;
                    domeGo.SetActive(true);
                }
                else
                {
                    // Ultra-subtle translucent rim fallback if spawned before locations initialized
                    GameObject domeGo = new GameObject("CasinoGoldenDomeVisual");
                    domeGo.transform.SetParent(transform, false);
                    domeGo.transform.localPosition = Vector3.zero;

                    MeshFilter mf = domeGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = BuildSubtleFallbackDomeMesh(r, 36, 16);

                    MeshRenderer mr = domeGo.AddComponent<MeshRenderer>();
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.sharedMaterial = CreateGoldenBarrierMaterial();
                }
            }
        }

        private static Material CreateGoldenBarrierMaterial()
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Transparent");
            Material mat = new Material(sh);
            mat.name = "Mat_CasinoGoldenBarrier";
            mat.renderQueue = 3050;
            return mat;
        }

        private static Mesh BuildSubtleFallbackDomeMesh(float radius, int lonSegs, int latRings)
        {
            Mesh mesh = new Mesh();
            mesh.name = "Mesh_CasinoSubtleDome";

            int vertCount = (lonSegs + 1) * (latRings + 1);
            Vector3[] verts = new Vector3[vertCount];
            Color[] cols = new Color[vertCount];
            Vector2[] uvs = new Vector2[vertCount];

            int v = 0;
            for (int lat = 0; lat <= latRings; lat++)
            {
                float tLat = (float)lat / latRings;
                float phi = tLat * Mathf.PI * 0.5f;
                float y = Mathf.Sin(phi) * (radius * 0.94f) - 1.0f;
                float ringR = Mathf.Cos(phi) * radius;

                float alpha = Mathf.Pow(1f - tLat, 4.5f) * 0.06f + 0.008f;
                Color ringCol = new Color(0.72f, 0.88f, 1.0f, alpha);

                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float tLon = (float)lon / lonSegs;
                    float theta = tLon * Mathf.PI * 2f;
                    verts[v] = new Vector3(Mathf.Cos(theta) * ringR, y, Mathf.Sin(theta) * ringR);
                    cols[v] = ringCol;
                    uvs[v] = new Vector2(tLon, tLat);
                    v++;
                }
            }

            // Double-sided triangles (visible both from outside Mistlands and inside the courtyard)
            List<int> tris = new List<int>(lonSegs * latRings * 12);
            for (int lat = 0; lat < latRings; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int i0 = lat * (lonSegs + 1) + lon;
                    int i1 = i0 + 1;
                    int i2 = i0 + (lonSegs + 1);
                    int i3 = i2 + 1;

                    // Outer face
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    // Inner face
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }
            }

            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildDashedGroundRingMesh(float radius, float width, int dashes)
        {
            Mesh mesh = new Mesh();
            mesh.name = "Mesh_CasinoRuneRing";

            List<Vector3> verts = new List<Vector3>();
            List<Color> cols = new List<Color>();
            List<int> tris = new List<int>();

            Color goldCol = new Color(1.0f, 0.84f, 0.30f, 0.52f);
            float stepAng = (Mathf.PI * 2f) / dashes;

            for (int d = 0; d < dashes; d++)
            {
                float a0 = d * stepAng;
                float a1 = a0 + stepAng * 0.62f;

                int baseIdx = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a0) * (radius - width), 0f, Mathf.Sin(a0) * (radius - width)));
                verts.Add(new Vector3(Mathf.Cos(a0) * (radius + width), 0f, Mathf.Sin(a0) * (radius + width)));
                verts.Add(new Vector3(Mathf.Cos(a1) * (radius - width), 0f, Mathf.Sin(a1) * (radius - width)));
                verts.Add(new Vector3(Mathf.Cos(a1) * (radius + width), 0f, Mathf.Sin(a1) * (radius + width)));

                for (int k = 0; k < 4; k++) cols.Add(goldCol);

                tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
                tris.Add(baseIdx + 2); tris.Add(baseIdx + 1); tris.Add(baseIdx + 3);
                tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                tris.Add(baseIdx + 2); tris.Add(baseIdx + 3); tris.Add(baseIdx + 1);
            }

            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    public static class CasinoBarrierAndProtection
    {
        public static bool IsPositionInsideAnyCasinoDome(Vector3 worldPos, float extraMargin = 0f)
        {
            return CasinoSanctuaryDome.IsPositionInsideAnyCasinoDome(worldPos, extraMargin);
        }

        public static bool IsPositionInsideAnyCasinoBuilding(Vector3 worldPos, float extraMargin = 0.45f)
        {
            return CasinoSanctuaryDome.IsPositionInsideAnyCasinoBuilding(worldPos, extraMargin);
        }
    }

    // ========================================================================
    // HARMONY PROTECTION PATCHES: NPC IMMUNITY, PVP BLOCK, PROJECTILE SHIELD,
    // INDESTRUCTIBLE BUILDING & NO-BUILD SANCTUARY ZONE
    // ========================================================================
    [HarmonyPatch(typeof(Character), "Damage", new Type[] { typeof(HitData) })]
    public static class Patch_Character_Damage_CasinoSanctuary
    {
        public static bool Prefix(Character __instance, HitData hit)
        {
            if (!CasinoModule.IsActive || __instance == null) return true;

            // 1) All 3 Casino NPCs (Vegasir, Croupir, Hazardor) are 100% immortal anywhere
            if (__instance.GetComponent<CasinoNpcController>() != null)
            {
                return false;
            }

            // 2) Players inside the Casino dome are protected from PvP, monster splash, and combat damage
            if (__instance.IsPlayer() && CasinoSanctuaryDome.IsPositionInsideAnyCasinoDome(__instance.transform.position, 0.5f))
            {
                if (hit != null)
                {
                    Character attacker = hit.GetAttacker();
                    if (attacker != null && attacker.IsPlayer() && attacker == Player.m_localPlayer && attacker != __instance)
                    {
                        attacker.Message(MessageHud.MessageType.Center, "$cas_msg_pvp_blocked");
                    }
                }
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Projectile), "FixedUpdate")]
    public static class Patch_Projectile_FixedUpdate_CasinoDome
    {
        public static bool Prefix(Projectile __instance)
        {
            if (!CasinoModule.IsActive || __instance == null) return true;

            Vector3 pos = __instance.transform.position;
            if (CasinoSanctuaryDome.IsPositionInsideAnyCasinoDome(pos, 1.0f))
            {
                if (ZNetScene.instance != null)
                {
                    GameObject spark = ZNetScene.instance.GetPrefab("fx_shieldgenerator_domehit");
                    if (spark != null)
                    {
                        UnityEngine.Object.Instantiate(spark, pos, Quaternion.identity);
                    }
                }

                ZNetView nv = __instance.GetComponent<ZNetView>();
                if (nv != null && nv.IsValid())
                {
                    if (nv.IsOwner())
                    {
                        ZNetScene.instance.Destroy(__instance.gameObject);
                    }
                }
                else
                {
                    UnityEngine.Object.Destroy(__instance.gameObject);
                }
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(WearNTear), "Damage", new Type[] { typeof(HitData) })]
    public static class Patch_WearNTear_Damage_CasinoDome
    {
        public static bool Prefix(WearNTear __instance)
        {
            if (!CasinoModule.IsActive || __instance == null) return true;
            if (CasinoSanctuaryDome.IsPositionInsideAnyCasinoDome(__instance.transform.position, 1.0f))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Destructible), "Damage", new Type[] { typeof(HitData) })]
    public static class Patch_Destructible_Damage_CasinoDome
    {
        public static bool Prefix(Destructible __instance)
        {
            if (!CasinoModule.IsActive || __instance == null) return true;
            if (CasinoSanctuaryDome.IsPositionInsideAnyCasinoDome(__instance.transform.position, 1.0f))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Location), "IsInsideNoBuildLocation", new Type[] { typeof(Vector3) })]
    public static class Patch_Location_IsInsideNoBuildLocation_CasinoDome
    {
        public static void Postfix(Vector3 point, ref bool __result)
        {
            if (__result || !CasinoModule.IsActive) return;
            if (CasinoSanctuaryDome.IsPositionInsideAnyCasinoBuilding(point, 0.45f))
            {
                __result = true;
            }
        }
    }
}
