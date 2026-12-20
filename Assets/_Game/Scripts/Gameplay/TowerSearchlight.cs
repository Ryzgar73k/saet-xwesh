using MobileTacticalFPS.Player;
using UnityEngine;

namespace FpsGame.Gameplay
{
    /// <summary>Rotating tower spot light. Detection itself is arbitrated by the
    /// scene's ConvoyEncounterController so the whole alarm stays one state.</summary>
    [DisallowMultipleComponent]
    public sealed class TowerSearchlight : MonoBehaviour
    {
        [SerializeField] private Light spotLight;
        [SerializeField] private float baseYaw = 70f;
        [SerializeField, Min(0f)] private float sweepArc = 16f;
        [SerializeField, Min(0f)] private float sweepSpeed = 32f;
        [SerializeField] private float pitch = 11f;

        private float _phase;

        public Light SpotLight => spotLight;
        public float DetectionRange => spotLight ? spotLight.range : 0f;
        public float DetectionHalfAngle => spotLight ? spotLight.spotAngle * 0.5f : 0f;

        public void Configure(Light light, float yaw, float arc, float speed, float downPitch)
        {
            spotLight = light;
            baseYaw = yaw;
            sweepArc = Mathf.Max(0f, arc);
            sweepSpeed = Mathf.Max(0f, speed);
            pitch = downPitch;
            _phase = 0f;
            ApplyRotation();
        }

        private void OnEnable()
        {
            _phase = 0f;
            ApplyRotation();
        }

        private void Update()
        {
            _phase += Time.deltaTime * sweepSpeed;
            if (_phase > 360f) _phase -= 360f;
            ApplyRotation();
        }

        private void ApplyRotation()
        {
            float yaw = baseYaw + Mathf.Sin(_phase * Mathf.Deg2Rad) * sweepArc * 0.5f;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        /// <summary>True when the player target point is inside the lit cone with clear line of sight.</summary>
        public bool TryDetect(Vector3 targetPoint, out float distance)
        {
            distance = 0f;
            if (!spotLight || !spotLight.enabled || !spotLight.gameObject.activeInHierarchy)
                return false;
            Transform lightTransform = spotLight.transform;
            Vector3 origin = lightTransform.position;
            Vector3 ray = targetPoint - origin;
            distance = ray.magnitude;
            if (distance < 0.01f || distance > spotLight.range)
                return false;
            Vector3 direction = ray / distance;
            if (Vector3.Angle(lightTransform.forward, direction) > spotLight.spotAngle * 0.5f)
                return false;

            RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider first = null;
            Transform towerRoot = transform.parent;
            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.distance >= nearest) continue;
                if (towerRoot && hit.collider.transform.IsChildOf(towerRoot)) continue;
                nearest = hit.distance;
                first = hit.collider;
            }
            return first && first.GetComponentInParent<PlayerMotor>() != null;
        }
    }
}
