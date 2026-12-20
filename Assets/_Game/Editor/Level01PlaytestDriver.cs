#if UNITY_EDITOR
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using FpsGame.Gameplay;
using FpsGame.Weapons;
using UnityEditor;
using UnityEngine;

namespace MobileTacticalFPS.Editor
{
    /// <summary>Drives the real desktop input path through Level 01's approach.</summary>
    public static class Level01PlaytestDriver
    {
        private static readonly Vector3[] Route =
        {
            new Vector3(-130f, 0f, -65f),
            new Vector3(-112f, 0f, -54f),
            Level01FullRebuildBuilder.Approach,
            new Vector3(-75f, 0f, -34f),
            new Vector3(-55f, 0f, -24f),
            new Vector3(-37f, 0f, -13f),
            Level01FullRebuildBuilder.Lookout
        };

        private static PlayerMotor _player;
        private static CameraModeController _camera;
        private static MissionSequenceController _sequence;
        private static float _started;
        private static int _point;
        public static string Report { get; private set; } = "Not run";
        public static bool Running { get; private set; }
        public static string AmbushReport { get; private set; } = "Not run";
        private static bool _ambushRunning;
        private static bool _detonationSent;
        private static float _ambushStarted;
        private static ConvoyVehicle[] _vehicles;
        private static MinePlantingController _mines;
        public static string CombatReport { get; private set; } = "Not run";
        private static bool _combatRunning;
        private static float _combatStarted;
        private static WeaponController _weapon;
        private static MissionManager _mission;
        private static EnemySoldierAI[] _soldiers;
        public static string ExtractionReport { get; private set; } = "Not run";
        private static bool _extractRunning;
        private static float _extractStarted;
        private static int _extractPoint;
        private static readonly Vector3[] ExtractionRoute =
        {
            new Vector3(52f, 0f, -8f),
            new Vector3(52f, 0f, -14f),
            new Vector3(61f, 0f, -13f),
            new Vector3(64f, 0f, -20f),
            new Vector3(82f, 0f, -19f),
            new Vector3(85f, 0f, -34f),
            new Vector3(101f, 0f, -34f),
            Level01FullRebuildBuilder.Extraction
        };
        public static string MineRouteReport { get; private set; } = "Not run";
        private static bool _mineRouteRunning;
        private static float _mineRouteStarted;
        private static int _mineRoutePoint;
        private static int _plantRequestedAtPoint;
        private static float _plantRequestedAt;
        private static readonly Vector3[] MineRoute =
        {
            new Vector3(-26f, 0f, 9f),
            new Vector3(0f, 0f, 16.5f),
            new Vector3(20f, 0f, 16.5f),
            new Vector3(40f, 0f, 16.5f),
            new Vector3(40f, 0f, 3.5f),
            Level01FullRebuildBuilder.Cover
        };

        [MenuItem("MobileTacticalFPS/Level 01/Test Real Input Mine Route")]
        public static void StartMineRoute()
        {
            StopMineRoute();
            _sequence = Object.FindAnyObjectByType<MissionSequenceController>();
            _player = Object.FindAnyObjectByType<PlayerMotor>();
            _camera = _player ? _player.GetComponent<CameraModeController>() : null;
            _mines = _player ? _player.GetComponent<MinePlantingController>() : null;
            if (!EditorApplication.isPlaying || !_sequence || _sequence.PhaseIndex != 3 ||
                !_player || !_camera || !_mines)
            {
                MineRouteReport = "FAIL: Start at the mine placement phase.";
                return;
            }
            WeaponSwitcher switcher = _player.GetComponent<WeaponSwitcher>();
            if (switcher) switcher.EquipBySlot(1);
            _mineRoutePoint = 0;
            _plantRequestedAtPoint = 0;
            _mineRouteStarted = Time.realtimeSinceStartup;
            _mineRouteRunning = true;
            MineRouteReport = "RUNNING";
            DesktopInputSource.AutomationBypassFocus = true;
            EditorApplication.update += TickMineRoute;
        }

