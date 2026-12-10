using UnityEngine;
using UnityEngine.EventSystems;

namespace MobileTacticalFPS.Input
{
    /// <summary>
    /// Right-screen touch look zone tracking a single active finger via eventData.pointerId.
    /// Allows simultaneous movement (VirtualJoystick) and button presses (Fire/ADS).
    /// </summary>
    [DisallowMultipleComponent]
    public class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("Sensitivity")]
        [SerializeField, Min(0.01f)] private float touchSensitivity = 0.22f;
        [SerializeField, Min(1f)] private float maxDeltaPerFrame = 150f;
        [SerializeField] private bool invertY;

        private int _activePointerId = int.MinValue;
        private Vector2 _accumulatedDelta;

        public bool IsDragging => _activePointerId != int.MinValue;

        private void OnDisable()
        {
            _activePointerId = int.MinValue;
            _accumulatedDelta = Vector2.zero;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != int.MinValue)
                return;

            _activePointerId = eventData.pointerId;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId)
                return;

            Vector2 delta = Vector2.ClampMagnitude(eventData.delta, maxDeltaPerFrame);
            _accumulatedDelta.x += delta.x * touchSensitivity;
            _accumulatedDelta.y += delta.y * touchSensitivity * (invertY ? -1f : 1f);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId)
                return;

            _activePointerId = int.MinValue;
        }

        public Vector2 ConsumeLookDelta()
        {
            Vector2 delta = _accumulatedDelta;
            _accumulatedDelta = Vector2.zero;
            return delta;
        }
    }
}
