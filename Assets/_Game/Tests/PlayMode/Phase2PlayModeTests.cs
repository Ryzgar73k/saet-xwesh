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
            Assert.AreEqual(4, Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);

            // The player opens fire on the convoy during mine preparation.
            h1.TakeDamage(new DamageInfo
            {
                Amount = 1f,
                Type = DamageType.Bullet,
                HitPoint = h1.transform.position + Vector3.up,
                Direction = Vector3.up,
                Source = player.gameObject,
                Victim = h1.gameObject
            });
            yield return null;
            yield return null;

            Assert.IsTrue(encounter.IsAlarmed, "Early attack must raise the alarm.");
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
            Assert.IsTrue(guard1.enabled && guard1.IsPassivePatrol && !guard1.IsAlerted,
                "Extraction sentries keep patrolling passively until their own phase or trespass.");
            Assert.AreEqual(4, Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length,
                "Alarm must not spawn new soldiers.");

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
            Assert.AreNotEqual(MissionState.Failed, mission.State, "The player must survive the armed mine run.");
            Assert.IsTrue(Vector3.Distance(player.transform.position, new Vector3(CoverX, player.transform.position.y, CoverZ)) < 4f,
                "The player must really have walked to the detonation cover, not been teleported.");
            yield return WaitForPhase(seq, 5, 3f);
            Assert.AreEqual(5, seq.PhaseIndex, "Walking to the detonation cover by real input must unlock the ambush.");

            // The alarmed counterattack pair is charging across the objective. The player
            // defends with the real AK-74 input path instead of being given a free kill.
            yield return DefeatSoldiersWithRealWeapon(player, camCtrl, "Counterattack_", 30f);

            // Let the convoy enter the kill zone while the player stays behind the cover.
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
            Assert.IsTrue(h1.IsHitByBlast && h2.IsHitByBlast && h3.IsHitByBlast,
                "The ambush must still defeat all three vehicles after an early alarm.");
            yield return WaitForPhase(seq, 7, 3f);
            Assert.GreaterOrEqual(seq.PhaseIndex, 7,
                "Cleared counterattack must follow the destroyed convoy.");
            Assert.AreEqual(MissionState.InProgress, mission.State,
                "The player must still be alive after the armed mine run under alarm.");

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
            yield return DefeatSoldiersWithRealWeapon(player, camCtrl, "ExtractionGuard_", 35f);
            yield return WaitForPhase(seq, 8, 2f);
            Assert.AreEqual(8, seq.PhaseIndex, "Real AK-74 fire must clear the extraction sentries.");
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
            TowerSearchlight searchlight = Object.FindAnyObjectByType<TowerSearchlight>();
            Assert.IsNotNull(seq);
            Assert.IsNotNull(player);
            Assert.IsNotNull(encounter);
            Assert.IsNotNull(h1);
            Assert.IsNotNull(searchlight, "Level 01 must contain a functional tower searchlight.");
            Assert.IsNotNull(searchlight.SpotLight);
            Assert.AreEqual(LightType.Spot, searchlight.SpotLight.type);

            yield return AdvanceToPlanting(seq, player, camCtrl, h1);
            Assert.AreEqual(3, seq.PhaseIndex);

            Quaternion rotationBefore = searchlight.transform.rotation;
            PlaceOnGround(player, CoverX, CoverZ);
            yield return new WaitForSeconds(1.2f);
            Assert.AreNotEqual(rotationBefore, searchlight.transform.rotation, "The tower searchlight must sweep.");
            Assert.IsFalse(encounter.IsAlarmed, "The cover must stay outside the searchlight and convoy sight.");
            Assert.Less(encounter.Detection01, 0.01f);

            // Standing on the open mine lane, the slow sweep must catch the player and
            // raise the alarm after the tuned exposure time without skipping the mine phase.
            PlaceOnGround(player, MineSiteX[1], 16.5f);
            float waited = 0f;
            while (!encounter.IsAlarmed && waited < 12f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(encounter.IsAlarmed, "The sweeping searchlight must detect a player standing in the lit mine lane.");
            Assert.AreEqual(3, seq.PhaseIndex, "Searchlight alarm must not skip the mine planting phase.");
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
                Assert.IsTrue(soldiers[i].enabled, soldiers[i].name + " must be active to walk its patrol.");
                Assert.IsTrue(soldiers[i].IsPassivePatrol, soldiers[i].name + " must be passive before alarm/phase.");
                Assert.AreEqual(2, soldiers[i].PatrolWaypointCount);
                before[i] = soldiers[i].transform.position;
            }

            // Enough time for the NavMesh agents to leave their start point and walk the route.
            float waited = 0f;
            while (waited < 3.2f)
            {
                waited += Time.deltaTime;
                yield return null;
            }

            for (int i = 0; i < soldiers.Length; i++)
            {
                Assert.Greater(Vector3.Distance(before[i], soldiers[i].transform.position), 0.6f,
                    soldiers[i].name + " must actually walk its patrol during the mine phase. from=" + before[i] +
                    " to=" + soldiers[i].transform.position + " enabled=" + soldiers[i].enabled +
                    " passive=" + soldiers[i].IsPassivePatrol);
                Assert.IsFalse(soldiers[i].IsAlerted, soldiers[i].name + " must stay passive while patrolling.");
            }
            Assert.IsFalse(encounter.IsAlarmed, "Passive patrol alone must not raise the common alarm.");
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

            // The convoy is still far north and the tower beam sweeps the mine lane.
            // Standing south of the east bunker can only be noticed by a resident soldier.
            PlaceOnGround(player, 48f, -6f);
            yield return null;
            float waited = 0f;
            while (!encounter.IsAlarmed && waited < 12f)
            {
                waited += Time.deltaTime;
                yield return null;
            }

            EnemySoldierAI counter1 = GameObject.Find("Counterattack_1")?.GetComponent<EnemySoldierAI>();
            EnemySoldierAI counter2 = GameObject.Find("Counterattack_2")?.GetComponent<EnemySoldierAI>();
            Assert.IsNotNull(counter1);
            Assert.IsNotNull(counter2);
            string diag = " player=" + player.transform.position + " c1=" + counter1.transform.position +
                " c1passive=" + counter1.IsPassivePatrol + " c1alert=" + counter1.IsAlerted +
                " c1los=" + counter1.HasLineOfSight + " c2=" + counter2.transform.position +
                " c2passive=" + counter2.IsPassivePatrol + " c2alert=" + counter2.IsAlerted +
                " det=" + encounter.Detection01 + " phase=" + seq.PhaseIndex + " waited=" + waited.ToString("F1");
            Assert.IsTrue(encounter.IsAlarmed,
                "A resident soldier seeing the player must open the shared alarm." + diag);
            Assert.AreEqual(3, seq.PhaseIndex, "Soldier sight alarm must not skip the mine planting phase.");
            Assert.Greater(h1.AlarmSpeedMultiplier, 1.2f, "Shared alarm must also speed up the convoy.");
            Assert.IsTrue(encounter.HasAlarmedSoldiers);
            Assert.IsTrue(counter1.IsAlerted && !counter1.IsPassivePatrol, diag);
            Assert.IsTrue(counter2.IsAlerted && !counter2.IsPassivePatrol, diag);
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
                if (active && observed)
                {
                    Vector3 to = observed.transform.position + Vector3.up * 1.4f - active.transform.position;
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
            if (switcher && !mines.IsMineEquipped) switcher.EquipBySlot(1);
            yield return null;
            Vector3[] route =
            {
                new Vector3(-26f, 0f, 9f),
                new Vector3(MineSiteX[0], 0f, 16.5f),
                new Vector3(MineSiteX[1], 0f, 16.5f),
                new Vector3(MineSiteX[2], 0f, 16.5f),
                new Vector3(40f, 0f, 3.5f),
                new Vector3(CoverX, 0f, CoverZ)
            };
            int point = 0;
            float started = Time.realtimeSinceStartup;
            DesktopInputSource.AutomationBypassFocus = true;
            try
            {
                while (point < route.Length && Time.realtimeSinceStartup - started < 55f)
                {
                    Vector3 delta = route[point] - player.transform.position;
                    delta.y = 0f;
                    if (delta.magnitude < 2.3f)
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
            Assert.AreEqual(1, weaponCtrl.CurrentAmmo);
            Assert.AreEqual(5, weaponCtrl.CurrentReserveAmmo);
            Assert.IsTrue(weaponCtrl.HasLimitedAntiArmorWeapon());

            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            ConvoyVehicle tank = GameObject.Find("Convoy_Tank_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(h1);
            Assert.IsNotNull(tank);

            // Position player with clean line of sight on ridge front
            CharacterController cc = camCtrl.GetComponent<CharacterController>();
            cc.enabled = false;
            camCtrl.transform.position = new Vector3(0f, 4.0f, 2.8f);
            cc.enabled = true;
            yield return new WaitForSeconds(0.15f);

            // 1. Fire RPG #1 at Hummer_01 (1 hit knockout)
            AimWithLead(camCtrl, h1.transform.position + Vector3.up * 0.8f, h1.transform.forward * 5.0f, 60f, 1.0f);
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
            Assert.AreEqual(4, weaponCtrl.CurrentReserveAmmo);

            // 2. Fire RPG #2 at Tank_01 (must survive 1st hit)
            float tankHpBefore = tank.CurrentHealth;
            AimWithLead(camCtrl, tank.transform.position + Vector3.up * 1.0f, tank.transform.forward * 4.4f, 60f, 1.0f);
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
            AimWithLead(camCtrl, tank.transform.position + Vector3.up * 1.0f, tank.transform.forward * 4.4f, 60f, 1.0f);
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
