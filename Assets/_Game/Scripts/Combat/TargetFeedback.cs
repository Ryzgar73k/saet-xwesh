using System.Collections;
using UnityEngine;

namespace MobileTacticalFPS.Combat
{
    /// <summary>
    /// Simple sandbox feedback for destructible/shootable targets: flashes color on hit
    /// and knocks down / darkens when health reaches zero.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HealthComponent))]
    public class TargetFeedback : MonoBehaviour
    {
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Color baseColor = new Color(0.85f, 0.25f, 0.22f, 1f);
        [SerializeField] private Color hitFlashColor = Color.white;
        [SerializeField] private Color deadColor = new Color(0.22f, 0.22f, 0.24f, 1f);
        [SerializeField, Min(0.03f)] private float flashDuration = 0.08f;
        [SerializeField] private bool knockDownOnDeath = true;

        private HealthComponent _health;
        private Material _runtimeMaterial;
        private Coroutine _flashRoutine;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
            if (!targetRenderer)
                targetRenderer = GetComponentInChildren<Renderer>();

            if (targetRenderer)
            {
                _runtimeMaterial = targetRenderer.material;
                SetMaterialColor(baseColor);
            }
        }

        private void OnEnable()
        {
            if (!_health)
                return;
            _health.OnDamaged += HandleDamaged;
            _health.OnDied += HandleDied;
        }

        private void OnDisable()
        {
            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
                _flashRoutine = null;
            }
            if (!_health)
                return;
            _health.OnDamaged -= HandleDamaged;
            _health.OnDied -= HandleDied;
            if (!_health.IsDead)
                SetMaterialColor(baseColor);
        }

        private void OnDestroy()
        {
            if (_runtimeMaterial)
            {
                Destroy(_runtimeMaterial);
                _runtimeMaterial = null;
            }
        }

        private void HandleDamaged(DamageInfo info, float remaining)
        {
            if (_health.IsDead)
                return;

            if (_flashRoutine != null)
                StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(FlashRoutine());
        }

        private void HandleDied(DamageInfo info)
        {
            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
                _flashRoutine = null;
            }

            SetMaterialColor(deadColor);

            if (knockDownOnDeath)
            {
                Rigidbody rb = GetComponent<Rigidbody>();
                if (!rb)
                    rb = gameObject.AddComponent<Rigidbody>();
                rb.mass = 25f;
                rb.AddForceAtPosition(info.Direction.normalized * 140f + Vector3.up * 45f, info.HitPoint, ForceMode.Impulse);
            }
        }

        private IEnumerator FlashRoutine()
        {
            SetMaterialColor(hitFlashColor);
            yield return new WaitForSeconds(flashDuration);
            if (!_health.IsDead)
                SetMaterialColor(baseColor);
            _flashRoutine = null;
        }

        private void SetMaterialColor(Color color)
        {
            if (!_runtimeMaterial)
                return;
            if (_runtimeMaterial.HasProperty("_BaseColor"))
                _runtimeMaterial.SetColor("_BaseColor", color);
            if (_runtimeMaterial.HasProperty("_Color"))
                _runtimeMaterial.SetColor("_Color", color);
        }
    }
}
