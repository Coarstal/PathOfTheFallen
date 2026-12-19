using System;
using BepInEx.Configuration;
using Jotunn.Utils;

namespace FinalMod.Homestead
{
    public static class HomesteadConfig
    {
        public const string SectionFarming = "08. Homestead & Farming";
        public const string SectionBuilding = "09. Building Freedom";
        public const string SectionWisplight = "10. Enhanced Wisplight";

        // 08. Homestead & Farming
        public static ConfigEntry<float> CropAndSaplingGrowMinutes;
        public static ConfigEntry<float> PlantedPickableRespawnMinutes;
        public static ConfigEntry<bool> GrowCropsInAnyBiome;
        public static ConfigEntry<bool> RequireCultivatedGroundForCrops;
        public static ConfigEntry<bool> EnableCultivatorFloraRecipes;
        public static ConfigEntry<bool> EnableDecorativeFlora;
        public static ConfigEntry<bool> ShowGrowthTimerOnHover;
        public static ConfigEntry<bool> AllowUprootWithHoeAndCultivator;
        public static ConfigEntry<bool> AutoClearDebrisOnHoeAndCultivate;

        // 09. Building Freedom
        public static ConfigEntry<bool> AllowBuildInDungeons;
        public static ConfigEntry<bool> BlockBuildInActiveCursedDungeons;
        public static ConfigEntry<bool> AllowBuildInProtectedLocations;

        // 10. Enhanced Wisplight
        public static ConfigEntry<float> WisplightRadiusMultiplier;

        private static bool s_bound;

        public static void Bind(ConfigFile config)
        {
            if (config == null || s_bound) return;

            // --- 08. Homestead & Farming ---
            CropAndSaplingGrowMinutes = config.Bind(
                SectionFarming,
                "CropAndSaplingGrowMinutes",
                30.0f,
                new ConfigDescription(
                    "Время полного роста всех посевов и саженцев деревьев в минутах (по умолчанию 30 мин., синхронно без случайного разброса).",
                    new AcceptableValueRange<float>(1.0f, 360.0f),
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 90 }));

            PlantedPickableRespawnMinutes = config.Bind(
                SectionFarming,
                "PlantedPickableRespawnMinutes",
                30.0f,
                new ConfigDescription(
                    "Время созревания и повторного плодоношения посаженных ягодных кустов, грибов и диких трав в минутах (по умолчанию 30 мин.).",
                    new AcceptableValueRange<float>(1.0f, 360.0f),
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 89 }));

            GrowCropsInAnyBiome = config.Bind(
                SectionFarming,
                "GrowCropsInAnyBiome",
                true,
                new ConfigDescription(
                    "Позволить всем культурам и деревьям (ячмень, лён, йотунские буфы, магические шапки, пепельная лоза и др.) расти в любом биоме.",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 88 }));

            RequireCultivatedGroundForCrops = config.Bind(
                SectionFarming,
                "RequireCultivatedGroundForCrops",
                true,
                new ConfigDescription(
                    "Требовать вспаханную землю и открытое небо для обычных грядок (если выключить — культуры можно сажать на любой поверхности и под крышей).",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 87 }));

            EnableCultivatorFloraRecipes = config.Bind(
                SectionFarming,
                "EnableCultivatorFloraRecipes",
                true,
                new ConfigDescription(
                    "Добавить в Культиватор посадку ягодных кустов, грибов, чертополоха, одуванчиков и саженцев редких деревьев.",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 86 }));

            EnableDecorativeFlora = config.Bind(
                SectionFarming,
                "EnableDecorativeFlora",
                true,
                new ConfigDescription(
                    "Добавить в Культиватор декоративные кустарники, папоротники, малые деревья и настенный плющ.",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 85 }));

            ShowGrowthTimerOnHover = config.Bind(
                SectionFarming,
                "ShowGrowthTimerOnHover",
                true,
                new ConfigDescription(
                    "Показывать процент роста и оставшееся время до созревания при наведении на грядки, саженцы, ягодные кусты и грибы.",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = false, Order = 84 }));

            AllowUprootWithHoeAndCultivator = config.Bind(
                SectionFarming,
                "AllowUprootWithHoeAndCultivator",
                true,
                new ConfigDescription(
                    "Позволить навсегда удалять спавнеры веток, камней, кремня, а также кусты и грибы нажатием СКМ с Мотыгой или Культиватором в руках.",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 83 }));

            AutoClearDebrisOnHoeAndCultivate = config.Bind(
                SectionFarming,
                "AutoClearDebrisOnHoeAndCultivate",
                true,
                new ConfigDescription(
                    "Автоматически навсегда удалять спавнеры веток, мелких камней и кремня (включая уже собранные скрытые) при выравнивании, мощении дорожек Мотыгой или вспашке Культиватором.",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 82 }));

            // --- 09. Building Freedom ---
            AllowBuildInDungeons = config.Bind(
                SectionBuilding,
                "AllowBuildInDungeons",
                true,
                new ConfigDescription(
                    "Разрешить строительство внутри обычных и уже очищенных подземелий.",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 70 }));

            BlockBuildInActiveCursedDungeons = config.Bind(
                SectionBuilding,
                "BlockBuildInActiveCursedDungeons",
                true,
                new ConfigDescription(
                    "Блокировать строительство внутри активных запечатанных Проклятых подземелий, пока жив Страж Проклятия.",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 69 }));

            AllowBuildInProtectedLocations = config.Bind(
                SectionBuilding,
                "AllowBuildInProtectedLocations",
                true,
                new ConfigDescription(
                    "Разрешить строительство возле Камней Жертвоприношений, лагерей торговцев (Хальдор, Хильдир, Болотная ведьма) и во дворе под куполом Казино (внутри самого здания Казино стройка остаётся запрещённой).",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 68 }));

            // --- 10. Enhanced Wisplight ---
            WisplightRadiusMultiplier = config.Bind(
                SectionWisplight,
                "WisplightRadiusMultiplier",
                2.0f,
                new ConfigDescription(
                    "Множитель радиуса рассеивания тумана для Светлячка, меча Туманника и Факелов светлячка (2.0 = в 2 раза шире; обновляется сразу на лету).",
                    new AcceptableValueRange<float>(0.5f, 6.0f),
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 50 }));

            // Live runtime refresh hooks
            WisplightRadiusMultiplier.SettingChanged += OnWisplightSettingChanged;
            AllowBuildInDungeons.SettingChanged += OnBuildingSettingChanged;
            GrowCropsInAnyBiome.SettingChanged += OnFarmingSettingChanged;
            RequireCultivatedGroundForCrops.SettingChanged += OnFarmingSettingChanged;
            PlantedPickableRespawnMinutes.SettingChanged += OnPickableRespawnSettingChanged;
            EnableCultivatorFloraRecipes.SettingChanged += OnFarmingSettingChanged;
            EnableDecorativeFlora.SettingChanged += OnFarmingSettingChanged;

            s_bound = true;
        }

        private static void OnWisplightSettingChanged(object sender, EventArgs e)
        {
            EnhancedWisplightSystem.RefreshAllActiveDemisters();
        }

        private static void OnBuildingSettingChanged(object sender, EventArgs e)
        {
            BuildingFreedomSystem.ApplyPieceDungeonRules();
        }

        private static void OnFarmingSettingChanged(object sender, EventArgs e)
        {
            HomesteadFarmingSystem.ApplyCultivatorAndPlantRules();
        }

        private static void OnPickableRespawnSettingChanged(object sender, EventArgs e)
        {
            HomesteadFarmingSystem.RefreshActivePlantedPickables();
        }
    }
}
