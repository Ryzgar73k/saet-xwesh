using MobileTacticalFPS.Player;
using UnityEngine;

namespace FpsGame.Gameplay
{
    /// <summary>Deterministic tower searchlight. The beam visits editor-assigned scan
    /// targets at a fixed traverse speed, dwells at both ends and starts with an optional
    /// phase offset. The visible beam, the ground pool and detection all read the same
    /// spot light forward/range/angle. Alarm arbitration stays in ConvoyEncounterController.</summary>
    [DisallowMultipleComponent]
    public sealed class TowerSearchlight : MonoBehaviour
    {
        [Header("Beam")]
        [SerializeField] private Light spotLight;
        [SerializeField] private Renderer beamRenderer;
        [SerializeField] private Transform towerRoot;

        [Header("Sweep schedule")]
        [Tooltip("World points the beam visits in order. The two outer points are the turning ends.")]
        [SerializeField] private Transform[] scanTargets;
        [SerializeField, Min(0f)] private float traverseSpeed = 4.5f;
        [SerializeField, Min(0f)] private float endDwellSeconds = 2f;
        [SerializeField, Min(0f)] private float startPhaseSeconds = 0f;

        [Header("Legacy single-pan fallback (used only when scanTargets is empty)")]
        [SerializeField] private float baseYaw = 70f;
        [SerializeField, Min(0f)] private float sweepArc = 16f;
        [SerializeField] private float pitch = 11f;

        private Vector3 _currentDirection = Vector3.forward;
        private int _targetIndex;
        private int _stepDirection = 1;
        private float _dwellRemaining;
        private float _motionTime;
        private float _focusRemaining;
        private Vector3 _focusDirection;
        private Color _baseSpotColor = new Color(1f, 0.94f, 0.80f);
        private bool _baseColorCaptured;
        private MaterialPropertyBlock _beamMpb;
        private float _alertLevel;
        private Transform _groundRing;
        private Renderer _groundRingRenderer;
        private Mesh _groundRingMesh;
        private Material _groundRingMat;
        private MaterialPropertyBlock _groundRingMpb;
        private Transform _cachedTowerRoot;
        private Transform _cachedTowerParent;

        public float CurrentAlertLevel => _alertLevel;
        public bool IsDisabled { get; private set; }
        public bool HasGroundPoolRing => _groundRing && _groundRing.gameObject.activeSelf;

        public Light SpotLight => spotLight;
        public Renderer BeamRenderer => beamRenderer;
        public float DetectionRange => spotLight ? spotLight.range : 0f;
        public float DetectionHalfAngle => spotLight ? spotLight.spotAngle * 0.5f : 0f;
        public float TraverseSpeed => traverseSpeed;
        public float EndDwellSeconds => endDwellSeconds;
        public float StartPhaseSeconds => startPhaseSeconds;
        public float MotionTime => _motionTime;
        public Vector3 BeamDirection => _currentDirection;
        public bool IsFocusing => _focusRemaining > 0f;
        public int ScanTargetCount => scanTargets != null ? scanTargets.Length : 0;

        public void Configure(Light light, Transform[] targets, float speed, float dwellSeconds,
            float phaseSeconds, Renderer beam = null)
        {
            spotLight = light;
            beamRenderer = beam;
            scanTargets = targets;
            traverseSpeed = Mathf.Max(0f, speed);
            endDwellSeconds = Mathf.Max(0f, dwellSeconds);
            startPhaseSeconds = Mathf.Max(0f, phaseSeconds);
            ResetSchedule();
        }

        /// <summary>Legacy pan helper. New scenes should use Configure with explicit scan targets.</summary>
        public void Configure(Light light, float yaw, float arc, float speed, float downPitch)
        {
            spotLight = light;
            scanTargets = null;
            baseYaw = yaw;
            sweepArc = Mathf.Max(0f, arc);
            traverseSpeed = Mathf.Max(0f, speed);
            pitch = downPitch;
            endDwellSeconds = 0f;
            startPhaseSeconds = 0f;
            _motionTime = 0f;
            ApplyLegacyRotation();
        }

        private void Awake()
        {
            CaptureBaseColor();
        }

        private void CaptureBaseColor()
        {
            if (!_baseColorCaptured && spotLight)
            {
                _baseSpotColor = spotLight.color;
                _baseColorCaptured = true;
            }
        }

