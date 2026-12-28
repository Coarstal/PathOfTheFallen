using System;
using System.Collections.Generic;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;

namespace FinalMod.Pirates
{
    public struct PirateDropEntry
    {
        public string ItemPrefabName;
        public int MinAmount;
        public int MaxAmount;
        public float DropChance;
        public int MinTier;
    }

    /// <summary>
    /// Short-lived local burst of splintered oak planks, wrought-iron bands, and ghostly embers
    /// spawned when an emptied Zaken's Chest crumbles apart.
    /// </summary>
    public class NaglfarChestDebrisBurst : MonoBehaviour
    {
        private struct Piece
        {
            public Transform Tr;
            public Vector3 Vel;
            public Vector3 AngVel;
            public Vector3 BaseScale;
        }

        private const float LifeSeconds = 1.50f;
        private Piece[] m_pieces;
        private float m_age;

        private void Start()
        {
            Material woodMat = NaglfarGalleonBuilder.GetPBRMaterial("Mat_DarkHullPlanks");
            Material ironMat = NaglfarGalleonBuilder.GetPBRMaterial("Mat_ForgedIron");
            Material cyanMat = NaglfarGalleonBuilder.GetPBRMaterial("Mat_ZakenCompassCyanGlow");

            int total = 14 + 4 + 6;
            m_pieces = new Piece[total];
            int idx = 0;

            for (int i = 0; i < 14; i++)
            {
                Vector3 sz = new Vector3(
                    UnityEngine.Random.Range(0.11f, 0.22f),
                    UnityEngine.Random.Range(0.04f, 0.07f),
                    UnityEngine.Random.Range(0.42f, 0.85f));
                m_pieces[idx++] = CreatePiece("WoodPlank_" + i, sz, woodMat, 2.2f, 4.6f, 1.4f, 3.8f);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 sz = new Vector3(
                    UnityEngine.Random.Range(0.06f, 0.10f),
                    UnityEngine.Random.Range(0.03f, 0.05f),
                    UnityEngine.Random.Range(0.32f, 0.56f));
                m_pieces[idx++] = CreatePiece("IronStrap_" + i, sz, ironMat, 2.0f, 4.2f, 1.2f, 3.4f);
            }
            for (int i = 0; i < 6; i++)
            {
                float s = UnityEngine.Random.Range(0.06f, 0.11f);
                m_pieces[idx++] = CreatePiece("CurseEmber_" + i, new Vector3(s, s, s), cyanMat, 1.2f, 3.0f, 1.8f, 4.8f);
            }
        }

        private Piece CreatePiece(string name, Vector3 scale, Material mat, float minHoriz, float maxHoriz, float minUp, float maxUp)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(
                UnityEngine.Random.Range(-0.48f, 0.48f),
                UnityEngine.Random.Range(0.25f, 0.85f),
                UnityEngine.Random.Range(-0.32f, 0.32f));
            go.transform.localRotation = UnityEngine.Random.rotation;
            go.transform.localScale = scale;

            float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float hSpeed = UnityEngine.Random.Range(minHoriz, maxHoriz);
            Piece p = new Piece();
            p.Tr = go.transform;
            p.Vel = new Vector3(Mathf.Cos(ang) * hSpeed, UnityEngine.Random.Range(minUp, maxUp), Mathf.Sin(ang) * hSpeed);
            p.AngVel = new Vector3(
                UnityEngine.Random.Range(-360f, 360f),
                UnityEngine.Random.Range(-360f, 360f),
                UnityEngine.Random.Range(-360f, 360f));
            p.BaseScale = scale;
            return p;
        }

