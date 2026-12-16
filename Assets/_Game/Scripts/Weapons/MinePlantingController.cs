using System;
using System.Collections.Generic;
using FpsGame.Gameplay;
using FpsGame.Weapons;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Player;
using UnityEngine;

namespace MobileTacticalFPS.Weapons
{
    /// <summary>
    /// Handles planting and remotely detonating mines/C4 (Blast_set) when a Mine weapon
    /// is equipped. Supports dual PC (Fire/E to plant, F or RMB to detonate) and Mobile
    /// (Fire button to plant, contextual PATLAT button shown only while planted mines > 0).
    /// </summary>
    [DisallowMultipleComponent]
    public class MinePlantingController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MonoBehaviour inputSourceBehaviour;
        [SerializeField] private WeaponSwitcher weaponSwitcher;
        [SerializeField] private CameraModeController cameraController;
        [SerializeField] private PlayerMotor playerMotor;
        [SerializeField] private HealthComponent playerHealth;
        private WeaponController _weaponController;

        [Header("Prefabs & VFX")]
        [SerializeField] private GameObject plantedMinePrefab;
        [SerializeField] private GameObject explosionVfxPrefab;

        [Header("Planting Rules")]
        [SerializeField, Min(0)] private int startingMines = 3;
        [SerializeField, Min(1f)] private float maxAimDistance = 5.5f;
        [SerializeField, Min(0.5f)] private float maxPlantReachRadius = 3.5f;
        [SerializeField, Range(5f, 75f)] private float maxSlopeAngle = 45f;
        [SerializeField] private LayerMask groundMask = ~0;

        [Header("Explosion")]
        [SerializeField, Min(0.5f)] private float blastRadius = 8.5f;
        [SerializeField, Min(1f)] private float explosionDamage = 135f;
        [SerializeField, Min(0f)] private float blastExplosionForce = 12f;
        [SerializeField, Min(0f)] private float blastUpwardImpulse = 12f;

        private readonly List<GameObject> _plantedMines = new List<GameObject>();
        private IPlayerInputSource _inputSource;
        private CombinedPlayerInputSource _combinedInput;
        private GameObject _previewMarker;
        private Material _previewMaterial;
        private bool _canPlantNow;
        private Vector3 _previewPoint;
        private Vector3 _previewNormal = Vector3.up;
        private bool _prevAimHeld;

        public int StartingMines => startingMines;
        public int RemainingMines { get; private set; }
        public int PlantedMineCount => _plantedMines.Count;
        public bool CanPlantNow => _canPlantNow;

        public bool IsMineEquipped =>
            weaponSwitcher &&
            weaponSwitcher.CurrentWeapon &&
            weaponSwitcher.CurrentWeapon.Data &&
            weaponSwitcher.CurrentWeapon.Data.archetype == WeaponArchetype.Mine;

        public event Action MineStateChanged;

        private void Awake()
        {
            if (!weaponSwitcher) weaponSwitcher = GetComponent<WeaponSwitcher>();
            if (!cameraController) cameraController = GetComponent<CameraModeController>();
            if (!playerMotor) playerMotor = GetComponent<PlayerMotor>();

            RemainingMines = Mathf.Max(0, startingMines);
            ResolveInputSource();
            CreatePreviewMarker();
        }

        private void Start()
        {
            SyncTouchDetonateButton();
            MineStateChanged?.Invoke();
        }

        private bool IsGameplayBlocked()
        {
            if (!_weaponController)
                _weaponController = GetComponent<WeaponController>();
            if (_weaponController && _weaponController.IsExternallyLocked)
                return true;
            if (!playerHealth)
                playerHealth = GetComponent<HealthComponent>();
            return playerHealth && playerHealth.IsDead;
        }

        private void Update()
        {
            if (_inputSource == null)
                ResolveInputSource();

            CleanupNullMines();

            // While mounted on the Bixi emplacement, dead, or after the mission ended, the
            // mine controller must not react to shared Fire / Interact / Aim inputs
            // (E mounts/dismounts the emplacement and must never plant a mine as a side effect).
            if (IsGameplayBlocked())
            {
                _canPlantNow = false;
                if (_previewMarker) _previewMarker.SetActive(false);
                _prevAimHeld = _inputSource != null && _inputSource.AimHeld;
                return;
            }

            bool equipped = IsMineEquipped;
            if (!equipped || RemainingMines <= 0)
            {
                _canPlantNow = false;
                if (_previewMarker) _previewMarker.SetActive(false);
            }
            else
            {
                UpdateSurfacePreview();
            }

            if (_inputSource != null)
            {
                // Interact (E) belongs to emplacement mounting when near one; plant via Fire only
                // unless no emplacement is nearby (TryPlantMine is still reachable via Fire).
                if (equipped && (_inputSource.FirePressed || (_inputSource.InteractPressed && !NearEmplacement())))
                    TryPlantMine();

                // Detonate with F / Detonate button anytime, or RMB press while holding Mine/Detonator.
                bool aimJustPressed = _inputSource.AimHeld && !_prevAimHeld;
                _prevAimHeld = _inputSource.AimHeld;

                if (_inputSource.DetonatePressed || (equipped && aimJustPressed && _plantedMines.Count > 0))
                    DetonateAll();
            }
        }

