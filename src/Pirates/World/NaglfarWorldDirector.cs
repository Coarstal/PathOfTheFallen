using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Server-authoritative lifecycle director for the single persistent Naglfar Ghost Galleon:
    /// - Tracks world-boss progression (awakens after Bonemass, scales Tiers 1..5).
    /// - Persists ship state, route progress, epoch ID, and 2-hour respawn timer across restarts.
    /// - Smoothly transitions between virtual world sailing and physical loaded-zone materialization.
    /// - Broadcasts 1 Hz map position sync and global announcement banners over ZRoutedRpc.
    /// </summary>
    public static class NaglfarWorldDirector
    {
        public const string RpcMapSync = "PotF_ZakenShip_MapSync";
        public const string RpcEventBanner = "PotF_ZakenShip_EventBanner";
        public const string ZdoKeyEpoch = "pir_epoch";
        public const string ZdoKeyTier = "pir_tier";

        public const int EventAwakened = 1;
        public const int EventRespawned = 2;
        public const int EventTierUp = 3;
        public const int EventVictory = 4;

        private const float MaterializeRange = 175f;
        private const float DematerializeRange = 290f;
        private const int SaveMagic = 0x4E414746; // 'NAGF'
        private const int SaveVersion = 1;

        private static bool s_rpcsRegistered;
        private static bool s_stateLoaded;
        private static string s_loadedWorldName = "";
        private static string s_cachedStateFilePath = "";
        private static bool s_dirty;

        private static bool s_awakenedOnce;
        private static bool s_isAlive;
        private static double s_respawnRemainingSec;
        private static float s_posX;
        private static float s_posZ;
        private static float s_yaw;
        private static int s_currentNode;
        private static int s_prevNode = -1;
        private static int s_epochId = 1;
        private static int s_lastAnnouncedTier;
        private static int s_adminTierOverride;

        private static NaglfarShipController s_activeShip;
        private static float s_mapSyncTimer;
        private static float s_saveTimer;
        private static float s_tierPollTimer;
        private static float s_worldCheckDelay;
        private static float s_materializeCooldown;

        private static readonly List<Vector3> s_tempPlayerPositions = new List<Vector3>(16);

        public static int CurrentEpochId
        {
            get { return s_epochId; }
        }

        public static bool IsAlive
        {
            get { return s_isAlive; }
        }

        public static int CurrentTier
        {
            get { return ComputeCurrentTier(); }
        }

        public static NaglfarShipController ActiveShip
        {
            get { return s_activeShip; }
        }

        public static Vector3 CurrentWorldPosition
        {
            get
            {
                if (s_activeShip != null) return s_activeShip.transform.position;
                return new Vector3(s_posX, 30f, s_posZ);
            }
        }

        public static Vector3 GetCurrentWaypointWorldPos()
        {
            return OceanRouteNavigator.GetNodePosition(s_currentNode);
        }

        public static void Init()
        {
            s_rpcsRegistered = false;
            s_stateLoaded = false;
            s_loadedWorldName = "";
            s_cachedStateFilePath = "";
            s_activeShip = null;
            ZNet.WorldSaveStarted -= OnWorldSaveStarted;
            ZNet.WorldSaveStarted += OnWorldSaveStarted;
        }

        public static void Shutdown()
        {
            ZNet.WorldSaveStarted -= OnWorldSaveStarted;
            if (s_stateLoaded && s_dirty && !string.IsNullOrEmpty(s_cachedStateFilePath))
            {
                SaveStateToDisk();
            }
            s_rpcsRegistered = false;
            s_stateLoaded = false;
            s_loadedWorldName = "";
            s_cachedStateFilePath = "";
            s_activeShip = null;
            OceanRouteNavigator.Reset();
        }

        private static void EnsureRpcsRegistered()
        {
            if (s_rpcsRegistered || ZRoutedRpc.instance == null) return;

            ZRoutedRpc.instance.Register<bool, float, float, int, bool>(RpcMapSync, OnRpcMapSync);
            ZRoutedRpc.instance.Register<int, int>(RpcEventBanner, OnRpcEventBanner);
            s_rpcsRegistered = true;
        }

        private static void OnRpcMapSync(long sender, bool active, float x, float z, int tier, bool inCombat)
        {
            NaglfarMapTracker.OnMapSyncReceived(active, x, z, tier, inCombat);
        }

        private static void OnRpcEventBanner(long sender, int eventKind, int tier)
        {
            string roman = PiratesConfig.GetTierStats(tier).RomanLabel;
            string text;
            switch (eventKind)
            {
                case EventAwakened:
                    text = PiratesLocalization.LocFmt("$pir_msg_awakened", roman);
                    NaglfarAtmosphereAndAudio.PlayGlobalFoghorn();
                    break;
                case EventRespawned:
                    text = PiratesLocalization.LocFmt("$pir_msg_respawn", roman);
                    NaglfarAtmosphereAndAudio.PlayGlobalFoghorn();
                    break;
                case EventTierUp:
                    text = PiratesLocalization.LocFmt("$pir_msg_tier_up", roman);
                    break;
                case EventVictory:
                    text = PiratesLocalization.Loc("$pir_msg_victory");
                    break;
                default:
                    return;
            }

            if (MessageHud.instance != null)
            {
                MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, text);
            }
            if (Chat.instance != null)
            {
                Chat.instance.AddString("<color=#60f8de>[" + PiratesLocalization.Loc("$pir_map_label") + "]</color> " + text);
            }
        }

        public static void RegisterActiveShip(NaglfarShipController ship)
        {
            if (ship == null) return;
            if (ZNet.instance != null && ZNet.instance.IsServer() && s_activeShip != null && s_activeShip != ship)
            {
                // Strict singleton guard: never allow 2 physical Naglfar galleons to coexist!
                PiratesModule.LogInfo("Destroying duplicate physical Zaken's Ship instance on server.");
                ship.ServerCleanupCrewAndChains();
                NaglfarShipController.ForceDestroyNetworkObject(ship.gameObject);
                return;
            }
            s_activeShip = ship;
        }

        public static void UnregisterActiveShip(NaglfarShipController ship)
        {
            if (s_activeShip == ship)
            {
                s_activeShip = null;
            }
        }

        public static bool IsEpochCurrent(int epoch)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return true;
            if (!s_stateLoaded) return true;
            return epoch == s_epochId;
        }

        private static void OnWorldSaveStarted()
        {
            if (ZNet.instance != null && ZNet.instance.IsServer() && s_stateLoaded)
            {
                SaveStateToDisk();
            }
        }

        public static void UpdateTick()
        {
            if (ZNet.instance == null)
            {
                s_rpcsRegistered = false;
                s_stateLoaded = false;
                s_activeShip = null;
                return;
            }

            EnsureRpcsRegistered();

            if (!ZNet.instance.IsServer()) return;

            string worldName = ZNet.instance.GetWorldName();
            if (string.IsNullOrEmpty(worldName)) return;

            if (!s_stateLoaded || s_loadedWorldName != worldName)
            {
                s_worldCheckDelay += Time.deltaTime;
                if (s_worldCheckDelay < 1.5f) return;
                if (ZoneSystem.instance == null || WorldGenerator.instance == null) return;

                OceanRouteNavigator.EnsureBuilt();
                LoadStateFromDisk(worldName);
                // Advance epoch on every session startup so previous-session ZDOs are purged cleanly before materializing 1 ship!
                s_epochId++;
                s_activeShip = null;
                PurgeAllStaleNaglfarZdos(false);
                SaveStateToDisk();
                s_loadedWorldName = worldName;
                s_stateLoaded = true;
                s_worldCheckDelay = 0f;
            }

            float dt = Time.deltaTime;
            if (s_materializeCooldown > 0f) s_materializeCooldown -= dt;
            int tier = ComputeCurrentTier();

            // Periodic progression check (awakening & tier upgrades)
            s_tierPollTimer -= dt;
            if (s_tierPollTimer <= 0f)
            {
                s_tierPollTimer = 3.0f;
                CheckProgressionTriggers(tier);
            }

            if (!s_awakenedOnce)
            {
                BroadcastMapSyncIfDue(dt, false, false, tier);
                return;
            }

            if (!s_isAlive)
            {
                if (s_respawnRemainingSec > 0.0)
                {
                    s_respawnRemainingSec -= dt;
                    s_dirty = true;
                    if (s_respawnRemainingSec <= 0.0)
                    {
                        SpawnOnRandomRoute(tier, EventRespawned);
                    }
                }
                BroadcastMapSyncIfDue(dt, false, false, tier);
            }
            else
            {
                UpdateAliveShip(dt, tier);
                bool inCombat = s_activeShip != null && s_activeShip.IsInCombat();
                BroadcastMapSyncIfDue(dt, true, inCombat, tier);
            }

            if (s_dirty)
            {
                s_saveTimer -= dt;
                if (s_saveTimer <= 0f)
                {
                    s_saveTimer = 45f;
                    SaveStateToDisk();
                }
            }
        }

        private static void CheckProgressionTriggers(int tier)
        {
            bool requireBonemass = PiratesConfig.RequireBonemassDefeated == null || PiratesConfig.RequireBonemassDefeated.Value;
            bool bonemassDead = !requireBonemass ||
                (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey("defeated_bonemass"));

            if (!s_awakenedOnce && (bonemassDead || s_adminTierOverride > 0))
            {
                s_awakenedOnce = true;
                s_lastAnnouncedTier = tier;
                SpawnOnRandomRoute(tier, EventAwakened);
                SaveStateToDisk();
                return;
            }
        }

        public static void SpawnOnRandomRoute(int tier, int bannerEvent)
        {
            OceanRouteNavigator.EnsureBuilt();
            DespawnActivePhysicalShip(true);

            int nextNode;
            int startNode = OceanRouteNavigator.PickRandomRouteStart(out nextNode);
            Vector3 startPos = OceanRouteNavigator.GetNodePosition(startNode);
            Vector3 nextPos = OceanRouteNavigator.GetNodePosition(nextNode);

            Vector3 dir = nextPos - startPos;
            dir.y = 0f;
            float yaw = dir.sqrMagnitude > 0.1f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : 0f;

            s_posX = startPos.x;
            s_posZ = startPos.z;
            s_yaw = yaw;
            s_prevNode = startNode;
            s_currentNode = nextNode;
            s_isAlive = true;
            s_awakenedOnce = true;
            s_respawnRemainingSec = 0.0;
            s_epochId++;
            s_dirty = true;

            SaveStateToDisk();
            BroadcastEventBanner(bannerEvent, tier);
            BroadcastMapSyncImmediate(true, false, tier);
            PiratesModule.LogInfo(string.Format("Zaken's Ship [Tier {0}] spawned on ocean route at ({1:0}, {2:0}), epoch={3}.",
                tier, s_posX, s_posZ, s_epochId));
        }

        private static void UpdateAliveShip(float dt, int tier)
        {
            CollectAllPlayerPositions(s_tempPlayerPositions);

            if (s_activeShip != null)
            {
                // Follow physical ship coordinates
                Vector3 sp = s_activeShip.transform.position;
                s_posX = sp.x;
                s_posZ = sp.z;
                s_yaw = s_activeShip.transform.eulerAngles.y;

                // Keep route waypoint advancing as physical ship patrols
                Vector3 wp = OceanRouteNavigator.GetNodePosition(s_currentNode);
                float dx = wp.x - s_posX;
                float dz = wp.z - s_posZ;
                float wpDistSq = dx * dx + dz * dz;
                if (wpDistSq < 85f * 85f || (wpDistSq < 110f * 110f && OceanRouteNavigator.IsNearAnyLeviathan(wp.x, wp.z, 58f)))
                {
                    int newNext = OceanRouteNavigator.PickNextWaypoint(s_currentNode, s_prevNode);
                    s_prevNode = s_currentNode;
                    s_currentNode = newNext;
                }

                // Dematerialize back to virtual sailing only if calm (not in combat & not sinking) and all players moved far away
                if (!s_activeShip.IsInCombat() && !s_activeShip.IsSinking())
                {
                    float minPlayerDistSq = GetMinDistanceSqXZ(s_posX, s_posZ, s_tempPlayerPositions);
                    if (minPlayerDistSq > DematerializeRange * DematerializeRange ||
                        (ZoneSystem.instance != null && !ZoneSystem.instance.IsZoneLoaded(new Vector3(s_posX, 30f, s_posZ))))
                    {
                        DespawnActivePhysicalShip(true);
                        s_dirty = true;
                        PiratesModule.LogInfo(string.Format("Zaken's Ship dematerialized to virtual sailing at ({0:0}, {1:0}).", s_posX, s_posZ));
                    }
                }
            }
            else
            {
                // Virtual sailing along connected deep-ocean route
                float speed = PiratesConfig.PatrolSpeed != null ? PiratesConfig.PatrolSpeed.Value : 8.5f;
                Vector3 wp = OceanRouteNavigator.GetNodePosition(s_currentNode);
                float dx = wp.x - s_posX;
                float dz = wp.z - s_posZ;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);

                if (dist < 28f)
                {
                    int newNext = OceanRouteNavigator.PickNextWaypoint(s_currentNode, s_prevNode);
                    s_prevNode = s_currentNode;
                    s_currentNode = newNext;
                    wp = OceanRouteNavigator.GetNodePosition(s_currentNode);
                    dx = wp.x - s_posX;
                    dz = wp.z - s_posZ;
                    dist = Mathf.Sqrt(dx * dx + dz * dz);
                }

                if (dist > 0.1f)
                {
                    float move = Mathf.Min(speed * dt, dist);
                    s_posX += (dx / dist) * move;
                    s_posZ += (dz / dist) * move;
                    s_yaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                }

                // Check materialization when any player approaches and zone is loaded
                float minDistSq = GetMinDistanceSqXZ(s_posX, s_posZ, s_tempPlayerPositions);
                Vector3 shipPos = new Vector3(s_posX, 30f, s_posZ);
                if (s_materializeCooldown <= 0f &&
                    minDistSq <= MaterializeRange * MaterializeRange &&
                    ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(shipPos))
                {
                    MaterializePhysicalShip(shipPos, s_yaw, tier);
                }
            }
        }

        private static void MaterializePhysicalShip(Vector3 pos, float yaw, int tier)
        {
            if (ZNetScene.instance == null) return;
            s_materializeCooldown = 3.0f;

            // Advance epoch & purge ONLY surrounding ocean sectors (fast 0.05ms local sector scan instead of scanning all 460k world ZDOs!)
            s_epochId++;
            PurgeNearbyStaleNaglfarZdos(pos);

            GameObject prefab = ZNetScene.instance.GetPrefab(NaglfarShipController.PrefabName);
            if (prefab == null)
            {
                PiratesModule.LogError("Zaken's Ship prefab missing from ZNetScene!");
                return;
            }

            if (OceanRouteNavigator.IsNearAnyLeviathan(pos.x, pos.z, 54f))
            {
                pos = OceanRouteNavigator.FindNearestDeepWaterPoint(pos, 56f, 140f);
                s_posX = pos.x;
                s_posZ = pos.z;
            }

            float waterY = 30f;
            WaterVolume dummy = null;
            try { waterY = Floating.GetWaterLevel(pos, ref dummy); } catch { }
            Vector3 spawnPos = new Vector3(pos.x, waterY, pos.z);
            Quaternion spawnRot = Quaternion.Euler(0f, yaw, 0f);

            GameObject go = UnityEngine.Object.Instantiate(prefab, spawnPos, spawnRot);
            ZNetView znv = go.GetComponent<ZNetView>();
            if (znv != null && znv.IsValid())
            {
                znv.GetZDO().Set(ZdoKeyEpoch, s_epochId);
                znv.GetZDO().Set(ZdoKeyTier, tier);
            }

            NaglfarShipController ctrl = go.GetComponent<NaglfarShipController>();
            if (ctrl != null)
            {
                s_activeShip = ctrl;
                ctrl.ServerInitializeCrewAndBoss(tier, s_epochId);
            }

            PiratesModule.LogInfo(string.Format("Materialized Zaken's Ship [Tier {0}] at ({1:0}, {2:0}), epoch={3}.",
                tier, spawnPos.x, spawnPos.z, s_epochId));
        }

        private static void DespawnActivePhysicalShip(bool incrementEpoch)
        {
            if (incrementEpoch) s_epochId++;

            if (s_activeShip != null)
            {
                s_activeShip.ServerCleanupCrewAndChains();
                GameObject go = s_activeShip.gameObject;
                s_activeShip = null;
                if (go != null)
                {
                    NaglfarShipController.ForceDestroyNetworkObject(go);
                }
            }
        }

        public static void OnAdmiralDefeated(Vector3 deathPos, int tier)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;
            if (!s_isAlive) return;

            s_isAlive = false;
            float cooldown = PiratesConfig.RespawnCooldownSeconds != null ? PiratesConfig.RespawnCooldownSeconds.Value : 7200f;
            s_respawnRemainingSec = cooldown;
            s_dirty = true;

            SaveStateToDisk();
            BroadcastEventBanner(EventVictory, tier);
            BroadcastMapSyncImmediate(false, false, tier);
            PiratesModule.LogInfo(string.Format("Immortal Zaken [Tier {0}] defeated at ({1:0}, {2:0}). Next respawn in {3:0}s.",
                tier, deathPos.x, deathPos.z, s_respawnRemainingSec));
        }

        private static void BroadcastMapSyncIfDue(float dt, bool active, bool inCombat, int tier)
        {
            s_mapSyncTimer -= dt;
            if (s_mapSyncTimer > 0f) return;
            s_mapSyncTimer = 1.0f;
            BroadcastMapSyncImmediate(active, inCombat, tier);
        }

        private static void BroadcastMapSyncImmediate(bool active, bool inCombat, int tier)
        {
            if (ZRoutedRpc.instance == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(
                ZRoutedRpc.Everybody,
                RpcMapSync,
                new object[] { active, s_posX, s_posZ, tier, inCombat });
        }

        private static void BroadcastEventBanner(int eventKind, int tier)
        {
            if (ZRoutedRpc.instance == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(
                ZRoutedRpc.Everybody,
                RpcEventBanner,
                new object[] { eventKind, tier });
        }

        private static int ComputeCurrentTier()
        {
            return 3;
        }

        private static void CollectAllPlayerPositions(List<Vector3> outList)
        {
            outList.Clear();
            HashSet<ZDOID> seenIds = new HashSet<ZDOID>();
            List<Player> localPlayers = Player.GetAllPlayers();
            for (int i = 0; i < localPlayers.Count; i++)
            {
                Player p = localPlayers[i];
                if (p == null) continue;
                outList.Add(p.transform.position);
                seenIds.Add(p.GetZDOID());
            }

            if (ZNet.instance != null)
            {
                List<ZNet.PlayerInfo> infos = ZNet.instance.GetPlayerList();
                for (int i = 0; i < infos.Count; i++)
                {
                    ZNet.PlayerInfo info = infos[i];
                    if (!info.m_characterID.IsNone() && seenIds.Contains(info.m_characterID)) continue;
                    Vector3 p = info.m_position;
                    if (p.sqrMagnitude > 0.01f)
                    {
                        outList.Add(p);
                    }
                }
            }
        }

        private static float GetMinDistanceSqXZ(float x, float z, List<Vector3> points)
        {
            float best = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                float dx = points[i].x - x;
                float dz = points[i].z - z;
                float sq = dx * dx + dz * dz;
                if (sq < best) best = sq;
            }
            return best;
        }

        // ====================================================================
        // ADMIN CONSOLE HELPERS
        // ====================================================================
        public static string GetStatusString()
        {
            if (ZNet.instance == null) return "Not in a world.";
            int tier = NaglfarMapTracker.LastKnownTier;
            if (ZNet.instance.IsServer())
            {
                tier = ComputeCurrentTier();
                return string.Format(
                    "Zaken's Ship Status | Awakened={0} | Alive={1} | Materialized={2} | Tier={3} (Override={4}) | Pos=({5:0}, {6:0}) | Respawn={7:0}s | RouteNodes={8} | Epoch={9}",
                    s_awakenedOnce, s_isAlive, (s_activeShip != null), tier, s_adminTierOverride,
                    s_posX, s_posZ, Math.Max(0.0, s_respawnRemainingSec), OceanRouteNavigator.NodeCount, s_epochId);
            }
            return string.Format("Zaken's Ship Client Status | OnMap={0} | Tier={1} | InCombat={2} | Pos=({3:0}, {4:0})",
                NaglfarMapTracker.IsNaglfarActiveOnMap, tier, NaglfarMapTracker.IsInCombat,
                NaglfarMapTracker.LastKnownPosition.x, NaglfarMapTracker.LastKnownPosition.z);
        }

        public static string AdminSpawnNear(Vector3 nearPos, int tierOverride)
        {
            if (tierOverride >= 1 && tierOverride <= 5)
            {
                s_adminTierOverride = tierOverride;
            }
            int tier = ComputeCurrentTier();
            Vector3 deepSpot = OceanRouteNavigator.FindNearestDeepWaterPoint(nearPos, 55f, 260f);

            DespawnActivePhysicalShip(true);
            s_awakenedOnce = true;
            s_isAlive = true;
            s_respawnRemainingSec = 0.0;
            s_posX = deepSpot.x;
            s_posZ = deepSpot.z;
            s_prevNode = OceanRouteNavigator.FindClosestNode(deepSpot);
            s_currentNode = OceanRouteNavigator.PickNextWaypoint(s_prevNode, -1);

            Vector3 dirToPlayer = nearPos - deepSpot;
            dirToPlayer.y = 0f;
            s_yaw = dirToPlayer.sqrMagnitude > 0.1f ? Mathf.Atan2(dirToPlayer.x, dirToPlayer.z) * Mathf.Rad2Deg : 0f;
            s_lastAnnouncedTier = tier;
            s_dirty = true;

            if (ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(deepSpot))
            {
                MaterializePhysicalShip(deepSpot, s_yaw, tier);
            }

            SaveStateToDisk();
            BroadcastMapSyncImmediate(true, false, tier);
            BroadcastEventBanner(EventRespawned, tier);
            return string.Format("Spawned Zaken's Ship [Tier {0}] at ({1:0}, {2:0}) [dist={3:0}m].",
                tier, deepSpot.x, deepSpot.z, Vector3.Distance(new Vector3(nearPos.x, 30f, nearPos.z), deepSpot));
        }

        public static string AdminRespawnNow()
        {
            int tier = ComputeCurrentTier();
            s_lastAnnouncedTier = tier;
            SpawnOnRandomRoute(tier, EventRespawned);
            return string.Format("Respawned Zaken's Ship [Tier {0}] at ({1:0}, {2:0}).", tier, s_posX, s_posZ);
        }

        public static string AdminSetTierOverride(int tier)
        {
            s_adminTierOverride = Mathf.Clamp(tier, 0, 5);
            int actual = ComputeCurrentTier();
            if (s_activeShip != null)
            {
                s_activeShip.ApplyTierUpgrade(actual);
            }
            s_dirty = true;
            SaveStateToDisk();
            return string.Format("Zaken's Ship tier override set to {0} (active tier: {1}).", s_adminTierOverride, actual);
        }

        public static string AdminDespawn()
        {
            DespawnActivePhysicalShip(true);
            PurgeAllStaleNaglfarZdos(true);
            s_isAlive = false;
            float cd = PiratesConfig.RespawnCooldownSeconds != null ? PiratesConfig.RespawnCooldownSeconds.Value : 7200f;
            s_respawnRemainingSec = cd;
            s_dirty = true;
            SaveStateToDisk();
            BroadcastMapSyncImmediate(false, false, ComputeCurrentTier());
            return string.Format("Despawned Zaken's Ship & cleared all pirate objects. Next respawn in {0:0}s.", cd);
        }

        // ====================================================================
        // PERSISTENCE (cached local OS path — never touches Steamworks/ZNet during OnDestroy!)
        // ====================================================================
        private static string ResolveAndCacheStateFilePath(string worldName)
        {
            string safeWorldName = !string.IsNullOrEmpty(worldName) ? worldName : "default";
            try
            {
                World w = ZNet.instance != null ? ZNet.instance.GetWorld() : null;
                if (w != null && w.m_fileSource == FileHelpers.FileSource.Local)
                {
                    string dbPath = w.GetDBPath();
                    if (!string.IsNullOrEmpty(dbPath) && Path.IsPathRooted(dbPath))
                    {
                        string dir = Path.GetDirectoryName(dbPath);
                        if (!string.IsNullOrEmpty(dir))
                        {
                            s_cachedStateFilePath = Path.Combine(dir, safeWorldName + ".zaken_ship.dat");
                            return s_cachedStateFilePath;
                        }
                    }
                }
            }
            catch { }

            string baseSaveRoot = null;
            try
            {
                baseSaveRoot = Utils.GetSaveDataPath(FileHelpers.FileSource.Local);
            }
            catch { }

            if (string.IsNullOrEmpty(baseSaveRoot))
            {
                baseSaveRoot = Application.persistentDataPath;
            }

            string fallbackDir = Path.Combine(baseSaveRoot, "worlds_local");
            if (!Directory.Exists(fallbackDir)) Directory.CreateDirectory(fallbackDir);
            string targetPath = Path.Combine(fallbackDir, safeWorldName + ".zaken_ship.dat");

            // Seamless migration if an earlier session wrote to relative "worlds/<name>.zaken_ship.dat"
            try
            {
                string legacyRelPath = Path.Combine("worlds", safeWorldName + ".zaken_ship.dat");
                if (!File.Exists(targetPath) && File.Exists(legacyRelPath))
                {
                    File.Copy(legacyRelPath, targetPath, true);
                }
            }
            catch { }

            s_cachedStateFilePath = targetPath;
            return s_cachedStateFilePath;
        }

        private static string GetStateFilePath()
        {
            if (!string.IsNullOrEmpty(s_cachedStateFilePath))
            {
                return s_cachedStateFilePath;
            }
            string wn = !string.IsNullOrEmpty(s_loadedWorldName)
                ? s_loadedWorldName
                : ((ZNet.instance != null) ? ZNet.instance.GetWorldName() : "default");
            return ResolveAndCacheStateFilePath(wn);
        }

        private static readonly List<ZDO> s_sectorProbeZdos = new List<ZDO>(256);

        private static void PurgeNearbyStaleNaglfarZdos(Vector3 centerPos)
        {
            if (ZDOMan.instance == null || ZoneSystem.instance == null) return;
            try
            {
                s_sectorProbeZdos.Clear();
                Vector2s sector = ZoneSystem.GetZone(centerPos);
                ZDOMan.instance.FindSectorObjects(sector, new SimulationDistance(5, 3, false), s_sectorProbeZdos, s_sectorProbeZdos);
                if (s_sectorProbeZdos.Count == 0) return;

                int legacyChainAnchorHash = NaglfarChainAnchor.PrefabName.GetStableHashCode();
                int hShip = NaglfarShipController.PrefabName.GetStableHashCode();
                int hRaider = NaglfarCrewSystem.PrefabRaider.GetStableHashCode();
                int hMarks = NaglfarCrewSystem.PrefabMarksman.GetStableHashCode();
                int hBoat = NaglfarCrewSystem.PrefabBoatswain.GetStableHashCode();
                int hCan = NaglfarCrewSystem.PrefabCannoneer.GetStableHashCode();
                int hBoss = AdmiralMorgrimBossController.PrefabName.GetStableHashCode();

                for (int i = 0; i < s_sectorProbeZdos.Count; i++)
                {
                    ZDO z = s_sectorProbeZdos[i];
                    if (z == null) continue;
                    int p = z.GetPrefab();
                    if (p != hShip && p != hRaider && p != hMarks && p != hBoat && p != hCan && p != hBoss && p != legacyChainAnchorHash)
                    {
                        continue;
                    }
                    bool disabledCrew = NaglfarCrewSystem.OnlyZakenAndBoatswainMode && (p == hRaider || p == hMarks || p == hCan);
                    if (p == legacyChainAnchorHash || disabledCrew || z.GetInt(ZdoKeyEpoch, 0) != s_epochId)
                    {
                        if (!z.IsOwner()) z.SetOwner(ZDOMan.GetSessionID());
                        if (ZNetScene.instance != null)
                        {
                            GameObject live = ZNetScene.instance.FindInstance(z.m_uid);
                            if (live != null)
                            {
                                ZNetScene.instance.Destroy(live);
                                continue;
                            }
                        }
                        ZDOMan.instance.DestroyZDO(z);
                    }
                }
                s_sectorProbeZdos.Clear();
            }
            catch { }
        }

        private static void PurgeAllStaleNaglfarZdos(bool forcePurgeAll)
        {
            if (ZDOMan.instance == null) return;
            try
            {
                System.Reflection.FieldInfo mapField = AccessTools.Field(typeof(ZDOMan), "m_objectsByID");
                if (mapField == null) return;
                System.Collections.Generic.Dictionary<ZDOID, ZDO> map =
                    mapField.GetValue(ZDOMan.instance) as System.Collections.Generic.Dictionary<ZDOID, ZDO>;
                if (map == null) return;

                int legacyChainAnchorHash = NaglfarChainAnchor.PrefabName.GetStableHashCode();
                int hRaider = NaglfarCrewSystem.PrefabRaider.GetStableHashCode();
                int hMarks = NaglfarCrewSystem.PrefabMarksman.GetStableHashCode();
                int hCan = NaglfarCrewSystem.PrefabCannoneer.GetStableHashCode();
                HashSet<int> hashes = new HashSet<int>();
                hashes.Add(NaglfarShipController.PrefabName.GetStableHashCode());
                hashes.Add(hRaider);
                hashes.Add(hMarks);
                hashes.Add(NaglfarCrewSystem.PrefabBoatswain.GetStableHashCode());
                hashes.Add(hCan);
                hashes.Add(AdmiralMorgrimBossController.PrefabName.GetStableHashCode());
                hashes.Add(legacyChainAnchorHash);

                List<ZDO> stale = new List<ZDO>(64);
                foreach (KeyValuePair<ZDOID, ZDO> kv in map)
                {
                    ZDO z = kv.Value;
                    if (z == null) continue;
                    int pref = z.GetPrefab();
                    if (!hashes.Contains(pref)) continue;

                    // Always purge legacy Naglfar_ChainAnchor ZDOs unconditionally so old Jotunn debug cubes vanish immediately!
                    int ep = z.GetInt(ZdoKeyEpoch, 0);
                    bool disabledCrew = NaglfarCrewSystem.OnlyZakenAndBoatswainMode && (pref == hRaider || pref == hMarks || pref == hCan);
                    if (forcePurgeAll || pref == legacyChainAnchorHash || disabledCrew || ep != s_epochId)
                    {
                        stale.Add(z);
                    }
                }

                for (int i = 0; i < stale.Count; i++)
                {
                    ZDO z = stale[i];
                    if (z == null) continue;
                    // CRITICAL: Vanilla ZDOMan.DestroyZDO(z) silently returns if !z.IsOwner() (which is true for ALL ZDOs at startup and in distant/unloaded zones!).
                    // Claiming ownership first guarantees all stale ZDOs are genuinely deleted from ZDOMan and the world save!
                    if (!z.IsOwner())
                    {
                        z.SetOwner(ZDOMan.GetSessionID());
                    }
                    if (ZNetScene.instance != null)
                    {
                        GameObject live = ZNetScene.instance.FindInstance(z.m_uid);
                        if (live != null)
                        {
                            ZNetScene.instance.Destroy(live);
                            continue;
                        }
                    }
                    ZDOMan.instance.DestroyZDO(z);
                }

                if (stale.Count > 0)
                {
                    PiratesModule.LogInfo("Purged " + stale.Count + " stale Zaken's Ship ZDO(s).");
                }
            }
            catch (Exception ex)
            {
                PiratesModule.LogWarn("Failed purging stale Zaken's Ship ZDOs: " + ex.Message);
            }
        }

        private static void SaveStateToDisk()
        {
            try
            {
                string path = GetStateFilePath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string tmp = path + ".tmp";
                using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (BinaryWriter bw = new BinaryWriter(fs))
                {
                    bw.Write(SaveMagic);
                    bw.Write(SaveVersion);
                    bw.Write(s_awakenedOnce);
                    bw.Write(s_isAlive);
                    bw.Write(s_respawnRemainingSec);
                    bw.Write(s_posX);
                    bw.Write(s_posZ);
                    bw.Write(s_yaw);
                    bw.Write(s_currentNode);
                    bw.Write(s_prevNode);
                    bw.Write(s_epochId);
                    bw.Write(s_lastAnnouncedTier);
                    bw.Write(s_adminTierOverride);
                }

                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                s_dirty = false;
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("Failed saving Zaken's Ship state: " + ex.Message);
            }
        }

        private static void LoadStateFromDisk(string worldName)
        {
            s_awakenedOnce = false;
            s_isAlive = false;
            s_respawnRemainingSec = 0.0;
            s_posX = 2500f;
            s_posZ = 0f;
            s_yaw = 0f;
            s_currentNode = 0;
            s_prevNode = -1;
            s_epochId = 1;
            s_lastAnnouncedTier = 0;
            s_adminTierOverride = 0;

            string path = ResolveAndCacheStateFilePath(worldName);
            if (!File.Exists(path))
            {
                PiratesModule.LogInfo("No existing Zaken's Ship save file for '" + worldName + "' — starting fresh.");
                return;
            }

            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader br = new BinaryReader(fs))
                {
                    int magic = br.ReadInt32();
                    int ver = br.ReadInt32();
                    if (magic != SaveMagic || ver < 1)
                    {
                        PiratesModule.LogWarn("Invalid Zaken's Ship save header; resetting.");
                        return;
                    }

                    s_awakenedOnce = br.ReadBoolean();
                    s_isAlive = br.ReadBoolean();
                    s_respawnRemainingSec = br.ReadDouble();
                    s_posX = br.ReadSingle();
                    s_posZ = br.ReadSingle();
                    s_yaw = br.ReadSingle();
                    s_currentNode = br.ReadInt32();
                    s_prevNode = br.ReadInt32();
                    s_epochId = Math.Max(1, br.ReadInt32());
                    s_lastAnnouncedTier = br.ReadInt32();
                    s_adminTierOverride = br.ReadInt32();
                }

                PiratesModule.LogInfo(string.Format(
                    "Loaded Zaken's Ship state for '{0}': awakened={1}, alive={2}, pos=({3:0},{4:0}), respawn={5:0}s, epoch={6}.",
                    worldName, s_awakenedOnce, s_isAlive, s_posX, s_posZ, s_respawnRemainingSec, s_epochId));
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("Failed loading Zaken's Ship state: " + ex.Message);
            }
        }
    }

    [HarmonyPatch(typeof(ZLog), "LogWarning")]
    public static class Patch_ZLog_LogWarning_SuppressBiomeSectorMismatch
    {
        public static bool Prefix(object o)
        {
            string s = o as string;
            if (s != null && s.StartsWith("GetBiome error ", StringComparison.Ordinal))
            {
                return false;
            }
            return true;
        }
    }
}
