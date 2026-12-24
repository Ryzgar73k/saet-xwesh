using UnityEngine;

namespace MobileTacticalFPS.VFX
{
    /// <summary>
    /// Pulses an aviation warning beacon using MaterialPropertyBlock so watchtowers
    /// blink vividly against the pre-dawn sky with zero per-instance material leaks.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class BlinkingBeaconVisual : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float frequencyHz = 0.85f;
        [SerializeField] private float phaseOffset;

        private MeshRenderer _renderer;
        private MaterialPropertyBlock _mpb;

        private static readonly Color DimRed = new Color(0.28f, 0.04f, 0.04f, 1f);
        private static readonly Color BrightRed = new Color(2.8f, 0.22f, 0.14f, 1f);

        public void Configure(float phase) => phaseOffset = phase;

        private void Awake()
        {
            _renderer = GetComponent<MeshRenderer>();
            _mpb = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (!_renderer) return;
            float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * frequencyHz * Mathf.PI * 2f + phaseOffset), 5f);
            Color col = Color.Lerp(DimRed, BrightRed, pulse);
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", col);
            _mpb.SetColor("_Color", col);
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