        private static bool NearEmplacement()
        {
            EmplacementWeapon emp = EmplacementWeapon.ActiveMounted;
            if (emp) return true;
            // Cheap check: only blocks E-planting when an emplacement exists and the prompt is up.
            foreach (EmplacementWeapon candidate in FindObjectsByType<EmplacementWeapon>(FindObjectsInactive.Exclude))
            {
                if (candidate && candidate.IsPlayerInRange)
                    return true;
            }
            return false;
        }

        public void SetStartingMines(int count)
        {
            startingMines = Mathf.Max(0, count);
            RemainingMines = startingMines;
            MineStateChanged?.Invoke();
        }

        /// <summary>
        /// Returns the world position of the planted mine closest to <paramref name="worldPos"/>.
        /// Used by detonation hints and scripted playtests.
        /// </summary>
        public bool TryGetNearestPlantedPosition(Vector3 worldPos, out Vector3 nearest)
        {
            nearest = Vector3.zero;
            float best = float.MaxValue;
            bool found = false;
            for (int i = _plantedMines.Count - 1; i >= 0; i--)
            {
                GameObject mine = _plantedMines[i];
                if (!mine) { _plantedMines.RemoveAt(i); continue; }
                float d = (mine.transform.position - worldPos).sqrMagnitude;
                if (d < best) { best = d; nearest = mine.transform.position; found = true; }
            }
            return found;
        }

        public bool TryPlantMine()
        {
            if (!IsMineEquipped || RemainingMines <= 0)
                return false;

            if (playerMotor && !playerMotor.IsGrounded)
                return false;

            if (!TryFindPlantPoint(out Vector3 point, out Vector3 normal))
                return false;

            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, normal);
            if (forward.sqrMagnitude < 0.001f)
                forward = transform.forward;
            Quaternion rot = Quaternion.LookRotation(forward.normalized, normal);

            GameObject instance;
            if (plantedMinePrefab)
            {
                instance = Instantiate(plantedMinePrefab, point + normal * 0.04f, rot);
                instance.transform.localScale = Vector3.one * 1.4f;
                foreach (Collider col in instance.GetComponentsInChildren<Collider>(true))
                    col.enabled = false;
            }
            else
            {
                instance = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                instance.name = "PlantedMine";
                Destroy(instance.GetComponent<Collider>());
                instance.transform.SetPositionAndRotation(point + normal * 0.05f, rot);
                instance.transform.localScale = new Vector3(0.4f, 0.08f, 0.4f);
            }

            _plantedMines.Add(instance);
            RemainingMines = Mathf.Max(0, RemainingMines - 1);

            if (AudioManager.Instance && AudioManager.Instance.MinePlantClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.MinePlantClip, point, 0.8f, 0.04f, 0.5f);