        private static void TickMineRoute()
        {
            if (!_mineRouteRunning || !EditorApplication.isPlaying || !_player || !_sequence)
            {
                FinishMineRoute("FAIL: Play Mode ended during mine route.");
                return;
            }
            if (Time.realtimeSinceStartup - _mineRouteStarted > 90f)
            {
                FinishMineRoute("FAIL: Mine route timed out at " + _player.transform.position +
                    "; point=" + _mineRoutePoint + "; phase=" + _sequence.PhaseIndex);
                return;
            }
            if (_sequence.PhaseIndex >= 5)
            {
                FinishMineRoute(_mines.PlantedMineCount == 3
                    ? "PASS: Walked three mine sites and cover by real movement in " +
                      (Time.realtimeSinceStartup - _mineRouteStarted).ToString("F1") + " s."
                    : "FAIL: Reached convoy phase without three mines.");
                return;
            }
            if (_sequence.PhaseIndex < 3)
            {
                FinishMineRoute("FAIL: Left mine placement unexpectedly.");
                return;
            }
            Vector3 delta = MineRoute[_mineRoutePoint] - _player.transform.position;
            delta.y = 0f;
            if (delta.magnitude < 2.2f)
            {
                if (_mineRoutePoint >= 1 && _mineRoutePoint <= 3 &&
                    _mines.PlantedMineCount < _mineRoutePoint)
                {
                    if (_plantRequestedAtPoint != _mineRoutePoint)
                    {
                        _plantRequestedAtPoint = _mineRoutePoint;
                        _plantRequestedAt = Time.realtimeSinceStartup;
                        DesktopInputSource.Automation = new DesktopInputSource.AutomationState
                        {
                            enabled = true, firePressed = true
                        };
                    }
                    else if (Time.realtimeSinceStartup - _plantRequestedAt > 3f)
                        FinishMineRoute("FAIL: Fire input did not plant mine " +
                            _mineRoutePoint + " at " + _player.transform.position);
                    return;
                }
                if (_mineRoutePoint < MineRoute.Length - 1) _mineRoutePoint++;
                delta = MineRoute[_mineRoutePoint] - _player.transform.position;
                delta.y = 0f;
            }
            _camera.SetRotation(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 0f);
            Drive(new Vector2(0f, 1f), true);
        }

        private static void FinishMineRoute(string report)
        {
            MineRouteReport = report;
            StopMineRoute();
            Debug.Log("[Level01Playtest] " + report);
        }

        private static void StopMineRoute()
        {
            EditorApplication.update -= TickMineRoute;
            _mineRouteRunning = false;
            DesktopInputSource.Automation = default;
            DesktopInputSource.AutomationBypassFocus = false;
        }

        [MenuItem("MobileTacticalFPS/Level 01/Test Real Input Approach")]
        public static void Start()
        {
            StopInput();
            if (!EditorApplication.isPlaying)
            {
                Report = "FAIL: Enter Play Mode first.";
                return;
            }
            _player = Object.FindAnyObjectByType<PlayerMotor>();
            _camera = _player ? _player.GetComponent<CameraModeController>() : null;
            _sequence = Object.FindAnyObjectByType<MissionSequenceController>();
            if (!_player || !_camera || !_sequence)
            {
                Report = "FAIL: Player, camera or sequence missing.";
                return;
            }
            _point = 0;
            _started = Time.realtimeSinceStartup;
            Running = true;
            Report = "RUNNING";
            DesktopInputSource.AutomationBypassFocus = true;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (!Running || !EditorApplication.isPlaying || !_player || !_sequence)
            {
                Finish("FAIL: Play Mode or mission ended unexpectedly.");
                return;
            }
            if (Time.realtimeSinceStartup - _started > 100f)
            {
                Finish("FAIL: Approach timeout at " + _player.transform.position);
                return;
            }
            if (_player.IsMovementLocked)
            {
                Drive(Vector2.zero, false);
                return;
            }
            Vector3 delta = Route[_point] - _player.transform.position;
            delta.y = 0f;
            if (delta.magnitude < 2.4f)
            {
                _point++;
                if (_point == Route.Length)
                {
                    Finish(_sequence.PhaseIndex >= 2
                        ? "PASS: Reached lookout by real input in " +
                          (Time.realtimeSinceStartup - _started).ToString("F1") + " s; phase=" + _sequence.PhaseIndex
                        : "FAIL: At lookout but mission phase is " + _sequence.PhaseIndex);
                    return;
                }
                delta = Route[_point] - _player.transform.position;
                delta.y = 0f;
            }
            _camera.SetRotation(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 0f);
            Drive(new Vector2(0f, 1f), true);
        }