        /// <summary>Tints the searchlight and its haze cone from warm dawn white to amber warning or red alarm.</summary>
        public void SetAlertLevel(float detection01, bool alarmed)
        {
            CaptureBaseColor();
            _alertLevel = Mathf.Clamp01(alarmed ? 1f : detection01);
            Color warnColor = new Color(1f, 0.62f, 0.22f);
            Color alarmColor = new Color(1f, 0.22f, 0.16f);
            Color target = alarmed ? alarmColor : Color.Lerp(_baseSpotColor, warnColor, _alertLevel);
            if (spotLight)
                spotLight.color = target;
            if (beamRenderer)
            {
                if (_beamMpb == null) _beamMpb = new MaterialPropertyBlock();
                beamRenderer.GetPropertyBlock(_beamMpb);
                float alpha = alarmed ? 0.50f : Mathf.Lerp(0.40f, 0.46f, _alertLevel);
                _beamMpb.SetColor("_Color", new Color(target.r, target.g, target.b, alpha));
                beamRenderer.SetPropertyBlock(_beamMpb);
            }
            if (_groundRingRenderer)
            {
                if (_groundRingMpb == null) _groundRingMpb = new MaterialPropertyBlock();
                _groundRingRenderer.GetPropertyBlock(_groundRingMpb);
                float ringAlpha = alarmed ? 0.72f : Mathf.Lerp(0.42f, 0.62f, _alertLevel);
                Color ringCol = new Color(target.r, target.g, target.b, ringAlpha);
                _groundRingMpb.SetColor("_BaseColor", ringCol);
                _groundRingMpb.SetColor("_Color", ringCol);
                _groundRingRenderer.SetPropertyBlock(_groundRingMpb);
            }
        }

        public void DisableLight()
        {
            IsDisabled = true;
            _focusRemaining = 0f;
            if (spotLight) spotLight.enabled = false;
            if (beamRenderer) beamRenderer.enabled = false;
            if (_groundRing) _groundRing.gameObject.SetActive(false);
        }

        public void RefreshGroundPoolRing() => UpdateGroundPoolRing();

        private void OnDestroy()
        {
            if (_groundRing)
            {
                if (Application.isPlaying) Destroy(_groundRing.gameObject);
                else DestroyImmediate(_groundRing.gameObject);
            }
            if (_groundRingMesh)
            {
                if (Application.isPlaying) Destroy(_groundRingMesh);
                else DestroyImmediate(_groundRingMesh);
                _groundRingMesh = null;
            }
            if (_groundRingMat)
            {
                if (Application.isPlaying) Destroy(_groundRingMat);
                else DestroyImmediate(_groundRingMat);
            }
        }

        private void EnsureGroundPoolRing()
        {
            if (_groundRing || !spotLight) return;
            GameObject go = new GameObject(name + "_GroundPoolRing", typeof(MeshFilter), typeof(MeshRenderer));
            go.hideFlags = HideFlags.DontSave;
            _groundRingMesh = BuildGroundRingMesh();
            go.GetComponent<MeshFilter>().sharedMesh = _groundRingMesh;
            _groundRingRenderer = go.GetComponent<MeshRenderer>();
            _groundRingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _groundRingRenderer.receiveShadows = false;
            _groundRingRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _groundRingRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (sh)
            {
                _groundRingMat = new Material(sh) { name = "Proc_SearchlightGroundRing", hideFlags = HideFlags.DontSave };
                if (_groundRingMat.HasProperty("_Surface"))
                {
                    _groundRingMat.SetFloat("_Surface", 1f);
                    _groundRingMat.SetFloat("_Blend", 0f);
                    _groundRingMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    _groundRingMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    _groundRingMat.SetFloat("_ZWrite", 0f);
                    _groundRingMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _groundRingMat.SetOverrideTag("RenderType", "Transparent");
                    _groundRingMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 5;
                }
                if (_groundRingMat.HasProperty("_Cull")) _groundRingMat.SetFloat("_Cull", 0f);
                Color init = new Color(1f, 0.88f, 0.56f, 0.42f);
                if (_groundRingMat.HasProperty("_BaseColor")) _groundRingMat.SetColor("_BaseColor", init);
                if (_groundRingMat.HasProperty("_Color")) _groundRingMat.SetColor("_Color", init);
                _groundRingRenderer.sharedMaterial = _groundRingMat;
            }
            _groundRing = go.transform;
            go.SetActive(false);
        }