            SyncTouchDetonateButton();
            MineStateChanged?.Invoke();
            return true;
        }

        public bool DetonateAll()
        {
            CleanupNullMines();
            if (_plantedMines.Count == 0)
                return false;

            List<GameObject> snapshot = new List<GameObject>(_plantedMines);
            _plantedMines.Clear();

            foreach (GameObject mine in snapshot)
            {
                Vector3 centre = mine ? mine.transform.position : transform.position;
                if (mine)
                    Destroy(mine);

                ExplodeAt(centre);
            }

            SyncTouchDetonateButton();
            MineStateChanged?.Invoke();
            return true;
        }

        private void ExplodeAt(Vector3 centre)
        {
            HashSet<IDamageable> damaged = new HashSet<IDamageable>();

            ConvoyVehicle[] vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude);
            foreach (ConvoyVehicle vehicle in vehicles)
            {
                if (!vehicle)
                    continue;

                float dist = vehicle.DistanceToPoint(centre);
                if (dist > blastRadius)
                    continue;

                float falloff = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(1f - dist / blastRadius));
                DamageInfo dmg = new DamageInfo
                {
                    Amount = explosionDamage * falloff,
                    HitPoint = centre,
                    HitNormal = Vector3.up,
                    Direction = (vehicle.transform.position - centre).normalized,
                    Source = gameObject,
                    Type = DamageType.Explosion
                };

                vehicle.TakeDamage(dmg);
                if (!vehicle.IsHitByBlast)
                {
                    vehicle.ApplyBlastImpulse(centre, blastRadius, blastUpwardImpulse, blastExplosionForce);
                }
                damaged.Add(vehicle);
            }

            Collider[] hits = Physics.OverlapSphere(centre, blastRadius, ~0, QueryTriggerInteraction.Ignore);
            HashSet<Rigidbody> pushed = new HashSet<Rigidbody>();
            foreach (Collider col in hits)
            {
                if (!col || col.transform.IsChildOf(transform))
                    continue;

                IDamageable dmgTarget = col.GetComponentInParent<IDamageable>();
                if (dmgTarget != null && damaged.Add(dmgTarget))
                {
                    dmgTarget.TakeDamage(new DamageInfo
                    {
                        Amount = explosionDamage,
                        HitPoint = centre,
                        HitNormal = Vector3.up,
                        Direction = (col.transform.position - centre).normalized,
                        Source = gameObject,
                        Type = DamageType.Explosion
                    });
                }

                Rigidbody rb = col.attachedRigidbody;
                if (rb && !rb.isKinematic && pushed.Add(rb) && !col.GetComponentInParent<ConvoyVehicle>())
                {
                    rb.AddExplosionForce(blastExplosionForce, centre, blastRadius, 1.8f, ForceMode.VelocityChange);
                }
            }

            if (explosionVfxPrefab)
                Instantiate(explosionVfxPrefab, centre + Vector3.up * 0.25f, Quaternion.identity);

            if (AudioManager.Instance && AudioManager.Instance.ExplosionClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.ExplosionClip, centre, 1f, 0.05f, 0.75f);

            if (cameraController)
            {
                float dist = Vector3.Distance(cameraController.transform.position, centre);
                float scale = Mathf.Clamp01(1f - dist / (blastRadius * 6f));
                cameraController.AddExplosionShake(0.45f * Mathf.Max(0.25f, scale), 0.38f);
            }
        }

        private void UpdateSurfacePreview()
        {
            _canPlantNow = TryFindPlantPoint(out _previewPoint, out _previewNormal);
            if (!_previewMarker)
                return;

            if (_canPlantNow)
            {
                _previewMarker.SetActive(true);
                _previewMarker.transform.SetPositionAndRotation(
                    _previewPoint + _previewNormal * 0.02f,
                    Quaternion.FromToRotation(Vector3.up, _previewNormal));
            }
            else
            {
                _previewMarker.SetActive(false);
            }
        }

        private bool TryFindPlantPoint(out Vector3 point, out Vector3 normal)
        {
            point = Vector3.zero;
            normal = Vector3.up;

            Camera cam = cameraController && cameraController.ActiveCamera
                ? cameraController.ActiveCamera
                : Camera.main;
            if (!cam)
                return false;

            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit[] hits = Physics.RaycastAll(ray, maxAimDistance, groundMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(transform))
                    continue;
                if (hit.collider.GetComponentInParent<ConvoyVehicle>())
                    continue;

                float slope = Vector3.Angle(hit.normal, Vector3.up);
                if (slope > maxSlopeAngle)
                    return false;

                Vector3 feet = transform.position;
                float horizDist = Vector2.Distance(new Vector2(hit.point.x, hit.point.z), new Vector2(feet.x, feet.z));
                if (horizDist > maxPlantReachRadius)
                    return false;

                point = hit.point;
                normal = hit.normal;
                return true;
            }

            return false;
        }

        private void CreatePreviewMarker()
        {
            _previewMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _previewMarker.name = "MinePlacementPreview";
            Destroy(_previewMarker.GetComponent<Collider>());
            _previewMarker.transform.localScale = new Vector3(0.55f, 0.015f, 0.55f);

            Renderer r = _previewMarker.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (r && shader)
            {
                _previewMaterial = new Material(shader);
                Color c = new Color(0.2f, 0.95f, 0.35f, 0.55f);
                if (_previewMaterial.HasProperty("_BaseColor")) _previewMaterial.SetColor("_BaseColor", c);
                if (_previewMaterial.HasProperty("_Color")) _previewMaterial.SetColor("_Color", c);
                r.sharedMaterial = _previewMaterial;
            }

            _previewMarker.SetActive(false);
        }

        private void CleanupNullMines()
        {
            bool removed = false;
            for (int i = _plantedMines.Count - 1; i >= 0; i--)
            {
                if (!_plantedMines[i])
                {
                    _plantedMines.RemoveAt(i);
                    removed = true;
                }
            }

            // Destroyed mines must also hide the touch detonate button immediately.
            if (removed)
                SyncTouchDetonateButton();
        }

        public void SyncTouchDetonateButton()
        {
            if (_combinedInput)
                _combinedInput.SetDetonateButtonVisible(_plantedMines.Count > 0);
        }

        private void ResolveInputSource()
        {
            if (inputSourceBehaviour is IPlayerInputSource assigned)
                _inputSource = assigned;
            else
                _inputSource = GetComponent<IPlayerInputSource>();

            _combinedInput = _inputSource as CombinedPlayerInputSource ?? GetComponent<CombinedPlayerInputSource>();
        }

        private void OnDestroy()
        {
            if (_previewMarker) Destroy(_previewMarker);
            if (_previewMaterial) Destroy(_previewMaterial);
        }
    }
}
