using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Plays Lineage 2 Interlude Zaken's authentic 105-bone rig and all 14 animations
    /// extracted from LineageMonsters.ukx (Zaken_anim + zaken_m00 NCSoft skin weights).
    /// Supports smooth crossfading, automatic idle/atkwait/walk/run/death locomotion,
    /// and combat action overrides with matched playback speeds.
    /// </summary>
    public class ZakenNativeL2Animator : MonoBehaviour
    {
        public const string ResourceName = "ZakenL2RigAndAnims.bin.gz";

        // Exact sequence indices inside Zaken_anim (LineageMonsters.ukx)
        public const int ClipAtk01 = 0;       // 55f, 1.83s - Dual-rapier combo strike
        public const int ClipAtkWait = 1;     // 31f, 1.03s - Combat ready stance
        public const int ClipDeath = 2;       // 91f, 3.03s - Collapse to deck
        public const int ClipDeathWait = 3;   //  1f        - Dead pose
        public const int ClipRun = 4;         // 21f, 0.70s - Run forward
        public const int ClipSocial01 = 5;    // 91f, 3.03s - Noble bow / ritual summon
        public const int ClipSocial02 = 6;    // 121f, 4.03s - Awakening taunt gesture
        public const int ClipSpAtk01 = 7;     // 101f, 3.37s - Heavy lunge / shadow ambush
        public const int ClipSpAtk02 = 8;     // 121f, 4.03s - Vampiric Absorb HP drain cast
        public const int ClipSpAtk03 = 9;     // 91f, 3.03s - Low sweeping cross-slash
        public const int ClipSpAtk04 = 10;    // 91f, 3.03s - Iconic 360° leaping hurricane spin!
        public const int ClipSpWait01 = 11;   // 16f, 0.53s - Parry / dome channel stance
        public const int ClipWait = 12;       // 91f, 3.03s - Non-combat idle
        public const int ClipWalk = 13;       // 31f, 1.03s - Dignified walk

        private class RestBoneDef
        {
            public string Name;
            public int ParentIndex;
            public Vector3 LocalPos;
            public Quaternion LocalRot;
        }

        private class TrackData
        {
            public Quaternion[] Rots;
            public Vector3[] Poss;
        }

        private class ClipData
        {
            public string Name;
            public float Fps;
            public int NumFrames;
            public float Duration;
            public TrackData[] Tracks;
        }

        private class WeightTable
        {
            public int VertCount;
            public BoneWeight[] Weights;
        }

        private class ParsedZakenPackage
        {
            public RestBoneDef[] Bones;
            public WeightTable Phase1Weights;
            public WeightTable Phase2Weights;
            public ClipData[] Clips;
        }

        private static ParsedZakenPackage s_cachedPackage;
        private static bool s_loadAttempted;
        private static Mesh s_cachedPhase1Mesh;
        private static Material[] s_cachedPhase1Mats;
        private static Mesh s_cachedPhase2Mesh;
        private static Material[] s_cachedPhase2Mats;
        private static readonly FieldInfo s_moveDirField = AccessTools.Field(typeof(Character), "m_moveDir");

        private Transform[] m_bones;
        private GameObject[] m_floatingBackRapiers;
        private GameObject[] m_awakenedBladeAuras;
        private bool m_backRapiersVisible = true;
        private Character m_char;
        private Humanoid m_humanoid;
        private ZNetView m_nview;
        private AdmiralMorgrimBossController m_boss;
        private CorsairCombatActor m_combatActor;

        private int m_curClip = ClipWait;
        private float m_curTime;
        private bool m_curLoop = true;
        private float m_curSpeed = 1.0f;
        private bool m_curIsAction;

        private int m_prevClip = -1;
        private float m_prevTime;
        private bool m_prevLoop = true;
        private float m_prevSpeed = 1.0f;
        private float m_blendTimer;
        private float m_blendDuration = 0.14f;

        private Vector3[] m_curPosBuf;
        private Quaternion[] m_curRotBuf;
        private Vector3[] m_prevPosBuf;
        private Quaternion[] m_prevRotBuf;

        private Vector3 m_lastPos;
        private NaglfarShipController m_lastPosShip;
        private bool m_hasLastPos;
        private float m_smoothedSpeed;
        private bool m_wasInVanillaAttack;
        private bool m_deathStarted;
        private bool m_justEnteredClip = true;
        private bool m_inWalkLocomotion;

        private static ParsedZakenPackage LoadPackageOnce()
        {
            if (s_loadAttempted) return s_cachedPackage;
            s_loadAttempted = true;

            try
            {
                Assembly asm = typeof(ZakenNativeL2Animator).Assembly;
                Stream stream = null;
                string[] allNames = asm.GetManifestResourceNames();
                for (int i = 0; i < allNames.Length; i++)
                {
                    if (allNames[i] != null &&
                        allNames[i].EndsWith(ResourceName, StringComparison.OrdinalIgnoreCase))
                    {
                        stream = asm.GetManifestResourceStream(allNames[i]);
                        break;
                    }
                }
                if (stream == null)
                {
                    PiratesModule.LogError("[ZakenL2] Embedded resource not found: " + ResourceName);
                    return null;
                }

                byte[] raw;
                using (stream)
                using (GZipStream gz = new GZipStream(stream, CompressionMode.Decompress))
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] copyBuf = new byte[16384];
                    int read;
                    while ((read = gz.Read(copyBuf, 0, copyBuf.Length)) > 0)
                    {
                        ms.Write(copyBuf, 0, read);
                    }
                    raw = ms.ToArray();
                }

                using (MemoryStream rms = new MemoryStream(raw))
                using (BinaryReader br = new BinaryReader(rms))
                {
                    byte m0 = br.ReadByte();
                    byte m1 = br.ReadByte();
                    byte m2 = br.ReadByte();
                    byte m3 = br.ReadByte();
                    if (m0 != 'Z' || m1 != 'K' || m2 != 'L' || m3 != '2')
                    {
                        PiratesModule.LogError("[ZakenL2] Invalid magic header in " + ResourceName);
                        return null;
                    }

                    int boneCount = br.ReadUInt16();
                    int clipCount = br.ReadUInt16();

                    ParsedZakenPackage pkg = new ParsedZakenPackage();
                    pkg.Bones = new RestBoneDef[boneCount];
                    for (int b = 0; b < boneCount; b++)
                    {
                        int nlen = br.ReadByte();
                        string bName = System.Text.Encoding.UTF8.GetString(br.ReadBytes(nlen));
                        int par = br.ReadInt16();
                        float px = br.ReadSingle();
                        float py = br.ReadSingle();
                        float pz = br.ReadSingle();
                        float qx = br.ReadSingle();
                        float qy = br.ReadSingle();
                        float qz = br.ReadSingle();
                        float qw = br.ReadSingle();

                        RestBoneDef def = new RestBoneDef();
                        def.Name = bName;
                        def.ParentIndex = par;
                        def.LocalPos = new Vector3(px, py, pz);
                        def.LocalRot = new Quaternion(qx, qy, qz, qw);
                        pkg.Bones[b] = def;
                    }

                    pkg.Phase1Weights = ReadWeightTable(br);
                    pkg.Phase2Weights = ReadWeightTable(br);

                    pkg.Clips = new ClipData[clipCount];
                    const float invQ = 1.0f / 32767.0f;
                    for (int c = 0; c < clipCount; c++)
                    {
                        int clen = br.ReadByte();
                        string cName = System.Text.Encoding.UTF8.GetString(br.ReadBytes(clen));
                        float fps = br.ReadSingle();
                        int nFrames = br.ReadUInt16();
                        if (fps < 1f) fps = 30f;

                        ClipData cd = new ClipData();
                        cd.Name = cName;
                        cd.Fps = fps;
                        cd.NumFrames = Math.Max(1, nFrames);
                        cd.Duration = Math.Max(0.03f, (cd.NumFrames - 1) / fps);
                        cd.Tracks = new TrackData[boneCount];

                        for (int b = 0; b < boneCount; b++)
                        {
                            TrackData td = new TrackData();
                            int rc = br.ReadUInt16();
                            td.Rots = new Quaternion[Math.Max(1, rc)];
                            for (int k = 0; k < rc; k++)
                            {
                                float qx = br.ReadInt16() * invQ;
                                float qy = br.ReadInt16() * invQ;
                                float qz = br.ReadInt16() * invQ;
                                float qw = br.ReadInt16() * invQ;
                                float lenSq = qx * qx + qy * qy + qz * qz + qw * qw;
                                if (lenSq > 1e-6f)
                                {
                                    float invL = 1.0f / Mathf.Sqrt(lenSq);
                                    td.Rots[k] = new Quaternion(qx * invL, qy * invL, qz * invL, qw * invL);
                                }
                                else
                                {
                                    td.Rots[k] = Quaternion.identity;
                                }
                            }
                            if (rc == 0) td.Rots[0] = pkg.Bones[b].LocalRot;

                            int pc = br.ReadUInt16();
                            td.Poss = new Vector3[Math.Max(1, pc)];
                            for (int k = 0; k < pc; k++)
                            {
                                td.Poss[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                            }
                            if (pc == 0) td.Poss[0] = pkg.Bones[b].LocalPos;

                            cd.Tracks[b] = td;
                        }
                        pkg.Clips[c] = cd;
                    }

                    s_cachedPackage = pkg;
                    PiratesModule.LogInfo(string.Format("[ZakenL2] Loaded authentic L2 Zaken package: {0} bones, {1} clips, P1={2}v, P2={3}v.",
                        boneCount, clipCount, pkg.Phase1Weights.VertCount, pkg.Phase2Weights.VertCount));
                    return s_cachedPackage;
                }
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("[ZakenL2] Failed loading " + ResourceName + ": " + ex);
                return null;
            }
        }

        private static WeightTable ReadWeightTable(BinaryReader br)
        {
            int vc = br.ReadInt32();
            WeightTable wt = new WeightTable();
            wt.VertCount = vc;
            wt.Weights = new BoneWeight[vc];
            const float invW = 1.0f / 65535.0f;
            for (int i = 0; i < vc; i++)
            {
                int b0 = br.ReadByte();
                int b1 = br.ReadByte();
                int b2 = br.ReadByte();
                int b3 = br.ReadByte();
                float w0 = br.ReadUInt16() * invW;
                float w1 = br.ReadUInt16() * invW;
                float w2 = br.ReadUInt16() * invW;
                float w3 = br.ReadUInt16() * invW;
                float sum = w0 + w1 + w2 + w3;
                if (sum > 1e-5f)
                {
                    float invS = 1.0f / sum;
                    w0 *= invS; w1 *= invS; w2 *= invS; w3 *= invS;
                }
                else
                {
                    b0 = 12; w0 = 1f; b1 = 0; w1 = 0f; b2 = 0; w2 = 0f; b3 = 0; w3 = 0f;
                }

                BoneWeight bw = new BoneWeight();
                bw.boneIndex0 = b0; bw.weight0 = w0;
                bw.boneIndex1 = b1; bw.weight1 = w1;
                bw.boneIndex2 = b2; bw.weight2 = w2;
                bw.boneIndex3 = b3; bw.weight3 = w3;
                wt.Weights[i] = bw;
            }
            return wt;
        }

        private static Mesh BuildStaticBoundMesh(string meshResName, WeightTable wt, Matrix4x4[] bindposes, out Material[] matsOut)
        {
            matsOut = null;
            NaglfarGalleonBuilder.SubmeshData[] subs = NaglfarGalleonBuilder.LoadOrGetParsedMesh(meshResName);
            if (subs == null || subs.Length == 0 || wt == null) return null;

            int totalVerts = 0;
            for (int i = 0; i < subs.Length; i++) totalVerts += subs[i].Verts.Length;
            if (totalVerts != wt.VertCount)
            {
                PiratesModule.LogError(string.Format("[ZakenL2] Vertex count mismatch for {0}: mesh={1}, weights={2}",
                    meshResName, totalVerts, wt.VertCount));
                return null;
            }

            Vector3[] outVerts = new Vector3[totalVerts];
            Vector3[] outNorms = new Vector3[totalVerts];
            Vector2[] outUvs = new Vector2[totalVerts];
            Vector2[] outUv2 = new Vector2[totalVerts];
            Color32[] outCols = new Color32[totalVerts];
            Material[] outMats = new Material[subs.Length];
            int[][] subTris = new int[subs.Length][];

            Color32 black = new Color32(0, 0, 0, 255);
            int cursor = 0;
            for (int s = 0; s < subs.Length; s++)
            {
                NaglfarGalleonBuilder.SubmeshData sd = subs[s];
                outMats[s] = NaglfarGalleonBuilder.GetPBRMaterial(sd.MatName);
                int baseV = cursor;
                int vc = sd.Verts.Length;
                for (int v = 0; v < vc; v++)
                {
                    Vector3 pv = sd.Verts[v];
                    outVerts[cursor] = pv;
                    outNorms[cursor] = sd.Norms[v];
                    outUvs[cursor] = sd.Uvs[v];
                    outUv2[cursor] = new Vector2((pv.x + pv.z) * 8.0f, pv.y * 8.0f);
                    outCols[cursor] = black;
                    cursor++;
                }

                int[] srcT = sd.Tris;
                int[] dstT = new int[srcT.Length];
                for (int t = 0; t < srcT.Length; t++)
                {
                    dstT[t] = baseV + srcT[t];
                }
                subTris[s] = dstT;
            }

            Mesh m = new Mesh();
            m.name = "ZakenNativeL2Mesh_" + meshResName;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            if (totalVerts > 65000)
            {
                m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }
            m.vertices = outVerts;
            m.normals = outNorms;
            m.uv = outUvs;
            m.uv2 = outUv2;
            m.colors32 = outCols;
            m.boneWeights = wt.Weights;
            m.bindposes = bindposes;
            m.subMeshCount = subs.Length;
            for (int s = 0; s < subs.Length; s++)
            {
                m.SetTriangles(subTris[s], s);
            }
            m.RecalculateBounds();
            m.RecalculateTangents();
            matsOut = outMats;
            return m;
        }

        public static bool SetupOnBoss(
            GameObject bossGo,
            out SkinnedMeshRenderer phase1SmrOut,
            out SkinnedMeshRenderer phase2WraithSmrOut)
        {
            phase1SmrOut = null;
            phase2WraithSmrOut = null;
            if (bossGo == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                return false;
            }

            ParsedZakenPackage pkg = LoadPackageOnce();
            if (pkg == null || pkg.Bones == null || pkg.Bones.Length < 105) return false;

            // Find the Character's main SkinnedMeshRenderer (replace in-place so Valheim/Unity never re-shows donor)
            VisEquipment ve = bossGo.GetComponent<VisEquipment>();
            SkinnedMeshRenderer targetSmr = (ve != null && ve.m_bodyModel != null) ? ve.m_bodyModel : null;
            if (targetSmr == null)
            {
                SkinnedMeshRenderer[] allSmrs = bossGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < allSmrs.Length; i++)
                {
                    if (allSmrs[i] != null && allSmrs[i].sharedMesh != null && allSmrs[i].bones != null && allSmrs[i].bones.Length >= 8)
                    {
                        targetSmr = allSmrs[i];
                        break;
                    }
                }
            }
            if (targetSmr == null) return false;

            // Disable old Skeleton weapon sockets & extra renderers so only Zaken's L2 mesh + L2 weapons draw
            Transform oldHandR = (ve != null) ? ve.m_rightHand : null;
            Transform oldHandL = (ve != null) ? ve.m_leftHand : null;
            if (ve != null)
            {
                ve.m_models = new VisEquipment.PlayerModel[0];
                ve.m_hairPrefabCount = 0;
                ve.m_beardPrefabCount = 0;
                ve.m_bodyModel = null;
                ve.m_rightHand = null;
                ve.m_leftHand = null;
            }

            Renderer[] allRends = bossGo.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < allRends.Length; i++)
            {
                Renderer r = allRends[i];
                if (r == null || r == targetSmr) continue;
                if (r.gameObject.name.StartsWith("Corsair", StringComparison.Ordinal)) continue;
                if (r.gameObject.name.StartsWith("Zaken", StringComparison.Ordinal)) continue;
                SkinnedMeshRenderer oldS = r as SkinnedMeshRenderer;
                if (oldS != null) oldS.sharedMesh = null;
                r.enabled = false;
            }
            if (oldHandR != null) DisableAllChildRenderers(oldHandR);
            if (oldHandL != null) DisableAllChildRenderers(oldHandL);

            // Create clean unscaled ZakenL2RigRoot at local identity
            Transform existingRig = bossGo.transform.Find("ZakenL2RigRoot");
            if (existingRig != null) UnityEngine.Object.DestroyImmediate(existingRig.gameObject);

            GameObject rigRootGo = new GameObject("ZakenL2RigRoot");
            Transform rigRoot = rigRootGo.transform;
            rigRoot.SetParent(bossGo.transform, false);
            rigRoot.localPosition = Vector3.zero;
            rigRoot.localRotation = Quaternion.identity;
            rigRoot.localScale = Vector3.one;

            // Reparent targetSmr under bossGo.transform (NOT under old FBX 100x Armature!) at identity scale
            targetSmr.transform.SetParent(rigRoot, false);
            targetSmr.transform.localPosition = Vector3.zero;
            targetSmr.transform.localRotation = Quaternion.identity;
            targetSmr.transform.localScale = Vector3.one;

            int nb = pkg.Bones.Length;
            Transform[] boneTrs = new Transform[nb];
            for (int i = 0; i < nb; i++)
            {
                RestBoneDef def = pkg.Bones[i];
                GameObject bg = new GameObject("L2_" + def.Name);
                Transform bt = bg.transform;
                Transform parentTr = (def.ParentIndex >= 0 && def.ParentIndex < i && boneTrs[def.ParentIndex] != null)
                    ? boneTrs[def.ParentIndex]
                    : rigRoot;
                bt.SetParent(parentTr, false);
                bt.localPosition = def.LocalPos;
                bt.localRotation = def.LocalRot;
                bt.localScale = Vector3.one;
                boneTrs[i] = bt;
            }

            // Compute exact bindposes in rigRoot space (M_bone_local * bindpose == Identity at rest!)
            Matrix4x4 rootWorldToLocal = rigRoot.worldToLocalMatrix;
            Matrix4x4[] bindposes = new Matrix4x4[nb];
            for (int i = 0; i < nb; i++)
            {
                bindposes[i] = boneTrs[i].worldToLocalMatrix * rigRoot.localToWorldMatrix;
            }

            // Cache meshes once (all Zaken spawns share identical bindposes relative to rigRoot!)
            if (s_cachedPhase1Mesh == null)
            {
                s_cachedPhase1Mesh = BuildStaticBoundMesh(
                    CorsairWeaponAndCostumeBuilder.ResCharAdmiralMorgrim,
                    pkg.Phase1Weights, bindposes, out s_cachedPhase1Mats);
            }
            if (s_cachedPhase2Mesh == null)
            {
                s_cachedPhase2Mesh = BuildStaticBoundMesh(
                    CorsairWeaponAndCostumeBuilder.ResCharAdmiralWraith,
                    pkg.Phase2Weights, bindposes, out s_cachedPhase2Mats);
            }
            if (s_cachedPhase1Mesh == null) return false;

            targetSmr.gameObject.SetActive(true);
            targetSmr.bones = boneTrs;
            targetSmr.rootBone = boneTrs[11]; // Bip01
            targetSmr.sharedMesh = s_cachedPhase1Mesh;
            targetSmr.sharedMaterials = s_cachedPhase1Mats;
            targetSmr.localBounds = new Bounds(new Vector3(0f, 1.1f, 0f), new Vector3(4.5f, 4.5f, 4.5f));
            targetSmr.updateWhenOffscreen = true;
            targetSmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            targetSmr.receiveShadows = true;
            targetSmr.enabled = true;

            phase1SmrOut = targetSmr;
            phase2WraithSmrOut = targetSmr;

            ZakenPhaseMeshSwapper swapper = bossGo.GetComponent<ZakenPhaseMeshSwapper>();
            if (swapper == null) swapper = bossGo.AddComponent<ZakenPhaseMeshSwapper>();
            swapper.TargetSmr = targetSmr;
            swapper.Phase1Mesh = s_cachedPhase1Mesh;
            swapper.Phase1Materials = s_cachedPhase1Mats;
            swapper.Phase2Mesh = (s_cachedPhase2Mesh != null) ? s_cachedPhase2Mesh : s_cachedPhase1Mesh;
            swapper.Phase2Materials = (s_cachedPhase2Mats != null) ? s_cachedPhase2Mats : s_cachedPhase1Mats;

            // Attach Zaken's Dual Ornate Silver Rapiers + 5 authentic animated L2 floating back rapiers!
            List<GameObject> backRapiers = new List<GameObject>(5);
            List<GameObject> bladeAuras = new List<GameObject>(7);
            GameObject auraOut;
            AttachRapierToL2Socket(boneTrs[57], "ZakenNativeRapierR", true, out auraOut); // Sword Bone01
            if (auraOut != null) bladeAuras.Add(auraOut);
            AttachRapierToL2Socket(boneTrs[40], "ZakenNativeRapierL", true, out auraOut); // Bow Bone01
            if (auraOut != null) bladeAuras.Add(auraOut);

            int[] floatSwordBones = new int[] { 1, 3, 5, 7, 9 };
            for (int f = 0; f < floatSwordBones.Length; f++)
            {
                GameObject fr = AttachRapierToL2Socket(boneTrs[floatSwordBones[f]], "ZakenFloatingRapier_" + f, true, out auraOut);
                if (fr != null) backRapiers.Add(fr);
                if (auraOut != null) bladeAuras.Add(auraOut);
            }

            // Presence light so Zaken's filigree & face read sharply in storm nights
            if (bossGo.transform.Find("ZakenPresenceLight") == null)
            {
                GameObject lightGo = new GameObject("ZakenPresenceLight");
                lightGo.transform.SetParent(bossGo.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 1.38f, 0.36f);
                Light l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.72f, 0.82f, 1.00f, 1f);
                l.range = 5.2f;
                l.intensity = 0.62f;
                l.shadows = LightShadows.None;
            }

            // Attach & initialize runtime clip player (remove legacy ZakenCoatPhysics if present)
            ZakenCoatPhysics legacyCoat = bossGo.GetComponent<ZakenCoatPhysics>();
            if (legacyCoat != null) UnityEngine.Object.Destroy(legacyCoat);

            ZakenNativeL2Animator animComp = bossGo.GetComponent<ZakenNativeL2Animator>();
            if (animComp == null) animComp = bossGo.AddComponent<ZakenNativeL2Animator>();
            animComp.Initialize(boneTrs, backRapiers.ToArray(), bladeAuras.ToArray());

            PiratesModule.LogInfo("[ZakenL2] Native 105-bone L2 Zaken rig, dual rapiers & 5 animated back swords attached cleanly!");
            return true;
        }

        private static void DisableAllChildRenderers(Transform root)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] != null) rends[i].enabled = false;
            }
        }

        private static GameObject AttachRapierToL2Socket(Transform swordBone, string name, bool addAwakenedGlowStrip, out GameObject auraOut)
        {
            auraOut = null;
            if (swordBone == null) return null;
            Transform existing = swordBone.Find(name);
            if (existing != null)
            {
                Transform exAura = existing.Find("ZakenAwakenedBladeAura");
                if (exAura != null) auraOut = exAura.gameObject;
                return existing.gameObject;
            }

            GameObject go = new GameObject(name);
            go.transform.SetParent(swordBone, false);
            go.transform.localPosition = Vector3.zero;
            // AdmiralSabreMesh blade runs along +Y; NCSoft L2 sword bones run along -X.
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            go.transform.localScale = Vector3.one;
            NaglfarGalleonBuilder.LoadEmbeddedMeshIntoRoot(go.transform, CorsairWeaponAndCostumeBuilder.ResAdmiralSabre);

            if (addAwakenedGlowStrip)
            {
                Material glowMat = NaglfarGalleonBuilder.GetPBRMaterial("Mat_ZakenSapphireGlow");
                if (glowMat != null)
                {
                    GameObject aura = NaglfarGalleonBuilder.CreateBox(
                        go.transform,
                        "ZakenAwakenedBladeAura",
                        new Vector3(0f, 0.66f, 0f),
                        Vector3.zero,
                        new Vector3(0.026f, 1.12f, 0.045f),
                        glowMat,
                        false);
                    aura.SetActive(false);
                    auraOut = aura;
                }
            }
            return go;
        }

        private void Initialize(Transform[] bones, GameObject[] floatingBackRapiers, GameObject[] awakenedBladeAuras)
        {
            m_bones = bones;
            m_floatingBackRapiers = floatingBackRapiers;
            m_awakenedBladeAuras = awakenedBladeAuras;
            m_backRapiersVisible = true;
            m_char = GetComponent<Character>();
            m_humanoid = GetComponent<Humanoid>();
            m_nview = GetComponent<ZNetView>();
            m_boss = GetComponent<AdmiralMorgrimBossController>();
            m_combatActor = GetComponent<CorsairCombatActor>();

            int nb = bones.Length;
            m_curPosBuf = new Vector3[nb];
            m_curRotBuf = new Quaternion[nb];
            m_prevPosBuf = new Vector3[nb];
            m_prevRotBuf = new Quaternion[nb];

            m_curClip = ClipWait;
            m_curTime = 0f;
            m_curLoop = true;
            m_curSpeed = 1.0f;
            m_curIsAction = false;
            m_prevClip = -1;
            m_blendTimer = m_blendDuration;
            NaglfarShipController initShip = NaglfarWorldDirector.ActiveShip;
            m_lastPos = SampleHorizontalShipSpace(initShip, transform.position);
            m_lastPosShip = initShip;
            m_hasLastPos = true;
            m_deathStarted = false;
            m_inWalkLocomotion = false;

            ApplyPoseImmediate();
        }

        private static Vector3 SampleHorizontalShipSpace(NaglfarShipController ship, Vector3 worldPos)
        {
            if (ship == null) return worldPos;
            // Level yaw-only ship basis so wave pitch/roll * 5.55m deck height NEVER creates fake moonwalk horizontal velocity!
            Vector3 fwd = ship.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            else fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 rel = worldPos - ship.transform.position;
            return new Vector3(Vector3.Dot(rel, right), rel.y, Vector3.Dot(rel, fwd));
        }

        public float GetClipDuration(int clipIdx)
        {
            ParsedZakenPackage pkg = s_cachedPackage;
            if (pkg == null || clipIdx < 0 || clipIdx >= pkg.Clips.Length) return 1.0f;
            return pkg.Clips[clipIdx].Duration;
        }

        public void SetAwakenedVisual(bool awakened)
        {
            if (m_awakenedBladeAuras == null) return;
            for (int i = 0; i < m_awakenedBladeAuras.Length; i++)
            {
                GameObject a = m_awakenedBladeAuras[i];
                if (a != null && a.activeSelf != awakened)
                {
                    a.SetActive(awakened);
                }
            }
        }

        public void SetFloatingBackRapiersVisible(bool visible)
        {
            if (m_backRapiersVisible == visible && m_floatingBackRapiers != null) return;
            m_backRapiersVisible = visible;
            if (m_floatingBackRapiers == null) return;
            for (int i = 0; i < m_floatingBackRapiers.Length; i++)
            {
                GameObject r = m_floatingBackRapiers[i];
                if (r != null && r.activeSelf != visible)
                {
                    r.SetActive(visible);
                }
            }
        }

        public Vector3 GetRapierTipWorldPos(bool rightHand)
        {
            int idx = rightHand ? 62 : 45;
            if (m_bones != null && idx < m_bones.Length && m_bones[idx] != null)
            {
                return m_bones[idx].position;
            }
            return transform.position + Vector3.up * 1.3f + transform.forward * 1.1f;
        }

        public void PlayActionClip(int clipIdx, float desiredDuration, bool loop)
        {
            PlayActionClip(clipIdx, desiredDuration, loop, 0f);
        }

        public void PlayActionClip(int clipIdx, float desiredDuration, bool loop, float startNormalized)
        {
            ParsedZakenPackage pkg = s_cachedPackage;
            if (pkg == null || clipIdx < 0 || clipIdx >= pkg.Clips.Length) return;

            float clipDur = pkg.Clips[clipIdx].Duration;
            float clampedStart = Mathf.Clamp01(startNormalized);
            float remainFrac = Mathf.Clamp(1f - clampedStart, 0.15f, 1f);
            float speed = (!loop && desiredDuration > 0.05f)
                ? Mathf.Clamp((clipDur * remainFrac) / desiredDuration, 0.55f, 2.25f)
                : 1.0f;

            TransitionToClip(clipIdx, loop, speed, true, 0.12f, clampedStart * clipDur);
        }

        public void ClearActionClip()
        {
            m_curIsAction = false;
        }

        private void TransitionToClip(int nextClip, bool loop, float speed, bool isAction, float blendSec, float startTime)
        {
            if (m_curClip == nextClip && m_curLoop == loop && !isAction)
            {
                m_curSpeed = speed;
                return;
            }
            m_prevClip = m_curClip;
            m_prevTime = m_curTime;
            m_prevLoop = m_curLoop;
            m_prevSpeed = m_curSpeed;
            m_blendTimer = 0f;
            m_blendDuration = Mathf.Max(0.03f, blendSec);

            m_curClip = nextClip;
            m_curTime = startTime;
            m_curLoop = loop;
            m_curSpeed = speed;
            m_curIsAction = isAction;
            m_justEnteredClip = (startTime <= 0.02f);
        }

        private void LateUpdate()
        {
            ParsedZakenPackage pkg = s_cachedPackage;
            if (pkg == null || m_bones == null || m_bones.Length < pkg.Bones.Length) return;

            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.08f);

            // Track smoothed horizontal speed in level YAW-ONLY ship space (immune to wave pitch/roll lever-arm moonwalking!)
            NaglfarShipController curShip = NaglfarWorldDirector.ActiveShip;
            Vector3 samplePos = SampleHorizontalShipSpace(curShip, transform.position);
            float horizSpd = 0f;
            if (m_hasLastPos && m_lastPosShip == curShip && dt > 0.0005f)
            {
                Vector3 d = samplePos - m_lastPos;
                d.y = 0f;
                horizSpd = d.magnitude / dt;
            }
            bool isOwner = (m_nview == null || !m_nview.IsValid() || m_nview.IsOwner());
            if (isOwner && m_char != null && s_moveDirField != null)
            {
                Vector3 moveDir = (Vector3)s_moveDirField.GetValue(m_char);
                moveDir.y = 0f;
                if (moveDir.sqrMagnitude < 0.0025f)
                {
                    horizSpd = 0f;
                }
            }
            m_lastPos = samplePos;
            m_lastPosShip = curShip;
            m_hasLastPos = true;
            float lerpRate = (horizSpd < 0.05f) ? 16f : 10f;
            m_smoothedSpeed = Mathf.Lerp(m_smoothedSpeed, horizSpd, Mathf.Clamp01(dt * lerpRate));

            // 1. Death override
            if (m_char != null && m_char.IsDead())
            {
                m_inWalkLocomotion = false;
                if (!m_deathStarted)
                {
                    m_deathStarted = true;
                    TransitionToClip(ClipDeath, false, 1.0f, true, 0.12f, 0f);
                }
            }
            // 2. Vanilla Humanoid attack fallback when CorsairCombatActor isn't driving a custom move
            else if (m_combatActor != null && !m_combatActor.IsBusyInCustomAction)
            {
                bool inVanAtk = (m_char != null && m_char.InAttack());
                if (inVanAtk && !m_wasInVanillaAttack)
                {
                    float atkDur = (m_boss != null && m_boss.IsInWraithPhase) ? 1.00f : 1.25f;
                    PlayActionClip(ClipAtk01, atkDur, false);
                }
                m_wasInVanillaAttack = inVanAtk;

                // Release finished one-shot clip back to locomotion/idle
                if (m_curIsAction && !m_curLoop)
                {
                    float curDur = pkg.Clips[m_curClip].Duration;
                    if (m_curTime >= curDur - 0.01f)
                    {
                        m_curIsAction = false;
                    }
                }

                if (!m_curIsAction)
                {
                    bool shieldActive = (m_boss != null && m_boss.IsSoulShieldInvulnerable);
                    bool awakened = (m_boss != null && m_boss.IsInWraithPhase);
                    if (m_smoothedSpeed > 0.42f) m_inWalkLocomotion = true;
                    else if (m_smoothedSpeed < 0.25f) m_inWalkLocomotion = false;

                    if (shieldActive)
                    {
                        m_inWalkLocomotion = false;
                        TransitionToClip(ClipSocial01, true, 1.0f, false, 0.18f, 0f);
                    }
                    else if (m_smoothedSpeed > 3.1f)
                    {
                        m_inWalkLocomotion = false;
                        TransitionToClip(ClipRun, true, Mathf.Clamp(m_smoothedSpeed / 4.8f, 0.85f, 1.45f), false, 0.18f, 0f);
                    }
                    else if (m_inWalkLocomotion)
                    {
                        TransitionToClip(ClipWalk, true, Mathf.Clamp(m_smoothedSpeed / 1.95f, 0.78f, 1.40f), false, 0.18f, 0f);
                    }
                    else
                    {
                        bool inCombat = awakened || (m_boss != null && m_boss.IsEngaged);
                        if (!inCombat && m_boss == null)
                        {
                            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
                            if (ship != null && ship.HasPlayerOnboard()) inCombat = true;
                        }
                        if (inCombat)
                        {
                            TransitionToClip(ClipAtkWait, true, awakened ? 1.15f : 1.0f, false, 0.18f, 0f);
                        }
                        else
                        {
                            TransitionToClip(ClipWait, true, 1.0f, false, 0.20f, 0f);
                        }
                    }
                }
            }

            // Advance playback timers & fire exact original NCSoft Lineage 2 AnimNotify_Sound timeline
            ClipData curData = pkg.Clips[m_curClip];
            float dur = curData.Duration;
            float prevNorm = m_justEnteredClip ? -0.001f : ((dur > 0.01f) ? Mathf.Clamp01(m_curTime / dur) : 0f);
            m_justEnteredClip = false;
            float rawNext = m_curTime + dt * m_curSpeed;
            bool wrapped = false;
            if (m_curLoop)
            {
                if (dur > 0.01f)
                {
                    if (rawNext >= dur) wrapped = true;
                    m_curTime = rawNext % dur;
                }
                else
                {
                    m_curTime = rawNext;
                }
            }
            else
            {
                m_curTime = (rawNext > dur) ? dur : rawNext;
            }
            float curNorm = (dur > 0.01f) ? Mathf.Clamp01(m_curTime / dur) : 0f;
            if (m_curClip != ClipDeath || !ZakenOriginalL2Audio.IsPlayingDeathTimeline)
            {
                bool engaged = (m_boss != null && m_boss.IsEngaged);
                ZakenOriginalL2Audio.PlayAnimNotifyRange(m_curClip, prevNorm, curNorm, wrapped, transform.position, engaged);
            }

            if (m_prevClip >= 0 && m_blendTimer < m_blendDuration)
            {
                m_blendTimer += dt;
                ClipData prevData = pkg.Clips[m_prevClip];
                m_prevTime += dt * m_prevSpeed;
                if (m_prevLoop && prevData.Duration > 0.01f) m_prevTime = m_prevTime % prevData.Duration;
                else if (m_prevTime > prevData.Duration) m_prevTime = prevData.Duration;
            }

            ApplyPoseImmediate();
        }

        private void ApplyPoseImmediate()
        {
            ParsedZakenPackage pkg = s_cachedPackage;
            if (pkg == null || m_bones == null) return;

            SampleClip(m_curClip, pkg.Clips[m_curClip], m_curTime, m_curLoop, m_curPosBuf, m_curRotBuf);

            float blendW = 1f;
            if (m_prevClip >= 0 && m_blendTimer < m_blendDuration && m_blendDuration > 0.001f)
            {
                blendW = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m_blendTimer / m_blendDuration));
                SampleClip(m_prevClip, pkg.Clips[m_prevClip], m_prevTime, m_prevLoop, m_prevPosBuf, m_prevRotBuf);
            }

            int nb = pkg.Bones.Length;
            if (blendW >= 0.999f)
            {
                for (int b = 0; b < nb; b++)
                {
                    Transform bt = m_bones[b];
                    if (bt == null) continue;
                    bt.localPosition = m_curPosBuf[b];
                    bt.localRotation = m_curRotBuf[b];
                }
            }
            else
            {
                for (int b = 0; b < nb; b++)
                {
                    Transform bt = m_bones[b];
                    if (bt == null) continue;
                    bt.localPosition = Vector3.Lerp(m_prevPosBuf[b], m_curPosBuf[b], blendW);
                    bt.localRotation = Quaternion.Slerp(m_prevRotBuf[b], m_curRotBuf[b], blendW);
                }
            }
        }

        private static void SampleClip(int clipIdx, ClipData clip, float timeSec, bool loop, Vector3[] outPos, Quaternion[] outRot)
        {
            float fFloat = timeSec * clip.Fps;
            int nb = clip.Tracks.Length;
            for (int b = 0; b < nb; b++)
            {
                TrackData td = clip.Tracks[b];
                int rc = td.Rots.Length;
                if (rc <= 1)
                {
                    outRot[b] = td.Rots[0];
                }
                else
                {
                    float rf = loop ? (fFloat % (rc - 1)) : Mathf.Clamp(fFloat, 0f, rc - 1);
                    if (rf < 0f) rf += (rc - 1);
                    int r0 = Mathf.Clamp((int)rf, 0, rc - 1);
                    int r1 = loop ? ((r0 + 1) % rc) : Mathf.Min(rc - 1, r0 + 1);
                    float rt = rf - r0;
                    outRot[b] = Quaternion.Slerp(td.Rots[r0], td.Rots[r1], rt);
                }

                int pc = td.Poss.Length;
                if (pc <= 1)
                {
                    outPos[b] = td.Poss[0];
                }
                else
                {
                    float pf = loop ? (fFloat % (pc - 1)) : Mathf.Clamp(fFloat, 0f, pc - 1);
                    if (pf < 0f) pf += (pc - 1);
                    int p0 = Mathf.Clamp((int)pf, 0, pc - 1);
                    int p1 = loop ? ((p0 + 1) % pc) : Mathf.Min(pc - 1, p0 + 1);
                    float pt = pf - p0;
                    outPos[b] = Vector3.Lerp(td.Poss[p0], td.Poss[p1], pt);
                }
            }

            // Tame spatk04's excessive 3.27m local vertical leap so Zaken clears ~1.45m cleanly without clipping upper-deck beams!
            if (clipIdx == ClipSpAtk04 && nb > 11 && outPos[11].y > 1.05f)
            {
                Vector3 hip = outPos[11];
                hip.y = 1.05f + (hip.y - 1.05f) * 0.48f;
                outPos[11] = hip;
            }
        }
    }
}
