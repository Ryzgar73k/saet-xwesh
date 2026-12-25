using UnityEngine;
using UnityEngine.EventSystems;

namespace MobileTacticalFPS.Input
{
    /// <summary>
    /// Multi-touch safe uGUI action button supporting hold, press-frame, and optional drag-look
    /// forwarding (useful for Fire button drag-to-aim on mobile shooters) via pointerId.
    /// </summary>
    [DisallowMultipleComponent]
    public class TouchButton : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
    {
        [Header("Optional Visual Feedback")]
        [SerializeField] private UnityEngine.UI.Image targetGraphic;
        [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.35f);
        [SerializeField] private Color pressedColor = new Color(1f, 0.78f, 0.2f, 0.7f);

        [Header("Optional Drag-to-Look (e.g., Fire Button)")]
        [SerializeField] private bool forwardDragToLook;
        [Tooltip("Fallback sensitivity used only when no TouchLookArea is assigned.")]
        [SerializeField, Min(0.01f)] private float dragSensitivity = 0.30f;
        [SerializeField, Min(1f)] private float maxDragDeltaPerFrame = 150f;
        [SerializeField] private bool invertYFallback;
        [Tooltip("Look area that receives this button's drag deltas. Auto-found when omitted.")]
        [SerializeField] private TouchLookArea lookArea;

        private int _activePointerId = int.MinValue;
        private bool _pressedThisFrame;
        private Vector2 _dragLookDelta;

        public bool IsHeld => _activePointerId != int.MinValue;
        public bool ForwardDragToLook => forwardDragToLook;
        public TouchLookArea LookArea => lookArea;

        private void Awake()
        {
            if (!targetGraphic)
                targetGraphic = GetComponent<UnityEngine.UI.Image>();

            if (!lookArea && forwardDragToLook)
                lookArea = FindAnyObjectByType<TouchLookArea>(FindObjectsInactive.Include);

            ApplyVisual(false);
        }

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
            _pressedThisFrame = false;
            _dragLookDelta = Vector2.zero;
            ApplyVisual(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != int.MinValue)
                return;

            _activePointerId = eventData.pointerId;
            _pressedThisFrame = true;
            ApplyVisual(true);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!forwardDragToLook || eventData.pointerId != _activePointerId)
                return;

            if (lookArea)
            {
                // Single sensitivity pipeline: the look area applies clamp + invertY.
                lookArea.AddExternalLookDelta(eventData.delta);
                return;
            }

            Vector2 clamped = Vector2.ClampMagnitude(eventData.delta, maxDragDeltaPerFrame);
            float sensitivity = dragSensitivity * LookSensitivitySettings.Multiplier;
            _dragLookDelta.x += clamped.x * sensitivity;
            _dragLookDelta.y += clamped.y * sensitivity * (invertYFallback ? -1f : 1f);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId)
                return;

            _activePointerId = int.MinValue;
            ApplyVisual(false);
        }

        public bool ConsumePressed()
        {
            bool val = _pressedThisFrame;
            _pressedThisFrame = false;
            return val;
        }

        public Vector2 ConsumeDragLookDelta()
        {
            Vector2 val = _dragLookDelta;
            _dragLookDelta = Vector2.zero;
            return val;
        }

        private void ApplyVisual(bool pressed)
        {
            if (targetGraphic)
                targetGraphic.color = pressed ? pressedColor : normalColor;
        }
    }
}
