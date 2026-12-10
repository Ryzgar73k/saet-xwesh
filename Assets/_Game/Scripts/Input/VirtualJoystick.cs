using UnityEngine;
using UnityEngine.EventSystems;

namespace MobileTacticalFPS.Input
{
    /// <summary>
    /// Multi-touch safe virtual thumbstick using explicit pointerId tracking.
    /// Works independently from TouchLookArea and action buttons.
    /// </summary>
    [DisallowMultipleComponent]
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("References")]
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform handle;

        [Header("Tuning")]
        [SerializeField, Min(10f)] private float handleRange = 75f;
        [SerializeField, Range(0f, 0.4f)] private float deadzone = 0.12f;
        [SerializeField, Range(0.5f, 1f)] private float sprintThreshold = 0.85f;

        private int _activePointerId = int.MinValue;
        private Vector2 _value;

        public Vector2 Value => _value;
        public bool IsSprintActive => _value.y >= sprintThreshold;
        public bool IsActive => _activePointerId != int.MinValue;

        private void Awake()
        {
            if (!background)
                background = transform as RectTransform;
            ResetHandle();
        }

        private void OnDisable()
        {
            _activePointerId = int.MinValue;
            _value = Vector2.zero;
            ResetHandle();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != int.MinValue)
                return;

            _activePointerId = eventData.pointerId;
            UpdateStick(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId)
                return;

            UpdateStick(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId)
                return;

            _activePointerId = int.MinValue;
            _value = Vector2.zero;
            ResetHandle();
        }

        private void UpdateStick(PointerEventData eventData)
        {
            if (!background)
                return;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                background, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
                return;

            Vector2 clamped = Vector2.ClampMagnitude(localPoint, handleRange);
            Vector2 normalized = clamped / handleRange;

            float mag = normalized.magnitude;
            if (mag < deadzone)
            {
                _value = Vector2.zero;
            }
            else
            {
                float remapped = (mag - deadzone) / (1f - deadzone);
                _value = normalized.normalized * Mathf.Clamp01(remapped);
            }

            if (handle)
                handle.anchoredPosition = clamped;
        }

        private void ResetHandle()
        {
            if (handle)
                handle.anchoredPosition = Vector2.zero;
        }
    }
}