        private static Mesh BuildGroundRingMesh()
        {
            const int segs = 28;
            const float innerR = 0.78f;
            const float outerR = 1.0f;
            Vector3[] verts = new Vector3[(segs + 1) * 2];
            int[] tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                if (i < segs)
                {
                    int k = i * 6;
                    int v0 = i * 2;
                    tris[k] = v0; tris[k + 1] = v0 + 2; tris[k + 2] = v0 + 1;
                    tris[k + 3] = v0 + 1; tris[k + 4] = v0 + 2; tris[k + 5] = v0 + 3;
                }
            }
            Mesh m = new Mesh { name = "Proc_SearchlightGroundRing" };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private Transform ResolveTowerRoot()
        {
            if (towerRoot) return towerRoot;
            Transform parent = transform.parent;
            if (!parent) return transform;
            if (_cachedTowerRoot && _cachedTowerParent == parent)
                return _cachedTowerRoot;
            _cachedTowerParent = parent;
            string pn = parent.name;
            bool looksLikeContainer =
                string.Equals(pn, "Towers", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pn, "Level", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pn, "Environment", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pn, "World", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pn, "Props", System.StringComparison.OrdinalIgnoreCase);
            if (looksLikeContainer ||
                parent.GetComponentsInChildren<TowerSearchlight>(true).Length > 1 ||
                parent.GetComponentsInChildren<MobileTacticalFPS.Gameplay.WatchtowerSentry>(true).Length > 1)
            {
                _cachedTowerRoot = transform;
            }
            else
            {
                _cachedTowerRoot = parent;
            }
            return _cachedTowerRoot;
        }

        private void UpdateGroundPoolRing()
        {
            if (IsDisabled || !spotLight || !spotLight.enabled)
            {
                if (_groundRing) _groundRing.gameObject.SetActive(false);
                return;
            }
            EnsureGroundPoolRing();
            if (!_groundRing) return;

            Transform lt = spotLight.transform;
            Transform ignoredRoot = ResolveTowerRoot();
            RaycastHit[] hits = Physics.RaycastAll(lt.position, lt.forward, spotLight.range, ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            float bestDist = float.PositiveInfinity;
            RaycastHit bestHit = default;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (!col || hits[i].distance >= bestDist) continue;
                if (ignoredRoot && col.transform.IsChildOf(ignoredRoot)) continue;
                if (col.GetComponentInParent<PlayerMotor>() != null) continue;
                if (col.GetComponentInParent<ConvoyVehicle>() != null) continue;
                if (col.GetComponentInParent<MobileTacticalFPS.Gameplay.EnemySoldierAI>() != null) continue;
                bestDist = hits[i].distance;
                bestHit = hits[i];
                found = true;
            }
            if (!found)
            {
                _groundRing.gameObject.SetActive(false);
                return;
            }
            float radius = Mathf.Clamp(Mathf.Tan(spotLight.spotAngle * 0.5f * Mathf.Deg2Rad) * bestDist, 1.5f, 18f);
            _groundRing.position = bestHit.point + bestHit.normal * 0.08f;
            _groundRing.rotation = Quaternion.FromToRotation(Vector3.up, bestHit.normal);
            _groundRing.localScale = new Vector3(radius, 1f, radius);
            if (!_groundRing.gameObject.activeSelf)
                _groundRing.gameObject.SetActive(true);
        }

        private void OnEnable()
        {
            IsDisabled = false;
            ResetSchedule();
        }

        private void ResetSchedule()
        {
            _focusRemaining = 0f;
            _dwellRemaining = 0f;
            _motionTime = 0f;
            SetAlertLevel(0f, false);

            if (HasScanTargets())
            {
                _currentDirection = DirectionToTarget(0);
                _targetIndex = scanTargets.Length > 1 ? 1 : 0;
                _stepDirection = 1;
                if (startPhaseSeconds > 0f)
                {
                    Advance(startPhaseSeconds, allowFocus: false);
                    _motionTime = startPhaseSeconds;
                }
                ApplyRotation();
                return;
            }

            _stepDirection = 1;
            ApplyLegacyRotation();
        }

        private bool HasScanTargets()
        {
            if (scanTargets == null || scanTargets.Length == 0) return false;
            foreach (Transform target in scanTargets)
                if (target) return true;
            return false;
        }

