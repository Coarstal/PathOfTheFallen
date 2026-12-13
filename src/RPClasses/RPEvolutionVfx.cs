using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoarstalsRPClasses
{
    /// <summary>
    /// Shared procedural soft-particle & light-wave VFX helper for all 6 Class Evolution trees.
    /// Uses smooth 128x128 radial Gaussian glow and Perlin-warped mist textures with proper
    /// additive / alpha-blended materials, ColorOverLifetime fade curves, and SizeOverLifetime tapering
    /// so particles NEVER render as untextured square pixel blocks.
    /// </summary>
    public static class RPEvolutionVfx
    {
        private static Texture2D s_softGlowTex;
        private static Texture2D s_softMistTex;
        private static Texture2D s_softRibbonTex;

        private static Material s_additiveGlowMat;
        private static Material s_alphaMistMat;
        private static Material s_additiveRibbonMat;

        public static Texture2D GetSoftGlowTexture()
        {
            if (s_softGlowTex != null) return s_softGlowTex;

            const int size = 128;
            s_softGlowTex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            s_softGlowTex.name = "CRP_SoftRadialGlowTex";
            s_softGlowTex.wrapMode = TextureWrapMode.Clamp;
            s_softGlowTex.filterMode = FilterMode.Trilinear;

            Color[] pixels = new Color[size * size];
            float inv = 1f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float ny = (y * inv) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x * inv) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    if (dist >= 0.98f)
                    {
                        pixels[y * size + x] = new Color(1f, 1f, 1f, 0f);
                        continue;
                    }

                    // Bright smooth core + wide silky halo falling strictly to 0 before the UV rim
                    float t = Mathf.Clamp01(1f - (dist / 0.98f));
                    float halo = t * t * (3f - 2f * t);
                    float core = Mathf.Pow(t, 3.6f);
                    float alpha = Mathf.Clamp01(halo * 0.65f + core * 0.55f);
                    float lum = Mathf.Lerp(0.88f, 1.0f, core);
                    pixels[y * size + x] = new Color(lum, lum, lum, alpha);
                }
            }

            s_softGlowTex.SetPixels(pixels);
            s_softGlowTex.Apply(true, false);
            return s_softGlowTex;
        }

        public static Texture2D GetSoftMistTexture()
        {
            if (s_softMistTex != null) return s_softMistTex;

            const int size = 128;
            s_softMistTex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            s_softMistTex.name = "CRP_SoftMistPuffTex";
            s_softMistTex.wrapMode = TextureWrapMode.Clamp;
            s_softMistTex.filterMode = FilterMode.Trilinear;

            Color[] pixels = new Color[size * size];
            float inv = 1f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float ny = (y * inv) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x * inv) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    if (dist >= 0.98f)
                    {
                        pixels[y * size + x] = new Color(1f, 1f, 1f, 0f);
                        continue;
                    }

                    float n1 = Mathf.PerlinNoise(nx * 2.2f + 3.7f, ny * 2.2f + 8.1f);
                    float n2 = Mathf.PerlinNoise(nx * 4.6f + 11.3f, ny * 4.6f + 5.4f);
                    float noise = n1 * 0.65f + n2 * 0.35f;

                    float warp = (noise - 0.5f) * 0.22f * Mathf.Clamp01(dist * 1.3f);
                    float warpedDist = Mathf.Clamp01(dist + warp);
                    float edgeMask = 1f - Mathf.SmoothStep(0.0f, 0.96f, dist);
                    float radial = 1f - warpedDist;
                    float soft = radial * radial * (3f - 2f * radial);

                    float alpha = Mathf.Clamp01(soft * edgeMask * Mathf.Lerp(0.68f, 1.18f, noise));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            s_softMistTex.SetPixels(pixels);
            s_softMistTex.Apply(true, false);
            return s_softMistTex;
        }

        public static Texture2D GetSoftRibbonTexture()
        {
            if (s_softRibbonTex != null) return s_softRibbonTex;

            const int w = 32;
            const int h = 64;
            s_softRibbonTex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            s_softRibbonTex.name = "CRP_SoftRingRibbonTex";
            s_softRibbonTex.wrapMode = TextureWrapMode.Clamp;
            s_softRibbonTex.filterMode = FilterMode.Trilinear;

            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                float bell = Mathf.Sin(v * Mathf.PI);
                float alpha = Mathf.Pow(Mathf.Max(0f, bell), 1.8f);
                Color c = new Color(1f, 1f, 1f, alpha);
                for (int x = 0; x < w; x++)
                {
                    pixels[y * w + x] = c;
                }
            }

            s_softRibbonTex.SetPixels(pixels);
            s_softRibbonTex.Apply(true, false);
            return s_softRibbonTex;
        }

        public static Material GetAdditiveGlowMaterial()
        {
            if (s_additiveGlowMat != null) return s_additiveGlowMat;

            Shader sh = Shader.Find("Particles/Standard Unlit");
            if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Additive");
            if (sh == null) sh = Shader.Find("Sprites/Default");

            s_additiveGlowMat = new Material(sh);
            s_additiveGlowMat.name = "CRP_Mat_AdditiveGlowParticle";
            Texture2D tex = GetSoftGlowTexture();
            s_additiveGlowMat.mainTexture = tex;
            if (s_additiveGlowMat.HasProperty("_MainTex")) s_additiveGlowMat.SetTexture("_MainTex", tex);

            if (s_additiveGlowMat.HasProperty("_Mode")) s_additiveGlowMat.SetFloat("_Mode", 4f);
            if (s_additiveGlowMat.HasProperty("_ColorMode")) s_additiveGlowMat.SetFloat("_ColorMode", 0f);
            if (s_additiveGlowMat.HasProperty("_SrcBlend")) s_additiveGlowMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (s_additiveGlowMat.HasProperty("_DstBlend")) s_additiveGlowMat.SetInt("_DstBlend", (int)BlendMode.One);
            if (s_additiveGlowMat.HasProperty("_ZWrite")) s_additiveGlowMat.SetInt("_ZWrite", 0);
            if (s_additiveGlowMat.HasProperty("_Cull")) s_additiveGlowMat.SetInt("_Cull", (int)CullMode.Off);
            s_additiveGlowMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            s_additiveGlowMat.DisableKeyword("_ALPHATEST_ON");
            s_additiveGlowMat.color = Color.white;
            if (s_additiveGlowMat.HasProperty("_Color")) s_additiveGlowMat.SetColor("_Color", Color.white);
            if (s_additiveGlowMat.HasProperty("_TintColor")) s_additiveGlowMat.SetColor("_TintColor", Color.white);
            s_additiveGlowMat.renderQueue = 3000;
            return s_additiveGlowMat;
        }

        public static Material GetSoftMistMaterial()
        {
            if (s_alphaMistMat != null) return s_alphaMistMat;

            Shader sh = Shader.Find("Particles/Standard Unlit");
            if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (sh == null) sh = Shader.Find("Sprites/Default");

            s_alphaMistMat = new Material(sh);
            s_alphaMistMat.name = "CRP_Mat_SoftMistParticle";
            Texture2D tex = GetSoftMistTexture();
            s_alphaMistMat.mainTexture = tex;
            if (s_alphaMistMat.HasProperty("_MainTex")) s_alphaMistMat.SetTexture("_MainTex", tex);

            if (s_alphaMistMat.HasProperty("_Mode")) s_alphaMistMat.SetFloat("_Mode", 2f);
            if (s_alphaMistMat.HasProperty("_ColorMode")) s_alphaMistMat.SetFloat("_ColorMode", 0f);
            if (s_alphaMistMat.HasProperty("_SrcBlend")) s_alphaMistMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (s_alphaMistMat.HasProperty("_DstBlend")) s_alphaMistMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (s_alphaMistMat.HasProperty("_ZWrite")) s_alphaMistMat.SetInt("_ZWrite", 0);
            if (s_alphaMistMat.HasProperty("_Cull")) s_alphaMistMat.SetInt("_Cull", (int)CullMode.Off);
            s_alphaMistMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            s_alphaMistMat.DisableKeyword("_ALPHATEST_ON");
            s_alphaMistMat.EnableKeyword("_ALPHABLEND_ON");
            s_alphaMistMat.color = Color.white;
            if (s_alphaMistMat.HasProperty("_Color")) s_alphaMistMat.SetColor("_Color", Color.white);
            if (s_alphaMistMat.HasProperty("_TintColor")) s_alphaMistMat.SetColor("_TintColor", Color.white);
            s_alphaMistMat.renderQueue = 3000;
            return s_alphaMistMat;
        }

        public static Material GetAdditiveRibbonMaterial()
        {
            if (s_additiveRibbonMat != null) return s_additiveRibbonMat;

            Shader sh = Shader.Find("Particles/Standard Unlit");
            if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Additive");
            if (sh == null) sh = Shader.Find("Sprites/Default");

            s_additiveRibbonMat = new Material(sh);
            s_additiveRibbonMat.name = "CRP_Mat_AdditiveRibbon";
            Texture2D tex = GetSoftRibbonTexture();
            s_additiveRibbonMat.mainTexture = tex;
            if (s_additiveRibbonMat.HasProperty("_MainTex")) s_additiveRibbonMat.SetTexture("_MainTex", tex);

            if (s_additiveRibbonMat.HasProperty("_Mode")) s_additiveRibbonMat.SetFloat("_Mode", 4f);
            if (s_additiveRibbonMat.HasProperty("_ColorMode")) s_additiveRibbonMat.SetFloat("_ColorMode", 0f);
            if (s_additiveRibbonMat.HasProperty("_SrcBlend")) s_additiveRibbonMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (s_additiveRibbonMat.HasProperty("_DstBlend")) s_additiveRibbonMat.SetInt("_DstBlend", (int)BlendMode.One);
            if (s_additiveRibbonMat.HasProperty("_ZWrite")) s_additiveRibbonMat.SetInt("_ZWrite", 0);
            if (s_additiveRibbonMat.HasProperty("_Cull")) s_additiveRibbonMat.SetInt("_Cull", (int)CullMode.Off);
            s_additiveRibbonMat.color = Color.white;
            if (s_additiveRibbonMat.HasProperty("_Color")) s_additiveRibbonMat.SetColor("_Color", Color.white);
            if (s_additiveRibbonMat.HasProperty("_TintColor")) s_additiveRibbonMat.SetColor("_TintColor", Color.white);
            s_additiveRibbonMat.renderQueue = 3000;
            return s_additiveRibbonMat;
        }

        /// <summary>
        /// Spawns a smooth, non-pixelated glowing spark/wisp burst with soft fade-out and size tapering.
        /// </summary>
        public static void SpawnGlowBurst(
            Vector3 worldPos,
            Color startCol,
            Color endCol,
            float speed,
            short count,
            float lifetime = 0.60f,
            float baseSize = 0.22f,
            bool horizontalCircle = false,
            float shapeRadius = 0.40f,
            float gravity = 0f,
            bool stretchStreaks = true)
        {
            GameObject go = new GameObject("Coarstal_SmoothGlowVFX");
            go.transform.position = worldPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = lifetime + 0.25f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.72f, lifetime * 1.18f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.55f, speed * 1.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(baseSize * 0.70f, baseSize * 1.35f);
            main.startColor = Color.white;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(16, count + 12);

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, count) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            if (horizontalCircle)
            {
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = shapeRadius;
                shape.rotation = new Vector3(90f, 0f, 0f);
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = shapeRadius;
            }

            ParticleSystem.LimitVelocityOverLifetimeModule limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.limit = speed * 0.25f;
            limitVel.dampen = 0.14f;

            ParticleSystem.ColorOverLifetimeModule colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            Gradient grad = new Gradient();
            Color peak = Color.Lerp(startCol, Color.white, 0.30f);
            grad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(peak.r, peak.g, peak.b), 0.0f),
                    new GradientColorKey(new Color(startCol.r, startCol.g, startCol.b), 0.35f),
                    new GradientColorKey(new Color(endCol.r, endCol.g, endCol.b), 1.0f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(Mathf.Clamp01(startCol.a), 0.10f),
                    new GradientAlphaKey(Mathf.Clamp01(startCol.a * 0.65f), 0.55f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystem.SizeOverLifetimeModule sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0.0f, 0.65f),
                new Keyframe(0.18f, 1.00f),
                new Keyframe(1.0f, 0.12f));
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = GetAdditiveGlowMaterial();
                if (stretchStreaks)
                {
                    psr.renderMode = ParticleSystemRenderMode.Stretch;
                    psr.lengthScale = 1.55f;
                    psr.velocityScale = 0.045f;
                }
                else
                {
                    psr.renderMode = ParticleSystemRenderMode.Billboard;
                }
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            ps.Play();
            UnityEngine.Object.Destroy(go, lifetime * 1.35f + 0.6f);
        }

        /// <summary>
        /// Spawns organic, soft-edged smoke/shadow/miasma clouds + subtle glowing motes (zero square edges).
        /// </summary>
        public static void SpawnMistCloudBurst(
            Vector3 worldPos,
            Color mistColor,
            Color accentSparkColor,
            float speed,
            short puffCount,
            float lifetime = 0.85f,
            float puffSize = 0.85f,
            float shapeRadius = 0.42f)
        {
            GameObject go = new GameObject("Coarstal_SmoothMistVFX");
            go.transform.position = worldPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = lifetime + 0.3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.75f, lifetime * 1.20f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.30f, speed * 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(puffSize * 0.75f, puffSize * 1.30f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            main.gravityModifier = -0.08f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(16, puffCount + 8);

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, puffCount) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = shapeRadius;

            ParticleSystem.LimitVelocityOverLifetimeModule limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.limit = speed * 0.18f;
            limitVel.dampen = 0.18f;

            ParticleSystem.ColorOverLifetimeModule colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            Gradient grad = new Gradient();
            Color darkEnd = new Color(mistColor.r * 0.45f, mistColor.g * 0.45f, mistColor.b * 0.55f);
            grad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(mistColor.r, mistColor.g, mistColor.b), 0.0f),
                    new GradientColorKey(darkEnd, 1.0f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(Mathf.Clamp01(mistColor.a * 0.52f), 0.18f),
                    new GradientAlphaKey(Mathf.Clamp01(mistColor.a * 0.30f), 0.60f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystem.SizeOverLifetimeModule sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0.0f, 0.55f),
                new Keyframe(0.45f, 1.05f),
                new Keyframe(1.0f, 1.45f));
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = GetSoftMistMaterial();
                psr.renderMode = ParticleSystemRenderMode.Billboard;
                psr.sortMode = ParticleSystemSortMode.Distance;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            ps.Play();
            UnityEngine.Object.Destroy(go, lifetime * 1.4f + 0.6f);

            // Subtle companion glowing wisps so the mist feels magical and crisp
            short moteCount = (short)Mathf.Clamp(puffCount / 2, 6, 26);
            SpawnGlowBurst(
                worldPos,
                accentSparkColor,
                mistColor,
                speed * 0.85f,
                moteCount,
                lifetime * 0.78f,
                0.15f,
                horizontalCircle: false,
                shapeRadius: shapeRadius,
                gravity: -0.10f,
                stretchStreaks: false);
        }

        /// <summary>
        /// Spawns a smooth, soft-feathered expanding circular light wave on the ground.
        /// </summary>
        public static void SpawnExpandingGroundWave(Vector3 center, Color ringColor, float maxRadius, float duration = 0.80f, float startWidth = 0.28f)
        {
            GameObject ringGo = new GameObject("Coarstal_SmoothGroundWave");
            ringGo.transform.position = center + Vector3.up * 0.16f;

            LineRenderer lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            const int segs = 64;
            lr.positionCount = segs;
            lr.startWidth = startWidth;
            lr.endWidth = startWidth;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 4;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = GetAdditiveRibbonMaterial();
            lr.startColor = ringColor;
            lr.endColor = ringColor;

            SmoothGroundWaveAnimator anim = ringGo.AddComponent<SmoothGroundWaveAnimator>();
            anim.Line = lr;
            anim.Segments = segs;
            anim.MaxRadius = maxRadius;
            anim.Duration = Mathf.Max(0.15f, duration);
            anim.BaseWidth = startWidth;
            anim.BaseColor = ringColor;
        }

        private class SmoothGroundWaveAnimator : MonoBehaviour
        {
            public LineRenderer Line;
            public int Segments = 64;
            public float MaxRadius = 10f;
            public float Duration = 0.80f;
            public float BaseWidth = 0.28f;
            public Color BaseColor = Color.white;
            private float m_elapsed;

            private void Update()
            {
                m_elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(m_elapsed / Duration);
                if (Line == null || t >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }

                // Ease-out expansion + smooth alpha & width fade
                float eased = 1f - Mathf.Pow(1f - t, 2.2f);
                float r = Mathf.Lerp(0.45f, MaxRadius, eased);
                float step = (Mathf.PI * 2f) / Segments;
                for (int i = 0; i < Segments; i++)
                {
                    float a = i * step;
                    Line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                }

                float fade = 1f - (t * t);
                Color c = new Color(BaseColor.r, BaseColor.g, BaseColor.b, BaseColor.a * fade);
                Line.startColor = c;
                Line.endColor = c;

                float w = Mathf.Max(0.03f, BaseWidth * Mathf.Lerp(1.0f, 0.25f, t));
                Line.startWidth = w;
                Line.endWidth = w;
            }
        }
    }
}
