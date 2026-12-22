using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using MobileTacticalFPS.Weapons;
using TMPro;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    /// <summary>Owns mission HUD, route cue, radio and temporary observation camera.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MissionSequenceController))]
    public sealed class MissionPresentationController : MonoBehaviour
    {
        [SerializeField] private Transform waypointVisual;
        [SerializeField] private TMP_Text radioSubtitleText;
        [SerializeField] private TMP_Text routeText;
        [SerializeField] private TMP_Text routeArrowText;
        [SerializeField] private AudioSource radioSource;

        private MissionSequenceController _sequence;
        private MissionManager _mission;
        private MissionHudController _hud;
        private PlayerMotor _player;
        private CameraModeController _camera;
        private WeaponController _weapons;
        private float _subtitleUntil;
        private float _enteredAt;
        private float _bestDistance;
        private bool _routeViaReached;
        private bool _focusHeld;
        private bool _movementWasLocked;
        private bool _weaponsWereLocked;
        private bool _briefingHeld;
        private bool _briefingMovementWasLocked;
        private bool _briefingWeaponsWereLocked;
        private string _alert;
        private float _alertUntil;
        private float _exposure;

        public Camera ActiveCamera => _camera ? _camera.ActiveCamera : null;
        public bool IsCameraFocusActive => _focusHeld && _camera && _camera.IsMissionFocusActive;

        public void Configure(Transform marker, TMP_Text subtitle, TMP_Text route, AudioSource source,
            TMP_Text arrow = null)
        {
            waypointVisual = marker;
            radioSubtitleText = subtitle;
            routeText = route;
            routeArrowText = arrow;
            radioSource = source;
        }

        private void Awake()
        {
            _sequence = GetComponent<MissionSequenceController>();
            _mission = GetComponent<MissionManager>();
            _hud = FindAnyObjectByType<MissionHudController>();
            _player = FindAnyObjectByType<PlayerMotor>();
            if (_player)
            {
                _camera = _player.GetComponent<CameraModeController>();
                _weapons = _player.GetComponent<WeaponController>();
            }
            if (!radioSource) radioSource = GetComponent<AudioSource>();
            _sequence.PhaseEntered += OnPhaseEntered;
            _sequence.PhaseProgressed += OnPhaseProgressed;
            if (waypointVisual) waypointVisual.gameObject.SetActive(false);
            if (radioSubtitleText) radioSubtitleText.gameObject.SetActive(false);
            if (routeText) routeText.gameObject.SetActive(false);
            if (routeArrowText) routeArrowText.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_sequence)
            {
                _sequence.PhaseEntered -= OnPhaseEntered;
                _sequence.PhaseProgressed -= OnPhaseProgressed;
            }
            ReleaseFocus(_mission && _mission.State == MissionState.InProgress);
            ReleaseBriefing(_mission && _mission.State == MissionState.InProgress);
        }

        private void Update()
        {
            if (!_mission || _mission.State != MissionState.InProgress || !_sequence.IsRunning)
            {
                ReleaseFocus(false);
                ReleaseBriefing(false);
                if (waypointVisual) waypointVisual.gameObject.SetActive(false);
                if (radioSubtitleText) radioSubtitleText.gameObject.SetActive(false);
                if (routeText) routeText.gameObject.SetActive(false);
                if (routeArrowText) routeArrowText.gameObject.SetActive(false);
                return;
            }
            if (_briefingHeld)
            {
                float duration = radioSource && radioSource.clip ? radioSource.clip.length :
                    Mathf.Max(0.1f, _sequence.CurrentPhase.subtitleSeconds);
                if (Time.time - _enteredAt >= duration &&
                    (!radioSource || !radioSource.clip || !radioSource.isPlaying))
                    ReleaseBriefing(true);
            }
            if (_focusHeld && (!_camera || !_camera.IsMissionFocusActive)) ReleaseFocus(true);
            MissionPhase phase = _sequence.CurrentPhase;
            if (radioSubtitleText && radioSubtitleText.gameObject.activeSelf && Time.time >= _subtitleUntil)
                radioSubtitleText.gameObject.SetActive(false);
            UpdateRoute(phase);
            if (_alertUntil > Time.time && routeText)
            {
                routeText.text = _alert;
                routeText.color = Color.Lerp(new Color(1f, 0.8f, 0.2f), Color.red, _exposure);
            }
            else if (routeText) routeText.color = Color.white;
        }

        public void ShowThreat(float exposure, string message, float seconds = 0.25f)
        {
            _exposure = Mathf.Clamp01(exposure);
            _alert = message;
            _alertUntil = Time.time + seconds;
            if (routeText) routeText.gameObject.SetActive(true);
        }

        public void Announce(string message, float seconds = 4f)
        {
            if (!radioSubtitleText || string.IsNullOrWhiteSpace(message)) return;
            radioSubtitleText.text = message;
            radioSubtitleText.gameObject.SetActive(true);
            _subtitleUntil = Time.time + seconds;
        }

        /// <summary>Interrupts the radio with an urgent voice line plus its caption and
        /// an optional red route warning. Used by the single alarm coordinator.</summary>
        public void PlayAlert(AudioClip clip, string message, float seconds = 5f, string threatMessage = null)
        {
            if (clip && radioSource)
            {
                radioSource.Stop();
                radioSource.clip = clip;
                radioSource.Play();
                seconds = Mathf.Max(seconds, clip.length);
            }
            Announce(message, seconds);
            if (!string.IsNullOrEmpty(threatMessage))
                ShowThreat(0.75f, threatMessage, seconds);
        }

        private void OnPhaseEntered(MissionPhase phase, int index)
        {
            ReleaseFocus(true);
            ReleaseBriefing(true);
            _enteredAt = Time.time;
            _bestDistance = float.PositiveInfinity;
            _routeViaReached = false;
            if (phase.kind == MissionPhaseKind.Observe && phase.observationTarget && _camera && _player)
            {
                _movementWasLocked = _player.IsMovementLocked;
                _weaponsWereLocked = _weapons && _weapons.IsExternallyLocked;
                _player.SetMovementLocked(true);
                if (_weapons) _weapons.SetExternalLock(true);
                _focusHeld = true;
                _camera.SetMissionFocus(phase.observationTarget, phase.cameraFocusSeconds);
                if (!_camera.IsMissionFocusActive) ReleaseFocus(true);
            }
            if (radioSource)
            {
                radioSource.Stop();
                radioSource.clip = phase.radioClip;
                if (phase.radioClip) radioSource.Play();
            }
            if (phase.lockUntilRadioEnds && _player)
            {
                _briefingMovementWasLocked = _player.IsMovementLocked;
                _briefingWeaponsWereLocked = _weapons && _weapons.IsExternallyLocked;
                _player.SetMovementLocked(true);
                if (_weapons) _weapons.SetExternalLock(true);
                _briefingHeld = true;
            }
            if (radioSubtitleText) radioSubtitleText.gameObject.SetActive(false);
            Announce(phase.radioSubtitle,
                Mathf.Max(phase.subtitleSeconds, phase.radioClip ? phase.radioClip.length : 0f));
            UpdateWaypoint(phase);
            if (_hud) _hud.SetObjectivePhase(phase.objective, 0f);
        }

        private void OnPhaseProgressed(MissionPhase phase, float progress)
        {
            if (_hud) _hud.SetObjectivePhase(phase.objective, progress);
        }

        private void ReleaseFocus(bool restoreInput)
        {
            if (!_focusHeld) return;
            _focusHeld = false;
            if (_camera) _camera.ClearMissionFocus();
            if (restoreInput)
            {
                if (_player) _player.SetMovementLocked(_movementWasLocked);
                if (_weapons) _weapons.SetExternalLock(_weaponsWereLocked);
            }
        }

        private void ReleaseBriefing(bool restoreInput)
        {
            if (!_briefingHeld) return;
            _briefingHeld = false;
            if (!restoreInput || !_mission || _mission.State != MissionState.InProgress) return;
            if (_player) _player.SetMovementLocked(_briefingMovementWasLocked);
            if (_weapons) _weapons.SetExternalLock(_briefingWeaponsWereLocked);
        }

        private void UpdateWaypoint(MissionPhase phase)
        {
            if (!waypointVisual) return;
            if (phase.kind == MissionPhaseKind.DefeatTargets && !phase.location &&
                !phase.detonateAllMines &&
                _sequence.Mines &&
                _sequence.Mines.SelectedMine)
            {
                waypointVisual.gameObject.SetActive(true);
                waypointVisual.position = _sequence.Mines.SelectedMine.transform.position + Vector3.up * 0.9f;
                return;
            }
            bool show = phase.location && phase.kind != MissionPhaseKind.Observe &&
                phase.kind != MissionPhaseKind.ExternalStage;
            waypointVisual.gameObject.SetActive(show);
            if (show)
            {
                Transform destination = ResolveDestination(phase);
                waypointVisual.position = destination.position + Vector3.up * 2.2f;
            }
        }

        private Transform ResolveDestination(MissionPhase phase)
        {
            if (phase.routeVia && !_routeViaReached && _player)
            {
                if (MissionSequenceController.FlatDistance(_player.transform.position,
                    phase.routeVia.position) <= phase.routeViaRadius)
                    _routeViaReached = true;
                else return phase.routeVia;
            }
            if (phase.kind == MissionPhaseKind.PlantMines && phase.mineSites != null && _sequence.Mines)
                foreach (Transform site in phase.mineSites)
                    if (site && !_sequence.Mines.IsSiteFilled(site, phase.mineSiteRadius))
                        return site;
            return phase.location;
        }

        private void UpdateRoute(MissionPhase phase)
        {
            if (!routeText || !_player) return;
            if (phase.kind == MissionPhaseKind.DefeatTargets) UpdateWaypoint(phase);
            Transform destination = ResolveDestination(phase);
            if (!destination && phase.kind == MissionPhaseKind.Observe)
                destination = phase.observationTarget;
            if (!destination)
            {
                if (routeArrowText) routeArrowText.gameObject.SetActive(false);
                bool hasCombatHint = phase.kind == MissionPhaseKind.DefeatTargets &&
                    _sequence.Mines && _sequence.Mines.PlantedMineCount > 0;
                routeText.gameObject.SetActive(_alertUntil > Time.time || hasCombatHint);
                if (hasCombatHint && _alertUntil <= Time.time)
                    routeText.text = phase.detonateAllMines
                        ? "ÜÇ ARAÇ HİZALANINCA PATLAT TUŞUNA BAS"
                        : _sequence.Mines.SelectedMine
                            ? "BAKTIĞIN MAYIN SEÇİLİ · PATLAT TUŞUNA BAS"
                            : "PATLATMAK İÇİN KURULU BİR MAYINA BAK";
                return;
            }
            routeText.gameObject.SetActive(true);
            UpdateWaypoint(phase);
            float distance = MissionSequenceController.FlatDistance(_player.transform.position, destination.position);
            _bestDistance = Mathf.Min(_bestDistance, distance);
            if (_alertUntil > Time.time)
            {
                UpdateArrow(destination.position);
                return;
            }
            if (phase.kind == MissionPhaseKind.Observe && distance <= phase.radius + 1f)
            {
                if (routeArrowText) routeArrowText.gameObject.SetActive(false);
                routeText.text = IsCameraFocusActive ? "KULE IŞIKLARINI İZLE" : "KULEYE BAK · GÖZLEMİ TAMAMLA";
                return;
            }
            if (phase.kind == MissionPhaseKind.PlantMines && distance <= phase.mineSiteRadius)
            {
                if (routeArrowText) routeArrowText.gameObject.SetActive(false);
                int nextSite = _sequence.Mines ? _sequence.Mines.PlantedMineCount + 1 : 1;
                routeText.text = $"MAYIN {nextSite}/{phase.mineSites.Length} · İŞARETLİ NOKTAYA KUR";
                return;
            }
            if (distance <= Mathf.Max(phase.radius, 3f))
            {
                if (routeArrowText) routeArrowText.gameObject.SetActive(false);
                routeText.text = phase.kind == MissionPhaseKind.DefeatTargets
                    ? "MEVZİDESİN · DÜŞMANLARI DURDUR"
                    : "HEDEF NOKTASINDASIN";
                return;
            }
            string direction = UpdateArrow(destination.position);
            bool wrongWay = Time.time - _enteredAt > 4f && distance > _bestDistance + 8f;
            routeText.text = phase.kind == MissionPhaseKind.Observe
                ? $"GÖZLEM TAMAMLANMADI · GÖZLEM NOKTASI {direction} · {distance:0} m"
                : wrongWay
                ? $"ROTADAN UZAKLAŞTIN · {direction} · {distance:0} m"
                : phase.kind == MissionPhaseKind.DefeatTargets
                    ? $"DÜŞMAN MEVZİSİ · {direction} · {distance:0} m"
                    : $"HEDEF · {direction} · {distance:0} m";
        }

        private string UpdateArrow(Vector3 destination)
        {
            Camera view = ActiveCamera;
            if (routeArrowText) routeArrowText.gameObject.SetActive(view);
            if (!view) return "HEDEFİ BUL";
            Vector3 to = Vector3.ProjectOnPlane(destination - view.transform.position, Vector3.up).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            float ahead = Vector3.Dot(forward, to);
            float side = Vector3.Dot(Vector3.ProjectOnPlane(view.transform.right, Vector3.up), to);
            float angle = Mathf.Atan2(side, ahead) * Mathf.Rad2Deg;
            if (routeArrowText)
                routeArrowText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -angle);
            float absoluteAngle = Mathf.Abs(angle);
            if (absoluteAngle < 25f) return "DÜZ İLERİ";
            if (absoluteAngle >= 155f) return "GERİ DÖN";
            if (absoluteAngle < 70f) return angle > 0f ? "SAĞ ÖNDE" : "SOL ÖNDE";
            if (absoluteAngle < 115f) return angle > 0f ? "SAĞDA" : "SOLDA";
            return angle > 0f ? "SAĞ ARKADA" : "SOL ARKADA";
        }
    }
}
