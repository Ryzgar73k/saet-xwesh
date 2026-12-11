using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MobileTacticalFPS.Input
{
    /// <summary>
    /// Multi-touch safe virtual thumbstick using explicit pointerId tracking.
    /// When floatingBase is enabled the whole zone is a transparent touch receiver:
    /// the visible base snaps to the first touch point (clamped inside the zone) and
    /// returns to its resting pose when the finger is released. Works independently
    /// from TouchLookArea and action buttons.
    /// </summary>
    [DisallowMultipleComponent]
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("References")]
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform handle;
        [Tooltip("Optional full-area touch receiver. Defaults to this RectTransform.")]
        [SerializeField] private RectTransform touchArea;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image handleImage;

        [Header("Floating Base")]
        [SerializeField] private bool floatingBase = true;
        [SerializeField, Min(0f)] private float edgePadding = 8f;
        [SerializeField] private Color restingBackgroundColor = new Color(1f, 1f, 1f, 0.16f);
        [SerializeField] private Color activeBackgroundColor = new Color(1f, 1f, 1f, 0.30f);
        [SerializeField] private Color restingHandleColor = new Color(1f, 1f, 1f, 0.55f);
        [SerializeField] private Color activeHandleColor = new Color(1f, 1f, 1f, 0.88f);

        [Header("Tuning")]
        [SerializeField, Min(10f)] private float handleRange = 75f;
        [SerializeField, Range(0f, 0.4f)] private float deadzone = 0.12f;
        [SerializeField, Range(0.5f, 1f)] private float sprintThreshold = 0.85f;

        private int _activePointerId = int.MinValue;
        private Vector2 _value;
        private Vector2 _gestureStartLocal;
        private Vector2 _restingAnchoredPosition;
        private bool _hasRestingPosition;

        public Vector2 Value => _value;
        public bool IsSprintActive => _value.y >= sprintThreshold;
        public bool IsActive => _activePointerId != int.MinValue;
        public RectTransform Background => background;
        public RectTransform Handle => handle;
        public RectTransform TouchArea => ResolveTouchArea();
        public Vector2 RestingAnchoredPosition => _restingAnchoredPosition;

        private void Awake()
        {
            ResolveReferences();
            CaptureRestingPose();
        }

        private void OnEnable()
        {
            if (!_hasRestingPosition)
                CaptureRestingPose();
        }

        private void OnDisable()
        {
            _activePointerId = int.MinValue;
            _value = Vector2.zero;
            if (handle)
                handle.anchoredPosition = Vector2.zero;
            RestoreRestingPose();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != int.MinValue)
                return;

            _activePointerId = eventData.pointerId;
            if (floatingBase)
                MoveBaseToPointer(eventData);
            CaptureGestureStart(eventData);
            ApplyVisual(true);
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
            if (handle)
                handle.anchoredPosition = Vector2.zero;
            RestoreRestingPose();
            ApplyVisual(false);
        }

        /// <summary>
        /// Moves the visible base to the first touch point, clamped so the whole
        /// background stays inside the transparent touch zone.
        /// </summary>
        private void MoveBaseToPointer(PointerEventData eventData)
        {
            if (!background)
                return;

            RectTransform area = ResolveTouchArea();
            if (!area || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    area, eventData.position, eventData.pressEventCamera, out Vector2 areaLocal))
                return;

            float radiusX = background.rect.width * 0.5f;
            float radiusY = background.rect.height * 0.5f;
            Rect areaRect = area.rect;

            float minX = areaRect.xMin + radiusX + edgePadding;
            float maxX = areaRect.xMax - radiusX - edgePadding;
            float minY = areaRect.yMin + radiusY + edgePadding;
            float maxY = areaRect.yMax - radiusY - edgePadding;

            if (minX > maxX) minX = maxX = areaRect.center.x;
            if (minY > maxY) minY = maxY = areaRect.center.y;

            Vector2 clampedLocal = new Vector2(
                Mathf.Clamp(areaLocal.x, minX, maxX),
                Mathf.Clamp(areaLocal.y, minY, maxY));

            // Work in world space so the background may live under any parent.
            background.position = area.TransformPoint(clampedLocal);
            if (handle)
                handle.anchoredPosition = Vector2.zero;
        }

        /// <summary>
        /// Stores where the finger first landed (in the touch-zone's local space).
        /// Movement is measured from this point, not from the clamped base centre,
        /// so touching a zone corner never produces instant movement.
        /// </summary>
        private void CaptureGestureStart(PointerEventData eventData)
        {
            RectTransform area = ResolveTouchArea();
            _gestureStartLocal = Vector2.zero;
            if (area && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    area, eventData.position, eventData.pressEventCamera, out Vector2 areaLocal))
                _gestureStartLocal = areaLocal;
        }

        private void UpdateStick(PointerEventData eventData)
        {
            RectTransform area = ResolveTouchArea();
            if (!background || !area)
                return;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                area, eventData.position, eventData.pressEventCamera, out Vector2 areaLocal))
                return;

            Vector2 clamped = Vector2.ClampMagnitude(areaLocal - _gestureStartLocal, handleRange);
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
            {
                // Keep the knob under the finger, but never farther than the base radius
                // when the base had to be clamped away from the touch point.
                Vector2 baseCenter = area.InverseTransformPoint(background.position);
                handle.anchoredPosition = Vector2.ClampMagnitude(areaLocal - baseCenter, handleRange);
            }
        }

        private void ResolveReferences()
        {
            RectTransform self = transform as RectTransform;

            if (!background)
            {
                Transform baseChild = transform.Find("JoystickBase");
                background = baseChild as RectTransform;
                if (!background)
                    background = self;
            }

            if (!touchArea)
                touchArea = self;

            if (!backgroundImage && background)
                backgroundImage = background.GetComponent<Image>();
            if (!handleImage && handle)
                handleImage = handle.GetComponent<Image>();
        }

        private void CaptureRestingPose()
        {
            if (!background)
                return;

            _restingAnchoredPosition = background.anchoredPosition;
            _hasRestingPosition = true;

            if (backgroundImage)
                restingBackgroundColor = backgroundImage.color;
            if (handleImage)
                restingHandleColor = handleImage.color;
        }

        private RectTransform ResolveTouchArea()
        {
            if (touchArea)
                return touchArea;
            return transform as RectTransform;
        }

        private void RestoreRestingPose()
        {
            if (floatingBase && background && _hasRestingPosition)
                background.anchoredPosition = _restingAnchoredPosition;
        }

        private void ApplyVisual(bool active)
        {
            if (backgroundImage)
                backgroundImage.color = active ? activeBackgroundColor : restingBackgroundColor;
            if (handleImage)
                handleImage.color = active ? activeHandleColor : restingHandleColor;
        }
    }
}
