using System;
using System.Collections.Generic;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Progression;
using MobileTacticalFPS.Weapons;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Mission
{
    public enum MissionState
    {
        InProgress = 0,
        Completed = 1,
        Failed = 2
    }

    /// <summary>
    /// Data-driven mission coordinator for L1-L8.
    /// Tracks IMissionTarget instances, detects win (all targets defeated),
    /// escape failure (target reached spline end), and ammo/mine exhaustion failure
    /// after a grace period while rockets/planted mines settle.
    /// </summary>
    [DisallowMultipleComponent]
    public class MissionManager : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private LevelConfig levelConfig;
        [SerializeField, Min(0f)] private float failDelaySecondsOverride = -1f;

        [Header("Player & Weapon References")]
        [SerializeField] private CameraModeController cameraController;
        [SerializeField] private CombinedPlayerInputSource inputSource;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private MinePlantingController mineController;
        [SerializeField] private PlayerMotor playerMotor;
        [SerializeField] private HealthComponent playerHealth;

        private readonly List<IMissionTarget> _targets = new List<IMissionTarget>();
        private float _resourcesExhaustedAt = -1f;

        public LevelConfig Config => levelConfig;
        public MissionState State { get; private set; } = MissionState.InProgress;
        public string FailureReason { get; private set; } = string.Empty;
        public int TotalTargets { get; private set; }
        public int DefeatedTargets { get; private set; }

        public event Action<MissionState, string> MissionStateChanged;
        public event Action<int, int> ProgressChanged;

        private float FailDelay => failDelaySecondsOverride >= 0f
            ? failDelaySecondsOverride
            : (levelConfig ? levelConfig.failDelaySeconds : 2.75f);

        private void Awake()
        {
            if (!cameraController) cameraController = FindAnyObjectByType<CameraModeController>();
            if (!inputSource) inputSource = FindAnyObjectByType<CombinedPlayerInputSource>();
            if (!weaponController) weaponController = FindAnyObjectByType<WeaponController>();
            if (!mineController) mineController = FindAnyObjectByType<MinePlantingController>();
            if (!playerMotor) playerMotor = FindAnyObjectByType<PlayerMotor>();
            if (!playerHealth && playerMotor) playerHealth = playerMotor.GetComponent<HealthComponent>();

            if (levelConfig && cameraController)
            {
                cameraController.SetCameraPolicy(levelConfig.cameraPolicy);
                cameraController.SetCameraMode(levelConfig.startingCameraMode);
            }

            DiscoverTargets();
        }

        private void OnEnable()
        {
            SubscribeTargets(true);
            if (playerHealth)
            {
                playerHealth.OnDamaged -= HandlePlayerDamaged;
                playerHealth.OnDied -= HandlePlayerDied;
                playerHealth.OnDamaged += HandlePlayerDamaged;
                playerHealth.OnDied += HandlePlayerDied;
            }
        }

        private void OnDisable()
        {
            SubscribeTargets(false);
            if (playerHealth)
            {
                playerHealth.OnDamaged -= HandlePlayerDamaged;
                playerHealth.OnDied -= HandlePlayerDied;
            }
        }

        private void Start()
        {
            RecountAndEvaluate();
        }

        private void Update()
        {
            if (State != MissionState.InProgress)
                return;

            EvaluateExhaustionFailure();
        }

        private void DiscoverTargets()
        {
            _targets.Clear();
            foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if (mb is IMissionTarget target && !_targets.Contains(target))
                    _targets.Add(target);
            }

            TotalTargets = levelConfig && levelConfig.targetCountOverride > 0
                ? levelConfig.targetCountOverride
                : _targets.Count;
        }

        private void SubscribeTargets(bool subscribe)
        {
            foreach (IMissionTarget target in _targets)
            {
                if (target == null)
                    continue;

                if (subscribe)
                {
                    target.TargetDefeated -= HandleTargetDefeated;
                    target.TargetEscaped -= HandleTargetEscaped;
                    target.TargetDefeated += HandleTargetDefeated;
                    target.TargetEscaped += HandleTargetEscaped;
                }
                else
                {
                    target.TargetDefeated -= HandleTargetDefeated;
                    target.TargetEscaped -= HandleTargetEscaped;
                }
            }
        }

        private void HandleTargetDefeated(IMissionTarget target)
        {
            RecountAndEvaluate();
        }

        private void HandleTargetEscaped(IMissionTarget target)
        {
            if (State != MissionState.InProgress)
                return;

            SetState(MissionState.Failed, $"{target.TargetDisplayName} kaçış noktasına ulaştı!");
        }

        private void RecountAndEvaluate()
        {
            int defeated = 0;
            bool anyEscaped = false;
            string escapedName = null;

            foreach (IMissionTarget t in _targets)
            {
                if (t == null) continue;
                if (t.IsDefeated) defeated++;
                if (t.HasEscaped)
                {
                    anyEscaped = true;
                    escapedName = t.TargetDisplayName;
                }
            }

            DefeatedTargets = defeated;
            ProgressChanged?.Invoke(DefeatedTargets, TotalTargets);

            if (State != MissionState.InProgress)
                return;

            if (anyEscaped)
            {
                SetState(MissionState.Failed, $"{escapedName} kaçış noktasına ulaştı!");
                return;
            }

            if (TotalTargets > 0 && DefeatedTargets >= TotalTargets)
            {
                SetState(MissionState.Completed, "T\u00FCm hedefler etkisiz hale getirildi.");
                PlayerProgress.AddGold(75);
            }
        }

        private void EvaluateExhaustionFailure()
        {
            if (TotalTargets <= 0 || DefeatedTargets >= TotalTargets)
                return;

            bool hasMineResources = mineController && (mineController.RemainingMines > 0 || mineController.PlantedMineCount > 0);
            bool hasAntiArmorAmmo = weaponController && weaponController.GetTotalLimitedAntiArmorAmmo() > 0;
            bool hasFlyingRockets = RocketProjectile.ActiveCount > 0;

            bool hasBulletOptionForRemaining = HasBulletDamageableRemaining() &&
                ((weaponController && weaponController.HasInfiniteHitscanWeapon()) ||
                 FindAnyObjectByType<EmplacementWeapon>() != null);

            bool usesLimitedGear = !hasBulletOptionForRemaining &&
                                   ((mineController && mineController.StartingMines > 0) ||
                                    (weaponController && weaponController.HasLimitedAntiArmorWeapon()));

            if (!usesLimitedGear || hasMineResources || hasAntiArmorAmmo || hasFlyingRockets)
            {
                _resourcesExhaustedAt = -1f;
                return;
            }

            if (_resourcesExhaustedAt < 0f)
            {
                _resourcesExhaustedAt = Time.time;
                return;
            }

            if (Time.time - _resourcesExhaustedAt >= FailDelay)
            {
                SetState(MissionState.Failed, "Mühimmat ve mayınlar tükendi, hedef sağlam kaldı.");
            }
        }

        private bool HasBulletDamageableRemaining()
        {
            bool anyRemaining = false;
            foreach (IMissionTarget target in _targets)
            {
                if (target == null || target.IsDefeated || target.HasEscaped)
                    continue;

                anyRemaining = true;
                // Ground armored vehicles require mines/rockets unless only air/infantry remain
                if (target is FpsGame.Gameplay.ConvoyVehicle)
                    return false;
            }
            return anyRemaining;
        }

        private bool HasAnyAntiArmorOrMineCapability()
        {
            if (mineController && mineController.enabled)
                return true;

            return false;
        }

        private void SetState(MissionState next, string reason)
        {
            if (State == next)
                return;

            State = next;
            FailureReason = reason ?? string.Empty;

            if (inputSource)
                inputSource.SetCursorLocked(false);
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            MissionStateChanged?.Invoke(State, FailureReason);
        }

        private void HandlePlayerDamaged(DamageInfo info, float remainingHp)
        {
            if (cameraController)
                cameraController.AddExplosionShake(0.14f, 0.18f);

            if (AudioManager.Instance && AudioManager.Instance.PlayerHitClip)
                AudioManager.Instance.PlayUi(AudioManager.Instance.PlayerHitClip, 0.55f);
        }

        private void HandlePlayerDied(DamageInfo fatalInfo)
        {
            if (State != MissionState.InProgress)
                return;

            if (EmplacementWeapon.ActiveMounted)
                EmplacementWeapon.ActiveMounted.Dismount();

            if (playerMotor)
                playerMotor.SetMovementLocked(true);
            if (weaponController)
                weaponController.SetExternalLock(true);

            SetState(MissionState.Failed, "ETKİSİZ HALE GETİRİLDİN");
        }

        public void RestartLevel()
        {
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
        }

        public void LoadNextLevel()
        {
            if (levelConfig && !string.IsNullOrEmpty(levelConfig.nextSceneName) &&
                Application.CanStreamedLevelBeLoaded(levelConfig.nextSceneName))
            {
                SceneManager.LoadScene(levelConfig.nextSceneName);
                return;
            }

            // Last level (or missing link): return to the main menu instead of
            // silently restarting the same mission.
            if (Application.CanStreamedLevelBeLoaded("MainMenu"))
            {
                LoadMainMenu();
                return;
            }

            RestartLevel();
        }

        public void LoadMainMenu()
        {
            if (inputSource)
                inputSource.SetCursorLocked(false);
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (Application.CanStreamedLevelBeLoaded("MainMenu"))
                SceneManager.LoadScene("MainMenu");
        }
    }
}
