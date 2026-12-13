using System;
using System.Collections;
using System.Collections.Generic;
using FpsGame.Weapons;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Player;
using UnityEngine;

namespace MobileTacticalFPS.Weapons
{
    /// <summary>
    /// Armless procedural weapon controller supporting Hitscan rifles/pistols and RocketLauncher (RPG-7).
    /// Handles reserve ammo, single-shot rocket reload (hiding loaded rocket mesh), muzzle VFX/SFX,
    /// tracer LineRenderer, ADS offset & FOV, and look sway / movement bob.
    /// </summary>
    [DisallowMultipleComponent]
    public class WeaponController : MonoBehaviour
    {
        private sealed class AmmoBucket
        {
            public int InMag;
            public int Reserve;
        }

        [Header("References")]
        [SerializeField] private MonoBehaviour inputSourceBehaviour;
        [SerializeField] private WeaponSwitcher weaponSwitcher;
        [SerializeField] private CameraModeController cameraController;
        [SerializeField] private PlayerMotor playerMotor;
        [SerializeField] private Transform tpsMuzzleFallback;

        [Header("VFX Prefabs")]
        [SerializeField] private GameObject muzzleFlashPrefab;
        [SerializeField] private GameObject rocketTrailPrefab;
        [SerializeField] private GameObject rocketExplosionPrefab;

        [Header("Hitscan & Effects")]
        [SerializeField] private LayerMask hitMask = ~0;
        [SerializeField, Min(0.01f)] private float tracerDuration = 0.075f;
        [SerializeField, Min(0.005f)] private float tracerWidth = 0.012f;
        [SerializeField] private Color tracerColor = new Color(1f, 0.85f, 0.35f, 0.55f);

        [Header("Procedural Sway & Bob")]
        [SerializeField] private float swayAmount = 0.003f;
        [SerializeField] private float maxSwayOffset = 0.035f;
        [SerializeField] private float walkBobFreq = 8f;
        [SerializeField] private float sprintBobFreq = 12f;
        [SerializeField] private float bobAmplitude = 0.012f;
        [SerializeField] private float proceduralSmooth = 14f;

        private readonly Dictionary<string, AmmoBucket> _ammoByWeaponId = new Dictionary<string, AmmoBucket>();
        private IPlayerInputSource _inputSource;
        private LineRenderer _tracerLine;
        private Material _tracerMaterial;
        private Coroutine _tracerRoutine;
        private Coroutine _reloadRoutine;

        private float _nextFireTime;
        private float _adsBlend;
        private float _bobTimer;
        private Vector3 _recoilPosOffset;
        private float _recoilPitchOffset;
        private Vector3 _smoothedSwayBob;

        public bool IsReloading => _reloadRoutine != null;
        public bool IsAiming { get; private set; }
        public bool IsExternallyLocked { get; private set; }
        public int CurrentAmmo { get; private set; }
        public int CurrentReserveAmmo { get; private set; }
        public int MagazineSize { get; private set; }
        public bool CurrentHasInfiniteReserve { get; private set; }

        public void SetExternalLock(bool locked)
        {
            IsExternallyLocked = locked;
            if (locked)
            {
                IsAiming = false;
                if (_reloadRoutine != null)
                {
                    StopCoroutine(_reloadRoutine);
                    _reloadRoutine = null;
                }
            }
            else if (weaponSwitcher && weaponSwitcher.CurrentWeapon)
            {
                SyncAmmoForWeapon(weaponSwitcher.CurrentWeapon);
            }
        }

        public bool HasInfiniteHitscanWeapon()
        {
            if (!weaponSwitcher)
                return false;

            foreach (WeaponItem w in weaponSwitcher.Weapons)
            {
                if (w && w.Data && w.Data.archetype == WeaponArchetype.Hitscan && w.Data.infiniteReserve)
                    return true;
            }
            return false;
        }

        public event Action<WeaponItem, int, int, bool> WeaponStateChanged;
        public event Action<DamageInfo> TargetHitConfirmed;

        private void Awake()
        {
            if (!weaponSwitcher) weaponSwitcher = GetComponent<WeaponSwitcher>();
            if (!cameraController) cameraController = GetComponent<CameraModeController>();
            if (!playerMotor) playerMotor = GetComponent<PlayerMotor>();

            ResolveInputSource();
            CreateTracerLine();
        }

