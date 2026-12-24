using UnityEngine;

namespace MobileTacticalFPS.VFX
{
    /// <summary>
    /// Gently drifts the parent transform of 3D low-poly sky cloud clusters back and forth
    /// along the prevailing dawn wind with zero per-frame allocations.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SlowCloudDrift : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float driftSpeed = 0.45f;
        [SerializeField, Min(1f)] private float driftRange = 35f;
        [SerializeField] private Vector3 windDirection = new Vector3(0.92f, 0f, 0.39f);

        private Vector3 _origin;
        private Vector3 _dirNormalized;
        private float _phase;

        private void Awake()
        {
            _origin = transform.localPosition;
            _dirNormalized = windDirection.sqrMagnitude > 0.001f ? windDirection.normalized : Vector3.right;
        }

        private void Update()
        {
            if (driftSpeed <= 0f || driftRange <= 0f) return;
            _phase += Time.deltaTime * (driftSpeed / driftRange);
            float offset = Mathf.Sin(_phase) * driftRange;
            transform.localPosition = _origin + _dirNormalized * offset;
        }
    }
}
