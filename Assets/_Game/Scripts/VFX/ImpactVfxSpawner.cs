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
        private static Texture2D s_scorchTex;
        private static Mesh s_quadMesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticPool()
        {
            s_impactPool.Clear();
            s_scorchPool.Clear();
            s_impactIndex = 0;
            s_scorchIndex = 0;
            s_root = null;
            if (s_particleMat) { Object.Destroy(s_particleMat); s_particleMat = null; }
            if (s_scorchMat) { Object.Destroy(s_scorchMat); s_scorchMat = null; }
            if (s_scorchTex) { Object.Destroy(s_scorchTex); s_scorchTex = null; }
            s_quadMesh = null;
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

        public static GameObject SpawnBlastScorch(Vector3 position, float radius = 3.6f)
        {
            EnsureRoot();
            Vector3 groundPos = position;
            Vector3 groundNormal = Vector3.up;
            if (Physics.Raycast(position + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            {
                groundPos = hit.point;
                groundNormal = hit.normal;
            }

            GameObject decal = GetOrCreateScorchQuad();
            if (!decal) return null;

            float diameter = Mathf.Max(0.8f, radius * 2f);
            // Lift above road ribbon (+0.045m) so craters visibly char asphalt without z-fighting.
            decal.transform.position = groundPos + groundNormal * 0.085f;
            // Align quad (+Z normal in Unity primitive) with -groundNormal so front face points up.
            decal.transform.rotation = Quaternion.LookRotation(-groundNormal, Vector3.forward);
            decal.transform.localScale = new Vector3(diameter, diameter, 1f);
            decal.SetActive(true);

            // Emit quick ember sparks upward from blast crater
            SpawnImpact(groundPos + groundNormal * 0.12f, groundNormal, ImpactSurface.Metal);
            return decal;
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
            int idx = s_impactIndex++ % s_impactPool.Count;
            if (!s_impactPool[idx])
            {
                s_impactPool.Clear();
                return GetOrCreateImpactSystem();
            }
            return s_impactPool[idx];
        }

        private static GameObject GetOrCreateScorchQuad()
        {
            if (s_scorchPool.Count < MaxScorchPool)
            {
                if (!s_quadMesh)
                {
                    GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    s_quadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                    Object.DestroyImmediate(tmp);
                }
                GameObject quad = new GameObject($"BlastScorch_{s_scorchPool.Count:00}", typeof(MeshFilter), typeof(MeshRenderer));
                quad.GetComponent<MeshFilter>().sharedMesh = s_quadMesh;
                quad.transform.SetParent(s_root, false);
                MeshRenderer mr = quad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = GetScorchMaterial();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
                s_scorchPool.Add(quad);
                return quad;
            }

            int idx = s_scorchIndex++ % s_scorchPool.Count;
            if (!s_scorchPool[idx])
            {
                s_scorchPool.Clear();
                return GetOrCreateScorchQuad();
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

        private static Material GetScorchMaterial()
        {
            if (s_scorchMat) return s_scorchMat;
            const int size = 64;
            s_scorchTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float ny = (y / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Clamp01(1f - r);
                    alpha = alpha * alpha;
                    byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(18f, 48f, r));
                    byte a = (byte)Mathf.RoundToInt(alpha * 215f);
                    pixels[y * size + x] = new Color32(shade, (byte)(shade * 0.9f), (byte)(shade * 0.8f), a);
                }
            }
            s_scorchTex.SetPixels32(pixels);
            s_scorchTex.Apply();

            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            s_scorchMat = new Material(shader) { name = "Proc_BlastScorch", mainTexture = s_scorchTex };
            return s_scorchMat;
        }
    }
}
