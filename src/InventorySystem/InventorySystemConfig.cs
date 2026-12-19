using BepInEx.Configuration;
using Jotunn.Utils;
using UnityEngine;

namespace FinalMod.InventorySystem
{
    public static class InventorySystemConfig
    {
        public const string SectionInventory = "11. Equipment & Jewelry Panel";
        public const string SectionWorkshop = "12. Workshop Chest Crafting";

        // 11. Equipment & Jewelry Panel
        public static ConfigEntry<KeyboardShortcut> QuickStackHotkey;
        public static ConfigEntry<bool> EnableVanityIllusion;
        public static ConfigEntry<bool> EnableHeroStatsPanel;

        // 12. Workshop Chest Crafting
        public static ConfigEntry<float> ContainerSearchRadius;
        public static ConfigEntry<bool> IncludeCartsAndShips;
        public static ConfigEntry<bool> PullForStationsAndSmelters;
        public static ConfigEntry<bool> ShiftFillMaxOnStations;

        private static bool s_bound;

        public static void Bind(ConfigFile config)
        {
            if (config == null || s_bound) return;

            // --- 11. Equipment & Jewelry Panel ---
            QuickStackHotkey = config.Bind(
                SectionInventory,
                "QuickStackHotkey",
                new KeyboardShortcut(KeyCode.None),
                new ConfigDescription(
                    "Необязательная горячая клавиша для быстрой раскладки добычи по ближайшим сундукам (также доступна кнопкой в панели снаряжения).",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = false, Order = 86 }));

            EnableVanityIllusion = config.Bind(
                SectionInventory,
                "EnableVanityIllusion",
                true,
                new ConfigDescription(
                    "Включить вкладку гардероба «Иллюзия Валькирии» (смена внешнего облика брони и скрытие шлема/плаща без потери характеристик).",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = false, Order = 84 }));

            EnableHeroStatsPanel = config.Bind(
                SectionInventory,
                "EnableHeroStatsPanel",
                true,
                new ConfigDescription(
                    "Включить сводку героя «Летопись Павшего» в панели снаряжения (класс, броня, ОЗ/Выносливость/Эйтр, скорость, нагрузка, чары душ, травмы и банк Казино).",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = false, Order = 83 }));

            // --- 12. Workshop Chest Crafting ---
            ContainerSearchRadius = config.Bind(
                SectionWorkshop,
                "ContainerSearchRadius",
                20.0f,
                new ConfigDescription(
                    "Радиус автоматического использования ресурсов из всех ближайших сундуков базы в метрах (по умолчанию 20 м).",
                    new AcceptableValueRange<float>(5.0f, 60.0f),
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 70 }));

            IncludeCartsAndShips = config.Bind(
                SectionWorkshop,
                "IncludeCartsAndShips",
                true,
                new ConfigDescription(
                    "Также учитывать ресурсы из стоящих рядом тележек и трюмов кораблей.",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 69 }));

            PullForStationsAndSmelters = config.Bind(
                SectionWorkshop,
                "PullForStationsAndSmelters",
                true,
                new ConfigDescription(
                    "Разрешить загрузку плавилен, печей, мельниц, прялок, очистителей эйтра, костров, стоек готовки, бродильных бочек, баллист и генераторов щита прямо из сундуков.",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = true, Order = 68 }));

            ShiftFillMaxOnStations = config.Bind(
                SectionWorkshop,
                "ShiftFillMaxOnStations",
                true,
                new ConfigDescription(
                    "Зажатие Shift + E загружает печь, плавильню, костёр, стойку готовки или баллисту сразу до максимума за одно нажатие.",
                    null,
                    new ConfigurationManagerAttributes { IsAdminOnly = false, Order = 67 }));

            s_bound = true;
        }
    }
}
