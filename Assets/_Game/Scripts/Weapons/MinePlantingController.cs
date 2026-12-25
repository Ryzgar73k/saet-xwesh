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
        [SerializeField, Min(5f)] private float remoteSelectionRange = 100f;
        [SerializeField, Range(0.03f, 0.3f)] private float remoteSelectionScreenRadius = 0.12f;
        [SerializeField, Min(1f)] private float explosionDamage = 135f;
        [SerializeField, Min(0f)] private float blastExplosionForce = 12f;
        [SerializeField, Min(0f)] private float blastUpwardImpulse = 12f;

        private readonly List<GameObject> _plantedMines = new List<GameObject>();
        private IPlayerInputSource _inputSource;
        private CombinedPlayerInputSource _combinedInput;
        private GameObject _previewMarker;

        // Procedural tactical placement preview (ring + ghost mine)
        private Transform _previewOuterRing;
        private Transform _previewBracketRoot;
        private Transform _previewPulseRing;
        private Transform _previewGhostRoot;
        private Material _previewRingMaterial;
        private Material _previewPulseMaterial;
        private Material _previewGhostMaterial;
        private Mesh _previewOuterMesh;
        private Mesh _previewPulseMesh;
        private Mesh _previewBracketMesh;
        private float _previewSpin;
        private float _previewPulsePhase;
        private bool _previewValid;

        private static readonly Color PreviewValidColor = new Color(0.16f, 0.95f, 0.78f, 1f);
        private static readonly Color PreviewInvalidColor = new Color(1f, 0.26f, 0.22f, 1f);

        // Placement metrics shared by TryPlantMine and the placement preview so the ghost
        // sits exactly where (and at the same scale as) the real planted mine.
        private const float PlacedMinePrefabScale = 1.4f;
        private const float PlacedMinePrefabSurfaceOffset = 0.04f;
        private const float PreviewMarkerSurfaceOffset = 0.02f;
        private static readonly Vector3 PreviewGhostProceduralRestPos = new Vector3(0f, 0.035f, 0f);
        private static readonly Vector3 PreviewGhostPrefabRestPos =
            new Vector3(0f, PlacedMinePrefabSurfaceOffset - PreviewMarkerSurfaceOffset, 0f);
        private Vector3 _previewGhostRestPos = PreviewGhostProceduralRestPos;

        private bool _canPlantNow;
        private bool _hasPlacementArea;
        private Vector3 _placementCenter;
        private Vector3 _placementHalfExtents;
        private Transform[] _placementSites;
        private float _placementSiteRadius;
        private bool _selectiveDetonation;
        private bool _snapToSites;
        private bool _sitesInOrder;
        private bool _detonateAllAtOnce;
        private GameObject _selectedMine;
        private Vector3 _previewPoint;
        private Vector3 _previewNormal = Vector3.up;
        private bool _prevAimHeld;
        private WeaponItem _heldVisualOwner;
        private GameObject _heldMineMesh;
        private GameObject _heldRemoteMesh;

        public int StartingMines => startingMines;
        public int RemainingMines { get; private set; }
        public int PlantedMineCount => _plantedMines.Count;
        public GameObject SelectedMine => _selectedMine;
        public bool DetonationEnabled { get; private set; } = true;
        public bool PlantingEnabled { get; private set; } = true;

        public void SetPlantingEnabled(bool enabled)
        {
            PlantingEnabled = enabled;
            if (!enabled)
            {
                _canPlantNow = false;
                if (_previewMarker) _previewMarker.SetActive(false);
            }
        }

        public void SetDetonationEnabled(bool enabled)
        {
            if (DetonationEnabled == enabled) return;
            DetonationEnabled = enabled;
            if (!enabled) _selectedMine = null;
            SyncTouchDetonateButton();
            MineStateChanged?.Invoke();
        }

        public void SetPlacementArea(Vector3 center, Vector3 halfExtents)
        {
            _placementCenter = center;
            _placementHalfExtents = halfExtents;
            _hasPlacementArea = halfExtents.x > 0f && halfExtents.z > 0f;
        }

        public void SetPlacementSites(Transform[] sites, float radius,
            bool snapToSites = false, bool sitesInOrder = false, bool detonateAllAtOnce = false)
        {
            _placementSites = sites;
            _placementSiteRadius = Mathf.Max(0.5f, radius);
            _snapToSites = snapToSites;
            _sitesInOrder = sitesInOrder;
            _detonateAllAtOnce = detonateAllAtOnce;
            _selectiveDetonation = sites != null && sites.Length > 0 && !detonateAllAtOnce;
        }

        public int CountFilledSites(Transform[] sites, float radius)
        {
            if (sites == null) return 0;
            int filled = 0;
            foreach (Transform site in sites)
                if (site && SiteHasMine(site.position, radius)) filled++;
            return filled;
        }

        private bool SiteHasMine(Vector3 position, float radius)
        {
            foreach (GameObject mine in _plantedMines)
                if (mine && Vector2.Distance(new Vector2(mine.transform.position.x, mine.transform.position.z),
                    new Vector2(position.x, position.z)) <= radius)
                    return true;
            return false;
        }

        public bool IsSiteFilled(Transform site, float radius) =>
            site && SiteHasMine(site.position, radius);

        public int CountPlantedMinesInArea(Vector3 center, Vector3 halfExtents)
        {
            int count = 0;
            for (int i = _plantedMines.Count - 1; i >= 0; i--)
            {
                GameObject mine = _plantedMines[i];
                if (!mine) continue;
                Vector3 delta = mine.transform.position - center;
                if (Mathf.Abs(delta.x) <= halfExtents.x &&
                    Mathf.Abs(delta.y) <= Mathf.Max(halfExtents.y, 2f) &&
                    Mathf.Abs(delta.z) <= halfExtents.z)
                    count++;
            }
            return count;
        }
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
            if (Time.timeScale <= 0f)
                return;

            if (_inputSource == null)
                ResolveInputSource();

            CleanupNullMines();
            UpdateHeldVisual();

            // While mounted on the Bixi emplacement, dead, or after the mission ended, the
            // mine controller must not react to shared Fire / Interact / Aim inputs
            // (E mounts/dismounts the emplacement and must never plant a mine as a side effect).
            if (IsGameplayBlocked())
            {
                _selectedMine = null;
                _canPlantNow = false;
                if (_previewMarker) _previewMarker.SetActive(false);
                _prevAimHeld = _inputSource != null && _inputSource.AimHeld;
                return;
            }

            bool equipped = IsMineEquipped;
            _selectedMine = DetonationEnabled && _selectiveDetonation
                ? FindLookedAtMine() : null;
            if (!equipped || RemainingMines <= 0 || !PlantingEnabled)
            {
                _canPlantNow = false;
                if (_previewMarker) _previewMarker.SetActive(false);
            }
            else
            {
                UpdateSurfacePreview();
                if (_previewMarker && _previewMarker.activeSelf)
                    AnimatePreviewMarker(Time.deltaTime);
            }

            if (_inputSource != null)
            {
                bool switching = weaponSwitcher && weaponSwitcher.IsSwitching;
                // Interact (E) belongs to emplacement mounting when near one; plant via Fire only
                // unless no emplacement is nearby (TryPlantMine is still reachable via Fire).
                if (equipped && !switching && RemainingMines > 0 &&
                    (_inputSource.FirePressed || (_inputSource.InteractPressed && !NearEmplacement())))
                    TryPlantMine();

                // Detonate with F / Detonate button anytime, or LMB/RMB while holding the remote detonator.
                bool aimJustPressed = _inputSource.AimHeld && !_prevAimHeld;
                _prevAimHeld = _inputSource.AimHeld;
                bool remoteTrigger = equipped && !switching && _plantedMines.Count > 0 &&
                    ((!_detonateAllAtOnce && aimJustPressed) ||
                     (_detonateAllAtOnce && RemainingMines == 0 && DetonationEnabled &&
                      (_inputSource.FirePressed || aimJustPressed)));

                if (_inputSource.DetonatePressed || remoteTrigger)
                {
                    if (_selectiveDetonation) DetonateSelectedMine();
                    else DetonateAll();
                }
            }

            UpdateHeldVisual();
        }

        private void UpdateHeldVisual()
        {
            // The fixed, all-at-once ambush uses the mine while preparing and the
            // remote after the last site is filled. Other mine missions keep their
            // existing visual and interaction behavior.
            if (!_snapToSites || !_detonateAllAtOnce || !weaponSwitcher || !IsMineEquipped)
                return;

            WeaponItem item = weaponSwitcher.CurrentWeapon;
            if (_heldVisualOwner != item || !_heldMineMesh || !_heldRemoteMesh)
            {
                _heldVisualOwner = item;
                _heldMineMesh = null;
                _heldRemoteMesh = null;
                foreach (Transform child in item.GetComponentsInChildren<Transform>(true))
                {
                    if (string.Equals(child.name, "c4", StringComparison.OrdinalIgnoreCase))
                        _heldMineMesh = child.gameObject;
                    else if (string.Equals(child.name, "remote", StringComparison.OrdinalIgnoreCase))
                        _heldRemoteMesh = child.gameObject;
                }
            }

            bool showRemote = RemainingMines == 0;
            if (_heldMineMesh && _heldMineMesh.activeSelf == showRemote)
                _heldMineMesh.SetActive(!showRemote);
            if (_heldRemoteMesh && _heldRemoteMesh.activeSelf != showRemote)
                _heldRemoteMesh.SetActive(showRemote);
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

        public void ConfigureExplosion(float radius, float damage)
        {
            blastRadius = Mathf.Max(0.5f, radius);
            explosionDamage = Mathf.Max(1f, damage);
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
            if (!PlantingEnabled || !IsMineEquipped || RemainingMines <= 0)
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
                instance = Instantiate(plantedMinePrefab, point + normal * PlacedMinePrefabSurfaceOffset, rot);
                instance.transform.localScale = Vector3.one * PlacedMinePrefabScale;
                // Placed mines must only show the mine body: strip the glued detonator/remote
                // accessory the same way the placement ghost does.
                PruneNonMineAccessoryObjects(instance);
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
            AttachArmedBeacon(instance);
            RemainingMines = Mathf.Max(0, RemainingMines - 1);
            cameraController?.TriggerLandingDip(0.28f);
            MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnImpact(point, normal, MobileTacticalFPS.VFX.ImpactSurface.Concrete);

            if (AudioManager.Instance && AudioManager.Instance.MinePlantClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.MinePlantClip, point, 0.8f, 0.04f, 0.5f);
            if (AudioManager.Instance && AudioManager.Instance.MineBeepClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.MineBeepClip, point, 0.35f, 0.02f, 0.4f);

            SyncTouchDetonateButton();
            MineStateChanged?.Invoke();
            return true;
        }

        private static Mesh s_beaconSphereMesh;

        private static void AttachArmedBeacon(GameObject mine)
        {
            if (!mine || mine.transform.Find("ArmedBeacon")) return;
            if (!s_beaconSphereMesh)
            {
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                s_beaconSphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(tmp);
            }
            GameObject beacon = new GameObject("ArmedBeacon", typeof(MeshFilter), typeof(MeshRenderer));
            beacon.transform.SetParent(mine.transform, false);
            beacon.transform.localPosition = Vector3.up * 0.14f;
            beacon.transform.localScale = Vector3.one * 0.065f;
            beacon.GetComponent<MeshFilter>().sharedMesh = s_beaconSphereMesh;
            MeshRenderer mr = beacon.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            beacon.AddComponent<PlantedMineBeaconPulse>();
        }

        private sealed class PlantedMineBeaconPulse : MonoBehaviour
        {
            private MeshRenderer _renderer;
            private Material _material;
            private float _phase;
            private static readonly Color BrightRed = new Color(2.6f, 0.18f, 0.12f, 1f);
            private static readonly Color DimRed = new Color(0.35f, 0.04f, 0.04f, 1f);

            private void Awake()
            {
                _renderer = GetComponent<MeshRenderer>();
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (shader)
                {
                    _material = new Material(shader) { name = "Proc_MineBeacon" };
                    _renderer.sharedMaterial = _material;
                }
                _phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            }

            private void Update()
            {
                if (!_material) return;
                float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin((Time.time * 1.8f * Mathf.PI * 2f) + _phase), 3f);
                Color col = Color.Lerp(DimRed, BrightRed, pulse);
                if (_material.HasProperty("_BaseColor")) _material.SetColor("_BaseColor", col);
                else if (_material.HasProperty("_Color")) _material.color = col;
            }

            private void OnDestroy()
            {
                if (_material) Destroy(_material);
            }
        }

        public bool DetonateAll()
        {
            if (!DetonationEnabled)
                return false;
            CleanupNullMines();
            if (_plantedMines.Count == 0)
                return false;

            List<GameObject> snapshot = new List<GameObject>(_plantedMines);
            _plantedMines.Clear();

            Vector3 avgCentre = Vector3.zero;
            int count = 0;
            foreach (GameObject mine in snapshot)
            {
                if (!mine)
                    continue;

                Vector3 centre = mine.transform.position;
                Destroy(mine);

                ExplodeAt(centre, false);
                avgCentre += centre;
                count++;
            }
            if (count > 0)
            {
                avgCentre /= count;
                ProceduralCombatAudio.PlayDetonatorClick();
                if (AudioManager.Instance && AudioManager.Instance.MineBeepClip)
                    AudioManager.Instance.PlayAt(AudioManager.Instance.MineBeepClip, transform.position, 0.45f, 0.02f, 0.1f);
                if (AudioManager.Instance && AudioManager.Instance.ExplosionClip)
                    AudioManager.Instance.PlayAt(AudioManager.Instance.ExplosionClip, avgCentre, 1f, 0.04f, 0.65f);
                MobileTacticalFPS.Gameplay.EnemySoldierAI.NotifyGunshotSound(avgCentre);
                if (cameraController)
                {
                    float dist = Vector3.Distance(cameraController.transform.position, avgCentre);
                    cameraController.AddTrauma(Mathf.Lerp(0.95f, 0.35f, Mathf.Clamp01(dist / 65f)));
                    cameraController.TriggerHitStop(0.055f, 0.22f);
                }
            }

            SyncTouchDetonateButton();
            MineStateChanged?.Invoke();
            return true;
        }

        public bool DetonateSelectedMine()
        {
            if (!DetonationEnabled) return false;
            CleanupNullMines();
            GameObject selected = FindLookedAtMine();
            if (!selected) return false;
            Vector3 centre = selected.transform.position;
            _plantedMines.Remove(selected);
            _selectedMine = null;
            Destroy(selected);
            ExplodeAt(centre);
            SyncTouchDetonateButton();
            MineStateChanged?.Invoke();
            return true;
        }

        private GameObject FindLookedAtMine()
        {
            Camera cam = cameraController && cameraController.ActiveCamera
                ? cameraController.ActiveCamera : Camera.main;
            if (!cam || _plantedMines.Count == 0) return null;
            Vector2 centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float radiusPixels = Mathf.Max(12f, Screen.height * remoteSelectionScreenRadius);
            float best = radiusPixels * radiusPixels;
            GameObject selected = null;
            foreach (GameObject mine in _plantedMines)
            {
                if (!mine) continue;
                Vector3 aimPoint = mine.transform.position + Vector3.up * 0.18f;
                Vector3 screen = cam.WorldToScreenPoint(aimPoint);
                if (screen.z <= 0f || screen.z > remoteSelectionRange) continue;
                Vector2 delta = new Vector2(screen.x, screen.y) - centre;
                float score = delta.sqrMagnitude;
                if (score > best) continue;
                Vector3 ray = aimPoint - cam.transform.position;
                float distance = ray.magnitude;
                if (distance < 0.01f) continue;
                bool blocked = false;
                int losMask = ~Physics.IgnoreRaycastLayer;
                foreach (RaycastHit hit in Physics.RaycastAll(cam.transform.position,
                    ray / distance, Mathf.Max(0f, distance - 0.45f), losMask,
                    QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider && !hit.collider.transform.IsChildOf(transform) &&
                        !hit.collider.transform.IsChildOf(mine.transform))
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked) continue;
                best = score;
                selected = mine;
            }
            return selected;
        }

        private void ExplodeAt(Vector3 centre, bool playAudio = true)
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
                    Vector3 targetPos = col.bounds.center;
                    float dist = Vector3.Distance(centre, targetPos);
                    float falloff = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(1f - dist / blastRadius));
                    dmgTarget.TakeDamage(new DamageInfo
                    {
                        Amount = explosionDamage * falloff,
                        HitPoint = centre,
                        HitNormal = Vector3.up,
                        Direction = (targetPos - centre).normalized,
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
            MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnBlastScorch(centre, 3.6f);
            MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnBlastShockwave(centre, Mathf.Max(9f, blastRadius * 1.15f));

            if (playAudio && AudioManager.Instance && AudioManager.Instance.ExplosionClip)
            {
                AudioManager.Instance.PlayAt(AudioManager.Instance.ExplosionClip, centre, 1f, 0.05f, 0.75f);
                MobileTacticalFPS.Gameplay.EnemySoldierAI.NotifyGunshotSound(centre);
            }

            if (cameraController)
            {
                float dist = Vector3.Distance(cameraController.transform.position, centre);
                float scale = Mathf.Clamp01(1f - dist / (blastRadius * 6f));
                cameraController.AddExplosionShake(0.45f * Mathf.Max(0.25f, scale), 0.38f);
            }
        }

        private void UpdateSurfacePreview()
        {
            bool surfaceValid = EvaluatePlantSurface(out _previewPoint, out _previewNormal, out bool hasSurface);
            bool grounded = !playerMotor || playerMotor.IsGrounded;
            _previewValid = surfaceValid && grounded;
            _canPlantNow = _previewValid;

            if (!_previewMarker)
                return;

            if (hasSurface)
            {
                _previewMarker.SetActive(true);
                _previewMarker.transform.SetPositionAndRotation(
                    _previewPoint + _previewNormal * PreviewMarkerSurfaceOffset,
                    Quaternion.FromToRotation(Vector3.up, _previewNormal));
                ApplyPreviewColors(_previewValid ? 0.7f : 0.5f);
            }
            else
            {
                _previewMarker.SetActive(false);
            }
        }

        private bool TryFindPlantPoint(out Vector3 point, out Vector3 normal)
        {
            return EvaluatePlantSurface(out point, out normal, out _);
        }

        /// <summary>
        /// Raycasts from the camera for a plantable ground surface. Returns true only when the
        /// surface satisfies slope and reach rules, but still reports the first valid ground hit
        /// via <paramref name="hasSurface"/> + <paramref name="point"/>/<paramref name="normal"/> so the
        /// placement preview can turn red on invalid terrain instead of vanishing.
        /// </summary>
        private bool EvaluatePlantSurface(out Vector3 point, out Vector3 normal, out bool hasSurface)
        {
            point = Vector3.zero;
            normal = Vector3.up;
            hasSurface = false;

            if (_snapToSites && _placementSites != null && _placementSites.Length > 0)
            {
                Transform chosen = null;
                float bestDistance = float.PositiveInfinity;
                foreach (Transform site in _placementSites)
                {
                    if (!site || SiteHasMine(site.position, _placementSiteRadius)) continue;
                    float distance = Vector2.Distance(new Vector2(transform.position.x, transform.position.z),
                        new Vector2(site.position.x, site.position.z));
                    if (_sitesInOrder) { chosen = site; bestDistance = distance; break; }
                    if (distance < bestDistance) { chosen = site; bestDistance = distance; }
                }
                if (!chosen || bestDistance > _placementSiteRadius)
                {
                    // If the player stands on a later site in ordered mode, show red preview there.
                    if (_sitesInOrder)
                    {
                        foreach (Transform site in _placementSites)
                        {
                            if (!site || SiteHasMine(site.position, _placementSiteRadius)) continue;
                            float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z),
                                new Vector2(site.position.x, site.position.z));
                            if (d <= _placementSiteRadius)
                            {
                                RaycastHit[] wrongHits = Physics.RaycastAll(site.position + Vector3.up * 5f,
                                    Vector3.down, 12f, groundMask, QueryTriggerInteraction.Ignore);
                                Array.Sort(wrongHits, (a, b) => a.distance.CompareTo(b.distance));
                                foreach (RaycastHit hit in wrongHits)
                                {
                                    if (!hit.collider || hit.collider.transform.IsChildOf(transform) ||
                                        hit.collider.GetComponentInParent<ConvoyVehicle>() ||
                                        hit.collider.GetComponentInParent<MobileTacticalFPS.Gameplay.EnemySoldierAI>()) continue;
                                    point = hit.point;
                                    normal = hit.normal;
                                    hasSurface = true;
                                    return false;
                                }
                            }
                        }
                    }
                    return false;
                }
                RaycastHit[] siteHits = Physics.RaycastAll(chosen.position + Vector3.up * 5f,
                    Vector3.down, 12f, groundMask, QueryTriggerInteraction.Ignore);
                Array.Sort(siteHits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (RaycastHit hit in siteHits)
                {
                    if (!hit.collider || hit.collider.transform.IsChildOf(transform) ||
                        hit.collider.GetComponentInParent<ConvoyVehicle>() ||
                        hit.collider.GetComponentInParent<MobileTacticalFPS.Gameplay.EnemySoldierAI>()) continue;
                    point = hit.point;
                    normal = hit.normal;
                    hasSurface = true;
                    return Vector3.Angle(normal, Vector3.up) <= maxSlopeAngle &&
                           (!_hasPlacementArea || IsWithinPlacementArea(point));
                }
                return false;
            }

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
                if (hit.collider.GetComponentInParent<ConvoyVehicle>() ||
                    hit.collider.GetComponentInParent<MobileTacticalFPS.Gameplay.EnemySoldierAI>())
                    continue;

                point = hit.point;
                normal = hit.normal;
                hasSurface = true;

                float slope = Vector3.Angle(hit.normal, Vector3.up);
                if (slope > maxSlopeAngle)
                    return false;

                Vector3 feet = transform.position;
                float horizDist = Vector2.Distance(new Vector2(hit.point.x, hit.point.z), new Vector2(feet.x, feet.z));
                if (horizDist > maxPlantReachRadius)
                    return false;

                if (_hasPlacementArea && !IsWithinPlacementArea(hit.point))
                    return false;

                if (_placementSites != null && _placementSites.Length > 0)
                {
                    bool anyOpen = false;
                    bool insideOpen = false;
                    foreach (Transform site in _placementSites)
                    {
                        if (!site || SiteHasMine(site.position, _placementSiteRadius)) continue;
                        anyOpen = true;
                        Vector2 delta = new Vector2(hit.point.x - site.position.x,
                            hit.point.z - site.position.z);
                        if (delta.sqrMagnitude <= _placementSiteRadius * _placementSiteRadius)
                            insideOpen = true;
                    }
                    if (anyOpen && !insideOpen) return false;
                }

                return true;
            }

            return false;
        }

        private bool IsWithinPlacementArea(Vector3 point)
        {
            Vector3 delta = point - _placementCenter;
            return Mathf.Abs(delta.x) <= _placementHalfExtents.x &&
                   Mathf.Abs(delta.y) <= Mathf.Max(_placementHalfExtents.y, 2f) &&
                   Mathf.Abs(delta.z) <= _placementHalfExtents.z;
        }

        // ── Procedural placement preview ──────────────────────────────────────

        private void AnimatePreviewMarker(float dt)
        {
            float spinSpeed = _previewValid ? 52f : 150f;
            _previewSpin = Mathf.Repeat(_previewSpin + spinSpeed * dt, 360f);
            if (_previewOuterRing)
                _previewOuterRing.localRotation = Quaternion.Euler(0f, _previewSpin, 0f);
            if (_previewBracketRoot)
                _previewBracketRoot.localRotation = Quaternion.Euler(0f, -_previewSpin * 0.35f, 0f);

            _previewPulsePhase += dt * (_previewValid ? 4.2f : 9f);
            float pulse01 = (Mathf.Sin(_previewPulsePhase) + 1f) * 0.5f;

            if (_previewPulseRing)
            {
                float s = Mathf.Lerp(0.86f, 1.18f, pulse01);
                _previewPulseRing.localScale = new Vector3(s, 1f, s);
            }

            if (_previewGhostRoot)
            {
                Vector3 lp = _previewGhostRestPos;
                lp.y += Mathf.Sin(_previewPulsePhase * 0.8f) * 0.012f;
                _previewGhostRoot.localPosition = lp;
            }

            ApplyPreviewColors(pulse01);
        }

        private void ApplyPreviewColors(float pulse01)
        {
            Color baseCol = _previewValid ? PreviewValidColor : PreviewInvalidColor;

            if (_previewRingMaterial)
            {
                Color c = baseCol;
                c.a = 0.92f;
                SetMaterialColor(_previewRingMaterial, c);
            }

            if (_previewPulseMaterial)
            {
                Color c = Color.Lerp(baseCol, Color.white, 0.2f);
                c.a = Mathf.Lerp(0.95f, 0.12f, pulse01);
                SetMaterialColor(_previewPulseMaterial, c);
            }

            if (_previewGhostMaterial)
            {
                Color c = Color.Lerp(baseCol, Color.white, 0.12f);
                c.a = Mathf.Lerp(0.28f, 0.48f, pulse01);
                SetMaterialColor(_previewGhostMaterial, c);
            }
        }

        private static void SetMaterialColor(Material material, Color color)
        {
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }

        private void CreatePreviewMarker()
        {
            _previewMarker = new GameObject("MinePlacementPreview");

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (shader)
            {
                _previewRingMaterial = CreatePreviewMaterial(shader, new Color(0.16f, 0.95f, 0.78f, 0.92f));
                _previewPulseMaterial = CreatePreviewMaterial(shader, new Color(0.3f, 1f, 0.88f, 0.7f));
                _previewGhostMaterial = CreatePreviewMaterial(shader, new Color(0.16f, 0.95f, 0.78f, 0.4f));
            }

            // Rotating dashed outer ring
            _previewOuterMesh = BuildRingMesh(0.74f, 0.80f, 12, 0.60f, 6, 0.028f);
            var outerGo = CreateMeshPart("OuterRing", _previewMarker.transform, _previewOuterMesh, _previewRingMaterial);
            _previewOuterRing = outerGo.transform;

            // Rotating cardinal brackets (slower, counter-rotating for tactical reticle feel)
            _previewBracketMesh = BuildBracketsMesh(0.94f, 0.16f, 0.04f, 0.032f);
            var bracketGo = CreateMeshPart("Brackets", _previewMarker.transform, _previewBracketMesh, _previewRingMaterial);
            _previewBracketRoot = bracketGo.transform;

            // Pulsing inner ring (scaled + alpha faded in AnimatePreviewMarker)
            _previewPulseMesh = BuildRingMesh(0.60f, 0.632f, 1, 1f, 64, 0.022f);
            var pulseGo = CreateMeshPart("PulseRing", _previewMarker.transform, _previewPulseMesh, _previewPulseMaterial);
            _previewPulseRing = pulseGo.transform;

            // Translucent 3D mine ghost: a stripped visual clone of the real planted mine prefab,
            // with the procedural primitive body kept only as a fallback when no prefab is assigned.
            var ghostRootGo = new GameObject("MineGhost");
            ghostRootGo.transform.SetParent(_previewMarker.transform, false);
            _previewGhostRoot = ghostRootGo.transform;

            if (!TryCreatePrefabGhost(ghostRootGo.transform))
                BuildProceduralGhostFallback(ghostRootGo.transform);

            ghostRootGo.transform.localPosition = _previewGhostRestPos;
            ApplyPreviewColors(0.6f);
            _previewMarker.SetActive(false);
        }

        /// <summary>
        /// Clones <see cref="plantedMinePrefab"/> as an inert visual-only ghost: every component except
        /// Transform / MeshFilter / MeshRenderer is stripped before the clone enters the active hierarchy
        /// (so no Awake/OnEnable/particles/audio/light/mono logic can fire), all renderers receive the
        /// translucent valid/invalid preview material, and the scale matches the real planted mine.
        /// </summary>
        private bool TryCreatePrefabGhost(Transform ghostRoot)
        {
            if (!plantedMinePrefab)
                return false;

            // Stage under an inactive holder so the instantiated prefab never wakes up before stripping.
            var staging = new GameObject("MineGhostCloneStaging");
            staging.SetActive(false);
            try
            {
                GameObject clone = Instantiate(plantedMinePrefab, staging.transform, false);
                if (!clone)
                    return false;

                // The prefab ships a detonator/remote alongside the mine body. Remove any accessory
                // sub-object so the ghost only shows the actual mine body (C4 / mine).
                PruneNonMineAccessoryObjects(clone);

                // The C4/Blast_set prefab is a rigged model that renders through SkinnedMeshRenderer
                // components. Convert those to static MeshFilter + MeshRenderer (same transform,
                // shared mesh/bind pose) before stripping so only Transform + MeshFilter/MeshRenderer remain.
                ConvertSkinnedRenderersToStatic(clone);
                StripPreviewCloneComponents(clone);

                MeshRenderer[] renderers = clone.GetComponentsInChildren<MeshRenderer>(true);
                if (renderers.Length == 0)
                {
                    DestroyImmediate(clone);
                    return false;
                }

                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer renderer = renderers[i];
                    if (!renderer)
                        continue;

                    if (_previewGhostMaterial)
                    {
                        int materialCount = Mathf.Max(1, renderer.sharedMaterials.Length);
                        var ghostMaterials = new Material[materialCount];
                        for (int m = 0; m < materialCount; m++)
                            ghostMaterials[m] = _previewGhostMaterial;
                        renderer.sharedMaterials = ghostMaterials;
                    }

                    // Skinned source meshes report empty bounds; give the static ghost a generous
                    // local bounds so it is never frustum-culled.
                    renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 4f);
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                    renderer.allowOcclusionWhenDynamic = false;
                }

                clone.name = "MineGhostPrefab";
                clone.transform.SetParent(ghostRoot, false);
                clone.transform.localPosition = Vector3.zero;
                clone.transform.localRotation = Quaternion.identity;
                clone.transform.localScale = Vector3.one * PlacedMinePrefabScale;
                _previewGhostRestPos = PreviewGhostPrefabRestPos;
                return true;
            }
            finally
            {
                Destroy(staging);
            }
        }

        /// <summary>
        /// Replaces every SkinnedMeshRenderer in the preview clone with a static MeshFilter + MeshRenderer
        /// that draws the same shared mesh (bind pose) on the same transform, so the clone is plain static
        /// geometry before the component strip runs.
        /// </summary>
        private static void ConvertSkinnedRenderersToStatic(GameObject root)
        {
            SkinnedMeshRenderer[] skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                SkinnedMeshRenderer smr = skinned[i];
                if (!smr)
                    continue;

                GameObject go = smr.gameObject;
                Mesh mesh = smr.sharedMesh;
                DestroyImmediate(smr);

                if (!mesh)
                    continue;

                MeshFilter filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;

                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 4f);
            }
        }

        // Accessory object names that belong to the detonator/remote rather than the mine body itself.
        private static readonly string[] PreviewAccessoryKeywords =
        {
            "remote", "detonator", "trigger", "clacker", "controller", "switch"
        };

        /// <summary>
        /// Removes any descendant of the preview clone whose name contains a detonator/remote keyword
        /// (case-insensitive), so only the mine body remains visible in the placement ghost.
        /// </summary>
        private static void PruneNonMineAccessoryObjects(GameObject root)
        {
            if (!root)
                return;

            Transform[] descendants = root.GetComponentsInChildren<Transform>(true);
            var toRemove = new List<GameObject>();
            for (int i = 0; i < descendants.Length; i++)
            {
                Transform t = descendants[i];
                if (!t || t.gameObject == root)
                    continue;

                string objName = t.name;
                bool isAccessory = false;
                for (int k = 0; k < PreviewAccessoryKeywords.Length; k++)
                {
                    if (objName.IndexOf(PreviewAccessoryKeywords[k], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        isAccessory = true;
                        break;
                    }
                }

                if (isAccessory && !toRemove.Contains(t.gameObject))
                    toRemove.Add(t.gameObject);
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                GameObject go = toRemove[i];
                if (!go)
                    continue;

                // Skip if an ancestor is already queued (DestroyImmediate of the root removes children too).
                bool coveredByAncestor = false;
                Transform parent = go.transform.parent;
                while (parent && parent != root.transform)
                {
                    if (toRemove.Contains(parent.gameObject))
                    {
                        coveredByAncestor = true;
                        break;
                    }
                    parent = parent.parent;
                }

                if (!coveredByAncestor)
                {
                    if (Application.isPlaying) Destroy(go);
                    else DestroyImmediate(go);
                }
            }
        }

        private static void StripPreviewCloneComponents(GameObject root)
        {
            // Reverse order + retry passes so [RequireComponent] dependents are removed before their dependencies.
            for (int pass = 0; pass < 4; pass++)
            {
                Component[] components = root.GetComponentsInChildren<Component>(true);
                int removed = 0;
                int remaining = 0;
                for (int i = components.Length - 1; i >= 0; i--)
                {
                    Component component = components[i];
                    if (!component)
                        continue;

                    // Keep only the visual hierarchy: Transform + MeshFilter / MeshRenderer.
                    if (component is Transform || component is MeshFilter || component is MeshRenderer)
                        continue;

                    remaining++;
                    DestroyImmediate(component);
                    if (!component)
                        removed++;
                }

                if (remaining == 0 || removed == 0)
                    break;
            }
        }

        private void BuildProceduralGhostFallback(Transform ghostRoot)
        {
            _previewGhostRestPos = PreviewGhostProceduralRestPos;
            AddGhostPart(ghostRoot, PrimitiveType.Cylinder, "Base", new Vector3(0f, 0.025f, 0f), new Vector3(0.60f, 0.025f, 0.60f));
            AddGhostPart(ghostRoot, PrimitiveType.Cylinder, "Body", new Vector3(0f, 0.105f, 0f), new Vector3(0.36f, 0.055f, 0.36f));
            for (int i = 0; i < 4; i++)
            {
                float ang = (45f + i * 90f) * Mathf.Deg2Rad;
                var prongPos = new Vector3(Mathf.Sin(ang) * 0.235f, 0.115f, Mathf.Cos(ang) * 0.235f);
                AddGhostPart(ghostRoot, PrimitiveType.Cube, "Prong" + i, prongPos, new Vector3(0.075f, 0.055f, 0.075f));
            }
            AddGhostPart(ghostRoot, PrimitiveType.Sphere, "Indicator", new Vector3(0f, 0.19f, 0f), new Vector3(0.11f, 0.06f, 0.11f));
        }

        private static Material CreatePreviewMaterial(Shader shader, Color color)
        {
            var material = new Material(shader);
            if (material.HasProperty("_Surface"))
            {
                // URP/Unlit transparent surface setup (shader defaults to opaque).
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_Cull", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            SetMaterialColor(material, color);
            return material;
        }

        private static GameObject CreateMeshPart(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private void AddGhostPart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            Collider col = part.GetComponent<Collider>();
            if (col) Destroy(col);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = localScale;

            Renderer r = part.GetComponent<Renderer>();
            if (r)
            {
                if (_previewGhostMaterial) r.sharedMaterial = _previewGhostMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private static Mesh BuildRingMesh(float innerRadius, float outerRadius, int dashCount, float dashFill, int segmentsPerDash, float y)
        {
            int dashes = Mathf.Max(1, dashCount);
            int segs = Mathf.Max(2, segmentsPerDash);
            var vertices = new List<Vector3>((dashes * segs + 1) * 4);
            var triangles = new List<int>(dashes * segs * 6);
            var uvs = new List<Vector2>((dashes * segs + 1) * 4);
            float dashSpan = 360f / dashes;
            float arcSpan = dashSpan * Mathf.Clamp01(dashFill);

            for (int d = 0; d < dashes; d++)
            {
                float startDeg = d * dashSpan;
                for (int s = 0; s < segs; s++)
                {
                    float a0 = (startDeg + arcSpan * (s / (float)segs)) * Mathf.Deg2Rad;
                    float a1 = (startDeg + arcSpan * ((s + 1) / (float)segs)) * Mathf.Deg2Rad;

                    Vector3 r0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0));
                    Vector3 r1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));

                    int baseIndex = vertices.Count;
                    vertices.Add(r0 * innerRadius + Vector3.up * y);
                    vertices.Add(r0 * outerRadius + Vector3.up * y);
                    vertices.Add(r1 * outerRadius + Vector3.up * y);
                    vertices.Add(r1 * innerRadius + Vector3.up * y);
                    uvs.Add(new Vector2(0f, 0f));
                    uvs.Add(new Vector2(1f, 0f));
                    uvs.Add(new Vector2(1f, 1f));
                    uvs.Add(new Vector2(0f, 1f));

                    triangles.Add(baseIndex);
                    triangles.Add(baseIndex + 1);
                    triangles.Add(baseIndex + 2);
                    triangles.Add(baseIndex);
                    triangles.Add(baseIndex + 2);
                    triangles.Add(baseIndex + 3);
                }
            }

            var mesh = new Mesh { name = "PreviewRing" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildBracketsMesh(float radius, float tangentWidth, float radialLength, float y)
        {
            var vertices = new List<Vector3>(16);
            var triangles = new List<int>(24);
            var uvs = new List<Vector2>(16);
            float halfW = tangentWidth * 0.5f;
            float halfL = radialLength * 0.5f;

            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f) * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 tangent = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a));
                Vector3 center = radial * radius + Vector3.up * y;

                int b = vertices.Count;
                vertices.Add(center - tangent * halfW - radial * halfL);
                vertices.Add(center + tangent * halfW - radial * halfL);
                vertices.Add(center + tangent * halfW + radial * halfL);
                vertices.Add(center - tangent * halfW + radial * halfL);
                uvs.Add(Vector2.zero);
                uvs.Add(Vector2.right);
                uvs.Add(Vector2.one);
                uvs.Add(Vector2.up);

                triangles.Add(b);
                triangles.Add(b + 1);
                triangles.Add(b + 2);
                triangles.Add(b);
                triangles.Add(b + 2);
                triangles.Add(b + 3);
            }

            var mesh = new Mesh { name = "PreviewBrackets" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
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
                _combinedInput.SetDetonateButtonVisible(DetonationEnabled && _plantedMines.Count > 0);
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
            if (_previewRingMaterial) Destroy(_previewRingMaterial);
            if (_previewPulseMaterial) Destroy(_previewPulseMaterial);
            if (_previewGhostMaterial) Destroy(_previewGhostMaterial);
            if (_previewOuterMesh) Destroy(_previewOuterMesh);
            if (_previewPulseMesh) Destroy(_previewPulseMesh);
            if (_previewBracketMesh) Destroy(_previewBracketMesh);
        }
    }
}
