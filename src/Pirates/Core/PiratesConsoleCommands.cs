using System;
using UnityEngine;

namespace FinalMod.Pirates
{
    public static class PiratesConsoleCommands
    {
        private static bool s_registered;

        public static void Register()
        {
            if (s_registered) return;

            new Terminal.ConsoleCommand(
                "pirates_status",
                "Show Zaken's Ship status, tier, coordinates, and respawn timer.",
                delegate(Terminal.ConsoleEventArgs args)
                {
                    if (args.Context != null)
                    {
                        args.Context.AddString(NaglfarWorldDirector.GetStatusString());
                    }
                },
                false, false, false, false, false, false, null, false, false, false);

            new Terminal.ConsoleCommand(
                "pirates_spawn_near",
                "Spawn Zaken's Ship in deep water near the player. Usage: pirates_spawn_near [tier 1-5]",
                delegate(Terminal.ConsoleEventArgs args)
                {
                    if (ZNet.instance == null || !ZNet.instance.IsServer())
                    {
                        args.Context.AddString("Must be host/server to run pirates_spawn_near.");
                        return;
                    }
                    Player p = Player.m_localPlayer;
                    if (p == null)
                    {
                        args.Context.AddString("No local player found.");
                        return;
                    }
                    int tierOverride = 0;
                    if (args.Length >= 2)
                    {
                        int parsed;
                        if (int.TryParse(args[1], out parsed))
                        {
                            tierOverride = Mathf.Clamp(parsed, 1, 5);
                        }
                    }
                    string msg = NaglfarWorldDirector.AdminSpawnNear(p.transform.position, tierOverride);
                    args.Context.AddString(msg);
                },
                true, false, false, false, false, false, null, false, false, true);

            new Terminal.ConsoleCommand(
                "pirates_respawn_now",
                "Skip the 2-hour respawn cooldown and spawn Zaken's Ship on the ocean route immediately.",
                delegate(Terminal.ConsoleEventArgs args)
                {
                    if (ZNet.instance == null || !ZNet.instance.IsServer())
                    {
                        args.Context.AddString("Must be host/server to run pirates_respawn_now.");
                        return;
                    }
                    args.Context.AddString(NaglfarWorldDirector.AdminRespawnNow());
                },
                true, false, false, false, false, false, null, false, false, true);

            new Terminal.ConsoleCommand(
                "pirates_set_tier",
                "Force Zaken's Ship tier (1-5), or 0 for automatic world-boss progression scaling.",
                delegate(Terminal.ConsoleEventArgs args)
                {
                    if (ZNet.instance == null || !ZNet.instance.IsServer())
                    {
                        args.Context.AddString("Must be host/server to run pirates_set_tier.");
                        return;
                    }
                    if (args.Length < 2)
                    {
                        args.Context.AddString("Usage: pirates_set_tier <0-5>");
                        return;
                    }
                    int parsed;
                    if (!int.TryParse(args[1], out parsed))
                    {
                        args.Context.AddString("Invalid tier number.");
                        return;
                    }
                    parsed = Mathf.Clamp(parsed, 0, 5);
                    args.Context.AddString(NaglfarWorldDirector.AdminSetTierOverride(parsed));
                },
                true, false, false, false, false, false, null, false, false, true);

            new Terminal.ConsoleCommand(
                "pirates_despawn",
                "Despawn active Zaken's Ship and start the respawn countdown.",
                delegate(Terminal.ConsoleEventArgs args)
                {
                    if (ZNet.instance == null || !ZNet.instance.IsServer())
                    {
                        args.Context.AddString("Must be host/server to run pirates_despawn.");
                        return;
                    }
                    args.Context.AddString(NaglfarWorldDirector.AdminDespawn());
                },
                true, false, false, false, false, false, null, false, false, true);

            new Terminal.ConsoleCommand(
                "pirates_earrings",
                "Spawn Zaken's Earring and Immortal Zaken's Earring in front of the player.",
                delegate(Terminal.ConsoleEventArgs args)
                {
                    Player p = Player.m_localPlayer;
                    args.Context.AddString(ZakenEarringItems.SpawnTestPairNearPlayer(p));
                },
                true, false, false, false, false, false, null, false, false, false);

            new Terminal.ConsoleCommand(
                "pirates_chart",
                "Give or drop Cursed Compass of Zaken. Usage: pirates_chart [drop|reset]",
                delegate(Terminal.ConsoleEventArgs args)
                {
                    Player p = Player.m_localPlayer;
                    if (p == null)
                    {
                        args.Context.AddString("No local player found.");
                        return;
                    }
                    if (args.Length >= 2 && string.Equals(args[1], "reset", StringComparison.OrdinalIgnoreCase))
                    {
                        ZakenSeaChartSystem.SetLearnedSeaChart(p, false);
                        args.Context.AddString("Reset attuned Cursed Compass status.");
                        return;
                    }
                    if (args.Length >= 2 && string.Equals(args[1], "drop", StringComparison.OrdinalIgnoreCase))
                    {
                        args.Context.AddString(ZakenSeaChartSystem.SpawnCompassOnGroundNearPlayer(p));
                        return;
                    }
                    if (ZakenSeaChartSystem.GiveSeaChartToPlayer(p, true))
                    {
                        args.Context.AddString("Gave Cursed Compass of Zaken (PotF_ZakenSeaChart).");
                    }
                    else
                    {
                        args.Context.AddString("Cursed Compass prefab not ready.");
                    }
                },
                true, false, false, false, false, false, null, false, false, false);

            new Terminal.ConsoleCommand(
                "pirates_compass",
                "Give or drop 3D Cursed Compass of Zaken. Usage: pirates_compass [drop|reset]",
                delegate(Terminal.ConsoleEventArgs args)
                {
                    Player p = Player.m_localPlayer;
                    if (p == null)
                    {
                        args.Context.AddString("No local player found.");
                        return;
                    }
                    if (args.Length >= 2 && string.Equals(args[1], "reset", StringComparison.OrdinalIgnoreCase))
                    {
                        ZakenSeaChartSystem.SetLearnedSeaChart(p, false);
                        args.Context.AddString("Reset attuned Cursed Compass status.");
                        return;
                    }
                    if (args.Length >= 2 && string.Equals(args[1], "drop", StringComparison.OrdinalIgnoreCase))
                    {
                        args.Context.AddString(ZakenSeaChartSystem.SpawnCompassOnGroundNearPlayer(p));
                        return;
                    }
                    if (ZakenSeaChartSystem.GiveSeaChartToPlayer(p, true))
                    {
                        args.Context.AddString("Gave Cursed Compass of Zaken (PotF_ZakenSeaChart).");
                    }
                    else
                    {
                        args.Context.AddString("Cursed Compass prefab not ready.");
                    }
                },
                true, false, false, false, false, false, null, false, false, false);

            s_registered = true;
        }
    }
}
