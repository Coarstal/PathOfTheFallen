using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using Jotunn.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DvergrCasino
{
    public class CasinoBlueprintEntry
    {
        public bool IsNetworked;
        public string PrefabName;
        public Vector3 LocalPos;
        public Quaternion LocalRot;
        public Vector3 LocalScale;
        public string ExtraData;
    }

    /// <summary>
    /// Captures any player-built 3-story Dvergr Casino house in-game (all Hammer Pieces + Signs + Eternal Lights + Doors + 3 NPCs + 5 Games)
    /// into BepInEx/config/DvergrCasino_Blueprint.txt (or loads an embedded blueprint from the DLL)
    /// and reconstructs it identically for both World Generation and 'casino spawn'!
    /// </summary>
    public static class CasinoBlueprintSystem
    {
        public const string BlueprintFileName = "DvergrCasino_Blueprint.txt";
        private static List<CasinoBlueprintEntry> s_cachedEntries;
        private static bool s_probedDiskAndEmbedded;

        public static string GetConfigBlueprintPath()
        {
            return Path.Combine(Paths.ConfigPath, BlueprintFileName);
        }

        public static void InvalidateCache()
        {
            s_cachedEntries = null;
            s_probedDiskAndEmbedded = false;
        }

        public static bool HasCustomBlueprint()
        {
            List<CasinoBlueprintEntry> list = GetOrLoadBlueprint();
            return list != null && list.Count > 0;
        }

        public static List<CasinoBlueprintEntry> GetOrLoadBlueprint()
        {
            if (s_probedDiskAndEmbedded) return s_cachedEntries;
            s_probedDiskAndEmbedded = true;

            try
            {
                // 1) Priority 1: Live file in BepInEx/config/DvergrCasino_Blueprint.txt (for instant editing/testing)
                string diskPath = GetConfigBlueprintPath();
                if (File.Exists(diskPath))
                {
                    string raw = File.ReadAllText(diskPath, Encoding.UTF8);
                    List<CasinoBlueprintEntry> parsed = ParseBlueprintText(raw);
                    if (parsed.Count > 0)
                    {
                        s_cachedEntries = parsed;
                        CasinoModule.LogInfo(string.Format("Loaded custom Casino house blueprint from disk ({0} objects): {1}", parsed.Count, diskPath));
                        return s_cachedEntries;
                    }
                }

                // 2) Priority 2: Embedded resource baked permanently inside PathOfTheFallen.dll
                Assembly asm = typeof(CasinoBlueprintSystem).Assembly;
                string resName = BlueprintFileName;
                string[] allRes = asm.GetManifestResourceNames();
                for (int i = 0; i < allRes.Length; i++)
                {
                    if (string.Equals(allRes[i], BlueprintFileName, StringComparison.OrdinalIgnoreCase) ||
                        allRes[i].EndsWith("." + BlueprintFileName, StringComparison.OrdinalIgnoreCase))
                    {
                        resName = allRes[i];
                        break;
                    }
                }

                using (Stream st = asm.GetManifestResourceStream(resName))
                {
                    if (st != null)
                    {
                        using (StreamReader sr = new StreamReader(st, Encoding.UTF8))
                        {
                            List<CasinoBlueprintEntry> parsed = ParseBlueprintText(sr.ReadToEnd());
                            if (parsed.Count > 0)
                            {
                                s_cachedEntries = parsed;
                                CasinoModule.LogInfo(string.Format("Loaded embedded Casino house blueprint ({0} objects).", parsed.Count));
                                return s_cachedEntries;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                CasinoModule.LogError("Failed loading Casino blueprint: " + ex);
            }

            return null;
        }

        /// <summary>
        /// Scans all Hammer-built Pieces, Casino NPCs, and Casino Gaming Tables within `radius` around `centerPlayer`
        /// and writes them to BepInEx/config/DvergrCasino_Blueprint.txt.
        /// </summary>
        public static int CaptureHouseAroundPlayer(Player centerPlayer, float radius, out string savedPath, out string summary)
        {
            savedPath = GetConfigBlueprintPath();
            summary = "";
            if (centerPlayer == null) return 0;

            Vector3 pPos = centerPlayer.transform.position;
            float groundY = pPos.y;
            if (ZoneSystem.instance != null)
            {
                float gh;
                if (ZoneSystem.instance.GetGroundHeight(pPos, out gh))
                {
                    groundY = gh;
                }
            }

            Vector3 origin = new Vector3(pPos.x, groundY, pPos.z);

            ZNetView[] allViews = UnityEngine.Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None);
            List<CasinoBlueprintEntry> captured = new List<CasinoBlueprintEntry>();
            HashSet<int> visitedRoots = new HashSet<int>();

            int pieceCount = 0;
            int doorCount = 0;
            int npcCount = 0;
            int gameCount = 0;

            for (int i = 0; i < allViews.Length; i++)
            {
                ZNetView znv = allViews[i];
                if (znv == null || znv.gameObject == null || !znv.gameObject.activeInHierarchy) continue;

                GameObject go = znv.gameObject;
                int id = go.GetInstanceID();
                if (!visitedRoots.Add(id)) continue;

                // Never capture Players, loose dropped items, tombstones, or terrain/zone controllers
                if (go.GetComponent<Player>() != null) continue;
                if (go.GetComponent<TombStone>() != null) continue;
                if (go.GetComponent<TerrainComp>() != null) continue;
                if (go.GetComponent<LocationProxy>() != null) continue;

                Vector3 wPos = go.transform.position;
                if (Utils.DistanceXZ(wPos, origin) > radius) continue;
                if (wPos.y < groundY - 14f || wPos.y > groundY + 45f) continue;

                CasinoNpcController npc = go.GetComponent<CasinoNpcController>();
                CasinoMultiplayerTable gameTable = go.GetComponent<CasinoMultiplayerTable>();
                Piece piece = go.GetComponent<Piece>();

                // Strictly include ONLY player-built Hammer Pieces, our 3 Casino NPCs, and our 5 Casino Tables/Machines!
                if (npc == null && gameTable == null && piece == null) continue;

                string cleanName = Utils.GetPrefabName(go);
                if (string.IsNullOrEmpty(cleanName)) continue;

                // Determine whether this object stays networked (NPCs, Casino Tables, interactive Doors) or static zero-ZDO architecture
                bool isDoor = go.GetComponentInChildren<Door>(true) != null;
                bool isNetworked = (npc != null) || (gameTable != null) || isDoor;

                if (npc != null) npcCount++;
                else if (gameTable != null) gameCount++;
                else if (isDoor) doorCount++;
                else pieceCount++;

                // Capture custom Sign text OR attached ItemStand item (ItemPrefabName:orientation)
                string extra = "";
                Sign sign = go.GetComponentInChildren<Sign>(true);
                if (sign != null)
                {
                    if (znv.IsValid() && znv.GetZDO() != null)
                    {
                        extra = znv.GetZDO().GetString(ZDOVars.s_text, "");
                    }
                    if (string.IsNullOrEmpty(extra) && sign.m_textWidget != null)
                    {
                        extra = sign.m_textWidget.text ?? "";
                    }
                }
                else
                {
                    ItemStand itemStand = go.GetComponentInChildren<ItemStand>(true);
                    if (itemStand != null && znv.IsValid() && znv.GetZDO() != null)
                    {
                        int itemHash = znv.GetZDO().GetInt(ZDOVars.s_item, 0);
                        int orient = znv.GetZDO().GetInt(ZDOVars.s_type, 0);
                        if (itemHash != 0 && ObjectDB.instance != null)
                        {
                            GameObject attachedPrefab = ObjectDB.instance.GetItemPrefab(itemHash);
                            if (attachedPrefab != null)
                            {
                                extra = attachedPrefab.name + ":" + orient.ToString(CultureInfo.InvariantCulture);
                            }
                        }
                    }
                }

                CasinoBlueprintEntry entry = new CasinoBlueprintEntry
                {
                    IsNetworked = isNetworked,
                    PrefabName = cleanName,
                    LocalPos = wPos - origin,
                    LocalRot = go.transform.rotation,
                    LocalScale = go.transform.localScale,
                    ExtraData = SanitizeExtra(extra)
                };
                captured.Add(entry);
            }

            if (captured.Count == 0)
            {
                summary = "No building pieces, NPCs, or Casino tables found within " + radius.ToString("F0") + "m!";
                return 0;
            }

            // Sort deterministically for clean diffs & fast loading
            captured.Sort((a, b) =>
            {
                int c = a.IsNetworked.CompareTo(b.IsNetworked);
                if (c != 0) return c;
                c = string.Compare(a.PrefabName, b.PrefabName, StringComparison.Ordinal);
                if (c != 0) return c;
                return a.LocalPos.y.CompareTo(b.LocalPos.y);
            });

            StringBuilder sb = new StringBuilder(captured.Count * 96);
            sb.AppendLine("# Dvergr Casino — Captured Custom Building Blueprint");
            sb.AppendLine("# Format: TYPE|PrefabName|posX|posY|posZ|rotX|rotY|rotZ|rotW|scaleX|scaleY|scaleZ|ExtraText");
            CultureInfo inv = CultureInfo.InvariantCulture;

            for (int i = 0; i < captured.Count; i++)
            {
                CasinoBlueprintEntry e = captured[i];
                sb.Append(e.IsNetworked ? "NET" : "STATIC").Append('|')
                  .Append(e.PrefabName).Append('|')
                  .Append(e.LocalPos.x.ToString("F4", inv)).Append('|')
                  .Append(e.LocalPos.y.ToString("F4", inv)).Append('|')
                  .Append(e.LocalPos.z.ToString("F4", inv)).Append('|')
                  .Append(e.LocalRot.x.ToString("F5", inv)).Append('|')
                  .Append(e.LocalRot.y.ToString("F5", inv)).Append('|')
                  .Append(e.LocalRot.z.ToString("F5", inv)).Append('|')
                  .Append(e.LocalRot.w.ToString("F5", inv)).Append('|')
                  .Append(e.LocalScale.x.ToString("F4", inv)).Append('|')
                  .Append(e.LocalScale.y.ToString("F4", inv)).Append('|')
                  .Append(e.LocalScale.z.ToString("F4", inv)).Append('|')
                  .Append(e.ExtraData ?? "")
                  .AppendLine();
            }

            Directory.CreateDirectory(Path.GetDirectoryName(savedPath));
            File.WriteAllText(savedPath, sb.ToString(), Encoding.UTF8);

            s_cachedEntries = captured;
            s_probedDiskAndEmbedded = true;

            summary = string.Format("Captured {0} objects ({1} structure pieces, {2} doors, {3} NPCs, {4} casino games) -> {5}",
                captured.Count, pieceCount, doorCount, npcCount, gameCount, savedPath);
            CasinoModule.LogInfo(summary);
            return captured.Count;
        }

        public static bool AssembleFromBlueprint(List<CasinoBlueprintEntry> entries, Transform root, bool spawnLiveInScene)
        {
            if (entries == null || entries.Count == 0 || root == null) return false;

            CasinoBuildingGenerator.AddCourtyardTerrainLeveler(root);

            Transform structRoot = new GameObject("CapturedArchitecture").transform;
            structRoot.SetParent(root, false);

            float minY = float.MaxValue;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;

            for (int i = 0; i < entries.Count; i++)
            {
                CasinoBlueprintEntry e = entries[i];
                if (string.IsNullOrEmpty(e.PrefabName)) continue;

                if (!e.IsNetworked)
                {
                    if (e.LocalPos.y < minY) minY = e.LocalPos.y;
                    if (e.LocalPos.x < minX) minX = e.LocalPos.x;
                    if (e.LocalPos.x > maxX) maxX = e.LocalPos.x;
                    if (e.LocalPos.z < minZ) minZ = e.LocalPos.z;
                    if (e.LocalPos.z > maxZ) maxZ = e.LocalPos.z;
                }

                if (e.IsNetworked)
                {
                    CasinoBuildingGenerator.SpawnNetworkedChildDirect(e.PrefabName, root, e.LocalPos, e.LocalRot, e.LocalScale, spawnLiveInScene);
                }
                else
                {
                    GameObject clone = CasinoBuildingGenerator.AttachStaticDecorCloneDirect(e.PrefabName, structRoot, e.LocalPos, e.LocalRot, e.LocalScale, e.ExtraData);
                    if (clone != null && !string.IsNullOrEmpty(e.ExtraData))
                    {
                        ApplyStaticSignText(clone, e.ExtraData);
                    }
                }
            }

            // Automatically build a hollow perimeter Black-Marble foundation skirt underneath y = 0.0m
            // so hillsides never leave floating edges, without wasting hundreds of hidden underground blocks!
            if (minY > -0.8f && maxX > minX)
            {
                BuildUnderFoundationPlinth(structRoot, minX, maxX, minZ, maxZ);
            }

            // Replace 64+ heavy shadow-casting brazier/lantern lights with 9 ultra-fast shadowless zone lights!
            BuildOptimizedZoneLighting(root);

            return true;
        }

        private static void BuildOptimizedZoneLighting(Transform root)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (root.Find("OptimizedCasinoLighting") != null) return;

            Transform lightRoot = new GameObject("OptimizedCasinoLighting").transform;
            lightRoot.SetParent(root, false);

            Color warmGold = new Color(1.00f, 0.80f, 0.46f);
            Color vaultGold = new Color(1.00f, 0.84f, 0.50f);
            Color blueFlame = new Color(0.26f, 0.68f, 1.00f);

            // 5 clean non-shadowed interior zone lights covering the 18m x 18m Grand Hall evenly
            CasinoBuildingGenerator.AddWarmLight(lightRoot, "HallCenterFill", new Vector3(0f, 4.4f, 0f), warmGold, 14.5f, 1.10f);
            CasinoBuildingGenerator.AddWarmLight(lightRoot, "HallZone_VegasirNE", new Vector3(5.2f, 5.4f, 5.2f), vaultGold, 11.5f, 0.95f);
            CasinoBuildingGenerator.AddWarmLight(lightRoot, "HallZone_HazardorNW", new Vector3(-5.2f, 5.4f, 5.2f), warmGold, 11.5f, 0.90f);
            CasinoBuildingGenerator.AddWarmLight(lightRoot, "HallZone_RouletteSE", new Vector3(5.2f, 5.4f, -5.2f), warmGold, 12.0f, 0.95f);
            CasinoBuildingGenerator.AddWarmLight(lightRoot, "HallZone_CardsSW", new Vector3(-5.2f, 5.4f, -5.2f), warmGold, 12.0f, 0.95f);

            // 4 subtle non-shadowed exterior blue-fire corner accent lights (replaces 40 overlapping exterior brazier point lights!)
            CasinoBuildingGenerator.AddWarmLight(lightRoot, "ExtBlue_NE", new Vector3(10.5f, 5.2f, 10.5f), blueFlame, 13.5f, 0.72f);
            CasinoBuildingGenerator.AddWarmLight(lightRoot, "ExtBlue_NW", new Vector3(-10.5f, 5.2f, 10.5f), blueFlame, 13.5f, 0.72f);
            CasinoBuildingGenerator.AddWarmLight(lightRoot, "ExtBlue_SE", new Vector3(10.5f, 5.2f, -10.5f), blueFlame, 13.5f, 0.72f);
            CasinoBuildingGenerator.AddWarmLight(lightRoot, "ExtBlue_SW", new Vector3(-10.5f, 5.2f, -10.5f), blueFlame, 13.5f, 0.72f);
        }

        private static void BuildUnderFoundationPlinth(Transform structRoot, float minX, float maxX, float minZ, float maxZ)
        {
            // Hollow outer perimeter skirt ONLY ([-11..+11] ring, 2 tiers deep) — saves ~270 unseen buried meshes & colliders!
            int halfSpanX = Mathf.Clamp(Mathf.RoundToInt((maxX - minX) * 0.5f) - 2, 4, 10);
            int halfSpanZ = Mathf.Clamp(Mathf.RoundToInt((maxZ - minZ) * 0.5f) - 2, 4, 10);

            for (int gx = -halfSpanX; gx <= halfSpanX; gx += 2)
            {
                for (int gz = -halfSpanZ; gz <= halfSpanZ; gz += 2)
                {
                    bool isPerimeter = (gx == -halfSpanX || gx == halfSpanX || gz == -halfSpanZ || gz == halfSpanZ);
                    if (!isPerimeter) continue;

                    CasinoBuildingGenerator.PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(gx, 0.01f, gz), Quaternion.identity, Vector3.one);
                    CasinoBuildingGenerator.PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(gx, -1.99f, gz), Quaternion.identity, Vector3.one);
                }
            }

            // Support plinth directly under the 4 cardinal exterior staircases (±11m along axes, [-2..+2] wide)
            if (halfSpanX >= 9 && halfSpanZ >= 9)
            {
                int[] stairSpan = new int[] { -1, 1 };
                for (int i = 0; i < stairSpan.Length; i++)
                {
                    int s = stairSpan[i];
                    CasinoBuildingGenerator.PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(s, -0.02f, -11f), Quaternion.identity, Vector3.one);
                    CasinoBuildingGenerator.PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(s, -2.02f, -11f), Quaternion.identity, Vector3.one);
                    CasinoBuildingGenerator.PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(s, -0.02f, 11f), Quaternion.identity, Vector3.one);
                    CasinoBuildingGenerator.PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(s, -2.02f, 11f), Quaternion.identity, Vector3.one);
                    CasinoBuildingGenerator.PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(-11f, -0.02f, s), Quaternion.identity, Vector3.one);
                    CasinoBuildingGenerator.PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(-11f, -2.02f, s), Quaternion.identity, Vector3.one);
                    CasinoBuildingGenerator.PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(11f, -0.02f, s), Quaternion.identity, Vector3.one);
                    CasinoBuildingGenerator.PlaceStaticTopAt("blackmarble_2x2x2", structRoot, new Vector3(11f, -2.02f, s), Quaternion.identity, Vector3.one);
                }
            }
        }

        private static void ApplyStaticSignText(GameObject clone, string text)
        {
            TMP_Text tmp = clone.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) tmp.text = text;

            Text leg = clone.GetComponentInChildren<Text>(true);
            if (leg != null) leg.text = text;
        }

        private static List<CasinoBlueprintEntry> ParseBlueprintText(string raw)
        {
            List<CasinoBlueprintEntry> list = new List<CasinoBlueprintEntry>();
            if (string.IsNullOrEmpty(raw)) return list;

            CultureInfo inv = CultureInfo.InvariantCulture;
            string[] lines = raw.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#') continue;

                string[] p = line.Split('|');
                if (p.Length < 12) continue;

                float px, py, pz, rx, ry, rz, rw, sx, sy, sz;
                if (!float.TryParse(p[2], NumberStyles.Float, inv, out px)) continue;
                if (!float.TryParse(p[3], NumberStyles.Float, inv, out py)) continue;
                if (!float.TryParse(p[4], NumberStyles.Float, inv, out pz)) continue;
                if (!float.TryParse(p[5], NumberStyles.Float, inv, out rx)) continue;
                if (!float.TryParse(p[6], NumberStyles.Float, inv, out ry)) continue;
                if (!float.TryParse(p[7], NumberStyles.Float, inv, out rz)) continue;
                if (!float.TryParse(p[8], NumberStyles.Float, inv, out rw)) continue;
                if (!float.TryParse(p[9], NumberStyles.Float, inv, out sx)) continue;
                if (!float.TryParse(p[10], NumberStyles.Float, inv, out sy)) continue;
                if (!float.TryParse(p[11], NumberStyles.Float, inv, out sz)) continue;

                list.Add(new CasinoBlueprintEntry
                {
                    IsNetworked = string.Equals(p[0], "NET", StringComparison.OrdinalIgnoreCase),
                    PrefabName = p[1],
                    LocalPos = new Vector3(px, py, pz),
                    LocalRot = new Quaternion(rx, ry, rz, rw),
                    LocalScale = new Vector3(sx, sy, sz),
                    ExtraData = p.Length >= 13 ? p[12] : ""
                });
            }

            return list;
        }

        private static string SanitizeExtra(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('|', '/').Replace('\r', ' ').Replace('\n', ' ');
        }
    }
}