        private Vector3 DirectionToTarget(int index)
        {
            if (scanTargets == null || index < 0 || index >= scanTargets.Length || !scanTargets[index])
                return _currentDirection.sqrMagnitude > 0.001f ? _currentDirection : transform.forward;
            Vector3 delta = scanTargets[index].position - transform.position;
            return delta.sqrMagnitude > 0.0001f ? delta.normalized : transform.forward;
        }

        private int NextValidTarget(int from, int direction, out int nextDirection)
        {
            nextDirection = direction;
            if (scanTargets == null || scanTargets.Length <= 1) return from;
            for (int i = 0; i < scanTargets.Length; i++)
            {
                int candidate = from + nextDirection;
                if (candidate < 0 || candidate >= scanTargets.Length)
                {
                    nextDirection = -nextDirection;
                    candidate = from + nextDirection;
                }
                if (candidate >= 0 && candidate < scanTargets.Length && scanTargets[candidate])
                    return candidate;
                from = candidate;
            }
            if (from < 0 || from >= scanTargets.Length || !scanTargets[from])
            {
                for (int i = 0; i < scanTargets.Length; i++)
                    if (scanTargets[i]) return i;
                return 0;
            }
            return from;
        }

        private bool IsEndpoint(int index)
        {
            if (!HasScanTargets()) return false;
            int first = -1, last = -1;
            for (int i = 0; i < scanTargets.Length; i++)
            {
                if (!scanTargets[i]) continue;
                if (first < 0) first = i;
                last = i;
            }
            return index <= first || index >= last;
        }

        private void Update()
        {
            if (IsDisabled) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;
            _motionTime += dt;
            Advance(dt, allowFocus: true);
            ApplyRotation();
            UpdateGroundPoolRing();
        }

        private void Advance(float dt, bool allowFocus)
        {
            if (allowFocus && _focusRemaining > 0f)
            {
                float used = Mathf.Min(_focusRemaining, dt);
                _focusRemaining -= used;
                dt -= used;
                _currentDirection = Vector3.RotateTowards(_currentDirection, _focusDirection,
                    160f * Mathf.Deg2Rad * used, 1f).normalized;
                if (dt <= 1e-6f) return;
            }

            if (!HasScanTargets())
            {
                AdvanceLegacy(dt);
                return;
            }

            float left = dt;
            int guard = 0;
            while (left > 1e-6f && guard++ < 64)
            {
                if (_dwellRemaining > 1e-5f)
                {
                    float used = Mathf.Min(_dwellRemaining, left);
                    _dwellRemaining -= used;
                    left -= used;
                    continue;
                }

                int target = _targetIndex;
                if (target < 0 || target >= scanTargets.Length || !scanTargets[target])
                {
                    target = NextValidTarget(target, _stepDirection, out int nextDirection);
                    _stepDirection = nextDirection;
                    _targetIndex = target;
                }

                Vector3 wanted = DirectionToTarget(target);
                float angleDeg = Vector3.Angle(_currentDirection, wanted);
                float maxDeg = traverseSpeed * left;

                if (angleDeg <= maxDeg + 1e-4f)
                {
                    _currentDirection = wanted;
                    left -= traverseSpeed > 1e-5f ? angleDeg / traverseSpeed : left;
                    int arrived = _targetIndex;
                    if (IsEndpoint(arrived))
                    {
                        _dwellRemaining = endDwellSeconds;
                        if (arrived == FirstEndpointIndex()) _stepDirection = 1;
                        else if (arrived == LastEndpointIndex()) _stepDirection = -1;
                    }
                    int next = NextValidTarget(arrived, _stepDirection, out int directionAfter);
                    _stepDirection = directionAfter;
                    if (next == arrived) break;
                    _targetIndex = next;
                }
                else
                {
                    // maxMagnitudeDelta must stay non-zero: Unity's RotateTowards leaves the
                    // vector unchanged when both deltas are zero, which would stall the pan.
                    _currentDirection = Vector3.RotateTowards(_currentDirection, wanted,
                        maxDeg * Mathf.Deg2Rad, 1f).normalized;
                    left = 0f;
                }
            }
        }

        private int FirstEndpointIndex()
        {
            for (int i = 0; i < scanTargets.Length; i++) if (scanTargets[i]) return i;
            return 0;
        }

