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
        private bool _focusHeld;
        private bool _movementWasLocked;
        private bool _weaponsWereLocked;
        private string _alert;
        private float _alertUntil;
        private float _exposure;

        public Camera ActiveCamera => _camera ? _camera.ActiveCamera : null;
        public bool IsCameraFocusActive => _focusHeld && _camera && _camera.IsMissionFocusActive;

        public void Configure(Transform marker, TMP_Text subtitle, TMP_Text route, AudioSource source)
        {
            waypointVisual = marker;
            radioSubtitleText = subtitle;
            routeText = route;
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
        }

        private void OnDestroy()
        {
            if (_sequence)
            {
                _sequence.PhaseEntered -= OnPhaseEntered;
                _sequence.PhaseProgressed -= OnPhaseProgressed;
            }
            ReleaseFocus(_mission && _mission.State == MissionState.InProgress);
        }

        private void Update()
        {
            if (!_mission || _mission.State != MissionState.InProgress || !_sequence.IsRunning)
            {
                ReleaseFocus(false);
                if (waypointVisual) waypointVisual.gameObject.SetActive(false);
                if (radioSubtitleText) radioSubtitleText.gameObject.SetActive(false);
                if (routeText) routeText.gameObject.SetActive(false);
                return;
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

        public void ShowThreat(float exposure, string message)
        {
            _exposure = Mathf.Clamp01(exposure);
            _alert = message;
            _alertUntil = Time.time + 0.25f;
            if (routeText) routeText.gameObject.SetActive(true);
        }

        public void Announce(string message, float seconds = 4f)
        {
            if (!radioSubtitleText || string.IsNullOrWhiteSpace(message)) return;
            radioSubtitleText.text = message;
            radioSubtitleText.gameObject.SetActive(true);
            _subtitleUntil = Time.time + seconds;
        }

        private void OnPhaseEntered(MissionPhase phase, int index)
        {
            ReleaseFocus(true);
            _enteredAt = Time.time;
            _bestDistance = float.PositiveInfinity;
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

        private void UpdateWaypoint(MissionPhase phase)
        {
            if (!waypointVisual) return;
            if (phase.kind == MissionPhaseKind.DefeatTargets && _sequence.Mines &&
                _sequence.Mines.SelectedMine)
            {
                waypointVisual.gameObject.SetActive(true);
                waypointVisual.position = _sequence.Mines.SelectedMine.transform.position + Vector3.up * 0.9f;
                return;
            }
            bool show = phase.location && phase.kind != MissionPhaseKind.Observe &&
                phase.kind != MissionPhaseKind.DefeatTargets && phase.kind != MissionPhaseKind.ExternalStage;
            waypointVisual.gameObject.SetActive(show);
            if (show)
            {
                Transform destination = ResolveDestination(phase);
                waypointVisual.position = destination.position + Vector3.up * 2.2f;
            }
        }

        private Transform ResolveDestination(MissionPhase phase)
        {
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
                bool hasCombatHint = phase.kind == MissionPhaseKind.DefeatTargets &&
                    _sequence.Mines && _sequence.Mines.PlantedMineCount > 0;
                routeText.gameObject.SetActive(_alertUntil > Time.time || hasCombatHint);
                if (hasCombatHint && _alertUntil <= Time.time)
                {
                    routeText.text = _sequence.Mines.SelectedMine
                        ? "BAKTIĞIN MAYIN SEÇİLİ · PATLAT TUŞUNA BAS"
                        : "PATLATMAK İÇİN KURULU BİR MAYINA BAK";
                }
                return;
            }
            routeText.gameObject.SetActive(true);
            UpdateWaypoint(phase);
            float distance = MissionSequenceController.FlatDistance(_player.transform.position, destination.position);
            _bestDistance = Mathf.Min(_bestDistance, distance);
            if (_alertUntil > Time.time) return;
            if (phase.kind == MissionPhaseKind.Observe && distance <= phase.radius + 1f)
            {
                routeText.text = IsCameraFocusActive ? "KONVOYU İNCELE" : "KONVOYA BAKIŞINI TUT";
                return;
            }
            string direction = DirectionHint(destination.position);
            bool wrongWay = Time.time - _enteredAt > 4f && distance > _bestDistance + 8f;
            routeText.text = wrongWay
                ? $"YANLIŞ YÖN · HEDEF {direction} · {distance:0} m"
                : $"HEDEF {direction} · {distance:0} m";
        }

        private string DirectionHint(Vector3 destination)
        {
            Camera view = ActiveCamera;
            if (!view) return "İLERİDE";
            Vector3 to = Vector3.ProjectOnPlane(destination - view.transform.position, Vector3.up).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            float ahead = Vector3.Dot(forward, to);
            if (ahead < -0.5f) return "ARKANDA";
            float side = Vector3.Dot(view.transform.right, to);
            if (side > 0.3f) return "SAĞDA";
            if (side < -0.3f) return "SOLDA";
            return "ÖNÜNDE";
        }
    }
}
