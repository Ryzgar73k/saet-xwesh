using FpsGame.Weapons;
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
        private MobileTacticalFPS.Combat.HealthComponent _playerHealth;
        private CameraModeController _camera;
        private WeaponController _weapons;
        private WeaponSwitcher _weaponSwitcher;
        private ConvoyEncounterController _encounter;
        private float _subtitleUntil;
        private float _enteredAt;
        private float _destinationEnteredAt;
        private float _bestDistance;
        private Transform _lastDestination;
        private bool _routeViaReached;
        private bool _focusHeld;
        private bool _briefingHeld;
        private bool _radioPausedByModal;
        private string _alert;
        private float _alertUntil;
        private float _exposure;
        private float _nextReconScanAt;
        private FpsGame.Gameplay.TowerSearchlight[] _reconTowers;
        private FpsGame.Gameplay.ConvoyVehicle[] _reconVehicles;
        private MobileTacticalFPS.Gameplay.AirTarget[] _reconAirTargets;

        private sealed class ReconTag
        {
            public Transform Target;
            public GameObject Marker;
            public TextMeshPro Label;
            public float HeightOffset;
            public bool IsVehicle;
        }

        private readonly System.Collections.Generic.List<ReconTag> _reconTags = new System.Collections.Generic.List<ReconTag>();
        private readonly System.Collections.Generic.HashSet<Transform> _taggedTargets = new System.Collections.Generic.HashSet<Transform>();

        public int TaggedReconCount => _taggedTargets.Count;
        public int ActiveReconMarkerCount => _reconTags.Count;

        public Camera ActiveCamera => _camera ? _camera.ActiveCamera : null;
        public bool IsCameraFocusActive => _focusHeld && _camera && _camera.IsMissionFocusActive;
        public bool IsBriefingHeld => _briefingHeld;
        public float ElapsedInCurrentPhase => Mathf.Max(0f, Time.time - _enteredAt);
        public bool IsRadioPlaying => radioSource && radioSource.isPlaying;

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
            _encounter = GetComponent<ConvoyEncounterController>();
            _hud = FindAnyObjectByType<MissionHudController>();
            _player = FindAnyObjectByType<PlayerMotor>();
            if (_player)
            {
                _playerHealth = _player.GetComponent<MobileTacticalFPS.Combat.HealthComponent>();
                _camera = _player.GetComponent<CameraModeController>();
                _weapons = _player.GetComponent<WeaponController>();
                _weaponSwitcher = _player.GetComponent<WeaponSwitcher>();
            }
            if (!radioSource) radioSource = GetComponent<AudioSource>();
            _sequence.PhaseEntered += OnPhaseEntered;
            _sequence.PhaseProgressed += OnPhaseProgressed;
            if (waypointVisual) waypointVisual.gameObject.SetActive(false);
            SetSubtitleVisible(false);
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
            ClearReconTags();
        }

        private void Update()
        {
            if (!_mission || _mission.State != MissionState.InProgress || !_sequence.IsRunning)
            {
                ReleaseFocus(false);
                ReleaseBriefing(false);
                if (radioSource && radioSource.isPlaying) radioSource.Stop();
                if (waypointVisual) waypointVisual.gameObject.SetActive(false);
                SetSubtitleVisible(false);
                if (routeText) routeText.gameObject.SetActive(false);
                if (routeArrowText) routeArrowText.gameObject.SetActive(false);
                ClearReconTags();
                return;
            }
            bool paused = SettingsPanelController.AnyModalOpen || Time.timeScale <= 0.0001f;
            if (radioSource)
            {
                if (paused && radioSource.isPlaying)
                {
                    radioSource.Pause();
                    _radioPausedByModal = true;
                }
                else if (!paused && _radioPausedByModal)
                {
                    radioSource.UnPause();
                    _radioPausedByModal = false;
                }
            }
            if (paused) return;
            if (_briefingHeld)
            {
                float duration = radioSource && radioSource.clip ? radioSource.clip.length :
                    Mathf.Max(0.1f, _sequence.CurrentPhase.subtitleSeconds);
                if (Time.time - _enteredAt >= duration &&
                    (!radioSource || !radioSource.clip || !radioSource.isPlaying))
                    ReleaseBriefing(true);
            }
            if (_focusHeld && (!_camera || !_camera.IsMissionFocusActive)) ReleaseFocus(true);
            UpdateReconSystem();
            MissionPhase phase = _sequence.CurrentPhase;
            if (IsSubtitleVisible() && Time.time >= _subtitleUntil)
                SetSubtitleVisible(false);
            UpdateRoute(phase);
            if (_briefingHeld && _alertUntil <= Time.time && routeText)
            {
                routeText.gameObject.SetActive(true);
                routeText.text = "TELSİZ DİNLENİYOR...";
                routeText.color = new Color(0.95f, 0.85f, 0.45f);
                if (routeArrowText) routeArrowText.gameObject.SetActive(false);
                return;
            }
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
            SetSubtitleVisible(true);
            _subtitleUntil = Time.time + seconds;
        }

        private bool IsSubtitleVisible()
        {
            if (!radioSubtitleText) return false;
            Transform p = radioSubtitleText.transform.parent;
            if (p && p.name == "RadioSubtitle") return p.gameObject.activeSelf;
            return radioSubtitleText.gameObject.activeSelf;
        }

        private void SetSubtitleVisible(bool visible)
        {
            if (!radioSubtitleText) return;
            Transform p = radioSubtitleText.transform.parent;
            if (p && p.name == "RadioSubtitle")
            {
                if (radioSubtitleText.gameObject.activeSelf != visible)
                    radioSubtitleText.gameObject.SetActive(visible);
                if (p.gameObject.activeSelf != visible)
                    p.gameObject.SetActive(visible);
            }
            else if (radioSubtitleText.gameObject.activeSelf != visible)
            {
                radioSubtitleText.gameObject.SetActive(visible);
            }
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
            ReleaseFocus(false);
            ReleaseBriefing(false);
            _enteredAt = Time.time;
            _destinationEnteredAt = Time.time;
            _bestDistance = float.PositiveInfinity;
            _lastDestination = null;
            _routeViaReached = false;
            _radioPausedByModal = false;
            bool suppressRadio = _sequence.ConsumeSuppressNextRadio();
            bool deferAmbushRadio = phase.kind == MissionPhaseKind.DefeatTargets && phase.detonateAllMines &&
                _encounter && !_encounter.IsLeadVehicleNearMineLine(-6f);
            if (phase.kind == MissionPhaseKind.Observe && phase.cameraFocusSeconds > 0f &&
                phase.observationTarget && _camera && _player)
            {
                _focusHeld = true;
                _camera.SetMissionFocus(phase.observationTarget, phase.cameraFocusSeconds);
                if (!_camera.IsMissionFocusActive) _focusHeld = false;
            }
            if (!suppressRadio && !deferAmbushRadio)
            {
                if (radioSource)
                {
                    radioSource.Stop();
                    radioSource.clip = phase.radioClip;
                    if (phase.radioClip)
                    {
                        MobileTacticalFPS.Audio.ProceduralCombatAudio.PlayRadioSquelch();
                        radioSource.Play();
                    }
                }
                SetSubtitleVisible(false);
                Announce(phase.radioSubtitle,
                    Mathf.Max(phase.subtitleSeconds, phase.radioClip ? phase.radioClip.length : 0f));
            }
            if (phase.lockUntilRadioEnds && _player && !suppressRadio && !deferAmbushRadio)
            {
                _briefingHeld = true;
            }
            ApplyCombinedInputLock();
            // Auto-switch off an empty detonator when infantry combat begins (Phase 6+).
            if (phase.kind == MissionPhaseKind.DefeatTargets && !phase.detonateAllMines &&
                _sequence.Mines && _sequence.Mines.IsMineEquipped &&
                _sequence.Mines.RemainingMines == 0 && _sequence.Mines.PlantedMineCount == 0 &&
                _weaponSwitcher)
            {
                for (int w = 0; w < _weaponSwitcher.Weapons.Count; w++)
                {
                    WeaponItem item = _weaponSwitcher.Weapons[w];
                    if (item && item.Data && item.Data.archetype == WeaponArchetype.Hitscan)
                    {
                        _weaponSwitcher.EquipByIndex(w);
                        break;
                    }
                }
            }
            UpdateWaypoint(phase);
            if (_sequence.PhaseIndex >= 6 && phase.kind != MissionPhaseKind.Observe)
                ClearReconTags();
            if (index > 0)
                MobileTacticalFPS.Audio.ProceduralCombatAudio.PlayPhaseBannerChime();
            if (_hud) _hud.SetObjectivePhase(phase.objective, 0f);
        }

        private void UpdateReconSystem()
        {
            if (!_sequence || !_sequence.IsRunning || (_sequence.PhaseIndex >= 6 && _sequence.CurrentPhase?.kind != MissionPhaseKind.Observe))
            {
                if (_reconTags.Count > 0) ClearReconTags();
                return;
            }

            Camera cam = ActiveCamera;
            if (_sequence.CurrentPhase != null && _sequence.CurrentPhase.kind == MissionPhaseKind.Observe && cam && Time.time >= _nextReconScanAt)
            {
                _nextReconScanAt = Time.time + 0.12f;
                if (_reconTowers == null)
                    _reconTowers = FindObjectsByType<FpsGame.Gameplay.TowerSearchlight>(FindObjectsInactive.Exclude);
                if (_reconVehicles == null)
                    _reconVehicles = FindObjectsByType<FpsGame.Gameplay.ConvoyVehicle>(FindObjectsInactive.Exclude);
                if (_reconAirTargets == null)
                    _reconAirTargets = FindObjectsByType<MobileTacticalFPS.Gameplay.AirTarget>(FindObjectsInactive.Exclude);

                if (_reconTowers != null)
                {
                    foreach (FpsGame.Gameplay.TowerSearchlight tower in _reconTowers)
                    {
                        if (!tower || _taggedTargets.Contains(tower.transform)) continue;
                        if (IsInReconView(cam, tower.transform.position, 28f, 200f))
                        {
                            string label = tower.name.EndsWith("A") ? "◆ KULE A" : (tower.name.EndsWith("B") ? "◆ KULE B" : "◆ KULE");
                            TryTagReconTarget(tower.transform, label, 1.85f, false);
                        }
                    }
                }
                if (_reconVehicles != null)
                {
                    int idx = 1;
                    foreach (FpsGame.Gameplay.ConvoyVehicle v in _reconVehicles)
                    {
                        int number = idx++;
                        if (!v || v.IsDefeated || v.HasEscaped || _taggedTargets.Contains(v.transform)) continue;
                        if (IsInReconView(cam, v.transform.position + Vector3.up * 1.4f, 28f, 200f))
                            TryTagReconTarget(v.transform, $"◆ KONVOY {number}", 3.2f, true);
                    }
                }
                if (_reconAirTargets != null)
                {
                    foreach (MobileTacticalFPS.Gameplay.AirTarget air in _reconAirTargets)
                    {
                        if (!air || air.IsDefeated || air.HasEscaped || _taggedTargets.Contains(air.transform)) continue;
                        if (IsInReconView(cam, air.transform.position, 32f, 360f))
                        {
                            string airLabel = string.IsNullOrWhiteSpace(air.TargetDisplayName)
                                ? "◆ HAVA HEDEFİ"
                                : "◆ " + air.TargetDisplayName.ToUpperInvariant();
                            TryTagReconTarget(air.transform, airLabel, 2.8f, false);
                        }
                    }
                }
            }

            for (int i = _reconTags.Count - 1; i >= 0; i--)
            {
                ReconTag tag = _reconTags[i];
                if (!tag.Target || !tag.Marker)
                {
                    if (tag.Marker) Destroy(tag.Marker);
                    _reconTags.RemoveAt(i);
                    continue;
                }
                if (tag.IsVehicle)
                {
                    var cv = tag.Target.GetComponent<FpsGame.Gameplay.ConvoyVehicle>();
                    if (cv && (cv.IsDefeated || cv.HasEscaped))
                    {
                        Destroy(tag.Marker);
                        _reconTags.RemoveAt(i);
                        continue;
                    }
                }
                else
                {
                    var air = tag.Target.GetComponent<MobileTacticalFPS.Gameplay.AirTarget>();
                    if (air && (air.IsDefeated || air.HasEscaped))
                    {
                        Destroy(tag.Marker);
                        _reconTags.RemoveAt(i);
                        continue;
                    }
                }
                Vector3 pos = tag.Target.position + Vector3.up * tag.HeightOffset;
                tag.Marker.transform.position = pos;
                if (cam)
                {
                    Vector3 toCam = pos - cam.transform.position;
                    float dist = toCam.magnitude;
                    if (dist > 0.1f)
                        tag.Marker.transform.rotation = Quaternion.LookRotation(toCam);
                    float scale = Mathf.Clamp(dist * 0.022f, 0.55f, 2.2f);
                    tag.Marker.transform.localScale = Vector3.one * scale;
                }
            }
        }

        private static bool IsInReconView(Camera cam, Vector3 worldPos, float maxAngleDeg, float maxRange)
        {
            Vector3 to = worldPos - cam.transform.position;
            float dist = to.magnitude;
            if (dist < 1f || dist > maxRange) return false;
            return Vector3.Angle(cam.transform.forward, to / dist) <= maxAngleDeg;
        }

        public bool TryTagReconTarget(Transform target, string label, float heightOffset, bool isVehicle)
        {
            if (!target || _taggedTargets.Contains(target) || _reconTags.Count >= 5) return false;
            _taggedTargets.Add(target);

            GameObject go = new GameObject("ReconTag_" + target.name);
            go.transform.position = target.position + Vector3.up * heightOffset;
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            if (radioSubtitleText && radioSubtitleText.font) tmp.font = radioSubtitleText.font;
            tmp.text = label;
            tmp.fontSize = 3.8f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(6f, 1.4f);
            tmp.color = isVehicle ? new Color(1f, 0.78f, 0.24f, 0.92f) : new Color(0.45f, 0.92f, 1f, 0.92f);
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color(0f, 0f, 0f, 0.85f);

            _reconTags.Add(new ReconTag
            {
                Target = target,
                Marker = go,
                Label = tmp,
                HeightOffset = heightOffset,
                IsVehicle = isVehicle
            });
            MobileTacticalFPS.Audio.ProceduralCombatAudio.PlayReconPing();
            return true;
        }

        public void ClearReconTags()
        {
            for (int i = 0; i < _reconTags.Count; i++)
                if (_reconTags[i].Marker) Destroy(_reconTags[i].Marker);
            _reconTags.Clear();
            _taggedTargets.Clear();
        }

        private void ApplyCombinedInputLock()
        {
            if (_player && !_playerHealth)
                _playerHealth = _player.GetComponent<MobileTacticalFPS.Combat.HealthComponent>();
            bool dead = _playerHealth && _playerHealth.IsDead;
            bool locked = _focusHeld || _briefingHeld || dead;
            if (EmplacementWeapon.ActiveMounted)
            {
                EmplacementWeapon.ActiveMounted.SetExternalFireLock(locked);
                if (_player) _player.SetMovementLocked(true);
                if (_weapons) _weapons.SetExternalLock(true);
                return;
            }
            if (_player) _player.SetMovementLocked(locked);
            if (_weapons) _weapons.SetExternalLock(locked);
        }

        private void ReleaseFocus(bool restoreInput)
        {
            if (!_focusHeld) return;
            _focusHeld = false;
            if (_camera) _camera.ClearMissionFocus();
            if (restoreInput) ApplyCombinedInputLock();
        }

        private void ReleaseBriefing(bool restoreInput)
        {
            if (!_briefingHeld) return;
            _briefingHeld = false;
            if (restoreInput) ApplyCombinedInputLock();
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
                Vector3 pp = _player.transform.position;
                bool closeToVia = MissionSequenceController.FlatDistance(pp, phase.routeVia.position) <= phase.routeViaRadius;
                bool closerToDest = phase.location && MissionSequenceController.FlatDistance(pp, phase.location.position) < MissionSequenceController.FlatDistance(pp, phase.routeVia.position);
                bool alreadySouthOfWall = pp.z <= 6.5f && pp.x >= -20f && pp.x <= 46f;
                if (closeToVia || closerToDest || alreadySouthOfWall)
                    _routeViaReached = true;
                else return phase.routeVia;
            }
            if (phase.kind == MissionPhaseKind.PlantMines && phase.mineSites != null && _sequence.Mines)
                foreach (Transform site in phase.mineSites)
                    if (site && !_sequence.Mines.IsSiteFilled(site, phase.mineSiteRadius))
                        return site;
            if (phase.kind == MissionPhaseKind.DefeatTargets && !phase.detonateAllMines &&
                phase.targets != null && _player)
            {
                Transform nearest = null;
                float best = float.PositiveInfinity;
                foreach (MonoBehaviour b in phase.targets)
                {
                    if (!b || !(b is IMissionTarget t) || t.IsDefeated) continue;
                    float d = MissionSequenceController.FlatDistance(_player.transform.position, b.transform.position);
                    if (d < best) { best = d; nearest = b.transform; }
                }
                if (nearest) return nearest;
            }
            return phase.location;
        }

        private void OnPhaseProgressed(MissionPhase phase, float progress)
        {
            if (_hud) _hud.SetObjectivePhase(phase.objective, progress);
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
                {
                    if (phase.detonateAllMines)
                    {
                        Transform[] sites = GetPlantSites();
                        int aligned = _encounter && sites != null
                            ? _encounter.CountAlignedVehiclesOverSites(sites, 6f) : 0;
                        int total = sites != null && sites.Length > 0 ? sites.Length : 3;
                        bool near = _encounter && _encounter.IsLeadVehicleNearMineLine(-6f);
                        routeText.text = !near
                            ? "KONVOYU BEKLE · HİZALANINCA [F / SOL TIK] PATLAT"
                            : aligned >= total
                                ? $"3/{total} ARAÇ HİZALI · [F / SOL TIK] PATLAT!"
                                : $"ARAÇ HİZALAMA {aligned}/{total} · [F / SOL TIK] PATLAT";
                    }
                    else
                    {
                        routeText.text = _sequence.Mines.SelectedMine
                            ? "BAKTIĞIN MAYIN SEÇİLİ · [F / SAĞ TIK] PATLAT"
                            : "PATLATMAK İÇİN KURULU BİR MAYINA BAK";
                    }
                }
                return;
            }
            routeText.gameObject.SetActive(true);
            UpdateWaypoint(phase);
            float distance = MissionSequenceController.FlatDistance(_player.transform.position, destination.position);
            if (destination != _lastDestination)
            {
                _lastDestination = destination;
                _bestDistance = distance;
                _destinationEnteredAt = Time.time;
            }
            _bestDistance = Mathf.Min(_bestDistance, distance);
            if (_alertUntil > Time.time)
            {
                if (routeArrowText) routeArrowText.gameObject.SetActive(false);
                return;
            }
            if (phase.kind == MissionPhaseKind.Observe &&
                (distance <= phase.radius + 3.5f ||
                 (_player.transform.position.x >= -48f && _player.transform.position.x <= -18f &&
                  _player.transform.position.z >= 2f && _player.transform.position.z <= 12f)))
            {
                if (routeArrowText) routeArrowText.gameObject.SetActive(false);
                routeText.text = IsCameraFocusActive
                    ? "KEŞİF: KULELER VE MAYIN HATTI İZLENİYOR..."
                    : "MAYIN HATTINA BAKARAK İLERLE";
                return;
            }
            if (phase.kind == MissionPhaseKind.PlantMines && distance <= phase.mineSiteRadius)
            {
                if (routeArrowText) routeArrowText.gameObject.SetActive(false);
                int totalSites = phase.mineSites != null ? phase.mineSites.Length : Mathf.Max(1, phase.requiredMines);
                int nextSite = _sequence.Mines ? Mathf.Min(_sequence.Mines.PlantedMineCount + 1, totalSites) : 1;
                bool mineEquipped = _sequence.Mines && _sequence.Mines.IsMineEquipped;
                string hint = !mineEquipped
                    ? "[1] MAYIN SEÇ"
                    : Application.isMobilePlatform ? "ATEŞ TUŞUYLA KUR" : "[SOL TIK / E] KUR";
                routeText.text = $"MAYIN {nextSite}/{totalSites} · {hint}";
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
            bool escapingThreat = _encounter != null && (_encounter.Detection01 > 0.1f || _alertUntil > Time.time);
            bool wrongWay = !escapingThreat && Time.time - _destinationEnteredAt > 4f && distance > _bestDistance + 8f;
            routeText.text = phase.kind == MissionPhaseKind.Observe
                ? $"GÖZLEM TAMAMLANMADI · GÖZLEM NOKTASI {direction} · {distance:0} m"
                : wrongWay
                ? $"ROTADAN UZAKLAŞTIN · {direction} · {distance:0} m"
                : phase.kind == MissionPhaseKind.DefeatTargets
                    ? $"DÜŞMAN · {direction} · {distance:0} m"
                    : $"HEDEF · {direction} · {distance:0} m";
        }

        private Transform[] GetPlantSites()
        {
            if (!_sequence || _sequence.Phases == null) return null;
            foreach (MissionPhase p in _sequence.Phases)
                if (p.kind == MissionPhaseKind.PlantMines && p.mineSites != null && p.mineSites.Length > 0)
                    return p.mineSites;
            return null;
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
