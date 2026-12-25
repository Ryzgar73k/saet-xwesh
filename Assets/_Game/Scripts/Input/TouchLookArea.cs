using UnityEngine;
using UnityEngine.EventSystems;

namespace MobileTacticalFPS.Input
{
    /// <summary>
    /// Right-screen touch look zone tracking a single active finger via eventData.pointerId.
    /// Allows simultaneous movement (VirtualJoystick) and button presses (Fire/ADS).
    /// Also accepts external drag deltas, so holding and dragging the Fire button rotates
    /// the camera/turret through the exact same sensitivity pipeline.
    /// </summary>
    [DisallowMultipleComponent]
    public class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
    {
        [Header("Sensitivity")]
        [Tooltip("Degrees of rotation per screen pixel. 0.30 gives ~108 degrees for a third of a 1080px-wide screen.")]
        [SerializeField, Min(0.01f)] private float touchSensitivity = 0.30f;
        [SerializeField, Min(1f)] private float maxDeltaPerFrame = 150f;
        [SerializeField] private bool invertY;

        private int _activePointerId = int.MinValue;
        private Vector2 _accumulatedDelta;

        public bool IsDragging => _activePointerId != int.MinValue;
        public float TouchSensitivity => touchSensitivity;

        private void OnDisable()
        {
            ResetPointer();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                ResetPointer();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                ResetPointer();
        }

        public void OnCancel(BaseEventData eventData)
        {
            ResetPointer();
        }

        private void ResetPointer()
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

            ApplyLookDelta(eventData.delta);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId)
                return;

            _activePointerId = int.MinValue;
        }

        /// <summary>
        /// Adds a screen-space drag delta (pixels) to the look accumulator. Used by
        /// TouchButton drag forwarding (Fire button hold + drag) and any external
        /// aim input. Applies the same clamp, sensitivity and invert-Y rules as
        /// a normal drag on this area.
        /// </summary>
        public void AddExternalLookDelta(Vector2 screenDelta)
        {
            ApplyLookDelta(screenDelta);
        }

        private void ApplyLookDelta(Vector2 screenDelta)
        {
            if (screenDelta.sqrMagnitude <= 0f)
                return;

            Vector2 delta = Vector2.ClampMagnitude(screenDelta, maxDeltaPerFrame);
            float sensitivity = touchSensitivity * LookSensitivitySettings.Multiplier;
            _accumulatedDelta.x += delta.x * sensitivity;
            _accumulatedDelta.y += delta.y * sensitivity * (invertY ? -1f : 1f);
        }

        public Vector2 ConsumeLookDelta()
        {
            Vector2 delta = _accumulatedDelta;
            _accumulatedDelta = Vector2.zero;
            return delta;
        }
    }
}