        private static void Drive(Vector2 move, bool sprint)
        {
            DesktopInputSource.Automation = new DesktopInputSource.AutomationState
            {
                enabled = true, move = move, sprint = sprint
            };
        }

        private static void Finish(string report)
        {
            Report = report;
            StopInput();
            Debug.Log("[Level01Playtest] " + report);
        }

        private static void StopInput()
        {
            EditorApplication.update -= Tick;
            Running = false;
            DesktopInputSource.Automation = default;
            DesktopInputSource.AutomationBypassFocus = false;
        }

        [MenuItem("MobileTacticalFPS/Level 01/Test Timed Three-Mine Ambush")]
        public static void StartAmbush()
        {
            StopAmbush();
            _sequence = Object.FindAnyObjectByType<MissionSequenceController>();
            _player = Object.FindAnyObjectByType<PlayerMotor>();
            _mines = _player ? _player.GetComponent<MinePlantingController>() : null;
            CharacterController cc = _player ? _player.GetComponent<CharacterController>() : null;
            if (!EditorApplication.isPlaying || !_sequence ||
                (_sequence.PhaseIndex != 3 && _sequence.PhaseIndex != 5) ||
                !_player || !_mines || !cc)
            {
                AmbushReport = "FAIL: Start at mine placement or convoy phase in Play Mode.";
                return;
            }
            if (_sequence.PhaseIndex == 3)
            {
                WeaponSwitcher switcher = _player.GetComponent<WeaponSwitcher>();
                if (switcher && !_mines.IsMineEquipped) switcher.EquipBySlot(1);
                Time.timeScale = 0f;
                for (int i = 0; i < Level01FullRebuildBuilder.Sites.Length; i++)
                {
                    Vector3 site = Level01FullRebuildBuilder.Sites[i];
                    cc.enabled = false;
                    _player.transform.position = new Vector3(site.x, 0.3f, site.z - 3f);
                    cc.enabled = true;
                    cc.Move(Vector3.down * 0.4f);
                    Physics.SyncTransforms();
                    if (!_mines.TryPlantMine())
                    {
                        AmbushReport = "FAIL: Mine " + (i + 1) + " could not be planted at " + site;
                        Time.timeScale = 1f;
                        return;
                    }
                }
                cc.enabled = false;
                _player.transform.position = Level01FullRebuildBuilder.OnGround(Level01FullRebuildBuilder.Cover, 0.3f);
                cc.enabled = true;
                cc.Move(Vector3.down * 0.4f);
            }
            else if (_mines.PlantedMineCount != 3)
            {
                AmbushReport = "FAIL: Three mines must be planted before resuming the convoy phase.";
                return;
            }
            _vehicles = Object.FindObjectsByType<ConvoyVehicle>();
            if (_vehicles.Length != 3)
            {
                AmbushReport = "FAIL: Expected three convoy vehicles.";
                Time.timeScale = 1f;
                return;
            }
            _detonationSent = false;
            _ambushStarted = Time.realtimeSinceStartup;
            _ambushRunning = true;
            AmbushReport = "RUNNING";
            DesktopInputSource.AutomationBypassFocus = true;
            Time.timeScale = 1f;
            EditorApplication.update += TickAmbush;
        }