        private void OnEnable()
        {
            if (weaponSwitcher)
            {
                weaponSwitcher.WeaponSwitchStarted += HandleWeaponSwitchStarted;
                weaponSwitcher.WeaponChanged += HandleWeaponChanged;
            }
        }

        private void OnDisable()
        {
            if (weaponSwitcher)
            {
                weaponSwitcher.WeaponSwitchStarted -= HandleWeaponSwitchStarted;
                weaponSwitcher.WeaponChanged -= HandleWeaponChanged;
            }
        }

        private void Start()
        {
            InitializeAllBuckets();
            if (weaponSwitcher && weaponSwitcher.CurrentWeapon)
                SyncAmmoForWeapon(weaponSwitcher.CurrentWeapon);
        }

        private void Update()
        {
            if (IsExternallyLocked)
                return;

            if (_inputSource == null)
                ResolveInputSource();

            WeaponItem current = weaponSwitcher ? weaponSwitcher.CurrentWeapon : null;
            if (!current || !current.Data)
                return;

            WeaponData data = current.Data;

            if (data.archetype == WeaponArchetype.Mine || data.archetype == WeaponArchetype.Melee)
            {
                IsAiming = false;
                cameraController?.ClearFovOverride();
                UpdateProceduralViewmodel(current, data, Time.deltaTime);
                return;
            }

            if (_inputSource != null && _inputSource.ReloadPressed && !IsReloading && CanReload(data))
            {
                StartReload(current);
            }

            IsAiming = _inputSource != null && _inputSource.AimHeld && !IsReloading && (!weaponSwitcher || !weaponSwitcher.IsSwitching);

            if (cameraController)
            {
                if (IsAiming && cameraController.CurrentMode == CameraViewMode.FirstPerson)
                    cameraController.SetFovOverride(data.adsFov);
                else
                    cameraController.ClearFovOverride();
            }

            bool wantsFire = data.fireMode == FireMode.FullAuto
                ? (_inputSource != null && _inputSource.FireHeld)
                : (_inputSource != null && _inputSource.FirePressed);

            if (wantsFire && !IsReloading && (!weaponSwitcher || !weaponSwitcher.IsSwitching) && Time.time >= _nextFireTime)
            {
                if (CurrentAmmo > 0)
                    FireOnce(current, data);
                else if (CanReload(data))
                    StartReload(current);
            }

            UpdateProceduralViewmodel(current, data, Time.deltaTime);
        }

        public bool TryFirePublic()
        {
            WeaponItem current = weaponSwitcher ? weaponSwitcher.CurrentWeapon : null;
            if (IsExternallyLocked || !current || !current.Data || IsReloading || Time.time < _nextFireTime || CurrentAmmo <= 0)
                return false;

            if (current.Data.archetype == WeaponArchetype.Mine || current.Data.archetype == WeaponArchetype.Melee)
                return false;

            FireOnce(current, current.Data);
            return true;
        }

        /// <summary>
        /// Total remaining rounds/rockets across all limited-ammo rocket/explosive weapons.
        /// Used by MissionManager to detect ammo exhaustion.
        /// </summary>
        public bool HasLimitedAntiArmorWeapon()
        {
            if (!weaponSwitcher)
                return false;

            foreach (WeaponItem w in weaponSwitcher.Weapons)
            {
                if (w && w.Data && w.Data.archetype == WeaponArchetype.RocketLauncher && !w.Data.infiniteReserve)
                    return true;
            }
            return false;
        }

        public int GetTotalLimitedAntiArmorAmmo()
        {
            InitializeAllBuckets();
            if (!weaponSwitcher)
                return 0;

            int total = 0;
            foreach (WeaponItem w in weaponSwitcher.Weapons)
            {
                if (!w || !w.Data)
                    continue;

                if (w.Data.archetype == WeaponArchetype.RocketLauncher && !w.Data.infiniteReserve)
                {
                    AmmoBucket bucket = GetOrCreateBucket(w.WeaponId, w.Data);
                    total += bucket.InMag + bucket.Reserve;
                }
            }
            return total;
        }

