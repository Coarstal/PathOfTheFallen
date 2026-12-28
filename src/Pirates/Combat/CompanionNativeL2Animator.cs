using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.Pirates
{
    public enum L2CompanionModelId
    {
        PirateZombieCaptain = 0,
        DollBlader = 1,
        PirateZombie = 2,
        ValeMaster = 3
    }

    /// <summary>
    /// Plays authentic Lineage 2 High Five skeletons, skinned meshes, dual weapons (Doll Knife),
    /// and native animation clips for all 4 Zaken companion models from ZakenCompanionsL2.bin.gz.
    /// Strict C# 5 compatible.
    /// </summary>
    public class CompanionNativeL2Animator : MonoBehaviour
    {
        public const string ResourceName = "ZakenCompanionsL2.bin.gz";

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

        private class WeaponMeshDef
        {
            public int AttachBoneIndex;
            public string MatKey;
            public Vector3[] Verts;
            public Vector3[] Norms;
            public Vector2[] Uvs;
            public int[] Tris;
            public Mesh CachedMesh;
        }

        private class CompanionModelData
        {
            public string Key;
            public float RootYOffset;
            public RestBoneDef[] Bones;
            public Vector3[] RestVerts;
            public Vector3[] RestNorms;
            public Vector2[] RestUvs;
            public BoneWeight[] Weights;
            public int[][] SubTris;
            public WeaponMeshDef[] Weapons;
            public ClipData[] Clips;
            public Dictionary<string, int> ClipIndexByName;
            public Mesh CachedMesh;
            public Material[] StandardMats;
            public Material[] VariantAMats;
        }

        private static CompanionModelData[] s_models;
        private static bool s_loadAttempted;
        private static readonly FieldInfo s_moveDirField = AccessTools.Field(typeof(Character), "m_moveDir");
        private static readonly FieldInfo s_eyeField = AccessTools.Field(typeof(Character), "m_eye");

        private CompanionModelData m_model;
        private L2CompanionModelId m_modelId;
        public L2CompanionModelId ModelId { get { return m_modelId; } }
        private Transform[] m_bones;
        private Character m_char;
        private ZNetView m_nview;
        private NaglfarCrewMember m_crew;
        private SalazarWaterRunner m_waterRunner;
        private CorsairCombatActor m_combatActor;

        private int m_curClip;
        private float m_curTime;
        private float m_curActionEndTime;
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

        private Vector3 m_lastSamplePos;
        private Transform m_lastRefFrame;
        private bool m_hasLastPos;
        private float m_smoothedSpeed;
        private bool m_wasInVanillaAttack;
        private bool m_deathStarted;
        private bool m_inWalkLocomotion;

        // Cached common clip indices
        private int m_clipWait;
        private int m_clipAtkWait;
        private int m_clipWalk;
        private int m_clipRun;
        private int m_clipDeath;
        private int m_clipAtk01;
        private int m_clipSpAtk01;
        private int m_clipSpAtk02;
        private int m_clipSocial01;
        private int m_clipCastLong;

        private static CompanionModelData[] LoadPackageOnce()
        {
            if (s_loadAttempted) return s_models;
            s_loadAttempted = true;

            try
            {
                Assembly asm = typeof(CompanionNativeL2Animator).Assembly;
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
                    PiratesModule.LogError("[CompanionsL2] Embedded resource not found: " + ResourceName);
                    return null;
                }

                byte[] raw;
                using (stream)
                using (GZipStream gz = new GZipStream(stream, CompressionMode.Decompress))
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] copyBuf = new byte[32768];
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
                    if (m0 != 'Z' || m1 != 'C' || m2 != 'L' || m3 != '2')
                    {
                        PiratesModule.LogError("[CompanionsL2] Invalid magic header in " + ResourceName);
                        return null;
                    }

                    int ver = br.ReadUInt16();
                    int modelCount = br.ReadUInt16();
                    CompanionModelData[] loaded = new CompanionModelData[modelCount];
                    const float invQ = 1.0f / 32767.0f;
                    const float invW = 1.0f / 65535.0f;

                    for (int m = 0; m < modelCount; m++)
                    {
                        CompanionModelData md = new CompanionModelData();
                        int klen = br.ReadByte();
                        md.Key = System.Text.Encoding.UTF8.GetString(br.ReadBytes(klen));
                        md.RootYOffset = br.ReadSingle();

                        int boneCount = br.ReadUInt16();
                        md.Bones = new RestBoneDef[boneCount];
                        for (int b = 0; b < boneCount; b++)
                        {
                            int nlen = br.ReadByte();
                            string bName = System.Text.Encoding.UTF8.GetString(br.ReadBytes(nlen));
                            int par = br.ReadInt16();
                            Vector3 lp = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                            Quaternion lr = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());

                            RestBoneDef rbd = new RestBoneDef();
                            rbd.Name = bName;
                            rbd.ParentIndex = par;
                            rbd.LocalPos = lp;
                            rbd.LocalRot = lr;
                            md.Bones[b] = rbd;
                        }

                        int tv = br.ReadInt32();
                        md.RestVerts = new Vector3[tv];
                        for (int v = 0; v < tv; v++) md.RestVerts[v] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        md.RestNorms = new Vector3[tv];
                        for (int v = 0; v < tv; v++) md.RestNorms[v] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        md.RestUvs = new Vector2[tv];
                        for (int v = 0; v < tv; v++) md.RestUvs[v] = new Vector2(br.ReadSingle(), br.ReadSingle());

                        md.Weights = new BoneWeight[tv];
                        for (int v = 0; v < tv; v++)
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
                                b0 = 0; w0 = 1f; b1 = 0; w1 = 0f; b2 = 0; w2 = 0f; b3 = 0; w3 = 0f;
                            }
                            BoneWeight bw = new BoneWeight();
                            bw.boneIndex0 = b0; bw.weight0 = w0;
                            bw.boneIndex1 = b1; bw.weight1 = w1;
                            bw.boneIndex2 = b2; bw.weight2 = w2;
                            bw.boneIndex3 = b3; bw.weight3 = w3;
                            md.Weights[v] = bw;
                        }

                        int subCount = br.ReadUInt16();
                        md.SubTris = new int[subCount][];
                        for (int s = 0; s < subCount; s++)
                        {
                            int tc = br.ReadInt32();
                            int[] tris = new int[tc];
                            for (int t = 0; t < tc; t++) tris[t] = br.ReadUInt16();
                            md.SubTris[s] = tris;
                        }

                        int wepCount = br.ReadUInt16();
                        md.Weapons = new WeaponMeshDef[wepCount];
                        for (int wi = 0; wi < wepCount; wi++)
                        {
                            WeaponMeshDef wd = new WeaponMeshDef();
                            wd.AttachBoneIndex = br.ReadInt16();
                            int mkLen = br.ReadByte();
                            wd.MatKey = System.Text.Encoding.UTF8.GetString(br.ReadBytes(mkLen));
                            int wv = br.ReadInt32();
                            wd.Verts = new Vector3[wv];
                            for (int v = 0; v < wv; v++) wd.Verts[v] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                            wd.Norms = new Vector3[wv];
                            for (int v = 0; v < wv; v++) wd.Norms[v] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                            wd.Uvs = new Vector2[wv];
                            for (int v = 0; v < wv; v++) wd.Uvs[v] = new Vector2(br.ReadSingle(), br.ReadSingle());
                            int wt = br.ReadInt32();
                            wd.Tris = new int[wt];
                            for (int t = 0; t < wt; t++) wd.Tris[t] = br.ReadUInt16();
                            md.Weapons[wi] = wd;
                        }

                        int clipCount = br.ReadUInt16();
                        md.Clips = new ClipData[clipCount];
                        md.ClipIndexByName = new Dictionary<string, int>(clipCount, StringComparer.OrdinalIgnoreCase);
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
                                    float lsq = qx * qx + qy * qy + qz * qz + qw * qw;
                                    if (lsq > 1e-6f)
                                    {
                                        float invL = 1.0f / Mathf.Sqrt(lsq);
                                        td.Rots[k] = new Quaternion(qx * invL, qy * invL, qz * invL, qw * invL);
                                    }
                                    else
                                    {
                                        td.Rots[k] = Quaternion.identity;
                                    }
                                }
                                if (rc == 0) td.Rots[0] = md.Bones[b].LocalRot;

                                int pc = br.ReadUInt16();
                                td.Poss = new Vector3[Math.Max(1, pc)];
                                for (int k = 0; k < pc; k++)
                                {
                                    td.Poss[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                                }
                                if (pc == 0) td.Poss[0] = md.Bones[b].LocalPos;

                                cd.Tracks[b] = td;
                            }

                            md.Clips[c] = cd;
                            if (!md.ClipIndexByName.ContainsKey(cName))
                            {
                                md.ClipIndexByName[cName] = c;
                            }
                        }

                        loaded[m] = md;
                    }

                    s_models = loaded;
                    PiratesModule.LogInfo(string.Format("[CompanionsL2] Loaded ZCL2 v{0}: {1} authentic L2 companion models.", ver, modelCount));
                    return s_models;
                }
            }
            catch (Exception ex)
            {
                PiratesModule.LogError("[CompanionsL2] Failed loading " + ResourceName + ": " + ex);
                return null;
            }
        }

        private static Mesh GetOrBuildModelMesh(CompanionModelData md)
        {
            if (md.CachedMesh != null) return md.CachedMesh;

            int nb = md.Bones.Length;
            Matrix4x4[] worldRest = new Matrix4x4[nb];
            Matrix4x4[] bindposes = new Matrix4x4[nb];
            for (int i = 0; i < nb; i++)
            {
                RestBoneDef def = md.Bones[i];
                Matrix4x4 loc = Matrix4x4.TRS(def.LocalPos, def.LocalRot, Vector3.one);
                if (def.ParentIndex >= 0 && def.ParentIndex < i)
                {
                    worldRest[i] = worldRest[def.ParentIndex] * loc;
                }
                else
                {
                    worldRest[i] = loc;
                }
                bindposes[i] = worldRest[i].inverse;
            }

            int vCnt = md.RestVerts.Length;
            Vector3[] verts = new Vector3[vCnt * 2];
            Vector3[] norms = new Vector3[vCnt * 2];
            Vector2[] uvs = new Vector2[vCnt * 2];
            BoneWeight[] weights = new BoneWeight[vCnt * 2];
            for (int v = 0; v < vCnt; v++)
            {
                verts[v] = md.RestVerts[v];
                verts[vCnt + v] = md.RestVerts[v];
                norms[v] = md.RestNorms[v];
                norms[vCnt + v] = -md.RestNorms[v];
                uvs[v] = md.RestUvs[v];
                uvs[vCnt + v] = md.RestUvs[v];
                weights[v] = md.Weights[v];
                weights[vCnt + v] = md.Weights[v];
            }

            Mesh m = new Mesh();
            m.name = "CompanionL2Mesh_" + md.Key;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.boneWeights = weights;
            m.bindposes = bindposes;
            m.subMeshCount = md.SubTris.Length;
            for (int s = 0; s < md.SubTris.Length; s++)
            {
                int[] src = md.SubTris[s];
                int tLen = src.Length;
                int[] dbl = new int[tLen * 2];
                for (int t = 0; t < tLen; t += 3)
                {
                    int i0 = src[t];
                    int i1 = src[t + 1];
                    int i2 = src[t + 2];
                    dbl[t] = i0;
                    dbl[t + 1] = i1;
                    dbl[t + 2] = i2;
                    dbl[tLen + t] = vCnt + i0;
                    dbl[tLen + t + 1] = vCnt + i2;
                    dbl[tLen + t + 2] = vCnt + i1;
                }
                m.SetTriangles(dbl, s);
            }
            m.RecalculateBounds();
            m.RecalculateTangents();
            md.CachedMesh = m;
            return m;
        }

        private static Material[] GetMaterialsForModel(L2CompanionModelId modelId, CompanionModelData md, bool variantA)
        {
            if (variantA && modelId == L2CompanionModelId.ValeMaster)
            {
                if (md.VariantAMats == null)
                {
                    md.VariantAMats = new Material[]
                    {
                        NaglfarGalleonBuilder.GetL2CompanionMaterial("vale_t00_a", true, true),
                        NaglfarGalleonBuilder.GetL2CompanionMaterial("vale_t01_a", true, true)
                    };
                }
                return md.VariantAMats;
            }

            if (md.StandardMats == null)
            {
                switch (modelId)
                {
                    case L2CompanionModelId.PirateZombieCaptain:
                        md.StandardMats = new Material[]
                        {
                            NaglfarGalleonBuilder.GetL2CompanionMaterial("cap_t00", true, false),
                            NaglfarGalleonBuilder.GetL2CompanionMaterial("cap_t01", true, false)
                        };
                        break;
                    case L2CompanionModelId.DollBlader:
                        md.StandardMats = new Material[]
                        {
                            NaglfarGalleonBuilder.GetL2CompanionMaterial("doll_t00", true, false),
                            NaglfarGalleonBuilder.GetL2CompanionMaterial("doll_t01", true, false)
                        };
                        break;
                    case L2CompanionModelId.PirateZombie:
                        md.StandardMats = new Material[]
                        {
                            NaglfarGalleonBuilder.GetL2CompanionMaterial("zom_t00", true, false),
                            NaglfarGalleonBuilder.GetL2CompanionMaterial("zom_t01", false, false)
                        };
                        break;
                    case L2CompanionModelId.ValeMaster:
                    default:
                        md.StandardMats = new Material[]
                        {
                            NaglfarGalleonBuilder.GetL2CompanionMaterial("vale_t00", true, false),
                            NaglfarGalleonBuilder.GetL2CompanionMaterial("vale_t01", true, false)
                        };
                        break;
                }
            }
            return md.StandardMats;
        }

        private static Mesh GetOrBuildWeaponMesh(WeaponMeshDef wd)
        {
            if (wd.CachedMesh != null) return wd.CachedMesh;
            int vCnt = wd.Verts.Length;
            Vector3[] verts = new Vector3[vCnt * 2];
            Vector3[] norms = new Vector3[vCnt * 2];
            Vector2[] uvs = new Vector2[vCnt * 2];
            for (int v = 0; v < vCnt; v++)
            {
                verts[v] = wd.Verts[v];
                verts[vCnt + v] = wd.Verts[v];
                norms[v] = wd.Norms[v];
                norms[vCnt + v] = -wd.Norms[v];
                uvs[v] = wd.Uvs[v];
                uvs[vCnt + v] = wd.Uvs[v];
            }
            int tLen = wd.Tris.Length;
            int[] dbl = new int[tLen * 2];
            for (int t = 0; t < tLen; t += 3)
            {
                int i0 = wd.Tris[t];
                int i1 = wd.Tris[t + 1];
                int i2 = wd.Tris[t + 2];
                dbl[t] = i0;
                dbl[t + 1] = i1;
                dbl[t + 2] = i2;
                dbl[tLen + t] = vCnt + i0;
                dbl[tLen + t + 1] = vCnt + i2;
                dbl[tLen + t + 2] = vCnt + i1;
            }
            Mesh m = new Mesh();
            m.name = "CompanionL2Wep_" + wd.MatKey;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = dbl;
            m.RecalculateBounds();
            m.RecalculateTangents();
            wd.CachedMesh = m;
            return m;
        }

        public static bool SetupOnCrew(
            GameObject crewGo,
            L2CompanionModelId modelId,
            bool useVariantASkin,
            out Transform spellOriginOut)
        {
            spellOriginOut = null;
            if (crewGo == null) return false;

            // Tune capsule collider cleanly even on headless servers (height <= 1.84m fits cabin door & stairs!)
            CapsuleCollider cap = crewGo.GetComponent<CapsuleCollider>();
            if (cap != null)
            {
                switch (modelId)
                {
                    case L2CompanionModelId.PirateZombieCaptain:
                        cap.height = 1.82f; cap.radius = 0.42f; cap.center = new Vector3(0f, 0.91f, 0f);
                        break;
                    case L2CompanionModelId.DollBlader:
                        cap.height = 1.28f; cap.radius = 0.30f; cap.center = new Vector3(0f, 0.64f, 0f);
                        break;
                    case L2CompanionModelId.PirateZombie:
                        cap.height = 1.78f; cap.radius = 0.34f; cap.center = new Vector3(0f, 0.89f, 0f);
                        break;
                    case L2CompanionModelId.ValeMaster:
                        cap.height = 1.84f; cap.radius = 0.38f; cap.center = new Vector3(0f, 0.92f, 0f);
                        break;
                }
            }

            // Raise LOS eye point so short 1.28m DollBladers see over cannons/barrels/stairs cleanly
            Character chEye = crewGo.GetComponent<Character>();
            if (chEye != null && s_eyeField != null)
            {
                Transform eyeTr = crewGo.transform.Find("L2CompanionEyePoint");
                if (eyeTr == null)
                {
                    GameObject eyeGo = new GameObject("L2CompanionEyePoint");
                    eyeTr = eyeGo.transform;
                    eyeTr.SetParent(crewGo.transform, false);
                }
                eyeTr.localPosition = new Vector3(0f, 1.48f, 0f);
                eyeTr.localRotation = Quaternion.identity;
                s_eyeField.SetValue(chEye, eyeTr);
            }

            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                return false;
            }

            CompanionModelData[] all = LoadPackageOnce();
            int idx = (int)modelId;
            if (all == null || idx < 0 || idx >= all.Length || all[idx] == null) return false;
            CompanionModelData md = all[idx];

            // Disable vanilla LevelEffects so 1* star level never tints or scales the authentic L2 mesh!
            LevelEffects[] les = crewGo.GetComponentsInChildren<LevelEffects>(true);
            for (int i = 0; i < les.Length; i++)
            {
                if (les[i] != null) les[i].enabled = false;
            }

            VisEquipment ve = crewGo.GetComponent<VisEquipment>();
            SkinnedMeshRenderer targetSmr = (ve != null && ve.m_bodyModel != null) ? ve.m_bodyModel : null;
            if (targetSmr == null)
            {
                SkinnedMeshRenderer[] allSmrs = crewGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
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

            Renderer[] allRends = crewGo.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < allRends.Length; i++)
            {
                Renderer r = allRends[i];
                if (r == null || r == targetSmr) continue;
                SkinnedMeshRenderer oldS = r as SkinnedMeshRenderer;
                if (oldS != null) oldS.sharedMesh = null;
                r.enabled = false;
            }
            if (oldHandR != null) DisableAllChildRenderers(oldHandR);
            if (oldHandL != null) DisableAllChildRenderers(oldHandL);

            Transform existingRig = crewGo.transform.Find("CompanionL2RigRoot");
            if (existingRig != null) UnityEngine.Object.DestroyImmediate(existingRig.gameObject);

            GameObject rigRootGo = new GameObject("CompanionL2RigRoot");
            Transform rigRoot = rigRootGo.transform;
            rigRoot.SetParent(crewGo.transform, false);
            rigRoot.localPosition = new Vector3(0f, md.RootYOffset, 0f);
            rigRoot.localRotation = Quaternion.identity;
            rigRoot.localScale = Vector3.one;

            GameObject visLightGo = new GameObject("CompanionVisibilityLight");
            visLightGo.transform.SetParent(rigRoot, false);
            visLightGo.transform.localPosition = new Vector3(0f, 1.25f, 0.42f);
            Light visLight = visLightGo.AddComponent<Light>();
            visLight.type = LightType.Point;
            visLight.color = new Color(0.84f, 0.94f, 0.88f, 1f);
            visLight.range = 2.15f;
            visLight.intensity = 0.18f;
            visLight.shadows = LightShadows.None;

            targetSmr.transform.SetParent(rigRoot, false);
            targetSmr.transform.localPosition = Vector3.zero;
            targetSmr.transform.localRotation = Quaternion.identity;
            targetSmr.transform.localScale = Vector3.one;

            int nb = md.Bones.Length;
            Transform[] boneTrs = new Transform[nb];
            for (int i = 0; i < nb; i++)
            {
                RestBoneDef def = md.Bones[i];
                GameObject bg = new GameObject("L2C_" + def.Name);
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

            Mesh bodyMesh = GetOrBuildModelMesh(md);
            Material[] mats = GetMaterialsForModel(modelId, md, useVariantASkin);

            targetSmr.gameObject.SetActive(true);
            targetSmr.bones = boneTrs;
            targetSmr.rootBone = boneTrs[0];
            targetSmr.sharedMesh = bodyMesh;
            targetSmr.sharedMaterials = mats;
            targetSmr.localBounds = new Bounds(new Vector3(0f, 1.15f, 0f), new Vector3(3.4f, 3.6f, 3.4f));
            targetSmr.updateWhenOffscreen = true;
            targetSmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            targetSmr.receiveShadows = true;
            targetSmr.enabled = true;

            // Attach canonical L2 weapons (Doll Blader dual Doll Knives) directly to bone sockets
            if (md.Weapons != null)
            {
                for (int wi = 0; wi < md.Weapons.Length; wi++)
                {
                    WeaponMeshDef wd = md.Weapons[wi];
                    if (wd == null || wd.AttachBoneIndex < 0 || wd.AttachBoneIndex >= boneTrs.Length) continue;
                    GameObject wg = new GameObject("L2C_Weapon_" + wi);
                    wg.transform.SetParent(boneTrs[wd.AttachBoneIndex], false);
                    wg.transform.localPosition = Vector3.zero;
                    wg.transform.localRotation = Quaternion.identity;
                    wg.transform.localScale = Vector3.one;

                    MeshFilter mf = wg.AddComponent<MeshFilter>();
                    mf.sharedMesh = GetOrBuildWeaponMesh(wd);
                    MeshRenderer mr = wg.AddComponent<MeshRenderer>();
                    Material wm = NaglfarGalleonBuilder.GetL2CompanionMaterial(wd.MatKey, true, false);
                    if (wm != null) mr.sharedMaterial = wm;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    mr.receiveShadows = true;
                }
            }

            // Spell origin & ember light for Vale Master (Variant _a = 1* Magma Necromancer)
            if (modelId == L2CompanionModelId.ValeMaster)
            {
                Transform existingMuz = crewGo.transform.Find("ValeSpellMuzzle");
                if (existingMuz == null)
                {
                    GameObject muzGo = new GameObject("ValeSpellMuzzle");
                    muzGo.transform.SetParent(crewGo.transform, false);
                    muzGo.transform.localPosition = new Vector3(0f, 1.48f, 0.55f);
                    existingMuz = muzGo.transform;
                }
                spellOriginOut = existingMuz;

                if (useVariantASkin && crewGo.transform.Find("ValeMagmaGlowLight") == null)
                {
                    GameObject lg = new GameObject("ValeMagmaGlowLight");
                    lg.transform.SetParent(crewGo.transform, false);
                    lg.transform.localPosition = new Vector3(0f, 1.15f, 0.25f);
                    Light l = lg.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1.0f, 0.38f, 0.10f, 1f);
                    l.range = 4.0f;
                    l.intensity = 0.58f;
                    l.shadows = LightShadows.None;
                }
            }

            CompanionNativeL2Animator anim = crewGo.GetComponent<CompanionNativeL2Animator>();
            if (anim == null) anim = crewGo.AddComponent<CompanionNativeL2Animator>();
            anim.Initialize(modelId, md, boneTrs);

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

        private int FindClip(CompanionModelData md, string name, int fallback)
        {
            int idx;
            if (md.ClipIndexByName != null && md.ClipIndexByName.TryGetValue(name, out idx))
            {
                return idx;
            }
            return fallback;
        }

        private void Initialize(L2CompanionModelId modelId, CompanionModelData md, Transform[] bones)
        {
            m_modelId = modelId;
            m_model = md;
            m_bones = bones;
            m_char = GetComponent<Character>();
            m_nview = GetComponent<ZNetView>();
            m_crew = GetComponent<NaglfarCrewMember>();
            m_waterRunner = GetComponent<SalazarWaterRunner>();
            m_combatActor = GetComponent<CorsairCombatActor>();

            m_clipWait = FindClip(md, "wait", 0);
            m_clipAtkWait = FindClip(md, "atkwait", m_clipWait);
            m_clipWalk = FindClip(md, "walk", m_clipWait);
            m_clipRun = FindClip(md, "run", m_clipWalk);
            m_clipDeath = FindClip(md, "death", m_clipWait);
            m_clipAtk01 = FindClip(md, "atk01", m_clipAtkWait);
            m_clipSpAtk01 = FindClip(md, "spatk01", m_clipAtk01);
            m_clipSpAtk02 = FindClip(md, "spatk02", m_clipSpAtk01);
            m_clipSocial01 = FindClip(md, "social01", m_clipAtkWait);
            m_clipCastLong = FindClip(md, "castlong", m_clipSpAtk01);

            int nb = bones.Length;
            m_curPosBuf = new Vector3[nb];
            m_curRotBuf = new Quaternion[nb];
            m_prevPosBuf = new Vector3[nb];
            m_prevRotBuf = new Quaternion[nb];

            m_curClip = m_clipWait;
            m_curTime = UnityEngine.Random.Range(0f, md.Clips[m_clipWait].Duration);
            m_curActionEndTime = md.Clips[m_clipWait].Duration;
            m_curLoop = true;
            m_curSpeed = 1.0f;
            m_curIsAction = false;
            m_prevClip = -1;
            m_blendTimer = m_blendDuration;
            m_deathStarted = false;
            m_inWalkLocomotion = false;
            m_hasLastPos = false;

            ApplyPoseImmediate();
        }

        private Transform ResolveReferenceFrame()
        {
            if (m_waterRunner != null && (m_waterRunner.IsOnOpenWater || m_waterRunner.IsLeapingOrPending))
            {
                return null;
            }
            if (m_waterRunner != null && m_waterRunner.IsBoardedOnBoat && m_crew != null)
            {
                Ship assigned = m_crew.GetAssignedBoat();
                if (assigned != null) return assigned.transform;
            }
            NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
            if (ship != null) return ship.transform;
            return null;
        }

        private static Vector3 SampleHorizontalInFrame(Transform refFrame, Vector3 worldPos)
        {
            if (refFrame == null) return worldPos;
            Vector3 fwd = refFrame.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            else fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 rel = worldPos - refFrame.position;
            return new Vector3(Vector3.Dot(rel, right), rel.y, Vector3.Dot(rel, fwd));
        }

        public void PlayActionForCorsairMove(CorsairActionId act, float desiredDuration)
        {
            if (m_model == null) return;
            bool isDoll = (m_modelId == L2CompanionModelId.DollBlader);
            bool isPirateZombie = (m_modelId == L2CompanionModelId.PirateZombie);
            switch (act)
            {
                case CorsairActionId.None:
                case CorsairActionId.CrossbowReload:
                    m_curIsAction = false;
                    return;
                case CorsairActionId.CrossbowFire:
                    return;
                case CorsairActionId.EvasiveBackstep:
                    m_curIsAction = false;
                    TransitionToClip(m_clipWalk, true, 1.05f, false, 0.08f, 0f);
                    return;
                case CorsairActionId.CrossbowAim:
                    PlayOneShotClipSpan(m_clipSpAtk01, desiredDuration + 1.13f, 0.55f, 0.25f);
                    return;
                case CorsairActionId.AnchorSlam:
                    PlayOneShotClipSpan(m_clipSpAtk01, desiredDuration, 0.65f, 0.35f);
                    return;
                case CorsairActionId.AnchorCleave:
                    PlayOneShotClipSpan(m_clipSpAtk02, desiredDuration, 0.85f, 0.35f);
                    return;
                case CorsairActionId.FencingLunge:
                    if (isDoll) PlayOneShotClipSpan(m_clipSpAtk01, desiredDuration, 0.24f, 0.55f);
                    else PlayOneShotClipSpan(m_clipSpAtk01, desiredDuration, 0.55f, 0.45f);
                    return;
                case CorsairActionId.HookSweep:
                    if (isDoll) PlayOneShotClipSpan(m_clipSpAtk02, desiredDuration, 1.05f, 0.15f);
                    else PlayOneShotClipSpan(m_clipSpAtk02, desiredDuration, 0.55f, 0.45f);
                    return;
                case CorsairActionId.ParryStance:
                    PlayOneShotClipSpan(m_clipSocial01, desiredDuration, 0f, 0f);
                    return;
                case CorsairActionId.ParryRiposte:
                    PlayOneShotClipSpan(m_clipAtk01, desiredDuration, 0.72f, 0.10f);
                    return;
                case CorsairActionId.CrewBasicSlash:
                case CorsairActionId.FencingCombo:
                case CorsairActionId.CannoneerMelee:
                default:
                    if (isDoll) PlayOneShotClipSpan(m_clipAtk01, desiredDuration, 0.18f, 0.12f);
                    else if (isPirateZombie) PlayOneShotClipSpan(m_clipAtk01, desiredDuration, 0.48f, 0.08f);
                    else PlayOneShotClipSpan(m_clipAtk01, desiredDuration, 0.42f, 0.08f);
                    return;
            }
        }

        public void PlayCannonIgniteGesture()
        {
            if (m_model == null) return;
            PlayOneShotClipSpan(m_clipCastLong, 1.15f, 0f, 0f);
        }

        private void PlayOneShotClipSpan(int clipIdx, float desiredDuration, float startTimeSec, float endTrimSec)
        {
            if (m_model == null || clipIdx < 0 || clipIdx >= m_model.Clips.Length) return;
            float clipDur = m_model.Clips[clipIdx].Duration;
            float clampedStart = Mathf.Clamp(startTimeSec, 0f, Mathf.Max(0f, clipDur - 0.10f));
            float clampedEnd = Mathf.Clamp(clipDur - Mathf.Max(0f, endTrimSec), clampedStart + 0.10f, clipDur);
            float playSpan = Mathf.Max(0.10f, clampedEnd - clampedStart);
            float speed = (desiredDuration > 0.08f)
                ? Mathf.Clamp(playSpan / desiredDuration, 0.42f, 2.15f)
                : 1.0f;
            m_curActionEndTime = clampedEnd;
            TransitionToClip(clipIdx, false, speed, true, 0.10f, clampedStart);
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
        }

        private void LateUpdate()
        {
            if (m_model == null || m_bones == null || m_bones.Length < m_model.Bones.Length) return;

            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.08f);

            Transform refFrame = ResolveReferenceFrame();
            Vector3 samplePos = SampleHorizontalInFrame(refFrame, transform.position);
            float horizSpd = 0f;
            if (m_hasLastPos && m_lastRefFrame == refFrame && dt > 0.0005f)
            {
                Vector3 d = samplePos - m_lastSamplePos;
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
            m_lastSamplePos = samplePos;
            m_lastRefFrame = refFrame;
            m_hasLastPos = true;
            float lerpRate = (horizSpd < 0.05f) ? 16f : 10f;
            m_smoothedSpeed = Mathf.Lerp(m_smoothedSpeed, horizSpd, Mathf.Clamp01(dt * lerpRate));

            if (m_char != null && m_char.IsDead())
            {
                m_inWalkLocomotion = false;
                if (!m_deathStarted)
                {
                    m_deathStarted = true;
                    m_curActionEndTime = m_model.Clips[m_clipDeath].Duration;
                    TransitionToClip(m_clipDeath, false, 1.0f, true, 0.12f, 0f);
                }
            }
            else if (m_waterRunner != null && m_waterRunner.IsLeapingOrPending)
            {
                m_curIsAction = false;
                m_inWalkLocomotion = false;
                TransitionToClip(m_clipRun, true, 1.25f, false, 0.10f, 0f);
            }
            else if (m_combatActor == null || !m_combatActor.IsBusyInCustomAction)
            {
                bool inVanAtk = (m_char != null && m_char.InAttack());
                if (inVanAtk && !m_wasInVanillaAttack)
                {
                    PlayOneShotClipSpan(m_clipAtk01, 1.75f, 0.42f, 0.08f);
                }
                m_wasInVanillaAttack = inVanAtk;

                if (m_curIsAction && !m_curLoop)
                {
                    float cDur = (m_curActionEndTime > 0.05f) ? m_curActionEndTime : m_model.Clips[m_curClip].Duration;
                    if (m_curTime >= cDur - 0.01f)
                    {
                        m_curIsAction = false;
                    }
                }

                if (!m_curIsAction)
                {
                    if (m_smoothedSpeed > 0.40f) m_inWalkLocomotion = true;
                    else if (m_smoothedSpeed < 0.24f) m_inWalkLocomotion = false;

                    if (m_smoothedSpeed > 2.90f)
                    {
                        m_inWalkLocomotion = false;
                        TransitionToClip(m_clipRun, true, Mathf.Clamp(m_smoothedSpeed / 4.2f, 0.85f, 1.45f), false, 0.16f, 0f);
                    }
                    else if (m_inWalkLocomotion)
                    {
                        TransitionToClip(m_clipWalk, true, Mathf.Clamp(m_smoothedSpeed / 1.85f, 0.78f, 1.40f), false, 0.16f, 0f);
                    }
                    else
                    {
                        NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
                        bool combatReady = (ship != null && ship.HasPlayerOnboard()) ||
                                           (m_waterRunner != null && (m_waterRunner.IsOnOpenWater || m_waterRunner.IsBoardedOnBoat)) ||
                                           (m_crew != null && m_crew.IsPenaltyBarrelSpawn);
                        TransitionToClip(combatReady ? m_clipAtkWait : m_clipWait, true, 1.0f, false, 0.18f, 0f);
                    }
                }
            }
            else
            {
                if (m_curIsAction && !m_curLoop)
                {
                    float cDur = (m_curActionEndTime > 0.05f) ? m_curActionEndTime : m_model.Clips[m_curClip].Duration;
                    if (m_curTime >= cDur - 0.01f)
                    {
                        m_curIsAction = false;
                    }
                }

                if (!m_curIsAction)
                {
                    if (m_smoothedSpeed > 0.40f) m_inWalkLocomotion = true;
                    else if (m_smoothedSpeed < 0.24f) m_inWalkLocomotion = false;

                    if (m_smoothedSpeed > 2.90f)
                    {
                        m_inWalkLocomotion = false;
                        TransitionToClip(m_clipRun, true, Mathf.Clamp(m_smoothedSpeed / 4.2f, 0.85f, 1.45f), false, 0.16f, 0f);
                    }
                    else if (m_inWalkLocomotion)
                    {
                        TransitionToClip(m_clipWalk, true, Mathf.Clamp(m_smoothedSpeed / 1.85f, 0.78f, 1.40f), false, 0.16f, 0f);
                    }
                    else
                    {
                        NaglfarShipController ship = NaglfarWorldDirector.ActiveShip;
                        bool combatReady = (ship != null && ship.HasPlayerOnboard()) ||
                                           (m_waterRunner != null && (m_waterRunner.IsOnOpenWater || m_waterRunner.IsBoardedOnBoat)) ||
                                           (m_crew != null && m_crew.IsPenaltyBarrelSpawn);
                        TransitionToClip(combatReady ? m_clipAtkWait : m_clipWait, true, 1.0f, false, 0.18f, 0f);
                    }
                }
            }

            ClipData curData = m_model.Clips[m_curClip];
            float dur = curData.Duration;
            float nextT = m_curTime + dt * m_curSpeed;
            if (m_curLoop)
            {
                m_curTime = (dur > 0.01f) ? (nextT % dur) : nextT;
            }
            else
            {
                m_curTime = (nextT > dur) ? dur : nextT;
            }

            if (m_prevClip >= 0 && m_blendTimer < m_blendDuration)
            {
                m_blendTimer += dt;
                ClipData prevData = m_model.Clips[m_prevClip];
                m_prevTime += dt * m_prevSpeed;
                if (m_prevLoop && prevData.Duration > 0.01f) m_prevTime = m_prevTime % prevData.Duration;
                else if (m_prevTime > prevData.Duration) m_prevTime = prevData.Duration;
            }

            ApplyPoseImmediate();
        }

        private void ApplyPoseImmediate()
        {
            if (m_model == null || m_bones == null) return;

            SampleClip(m_model.Clips[m_curClip], m_curTime, m_curLoop, m_curPosBuf, m_curRotBuf);

            float blendW = 1f;
            if (m_prevClip >= 0 && m_blendTimer < m_blendDuration && m_blendDuration > 0.001f)
            {
                blendW = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m_blendTimer / m_blendDuration));
                SampleClip(m_model.Clips[m_prevClip], m_prevTime, m_prevLoop, m_prevPosBuf, m_prevRotBuf);
            }

            int nb = m_model.Bones.Length;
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

        private static void SampleClip(ClipData clip, float timeSec, bool loop, Vector3[] outPos, Quaternion[] outRot)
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
                    outRot[b] = Quaternion.Slerp(td.Rots[r0], td.Rots[r1], rf - r0);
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
                    outPos[b] = Vector3.Lerp(td.Poss[p0], td.Poss[p1], pf - p0);
                }
            }
        }
    }
}
