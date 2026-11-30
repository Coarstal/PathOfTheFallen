using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace CoarstalsRPClasses
{
    public enum RPEvolutionNodeKind
    {
        Root = 0,
        Passive = 1,
        Relic = 2,
        RelicUpgrade = 3,
        Ultimate = 4
    }

    public class RPEvolutionNodeDef
    {
        public string Id;
        public int Tier; // 0..4
        public int Column; // 0 = Left (A), 1 = Center (Relic/Root), 2 = Right (B)
        public RPEvolutionNodeKind Kind;
        public string TitleToken;
        public string SubtitleToken;
        public string DescToken;
        public string[] RequiredAny;
        public string ExclusiveWith;
        public string IconKey;
    }

    public static class RPClassEvolutionManager
    {
        public const string CustomDataTreeKeyPrefix = "Coarstal_RPTreeV2_";
        public const string CustomDataBonusPointsKey = "Coarstal_RPEvoBonusPts";
        public const string ZdoActiveUltimateKey = "Coarstal_RPEvoUlt"; // 0 = None, 1 = UltA, 2 = UltB
        public const string ZdoSorcererBonusSkeletonsKey = "Coarstal_RPSorcSkelBonus"; // 0, 1 (B1), or 2 (B1 + UltB)

        // Node IDs
        public const string NodeRoot = "root";
        public const string NodeA1 = "a1";
        public const string NodeA2 = "a2";
        public const string NodeA3 = "a3";
        public const string NodeUltA = "ultA";
        public const string NodeRelic1 = "relic1";
        public const string NodeRelic2 = "relic2";
        public const string NodeB1 = "b1";
        public const string NodeB2 = "b2";
        public const string NodeB3 = "b3";
        public const string NodeUltB = "ultB";

        // Strict 3-branch tree topology from Root (NO cross-wires between side branches and central relic!)
        public static readonly string[][] StandardTreeEdges = new string[][]
        {
            new string[] { NodeRoot, NodeA1 },
            new string[] { NodeA1, NodeA2 },
            new string[] { NodeA2, NodeA3 },
            new string[] { NodeA3, NodeUltA },

            new string[] { NodeRoot, NodeRelic1 },
            new string[] { NodeRelic1, NodeRelic2 },

            new string[] { NodeRoot, NodeB1 },
            new string[] { NodeB1, NodeB2 },
            new string[] { NodeB2, NodeB3 },
            new string[] { NodeB3, NodeUltB }
        };

        private static readonly Dictionary<RPClassType, Dictionary<string, RPEvolutionNodeDef>> s_classNodeMaps =
            new Dictionary<RPClassType, Dictionary<string, RPEvolutionNodeDef>>();
        private static readonly Dictionary<RPClassType, List<RPEvolutionNodeDef>> s_classNodeLists =
            new Dictionary<RPClassType, List<RPEvolutionNodeDef>>();
        private static bool s_defsInitialized;

        // Cached local player unlocked set
        private static Player s_cachedPlayer;
        private static RPClassType s_cachedClass = RPClassType.None;
        private static string s_cachedRawTreeString = null;
        private static readonly HashSet<string> s_cachedUnlocked = new HashSet<string>(StringComparer.Ordinal);

        private static readonly FieldInfo s_rightItemField = typeof(Humanoid).GetField("m_rightItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo s_leftItemField = typeof(Humanoid).GetField("m_leftItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo s_invChangedMethod = typeof(Inventory).GetMethod("Changed", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static void EnsureDefinitions()
        {
            if (s_defsInitialized) return;
            s_defsInitialized = true;

            s_classNodeMaps.Clear();
            s_classNodeLists.Clear();

            // 1. WARRIOR (Full 11-Node Evolution Tree — Root starts LOCKED and unlocks for 1 point!)
            AddClassNode(RPClassType.Warrior, new RPEvolutionNodeDef
            {
                Id = NodeRoot, Tier = 0, Column = 1, Kind = RPEvolutionNodeKind.Root,
                TitleToken = "$rp_war_root_title", SubtitleToken = "$rp_war_root_sub", DescToken = "$rp_war_root_desc",
                RequiredAny = null, ExclusiveWith = null, IconKey = "war_root"
            });
            AddClassNode(RPClassType.Warrior, new RPEvolutionNodeDef
            {
                Id = NodeA1, Tier = 1, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_war_a1_title", SubtitleToken = "$rp_war_a1_sub", DescToken = "$rp_war_a1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "war_a1"
            });
            AddClassNode(RPClassType.Warrior, new RPEvolutionNodeDef
            {
                Id = NodeB1, Tier = 1, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_war_b1_title", SubtitleToken = "$rp_war_b1_sub", DescToken = "$rp_war_b1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "war_b1"
            });
            AddClassNode(RPClassType.Warrior, new RPEvolutionNodeDef
            {
                Id = NodeA2, Tier = 2, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_war_a2_title", SubtitleToken = "$rp_war_a2_sub", DescToken = "$rp_war_a2_desc",
                RequiredAny = new string[] { NodeA1 }, ExclusiveWith = null, IconKey = "war_a2"
            });
            AddClassNode(RPClassType.Warrior, new RPEvolutionNodeDef
            {
                Id = NodeRelic1, Tier = 2, Column = 1, Kind = RPEvolutionNodeKind.Relic,
                TitleToken = "$rp_war_relic1_title", SubtitleToken = "$rp_war_relic1_sub", DescToken = "$rp_war_relic1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "war_relic1"
            });
            AddClassNode(RPClassType.Warrior, new RPEvolutionNodeDef
            {
                Id = NodeB2, Tier = 2, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_war_b2_title", SubtitleToken = "$rp_war_b2_sub", DescToken = "$rp_war_b2_desc",
                RequiredAny = new string[] { NodeB1 }, ExclusiveWith = null, IconKey = "war_b2"
            });
            AddClassNode(RPClassType.Warrior, new RPEvolutionNodeDef
            {
                Id = NodeA3, Tier = 3, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_war_a3_title", SubtitleToken = "$rp_war_a3_sub", DescToken = "$rp_war_a3_desc",
                RequiredAny = new string[] { NodeA2 }, ExclusiveWith = null, IconKey = "war_a3"
            });
            AddClassNode(RPClassType.Warrior, new RPEvolutionNodeDef
            {
                Id = NodeRelic2, Tier = 3, Column = 1, Kind = RPEvolutionNodeKind.RelicUpgrade,
                TitleToken = "$rp_war_relic2_title", SubtitleToken = "$rp_war_relic2_sub", DescToken = "$rp_war_relic2_desc",
                RequiredAny = new string[] { NodeRelic1 }, ExclusiveWith = null, IconKey = "war_relic2"
            });
            AddClassNode(RPClassType.Warrior, new RPEvolutionNodeDef
            {
                Id = NodeB3, Tier = 3, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_war_b3_title", SubtitleToken = "$rp_war_b3_sub", DescToken = "$rp_war_b3_desc",
                RequiredAny = new string[] { NodeB2 }, ExclusiveWith = null, IconKey = "war_b3"
            });
            AddClassNode(RPClassType.Warrior, new RPEvolutionNodeDef
            {
                Id = NodeUltA, Tier = 4, Column = 0, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_war_ulta_title", SubtitleToken = "$rp_war_ulta_sub", DescToken = "$rp_war_ulta_desc",
                RequiredAny = new string[] { NodeA3 }, ExclusiveWith = NodeUltB, IconKey = "war_ulta"
            });
            AddClassNode(RPClassType.Warrior, new RPEvolutionNodeDef
            {
                Id = NodeUltB, Tier = 4, Column = 2, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_war_ultb_title", SubtitleToken = "$rp_war_ultb_sub", DescToken = "$rp_war_ultb_desc",
                RequiredAny = new string[] { NodeB3 }, ExclusiveWith = NodeUltA, IconKey = "war_ultb"
            });

            // 2. KNIGHT (Full 11-Node Evolution Tree — Root starts LOCKED and unlocks for 1 point!)
            AddClassNode(RPClassType.Knight, new RPEvolutionNodeDef
            {
                Id = NodeRoot, Tier = 0, Column = 1, Kind = RPEvolutionNodeKind.Root,
                TitleToken = "$rp_knt_root_title", SubtitleToken = "$rp_knt_root_sub", DescToken = "$rp_knt_root_desc",
                RequiredAny = null, ExclusiveWith = null, IconKey = "knight_root"
            });
            AddClassNode(RPClassType.Knight, new RPEvolutionNodeDef
            {
                Id = NodeA1, Tier = 1, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_knt_a1_title", SubtitleToken = "$rp_knt_a1_sub", DescToken = "$rp_knt_a1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "knight_a1"
            });
            AddClassNode(RPClassType.Knight, new RPEvolutionNodeDef
            {
                Id = NodeB1, Tier = 1, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_knt_b1_title", SubtitleToken = "$rp_knt_b1_sub", DescToken = "$rp_knt_b1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "knight_b1"
            });
            AddClassNode(RPClassType.Knight, new RPEvolutionNodeDef
            {
                Id = NodeA2, Tier = 2, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_knt_a2_title", SubtitleToken = "$rp_knt_a2_sub", DescToken = "$rp_knt_a2_desc",
                RequiredAny = new string[] { NodeA1 }, ExclusiveWith = null, IconKey = "knight_a2"
            });
            AddClassNode(RPClassType.Knight, new RPEvolutionNodeDef
            {
                Id = NodeRelic1, Tier = 2, Column = 1, Kind = RPEvolutionNodeKind.Relic,
                TitleToken = "$rp_knt_relic1_title", SubtitleToken = "$rp_knt_relic1_sub", DescToken = "$rp_knt_relic1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "knight_relic1"
            });
            AddClassNode(RPClassType.Knight, new RPEvolutionNodeDef
            {
                Id = NodeB2, Tier = 2, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_knt_b2_title", SubtitleToken = "$rp_knt_b2_sub", DescToken = "$rp_knt_b2_desc",
                RequiredAny = new string[] { NodeB1 }, ExclusiveWith = null, IconKey = "knight_b2"
            });
            AddClassNode(RPClassType.Knight, new RPEvolutionNodeDef
            {
                Id = NodeA3, Tier = 3, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_knt_a3_title", SubtitleToken = "$rp_knt_a3_sub", DescToken = "$rp_knt_a3_desc",
                RequiredAny = new string[] { NodeA2 }, ExclusiveWith = null, IconKey = "knight_a3"
            });
            AddClassNode(RPClassType.Knight, new RPEvolutionNodeDef
            {
                Id = NodeRelic2, Tier = 3, Column = 1, Kind = RPEvolutionNodeKind.RelicUpgrade,
                TitleToken = "$rp_knt_relic2_title", SubtitleToken = "$rp_knt_relic2_sub", DescToken = "$rp_knt_relic2_desc",
                RequiredAny = new string[] { NodeRelic1 }, ExclusiveWith = null, IconKey = "knight_relic2"
            });
            AddClassNode(RPClassType.Knight, new RPEvolutionNodeDef
            {
                Id = NodeB3, Tier = 3, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_knt_b3_title", SubtitleToken = "$rp_knt_b3_sub", DescToken = "$rp_knt_b3_desc",
                RequiredAny = new string[] { NodeB2 }, ExclusiveWith = null, IconKey = "knight_b3"
            });
            AddClassNode(RPClassType.Knight, new RPEvolutionNodeDef
            {
                Id = NodeUltA, Tier = 4, Column = 0, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_knt_ulta_title", SubtitleToken = "$rp_knt_ulta_sub", DescToken = "$rp_knt_ulta_desc",
                RequiredAny = new string[] { NodeA3 }, ExclusiveWith = NodeUltB, IconKey = "knight_ulta"
            });
            AddClassNode(RPClassType.Knight, new RPEvolutionNodeDef
            {
                Id = NodeUltB, Tier = 4, Column = 2, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_knt_ultb_title", SubtitleToken = "$rp_knt_ultb_sub", DescToken = "$rp_knt_ultb_desc",
                RequiredAny = new string[] { NodeB3 }, ExclusiveWith = NodeUltA, IconKey = "knight_ultb"
            });

            // 3. THIEF (Full 11-Node Evolution Tree — Root starts LOCKED and unlocks for 1 point!)
            AddClassNode(RPClassType.Thief, new RPEvolutionNodeDef
            {
                Id = NodeRoot, Tier = 0, Column = 1, Kind = RPEvolutionNodeKind.Root,
                TitleToken = "$rp_thf_root_title", SubtitleToken = "$rp_thf_root_sub", DescToken = "$rp_thf_root_desc",
                RequiredAny = null, ExclusiveWith = null, IconKey = "thief_root"
            });
            AddClassNode(RPClassType.Thief, new RPEvolutionNodeDef
            {
                Id = NodeA1, Tier = 1, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_thf_a1_title", SubtitleToken = "$rp_thf_a1_sub", DescToken = "$rp_thf_a1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "thief_a1"
            });
            AddClassNode(RPClassType.Thief, new RPEvolutionNodeDef
            {
                Id = NodeB1, Tier = 1, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_thf_b1_title", SubtitleToken = "$rp_thf_b1_sub", DescToken = "$rp_thf_b1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "thief_b1"
            });
            AddClassNode(RPClassType.Thief, new RPEvolutionNodeDef
            {
                Id = NodeA2, Tier = 2, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_thf_a2_title", SubtitleToken = "$rp_thf_a2_sub", DescToken = "$rp_thf_a2_desc",
                RequiredAny = new string[] { NodeA1 }, ExclusiveWith = null, IconKey = "thief_a2"
            });
            AddClassNode(RPClassType.Thief, new RPEvolutionNodeDef
            {
                Id = NodeRelic1, Tier = 2, Column = 1, Kind = RPEvolutionNodeKind.Relic,
                TitleToken = "$rp_thf_relic1_title", SubtitleToken = "$rp_thf_relic1_sub", DescToken = "$rp_thf_relic1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "thief_relic1"
            });
            AddClassNode(RPClassType.Thief, new RPEvolutionNodeDef
            {
                Id = NodeB2, Tier = 2, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_thf_b2_title", SubtitleToken = "$rp_thf_b2_sub", DescToken = "$rp_thf_b2_desc",
                RequiredAny = new string[] { NodeB1 }, ExclusiveWith = null, IconKey = "thief_b2"
            });
            AddClassNode(RPClassType.Thief, new RPEvolutionNodeDef
            {
                Id = NodeA3, Tier = 3, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_thf_a3_title", SubtitleToken = "$rp_thf_a3_sub", DescToken = "$rp_thf_a3_desc",
                RequiredAny = new string[] { NodeA2 }, ExclusiveWith = null, IconKey = "thief_a3"
            });
            AddClassNode(RPClassType.Thief, new RPEvolutionNodeDef
            {
                Id = NodeRelic2, Tier = 3, Column = 1, Kind = RPEvolutionNodeKind.RelicUpgrade,
                TitleToken = "$rp_thf_relic2_title", SubtitleToken = "$rp_thf_relic2_sub", DescToken = "$rp_thf_relic2_desc",
                RequiredAny = new string[] { NodeRelic1 }, ExclusiveWith = null, IconKey = "thief_relic2"
            });
            AddClassNode(RPClassType.Thief, new RPEvolutionNodeDef
            {
                Id = NodeB3, Tier = 3, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_thf_b3_title", SubtitleToken = "$rp_thf_b3_sub", DescToken = "$rp_thf_b3_desc",
                RequiredAny = new string[] { NodeB2 }, ExclusiveWith = null, IconKey = "thief_b3"
            });
            AddClassNode(RPClassType.Thief, new RPEvolutionNodeDef
            {
                Id = NodeUltA, Tier = 4, Column = 0, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_thf_ulta_title", SubtitleToken = "$rp_thf_ulta_sub", DescToken = "$rp_thf_ulta_desc",
                RequiredAny = new string[] { NodeA3 }, ExclusiveWith = NodeUltB, IconKey = "thief_ulta"
            });
            AddClassNode(RPClassType.Thief, new RPEvolutionNodeDef
            {
                Id = NodeUltB, Tier = 4, Column = 2, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_thf_ultb_title", SubtitleToken = "$rp_thf_ultb_sub", DescToken = "$rp_thf_ultb_desc",
                RequiredAny = new string[] { NodeB3 }, ExclusiveWith = NodeUltA, IconKey = "thief_ultb"
            });

            // 4. HUNTER (Full 11-Node Evolution Tree — Root starts LOCKED and unlocks for 1 point!)
            AddClassNode(RPClassType.Hunter, new RPEvolutionNodeDef
            {
                Id = NodeRoot, Tier = 0, Column = 1, Kind = RPEvolutionNodeKind.Root,
                TitleToken = "$rp_hnt_root_title", SubtitleToken = "$rp_hnt_root_sub", DescToken = "$rp_hnt_root_desc",
                RequiredAny = null, ExclusiveWith = null, IconKey = "hunter_root"
            });
            AddClassNode(RPClassType.Hunter, new RPEvolutionNodeDef
            {
                Id = NodeA1, Tier = 1, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_hnt_a1_title", SubtitleToken = "$rp_hnt_a1_sub", DescToken = "$rp_hnt_a1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "hunter_a1"
            });
            AddClassNode(RPClassType.Hunter, new RPEvolutionNodeDef
            {
                Id = NodeB1, Tier = 1, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_hnt_b1_title", SubtitleToken = "$rp_hnt_b1_sub", DescToken = "$rp_hnt_b1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "hunter_b1"
            });
            AddClassNode(RPClassType.Hunter, new RPEvolutionNodeDef
            {
                Id = NodeA2, Tier = 2, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_hnt_a2_title", SubtitleToken = "$rp_hnt_a2_sub", DescToken = "$rp_hnt_a2_desc",
                RequiredAny = new string[] { NodeA1 }, ExclusiveWith = null, IconKey = "hunter_a2"
            });
            AddClassNode(RPClassType.Hunter, new RPEvolutionNodeDef
            {
                Id = NodeRelic1, Tier = 2, Column = 1, Kind = RPEvolutionNodeKind.Relic,
                TitleToken = "$rp_hnt_relic1_title", SubtitleToken = "$rp_hnt_relic1_sub", DescToken = "$rp_hnt_relic1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "hunter_relic1"
            });
            AddClassNode(RPClassType.Hunter, new RPEvolutionNodeDef
            {
                Id = NodeB2, Tier = 2, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_hnt_b2_title", SubtitleToken = "$rp_hnt_b2_sub", DescToken = "$rp_hnt_b2_desc",
                RequiredAny = new string[] { NodeB1 }, ExclusiveWith = null, IconKey = "hunter_b2"
            });
            AddClassNode(RPClassType.Hunter, new RPEvolutionNodeDef
            {
                Id = NodeA3, Tier = 3, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_hnt_a3_title", SubtitleToken = "$rp_hnt_a3_sub", DescToken = "$rp_hnt_a3_desc",
                RequiredAny = new string[] { NodeA2 }, ExclusiveWith = null, IconKey = "hunter_a3"
            });
            AddClassNode(RPClassType.Hunter, new RPEvolutionNodeDef
            {
                Id = NodeRelic2, Tier = 3, Column = 1, Kind = RPEvolutionNodeKind.RelicUpgrade,
                TitleToken = "$rp_hnt_relic2_title", SubtitleToken = "$rp_hnt_relic2_sub", DescToken = "$rp_hnt_relic2_desc",
                RequiredAny = new string[] { NodeRelic1 }, ExclusiveWith = null, IconKey = "hunter_relic2"
            });
            AddClassNode(RPClassType.Hunter, new RPEvolutionNodeDef
            {
                Id = NodeB3, Tier = 3, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_hnt_b3_title", SubtitleToken = "$rp_hnt_b3_sub", DescToken = "$rp_hnt_b3_desc",
                RequiredAny = new string[] { NodeB2 }, ExclusiveWith = null, IconKey = "hunter_b3"
            });
            AddClassNode(RPClassType.Hunter, new RPEvolutionNodeDef
            {
                Id = NodeUltA, Tier = 4, Column = 0, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_hnt_ulta_title", SubtitleToken = "$rp_hnt_ulta_sub", DescToken = "$rp_hnt_ulta_desc",
                RequiredAny = new string[] { NodeA3 }, ExclusiveWith = NodeUltB, IconKey = "hunter_ulta"
            });
            AddClassNode(RPClassType.Hunter, new RPEvolutionNodeDef
            {
                Id = NodeUltB, Tier = 4, Column = 2, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_hnt_ultb_title", SubtitleToken = "$rp_hnt_ultb_sub", DescToken = "$rp_hnt_ultb_desc",
                RequiredAny = new string[] { NodeB3 }, ExclusiveWith = NodeUltA, IconKey = "hunter_ultb"
            });

            // 5. SORCERER (Full 11-Node Evolution Tree — Root starts LOCKED and unlocks for 1 point!)
            AddClassNode(RPClassType.Sorcerer, new RPEvolutionNodeDef
            {
                Id = NodeRoot, Tier = 0, Column = 1, Kind = RPEvolutionNodeKind.Root,
                TitleToken = "$rp_src_root_title", SubtitleToken = "$rp_src_root_sub", DescToken = "$rp_src_root_desc",
                RequiredAny = null, ExclusiveWith = null, IconKey = "sorcerer_root"
            });
            AddClassNode(RPClassType.Sorcerer, new RPEvolutionNodeDef
            {
                Id = NodeA1, Tier = 1, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_src_a1_title", SubtitleToken = "$rp_src_a1_sub", DescToken = "$rp_src_a1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "sorcerer_a1"
            });
            AddClassNode(RPClassType.Sorcerer, new RPEvolutionNodeDef
            {
                Id = NodeB1, Tier = 1, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_src_b1_title", SubtitleToken = "$rp_src_b1_sub", DescToken = "$rp_src_b1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "sorcerer_b1"
            });
            AddClassNode(RPClassType.Sorcerer, new RPEvolutionNodeDef
            {
                Id = NodeA2, Tier = 2, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_src_a2_title", SubtitleToken = "$rp_src_a2_sub", DescToken = "$rp_src_a2_desc",
                RequiredAny = new string[] { NodeA1 }, ExclusiveWith = null, IconKey = "sorcerer_a2"
            });
            AddClassNode(RPClassType.Sorcerer, new RPEvolutionNodeDef
            {
                Id = NodeRelic1, Tier = 2, Column = 1, Kind = RPEvolutionNodeKind.Relic,
                TitleToken = "$rp_src_relic1_title", SubtitleToken = "$rp_src_relic1_sub", DescToken = "$rp_src_relic1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "sorcerer_relic1"
            });
            AddClassNode(RPClassType.Sorcerer, new RPEvolutionNodeDef
            {
                Id = NodeB2, Tier = 2, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_src_b2_title", SubtitleToken = "$rp_src_b2_sub", DescToken = "$rp_src_b2_desc",
                RequiredAny = new string[] { NodeB1 }, ExclusiveWith = null, IconKey = "sorcerer_b2"
            });
            AddClassNode(RPClassType.Sorcerer, new RPEvolutionNodeDef
            {
                Id = NodeA3, Tier = 3, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_src_a3_title", SubtitleToken = "$rp_src_a3_sub", DescToken = "$rp_src_a3_desc",
                RequiredAny = new string[] { NodeA2 }, ExclusiveWith = null, IconKey = "sorcerer_a3"
            });
            AddClassNode(RPClassType.Sorcerer, new RPEvolutionNodeDef
            {
                Id = NodeRelic2, Tier = 3, Column = 1, Kind = RPEvolutionNodeKind.RelicUpgrade,
                TitleToken = "$rp_src_relic2_title", SubtitleToken = "$rp_src_relic2_sub", DescToken = "$rp_src_relic2_desc",
                RequiredAny = new string[] { NodeRelic1 }, ExclusiveWith = null, IconKey = "sorcerer_relic2"
            });
            AddClassNode(RPClassType.Sorcerer, new RPEvolutionNodeDef
            {
                Id = NodeB3, Tier = 3, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_src_b3_title", SubtitleToken = "$rp_src_b3_sub", DescToken = "$rp_src_b3_desc",
                RequiredAny = new string[] { NodeB2 }, ExclusiveWith = null, IconKey = "sorcerer_b3"
            });
            AddClassNode(RPClassType.Sorcerer, new RPEvolutionNodeDef
            {
                Id = NodeUltA, Tier = 4, Column = 0, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_src_ulta_title", SubtitleToken = "$rp_src_ulta_sub", DescToken = "$rp_src_ulta_desc",
                RequiredAny = new string[] { NodeA3 }, ExclusiveWith = NodeUltB, IconKey = "sorcerer_ulta"
            });
            AddClassNode(RPClassType.Sorcerer, new RPEvolutionNodeDef
            {
                Id = NodeUltB, Tier = 4, Column = 2, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_src_ultb_title", SubtitleToken = "$rp_src_ultb_sub", DescToken = "$rp_src_ultb_desc",
                RequiredAny = new string[] { NodeB3 }, ExclusiveWith = NodeUltA, IconKey = "sorcerer_ultb"
            });

            // 6. BEGGAR — Complete 11-Node Evolution Tree
            AddClassNode(RPClassType.Beggar, new RPEvolutionNodeDef
            {
                Id = NodeRoot, Tier = 0, Column = 1, Kind = RPEvolutionNodeKind.Root,
                TitleToken = "$rp_beg_root_title", SubtitleToken = "$rp_beg_root_sub", DescToken = "$rp_beg_root_desc",
                RequiredAny = null, ExclusiveWith = null, IconKey = "beggar_root"
            });
            AddClassNode(RPClassType.Beggar, new RPEvolutionNodeDef
            {
                Id = NodeA1, Tier = 1, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_beg_a1_title", SubtitleToken = "$rp_beg_a1_sub", DescToken = "$rp_beg_a1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "beggar_a1"
            });
            AddClassNode(RPClassType.Beggar, new RPEvolutionNodeDef
            {
                Id = NodeB1, Tier = 1, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_beg_b1_title", SubtitleToken = "$rp_beg_b1_sub", DescToken = "$rp_beg_b1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "beggar_b1"
            });
            AddClassNode(RPClassType.Beggar, new RPEvolutionNodeDef
            {
                Id = NodeA2, Tier = 2, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_beg_a2_title", SubtitleToken = "$rp_beg_a2_sub", DescToken = "$rp_beg_a2_desc",
                RequiredAny = new string[] { NodeA1 }, ExclusiveWith = null, IconKey = "beggar_a2"
            });
            AddClassNode(RPClassType.Beggar, new RPEvolutionNodeDef
            {
                Id = NodeRelic1, Tier = 2, Column = 1, Kind = RPEvolutionNodeKind.Relic,
                TitleToken = "$rp_beg_relic1_title", SubtitleToken = "$rp_beg_relic1_sub", DescToken = "$rp_beg_relic1_desc",
                RequiredAny = new string[] { NodeRoot }, ExclusiveWith = null, IconKey = "beggar_relic1"
            });
            AddClassNode(RPClassType.Beggar, new RPEvolutionNodeDef
            {
                Id = NodeB2, Tier = 2, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_beg_b2_title", SubtitleToken = "$rp_beg_b2_sub", DescToken = "$rp_beg_b2_desc",
                RequiredAny = new string[] { NodeB1 }, ExclusiveWith = null, IconKey = "beggar_b2"
            });
            AddClassNode(RPClassType.Beggar, new RPEvolutionNodeDef
            {
                Id = NodeA3, Tier = 3, Column = 0, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_beg_a3_title", SubtitleToken = "$rp_beg_a3_sub", DescToken = "$rp_beg_a3_desc",
                RequiredAny = new string[] { NodeA2 }, ExclusiveWith = null, IconKey = "beggar_a3"
            });
            AddClassNode(RPClassType.Beggar, new RPEvolutionNodeDef
            {
                Id = NodeRelic2, Tier = 3, Column = 1, Kind = RPEvolutionNodeKind.RelicUpgrade,
                TitleToken = "$rp_beg_relic2_title", SubtitleToken = "$rp_beg_relic2_sub", DescToken = "$rp_beg_relic2_desc",
                RequiredAny = new string[] { NodeRelic1 }, ExclusiveWith = null, IconKey = "beggar_relic2"
            });
            AddClassNode(RPClassType.Beggar, new RPEvolutionNodeDef
            {
                Id = NodeB3, Tier = 3, Column = 2, Kind = RPEvolutionNodeKind.Passive,
                TitleToken = "$rp_beg_b3_title", SubtitleToken = "$rp_beg_b3_sub", DescToken = "$rp_beg_b3_desc",
                RequiredAny = new string[] { NodeB2 }, ExclusiveWith = null, IconKey = "beggar_b3"
            });
            AddClassNode(RPClassType.Beggar, new RPEvolutionNodeDef
            {
                Id = NodeUltA, Tier = 4, Column = 0, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_beg_ulta_title", SubtitleToken = "$rp_beg_ulta_sub", DescToken = "$rp_beg_ulta_desc",
                RequiredAny = new string[] { NodeA3 }, ExclusiveWith = NodeUltB, IconKey = "beggar_ulta"
            });
            AddClassNode(RPClassType.Beggar, new RPEvolutionNodeDef
            {
                Id = NodeUltB, Tier = 4, Column = 2, Kind = RPEvolutionNodeKind.Ultimate,
                TitleToken = "$rp_beg_ultb_title", SubtitleToken = "$rp_beg_ultb_sub", DescToken = "$rp_beg_ultb_desc",
                RequiredAny = new string[] { NodeB3 }, ExclusiveWith = NodeUltA, IconKey = "beggar_ultb"
            });
        }

        private static void AddClassNode(RPClassType cls, RPEvolutionNodeDef def)
        {
            Dictionary<string, RPEvolutionNodeDef> map;
            if (!s_classNodeMaps.TryGetValue(cls, out map))
            {
                map = new Dictionary<string, RPEvolutionNodeDef>(StringComparer.Ordinal);
                s_classNodeMaps[cls] = map;
            }
            List<RPEvolutionNodeDef> list;
            if (!s_classNodeLists.TryGetValue(cls, out list))
            {
                list = new List<RPEvolutionNodeDef>();
                s_classNodeLists[cls] = list;
            }
            map[def.Id] = def;
            list.Add(def);
        }

        public static bool IsFullTreeImplementedForClass(RPClassType cls)
        {
            return cls == RPClassType.Warrior ||
                   cls == RPClassType.Knight ||
                   cls == RPClassType.Thief ||
                   cls == RPClassType.Hunter ||
                   cls == RPClassType.Sorcerer ||
                   cls == RPClassType.Beggar;
        }

        public static bool IsTreeImplementedForClass(RPClassType cls)
        {
            return cls != RPClassType.None;
        }

        public static List<RPEvolutionNodeDef> GetClassNodes(RPClassType cls)
        {
            EnsureDefinitions();
            List<RPEvolutionNodeDef> list;
            if (s_classNodeLists.TryGetValue(cls, out list))
            {
                return list;
            }
            return null;
        }

        public static RPEvolutionNodeDef GetNodeDef(RPClassType cls, string nodeId)
        {
            EnsureDefinitions();
            if (cls == RPClassType.None || string.IsNullOrEmpty(nodeId)) return null;
            Dictionary<string, RPEvolutionNodeDef> map;
            if (s_classNodeMaps.TryGetValue(cls, out map))
            {
                RPEvolutionNodeDef def;
                if (map.TryGetValue(nodeId, out def))
                {
                    return def;
                }
            }
            return null;
        }

        public static string GetCustomDataKeyForClass(RPClassType cls)
        {
            return CustomDataTreeKeyPrefix + cls.ToString();
        }

        private static void RefreshLocalCacheIfNeeded(Player player, RPClassType cls)
        {
            if (player == null || player.m_customData == null || cls == RPClassType.None)
            {
                s_cachedPlayer = null;
                s_cachedClass = RPClassType.None;
                s_cachedRawTreeString = null;
                s_cachedUnlocked.Clear();
                return;
            }

            string key = GetCustomDataKeyForClass(cls);
            string raw = "";
            player.m_customData.TryGetValue(key, out raw);
            if (raw == null) raw = "";

            if (s_cachedPlayer == player && s_cachedClass == cls && string.Equals(s_cachedRawTreeString, raw, StringComparison.Ordinal))
            {
                return;
            }

            s_cachedPlayer = player;
            s_cachedClass = cls;
            s_cachedRawTreeString = raw;
            s_cachedUnlocked.Clear();
            // NOTE: NodeRoot is NOT auto-added! Root Passive must be unlocked for 1 skill point just like any other skill!

            if (!string.IsNullOrEmpty(raw))
            {
                string[] parts = raw.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    string trimmed = parts[i].Trim();
                    if (!string.IsNullOrEmpty(trimmed))
                    {
                        s_cachedUnlocked.Add(trimmed);
                    }
                }
            }
        }

        public static void InvalidateCache()
        {
            s_cachedPlayer = null;
            s_cachedClass = RPClassType.None;
            s_cachedRawTreeString = null;
            s_cachedUnlocked.Clear();
        }

        public static bool IsRootPassiveUnlocked(Player player, RPClassType cls)
        {
            if (player == null || cls == RPClassType.None) return false;
            return IsNodeUnlocked(player, cls, NodeRoot);
        }

        public static bool HasBeggarNode(Player player, string nodeId)
        {
            if (player == null || string.IsNullOrEmpty(nodeId)) return false;
            if (RPPlayerClassManager.GetPlayerClass(player) != RPClassType.Beggar) return false;

            if (player == Player.m_localPlayer)
            {
                RefreshLocalCacheIfNeeded(player, RPClassType.Beggar);
                return s_cachedUnlocked.Contains(nodeId);
            }

            if (nodeId == NodeUltA || nodeId == NodeUltB)
            {
                int ultZdo = GetSyncedUltimateIndex(player);
                if (nodeId == NodeUltA) return ultZdo == 1;
                if (nodeId == NodeUltB) return ultZdo == 2;
            }

            return CheckCustomDataContainsNode(player, RPClassType.Beggar, nodeId);
        }

        public static bool HasSorcererNode(Player player, string nodeId)
        {
            if (player == null || string.IsNullOrEmpty(nodeId)) return false;
            if (RPPlayerClassManager.GetPlayerClass(player) != RPClassType.Sorcerer) return false;

            if (player == Player.m_localPlayer)
            {
                RefreshLocalCacheIfNeeded(player, RPClassType.Sorcerer);
                return s_cachedUnlocked.Contains(nodeId);
            }

            if (nodeId == NodeUltA || nodeId == NodeUltB)
            {
                int ultZdo = GetSyncedUltimateIndex(player);
                if (nodeId == NodeUltA) return ultZdo == 1;
                if (nodeId == NodeUltB) return ultZdo == 2;
            }

            return CheckCustomDataContainsNode(player, RPClassType.Sorcerer, nodeId);
        }

        public static bool HasHunterNode(Player player, string nodeId)
        {
            if (player == null || string.IsNullOrEmpty(nodeId)) return false;
            if (RPPlayerClassManager.GetPlayerClass(player) != RPClassType.Hunter) return false;

            if (player == Player.m_localPlayer)
            {
                RefreshLocalCacheIfNeeded(player, RPClassType.Hunter);
                return s_cachedUnlocked.Contains(nodeId);
            }

            if (nodeId == NodeUltA || nodeId == NodeUltB)
            {
                int ultZdo = GetSyncedUltimateIndex(player);
                if (nodeId == NodeUltA) return ultZdo == 1;
                if (nodeId == NodeUltB) return ultZdo == 2;
            }

            return CheckCustomDataContainsNode(player, RPClassType.Hunter, nodeId);
        }

        public static bool HasThiefNode(Player player, string nodeId)
        {
            if (player == null || string.IsNullOrEmpty(nodeId)) return false;
            if (RPPlayerClassManager.GetPlayerClass(player) != RPClassType.Thief) return false;

            if (player == Player.m_localPlayer)
            {
                RefreshLocalCacheIfNeeded(player, RPClassType.Thief);
                return s_cachedUnlocked.Contains(nodeId);
            }

            if (nodeId == NodeUltA || nodeId == NodeUltB)
            {
                int ultZdo = GetSyncedUltimateIndex(player);
                if (nodeId == NodeUltA) return ultZdo == 1;
                if (nodeId == NodeUltB) return ultZdo == 2;
            }

            return CheckCustomDataContainsNode(player, RPClassType.Thief, nodeId);
        }

        public static bool HasKnightNode(Player player, string nodeId)
        {
            if (player == null || string.IsNullOrEmpty(nodeId)) return false;
            if (RPPlayerClassManager.GetPlayerClass(player) != RPClassType.Knight) return false;

            if (player == Player.m_localPlayer)
            {
                RefreshLocalCacheIfNeeded(player, RPClassType.Knight);
                return s_cachedUnlocked.Contains(nodeId);
            }

            if (nodeId == NodeUltA || nodeId == NodeUltB)
            {
                int ultZdo = GetSyncedUltimateIndex(player);
                if (nodeId == NodeUltA) return ultZdo == 1;
                if (nodeId == NodeUltB) return ultZdo == 2;
            }

            return CheckCustomDataContainsNode(player, RPClassType.Knight, nodeId);
        }

        public static bool HasWarriorNode(Player player, string nodeId)
        {
            if (player == null || string.IsNullOrEmpty(nodeId)) return false;
            if (RPPlayerClassManager.GetPlayerClass(player) != RPClassType.Warrior) return false;

            if (player == Player.m_localPlayer)
            {
                RefreshLocalCacheIfNeeded(player, RPClassType.Warrior);
                return s_cachedUnlocked.Contains(nodeId);
            }

            if (nodeId == NodeUltA || nodeId == NodeUltB)
            {
                int ultZdo = GetSyncedUltimateIndex(player);
                if (nodeId == NodeUltA) return ultZdo == 1;
                if (nodeId == NodeUltB) return ultZdo == 2;
            }

            return CheckCustomDataContainsNode(player, RPClassType.Warrior, nodeId);
        }

        private static bool CheckCustomDataContainsNode(Player player, RPClassType cls, string nodeId)
        {
            if (player == null || player.m_customData == null) return false;
            string raw;
            if (player.m_customData.TryGetValue(GetCustomDataKeyForClass(cls), out raw) && !string.IsNullOrEmpty(raw))
            {
                string[] parts = raw.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    if (string.Equals(parts[i].Trim(), nodeId, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public static bool IsNodeUnlocked(Player player, RPClassType cls, string nodeId)
        {
            if (player == null || cls == RPClassType.None || string.IsNullOrEmpty(nodeId)) return false;

            if (player == Player.m_localPlayer)
            {
                RefreshLocalCacheIfNeeded(player, cls);
                return s_cachedUnlocked.Contains(nodeId);
            }

            if (nodeId == NodeUltA || nodeId == NodeUltB)
            {
                if (cls == RPClassType.Warrior) return HasWarriorNode(player, nodeId);
                if (cls == RPClassType.Knight) return HasKnightNode(player, nodeId);
                if (cls == RPClassType.Thief) return HasThiefNode(player, nodeId);
                if (cls == RPClassType.Hunter) return HasHunterNode(player, nodeId);
                if (cls == RPClassType.Sorcerer) return HasSorcererNode(player, nodeId);
                if (cls == RPClassType.Beggar) return HasBeggarNode(player, nodeId);
            }

            return CheckCustomDataContainsNode(player, cls, nodeId);
        }

        public static int GetTotalMaxPoints(Player player)
        {
            int basePts;
            if (RPClassProgressionManager.IsProgressionEnabled)
            {
                basePts = RPClassProgressionManager.GetClassLevel(player);
            }
            else
            {
                basePts = RPClassConfig.DefaultEvolutionPoints != null
                    ? Mathf.Max(0, RPClassConfig.DefaultEvolutionPoints.Value)
                    : 7;
            }

            int bonusPts = 0;
            if (player != null && player.m_customData != null)
            {
                string rawBonus;
                if (player.m_customData.TryGetValue(CustomDataBonusPointsKey, out rawBonus) && !string.IsNullOrEmpty(rawBonus))
                {
                    int parsed;
                    if (int.TryParse(rawBonus, out parsed))
                    {
                        bonusPts = parsed;
                    }
                }
            }
            return Mathf.Max(0, basePts + bonusPts);
        }

        public static void SetAdminTotalPointsOverride(Player player, int targetTotalPoints)
        {
            if (player == null || player.m_customData == null) return;
            int basePts;
            if (RPClassProgressionManager.IsProgressionEnabled)
            {
                basePts = RPClassProgressionManager.GetClassLevel(player);
            }
            else
            {
                basePts = RPClassConfig.DefaultEvolutionPoints != null
                    ? Mathf.Max(0, RPClassConfig.DefaultEvolutionPoints.Value)
                    : 7;
            }
            int delta = Mathf.Max(0, targetTotalPoints) - basePts;
            if (delta == 0)
            {
                player.m_customData.Remove(CustomDataBonusPointsKey);
            }
            else
            {
                player.m_customData[CustomDataBonusPointsKey] = delta.ToString();
            }
            InvalidateCache();
        }

        public static int GetSpentPoints(Player player, RPClassType cls)
        {
            if (player == null || cls == RPClassType.None) return 0;
            RefreshLocalCacheIfNeeded(player, cls);
            return s_cachedUnlocked.Count;
        }

        public static int GetAvailablePoints(Player player, RPClassType cls)
        {
            return Mathf.Max(0, GetTotalMaxPoints(player) - GetSpentPoints(player, cls));
        }

        public static bool CanUnlockNode(Player player, RPClassType cls, string nodeId, out string blockReasonToken)
        {
            blockReasonToken = "";
            if (player == null || cls == RPClassType.None) return false;

            RPEvolutionNodeDef def = GetNodeDef(cls, nodeId);
            if (def == null) return false;

            if (IsNodeUnlocked(player, cls, nodeId))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(def.ExclusiveWith) && IsNodeUnlocked(player, cls, def.ExclusiveWith))
            {
                blockReasonToken = "$rp_tree_locked_excl";
                return false;
            }

            if (GetAvailablePoints(player, cls) <= 0)
            {
                blockReasonToken = "$rp_tree_locked_nopts";
                return false;
            }

            if (def.RequiredAny != null && def.RequiredAny.Length > 0)
            {
                bool anyMet = false;
                for (int i = 0; i < def.RequiredAny.Length; i++)
                {
                    if (IsNodeUnlocked(player, cls, def.RequiredAny[i]))
                    {
                        anyMet = true;
                        break;
                    }
                }
                if (!anyMet)
                {
                    blockReasonToken = "$rp_tree_locked_req";
                    return false;
                }
            }

            return true;
        }

        public static bool TryUnlockNode(Player player, RPClassType cls, string nodeId)
        {
            string reason;
            if (!CanUnlockNode(player, cls, nodeId, out reason)) return false;
            if (player.m_customData == null) return false;

            RefreshLocalCacheIfNeeded(player, cls);
            s_cachedUnlocked.Add(nodeId);
            SaveUnlockedSetToCustomData(player, cls);
            SyncEvolutionToZDO(player);

            // Immediately refresh class status effects & food vitals (e.g. unlocking Brave Heart / Iron Stomach!)
            RPPlayerClassManager.EnsureStatusEffects(player, cls);
            RPPlayerClassManager.RefreshMaxVitals(player, refill: false);

            RPEvolutionNodeDef def = GetNodeDef(cls, nodeId);
            if (def != null && Localization.instance != null)
            {
                string title = Localization.instance.Localize(def.TitleToken);
                string msg = string.Format(Localization.instance.Localize("$rp_tree_msg_unlocked"), title);
                player.Message(MessageHud.MessageType.TopLeft, msg, 0, RPIcons.GetEvolutionNodeIcon(def.IconKey));
            }
            return true;
        }

        public static bool TryRespecTree(Player player, RPClassType cls, bool freeRespec)
        {
            if (player == null || player.m_customData == null || cls == RPClassType.None) return false;
            if (GetSpentPoints(player, cls) <= 0) return false;

            int cost = (!freeRespec && RPClassConfig.TreeRespecCoinCost != null)
                ? Mathf.Max(0, RPClassConfig.TreeRespecCoinCost.Value)
                : 0;

            if (cost > 0)
            {
                Inventory inv = player.GetInventory();
                if (inv == null) return false;

                string coinName = "$item_coins";
                GameObject coinPrefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("Coins") : null;
                if (coinPrefab != null)
                {
                    ItemDrop coinDrop = coinPrefab.GetComponent<ItemDrop>();
                    if (coinDrop != null && coinDrop.m_itemData != null && coinDrop.m_itemData.m_shared != null)
                    {
                        coinName = coinDrop.m_itemData.m_shared.m_name;
                    }
                }

                int haveCoins = inv.CountItems(coinName, -1, true);
                if (haveCoins < cost)
                {
                    if (Localization.instance != null)
                    {
                        player.Message(MessageHud.MessageType.Center, string.Format(Localization.instance.Localize("$rp_tree_msg_no_coins"), cost));
                    }
                    return false;
                }

                inv.RemoveItem(coinName, cost, -1, true);
                NotifyInventoryChangedSafe(inv);
            }

            ClearTreeForClass(player, cls);
            SyncEvolutionToZDO(player);
            RPWarriorEvolutionCombat.OnWarriorTreeReset(player);
            RPKnightEvolutionCombat.OnKnightTreeReset(player);
            RPThiefEvolutionCombat.OnThiefTreeReset(player);
            RPHunterEvolutionCombat.OnHunterTreeReset(player);
            RPSorcererEvolutionCombat.OnSorcererTreeReset(player);
            RPBeggarEvolutionCombat.OnBeggarTreeReset(player);
            RPPlayerClassManager.EnsureStatusEffects(player, cls);
            RPPlayerClassManager.RefreshMaxVitals(player, refill: false);

            if (Localization.instance != null)
            {
                player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$rp_tree_msg_respec_ok"));
            }
            return true;
        }

        public static void ClearAllClassTreesOnClassChange(Player player)
        {
            if (player == null || player.m_customData == null) return;
            RPClassType[] all = new RPClassType[]
            {
                RPClassType.Warrior, RPClassType.Knight, RPClassType.Thief,
                RPClassType.Hunter, RPClassType.Sorcerer, RPClassType.Beggar
            };
            for (int i = 0; i < all.Length; i++)
            {
                player.m_customData.Remove(GetCustomDataKeyForClass(all[i]));
            }
            InvalidateCache();
            SyncEvolutionToZDO(player);
            RPWarriorEvolutionCombat.OnWarriorTreeReset(player);
            RPKnightEvolutionCombat.OnKnightTreeReset(player);
            RPThiefEvolutionCombat.OnThiefTreeReset(player);
            RPHunterEvolutionCombat.OnHunterTreeReset(player);
            RPSorcererEvolutionCombat.OnSorcererTreeReset(player);
            RPBeggarEvolutionCombat.OnBeggarTreeReset(player);
        }

        public static void ClearTreeForClass(Player player, RPClassType cls)
        {
            if (player == null || player.m_customData == null || cls == RPClassType.None) return;
            player.m_customData.Remove(GetCustomDataKeyForClass(cls));
            InvalidateCache();
        }

        private static void SaveUnlockedSetToCustomData(Player player, RPClassType cls)
        {
            if (player == null || player.m_customData == null) return;
            List<string> list = new List<string>();
            foreach (string id in s_cachedUnlocked)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    list.Add(id);
                }
            }
            list.Sort(StringComparer.Ordinal);
            string serialized = string.Join(",", list.ToArray());
            string key = GetCustomDataKeyForClass(cls);
            if (string.IsNullOrEmpty(serialized))
            {
                player.m_customData.Remove(key);
            }
            else
            {
                player.m_customData[key] = serialized;
            }
            InvalidateCache();
        }

        public static void SyncEvolutionToZDO(Player player)
        {
            if (player == null) return;
            ZNetView nv = RPPlayerClassManager.GetNetView(player);
            if (nv == null || !nv.IsValid() || !nv.IsOwner() || nv.GetZDO() == null) return;

            int ultCode = 0;
            RPClassType cls = RPPlayerClassManager.GetPlayerClass(player);
            if (IsFullTreeImplementedForClass(cls))
            {
                if (IsNodeUnlocked(player, cls, NodeUltA)) ultCode = 1;
                else if (IsNodeUnlocked(player, cls, NodeUltB)) ultCode = 2;
            }

            int cur = nv.GetZDO().GetInt(ZdoActiveUltimateKey, -1);
            if (cur != ultCode)
            {
                nv.GetZDO().Set(ZdoActiveUltimateKey, ultCode);
            }

            int skelBonus = 0;
            if (cls == RPClassType.Sorcerer)
            {
                if (IsNodeUnlocked(player, cls, NodeB1)) skelBonus += 1;
                if (IsNodeUnlocked(player, cls, NodeUltB)) skelBonus += 1;
            }
            int curSkelBonus = nv.GetZDO().GetInt(ZdoSorcererBonusSkeletonsKey, -1);
            if (curSkelBonus != skelBonus)
            {
                nv.GetZDO().Set(ZdoSorcererBonusSkeletonsKey, skelBonus);
            }
        }

        public static int GetSorcererBonusSkeletons(Player player)
        {
            if (player == null) return 0;
            if (RPPlayerClassManager.GetPlayerClass(player) != RPClassType.Sorcerer) return 0;

            if (player == Player.m_localPlayer)
            {
                int bonus = 0;
                if (HasSorcererNode(player, NodeB1)) bonus += 1;
                if (HasSorcererNode(player, NodeUltB)) bonus += 1;
                return bonus;
            }

            ZNetView nv = RPPlayerClassManager.GetNetView(player);
            if (nv != null && nv.IsValid() && nv.GetZDO() != null)
            {
                return Mathf.Max(0, nv.GetZDO().GetInt(ZdoSorcererBonusSkeletonsKey, 0));
            }
            return 0;
        }

        public static int GetSyncedUltimateIndex(Player player)
        {
            if (player == null) return 0;
            if (player == Player.m_localPlayer)
            {
                RPClassType cls = RPPlayerClassManager.GetPlayerClass(player);
                if (IsFullTreeImplementedForClass(cls))
                {
                    if (IsNodeUnlocked(player, cls, NodeUltA)) return 1;
                    if (IsNodeUnlocked(player, cls, NodeUltB)) return 2;
                }
                return 0;
            }

            ZNetView nv = RPPlayerClassManager.GetNetView(player);
            if (nv != null && nv.IsValid() && nv.GetZDO() != null)
            {
                return nv.GetZDO().GetInt(ZdoActiveUltimateKey, 0);
            }
            return 0;
        }

        public static string GetOverheadDisplayLabel(Player player, RPClassType cls)
        {
            if (player != null)
            {
                int ult = GetSyncedUltimateIndex(player);
                if (cls == RPClassType.Warrior)
                {
                    if (ult == 1) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_warrior_berserker") : "Berserker";
                    if (ult == 2) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_warrior_titan") : "Titan";
                }
                else if (cls == RPClassType.Knight)
                {
                    if (ult == 1) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_knight_colossus") : "Colossus";
                    if (ult == 2) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_knight_paladin") : "Paladin";
                }
                else if (cls == RPClassType.Thief)
                {
                    if (ult == 1) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_thief_assassin") : "Assassin";
                    if (ult == 2) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_thief_plague") : "Plagueblade";
                }
                else if (cls == RPClassType.Hunter)
                {
                    if (ult == 1) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_hunter_sniper") : "Sniper";
                    if (ult == 2) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_hunter_wildhunt") : "Huntmaster";
                }
                else if (cls == RPClassType.Sorcerer)
                {
                    if (ult == 1) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_sorcerer_archon") : "Archon";
                    if (ult == 2) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_sorcerer_necromancer") : "Necromancer";
                }
                else if (cls == RPClassType.Beggar)
                {
                    if (ult == 1) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_beggar_chosen") : "Chosen";
                    if (ult == 2) return Localization.instance != null ? Localization.instance.Localize("$rp_sub_beggar_relicking") : "Relic King";
                }
            }

            return Localization.instance != null
                ? Localization.instance.Localize(RPClassConfig.GetClassToken(cls))
                : cls.ToString();
        }

        // ====================================================================
        // Strict Weapon Archetype Classification for Warrior Branches A vs B
        // ====================================================================
        public static ItemDrop.ItemData GetEquippedRightWeapon(Humanoid hum)
        {
            if (hum == null || s_rightItemField == null) return null;
            return s_rightItemField.GetValue(hum) as ItemDrop.ItemData;
        }

        public static ItemDrop.ItemData GetEquippedLeftItem(Humanoid hum)
        {
            if (hum == null || s_leftItemField == null) return null;
            return s_leftItemField.GetValue(hum) as ItemDrop.ItemData;
        }

        public static bool IsThiefKnifeOrClaw(ItemDrop.ItemData weapon)
        {
            if (weapon == null || weapon.m_shared == null) return false;
            if (weapon.m_shared.m_skillType == Skills.SkillType.Knives) return true;
            if (weapon.m_shared.m_skillType == Skills.SkillType.Unarmed &&
                weapon.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon)
            {
                return true; // Flesh Rippers / Fenrir Claws / Modded Claws
            }
            string prefabName = weapon.m_dropPrefab != null ? weapon.m_dropPrefab.name : "";
            if (!string.IsNullOrEmpty(prefabName) &&
                (prefabName.IndexOf("Claw", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 prefabName.IndexOf("Knife", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 prefabName.IndexOf("Dagger", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 prefabName.IndexOf("SkollAndHati", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }
            return false;
        }

        public static bool IsDualWieldWeapon(ItemDrop.ItemData weapon)
        {
            if (weapon == null || weapon.m_shared == null) return false;

            string prefabName = weapon.m_dropPrefab != null ? weapon.m_dropPrefab.name : "";
            string sharedName = weapon.m_shared.m_name != null ? weapon.m_shared.m_name : "";

            if (!string.IsNullOrEmpty(prefabName))
            {
                if (prefabName.IndexOf("AxeDual", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    prefabName.IndexOf("AxeBerzerkr", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    prefabName.IndexOf("SkollAndHati", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    prefabName.IndexOf("FenrirClaw", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    prefabName.IndexOf("Dual", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            if (weapon.m_shared.m_skillType == Skills.SkillType.Unarmed &&
                weapon.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon)
            {
                return true;
            }

            if (weapon.m_shared.m_skillType == Skills.SkillType.Knives &&
                weapon.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon)
            {
                return true;
            }

            if (!string.IsNullOrEmpty(sharedName) &&
                (sharedName.IndexOf("berzerkr", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 sharedName.IndexOf("skollandhati", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 sharedName.IndexOf("dual", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }

            return false;
        }

        public static bool QualifiesForWhirlwindBlades(Humanoid hum, ItemDrop.ItemData weapon)
        {
            if (hum == null) return false;
            if (weapon == null) weapon = GetEquippedRightWeapon(hum);

            if (weapon == null)
            {
                return !SE_RPClass.HasShieldEquipped(hum);
            }
            if (weapon.m_shared == null) return false;
            if (!SE_RPClass.IsCombatMeleeSkill(weapon.m_shared.m_skillType)) return false;

            if (IsDualWieldWeapon(weapon))
            {
                return true;
            }

            if (weapon.m_shared.m_itemType == ItemDrop.ItemData.ItemType.OneHandedWeapon)
            {
                ItemDrop.ItemData left = GetEquippedLeftItem(hum);
                if (left != null && left.m_shared != null && left.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield)
                {
                    return false;
                }
                return true;
            }

            return false;
        }

        public static bool IsHeavyTwoHandedMelee(ItemDrop.ItemData weapon)
        {
            if (weapon == null || weapon.m_shared == null) return false;

            ItemDrop.ItemData.ItemType it = weapon.m_shared.m_itemType;
            if (it != ItemDrop.ItemData.ItemType.TwoHandedWeapon &&
                it != ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft)
            {
                return false;
            }

            Skills.SkillType sk = weapon.m_shared.m_skillType;
            if (sk != Skills.SkillType.Swords &&
                sk != Skills.SkillType.Axes &&
                sk != Skills.SkillType.Clubs &&
                sk != Skills.SkillType.Polearms &&
                sk != Skills.SkillType.Spears)
            {
                return false;
            }

            if (IsDualWieldWeapon(weapon))
            {
                return false;
            }

            return true;
        }

        public static bool IsTwoHandedSledgeWithoutSecondary(ItemDrop.ItemData weapon)
        {
            if (!IsHeavyTwoHandedMelee(weapon)) return false;
            if (weapon.m_shared.m_skillType != Skills.SkillType.Clubs) return false;

            Attack sec = weapon.m_shared.m_secondaryAttack;
            if (sec == null || sec.m_attackType == Attack.AttackType.None || string.IsNullOrEmpty(sec.m_attackAnimation))
            {
                return true;
            }
            return false;
        }

        private static void NotifyInventoryChangedSafe(Inventory inv)
        {
            if (inv == null || s_invChangedMethod == null) return;
            try
            {
                ParameterInfo[] ps = s_invChangedMethod.GetParameters();
                if (ps.Length == 0)
                {
                    s_invChangedMethod.Invoke(inv, null);
                }
                else if (ps.Length == 2 && ps[0].ParameterType == typeof(bool) && ps[1].ParameterType == typeof(bool))
                {
                    s_invChangedMethod.Invoke(inv, new object[] { false, false });
                }
            }
            catch
            {
            }
        }
    }
}