        private void FireOnce(WeaponItem item, WeaponData data)
        {
            _nextFireTime = Time.time + (1f / Mathf.Max(0.1f, data.fireRate));

            AmmoBucket bucket = GetOrCreateBucket(item.WeaponId, data);
            bucket.InMag = Mathf.Max(0, bucket.InMag - 1);
            CurrentAmmo = bucket.InMag;
            CurrentReserveAmmo = bucket.Reserve;

            _recoilPosOffset += new Vector3(0f, 0.006f, -data.viewmodelRecoilBack);
            _recoilPitchOffset -= data.viewmodelRecoilUp;

            if (cameraController)
            {
                float yawJitter = UnityEngine.Random.Range(-data.recoilKick.y, data.recoilKick.y);
                cameraController.AddRecoil(data.recoilKick.x, yawJitter);
            }

            Camera cam = cameraController && cameraController.ActiveCamera
                ? cameraController.ActiveCamera
                : Camera.main;

            Vector3 muzzlePos = ResolveMuzzleOrigin(item, cam);

            if (data.archetype == WeaponArchetype.RocketLauncher)
            {
                FireRocket(item, data, cam, muzzlePos);
                SetLoadedRocketMeshVisible(item, CurrentAmmo > 0);
            }
            else
            {
                FireHitscan(data, cam, muzzlePos);
            }

            if (muzzleFlashPrefab)
                Instantiate(muzzleFlashPrefab, muzzlePos, cam ? cam.transform.rotation : transform.rotation);

            PlayFireSfx(data, muzzlePos);
            NotifyWeaponState(item);

            if (CurrentAmmo <= 0 && CanReload(data))
                StartReload(item);
        }

        private void FireHitscan(WeaponData data, Camera cam, Vector3 muzzlePos)
        {
            if (!cam)
                return;

            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            Vector3 endPoint = ray.origin + ray.direction * data.range;

            RaycastHit[] hits = Physics.RaycastAll(ray, data.range, hitMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(transform))
                    continue;

                endPoint = hit.point;
                IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    DamageInfo dmg = new DamageInfo
                    {
                        Amount = data.damage,
                        HitPoint = hit.point,
                        HitNormal = hit.normal,
                        Direction = ray.direction,
                        Source = gameObject,
                        Type = DamageType.Bullet
                    };
                    damageable.TakeDamage(dmg);
                    TargetHitConfirmed?.Invoke(dmg);
                }
                break;
            }