        private void Update()
        {
            if (m_pieces == null)
            {
                UnityEngine.Object.Destroy(gameObject);
                return;
            }

            float dt = Time.deltaTime;
            m_age += dt;
            if (m_age >= LifeSeconds)
            {
                UnityEngine.Object.Destroy(gameObject);
                return;
            }

            float scaleFrac = Mathf.Clamp01(1.0f - (m_age / 1.45f));
            for (int i = 0; i < m_pieces.Length; i++)
            {
                Transform tr = m_pieces[i].Tr;
                if (tr == null) continue;

                Vector3 vel = m_pieces[i].Vel;
                vel.y -= 11.5f * dt;
                Vector3 nextPos = tr.position + vel * dt;

                float waveY = PirateLootRegistry.SampleOceanWaveY(nextPos);
                if (nextPos.y < waveY)
                {
                    float drag = 1.0f - Mathf.Clamp01(dt * 4.5f);
                    vel *= drag;
                    vel.y += 6.0f * dt;
                }

                tr.position = nextPos;
                tr.Rotate(m_pieces[i].AngVel * dt, Space.Self);
                tr.localScale = m_pieces[i].BaseScale * scaleFrac;
                m_pieces[i].Vel = vel;
            }
        }
    }

    /// <summary>
    /// Keeps the indestructible Naglfar Captain's Chest riding live ocean waves with realistic submerged draft,
    /// and crumbles it into wood splinters & embers as soon as it is emptied.
    /// </summary>
    public class NaglfarFloatingChest : MonoBehaviour
    {
        private const string RpcChestCrumble = "RPC_PotF_ChestCrumble";

        private Container m_container;
        private ZNetView m_nview;
        private float m_baseYaw;
        private bool m_initializedWave;
        private bool m_hadItemsOnce;
        private float m_spawnAge;
        private float m_emptyCheckTimer;
        private bool m_crumbled;

        private void Awake()
        {
            m_container = GetComponent<Container>();
            m_nview = GetComponent<ZNetView>();
            m_baseYaw = transform.eulerAngles.y;

            if (m_nview != null && m_nview.IsValid())
            {
                m_nview.Register(RpcChestCrumble, new Action<long>(RPC_OnCrumble));
            }
        }

        private void RPC_OnCrumble(long sender)
        {
            if (m_crumbled) return;
            m_crumbled = true;
            PirateLootRegistry.SpawnChestCrumbleEffect(transform.position, transform.rotation);
            MeshRenderer[] mrs = GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                if (mrs[i] != null) mrs[i].enabled = false;
            }
            Light[] lights = GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null) lights[i].enabled = false;
            }
        }

        public void TriggerImmediateCrumble()
        {
            if (m_crumbled) return;

            if (m_nview != null && m_nview.IsValid())
            {
                if (!m_nview.IsOwner())
                {
                    m_nview.ClaimOwnership();
                }
                m_nview.InvokeRPC(ZNetView.Everybody, RpcChestCrumble);
                m_crumbled = true;
                if (ZNetScene.instance != null) ZNetScene.instance.Destroy(gameObject);
                else UnityEngine.Object.Destroy(gameObject);
            }
            else
            {
                m_crumbled = true;
                PirateLootRegistry.SpawnChestCrumbleEffect(transform.position, transform.rotation);
                UnityEngine.Object.Destroy(gameObject);
            }
        }

        private void Update()
        {
            if (m_crumbled) return;

            // 5-point live ocean wave sampling so the chest sits submerged in the real water surface
            Vector3 p = transform.position;
            Quaternion yawRot = Quaternion.Euler(0f, m_baseYaw, 0f);
            Vector3 right = yawRot * Vector3.right;
            Vector3 fwd = yawRot * Vector3.forward;

            float wC = PirateLootRegistry.SampleOceanWaveY(p);
            float wL = PirateLootRegistry.SampleOceanWaveY(p - right * 0.65f);
            float wR = PirateLootRegistry.SampleOceanWaveY(p + right * 0.65f);
            float wB = PirateLootRegistry.SampleOceanWaveY(p - fwd * 0.45f);
            float wF = PirateLootRegistry.SampleOceanWaveY(p + fwd * 0.45f);

            float surfY = (wC * 2f + wL + wR + wB + wF) / 6f;
            float targetY = surfY + PirateLootRegistry.FloatingChestDraftOffset + Mathf.Sin(Time.time * 1.8f) * 0.03f;

            if (!m_initializedWave)
            {
                p.y = targetY;
                m_initializedWave = true;
            }
            else
            {
                p.y = Mathf.Lerp(p.y, targetY, Mathf.Clamp01(Time.deltaTime * 10f));
            }
            transform.position = p;

            float wavePitch = Mathf.Clamp(-Mathf.Atan2(wF - wB, 0.90f) * Mathf.Rad2Deg * 0.65f, -24f, 24f);
            float waveRoll = Mathf.Clamp(Mathf.Atan2(wL - wR, 1.30f) * Mathf.Rad2Deg * 0.65f, -24f, 24f);
            Quaternion targetRot = Quaternion.Euler(wavePitch, m_baseYaw, waveRoll);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(Time.deltaTime * 6f));

            // Crumble immediately once emptied and closed
            if (m_nview != null && m_nview.IsValid() && m_nview.IsOwner() && m_container != null)
            {
                m_spawnAge += Time.deltaTime;
                m_emptyCheckTimer += Time.deltaTime;
                if (m_emptyCheckTimer >= 0.10f)
                {
                    m_emptyCheckTimer = 0f;
                    Inventory inv = m_container.GetInventory();
                    if (inv != null && inv.NrOfItems() > 0)
                    {
                        m_hadItemsOnce = true;
                    }
                    else if ((m_hadItemsOnce || m_spawnAge >= 2.0f) && inv != null && inv.NrOfItems() == 0 && !m_container.IsInUse())
                    {
                        TriggerImmediateCrumble();
                    }
                }
            }
        }
    }

    /// <summary>
    /// Extensible loot registry and indestructible floating Captain's Chest spawner.
    /// Future Epic Boss loot for Path of the Fallen plugs straight into RegisterBossDrop(...).
    /// </summary>
    public static class PirateLootRegistry
    {
        public const string ChestPrefabName = "Naglfar_CaptainChest";
        public const float FloatingChestDraftOffset = -0.44f;

        private static bool s_prefabRegistered;
        private static readonly List<PirateDropEntry> s_drops = new List<PirateDropEntry>();

        public static float SampleOceanWaveY(Vector3 worldPos)
        {
            try
            {
                float wy = Floating.GetLiquidLevel(worldPos, 1f, LiquidType.All);
                if (wy > -9000f) return wy;
            }
            catch { }
            return ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30.0f;
        }

        public static void SpawnChestCrumbleEffect(Vector3 worldPos, Quaternion worldRot)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;

            if (ZNetScene.instance != null)
            {
                GameObject sfxPref = ZNetScene.instance.GetPrefab("sfx_wood_destroyed");
                if (sfxPref == null) sfxPref = ZNetScene.instance.GetPrefab("sfx_wood_break");
                if (sfxPref != null)
                {
                    UnityEngine.Object.Instantiate(sfxPref, worldPos + Vector3.up * 0.45f, Quaternion.identity);
                }

                GameObject dustPref = ZNetScene.instance.GetPrefab("vfx_SawDust");
                if (dustPref != null)
                {
                    UnityEngine.Object.Instantiate(dustPref, worldPos + Vector3.up * 0.45f, Quaternion.identity);
                }
            }

            GameObject burstGo = new GameObject("Naglfar_ChestCrumbleVfx");
            burstGo.transform.position = worldPos;
            burstGo.transform.rotation = worldRot;
            burstGo.AddComponent<NaglfarChestDebrisBurst>();
        }

        public static void Init()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;

            RegisterBossDrop(ZakenEarringItems.PrefabZakenEarring, 1, 1, 0.20f, 1);
            RegisterBossDrop(ZakenEarringItems.PrefabImmortalZakenEarring, 1, 1, 0.05f, 1);
        }

        public static void Shutdown()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            s_prefabRegistered = false;
        }

        public static void RegisterBossDrop(string itemPrefabName, int minAmount, int maxAmount, float dropChance, int minTier)
        {
            if (string.IsNullOrEmpty(itemPrefabName)) return;
            PirateDropEntry entry = new PirateDropEntry();
            entry.ItemPrefabName = itemPrefabName;
            entry.MinAmount = Math.Max(1, minAmount);
            entry.MaxAmount = Math.Max(entry.MinAmount, maxAmount);
            entry.DropChance = Mathf.Clamp01(dropChance);
            entry.MinTier = Mathf.Clamp(minTier, 1, 5);
            for (int i = 0; i < s_drops.Count; i++)
            {
                if (string.Equals(s_drops[i].ItemPrefabName, itemPrefabName, StringComparison.OrdinalIgnoreCase))
                {
                    s_drops[i] = entry;
                    return;
                }
            }
            s_drops.Add(entry);
        }

        public static void ClearCustomDrops()
        {
            s_drops.Clear();
        }

        private static void OnVanillaPrefabsAvailable()
        {
            if (s_prefabRegistered || !PiratesModule.IsActive) return;
            if (PrefabManager.Instance.GetPrefab(ChestPrefabName) != null)
            {
                s_prefabRegistered = true;
                return;
            }

            GameObject root = PrefabManager.Instance.CreateEmptyPrefab(ChestPrefabName, true);
            if (root == null) return;

            MeshRenderer mr = root.GetComponent<MeshRenderer>();
            if (mr != null) UnityEngine.Object.DestroyImmediate(mr);
            MeshFilter mf = root.GetComponent<MeshFilter>();
            if (mf != null) UnityEngine.Object.DestroyImmediate(mf);

            BoxCollider box = root.GetComponent<BoxCollider>();
            if (box == null) box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.58f, 0f);
            box.size = new Vector3(1.58f, 1.16f, 1.06f);

            ZNetView znv = root.GetComponent<ZNetView>();
            if (znv != null) znv.m_persistent = true;

            NaglfarGalleonBuilder.BuildCaptainChestVisual(root);

            Container cont = root.AddComponent<Container>();
            cont.m_name = "$pir_captain_chest";
            cont.m_width = 6;
            cont.m_height = 3;
            cont.m_privacy = Container.PrivacySetting.Public;

            root.AddComponent<NaglfarFloatingChest>();
            PrefabManager.Instance.AddPrefab(root);
            s_prefabRegistered = true;
            PiratesModule.LogInfo("Registered indestructible floating Zaken's Chest prefab.");
        }

        private static void SaveContainerSafe(Container cont)
        {
            if (cont == null) return;
            try
            {
                System.Reflection.MethodInfo saveMethod = HarmonyLib.AccessTools.Method(typeof(Container), "Save");
                if (saveMethod != null) saveMethod.Invoke(cont, null);
            }
            catch { }
        }

        private static void LoadContainerSafe(Container cont)
        {
            if (cont == null) return;
            try
            {
                System.Reflection.MethodInfo loadMethod = HarmonyLib.AccessTools.Method(typeof(Container), "Load");
                if (loadMethod != null) loadMethod.Invoke(cont, null);
            }
            catch { }
        }

        public static void RescueRemainingChestToWater(Vector3 worldPos, Container sourceCont)
        {
            if (sourceCont == null || !sourceCont.gameObject.activeSelf || ZNetScene.instance == null) return;
            LoadContainerSafe(sourceCont);

            Inventory srcInv = sourceCont.GetInventory();
            if (srcInv == null || srcInv.NrOfItems() <= 0) return;

            GameObject prefab = ZNetScene.instance.GetPrefab(ChestPrefabName);
            if (prefab == null)
            {
                PiratesModule.LogWarn("Zaken's Chest prefab not available for floating rescue.");
                return;
            }

            float waterY = SampleOceanWaveY(worldPos);
            Vector3 spawnPos = new Vector3(worldPos.x, waterY + FloatingChestDraftOffset, worldPos.z);

            GameObject chestGo = UnityEngine.Object.Instantiate(prefab, spawnPos, Quaternion.identity);
            Container dstCont = chestGo != null ? chestGo.GetComponent<Container>() : null;
            Inventory dstInv = dstCont != null ? dstCont.GetInventory() : null;
            if (dstCont == null || dstInv == null) return;

            dstInv.MoveAll(srcInv);
            SaveContainerSafe(sourceCont);
            SaveContainerSafe(dstCont);

            PiratesModule.LogInfo("Rescued remaining Zaken's Chest loot to floating chest on ocean surface.");
        }

        public static void PopulateCaptainChestInventory(Container cont, int tier)
        {
            if (cont == null) return;
            Inventory inv = cont.GetInventory();
            if (inv == null) return;

            inv.RemoveAll();

            int t = Mathf.Clamp(tier, 1, 5);
            HashSet<string> picked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Gold Hoard (100%)
            int coinsAmt = UnityEngine.Random.Range(400 * t, 735 * t + 1);
            TryAddValidPrefab(inv, "Coins", coinsAmt, picked);

            // 2. Dvergr Casino Chips (100% if CasinoChip exists in ObjectDB)
            TryAddValidPrefab(inv, "CasinoChip", UnityEngine.Random.Range(80, 181), picked);

            // 3. Pirate Jewels (100% — 2 distinct stacks)
            TryAddValidOneOf(inv, s_chestTreasurePool, picked);
            TryAddValidOneOf(inv, s_chestTreasurePool, picked);

            // 4. Forge of Potential Sacred Idol (100% — 1 guaranteed, with vanilla Idol fallback)
            bool addedSacred = false;
            if (UnityEngine.Random.value < 0.25f)
            {
                string destrPrefab = (UnityEngine.Random.value < 0.5f) ? "DestructionUpgrader5Weapon" : "DestructionUpgrader5Armor";
                addedSacred = TryAddValidPrefab(inv, destrPrefab, 1, picked);
            }
            if (!addedSacred)
            {
                bool tier5 = (UnityEngine.Random.value < 0.60f);
                bool weapon = (UnityEngine.Random.value < 0.5f);
                string blessedPrefab = tier5
                    ? (weapon ? "BlessedUpgrader5Weapon" : "BlessedUpgrader5Armor")
                    : (weapon ? "BlessedUpgrader4Weapon" : "BlessedUpgrader4Armor");
                addedSacred = TryAddValidPrefab(inv, blessedPrefab, 1, picked);
            }
            if (!addedSacred)
            {
                string fallbackIdol = (UnityEngine.Random.value < 0.5f) ? "Upgrader5Weapon" : "Upgrader5Armor";
                TryAddValidPrefab(inv, fallbackIdol, 1, picked);
            }

            // 5. Regular Regional Upgrade Idol (100% — 1..2 pcs for +15->+16 / +11->+12 steps)
            int mn, mx;
            string regIdol = PickWeightedValid(s_chestRegularIdolPool, picked, out mn, out mx);
            if (!string.IsNullOrEmpty(regIdol))
            {
                TryAddValidPrefab(inv, regIdol, UnityEngine.Random.Range(1, 3), picked);
            }

            // 6. Mistlands Arcane & Rare Materials (100% — 2 distinct stacks)
            TryAddValidOneOf(inv, s_chestMistlandsPool, picked);
            TryAddValidOneOf(inv, s_chestMistlandsPool, picked);

            // 7. Sea Serpent & Pirate Feast Plunder (100% — 1 stack)
            TryAddValidOneOf(inv, s_chestNavalFeastPool, picked);

            // 8. Registered Boss Relics (keeps 20% Zaken's Earring & 5% Immortal Zaken's Earring exact)
            for (int i = 0; i < s_drops.Count; i++)
            {
                PirateDropEntry d = s_drops[i];
                if (t < d.MinTier) continue;
                if (d.DropChance > 0f && UnityEngine.Random.value < d.DropChance)
                {
                    int amt = UnityEngine.Random.Range(d.MinAmount, d.MaxAmount + 1);
                    AddItemToInventory(inv, d.ItemPrefabName, amt);
                }
            }

            // 9. Valuable Bonus Rolls (guarded so the 18-slot chest never overflows)
            if (inv.NrOfItems() < 16 && UnityEngine.Random.value < 0.65f)
            {
                string trophyPrefab = (UnityEngine.Random.value < 0.60f) ? "TrophySeeker" : "TrophyDeathsquito";
                TryAddValidPrefab(inv, trophyPrefab, UnityEngine.Random.Range(3, 7), picked);
            }

            if (inv.NrOfItems() < 16 && UnityEngine.Random.value < 0.60f)
            {
                string eliteMead = PickFirstRandomValid(s_chestEliteMeadPrefabs, picked);
                if (!string.IsNullOrEmpty(eliteMead))
                {
                    TryAddValidPrefab(inv, eliteMead, UnityEngine.Random.Range(2, 4), picked);
                }
            }

            if (inv.NrOfItems() < 16 && UnityEngine.Random.value < 0.45f)
            {
                TryAddValidPrefab(inv, "SoulCrystalEmpty", 1, picked);
            }

            if (inv.NrOfItems() < 16 && UnityEngine.Random.value < 0.35f)
            {
                TryAddValidPrefab(inv, "RebirthScroll", 1, picked);
            }

            if (inv.NrOfItems() < 16 &&
                ZoneSystem.instance != null &&
                ZoneSystem.instance.GetGlobalKey("defeated_fader") &&
                UnityEngine.Random.value < 0.25f)
            {
                string gemPrefab = PickFirstRandomValid(s_chestAshlandsGemPrefabs, picked);
                if (!string.IsNullOrEmpty(gemPrefab))
                {
                    TryAddValidPrefab(inv, gemPrefab, 1, picked);
                }
            }

            SaveContainerSafe(cont);

            PiratesModule.LogInfo(string.Format("Populated bolted Zaken's Chest [Tier {0}] inside Admiral's Cabin with {1} Coins, {2} total stack(s), and {3} boss drop rule(s).",
                t, coinsAmt, inv.NrOfItems(), s_drops.Count));
        }

        public static void SpawnFloatingCaptainChest(Vector3 worldPos, int tier)
        {
            if (ZNetScene.instance == null) return;
            GameObject prefab = ZNetScene.instance.GetPrefab(ChestPrefabName);
            if (prefab == null)
            {
                PiratesModule.LogWarn("Zaken's Chest prefab not available.");
                return;
            }

            float waterY = SampleOceanWaveY(worldPos);
            Vector3 spawnPos = new Vector3(worldPos.x, waterY + FloatingChestDraftOffset, worldPos.z);

            GameObject chestGo = UnityEngine.Object.Instantiate(prefab, spawnPos, Quaternion.identity);
            Container cont = chestGo.GetComponent<Container>();
            if (cont == null) return;
            PopulateCaptainChestInventory(cont, tier);
        }

        private static List<string> s_cachedMeadPrefabs;

        private struct SupplyResourceSpec
        {
            public string Prefab;
            public int Min;
            public int Max;
            public int Weight;
            public SupplyResourceSpec(string prefab, int min, int max, int weight)
            {
                Prefab = prefab;
                Min = min;
                Max = max;
                Weight = weight;
            }
        }

        private static readonly string[] s_fallbackMeadPrefabs = new string[]
        {
            "MeadHealthMinor", "MeadHealthMedium", "MeadHealthMajor", "MeadHealthLingering",
            "MeadStaminaMinor", "MeadStaminaMedium", "MeadStaminaLingering",
            "MeadTasty", "MeadFrostResist", "MeadPoisonResist", "MeadBugRepellent",
            "MeadEitrMinor", "MeadEitrLingering", "BarleyWine",
            "MeadTrollPheromones", "MeadHasty", "MeadLightfoot", "MeadStrength",
            "MeadSwimmer", "MeadTamer", "MeadBzerker"
        };

        // --- Zaken's Chest Pools ---
        private static readonly SupplyResourceSpec[] s_chestTreasurePool = new SupplyResourceSpec[]
        {
            new SupplyResourceSpec("Ruby",           8, 16, 30),
            new SupplyResourceSpec("SilverNecklace", 3,  7, 24),
            new SupplyResourceSpec("AmberPearl",     6, 12, 24),
            new SupplyResourceSpec("Amber",         10, 18, 22)
        };

        private static readonly SupplyResourceSpec[] s_chestRegularIdolPool = new SupplyResourceSpec[]
        {
            new SupplyResourceSpec("Upgrader5Weapon", 1, 2, 30),
            new SupplyResourceSpec("Upgrader5Armor",  1, 2, 30),
            new SupplyResourceSpec("Upgrader4Weapon", 1, 2, 20),
            new SupplyResourceSpec("Upgrader4Armor",  1, 2, 20)
        };

        private static readonly SupplyResourceSpec[] s_chestMistlandsPool = new SupplyResourceSpec[]
        {
            new SupplyResourceSpec("Eitr",              10, 20, 28),
            new SupplyResourceSpec("BlackCore",          2,  4, 22),
            new SupplyResourceSpec("Softtissue",        10, 20, 22),
            new SupplyResourceSpec("YggdrasilWood",     15, 30, 16),
            new SupplyResourceSpec("Sap",               12, 24, 16),
            new SupplyResourceSpec("DvergrKeyFragment",  1,  2, 12)
        };

        private static readonly SupplyResourceSpec[] s_chestNavalFeastPool = new SupplyResourceSpec[]
        {
            new SupplyResourceSpec("SerpentScale",    8, 16, 28),
            new SupplyResourceSpec("SerpentStew",     2,  4, 24),
            new SupplyResourceSpec("MisthareSupreme", 2,  4, 18),
            new SupplyResourceSpec("SeekerAspic",     2,  4, 16),
            new SupplyResourceSpec("FoodPlainsTart",  2,  4, 14)
        };

        private static readonly string[] s_chestEliteMeadPrefabs = new string[]
        {
            "MeadEitrLingering", "MeadHealthMajor", "MeadHealthLingering",
            "MeadStaminaLingering", "MeadBzerker", "BarleyWine"
        };

        private static readonly string[] s_chestAshlandsGemPrefabs = new string[]
        {
            "GemstoneRed", "GemstoneBlue", "GemstoneGreen"
        };

        // --- 6 Themed Supply Barrel Archetype Pools ---
        // 0: Foundry / Ore, Ingots & Forge Hold
        private static readonly SupplyResourceSpec[] s_barrelFoundryPool = new SupplyResourceSpec[]
        {
            new SupplyResourceSpec("IronScrap",        3,  7, 22),
            new SupplyResourceSpec("Iron",             1,  3, 12),
            new SupplyResourceSpec("SilverOre",        2,  5, 16),
            new SupplyResourceSpec("Silver",           1,  3,  9),
            new SupplyResourceSpec("BlackMetalScrap",  3,  7, 18),
            new SupplyResourceSpec("BlackMetal",       1,  3, 10),
            new SupplyResourceSpec("CopperOre",        3,  6, 12),
            new SupplyResourceSpec("TinOre",           3,  6, 10),
            new SupplyResourceSpec("Bronze",           1,  3,  8),
            new SupplyResourceSpec("BlackMarble",      6, 14, 16),
            new SupplyResourceSpec("YggdrasilWood",    4, 10, 14),
            new SupplyResourceSpec("SurtlingCore",     2,  5, 12),
            new SupplyResourceSpec("Chain",            1,  3, 10),
            new SupplyResourceSpec("MechanicalSpring", 1,  2,  6),
            new SupplyResourceSpec("FlametalOreNew",   1,  2,  4)
        };

        // 1: Boarding Arsenal & Munitions
        private static readonly SupplyResourceSpec[] s_barrelMunitionsPool = new SupplyResourceSpec[]
        {
            new SupplyResourceSpec("ArrowCarapace",  10, 20, 20),
            new SupplyResourceSpec("ArrowNeedle",    10, 20, 18),
            new SupplyResourceSpec("ArrowFrost",      8, 16, 16),
            new SupplyResourceSpec("ArrowSilver",     8, 16, 14),
            new SupplyResourceSpec("ArrowPoison",     8, 16, 14),
            new SupplyResourceSpec("ArrowObsidian",  10, 20, 14),
            new SupplyResourceSpec("ArrowIron",      10, 20, 12),
            new SupplyResourceSpec("BoltCarapace",   10, 20, 16),
            new SupplyResourceSpec("BoltBlackmetal", 10, 20, 14),
            new SupplyResourceSpec("BoltIron",       10, 20, 12),
            new SupplyResourceSpec("BombBile",        2,  5, 10),
            new SupplyResourceSpec("BombOoze",        2,  5, 12),
            new SupplyResourceSpec("Coal",            6, 14, 16),
            new SupplyResourceSpec("SulfurStone",     3,  7,  8),
            new SupplyResourceSpec("Bilebag",         1,  3,  8)
        };

        // 2: Galley, Exotic Spices & Provisions
        private static readonly SupplyResourceSpec[] s_barrelGalleyPool = new SupplyResourceSpec[]
        {
            new SupplyResourceSpec("SerpentStew",        1,  2, 10),
            new SupplyResourceSpec("SerpentMeatCooked",  1,  3, 14),
            new SupplyResourceSpec("MisthareSupreme",    1,  2, 10),
            new SupplyResourceSpec("MeatPlatter",        1,  2, 10),
            new SupplyResourceSpec("SeekerAspic",        1,  2, 10),
            new SupplyResourceSpec("HoneyGlazedChicken", 1,  2, 10),
            new SupplyResourceSpec("FishAndBread",       1,  2, 10),
            new SupplyResourceSpec("Salad",              1,  3, 12),
            new SupplyResourceSpec("LoxPie",             1,  3, 14),
            new SupplyResourceSpec("BloodPudding",       1,  3, 14),
            new SupplyResourceSpec("FishWraps",          1,  3, 14),
            new SupplyResourceSpec("Bread",              2,  4, 14),
            new SupplyResourceSpec("FoodPlainsTart",     1,  2, 10),
            new SupplyResourceSpec("FoodSadAufer",       1,  2, 10),
            new SupplyResourceSpec("FoodNecroSoup",      1,  2, 10),
            new SupplyResourceSpec("FoodStuffedNeck",    1,  2,  8),
            new SupplyResourceSpec("SpiceOceans",        1,  3, 14),
            new SupplyResourceSpec("SpiceMistlands",     1,  2, 10),
            new SupplyResourceSpec("SpicePlains",        1,  3, 12),
            new SupplyResourceSpec("SpiceMountains",     1,  3, 10),
            new SupplyResourceSpec("SpiceForests",       1,  3,  8),
            new SupplyResourceSpec("RoyalJelly",         3,  7, 12),
            new SupplyResourceSpec("MushroomJotunPuffs", 3,  7, 12),
            new SupplyResourceSpec("MushroomMagecap",    3,  7, 12),
            new SupplyResourceSpec("Cloudberry",         5, 12, 12),
            new SupplyResourceSpec("BarleyFlour",        5, 10, 12)
        };

        // 3: Maritime Rigging & Sea Harvest
        private static readonly SupplyResourceSpec[] s_barrelRiggingSeaPool = new SupplyResourceSpec[]
        {
            new SupplyResourceSpec("Chitin",               4, 10, 20),
            new SupplyResourceSpec("SerpentScale",         2,  6, 16),
            new SupplyResourceSpec("SerpentMeat",          1,  3, 12),
            new SupplyResourceSpec("FishingBaitOcean",    10, 20, 14),
            new SupplyResourceSpec("FishingBaitMistlands", 8, 16, 10),
            new SupplyResourceSpec("Tar",                  4, 10, 18),
            new SupplyResourceSpec("LinenThread",          4, 10, 16),
            new SupplyResourceSpec("ScaleHide",            3,  7, 14),
            new SupplyResourceSpec("Carapace",             3,  7, 14),
            new SupplyResourceSpec("Mandible",             1,  3,  8),
            new SupplyResourceSpec("FineWood",             6, 14, 16),
            new SupplyResourceSpec("ElderBark",            6, 14, 12),
            new SupplyResourceSpec("BarrelRings",          1,  3, 10),
            new SupplyResourceSpec("IronNails",           10, 25, 14),
            new SupplyResourceSpec("BronzeNails",         10, 25, 10)
        };

        // 4: Contraband & Pirate Treasury
        private static readonly SupplyResourceSpec[] s_barrelContrabandPool = new SupplyResourceSpec[]
        {
            new SupplyResourceSpec("Coins",         28, 110, 28),
            new SupplyResourceSpec("CasinoChip",     3,  12, 16),
            new SupplyResourceSpec("Ruby",           1,   4, 18),
            new SupplyResourceSpec("AmberPearl",     1,   3, 16),
            new SupplyResourceSpec("Amber",          2,   5, 18),
            new SupplyResourceSpec("SilverNecklace", 1,   2, 12),
            new SupplyResourceSpec("JuteRed",        2,   5, 14),
            new SupplyResourceSpec("JuteBlue",       2,   5, 14),
            new SupplyResourceSpec("Crystal",        3,   8, 14),
            new SupplyResourceSpec("Thunderstone",   1,   2,  6)
        };

        // 5: Mistlands Alchemy & Occult Cargo
        private static readonly SupplyResourceSpec[] s_barrelArcanePool = new SupplyResourceSpec[]
        {
            new SupplyResourceSpec("Sap",               4, 10, 20),
            new SupplyResourceSpec("Softtissue",        2,  6, 16),
            new SupplyResourceSpec("Eitr",              2,  5, 14),
            new SupplyResourceSpec("Wisp",              2,  5, 14),
            new SupplyResourceSpec("FreezeGland",       2,  6, 14),
            new SupplyResourceSpec("Bloodbag",          3,  8, 14),
            new SupplyResourceSpec("Entrails",          3,  8, 12),
            new SupplyResourceSpec("Guck",              3,  7, 12),
            new SupplyResourceSpec("Ooze",              4,  8, 10),
            new SupplyResourceSpec("WitheredBone",      2,  5, 10),
            new SupplyResourceSpec("AncientSeed",       1,  3, 10),
            new SupplyResourceSpec("DvergrNeedle",      2,  5, 12),
            new SupplyResourceSpec("TrophySeeker",      1,  2,  8),
            new SupplyResourceSpec("TrophyDeathsquito", 1,  2,  8),
            new SupplyResourceSpec("TrophyHatchling",   1,  2,  8),
            new SupplyResourceSpec("BlackCore",         1,  1,  4)
        };

        private static readonly SupplyResourceSpec[] s_barrelLuckyIdolPool = new SupplyResourceSpec[]
        {
            new SupplyResourceSpec("Upgrader3Weapon", 1, 1, 16),
            new SupplyResourceSpec("Upgrader3Armor",  1, 1, 16),
            new SupplyResourceSpec("Upgrader4Weapon", 1, 1, 18),
            new SupplyResourceSpec("Upgrader4Armor",  1, 1, 18),
            new SupplyResourceSpec("Upgrader5Weapon", 1, 1, 16),
            new SupplyResourceSpec("Upgrader5Armor",  1, 1, 16)
        };

        private static SupplyResourceSpec[] GetBarrelThemePool(int themeIndex)
        {
            switch (themeIndex)
            {
                case 0: return s_barrelFoundryPool;
                case 1: return s_barrelMunitionsPool;
                case 2: return s_barrelGalleyPool;
                case 3: return s_barrelRiggingSeaPool;
                case 4: return s_barrelContrabandPool;
                default: return s_barrelArcanePool;
            }
        }

        private static int PickBarrelThemeIndex(bool isCabinBarrel)
        {
            float r = UnityEngine.Random.value;
            if (isCabinBarrel)
            {
                if (r < 0.32f) return 4; // Contraband (32%)
                if (r < 0.60f) return 5; // Arcane (28%)
                if (r < 0.82f) return 2; // Galley (22%)
                return 1;                // Munitions (18%)
            }

            if (r < 0.20f) return 0; // Foundry (20%)
            if (r < 0.40f) return 2; // Galley (20%)
            if (r < 0.58f) return 1; // Munitions (18%)
            if (r < 0.74f) return 3; // Rigging & Sea (16%)
            if (r < 0.88f) return 4; // Contraband (14%)
            return 5;                // Arcane (12%)
        }

        private static bool TryAddValidPrefab(Inventory inv, string prefabName, int amount, HashSet<string> exclude)
        {
            if (inv == null || amount <= 0 || string.IsNullOrEmpty(prefabName) || ObjectDB.instance == null) return false;
            if (exclude != null && exclude.Contains(prefabName)) return false;
            GameObject pref = ObjectDB.instance.GetItemPrefab(prefabName);
            if (pref == null) return false;
            AddItemToInventory(inv, prefabName, amount);
            if (exclude != null) exclude.Add(prefabName);
            return true;
        }

        private static bool TryAddValidOneOf(Inventory inv, SupplyResourceSpec[] pool, HashSet<string> exclude)
        {
            int mn, mx;
            string pName = PickWeightedValid(pool, exclude, out mn, out mx);
            if (string.IsNullOrEmpty(pName)) return false;
            AddItemToInventory(inv, pName, UnityEngine.Random.Range(mn, mx + 1));
            if (exclude != null) exclude.Add(pName);
            return true;
        }

        private static string PickFirstRandomValid(string[] candidates, HashSet<string> exclude)
        {
            if (candidates == null || candidates.Length == 0 || ObjectDB.instance == null) return null;
            List<string> valid = new List<string>(candidates.Length);
            for (int i = 0; i < candidates.Length; i++)
            {
                string n = candidates[i];
                if (string.IsNullOrEmpty(n)) continue;
                if (exclude != null && exclude.Contains(n)) continue;
                if (ObjectDB.instance.GetItemPrefab(n) != null)
                {
                    valid.Add(n);
                }
            }
            if (valid.Count == 0) return null;
            return valid[UnityEngine.Random.Range(0, valid.Count)];
        }

        private static List<string> GetValidMeadPrefabs()
        {
            if (s_cachedMeadPrefabs != null && s_cachedMeadPrefabs.Count > 0) return s_cachedMeadPrefabs;
            List<string> list = new List<string>();
            if (ObjectDB.instance == null) return list;

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ObjectDB.instance.m_items != null)
            {
                for (int i = 0; i < ObjectDB.instance.m_items.Count; i++)
                {
                    GameObject go = ObjectDB.instance.m_items[i];
                    if (go == null) continue;
                    string n = go.name;
                    if (string.IsNullOrEmpty(n)) continue;
                    bool isMead = (n.StartsWith("Mead", StringComparison.Ordinal) && !n.StartsWith("MeadBase", StringComparison.Ordinal))
                                  || string.Equals(n, "BarleyWine", StringComparison.Ordinal);
                    if (!isMead) continue;
                    if (go.GetComponent<ItemDrop>() == null) continue;
                    if (seen.Add(n)) list.Add(n);
                }
            }

            for (int i = 0; i < s_fallbackMeadPrefabs.Length; i++)
            {
                string fn = s_fallbackMeadPrefabs[i];
                if (seen.Contains(fn)) continue;
                GameObject go = ObjectDB.instance.GetItemPrefab(fn);
                if (go != null && go.GetComponent<ItemDrop>() != null && seen.Add(fn))
                {
                    list.Add(fn);
                }
            }

            if (list.Count > 0) s_cachedMeadPrefabs = list;
            return list;
        }

        private static string PickWeightedValid(SupplyResourceSpec[] pool, HashSet<string> exclude, out int minAmt, out int maxAmt)
        {
            minAmt = 1;
            maxAmt = 1;
            if (ObjectDB.instance == null) return null;

            int totalW = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                string pName = pool[i].Prefab;
                if (exclude != null && exclude.Contains(pName)) continue;
                GameObject pref = ObjectDB.instance.GetItemPrefab(pName);
                if (pref == null && string.Equals(pName, "FlametalOreNew", StringComparison.Ordinal))
                {
                    pName = "FlametalOre";
                    if (exclude != null && exclude.Contains(pName)) continue;
                    pref = ObjectDB.instance.GetItemPrefab(pName);
                }
                if (pref == null) continue;
                totalW += pool[i].Weight;
            }
            if (totalW <= 0) return null;

            int roll = UnityEngine.Random.Range(0, totalW);
            int acc = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                string pName = pool[i].Prefab;
                if (exclude != null && exclude.Contains(pName)) continue;
                GameObject pref = ObjectDB.instance.GetItemPrefab(pName);
                if (pref == null && string.Equals(pName, "FlametalOreNew", StringComparison.Ordinal))
                {
                    pName = "FlametalOre";
                    if (exclude != null && exclude.Contains(pName)) continue;
                    pref = ObjectDB.instance.GetItemPrefab(pName);
                }
                if (pref == null) continue;
                acc += pool[i].Weight;
                if (roll < acc)
                {
                    minAmt = pool[i].Min;
                    maxAmt = pool[i].Max;
                    return pName;
                }
            }
            return null;
        }

        public static void PopulateSupplyBarrelInventory(Container cont, int tier, int slotIndex)
        {
            if (cont == null) return;
            Inventory inv = cont.GetInventory();
            if (inv == null) return;

            inv.RemoveAll();

            // Great Cabin barrels (indices 6..9 in NaglfarGalleonBuilder.SupplyBarrelPositions) are never empty & richer
            bool isCabinBarrel = (slotIndex >= 6 && slotIndex <= 9);

            if (isCabinBarrel || UnityEngine.Random.value >= 0.10f)
            {
                HashSet<string> picked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int themeIndex = PickBarrelThemeIndex(isCabinBarrel);
                SupplyResourceSpec[] themePool = GetBarrelThemePool(themeIndex);
                int targetStacks = isCabinBarrel ? UnityEngine.Random.Range(3, 6) : UnityEngine.Random.Range(2, 5);
                int addedStacks = 0;

                // Finished Mead roll (100% in Galley barrels, 55% in Cabin, 35% elsewhere)
                float meadChance = (themeIndex == 2) ? 1.0f : (isCabinBarrel ? 0.55f : 0.35f);
                if (UnityEngine.Random.value < meadChance && addedStacks < targetStacks)
                {
                    List<string> meads = GetValidMeadPrefabs();
                    if (meads.Count > 0)
                    {
                        string meadName = meads[UnityEngine.Random.Range(0, meads.Count)];
                        int meadAmt = isCabinBarrel ? UnityEngine.Random.Range(1, 4) : UnityEngine.Random.Range(1, 3);
                        if (TryAddValidPrefab(inv, meadName, meadAmt, picked))
                        {
                            addedStacks++;
                        }
                    }
                }

                // Fill remaining stacks from the barrel's cargo theme (final stack has 35% cross-pick from Contraband/Galley)
                while (addedStacks < targetStacks && inv.NrOfItems() < 7)
                {
                    SupplyResourceSpec[] activePool = themePool;
                    if (addedStacks == targetStacks - 1 &&
                        themeIndex != 4 && themeIndex != 2 &&
                        UnityEngine.Random.value < 0.35f)
                    {
                        activePool = (UnityEngine.Random.value < 0.5f) ? s_barrelContrabandPool : s_barrelGalleyPool;
                    }

                    if (!TryAddValidOneOf(inv, activePool, picked))
                    {
                        if (activePool != themePool && TryAddValidOneOf(inv, themePool, picked))
                        {
                            addedStacks++;
                            continue;
                        }
                        break;
                    }
                    addedStacks++;
                }

                // Lucky bonus roll: regular Upgrade Idol tucked inside (12% in Great Cabin, 4% on deck/hold)
                float idolChance = isCabinBarrel ? 0.12f : 0.04f;
                if (inv.NrOfItems() < 7 && UnityEngine.Random.value < idolChance)
                {
                    TryAddValidOneOf(inv, s_barrelLuckyIdolPool, picked);
                }
            }

            SaveContainerSafe(cont);
        }

        private static void AddItemToInventory(Inventory inv, string prefabName, int amount)
        {
            if (inv == null || amount <= 0 || ObjectDB.instance == null) return;
            GameObject itemPrefab = ObjectDB.instance.GetItemPrefab(prefabName);
            if (itemPrefab == null) return;
            ItemDrop id = itemPrefab.GetComponent<ItemDrop>();
            if (id == null || id.m_itemData == null) return;

            int maxStack = Mathf.Max(1, id.m_itemData.m_shared.m_maxStackSize);
            int remaining = amount;
            while (remaining > 0)
            {
                int put = Math.Min(remaining, maxStack);
                ItemDrop.ItemData added = inv.AddItem(prefabName, put, 1, 0, 0L, "", false, false);
                if (added != null && ZakenEarringItems.IsZakenEarring(added))
                {
                    if (added.m_customData == null)
                    {
                        added.m_customData = new Dictionary<string, string>();
                    }
                    added.m_customData[ZakenEarringItems.CustomDataJewelryType] = "Earring";
                }
                remaining -= put;
            }
        }
    }

    [HarmonyPatch(typeof(Container), "TakeAll")]
    public static class Patch_Container_TakeAll_ZakenChestCrumble
    {
        public static void Postfix(Container __instance)
        {
            if (__instance == null) return;
            Inventory inv = __instance.GetInventory();
            if (inv == null || inv.NrOfItems() > 0) return;

            NaglfarFloatingChest floating = __instance.GetComponent<NaglfarFloatingChest>();
            if (floating != null)
            {
                if (InventoryGui.instance != null && InventoryGui.IsVisible())
                {
                    InventoryGui.instance.Hide();
                }
                floating.TriggerImmediateCrumble();
                return;
            }

            NaglfarShipController ship = __instance.GetComponentInParent<NaglfarShipController>();
            if (ship != null && __instance == ship.CabinChestContainer)
            {
                if (InventoryGui.instance != null && InventoryGui.IsVisible())
                {
                    InventoryGui.instance.Hide();
                }
                ship.RequestCrumbleCabinChestIfEmpty();
            }
        }
    }
}
