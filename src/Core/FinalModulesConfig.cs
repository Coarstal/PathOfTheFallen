using BepInEx.Configuration;
using Jotunn.Utils;

namespace FinalMod
{
    public static class FinalModulesConfig
    {
        public const string SectionName = "00. Modules";

        public static ConfigEntry<bool> EnableRPClasses;
        public static ConfigEntry<bool> EnableWeaponAttributes;
        public static ConfigEntry<bool> EnableWeaponPack;
        public static ConfigEntry<bool> EnableEitrArmor;
        public static ConfigEntry<bool> EnableEnemyOverhaul;
        public static ConfigEntry<bool> EnableNoVegvisir;
        public static ConfigEntry<bool> EnableDvergrCasino;
        public static ConfigEntry<bool> EnableHomesteadFarming;
        public static ConfigEntry<bool> EnableFreeBuilding;
        public static ConfigEntry<bool> EnableEnhancedWisplight;
        public static ConfigEntry<bool> EnableExtendedInventory;
        public static ConfigEntry<bool> EnableWorkshopChestCrafting;
        public static ConfigEntry<bool> EnableFastStartup;
        public static ConfigEntry<bool> EnableZakenShip;

        public static void Bind(ConfigFile config)
        {
            ConfigurationManagerAttributes adminAttr = new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 100 };

            EnableRPClasses = config.Bind(
                SectionName,
                "EnableRPClasses",
                true,
                new ConfigDescription("Включить модуль ролевой системы классов (RP Classes: 6 классов, пассивки, Свиток Перерождения у Хильдир).", null, adminAttr));

            EnableWeaponAttributes = config.Bind(
                SectionName,
                "EnableWeaponAttributes",
                true,
                new ConfigDescription("Включить модуль зачарования оружия душами боссов (WeaponAttributes: Стол Зачарования, 4 улучшения станции и 5 тиров чар).", null, adminAttr));

            EnableWeaponPack = config.Bind(
                SectionName,
                "EnableWeaponPack",
                true,
                new ConfigDescription("Включить модуль нового снаряжения и кулинарии (WeaponPack: 2 вида парных топоров, 5 магических посохов включая Посох Очищения и 6 блюд на Эйтр).", null, adminAttr));

            EnableEitrArmor = config.Bind(
                SectionName,
                "EnableEitrArmor",
                true,
                new ConfigDescription("Включить модуль ранней и средней магической брони на Эйтр (EitrArmor: сеты Чёрного Леса и Гор).", null, adminAttr));

            EnableEnemyOverhaul = config.Bind(
                SectionName,
                "EnableEnemyOverhaul",
                true,
                new ConfigDescription("Включить модуль усиления врагов и данжей (EnemyOverhaul: Именные Чемпионы Охоты, 6 Боевых Травм и Проклятые Запечатанные Подземелья).", null, adminAttr));

            EnableNoVegvisir = config.Bind(
                SectionName,
                "EnableNoVegvisir",
                true,
                new ConfigDescription("Включить модуль удаления рунных камней-вегвизиров боссов в мире и подземельях (NoVegvisir).", null, adminAttr));

            EnableDvergrCasino = config.Bind(
                SectionName,
                "EnableDvergrCasino",
                true,
                new ConfigDescription("Включить модуль Казино двергов в Туманных землях (DvergrCasino: Касса и Банк Вегасира, Крупьир и 5 мультиплеерных 3D-игр, Лавка Священных Идолов Азартора).", null, adminAttr));

            EnableHomesteadFarming = config.Bind(
                SectionName,
                "EnableHomesteadFarming",
                true,
                new ConfigDescription("Включить модуль расширенного земледелия и флоры Культиватора (посадка ягодных кустов, грибов, трав, редких и декоративных деревьев, рост культур по 30 мин. в любом биоме, удаление спавнеров веток/камней навсегда).", null, adminAttr));

            EnableFreeBuilding = config.Bind(
                SectionName,
                "EnableFreeBuilding",
                true,
                new ConfigDescription("Включить модуль свободного строительства в обычных/очищенных подземельях, у защищённых локаций и во внешнем дворе купола Казино (с защитой здания Казино и активных Проклятых подземелий).", null, adminAttr));

            EnableEnhancedWisplight = config.Bind(
                SectionName,
                "EnableEnhancedWisplight",
                true,
                new ConfigDescription("Включить модуль увеличенного радиуса рассеивания тумана для Светлячка, меча Туманника и Факелов светлячка.", null, adminAttr));

            EnableExtendedInventory = config.Bind(
                SectionName,
                "EnableExtendedInventory",
                true,
                new ConfigDescription("Включить модуль панели снаряжения и бижутерии (5 слотов брони + 5 слотов бижутерии L2 в едином окне с Ремеслом, Рунный замок Alt+ЛКМ, Сортировка, Летопись Героя и Иллюзия Валькирии).", null, adminAttr));

            EnableWorkshopChestCrafting = config.Bind(
                SectionName,
                "EnableWorkshopChestCrafting",
                true,
                new ConfigDescription("Включить модуль Склада Мастерской (автоматический крафт, стройка, зачарование душ и загрузка печей/костров/кухни/баллист напрямую из ближайших сундуков + загрузка до максимума по Shift+E).", null, adminAttr));

            EnableFastStartup = config.Bind(
                SectionName,
                "EnableFastStartup",
                true,
                new ConfigDescription("Включить ускоренный запуск Valheim и вход в мир (пропуск ванильной вступительной записи и логотипов при запуске, снятие искусственной 8-секундной задержки спавна и многопоточная предзагрузка 3D-мешей).", null, adminAttr));

            EnableZakenShip = config.Bind(
                SectionName,
                "EnableZakenShip",
                true,
                new ConfigDescription("Включить модуль Корабля Закена в океане (Бессмертный Закен, нежить-экипаж L2, загадка 12 бочек со свечами, абордажные цепи, Сундук Закена и Серьги Закена с закалкой до +12 в Кузнице возможностей).", null, adminAttr));
        }
    }
}
