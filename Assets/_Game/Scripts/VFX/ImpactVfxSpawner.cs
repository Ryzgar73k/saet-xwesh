using System.Collections.Generic;
using UnityEngine;

namespace MobileTacticalFPS.VFX
{
    public enum ImpactSurface
    {
        Dirt = 0,
        Concrete = 1,
        Metal = 2,
        Flesh = 3
    }

    /// <summary>
    /// Mobile-friendly pooled bullet impact particles (dirt/concrete/metal/flesh)
    /// and ground blast scorch decals. Zero per-shot allocations after warm-up.
    /// </summary>
    public static class ImpactVfxSpawner
    {
        private const int MaxImpactPool = 12;
        private const int MaxScorchPool = 16;

        private static Transform s_root;
        private static readonly List<ParticleSystem> s_impactPool = new List<ParticleSystem>();
        private static readonly List<GameObject> s_scorchPool = new List<GameObject>();
        private static int s_impactIndex;
        private static int s_scorchIndex;
        private static Material s_particleMat;
        private static Material s_scorchMat;
        private static Texture2D s_shockwaveTex;
        private static Mesh s_craterMesh;
        private static Mesh s_ringMesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticPool()
        {
            s_impactPool.Clear();
            s_scorchPool.Clear();
            s_impactIndex = 0;
            s_scorchIndex = 0;
            s_root = null;
            if (s_particleMat) { DestroySafe(s_particleMat); s_particleMat = null; }
            if (s_scorchMat) { DestroySafe(s_scorchMat); s_scorchMat = null; }
            if (s_shockwaveTex) { DestroySafe(s_shockwaveTex); s_shockwaveTex = null; }
            if (s_craterMesh) { DestroySafe(s_craterMesh); s_craterMesh = null; }
            if (s_ringMesh) { DestroySafe(s_ringMesh); s_ringMesh = null; }
        }

        private static void DestroySafe(Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        private static void EnsureRoot()
        {
            if (s_root) return;
            GameObject go = new GameObject("ImpactVfx_Pool");
            s_root = go.transform;
        }

        public static void SpawnImpact(Vector3 point, Vector3 normal, ImpactSurface surface)
        {
            EnsureRoot();
            ParticleSystem ps = GetOrCreateImpactSystem();
            if (!ps) return;

            Vector3 dir = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
            ps.transform.SetPositionAndRotation(point + dir * 0.03f, Quaternion.LookRotation(dir));

            var main = ps.main;
            var emission = ps.emission;
            switch (surface)
            {
                case ImpactSurface.Metal:
                    main.startColor = new Color(1f, 0.78f, 0.30f, 1f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7.2f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
                    main.gravityModifier = 1.25f;
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 9) });
                    break;
                case ImpactSurface.Concrete:
                    main.startColor = new Color(0.76f, 0.75f, 0.72f, 0.90f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.8f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
                    main.gravityModifier = 0.65f;
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 7) });
                    break;
                case ImpactSurface.Flesh:
                    main.startColor = new Color(0.68f, 0.10f, 0.08f, 0.92f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
                    main.gravityModifier = 0.85f;
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
                    break;
                default: // Dirt
                    main.startColor = new Color(0.66f, 0.54f, 0.38f, 0.88f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.4f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
                    main.gravityModifier = 0.45f;
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
                    break;
            }

            ps.Clear(true);
            ps.Play(true);
        }