        private static void TickAmbush()
        {
            if (!_ambushRunning || !EditorApplication.isPlaying || !_sequence || !_player)
            {
                FinishAmbush("FAIL: Play Mode or mission ended during ambush.");
                return;
            }
            if (Time.realtimeSinceStartup - _ambushStarted > 90f)
            {
                FinishAmbush("FAIL: No three-vehicle timing window within 90 seconds; " + CarPositions());
                return;
            }
            if (_detonationSent)
            {
                int defeated = 0;
                foreach (ConvoyVehicle vehicle in _vehicles)
                    if (vehicle && vehicle.IsDefeated) defeated++;
                if (defeated == 3)
                    FinishAmbush("PASS: One detonation defeated all three vehicles; phase=" + _sequence.PhaseIndex);
                else if (_sequence.PhaseIndex > 5 || _vehicles[0].HasEscaped ||
                         _vehicles[1].HasEscaped || _vehicles[2].HasEscaped)
                    FinishAmbush("FAIL: Only " + defeated + "/3 vehicles defeated; " + CarPositions());
                return;
            }
            if (_sequence.PhaseIndex < 5) return;
            if (_sequence.PhaseIndex > 5)
            {
                FinishAmbush("FAIL: Convoy phase was skipped; phase=" + _sequence.PhaseIndex);
                return;
            }
            bool aligned = true;
            foreach (ConvoyVehicle vehicle in _vehicles)
            {
                int index = vehicle.name.EndsWith("01") ? 2 : vehicle.name.EndsWith("02") ? 1 : 0;
                if (Mathf.Abs(vehicle.transform.position.x - Level01FullRebuildBuilder.Sites[index].x) > 3f)
                    aligned = false;
            }
            if (!aligned) return;
            DesktopInputSource.Automation = new DesktopInputSource.AutomationState
            {
                enabled = true, detonate = true
            };
            _detonationSent = true;
        }

        private static string CarPositions()
        {
            string result = string.Empty;
            if (_vehicles != null)
                foreach (ConvoyVehicle vehicle in _vehicles)
                    if (vehicle) result += vehicle.name + "=" + vehicle.transform.position.x.ToString("F1") + " ";
            return result;
        }

        private static void FinishAmbush(string report)
        {
            AmbushReport = report;
            StopAmbush();
            Debug.Log("[Level01Playtest] " + report);
        }

        private static void StopAmbush()
        {
            EditorApplication.update -= TickAmbush;
            _ambushRunning = false;
            DesktopInputSource.Automation = default;
            DesktopInputSource.AutomationBypassFocus = false;
            Time.timeScale = 1f;
        }

        [MenuItem("MobileTacticalFPS/Level 01/Test Counterattack Combat")]
        public static void StartCombat()
        {
            StopCombat();
            _sequence = Object.FindAnyObjectByType<MissionSequenceController>();
            _mission = Object.FindAnyObjectByType<MissionManager>();
            _player = Object.FindAnyObjectByType<PlayerMotor>();
            _camera = _player ? _player.GetComponent<CameraModeController>() : null;
            _weapon = _player ? _player.GetComponent<WeaponController>() : null;
            _soldiers = System.Array.FindAll(Object.FindObjectsByType<EnemySoldierAI>(),
                soldier => soldier && soldier.enabled && soldier.name.StartsWith("Counterattack_"));
            if (!EditorApplication.isPlaying || !_sequence || _sequence.PhaseIndex != 6 ||
                !_player || !_camera || !_weapon || _soldiers.Length != 2)
            {
                CombatReport = "FAIL: Start at the active counterattack phase.";
                return;
            }
            WeaponSwitcher switcher = _player.GetComponent<WeaponSwitcher>();
            if (!switcher || (!switcher.CurrentWeapon || switcher.CurrentWeapon.SlotNumber != 3) &&
                !switcher.EquipBySlot(3))
            {
                CombatReport = "FAIL: AK-74 could not be selected via slot 3.";
                return;
            }
            _combatStarted = Time.realtimeSinceStartup;
            _combatRunning = true;
            CombatReport = "RUNNING";
            DesktopInputSource.AutomationBypassFocus = true;
            EditorApplication.update += TickCombat;
        }

