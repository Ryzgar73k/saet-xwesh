using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    /// <summary>
    /// Rotates and gently bobs the tactical cyan diamond objective beacon so it reads
    /// unmistakably as a holographic objective marker rather than a camp light bulb.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ObjectiveBeaconVisual : MonoBehaviour
    {
        [SerializeField] private float rotateSpeedDeg = 65f;
        [SerializeField] private float bobAmplitude = 0.14f;
        [SerializeField] private float bobFrequency = 2.2f;

        private Vector3 _baseLocalPos;
        private bool _captured;

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
            _captured = true;
        }

        private void Update()
        {
            if (!_captured)
            {
                _baseLocalPos = transform.localPosition;
                _captured = true;
            }
            transform.Rotate(Vector3.up, rotateSpeedDeg * Time.deltaTime, Space.Self);
            Vector3 pos = _baseLocalPos;
            pos.y += Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
            transform.localPosition = pos;
        }
    }
}
