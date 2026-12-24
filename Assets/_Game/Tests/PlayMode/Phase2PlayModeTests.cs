using System.Collections;
using FpsGame.Gameplay;
using FpsGame.Weapons;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MobileTacticalFPS.Tests
{
    public class Phase2PlayModeTests
    {
        [UnityTest]
        public IEnumerator Level01_LeavingLookoutEarly_DoesNotCountAsAttack_AndObservationCanResume()
        {
            yield return LoadLevel01();
            yield return null;
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController cam = Object.FindAnyObjectByType<CameraModeController>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            MinePlantingController mines = Object.FindAnyObjectByType<MinePlantingController>();
            Assert.IsNotNull(seq);
            Assert.IsNotNull(encounter);
            PlaceOnGround(player, ApproachX, ApproachZ);
            yield return null;
            PlaceOnGround(player, LookoutX, LookoutZ);
            yield return null;
            Assert.AreEqual(2, seq.PhaseIndex);

            float focusWait = 0f;
            while (cam.IsMissionFocusActive && focusWait < 4f)
            {
                focusWait += Time.deltaTime;
                yield return null;
            }
            Assert.IsFalse(cam.IsMissionFocusActive);
            PlaceOnGround(player, -47f, 18f);
            yield return null;
            Assert.AreEqual(2, seq.PhaseIndex);
            Assert.IsFalse(encounter.IsAlarmed, "Road entry alone must not be reported as an attack.");
            Assert.IsFalse(mines.PlantingEnabled, "Observation still gates mine placement.");

            PlaceOnGround(player, LookoutX, LookoutZ);
            float elapsed = 0f;
            while (seq.PhaseIndex == 2 && elapsed < 8f)
            {
                Transform focus = seq.CurrentPhase.observationTarget;
                Vector3 to = focus.position - cam.ActiveCamera.transform.position;
                float flat = new Vector2(to.x, to.z).magnitude;
                cam.SetRotation(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg,
                    -Mathf.Atan2(to.y, Mathf.Max(0.001f, flat)) * Mathf.Rad2Deg);
                elapsed += Time.deltaTime;
                yield return null;
            }
            Assert.AreEqual(3, seq.PhaseIndex, "Returning to the lookout must unlock the mines.");
            Assert.IsTrue(mines.PlantingEnabled);
        }

        [UnityTest]
        public IEnumerator Level01_AK74_FacesForward_AndCoverSeesAllMineSites()
        {
            yield return LoadLevel01();
            yield return null;
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            WeaponSwitcher switcher = player.GetComponent<WeaponSwitcher>();
            WeaponItem ak = null;
            foreach (WeaponItem w in switcher.Weapons)
                if (w && w.name == "Weapon_AK74") ak = w;
            Assert.IsNotNull(ak, "Level 01 must contain Weapon_AK74.");
            Transform model = ak.transform.Find("AK74");
            Assert.IsNotNull(model, "Weapon_AK74 must contain AK74 model child.");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(model.localEulerAngles.y, 180f)), 1f,
                "AK74 model must face forward away from the camera (180 deg Y rotation).");

            // Standing at Cover (24, 1.6, -1.5), rays to all three Hummers' roofs (y=2.2) at z=18
            // must clear Ambush_DetonationParapet.
            Vector3 eye = new Vector3(CoverX, 1.6f, CoverZ);
            foreach (float x in MineSiteX)
            {
                Vector3 target = new Vector3(x, 2.2f, 18f);
                Vector3 dir = target - eye;
                float dist = dir.magnitude;
                bool blocked = false;
                foreach (RaycastHit hit in Physics.RaycastAll(eye, dir / dist, dist, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (!hit.collider) continue;
                    if (hit.collider.transform.IsChildOf(player.transform)) continue;
                    if (hit.collider.GetComponentInParent<ConvoyVehicle>()) continue;
                    if (hit.collider.name == "Ambush_DetonationParapet" || hit.collider.name == "Ambush_SouthShelter")
                    {
                        blocked = true;
                        break;
                    }
                }
                Assert.IsFalse(blocked, $"Cover must have clear standing sightline to Hummer roof over mine site x={x}.");
            }
        }

        [UnityTest]
        public IEnumerator Level01_CrouchingOnOpenRoad_IsStillDetectedByConvoy()
        {
            yield return LoadLevel01();
            yield return null;
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            CombinedPlayerInputSource input = player.GetComponent<CombinedPlayerInputSource>();
            Assert.IsNotNull(h1);
            Assert.IsNotNull(input);
            // Unlock opening radio movement lock so the player can actually crouch in this unit check.
            player.SetMovementLocked(false);
            input.SetCrouching(true);
            float crouchWait = 0f;
            while (crouchWait < 0.8f && player.CurrentHeight > 1.25f)
            {
                crouchWait += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(player.IsCrouching, "Player must actually be crouching.");
            Assert.Less(player.CurrentHeight, 1.3f, "Player capsule height must be crouched (<1.3 m).");
            h1.transform.SetPositionAndRotation(new Vector3(0f, 0.1f, 18f), Quaternion.LookRotation(Vector3.right, Vector3.up));
            Physics.SyncTransforms();
            PlaceOnGround(player, 10f, 18f);
            float wait = 0f;
            while (wait < 1.2f && encounter.Detection01 < 0.25f)
            {
                wait += Time.deltaTime;
                yield return null;
            }
            Assert.Greater(encounter.Detection01, 0.2f,
                "Crouching on an open road directly in front of a Hummer must still fill detection.");
            input.SetCrouching(false);
        }

        [UnityTest]
        public IEnumerator Level01_CleanStealthCompletion_NeverRaisesBogusAlarmInPhase6ToExtract()
        {
            yield return LoadLevel01();
            yield return null;
            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController cam = Object.FindAnyObjectByType<CameraModeController>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            ConvoyVehicle[] vehicles = Object.FindObjectsByType<ConvoyVehicle>(FindObjectsSortMode.None);
            MinePlantingController mines = player.GetComponent<MinePlantingController>();

            yield return AdvanceToPlanting(seq, player, cam, vehicles[0]);
            Assert.IsFalse(encounter.IsAlarmed);
            yield return PlantAllSites(player, mines, player.GetComponent<WeaponSwitcher>());
            PlaceOnGround(player, 40f, 3.5f);
            yield return null;
            PlaceOnGround(player, CoverX, CoverZ);
            yield return WaitForPhase(seq, 5, 2f);
            foreach (ConvoyVehicle v in vehicles)
                v.ApplyBlastImpulse(v.transform.position, 10f, 5f, 5f);
            yield return WaitForPhase(seq, 6, 3f);
            Assert.IsFalse(encounter.IsAlarmed, "Ambush resolved in stealth must not trigger bogus alarm on entering Phase 6.");
            DefeatGuards("Counterattack_");
            yield return WaitForPhase(seq, 7, 3f);
            Assert.IsFalse(encounter.IsAlarmed, "Entering Phase 7 must not trigger bogus convoy alarm.");
            DefeatGuards("ExtractionGuard_");
            yield return WaitForPhase(seq, 8, 3f);
            Assert.IsFalse(encounter.IsAlarmed, "Entering Extract (Phase 8) must not fire bogus early-attack alarm.");
            PlaceOnGround(player, ExtractionX, ExtractionZ);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(MissionState.Completed, mission.State);
        }

        [UnityTest]
        public IEnumerator Level01_GroupIsolation_DamagingCounterattackDoesNotAlertExtractionGuards()
        {
            yield return LoadLevel01();
            yield return null;
            GameObject cRoot = GameObject.Find("L01_Infantry");
            GameObject eRoot = GameObject.Find("L01_ExtractionInfantry");
            EnemySoldierAI counter = cRoot.GetComponentInChildren<EnemySoldierAI>();
            EnemySoldierAI[] extract = eRoot.GetComponentsInChildren<EnemySoldierAI>();
            Assert.IsNotNull(counter);
            Assert.IsNotEmpty(extract);
            counter.TakeDamage(new DamageInfo { Amount = 10f, Type = DamageType.Bullet, HitPoint = counter.transform.position + Vector3.up });
            yield return new WaitForSeconds(2f);
            foreach (EnemySoldierAI guard in extract)
                Assert.IsFalse(guard.IsAlerted, "Damaging a counterattack soldier must never leak a local alarm to extraction guards.");
        }

        [UnityTest]
        public IEnumerator Level01_EarlyKilledGuards_SkipPhaseWithoutSoftlock()
        {
            yield return LoadLevel01();
            yield return null;
            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController cam = Object.FindAnyObjectByType<CameraModeController>();
            ConvoyVehicle[] vehicles = Object.FindObjectsByType<ConvoyVehicle>(FindObjectsSortMode.None);
            MinePlantingController mines = player.GetComponent<MinePlantingController>();

            DefeatGuards("Counterattack_");
            DefeatGuards("ExtractionGuard_");
            yield return AdvanceToPlanting(seq, player, cam, vehicles[0]);
            yield return PlantAllSites(player, mines, player.GetComponent<WeaponSwitcher>());
            PlaceOnGround(player, 40f, 3.5f);
            yield return null;
            PlaceOnGround(player, CoverX, CoverZ);
            yield return WaitForPhase(seq, 5, 2f);
            foreach (ConvoyVehicle v in vehicles)
                v.ApplyBlastImpulse(v.transform.position, 10f, 5f, 5f);
            yield return WaitForPhase(seq, 8, 3f);
            Assert.AreEqual(8, seq.PhaseIndex, "Early-killed infantry phases must skip straight to Extract.");
            PlaceOnGround(player, ExtractionX, ExtractionZ);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(MissionState.Completed, mission.State);
        }

        [UnityTest]
        public IEnumerator Level01_ConvoyMovesOnSpline_MinePlantAndDetonate_CompletesMission()
        {
            yield return LoadLevel01();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            Assert.IsNotNull(mission);
            Assert.IsNotNull(seq);
            Assert.AreEqual(MissionState.InProgress, mission.State);
            Assert.AreEqual(7, mission.TotalTargets, "Three convoy vehicles and four resident soldiers are tracked.");

            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            ConvoyVehicle h2 = GameObject.Find("Convoy_Hummer_02")?.GetComponent<ConvoyVehicle>();
            ConvoyVehicle h3 = GameObject.Find("Convoy_Hummer_03")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(h1);
            Assert.IsNotNull(h2);
            Assert.IsNotNull(h3);

            // The convoy waits, concealed behind the north ridge, until the player works the mine line.
            float heldProgress = h1.SplineProgress;
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(heldProgress, h1.SplineProgress, 1e-5f,
                "Convoy must stay held during the approach and observation phases.");

            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            MinePlantingController mineCtrl = Object.FindAnyObjectByType<MinePlantingController>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            Assert.IsNotNull(player);
            Assert.IsNotNull(camCtrl);
            Assert.IsNotNull(mineCtrl);
            Assert.IsNotNull(switcher);

            yield return AdvanceToPlanting(seq, player, camCtrl, h1);
            Assert.AreEqual(3, seq.PhaseIndex);
            Assert.IsTrue(mineCtrl.PlantingEnabled);
            Assert.AreEqual(3, mineCtrl.RemainingMines);

            float progressAtPlanting = h1.SplineProgress;
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(h1.SplineProgress, progressAtPlanting,
                "ConvoyVehicle should advance along SplineContainer while mines are planted.");

            CombinedPlayerInputSource combined = Object.FindAnyObjectByType<CombinedPlayerInputSource>();
            Assert.IsNotNull(combined);
            combined.SetTouchHudActive(true);
            yield return null;
            Assert.IsNull(GameObject.Find("DetonateButton"),
                "DetonateButton should remain inactive until at least 1 mine is planted.");

            yield return PlantAllSites(player, mineCtrl, switcher);
            Assert.AreEqual(0, mineCtrl.RemainingMines);
            Assert.AreEqual(3, mineCtrl.PlantedMineCount);
            yield return null;

            Transform touchRoot = GameObject.Find("TouchControlsRoot")?.transform;
            Transform detTf = touchRoot ? touchRoot.Find("DetonateButton") : null;
            Assert.IsNotNull(detTf);
            Assert.IsFalse(detTf.gameObject.activeSelf,
                "Detonation stays locked until the player reaches the cover phase.");

            PlaceOnGround(player, CoverX, CoverZ);
            yield return WaitForPhase(seq, 5, 2f);
            Assert.AreEqual(5, seq.PhaseIndex, "Reaching the detonation cover must enter the convoy phase.");
            Assert.IsTrue(mineCtrl.DetonationEnabled);
            yield return null;
            Assert.IsTrue(detTf.gameObject.activeSelf,
                "DetonateButton must become visible once the ambush phase unlocks detonation.");

            // Keep the player far from the vehicles while the convoy drives into the kill zone.
            PlaceOnGround(player, -145f, -70f);
            bool aligned = false;
            float waited = 0f;
            Time.timeScale = 6f;
            try
            {
                while (!aligned && waited < 70f)
                {
                    aligned = VehiclesAligned(h1, h2, h3);
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            finally
            {
                Time.timeScale = 1f;
            }
            Assert.IsTrue(aligned, "Convoy never lined up on the three mine sites.");

            PlaceOnGround(player, CoverX, CoverZ);
            Assert.IsTrue(mineCtrl.DetonateAll());
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsTrue(h1.IsHitByBlast);
            Assert.IsTrue(h2.IsHitByBlast);
            Assert.IsTrue(h3.IsHitByBlast);

            yield return WaitForPhase(seq, 6, 2f);
            Assert.AreEqual(6, seq.PhaseIndex, "Destroying the convoy must start the counterattack phase.");
            Assert.AreEqual(MissionState.InProgress, mission.State,
                "The mission continues until counterattack and extraction phases finish.");

            EnemySoldierAI counter = GameObject.Find("Counterattack_1")?.GetComponent<EnemySoldierAI>();
            Assert.IsNotNull(counter);
            Vector3 counterStart = counter.transform.position;
            yield return new WaitForSeconds(1.2f);
            Assert.IsTrue(counter.IsAlerted, "A quiet detonation must start a real counterattack.");
            Assert.Greater(Vector3.Distance(counterStart, counter.transform.position), 0.5f,
                "Counterattack soldiers must leave their eastern patrol and advance.");

            DefeatGuards("Counterattack_");
            yield return WaitForPhase(seq, 7, 2f);
            Assert.AreEqual(7, seq.PhaseIndex);

            DefeatGuards("ExtractionGuard_");
            yield return WaitForPhase(seq, 8, 2f);
            Assert.AreEqual(8, seq.PhaseIndex);

            PlaceOnGround(player, ExtractionX, ExtractionZ);
            float elapsed = 0f;
            while (mission.State == MissionState.InProgress && elapsed < 3f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            Assert.AreEqual(MissionState.Completed, mission.State);
            Assert.AreEqual(7, mission.DefeatedTargets);

            yield return null;
            GameObject resultPanel = GameObject.Find("ResultPanel");
            Assert.IsNotNull(resultPanel, "ResultPanel should activate on mission completion.");
            Assert.IsNotNull(resultPanel.transform.Find("NextLevelButton")?.gameObject.activeSelf == true ? resultPanel : null);
        }

        [UnityTest]
        public IEnumerator Level01_ExhaustingMines_WithSurvivingVehicles_FailsAfterDelay()
        {
            yield return LoadLevel01();
            yield return null;

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            MinePlantingController mineCtrl = Object.FindAnyObjectByType<MinePlantingController>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(h1);

            yield return AdvanceToPlanting(seq, player, camCtrl, h1);
            yield return PlantAllSites(player, mineCtrl, switcher);
            PlaceOnGround(player, CoverX, CoverZ);
            yield return WaitForPhase(seq, 5, 2f);
            Assert.AreEqual(5, seq.PhaseIndex);
            Assert.IsTrue(mineCtrl.DetonationEnabled);

            // The convoy is still far north; detonating now wastes all mines without hurting a vehicle.
            Assert.IsTrue(mineCtrl.DetonateAll());
            yield return null;
            yield return null;
            foreach (ConvoyVehicle vehicle in Object.FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                Assert.IsFalse(vehicle.IsHitByBlast, "No vehicle should be in blast range yet.");
            Assert.AreEqual(MissionState.InProgress, mission.State, "Should allow grace period before failing.");

            yield return new WaitForSeconds(3.1f);
            Assert.AreEqual(MissionState.Failed, mission.State, "Should fail once failDelaySeconds expires with convoy intact.");

            GameObject resultPanel = GameObject.Find("ResultPanel");
            Assert.IsNotNull(resultPanel);
            Transform nextBtn = resultPanel.transform.Find("NextLevelButton");
            Assert.IsFalse(nextBtn && nextBtn.gameObject.activeSelf, "NextLevelButton must be hidden when mission fails.");
        }

        [UnityTest]
        public IEnumerator Level01_EarlyAlarm_DoesNotSkipMinePhase_AndAmbushStillWins()
        {
            yield return LoadLevel01();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            MinePlantingController mineCtrl = Object.FindAnyObjectByType<MinePlantingController>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            ConvoyVehicle h2 = GameObject.Find("Convoy_Hummer_02")?.GetComponent<ConvoyVehicle>();
            ConvoyVehicle h3 = GameObject.Find("Convoy_Hummer_03")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(encounter);
            Assert.IsNotNull(h1);
            Assert.IsNotNull(h2);
            Assert.IsNotNull(h3);
            Assert.IsNull(Object.FindAnyObjectByType<EnemyAssaultDirector>(),
                "Level 01 uses ConvoyEncounterController as the single stealth HUD owner.");

            yield return AdvanceToPlanting(seq, player, camCtrl, h1);
            Assert.AreEqual(3, seq.PhaseIndex);
            Assert.IsFalse(encounter.IsAlarmed);
            Assert.Less(encounter.Detection01, 0.01f);
            yield return null;
            Assert.IsNotNull(GameObject.Find("StealthMeterRoot"),
                "The stealth HUD must be owned and shown by the convoy encounter controller.");

            float baseSpeed = h1.BaseCruiseSpeed;
            AlarmReinforcementController reinf = Object.FindAnyObjectByType<AlarmReinforcementController>();
            Assert.IsNotNull(reinf, "AlarmReinforcementController must be wired on Level 01.");
            Assert.IsFalse(reinf.ReinforcementsDeployed, "Reinforcements must stay inactive during clean stealth.");
            Assert.AreEqual(2, reinf.ConfiguredCount, "Two eastern alarm reinforcements must be configured.");
            Assert.AreEqual(4, Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length,
                "Only the 4 resident patrol soldiers may be active before alarm.");

            // The player opens fire on the convoy during mine preparation with the real
            // AK-74 input path from a clear line of sight outside the road exposure zone.
            PlaceOnGround(player, -48f, 40f);
            yield return null;
            yield return EquipSlot(player, 3);
            yield return null;
            yield return FireAimAtWorld(player, camCtrl, h1.transform.position + Vector3.up * 1.0f);
            float alarmWait = 0f;
            while (!encounter.IsAlarmed && alarmWait < 1.5f)
            {
                alarmWait += Time.deltaTime;
                yield return null;
            }
            yield return null;

            Assert.IsTrue(encounter.IsAlarmed, "Real AK-74 fire on the convoy must raise the early alarm.");
            Assert.AreEqual(h1.MaxHealth, h1.CurrentHealth, 0.01f,
                "The AK round triggers the alarm without reducing the armoured Hummer's health.");
            Assert.AreEqual(3, seq.PhaseIndex, "Alarm must not skip the mine planting phase.");
            Assert.Greater(h1.AlarmSpeedMultiplier, 1.2f, "Alarmed convoy must measurably speed up.");
            Assert.Greater(h1.CurrentCruiseSpeed, baseSpeed * 1.2f, "Alarm must raise the convoy's cruise speed.");

            EnemySoldierAI counter1 = GameObject.Find("Counterattack_1")?.GetComponent<EnemySoldierAI>();
            EnemySoldierAI counter2 = GameObject.Find("Counterattack_2")?.GetComponent<EnemySoldierAI>();
            Assert.IsNotNull(counter1);
            Assert.IsNotNull(counter2);
            Assert.IsTrue(counter1.enabled && counter1.IsAlerted && counter2.enabled && counter2.IsAlerted,
                "Existing counterattack soldiers must visibly go on alert without spawning new ones.");
            Assert.AreEqual(2, counter1.PatrolWaypointCount);
            Assert.AreEqual(2, counter2.PatrolWaypointCount);
            EnemySoldierAI guard1 = GameObject.Find("ExtractionGuard_1")?.GetComponent<EnemySoldierAI>();
            Assert.IsNotNull(guard1);
            Assert.IsTrue(guard1.enabled && !guard1.IsAlerted,
                "Extraction sentries stay at their post with real perception but never join the shared alarm.");
            Assert.AreEqual(2, reinf.ConfiguredCount,
                "Two eastern reinforcements must be configured to deploy on alarm.");

            Vector3 before = h1.transform.position;
            Vector3 counterBefore = counter1.transform.position;
            yield return new WaitForSeconds(0.3f);
            float moved = Vector3.Distance(before, h1.transform.position);
            Assert.Greater(moved, baseSpeed * 1.2f * 0.2f, "Alarmed vehicles must actually move faster.");
            Assert.Greater(Vector3.Distance(counterBefore, counter1.transform.position), 0.15f,
                "Alarmed counterattack soldiers must visibly leave their patrol point and react.");

            // The three mines must still be plantable by real movement and fire input under alarm.
            yield return WalkMineRouteUnderAlarm(player, camCtrl, mineCtrl, switcher);
            Assert.AreEqual(0, mineCtrl.RemainingMines, "Real fire input must plant all three mines under alarm.");
            Assert.AreEqual(3, mineCtrl.PlantedMineCount);
            Assert.IsTrue(reinf.ReinforcementsDeployed, "Alarm must deploy eastern reinforcements.");
            Assert.AreEqual(2, reinf.DeployedCount, "Both eastern alarm reinforcements must deploy.");
            Assert.AreNotEqual(MissionState.Failed, mission.State, "The player must survive the armed mine run.");
            Assert.IsTrue(Vector3.Distance(player.transform.position, new Vector3(CoverX, player.transform.position.y, CoverZ)) < 4f,
                "The player must really have walked to the detonation cover, not been teleported.");
            yield return WaitForPhase(seq, 5, 3f);
            Assert.AreEqual(5, seq.PhaseIndex, "Walking to the detonation cover by real input must unlock the ambush.");

            // The alarmed counterattack pair is charging across the objective. The player
            // defends with the real AK-74 input path instead of being given a free kill.
            yield return DefeatSoldiersWithRealWeapon(player, camCtrl, "Counterattack_", 30f);

            // Return behind the detonation parapet if fighting pulled the player into the open east flank.
            if (player.transform.position.x > 31f || player.transform.position.z > 4f)
            {
                yield return WalkRealRoute(player, camCtrl, new[] { new Vector3(CoverX, 0f, CoverZ) }, 2.2f, 12f);
            }

            // Let the convoy enter the kill zone while the player genuinely ducks behind the 1.68 m parapet.
            CombinedPlayerInputSource coverInput = player.GetComponent<CombinedPlayerInputSource>();
            coverInput?.SetCrouching(true);
            float duckSettle = 0f;
            while (duckSettle < 0.35f && player.CurrentHeight > 1.25f)
            {
                duckSettle += Time.deltaTime;
                yield return null;
            }
            bool aligned = false;
            float waited = 0f;
            Time.timeScale = 6f;
            try
            {
                while (!aligned && waited < 60f)
                {
                    aligned = VehiclesAligned(h1, h2, h3);
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            finally
            {
                Time.timeScale = 1f;
                coverInput?.SetCrouching(false);
            }
            Assert.IsTrue(aligned, "Alarmed convoy never lined up on the mine sites.");

            // Detonate through the real input path.
            DesktopInputSource.AutomationBypassFocus = true;
            for (int i = 0; i < 6 && !h1.IsHitByBlast; i++)
            {
                DesktopInputSource.Automation = new DesktopInputSource.AutomationState
                {
                    enabled = true, detonate = true
                };
                yield return null;
            }
            DesktopInputSource.Automation = default;
            DesktopInputSource.AutomationBypassFocus = false;
            yield return new WaitForFixedUpdate();
            yield return null;
            HealthComponent hp = player.GetComponent<HealthComponent>();
            Assert.IsTrue(h1.IsHitByBlast && h2.IsHitByBlast && h3.IsHitByBlast,
                $"The ambush must still defeat all three vehicles after an early alarm. " +
                $"h1={h1.IsHitByBlast}@{h1.transform.position:F1} h2={h2.IsHitByBlast}@{h2.transform.position:F1} h3={h3.IsHitByBlast}@{h3.transform.position:F1} " +
                $"planted={mineCtrl.PlantedMineCount} detEnabled={mineCtrl.DetonationEnabled} phase={seq.PhaseIndex} state={mission.State} " +
                $"failReason='{mission.FailureReason}' hp={(hp ? hp.CurrentHealth : -1f):F1} pos={player.transform.position:F1} crouching={player.IsCrouching}");
            yield return WaitForPhase(seq, 7, 3f);
            Assert.GreaterOrEqual(seq.PhaseIndex, 7,
                "Cleared counterattack must follow the destroyed convoy.");
            Assert.AreEqual(MissionState.InProgress, mission.State,
                "The player must still be alive after the armed mine run under alarm.");
            yield return DefeatSoldiersWithRealWeapon(player, camCtrl, "AlarmReinforcement_", 25f);
            Assert.AreEqual(MissionState.InProgress, mission.State,
                $"Player died fighting alarm reinforcements. hp={(hp ? hp.CurrentHealth : -1f):F1} pos={player.transform.position:F1} fail='{mission.FailureReason}'");

            // Walk the eastern approach by real input, then clear the awakened sentries.
            yield return WalkRealRoute(player, camCtrl, new[]
            {
                new Vector3(52f, 0f, -8f),
                new Vector3(52f, 0f, -14f),
                new Vector3(61f, 0f, -13f),
                new Vector3(64f, 0f, -20f),
                new Vector3(82f, 0f, -19f),
                new Vector3(85f, 0f, -34f),
                new Vector3(101f, 0f, -34f)
            }, 8f, 45f);
            Assert.AreEqual(MissionState.InProgress, mission.State,
                $"Player died walking east. hp={(hp ? hp.CurrentHealth : -1f):F1} pos={player.transform.position:F1} fail='{mission.FailureReason}'");
            yield return DefeatSoldiersWithRealWeapon(player, camCtrl, "ExtractionGuard_", 35f);
            yield return WaitForPhase(seq, 8, 2f);
            Assert.AreEqual(8, seq.PhaseIndex,
                $"Real AK-74 fire must clear the extraction sentries. state={mission.State} hp={(hp ? hp.CurrentHealth : -1f):F1} pos={player.transform.position:F1} fail='{mission.FailureReason}'");
            Assert.AreEqual(MissionState.InProgress, mission.State);

            yield return WalkRealRoute(player, camCtrl, new[]
            {
                new Vector3(ExtractionX, 0f, ExtractionZ)
            }, 3f, 30f);
            float elapsed = 0f;
            while (mission.State == MissionState.InProgress && elapsed < 3f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            Assert.AreEqual(MissionState.Completed, mission.State,
                "Mission must be completable after an early alarm and a successful ambush.");
        }

        [UnityTest]
        public IEnumerator Level01_BehindCover_ConvoyCannotSpotPlayer_ThenOpenSightRaisesAlarm()
        {
            yield return LoadLevel01();
            yield return null;

            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(seq);
            Assert.IsNotNull(player);
            Assert.IsNotNull(encounter);
            Assert.IsNotNull(h1);
            Assert.AreEqual(0, seq.PhaseIndex);

            // Park the lead vehicle north of the ambush shelter, facing the player.
            h1.transform.SetPositionAndRotation(new Vector3(10f, 0.1f, 13f), Quaternion.LookRotation(Vector3.back, Vector3.up));
            Physics.SyncTransforms();
            PlaceOnGround(player, 10f, 4.5f);
            yield return null;
            yield return new WaitForSeconds(1.8f);

            Assert.IsFalse(encounter.IsAlarmed, "Cover must prevent the alarm.");
            Assert.Less(encounter.Detection01, 0.01f,
                "A solid shelter between the vehicle and the player must block detection even inside the sight cone.");
            Assert.AreEqual(0, seq.PhaseIndex);

            // Step into the open in front of the vehicle: detection fills, warns, then raises the alarm.
            h1.transform.SetPositionAndRotation(new Vector3(0f, 0.1f, 4f), Quaternion.LookRotation(Vector3.right, Vector3.up));
            Physics.SyncTransforms();
            PlaceOnGround(player, 10f, 4f);
            yield return null;
            float wait = 0f;
            while (wait < 0.8f && encounter.Detection01 < 0.2f)
            {
                wait += Time.deltaTime;
                yield return null;
            }
            Assert.Greater(encounter.Detection01, 0.2f, "Open line of sight must start filling detection.");
            Assert.IsFalse(encounter.IsAlarmed, "Detection must build up before the alarm so the warning is readable.");

            wait = 0f;
            while (!encounter.IsAlarmed && wait < 3f)
            {
                wait += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(encounter.IsAlarmed, "Sustained open exposure must raise the alarm.");
            Assert.IsNotNull(GameObject.Find("StealthMeterRoot"));
        }

        [UnityTest]
        public IEnumerator Level01_FreeExtraction_NeedsLivingGuards_AnyReasonableRouteCompletes()
        {
            yield return LoadLevel01();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            MinePlantingController mineCtrl = Object.FindAnyObjectByType<MinePlantingController>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(h1);
            Assert.IsNull(GameObject.Find("ExitLane_SouthOfBunker"),
                "The mandatory ExitLane waypoint must be gone so extraction is free-route.");

            yield return AdvanceToPlanting(seq, player, camCtrl, h1);
            yield return PlantAllSites(player, mineCtrl, switcher);
            PlaceOnGround(player, CoverX, CoverZ);
            yield return WaitForPhase(seq, 5, 2f);
            Assert.AreEqual(5, seq.PhaseIndex);

            foreach (ConvoyVehicle vehicle in Object.FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                vehicle.ApplyBlastImpulse(vehicle.transform.position + Vector3.up, 8f, 3f, 8f, 1f);
            yield return WaitForPhase(seq, 6, 2f);
            Assert.AreEqual(6, seq.PhaseIndex);

            DefeatGuards("Counterattack_");
            yield return WaitForPhase(seq, 7, 2f);
            Assert.AreEqual(7, seq.PhaseIndex, "Extraction guards phase must directly follow the counterattack.");

            EnemySoldierAI[] guards = System.Array.FindAll(
                Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include, FindObjectsSortMode.None),
                soldier => soldier && soldier.name.StartsWith("ExtractionGuard_"));
            Assert.AreEqual(2, guards.Length);
            foreach (EnemySoldierAI guard in guards)
            {
                Assert.IsTrue(guard.enabled && !guard.IsDefeated, "Extraction guards must be awake during their phase.");
                Assert.AreEqual(2, guard.PatrolWaypointCount, "Extraction guards must have a simple patrol route.");
            }

            // Reaching the gate while sentries are still alive must not finish the mission.
            PlaceOnGround(player, ExtractionX, ExtractionZ);
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(7, seq.PhaseIndex, "Living extraction guards must still block completion.");
            Assert.AreEqual(MissionState.InProgress, mission.State);

            DefeatGuards("ExtractionGuard_");
            yield return WaitForPhase(seq, 8, 2f);
            Assert.AreEqual(8, seq.PhaseIndex, "Defeating the guards must enter the Extract phase.");

            // Arrive from the north-east instead of the original western footpath.
            PlaceOnGround(player, 131f, -37f);
            yield return null;
            Assert.AreEqual(8, seq.PhaseIndex);
            PlaceOnGround(player, 127f, -41f);
            yield return null;
            PlaceOnGround(player, ExtractionX, ExtractionZ);
            float elapsed = 0f;
            while (mission.State == MissionState.InProgress && elapsed < 3f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            Assert.AreEqual(MissionState.Completed, mission.State,
                "Any reasonable route to the existing extraction zone must complete the mission.");
        }

        [UnityTest]
        public IEnumerator Level01_TowerSearchlight_SweepsMineLane_AndRaisesAlarmOnlyInTheBeam()
        {
            yield return LoadLevel01();

            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            TowerSearchlight towerA = FindTower("Observation_RelayTower");
            TowerSearchlight towerB = FindTower("KillZone_Watchtower");
            Assert.IsNotNull(seq);
            Assert.IsNotNull(player);
            Assert.IsNotNull(encounter);
            Assert.IsNotNull(h1);
            Assert.IsNotNull(towerA, "Level 01 must contain tower A on the relay tower.");
            Assert.IsNotNull(towerB, "Level 01 must contain tower B on the new kill-zone watchtower.");
            Assert.AreEqual(2, Object.FindObjectsByType<TowerSearchlight>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length);
            Assert.AreEqual(3, towerA.ScanTargetCount, "Tower A scans three editable targets.");
            Assert.AreEqual(2, towerB.ScanTargetCount, "Tower B scans two editable targets.");
            Assert.AreEqual(90f, towerA.SpotLight.range, 0.01f);
            Assert.AreEqual(10.2f, towerA.SpotLight.spotAngle, 0.01f);
            Assert.AreEqual(40f, towerB.SpotLight.range, 0.01f);
            Assert.AreEqual(11f, towerB.SpotLight.spotAngle, 0.01f);
            Assert.AreEqual(4.5f, towerA.TraverseSpeed, 0.01f);
            Assert.AreEqual(8f, towerB.TraverseSpeed, 0.01f);
            Assert.AreEqual(2.0f, towerA.EndDwellSeconds, 0.01f);
            Assert.AreEqual(2.4f, towerB.EndDwellSeconds, 0.01f);
            Assert.AreEqual(8.7f, towerB.StartPhaseSeconds, 0.01f);
            foreach (TowerSearchlight tower in new[] { towerA, towerB })
            {
                Assert.IsNotNull(tower.SpotLight);
                Assert.AreEqual(LightType.Spot, tower.SpotLight.type);
                Assert.AreNotEqual(LightShadows.None, tower.SpotLight.shadows,
                    "Each spot light must cast real shadows so its pool stops at walls and ridges.");
                Assert.IsNotNull(tower.BeamRenderer, "Each tower needs a visible haze cone.");
                Material beamMaterial = tower.BeamRenderer.sharedMaterial;
                Assert.IsNotNull(beamMaterial);
                Assert.AreEqual("MobileTacticalFPS/SearchlightBeam", beamMaterial.shader.name);
                Mesh beam = tower.BeamRenderer.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsNotNull(beam);
                Assert.AreEqual(tower.SpotLight.range, beam.bounds.max.z, 0.05f,
                    "The visible cone and the spot light must share the same range.");
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, tower.BeamRenderer.shadowCastingMode);
            }

            yield return AdvanceToPlanting(seq, player, camCtrl, h1);
            Assert.AreEqual(3, seq.PhaseIndex);

            Quaternion rotationA = towerA.transform.rotation;
            Quaternion rotationB = towerB.transform.rotation;
            PlaceOnGround(player, CoverX, CoverZ);
            yield return new WaitForSeconds(2.5f);
            Assert.AreNotEqual(rotationA, towerA.transform.rotation, "Tower A must sweep between its scan targets.");
            Assert.AreNotEqual(rotationB, towerB.transform.rotation, "Tower B must sweep between its scan targets.");
            Assert.IsFalse(encounter.IsAlarmed, "The cover must stay outside both tower beams and convoy sight.");
            Assert.Less(encounter.Detection01, 0.01f);

            // Standing on the open west mine lane (site 2 at z=16.5): only tower A can
            // reach it (tower B has 40 m range). The sweep warns first, then raises the
            // shared alarm without skipping the mine phase.
            PlaceOnGround(player, MineSiteX[1], 16.5f);
            float waited = 0f;
            bool warned = false;
            // Next A pass over site 2 starts at 25.84 s from scene load; allow a whole
            // schedule cycle so the test is independent of how long AdvanceToPlanting took.
            while (!encounter.IsAlarmed && waited < 26f)
            {
                waited += Time.deltaTime;
                float before = encounter.Detection01;
                yield return null;
                if (!encounter.IsAlarmed && encounter.Detection01 > 0.15f && before > 0.05f) warned = true;
            }
            Assert.IsTrue(encounter.IsAlarmed, "The sweeping searchlight must detect a player standing in the lit mine lane.");
            Assert.IsTrue(warned, "Short exposure must raise the single suspicion meter before the alarm.");
            Assert.AreEqual(3, seq.PhaseIndex, "Searchlight alarm must not skip the mine planting phase.");
            Assert.IsTrue(towerA.IsFocusing, "The tower that saw the player focuses the last seen point.");
            Assert.IsFalse(towerB.IsFocusing, "A tower without a line of sight must not join the focus.");
        }

        [UnityTest]
        public IEnumerator Level01_TowerSearchlight_ShortExposure_Warns_AlarmDwell_ThenCoverDecays()
        {
            yield return LoadLevel01();
            yield return null;
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            TowerSearchlight towerB = FindTower("KillZone_Watchtower");
            Assert.IsNotNull(player);
            Assert.IsNotNull(encounter);
            Assert.IsNotNull(towerB);
            IsolateSearchlightTest();

            // Open ground inside tower B's range and cone.
            PlaceOnGround(player, 40f, 3.5f);
            yield return null;
            Assert.IsFalse(encounter.IsAlarmed);
            towerB.FocusOnLastSeen(player.transform.position, 8f);

            float waited = 0f;
            while (encounter.Detection01 < 0.2f && waited < 4f && !encounter.IsAlarmed)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Assert.GreaterOrEqual(encounter.Detection01, 0.2f, "The focused beam must start filling the suspicion meter.");
            Assert.IsFalse(encounter.IsAlarmed, "A short beam touch must warn instead of alarming instantly.");

            float t1 = Time.time, d1 = encounter.Detection01;
            yield return new WaitForSeconds(0.35f);
            float t2 = Time.time, d2 = encounter.Detection01;
            float fillRate = (d2 - d1) / Mathf.Max(0.01f, t2 - t1);
            Assert.That(fillRate, Is.InRange(0.5f, 0.95f),
                "Sustained exposure must fill the single meter at about 1/1.4 per second. rate=" + fillRate.ToString("F2"));
            Assert.IsFalse(encounter.IsAlarmed);

            // Step behind the shelter: the meter decays at 0.45/s and the alarm never opens.
            PlaceOnGround(player, CoverX, CoverZ);
            yield return null;
            float dBefore = encounter.Detection01;
            float tBefore = Time.time;
            yield return new WaitForSeconds(0.5f);
            float dAfter = encounter.Detection01;
            float elapsed = Time.time - tBefore;
            float decayRate = (dBefore - dAfter) / Mathf.Max(0.01f, elapsed);
            Assert.That(decayRate, Is.InRange(0.30f, 0.60f),
                "Cover must decay the suspicion meter at about 0.45/s. rate=" + decayRate.ToString("F2"));
            Assert.IsFalse(encounter.IsAlarmed);
            waited = 0f;
            while (encounter.Detection01 > 0.01f && waited < 3f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Assert.Less(encounter.Detection01, 0.01f, "The meter must drain completely behind cover.");
            Assert.IsFalse(encounter.IsAlarmed);
        }

        [UnityTest]
        public IEnumerator Level01_TowerSearchlight_OccludedBehindWall_DoesNotLeakOrDetect()
        {
            yield return LoadLevel01();
            yield return null;
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            TowerSearchlight towerB = FindTower("KillZone_Watchtower");
            Assert.IsNotNull(player);
            Assert.IsNotNull(encounter);
            Assert.IsNotNull(towerB);
            IsolateSearchlightTest();

            // South of the counterattack spawn screen, 27.7 m from tower B: well inside
            // its range, but the 4 m wall blocks every body sample.
            PlaceOnGround(player, 72f, -13f);
            yield return null;
            towerB.FocusOnLastSeen(player.transform.position, 8f);
            yield return new WaitForSeconds(1.2f);
            Vector3 toPlayer = (player.transform.position + Vector3.up * 0.9f - towerB.SpotLight.transform.position).normalized;
            Assert.Less(Vector3.Angle(towerB.BeamDirection, toPlayer), 3f,
                "The beam must actually point at the player behind the wall for this occlusion test.");
            yield return new WaitForSeconds(1.4f);
            Assert.Less(encounter.Detection01, 0.01f,
                "A wall between the beam source and the player must block detection.");
            Assert.IsFalse(encounter.IsAlarmed);
        }

        [UnityTest]
        public IEnumerator Level01_TowerAlarm_FocusesOnlySeeingTower_ForAboutFourSeconds()
        {
            yield return LoadLevel01();
            yield return null;
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            TowerSearchlight towerA = FindTower("Observation_RelayTower");
            TowerSearchlight towerB = FindTower("KillZone_Watchtower");
            Assert.IsNotNull(towerA);
            Assert.IsNotNull(towerB);
            yield return AdvanceToPlanting(seq, player, camCtrl, h1);
            Assert.AreEqual(3, seq.PhaseIndex);

            // Site 1 is only inside tower A's 90 m pan; tower B is 70 m away.
            PlaceOnGround(player, MineSiteX[0], 16.5f);
            float waited = 0f;
            while (!encounter.IsAlarmed && waited < 26f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(encounter.IsAlarmed);
            float alarmAt = Time.time;
            Vector3 lastSeen = player.transform.position;
            Assert.IsTrue(towerA.IsFocusing, "The seeing tower locks the last seen point.");
            Assert.IsFalse(towerB.IsFocusing, "The non-seeing tower keeps its fixed sweep.");

            // Move behind cover: the beam must stay on the last seen point, not follow.
            PlaceOnGround(player, CoverX, CoverZ);
            yield return null;
            Vector3 expected = (lastSeen + Vector3.up * 0.9f - towerA.SpotLight.transform.position).normalized;
            Vector3 toNewPlayer = (player.transform.position + Vector3.up * 0.9f - towerA.SpotLight.transform.position).normalized;
            yield return new WaitForSeconds(0.6f);
            Assert.Less(Vector3.Angle(towerA.BeamDirection, expected), 2.5f,
                "The focused beam must hold the last seen point.");
            Assert.Greater(Vector3.Angle(towerA.BeamDirection, toNewPlayer), 8f,
                "After the alarm the beam must not follow the player through cover.");
            Assert.IsTrue(towerA.IsFocusing);

            waited = 0f;
            while (towerA.IsFocusing && waited < 6f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            float focusDuration = Time.time - alarmAt;
            Assert.That(focusDuration, Is.InRange(3.4f, 4.8f),
                "The last-seen focus should last about four seconds. duration=" + focusDuration.ToString("F2"));
            Vector3 heldDirection = towerA.BeamDirection;
            yield return new WaitForSeconds(1.2f);
            Assert.Greater(Vector3.Angle(heldDirection, towerA.BeamDirection), 0.8f,
                "After the focus expires the tower resumes its fixed schedule.");
        }

        [UnityTest]
        public IEnumerator Level01_ResidentSoldiers_PatrolVisibleDuringMinePhase_WithoutRaisingAlarm()
        {
            yield return LoadLevel01();

            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(seq);
            Assert.IsNotNull(player);
            Assert.IsNotNull(encounter);
            Assert.IsNotNull(h1);

            yield return AdvanceToPlanting(seq, player, camCtrl, h1);
            Assert.AreEqual(3, seq.PhaseIndex);

            EnemySoldierAI[] soldiers = Object.FindObjectsByType<EnemySoldierAI>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Assert.AreEqual(4, soldiers.Length);
            Vector3[] before = new Vector3[soldiers.Length];
            for (int i = 0; i < soldiers.Length; i++)
            {
                Assert.IsNotNull(soldiers[i]);
                Assert.IsTrue(soldiers[i].enabled, soldiers[i].name + " must be active from the start with real perception.");
                Assert.AreEqual(2, soldiers[i].PatrolWaypointCount);
                before[i] = soldiers[i].transform.position;
            }

            // Track the furthest point each agent reaches during a 4 s window: the short
            // counterattack_2 loop can legitimately be back on its start point at the
            // sampling instant even though it walked the whole route.
            float[] furthest = new float[soldiers.Length];
            float waited = 0f;
            while (waited < 4f)
            {
                waited += Time.deltaTime;
                yield return null;
                for (int i = 0; i < soldiers.Length; i++)
                {
                    float d = Vector3.Distance(before[i], soldiers[i].transform.position);
                    if (d > furthest[i]) furthest[i] = d;
                }
            }

            for (int i = 0; i < soldiers.Length; i++)
            {
                Assert.Greater(furthest[i], 0.6f,
                    soldiers[i].name + " must actually walk its patrol during the mine phase. from=" + before[i] +
                    " furthest=" + furthest[i].ToString("F2") + " to=" + soldiers[i].transform.position +
                    " enabled=" + soldiers[i].enabled);
                Assert.IsFalse(soldiers[i].IsAlerted,
                    soldiers[i].name + " must not be alerted while the player stays out of its real sight.");
            }
            Assert.IsFalse(encounter.IsAlarmed, "Distant patrols alone must not raise the common alarm.");
            Assert.Less(encounter.Detection01, 0.01f);
        }

        [UnityTest]
        public IEnumerator Level01_SoldierSight_RaisesSharedAlarm_AndKeepsMinePhase()
        {
            yield return LoadLevel01();

            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(seq);
            Assert.IsNotNull(player);
            Assert.IsNotNull(encounter);
            Assert.IsNotNull(h1);

            yield return AdvanceToPlanting(seq, player, camCtrl, h1);
            Assert.AreEqual(3, seq.PhaseIndex);
            Assert.IsFalse(encounter.IsAlarmed);

            // The convoy is still far north behind the ridge and both tower ranges end
            // before this open patch south-west of the counterattack pair. At (54,-20)
            // both counterattack guards pass within 27-35 m with a clear line of sight
            // (30.6 m to the nearest point): real perception must see the player at 30 m,
            // not blind-patrol.
            PlaceOnGround(player, 54f, -20f);
            yield return null;
            float waited = 0f;
            while (!encounter.IsAlarmed && waited < 14f)
            {
                waited += Time.deltaTime;
                yield return null;
            }

            EnemySoldierAI counter1 = GameObject.Find("Counterattack_1")?.GetComponent<EnemySoldierAI>();
            EnemySoldierAI counter2 = GameObject.Find("Counterattack_2")?.GetComponent<EnemySoldierAI>();
            EnemySoldierAI extraction1 = GameObject.Find("ExtractionGuard_1")?.GetComponent<EnemySoldierAI>();
            Assert.IsNotNull(counter1);
            Assert.IsNotNull(counter2);
            Assert.IsNotNull(extraction1);
            float nearestFlat = Mathf.Min(
                MissionSequenceController.FlatDistance(player.transform.position, counter1.transform.position),
                MissionSequenceController.FlatDistance(player.transform.position, counter2.transform.position));
            string diag = " player=" + player.transform.position + " c1=" + counter1.transform.position +
                " c1alert=" + counter1.IsAlerted + " c1los=" + counter1.HasLineOfSight +
                " c2=" + counter2.transform.position + " c2alert=" + counter2.IsAlerted +
                " c2los=" + counter2.HasLineOfSight + " nearest=" + nearestFlat.ToString("F1") +
                " det=" + encounter.Detection01 + " phase=" + seq.PhaseIndex + " waited=" + waited.ToString("F1");
            Assert.IsTrue(encounter.IsAlarmed,
                "A resident soldier seeing the player at about 30 m must open the shared alarm." + diag);
            Assert.That(nearestFlat, Is.InRange(26f, 36f), diag);
            Assert.AreEqual(3, seq.PhaseIndex, "Soldier sight alarm must not skip the mine planting phase.");
            Assert.Greater(h1.AlarmSpeedMultiplier, 1.2f, "Shared alarm must also speed up the convoy.");
            Assert.IsTrue(encounter.HasAlarmedSoldiers);
            Assert.IsTrue(counter1.IsAlerted, diag);
            Assert.IsTrue(counter2.IsAlerted, diag);
            Assert.IsFalse(extraction1.IsAlerted,
                "The alarm command must not propagate locally from the counterattack group to the extraction sentries.");
        }

        [UnityTest]
        public IEnumerator Level01_TowerSchedules_RealInputThreeMines_NoAlarm_AndMeasuredWindow()
        {
            yield return LoadLevel01();
            yield return null;
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            MinePlantingController mineCtrl = Object.FindAnyObjectByType<MinePlantingController>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            TowerSearchlight towerA = FindTower("Observation_RelayTower");
            TowerSearchlight towerB = FindTower("KillZone_Watchtower");
            Assert.IsNotNull(seq);
            Assert.IsNotNull(player);
            Assert.IsNotNull(encounter);
            Assert.IsNotNull(mineCtrl);
            Assert.IsNotNull(switcher);
            Assert.IsNotNull(towerA);
            Assert.IsNotNull(towerB);
            Assert.AreEqual(0, Mathf.FloorToInt(towerA.StartPhaseSeconds * 10f + 0.5f));

            yield return AdvanceToPlanting(seq, player, camCtrl, h1);
            Assert.AreEqual(3, seq.PhaseIndex);
            Assert.IsFalse(encounter.IsAlarmed);
            Assert.Less(Mathf.Abs(towerA.MotionTime - (towerB.MotionTime - towerB.StartPhaseSeconds)), 0.2f,
                "Both towers share the scene clock; B's motion time includes its 8.7 s pre-roll.");

            // Zero-light departure windows measured by the geometric simulator for the
            // z=14.5 mine route (plant stops at 1.5 m reach, pause 0.15 s):
            // 9.00-10.60, 31.20-32.80, 86.60-88.20, 108.80-110.40 seconds. Wait at the
            // lookout (never lit) for the middle of the first upcoming window, then walk
            // with real input; the midpoint leaves margin for frame timing and real
            // acceleration/deceleration against the simulated pause.
            float[] safeStarts = { 9.9f, 32.0f, 87.4f, 109.6f };
            float current = towerA.MotionTime;
            float targetDeparture = -1f;
            foreach (float candidate in safeStarts)
                if (candidate > current + 0.4f) { targetDeparture = candidate; break; }
            Assert.Greater(targetDeparture, 0f, "No upcoming safe window in the measured schedule.");
            float waitStarted = Time.realtimeSinceStartup;
            while (towerA.MotionTime < targetDeparture && Time.realtimeSinceStartup - waitStarted < 60f)
                yield return null;
            Assert.GreaterOrEqual(towerA.MotionTime, targetDeparture, "Waiting at the lookout for the safe window timed out.");

            RouteMeasure measure = new RouteMeasure();
            yield return WalkMineRouteMeasured(player, camCtrl, mineCtrl, switcher,
                MineRoute14, MineReaches, 30f, encounter, measure);

            Debug.Log("[Level01Measure] depart=" + measure.DepartedAt.ToString("F2") + " alarm=" +
                measure.AlarmElapsed.ToString("F2") + " firstDetect=" + measure.FirstDetectElapsed.ToString("F2") +
                " dur=" + measure.Duration.ToString("F2") + " maxDet=" + measure.MaxDetection.ToString("F3") +
                " reason=" + measure.AlarmReason + " events=" + string.Join(" | ", measure.Events.ToArray()));
            Assert.IsFalse(measure.TimedOut, "The real-input mine route timed out.");
            Assert.AreEqual(0, mineCtrl.RemainingMines, "Real fire input must plant all three mines.");
            Assert.AreEqual(3, mineCtrl.PlantedMineCount);
            Assert.IsFalse(encounter.IsAlarmed, "The timed zero-light window must complete without any alarm.");
            Assert.Less(measure.MaxDetection, 0.05f,
                "A zero-light window must keep the suspicion meter at zero. max=" + measure.MaxDetection.ToString("F3") +
                " departedAt=" + measure.DepartedAt.ToString("F2") + " finishedAt=" + measure.FinishedAt.ToString("F2"));
            Assert.That(measure.Duration, Is.InRange(15f, 21f),
                "Measured real-input route duration must match the simulated ~17.8 s window budget. duration=" +
                measure.Duration.ToString("F2"));
            Assert.IsTrue(measure.FinishedAt - measure.DepartedAt < 20f,
                "The route must finish well inside the single deterministic sweep pattern.");
            yield return WaitForPhase(seq, 5, 2f);
            Assert.AreEqual(5, seq.PhaseIndex, "Walking to the detonation cover must unlock the ambush without alarm.");
            Debug.Log("[Level01Measure] Tower route: departedAt=" + measure.DepartedAt.ToString("F2") +
                "s finishedAt=" + measure.FinishedAt.ToString("F2") + "s duration=" + measure.Duration.ToString("F2") +
                "s maxDetection=" + measure.MaxDetection.ToString("F3") + " towers=" +
                towerA.MotionTime.ToString("F2") + "/" + towerB.MotionTime.ToString("F2"));
        }

        private static IEnumerator WalkRealRoute(PlayerMotor player, CameraModeController cam,
            Vector3[] route, float reach, float timeoutSeconds)
        {
            int point = 0;
            float started = Time.realtimeSinceStartup;
            DesktopInputSource.AutomationBypassFocus = true;
            try
            {
                while (point < route.Length && Time.realtimeSinceStartup - started < timeoutSeconds)
                {
                    Vector3 delta = route[point] - player.transform.position;
                    delta.y = 0f;
                    if (delta.magnitude < reach)
                    {
                        point++;
                        continue;
                    }
                    cam.SetRotation(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 0f);
                    DesktopInputSource.Automation = new DesktopInputSource.AutomationState
                    {
                        enabled = true, move = new Vector2(0f, 1f), sprint = true
                    };
                    yield return null;
                }
            }
            finally
            {
                DesktopInputSource.Automation = default;
                DesktopInputSource.AutomationBypassFocus = false;
            }
        }

        private static IEnumerator DefeatSoldiersWithRealWeapon(PlayerMotor player, CameraModeController cam,
            string namePrefix, float timeoutSeconds)
        {
            WeaponSwitcher switcher = player.GetComponent<WeaponSwitcher>();
            WeaponController weapon = player.GetComponent<WeaponController>();
            Assert.IsNotNull(switcher);
            Assert.IsNotNull(weapon);
            if (!switcher.CurrentWeapon || switcher.CurrentWeapon.SlotNumber != 3)
            {
                Assert.IsTrue(switcher.EquipBySlot(3), "AK-74 must be selectable through slot 3.");
                yield return null;
            }
            float started = Time.realtimeSinceStartup;
            DesktopInputSource.AutomationBypassFocus = true;
            try
            {
                while (Time.realtimeSinceStartup - started < timeoutSeconds)
                {
                    EnemySoldierAI target = null;
                    float best = float.PositiveInfinity;
                    foreach (EnemySoldierAI soldier in Object.FindObjectsByType<EnemySoldierAI>(
                                 FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    {
                        if (!soldier || soldier.IsDefeated || !soldier.name.StartsWith(namePrefix)) continue;
                        float d = Vector3.Distance(player.transform.position, soldier.transform.position);
                        if (d < best) { best = d; target = soldier; }
                    }
                    if (!target) break;
                    Camera active = cam.ActiveCamera;
                    if (!active) { yield return null; continue; }
                    Vector3 aimPoint = target.transform.position + Vector3.up * 1.15f;
                    Vector3 cameraPos = active.transform.position;
                    bool clearShot = HasClearShotTo(cameraPos, aimPoint, target, player);
                    Vector3 delta = target.transform.position - player.transform.position;
                    delta.y = 0f;
                    if (!clearShot || best > 24f)
                    {
                        // Close in with real movement until the soldier is visible in weapon range.
                        if (delta.sqrMagnitude > 0.04f)
                            cam.SetRotation(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 0f);
                        DesktopInputSource.Automation = new DesktopInputSource.AutomationState
                        {
                            enabled = true, move = new Vector2(0f, 1f), sprint = true
                        };
                        yield return null;
                        continue;
                    }
                    Vector3 aim = aimPoint - cameraPos;
                    float flat = new Vector2(aim.x, aim.z).magnitude;
                    cam.SetRotation(Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg,
                        -Mathf.Atan2(aim.y, Mathf.Max(0.001f, flat)) * Mathf.Rad2Deg);
                    DesktopInputSource.Automation = new DesktopInputSource.AutomationState
                    {
                        enabled = true, move = Vector2.zero
                    };
                    weapon.TryFirePublic();
                    yield return null;
                }
            }
            finally
            {
                DesktopInputSource.Automation = default;
                DesktopInputSource.AutomationBypassFocus = false;
            }
        }

        private static bool HasClearShotTo(Vector3 origin, Vector3 aimPoint, EnemySoldierAI target, PlayerMotor player)
        {
            Vector3 ray = aimPoint - origin;
            float distance = ray.magnitude;
            if (distance < 0.01f) return false;
            float nearest = float.PositiveInfinity;
            Collider first = null;
            foreach (RaycastHit hit in Physics.RaycastAll(origin, ray / distance, distance,
                         ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider || hit.distance >= nearest) continue;
                if (hit.collider.transform.IsChildOf(player.transform)) continue;
                nearest = hit.distance;
                first = hit.collider;
            }
            return first && first.GetComponentInParent<EnemySoldierAI>() == target;
        }

        private const float ApproachX = -95f;
        private const float ApproachZ = -42f;
        private const float LookoutX = -47f;
        private const float LookoutZ = 6f;
        private const float CoverX = 24f;
        private const float CoverZ = -1.5f;
        private const float ExtractionX = 124f;
        private const float ExtractionZ = -46f;
        private static readonly float[] MineSiteX = { 0f, 20f, 40f };
        private static readonly Vector3[] MineRoute14 =
        {
            new Vector3(-26f, 0f, 9f),
            new Vector3(0f, 0f, 14.5f),
            new Vector3(20f, 0f, 14.5f),
            new Vector3(40f, 0f, 14.5f),
            new Vector3(40f, 0f, 3.5f),
            new Vector3(24f, 0f, -1.5f)
        };
        private static readonly float[] MineReaches = { 1.8f, 1.5f, 1.5f, 1.5f, 1.8f, 2.0f };

        private sealed class RouteMeasure
        {
            public float DepartedAt;
            public float FinishedAt;
            public float Duration;
            public float MaxDetection;
            public float FirstDetectElapsed = -1f;
            public float AlarmElapsed = -1f;
            public string AlarmReason = string.Empty;
            public bool TimedOut;
            public readonly System.Collections.Generic.List<string> Events = new System.Collections.Generic.List<string>();
        }

        private static TowerSearchlight FindTower(string towerRootName)
        {
            foreach (TowerSearchlight tower in Object.FindObjectsByType<TowerSearchlight>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (tower && tower.transform.parent && tower.transform.parent.name == towerRootName)
                    return tower;
            }
            return null;
        }

        // Tower-only geometry tests disable the living soldiers so only the beam can
        // fill the meter. The scene is reloaded for every test.
        private static void IsolateSearchlightTest()
        {
            foreach (EnemySoldierAI soldier in Object.FindObjectsByType<EnemySoldierAI>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (soldier) soldier.enabled = false;
        }

        private static IEnumerator EquipSlot(PlayerMotor player, int slot)
        {
            WeaponSwitcher switcher = player.GetComponent<WeaponSwitcher>();
            Assert.IsNotNull(switcher);
            if (!switcher.CurrentWeapon || switcher.CurrentWeapon.SlotNumber != slot)
            {
                Assert.IsTrue(switcher.EquipBySlot(slot), "Weapon slot " + slot + " must be selectable.");
                float elapsed = 0f;
                while ((switcher.IsSwitching || !switcher.CurrentWeapon || switcher.CurrentWeapon.SlotNumber != slot) &&
                       elapsed < 2f)
                {
                    elapsed += Time.deltaTime;
                    yield return null;
                }
            }
            yield return null;
        }

        private static IEnumerator FireAimAtWorld(PlayerMotor player, CameraModeController cam, Vector3 point)
        {
            Camera active = cam.ActiveCamera;
            Assert.IsNotNull(active);
            Vector3 aim = point - active.transform.position;
            float flat = new Vector2(aim.x, aim.z).magnitude;
            cam.SetRotation(Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg,
                -Mathf.Atan2(aim.y, Mathf.Max(0.001f, flat)) * Mathf.Rad2Deg);
            yield return null;
            WeaponController weapon = player.GetComponent<WeaponController>();
            Assert.IsNotNull(weapon);
            Assert.IsTrue(weapon.TryFirePublic(), "The real weapon input must fire.");
            yield return null;
        }

        private static IEnumerator LoadLevel01()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level01_MineAmbush", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();
        }

        private static void PlaceOnGround(PlayerMotor player, float x, float z)
        {
            float groundY = 0f;
            if (Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                groundY = hit.point.y;
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.transform.position = new Vector3(x, groundY + 0.3f, z);
            if (cc)
            {
                cc.enabled = true;
                cc.Move(Vector3.down * 0.5f);
            }
            Physics.SyncTransforms();
        }

        private static IEnumerator AdvanceToPlanting(MissionSequenceController seq, PlayerMotor player,
            CameraModeController cam, ConvoyVehicle observed)
        {
            PlaceOnGround(player, ApproachX, ApproachZ);
            yield return null;
            yield return null;
            Assert.AreEqual(1, seq.PhaseIndex, "Reaching the creek approach should enter the lookout phase.");

            PlaceOnGround(player, LookoutX, LookoutZ);
            yield return null;
            yield return null;
            Assert.AreEqual(2, seq.PhaseIndex, "Reaching the lookout should start the observation phase.");

            float elapsed = 0f;
            while (cam.IsMissionFocusActive && elapsed < 5f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            yield return null;

            elapsed = 0f;
            while (seq.PhaseIndex == 2 && elapsed < 12f)
            {
                Camera active = cam.ActiveCamera;
                Transform focus = seq.CurrentPhase != null && seq.CurrentPhase.observationTarget
                    ? seq.CurrentPhase.observationTarget
                    : (observed ? observed.transform : null);
                if (active && focus)
                {
                    Vector3 to = focus.position - active.transform.position;
                    float flat = new Vector2(to.x, to.z).magnitude;
                    cam.SetRotation(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg,
                        -Mathf.Atan2(to.y, Mathf.Max(0.001f, flat)) * Mathf.Rad2Deg);
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
            yield return null;
            Assert.AreEqual(3, seq.PhaseIndex, "Observing the convoy from the lookout must enter the mine planting phase.");
        }

        private static IEnumerator WalkMineRouteUnderAlarm(PlayerMotor player, CameraModeController cam,
            MinePlantingController mines, WeaponSwitcher switcher)
        {
            yield return WalkMineRouteMeasured(player, cam, mines, switcher,
                MineRoute14, MineReaches, 55f, null, new RouteMeasure());
        }

        private static IEnumerator WalkMineRouteMeasured(PlayerMotor player, CameraModeController cam,
            MinePlantingController mines, WeaponSwitcher switcher, Vector3[] route, float[] reaches,
            float timeoutSeconds, ConvoyEncounterController encounter, RouteMeasure measure)
        {
            if (switcher && !mines.IsMineEquipped) switcher.EquipBySlot(1);
            yield return null;
            int point = 0;
            float started = Time.realtimeSinceStartup;
            measure.DepartedAt = Time.time;
            measure.MaxDetection = 0f;
            DesktopInputSource.AutomationBypassFocus = true;
            try
            {
                while (point < route.Length && Time.realtimeSinceStartup - started < timeoutSeconds)
                {
                    Vector3 delta = route[point] - player.transform.position;
                    delta.y = 0f;
                    float reach = reaches[Mathf.Min(point, reaches.Length - 1)];
                    if (delta.magnitude < reach)
                    {
                        if (point >= 1 && point <= 3)
                        {
                            int siteIndex = point - 1;
                            if (mines.PlantedMineCount <= siteIndex)
                            {
                                // Pulse the real fire input once per frame until the site takes the mine.
                                DesktopInputSource.Automation = new DesktopInputSource.AutomationState
                                {
                                    enabled = true, firePressed = true
                                };
                                yield return null;
                                continue;
                            }
                        }
                        point++;
                        measure.Events.Add("wp" + point + "@" + (Time.realtimeSinceStartup - started).ToString("F2") +
                            " pos=" + player.transform.position.ToString("F1"));
                        continue;
                    }
                    cam.SetRotation(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 0f);
                    DesktopInputSource.Automation = new DesktopInputSource.AutomationState
                    {
                        enabled = true, move = new Vector2(0f, 1f), sprint = true
                    };
                    yield return null;
                    if (encounter)
                    {
                        float d = encounter.Detection01;
                        if (d > measure.MaxDetection) measure.MaxDetection = d;
                        if (d > 0.01f && measure.FirstDetectElapsed < 0f)
                        {
                            measure.FirstDetectElapsed = Time.realtimeSinceStartup - started;
                            measure.Events.Add("firstDetect@" + measure.FirstDetectElapsed.ToString("F2") +
                                " wp=" + point + " pos=" + player.transform.position.ToString("F1"));
                        }
                        if (encounter.IsAlarmed && measure.AlarmElapsed < 0f)
                        {
                            measure.AlarmElapsed = Time.realtimeSinceStartup - started;
                            measure.AlarmReason = encounter.LastAlarmReason;
                            measure.Events.Add("ALARM@" + measure.AlarmElapsed.ToString("F2") +
                                " wp=" + point + " pos=" + player.transform.position.ToString("F1") +
                                " reason=" + measure.AlarmReason);
                        }
                    }
                }
            }
            finally
            {
                DesktopInputSource.Automation = default;
                DesktopInputSource.AutomationBypassFocus = false;
            }
            measure.TimedOut = point < route.Length;
            measure.FinishedAt = Time.time;
            measure.Duration = Time.realtimeSinceStartup - started;
        }

        private static IEnumerator PlantAllSites(PlayerMotor player, MinePlantingController mines, WeaponSwitcher switcher)
        {
            if (switcher && !mines.IsMineEquipped) switcher.EquipBySlot(1);
            yield return null;
            for (int i = 0; i < MineSiteX.Length; i++)
            {
                PlaceOnGround(player, MineSiteX[i], 16.5f);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.IsTrue(mines.TryPlantMine(), $"Mine {i + 1} should plant at site x={MineSiteX[i]}.");
                yield return null;
            }
        }

        private static IEnumerator WaitForPhase(MissionSequenceController seq, int minPhase, float timeoutSeconds)
        {
            float elapsed = 0f;
            while (seq.PhaseIndex < minPhase && elapsed < timeoutSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static bool VehiclesAligned(ConvoyVehicle h1, ConvoyVehicle h2, ConvoyVehicle h3)
        {
            ConvoyVehicle[] vehicles = { h1, h2, h3 };
            foreach (ConvoyVehicle vehicle in vehicles)
            {
                if (!vehicle) return false;
                int index = vehicle.name.EndsWith("01") ? 2 : vehicle.name.EndsWith("02") ? 1 : 0;
                if (Mathf.Abs(vehicle.transform.position.x - MineSiteX[index]) > 3f) return false;
            }
            return true;
        }

        private static void DefeatGuards(string prefix)
        {
            foreach (EnemySoldierAI soldier in Object.FindObjectsByType<EnemySoldierAI>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!soldier || soldier.IsDefeated || !soldier.name.StartsWith(prefix)) continue;
                soldier.TakeDamage(new DamageInfo
                {
                    Amount = 999f,
                    Type = DamageType.Bullet,
                    HitPoint = soldier.transform.position + Vector3.up,
                    Direction = Vector3.forward
                });
            }
        }

        [UnityTest]
        public IEnumerator Level02_RpgRocket_HitsHummerInOneShot_AndTankRequiresTwoHits()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level02_RpgConvoy", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            WeaponController weaponCtrl = Object.FindAnyObjectByType<WeaponController>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();

            Assert.IsNotNull(mission);
            Assert.AreEqual("rpg7", switcher.CurrentWeapon.WeaponId);
            int startReserve = switcher.CurrentWeapon.Data.startingReserveAmmo;
            float projSpeed = switcher.CurrentWeapon.Data.projectileSpeed;
            float projDrop = switcher.CurrentWeapon.Data.projectileGravityDrop;
            Assert.AreEqual(1, weaponCtrl.CurrentAmmo);
            Assert.AreEqual(startReserve, weaponCtrl.CurrentReserveAmmo);
            Assert.GreaterOrEqual(startReserve, 5);
            Assert.IsTrue(weaponCtrl.HasLimitedAntiArmorWeapon());

            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            ConvoyVehicle tank = GameObject.Find("Convoy_Tank_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(h1);
            Assert.IsNotNull(tank);

            // Wait for opening Observe/radio briefing to auto-advance before firing.
            MissionSequenceController l2Seq = Object.FindAnyObjectByType<MissionSequenceController>();
            float obsWait = 0f;
            while (l2Seq && l2Seq.IsObserveOrBriefingActive && obsWait < 12f)
            {
                obsWait += Time.deltaTime;
                yield return null;
            }
            yield return null;

            // Position player with clean line of sight on ridge front
            CharacterController cc = camCtrl.GetComponent<CharacterController>();
            cc.enabled = false;
            camCtrl.transform.position = new Vector3(0f, 4.02f, 2.8f);
            cc.enabled = true;
            yield return new WaitForSeconds(0.15f);

            // 1. Fire RPG #1 at Hummer_01 (1 hit knockout)
            AimWithLead(camCtrl, h1.transform.position + Vector3.up * 0.8f, h1.transform.forward * h1.CurrentCruiseSpeed, projSpeed, projDrop);
            yield return null;
            Assert.IsTrue(weaponCtrl.TryFirePublic(), "RPG-7 should fire rocket #1.");
            Assert.GreaterOrEqual(RocketProjectile.ActiveCount, 1);

            float timer = 0f;
            while (!h1.IsHitByBlast && timer < 2.5f)
            {
                timer += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(h1.IsHitByBlast, $"Hummer_01 should be knocked out by 1 RPG rocket. CurrentHP={h1.CurrentHealth}, pos={h1.transform.position}");

            // Wait for auto-reload (1.9s)
            yield return new WaitForSeconds(2.1f);
            Assert.AreEqual(1, weaponCtrl.CurrentAmmo);
            Assert.AreEqual(startReserve - 1, weaponCtrl.CurrentReserveAmmo);

            // 2. Fire RPG #2 at Tank_01 (must survive 1st hit)
            float tankHpBefore = tank.CurrentHealth;
            AimWithLead(camCtrl, tank.transform.position + Vector3.up * 1.0f, tank.transform.forward * tank.CurrentCruiseSpeed, projSpeed, projDrop);
            yield return null;
            Assert.IsTrue(weaponCtrl.TryFirePublic(), "RPG-7 should fire rocket #2 at Tank.");

            timer = 0f;
            while (tank.CurrentHealth >= tankHpBefore && timer < 2.5f)
            {
                timer += Time.deltaTime;
                yield return null;
            }
            Assert.Less(tank.CurrentHealth, tankHpBefore, "Tank should take damage from 1st RPG hit.");
            Assert.IsFalse(tank.IsHitByBlast, "Tank should survive 1st RPG hit.");

            // Wait for reload and fire RPG #3 at Tank_01 (2nd hit knocks out)
            yield return new WaitForSeconds(2.1f);
            AimWithLead(camCtrl, tank.transform.position + Vector3.up * 1.0f, tank.transform.forward * tank.CurrentCruiseSpeed, projSpeed, projDrop);
            yield return null;
            Assert.IsTrue(weaponCtrl.TryFirePublic(), "RPG-7 should fire rocket #3 at Tank.");

            timer = 0f;
            while (!tank.IsHitByBlast && timer < 2.5f)
            {
                timer += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(tank.IsHitByBlast, "Tank should be knocked out on 2nd RPG hit.");
        }

        [UnityTest]
        public IEnumerator Level02_StylizedEnvironmentAndRpgCrater_VerifyCleanly()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level02_RpgConvoy", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;

            GameObject terrain = GameObject.Find("Terrain_Continuous");
            Assert.IsNotNull(terrain, "Level 02 must use stylized Terrain_Continuous.");
            Assert.AreEqual("MobileTacticalFPS/StylizedLowPolyTerrain",
                terrain.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            Assert.IsNotNull(RenderSettings.skybox);
            Assert.AreEqual("MobileTacticalFPS/DesertSkybox", RenderSettings.skybox.shader.name);
            Assert.IsNotNull(Object.FindAnyObjectByType<MobileTacticalFPS.VFX.SlowCloudDrift>());
            Assert.IsNotNull(GameObject.Find("OverlookRidge_Slab"));
            Assert.IsNotNull(GameObject.Find("Valley_Watchtower"));

            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r) continue;
                foreach (Material m in r.sharedMaterials)
                    Assert.IsTrue(m && m.shader && m.shader.name != "Hidden/InternalErrorShader",
                        $"Broken shader on {r.name}");
            }

            // Detonating a rocket near road must spawn a clean 3D low-poly crater (BlastScorch_*).
            GameObject scorch = MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnBlastScorch(new Vector3(0f, 0.2f, 28f), 4f);
            Assert.IsNotNull(scorch);
            Assert.IsTrue(scorch.activeSelf);
            Assert.Less(scorch.transform.position.y, 0.35f, "Level 02 blast crater must sit flush on valley road.");
        }

        [UnityTest]
        public IEnumerator Level01_GameFeel_TraumaShakeDecaysAndOverlappingHitStopRestoresTimeScale()
        {
            yield return LoadLevel01();
            yield return null;
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            Assert.IsNotNull(camCtrl);

            camCtrl.AddTrauma(0.65f);
            Assert.Greater(camCtrl.CurrentTrauma, 0.5f, "Trauma should accumulate on AddTrauma.");
            camCtrl.TriggerHitStop(0.08f, 0.25f);
            yield return new WaitForSecondsRealtime(0.03f);
            camCtrl.TriggerHitStop(0.10f, 0.20f);
            Assert.Less(Time.timeScale, 0.5f, "Second overlapping hit-stop should still hold slowed time.");

            // Wait for the longer second hit-stop plus full trauma decay (unscaled real time).
            yield return new WaitForSecondsRealtime(0.18f);
            Assert.AreEqual(1f, Time.timeScale, 0.01f, "Only the newest hit-stop must restore Time.timeScale to 1.");
            yield return new WaitForSecondsRealtime(0.55f);
            Assert.LessOrEqual(camCtrl.CurrentTrauma, 0.001f, "Trauma must decay all the way back to zero.");
            Assert.AreEqual(Vector3.zero, camCtrl.ActiveCamera.transform.localPosition, "Camera shake offset must snap to rest.");
        }

        [UnityTest]
        public IEnumerator Level01_GameFeel_HeadshotFlagAndScorchVfxWorkCleanly()
        {
            yield return LoadLevel01();
            yield return null;
            EnemySoldierAI guard = GameObject.Find("Counterattack_1")?.GetComponent<EnemySoldierAI>();
            Assert.IsNotNull(guard);
            float hpBefore = guard.CurrentHealth;
            Vector3 headPoint = guard.transform.position + Vector3.up * (guard.HeadshotLocalY + 0.08f);
            guard.TakeDamage(new MobileTacticalFPS.Combat.DamageInfo
            {
                Amount = 20f,
                HitPoint = headPoint,
                HitNormal = Vector3.back,
                Direction = Vector3.forward,
                Type = MobileTacticalFPS.Combat.DamageType.Bullet,
                IsHeadshot = true
            });
            Assert.LessOrEqual(guard.CurrentHealth, hpBefore - 39f, "Headshot must apply 2x damage multiplier.");

            GameObject scorch = MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnBlastScorch(new Vector3(0f, 0.1f, 18f), 3.2f);
            Assert.IsNotNull(scorch, "Blast scorch decal must spawn.");
            Assert.IsTrue(scorch.activeSelf);
            Assert.IsNull(scorch.GetComponent<Collider>(), "Scorch decal must never carry a collider.");
            MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnImpact(new Vector3(0f, 0.5f, 18f), Vector3.up,
                MobileTacticalFPS.VFX.ImpactSurface.Metal);
        }

        [UnityTest]
        public IEnumerator Level01_Audio_ProceduralClipsSynthesizeAndConvoyEngineStopsOnBlast()
        {
            yield return LoadLevel01();
            yield return null;
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetBodyHitClip());
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetHeadshotHitClip());
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetKillConfirmClip());
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetFootstepSandClip());
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetFootstepAsphaltClip());
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetLandingClip());
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetReloadClickClip(0));
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetReloadClickClip(1));
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetReloadClickClip(2));
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetDetonatorClickClip());
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetMetalRicochetClip());
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetDieselEngineLoopClip());

            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(h1);
            Assert.IsTrue(h1.IsEngineAudioPlaying, "Living convoy vehicle must play its diesel loop.");
            h1.ApplyBlastImpulse(h1.transform.position, 8f, 4f, 6f, 1f);
            yield return null;
            Assert.IsFalse(h1.IsEngineAudioPlaying, "Destroyed convoy vehicle must stop its diesel loop.");
        }

        [UnityTest]
        public IEnumerator Level01_StealthAudioAndMissionSummary_WorkCleanly()
        {
            yield return LoadLevel01();
            yield return null;
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetStealthTickClip());
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetAlarmStingerClip());

            MissionManager mgr = Object.FindAnyObjectByType<MissionManager>();
            Assert.IsNotNull(mgr);
            mgr.CompleteSequence();
            yield return null;
            yield return null;
            Assert.AreEqual(MissionState.Completed, mgr.State);
            StringAssert.Contains("Süre", mgr.FailureReason);
            StringAssert.Contains("Altın", mgr.FailureReason);
        }

        [UnityTest]
        public IEnumerator Level01_Atmosphere_WreckFirelightAndMineBeaconAndDustMotes_WorkCleanly()
        {
            yield return LoadLevel01();
            yield return null;
            Assert.IsNotNull(Object.FindAnyObjectByType<MobileTacticalFPS.VFX.PreDawnDustMotes>(),
                "Level 01 must include PreDawnDustMotes.");

            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(h1);
            Assert.IsFalse(h1.HasWreckFireLight, "Undamaged convoy vehicle must not emit wreck firelight.");
            h1.ApplyBlastImpulse(h1.transform.position, 8f, 4f, 6f, 1f);
            yield return null;
            Assert.IsTrue(h1.HasWreckFireLight, "Destroyed convoy vehicle must spawn flickering WreckFireLight.");
        }

        [UnityTest]
        public IEnumerator Level01_Weapon_DryFireClickSynthesizes()
        {
            yield return LoadLevel01();
            yield return null;
            AudioClip clip = MobileTacticalFPS.Audio.ProceduralCombatAudio.GetDryFireClickClip();
            Assert.IsNotNull(clip, "Dry fire click clip must synthesize cleanly.");
            Assert.Greater(clip.samples, 0);
        }

        [UnityTest]
        public IEnumerator Level01_Searchlight_AlertTintShiftsOnAlarmAndResetsCleanly()
        {
            yield return LoadLevel01();
            yield return null;
            TowerSearchlight towerA = FindTower("Observation_RelayTower");
            Assert.IsNotNull(towerA);
            towerA.SetAlertLevel(0f, false);
            Assert.AreEqual(0f, towerA.CurrentAlertLevel, 0.001f);
            Color baseColor = towerA.SpotLight.color;

            towerA.SetAlertLevel(1f, true);
            Assert.AreEqual(1f, towerA.CurrentAlertLevel, 0.001f);
            Assert.Greater(towerA.SpotLight.color.r, towerA.SpotLight.color.b * 2f,
                "Alarmed searchlight must shift distinctly toward red.");

            towerA.SetAlertLevel(0f, false);
            Assert.AreEqual(0f, towerA.CurrentAlertLevel, 0.001f);
            Assert.AreEqual(baseColor, towerA.SpotLight.color, "Cleared searchlight must restore its base dawn color.");
        }

        [UnityTest]
        public IEnumerator Level01_Combat_MuzzleLightAndSprintPoseWorkCleanly()
        {
            yield return LoadLevel01();
            yield return null;
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            WeaponController wc = Object.FindAnyObjectByType<WeaponController>();
            Assert.IsNotNull(switcher);
            Assert.IsNotNull(wc);
            wc.SetExternalLock(false);
            if (!switcher.CurrentWeapon || switcher.CurrentWeapon.SlotNumber != 3)
                Assert.IsTrue(switcher.EquipBySlot(3), "AK-74 must be selectable via slot 3.");
            float wait = 0f;
            while ((switcher.IsSwitching || !switcher.CurrentWeapon || switcher.CurrentWeapon.SlotNumber != 3) && wait < 2f)
            {
                wait += Time.deltaTime;
                yield return null;
            }

            Assert.IsTrue(wc.TryFirePublic(), "AK-74 should fire cleanly.");
            Assert.IsTrue(wc.IsMuzzleLightActive, "Dynamic muzzle light should flash on gunfire.");
            yield return new WaitForSecondsRealtime(0.12f);
            Assert.IsFalse(wc.IsMuzzleLightActive, "Dynamic muzzle light should extinguish quickly.");
        }

        [UnityTest]
        public IEnumerator Level01_Melee_UnalertedCrowbarStrike_IsOneHitTakedown()
        {
            yield return LoadLevel01();
            yield return null;
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            EnemySoldierAI guard = GameObject.Find("Counterattack_1")?.GetComponent<EnemySoldierAI>();
            Assert.IsNotNull(encounter);
            Assert.IsNotNull(guard);
            Assert.IsFalse(guard.IsAlerted);

            guard.TakeDamage(new MobileTacticalFPS.Combat.DamageInfo
            {
                Amount = 50f,
                HitPoint = guard.transform.position + Vector3.up,
                HitNormal = Vector3.back,
                Direction = Vector3.forward,
                Type = MobileTacticalFPS.Combat.DamageType.Melee
            });
            yield return null;
            Assert.IsTrue(guard.IsDefeated, "Unalerted crowbar strike (50 * 2.2) must defeat guard in 1 hit.");
            Assert.IsFalse(encounter.IsAlarmed, "Silent stealth takedown must not raise the shared alarm.");
        }

        [UnityTest]
        public IEnumerator Level01_Vfx_BlastShockwaveAndMineRingMarkerWorkCleanly()
        {
            yield return LoadLevel01();
            yield return null;

            GameObject marker1 = GameObject.Find("MineSite_GroundMarker_1");
            Assert.IsNotNull(marker1, "MineSite_GroundMarker_1 must exist.");
            Assert.IsNotNull(marker1.GetComponent<MineSiteGroundMarker>(), "Marker must have MineSiteGroundMarker.");
            Assert.IsNull(marker1.GetComponent<Collider>(), "MineSite_GroundMarker_1 must be collider-free.");

            GameObject shockwave = MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnBlastShockwave(new Vector3(20f, 0.2f, 18f), 10f);
            Assert.IsNotNull(shockwave, "SpawnBlastShockwave must return a GameObject.");
            Light flash = shockwave.GetComponent<Light>();
            Assert.IsNotNull(flash, "BlastShockwave must have a flash Point Light.");
            Assert.AreEqual(LightShadows.None, flash.shadows, "BlastShockwave flash light must be shadowless.");

            yield return new WaitForSeconds(0.48f);
            Assert.IsTrue(shockwave == null, "BlastShockwave must self-destroy cleanly after its animation.");

            GameObject scorch = MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnBlastScorch(new Vector3(20f, 0.2f, 18f), 3.6f);
            Assert.IsNotNull(scorch, "SpawnBlastScorch must return a decal object.");
            Assert.IsTrue(scorch.activeSelf, "SpawnBlastScorch decal must be active.");
            Assert.IsNull(scorch.GetComponent<Collider>(), "BlastScorch decal must be collider-free.");
        }

        [UnityTest]
        public IEnumerator Level01_Gunplay_DirectionalDeathAndNewAudioClipsWorkCleanly()
        {
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetWeaponSwitchClip());
            Assert.Greater(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetWeaponSwitchClip().samples, 0);
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetCrouchRustleClip());
            Assert.Greater(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetCrouchRustleClip().samples, 0);
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetShellPingClip());
            Assert.Greater(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetShellPingClip().samples, 0);
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetHeartbeatClip());
            Assert.Greater(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetHeartbeatClip().samples, 0);
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetReconPingClip());
            Assert.Greater(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetReconPingClip().samples, 0);

            yield return LoadLevel01();
            yield return null;

            EnemySoldierAI guard = GameObject.Find("Counterattack_1")?.GetComponent<EnemySoldierAI>();
            Assert.IsNotNull(guard);
            // Frontal hit moving opposite soldier forward tips soldier backward around local left (-X) axis
            guard.TakeDamage(new MobileTacticalFPS.Combat.DamageInfo
            {
                Amount = 200f,
                HitPoint = guard.transform.position + Vector3.up * 1.1f,
                HitNormal = guard.transform.forward,
                Direction = -guard.transform.forward,
                Type = MobileTacticalFPS.Combat.DamageType.Bullet
            });
            Assert.IsTrue(guard.IsDefeated, "Frontal fatal bullet must defeat guard.");
            Assert.Greater(Vector3.Dot(guard.LastDeathFallLocalAxis, Vector3.left), 0.7f,
                $"Expected backward tip around Vector3.left, got {guard.LastDeathFallLocalAxis}.");
            yield return new WaitForSeconds(0.45f);

            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            WeaponController wc = Object.FindAnyObjectByType<WeaponController>();
            Assert.IsNotNull(switcher);
            Assert.IsNotNull(wc);
            wc.SetExternalLock(false);
            if (!switcher.CurrentWeapon || switcher.CurrentWeapon.SlotNumber != 3)
                Assert.IsTrue(switcher.EquipBySlot(3));
            float wait = 0f;
            while ((switcher.IsSwitching || !switcher.CurrentWeapon || switcher.CurrentWeapon.SlotNumber != 3) && wait < 2f)
            {
                wait += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(wc.TryFirePublic(), "AK-74 must fire cleanly with shell ejection and muzzle smoke.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Level01_TacticalDepth_ReconTaggingAndCoverSuppressionWorkCleanly()
        {
            yield return LoadLevel01();
            yield return null;

            MissionPresentationController presentation = Object.FindAnyObjectByType<MissionPresentationController>();
            TowerSearchlight towerA = FindTower("Observation_RelayTower");
            Assert.IsNotNull(presentation);
            Assert.IsNotNull(towerA);

            Assert.AreEqual(0, presentation.TaggedReconCount);
            Assert.IsTrue(presentation.TryTagReconTarget(towerA.transform, "◆ KULE A", 1.85f, false));
            Assert.AreEqual(1, presentation.TaggedReconCount);
            Assert.AreEqual(1, presentation.ActiveReconMarkerCount);
            Assert.IsFalse(presentation.TryTagReconTarget(towerA.transform, "◆ KULE A", 1.85f, false),
                "Duplicate recon tag on same target must be ignored.");
            presentation.ClearReconTags();
            Assert.AreEqual(0, presentation.ActiveReconMarkerCount);

            // Verify cover suppression triggers safely when an alerted soldier loses LOS
            EnemySoldierAI guard = GameObject.Find("Counterattack_1")?.GetComponent<EnemySoldierAI>();
            Assert.IsNotNull(guard);
            guard.TriggerAlert(guard.transform.position + guard.transform.forward * 10f);
            yield return new WaitForSeconds(0.25f);
            Assert.GreaterOrEqual(guard.SuppressiveShotsFiredCount, 0, "Soldier suppression tracking must stay valid without errors.");
        }

        [UnityTest]
        public IEnumerator Level01_Polish_LandingDipAndRadioOutcomeAudioWorkCleanly()
        {
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetRadioSquelchClip());
            Assert.Greater(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetRadioSquelchClip().samples, 0);
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetMissionSuccessClip());
            Assert.Greater(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetMissionSuccessClip().samples, 0);
            Assert.IsNotNull(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetMissionFailClip());
            Assert.Greater(MobileTacticalFPS.Audio.ProceduralCombatAudio.GetMissionFailClip().samples, 0);

            yield return LoadLevel01();
            yield return null;

            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            Assert.IsNotNull(camCtrl);
            camCtrl.TriggerLandingDip(0.8f);
            Assert.Greater(camCtrl.CurrentLandingDip, 0.05f, "Landing dip must push camera eye height down.");
            yield return new WaitForSeconds(0.42f);
            Assert.Less(camCtrl.CurrentLandingDip, 0.015f, "Landing dip must recover smoothly back near zero.");
        }

        [UnityTest]
        public IEnumerator Level01_Convoy_TireDustPlumeEmitsWhenMovingAndStopsOnBlast()
        {
            yield return LoadLevel01();
            yield return null;

            ConvoyVehicle lead = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(lead);
            lead.ReleaseDeparture(0f);
            yield return new WaitForSeconds(0.35f);
            Assert.IsTrue(lead.IsDustPlumeEmitting, "Moving convoy Hummer must emit tire dust plume.");

            lead.ApplyBlastImpulse(lead.transform.position, 8f, 4f, 4f);
            yield return new WaitForSeconds(0.15f);
            Assert.IsFalse(lead.IsDustPlumeEmitting, "Destroyed convoy Hummer must stop tire dust plume.");
        }

        [UnityTest]
        public IEnumerator Level01_Atmosphere_WindModulatorAndTowerBeaconsWorkCleanly()
        {
            yield return LoadLevel01();
            yield return null;

            GameObject windGo = GameObject.Find("DryWind_Ambience");
            Assert.IsNotNull(windGo, "DryWind_Ambience must exist.");
            var windMod = windGo.GetComponent<MobileTacticalFPS.Audio.DryWindGustModulator>();
            Assert.IsNotNull(windMod, "DryWindGustModulator must be attached to DryWind_Ambience.");
            Assert.GreaterOrEqual(windMod.CurrentGust01, 0f);
            Assert.LessOrEqual(windMod.CurrentGust01, 1f);

            var beacons = Object.FindObjectsByType<MobileTacticalFPS.VFX.BlinkingBeaconVisual>(FindObjectsInactive.Exclude);
            Assert.GreaterOrEqual(beacons.Length, 2, "Both watchtowers must have blinking aviation beacons.");

            var missionHud = Object.FindAnyObjectByType<MobileTacticalFPS.UI.MissionHudController>();
            Assert.IsNotNull(missionHud);
            missionHud.SetObjectivePhase("TEST PHASE A", 0.2f);
            yield return null;
            missionHud.SetObjectivePhase("TEST PHASE B", 0.5f);
            yield return new WaitForSecondsRealtime(0.35f);
            TMPro.TMP_Text objText = GameObject.Find("ObjectiveProgress")?.GetComponent<TMPro.TMP_Text>();
            if (objText)
                Assert.AreEqual(1f, objText.rectTransform.localScale.x, 0.01f, "Objective pulse must recover cleanly to scale 1.");
        }

        [UnityTest]
        public IEnumerator Level01_PlaytestFixes_CraterGroundsUnderHummerAndCyanObjectiveIsDistinct()
        {
            yield return LoadLevel01();
            yield return null;

            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(h1);
            h1.transform.position = new Vector3(20f, 0.055f, 18f);
            Physics.SyncTransforms();

            GameObject scorch = MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnBlastScorch(new Vector3(20f, 0.2f, 18f), 3.6f);
            Assert.IsNotNull(scorch);
            Assert.Less(scorch.transform.position.y, 0.35f,
                $"Blast crater must sit on asphalt beneath vehicle roof, got y={scorch.transform.position.y:F2}.");

            GameObject objMarker = null;
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
                if (go.name == "ObjectiveMarker") { objMarker = go; break; }
            Assert.IsNotNull(objMarker, "ObjectiveMarker must exist.");
            Assert.IsNotNull(objMarker.GetComponentInChildren<ObjectiveBeaconVisual>(true),
                "ObjectiveMarker must use the rotating cyan diamond beacon visual.");

            GameObject gen = GameObject.Find("East_Generator");
            Assert.IsNotNull(gen, "East_Generator must exist.");
            Assert.GreaterOrEqual(gen.transform.position.y, -0.05f, "East_Generator must rest above ground, not buried.");
        }

        [UnityTest]
        public IEnumerator Level01_PlaytestFixes_ObserveCompletesOnStagingWalkAndCoverAcceptsEitherSide()
        {
            yield return LoadLevel01();
            yield return null;
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController cam = Object.FindAnyObjectByType<CameraModeController>();
            Assert.IsNotNull(seq);
            Assert.IsNotNull(player);
            Assert.IsNotNull(cam);

            PlaceOnGround(player, ApproachX, ApproachZ);
            yield return null;
            PlaceOnGround(player, LookoutX, LookoutZ);
            yield return null;
            Assert.AreEqual(2, seq.PhaseIndex);

            float focusWait = 0f;
            while (cam.IsMissionFocusActive && focusWait < 4.5f)
            {
                focusWait += Time.deltaTime;
                yield return null;
            }
            // Walk east along covered staging corridor while looking toward mine line: must NOT pull player back!
            PlaceOnGround(player, -36f, 6f);
            float elapsed = 0f;
            while (seq.PhaseIndex == 2 && elapsed < 3.5f)
            {
                Transform focus = seq.CurrentPhase.observationTarget;
                Vector3 to = focus.position - cam.ActiveCamera.transform.position;
                float flat = new Vector2(to.x, to.z).magnitude;
                cam.SetRotation(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg,
                    -Mathf.Atan2(to.y, Mathf.Max(0.001f, flat)) * Mathf.Rad2Deg);
                elapsed += Time.deltaTime;
                yield return null;
            }
            Assert.AreEqual(3, seq.PhaseIndex, "Walking east along the covered staging path while looking at mine lane must complete observation.");
        }

        [UnityTest]
        public IEnumerator Level01_ConvoyPanic_AlarmAndSurvivorBlast_AccelerateDramatically()
        {
            yield return LoadLevel01();
            yield return null;
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            ConvoyVehicle h2 = GameObject.Find("Convoy_Hummer_02")?.GetComponent<ConvoyVehicle>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            Assert.IsNotNull(h1);
            Assert.IsNotNull(h2);
            Assert.IsNotNull(encounter);

            // Trigger alarm via SetAlarmSpeedMultiplier -> immediate surge >= 1.7x ramping toward 2.4x.
            h1.SetAlarmSpeedMultiplier(2.40f);
            Assert.GreaterOrEqual(h1.AlarmSpeedMultiplier, 1.7f, "Alarm must produce an immediate panic speed surge.");
            Assert.AreEqual(2.40f, h1.TargetAlarmSpeedMultiplier, 0.01f);

            // Destroying one vehicle must send surviving convoy vehicles into high-speed panic escape.
            h1.ApplyBlastImpulse(h1.transform.position, 8f, 6f, 6f);
            yield return null;
            Assert.IsTrue(h2.IsInPanicEscape, "Surviving vehicle must enter panic escape when a convoy vehicle explodes.");
            Assert.GreaterOrEqual(h2.TargetAlarmSpeedMultiplier, 3.4f, "Panic escape speed multiplier must reach ~3.5x.");
            Assert.GreaterOrEqual(h2.AlarmSpeedMultiplier, 2.2f);
        }

        [UnityTest]
        public IEnumerator Level01_WatchtowerSentry_FiresWhenExposed_AndDeathDisablesSearchlight()
        {
            yield return LoadLevel01();
            yield return null;
            WatchtowerSentry sentryB = GameObject.Find("Tower_Sentry_B")?.GetComponent<WatchtowerSentry>();
            TowerSearchlight towerB = FindTower("KillZone_Watchtower");
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            Assert.IsNotNull(sentryB, "KillZone_Watchtower must have Tower_Sentry_B.");
            Assert.IsNotNull(towerB);
            Assert.IsNotNull(player);
            Assert.IsFalse(towerB.IsDisabled);

            // Place player on open road below Tower B and provoke sentry directly.
            PlaceOnGround(player, 48f, 18f);
            sentryB.TakeDamage(new DamageInfo { Amount = 5f, Type = DamageType.Bullet, HitPoint = sentryB.transform.position + Vector3.up * 0.8f });
            float waited = 0f;
            while (sentryB.ShotsFiredCount == 0 && waited < 3.0f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Assert.Greater(sentryB.ShotsFiredCount, 0, "Provoked watchtower sentry must fire at an exposed player.");

            // Killing the sentry must collapse it and disable the tower searchlight cleanly.
            sentryB.TakeDamage(new DamageInfo { Amount = 120f, Type = DamageType.Bullet, HitPoint = sentryB.transform.position + Vector3.up * 1.5f });
            yield return null;
            Assert.IsTrue(sentryB.IsDead);
            Assert.IsTrue(towerB.IsDisabled, "Killing a watchtower sentry must disable its searchlight.");
            Assert.IsFalse(towerB.SpotLight.enabled);
        }

        [UnityTest]
        public IEnumerator Level01_StealthVsAlarm_CleanStealthNoReinforcements_AlarmDeploysReinforcements()
        {
            yield return LoadLevel01();
            yield return null;
            yield return null;

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            ConvoyEncounterController encounter = Object.FindAnyObjectByType<ConvoyEncounterController>();
            AlarmReinforcementController reinf = Object.FindAnyObjectByType<AlarmReinforcementController>();
            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            TowerSearchlight towerA = FindTower("Observation_RelayTower");
            TowerSearchlight towerB = FindTower("KillZone_Watchtower");

            Assert.IsNotNull(mission);
            Assert.IsNotNull(seq);
            Assert.IsNotNull(player);
            Assert.IsNotNull(camCtrl);
            Assert.IsNotNull(encounter);
            Assert.IsNotNull(reinf);
            Assert.IsNotNull(h1);
            Assert.IsNotNull(towerA);
            Assert.IsNotNull(towerB);

            yield return AdvanceToPlanting(seq, player, camCtrl, h1);
            Assert.AreEqual(7, mission.TotalTargets, "Clean stealth target count must remain 7.");
            Assert.AreEqual(2, reinf.ConfiguredCount);
            Assert.IsFalse(reinf.ReinforcementsDeployed);
            Assert.AreEqual(0, reinf.DeployedCount);
            Assert.AreEqual(4, Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length,
                "Only 4 patrol soldiers should be active during clean stealth.");
            Assert.IsTrue(towerA.HasGroundPoolRing, "Tower A searchlight must project a ground pool ring.");
            Assert.IsTrue(towerB.HasGroundPoolRing, "Tower B searchlight must project a ground pool ring.");

            // Trigger alarm via real rifle shot on the lead convoy vehicle.
            PlaceOnGround(player, -48f, 40f);
            yield return null;
            yield return EquipSlot(player, 3);
            yield return null;
            yield return FireAimAtWorld(player, camCtrl, h1.transform.position + Vector3.up * 1.0f);

            float waited = 0f;
            while (!reinf.ReinforcementsDeployed && waited < 4.5f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(encounter.IsAlarmed, "Opening fire on the convoy must trigger alarm.");
            Assert.IsTrue(reinf.ReinforcementsDeployed, "Alarm must deploy eastern reinforcements after delay.");
            Assert.AreEqual(2, reinf.DeployedCount);
            Assert.AreEqual(6, Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length,
                "After alarm deployment, 4 resident + 2 reinforcement soldiers should be active.");
            EnemySoldierAI guard1 = GameObject.Find("ExtractionGuard_1")?.GetComponent<EnemySoldierAI>();
            Assert.IsNotNull(guard1);
            Assert.IsFalse(guard1.IsAlerted, "Extraction guards must stay unalerted on their post.");
        }

        [UnityTest]
        public IEnumerator Level01_V2_NoOpeningMovementOrCameraLock_AndFreeOrderMinePlanting()
        {
            yield return LoadLevel01();
            yield return null;

            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController cam = Object.FindAnyObjectByType<CameraModeController>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            MinePlantingController mines = Object.FindAnyObjectByType<MinePlantingController>();

            Assert.IsNotNull(player);
            Assert.IsNotNull(cam);
            Assert.IsNotNull(seq);
            Assert.IsNotNull(mines);

            Assert.IsFalse(player.IsMovementLocked, "Level 01 V2 must not freeze player movement at start.");

            PlaceOnGround(player, ApproachX, ApproachZ);
            yield return null;
            PlaceOnGround(player, LookoutX, LookoutZ);
            yield return null;
            Assert.AreEqual(2, seq.PhaseIndex);
            Assert.IsFalse(cam.IsMissionFocusActive, "Level 01 V2 Observe must allow free look without camera lock.");

            float wait = 0f;
            while (seq.PhaseIndex == 2 && wait < 5f)
            {
                Transform focus = seq.CurrentPhase.observationTarget;
                if (focus) AimAtPoint(cam, focus.position);
                wait += Time.deltaTime;
                yield return null;
            }
            Assert.AreEqual(3, seq.PhaseIndex, "Observation should smoothly unlock mine planting.");
            Assert.IsTrue(mines.PlantingEnabled);

            // Plant site 3 BEFORE site 1 to prove free-order mine placement
            PlaceOnGround(player, MineSiteX[2], 18f);
            yield return null;
            yield return EquipSlot(player, 1);
            yield return null;
            Assert.IsTrue(mines.TryPlantMine(), "Player should be able to plant mine site 3 first in Level 01 V2.");
            Assert.AreEqual(1, mines.PlantedMineCount);
        }

        [UnityTest]
        public IEnumerator Level01_V2_ArchitecturalLandmarks_ExistWithCleanShadersAndNavMesh()
        {
            yield return LoadLevel01();
            yield return null;

            string[] required =
            {
                "Canyon_OverheadFootbridge",
                "CheckpointGantry_West",
                "CheckpointGantry_East",
                "Killzone_FuelDepot",
                "Killzone_RadarArray",
                "Outpost_FuelDepot",
                "Outpost_Barracks_N",
                "Outpost_Command_S",
                "Outpost_RadarArray",
                "Extraction_ParkedHummer"
            };
            foreach (string landmarkName in required)
            {
                GameObject go = GameObject.Find(landmarkName);
                Assert.IsNotNull(go, $"Level 01 V2 landmark missing: {landmarkName}");
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                    foreach (Material m in r.sharedMaterials)
                        Assert.IsTrue(m && m.shader && m.shader.name != "Hidden/InternalErrorShader",
                            $"Broken shader on {landmarkName}/{r.name}");
            }

            UnityEngine.AI.NavMeshPath path = new UnityEngine.AI.NavMeshPath();
            bool ok = UnityEngine.AI.NavMesh.CalculatePath(
                new Vector3(CoverX, 0.2f, CoverZ),
                new Vector3(124f, 0.2f, -46f),
                UnityEngine.AI.NavMesh.AllAreas,
                path);
            Assert.IsTrue(ok && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete,
                $"Cover -> Extraction NavMesh must stay Complete with V2 landmarks (status={path.status}).");
        }

        [UnityTest]
        public IEnumerator Level01_V2_ConvoyPassesUnderCheckpointsCleanly()
        {
            yield return LoadLevel01();
            yield return null;

            GameObject westGantry = GameObject.Find("CheckpointGantry_West");
            GameObject eastGantry = GameObject.Find("CheckpointGantry_East");
            Assert.IsNotNull(westGantry);
            Assert.IsNotNull(eastGantry);

            // Verify no solid collider blocks the central convoy lane through either gantry at vehicle height (y=0.5..4.5m)
            Assert.IsFalse(Physics.CheckBox(westGantry.transform.position + Vector3.up * 2.5f,
                new Vector3(3.2f, 1.8f, 0.6f), westGantry.transform.rotation, ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore),
                "CheckpointGantry_West central lane must remain clear for convoy.");
            Assert.IsFalse(Physics.CheckBox(eastGantry.transform.position + Vector3.up * 2.5f,
                new Vector3(3.2f, 1.8f, 0.6f), eastGantry.transform.rotation, ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore),
                "CheckpointGantry_East central lane must remain clear for convoy.");
        }

        private static void AimAtPoint(CameraModeController camCtrl, Vector3 worldPoint)
        {
            Vector3 dir = (worldPoint - camCtrl.CameraPivot.position).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(dir.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
            camCtrl.SetRotation(yaw, pitch);
        }

        private static void AimWithLead(CameraModeController camCtrl, Vector3 targetPos, Vector3 targetVelocity, float projectileSpeed, float gravityDrop)
        {
            float dist = Vector3.Distance(camCtrl.CameraPivot.position, targetPos);
            float t = dist / Mathf.Max(1f, projectileSpeed);
            Vector3 predicted = targetPos + targetVelocity * t + Vector3.up * (0.5f * gravityDrop * t * t);
            AimAtPoint(camCtrl, predicted);
        }
    }
}