        private static void TickCombat()
        {
            if (!_combatRunning || !EditorApplication.isPlaying || !_mission || !_player)
            {
                FinishCombat("FAIL: Combat session ended unexpectedly.");
                return;
            }
            if (_mission.State == MissionState.Failed)
            {
                FinishCombat("FAIL: Player died or mission failed: " + _mission.FailureReason);
                return;
            }
            if (_sequence.PhaseIndex >= 7)
            {
                FinishCombat("PASS: AK-74 defeated both counterattack soldiers; phase=" + _sequence.PhaseIndex);
                return;
            }
            if (Time.realtimeSinceStartup - _combatStarted > 60f)
            {
                FinishCombat("FAIL: Combat timeout; " + SoldierHealth());
                return;
            }
            EnemySoldierAI target = null;
            foreach (EnemySoldierAI soldier in _soldiers)
                if (soldier && !soldier.IsDefeated &&
                    (target == null || string.CompareOrdinal(soldier.name, target.name) < 0))
                    target = soldier;
            if (!target) return;
            Vector3 firingPoint = target.name.EndsWith("2")
                ? new Vector3(60f, 0f, -10f) : new Vector3(52f, 0f, -8f);
            Vector3 route = firingPoint - _player.transform.position;
            route.y = 0f;
            if (route.magnitude > 2.5f)
            {
                _camera.SetRotation(Mathf.Atan2(route.x, route.z) * Mathf.Rad2Deg, 0f);
                Drive(new Vector2(0f, 1f), true);
                return;
            }
            Camera active = _camera.ActiveCamera;
            if (!active) return;
            Vector3 aim = target.transform.position + Vector3.up * 1.15f - active.transform.position;
            float yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg;
            _camera.SetRotation(yaw, pitch);
            Drive(Vector2.zero, false);
            _weapon.TryFirePublic();
        }

        private static string SoldierHealth()
        {
            string result = string.Empty;
            if (_soldiers != null)
                foreach (EnemySoldierAI soldier in _soldiers)
                    if (soldier) result += soldier.name + "=" + soldier.CurrentHealth.ToString("F0") + " ";
            return result;
        }

        private static void FinishCombat(string report)
        {
            CombatReport = report;
            StopCombat();
            Debug.Log("[Level01Playtest] " + report);
        }

        private static void StopCombat()
        {
            EditorApplication.update -= TickCombat;
            _combatRunning = false;
            DesktopInputSource.Automation = default;
            DesktopInputSource.AutomationBypassFocus = false;
        }

        [MenuItem("MobileTacticalFPS/Level 01/Test Real Input Extraction")]
        public static void StartExtraction()
        {
            StopExtraction();
            _player = Object.FindAnyObjectByType<PlayerMotor>();
            _camera = _player ? _player.GetComponent<CameraModeController>() : null;
            _mission = Object.FindAnyObjectByType<MissionManager>();
            _sequence = Object.FindAnyObjectByType<MissionSequenceController>();
            _weapon = _player ? _player.GetComponent<WeaponController>() : null;
            if (!EditorApplication.isPlaying || !_player || !_camera || !_mission ||
                !_sequence || !_weapon || _sequence.PhaseIndex < 7)
            {
                ExtractionReport = "FAIL: Start after the counterattack in Play Mode.";
                return;
            }
            WeaponSwitcher switcher = _player.GetComponent<WeaponSwitcher>();
            if (!switcher || (!switcher.CurrentWeapon || switcher.CurrentWeapon.SlotNumber != 3) &&
                !switcher.EquipBySlot(3))
            {
                ExtractionReport = "FAIL: AK-74 unavailable for extraction perimeter.";
                return;
            }
            _extractPoint = 0;
            _extractStarted = Time.realtimeSinceStartup;
            _extractRunning = true;
            ExtractionReport = "RUNNING";
            DesktopInputSource.AutomationBypassFocus = true;
            EditorApplication.update += TickExtraction;
        }

