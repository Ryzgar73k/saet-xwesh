#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Text;
using FpsGame.Gameplay;
using FpsGame.Weapons;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MobileTacticalFPS.Dev
{
    /// <summary>
    /// Editor/development-only scripted player used for automated playtests.
    /// Movement, firing, reloading, weapon switching and interact actions are injected as real
    /// Keyboard/Mouse state events, so the actual DesktopInputSource -> PlayerMotor /
    /// WeaponController path is exercised. Only the look direction is steered directly through
    /// CameraModeController.SetRotation (a bot cannot produce believable mouse deltas while the
    /// Editor window is minimized). The bot never runs in release builds.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlaytestBot : MonoBehaviour
    {
        public enum BotMode
        {
            Assault = 0,   // engage visible hostiles with the best weapon, advance to objectives
            Mine = 1,      // plant C4 near the convoy and detonate when a vehicle is in range
            StandStill = 2 // measure passive incoming damage only
        }

        [Header("Behaviour")]
        public BotMode mode = BotMode.Assault;
        public float turnSpeedDegreesPerSecond = 420f;
        public float aimToleranceDegrees = 2.2f;
        public float aimJitterDegrees = 0.25f;
        public bool autoSwitchWeapons = true;
        public bool autoReload = true;
        public bool useAds = true;
        public float reportIntervalSeconds = 4f;
        public float airLeadSpeed = 34f;

        [Header("Runtime")]
        public string status = "";

        private struct Tracked
        {
            public Component comp;
            public Collider col;
            public bool isSoldier;
            public bool isConvoy;
            public bool isAir;
        }

        private PlayerMotor _motor;
        private CameraModeController _camera;
        private WeaponController _weapon;
        private WeaponSwitcher _switcher;
        private HealthComponent _health;
        private MissionManager _mission;
        private MinePlantingController _mines;
        private readonly Dictionary<int, Vector3> _convoyPrev = new Dictionary<int, Vector3>();
        private EmplacementWeapon _emplacement;
        private bool _aimCalibrated;
        private float _yawSign = 1f, _pitchSign = 1f;
        private float _nextEmplacementPulse;
        private bool _emplacementPulse;
        private readonly List<Tracked> _tracked = new List<Tracked>();
        private readonly List<Component> _objectives = new List<Component>();
        private readonly StringBuilder _log = new StringBuilder();
        private float _nextTrackRefresh;
        private float _nextReport;
        private float _nextRepath;
        private float _nextPressToggle;
        private float _nextSwitchAttempt;
        private float _nextPlantAttempt;
        private Vector3 _moveGoal;
        private bool _hasMoveGoal;
        private Vector3 _lastPos;
        private float _lastProgressTime;
        private int _stuckCount;
        private float _jumpUntil;
        private string _weaponGoal = "";
        private int _shotsSeen;
        private int _reloadsSeen;
        private int _switchesSeen;
        private string _lastWeaponId = "";
        private int _lastKnownRocketAmmo;
        private bool _hasRocketAmmoSnapshot;
        private bool _firePress;
        private bool _prevFire;
        private float _plantedOrbit;
        private int _killsSeen;
        private float _startTime;
        private bool _started;

        private void Awake()
        {
            _startTime = Time.time;
            _nextReport = Time.time + 1f;
            _lastPos = transform.position;
        }

        private void OnDisable()
        {
            ResetAutomationState();
        }

        private void OnDestroy()
        {
            ResetAutomationState();
        }

        private static void ResetAutomationState()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DesktopInputSource.AutomationBypassFocus = false;
            var off = new DesktopInputSource.AutomationState();
            off.enabled = false;
            DesktopInputSource.Automation = off;
#endif
        }

        private void ResolveRefs()
        {
            if (!_motor) _motor = FindAnyObjectByType<PlayerMotor>();
            if (!_camera) _camera = FindAnyObjectByType<CameraModeController>();
            if (!_weapon) _weapon = FindAnyObjectByType<WeaponController>();
            if (!_switcher) _switcher = FindAnyObjectByType<WeaponSwitcher>();
            if (!_health) _health = FindAnyObjectByType<HealthComponent>();
            if (!_mission) _mission = FindAnyObjectByType<MissionManager>();
        }

        private void Update()
        {
            ResolveRefs();
            if (!_motor || !_weapon || !_switcher || !_camera)
                return;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DesktopInputSource.AutomationBypassFocus = true;
#endif
            if (!_started)
            {
                _started = true;
                _lastPos = _motor.transform.position;
                _lastProgressTime = Time.time;
            }

            bool missionLive = _mission == null || _mission.State == MissionState.InProgress;
            bool alive = _health == null || !_health.IsDead;

            if (Time.time >= _nextTrackRefresh)
            {
                _nextTrackRefresh = Time.time + 0.25f;
                RefreshTracked();
            }

            bool w = false, a = false, s = false, d = false, sprint = false, jump = false, crouch = false, interact = false, detonate = false, fire = false, aim = false, reload = false;
            string goal = "";

            if (missionLive && alive)
            {
                if (mode == BotMode.Assault && TickEmplacement(ref w, ref sprint, ref interact, ref fire, ref aim, ref goal))
                {
                    // Emplacement (Bixi AA gun) handles movement lock, aiming and firing.
                }
                else if (mode == BotMode.Assault)
                    TickAssault(ref w, ref a, ref s, ref d, ref sprint, ref jump, ref fire, ref aim, ref reload, ref goal);
                else if (mode == BotMode.Mine)
                    TickMine(ref w, ref a, ref s, ref d, ref fire, ref detonate, ref goal);
                else
                    goal = "stand-still";
            }
            else
            {
                goal = missionLive ? "dead" : "mission-" + (_mission != null ? _mission.State.ToString() : "?");
                fire = false;
            }

            _weaponGoal = goal;
            Inject(w, a, s, d, sprint, jump, crouch, interact, detonate, fire, aim, reload);

            if (Time.time >= _nextReport)
            {
                _nextReport = Time.time + reportIntervalSeconds;
                WriteReport(goal);
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        // Modes
        // ─────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Drives a mounted emplacement gun (Level 5 Bixi AA) when the level has one and air
        /// targets are still alive. Returns true while it owns the frame (mounted, or walking
        /// to / mounting the gun), false to let normal assault logic run.
        /// </summary>
        private bool TickEmplacement(ref bool w, ref bool sprint, ref bool interact, ref bool fire, ref bool aim, ref string goal)
        {
            if (!_emplacement) _emplacement = FindAnyObjectByType<EmplacementWeapon>();
            if (!_emplacement) return false;

            // Count remaining air targets.
            AirTarget target = null;
            float best = float.MaxValue;
            foreach (Tracked t in _tracked)
            {
                if (!t.isAir || !t.comp || IsDeadOrDefeated(t.comp)) continue;
                AirTarget at = t.comp as AirTarget;
                if (!at) continue;
                float d = Vector3.Distance(_motor.transform.position, at.transform.position);
                if (d < best) { best = d; target = at; }
            }

            if (!target)
            {
                if (_emplacement.IsMounted && Time.time >= _nextEmplacementPulse)
                {
                    _nextEmplacementPulse = Time.time + 0.4f;
                    interact = true;
                    goal = "dismount emplacement";
                    return true;
                }
                return _emplacement.IsMounted;
            }

            Vector3 toGun = _emplacement.transform.position - _motor.transform.position;
            toGun.y = 0f;
            float gunDist = toGun.magnitude;

            if (!_emplacement.IsMounted)
            {
                _aimCalibrated = false;
                // Walk to the gun, then pulse Interact (E) to mount.
                if (gunDist > 1.6f && !_emplacement.IsPlayerInRange)
                {
                    float yawTo = Mathf.Atan2(toGun.x, toGun.z) * Mathf.Rad2Deg;
                    _camera.SetRotation(Mathf.MoveTowardsAngle(_camera.Yaw, yawTo, turnSpeedDegreesPerSecond * Time.deltaTime), 5f);
                    w = true;
                    sprint = gunDist > 6f;
                    goal = "walk to emplacement d=" + gunDist.ToString("F1");
                    return true;
                }
                if (Time.time >= _nextEmplacementPulse)
                {
                    _nextEmplacementPulse = Time.time + 0.45f;
                    _emplacementPulse = !_emplacementPulse;
                }
                interact = _emplacementPulse;
                goal = "mounting emplacement inRange=" + _emplacement.IsPlayerInRange;
                return true;
            }

            // Mounted: aim the turret by closed-loop correction of the camera sight.
            _emplacementPulse = false;
            Camera cam = _camera.ActiveCamera ? _camera.ActiveCamera : Camera.main;
            if (!cam) return true;

            if (!_aimCalibrated)
            {
                _aimCalibrated = true;
                float y0 = _emplacement.CurrentYaw, p0 = _emplacement.CurrentPitch;
                Vector3 f0 = cam.transform.forward;
                float yaw0 = Mathf.Atan2(f0.x, f0.z) * Mathf.Rad2Deg;
                float pitch0 = Mathf.Asin(Mathf.Clamp(f0.y, -1f, 1f)) * Mathf.Rad2Deg;
                _emplacement.SetTurretAngles(y0 + 2f, p0);
                Vector3 f1 = cam.transform.forward;
                float yaw1 = Mathf.Atan2(f1.x, f1.z) * Mathf.Rad2Deg;
                float pitch1 = Mathf.Asin(Mathf.Clamp(f1.y, -1f, 1f)) * Mathf.Rad2Deg;
                _yawSign = Mathf.DeltaAngle(yaw0, yaw1) >= 0f ? 1f : -1f;
                _emplacement.SetTurretAngles(y0, p0 + 2f);
                Vector3 f2 = cam.transform.forward;
                float pitch2 = Mathf.Asin(Mathf.Clamp(f2.y, -1f, 1f)) * Mathf.Rad2Deg;
                _pitchSign = (pitch2 - pitch0) >= 0f ? 1f : -1f;
                _emplacement.SetTurretAngles(y0, p0);
            }

            Collider tc = target.GetComponentInParent<Collider>();
            Vector3 aimPoint = tc && tc.enabled ? tc.bounds.center : target.transform.position + Vector3.up * 1.1f;
            Vector3 dir = aimPoint - cam.transform.position;
            if (dir.sqrMagnitude < 0.01f) return true;
            dir.Normalize();
            Vector3 fwd = cam.transform.forward;
            float wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float curYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            float yawErr = Mathf.DeltaAngle(curYaw, wantYaw);
            float wantPitch = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float curPitch = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            float pitchErr = wantPitch - curPitch;

            float yawGain = Mathf.Clamp(yawErr * 0.55f, -14f, 14f) * _yawSign;
            float pitchGain = Mathf.Clamp(pitchErr * 0.55f, -10f, 10f) * _pitchSign;
            _emplacement.SetTurretAngles(_emplacement.CurrentYaw + yawGain, _emplacement.CurrentPitch + pitchGain);

            float off = Vector3.Angle(cam.transform.forward, dir);
            fire = off < 1.4f && !_emplacement.IsOverheated;
            aim = true;
            goal = "emplaced shooting " + target.name + " d=" + best.ToString("F0") + " ang=" + (off + 3.5f).ToString("F1") + " shots=" + _emplacement.ShotsFired + " heat=" + _emplacement.HeatNormalized.ToString("F2");
            return true;
        }

        private void TickAssault(ref bool w, ref bool a, ref bool s, ref bool d, ref bool sprint, ref bool jump,
            ref bool fire, ref bool aim, ref bool reload, ref string goal)
        {
            Camera cam = _camera.ActiveCamera;
            if (!cam) cam = Camera.main;
            if (!cam) return;

            WeaponItem current = _switcher.CurrentWeapon;
            WeaponData data = current ? current.Data : null;
            if (!data) return;

            if (current && current.WeaponId == "rpg7")
            {
                _lastKnownRocketAmmo = Mathf.Max(0, _weapon.CurrentAmmo + _weapon.CurrentReserveAmmo);
                _hasRocketAmmoSnapshot = true;
            }

            bool hasRocket = HasWeapon("rpg7") && RocketAmmoTotal() > 0;

            // Refresh target list; keep the best visible hostile.
            Tracked best = default;
            bool bestFound = false;
            bool bestIsArmored = false;
            float bestScore = float.MaxValue;
            Vector3 bestAimPoint = Vector3.zero;
            Vector3 camPos = cam.transform.position;
            Vector3 nearestHidden = Vector3.zero;
            float nearestHiddenDist = float.MaxValue;

            for (int i = 0; i < _tracked.Count; i++)
            {
                Tracked t = _tracked[i];
                if (!t.comp || IsDeadOrDefeated(t.comp))
                    continue;

                Vector3 aimPoint = AimPointFor(t);
                float dist = Vector3.Distance(camPos, aimPoint);
                if (dist > 230f)
                    continue;
                if (!HasLineOfSight(camPos, aimPoint, t))
                {
                    // Remember the closest blocked target so we can reposition for a clear shot.
                    if (dist < nearestHiddenDist) { nearestHiddenDist = dist; nearestHidden = t.comp.transform.position; }
                    continue;
                }

                // Score: prefer armored targets when a rocket is available, otherwise nearest.
                bool armored = t.isConvoy || t.isAir;
                float score = dist + (armored ? 0f : (hasRocket && data.archetype == WeaponArchetype.RocketLauncher ? 40f : 0f));
                if (t.isAir) score += 15f;
                if (score >= bestScore)
                    continue;

                bestScore = score;
                best = t;
                bestFound = true;
                bestIsArmored = armored;
                bestAimPoint = aimPoint;
            }

            // Weapon choice.
            if (autoSwitchWeapons && !_switcher.IsSwitching && !_weapon.IsReloading && Time.time >= _nextSwitchAttempt)
            {
                string want = null;
                if (bestFound)
                {
                    if (bestIsArmored)
                    {
                        if (HasWeapon("rpg7") && (RocketAmmoTotal() > 0 || CurrentWeaponId() == "rpg7"))
                            want = "rpg7";
                        else if (best.isAir && HasWeapon("ak74"))
                            want = "ak74";
                        else if (best.isConvoy && RocketAmmoTotal() <= 0 && _health && _health.CurrentHealth > 40f)
                        {
                            // Out of rockets: keep pressure with the rifle or switch to C4 when close.
                            want = HasWeapon("ak74") ? "ak74" : null;
                        }
                    }
                    else
                    {
                        want = HasWeapon("ak74") ? "ak74" : null;
                    }
                }
                else
                {
                    want = HasWeapon("ak74") ? "ak74" : null;
                }

                if (!string.IsNullOrEmpty(want) && CurrentWeaponId() != want)
                {
                    _nextSwitchAttempt = Time.time + 0.9f;
                    _switchesSeen++;
                    _switcher.EquipById(want);
                }
            }

            if (bestFound)
            {
                // Aim (with optional lead for fast movers and a tiny deterministic jitter).
                Vector3 target = bestAimPoint;
                if (data.archetype == WeaponArchetype.RocketLauncher)
                {
                    float flight = Vector3.Distance(camPos, target) / Mathf.Max(1f, data.projectileSpeed);
                    Vector3 vel = VelocityOf(best.comp, out bool hasVel);
                    if (hasVel)
                    {
                        // Two fixed-point passes: lead the mover and re-estimate flight time to the lead point.
                        target += vel * flight;
                        flight = Vector3.Distance(camPos, target) / Mathf.Max(1f, data.projectileSpeed);
                    }
                    // Ballistic compensation: the rocket drops 0.5 * gravityDrop * t^2 over the flight.
                    float drop = 0.5f * data.projectileGravityDrop * flight * flight;
                    target += Vector3.up * drop;
                }

                Vector3 dir = target - camPos;
                float wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                float wantPitch = -Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                if (aimJitterDegrees > 0f)
                {
                    wantYaw += Mathf.Sin(Time.time * 3.1f + bestScore) * aimJitterDegrees;
                    wantPitch += Mathf.Cos(Time.time * 2.7f + bestScore) * aimJitterDegrees;
                }

                float step = turnSpeedDegreesPerSecond * Time.deltaTime;
                float newYaw = Mathf.MoveTowardsAngle(_camera.Yaw, wantYaw, step);
                float newPitch = Mathf.MoveTowards(_camera.Pitch, wantPitch, step);
                _camera.SetRotation(newYaw, newPitch);

                float offAngle = Vector3.Angle(cam.transform.forward, target - camPos);
                bool aimed = offAngle <= aimToleranceDegrees;
                aim = useAds && data.archetype != WeaponArchetype.RocketLauncher && data.archetype != WeaponArchetype.Melee;

                if (aimed)
                {
                    bool needsPress = data.fireMode != FireMode.FullAuto || data.archetype == WeaponArchetype.RocketLauncher;
                    if (needsPress)
                    {
                        if (Time.time >= _nextPressToggle)
                        {
                            _firePress = !_firePress;
                            _nextPressToggle = Time.time + (data.archetype == WeaponArchetype.RocketLauncher ? 0.45f : 0.09f);
                        }
                        fire = _firePress;
                    }
                    else
                    {
                        fire = true;
                    }
                }
                else
                {
                    _firePress = false;
                }

                if (autoReload && _weapon.CurrentAmmo <= 0 && !_weapon.IsReloading)
                {
                    if (_weapon.RequestReload()) _reloadsSeen++;
                }

                // Back off a little from soldiers that get very close while we shoot something else.
                goal = "shoot " + (best.comp ? best.comp.name : "?") + " d=" + bestScore.ToString("F0") + " ang=" + offAngle.ToString("F0");

                // If reloading and under fire, strafe sideways.
                if (_weapon.IsReloading)
                {
                    float side = Mathf.Sin(Time.time * 2.2f) > 0f ? 1f : -1f;
                    a = side < 0f;
                    d = side > 0f;
                }
            }
            else
            {
                _firePress = false;
                if (autoReload && _weapon.CurrentAmmo < _weapon.MagazineSize && !_weapon.IsReloading)
                {
                    if (_weapon.RequestReload()) _reloadsSeen++;
                }

                // Reposition for line of sight on a blocked target before falling back to objectives.
                if (nearestHiddenDist < float.MaxValue && nearestHiddenDist > 14f)
                {
                    Vector3 deltaH = nearestHidden - _motor.transform.position;
                    deltaH.y = 0f;
                    float distH = deltaH.magnitude;
                    goal = "reposition toward blocked target d=" + distH.ToString("F0");
                    float wantYawH = Mathf.Atan2(deltaH.x, deltaH.z) * Mathf.Rad2Deg;
                    _camera.SetRotation(Mathf.MoveTowardsAngle(_camera.Yaw, wantYawH, turnSpeedDegreesPerSecond * Time.deltaTime), 3f);
                    w = true;
                    sprint = distH > 25f;
                    // Strafe sideways when a low obstacle is directly in the way.
                    if (TryStuck(deltaH))
                    {
                        a = (Time.frameCount / 40) % 2 == 0;
                        d = !a;
                        jump = Time.time < _jumpUntil;
                    }
                    _hasMoveGoal = false;
                    _nextRepath = Time.time + 0.4f;
                }
                else
                {
                    // Walk to the nearest undefeated objective (or, with none, push toward the blocked target).
                    if (Time.time >= _nextRepath || !_hasMoveGoal)
                    {
                        _nextRepath = Time.time + 1.5f;
                        if (!PickObjective(out _moveGoal) && nearestHiddenDist < float.MaxValue)
                            _moveGoal = nearestHidden;
                        _hasMoveGoal = _moveGoal != Vector3.zero;
                    }

                    if (_hasMoveGoal)
                    {
                        Vector3 delta = _moveGoal - _motor.transform.position;
                        delta.y = 0f;
                        float dist = delta.magnitude;
                        goal = "advance d=" + dist.ToString("F0");

                        // Capture objective: once inside the radius just stay put and sweep for hostiles.
                        if (dist > 2.5f)
                        {
                            float wantYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                            _camera.SetRotation(Mathf.MoveTowardsAngle(_camera.Yaw, wantYaw, turnSpeedDegreesPerSecond * Time.deltaTime), 5f);
                            w = true;
                            sprint = dist > 14f;
                            if (TryStuck(delta))
                            {
                                a = (Time.frameCount / 30) % 2 == 0;
                                d = !a;
                                jump = Time.time < _jumpUntil;
                            }
                        }
                        else
                        {
                            // Sweep the view slowly so approaching hostiles are spotted.
                            _camera.SetRotation(_camera.Yaw + 35f * Time.deltaTime, 4f);
                            goal += " (holding at objective)";
                        }
                    }
                    else
                    {
                        goal = "no target";
                        _camera.SetRotation(_camera.Yaw + 40f * Time.deltaTime, 5f);
                    }
                }
            }
        }

        private void TickMine(ref bool w, ref bool a, ref bool s, ref bool d, ref bool fire, ref bool detonate, ref string goal)
        {
            // Shadow the nearest surviving convoy vehicle and plant mines in its path, then detonate.
            if (!_mines) _mines = FindAnyObjectByType<MinePlantingController>();
            ConvoyVehicle nearest = null;
            float best = float.MaxValue;
            foreach (Tracked t in _tracked)
            {
                if (!t.isConvoy || !t.comp || IsDeadOrDefeated(t.comp)) continue;
                float dist = Vector3.Distance(_motor.transform.position, t.comp.transform.position);
                if (dist < best) { best = dist; nearest = (ConvoyVehicle)t.comp; }
            }

            if (!nearest)
            {
                goal = "no convoy left";
                return;
            }

            WeaponItem current = _switcher.CurrentWeapon;
            string id = current ? current.WeaponId : "";
            bool mineEquipped = id == "mine";
            int remaining = _mines ? _mines.RemainingMines : 0;
            int planted = _mines ? _mines.PlantedMineCount : 0;

            Vector3 vp = nearest.transform.position;
            Vector3 toV = vp - _motor.transform.position;
            toV.y = 0f;
            float vdist = toV.magnitude;
            float faceYaw = Mathf.Atan2(toV.x, toV.z) * Mathf.Rad2Deg;
            bool wantMine = HasWeapon("mine") && remaining > 0 && planted == 0 && vdist < 10f && !_switcher.IsSwitching;

            if (wantMine && !mineEquipped)
            {
                _switcher.EquipById("mine");
                goal = "equip mine d=" + vdist.ToString("F0");
                return;
            }
            if (wantMine && mineEquipped)
            {
                _camera.SetRotation(Mathf.MoveTowardsAngle(_camera.Yaw, faceYaw, turnSpeedDegreesPerSecond * Time.deltaTime), 38f);
                if (vdist < 5.5f)
                {
                    if (Time.time >= _nextPlantAttempt)
                    {
                        _nextPlantAttempt = Time.time + 0.5f;
                        _firePress = !_firePress;
                    }
                    fire = _firePress;
                    goal = "planting d=" + vdist.ToString("F0") + " rem=" + remaining + " planted=" + planted;
                }
                else
                {
                    w = true;
                    _firePress = false;
                    goal = "chase convoy for mine d=" + vdist.ToString("F0");
                }
                return;
            }

            // Rifle / detonator mode. If no rifle is carried (Level 1: C4 + crowbar only) keep the
            // mine in hand: F / Detonate still fires the detonator.
            if (mineEquipped && HasWeapon("ak74") && !_switcher.IsSwitching)
                _switcher.EquipById("ak74");
            _camera.SetRotation(Mathf.MoveTowardsAngle(_camera.Yaw, faceYaw, turnSpeedDegreesPerSecond * Time.deltaTime), 10f);
            float mineToVehicle = planted > 0 && _mines.TryGetNearestPlantedPosition(vp, out Vector3 minePos)
                ? Vector3.Distance(minePos, vp)
                : float.MaxValue;
            if (planted > 0 && (mineToVehicle <= 3.6f || (mineToVehicle > 9.5f && vdist < 14f)))
            {
                detonate = true;
                goal = "detonate mineDist=" + mineToVehicle.ToString("F1") + " planted=" + planted;
            }
            else if (planted > 0)
            {
                w = vdist > 8f;
                goal = "wait for convoy over mine mineDist=" + (mineToVehicle < 999f ? mineToVehicle.ToString("F1") : "?") + " d=" + vdist.ToString("F0");
            }
            else
            {
                w = vdist > 9f;
                goal = "chase convoy d=" + vdist.ToString("F0") + " rem=" + remaining;
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        // Input injection
        // ─────────────────────────────────────────────────────────────────────────

        private void Inject(bool w, bool a, bool s, bool d, bool sprint, bool jump, bool crouch, bool interact,
            bool detonate, bool fire, bool aim, bool reload)
        {
            // Feeds DesktopInputSource.Automation (editor/dev builds only): the real device readings
            // are swapped for this virtual device state *inside* DesktopInputSource.Update, before
            // the gameplay gating and trigger logic, so movement/fire/reload go through the exact
            // same path as a physical keyboard and mouse. Keyboard/Mouse event injection cannot be
            // used here because the Input System deliberately drops device state for an unfocused
            // Game view, and playtests run with the Editor minimized in the background.
            Vector2 move = new Vector2((d ? 1f : 0f) - (a ? 1f : 0f), (w ? 1f : 0f) - (s ? 1f : 0f));
            bool firePressed = fire && !_prevFire;
            _prevFire = fire;
            DesktopInputSource.Automation = new DesktopInputSource.AutomationState
            {
                enabled = true,
                move = move,
                sprint = sprint,
                jump = jump,
                crouch = crouch,
                reload = reload,
                interact = interact,
                detonate = detonate,
                fireHeld = fire,
                firePressed = firePressed,
                aimHeld = aim
            };
        }

        // ─────────────────────────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────────────────────────

        private void RefreshTracked()
        {
            _tracked.Clear();
            _objectives.Clear();
            MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour mb = all[i];
                if (!mb) continue;
                if (mb.transform.IsChildOf(_motor.transform))
                    continue;

                if (mb is IMissionTarget mt)
                {
                    if (!mt.IsDefeated)
                        _objectives.Add(mb);
                }

                if (mb is IDamageable || mb is IMissionTarget)
                {
                    Collider col = mb.GetComponentInParent<Collider>();
                    if (!col) col = mb.GetComponentInChildren<Collider>();
                    // Convoy vehicles often have visual-only hulls without colliders; they must
                    // still be tracked so the bot aims rockets at the hull centre.
                    if (!col && !(mb is EnemySoldierAI) && !(mb is FpsGame.Gameplay.ConvoyVehicle) && !(mb is AirTarget))
                        continue;
                    var t = new Tracked
                    {
                        comp = mb,
                        col = col,
                        isSoldier = mb is EnemySoldierAI,
                        isConvoy = mb is FpsGame.Gameplay.ConvoyVehicle,
                        isAir = mb is AirTarget
                    };
                    // Skip duplicate entries for the same collider (e.g. IDamageable + IMissionTarget on one object).
                    bool dup = false;
                    for (int k = 0; k < _tracked.Count; k++)
                        if (_tracked[k].comp == mb) { dup = true; break; }
                    if (!dup) _tracked.Add(t);
                }
            }
        }

        private static bool IsDeadOrDefeated(Component c)
        {
            if (!c) return true;
            if (c is IMissionTarget mt && mt.IsDefeated) return true;
            if (c is WatchtowerSentry ws && ws.IsDead) return true;
            HealthComponent hc = c.GetComponent<HealthComponent>();
            if (hc && hc.IsDead) return true;
            return false;
        }

        private static Vector3 AimPointFor(Tracked t)
        {
            if (t.col && t.col.enabled)
            {
                Vector3 p = t.col.bounds.center;
                if (t.isSoldier) p = t.col.bounds.center + Vector3.up * 0.05f;
                return p;
            }
            return t.comp.transform.position + Vector3.up * 1.1f;
        }

        private bool HasLineOfSight(Vector3 origin, Vector3 point, Tracked t)
        {
            Vector3 dir = point - origin;
            float dist = dir.magnitude;
            if (dist < 0.05f) return true;
            RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, dist + 0.3f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (!c) continue;
                if (c.transform.IsChildOf(_motor.transform)) continue;
                if (t.col && (c.transform == t.col.transform || c.transform.IsChildOf(t.col.transform) || t.col.transform.IsChildOf(c.transform)))
                    return true;
                if (t.comp && (c.transform == t.comp.transform || c.transform.IsChildOf(t.comp.transform)))
                    return true;
                // A collider-less target (some convoy hulls) cannot own the hit; anything far
                // enough along the ray is near enough to the hull to count as a clear shot.
                if (!t.col) return hits[i].distance >= dist - 3.5f;
                // Friendly/world geometry blocks the shot.
                return false;
            }
            return true;
        }

        private Vector3 VelocityOf(Component c, out bool valid)
        {
            valid = false;
            if (!c) return Vector3.zero;
            Rigidbody rb = c.GetComponentInParent<Rigidbody>();
            if (rb && !rb.isKinematic)
            {
                valid = true;
                return rb.linearVelocity;
            }
            if (c is AirTarget at)
            {
                // Air targets face their travel direction along the spline.
                valid = true;
                return at.transform.forward * at.CurrentSpeed;
            }
            if (c is FpsGame.Gameplay.ConvoyVehicle cv)
            {
                // Convoys are kinematic spline movers; differentiate their transform instead.
                int id = c.GetEntityId().GetHashCode();
                Vector3 pos = cv.transform.position;
                if (_convoyPrev.TryGetValue(id, out Vector3 prev))
                {
                    Vector3 v = (pos - prev) / Mathf.Max(0.0001f, Time.deltaTime);
                    v.y = 0f;
                    _convoyPrev[id] = pos;
                    valid = v.sqrMagnitude > 0.02f;
                    return v;
                }
                _convoyPrev[id] = pos;
            }
            return Vector3.zero;
        }

        private bool PickObjective(out Vector3 pos)
        {
            pos = Vector3.zero;
            float best = float.MaxValue;
            bool found = false;
            Vector3 me = _motor.transform.position;
            for (int i = 0; i < _objectives.Count; i++)
            {
                Component o = _objectives[i];
                if (!o || IsDeadOrDefeated(o)) continue;
                // Only static / non-combat objectives here: damageable targets are handled by aiming.
                if (o is IDamageable) continue;
                float d = Vector3.Distance(me, o.transform.position);
                if (d < best) { best = d; pos = o.transform.position; found = true; }
            }
            return found;
        }

        private bool TryStuck(Vector3 deltaToGoal)
        {
            Vector3 p = _motor.transform.position;
            if ((p - _lastPos).sqrMagnitude > 0.09f)
            {
                _lastPos = p;
                _lastProgressTime = Time.time;
            }
            if (Time.time - _lastProgressTime > 1.2f)
            {
                _lastProgressTime = Time.time;
                _stuckCount++;
                _jumpUntil = Time.time + 0.25f;
                return true;
            }
            return false;
        }

        private string CurrentWeaponId()
        {
            WeaponItem w = _switcher.CurrentWeapon;
            return w ? w.WeaponId : "";
        }

        private bool HasWeapon(string id)
        {
            IReadOnlyList<WeaponItem> list = _switcher.Weapons;
            for (int i = 0; i < list.Count; i++)
                if (list[i] && list[i].WeaponId == id) return true;
            return false;
        }

        private int RocketAmmoTotal()
        {
            if (_switcher.CurrentWeapon && _switcher.CurrentWeapon.WeaponId == "rpg7")
            {
                _lastKnownRocketAmmo = Mathf.Max(0, _weapon.CurrentAmmo + _weapon.CurrentReserveAmmo);
                _hasRocketAmmoSnapshot = true;
                return _lastKnownRocketAmmo;
            }
            if (_hasRocketAmmoSnapshot)
                return _lastKnownRocketAmmo;

            int total = 0;
            IReadOnlyList<WeaponItem> list = _switcher.Weapons;
            for (int i = 0; i < list.Count; i++)
                if (list[i] && list[i].WeaponId == "rpg7" && list[i].Data)
                    total += Mathf.Max(0, list[i].Data.magazineSize + list[i].Data.startingReserveAmmo);
            return total;
        }

        private void WriteReport(string goal)
        {
            var sb = new StringBuilder();
            sb.Append("t=").Append((Time.time - _startTime).ToString("F0"));
            sb.Append(" scene=").Append(gameObject.scene.name);
            sb.Append(" mission=").Append(_mission ? _mission.State.ToString() + " " + _mission.DefeatedTargets + "/" + _mission.TotalTargets : "n/a");
            sb.Append(" hp=").Append(_health ? _health.CurrentHealth.ToString("F0") + "/" + _health.MaxHealth : "n/a");
            sb.Append(" pos=").Append(_motor.transform.position.ToString("F1"));
            WeaponItem w = _switcher.CurrentWeapon;
            sb.Append(" weapon=").Append(w ? w.WeaponId : "none").Append(" ammo=").Append(_weapon.CurrentAmmo).Append("/").Append(_weapon.MagazineSize).Append(" res=").Append(_weapon.CurrentReserveAmmo);
            sb.Append(" reloading=").Append(_weapon.IsReloading);
            sb.Append(" goal=[").Append(goal).Append("]");
            sb.Append(" stuck=").Append(_stuckCount);
            sb.Append(" switches=").Append(_switchesSeen).Append(" reloadReq=").Append(_reloadsSeen);
            status = sb.ToString();
            _log.AppendLine(status);
        }

        public string GetFullLog()
        {
            if (_mission != null || true)
            {
                WriteReport(_weaponGoal + " (final)");
            }
            return _log.ToString();
        }
    }
}
#endif
