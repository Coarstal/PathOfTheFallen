using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace DvergrCasino
{
    /// <summary>
    /// Assembles the authentic 3-Story Mistlands Dvergr Casino Manor (Mistlands_DvergrCasino),
    /// registers the 5 interactive multiplayer gaming stations & 3 Dvergr NPCs,
    /// spawns it uniquely in Mistlands (including retro-generation for existing saves),
    /// and reveals the custom Dvergr Casino map icon within ~300m.
    /// </summary>
    public static class CasinoBuildingGenerator
    {
        public const string LocationName = "Mistlands_DvergrCasino";
        public const string GlobalKeyLockedPosPrefix = "cas_pos_";
        public const string RpcBroadcastCasinoPin = "CAS_BroadcastMapPin";

        public const string PrefabTableRoulette = "CasinoTable_Roulette";
        public const string PrefabTableBlackjack = "CasinoTable_Blackjack";
        public const string PrefabTablePoker = "CasinoTable_Poker";
        public const string PrefabTablePokerVIP = "CasinoTable_PokerVIP";
        public const string PrefabTableDice = "CasinoTable_Dice";
        public const string PrefabMachineSlots = "CasinoMachine_Slots";

        private static bool s_stationPrefabsRegistered;
        private static bool s_locationRegistered;
        private static GameObject s_locationContainer;

        private static float s_discoveryPollTimer;
        private static Shader s_cachedValheimShader;
        private static bool s_hammerBuilderModeEnabled;
        private static bool s_verifiedExistingWorldThisSession;
        private static ZRoutedRpc s_registeredPinRpcInstance;
        private static Minimap.PinData s_casinoMapPin;
        private static Vector3 s_pinnedWorldPos = Vector3.zero;

        private static readonly System.Reflection.FieldInfo s_minimapPinsField =
            AccessTools.Field(typeof(Minimap), "m_pins");

        private static readonly System.Reflection.MethodInfo s_zsGetLocation =
            AccessTools.Method(typeof(ZoneSystem), "GetLocation", new Type[] { typeof(string) });
        private static readonly System.Reflection.MethodInfo s_zsIsZoneGenerated =
            AccessTools.Method(typeof(ZoneSystem), "IsZoneGenerated");
        private static readonly System.Reflection.MethodInfo s_zsRegisterLocation =
            AccessTools.Method(typeof(ZoneSystem), "RegisterLocation");
        private static readonly System.Reflection.FieldInfo s_zsGeneratedZonesField =
            AccessTools.Field(typeof(ZoneSystem), "m_generatedZones");
        private static readonly System.Reflection.MethodInfo s_itemStandGetAttachPrefab =
            AccessTools.Method(typeof(ItemStand), "GetAttachPrefab", new Type[] { typeof(GameObject) });
        private static readonly System.Reflection.MethodInfo s_itemStandGetAttachGo =
            AccessTools.Method(typeof(ItemStand), "GetAttachGameObject", new Type[] { typeof(GameObject) });
        private static readonly System.Reflection.MethodInfo s_itemStandGetOrientationSettings =
            AccessTools.Method(typeof(ItemStand), "GetOrientationSettings");

        public static void Init()
        {
            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;
            ZoneManager.OnVanillaLocationsAvailable += OnVanillaLocationsAvailable;
        }

        public static void Shutdown()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            ZoneManager.OnVanillaLocationsAvailable -= OnVanillaLocationsAvailable;
            s_stationPrefabsRegistered = false;
            s_locationRegistered = false;
            s_registeredPinRpcInstance = null;
            s_casinoMapPin = null;
        }

        public static void EnsurePinRpcRegistered()
        {
            if (ZRoutedRpc.instance == null || s_registeredPinRpcInstance == ZRoutedRpc.instance) return;
            try
            {
                ZRoutedRpc.instance.Register<Vector3>(RpcBroadcastCasinoPin, OnReceiveBroadcastCasinoPin);
                s_registeredPinRpcInstance = ZRoutedRpc.instance;
            }
            catch { }
        }

        private static void OnReceiveBroadcastCasinoPin(long sender, Vector3 pos)
        {
            if (pos.sqrMagnitude < 1f) return;
            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                SaveLockedCasinoPosGlobalKey(pos);
            }
            EnsureCasinoMapPin(pos);
        }

        public static void BroadcastAndLockCasinoPosition(Vector3 pos)
        {
            if (pos.sqrMagnitude < 1f) return;
            EnsurePinRpcRegistered();
            SaveLockedCasinoPosGlobalKey(pos);
            EnsureCasinoMapPin(pos);

            if (ZRoutedRpc.instance != null)
            {
                try
                {
                    ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RpcBroadcastCasinoPin, pos);
                }
                catch { }
            }
        }

        private static void OnVanillaPrefabsAvailable()
        {
            if (!CasinoModule.IsActive) return;
            try
            {
                CasinoNpcController.RegisterNpcPrefabs();
                RegisterGamingStationPrefabs();
                CasinoSanctuaryDome.TryCaptureVanillaTraderForceField();
            }
            catch (Exception ex)
            {
                CasinoModule.LogError("Failed registering Casino NPCs / Gaming Stations: " + ex);
            }
        }

        private static void OnVanillaLocationsAvailable()
        {
            if (!CasinoModule.IsActive || s_locationRegistered) return;
            try
            {
                CasinoNpcController.RegisterNpcPrefabs();
                RegisterGamingStationPrefabs();
                CasinoSanctuaryDome.TryCaptureVanillaTraderForceField();

                // Crucial: create the Location container via CreateLocationContainer(LocationName) FIRST!
                // Jotunn parents it under its inactive PrefabContainer (activeInHierarchy == false),
                // so child ZNetViews NEVER run Awake() or pollute ZNetScene.m_instances during blueprint assembly!
                s_locationContainer = ZoneManager.Instance.CreateLocationContainer(LocationName);
                AssembleThreeStoryDvergrCasino(s_locationContainer.transform, false);

                // Attach our golden sanctuary dome & Demister directly onto the location container
                if (s_locationContainer.GetComponent<CasinoSanctuaryDome>() == null)
                {
                    s_locationContainer.AddComponent<CasinoSanctuaryDome>();
                }

                int qty = CasinoConfig.WorldCandidateCount != null ? Mathf.Clamp(CasinoConfig.WorldCandidateCount.Value, 1, 20) : 8;
                LocationConfig locCfg = new LocationConfig
                {
                    Biome = Heightmap.Biome.Mistlands,
                    BiomeArea = Heightmap.BiomeArea.Everything,
                    Quantity = qty,
                    Priotized = true,
                    Unique = true, // First candidate loaded locks as the single unique Casino in the world (like Haldor/Hildir)
                    ExteriorRadius = 25f,
                    ClearArea = true,
                    MinAltitude = 1.5f,
                    MaxAltitude = 1000f,
                    MinTerrainDelta = 0f,
                    MaxTerrainDelta = 11f,
                    RandomRotation = false,
                    SlopeRotation = false,
                    Group = "DvergrCasino",
                    MinDistanceFromSimilar = 512f,
                    IconAlways = false,
                    IconPlaced = false // Controlled precisely by our 300m custom map pin discovery!
                };

                CustomLocation customLoc = new CustomLocation(s_locationContainer, false, locCfg);
                ZoneManager.Instance.AddCustomLocation(customLoc);

                // Configure vanilla Location fields for discover banner & no-build protection
                if (customLoc.Location != null)
                {
                    customLoc.Location.m_noBuild = true;
                    customLoc.Location.m_noBuildRadiusOverride = CasinoConfig.BarrierRadius != null ? CasinoConfig.BarrierRadius.Value : 23f;
                    customLoc.Location.m_clearArea = true;
                    customLoc.Location.m_discoverLabel = "$cas_location_name";
                    customLoc.Location.m_applyRandomDamage = false;
                }

                s_locationRegistered = true;
                ZoneManager.OnVanillaLocationsAvailable -= OnVanillaLocationsAvailable;
                CasinoModule.LogInfo("Registered 3-Story Mistlands_DvergrCasino CustomLocation (qty=" + qty + ").");
            }
            catch (Exception ex)
            {
                CasinoModule.LogError("Failed building Mistlands_DvergrCasino location: " + ex);
            }
        }

        // ====================================================================
        // 5 INTERACTIVE NETWORKED GAMING STATIONS (2ND FLOOR)
        // ====================================================================
        private static void RegisterGamingStationPrefabs()
        {
            if (s_stationPrefabsRegistered && PrefabManager.Instance.GetPrefab(PrefabTableRoulette) != null)
            {
                return;
            }

            RegisterTablePrefab(PrefabTableRoulette, CasinoGameKind.Roulette, new Color(0.10f, 0.42f, 0.22f, 1f));
            RegisterTablePrefab(PrefabTableBlackjack, CasinoGameKind.Blackjack, new Color(0.12f, 0.36f, 0.24f, 1f));
            RegisterTablePrefab(PrefabTablePoker, CasinoGameKind.Poker, new Color(0.11f, 0.24f, 0.44f, 1f));
            RegisterTablePrefab(PrefabTablePokerVIP, CasinoGameKind.Poker, new Color(0.36f, 0.14f, 0.18f, 1f));
            RegisterTablePrefab(PrefabTableDice, CasinoGameKind.Dice, new Color(0.38f, 0.14f, 0.16f, 1f));
            RegisterSlotMachinePrefab(PrefabMachineSlots);

            s_stationPrefabsRegistered = true;
        }

        private static void RegisterTablePrefab(string prefabName, CasinoGameKind kind, Color feltColor)
        {
            if (PrefabManager.Instance.GetPrefab(prefabName) != null) return;

            GameObject root = PrefabManager.Instance.CreateEmptyPrefab(prefabName, true);
            if (root == null) return;

            StripRootEmptyPrefabPlaceholderCube(root);

            ZNetView znv = root.GetComponent<ZNetView>();
            if (znv != null) znv.m_persistent = true;

            // Main interaction & tabletop collider
            BoxCollider mainBox = root.GetComponent<BoxCollider>();
            if (mainBox == null) mainBox = root.AddComponent<BoxCollider>();
            mainBox.center = new Vector3(0f, 0.46f, -0.05f);
            mainBox.size = (kind == CasinoGameKind.Roulette)
                ? new Vector3(2.68f, 0.94f, 1.44f)
                : new Vector3(2.46f, 0.94f, 1.48f);

            // Custom sculpted 3D Dvergr Casino table + Nano Banana felts + properly oriented curved stools & SeatAnchors!
            Casino3DFurnitureBuilder.BuildTableVisualHierarchy(root, kind);

            // Compact local tabletop accent glow (non-shadowed, tight range to avoid multi-light overdraw)
            AddWarmLight(root.transform, "TableGlow", new Vector3(0f, 1.45f, -0.05f), new Color(1.0f, 0.82f, 0.44f), 2.8f, 0.75f);

            CasinoMultiplayerTable tableComp = root.AddComponent<CasinoMultiplayerTable>();
            tableComp.GameKind = kind;
            if (string.Equals(prefabName, PrefabTablePokerVIP, StringComparison.OrdinalIgnoreCase))
            {
                tableComp.IsDedicatedVipPokerTable = true;
                tableComp.IsHighStakesPoker = true;
            }
            root.AddComponent<CasinoTableLiveVisuals>();

            RegisterAsOptionalHammerPiece(root, tableComp.GetObjectTitleToken());
        }

        private static void RegisterSlotMachinePrefab(string prefabName)
        {
            if (PrefabManager.Instance.GetPrefab(prefabName) != null) return;

            GameObject root = PrefabManager.Instance.CreateEmptyPrefab(prefabName, true);
            if (root == null) return;

            StripRootEmptyPrefabPlaceholderCube(root);

            ZNetView znv = root.GetComponent<ZNetView>();
            if (znv != null) znv.m_persistent = true;

            BoxCollider box = root.GetComponent<BoxCollider>();
            if (box == null) box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.02f, -0.02f);
            box.size = new Vector3(1.06f, 2.06f, 0.86f);

            // Custom sculpted Black-Marble, Riveted Brass, Bronze-Geared & Glowing Cyan Eitr-Tube 3D Slot Machine!
            Casino3DFurnitureBuilder.BuildSlotMachineVisualHierarchy(root);

            AddWarmLight(root.transform, "SlotEitrGlow", new Vector3(0f, 1.30f, -0.52f), new Color(0.35f, 0.78f, 0.72f), 2.0f, 0.24f);

            CasinoMultiplayerTable machineComp = root.AddComponent<CasinoMultiplayerTable>();
            machineComp.GameKind = CasinoGameKind.Slots;
            root.AddComponent<CasinoTableLiveVisuals>();

            RegisterAsOptionalHammerPiece(root, machineComp.GetObjectTitleToken());
        }

        private static void RegisterAsOptionalHammerPiece(GameObject root, string nameToken)
        {
            Piece pc = root.GetComponent<Piece>();
            if (pc == null)
            {
                pc = root.AddComponent<Piece>();
            }
            pc.m_name = nameToken;
            pc.m_description = nameToken;
            pc.m_canBeRemoved = true;
            pc.m_randomInitBuildRotation = false;
            pc.m_groundOnly = false;
            pc.m_noInWater = false;

            GameObject donorPieceObj = PrefabManager.Instance != null ? PrefabManager.Instance.GetPrefab("piece_table") : null;
            if (donorPieceObj == null && PrefabManager.Instance != null) donorPieceObj = PrefabManager.Instance.GetPrefab("piece_workbench");
            Piece donorPiece = donorPieceObj != null ? donorPieceObj.GetComponent<Piece>() : null;
            if (donorPiece != null && donorPiece.m_placeEffect != null)
            {
                pc.m_placeEffect = donorPiece.m_placeEffect;
            }

            WearNTear wnt = root.GetComponent<WearNTear>();
            if (wnt == null)
            {
                wnt = root.AddComponent<WearNTear>();
                wnt.m_health = 5000f;
                wnt.m_noRoofWear = true;
                wnt.m_noSupportWear = true;
            }

            GameObject woodObj = PrefabManager.Instance != null ? PrefabManager.Instance.GetPrefab("Wood") : null;
            ItemDrop woodDrop = woodObj != null ? woodObj.GetComponent<ItemDrop>() : null;
            if (woodDrop != null)
            {
                pc.m_resources = new Piece.Requirement[]
                {
                    new Piece.Requirement { m_resItem = woodDrop, m_amount = 1, m_recover = true }
                };
            }
            else
            {
                pc.m_resources = new Piece.Requirement[0];
            }

            pc.m_icon = CasinoChipSystem.GetChipSprite();
            pc.m_enabled = false; // Toggled ON for level-designers via 'casino buildmode' console command!

            // Pass fixReference = false with direct Piece setup (FixConfig = false) so Jotunn's MockManager
            // never reflects over or mutates/destroys our procedural gaming station prefabs!
            CustomPiece customPiece = new CustomPiece(root, "Hammer", false);
            customPiece.FixReference = false;
            PieceManager.Instance.AddPiece(customPiece);
        }

        internal static void EnsureGamingStationsInZNetScene(ZNetScene zns)
        {
            if (!CasinoModule.IsActive || zns == null) return;
            RegisterGamingStationPrefabs();

            string[] stationNames = new string[]
            {
                PrefabTableRoulette, PrefabTableBlackjack, PrefabTablePoker, PrefabTablePokerVIP, PrefabTableDice, PrefabMachineSlots
            };

            for (int i = 0; i < stationNames.Length; i++)
            {
                string name = stationNames[i];
                if (zns.GetPrefab(name) != null)
                {
                    continue;
                }

                GameObject prefab = PrefabManager.Instance != null ? PrefabManager.Instance.GetPrefab(name) : null;
                if (prefab != null && PrefabManager.Instance != null)
                {
                    PrefabManager.Instance.RegisterToZNetScene(prefab);
                }
            }
        }

        public static bool ToggleHammerBuilderMode()
        {
            s_hammerBuilderModeEnabled = !s_hammerBuilderModeEnabled;
            string[] stationNames = new string[]
            {
                PrefabTableRoulette, PrefabTableBlackjack, PrefabTablePoker, PrefabTablePokerVIP, PrefabTableDice, PrefabMachineSlots
            };

            for (int i = 0; i < stationNames.Length; i++)
            {
                GameObject go = PrefabManager.Instance != null ? PrefabManager.Instance.GetPrefab(stationNames[i]) : null;
                if (go == null && ZNetScene.instance != null) go = ZNetScene.instance.GetPrefab(stationNames[i]);
                Piece pc = go != null ? go.GetComponent<Piece>() : null;
                if (pc != null)
                {
                    pc.m_enabled = s_hammerBuilderModeEnabled;
                }
            }

            if (Player.m_localPlayer != null)
            {
                var upd = AccessTools.Method(typeof(Player), "UpdateKnownRecipesList");
                if (upd != null)
                {
                    try { upd.Invoke(Player.m_localPlayer, null); } catch { }
                }
            }
            return s_hammerBuilderModeEnabled;
        }

        public static void RefreshLocationContainerFromBlueprint()
        {
            if (s_locationContainer == null) return;
            for (int i = s_locationContainer.transform.childCount - 1; i >= 0; i--)
            {
                Transform ch = s_locationContainer.transform.GetChild(i);
                if (ch != null && ch.GetComponent<CasinoSanctuaryDome>() == null &&
                    ch.name != "CasinoGoldenDomeVisual" && ch.name != "CasinoGoldenRuneRing" && ch.name != "CasinoDemisterField")
                {
                    UnityEngine.Object.DestroyImmediate(ch.gameObject);
                }
            }
            AssembleThreeStoryDvergrCasino(s_locationContainer.transform, false);
        }

        // ====================================================================
        // AUTHENTIC 3-STORY MISTLANDS DVERGR MANOR ASSEMBLY (12m x 12m, 3 FLOORS)
        // Exact top-of-floor walking surfaces: Y1 = 1.20m, Y2 = 5.20m, Y3 = 9.20m, YRoof = 13.20m
        // ====================================================================
        public static void AssembleThreeStoryDvergrCasino(Transform root, bool spawnLiveInScene = false)
        {
            // If a custom player-built blueprint exists (in BepInEx/config/DvergrCasino_Blueprint.txt or embedded in DLL),
            // build THAT exact custom house instead of the default procedural layout!
            List<CasinoBlueprintEntry> customBp = CasinoBlueprintSystem.GetOrLoadBlueprint();
            if (customBp != null && customBp.Count > 0)
            {
                CasinoBlueprintSystem.AssembleFromBlueprint(customBp, root, spawnLiveInScene);
                return;
            }

            const float Y1 = 1.20f;    // 1st Floor exact walking surface: Vegasir Cashier Exchange
            const float Y2 = 5.20f;    // 2nd Floor exact walking surface: Croupir & 5 Casino Games
            const float Y3 = 9.20f;    // 3rd Floor exact walking surface: Hazardor's Idol Vault
            const float YRoof = 13.20f;

            // 0) Vanilla TerrainModifier leveling & paving a flat courtyard plaza at root y = 0.0m!
            AddCourtyardTerrainLeveler(root);

            Transform structRoot = new GameObject("StaticArchitecture").transform;
            structRoot.SetParent(root, false);

            // 1) Deep Black-Marble Foundation Plinth (from Y1 = 1.20m down to -5.0m so hillsides/cliffs never gap) + Front Steps
            for (int gx = -5; gx <= 5; gx += 2)
            {
                for (int gz = -5; gz <= 5; gz += 2)
                {
                    PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(gx, Y1 - 0.3f, gz), Quaternion.identity, Vector3.one);
                    PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(gx, Y1 - 2.3f, gz), Quaternion.identity, Vector3.one);
                    PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(gx, Y1 - 4.3f, gz), Quaternion.identity, Vector3.one);
                }
            }

            // Front porch at z = -7 (top at Y1 = 1.20m) & 4 wide Black-Marble steps down to courtyard ground y = 0.0m
            PlaceStaticTopAt("blackmarble_floor", structRoot, new Vector3(-1f, Y1, -7f), Quaternion.identity, Vector3.one);
            PlaceStaticTopAt("blackmarble_floor", structRoot, new Vector3(1f, Y1, -7f), Quaternion.identity, Vector3.one);
            PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(-1f, Y1 - 0.3f, -7f), Quaternion.identity, Vector3.one);
            PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(1f, Y1 - 0.3f, -7f), Quaternion.identity, Vector3.one);

            for (int st = 0; st < 4; st++)
            {
                float stepTopY = 0.30f * (4 - st); // 1.20 -> 0.90 -> 0.60 -> 0.30
                float stepZ = -8.2f - st * 0.75f;
                PlaceStaticTopAt("blackmarble_2x1x1", structRoot, new Vector3(-1f, stepTopY, stepZ), Quaternion.identity, Vector3.one);
                PlaceStaticTopAt("blackmarble_2x1x1", structRoot, new Vector3(1f, stepTopY, stepZ), Quaternion.identity, Vector3.one);
            }
            AddInvisibleSmoothStairRamp(structRoot, "PorchEntryRamp", new Vector3(0f, 0f, -11.2f), new Vector3(0f, Y1, -7.8f), 3.9f);
            PlaceStaticBottomAt("piece_dvergr_lantern_pole", structRoot, new Vector3(-2.7f, 0f, -9.2f), Quaternion.identity, Vector3.one);
            PlaceStaticBottomAt("piece_dvergr_lantern_pole", structRoot, new Vector3(2.7f, 0f, -9.2f), Quaternion.identity, Vector3.one);

            // 2) Floor Grids: Top surface aligned to exact Y1, Y2, Y3, YRoof!
            for (int gx = -5; gx <= 5; gx += 2)
            {
                for (int gz = -5; gz <= 5; gz += 2)
                {
                    PlaceStaticTopAt("blackmarble_floor", structRoot, new Vector3(gx, Y1, gz), Quaternion.identity, Vector3.one);

                    bool eastStairOpening = (gx == 5 && gz >= -3 && gz <= 3);
                    if (!eastStairOpening)
                    {
                        PlaceStaticTopAt("blackmarble_floor", structRoot, new Vector3(gx, Y2, gz), Quaternion.identity, Vector3.one);
                    }

                    bool westStairOpening = (gx == -5 && gz >= -3 && gz <= 3);
                    if (!westStairOpening)
                    {
                        PlaceStaticTopAt("blackmarble_floor", structRoot, new Vector3(gx, Y3, gz), Quaternion.identity, Vector3.one);
                    }

                    PlaceStaticBottomAt("blackmarble_floor", structRoot, new Vector3(gx, YRoof, gz), Quaternion.identity, Vector3.one);
                }
            }

            // Crown pitched Black Marble parapet around the roof perimeter
            for (int g = -5; g <= 5; g += 2)
            {
                PlaceStaticBottomAt("blackmarble_slope_1x2", structRoot, new Vector3(g, YRoof + 0.4f, -5.5f), Quaternion.Euler(0f, 180f, 0f), Vector3.one);
                PlaceStaticBottomAt("blackmarble_slope_1x2", structRoot, new Vector3(g, YRoof + 0.4f, 5.5f), Quaternion.identity, Vector3.one);
                PlaceStaticBottomAt("blackmarble_slope_1x2", structRoot, new Vector3(-5.5f, YRoof + 0.4f, g), Quaternion.Euler(0f, 270f, 0f), Vector3.one);
                PlaceStaticBottomAt("blackmarble_slope_1x2", structRoot, new Vector3(5.5f, YRoof + 0.4f, g), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            }
            PlaceStaticBottomAt("dverger_demister_large", structRoot, new Vector3(0f, YRoof + 0.5f, 0f), Quaternion.identity, Vector3.one);

            // 3) Exterior Perimeter Walls across all 3 stories (bottom flush on fy, rising 4.0m to next floor!)
            float[] floorYs = new float[] { Y1, Y2, Y3 };
            float wallSpan = GetPrefabSpanX("piece_dvergr_wood_wall", 4f);
            float wallH = Mathf.Max(1.8f, GetPrefabRootLocalBounds("piece_dvergr_wood_wall").size.y);

            for (int f = 0; f < floorYs.Length; f++)
            {
                float fy = floorYs[f];

                // Corner Black Marble pillars seated flush on fy
                PlaceStaticBottomAt("blackmarble_column_2", structRoot, new Vector3(-6f, fy, -6f), Quaternion.identity, Vector3.one);
                PlaceStaticBottomAt("blackmarble_column_2", structRoot, new Vector3(6f, fy, -6f), Quaternion.identity, Vector3.one);
                PlaceStaticBottomAt("blackmarble_column_2", structRoot, new Vector3(-6f, fy, 6f), Quaternion.identity, Vector3.one);
                PlaceStaticBottomAt("blackmarble_column_2", structRoot, new Vector3(6f, fy, 6f), Quaternion.identity, Vector3.one);
                PlaceStaticBottomAt("blackmarble_column_2", structRoot, new Vector3(-6f, fy + 2f, -6f), Quaternion.identity, Vector3.one);
                PlaceStaticBottomAt("blackmarble_column_2", structRoot, new Vector3(6f, fy + 2f, -6f), Quaternion.identity, Vector3.one);
                PlaceStaticBottomAt("blackmarble_column_2", structRoot, new Vector3(-6f, fy + 2f, 6f), Quaternion.identity, Vector3.one);
                PlaceStaticBottomAt("blackmarble_column_2", structRoot, new Vector3(6f, fy + 2f, 6f), Quaternion.identity, Vector3.one);

                if (wallSpan > 2.8f)
                {
                    int[] spans4 = new int[] { -4, 0, 4 };
                    for (int s = 0; s < spans4.Length; s++)
                    {
                        int gx = spans4[s];
                        BuildTwoCourseDvergrWall(structRoot, new Vector3(gx, fy, 6f), Quaternion.identity, gx == 0, wallH);

                        bool isFrontDoorSpan = (f == 0 && gx == 0);
                        if (!isFrontDoorSpan)
                        {
                            BuildTwoCourseDvergrWall(structRoot, new Vector3(gx, fy, -6f), Quaternion.identity, gx == 0, wallH);
                        }
                        else
                        {
                            PlaceStaticBottomAt("piece_dvergr_wood_wall", structRoot, new Vector3(0f, fy + wallH, -6f), Quaternion.identity, Vector3.one);
                        }

                        BuildTwoCourseDvergrWall(structRoot, new Vector3(-6f, fy, gx), Quaternion.Euler(0f, 90f, 0f), gx == 0, wallH);
                        BuildTwoCourseDvergrWall(structRoot, new Vector3(6f, fy, gx), Quaternion.Euler(0f, 90f, 0f), gx == 0, wallH);
                    }
                }
                else
                {
                    for (int gx = -5; gx <= 5; gx += 2)
                    {
                        BuildTwoCourseDvergrWall(structRoot, new Vector3(gx, fy, 6f), Quaternion.identity, gx == -1 || gx == 1, wallH);
                        bool isFrontDoorway = (f == 0 && (gx == -1 || gx == 1));
                        if (!isFrontDoorway)
                        {
                            BuildTwoCourseDvergrWall(structRoot, new Vector3(gx, fy, -6f), Quaternion.identity, gx == -1 || gx == 1, wallH);
                        }
                        else
                        {
                            PlaceStaticBottomAt("piece_dvergr_wood_wall", structRoot, new Vector3(gx, fy + wallH, -6f), Quaternion.identity, Vector3.one);
                        }
                    }
                    for (int gz = -5; gz <= 5; gz += 2)
                    {
                        BuildTwoCourseDvergrWall(structRoot, new Vector3(-6f, fy, gz), Quaternion.Euler(0f, 90f, 0f), gz == -1 || gz == 1, wallH);
                        BuildTwoCourseDvergrWall(structRoot, new Vector3(6f, fy, gz), Quaternion.Euler(0f, 90f, 0f), gz == -1 || gz == 1, wallH);
                    }
                }
            }

            // Networked interactive front Dvergr Door seated flush on Y1 = 1.20m
            float doorSpan = GetPrefabSpanX("piece_dvergr_wood_door", 2f);
            if (doorSpan <= 2.8f)
            {
                PlaceStaticBottomAt("blackmarble_column_2", structRoot, new Vector3(-1.5f, Y1, -6f), Quaternion.identity, Vector3.one);
                PlaceStaticBottomAt("blackmarble_column_2", structRoot, new Vector3(1.5f, Y1, -6f), Quaternion.identity, Vector3.one);
            }
            SpawnNetworkedBottomAt("piece_dvergr_wood_door", root, new Vector3(0f, Y1, -6f), Quaternion.identity, spawnLiveInScene);

            // 4) Orientation-Proof Precision Black-Marble Staircases (top of each step aligned to exact Y!)
            for (int step = 0; step < 8; step++)
            {
                float sz = -3.5f + step * 1.0f;
                float stepTopY = Y1 + (step + 1) * 0.5f;
                if (!PlaceStaticTopAt("blackmarble_2x1x1", structRoot, new Vector3(5f, stepTopY, sz), Quaternion.identity, new Vector3(0.96f, 0.5f, 1.02f)))
                {
                    CreateColoredPrimitive(PrimitiveType.Cube, "Step12_" + step, structRoot,
                        new Vector3(5f, stepTopY - 0.25f, sz), Quaternion.identity, new Vector3(1.92f, 0.5f, 1.04f), new Color(0.14f, 0.13f, 0.17f), 0.55f);
                }
            }
            AddInvisibleSmoothStairRamp(structRoot, "Ramp_1F_2F", new Vector3(5f, Y1, -4f), new Vector3(5f, Y2, 4f), 1.92f);
            for (int rz = -3; rz <= 3; rz += 2)
            {
                PlaceStaticBottomAt("dvergrprops_wood_beam", structRoot, new Vector3(4.0f, Y2 + 0.85f, rz), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            }

            for (int step = 0; step < 8; step++)
            {
                float sz = 3.5f - step * 1.0f;
                float stepTopY = Y2 + (step + 1) * 0.5f;
                if (!PlaceStaticTopAt("blackmarble_2x1x1", structRoot, new Vector3(-5f, stepTopY, sz), Quaternion.identity, new Vector3(0.96f, 0.5f, 1.02f)))
                {
                    CreateColoredPrimitive(PrimitiveType.Cube, "Step23_" + step, structRoot,
                        new Vector3(-5f, stepTopY - 0.25f, sz), Quaternion.identity, new Vector3(1.92f, 0.5f, 1.04f), new Color(0.14f, 0.13f, 0.17f), 0.55f);
                }
            }
            AddInvisibleSmoothStairRamp(structRoot, "Ramp_2F_3F", new Vector3(-5f, Y2, 4f), new Vector3(-5f, Y3, -4f), 1.92f);
            for (int rz = -3; rz <= 3; rz += 2)
            {
                PlaceStaticBottomAt("dvergrprops_wood_beam", structRoot, new Vector3(-4.0f, Y3 + 0.85f, rz), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            }

            // ================================================================
            // FLOOR 1 INTERIOR: VEGASIR'S CASHIER LOBBY (flush on Y1)
            // ================================================================
            PlaceStaticBottomAt("jute_carpet_blue", structRoot, new Vector3(0f, Y1 + 0.01f, -2.5f), Quaternion.identity, Vector3.one);
            PlaceStaticBottomAt("jute_carpet", structRoot, new Vector3(0f, Y1 + 0.01f, 1.2f), Quaternion.identity, Vector3.one);

            Bounds cntBounds = GetPrefabRootLocalBounds("dvergrprops_table");
            float cntTopH = Mathf.Clamp(cntBounds.size.y, 0.78f, 1.05f);
            PlaceStaticBottomAt("dvergrprops_table", structRoot, new Vector3(-1.1f, Y1, 2.7f), Quaternion.identity, Vector3.one);
            PlaceStaticBottomAt("dvergrprops_table", structRoot, new Vector3(1.1f, Y1, 2.7f), Quaternion.identity, Vector3.one);
            PlaceStaticBottomAt("treasure_pile", structRoot, new Vector3(-3.6f, Y1, 4.4f), Quaternion.identity, Vector3.one);
            PlaceStaticBottomAt("treasure_stack", structRoot, new Vector3(1.5f, Y1 + cntTopH, 2.7f), Quaternion.identity, Vector3.one * 0.7f);
            PlaceStaticBottomAt("dvergrprops_crate", structRoot, new Vector3(-4.4f, Y1, 2.5f), Quaternion.Euler(0f, 22f, 0f), Vector3.one);
            PlaceStaticBottomAt("dvergrprops_barrel", structRoot, new Vector3(-4.5f, Y1, -3.8f), Quaternion.identity, Vector3.one);
            AttachStaticDecorClone("dvergrprops_banner", structRoot, new Vector3(-2.8f, Y1 + 2.8f, 5.7f), Quaternion.identity, Vector3.one);
            AttachStaticDecorClone("dvergrprops_banner", structRoot, new Vector3(2.8f, Y1 + 2.8f, 5.7f), Quaternion.identity, Vector3.one);
            PlaceFloorLanterns(structRoot, Y1);

            SpawnNetworkedChild(CasinoNpcController.PrefabVegasir, root, new Vector3(0f, Y1 + 0.05f, 4.0f), Quaternion.Euler(0f, 180f, 0f), spawnLiveInScene);

            // ================================================================
            // FLOOR 2 INTERIOR: CROUPIR & 5 CASINO GAMING STATIONS (flush on Y2)
            // ================================================================
            PlaceStaticBottomAt("jute_carpet", structRoot, new Vector3(0f, Y2 + 0.01f, 3.0f), Quaternion.identity, Vector3.one);
            PlaceStaticBottomAt("jute_carpet_blue", structRoot, new Vector3(-2.1f, Y2 + 0.01f, -0.2f), Quaternion.identity, Vector3.one);
            PlaceStaticBottomAt("jute_carpet_blue", structRoot, new Vector3(1.8f, Y2 + 0.01f, -0.2f), Quaternion.identity, Vector3.one);
            AttachStaticDecorClone("dvergrprops_banner", structRoot, new Vector3(0f, Y2 + 2.9f, 5.7f), Quaternion.identity, Vector3.one);
            PlaceFloorLanterns(structRoot, Y2);

            SpawnNetworkedChild(PrefabTableRoulette, root, new Vector3(0f, Y2 + 0.01f, 3.2f), Quaternion.identity, spawnLiveInScene);
            SpawnNetworkedChild(CasinoNpcController.PrefabCroupir, root, new Vector3(0f, Y2 + 0.05f, 4.55f), Quaternion.Euler(0f, 180f, 0f), spawnLiveInScene);
            SpawnNetworkedChild(PrefabTableBlackjack, root, new Vector3(-2.1f, Y2 + 0.01f, -0.1f), Quaternion.Euler(0f, 15f, 0f), spawnLiveInScene);
            SpawnNetworkedChild(PrefabTablePoker, root, new Vector3(1.85f, Y2 + 0.01f, -0.1f), Quaternion.Euler(0f, -15f, 0f), spawnLiveInScene);
            SpawnNetworkedChild(PrefabTableDice, root, new Vector3(-1.6f, Y2 + 0.01f, -3.5f), Quaternion.identity, spawnLiveInScene);
            SpawnNetworkedChild(PrefabMachineSlots, root, new Vector3(2.65f, Y2 + 0.01f, -3.95f), Quaternion.Euler(0f, -32f, 0f), spawnLiveInScene);

            // ================================================================
            // FLOOR 3 INTERIOR: HAZARDOR'S VIP IDOL SANCTUM (flush on Y3)
            // ================================================================
            PlaceStaticBottomAt("jute_carpet", structRoot, new Vector3(0.8f, Y3 + 0.01f, 0.2f), Quaternion.identity, Vector3.one);
            PlaceStaticBottomAt("jute_carpet", structRoot, new Vector3(0.8f, Y3 + 0.01f, 2.8f), Quaternion.identity, Vector3.one);
            PlaceStaticBottomAt("dvergrprops_table", structRoot, new Vector3(0.8f, Y3, 2.6f), Quaternion.identity, new Vector3(1.15f, 1f, 1f));
            PlaceStaticBottomAt("treasure_pile", structRoot, new Vector3(4.2f, Y3, 4.3f), Quaternion.identity, Vector3.one);
            PlaceStaticBottomAt("treasure_pile", structRoot, new Vector3(-2.0f, Y3, 4.4f), Quaternion.identity, Vector3.one);
            PlaceStaticBottomAt("dvergrprops_shelf", structRoot, new Vector3(4.8f, Y3, 1.5f), Quaternion.Euler(0f, -90f, 0f), Vector3.one);
            AttachStaticDecorClone("dvergrprops_banner", structRoot, new Vector3(-1.2f, Y3 + 2.8f, 5.7f), Quaternion.identity, Vector3.one);
            AttachStaticDecorClone("dvergrprops_banner", structRoot, new Vector3(2.8f, Y3 + 2.8f, 5.7f), Quaternion.identity, Vector3.one);
            PlaceFloorLanterns(structRoot, Y3);

            BuildIdolDisplayPedestal(structRoot, new Vector3(-1.1f, Y3, 2.7f), false);
            BuildIdolDisplayPedestal(structRoot, new Vector3(2.7f, Y3, 2.7f), true);

            SpawnNetworkedChild(CasinoNpcController.PrefabHazardor, root, new Vector3(0.8f, Y3 + 0.05f, 4.0f), Quaternion.Euler(0f, 180f, 0f), spawnLiveInScene);
        }

        public static void AddCourtyardTerrainLeveler(Transform root)
        {
            if (root.Find("CasinoTerrainLeveler") != null) return;
            GameObject tmObj = new GameObject("CasinoTerrainLeveler");
            // Deactivate BEFORE AddComponent so TerrainModifier.Awake() runs AFTER our 15.5m pyramid courtyard radii are set!
            tmObj.SetActive(false);
            tmObj.transform.SetParent(root, false);
            tmObj.transform.localPosition = Vector3.zero;

            TerrainModifier tm = tmObj.AddComponent<TerrainModifier>();
            tm.m_level = true;
            tm.m_levelRadius = 24.0f;
            tm.m_levelOffset = 0f;
            tm.m_square = false;
            tm.m_smooth = true;
            tm.m_smoothRadius = 31.0f;
            tm.m_smoothPower = 3f;
            tm.m_paintCleared = true;
            tm.m_paintType = TerrainModifier.PaintType.Paved;
            tm.m_paintRadius = 16.0f;
            tm.m_paintStrength = 1f;
            tm.m_playerModifiction = false;
            tm.m_onPlacedEffect = new EffectList();

            tmObj.SetActive(true);
        }

        private static void BuildTwoCourseDvergrWall(Transform parent, Vector3 floorPos, Quaternion rot, bool copperGrateWindow, float wallH)
        {
            if (!PlaceStaticBottomAt("piece_dvergr_wood_wall", parent, floorPos, rot, Vector3.one))
            {
                PlaceStaticBottomAt("blackmarble_2x2x1", parent, floorPos, rot, Vector3.one);
            }

            Vector3 upperFloorPos = floorPos + Vector3.up * wallH;
            if (copperGrateWindow)
            {
                float grateSpan = GetPrefabSpanX("piece_dvergr_metal_wall_2x2", 2f);
                float wallSpan = GetPrefabSpanX("piece_dvergr_wood_wall", 4f);
                if (wallSpan > 2.8f && grateSpan < 2.8f)
                {
                    PlaceStaticBottomAt("piece_dvergr_metal_wall_2x2", parent, upperFloorPos + (rot * new Vector3(-1f, 0f, 0f)), rot, Vector3.one);
                    PlaceStaticBottomAt("piece_dvergr_metal_wall_2x2", parent, upperFloorPos + (rot * new Vector3(1f, 0f, 0f)), rot, Vector3.one);
                    return;
                }
            }
            string upperPrefab = copperGrateWindow ? "piece_dvergr_metal_wall_2x2" : "piece_dvergr_wood_wall";
            if (!PlaceStaticBottomAt(upperPrefab, parent, upperFloorPos, rot, Vector3.one))
            {
                PlaceStaticBottomAt("piece_dvergr_wood_wall", parent, upperFloorPos, rot, Vector3.one);
            }
        }

        private static float GetPrefabSpanX(string prefabName, float fallback)
        {
            Bounds b = GetPrefabRootLocalBounds(prefabName);
            float span = Mathf.Max(b.size.x, b.size.z);
            return span > 0.1f ? span : fallback;
        }

        private static readonly Dictionary<string, Bounds> s_boundsCache = new Dictionary<string, Bounds>(StringComparer.Ordinal);

        internal static Bounds GetPrefabRootLocalBounds(string prefabName)
        {
            Bounds cached;
            if (s_boundsCache.TryGetValue(prefabName, out cached)) return cached;

            GameObject src = PrefabManager.Instance != null ? PrefabManager.Instance.GetPrefab(prefabName) : null;
            if (src == null && ZNetScene.instance != null) src = ZNetScene.instance.GetPrefab(prefabName);
            if (src == null) return new Bounds(Vector3.zero, Vector3.one);

            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            bool any = false;

            MeshFilter[] mfs = src.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;

                for (int ix = -1; ix <= 1; ix += 2)
                {
                    for (int iy = -1; iy <= 1; iy += 2)
                    {
                        for (int iz = -1; iz <= 1; iz += 2)
                        {
                            Vector3 corner = new Vector3(c.x + ix * e.x, c.y + iy * e.y, c.z + iz * e.z);
                            Vector3 inRoot = src.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                            min = Vector3.Min(min, inRoot);
                            max = Vector3.Max(max, inRoot);
                            any = true;
                        }
                    }
                }
            }

            Bounds result = any
                ? new Bounds((min + max) * 0.5f, max - min)
                : new Bounds(Vector3.zero, Vector3.one);
            s_boundsCache[prefabName] = result;
            return result;
        }

        private static bool PlaceStaticBottomAt(string prefabName, Transform parent, Vector3 targetBottomPos, Quaternion localRot, Vector3 localScale)
        {
            Bounds b = GetPrefabRootLocalBounds(prefabName);
            float yAdjust = -b.min.y * localScale.y;
            return AttachStaticDecorClone(prefabName, parent, targetBottomPos + new Vector3(0f, yAdjust, 0f), localRot, localScale);
        }

        internal static bool PlaceStaticTopAt(string prefabName, Transform parent, Vector3 targetTopPos, Quaternion localRot, Vector3 localScale)
        {
            Bounds b = GetPrefabRootLocalBounds(prefabName);
            float yAdjust = -b.max.y * localScale.y;
            return AttachStaticDecorClone(prefabName, parent, targetTopPos + new Vector3(0f, yAdjust, 0f), localRot, localScale);
        }

        private static void SpawnNetworkedBottomAt(string prefabName, Transform parent, Vector3 targetBottomPos, Quaternion localRot, bool spawnLiveInScene)
        {
            Bounds b = GetPrefabRootLocalBounds(prefabName);
            float yAdjust = -b.min.y;
            SpawnNetworkedChild(prefabName, parent, targetBottomPos + new Vector3(0f, yAdjust, 0f), localRot, spawnLiveInScene);
        }

        private static void PlaceFloorLanterns(Transform parent, float floorY)
        {
            AttachStaticDecorClone("piece_dvergr_lantern", parent, new Vector3(-5.6f, floorY + 2.4f, -3.5f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            AttachStaticDecorClone("piece_dvergr_lantern", parent, new Vector3(-5.6f, floorY + 2.4f, 3.5f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            AttachStaticDecorClone("piece_dvergr_lantern", parent, new Vector3(5.6f, floorY + 2.4f, -3.5f), Quaternion.Euler(0f, -90f, 0f), Vector3.one);
            AttachStaticDecorClone("piece_dvergr_lantern", parent, new Vector3(5.6f, floorY + 2.4f, 3.5f), Quaternion.Euler(0f, -90f, 0f), Vector3.one);
            AddWarmLight(parent, "FloorWarmFill_" + floorY, new Vector3(0f, floorY + 3.1f, 0f), new Color(1.0f, 0.78f, 0.42f), 11f, 0.9f);
        }

        private static void BuildIdolDisplayPedestal(Transform parent, Vector3 pos, bool crimsonDestruction)
        {
            Bounds pedB = GetPrefabRootLocalBounds("blackmarble_1x1");
            float pedH = Mathf.Clamp(pedB.size.y, 0.8f, 1.3f);
            PlaceStaticBottomAt("blackmarble_1x1", parent, pos, Quaternion.identity, Vector3.one);
            Color c = crimsonDestruction ? new Color(1.0f, 0.22f, 0.20f) : new Color(1.0f, 0.85f, 0.30f);
            CreateColoredPrimitive(PrimitiveType.Sphere, crimsonDestruction ? "DestrOrb" : "BlessOrb", parent,
                pos + new Vector3(0f, pedH + 0.30f, 0f), Quaternion.identity, new Vector3(0.28f, 0.38f, 0.28f), c, 0.9f);
            AddWarmLight(parent, crimsonDestruction ? "DestrLight" : "BlessLight", pos + new Vector3(0f, pedH + 0.42f, 0f), c, 3.8f, 1.1f);
        }

        private static void AddInvisibleSmoothStairRamp(Transform parent, string name, Vector3 bottom, Vector3 top, float width)
        {
            GameObject ramp = new GameObject(name);
            ramp.transform.SetParent(parent, false);
            Vector3 mid = (bottom + top) * 0.5f;
            Vector3 delta = top - bottom;
            float len = delta.magnitude;
            ramp.transform.localPosition = mid;
            ramp.transform.localRotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
            BoxCollider bc = ramp.AddComponent<BoxCollider>();
            bc.size = new Vector3(width, 0.16f, len);
        }

        private static bool AttachStaticDecorClone(string prefabName, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            return AttachStaticDecorCloneDirect(prefabName, parent, localPos, localRot, localScale) != null;
        }

        public static GameObject AttachStaticDecorCloneDirect(
            string prefabName, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, string extraData = null)
        {
            GameObject src = PrefabManager.Instance != null ? PrefabManager.Instance.GetPrefab(prefabName) : null;
            if (src == null && ZNetScene.instance != null) src = ZNetScene.instance.GetPrefab(prefabName);
            if (src == null) return null;

            bool prevActive = src.activeSelf;
            src.SetActive(false);
            GameObject clone = UnityEngine.Object.Instantiate(src, parent);
            src.SetActive(prevActive);

            clone.name = prefabName + "_Static";
            clone.transform.localPosition = localPos;
            clone.transform.localRotation = localRot;
            clone.transform.localScale = localScale;

            // Attach static showcase item visual (e.g. Hazardor's 8 Sacred Idols on itemstandh) BEFORE stripping ItemStand!
            if (!string.IsNullOrEmpty(extraData))
            {
                TryAttachStaticItemStandVisual(clone, extraData);
            }

            // Keep torches, sconces & braziers eternally lit with lightweight flame ONLY (never enable High + Low together!)
            Fireplace[] fireplaces = clone.GetComponentsInChildren<Fireplace>(true);
            for (int i = 0; i < fireplaces.Length; i++)
            {
                Fireplace fp = fireplaces[i];
                if (fp == null) continue;
                if (fp.m_enabledObject != null) fp.m_enabledObject.SetActive(true);

                bool lowHasVisual = fp.m_enabledObjectLow != null &&
                    (fp.m_enabledObjectLow.GetComponentInChildren<ParticleSystem>(true) != null ||
                     fp.m_enabledObjectLow.GetComponentInChildren<MeshRenderer>(true) != null);

                if (lowHasVisual)
                {
                    fp.m_enabledObjectLow.SetActive(true);
                    if (fp.m_enabledObjectHigh != null && fp.m_enabledObjectHigh != fp.m_enabledObjectLow && fp.m_enabledObjectHigh != fp.m_enabledObject)
                    {
                        UnityEngine.Object.DestroyImmediate(fp.m_enabledObjectHigh);
                    }
                }
                else if (fp.m_enabledObjectHigh != null)
                {
                    fp.m_enabledObjectHigh.SetActive(true);
                    if (fp.m_enabledObjectLow != null && fp.m_enabledObjectLow != fp.m_enabledObjectHigh && fp.m_enabledObjectLow != fp.m_enabledObject)
                    {
                        fp.m_enabledObjectLow.SetActive(false);
                    }
                }
            }

            // Strip heavy real-time Lights, AudioSources, smoke/glow particles & non-structural colliders for max FPS!
            OptimizeStaticCloneVisualsAndPhysics(clone, prefabName);

            // Strip all networked, interactive, hoverable & per-frame update components BEFORE SetActive(true)
            // so static architecture uses 0 ZDOs, 0 CPU Update ticks, and never throws NullReferenceException (e.g. ItemStand)!
            StripComponentAll<ZNetView>(clone);
            StripComponentAll<ZSyncTransform>(clone);
            StripComponentAll<WearNTear>(clone);
            StripComponentAll<Piece>(clone);
            StripComponentAll<Destructible>(clone);
            StripComponentAll<Fireplace>(clone);
            StripComponentAll<Sign>(clone);
            StripComponentAll<Container>(clone);
            StripComponentAll<PrivateArea>(clone);
            StripComponentAll<ItemStand>(clone);
            StripComponentAll<ArmorStand>(clone);
            StripComponentAll<Chair>(clone);
            StripComponentAll<LightLod>(clone);
            StripComponentAll<AudioSource>(clone);
            StripComponentAll<Rigidbody>(clone);
            StripAllRemainingGameplayBehaviours(clone);

            clone.SetActive(true);
            return clone;
        }

        private static void TryAttachStaticItemStandVisual(GameObject standClone, string extraSpec)
        {
            ItemStand stand = standClone.GetComponentInChildren<ItemStand>(true);
            if (stand == null || string.IsNullOrEmpty(extraSpec)) return;

            string itemName = extraSpec.Trim();
            int orientIdx = 0;
            int colon = itemName.IndexOf(':');
            if (colon > 0)
            {
                int.TryParse(itemName.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out orientIdx);
                itemName = itemName.Substring(0, colon).Trim();
            }
            if (string.IsNullOrEmpty(itemName)) return;

            GameObject itemPrefab = ResolveShowcaseItemPrefab(itemName);
            if (itemPrefab == null) return;

            GameObject attachPrefab = null;
            if (s_itemStandGetAttachPrefab != null)
            {
                try { attachPrefab = s_itemStandGetAttachPrefab.Invoke(null, new object[] { itemPrefab }) as GameObject; } catch { }
            }
            if (attachPrefab == null)
            {
                Transform tAttach = itemPrefab.transform.Find("attach");
                if (tAttach != null) attachPrefab = tAttach.gameObject;
            }
            if (attachPrefab == null) attachPrefab = itemPrefab;

            GameObject attachGo = attachPrefab;
            if (s_itemStandGetAttachGo != null)
            {
                try
                {
                    GameObject inner = s_itemStandGetAttachGo.Invoke(null, new object[] { attachPrefab }) as GameObject;
                    if (inner != null) attachGo = inner;
                }
                catch { }
            }
            else
            {
                Transform tObj = attachPrefab.transform.Find("attachobj");
                if (tObj != null) attachGo = tObj.gameObject;
            }

            Transform attachParent = stand.m_attachOther != null ? stand.m_attachOther : stand.transform;
            attachParent.gameObject.SetActive(true);

            bool prevAct = attachGo.activeSelf;
            attachGo.SetActive(false);
            GameObject visualItem = UnityEngine.Object.Instantiate(attachGo, attachParent.position, attachParent.rotation, attachParent);
            attachGo.SetActive(prevAct);

            visualItem.name = itemName + "_ShowcaseVisual";
            visualItem.transform.localPosition = attachGo.transform.localPosition;
            visualItem.transform.localRotation = attachGo.transform.localRotation;

            ItemDrop itemDrop = itemPrefab.GetComponent<ItemDrop>();
            Vector3 qualScale = (itemDrop != null && itemDrop.m_itemData != null)
                ? itemDrop.m_itemData.GetScale(1f)
                : Vector3.one;
            visualItem.transform.localScale = Vector3.Scale(attachGo.transform.localScale, qualScale);

            if (itemDrop != null && itemDrop.m_itemData != null && s_itemStandGetOrientationSettings != null)
            {
                try
                {
                    List<ItemStand.OrientationSettings> matched = new List<ItemStand.OrientationSettings>();
                    object[] args = new object[] { itemDrop.m_itemData, matched };
                    s_itemStandGetOrientationSettings.Invoke(stand, args);
                    matched = args[1] as List<ItemStand.OrientationSettings>;
                    if (matched != null && matched.Count > 0)
                    {
                        ItemStand.OrientationSettings os = matched[Mathf.Clamp(orientIdx, 0, matched.Count - 1)];
                        visualItem.transform.localPosition += os.m_position;
                        visualItem.transform.localRotation *= Quaternion.Euler(os.m_rotation);
                        visualItem.transform.localScale = Vector3.Scale(visualItem.transform.localScale, os.m_scale);
                    }
                }
                catch { }
            }

            StripComponentAll<ItemDrop>(visualItem);
            visualItem.SetActive(true);
        }

        private static GameObject ResolveShowcaseItemPrefab(string itemName)
        {
            GameObject go = CasinoChipSystem.ResolveItemPrefab(itemName);
            if (go != null) return go;

            // Fallback to vanilla Upgrader0..7Weapon/Armor donor mesh if PathOfTheFallen custom clones register slightly later
            if (itemName.StartsWith("Blessed", StringComparison.OrdinalIgnoreCase) && itemName.Length > 7)
            {
                go = CasinoChipSystem.ResolveItemPrefab(itemName.Substring(7));
                if (go != null) return go;
            }
            else if (itemName.StartsWith("Destruction", StringComparison.OrdinalIgnoreCase) && itemName.Length > 11)
            {
                go = CasinoChipSystem.ResolveItemPrefab(itemName.Substring(11));
                if (go != null) return go;
            }
            return null;
        }

        private static void OptimizeStaticCloneVisualsAndPhysics(GameObject clone, string prefabName)
        {
            // 1) Remove individual Point Lights from 64+ static braziers/lanterns (replaced by 9 clean shadowless zone lights!)
            Light[] lights = clone.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null) UnityEngine.Object.DestroyImmediate(lights[i]);
            }

            // 2) Trim brazier ParticleSystems: kill heavy smoke/sparks/glow clouds, cap primary flame to 5 crisp particles!
            ParticleSystem[] particleSystems = clone.GetComponentsInChildren<ParticleSystem>(true);
            bool keptPrimaryFlame = false;
            for (int i = 0; i < particleSystems.Length; i++)
            {
                ParticleSystem ps = particleSystems[i];
                if (ps == null) continue;
                if (!IsBranchActiveUnderClone(ps.transform, clone.transform))
                {
                    ParticleSystemRenderer psrOff = ps.GetComponent<ParticleSystemRenderer>();
                    if (psrOff != null) UnityEngine.Object.DestroyImmediate(psrOff);
                    UnityEngine.Object.DestroyImmediate(ps);
                    continue;
                }

                string pName = ps.gameObject.name ?? "";
                bool isHeavySecondary =
                    keptPrimaryFlame ||
                    pName.IndexOf("smoke", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pName.IndexOf("spark", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pName.IndexOf("flare", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pName.IndexOf("glow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pName.IndexOf("ash", StringComparison.OrdinalIgnoreCase) >= 0;

                if (isHeavySecondary)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ParticleSystemRenderer psrKill = ps.GetComponent<ParticleSystemRenderer>();
                    if (psrKill != null) UnityEngine.Object.DestroyImmediate(psrKill);
                    UnityEngine.Object.DestroyImmediate(ps);
                    continue;
                }

                keptPrimaryFlame = true;
                var main = ps.main;
                main.maxParticles = Mathf.Min(main.maxParticles, 5);

                var emission = ps.emission;
                emission.rateOverTimeMultiplier *= 0.40f;

                var lightsMod = ps.lights;
                lightsMod.enabled = false;

                var colMod = ps.collision;
                colMod.enabled = false;

                var noiseMod = ps.noise;
                noiseMod.enabled = false;

                ParticleSystemRenderer psr = ps.GetComponent<ParticleSystemRenderer>();
                if (psr != null)
                {
                    psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    psr.receiveShadows = false;
                }
            }

            // 3) Strip unnecessary colliders & directional shadow casters on pure small decor / braziers / carpets
            bool isNonWalkableDecor =
                prefabName.IndexOf("brazier", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("carpet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("itemstand", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefabName.IndexOf("banner", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isNonWalkableDecor)
            {
                Collider[] cols = clone.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] != null) UnityEngine.Object.DestroyImmediate(cols[i]);
                }
            }

            if (isNonWalkableDecor || prefabName.IndexOf("treasure_stack", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                MeshRenderer[] mrs = clone.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    if (mrs[i] != null)
                    {
                        mrs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
            }
        }

        private static bool IsBranchActiveUnderClone(Transform node, Transform cloneRoot)
        {
            Transform cur = node;
            while (cur != null && cur != cloneRoot)
            {
                if (!cur.gameObject.activeSelf) return false;
                cur = cur.parent;
            }
            return true;
        }

        private static void StripAllRemainingGameplayBehaviours(GameObject clone)
        {
            MonoBehaviour[] mbs = clone.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < mbs.Length; i++)
            {
                MonoBehaviour mb = mbs[i];
                if (mb == null) continue;

                // Preserve UI / TextMeshPro text widgets so static Signs keep their text
                if (mb is TMPro.TMP_Text || mb is UnityEngine.UI.Graphic || mb is UnityEngine.EventSystems.UIBehaviour)
                {
                    continue;
                }

                // Destroy any Hoverable/Interactable or Valheim gameplay/smoke/flicker/SFX script (such as SmokeSpawner, LightFlicker, ZSFX, etc.)
                Type t = mb.GetType();
                string tn = t.Name;
                if (mb is Hoverable ||
                    mb is Interactable ||
                    t.Assembly == typeof(Player).Assembly ||
                    tn.IndexOf("Smoke", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    tn.IndexOf("Flicker", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    tn.IndexOf("ZSFX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    tn.IndexOf("Lod", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    UnityEngine.Object.DestroyImmediate(mb);
                }
            }
        }

        private static void SpawnNetworkedChild(string prefabName, Transform parent, Vector3 localPos, Quaternion localRot, bool spawnLiveInScene)
        {
            SpawnNetworkedChildDirect(prefabName, parent, localPos, localRot, Vector3.one, spawnLiveInScene);
        }

        public static void SpawnNetworkedChildDirect(string prefabName, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, bool spawnLiveInScene)
        {
            if (spawnLiveInScene)
            {
                GameObject netPrefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefabName) : null;
                if (netPrefab == null && PrefabManager.Instance != null) netPrefab = PrefabManager.Instance.GetPrefab(prefabName);
                if (netPrefab == null) return;

                Vector3 worldPos = parent.TransformPoint(localPos);
                Quaternion worldRot = parent.rotation * localRot;
                GameObject live = UnityEngine.Object.Instantiate(netPrefab, worldPos, worldRot);
                live.transform.localScale = localScale;
                return;
            }

            GameObject src = PrefabManager.Instance != null ? PrefabManager.Instance.GetPrefab(prefabName) : null;
            if (src == null && ZNetScene.instance != null) src = ZNetScene.instance.GetPrefab(prefabName);
            if (src == null) return;

            GameObject child = UnityEngine.Object.Instantiate(src, parent);
            child.name = prefabName; // Must keep exact prefab name so ZoneSystem.PrepareNetViews hashes it accurately!
            child.transform.localPosition = localPos;
            child.transform.localRotation = localRot;
            child.transform.localScale = localScale;
        }

        private static void StripComponentAll<T>(GameObject root) where T : Component
        {
            T[] comps = root.GetComponentsInChildren<T>(true);
            for (int i = 0; i < comps.Length; i++)
            {
                if (comps[i] != null) UnityEngine.Object.DestroyImmediate(comps[i]);
            }
        }

        /// <summary>
        /// Jotunn's CreateEmptyPrefab creates a 1x1x1 Cube MeshFilter + MeshRenderer with a null (neon pink!) material on root.
        /// Strip that placeholder mesh/renderer immediately and set the solid Valheim 'piece' layer!
        /// </summary>
        private static void StripRootEmptyPrefabPlaceholderCube(GameObject root)
        {
            if (root == null) return;
            MeshRenderer mr = root.GetComponent<MeshRenderer>();
            if (mr != null) UnityEngine.Object.DestroyImmediate(mr);
            MeshFilter mf = root.GetComponent<MeshFilter>();
            if (mf != null) UnityEngine.Object.DestroyImmediate(mf);

            int pieceLayer = LayerMask.NameToLayer("piece");
            if (pieceLayer >= 0) root.layer = pieceLayer;
        }

        private static GameObject CreateColoredPrimitive(
            PrimitiveType type, string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Color color, float metallic)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;

            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);

            // Clone primitive mesh with zeroed vertex colors & UV2 so Valheim's Custom/Piece shader never distorts vertices!
            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Mesh cleanMesh = UnityEngine.Object.Instantiate(mf.sharedMesh);
                int vc = cleanMesh.vertexCount;
                cleanMesh.colors = new Color[vc];
                cleanMesh.uv2 = new Vector2[vc];
                mf.sharedMesh = cleanMesh;
            }

            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Shader sh = ResolveValheimSurfaceShader();
                    if (sh != null)
                    {
                        Material mat = new Material(sh);
                        Texture2D grain = BuildSubtleGrainTexture(color);
                        mat.mainTexture = grain;
                        mat.color = Color.white;
                        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", grain);
                        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", metallic > 0.5f ? 0.72f : 0.28f);
                        mr.sharedMaterial = mat;
                    }
                }
            }
            return go;
        }

        private static Texture2D BuildSubtleGrainTexture(Color baseCol)
        {
            const int S = 16;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float g = 0.94f + 0.12f * Mathf.Sin(x * 1.1f + Mathf.Cos(y * 1.3f) * 1.7f) * 0.5f;
                    px[y * S + x] = new Color(
                        Mathf.Clamp01(baseCol.r * g),
                        Mathf.Clamp01(baseCol.g * g),
                        Mathf.Clamp01(baseCol.b * g),
                        1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Shader ResolveValheimSurfaceShader()
        {
            if (s_cachedValheimShader != null) return s_cachedValheimShader;

            // Grab an actual compiled shader from a loaded vanilla Valheim prefab (Shader.Find("Standard") is stripped in builds!)
            string[] donors = new string[] { "Coins", "Ruby", "dvergrprops_table", "blackmarble_1x1" };
            for (int i = 0; i < donors.Length; i++)
            {
                GameObject d = PrefabManager.Instance != null ? PrefabManager.Instance.GetPrefab(donors[i]) : null;
                if (d == null && ZNetScene.instance != null) d = ZNetScene.instance.GetPrefab(donors[i]);
                if (d != null)
                {
                    MeshRenderer r = d.GetComponentInChildren<MeshRenderer>(true);
                    if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null)
                    {
                        s_cachedValheimShader = r.sharedMaterial.shader;
                        return s_cachedValheimShader;
                    }
                }
            }

            s_cachedValheimShader = Shader.Find("Custom/Piece") ?? Shader.Find("Sprites/Default");
            return s_cachedValheimShader;
        }

        internal static void AddWarmLight(Transform parent, string name, Vector3 localPos, Color col, float range, float intensity)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            GameObject lg = new GameObject(name);
            lg.transform.SetParent(parent, false);
            lg.transform.localPosition = localPos;
            Light pt = lg.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = col;
            pt.range = range;
            pt.intensity = intensity;
            pt.shadows = LightShadows.None;
            pt.renderMode = LightRenderMode.Auto;
        }

        // ====================================================================
        // WORLD DISCOVERY (~300m MAP ICON) & RETRO-PLACEMENT FOR EXISTING SAVES
        // ====================================================================
        public static void UpdateDiscoveryTick()
        {
            if (ZoneSystem.instance == null) return;

            s_discoveryPollTimer -= Time.unscaledDeltaTime;
            if (s_discoveryPollTimer > 0f) return;
            s_discoveryPollTimer = 1.5f;

            // Guaranteed check for existing worlds once WorldGenerator & ZoneSystem finish loading (runs on Dedicated Server & Host too!):
            if (!s_verifiedExistingWorldThisSession &&
                ZoneSystem.instance.LocationsGenerated &&
                WorldGenerator.instance != null &&
                (ZNet.instance == null || ZNet.instance.IsServer()))
            {
                EnsureRetroGeneratedInExistingWorld(ZoneSystem.instance);
            }

            // Authoritative Server / Dedicated Server check across ALL connected peers so if ANY player comes within 300m
            // (or if the Casino location is already placed), the server locks & broadcasts the map pin to EVERY player!
            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                CheckServerDiscoveryForAllPeers();
            }

            Player local = Player.m_localPlayer;
            if (local == null || Minimap.instance == null) return;

            Vector3 casinoPos;
            bool isLockedPlaced;
            if (!TryGetCasinoWorldPosition(local.transform.position, out casinoPos, out isLockedPlaced))
            {
                return;
            }

            float discRadius = CasinoConfig.MapDiscoveryRadius != null ? CasinoConfig.MapDiscoveryRadius.Value : 300f;
            float dist2D = Utils.DistanceXZ(local.transform.position, casinoPos);

            // Once ANY player discovers the Casino (or approaches within discovery radius), lock & broadcast its position
            // via GlobalKey + RoutedRPC so ALL players on the server receive the map icon regardless of distance!
            if (dist2D <= discRadius)
            {
                Vector3 lockedKeyPos;
                if (!TryReadLockedCasinoPosGlobalKey(out lockedKeyPos) || Vector3.Distance(lockedKeyPos, casinoPos) > 5f)
                {
                    BroadcastAndLockCasinoPosition(casinoPos);
                }
                else
                {
                    EnsureCasinoMapPin(casinoPos);
                }
            }
            else if (isLockedPlaced)
            {
                EnsureCasinoMapPin(casinoPos);
            }
        }

        private static void CheckServerDiscoveryForAllPeers()
        {
            if (ZoneSystem.instance == null || ZNet.instance == null || !ZNet.instance.IsServer()) return;
            Vector3 alreadyLockedPos;
            if (TryReadLockedCasinoPosGlobalKey(out alreadyLockedPos)) return;

            CasinoSanctuaryDome anyLiveDome = CasinoSanctuaryDome.GetNearestActiveDome(Vector3.zero);
            if (anyLiveDome != null)
            {
                BroadcastAndLockCasinoPosition(anyLiveDome.transform.position);
                return;
            }

            if (ZoneSystem.instance.m_locationInstances == null) return;
            float discRadius = CasinoConfig.MapDiscoveryRadius != null ? CasinoConfig.MapDiscoveryRadius.Value : 300f;
            List<ZNetPeer> peers = ZNet.instance.GetPeers();

            foreach (var kv in ZoneSystem.instance.m_locationInstances)
            {
                ZoneSystem.LocationInstance inst = kv.Value;
                if (!IsCasinoZoneLocation(inst.m_location)) continue;

                if (inst.m_placed)
                {
                    BroadcastAndLockCasinoPosition(inst.m_position);
                    return;
                }

                if (Player.m_localPlayer != null &&
                    Utils.DistanceXZ(Player.m_localPlayer.transform.position, inst.m_position) <= discRadius)
                {
                    BroadcastAndLockCasinoPosition(inst.m_position);
                    return;
                }

                if (peers != null)
                {
                    for (int p = 0; p < peers.Count; p++)
                    {
                        ZNetPeer peer = peers[p];
                        if (peer != null && peer.IsReady() &&
                            Utils.DistanceXZ(peer.m_refPos, inst.m_position) <= discRadius)
                        {
                            BroadcastAndLockCasinoPosition(inst.m_position);
                            return;
                        }
                    }
                }
            }
        }

        public static void EnsureCasinoMapPin(Vector3 pos)
        {
            if (Minimap.instance == null) return;

            List<Minimap.PinData> livePins = s_minimapPinsField != null
                ? (s_minimapPinsField.GetValue(Minimap.instance) as List<Minimap.PinData>)
                : null;

            bool pinStillInMinimap = s_casinoMapPin != null && (livePins == null || livePins.Contains(s_casinoMapPin));
            if (pinStillInMinimap && Vector3.Distance(s_pinnedWorldPos, pos) < 5f)
            {
                Sprite desiredIcon = CasinoChipSystem.GetMapPinSprite();
                if (desiredIcon != null && s_casinoMapPin.m_icon != desiredIcon)
                {
                    s_casinoMapPin.m_icon = desiredIcon;
                }
                return;
            }

            if (s_casinoMapPin != null)
            {
                if (livePins == null || livePins.Contains(s_casinoMapPin))
                {
                    Minimap.instance.RemovePin(s_casinoMapPin);
                }
                s_casinoMapPin = null;
            }

            // Clean up any stale duplicate unlabelled PinType.None pins right at the Casino coordinates
            if (livePins != null)
            {
                for (int i = livePins.Count - 1; i >= 0; i--)
                {
                    Minimap.PinData existing = livePins[i];
                    if (existing != null &&
                        existing.m_type == Minimap.PinType.None &&
                        string.IsNullOrEmpty(existing.m_name) &&
                        Utils.DistanceXZ(existing.m_pos, pos) < 8f)
                    {
                        Minimap.instance.RemovePin(existing);
                    }
                }
            }

            // Authentic Haldor/Hildir vendor map pin style: PinType.None, empty label, m_doubleSize = true, 3D white sculpted playing dice!
            s_casinoMapPin = Minimap.instance.AddPin(pos, Minimap.PinType.None, "", false, false, 0L);
            Sprite sp = CasinoChipSystem.GetMapPinSprite();
            if (s_casinoMapPin != null)
            {
                s_casinoMapPin.m_name = "";
                s_casinoMapPin.m_doubleSize = true;
                if (sp != null)
                {
                    s_casinoMapPin.m_icon = sp;
                }
            }
            s_pinnedWorldPos = pos;
        }

        public static bool TryGetCasinoWorldPosition(Vector3 refPos, out Vector3 bestPos, out bool isPlaced)
        {
            bestPos = Vector3.zero;
            isPlaced = false;

            // 1) Check live spawned dome in current scene
            CasinoSanctuaryDome liveDome = CasinoSanctuaryDome.GetNearestActiveDome(refPos);
            if (liveDome != null)
            {
                bestPos = liveDome.transform.position;
                isPlaced = true;
                return true;
            }

            // 2) Check global key synced from server
            if (TryReadLockedCasinoPosGlobalKey(out bestPos))
            {
                isPlaced = true;
                return true;
            }

            // 3) On server/singleplayer, inspect ZoneSystem.m_locationInstances
            if (ZoneSystem.instance != null && ZoneSystem.instance.m_locationInstances != null)
            {
                float bestDistSq = float.MaxValue;
                bool foundAny = false;

                foreach (var kv in ZoneSystem.instance.m_locationInstances)
                {
                    ZoneSystem.LocationInstance inst = kv.Value;
                    if (!IsCasinoZoneLocation(inst.m_location))
                    {
                        continue;
                    }

                    if (inst.m_placed)
                    {
                        bestPos = inst.m_position;
                        isPlaced = true;
                        SaveLockedCasinoPosGlobalKey(bestPos);
                        return true;
                    }

                    float dSq = (inst.m_position - refPos).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestPos = inst.m_position;
                        foundAny = true;
                    }
                }

                if (foundAny)
                {
                    return true;
                }
            }

            return false;
        }

        internal static void SaveLockedCasinoPosGlobalKey(Vector3 pos)
        {
            if (ZoneSystem.instance == null) return;
            Vector3 existing;
            if (TryReadLockedCasinoPosGlobalKey(out existing) && Vector3.Distance(existing, pos) < 4f) return;

            List<string> keys = ZoneSystem.instance.GetGlobalKeys();
            if (keys != null)
            {
                for (int i = keys.Count - 1; i >= 0; i--)
                {
                    if (keys[i] != null && keys[i].StartsWith(GlobalKeyLockedPosPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        ZoneSystem.instance.RemoveGlobalKey(keys[i]);
                    }
                }
            }

            string encoded = string.Format(CultureInfo.InvariantCulture, "{0}{1:F0}_{2:F0}_{3:F0}",
                GlobalKeyLockedPosPrefix, pos.x, pos.y, pos.z);
            ZoneSystem.instance.SetGlobalKey(encoded);
        }

        private static bool TryReadLockedCasinoPosGlobalKey(out Vector3 pos)
        {
            pos = Vector3.zero;
            if (ZoneSystem.instance == null) return false;
            List<string> keys = ZoneSystem.instance.GetGlobalKeys();
            if (keys == null) return false;

            for (int i = 0; i < keys.Count; i++)
            {
                string k = keys[i];
                if (k != null && k.StartsWith(GlobalKeyLockedPosPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string sub = k.Substring(GlobalKeyLockedPosPrefix.Length);
                    string[] parts = sub.Split('_');
                    if (parts.Length == 3)
                    {
                        float x, y, z;
                        if (float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
                            float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) &&
                            float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z))
                        {
                            pos = new Vector3(x, y, z);
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Ensures already-generated worlds (created before installing the mod) still receive Mistlands Casino candidates!
        /// </summary>
        internal static void ResetWorldPinCache()
        {
            s_casinoMapPin = null;
            s_pinnedWorldPos = Vector3.zero;
            s_verifiedExistingWorldThisSession = false;
            s_registeredPinRpcInstance = null;
        }

        public static bool IsCasinoZoneLocation(ZoneSystem.ZoneLocation loc)
        {
            if (loc == null) return false;
            if (!string.IsNullOrEmpty(loc.m_prefabName))
            {
                if (string.Equals(loc.m_prefabName, LocationName, StringComparison.OrdinalIgnoreCase) ||
                    loc.m_prefabName.IndexOf("DvergrCasino", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            if (!string.IsNullOrEmpty(loc.m_name))
            {
                if (loc.m_name.IndexOf("DvergrCasino", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static ZoneSystem.ZoneLocation FindCasinoZoneLocationDefinition(ZoneSystem zs)
        {
            ZoneSystem.ZoneLocation targetLoc = ZoneManager.Instance != null ? ZoneManager.Instance.GetZoneLocation(LocationName) : null;
            if (targetLoc != null) return targetLoc;

            if (s_zsGetLocation != null)
            {
                try
                {
                    targetLoc = s_zsGetLocation.Invoke(zs, new object[] { LocationName }) as ZoneSystem.ZoneLocation;
                    if (targetLoc != null) return targetLoc;
                }
                catch { }
            }

            if (zs != null && zs.m_locations != null)
            {
                for (int i = 0; i < zs.m_locations.Count; i++)
                {
                    if (IsCasinoZoneLocation(zs.m_locations[i]))
                    {
                        return zs.m_locations[i];
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Ensures already-generated existing worlds (created before installing the mod) automatically receive
        /// Mistlands Dvergr Casino locations and spawn them naturally when approached!
        /// </summary>
        internal static void EnsureRetroGeneratedInExistingWorld(ZoneSystem zs)
        {
            if (!CasinoModule.IsActive || zs == null || WorldGenerator.instance == null) return;
            if (ZNet.instance != null && !ZNet.instance.IsServer()) return;
            if (zs.m_locationInstances == null || !zs.LocationsGenerated) return;

            foreach (var kv in zs.m_locationInstances)
            {
                if (IsCasinoZoneLocation(kv.Value.m_location))
                {
                    s_verifiedExistingWorldThisSession = true;
                    return; // Already exists in this world!
                }
            }

            ZoneSystem.ZoneLocation targetLoc = FindCasinoZoneLocationDefinition(zs);
            if (targetLoc == null || s_zsRegisterLocation == null) return;

            int desired = CasinoConfig.WorldCandidateCount != null ? Mathf.Clamp(CasinoConfig.WorldCandidateCount.Value, 1, 12) : 8;
            int placedCandidates = 0;
            System.Random rng = new System.Random(WorldGenerator.instance.GetSeed() ^ 0x56454741);

            // Pass 1: Place candidates in unexplored Mistlands zones across the full Mistlands ring (4800m .. 9700m)
            for (int attempt = 0; attempt < 6500 && placedCandidates < desired; attempt++)
            {
                float dist = 4800f + (float)rng.NextDouble() * 4900f;
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                Vector3 candidate = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);

                if (WorldGenerator.instance.GetBiome(candidate) != Heightmap.Biome.Mistlands) continue;

                var zoneId = ZoneSystem.GetZone(candidate);
                if (zs.m_locationInstances.ContainsKey(zoneId)) continue;
                if (s_zsIsZoneGenerated != null && (bool)s_zsIsZoneGenerated.Invoke(zs, new object[] { zoneId })) continue;

                Vector3 zoneCenter = ZoneSystem.GetZonePos(zoneId);
                if (WorldGenerator.instance.GetBiome(zoneCenter) != Heightmap.Biome.Mistlands) continue;

                Color mask;
                float h = WorldGenerator.instance.GetHeight(zoneCenter.x, zoneCenter.z, out mask);
                if (h < 31.2f || h > 250f) continue; // Above ocean level (30m)

                // Check terrain slope across 20m dome footprint using WorldGenerator heights
                float hN = WorldGenerator.instance.GetHeight(zoneCenter.x, zoneCenter.z + 20f, out mask);
                float hS = WorldGenerator.instance.GetHeight(zoneCenter.x, zoneCenter.z - 20f, out mask);
                float hE = WorldGenerator.instance.GetHeight(zoneCenter.x + 20f, zoneCenter.z, out mask);
                float hW = WorldGenerator.instance.GetHeight(zoneCenter.x - 20f, zoneCenter.z, out mask);
                float minH = Mathf.Min(h, Mathf.Min(Mathf.Min(hN, hS), Mathf.Min(hE, hW)));
                float maxH = Mathf.Max(h, Mathf.Max(Mathf.Max(hN, hS), Mathf.Max(hE, hW)));
                float maxAllowedSlope = attempt < 4200 ? 11f : 16f;
                if (minH < 30.8f || (maxH - minH) > maxAllowedSlope) continue;

                s_zsRegisterLocation.Invoke(zs, new object[] { targetLoc, new Vector3(zoneCenter.x, h, zoneCenter.z), false });
                placedCandidates++;
            }

            // Pass 2 Fallback: If the player already explored 100% of Mistlands in an old veteran world,
            // pick a clean Mistlands zone without an existing location and unmark m_generatedZones so ZoneSystem spawns the Casino there!
            if (placedCandidates == 0)
            {
                Vector3 refPlayerPos = Player.m_localPlayer != null ? Player.m_localPlayer.transform.position : Vector3.zero;
                for (int attempt = 0; attempt < 6500 && placedCandidates < 1; attempt++)
                {
                    float dist = 4800f + (float)rng.NextDouble() * 4900f;
                    float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                    Vector3 candidate = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);

                    var zoneId = ZoneSystem.GetZone(candidate);
                    if (zs.m_locationInstances.ContainsKey(zoneId)) continue;

                    Vector3 zoneCenter = ZoneSystem.GetZonePos(zoneId);
                    if (Utils.DistanceXZ(zoneCenter, refPlayerPos) < 160f) continue;
                    if (WorldGenerator.instance.GetBiome(zoneCenter) != Heightmap.Biome.Mistlands) continue;

                    Color mask;
                    float h = WorldGenerator.instance.GetHeight(zoneCenter.x, zoneCenter.z, out mask);
                    if (h < 31.2f || h > 250f) continue;

                    if (s_zsGeneratedZonesField != null)
                    {
                        var genSet = s_zsGeneratedZonesField.GetValue(zs) as System.Collections.IEnumerable;
                        if (genSet != null)
                        {
                            var removeMethod = genSet.GetType().GetMethod("Remove");
                            if (removeMethod != null) removeMethod.Invoke(genSet, new object[] { zoneId });
                        }
                    }

                    s_zsRegisterLocation.Invoke(zs, new object[] { targetLoc, new Vector3(zoneCenter.x, h, zoneCenter.z), false });
                    placedCandidates++;
                }
            }

            if (placedCandidates > 0)
            {
                s_verifiedExistingWorldThisSession = true;
                CasinoModule.LogInfo(string.Format("Existing world retro-generation placed {0} Mistlands_DvergrCasino candidate(s)!", placedCandidates));
            }
        }
    }

    [HarmonyPatch(typeof(ZNetScene), "Awake")]
    public static class Patch_ZNetScene_Awake_CasinoStations
    {
        public static void Postfix(ZNetScene __instance)
        {
            CasinoBuildingGenerator.EnsureGamingStationsInZNetScene(__instance);
        }
    }

    [HarmonyPatch(typeof(ZoneSystem), "GenerateLocationsIfNeeded")]
    public static class Patch_ZoneSystem_GenerateLocationsIfNeeded_Casino
    {
        public static void Postfix(ZoneSystem __instance)
        {
            CasinoBuildingGenerator.ResetWorldPinCache();
            CasinoBuildingGenerator.EnsureRetroGeneratedInExistingWorld(__instance);
        }
    }

    [HarmonyPatch(typeof(ZoneSystem), "Load")]
    public static class Patch_ZoneSystem_Load_Casino
    {
        public static void Postfix(ZoneSystem __instance)
        {
            CasinoBuildingGenerator.ResetWorldPinCache();
            CasinoBuildingGenerator.EnsureRetroGeneratedInExistingWorld(__instance);
        }
    }
}
