using System;
using System.Collections.Generic;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace FinalMod.Homestead
{
    /// <summary>
    /// Homestead & Farming System:
    /// - Adds Cultivator planting recipes for Berry Bushes, Mushrooms, Wild Herbs, Rare Tree Saplings, and Decorative Flora.
    /// - Normalizes crop, sapling, and planted flora maturation/respawn to 30 minutes by default (configurable).
    /// - Enables crops & saplings to grow in any biome (including heat/cold tolerance) and optionally anywhere without cultivated ground.
    /// - Displays growth % and remaining minutes/seconds on hover for crops, saplings, and planted flora.
    /// - Permanently eradicates annoying respawning branch/stone/flint spawners (and flora) both via middle-click (MMB)
    ///   while holding a Hoe or Cultivator and automatically when leveling/paving/cultivating terrain.
    /// </summary>
    public static class HomesteadFarmingSystem
    {
        public const string PlantedPrefabPrefix = "PotF_Plant_";
        public const string SaplingPrefabPrefix = "PotF_Sapling_";
        public const string DecoPrefabPrefix = "PotF_Deco_";
        public const string TreesAndDecorCategoryName = "PotFTreesDecor";
        private const string SproutChildName = "PotF_GrowingSprout";
        private const string RipeVisualWrapName = "PotF_RipeVisualRoot";
        private const string ZdoKeyInitPlanted = "potf_init_planted";

        private enum BotanicalIconStyle
        {
            BerryBush = 0,
            Mushroom = 1,
            Herb = 2,
            SaplingTree = 3,
            OrnamentalBush = 4,
            WallIvy = 5
        }

        private struct OriginalCultivatorPieceFlags
        {
            public Heightmap.Biome OnlyInBiome;
            public bool CultivatedGroundOnly;
            public bool GroundOnly;
            public Piece.PieceCategory Category;
        }

        private static readonly Dictionary<int, OriginalCultivatorPieceFlags> s_origCultivatorFlags =
            new Dictionary<int, OriginalCultivatorPieceFlags>();

        private static readonly List<Piece> s_floraRecipePieces = new List<Piece>();
        private static readonly List<Piece> s_decorativeFloraPieces = new List<Piece>();
        private static readonly List<Pickable> s_activeWildDebrisPickables = new List<Pickable>();
        private static readonly List<Pickable> s_activePlantedPickables = new List<Pickable>();
        private static readonly Dictionary<string, Sprite> s_generatedIconCache = new Dictionary<string, Sprite>();
        private static readonly System.Reflection.MethodInfo s_getRightItemMethod =
            AccessTools.Method(typeof(Humanoid), "GetRightItem");

        private static EffectList s_cachedPlantPlaceEffect;
        private static bool s_prefabsRegistered;

        public static void Init()
        {
            HomesteadLocalization.Register();
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;
            PieceManager.OnPiecesRegistered -= ApplyCultivatorAndPlantRules;
            PieceManager.OnPiecesRegistered += ApplyCultivatorAndPlantRules;
        }

        public static void Shutdown()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            PieceManager.OnPiecesRegistered -= ApplyCultivatorAndPlantRules;
            s_activeWildDebrisPickables.Clear();
            s_activePlantedPickables.Clear();
        }

        private static void OnVanillaPrefabsAvailable()
        {
            if (!HomesteadModule.IsFarmingActive) return;
            HomesteadLocalization.Register();

            if (s_prefabsRegistered && PrefabManager.Instance.GetPrefab("PotF_Plant_RaspberryBush") != null)
            {
                ApplyCultivatorAndPlantRules();
                return;
            }

            s_floraRecipePieces.Clear();
            s_decorativeFloraPieces.Clear();
            CachePlantPlaceEffect();
            PieceManager.Instance.AddPieceCategory(TreesAndDecorCategoryName);

            // 1) Perennial Berry Bushes (5 berries, 30m ripening cycle)
            RegisterPickableFlora(
                "PotF_Plant_RaspberryBush",
                new string[] { "RaspberryBush" },
                "$potf_flora_raspberry_bush",
                "$potf_flora_raspberry_bush_desc",
                "Raspberry",
                5,
                false,
                new Color(0.88f, 0.24f, 0.34f),
                BotanicalIconStyle.BerryBush);

            RegisterPickableFlora(
                "PotF_Plant_BlueberryBush",
                new string[] { "BlueberryBush" },
                "$potf_flora_blueberry_bush",
                "$potf_flora_blueberry_bush_desc",
                "Blueberries",
                5,
                false,
                new Color(0.28f, 0.44f, 0.92f),
                BotanicalIconStyle.BerryBush);

            RegisterPickableFlora(
                "PotF_Plant_CloudberryBush",
                new string[] { "CloudberryBush" },
                "$potf_flora_cloudberry_bush",
                "$potf_flora_cloudberry_bush_desc",
                "Cloudberry",
                5,
                false,
                new Color(0.95f, 0.68f, 0.20f),
                BotanicalIconStyle.BerryBush);

            // 2) Mushrooms & Wild Herbs (5 items, visible 0.38x growing sprout while ripening, 30m cycle)
            RegisterPickableFlora(
                "PotF_Plant_MushroomRed",
                new string[] { "Pickable_Mushroom" },
                "$potf_flora_mushroom_red",
                "$potf_flora_mushroom_red_desc",
                "Mushroom",
                5,
                true,
                new Color(0.86f, 0.26f, 0.22f),
                BotanicalIconStyle.Mushroom);

            RegisterPickableFlora(
                "PotF_Plant_MushroomYellow",
                new string[] { "Pickable_Mushroom_yellow" },
                "$potf_flora_mushroom_yellow",
                "$potf_flora_mushroom_yellow_desc",
                "MushroomYellow",
                5,
                true,
                new Color(0.96f, 0.84f, 0.22f),
                BotanicalIconStyle.Mushroom);

            RegisterPickableFlora(
                "PotF_Plant_MushroomBlue",
                new string[] { "Pickable_Mushroom_blue" },
                "$potf_flora_mushroom_blue",
                "$potf_flora_mushroom_blue_desc",
                "MushroomBlue",
                5,
                true,
                new Color(0.30f, 0.68f, 0.98f),
                BotanicalIconStyle.Mushroom);

            RegisterPickableFlora(
                "PotF_Plant_SmokePuff",
                new string[] { "Pickable_SmokePuff" },
                "$potf_flora_smokepuff",
                "$potf_flora_smokepuff_desc",
                "SmokePuff",
                5,
                true,
                new Color(0.72f, 0.48f, 0.36f),
                BotanicalIconStyle.Mushroom);

            RegisterPickableFlora(
                "PotF_Plant_Fiddlehead",
                new string[] { "Pickable_Fiddlehead" },
                "$potf_flora_fiddlehead",
                "$potf_flora_fiddlehead_desc",
                "Fiddleheadfern",
                5,
                true,
                new Color(0.46f, 0.78f, 0.34f),
                BotanicalIconStyle.Herb);

            RegisterPickableFlora(
                "PotF_Plant_Thistle",
                new string[] { "Pickable_Thistle" },
                "$potf_flora_thistle",
                "$potf_flora_thistle_desc",
                "Thistle",
                5,
                true,
                new Color(0.36f, 0.84f, 0.96f),
                BotanicalIconStyle.Herb);

            RegisterPickableFlora(
                "PotF_Plant_Dandelion",
                new string[] { "Pickable_Dandelion" },
                "$potf_flora_dandelion",
                "$potf_flora_dandelion_desc",
                "Dandelion",
                5,
                true,
                new Color(0.96f, 0.82f, 0.18f),
                BotanicalIconStyle.Herb);

            // 3) Rare Tree Saplings (grow in 30m in any biome)
            RegisterTreeSapling(
                "PotF_Sapling_Ancient",
                new string[] { "SwampTree1" },
                "$potf_sapling_ancient",
                "$potf_sapling_ancient_desc",
                "AncientBark",
                5,
                new Color(0.44f, 0.56f, 0.38f));

            RegisterTreeSapling(
                "PotF_Sapling_Yggdrasil",
                new string[] { "YggaShoot1", "YggaShoot2", "YggaShoot3" },
                "$potf_sapling_yggdrasil",
                "$potf_sapling_yggdrasil_desc",
                "YggdrasilWood",
                5,
                new Color(0.54f, 0.86f, 0.68f));

            RegisterTreeSapling(
                "PotF_Sapling_AutumnBirch",
                new string[] { "Birch1_aut", "Birch2_aut" },
                "$potf_sapling_autumn_birch",
                "$potf_sapling_autumn_birch_desc",
                "BirchSeeds",
                1,
                new Color(0.94f, 0.62f, 0.20f));

            RegisterTreeSapling(
                "PotF_Sapling_Ashwood",
                new string[] { "AshlandsTree1", "AshlandsTree3", "AshlandsTree6" },
                "$potf_sapling_ashwood",
                "$potf_sapling_ashwood_desc",
                "Blackwood",
                5,
                new Color(0.68f, 0.32f, 0.26f));

            // 4) Decorative Flora (toggleable via EnableDecorativeFlora)
            RegisterDecorativeFlora(
                "PotF_Deco_BeechSmall",
                new string[] { "Beech_small1" },
                "$potf_deco_beech_small",
                "$potf_deco_beech_small_desc",
                "Wood",
                2,
                false,
                new Color(0.38f, 0.76f, 0.34f),
                BotanicalIconStyle.SaplingTree);

            RegisterDecorativeFlora(
                "PotF_Deco_FirSmall",
                new string[] { "FirTree_small" },
                "$potf_deco_fir_small",
                "$potf_deco_fir_small_desc",
                "Wood",
                2,
                false,
                new Color(0.22f, 0.62f, 0.38f),
                BotanicalIconStyle.SaplingTree);

            RegisterDecorativeFlora(
                "PotF_Deco_FirDeadSmall",
                new string[] { "FirTree_small_dead" },
                "$potf_deco_fir_dead_small",
                "$potf_deco_fir_dead_small_desc",
                "Wood",
                2,
                false,
                new Color(0.62f, 0.52f, 0.40f),
                BotanicalIconStyle.SaplingTree);

            RegisterDecorativeFlora(
                "PotF_Deco_BushMeadow",
                new string[] { "Bush01" },
                "$potf_deco_bush_meadow",
                "$potf_deco_bush_meadow_desc",
                "Wood",
                2,
                false,
                new Color(0.32f, 0.74f, 0.32f),
                BotanicalIconStyle.OrnamentalBush);

            RegisterDecorativeFlora(
                "PotF_Deco_BushHeath",
                new string[] { "Bush01_heath" },
                "$potf_deco_bush_heath",
                "$potf_deco_bush_heath_desc",
                "Wood",
                2,
                false,
                new Color(0.84f, 0.56f, 0.24f),
                BotanicalIconStyle.OrnamentalBush);

            RegisterDecorativeFlora(
                "PotF_Deco_BushPlains",
                new string[] { "Bush02_en" },
                "$potf_deco_bush_plains",
                "$potf_deco_bush_plains_desc",
                "Wood",
                2,
                false,
                new Color(0.56f, 0.72f, 0.28f),
                BotanicalIconStyle.OrnamentalBush);

            RegisterDecorativeFlora(
                "PotF_Deco_ShrubForest",
                new string[] { "shrub_2" },
                "$potf_deco_shrub_forest",
                "$potf_deco_shrub_forest_desc",
                "Wood",
                2,
                false,
                new Color(0.28f, 0.68f, 0.34f),
                BotanicalIconStyle.OrnamentalBush);

            RegisterDecorativeFlora(
                "PotF_Deco_ShrubHeath",
                new string[] { "shrub_2_heath" },
                "$potf_deco_shrub_heath",
                "$potf_deco_shrub_heath_desc",
                "Wood",
                2,
                false,
                new Color(0.88f, 0.66f, 0.24f),
                BotanicalIconStyle.OrnamentalBush);

            RegisterDecorativeFlora(
                "PotF_Deco_YggaSmall",
                new string[] { "YggaShoot_small1" },
                "$potf_deco_ygga_small",
                "$potf_deco_ygga_small_desc",
                "YggdrasilWood",
                2,
                false,
                new Color(0.46f, 0.84f, 0.66f),
                BotanicalIconStyle.SaplingTree);

            RegisterDecorativeFlora(
                "PotF_Deco_FernAsh",
                new string[] { "FernAshlands" },
                "$potf_deco_fern_ash",
                "$potf_deco_fern_ash_desc",
                "Wood",
                2,
                false,
                new Color(0.78f, 0.30f, 0.26f),
                BotanicalIconStyle.Herb);

            RegisterDecorativeFlora(
                "PotF_Deco_WallVines",
                new string[] { "vines" },
                "$potf_deco_wall_vines",
                "$potf_deco_wall_vines_desc",
                "Wood",
                2,
                true,
                new Color(0.30f, 0.78f, 0.38f),
                BotanicalIconStyle.WallIvy);

            s_prefabsRegistered = true;
            ApplyCultivatorAndPlantRules();
            HomesteadModule.LogInfo("Registered Homestead Cultivator flora, rare saplings, and ornamental greenery.");
        }

        private static void RegisterPickableFlora(
            string newPrefabName,
            string[] donorCandidates,
            string nameToken,
            string descToken,
            string fallbackReqItem,
            int reqAmount,
            bool attachSproutMarker,
            Color iconColor,
            BotanicalIconStyle iconStyle)
        {
            try
            {
                if (PrefabManager.Instance.GetPrefab(newPrefabName) != null) return;

                GameObject donor = FindFirstAvailablePrefab(donorCandidates);
                if (donor == null) return;

                GameObject clone = PrefabManager.Instance.CreateClonedPrefab(newPrefabName, donor);
                if (clone == null) return;

                Pickable pick = clone.GetComponent<Pickable>();
                string reqItemName = fallbackReqItem;
                Sprite icon = null;

                if (pick != null)
                {
                    if (pick.m_itemPrefab != null)
                    {
                        reqItemName = pick.m_itemPrefab.name;
                        icon = TryExtractItemIcon(pick.m_itemPrefab);
                    }
                    pick.m_respawnTimeMinutes = GetConfiguredPickableRespawnMinutes();
                    pick.m_respawnTimeInitMin = 0f;
                    pick.m_respawnTimeInitMax = 0f;
                    pick.m_defaultPicked = true;

                    NormalizePickableHierarchyAndColliders(clone, pick, attachSproutMarker);
                }

                if (PrefabManager.Instance.GetPrefab(reqItemName) == null)
                {
                    reqItemName = "Wood";
                }

                if (icon == null)
                {
                    icon = TryExtractItemIconByName(reqItemName);
                }
                if (icon == null)
                {
                    icon = GetOrCreateBotanicalIcon(newPrefabName, iconStyle, iconColor);
                }

                Piece piece = EnsureNetworkedPieceComponents(clone, false);
                piece.m_name = nameToken;
                piece.m_description = descToken;
                piece.m_icon = icon;
                piece.m_cultivatedGroundOnly = false;
                piece.m_groundOnly = true;

                PieceConfig cfg = new PieceConfig();
                cfg.PieceTable = "Cultivator";
                cfg.Name = nameToken;
                cfg.Description = descToken;
                cfg.AllowedInDungeons = true;
                cfg.Icon = icon;
                cfg.AddRequirement(new RequirementConfig(reqItemName, reqAmount, 0, false));

                PieceManager.Instance.AddPiece(new CustomPiece(clone, false, cfg));
                s_floraRecipePieces.Add(piece);
            }
            catch (Exception ex)
            {
                HomesteadModule.LogWarn("Failed registering pickable flora " + newPrefabName + ": " + ex.Message);
            }
        }

        private static void RegisterTreeSapling(
            string newPrefabName,
            string[] grownTreeCandidates,
            string nameToken,
            string descToken,
            string primaryReqItem,
            int reqAmount,
            Color iconColor)
        {
            try
            {
                if (PrefabManager.Instance.GetPrefab(newPrefabName) != null) return;

                List<GameObject> grownList = new List<GameObject>();
                for (int i = 0; i < grownTreeCandidates.Length; i++)
                {
                    GameObject g = PrefabManager.Instance.GetPrefab(grownTreeCandidates[i]);
                    if (g != null)
                    {
                        grownList.Add(g);
                    }
                }
                if (grownList.Count == 0) return;

                GameObject saplingDonor = FindFirstAvailablePrefab(new string[] { "Birch_Sapling", "Beech_Sapling", "FirTree_Sapling" });
                if (saplingDonor == null) return;

                GameObject clone = PrefabManager.Instance.CreateClonedPrefab(newPrefabName, saplingDonor);
                if (clone == null) return;

                Plant plant = clone.GetComponent<Plant>();
                if (plant != null)
                {
                    plant.m_name = nameToken;
                    plant.m_grownPrefabs = grownList.ToArray();
                    float secs = GetConfiguredPlantGrowSeconds();
                    plant.m_growTime = secs;
                    plant.m_growTimeMax = secs;
                    plant.m_biome = (Heightmap.Biome)(-1);
                    plant.m_tolerateHeat = true;
                    plant.m_tolerateCold = true;
                    plant.m_needCultivatedGround = false;
                    plant.m_destroyIfCantGrow = false;
                }

                string reqItem = PrefabManager.Instance.GetPrefab(primaryReqItem) != null ? primaryReqItem : "Wood";
                Sprite icon = GetOrCreateBotanicalIcon(newPrefabName, BotanicalIconStyle.SaplingTree, iconColor);

                Piece piece = EnsureNetworkedPieceComponents(clone, false);
                piece.m_name = nameToken;
                piece.m_description = descToken;
                piece.m_icon = icon;
                piece.m_cultivatedGroundOnly = false;
                piece.m_groundOnly = true;
                piece.m_onlyInBiome = Heightmap.Biome.None;

                PieceConfig cfg = new PieceConfig();
                cfg.PieceTable = "Cultivator";
                cfg.Category = TreesAndDecorCategoryName;
                cfg.Name = nameToken;
                cfg.Description = descToken;
                cfg.AllowedInDungeons = true;
                cfg.Icon = icon;
                cfg.AddRequirement(new RequirementConfig(reqItem, reqAmount, 0, false));

                PieceManager.Instance.AddPiece(new CustomPiece(clone, false, cfg));
                s_floraRecipePieces.Add(piece);
            }
            catch (Exception ex)
            {
                HomesteadModule.LogWarn("Failed registering tree sapling " + newPrefabName + ": " + ex.Message);
            }
        }

        private static void RegisterDecorativeFlora(
            string newPrefabName,
            string[] donorCandidates,
            string nameToken,
            string descToken,
            string preferredReqItem,
            int reqAmount,
            bool wallMountable,
            Color iconColor,
            BotanicalIconStyle iconStyle)
        {
            try
            {
                if (PrefabManager.Instance.GetPrefab(newPrefabName) != null) return;

                GameObject donor = FindFirstAvailablePrefab(donorCandidates);
                if (donor == null) return;

                GameObject clone = PrefabManager.Instance.CreateClonedPrefab(newPrefabName, donor);
                if (clone == null) return;

                string reqItem = PrefabManager.Instance.GetPrefab(preferredReqItem) != null ? preferredReqItem : "Wood";
                Sprite icon = GetOrCreateBotanicalIcon(newPrefabName, iconStyle, iconColor);

                Piece piece = EnsureNetworkedPieceComponents(clone, wallMountable);
                piece.m_name = nameToken;
                piece.m_description = descToken;
                piece.m_icon = icon;
                piece.m_cultivatedGroundOnly = false;
                piece.m_groundOnly = !wallMountable;
                if (wallMountable)
                {
                    piece.m_clipEverything = true;
                    piece.m_noClipping = false;
                }

                PieceConfig cfg = new PieceConfig();
                cfg.PieceTable = "Cultivator";
                cfg.Category = TreesAndDecorCategoryName;
                cfg.Name = nameToken;
                cfg.Description = descToken;
                cfg.AllowedInDungeons = true;
                cfg.Icon = icon;
                cfg.AddRequirement(new RequirementConfig(reqItem, reqAmount, 0, false));

                PieceManager.Instance.AddPiece(new CustomPiece(clone, false, cfg));
                s_decorativeFloraPieces.Add(piece);
            }
            catch (Exception ex)
            {
                HomesteadModule.LogWarn("Failed registering decorative flora " + newPrefabName + ": " + ex.Message);
            }
        }

        private static Piece EnsureNetworkedPieceComponents(GameObject clone, bool wallMountable)
        {
            ZNetView znv = clone.GetComponent<ZNetView>();
            if (znv == null)
            {
                znv = clone.AddComponent<ZNetView>();
            }
            znv.m_persistent = true;

            // Strip any physics Rigidbody/Floating inherited from wild item/pickable donors
            Rigidbody rb = clone.GetComponent<Rigidbody>();
            if (rb != null)
            {
                UnityEngine.Object.DestroyImmediate(rb);
            }
            Floating fl = clone.GetComponent<Floating>();
            if (fl != null)
            {
                UnityEngine.Object.DestroyImmediate(fl);
            }

            // Crucial: Valheim's Player.SetupPlacementGhost disables all colliders on layer "item" (layer 12),
            // which breaks Collider.ClosestPoint in Player.UpdatePlacementGhost and shoots the ghost miles into the sky!
            // Reassign any "item"-layer colliders to "piece_nonsolid" (included in m_placeRayMask, m_removeRayMask & m_interactMask).
            int pieceNonSolid = LayerMask.NameToLayer("piece_nonsolid");
            int itemLayer = LayerMask.NameToLayer("item");
            if (pieceNonSolid >= 0)
            {
                if (clone.layer == itemLayer)
                {
                    clone.layer = pieceNonSolid;
                }
                Collider[] allCols = clone.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < allCols.Length; i++)
                {
                    Collider c = allCols[i];
                    if (c != null && c.gameObject.layer == itemLayer)
                    {
                        c.gameObject.layer = pieceNonSolid;
                    }
                }
            }

            Collider existingCol = clone.GetComponentInChildren<Collider>(true);
            if (existingCol == null)
            {
                BoxCollider box = clone.AddComponent<BoxCollider>();
                box.center = wallMountable ? new Vector3(0f, 0.5f, 0f) : new Vector3(0f, 0.22f, 0f);
                box.size = wallMountable ? new Vector3(1.2f, 1.4f, 0.25f) : new Vector3(0.50f, 0.44f, 0.50f);
                if (pieceNonSolid >= 0)
                {
                    clone.layer = pieceNonSolid;
                }
            }

            Piece piece = clone.GetComponent<Piece>();
            if (piece == null)
            {
                piece = clone.AddComponent<Piece>();
            }

            piece.m_enabled = true;
            piece.m_canBeRemoved = true;
            piece.m_allowedInDungeons = true;
            piece.m_onlyInBiome = Heightmap.Biome.None;
            piece.m_groundPiece = !wallMountable;
            piece.m_clipGround = !wallMountable;
            piece.m_noClipping = false;
            piece.m_randomInitBuildRotation = !wallMountable;
            piece.m_canRotate = true;

            if ((piece.m_placeEffect == null || piece.m_placeEffect.m_effectPrefabs == null || piece.m_placeEffect.m_effectPrefabs.Length == 0) &&
                s_cachedPlantPlaceEffect != null)
            {
                piece.m_placeEffect = s_cachedPlantPlaceEffect;
            }

            return piece;
        }

        private static void NormalizePickableHierarchyAndColliders(GameObject clone, Pickable pick, bool attachSproutMarker)
        {
            if (clone == null || pick == null) return;

            int pieceNonSolid = LayerMask.NameToLayer("piece_nonsolid");
            int itemLayer = LayerMask.NameToLayer("item");

            // 1) Guarantee pick.m_hideWhenPicked is ALWAYS a child object (NEVER null and NEVER clone root itself,
            //    otherwise Pickable.SetPicked(true) either destroys the ZNetView or deactivates the entire root GameObject!).
            if (pick.m_hideWhenPicked == null || pick.m_hideWhenPicked == clone)
            {
                GameObject wrap = new GameObject(RipeVisualWrapName);
                wrap.transform.SetParent(clone.transform, false);
                wrap.transform.localPosition = Vector3.zero;
                wrap.transform.localRotation = Quaternion.identity;
                wrap.transform.localScale = Vector3.one;

                // Move existing visual children under wrap
                List<Transform> childrenToMove = new List<Transform>();
                for (int i = 0; i < clone.transform.childCount; i++)
                {
                    Transform ch = clone.transform.GetChild(i);
                    if (ch != null && ch != wrap.transform && ch.name != SproutChildName)
                    {
                        childrenToMove.Add(ch);
                    }
                }
                for (int i = 0; i < childrenToMove.Count; i++)
                {
                    childrenToMove[i].SetParent(wrap.transform, false);
                }

                // If the root itself held a MeshFilter + MeshRenderer, move that mesh onto a child inside wrap
                MeshFilter rootMf = clone.GetComponent<MeshFilter>();
                MeshRenderer rootMr = clone.GetComponent<MeshRenderer>();
                if (rootMf != null && rootMr != null && rootMf.sharedMesh != null)
                {
                    GameObject rootMeshChild = new GameObject("RipeRootMesh");
                    rootMeshChild.transform.SetParent(wrap.transform, false);
                    MeshFilter dstMf = rootMeshChild.AddComponent<MeshFilter>();
                    dstMf.sharedMesh = rootMf.sharedMesh;
                    MeshRenderer dstMr = rootMeshChild.AddComponent<MeshRenderer>();
                    dstMr.sharedMaterials = rootMr.sharedMaterials;
                    dstMr.shadowCastingMode = rootMr.shadowCastingMode;

                    UnityEngine.Object.DestroyImmediate(rootMr);
                    UnityEngine.Object.DestroyImmediate(rootMf);
                }

                pick.m_hideWhenPicked = wrap;
            }

            // 2) Reassign any "item"-layer colliders to "piece_nonsolid" so SetupPlacementGhost never disables them!
            if (pieceNonSolid >= 0)
            {
                if (clone.layer == itemLayer)
                {
                    clone.layer = pieceNonSolid;
                }
                Collider[] existingCols = clone.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < existingCols.Length; i++)
                {
                    Collider c = existingCols[i];
                    if (c != null && c.gameObject.layer == itemLayer)
                    {
                        c.gameObject.layer = pieceNonSolid;
                    }
                }
            }

            // 3) Attach 0.42x miniature growing sprout visual (active while ripening, hidden when ripe or in placement ghost)
            if (attachSproutMarker && pick.m_hideWhenPicked != null && clone.transform.Find(SproutChildName) == null)
            {
                GameObject sproutRoot = new GameObject(SproutChildName);
                sproutRoot.transform.SetParent(clone.transform, false);
                sproutRoot.transform.localPosition = Vector3.zero;
                sproutRoot.transform.localRotation = Quaternion.identity;
                sproutRoot.transform.localScale = new Vector3(0.42f, 0.42f, 0.42f);

                GameObject visualCopy = UnityEngine.Object.Instantiate(pick.m_hideWhenPicked, sproutRoot.transform, false);
                visualCopy.name = "SproutVisual";
                visualCopy.SetActive(true);

                // Strip colliders, lights, audio, particles, and scripts from the decorative baby sprout mesh copy
                Collider[] copyCols = visualCopy.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < copyCols.Length; i++)
                {
                    if (copyCols[i] != null) UnityEngine.Object.DestroyImmediate(copyCols[i]);
                }
                Light[] copyLights = visualCopy.GetComponentsInChildren<Light>(true);
                for (int i = 0; i < copyLights.Length; i++)
                {
                    if (copyLights[i] != null) UnityEngine.Object.DestroyImmediate(copyLights[i]);
                }
                ParticleSystem[] copyPs = visualCopy.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < copyPs.Length; i++)
                {
                    if (copyPs[i] != null) UnityEngine.Object.DestroyImmediate(copyPs[i]);
                }
                AudioSource[] copyAudio = visualCopy.GetComponentsInChildren<AudioSource>(true);
                for (int i = 0; i < copyAudio.Length; i++)
                {
                    if (copyAudio[i] != null) UnityEngine.Object.DestroyImmediate(copyAudio[i]);
                }
                MonoBehaviour[] copyScripts = visualCopy.GetComponentsInChildren<MonoBehaviour>(true);
                for (int i = 0; i < copyScripts.Length; i++)
                {
                    if (copyScripts[i] != null) UnityEngine.Object.DestroyImmediate(copyScripts[i]);
                }

                sproutRoot.SetActive(false);
            }

            // 4) Ensure an always-active non-trigger BoxCollider exists on the root (bottom at y >= 0.0f)
            //    so placement ghost, hover growth %, and middle-click uproot always work even while m_hideWhenPicked is hidden!
            bool hasRootActiveCollider = false;
            Collider[] checkCols = clone.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < checkCols.Length; i++)
            {
                Collider c = checkCols[i];
                if (c != null && !c.isTrigger && (pick.m_hideWhenPicked == null || !c.transform.IsChildOf(pick.m_hideWhenPicked.transform)))
                {
                    hasRootActiveCollider = true;
                    break;
                }
            }

            if (!hasRootActiveCollider)
            {
                BoxCollider hoverBox = clone.AddComponent<BoxCollider>();
                hoverBox.center = new Vector3(0f, 0.18f, 0f);
                hoverBox.size = new Vector3(0.42f, 0.36f, 0.42f);
                if (pieceNonSolid >= 0)
                {
                    clone.layer = pieceNonSolid;
                }
            }
        }

        private static void CachePlantPlaceEffect()
        {
            if (s_cachedPlantPlaceEffect != null) return;
            GameObject donor = FindFirstAvailablePrefab(new string[] { "sapling_carrot", "Birch_Sapling", "Beech_Sapling" });
            if (donor == null) return;
            Piece p = donor.GetComponent<Piece>();
            if (p != null && p.m_placeEffect != null)
            {
                s_cachedPlantPlaceEffect = p.m_placeEffect;
            }
        }

        private static GameObject FindFirstAvailablePrefab(string[] names)
        {
            if (names == null || PrefabManager.Instance == null) return null;
            for (int i = 0; i < names.Length; i++)
            {
                if (string.IsNullOrEmpty(names[i])) continue;
                GameObject go = PrefabManager.Instance.GetPrefab(names[i]);
                if (go != null) return go;
            }
            return null;
        }

        private static Sprite TryExtractItemIconByName(string itemPrefabName)
        {
            if (string.IsNullOrEmpty(itemPrefabName) || PrefabManager.Instance == null) return null;
            return TryExtractItemIcon(PrefabManager.Instance.GetPrefab(itemPrefabName));
        }

        private static Sprite TryExtractItemIcon(GameObject itemPrefab)
        {
            if (itemPrefab == null) return null;
            ItemDrop drop = itemPrefab.GetComponent<ItemDrop>();
            if (drop != null &&
                drop.m_itemData != null &&
                drop.m_itemData.m_shared != null &&
                drop.m_itemData.m_shared.m_icons != null &&
                drop.m_itemData.m_shared.m_icons.Length > 0)
            {
                return drop.m_itemData.m_shared.m_icons[0];
            }
            return null;
        }

        private static Sprite GetOrCreateBotanicalIcon(string key, BotanicalIconStyle style, Color accent)
        {
            Sprite cached;
            if (s_generatedIconCache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[size * size];
            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;

            Color darkSoil = new Color(0.26f, 0.18f, 0.11f, 0.95f);
            Color trunk = new Color(0.44f, 0.30f, 0.18f, 1f);
            Color highlight = Color.Lerp(accent, Color.white, 0.35f);
            Color shadow = Color.Lerp(accent, Color.black, 0.32f);

            // Soft circular dark vignette backdrop + golden-bronze rim matching Valheim HUD slots
            DrawFilledDisc(pixels, size, 32f, 32f, 28f, new Color(0.08f, 0.10f, 0.08f, 0.62f));
            DrawRing(pixels, size, 32f, 32f, 26.5f, 28.5f, new Color(accent.r, accent.g, accent.b, 0.55f));

            if (style == BotanicalIconStyle.SaplingTree)
            {
                DrawFilledDisc(pixels, size, 32f, 11f, 10f, darkSoil);
                DrawCapsule(pixels, size, 32f, 13f, 32f, 33f, 3.0f, trunk);
                DrawCapsule(pixels, size, 32f, 25f, 24f, 34f, 1.8f, trunk);
                DrawCapsule(pixels, size, 32f, 27f, 40f, 35f, 1.8f, trunk);
                DrawFilledDisc(pixels, size, 32f, 42f, 13.5f, shadow);
                DrawFilledDisc(pixels, size, 24f, 36f, 9.5f, accent);
                DrawFilledDisc(pixels, size, 40f, 36f, 9.5f, accent);
                DrawFilledDisc(pixels, size, 32f, 45f, 10.5f, highlight);
            }
            else if (style == BotanicalIconStyle.OrnamentalBush || style == BotanicalIconStyle.BerryBush)
            {
                DrawFilledDisc(pixels, size, 32f, 14f, 13f, darkSoil);
                DrawFilledDisc(pixels, size, 22f, 27f, 11.5f, shadow);
                DrawFilledDisc(pixels, size, 42f, 27f, 11.5f, shadow);
                DrawFilledDisc(pixels, size, 32f, 34f, 14.0f, accent);
                DrawFilledDisc(pixels, size, 25f, 31f, 9.0f, highlight);
                DrawFilledDisc(pixels, size, 38f, 30f, 8.5f, accent);
                if (style == BotanicalIconStyle.BerryBush)
                {
                    DrawFilledDisc(pixels, size, 25f, 28f, 3.0f, highlight);
                    DrawFilledDisc(pixels, size, 36f, 35f, 3.0f, highlight);
                    DrawFilledDisc(pixels, size, 39f, 24f, 2.8f, highlight);
                }
            }
            else if (style == BotanicalIconStyle.WallIvy)
            {
                DrawCapsule(pixels, size, 18f, 52f, 26f, 14f, 2.2f, shadow);
                DrawCapsule(pixels, size, 34f, 54f, 30f, 12f, 2.4f, accent);
                DrawCapsule(pixels, size, 46f, 50f, 42f, 18f, 2.2f, shadow);
                for (int k = 0; k < 7; k++)
                {
                    float ly = 18f + k * 5.2f;
                    float lx = 20f + (k % 3) * 11f;
                    DrawFilledDisc(pixels, size, lx, ly, 4.6f, (k % 2 == 0) ? highlight : accent);
                }
            }
            else if (style == BotanicalIconStyle.Mushroom)
            {
                DrawFilledDisc(pixels, size, 32f, 13f, 11f, darkSoil);
                DrawCapsule(pixels, size, 32f, 15f, 32f, 34f, 4.5f, new Color(0.90f, 0.86f, 0.76f, 1f));
                DrawFilledDisc(pixels, size, 32f, 37f, 14f, accent);
                DrawFilledDisc(pixels, size, 27f, 41f, 3.0f, highlight);
                DrawFilledDisc(pixels, size, 37f, 39f, 2.4f, highlight);
            }
            else
            {
                DrawFilledDisc(pixels, size, 32f, 12f, 10f, darkSoil);
                DrawCapsule(pixels, size, 32f, 14f, 20f, 42f, 2.4f, shadow);
                DrawCapsule(pixels, size, 32f, 14f, 32f, 48f, 2.6f, accent);
                DrawCapsule(pixels, size, 32f, 14f, 44f, 42f, 2.4f, shadow);
                DrawFilledDisc(pixels, size, 20f, 43f, 4.5f, highlight);
                DrawFilledDisc(pixels, size, 32f, 49f, 5.2f, highlight);
                DrawFilledDisc(pixels, size, 44f, 43f, 4.5f, highlight);
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);

            Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 64f);
            s_generatedIconCache[key] = sp;
            return sp;
        }

        private static void DrawFilledDisc(Color[] pixels, int size, float cx, float cy, float r, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1f));
            int x1 = Mathf.Min(size - 1, Mathf.CeilToInt(cx + r + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1f));
            int y1 = Mathf.Min(size - 1, Mathf.CeilToInt(cy + r + 1f));

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d <= r + 0.75f)
                    {
                        float aa = Mathf.Clamp01(r + 0.75f - d);
                        BlendPixel(pixels, y * size + x, col, col.a * aa);
                    }
                }
            }
        }

        private static void DrawRing(Color[] pixels, int size, float cx, float cy, float rInner, float rOuter, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - rOuter - 1f));
            int x1 = Mathf.Min(size - 1, Mathf.CeilToInt(cx + rOuter + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - rOuter - 1f));
            int y1 = Mathf.Min(size - 1, Mathf.CeilToInt(cy + rOuter + 1f));

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d >= rInner - 0.75f && d <= rOuter + 0.75f)
                    {
                        float aaIn = Mathf.Clamp01(d - (rInner - 0.75f));
                        float aaOut = Mathf.Clamp01((rOuter + 0.75f) - d);
                        BlendPixel(pixels, y * size + x, col, col.a * Mathf.Min(aaIn, aaOut));
                    }
                }
            }
        }

        private static void DrawCapsule(Color[] pixels, int size, float ax, float ay, float bx, float by, float radius, Color col)
        {
            float minX = Mathf.Min(ax, bx) - radius - 1f;
            float maxX = Mathf.Max(ax, bx) + radius + 1f;
            float minY = Mathf.Min(ay, by) - radius - 1f;
            float maxY = Mathf.Max(ay, by) + radius + 1f;

            int x0 = Mathf.Max(0, Mathf.FloorToInt(minX));
            int x1 = Mathf.Min(size - 1, Mathf.CeilToInt(maxX));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(minY));
            int y1 = Mathf.Min(size - 1, Mathf.CeilToInt(maxY));

            Vector2 a = new Vector2(ax, ay);
            Vector2 b = new Vector2(bx, by);
            Vector2 ab = b - a;
            float abSq = Mathf.Max(0.0001f, ab.sqrMagnitude);

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / abSq);
                    float d = Vector2.Distance(p, a + ab * t);
                    if (d <= radius + 0.75f)
                    {
                        float aa = Mathf.Clamp01(radius + 0.75f - d);
                        BlendPixel(pixels, y * size + x, col, col.a * aa);
                    }
                }
            }
        }

        private static void BlendPixel(Color[] pixels, int idx, Color src, float alpha)
        {
            if (alpha <= 0.001f) return;
            Color dst = pixels[idx];
            float outA = alpha + dst.a * (1f - alpha);
            if (outA <= 0.0001f) return;
            pixels[idx] = new Color(
                (src.r * alpha + dst.r * dst.a * (1f - alpha)) / outA,
                (src.g * alpha + dst.g * dst.a * (1f - alpha)) / outA,
                (src.b * alpha + dst.b * dst.a * (1f - alpha)) / outA,
                outA);
        }

        // ====================================================================
        // Live Config Application & Growth Helpers
        // ====================================================================
        public static float GetConfiguredPlantGrowSeconds()
        {
            float mins = HomesteadConfig.CropAndSaplingGrowMinutes != null
                ? Mathf.Clamp(HomesteadConfig.CropAndSaplingGrowMinutes.Value, 1.0f, 360.0f)
                : 30.0f;
            return mins * 60.0f;
        }

        public static float GetConfiguredPickableRespawnMinutes()
        {
            return HomesteadConfig.PlantedPickableRespawnMinutes != null
                ? Mathf.Clamp(HomesteadConfig.PlantedPickableRespawnMinutes.Value, 1.0f, 360.0f)
                : 30.0f;
        }

        public static void ApplyCultivatorAndPlantRules()
        {
            bool farmingOn = HomesteadModule.IsFarmingActive;
            bool anyBiome = farmingOn && HomesteadConfig.GrowCropsInAnyBiome != null && HomesteadConfig.GrowCropsInAnyBiome.Value;
            bool requireCultivated = !farmingOn || HomesteadConfig.RequireCultivatedGroundForCrops == null || HomesteadConfig.RequireCultivatedGroundForCrops.Value;
            bool enableFlora = farmingOn && HomesteadConfig.EnableCultivatorFloraRecipes != null && HomesteadConfig.EnableCultivatorFloraRecipes.Value;
            bool enableDeco = farmingOn && HomesteadConfig.EnableDecorativeFlora != null && HomesteadConfig.EnableDecorativeFlora.Value;

            for (int i = 0; i < s_floraRecipePieces.Count; i++)
            {
                if (s_floraRecipePieces[i] != null)
                {
                    s_floraRecipePieces[i].m_enabled = enableFlora;
                }
            }

            for (int i = 0; i < s_decorativeFloraPieces.Count; i++)
            {
                if (s_decorativeFloraPieces[i] != null)
                {
                    s_decorativeFloraPieces[i].m_enabled = enableDeco;
                }
            }

            Piece.PieceCategory treesDecorCat = Piece.PieceCategory.Misc;
            bool hasTreesDecorCat = false;
            if (farmingOn && PieceManager.Instance != null)
            {
                treesDecorCat = PieceManager.Instance.AddPieceCategory(TreesAndDecorCategoryName);
                hasTreesDecorCat = true;
            }

            List<PieceTable> tables = BuildingFreedomSystem.CollectAllPieceTables();
            for (int t = 0; t < tables.Count; t++)
            {
                PieceTable pt = tables[t];
                if (pt == null || pt.m_pieces == null) continue;
                if (pt.name.IndexOf("Cultivator", StringComparison.OrdinalIgnoreCase) < 0) continue;

                for (int i = 0; i < pt.m_pieces.Count; i++)
                {
                    GameObject go = pt.m_pieces[i];
                    if (go == null) continue;

                    Piece p = go.GetComponent<Piece>();
                    if (p == null) continue;

                    int id = p.GetInstanceID();
                    OriginalCultivatorPieceFlags orig;
                    if (!s_origCultivatorFlags.TryGetValue(id, out orig))
                    {
                        orig = new OriginalCultivatorPieceFlags
                        {
                            OnlyInBiome = p.m_onlyInBiome,
                            CultivatedGroundOnly = p.m_cultivatedGroundOnly,
                            GroundOnly = p.m_groundOnly,
                            Category = p.m_category
                        };
                        s_origCultivatorFlags[id] = orig;
                    }

                    p.m_onlyInBiome = anyBiome ? Heightmap.Biome.None : orig.OnlyInBiome;
                    p.m_cultivatedGroundOnly = requireCultivated ? orig.CultivatedGroundOnly : false;
                    if (!requireCultivated && (go.GetComponent<Plant>() != null || go.name.StartsWith(PlantedPrefabPrefix, StringComparison.Ordinal)))
                    {
                        p.m_groundOnly = false;
                    }
                    else
                    {
                        p.m_groundOnly = orig.GroundOnly;
                    }

                    // Group ALL tree saplings (vanilla Beech/Fir/Pine/Birch/Oak + rare saplings) and Decorative Flora
                    // into the dedicated "Саженцы и декор" ("Trees & Decor") tab on the Cultivator!
                    if (hasTreesDecorCat && IsTreeSaplingOrDecorPiece(go))
                    {
                        p.m_category = treesDecorCat;
                    }
                    else
                    {
                        p.m_category = orig.Category;
                    }
                }
            }
        }

        private static bool IsTreeSaplingOrDecorPiece(GameObject prefab)
        {
            if (prefab == null) return false;
            string name = prefab.name ?? string.Empty;
            if (name.StartsWith(DecoPrefabPrefix, StringComparison.Ordinal) ||
                name.StartsWith(SaplingPrefabPrefix, StringComparison.Ordinal))
            {
                return true;
            }

            // Detect vanilla/modded Tree Saplings (whose Plant.m_grownPrefabs produces a TreeBase),
            // leaving crops/vines/mushrooms in the first farming tab!
            Plant plant = prefab.GetComponent<Plant>();
            if (plant != null && plant.m_grownPrefabs != null)
            {
                for (int i = 0; i < plant.m_grownPrefabs.Length; i++)
                {
                    GameObject grown = plant.m_grownPrefabs[i];
                    if (grown != null && grown.GetComponentInChildren<TreeBase>(true) != null)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static void RefreshActivePlantedPickables()
        {
            float mins = GetConfiguredPickableRespawnMinutes();
            for (int i = s_activePlantedPickables.Count - 1; i >= 0; i--)
            {
                Pickable p = s_activePlantedPickables[i];
                if (p == null)
                {
                    s_activePlantedPickables.RemoveAt(i);
                    continue;
                }
                p.m_respawnTimeMinutes = mins;
            }
        }

        public static void ApplyRulesToPlantInstance(Plant plant)
        {
            if (plant == null || !HomesteadModule.IsFarmingActive) return;

            if (HomesteadConfig.GrowCropsInAnyBiome != null && HomesteadConfig.GrowCropsInAnyBiome.Value)
            {
                plant.m_biome = (Heightmap.Biome)(-1);
                plant.m_tolerateHeat = true;
                plant.m_tolerateCold = true;
            }

            if (HomesteadConfig.RequireCultivatedGroundForCrops != null &&
                !HomesteadConfig.RequireCultivatedGroundForCrops.Value)
            {
                plant.m_needCultivatedGround = false;
                plant.m_destroyIfCantGrow = false;
            }
        }

        public static string FormatRemainingSeconds(double remainingSeconds)
        {
            int secs = Mathf.Max(1, Mathf.CeilToInt((float)remainingSeconds));
            int mins = secs / 60;
            int remSec = secs % 60;
            if (mins > 0)
            {
                string fmt = Localization.instance != null
                    ? Localization.instance.Localize("$potf_time_min_sec")
                    : "{0}m {1}s";
                return string.Format(fmt, mins, remSec);
            }
            else
            {
                string fmt = Localization.instance != null
                    ? Localization.instance.Localize("$potf_time_sec")
                    : "{0}s";
                return string.Format(fmt, remSec);
            }
        }

        // ====================================================================
        // Permanent Debris & Flora Removal (MMB with Hoe/Cultivator + Auto TerrainOp)
        // ====================================================================
        public static bool IsPlantedCustomPickable(Pickable pick)
        {
            if (pick == null) return false;
            string name = Utils.GetPrefabName(pick.gameObject) ?? pick.gameObject.name ?? string.Empty;
            return name.StartsWith(PlantedPrefabPrefix, StringComparison.Ordinal);
        }

        public static bool IsWildGroundDebrisPickable(Pickable pick)
        {
            if (pick == null) return false;
            string name = Utils.GetPrefabName(pick.gameObject) ?? pick.gameObject.name ?? string.Empty;
            return name.StartsWith("Pickable_Branch", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("Pickable_Stone", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("Pickable_Flint", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsUprootableWithTool(Pickable pick)
        {
            if (pick == null || pick.gameObject == null) return false;

            Vector3 pos = pick.transform.position;
            if (DvergrCasino.CasinoModule.IsActive &&
                DvergrCasino.CasinoBarrierAndProtection.IsPositionInsideAnyCasinoBuilding(pos, 0.45f))
            {
                return false;
            }
            if (BuildingFreedomSystem.IsPointInsideActiveSealedCursedDungeon(pos))
            {
                return false;
            }

            string name = Utils.GetPrefabName(pick.gameObject) ?? pick.gameObject.name ?? string.Empty;
            if (name.StartsWith(PlantedPrefabPrefix, StringComparison.Ordinal))
            {
                return true;
            }

            return IsWildGroundDebrisPickable(pick) ||
                   name.StartsWith("Pickable_Dandelion", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("Pickable_Thistle", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("Pickable_Mushroom", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("Pickable_SmokePuff", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("Pickable_Fiddlehead", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("Pickable_Seed", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("RaspberryBush", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("BlueberryBush", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("CloudberryBush", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("Bush02_en", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsHoldingHoeOrCultivator(Player player)
        {
            if (player == null || s_getRightItemMethod == null) return false;
            ItemDrop.ItemData right = s_getRightItemMethod.Invoke(player, null) as ItemDrop.ItemData;
            if (right == null || right.m_shared == null || right.m_shared.m_buildPieces == null) return false;

            string ptName = right.m_shared.m_buildPieces.name ?? string.Empty;
            return ptName.IndexOf("Hoe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   ptName.IndexOf("Cultivator", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static void TrackSpawnedPickable(Pickable pick)
        {
            if (pick == null) return;

            if (IsPlantedCustomPickable(pick))
            {
                if (s_activePlantedPickables.Count > 1024) PruneNullPickables(s_activePlantedPickables);
                s_activePlantedPickables.Add(pick);
            }
            else if (IsWildGroundDebrisPickable(pick))
            {
                if (s_activeWildDebrisPickables.Count > 2048) PruneNullPickables(s_activeWildDebrisPickables);
                s_activeWildDebrisPickables.Add(pick);
            }
        }

        private static void PruneNullPickables(List<Pickable> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] == null)
                {
                    list.RemoveAt(i);
                }
            }
        }

        public static void UpdateTick()
        {
            if (!HomesteadModule.IsFarmingActive) return;
            if (HomesteadConfig.AllowUprootWithHoeAndCultivator == null ||
                !HomesteadConfig.AllowUprootWithHoeAndCultivator.Value)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null || local.IsDead()) return;

            if (Hud.IsPieceSelectionVisible() ||
                InventoryGui.IsVisible() ||
                Menu.IsVisible() ||
                TextInput.IsVisible() ||
                (Console.instance != null && Console.IsVisible()))
            {
                return;
            }

            if (!ZInput.GetButtonDown("Remove") && !ZInput.GetButtonDown("JoyRemove"))
            {
                return;
            }

            if (!IsHoldingHoeOrCultivator(local))
            {
                return;
            }

            Pickable target = null;
            GameObject hover = local.GetHoverObject();
            if (hover != null)
            {
                // If hovering a non-Pickable Hammer/Cultivator Piece (e.g. a decorative shrub), let vanilla Cultivator handle removing it!
                Piece hoveredPiece = hover.GetComponentInParent<Piece>();
                Pickable hoveredPick = hover.GetComponentInParent<Pickable>();
                if (hoveredPick != null && IsUprootableWithTool(hoveredPick))
                {
                    target = hoveredPick;
                }
                else if (hoveredPiece != null)
                {
                    return;
                }
            }

            // Fallback: if the player just picked up an annoying branch/stone/flint with [E] so its mesh/collider hid,
            // middle-clicking that exact ground spot within 0.85m still finds and permanently destroys the hidden spawner!
            if (target == null && GameCamera.instance != null)
            {
                RaycastHit hit;
                Transform cam = GameCamera.instance.transform;
                if (Physics.Raycast(cam.position, cam.forward, out hit, 8.0f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (Vector3.Distance(local.transform.position, hit.point) <= 6.0f)
                    {
                        target = FindClosestWildDebrisAt(hit.point, 0.85f);
                    }
                }
            }

            if (target == null) return;

            if (!PrivateArea.CheckAccess(target.transform.position, 0f, true, false))
            {
                return;
            }

            DestroyPickableSpawnerPermanently(target, true);

            if (Localization.instance != null)
            {
                local.Message(MessageHud.MessageType.TopLeft, Localization.instance.Localize("$potf_msg_uprooted"), 0, null);
            }
        }

        private static Pickable FindClosestWildDebrisAt(Vector3 worldPoint, float maxRadius)
        {
            Pickable best = null;
            float bestSq = maxRadius * maxRadius;

            for (int i = s_activeWildDebrisPickables.Count - 1; i >= 0; i--)
            {
                Pickable p = s_activeWildDebrisPickables[i];
                if (p == null)
                {
                    s_activeWildDebrisPickables.RemoveAt(i);
                    continue;
                }

                float sq = (p.transform.position - worldPoint).sqrMagnitude;
                if (sq <= bestSq && IsUprootableWithTool(p))
                {
                    bestSq = sq;
                    best = p;
                }
            }
            return best;
        }

        public static void PurgeWildDebrisInRadius(Vector3 center, float radius)
        {
            float rSq = radius * radius;
            for (int i = s_activeWildDebrisPickables.Count - 1; i >= 0; i--)
            {
                Pickable p = s_activeWildDebrisPickables[i];
                if (p == null)
                {
                    s_activeWildDebrisPickables.RemoveAt(i);
                    continue;
                }

                Vector3 pos = p.transform.position;
                float dx = pos.x - center.x;
                float dz = pos.z - center.z;
                if (dx * dx + dz * dz > rSq || Mathf.Abs(pos.y - center.y) > 3.2f)
                {
                    continue;
                }

                if (!IsUprootableWithTool(p)) continue;
                if (!PrivateArea.CheckAccess(pos, 0f, false, false)) continue;

                DestroyPickableSpawnerPermanently(p, false);
                s_activeWildDebrisPickables.RemoveAt(i);
            }
        }

        private static void DestroyPickableSpawnerPermanently(Pickable pick, bool playEffects)
        {
            if (pick == null || pick.gameObject == null) return;

            Vector3 pos = pick.transform.position;
            Quaternion rot = pick.transform.rotation;

            // If a wild pickable was currently unpicked, drop its item so the player doesn't lose the branch/berry!
            // (Custom planted flora has recover=false to prevent harvest+uproot duping.)
            if (!pick.GetPicked() && !IsPlantedCustomPickable(pick) && pick.m_itemPrefab != null && pick.m_amount > 0)
            {
                int count = Mathf.Clamp(pick.m_amount, 1, 10);
                for (int i = 0; i < count; i++)
                {
                    Vector3 dropPos = pos + Vector3.up * (0.25f + i * 0.1f);
                    UnityEngine.Object.Instantiate(pick.m_itemPrefab, dropPos, Quaternion.identity);
                }
            }

            if (playEffects)
            {
                if (pick.m_pickEffector != null && pick.m_pickEffector.HasEffects())
                {
                    pick.m_pickEffector.Create(pos, rot, null, 1f, -1);
                }
                else if (s_cachedPlantPlaceEffect != null && s_cachedPlantPlaceEffect.HasEffects())
                {
                    s_cachedPlantPlaceEffect.Create(pos, rot, null, 1f, -1);
                }
            }

            ZNetView znv = pick.GetComponent<ZNetView>();
            if (znv != null && znv.IsValid() && ZNetScene.instance != null)
            {
                if (!znv.IsOwner())
                {
                    znv.ClaimOwnership();
                }
                ZNetScene.instance.Destroy(pick.gameObject);
            }
            else
            {
                UnityEngine.Object.Destroy(pick.gameObject);
            }
        }
    }

    // ========================================================================
    // HARMONY PATCHES: Plant (30m Growth, Any Biome, Hover %)
    // ========================================================================
    [HarmonyPatch(typeof(Plant), "GetGrowTime", new Type[0])]
    public static class Patch_Plant_GetGrowTime_Homestead
    {
        public static void Postfix(ref float __result)
        {
            if (!HomesteadModule.IsFarmingActive) return;
            __result = HomesteadFarmingSystem.GetConfiguredPlantGrowSeconds();
        }
    }

    [HarmonyPatch(typeof(Plant), "Awake", new Type[0])]
    public static class Patch_Plant_Awake_Homestead
    {
        public static void Postfix(Plant __instance)
        {
            HomesteadFarmingSystem.ApplyRulesToPlantInstance(__instance);
        }
    }

    [HarmonyPatch(typeof(Plant), "UpdateHealth", new Type[] { typeof(double) })]
    public static class Patch_Plant_UpdateHealth_Homestead
    {
        public static void Prefix(Plant __instance)
        {
            HomesteadFarmingSystem.ApplyRulesToPlantInstance(__instance);
        }
    }

    [HarmonyPatch(typeof(Plant), "HaveRoof", new Type[0])]
    public static class Patch_Plant_HaveRoof_Homestead
    {
        public static void Postfix(ref bool __result)
        {
            if (!HomesteadModule.IsFarmingActive) return;
            if (HomesteadConfig.RequireCultivatedGroundForCrops != null &&
                !HomesteadConfig.RequireCultivatedGroundForCrops.Value)
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(Plant), "HaveGrowSpace", new Type[0])]
    public static class Patch_Plant_HaveGrowSpace_Homestead
    {
        public static void Postfix(ref bool __result)
        {
            if (!HomesteadModule.IsFarmingActive) return;
            if (HomesteadConfig.RequireCultivatedGroundForCrops != null &&
                !HomesteadConfig.RequireCultivatedGroundForCrops.Value)
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(Plant), "GetHoverText", new Type[0])]
    public static class Patch_Plant_GetHoverText_Homestead
    {
        public static void Postfix(Plant __instance, ref string __result)
        {
            if (!HomesteadModule.IsFarmingActive || __instance == null) return;
            if (HomesteadConfig.ShowGrowthTimerOnHover == null || !HomesteadConfig.ShowGrowthTimerOnHover.Value) return;
            if (string.IsNullOrEmpty(__result) || ZNet.instance == null) return;

            ZNetView nv = __instance.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid() || nv.GetZDO() == null) return;

            long plantTicks = nv.GetZDO().GetLong(ZDOVars.s_plantTime, 0L);
            if (plantTicks <= 0L) return;

            double elapsedSec = (ZNet.instance.GetTime() - new DateTime(plantTicks)).TotalSeconds;
            float totalSec = Mathf.Max(1f, HomesteadFarmingSystem.GetConfiguredPlantGrowSeconds());
            int pct = Mathf.Clamp(Mathf.FloorToInt((float)(elapsedSec / totalSec * 100.0)), 0, 100);
            double remSec = Math.Max(0.0, totalSec - elapsedSec);

            string line;
            if (remSec <= 0.5)
            {
                string readyText = Localization.instance != null
                    ? Localization.instance.Localize("$potf_hover_ready")
                    : "Ready (100%)";
                line = "<color=#7CFC98>" + readyText + "</color>";
            }
            else
            {
                string fmt = Localization.instance != null
                    ? Localization.instance.Localize("$potf_hover_growth")
                    : "Growth: {0}% ({1})";
                line = "<color=#88F0B8>" + string.Format(fmt, pct, HomesteadFarmingSystem.FormatRemainingSeconds(remSec)) + "</color>";
            }

            __result = __result + "\n" + line;
        }
    }

    // ========================================================================
    // HARMONY PATCHES: Pickable (30m Planted Cycle, Sprout Marker, Hover %, MMB Hint)
    // ========================================================================
    [HarmonyPatch(typeof(Pickable), "Awake", new Type[0])]
    public static class Patch_Pickable_Awake_Homestead
    {
        public static void Postfix(Pickable __instance)
        {
            if (__instance == null) return;
            HomesteadFarmingSystem.TrackSpawnedPickable(__instance);

            if (!HomesteadModule.IsFarmingActive) return;
            if (!HomesteadFarmingSystem.IsPlantedCustomPickable(__instance)) return;

            __instance.m_respawnTimeMinutes = HomesteadFarmingSystem.GetConfiguredPickableRespawnMinutes();

            ZNetView nv = __instance.GetComponent<ZNetView>();
            if (nv != null && nv.IsValid() && nv.GetZDO() != null)
            {
                ZDO zdo = nv.GetZDO();
                // Freshly planted by Cultivator: start picked so it matures over the configured 30 minutes
                if (nv.IsOwner() && !zdo.GetBool("potf_init_planted", false))
                {
                    zdo.Set("potf_init_planted", true);
                    __instance.SetPicked(true);
                }
            }

            Transform sprout = __instance.transform.Find("PotF_GrowingSprout");
            if (sprout != null)
            {
                sprout.gameObject.SetActive(__instance.GetPicked());
            }
        }
    }

    [HarmonyPatch(typeof(Pickable), "SetPicked", new Type[] { typeof(bool) })]
    public static class Patch_Pickable_SetPicked_Homestead
    {
        public static void Postfix(Pickable __instance, bool picked)
        {
            if (__instance == null) return;
            Transform sprout = __instance.transform.Find("PotF_GrowingSprout");
            if (sprout != null)
            {
                sprout.gameObject.SetActive(picked);
            }
        }
    }

    [HarmonyPatch(typeof(Pickable), "GetHoverText", new Type[0])]
    public static class Patch_Pickable_GetHoverText_Homestead
    {
        public static void Postfix(Pickable __instance, ref string __result)
        {
            if (!HomesteadModule.IsFarmingActive || __instance == null) return;

            bool isPlanted = HomesteadFarmingSystem.IsPlantedCustomPickable(__instance);
            bool showTimer = HomesteadConfig.ShowGrowthTimerOnHover != null && HomesteadConfig.ShowGrowthTimerOnHover.Value;
            bool showUproot = HomesteadConfig.AllowUprootWithHoeAndCultivator != null &&
                              HomesteadConfig.AllowUprootWithHoeAndCultivator.Value &&
                              HomesteadFarmingSystem.IsHoldingHoeOrCultivator(Player.m_localPlayer) &&
                              HomesteadFarmingSystem.IsUprootableWithTool(__instance);

            if (!showTimer && !showUproot) return;

            bool picked = __instance.GetPicked();

            // Vanilla Pickable.GetHoverText returns "" when m_picked == true!
            if (picked)
            {
                bool shouldShowWhenPicked = (showTimer && __instance.m_respawnTimeMinutes > 0f && (isPlanted || showUproot)) || showUproot;
                if (!shouldShowWhenPicked) return;

                string title = string.Empty;
                Piece p = __instance.GetComponent<Piece>();
                if (p != null && !string.IsNullOrEmpty(p.m_name))
                {
                    title = Localization.instance != null ? Localization.instance.Localize(p.m_name) : p.m_name;
                }
                else
                {
                    title = __instance.GetHoverName();
                }

                string built = title;

                ZNetView pickNv = __instance.GetComponent<ZNetView>();
                if (showTimer && __instance.m_respawnTimeMinutes > 0f && ZNet.instance != null &&
                    pickNv != null && pickNv.IsValid() && pickNv.GetZDO() != null)
                {
                    long pickedTicks = pickNv.GetZDO().GetLong(ZDOVars.s_pickedTime, 0L);
                    if (pickedTicks > 0L)
                    {
                        double totalSec = __instance.m_respawnTimeMinutes * 60.0;
                        double elapsedSec = (ZNet.instance.GetTime() - new DateTime(pickedTicks)).TotalSeconds;
                        int pct = Mathf.Clamp(Mathf.FloorToInt((float)(elapsedSec / Math.Max(1.0, totalSec) * 100.0)), 0, 99);
                        double remSec = Math.Max(1.0, totalSec - elapsedSec);

                        string fmt = Localization.instance != null
                            ? Localization.instance.Localize("$potf_hover_ripening")
                            : "Ripening: {0}% ({1})";
                        built += "\n<color=#88F0B8>" + string.Format(fmt, pct, HomesteadFarmingSystem.FormatRemainingSeconds(remSec)) + "</color>";
                    }
                }

                if (showUproot && Localization.instance != null)
                {
                    built += "\n" + Localization.instance.Localize("$potf_hover_uproot_hint");
                }

                __result = built;
                return;
            }

            // Unpicked (ready to harvest)
            if (string.IsNullOrEmpty(__result)) return;

            if (isPlanted && showTimer && Localization.instance != null)
            {
                __result += "\n<color=#7CFC98>" + Localization.instance.Localize("$potf_hover_ready") + "</color>";
            }

            if (showUproot && Localization.instance != null)
            {
                __result += "\n" + Localization.instance.Localize("$potf_hover_uproot_hint");
            }
        }
    }

    // ========================================================================
    // HARMONY PATCH: TerrainOp (Auto-Purge Respawning Branches, Stones, Flint)
    // ========================================================================
    [HarmonyPatch(typeof(TerrainOp), "OnPlaced", new Type[0])]
    public static class Patch_TerrainOp_OnPlaced_HomesteadPurgeDebris
    {
        public static void Postfix(TerrainOp __instance)
        {
            if (!HomesteadModule.IsFarmingActive || __instance == null || __instance.m_settings == null) return;
            if (HomesteadConfig.AutoClearDebrisOnHoeAndCultivate == null ||
                !HomesteadConfig.AutoClearDebrisOnHoeAndCultivate.Value)
            {
                return;
            }

            TerrainOp.Settings s = __instance.m_settings;

            // Do not purge wild branches when using Cultivator's "Grass" (PaintType.Reset) tool!
            bool isGrassRestoreOnly = s.m_paintCleared &&
                                      s.m_paintType == TerrainModifier.PaintType.Reset &&
                                      !s.m_level &&
                                      !s.m_raise &&
                                      !s.m_smooth;
            if (isGrassRestoreOnly) return;

            bool modifiesGround = s.m_level || s.m_raise || s.m_smooth || s.m_paintCleared;
            if (!modifiesGround) return;

            float radius = Mathf.Max(1.8f, __instance.GetRadius() + 0.55f);
            HomesteadFarmingSystem.PurgeWildDebrisInRadius(__instance.transform.position, radius);
        }
    }
}