            ShowTracer(muzzlePos, endPoint);
        }

        private void FireRocket(WeaponItem item, WeaponData data, Camera cam, Vector3 muzzlePos)
        {
            Vector3 aimOrigin = cam ? cam.transform.position : muzzlePos;
            Vector3 aimDir = cam ? cam.transform.forward : transform.forward;

            // Aim point convergence from center of screen
            Vector3 targetPoint = aimOrigin + aimDir * data.range;
            RaycastHit[] hits = Physics.RaycastAll(aimOrigin, aimDir, data.range, hitMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(transform))
                    continue;
                targetPoint = hit.point;
                break;
            }

            Vector3 spawnPos = cam && cameraController && cameraController.CurrentMode == CameraViewMode.FirstPerson
                ? muzzlePos
                : aimOrigin + aimDir * 0.9f;
            Vector3 launchDir = (targetPoint - spawnPos).sqrMagnitude > 1f
                ? (targetPoint - spawnPos).normalized
                : aimDir;

            GameObject rocketGo = CreateRocketVisualObject(spawnPos, Quaternion.LookRotation(launchDir, Vector3.up));
            RocketProjectile proj = rocketGo.AddComponent<RocketProjectile>();
            proj.HitConfirmed += HandleRocketHitConfirmed;
            proj.Launch(
                launchDir,
                data.projectileSpeed,
                data.projectileGravityDrop,
                data.explosionRadius,
                data.explosionDamage,
                data.explosionForce,
                data.explosionUpwardImpulse,
                transform,
                hitMask,
                rocketExplosionPrefab,
                AudioManager.Instance ? AudioManager.Instance.ExplosionClip : null);
        }

        private GameObject CreateRocketVisualObject(Vector3 pos, Quaternion rot)
        {
            GameObject root = new GameObject("RPG_RocketProjectile");
            root.transform.SetPositionAndRotation(pos, rot);

            Material bodyMat = CreateRuntimeMaterial(new Color(0.34f, 0.36f, 0.23f), 0.22f);
            Material noseMat = CreateRuntimeMaterial(new Color(0.58f, 0.17f, 0.10f), 0.42f);
            Material finMat = CreateRuntimeMaterial(new Color(0.19f, 0.21f, 0.15f), 0.15f);
            Material glowMat = CreateGlowMaterial(new Color(1f, 0.58f, 0.16f));

            // Main rocket body (cylinder aligned with travel direction).
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "RocketBody";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.075f, 0.22f, 0.075f);
            SetRendererMaterial(body, bodyMat);

            // Bullet-shaped nose / warhead.
            GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            nose.name = "Warhead";
            Destroy(nose.GetComponent<Collider>());
            nose.transform.SetParent(root.transform, false);
            nose.transform.localPosition = new Vector3(0f, 0f, 0.27f);
            nose.transform.localScale = new Vector3(0.105f, 0.15f, 0.105f);
            SetRendererMaterial(nose, noseMat);

            // Four stabiliser fins around the exhaust.
            GameObject finsRoot = new GameObject("Fins");
            finsRoot.transform.SetParent(root.transform, false);
            finsRoot.transform.localPosition = new Vector3(0f, 0f, -0.18f);
            for (int i = 0; i < 4; i++)
            {
                GameObject fin = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fin.name = "Fin_" + i;
                Destroy(fin.GetComponent<Collider>());
                fin.transform.SetParent(finsRoot.transform, false);
                fin.transform.localRotation = Quaternion.Euler(0f, 0f, 45f + i * 90f);
                fin.transform.localPosition = Quaternion.Euler(0f, 0f, 45f + i * 90f) * new Vector3(0f, 0.10f, 0f);
                fin.transform.localScale = new Vector3(0.012f, 0.13f, 0.15f);
                SetRendererMaterial(fin, finMat);
            }

            // Glowing exhaust flame.
            GameObject exhaust = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            exhaust.name = "ExhaustGlow";
            Destroy(exhaust.GetComponent<Collider>());
            exhaust.transform.SetParent(root.transform, false);
            exhaust.transform.localPosition = new Vector3(0f, 0f, -0.31f);
            exhaust.transform.localScale = new Vector3(0.09f, 0.09f, 0.20f);
            SetRendererMaterial(exhaust, glowMat);

            // Thick smoke/exhaust trail behind the rocket.
            TrailRenderer trail = root.AddComponent<TrailRenderer>();
            trail.time = 0.55f;
            trail.minVertexDistance = 0.06f;
            trail.startWidth = 0.19f;
            trail.endWidth = 0.02f;
            trail.numCapVertices = 2;
            trail.alignment = LineAlignment.View;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            Shader trailShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (trailShader)
                trail.material = new Material(trailShader);
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.62f, 0.22f), 0f),
                    new GradientColorKey(new Color(0.55f, 0.52f, 0.48f), 0.45f),
                    new GradientColorKey(new Color(0.30f, 0.29f, 0.28f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.45f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                });
            trail.colorGradient = gradient;

            if (rocketTrailPrefab)
            {
                GameObject trailFx = Instantiate(rocketTrailPrefab, root.transform);
                trailFx.transform.localPosition = new Vector3(0f, 0f, -0.32f);
                trailFx.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            return root;
        }

        private static void SetRendererMaterial(GameObject go, Material material)
        {
            if (!go || !material)
                return;

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer)
                renderer.sharedMaterial = material;
        }

        private static Material CreateRuntimeMaterial(Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ??
                            Shader.Find("Universal Render Pipeline/Unlit") ??
                            Shader.Find("Standard");
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.35f);
            return mat;
        }

        private static Material CreateGlowMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ??
                            Shader.Find("Universal Render Pipeline/Lit") ??
                            Shader.Find("Standard");
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 3.5f);
            }
            return mat;
        }

        private void HandleRocketHitConfirmed(DamageInfo dmg)
        {
            TargetHitConfirmed?.Invoke(dmg);
        }

        private void PlayFireSfx(WeaponData data, Vector3 pos)
        {
            AudioManager audio = AudioManager.Instance;
            if (!audio)
                return;

            AudioClip clip = data.archetype == WeaponArchetype.RocketLauncher
                ? audio.RpgLaunchClip
                : (data.category == WeaponCategory.Secondary ? audio.PistolShotClip : audio.RifleShotClip);

            if (clip)
                audio.PlayAt(clip, pos, 0.6f, 0.05f, 0.4f);
        }

        private Vector3 ResolveMuzzleOrigin(WeaponItem item, Camera cam)
        {
            if (cameraController && cameraController.CurrentMode == CameraViewMode.FirstPerson && item.MuzzlePoint)
                return item.MuzzlePoint.position;

            if (tpsMuzzleFallback)
                return tpsMuzzleFallback.position;

            return cam ? cam.transform.position + cam.transform.right * 0.18f - cam.transform.up * 0.12f + cam.transform.forward * 0.5f : transform.position;
        }

        private bool CanReload(WeaponData data)
        {
            if (!data || CurrentAmmo >= data.magazineSize)
                return false;

            if (data.infiniteReserve)
                return true;

            AmmoBucket bucket = GetOrCreateBucket(data.weaponId, data);
            return bucket.Reserve > 0;
        }

        private void StartReload(WeaponItem item)
        {
            if (_reloadRoutine != null || !item || !item.Data || !CanReload(item.Data))
                return;

            _reloadRoutine = StartCoroutine(ReloadRoutine(item));
        }

        private IEnumerator ReloadRoutine(WeaponItem item)
        {
            NotifyWeaponState(item);
            float duration = Mathf.Max(0.2f, item.Data.reloadDuration);
            yield return new WaitForSeconds(duration);

            WeaponData data = item.Data;
            AmmoBucket bucket = GetOrCreateBucket(item.WeaponId, data);

            if (data.infiniteReserve)
            {
                bucket.InMag = data.magazineSize;
            }
            else
            {
                int needed = Mathf.Max(0, data.magazineSize - bucket.InMag);
                int transfer = Mathf.Min(needed, bucket.Reserve);
                bucket.InMag += transfer;
                bucket.Reserve -= transfer;
            }

            MagazineSize = data.magazineSize;
            CurrentAmmo = bucket.InMag;
            CurrentReserveAmmo = bucket.Reserve;
            CurrentHasInfiniteReserve = data.infiniteReserve;

            if (data.archetype == WeaponArchetype.RocketLauncher)
                SetLoadedRocketMeshVisible(item, CurrentAmmo > 0);

            _reloadRoutine = null;
            NotifyWeaponState(item);
        }

        private void HandleWeaponSwitchStarted(WeaponItem from, WeaponItem to)
        {
            if (_reloadRoutine != null)
            {
                StopCoroutine(_reloadRoutine);
                _reloadRoutine = null;
            }
        }

        private void HandleWeaponChanged(WeaponItem previous, WeaponItem current)
        {
            SyncAmmoForWeapon(current);
        }

        private void InitializeAllBuckets()
        {
            if (!weaponSwitcher)
                return;

            foreach (WeaponItem w in weaponSwitcher.Weapons)
            {
                if (w && w.Data)
                    GetOrCreateBucket(w.WeaponId, w.Data);
            }
        }

        private AmmoBucket GetOrCreateBucket(string weaponId, WeaponData data)
        {
            if (!_ammoByWeaponId.TryGetValue(weaponId, out AmmoBucket bucket))
            {
                bucket = new AmmoBucket
                {
                    InMag = data.magazineSize,
                    Reserve = data.infiniteReserve ? data.startingReserveAmmo : Mathf.Max(0, data.startingReserveAmmo)
                };
                _ammoByWeaponId[weaponId] = bucket;
            }
            return bucket;
        }

        private void SyncAmmoForWeapon(WeaponItem item)
        {
            if (!item || !item.Data)
            {
                MagazineSize = 0;
                CurrentAmmo = 0;
                CurrentReserveAmmo = 0;
                CurrentHasInfiniteReserve = true;
                NotifyWeaponState(item);
                return;
            }

            WeaponData data = item.Data;
            AmmoBucket bucket = GetOrCreateBucket(item.WeaponId, data);

            MagazineSize = data.magazineSize;
            CurrentAmmo = bucket.InMag;
            CurrentReserveAmmo = bucket.Reserve;
            CurrentHasInfiniteReserve = data.infiniteReserve;

            if (data.archetype == WeaponArchetype.RocketLauncher)
                SetLoadedRocketMeshVisible(item, CurrentAmmo > 0);

            NotifyWeaponState(item);
        }

        private static void SetLoadedRocketMeshVisible(WeaponItem item, bool visible)
        {
            if (!item) return;
            foreach (Transform t in item.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, "Rocket", StringComparison.OrdinalIgnoreCase))
                    t.gameObject.SetActive(visible);
            }
        }

        private void UpdateProceduralViewmodel(WeaponItem item, WeaponData data, float deltaTime)
        {
            if (weaponSwitcher && weaponSwitcher.IsSwitching)
                return;

            _adsBlend = Mathf.MoveTowards(_adsBlend, IsAiming ? 1f : 0f, data.adsSpeed * deltaTime);

            Vector2 look = _inputSource != null ? _inputSource.LookDelta : Vector2.zero;
            float swayScale = Mathf.Lerp(1f, 0.25f, _adsBlend);
            Vector3 sway = new Vector3(
                Mathf.Clamp(-look.x * swayAmount * swayScale, -maxSwayOffset, maxSwayOffset),
                Mathf.Clamp(-look.y * swayAmount * swayScale, -maxSwayOffset, maxSwayOffset),
                0f);

            Vector3 bob = Vector3.zero;
            if (playerMotor && playerMotor.IsGrounded && playerMotor.PlanarSpeed > 0.25f)
            {
                float freq = playerMotor.IsSprinting ? sprintBobFreq : walkBobFreq;
                _bobTimer += deltaTime * freq;
                float amp = bobAmplitude * Mathf.Lerp(1f, 0.2f, _adsBlend);
                bob = new Vector3(Mathf.Cos(_bobTimer) * amp, -Mathf.Abs(Mathf.Sin(_bobTimer)) * amp, 0f);
            }
            else
            {
                _bobTimer = 0f;
            }

            _smoothedSwayBob = Vector3.Lerp(_smoothedSwayBob, sway + bob, 1f - Mathf.Exp(-proceduralSmooth * deltaTime));
            _recoilPosOffset = Vector3.Lerp(_recoilPosOffset, Vector3.zero, 1f - Mathf.Exp(-14f * deltaTime));
            _recoilPitchOffset = Mathf.Lerp(_recoilPitchOffset, 0f, 1f - Mathf.Exp(-14f * deltaTime));

            Vector3 basePos = Vector3.Lerp(item.EquipLocalPosition, data.adsPositionOffset, _adsBlend);
            Vector3 reloadDrop = IsReloading ? new Vector3(0f, -0.14f, -0.04f) : Vector3.zero;
            Quaternion reloadTilt = IsReloading ? Quaternion.Euler(22f, -15f, 12f) : Quaternion.identity;

            item.transform.localPosition = basePos + _smoothedSwayBob + _recoilPosOffset + reloadDrop;
            item.transform.localRotation = item.EquipLocalRotation * Quaternion.Euler(_recoilPitchOffset, 0f, 0f) * reloadTilt;
        }

        private void CreateTracerLine()
        {
            GameObject go = new GameObject("BulletTracer");
            go.transform.SetParent(transform, false);
            _tracerLine = go.AddComponent<LineRenderer>();
            _tracerLine.positionCount = 2;
            _tracerLine.startWidth = tracerWidth;
            _tracerLine.endWidth = tracerWidth * 0.4f;
            _tracerLine.useWorldSpace = true;
            _tracerLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _tracerLine.receiveShadows = false;
            _tracerLine.enabled = false;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader)
            {
                _tracerMaterial = new Material(shader);
                if (_tracerMaterial.HasProperty("_BaseColor")) _tracerMaterial.SetColor("_BaseColor", tracerColor);
                if (_tracerMaterial.HasProperty("_Color")) _tracerMaterial.SetColor("_Color", tracerColor);
                _tracerLine.sharedMaterial = _tracerMaterial;
            }
        }

        private void ShowTracer(Vector3 start, Vector3 end)
        {
            if (!_tracerLine) return;
            if (_tracerRoutine != null) StopCoroutine(_tracerRoutine);
            _tracerRoutine = StartCoroutine(TracerRoutine(start, end));
        }

        private IEnumerator TracerRoutine(Vector3 start, Vector3 end)
        {
            _tracerLine.SetPosition(0, start);
            _tracerLine.SetPosition(1, end);
            _tracerLine.enabled = true;
            yield return new WaitForSeconds(tracerDuration);
            _tracerLine.enabled = false;
            _tracerRoutine = null;
        }

        private void ResolveInputSource()
        {
            if (inputSourceBehaviour is IPlayerInputSource assigned)
                _inputSource = assigned;
            else
                _inputSource = GetComponent<IPlayerInputSource>();
        }

        private void NotifyWeaponState(WeaponItem item)
        {
            WeaponStateChanged?.Invoke(item, CurrentAmmo, MagazineSize, IsReloading);
        }

        private void OnDestroy()
        {
            if (_tracerMaterial) Destroy(_tracerMaterial);
        }
    }
}