        private int LastEndpointIndex()
        {
            for (int i = scanTargets.Length - 1; i >= 0; i--) if (scanTargets[i]) return i;
            return scanTargets.Length - 1;
        }

        private void AdvanceLegacy(float dt)
        {
            if (traverseSpeed <= 0f) return;
            float yaw = baseYaw + Mathf.Sin(_motionTime * traverseSpeed * Mathf.Deg2Rad) * sweepArc * 0.5f;
            _currentDirection = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
        }

        private void ApplyRotation()
        {
            if (_currentDirection.sqrMagnitude < 0.0001f) _currentDirection = transform.forward;
            transform.rotation = Quaternion.LookRotation(_currentDirection.normalized, Vector3.up);
        }

        private void ApplyLegacyRotation()
        {
            float yaw = baseYaw + Mathf.Sin(_motionTime * traverseSpeed * Mathf.Deg2Rad) * sweepArc * 0.5f;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        /// <summary>After the alarm, turn toward the last seen point and hold it for a
        /// short while. The beam resumes its fixed schedule afterwards.</summary>
        public void FocusOnLastSeen(Vector3 worldPoint, float seconds)
        {
            Vector3 delta = worldPoint + Vector3.up * 0.9f - transform.position;
            if (delta.sqrMagnitude < 0.01f) return;
            _focusDirection = delta.normalized;
            _focusRemaining = Mathf.Max(0.1f, seconds);
        }

        /// <summary>True when any body sample of the player (feet, center, head, shoulders)
        /// is inside the lit cone with a clear line of sight from the light.</summary>
        public bool TryDetect(PlayerMotor player, out float distance)
        {
            distance = 0f;
            if (IsDisabled || !player || !spotLight || !spotLight.enabled || !spotLight.gameObject.activeInHierarchy)
                return false;

            Transform root = player.transform;
            CharacterController controller = player.GetComponent<CharacterController>();
            float scale = controller && controller.height > 0.1f
                ? Mathf.Clamp(controller.height / 1.8f, 0.5f, 1.2f)
                : 1f;
            Vector3 right = root.right;
            Vector3 p = root.position;

            if (TryDetectPoint(p + Vector3.up * (0.12f * scale), out distance)) return true;
            if (TryDetectPoint(p + Vector3.up * (0.9f * scale), out distance)) return true;
            if (TryDetectPoint(p + Vector3.up * (1.68f * scale), out distance)) return true;
            if (TryDetectPoint(p + Vector3.up * (1.35f * scale) - right * 0.27f, out distance)) return true;
            if (TryDetectPoint(p + Vector3.up * (1.35f * scale) + right * 0.27f, out distance)) return true;
            return false;
        }

        /// <summary>True when the point is inside the lit cone with clear line of sight.</summary>
        public bool TryDetect(Vector3 targetPoint, out float distance)
        {
            distance = 0f;
            if (IsDisabled || !spotLight || !spotLight.enabled || !spotLight.gameObject.activeInHierarchy)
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

            RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider first = null;
            Transform ignoredRoot = ResolveTowerRoot();
            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.distance >= nearest) continue;
                if (ignoredRoot && hit.collider.transform.IsChildOf(ignoredRoot)) continue;
                nearest = hit.distance;
                first = hit.collider;
            }
            return first && first.GetComponentInParent<PlayerMotor>() != null;
        }

        /// <summary>Internal sample check that ignores the detection throttle.</summary>
        private bool TryDetectPoint(Vector3 targetPoint, out float distance)
        {
            distance = 0f;
            Transform lightTransform = spotLight.transform;
            Vector3 origin = lightTransform.position;
            Vector3 ray = targetPoint - origin;
            distance = ray.magnitude;
            if (distance < 0.01f || distance > spotLight.range) return false;
            Vector3 direction = ray / distance;
            if (Vector3.Angle(lightTransform.forward, direction) > spotLight.spotAngle * 0.5f) return false;

            RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider first = null;
            Transform ignoredRoot = ResolveTowerRoot();
            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.distance >= nearest) continue;
                if (ignoredRoot && hit.collider.transform.IsChildOf(ignoredRoot)) continue;
                nearest = hit.distance;
                first = hit.collider;
            }
            return first && first.GetComponentInParent<PlayerMotor>() != null;
        }
    }
}
