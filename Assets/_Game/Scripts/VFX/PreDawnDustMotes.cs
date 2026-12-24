using UnityEngine;

namespace MobileTacticalFPS.VFX
{
    /// <summary>
    /// Lightweight mobile-friendly drifting dust/mist motes that follow the active camera.
    /// Adds pre-dawn wind atmosphere with minimal draw-call/overdraw cost.
    /// </summary>
    [DisallowMultipleComponent]
    public class PreDawnDustMotes : MonoBehaviour
    {
        private ParticleSystem _ps;
        private Material _material;
        private Transform _followCam;

        private void Awake()
        {
            _ps = GetComponent<ParticleSystem>();
            if (!_ps) _ps = gameObject.AddComponent<ParticleSystem>();

            var main = _ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.maxParticles = 38;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.10f);
            main.startColor = new Color(0.85f, 0.78f, 0.72f, 0.22f);

            var emission = _ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 10f;

            var shape = _ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 7f, 26f);

            var vel = _ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = 0.75f;
            vel.y = -0.05f;
            vel.z = 0.25f;

            var renderer = GetComponent<ParticleSystemRenderer>();
            if (renderer)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (shader)
                {
                    _material = new Material(shader) { name = "Proc_PreDawnDust" };
                    renderer.sharedMaterial = _material;
                }
            }

            _ps.Play();
        }

        private void LateUpdate()
        {
            if (!_followCam && Camera.main)
                _followCam = Camera.main.transform;
            if (_followCam)
                transform.position = _followCam.position + Vector3.up * 2.5f;
        }

        private void OnDestroy()
        {
            if (_material)
            {
                Destroy(_material);
                _material = null;
            }
        }
    }
}
