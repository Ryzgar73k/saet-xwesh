using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    /// <summary>
    /// Capture zone for hangar/warehouse securing objectives.
    /// Implements IMissionTarget for integration with MissionManager.
    /// </summary>
    [DisallowMultipleComponent]
    public class HangarCaptureZone : MonoBehaviour, IMissionTarget
    {
        [Header("Capture Zone Settings")]
        [SerializeField] private string targetDisplayName = "HANGAR KONTROL NOKTASI";
        [SerializeField, Min(2f)] private float captureRadius = 8.5f;
        [SerializeField, Min(1f)] private float captureDuration = 5.0f;
        [SerializeField] private bool requireNearbyGuardsCleared = true;
        [SerializeField, Min(5f)] private float guardClearRadius = 24f;

        [Header("Visual Feedback")]
        [SerializeField] private Color captureColorEmerald = new Color(0.18f, 0.95f, 0.45f, 1f);
        [SerializeField] private Color captureColorAmber = new Color(1f, 0.72f, 0.16f, 1f);
        [SerializeField] private Color captureColorCyan = new Color(0.24f, 0.65f, 1f, 1f);
        [SerializeField] private Color captureColorRed = new Color(1f, 0.22f, 0.18f, 1f);
        [SerializeField, Min(0.1f)] private float ringHeight = 0.15f;

        private float _progress;
        private bool _isCapturing;
        private PlayerMotor _playerMotor;
        private MissionHudController _missionHud;
        private PlayerHudController _playerHud;
        private LineRenderer _captureRing;
        private Transform _captureRingTransform;

        public string TargetDisplayName => targetDisplayName;
        public bool IsDefeated { get; private set; }
        public bool HasEscaped => false;
        public float CaptureProgress => _progress;
        public string CaptureStatusText { get; private set; }

        private void Awake()
        {
            // Build procedural glowing tactical ground ring
            BuildCaptureRing();

            _progress = 0f;
            IsDefeated = false;
        }

        private void Start()
        {
            // Cache references
            _playerMotor = FindAnyObjectByType<PlayerMotor>();
            _missionHud = FindAnyObjectByType<MissionHudController>();
            _playerHud = FindAnyObjectByType<PlayerHudController>();
        }

        private void BuildCaptureRing()
        {
            GameObject ringObj = new GameObject("HangarCaptureRing");
            ringObj.transform.SetParent(transform, false);
            ringObj.layer = gameObject.layer;

            _captureRing = ringObj.AddComponent<LineRenderer>();
            _captureRing.positionCount = 33; // 32 segments + closing point
            _captureRing.startWidth = 0.25f;
            _captureRing.endWidth = 0.12f;
            _captureRing.useWorldSpace = false;
            _captureRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _captureRing.receiveShadows = false;
            _captureRing.loop = true;

            // Create material for the ring
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader)
            {
                Material mat = new Material(shader);
                mat.color = new Color(0.24f, 0.65f, 1f, 0.7f);
                mat.SetColor("_EmissionColor", new Color(0.24f, 0.65f, 1f, 1f));
                mat.EnableKeyword("_EMISSION");
                _captureRing.sharedMaterial = mat;
            }

            // Position ring at ground level
            _captureRingTransform = ringObj.transform;
            _captureRingTransform.position = new Vector3(
                transform.position.x,
                transform.position.y + ringHeight,
                transform.position.z);

            UpdateRingVisuals();
        }

        private void UpdateRingVisuals()
        {
            if (!_captureRing)
                return;

            // Build circle points
            float radius = captureRadius;
            int segments = 32;
            float angleStep = (Mathf.PI * 2f) / segments;

            for (int i = 0; i < _captureRing.positionCount; i++)
            {
                float angle = i * angleStep;
                float x = radius * Mathf.Cos(angle);
                float z = radius * Mathf.Sin(angle);
                _captureRing.SetPosition(i, new Vector3(x, 0f, z));
            }
        }

        private void Update()
        {
            if (IsDefeated)
                return;

            // Find references if not cached
            if (!_playerMotor)
                _playerMotor = FindAnyObjectByType<PlayerMotor>();
            if (!_missionHud)
                _missionHud = FindAnyObjectByType<MissionHudController>();
            if (!_playerHud)
                _playerHud = FindAnyObjectByType<PlayerHudController>();

            if (!_playerMotor)
                return;

            // Check flat distance to player
            float playerDist = Vector3.Distance(
                new Vector3(_playerMotor.transform.position.x, 0f, _playerMotor.transform.position.z),
                new Vector3(transform.position.x, 0f, transform.position.z));

            bool playerInside = playerDist <= captureRadius;

            if (playerInside)
            {
                // Check for nearby guards blocking capture
                int nearbyGuards = CountAliveGuardsWithinRadius();

                if (requireNearbyGuardsCleared && nearbyGuards > 0)
                {
                    // Blocked by nearby guards
                    _isCapturing = false;
                    _progress = Mathf.Max(0f, _progress - Time.deltaTime * 0.3f);

                    // Amber-red ring, show capture progress with guard count
                    UpdateRingVisualColor(captureColorRed);
                    CaptureStatusText = $"HANGARI TEMİZLE ({nearbyGuards} NÖBETÇİ)";

                    if (_missionHud)
                        _missionHud.SetCaptureProgress(true, _progress, CaptureStatusText);
                }
                else
                {
                    // Capture in progress
                    _isCapturing = true;
                    _progress += Time.deltaTime / captureDuration;

                    // Emerald ring, show capture progress percentage
                    UpdateRingVisualColor(captureColorEmerald);
                    int progressPercent = Mathf.RoundToInt(_progress * 100f);
                    CaptureStatusText = $"HANGAR ELE GEÇİRİLİYOR %{progressPercent}";

                    if (_missionHud)
                        _missionHud.SetCaptureProgress(true, _progress, CaptureStatusText);

                    // Check for capture completion
                    if (_progress >= 1f)
                    {
                        CompleteCapture();
                    }
                }
            }
            else
            {
                // Player left zone - decay progress
                _isCapturing = false;
                if (_progress > 0f)
                {
                    _progress -= Time.deltaTime * 0.4f;
                    if (_progress <= 0.01f)
                    {
                        _progress = 0f;
                        if (_missionHud)
                            _missionHud.SetCaptureProgress(false, 0f, string.Empty);
                    }
                    else if (_missionHud)
                    {
                        _missionHud.SetCaptureProgress(true, _progress, "KAPTÜRE İZİN VERİLMEDİ");
                    }
                }
                else if (_missionHud)
                {
                    _missionHud.SetCaptureProgress(false, 0f, string.Empty);
                }

                // Return to cyan ring when not capturing
                UpdateRingVisualColor(captureColorCyan);
            }
        }

        private int CountAliveGuardsWithinRadius()
        {
            int count = 0;
            EnemySoldierAI[] guards = FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude);
            foreach (var guard in guards)
            {
                if (guard && !guard.IsDefeated)
                {
                    float dist = Vector3.Distance(transform.position, guard.transform.position);
                    if (dist <= guardClearRadius)
                        count++;
                }
            }
            return count;
        }

        private void UpdateRingVisualColor(Color color)
        {
            if (!_captureRing || !_captureRing.sharedMaterial)
                return;

            _captureRing.startColor = color;
            _captureRing.endColor = color;

            // Adjust emission based on progress
            float emissionAlpha = 0.5f + (_progress * 0.5f);
            Color emission = new Color(color.r, color.g, color.b, emissionAlpha);
            _captureRing.sharedMaterial.SetColor("_EmissionColor", emission);
        }

        private void CompleteCapture()
        {
            IsDefeated = true;
            _progress = 1f;

            // Hide capture bar
            if (_missionHud)
                _missionHud.SetCaptureProgress(false, 1f, string.Empty);

            // Show kill confirm
            if (_playerHud)
                _playerHud.ShowKillConfirm("HANGAR ELE GEÇİRİLDİ!");

            // Play SFX
            if (AudioManager.Instance && AudioManager.Instance.MineBeepClip)
                AudioManager.Instance.PlayUi(AudioManager.Instance.MineBeepClip, 0.8f);

            // Change ring to cyan
            UpdateRingVisualColor(captureColorCyan);

            // Invoke target defeated event
            TargetDefeated?.Invoke(this);
        }

        public event System.Action<IMissionTarget> TargetDefeated;
        public event System.Action<IMissionTarget> TargetEscaped;
    }
}
