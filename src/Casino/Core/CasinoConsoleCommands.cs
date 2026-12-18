using System;
using System.Collections.Generic;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace DvergrCasino
{
    public static class CasinoConsoleCommands
    {
        private static bool s_registered;

        public static void Register()
        {
            if (s_registered) return;
            CommandManager.Instance.AddConsoleCommand(new CasinoAdminConsoleCommand());
            s_registered = true;
        }
    }

    public class CasinoAdminConsoleCommand : ConsoleCommand
    {
        public override string Name
        {
            get { return "casino"; }
        }

        public override string Help
        {
            get { return "[buildmode | place <target> | remove | capture [radius] | locate | tp | spawn | chips | restock] - Dvergr Casino commands."; }
        }

        public override bool IsCheat
        {
            get { return true; }
        }

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null)
            {
                Console.instance.Print("[DvergrCasino] No local player in world.");
                return;
            }

            bool isAdmin = (SynchronizationManager.Instance != null && SynchronizationManager.Instance.PlayerIsAdmin) ||
                           (ZNet.instance != null && ZNet.instance.IsServer());
            if (!isAdmin)
            {
                Console.instance.Print("[DvergrCasino] Only server administrators or singleplayer hosts with devcommands can run 'casino'.");
                return;
            }

            if (args == null || args.Length == 0 || string.Equals(args[0], "help", StringComparison.OrdinalIgnoreCase))
            {
                Console.instance.Print("=== Dvergr Casino Commands ===");
                Console.instance.Print("  casino buildmode          - Toggle all 5 Casino Tables & Slot Machine inside your Hammer (Furniture tab)!");
                Console.instance.Print("  casino place <name>       - Place NPC/table at your spot: vegasir | croupir | hazardor | roulette | blackjack | poker | pokervip | dice | slots");
                Console.instance.Print("  casino remove             - Delete nearest placed Casino NPC or Casino Table within 5m");
                Console.instance.Print("  casino capture [radius]   - Scan & save your custom-built house + NPCs + tables (default radius 28m) as the official Casino!");
                Console.instance.Print("  casino locate             - Locate Mistlands Casino & pin it on your map");
                Console.instance.Print("  casino tp                 - Teleport directly to the Mistlands Casino entrance");
                Console.instance.Print("  casino spawn              - Spawn the Casino 18m in front of you");
                Console.instance.Print("  casino chips [amount]     - Grant Casino Chips (default 1000)");
                Console.instance.Print("  casino restock [0..7|all] - Refill Hazardor's 3rd-floor Sacred Idol stock to full (5/5)");
                return;
            }

            string sub = args[0].Trim().ToLowerInvariant();

            if (sub == "buildmode" || sub == "hammer")
            {
                bool on = CasinoBuildingGenerator.ToggleHammerBuilderMode();
                Console.instance.Print("[DvergrCasino] Hammer Builder Mode: " + (on
                    ? "ON — open your Hammer -> Furniture tab to place & rotate all 5 Casino Tables & Slot Machine!"
                    : "OFF — Casino Tables hidden from Hammer."));
                p.Message(MessageHud.MessageType.Center, on ? "Casino Hammer Mode: ON (Furniture tab)" : "Casino Hammer Mode: OFF");
                return;
            }

            if (sub == "place")
            {
                if (args.Length < 2)
                {
                    Console.instance.Print("[DvergrCasino] Usage: casino place <vegasir | croupir | hazardor | roulette | blackjack | poker | pokervip | dice | slots>");
                    return;
                }
                PlaceTargetAtPlayer(p, args[1].Trim().ToLowerInvariant());
                return;
            }

            if (sub == "remove" || sub == "undo")
            {
                RemoveNearestCasinoEntity(p, 5.5f);
                return;
            }

            if (sub == "capture" || sub == "savehouse")
            {
                float rad = 28f;
                if (args.Length >= 2)
                {
                    float.TryParse(args[1], out rad);
                }
                rad = Mathf.Clamp(rad, 8f, 80f);

                string path;
                string summary;
                int count = CasinoBlueprintSystem.CaptureHouseAroundPlayer(p, rad, out path, out summary);
                Console.instance.Print("[DvergrCasino] " + summary);
                if (count > 0)
                {
                    CasinoBuildingGenerator.RefreshLocationContainerFromBlueprint();
                    p.Message(MessageHud.MessageType.Center, "Casino Blueprint Saved! (" + count + " objects)");
                }
                return;
            }

            if (sub == "locate" || sub == "find")
            {
                if (ZoneSystem.instance != null)
                {
                    CasinoBuildingGenerator.EnsureRetroGeneratedInExistingWorld(ZoneSystem.instance);
                }

                Vector3 pos;
                bool placed;
                if (CasinoBuildingGenerator.TryGetCasinoWorldPosition(p.transform.position, out pos, out placed))
                {
                    float dist = Utils.DistanceXZ(p.transform.position, pos);
                    CasinoBuildingGenerator.BroadcastAndLockCasinoPosition(pos);
                    Console.instance.Print(string.Format("[DvergrCasino] Casino located at ({0:F0}, {1:F0}, {2:F0}) — distance: {3:F0}m (placed={4}). Map pin broadcast to all players!",
                        pos.x, pos.y, pos.z, dist, placed));
                }
                else
                {
                    Console.instance.Print("[DvergrCasino] No Mistlands Casino instance found in this world yet (use 'casino spawn' to place one here).");
                }
                return;
            }

            if (sub == "tp" || sub == "teleport")
            {
                if (ZoneSystem.instance != null)
                {
                    CasinoBuildingGenerator.EnsureRetroGeneratedInExistingWorld(ZoneSystem.instance);
                }

                Vector3 pos;
                bool placed;
                if (CasinoBuildingGenerator.TryGetCasinoWorldPosition(p.transform.position, out pos, out placed))
                {
                    CasinoBuildingGenerator.SaveLockedCasinoPosGlobalKey(pos);
                    Vector3 arrival = pos + new Vector3(-0.5f, 1.5f, -14.0f);
                    p.TeleportTo(arrival, Quaternion.LookRotation(Vector3.forward), true);
                    Console.instance.Print(string.Format("[DvergrCasino] Teleported to Mistlands Dvergr Casino entrance ({0:F0}, {1:F0}, {2:F0}).",
                        arrival.x, arrival.y, arrival.z));
                }
                else
                {
                    Console.instance.Print("[DvergrCasino] Could not find Mistlands Casino coordinates in world.");
                }
                return;
            }

            if (sub == "chips" || sub == "chip")
            {
                int amt = 1000;
                if (args.Length >= 2)
                {
                    int.TryParse(args[1], out amt);
                }
                amt = Mathf.Clamp(amt, 1, 99999);
                CasinoChipSystem.GiveChips(p, amt);
                CasinoMusicAndSfx.PlayChipClink();
                Console.instance.Print(string.Format("[DvergrCasino] Granted {0} Dvergr Casino Chips.", amt));
                return;
            }

            if (sub == "restock")
            {
                if (args.Length >= 2 && !string.Equals(args[1], "all", StringComparison.OrdinalIgnoreCase))
                {
                    int tier;
                    if (int.TryParse(args[1], out tier) && tier >= 0 && tier <= 7)
                    {
                        HazardorIdolShopSystem.RestockTierOnServer(tier, true);
                        Console.instance.Print(string.Format("[DvergrCasino] Restocked tier T{0} ({1}) to {2}/{2}.",
                            tier, CasinoLocalization.Loc("$cas_biome_t" + tier), HazardorIdolShopSystem.GetMaxTierStock()));
                        return;
                    }
                }

                for (int t = 0; t < 8; t++)
                {
                    HazardorIdolShopSystem.RestockTierOnServer(t, false);
                }
                HazardorIdolShopSystem.RestockGemPoolOnServer(0, false);
                HazardorIdolShopSystem.RestockGemPoolOnServer(1, false);
                Console.instance.Print(string.Format("[DvergrCasino] Restocked all 8 Idol tiers & both Gemstone realms at Hazardor's Sanctum to full!",
                    HazardorIdolShopSystem.GetMaxTierStock()));
                return;
            }

            if (sub == "spawn")
            {
                SpawnLiveCasinoInFrontOfPlayer(p);
                return;
            }

            Console.instance.Print("[DvergrCasino] Unknown subcommand '" + sub + "'. Type 'casino help'.");
        }

        private static void SpawnLiveCasinoInFrontOfPlayer(Player p)
        {
            Vector3 fwd = p.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 spawnCenter = p.transform.position + fwd * 22f;
            float targetGroundY = spawnCenter.y;
            if (ZoneSystem.instance != null)
            {
                float hCenter;
                if (ZoneSystem.instance.GetGroundHeight(spawnCenter, out hCenter))
                {
                    targetGroundY = hCenter;
                }

                if (!CasinoBlueprintSystem.HasCustomBlueprint())
                {
                    float[] sampleOffsetsX = new float[] { -6f, 0f, 6f };
                    float[] sampleOffsetsZ = new float[] { -9f, -4f, 2f, 6f };
                    for (int ix = 0; ix < sampleOffsetsX.Length; ix++)
                    {
                        for (int iz = 0; iz < sampleOffsetsZ.Length; iz++)
                        {
                            float hSample;
                            Vector3 pt = spawnCenter + new Vector3(sampleOffsetsX[ix], 0f, sampleOffsetsZ[iz]);
                            if (ZoneSystem.instance.GetGroundHeight(pt, out hSample) && hSample > targetGroundY)
                            {
                                targetGroundY = hSample;
                            }
                        }
                    }
                }
            }
            spawnCenter.y = targetGroundY;
            Quaternion rot = Quaternion.identity;

            // Build static architecture + dome AND directly spawn live ZNetScene prefabs without temporary ZNetViews!
            GameObject casinoRoot = new GameObject("Mistlands_DvergrCasino_Spawned");
            casinoRoot.transform.position = spawnCenter;
            casinoRoot.transform.rotation = rot;

            CasinoBuildingGenerator.AssembleThreeStoryDvergrCasino(casinoRoot.transform, true);

            casinoRoot.AddComponent<CasinoSanctuaryDome>();
            CasinoBuildingGenerator.BroadcastAndLockCasinoPosition(spawnCenter);

            Console.instance.Print(string.Format("[DvergrCasino] Spawned 3-Story Dvergr Casino & Golden Barrier at ({0:F0}, {1:F0}, {2:F0})!",
                spawnCenter.x, spawnCenter.y, spawnCenter.z));
        }

        private static void PlaceTargetAtPlayer(Player p, string key)
        {
            string prefabName = null;
            if (key == "vegasir" || key == "owner" || key == "1") prefabName = CasinoNpcController.PrefabVegasir;
            else if (key == "croupir" || key == "croupier" || key == "2") prefabName = CasinoNpcController.PrefabCroupir;
            else if (key == "hazardor" || key == "azartor" || key == "trader" || key == "3") prefabName = CasinoNpcController.PrefabHazardor;
            else if (key == "roulette" || key == "roul") prefabName = CasinoBuildingGenerator.PrefabTableRoulette;
            else if (key == "blackjack" || key == "bj" || key == "21") prefabName = CasinoBuildingGenerator.PrefabTableBlackjack;
            else if (key == "poker" || key == "holdem") prefabName = CasinoBuildingGenerator.PrefabTablePoker;
            else if (key == "pokervip" || key == "vippoker") prefabName = CasinoBuildingGenerator.PrefabTablePokerVIP;
            else if (key == "dice" || key == "cube") prefabName = CasinoBuildingGenerator.PrefabTableDice;
            else if (key == "slots" || key == "slot") prefabName = CasinoBuildingGenerator.PrefabMachineSlots;

            if (string.IsNullOrEmpty(prefabName))
            {
                Console.instance.Print("[DvergrCasino] Unknown target '" + key + "'. Valid: vegasir, croupir, hazardor, roulette, blackjack, poker, dice, slots");
                return;
            }

            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefabName) : null;
            if (prefab == null && PrefabManager.Instance != null) prefab = PrefabManager.Instance.GetPrefab(prefabName);
            if (prefab == null)
            {
                Console.instance.Print("[DvergrCasino] Prefab not found: " + prefabName);
                return;
            }

            Vector3 fwd = p.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();

            // Place right where the player is standing, facing the direction the player is facing!
            Vector3 pos = p.transform.position;
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            UnityEngine.Object.Instantiate(prefab, pos, rot);
            Console.instance.Print(string.Format("[DvergrCasino] Placed '{0}' at ({1:F2}, {2:F2}, {3:F2}).", prefabName, pos.x, pos.y, pos.z));
        }

        private static void RemoveNearestCasinoEntity(Player p, float maxRadius)
        {
            GameObject best = null;
            float bestSq = maxRadius * maxRadius;

            CasinoNpcController[] npcs = UnityEngine.Object.FindObjectsByType<CasinoNpcController>(FindObjectsSortMode.None);
            for (int i = 0; i < npcs.Length; i++)
            {
                if (npcs[i] == null) continue;
                float sq = (npcs[i].transform.position - p.transform.position).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = npcs[i].gameObject;
                }
            }

            CasinoMultiplayerTable[] tables = UnityEngine.Object.FindObjectsByType<CasinoMultiplayerTable>(FindObjectsSortMode.None);
            for (int i = 0; i < tables.Length; i++)
            {
                if (tables[i] == null) continue;
                float sq = (tables[i].transform.position - p.transform.position).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = tables[i].gameObject;
                }
            }

            if (best == null)
            {
                Console.instance.Print("[DvergrCasino] No Casino NPC or Casino Table within " + maxRadius.ToString("F1") + "m.");
                return;
            }

            string removedName = best.name;
            ZNetView znv = best.GetComponent<ZNetView>();
            if (znv != null && znv.IsValid() && ZNetScene.instance != null)
            {
                ZNetScene.instance.Destroy(best);
            }
            else
            {
                UnityEngine.Object.Destroy(best);
            }
            Console.instance.Print("[DvergrCasino] Removed nearest Casino object: " + removedName);
        }
    }
}
