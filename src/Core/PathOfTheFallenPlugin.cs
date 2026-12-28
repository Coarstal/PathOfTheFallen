using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Jotunn.Utils;
using CoarstalsRPClasses;
using WeaponAttributesMod;
using NewDualAxesMod;
using CoarstalsEitrArmorMod;
using CoarstalsEnemyOverhaul;
using NoVegvisir;
using DvergrCasino;
using FinalMod.Homestead;
using FinalMod.InventorySystem;
using FinalMod.Pirates;

namespace FinalMod
{
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class PathOfTheFallenPlugin : BaseUnityPlugin
    {
        public const string PluginGUID = "com.valheim.pathofthefallen";
        public const string PluginName = "Valheim - Path of the Fallen";
        public const string PluginVersion = "1.2.4";

        internal static ManualLogSource ModLogger;
        private Harmony m_harmony;

        private void Awake()
        {
            ModLogger = Logger;

            // Seamless config migration from legacy GUID
            try
            {
                string legacyCfg = Path.Combine(BepInEx.Paths.ConfigPath, string.Concat("com.", "coar", "stal.pathofthefallen.cfg"));
                if (!File.Exists(Config.ConfigFilePath) && File.Exists(legacyCfg))
                {
                    File.Copy(legacyCfg, Config.ConfigFilePath, false);
                    Config.Reload();
                }
            }
            catch { }

            // 00. Master Module Toggles
            FinalModulesConfig.Bind(Config);

            // 01..13. Bind all module configurations in unified cfg order
            RPClassesModule.BindConfigs(Config);
            WeaponAttributesPlugin.BindConfigs(Config);
            NewDualAxesPlugin.BindConfigs(Config);
            CoarstalsEitrArmorPlugin.BindConfigs(Config);
            EnemyOverhaulModule.BindConfigs(Config);
            NoVegvisirPlugin.BindConfigs(Config);
            CasinoModule.BindConfigs(Config);
            HomesteadModule.BindConfigs(Config);
            InventorySystemModule.BindConfigs(Config);
            PiratesModule.BindConfigs(Config);

            m_harmony = new Harmony(PluginGUID);

            // Initialize enabled modules and collect namespaces for single-pass Harmony patching
            List<string> enabledNamespaces = new List<string>();

            if (FinalModulesConfig.EnableFastStartup.Value)
            {
                enabledNamespaces.Add("FinalMod.FastStartup");
            }

            if (FinalModulesConfig.EnableRPClasses.Value)
            {
                RPClassesModule.Init(Logger);
                enabledNamespaces.Add("CoarstalsRPClasses");
            }

            if (FinalModulesConfig.EnableWeaponAttributes.Value)
            {
                WeaponAttributesPlugin.Init(Logger);
                enabledNamespaces.Add("WeaponAttributesMod");
            }

            if (FinalModulesConfig.EnableWeaponPack.Value)
            {
                NewDualAxesPlugin.Init(Logger);
                enabledNamespaces.Add("NewDualAxesMod");
            }

            if (FinalModulesConfig.EnableEitrArmor.Value)
            {
                CoarstalsEitrArmorPlugin.Init(Logger);
                enabledNamespaces.Add("CoarstalsEitrArmorMod");
            }

            if (FinalModulesConfig.EnableEnemyOverhaul.Value)
            {
                EnemyOverhaulModule.Init(Logger);
                enabledNamespaces.Add("CoarstalsEnemyOverhaul");
            }

            if (FinalModulesConfig.EnableNoVegvisir.Value)
            {
                NoVegvisirPlugin.Init(Logger);
                enabledNamespaces.Add("NoVegvisir");
            }

            if (FinalModulesConfig.EnableDvergrCasino.Value)
            {
                CasinoModule.Init(Logger);
                enabledNamespaces.Add("DvergrCasino");
            }

            if (FinalModulesConfig.EnableHomesteadFarming.Value ||
                FinalModulesConfig.EnableFreeBuilding.Value ||
                FinalModulesConfig.EnableEnhancedWisplight.Value)
            {
                HomesteadModule.Init(Logger);
                enabledNamespaces.Add("FinalMod.Homestead");
            }

            if (FinalModulesConfig.EnableExtendedInventory.Value ||
                FinalModulesConfig.EnableWorkshopChestCrafting.Value)
            {
                InventorySystemModule.Init(Logger);
                enabledNamespaces.Add("FinalMod.InventorySystem");
            }

            if (FinalModulesConfig.EnableZakenShip.Value)
            {
                PiratesModule.Init(Logger);
                enabledNamespaces.Add("FinalMod.Pirates");
            }

            PatchModuleNamespacesSinglePass(m_harmony, enabledNamespaces);

            Logger.LogInfo(string.Format("{0} v{1} loaded successfully!", PluginName, PluginVersion));
        }

        private void Update()
        {
            if (WeaponAttributesPlugin.IsActive)
            {
                SoulExtractionUI.UpdateTick();
            }
            if (CasinoModule.IsActive)
            {
                CasinoModule.UpdateTick();
            }
            if (HomesteadModule.IsAnySubSystemEnabled)
            {
                HomesteadModule.UpdateTick();
            }
            if (InventorySystemModule.IsAnySubSystemEnabled)
            {
                InventorySystemModule.UpdateTick();
            }
            if (PiratesModule.IsActive)
            {
                PiratesModule.UpdateTick();
            }
        }

        private void OnDestroy()
        {
            RPClassesModule.Shutdown();
            WeaponAttributesPlugin.Shutdown();
            NewDualAxesPlugin.Shutdown();
            CoarstalsEitrArmorPlugin.Shutdown();
            EnemyOverhaulModule.Shutdown();
            CasinoModule.Shutdown();
            HomesteadModule.Shutdown();
            InventorySystemModule.Shutdown();
            PiratesModule.Shutdown();

            if (m_harmony != null)
            {
                m_harmony.UnpatchSelf();
            }
        }

        public static bool HasBeggarCasinoRelicDiscount(Player buyer)
        {
            if (buyer == null) return false;
            if (FinalModulesConfig.EnableRPClasses != null && !FinalModulesConfig.EnableRPClasses.Value) return false;
            return RPClassEvolutionManager.HasBeggarNode(buyer, RPClassEvolutionManager.NodeB2);
        }

        private static void PatchModuleNamespacesSinglePass(Harmony harmony, List<string> targetNamespaces)
        {
            if (harmony == null || targetNamespaces == null || targetNamespaces.Count == 0) return;

            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < targetNamespaces.Count; i++)
            {
                if (!string.IsNullOrEmpty(targetNamespaces[i]))
                {
                    counts[targetNamespaces[i]] = 0;
                }
            }

            Type[] allTypes = AccessTools.GetTypesFromAssembly(typeof(PathOfTheFallenPlugin).Assembly);
            for (int i = 0; i < allTypes.Length; i++)
            {
                Type t = allTypes[i];
                if (t == null || string.IsNullOrEmpty(t.Namespace)) continue;
                int prevCount;
                if (!counts.TryGetValue(t.Namespace, out prevCount)) continue;

                try
                {
                    List<HarmonyMethod> harmonyAttrs = HarmonyMethodExtensions.GetFromType(t);
                    if (harmonyAttrs != null && harmonyAttrs.Count > 0)
                    {
                        new PatchClassProcessor(harmony, t).Patch();
                        counts[t.Namespace] = prevCount + 1;
                    }
                }
                catch (Exception ex)
                {
                    if (ModLogger != null)
                    {
                        ModLogger.LogError(string.Format("[PathOfTheFallen] Failed patching {0}: {1}", t.FullName, ex));
                    }
                }
            }

            if (ModLogger != null)
            {
                int totalPatched = 0;
                foreach (KeyValuePair<string, int> kv in counts)
                {
                    totalPatched += kv.Value;
                }
                ModLogger.LogInfo(string.Format("[PathOfTheFallen] Patched {0} Harmony class(es) across {1} active module(s).", totalPatched, targetNamespaces.Count));
            }
        }
    }
}