        private static bool TrySampleGround(Vector3 position, out Vector3 groundPos, out Vector3 groundNormal)
        {
            int groundMask = ~Physics.IgnoreRaycastLayer;
            RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up * 4f, Vector3.down, 14f, groundMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (!col) continue;
                if (col.GetComponentInParent<FpsGame.Gameplay.ConvoyVehicle>() != null) continue;
                if (col.GetComponentInParent<MobileTacticalFPS.Gameplay.EnemySoldierAI>() != null) continue;
                if (col.GetComponentInParent<MobileTacticalFPS.Player.PlayerMotor>() != null) continue;
                if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic) continue;
                groundPos = hits[i].point;
                groundNormal = hits[i].normal;
                return true;
            }
            groundPos = new Vector3(position.x, 0f, position.z);
            groundNormal = Vector3.up;
            return false;
        }

        public static GameObject SpawnBlastScorch(Vector3 position, float radius = 3.6f)
        {
            EnsureRoot();
            TrySampleGround(position, out Vector3 groundPos, out Vector3 groundNormal);

            GameObject crater = GetOrCreateScorchCrater();
            if (!crater) return null;

            float scaleR = Mathf.Max(0.8f, radius * 0.72f);
            // Flush onto road/terrain with clean low-poly 3D crater dish covering Road_CenterDash (y=0.088m).
            crater.transform.position = groundPos + groundNormal * 0.085f;
            crater.transform.rotation = Quaternion.FromToRotation(Vector3.up, groundNormal)
                * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            crater.transform.localScale = new Vector3(scaleR, 1f, scaleR);
            crater.SetActive(true);

            // Emit quick dark dust/spark burst upward from crater pit + rising stylized smoke plume
            SpawnImpact(groundPos + groundNormal * 0.12f, groundNormal, ImpactSurface.Dirt);
            SpawnBlastSmoke(groundPos, groundNormal);
            return crater;
        }

        private static void SpawnBlastSmoke(Vector3 groundPos, Vector3 groundNormal)
        {
            GameObject go = new GameObject("BlastSmokePlume");
            go.transform.SetParent(s_root, false);
            go.transform.SetPositionAndRotation(
                groundPos + groundNormal * 0.25f,
                Quaternion.LookRotation(groundNormal));

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 4.2f;
            main.maxParticles = 16;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.7f);
            main.gravityModifier = -0.14f;
            main.startColor = new Color(0.24f, 0.22f, 0.23f, 0.62f);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 4.5f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.55f;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.22f, 0.20f, 0.21f), 0f), new GradientColorKey(new Color(0.56f, 0.48f, 0.44f), 1f) },
                new[] { new GradientAlphaKey(0.0f, 0f), new GradientAlphaKey(0.58f, 0.14f), new GradientAlphaKey(0.32f, 0.68f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = g;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.6f), new Keyframe(1f, 1.9f)));

            var mr = go.GetComponent<ParticleSystemRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sharedMaterial = GetParticleMaterial();
            ps.Play();
            Object.Destroy(go, 5.5f);
        }

        public static GameObject SpawnBlastShockwave(Vector3 centre, float maxRadius = 11f)
        {
            EnsureRoot();
            TrySampleGround(centre, out Vector3 groundPos, out Vector3 groundNormal);

            if (!s_ringMesh)
                s_ringMesh = BuildShockwaveRingMesh();

            GameObject go = new GameObject("BlastShockwave", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(s_root, false);
            go.transform.SetPositionAndRotation(
                groundPos + groundNormal * 0.14f,
                Quaternion.FromToRotation(Vector3.up, groundNormal));
            go.transform.localScale = Vector3.one * 0.6f;
            go.GetComponent<MeshFilter>().sharedMesh = s_ringMesh;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = shader ? new Material(shader) { name = "Proc_BlastShockwave" } : null;
            if (mat)
            {
                if (mat.HasProperty("_Surface"))
                {
                    mat.SetFloat("_Surface", 1f);
                    mat.SetFloat("_Blend", 0f);
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0f);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                mat.mainTexture = GetShockwaveTexture();
                Color startCol = new Color(1.6f, 0.88f, 0.42f, 0.58f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", startCol);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", startCol);
                mr.sharedMaterial = mat;
            }

            Light flash = go.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.range = 42f;
            flash.color = new Color(1f, 0.62f, 0.26f);
            flash.intensity = 34f;
            flash.shadows = LightShadows.None;
            flash.renderMode = LightRenderMode.Auto;

            BlastShockwaveDriver driver = go.AddComponent<BlastShockwaveDriver>();
            driver.Initialize(mat, flash, Mathf.Max(2f, maxRadius));
            return go;
        }

        private static Texture2D GetShockwaveTexture()
        {
            if (s_shockwaveTex) return s_shockwaveTex;
            const int w = 4;
            const int h = 32;
            s_shockwaveTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                // Soft inner & outer feathering with a crisp bright front crest near v=0.72
                float envelope = Mathf.Sin(v * Mathf.PI);
                float crest = Mathf.Exp(-Mathf.Pow((v - 0.72f) / 0.16f, 2f));
                float a = Mathf.Clamp01(envelope * 0.55f + crest * 0.65f);
                byte alpha = (byte)Mathf.RoundToInt(a * 255f);
                byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(210f, 255f, crest));
                byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(150f, 240f, crest));
                Color32 col = new Color32(255, g, b, alpha);
                for (int x = 0; x < w; x++) pixels[y * w + x] = col;
            }
            s_shockwaveTex.SetPixels32(pixels);
            s_shockwaveTex.Apply();
            return s_shockwaveTex;
        }

        private static Mesh BuildShockwaveRingMesh()
        {
            const int segments = 48;
            const float innerR = 0.76f;
            const float outerR = 1.0f;
            Vector3[] verts = new Vector3[(segments + 1) * 2];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float a = t * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                uvs[i * 2] = new Vector2(t, 0f);
                uvs[i * 2 + 1] = new Vector2(t, 1f);
                if (i < segments)
                {
                    int k = i * 6;
                    int v0 = i * 2;
                    tris[k] = v0; tris[k + 1] = v0 + 2; tris[k + 2] = v0 + 1;
                    tris[k + 3] = v0 + 1; tris[k + 4] = v0 + 2; tris[k + 5] = v0 + 3;
                }
            }
            Mesh mesh = new Mesh { name = "Proc_ShockwaveRing" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public sealed class BlastShockwaveDriver : MonoBehaviour
        {
            private const float RingDuration = 0.36f;
            private const float FlashDuration = 0.28f;
            private const float LifeDuration = 0.38f;
            private Material _mat;
            private Light _light;
            private float _maxRadius;
            private float _elapsed;
            private static readonly Color BaseTint = new Color(1.6f, 0.88f, 0.42f, 0.58f);

            public void Initialize(Material mat, Light flashLight, float maxRadius)
            {
                _mat = mat;
                _light = flashLight;
                _maxRadius = maxRadius;
            }

            public void ApplyProgress(float elapsed)
            {
                _elapsed = elapsed;
                float rt = Mathf.Clamp01(_elapsed / RingDuration);
                float eased = 1f - (1f - rt) * (1f - rt);
                float scale = Mathf.Lerp(0.6f, _maxRadius, eased);
                transform.localScale = new Vector3(scale, 1f, scale);
                if (_mat)
                {
                    Color col = new Color(BaseTint.r, BaseTint.g, BaseTint.b, BaseTint.a * (1f - rt));
                    if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", col);
                    if (_mat.HasProperty("_Color")) _mat.SetColor("_Color", col);
                }
                if (_light)
                {
                    float ft = Mathf.Clamp01(_elapsed / FlashDuration);
                    float falloff = (1f - ft) * (1f - ft);
                    _light.intensity = 34f * falloff;
                    if (ft >= 1f) _light.enabled = false;
                }
            }

            private void Update()
            {
                ApplyProgress(_elapsed + Time.deltaTime);
                if (_elapsed >= LifeDuration)
                    Destroy(gameObject);
            }

            private void OnDestroy()
            {
                if (_mat) Destroy(_mat);
            }
        }

        private static ParticleSystem GetOrCreateImpactSystem()
        {
            if (s_impactPool.Count < MaxImpactPool)
            {
                GameObject go = new GameObject($"ImpactFX_{s_impactPool.Count:00}");
                go.transform.SetParent(s_root, false);
                ParticleSystem ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 18;
                var emission = ps.emission;
                emission.enabled = true;
                emission.rateOverTime = 0f;
                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 32f;
                shape.radius = 0.04f;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sharedMaterial = GetParticleMaterial();
                s_impactPool.Add(ps);
                return ps;
            }

            // Cleanup if scene changed and destroyed pooled objects
            int idx = (s_impactIndex++ & int.MaxValue) % s_impactPool.Count;
            if (!s_impactPool[idx])
            {
                s_impactPool.Clear();
                s_impactIndex = 0;
                return GetOrCreateImpactSystem();
            }
            return s_impactPool[idx];
        }

        private static GameObject GetOrCreateScorchCrater()
        {
            if (s_scorchPool.Count < MaxScorchPool)
            {
                if (!s_craterMesh)
                    s_craterMesh = BuildStylizedCraterMesh();

                GameObject crater = new GameObject($"BlastScorch_{s_scorchPool.Count:00}", typeof(MeshFilter), typeof(MeshRenderer));
                crater.GetComponent<MeshFilter>().sharedMesh = s_craterMesh;
                crater.transform.SetParent(s_root, false);
                MeshRenderer mr = crater.GetComponent<MeshRenderer>();
                mr.sharedMaterial = GetScorchMaterial();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
                s_scorchPool.Add(crater);
                return crater;
            }

            int idx = (s_scorchIndex++ & int.MaxValue) % s_scorchPool.Count;
            if (!s_scorchPool[idx])
            {
                s_scorchPool.Clear();
                s_scorchIndex = 0;
                return GetOrCreateScorchCrater();
            }
            return s_scorchPool[idx];
        }

        private static Material GetParticleMaterial()
        {
            if (s_particleMat) return s_particleMat;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            s_particleMat = new Material(shader) { name = "Proc_ImpactParticle" };
            return s_particleMat;
        }

        private static Mesh BuildStylizedCraterMesh()
        {
            // Clean 14-sided flat-shaded low-poly 3D crater dish (zero cube rubble, zero muddy bitmap!).
            const int sides = 14;
            float[] radii = { 0.0f, 0.36f, 0.68f, 1.0f };
            float[] heights = { 0.022f, 0.026f, 0.105f, -0.025f };
            Color colCore = new Color(0.08f, 0.07f, 0.07f, 1f);
            Color colMid = new Color(0.17f, 0.14f, 0.13f, 1f);
            Color colRim = new Color(0.29f, 0.25f, 0.21f, 1f);
            Color colOuter = new Color(0.24f, 0.21f, 0.18f, 1f);
            Color[] ringColors = { colCore, colMid, colRim, colOuter };

            Vector3 RingPoint(int ring, int seg)
            {
                if (ring == 0) return new Vector3(0f, heights[0], 0f);
                float a = (seg % sides) / (float)sides * Mathf.PI * 2f;
                // Deterministic subtle asymmetry so crater feels organically blasted.
                float jag = 1f + 0.11f * Mathf.Sin(a * 3f + ring * 1.4f) + 0.06f * Mathf.Cos(a * 5f - ring * 0.9f);
                float r = radii[ring] * (ring == 3 ? jag * 1.05f : jag);
                float y = heights[ring] + (ring == 2 ? 0.028f * Mathf.Sin(a * 4f + 0.7f) : 0f);
                return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();

            void AddFlatTri(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                if (n.y < 0f) n = -n;
                int start = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(n); norms.Add(n); norms.Add(n);
                cols.Add(color); cols.Add(color); cols.Add(color);
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
            }

            Vector3 center = RingPoint(0, 0);
            for (int i = 0; i < sides; i++)
            {
                // Inner core fan (upward facing left-handed winding)
                AddFlatTri(center, RingPoint(1, i + 1), RingPoint(1, i), colCore);
                // Mid bowl
                Color mCol = Color.Lerp(colMid, colCore, (i % 2) * 0.18f);
                AddFlatTri(RingPoint(1, i), RingPoint(1, i + 1), RingPoint(2, i + 1), mCol);
                AddFlatTri(RingPoint(1, i), RingPoint(2, i + 1), RingPoint(2, i), colMid);
                // Raised fractured asphalt rim tapering flush into road
                Color rCol = Color.Lerp(colRim, colOuter, (i % 2) * 0.22f);
                AddFlatTri(RingPoint(2, i), RingPoint(2, i + 1), RingPoint(3, i + 1), rCol);
                AddFlatTri(RingPoint(2, i), RingPoint(3, i + 1), RingPoint(3, i), ringColors[3]);
            }

            Mesh mesh = new Mesh { name = "Proc_StylizedCrater" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material GetScorchMaterial()
        {
            if (s_scorchMat) return s_scorchMat;
            Shader shader = Shader.Find("MobileTacticalFPS/StylizedLowPolyTerrain")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            s_scorchMat = new Material(shader) { name = "Proc_BlastScorch" };
            if (s_scorchMat.HasProperty("_BaseColor")) s_scorchMat.SetColor("_BaseColor", Color.white);
            if (s_scorchMat.HasProperty("_Smoothness")) s_scorchMat.SetFloat("_Smoothness", 0.06f);
            if (s_scorchMat.HasProperty("_ShadowTint")) s_scorchMat.SetColor("_ShadowTint", new Color(0.24f, 0.18f, 0.20f, 1f));
            if (s_scorchMat.HasProperty("_RimStrength")) s_scorchMat.SetFloat("_RimStrength", 0.05f);
            return s_scorchMat;
        }
    }
}