        private static void TickExtraction()
        {
            if (!_extractRunning || !EditorApplication.isPlaying || !_player || !_mission)
            {
                FinishExtraction("FAIL: Play Mode ended during extraction.");
                return;
            }
            if (_mission.State == MissionState.Completed)
            {
                FinishExtraction("PASS: Reached extraction by real input in " +
                    (Time.realtimeSinceStartup - _extractStarted).ToString("F1") + " s.");
                return;
            }
            if (_mission.State == MissionState.Failed || Time.realtimeSinceStartup - _extractStarted > 35f)
            {
                FinishExtraction("FAIL: Extraction stopped at " + _player.transform.position +
                    "; state=" + _mission.State);
                return;
            }
            if (_sequence.PhaseIndex == 7)
            {
                EnemySoldierAI target = null;
                foreach (EnemySoldierAI soldier in Object.FindObjectsByType<EnemySoldierAI>())
                    if (soldier && soldier.name.StartsWith("ExtractionGuard_") && !soldier.IsDefeated &&
                        (target == null || string.CompareOrdinal(soldier.name, target.name) < 0))
                        target = soldier;
                if (target && Vector3.Distance(_player.transform.position, target.transform.position) < 45f &&
                    CanSeeExtractionGuard(target))
                {
                    Camera active = _camera.ActiveCamera;
                    if (!active) return;
                    Vector3 aim = target.transform.position + Vector3.up * 1.15f - active.transform.position;
                    _camera.SetRotation(Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg,
                        -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg);
                    Drive(Vector2.zero, false);
                    _weapon.TryFirePublic();
                    return;
                }
            }
            Vector3 delta = ExtractionRoute[_extractPoint] - _player.transform.position;
            delta.y = 0f;
            if (delta.magnitude < 2.5f && _extractPoint < ExtractionRoute.Length - 1)
            {
                _extractPoint++;
                delta = ExtractionRoute[_extractPoint] - _player.transform.position;
                delta.y = 0f;
            }
            _camera.SetRotation(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 0f);
            Drive(new Vector2(0f, 1f), true);
        }

        private static bool CanSeeExtractionGuard(EnemySoldierAI target)
        {
            Camera active = _camera ? _camera.ActiveCamera : null;
            if (!active || !target) return false;
            Vector3 ray = target.transform.position + Vector3.up * 1.15f - active.transform.position;
            float distance = ray.magnitude;
            if (distance < 0.01f) return false;
            float nearest = float.PositiveInfinity;
            Collider first = null;
            foreach (RaycastHit hit in Physics.RaycastAll(active.transform.position,
                ray / distance, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider || hit.collider.GetComponentInParent<PlayerMotor>() == _player ||
                    hit.distance >= nearest) continue;
                nearest = hit.distance;
                first = hit.collider;
            }
            return first && first.GetComponentInParent<EnemySoldierAI>() == target;
        }

        private static void FinishExtraction(string report)
        {
            ExtractionReport = report;
            StopExtraction();
            Debug.Log("[Level01Playtest] " + report);
        }

        private static void StopExtraction()
        {
            EditorApplication.update -= TickExtraction;
            _extractRunning = false;
            DesktopInputSource.Automation = default;
            DesktopInputSource.AutomationBypassFocus = false;
        }
    }
}
#endif
