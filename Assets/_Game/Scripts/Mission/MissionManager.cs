using System;
using System.Collections.Generic;
using FpsGame.Gameplay;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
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
        [SerializeField] private float playerFallFailureY = -12f;

        [Header("Player & Weapon References")]
        [SerializeField] private CameraModeController cameraController;
        [SerializeField] private CombinedPlayerInputSource inputSource;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private MinePlantingController mineController;
        [SerializeField] private PlayerMotor playerMotor;
        [SerializeField] private HealthComponent playerHealth;

        [Header("Level 08 — 3 Aşamalı Taktiksel Hangar Görevi")]
        [Tooltip("Açıkken yalnızca HangarCaptureZone nihai hedef sayılır; görev çevre temizliği + ele geçirme + karşı saldırı sonrası tamamlanır.")]
        [SerializeField] private bool useStagedHangarMission = false;
        [Tooltip("Hangar kontrol noktasında kalınması gereken ele geçirme/sabotaj süresi (sn).")]
        [SerializeField, Min(1f)] private float hangarCaptureDuration = 18f;
        [Tooltip("Her girişten gelecek takviye askeri sayısı.")]
        [SerializeField, Range(1, 6)] private int counterAttackWaveSize = 2;
        [SerializeField, Min(0f)] private float counterAttackFirstDelay = 2.5f;
        [SerializeField, Min(0f)] private float counterAttackSecondDelay = 9f;
        [Tooltip("Aynı girişten gelen takviyeler arasındaki kademeli çıkış aralığı (sn).")]
        [SerializeField, Min(0f)] private float counterAttackSpawnStagger = 0.9f;

        public bool UseStagedHangarMission => useStagedHangarMission;
        public int CounterAttackWaveSize => counterAttackWaveSize;
        public float HangarCaptureDuration => hangarCaptureDuration;
        public float CounterAttackFirstDelay => counterAttackFirstDelay;
        public float CounterAttackSecondDelay => counterAttackSecondDelay;
        public float CounterAttackSpawnStagger => counterAttackSpawnStagger;

        private readonly List<IMissionTarget> _targets = new List<IMissionTarget>();
        private readonly HashSet<IMissionTarget> _permanentlyDefeated = new HashSet<IMissionTarget>();
        private float _resourcesExhaustedAt = -1f;
        private MissionSequenceController _sequence;
        private bool _pendingSequenceCompletion;
        private string _pendingSequenceFailure;
        private string _pendingPlayerDeathReason;
        private float _missionStartedAt;
        private int _headshotCount;
        private int _hitsLanded;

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
            _sequence = GetComponent<MissionSequenceController>();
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
            if (weaponController)
            {
                weaponController.TargetHitConfirmed -= HandleWeaponHit;
                weaponController.TargetHitConfirmed += HandleWeaponHit;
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
            if (weaponController)
            {
                weaponController.TargetHitConfirmed -= HandleWeaponHit;
            }
        }

        private void HandleWeaponHit(DamageInfo info)
        {
            _hitsLanded++;
            if (info.IsHeadshot)
                _headshotCount++;
        }

        private void Start()
        {
            _missionStartedAt = Time.time;
            // Re-discover once everything has run Awake/OnEnable: targets enabled during
            // Start (or spawned slightly later) must be tracked, otherwise the level can
            // never complete. Subscribe keeps existing handlers (we unsubscribe first).
            SubscribeTargets(false);
            DiscoverTargets();
            SubscribeTargets(true);
            RecountAndEvaluate();
        }

        private void Update()
        {
            if (State != MissionState.InProgress)
                return;

            EvaluateExhaustionFailure();
        }

        private void LateUpdate()
        {
            if (!_sequence || State != MissionState.InProgress) return;
            string death = _pendingPlayerDeathReason;
            if (playerHealth && playerHealth.IsDead && string.IsNullOrEmpty(death))
                death = "ETKİSİZ HALE GETİRİLDİN";
            if (playerMotor && playerMotor.transform.position.y < playerFallFailureY && string.IsNullOrEmpty(death))
                death = "GÖREV ALANINDAN DÜŞTÜN";
            if (!string.IsNullOrEmpty(death))
            {
                SetState(MissionState.Failed, death);
                return;
            }
            foreach (IMissionTarget target in _targets)
            {
                if (target == null) continue;
                if (target is UnityEngine.Object uo && !uo) continue;
                if (!target.IsDefeated && target.HasEscaped)
                {
                    SetState(MissionState.Failed, target.TargetDisplayName + " kaçış noktasına ulaştı!");
                    return;
                }
            }
            if (!string.IsNullOrEmpty(_pendingSequenceFailure))
            {
                SetState(MissionState.Failed, _pendingSequenceFailure);
                return;
            }
            if (_pendingSequenceCompletion)
            {
                ConvoyEncounterController encounter = FindAnyObjectByType<ConvoyEncounterController>();
                bool cleanStealth = encounter && !encounter.IsAlarmed;
                int gold = cleanStealth ? 100 : 75;
                float elapsed = Mathf.Max(0f, Time.time - _missionStartedAt);
                int mm = Mathf.FloorToInt(elapsed / 60f);
                int ss = Mathf.FloorToInt(elapsed % 60f);
                string summary = encounter
                    ? $"Görev tamamlandı · Süre {mm:00}:{ss:00} · {(cleanStealth ? "Temiz Gizlilik (+25 Altın)" : "Alarm Verildi")} · Kafadan Vuruş: {_headshotCount} · +{gold} Altın"
                    : $"Görev tamamlandı · Süre {mm:00}:{ss:00} · Kafadan Vuruş: {_headshotCount} · +{gold} Altın";
                PlayerProgress.AddGold(gold);
                SetState(MissionState.Completed, summary);
            }
        }

        private void DiscoverTargets()
        {
            _targets.Clear();
            bool stagedHangar = useStagedHangarMission && FindAnyObjectByType<HangarCaptureZone>() != null;
            foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if (mb is IMissionTarget target && !_targets.Contains(target))
                {
                    // In the staged Level 08 mission individual soldiers are phase objectives;
                    // only the HangarCaptureZone (which finishes after the counter-attack) is
                    // the final mission target.
                    if (stagedHangar && mb is EnemySoldierAI)
                        continue;
                    _targets.Add(target);
                }
            }

            int discovered = _targets.Count;
            int overrideCount = levelConfig ? levelConfig.targetCountOverride : 0;
            // Trust the live scene count when it is known; the override is only a fallback
            // for scenes whose targets are all spawned at runtime.
            TotalTargets = discovered > 0 ? discovered : Mathf.Max(0, overrideCount);
            if (overrideCount > 0 && overrideCount != discovered && discovered > 0)
                Debug.LogWarning($"[MissionManager] targetCountOverride={overrideCount} but {discovered} IMissionTarget(s) found; using discovered count.");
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
            if (target != null)
                _permanentlyDefeated.Add(target);
            RecountAndEvaluate();
        }

        private void HandleTargetEscaped(IMissionTarget target)
        {
            if (State != MissionState.InProgress)
                return;

            RecountAndEvaluate();
            if (_sequence && target != null && !target.IsDefeated)
                FailSequence(target.TargetDisplayName + " kaçış noktasına ulaştı!");
        }

        private void RecountAndEvaluate()
        {
            int defeated = 0;
            int escaped = 0;
            int active = 0;
            string escapedName = null;
            string lastEscapedName = null;

            foreach (IMissionTarget t in _targets)
            {
                if (t == null) continue;
                bool isDeadUnityObj = t is UnityEngine.Object uo && uo == null;
                if (isDeadUnityObj)
                {
                    if (_permanentlyDefeated.Contains(t)) defeated++;
                    continue;
                }
                if (t.IsDefeated)
                {
                    _permanentlyDefeated.Add(t);
                    defeated++;
                }
                else if (t.HasEscaped)
                {
                    escaped++;
                    lastEscapedName = t.TargetDisplayName;
                    if (escapedName == null) escapedName = lastEscapedName;
                }
                else active++;
            }

            DefeatedTargets = Mathf.Max(defeated, _permanentlyDefeated.Count);
            if (TotalTargets < DefeatedTargets) TotalTargets = DefeatedTargets;
            ProgressChanged?.Invoke(DefeatedTargets, TotalTargets);

            if (State != MissionState.InProgress)
                return;

            // A scene-owned sequence decides when its final phase is complete.
            // Keep tracking targets here for the HUD and resource checks.
            if (_sequence)
                return;

            // A single straggler escaping does not end the mission while other targets remain
            // in play; the mission only fails when nothing killable is left and something got away.
            if (escaped > 0 && active == 0 && defeated < TotalTargets)
            {
                SetState(MissionState.Failed, string.IsNullOrEmpty(lastEscapedName) ? "Hedef ka\u00e7\u0131\u015f noktas\u0131na ula\u015ft\u0131!" : lastEscapedName + " ka\u00e7\u0131\u015f noktas\u0131na ula\u015ft\u0131!");
                return;
            }

            if (TotalTargets > 0 && DefeatedTargets >= TotalTargets && escaped == 0)
            {
                string reason = useStagedHangarMission
                    ? "Hangar ele geçirildi ve karşı saldırı püskürtüldü."
                    : "T\u00fcm hedefler etkisiz hale getirildi.";
                PlayerProgress.AddGold(75);
                SetState(MissionState.Completed, reason);
            }
        }

        private void EvaluateExhaustionFailure()
        {
            if (_sequence && !_sequence.IsTargetPhase)
            {
                _resourcesExhaustedAt = -1f;
                return;
            }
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
                if (_sequence) FailSequence("Mühimmat ve mayınlar tükendi, hedef sağlam kaldı.");
                else SetState(MissionState.Failed, "Mühimmat ve mayınlar tükendi, hedef sağlam kaldı.");
            }
        }

        private bool HasBulletDamageableRemaining()
        {
            bool anyRemaining = false;
            foreach (IMissionTarget target in _targets)
            {
                if (target == null)
                    continue;
                if (target is UnityEngine.Object uo && !uo)
                    continue;
                if (target.IsDefeated || target.HasEscaped)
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

            // End of mission (win or lose): freeze gameplay so the player cannot keep firing,
            // moving or dying behind the result panel; the result UI becomes the only input target.
            if (next != MissionState.InProgress)
            {
                if (EmplacementWeapon.ActiveMounted)
                    EmplacementWeapon.ActiveMounted.Dismount();
                if (weaponController)
                    weaponController.SetExternalLock(true);
                if (playerMotor)
                    playerMotor.SetMovementLocked(true);
                ProceduralCombatAudio.PlayMissionOutcome(next == MissionState.Completed);
            }

            if (inputSource)
                inputSource.SetCursorLocked(false);
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            MissionStateChanged?.Invoke(State, FailureReason);
        }

        public void RefreshTargets()
        {
            SubscribeTargets(false);
            DiscoverTargets();
            SubscribeTargets(true);
            RecountAndEvaluate();
        }

        public void CompleteSequence()
        {
            if (!_sequence || State != MissionState.InProgress)
                return;
            _pendingSequenceCompletion = true;
        }

        public void FailSequence(string reason)
        {
            if (_sequence && State == MissionState.InProgress && string.IsNullOrEmpty(_pendingSequenceFailure))
                _pendingSequenceFailure = reason;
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

            bool convoyShot = fatalInfo.Source && fatalInfo.Source.GetComponent<ConvoyVehicle>();
            string deathReason = convoyShot
                ? "KONVOY TARAFINDAN VURULDUN"
                : "ETKİSİZ HALE GETİRİLDİN";
            if (_sequence) _pendingPlayerDeathReason = deathReason;
            else SetState(MissionState.Failed, deathReason);
        }

        public void RestartLevel()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Scene active = SceneManager.GetActiveScene();
            if (active.buildIndex >= 0) SceneManager.LoadScene(active.buildIndex);
            else SceneManager.LoadScene(active.name);
        }

        public void LoadNextLevel()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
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
            Time.timeScale = 1f;
            AudioListener.pause = false;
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
