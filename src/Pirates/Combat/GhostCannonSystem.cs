using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FinalMod.Pirates
{
    /// <summary>
    /// Realistic Naval Broadside Artillery System (v1.3.0):
    /// - Each of Naglfar's 4 hollow-bored iron cannons fires ONLY if its assigned torch-bearing Cursed Cannoneer is alive!
    /// - Staggered cascade broadside (~0.26s delay between guns):
    ///     1. 0.22s sizzling orange fuse sparks at the breech touchhole + Cannoneer torch ignition swing.
    ///     2. Blinding fiery muzzle flash + dynamic Point Light, shower of burning powder embers, massive billowing black-powder gunsmoke cloud,
    ///        thunderous 44.1 kHz naval cannon roar, and physical 0.68m wheeled-carriage recoil + roll-out!
    /// - Heavy forged cast-iron cannonball (~0.35m) with scorching hot powder residue, dense smoke trail, sparks, incoming air whistle,
    ///   and fast flat naval trajectory (~3.2-5.2m arc height, ZERO glowing cyan water circle!).
    /// - Live SphereCast direct hull/player hit detection:
    ///     * Water miss -> 6.5m surging white-foam water geyser column, spray droplets & surface foam wave.
    ///     * Boat hit -> 3D tumbling dark-oak wood splinters, hot iron sparks, timber crunch audio, visceral physical lateral/roll hull impulse
    ///       (safely capped against capsizing), and hull damage clamped at the 15% HP survival floor!
    /// - Strictly ZERO camera shake.
    /// </summary>
    public static class GhostCannonSystem
    {
        public const string RpcCannonShot = "PotF_ZakenShip_CannonShotV2";
        public const short CannonHitVariant = 947;

        public const float MinBroadsideRadius = 32.0f;
        public const float MinBroadsideLateralX = 23.5f;
        public const float MinBroadsideAngleDeg = 50.0f;
        public const float MaxBroadsideAngleDeg = 130.0f;

        private const float FuseLeadSeconds = 0.22f;
        private const float CascadeStaggerSeconds = 0.26f;
        private const int BallPoolSize = 8;
        private const int FlashPoolSize = 6;
        private const int BoxPoolSize = 96;

        private class PooledBallRig
        {
            public GameObject Root;
            public Transform HotCore;
            public bool InUse;
        }

        private class PooledFlashRig
        {
            public GameObject Root;
            public Light FlashLight;
            public ParticleSystem MuzzleFirePs;
            public ParticleSystem GunsmokeJetPs;
            public bool Active;
            public float Age;
            public float Lifetime;
        }

        private class PooledBoxNode
        {
            public GameObject Go;
            public Transform Tf;
            public MeshRenderer Renderer;
            public bool Active;
            public int Kind; // 1 = SparkEmber, 3 = WoodSplinter
            public Vector3 Velocity;
            public Vector3 AngularVel;
            public float Gravity;
            public float Drag;
            public float Age;
            public float Lifetime;
            public Vector3 StartScale;
            public Vector3 EndScale;
        }

        private class ActiveShot
        {
            public int SideSign;
            public int GunIndex;
            public Vector3 StartPos;
            public Vector3 BarrelDir;
            public Vector3 TouchholePos;
            public Vector3 ImpactPos;
            public float FuseRemaining;
            public bool FuseStarted;
            public bool Fired;
            public bool WhistlePlayed;
            public float Elapsed;
            public float Duration;
            public float ArcHeight;
            public float PlayerDmg;
            public float BoatDmg;
            public bool ServerAuthority;
            public PooledBallRig BallRig;
            public Vector3 PrevBallPos;
            public float SmokeEmitTimer;
            public float SparkEmitTimer;
        }

        private static bool s_rpcsRegistered;
        private static bool s_poolsBuilt;
        private static readonly List<ActiveShot> s_shots = new List<ActiveShot>(16);
        private static PooledBallRig[] s_ballPool;
        private static PooledFlashRig[] s_flashPool;
        private static int s_flashCursor;
        private static PooledBoxNode[] s_boxPool;
        private static int s_boxCursor;
        private static readonly RaycastHit[] s_ballCastHits = new RaycastHit[16];
        private static readonly FieldInfo s_wntNviewField = AccessTools.Field(typeof(WearNTear), "m_nview");

        private static Material s_castIronBallMat;
        private static Material s_hotResidueMat;
        private static Material s_muzzleFlameMat;
        private static Material s_emberSparkMat;
        private static Material s_gunsmokeParticleMat;
        private static Material s_muzzleFireParticleMat;
        private static Material s_oakSplinterMat;
        private static Texture2D s_gunsmokeSheetTex;
        private static Texture2D s_muzzleFireTex;
        private static int s_smokeSheetTiles = 2;
        private static ParticleSystem s_worldSmokeEmitterPs;
        private static Mesh s_sharedUnitBoxMesh;
        private static Mesh s_sharedUnitSphereMesh;

        public static void Init()
        {
            s_rpcsRegistered = false;
            ClearAllShotsAndVfx();
        }

        public static void PrewarmPools()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            EnsureArtilleryMaterials();
            EnsureArtilleryPools();
        }

        public static void Shutdown()
        {
            ClearAllShotsAndVfx();
            DestroyArtilleryPools();
            s_rpcsRegistered = false;
            s_castIronBallMat = null;
            s_hotResidueMat = null;
            s_muzzleFlameMat = null;
            s_emberSparkMat = null;
            s_gunsmokeParticleMat = null;
            s_muzzleFireParticleMat = null;
            s_oakSplinterMat = null;
            if (s_gunsmokeSheetTex != null)
            {
                UnityEngine.Object.Destroy(s_gunsmokeSheetTex);
                s_gunsmokeSheetTex = null;
            }
            if (s_muzzleFireTex != null)
            {
                UnityEngine.Object.Destroy(s_muzzleFireTex);
                s_muzzleFireTex = null;
            }
            if (s_sharedUnitBoxMesh != null)
            {
                UnityEngine.Object.Destroy(s_sharedUnitBoxMesh);
                s_sharedUnitBoxMesh = null;
            }
            if (s_sharedUnitSphereMesh != null)
            {
                UnityEngine.Object.Destroy(s_sharedUnitSphereMesh);
                s_sharedUnitSphereMesh = null;
            }
        }

        private static void EnsureSharedUnitMeshes()
        {
            if (s_sharedUnitBoxMesh == null)
            {
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tmp.SetActive(false);
                Mesh src = tmp.GetComponent<MeshFilter>().sharedMesh;
                s_sharedUnitBoxMesh = UnityEngine.Object.Instantiate(src);
                s_sharedUnitBoxMesh.name = "Naglfar_SharedArtilleryBox";
                s_sharedUnitBoxMesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
                int vc = s_sharedUnitBoxMesh.vertexCount;
                Color32[] blk = new Color32[vc];
                Vector2[] zUv2 = new Vector2[vc];
                Color32 c0 = new Color32(0, 0, 0, 255);
                for (int i = 0; i < vc; i++) blk[i] = c0;
                s_sharedUnitBoxMesh.colors32 = blk;
                s_sharedUnitBoxMesh.uv2 = zUv2;
                UnityEngine.Object.DestroyImmediate(tmp);
            }
            if (s_sharedUnitSphereMesh == null)
            {
                GameObject tmpS = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                tmpS.SetActive(false);
                Mesh srcS = tmpS.GetComponent<MeshFilter>().sharedMesh;
                s_sharedUnitSphereMesh = UnityEngine.Object.Instantiate(srcS);
                s_sharedUnitSphereMesh.name = "Naglfar_SharedArtillerySphere";
                s_sharedUnitSphereMesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
                int vc = s_sharedUnitSphereMesh.vertexCount;
                Color32[] blk = new Color32[vc];
                Vector2[] zUv2 = new Vector2[vc];
                Color32 c0 = new Color32(0, 0, 0, 255);
                for (int i = 0; i < vc; i++) blk[i] = c0;
                s_sharedUnitSphereMesh.colors32 = blk;
                s_sharedUnitSphereMesh.uv2 = zUv2;
                UnityEngine.Object.DestroyImmediate(tmpS);
            }
        }

        private static GameObject CreateStaticMeshChild(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private static void EnsureArtilleryPools()
        {
            if (s_poolsBuilt || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            EnsureArtilleryMaterials();
            EnsureSharedUnitMeshes();

            s_ballPool = new PooledBallRig[BallPoolSize];
            for (int i = 0; i < BallPoolSize; i++)
            {
                GameObject ball = CreateStaticMeshChild(null, "Naglfar_PooledCannonball_" + i, s_sharedUnitSphereMesh,
                    Vector3.zero, Vector3.zero, Vector3.one * 0.35f, s_castIronBallMat);
                ball.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(ball);

                GameObject slag = CreateStaticMeshChild(ball.transform, "HotPowderSlag", s_sharedUnitSphereMesh,
                    new Vector3(0f, 0f, -0.18f), Vector3.zero, new Vector3(1.16f, 1.16f, 1.38f), s_hotResidueMat);

                PooledBallRig rig = new PooledBallRig();
                rig.Root = ball;
                rig.HotCore = slag.transform;
                rig.InUse = false;
                s_ballPool[i] = rig;
            }

            if (s_worldSmokeEmitterPs == null)
            {
                GameObject wgo = new GameObject("Naglfar_WorldGunsmokeEmitter");
                UnityEngine.Object.DontDestroyOnLoad(wgo);
                s_worldSmokeEmitterPs = BuildGunsmokeParticleSystem(wgo, false);
                s_worldSmokeEmitterPs.Play(true);
            }

            s_flashPool = new PooledFlashRig[FlashPoolSize];
            for (int i = 0; i < FlashPoolSize; i++)
            {
                GameObject flashRoot = new GameObject("Naglfar_PooledMuzzleBlast_" + i);
                flashRoot.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(flashRoot);

                // ForceVertex + compact 7.5m range so muzzle flash warms nearby smoke/gunport WITHOUT triggering per-pixel multipass redraw!
                Light pt = flashRoot.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.renderMode = LightRenderMode.ForceVertex;
                pt.color = new Color(1.0f, 0.56f, 0.18f, 1f);
                pt.range = 7.5f;
                pt.intensity = 3.2f;
                pt.shadows = LightShadows.None;

                GameObject fireGo = new GameObject("MuzzleFirePs");
                fireGo.transform.SetParent(flashRoot.transform, false);
                ParticleSystem firePs = BuildMuzzleFireParticleSystem(fireGo);

                GameObject smokeGo = new GameObject("GunsmokeJetPs");
                smokeGo.transform.SetParent(flashRoot.transform, false);
                ParticleSystem smokePs = BuildGunsmokeParticleSystem(smokeGo, true);

                PooledFlashRig frig = new PooledFlashRig();
                frig.Root = flashRoot;
                frig.FlashLight = pt;
                frig.MuzzleFirePs = firePs;
                frig.GunsmokeJetPs = smokePs;
                frig.Active = false;
                s_flashPool[i] = frig;
            }
            s_flashCursor = 0;

            s_boxPool = new PooledBoxNode[BoxPoolSize];
            for (int i = 0; i < BoxPoolSize; i++)
            {
                GameObject go = CreateStaticMeshChild(null, "Naglfar_PooledArtilleryVfx_" + i, s_sharedUnitBoxMesh,
                    Vector3.zero, Vector3.zero, Vector3.one, s_emberSparkMat);
                go.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(go);

                PooledBoxNode node = new PooledBoxNode();
                node.Go = go;
                node.Tf = go.transform;
                node.Renderer = go.GetComponent<MeshRenderer>();
                node.Active = false;
                s_boxPool[i] = node;
            }
            s_boxCursor = 0;
            s_poolsBuilt = true;
        }

        private static ParticleSystem BuildMuzzleFireParticleSystem(GameObject go)
        {
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.11f, 0.24f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6.5f, 16.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 24;

            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = false;

            ParticleSystem.ShapeModule sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 19f;
            sh.radius = 0.14f;

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            AnimationCurve sc = new AnimationCurve(
                new Keyframe(0.0f, 0.55f),
                new Keyframe(0.35f, 1.0f),
                new Keyframe(1.0f, 0.25f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, sc);

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(1.00f, 0.94f, 0.68f), 0.0f),
                    new GradientColorKey(new Color(1.00f, 0.50f, 0.10f), 0.45f),
                    new GradientColorKey(new Color(0.55f, 0.14f, 0.04f), 1.0f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.95f, 0.0f),
                    new GradientAlphaKey(0.75f, 0.40f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = s_muzzleFireParticleMat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private static ParticleSystem BuildGunsmokeParticleSystem(GameObject go, bool forwardCone)
        {
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = !forwardCone;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = forwardCone
                ? new ParticleSystem.MinMaxCurve(1.85f, 3.25f)
                : new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
            main.startSpeed = forwardCone
                ? new ParticleSystem.MinMaxCurve(6.5f, 14.5f)
                : new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
            main.startSize = forwardCone
                ? new ParticleSystem.MinMaxCurve(1.25f, 2.85f)
                : new ParticleSystem.MinMaxCurve(0.55f, 1.20f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.05f;
            main.maxParticles = forwardCone ? 36 : 256;

            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = false;

            ParticleSystem.ShapeModule sh = ps.shape;
            sh.enabled = true;
            if (forwardCone)
            {
                sh.shapeType = ParticleSystemShapeType.Cone;
                sh.angle = 16f;
                sh.radius = 0.22f;
            }
            else
            {
                sh.shapeType = ParticleSystemShapeType.Sphere;
                sh.radius = 0.08f;
            }

            ParticleSystem.LimitVelocityOverLifetimeModule lv = ps.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.limit = 1.10f;
            lv.dampen = 0.20f;

            ParticleSystem.RotationOverLifetimeModule rol = ps.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-48f * Mathf.Deg2Rad, 48f * Mathf.Deg2Rad);

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            AnimationCurve sc = new AnimationCurve(
                new Keyframe(0.00f, 0.35f),
                new Keyframe(0.32f, 0.82f),
                new Keyframe(1.00f, 1.18f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, sc);

            if (s_smokeSheetTiles > 1)
            {
                ParticleSystem.TextureSheetAnimationModule tsa = ps.textureSheetAnimation;
                tsa.enabled = true;
                tsa.numTilesX = s_smokeSheetTiles;
                tsa.numTilesY = s_smokeSheetTiles;
                tsa.animation = ParticleSystemAnimationType.WholeSheet;
                tsa.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
                tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            }

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.58f, 0.44f, 0.30f), 0.00f),
                    new GradientColorKey(new Color(0.34f, 0.35f, 0.37f), 0.08f),
                    new GradientColorKey(new Color(0.48f, 0.51f, 0.54f), 0.42f),
                    new GradientColorKey(new Color(0.60f, 0.63f, 0.66f), 1.00f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.72f, 0.07f),
                    new GradientAlphaKey(0.46f, 0.42f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = s_gunsmokeParticleMat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private static void DestroyArtilleryPools()
        {
            if (s_worldSmokeEmitterPs != null)
            {
                UnityEngine.Object.Destroy(s_worldSmokeEmitterPs.gameObject);
                s_worldSmokeEmitterPs = null;
            }
            if (s_ballPool != null)
            {
                for (int i = 0; i < s_ballPool.Length; i++)
                {
                    if (s_ballPool[i] != null && s_ballPool[i].Root != null) UnityEngine.Object.Destroy(s_ballPool[i].Root);
                }
                s_ballPool = null;
            }
            if (s_flashPool != null)
            {
                for (int i = 0; i < s_flashPool.Length; i++)
                {
                    if (s_flashPool[i] != null && s_flashPool[i].Root != null) UnityEngine.Object.Destroy(s_flashPool[i].Root);
                }
                s_flashPool = null;
            }
            if (s_boxPool != null)
            {
                for (int i = 0; i < s_boxPool.Length; i++)
                {
                    if (s_boxPool[i] != null && s_boxPool[i].Go != null) UnityEngine.Object.Destroy(s_boxPool[i].Go);
                }
                s_boxPool = null;
            }
            s_poolsBuilt = false;
        }

        private static PooledBallRig AcquirePooledBall()
        {
            EnsureArtilleryPools();
            if (s_ballPool == null) return null;
            for (int i = 0; i < s_ballPool.Length; i++)
            {
                if (!s_ballPool[i].InUse)
                {
                    s_ballPool[i].InUse = true;
                    return s_ballPool[i];
                }
            }
            s_ballPool[0].InUse = true;
            return s_ballPool[0];
        }

        private static void ReleasePooledBall(ActiveShot sh)
        {
            if (sh == null || sh.BallRig == null) return;
            sh.BallRig.InUse = false;
            if (sh.BallRig.Root != null && sh.BallRig.Root.activeSelf)
            {
                sh.BallRig.Root.SetActive(false);
            }
            sh.BallRig = null;
        }

        private static PooledBoxNode AcquireBoxNode(Material mat, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            EnsureArtilleryPools();
            if (s_boxPool == null) return null;
            PooledBoxNode node = s_boxPool[s_boxCursor];
            s_boxCursor = (s_boxCursor + 1) % s_boxPool.Length;
            if (node == null || node.Go == null) return null;

            node.Tf.position = pos;
            node.Tf.eulerAngles = euler;
            node.Tf.localScale = scale;
            if (node.Renderer != null && mat != null && node.Renderer.sharedMaterial != mat)
            {
                node.Renderer.sharedMaterial = mat;
            }
            if (!node.Go.activeSelf) node.Go.SetActive(true);
            node.Active = true;
            node.Age = 0f;
            node.AngularVel = Vector3.zero;
            return node;
        }

        public static void CancelAllActiveShots()
        {
            for (int i = 0; i < s_shots.Count; i++)
            {
                ReleasePooledBall(s_shots[i]);
            }
            s_shots.Clear();
        }

        private static void ClearAllShotsAndVfx()
        {
            CancelAllActiveShots();
            if (s_worldSmokeEmitterPs != null)
            {
                s_worldSmokeEmitterPs.Clear(true);
            }
            if (s_flashPool != null)
            {
                for (int i = 0; i < s_flashPool.Length; i++)
                {
                    if (s_flashPool[i] != null)
                    {
                        s_flashPool[i].Active = false;
                        if (s_flashPool[i].MuzzleFirePs != null) s_flashPool[i].MuzzleFirePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        if (s_flashPool[i].GunsmokeJetPs != null) s_flashPool[i].GunsmokeJetPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        if (s_flashPool[i].Root != null && s_flashPool[i].Root.activeSelf) s_flashPool[i].Root.SetActive(false);
                    }
                }
            }
            if (s_boxPool != null)
            {
                for (int i = 0; i < s_boxPool.Length; i++)
                {
                    if (s_boxPool[i] != null)
                    {
                        s_boxPool[i].Active = false;
                        if (s_boxPool[i].Go != null && s_boxPool[i].Go.activeSelf) s_boxPool[i].Go.SetActive(false);
                    }
                }
            }
        }

        public static bool IsInBroadsideFiringArc(Transform shipTransform, Vector3 worldPos, float maxRange)
        {
            if (shipTransform == null) return false;
            Vector3 local = shipTransform.InverseTransformPoint(worldPos);
            float absX = Mathf.Abs(local.x);
            float horizDist = Mathf.Sqrt(local.x * local.x + local.z * local.z);
            if (horizDist < MinBroadsideRadius || horizDist > maxRange || absX < MinBroadsideLateralX)
            {
                return false;
            }
            float angleFromBow = Mathf.Atan2(absX, local.z) * Mathf.Rad2Deg;
            return angleFromBow >= MinBroadsideAngleDeg && angleFromBow <= MaxBroadsideAngleDeg;
        }

        private static Vector3 ClampImpactToBroadsideArc(Transform shipTransform, Vector3 worldImpact, float sideSign, float maxRange)
        {
            Vector3 local = shipTransform.InverseTransformPoint(worldImpact);
            float absX = Mathf.Max(MinBroadsideLateralX, Mathf.Abs(local.x));
            float angDeg = Mathf.Clamp(Mathf.Atan2(absX, local.z) * Mathf.Rad2Deg, MinBroadsideAngleDeg, MaxBroadsideAngleDeg);
            float angRad = angDeg * Mathf.Deg2Rad;
            float r = Mathf.Clamp(Mathf.Sqrt(local.x * local.x + local.z * local.z), MinBroadsideRadius, Mathf.Max(MinBroadsideRadius + 1f, maxRange));

            float clampedAbsX = Mathf.Max(MinBroadsideLateralX, Mathf.Sin(angRad) * r);
            float clampedZ = Mathf.Cos(angRad) * r;
            if (Mathf.Sqrt(clampedAbsX * clampedAbsX + clampedZ * clampedZ) < MinBroadsideRadius)
            {
                float minZ = Mathf.Sqrt(Mathf.Max(0f, MinBroadsideRadius * MinBroadsideRadius - clampedAbsX * clampedAbsX));
                clampedZ = (clampedZ >= 0f) ? minZ : -minZ;
            }
            return shipTransform.TransformPoint(new Vector3(sideSign * clampedAbsX, 0f, clampedZ));
        }

        private static void EnsureRpc()
        {
            if (s_rpcsRegistered || ZRoutedRpc.instance == null) return;
            ZRoutedRpc.instance.Register<ZPackage>(RpcCannonShot, OnRpcCannonShot);
            s_rpcsRegistered = true;
        }

        private static void OnRpcCannonShot(long sender, ZPackage pkg)
        {
            if (pkg == null) return;
            int sideSign = pkg.ReadInt();
            int gunIndex = pkg.ReadInt();
            Vector3 startPos = pkg.ReadVector3();
            Vector3 barrelDir = pkg.ReadVector3();
            Vector3 touchPos = pkg.ReadVector3();
            Vector3 impactPos = pkg.ReadVector3();
            float duration = pkg.ReadSingle();
            float arcHeight = pkg.ReadSingle();
            float fuseDelay = pkg.ReadSingle();
            float playerDmg = pkg.ReadSingle();
            float boatDmg = pkg.ReadSingle();

            bool isServer = ZNet.instance != null && ZNet.instance.IsServer();
            QueueLocalCannonShot(sideSign, gunIndex, startPos, barrelDir, touchPos, impactPos, duration, arcHeight, fuseDelay, playerDmg, boatDmg, isServer);
        }

        public static void FireVolley(NaglfarShipController ship, Vector3 targetPos, Ship targetShip, int tier)
        {
            if (ship == null) return;
            if (ship.HasPlayerOnboard() || ship.IsPointInsideOnboardVolume(targetPos)) return;

            float aggroRange = PiratesConfig.AggroRange != null ? PiratesConfig.AggroRange.Value : 140f;
            float maxCannonRange = Mathf.Min(155f, Mathf.Max(135f, aggroRange));
            if (!IsInBroadsideFiringArc(ship.transform, targetPos, maxCannonRange)) return;

            EnsureRpc();

            NaglfarTierStats stats = PiratesConfig.GetTierStats(tier);
            Vector3 local = ship.transform.InverseTransformPoint(targetPos);
            int sideSign = local.x >= 0f ? 1 : -1;
            Transform[] muzzles = sideSign > 0 ? ship.StarboardCannonMuzzles : ship.PortCannonMuzzles;
            if (muzzles == null || muzzles.Length == 0) return;

            Vector3 targetVel = Vector3.zero;
            if (targetShip != null)
            {
                Rigidbody trb = targetShip.GetComponent<Rigidbody>();
                if (trb != null && !trb.isKinematic) targetVel = trb.velocity;
            }

            int mannedOrder = 0;
            for (int i = 0; i < muzzles.Length; i++)
            {
                Transform mz = muzzles[i];
                if (mz == null) continue;

                // Each cannon ONLY fires if its dedicated torch-bearing Cannoneer is alive & at his post!
                NaglfarCrewMember cannoneer;
                if (!ship.IsCannonMannedAndReady(sideSign, i, out cannoneer))
                {
                    continue;
                }

                Transform touchTf = ship.GetCannonTouchholeTransform(sideSign, i);
                Vector3 touchPos = (touchTf != null) ? touchTf.position : (mz.position - ship.transform.right * ((float)sideSign * 2.2f) + Vector3.up * 0.25f);
                Vector3 barrelDir = (ship.transform.right * (float)sideSign + Vector3.up * 0.04f).normalized;

                float horizDist = Vector3.Distance(new Vector3(mz.position.x, 0f, mz.position.z), new Vector3(targetPos.x, 0f, targetPos.z));
                // Fast punchy naval cannonball (~52 m/s) along a low, flat sea-skimming arc (~3.2m - 5.2m)!
                float flightDuration = Mathf.Clamp(horizDist / 52.0f, 0.56f, 1.48f);
                float arcHeight = Mathf.Clamp(horizDist * 0.056f, 2.4f, 5.2f);
                float staggerFuse = FuseLeadSeconds + (float)mannedOrder * CascadeStaggerSeconds;

                // Lead prediction + dodgeable spread so skilled helmsmen can dodge incoming iron shot by watching the muzzle flash!
                Vector3 spread = new Vector3(
                    UnityEngine.Random.Range(-2.8f, 2.8f),
                    0f,
                    UnityEngine.Random.Range(-2.8f, 2.8f));
                Vector3 rawImpact = targetPos + targetVel * ((flightDuration + staggerFuse) * 0.62f) + spread;
                Vector3 impact = ClampImpactToBroadsideArc(ship.transform, rawImpact, (float)sideSign, maxCannonRange);
                impact.y = Floating.GetLiquidLevel(impact, 1f, LiquidType.All);

                // Command the Cannoneer to swing his burning torch onto the cannon's breech!
                if (cannoneer != null)
                {
                    cannoneer.TriggerTorchIgnitionGesture(touchPos);
                }

                if (ZRoutedRpc.instance != null)
                {
                    ZPackage pkg = new ZPackage();
                    pkg.Write(sideSign);
                    pkg.Write(i);
                    pkg.Write(mz.position);
                    pkg.Write(barrelDir);
                    pkg.Write(touchPos);
                    pkg.Write(impact);
                    pkg.Write(flightDuration);
                    pkg.Write(arcHeight);
                    pkg.Write(staggerFuse);
                    pkg.Write(stats.CannonPlayerDamage);
                    pkg.Write(stats.CannonBoatDamage);
                    ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RpcCannonShot, pkg);
                }
                else
                {
                    QueueLocalCannonShot(sideSign, i, mz.position, barrelDir, touchPos, impact, flightDuration, arcHeight, staggerFuse, stats.CannonPlayerDamage, stats.CannonBoatDamage, true);
                }

                mannedOrder++;
            }
        }

        private static void QueueLocalCannonShot(
            int sideSign,
            int gunIndex,
            Vector3 startPos,
            Vector3 barrelDir,
            Vector3 touchPos,
            Vector3 impactPos,
            float duration,
            float arcHeight,
            float fuseDelay,
            float playerDmg,
            float boatDmg,
            bool serverAuth)
        {
            ActiveShot shot = new ActiveShot();
            shot.SideSign = sideSign;
            shot.GunIndex = gunIndex;
            shot.StartPos = startPos;
            shot.BarrelDir = barrelDir.sqrMagnitude > 0.001f ? barrelDir.normalized : Vector3.forward;
            shot.TouchholePos = touchPos;
            shot.ImpactPos = impactPos;
            shot.FuseRemaining = Mathf.Max(0.05f, fuseDelay);
            shot.FuseStarted = false;
            shot.Fired = false;
            shot.WhistlePlayed = false;
            shot.Elapsed = 0f;
            shot.Duration = Mathf.Max(0.45f, duration);
            shot.ArcHeight = Mathf.Clamp(arcHeight, 1.8f, 6.5f);
            shot.PlayerDmg = playerDmg;
            shot.BoatDmg = boatDmg;
            shot.ServerAuthority = serverAuth;
            s_shots.Add(shot);
        }

        private static Texture2D BuildTurbulentGunsmokeSheetTex()
        {
            const int tileSize = 128;
            const int atlasSize = tileSize * 2;
            Texture2D tex = new Texture2D(atlasSize, atlasSize, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float[] seedsX = new float[] { 2.1f, 17.4f, 33.8f, 51.2f };
            float[] seedsY = new float[] { 5.7f, 21.9f, 13.3f, 41.6f };
            float half = (tileSize - 1) * 0.5f;

            for (int ty = 0; ty < 2; ty++)
            {
                for (int tx = 0; tx < 2; tx++)
                {
                    int ti = ty * 2 + tx;
                    float sx = seedsX[ti];
                    float sy = seedsY[ti];

                    for (int y = 0; y < tileSize; y++)
                    {
                        for (int x = 0; x < tileSize; x++)
                        {
                            float nx = (x - half) / half;
                            float ny = (y - half) / half;

                            // 4-octave domain-warped Perlin noise so EVERY cloud tile is asymmetric & billowing (ZERO circles!)
                            float wx = Mathf.PerlinNoise(nx * 2.2f + sx, ny * 2.2f + sy) - 0.5f;
                            float wy = Mathf.PerlinNoise(nx * 2.2f + sx + 7.3f, ny * 2.2f + sy + 11.1f) - 0.5f;
                            float qx = nx + wx * 0.52f;
                            float qy = ny + wy * 0.52f;

                            float n1 = Mathf.PerlinNoise(qx * 2.4f + sx, qy * 2.4f + sy);
                            float n2 = Mathf.PerlinNoise(qx * 4.8f + sx + 4.1f, qy * 4.8f + sy + 9.2f);
                            float n3 = Mathf.PerlinNoise(qx * 9.6f + sx + 13.7f, qy * 9.6f + sy + 2.8f);
                            float n4 = Mathf.PerlinNoise(qx * 18.0f + sx + 22.0f, qy * 18.0f + sy + 6.4f);
                            float fbm = n1 * 0.48f + n2 * 0.28f + n3 * 0.16f + n4 * 0.08f;

                            float dist = Mathf.Sqrt(nx * nx + ny * ny) + (fbm - 0.5f) * 0.72f;
                            float edge = Mathf.Clamp01((0.92f - dist) / 0.58f);
                            float alpha = edge * edge * (3f - 2f * edge);
                            if (Mathf.Abs(nx) > 0.94f || Mathf.Abs(ny) > 0.94f) alpha = 0f;

                            // Internal self-shadowed dark-to-light cloud shading (lit softly from top-left)
                            float lightBias = Mathf.Clamp01(0.5f + ny * 0.32f - nx * 0.18f);
                            float shade = Mathf.Lerp(0.62f, 1.00f, Mathf.Clamp01(fbm * 0.65f + lightBias * 0.35f));

                            tex.SetPixel(tx * tileSize + x, ty * tileSize + y, new Color(shade, shade, shade, alpha));
                        }
                    }
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildIrregularMuzzleFlameTex()
        {
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = (S - 1) * 0.5f;

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float n1 = Mathf.PerlinNoise(nx * 3.1f + 4.3f, ny * 3.1f + 8.9f);
                    float n2 = Mathf.PerlinNoise(nx * 6.5f + 12.1f, ny * 6.5f + 2.4f);
                    float dist = Mathf.Sqrt(nx * nx + ny * ny) + (n1 * 0.65f + n2 * 0.35f - 0.5f) * 0.58f;
                    float fall = Mathf.Clamp01((0.92f - dist) / 0.85f);
                    float a = fall * fall * 0.92f;
                    float bright = Mathf.Clamp01(Mathf.Exp(-Mathf.Max(0f, dist) * Mathf.Max(0f, dist) * 3.8f));
                    tex.SetPixel(x, y, new Color(1.0f, Mathf.Lerp(0.55f, 1.0f, bright), Mathf.Lerp(0.22f, 0.92f, bright), a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Material CreateUnity6SafeParticleMat(Texture2D tex, int renderQueue)
        {
            Shader sh = Shader.Find("UI/Default");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = NaglfarGalleonBuilder.ResolveSurfaceShader();
            if (sh == null) return null;

            Material mat = new Material(sh);
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Texture2D useTex = (tex != null) ? tex : Texture2D.whiteTexture;
            mat.mainTexture = useTex;
            mat.color = Color.white;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", useTex);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", Color.white);
            if (mat.HasProperty("_TextureSampleAdd")) mat.SetVector("_TextureSampleAdd", Vector4.zero);
            if (mat.HasProperty("_ColorMask")) mat.SetFloat("_ColorMask", 15f);
            if (mat.HasProperty("_StencilComp")) mat.SetFloat("_StencilComp", 8f);
            if (mat.HasProperty("unity_GUIZTestMode")) mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private static Material ResolveNativeOrTurbulentGunsmokeMaterial()
        {
            if (s_gunsmokeSheetTex == null) s_gunsmokeSheetTex = BuildTurbulentGunsmokeSheetTex();
            s_smokeSheetTiles = 2;

            // Try cloning a genuine Valheim soft-particle smoke shader from SmokeSpawner via reflection
            string[] donors = new string[] { "fire_pit", "bonfire", "hearth" };
            for (int i = 0; i < donors.Length; i++)
            {
                GameObject d = null;
                if (ZNetScene.instance != null) d = ZNetScene.instance.GetPrefab(donors[i]);
                if (d == null && Jotunn.Managers.PrefabManager.Instance != null) d = Jotunn.Managers.PrefabManager.Instance.GetPrefab(donors[i]);
                if (d == null) continue;

                SmokeSpawner sp = d.GetComponentInChildren<SmokeSpawner>(true);
                if (sp == null) continue;
                FieldInfo fPrefab = AccessTools.Field(typeof(SmokeSpawner), "m_smokePrefab");
                GameObject smokePrefab = (fPrefab != null) ? (fPrefab.GetValue(sp) as GameObject) : null;
                if (smokePrefab == null) continue;
                Renderer sr = smokePrefab.GetComponentInChildren<Renderer>(true);
                if (sr == null || sr.sharedMaterial == null || sr.sharedMaterial.shader == null) continue;
                string sn = sr.sharedMaterial.shader.name ?? "";
                if (sn.IndexOf("Particle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Material cloned = new Material(sr.sharedMaterial);
                    cloned.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    cloned.mainTexture = s_gunsmokeSheetTex;
                    if (cloned.HasProperty("_MainTex")) cloned.SetTexture("_MainTex", s_gunsmokeSheetTex);
                    if (cloned.HasProperty("_Color")) cloned.SetColor("_Color", Color.white);
                    if (cloned.HasProperty("_TintColor")) cloned.SetColor("_TintColor", Color.white);
                    cloned.renderQueue = 3050;
                    return cloned;
                }
            }

            return CreateUnity6SafeParticleMat(s_gunsmokeSheetTex, 3050);
        }

        private static void EnsureArtilleryMaterials()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (s_castIronBallMat == null)
            {
                // Dark forged cast-iron cannonball (zero cyan glow!)
                s_castIronBallMat = NaglfarGalleonBuilder.CreateSurfaceMaterial(
                    null,
                    new Color(0.16f, 0.17f, 0.19f, 1f),
                    0.90f,
                    0.34f,
                    new Color(0.05f, 0.015f, 0.004f, 1f));
            }
            if (s_hotResidueMat == null)
            {
                s_hotResidueMat = NaglfarGalleonBuilder.CreateGhostGlowMaterial(new Color(1.0f, 0.44f, 0.10f, 0.68f), NaglfarGalleonBuilder.GetSoftCloudPuffTexture());
            }
            if (s_muzzleFlameMat == null)
            {
                s_muzzleFlameMat = NaglfarGalleonBuilder.CreateGhostGlowMaterial(new Color(1.0f, 0.62f, 0.18f, 0.92f), NaglfarGalleonBuilder.GetSoftCloudPuffTexture());
            }
            if (s_emberSparkMat == null)
            {
                s_emberSparkMat = NaglfarGalleonBuilder.CreateSurfaceMaterial(
                    null,
                    new Color(1.0f, 0.72f, 0.24f, 1f),
                    0.10f,
                    0.50f,
                    new Color(1.35f, 0.62f, 0.14f, 1f));
            }
            if (s_gunsmokeParticleMat == null)
            {
                s_gunsmokeParticleMat = ResolveNativeOrTurbulentGunsmokeMaterial();
            }
            if (s_muzzleFireTex == null)
            {
                s_muzzleFireTex = BuildIrregularMuzzleFlameTex();
            }
            if (s_muzzleFireParticleMat == null)
            {
                s_muzzleFireParticleMat = CreateUnity6SafeParticleMat(s_muzzleFireTex, 3110);
            }
            if (s_oakSplinterMat == null)
            {
                s_oakSplinterMat = NaglfarGalleonBuilder.GetPBRMaterial("Mat_CarvedRailWood");
                if (s_oakSplinterMat == null)
                {
                    s_oakSplinterMat = NaglfarGalleonBuilder.CreateSurfaceMaterial(null, new Color(0.22f, 0.15f, 0.09f, 1f), 0.02f, 0.20f, Color.black);
                }
            }
        }

        private static void TriggerShotIgnitionAndBlast(ActiveShot sh)
        {
            sh.Fired = true;

            NaglfarShipController nag = NaglfarWorldDirector.ActiveShip;
            if (nag != null)
            {
                // Refresh exact live muzzle world position right at firing instant & kick the wheeled gun carriage backward!
                Transform[] muzzles = (sh.SideSign > 0) ? nag.StarboardCannonMuzzles : nag.PortCannonMuzzles;
                if (muzzles != null && sh.GunIndex >= 0 && sh.GunIndex < muzzles.Length && muzzles[sh.GunIndex] != null)
                {
                    sh.StartPos = muzzles[sh.GunIndex].position;
                    sh.BarrelDir = (nag.transform.right * (float)sh.SideSign + Vector3.up * 0.04f).normalized;
                }
                nag.TriggerCannonRecoil(sh.SideSign, sh.GunIndex);
            }

            sh.PrevBallPos = sh.StartPos;
            NaglfarAtmosphereAndAudio.PlayNearbyCannonBlast(sh.StartPos);

            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            EnsureArtilleryPools();

            // 1. Activate pre-pooled ~0.35m forged cast-iron cannonball (ZERO CreatePrimitive / ZERO SphereCollider!)
            PooledBallRig ballRig = AcquirePooledBall();
            if (ballRig != null && ballRig.Root != null)
            {
                ballRig.Root.transform.position = sh.StartPos;
                ballRig.Root.transform.rotation = Quaternion.LookRotation(sh.BarrelDir, Vector3.up);
                if (ballRig.HotCore != null)
                {
                    ballRig.HotCore.localScale = new Vector3(1.16f, 1.16f, 1.38f);
                }
                if (!ballRig.Root.activeSelf) ballRig.Root.SetActive(true);
            }
            sh.BallRig = ballRig;

            // 2. Visible Fiery Muzzle Blast, Vertex Flash Light, Burning Powder Embers & Rolling Black-Powder Smoke Cloud!
            SpawnMuzzleBlastVfx(sh.StartPos, sh.BarrelDir);
        }

        private static void SpawnTouchholeFuseSparks(Vector3 touchPos)
        {
            NaglfarAtmosphereAndAudio.PlayNearbyFuseSizzle(touchPos);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            EnsureArtilleryPools();

            for (int i = 0; i < 6; i++)
            {
                Vector3 vel = new Vector3(
                    UnityEngine.Random.Range(-1.3f, 1.3f),
                    UnityEngine.Random.Range(1.8f, 3.9f),
                    UnityEngine.Random.Range(-1.3f, 1.3f));
                AddSparkEmber(touchPos + Vector3.up * 0.04f, vel, UnityEngine.Random.Range(0.16f, 0.26f), 0.042f);
            }
            AddSmokePuff(touchPos + Vector3.up * 0.08f, new Vector3(0f, 0.9f, 0f), 0.18f, 0.65f, 0.60f, false);
        }

        private static void SpawnMuzzleBlastVfx(Vector3 muzzlePos, Vector3 barrelDir)
        {
            EnsureArtilleryPools();
            Quaternion aimRot = Quaternion.LookRotation(barrelDir, Vector3.up);

            // Activate pre-pooled Muzzle Flash + Volumetric Gunsmoke ParticleSystems (ZERO cube smoke/flash meshes!)
            if (s_flashPool != null && s_flashPool.Length > 0)
            {
                PooledFlashRig fv = s_flashPool[s_flashCursor];
                s_flashCursor = (s_flashCursor + 1) % s_flashPool.Length;
                if (fv != null && fv.Root != null)
                {
                    fv.Root.transform.position = muzzlePos + barrelDir * 0.22f;
                    fv.Root.transform.rotation = aimRot;
                    fv.Root.transform.localScale = Vector3.one;
                    if (fv.FlashLight != null) fv.FlashLight.intensity = 3.2f;
                    fv.Age = 0f;
                    fv.Lifetime = 3.60f;
                    fv.Active = true;
                    if (!fv.Root.activeSelf) fv.Root.SetActive(true);
                    if (fv.MuzzleFirePs != null)
                    {
                        fv.MuzzleFirePs.Clear(true);
                        fv.MuzzleFirePs.Emit(14);
                    }
                    if (fv.GunsmokeJetPs != null)
                    {
                        fv.GunsmokeJetPs.Clear(true);
                        fv.GunsmokeJetPs.Emit(22);
                    }
                }
            }

            // Shower of 10 bright black-powder embers shooting out of the bore
            for (int i = 0; i < 10; i++)
            {
                Vector3 spread = UnityEngine.Random.insideUnitSphere * 3.4f;
                Vector3 vel = barrelDir * UnityEngine.Random.Range(8.5f, 20.0f) + spread + Vector3.up * UnityEngine.Random.Range(0.4f, 2.2f);
                AddSparkEmber(muzzlePos + barrelDir * 0.25f, vel, UnityEngine.Random.Range(0.26f, 0.52f), UnityEngine.Random.Range(0.048f, 0.082f));
            }
        }

        private static void SpawnWaterPlumeImpactVfx(Vector3 waterPos)
        {
            NaglfarAtmosphereAndAudio.PlayNearbyGeyserBurst(waterPos);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            NativeValheimWaterVfx.SpawnCannonballWaterSplash(waterPos);
        }

        private static void SpawnBoatTimberImpactVfx(Vector3 hitPos, Vector3 hitNormal)
        {
            NaglfarAtmosphereAndAudio.PlayNearbyTimberImpact(hitPos);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            EnsureArtilleryPools();

            Vector3 outDir = hitNormal.sqrMagnitude > 0.01f ? hitNormal.normalized : Vector3.up;

            // 1. 10 Tumbling pooled 3D dark-oak hull splinters flying outward & falling into the sea
            for (int i = 0; i < 10; i++)
            {
                Vector3 rand = UnityEngine.Random.insideUnitSphere;
                Vector3 vel = (outDir * UnityEngine.Random.Range(3.2f, 8.5f)) + rand * 4.2f + Vector3.up * UnityEngine.Random.Range(2.2f, 5.8f);
                Vector3 plankScale = new Vector3(
                    UnityEngine.Random.Range(0.038f, 0.078f),
                    UnityEngine.Random.Range(0.028f, 0.058f),
                    UnityEngine.Random.Range(0.26f, 0.60f));
                PooledBoxNode sv = AcquireBoxNode(s_oakSplinterMat, hitPos + outDir * 0.08f, UnityEngine.Random.rotation.eulerAngles, plankScale);
                if (sv != null)
                {
                    sv.Kind = 3;
                    sv.Velocity = vel;
                    sv.AngularVel = new Vector3(UnityEngine.Random.Range(-520f, 520f), UnityEngine.Random.Range(-520f, 520f), UnityEngine.Random.Range(-520f, 520f));
                    sv.Gravity = 15.5f;
                    sv.Drag = 0.45f;
                    sv.Lifetime = UnityEngine.Random.Range(0.75f, 1.25f);
                    sv.StartScale = plankScale;
                    sv.EndScale = plankScale * 0.35f;
                }
            }

            // 2. Hot iron-on-oak sparks + powder smoke burst at the breach
            for (int i = 0; i < 8; i++)
            {
                Vector3 vel = outDir * UnityEngine.Random.Range(4.0f, 10.5f) + UnityEngine.Random.insideUnitSphere * 4.2f + Vector3.up * 2.0f;
                AddSparkEmber(hitPos + outDir * 0.1f, vel, UnityEngine.Random.Range(0.24f, 0.45f), 0.06f);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 vel = outDir * UnityEngine.Random.Range(1.2f, 3.6f) + UnityEngine.Random.insideUnitSphere * 1.3f + Vector3.up * 1.4f;
                AddSmokePuff(hitPos + outDir * 0.15f, vel, 0.60f, 2.65f, UnityEngine.Random.Range(0.95f, 1.45f), (i & 1) == 0);
            }
        }

        private static void AddSmokePuff(Vector3 pos, Vector3 vel, float startScale, float endScale, float lifetime, bool dark)
        {
            if (s_worldSmokeEmitterPs == null) return;
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
            ep.position = pos;
            ep.velocity = vel;
            ep.startSize = Mathf.Lerp(startScale, endScale, 0.62f);
            ep.startLifetime = lifetime;
            ep.rotation = UnityEngine.Random.Range(0f, 360f);
            ep.angularVelocity = UnityEngine.Random.Range(-42f, 42f);
            ep.startColor = dark
                ? new Color32(195, 198, 204, 215)
                : new Color32(238, 240, 242, 185);
            s_worldSmokeEmitterPs.Emit(ep, 1);
        }

        private static void AddSparkEmber(Vector3 pos, Vector3 vel, float lifetime, float size)
        {
            Vector3 sc = new Vector3(size, size, size * 2.2f);
            PooledBoxNode v = AcquireBoxNode(s_emberSparkMat, pos, UnityEngine.Random.rotation.eulerAngles, sc);
            if (v == null) return;
            v.Kind = 1;
            v.Velocity = vel;
            v.Gravity = 12.0f;
            v.Drag = 1.6f;
            v.Lifetime = lifetime;
            v.StartScale = sc;
            v.EndScale = Vector3.zero;
        }

        public static void UpdateClientVisuals()
        {
            if (ZNet.instance == null)
            {
                if (s_shots.Count > 0) ClearAllShotsAndVfx();
                s_rpcsRegistered = false;
                return;
            }
            EnsureRpc();

            float dt = Time.deltaTime;
            TickActiveShots(dt);
            TickEphemeralVfx(dt);
        }

        private static void TickActiveShots(float dt)
        {
            NaglfarShipController activeNag = NaglfarWorldDirector.ActiveShip;

            for (int i = s_shots.Count - 1; i >= 0; i--)
            {
                ActiveShot sh = s_shots[i];

                // Phase A: Pre-blast fuse sizzle at the breech touchhole
                if (!sh.Fired)
                {
                    if (!sh.FuseStarted && sh.FuseRemaining <= FuseLeadSeconds)
                    {
                        sh.FuseStarted = true;
                        if (activeNag != null)
                        {
                            Transform liveTouch = activeNag.GetCannonTouchholeTransform(sh.SideSign, sh.GunIndex);
                            if (liveTouch != null) sh.TouchholePos = liveTouch.position;
                        }
                        SpawnTouchholeFuseSparks(sh.TouchholePos);
                    }

                    sh.FuseRemaining -= dt;
                    if (sh.FuseRemaining > 0f)
                    {
                        continue;
                    }
                    TriggerShotIgnitionAndBlast(sh);
                }

                // Phase B: Fast flat naval cannonball flight with smoke trail, sparks, whistle & live hull collision!
                sh.Elapsed += dt;
                float t = Mathf.Clamp01(sh.Elapsed / sh.Duration);
                Vector3 curPos = Vector3.Lerp(sh.StartPos, sh.ImpactPos, t);
                curPos.y += 4f * sh.ArcHeight * t * (1f - t);

                Vector3 seg = curPos - sh.PrevBallPos;
                float segLen = seg.magnitude;
                Vector3 flightDir = (segLen > 0.0001f) ? (seg / segLen) : sh.BarrelDir;

                if (sh.BallRig != null && sh.BallRig.Root != null)
                {
                    sh.BallRig.Root.transform.position = curPos;
                    sh.BallRig.Root.transform.rotation = Quaternion.LookRotation(flightDir, Vector3.up);
                    if (sh.BallRig.HotCore != null)
                    {
                        float cool = Mathf.Lerp(1.25f, 0.55f, t);
                        sh.BallRig.HotCore.localScale = new Vector3(1.10f * cool, 1.10f * cool, 1.42f * cool);
                    }

                    // Pooled zero-GC smoke ribbon & hot powder sparks trailing behind the flying iron cannonball
                    sh.SmokeEmitTimer -= dt;
                    if (sh.SmokeEmitTimer <= 0f)
                    {
                        sh.SmokeEmitTimer = 0.035f;
                        AddSmokePuff(curPos - flightDir * 0.25f, -flightDir * 1.4f + Vector3.up * 0.55f, 0.45f, 1.35f, 0.72f, (i & 1) == 0);
                    }
                    sh.SparkEmitTimer -= dt;
                    if (sh.SparkEmitTimer <= 0f)
                    {
                        sh.SparkEmitTimer = 0.075f;
                        Vector3 sv = -flightDir * UnityEngine.Random.Range(2.0f, 5.2f) + UnityEngine.Random.insideUnitSphere * 1.5f;
                        AddSparkEmber(curPos - flightDir * 0.18f, sv, 0.22f, 0.045f);
                    }
                }

                // Incoming iron cannonball Doppler air whistle when streaking close to the local player!
                if (!sh.WhistlePlayed && t >= 0.28f && Player.m_localPlayer != null)
                {
                    float dLocal = Vector3.Distance(Player.m_localPlayer.transform.position, curPos);
                    if (dLocal <= 24f)
                    {
                        sh.WhistlePlayed = true;
                        NaglfarAtmosphereAndAudio.PlayNearbyCannonWhistle(curPos);
                    }
                }

                // Live mid-flight SphereCast check against player boats & players (ignoring Naglfar itself after t > 0.08)!
                Ship hitBoat = null;
                Vector3 hitPoint = curPos;
                Vector3 hitNormal = -flightDir;
                if (t > 0.08f && segLen > 0.001f)
                {
                    int hitCount = Physics.SphereCastNonAlloc(sh.PrevBallPos, 0.26f, flightDir, s_ballCastHits, segLen + 0.15f);
                    float bestDist = float.MaxValue;
                    for (int h = 0; h < hitCount; h++)
                    {
                        Collider col = s_ballCastHits[h].collider;
                        if (col == null || col.isTrigger) continue;
                        if (activeNag != null && col.transform.IsChildOf(activeNag.transform)) continue;

                        Ship candShip = col.GetComponentInParent<Ship>();
                        if (candShip != null && candShip.GetComponent<NaglfarShipController>() == null)
                        {
                            if (s_ballCastHits[h].distance < bestDist)
                            {
                                bestDist = s_ballCastHits[h].distance;
                                hitBoat = candShip;
                                hitPoint = s_ballCastHits[h].point.sqrMagnitude > 0.01f ? s_ballCastHits[h].point : curPos;
                                hitNormal = s_ballCastHits[h].normal.sqrMagnitude > 0.01f ? s_ballCastHits[h].normal : (-flightDir);
                            }
                        }
                    }
                }

                sh.PrevBallPos = curPos;

                if (hitBoat != null)
                {
                    SpawnBoatTimberImpactVfx(hitPoint, hitNormal);
                    ApplyPhysicalBoatCannonKick(hitBoat, hitPoint, flightDir);
                    if (sh.ServerAuthority)
                    {
                        ApplyDirectBoatAndCrewDamage(hitBoat, hitPoint, flightDir, sh.PlayerDmg, sh.BoatDmg);
                    }
                    ReleasePooledBall(sh);
                    s_shots.RemoveAt(i);
                    continue;
                }

                float liveWaveY = Floating.GetLiquidLevel(curPos, 1f, LiquidType.All);
                if (sh.Elapsed >= sh.Duration || (t > 0.55f && curPos.y <= liveWaveY))
                {
                    Vector3 splashPos = new Vector3(curPos.x, liveWaveY, curPos.z);
                    Ship grazedBoat = FindCloseBoatAtSplash(splashPos, 3.1f);
                    if (grazedBoat != null)
                    {
                        Vector3 nrm = (splashPos - grazedBoat.transform.position);
                        nrm.y = 0.35f;
                        SpawnBoatTimberImpactVfx(splashPos + Vector3.up * 0.45f, nrm);
                        ApplyPhysicalBoatCannonKick(grazedBoat, splashPos + Vector3.up * 0.45f, flightDir);
                    }
                    else
                    {
                        SpawnWaterPlumeImpactVfx(splashPos);
                    }

                    if (sh.ServerAuthority)
                    {
                        ApplySplashDetonationDamage(splashPos, flightDir, grazedBoat, sh.PlayerDmg, sh.BoatDmg);
                    }
                    ReleasePooledBall(sh);
                    s_shots.RemoveAt(i);
                }
            }
        }

        private static void TickEphemeralVfx(float dt)
        {
            if (s_flashPool != null)
            {
                for (int i = 0; i < s_flashPool.Length; i++)
                {
                    PooledFlashRig fv = s_flashPool[i];
                    if (fv == null || !fv.Active || fv.Root == null) continue;
                    fv.Age += dt;
                    if (fv.Age >= fv.Lifetime)
                    {
                        fv.Active = false;
                        if (fv.MuzzleFirePs != null) fv.MuzzleFirePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        if (fv.GunsmokeJetPs != null) fv.GunsmokeJetPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        if (fv.Root.activeSelf) fv.Root.SetActive(false);
                        continue;
                    }
                    if (fv.FlashLight != null)
                    {
                        if (fv.Age < 0.14f)
                        {
                            float fu = fv.Age / 0.14f;
                            fv.FlashLight.intensity = Mathf.Lerp(3.2f, 0f, fu * fu);
                        }
                        else if (fv.FlashLight.intensity > 0f)
                        {
                            fv.FlashLight.intensity = 0f;
                        }
                    }
                }
            }

            if (s_boxPool == null) return;
            for (int i = 0; i < s_boxPool.Length; i++)
            {
                PooledBoxNode v = s_boxPool[i];
                if (v == null || !v.Active || v.Go == null) continue;

                v.Age += dt;
                if (v.Age >= v.Lifetime)
                {
                    v.Active = false;
                    if (v.Go.activeSelf) v.Go.SetActive(false);
                    continue;
                }

                float u = v.Age / v.Lifetime;
                if (v.Drag > 0.001f)
                {
                    v.Velocity *= Mathf.Max(0f, 1f - v.Drag * dt);
                }
                if (Mathf.Abs(v.Gravity) > 0.001f)
                {
                    v.Velocity.y -= v.Gravity * dt;
                }
                if (v.Velocity.sqrMagnitude > 0.00001f)
                {
                    v.Tf.position += v.Velocity * dt;
                    if (v.Kind == 1 && v.Velocity.sqrMagnitude > 0.2f)
                    {
                        v.Tf.rotation = Quaternion.LookRotation(v.Velocity.normalized, Vector3.up);
                    }
                }
                if (v.AngularVel.sqrMagnitude > 0.01f)
                {
                    v.Tf.Rotate(v.AngularVel * dt, Space.Self);
                }

                v.Tf.localScale = Vector3.Lerp(v.StartScale, v.EndScale, u);
            }
        }

        private static Ship FindCloseBoatAtSplash(Vector3 pos, float maxRadius)
        {
            List<IMonoUpdater> ships = Ship.Instances;
            Ship best = null;
            float bestDist = maxRadius;
            for (int i = 0; i < ships.Count; i++)
            {
                Ship s = ships[i] as Ship;
                if (s == null || s.GetComponent<NaglfarShipController>() != null) continue;
                float halfBeam = NaglfarBoardingChains.MeasureBoatHullHalfBeam(s.gameObject);
                Vector3 lp = s.transform.InverseTransformPoint(pos);
                if (Mathf.Abs(lp.x) <= halfBeam + 1.15f && Mathf.Abs(lp.z) <= 10.5f)
                {
                    float d = Mathf.Max(0f, Mathf.Abs(lp.x) - halfBeam);
                    if (d <= bestDist)
                    {
                        bestDist = d;
                        best = s;
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// Applies a visceral lateral + roll physical cannonball impact kick on the owner of the hit player boat
        /// (heeling the hull ~8-14 deg on the waves & knocking ~22% off forward speed, strictly guarded so it NEVER capsizes upside down!).
        /// </summary>
        private static void ApplyPhysicalBoatCannonKick(Ship boat, Vector3 hitPoint, Vector3 ballDir)
        {
            if (boat == null || NaglfarBoardingChains.IsShipHarpooned(boat)) return;
            ZNetView bnv = boat.GetComponent<ZNetView>();
            if (bnv == null || !bnv.IsValid() || !bnv.IsOwner()) return;

            Rigidbody rb = boat.GetComponent<Rigidbody>();
            if (rb == null || rb.isKinematic) return;

            Vector3 pushHoriz = new Vector3(ballDir.x, 0f, ballDir.z);
            if (pushHoriz.sqrMagnitude < 0.001f) pushHoriz = (boat.transform.position - hitPoint);
            pushHoriz.y = 0f;
            if (pushHoriz.sqrMagnitude < 0.001f) pushHoriz = boat.transform.right;
            pushHoriz.Normalize();

            // Cut ~22% of forward surge & shove laterally with the iron shot!
            Vector3 vel = rb.velocity;
            vel.x = vel.x * 0.80f + pushHoriz.x * 2.45f;
            vel.z = vel.z * 0.80f + pushHoriz.z * 2.45f;
            vel.y = Mathf.Max(vel.y - 0.65f, -2.5f);
            rb.velocity = vel;

            // Capsize protection: only apply dramatic wave-roll torque if the boat isn't already tilted past ~26 degrees!
            if (Vector3.Dot(boat.transform.up, Vector3.up) >= 0.89f)
            {
                Vector3 rollAxis = Vector3.Cross(Vector3.up, pushHoriz).normalized;
                Vector3 av = rb.angularVelocity + rollAxis * 1.15f;
                av.x = Mathf.Clamp(av.x, -1.85f, 1.85f);
                av.z = Mathf.Clamp(av.z, -1.85f, 1.85f);
                rb.angularVelocity = av;
            }
        }

        private static void ApplyDirectBoatAndCrewDamage(Ship hitBoat, Vector3 hitPos, Vector3 flightDir, float playerDmg, float boatDmg)
        {
            if (hitBoat != null)
            {
                WearNTear wnt = hitBoat.GetComponent<WearNTear>();
                if (wnt != null)
                {
                    HitData bh = new HitData();
                    bh.m_point = hitPos;
                    bh.m_damage.m_blunt = boatDmg;
                    bh.m_variant = CannonHitVariant;
                    bh.m_ranged = true;
                    bh.m_toolTier = 2;
                    wnt.Damage(bh);
                }
            }
            DamageNearbyOffNaglfarPlayers(hitPos, flightDir, playerDmg, 3.0f);
        }

        private static void ApplySplashDetonationDamage(Vector3 impactPos, Vector3 flightDir, Ship grazedBoat, float playerDmg, float boatDmg)
        {
            NaglfarShipController activeNaglfar = NaglfarWorldDirector.ActiveShip;
            if (activeNaglfar != null && activeNaglfar.IsPointInsideOnboardVolume(impactPos)) return;

            DamageNearbyOffNaglfarPlayers(impactPos, flightDir, playerDmg, 2.9f);

            if (grazedBoat != null)
            {
                WearNTear wnt = grazedBoat.GetComponent<WearNTear>();
                if (wnt != null)
                {
                    HitData bh = new HitData();
                    bh.m_point = impactPos;
                    bh.m_damage.m_blunt = boatDmg;
                    bh.m_variant = CannonHitVariant;
                    bh.m_ranged = true;
                    bh.m_toolTier = 2;
                    wnt.Damage(bh);
                }
            }
        }

        private static void DamageNearbyOffNaglfarPlayers(Vector3 impactPos, Vector3 flightDir, float playerDmg, float radius)
        {
            NaglfarShipController activeNaglfar = NaglfarWorldDirector.ActiveShip;
            List<Player> players = Player.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || p.IsDead()) continue;
                if (activeNaglfar != null && activeNaglfar.IsPointInsideOnboardVolume(p.transform.position)) continue;
                float d = Vector3.Distance(new Vector3(p.transform.position.x, impactPos.y, p.transform.position.z), impactPos);
                if (d <= radius)
                {
                    HitData hit = new HitData();
                    hit.m_point = p.transform.position + Vector3.up * 0.8f;
                    Vector3 pushDir = (p.transform.position - impactPos);
                    pushDir.y = 0.15f;
                    hit.m_dir = pushDir.sqrMagnitude > 0.01f ? pushDir.normalized : flightDir;
                    hit.m_damage.m_blunt = playerDmg * 0.75f;
                    hit.m_damage.m_pierce = playerDmg * 0.25f;
                    hit.m_pushForce = 6.0f;
                    hit.m_blockable = true;
                    hit.m_dodgeable = true;
                    hit.m_ranged = true;
                    hit.m_variant = CannonHitVariant;
                    p.Damage(hit);
                }
            }
        }

        public static bool ShouldClampBoatCannonDamage(WearNTear wnt, HitData hit)
        {
            if (wnt == null || hit == null) return false;
            if (hit.m_variant != CannonHitVariant) return false;
            Ship s = wnt.GetComponent<Ship>();
            if (s == null || s.GetComponent<NaglfarShipController>() != null) return false;

            float minFrac = PiratesConfig.MinPlayerShipHullFractionFromCannons != null
                ? PiratesConfig.MinPlayerShipHullFractionFromCannons.Value : 0.15f;
            if (minFrac <= 0.001f) return false;
            float minHp = wnt.m_health * minFrac;

            ZNetView nv = s_wntNviewField != null ? (ZNetView)s_wntNviewField.GetValue(wnt) : wnt.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return false;

            float curHp = nv.GetZDO().GetFloat(ZDOVars.s_health, wnt.m_health);
            float incoming = hit.GetTotalDamage();
            if (curHp <= minHp)
            {
                return true;
            }
            if (curHp - incoming < minHp)
            {
                float allowed = Mathf.Max(0f, curHp - minHp);
                hit.m_damage.m_blunt = allowed;
                hit.m_damage.m_damage = 0f;
                hit.m_damage.m_frost = 0f;
                hit.m_damage.m_fire = 0f;
                hit.m_damage.m_slash = 0f;
                hit.m_damage.m_pierce = 0f;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(WearNTear), "RPC_Damage")]
    public static class Patch_WearNTear_RPC_Damage_GhostCannon
    {
        public static bool Prefix(WearNTear __instance, HitData hit)
        {
            if (GhostCannonSystem.ShouldClampBoatCannonDamage(__instance, hit))
            {
                return false;
            }
            return true;
        }
    }
}
