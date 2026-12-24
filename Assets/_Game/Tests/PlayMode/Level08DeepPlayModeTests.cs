using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MobileTacticalFPS.Tests
{
    public class Level08DeepPlayModeTests
    {
        private const string SceneName = "Level08_HangarRaid";

        private static IEnumerator LoadLevel08()
        {
            Time.timeScale = 1f;
            AsyncOperation load = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            Assert.IsNotNull(load, $"{SceneName} could not be loaded (check EditorBuildSettings).");
            while (!load.isDone)
                yield return null;

            yield return null;
            yield return new WaitForFixedUpdate();
            yield return null;
        }

        private static void KillSoldier(EnemySoldierAI soldier)
        {
            if (!soldier || soldier.IsDefeated) return;
            soldier.TakeDamage(new DamageInfo
            {
                Amount = 500f,
                Type = DamageType.Explosion,
                HitPoint = soldier.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.down,
                Victim = soldier.gameObject
            });
        }

        private static void KillSentry(WatchtowerSentry sentry)
        {
            if (!sentry || sentry.IsDead) return;
            sentry.TakeDamage(new DamageInfo
            {
                Amount = 500f,
                Type = DamageType.Explosion,
                HitPoint = sentry.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.down,
                Victim = sentry.gameObject
            });
        }

        private static List<EnemySoldierAI> GetRaidGuardList(HangarCaptureZone raidZone, string fieldName)
        {
            FieldInfo fi = typeof(HangarCaptureZone).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(fi, $"Field '{fieldName}' not found on HangarCaptureZone.");
            var list = fi.GetValue(raidZone) as List<EnemySoldierAI>;
            Assert.IsNotNull(list, $"Field '{fieldName}' was null on HangarCaptureZone.");
            return new List<EnemySoldierAI>(list);
        }

        private static void TeleportPlayer(PlayerMotor player, Vector3 worldPos)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.transform.position = worldPos;
            if (cc) cc.enabled = true;
        }

        private static IEnumerator WaitForPhase(MissionSequenceController seq, int expectedIndex, float timeoutSeconds)
        {
            float deadline = Time.time + timeoutSeconds;
            while (seq.PhaseIndex < expectedIndex && Time.time < deadline)
                yield return null;
        }

        [UnityTest]
        public IEnumerator Level08_OpeningObserve_SyncsWithExternalStage1()
        {
            yield return LoadLevel08();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            HangarCaptureZone raidZone = Object.FindAnyObjectByType<HangarCaptureZone>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            EnemySoldierAI[] initialSoldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            Assert.IsNotNull(mission, "MissionManager missing in Level08.");
            Assert.IsNotNull(seq, "MissionSequenceController missing in Level08.");
            Assert.IsNotNull(raidZone, "HangarCaptureZone missing in Level08.");
            Assert.IsNotNull(player, "PlayerMotor missing in Level08.");

            HealthComponent playerHealth = player.GetComponent<HealthComponent>();
            Assert.IsNotNull(playerHealth, "Player HealthComponent missing in Level08.");
            Assert.AreEqual(140f, playerHealth.MaxHealth, 0.1f, "Level08 Player maxHealth must be balanced to 140.");

            Assert.AreEqual(8, initialSoldiers.Length, "Level08 must preserve 8 initial EnemySoldierAI guards.");
            Assert.AreEqual(1, mission.TotalTargets, "Level08 TotalTargets must remain 1 (HangarCaptureZone).");
            Assert.IsTrue(raidZone.UseThreePhaseRaid, "HangarCaptureZone.useThreePhaseRaid must be true.");

            Assert.AreEqual(0, seq.PhaseIndex, "Level08 must begin at Phase 0 (Observe).");
            Assert.IsNotNull(seq.CurrentPhase);
            Assert.AreEqual(MissionPhaseKind.Observe, seq.CurrentPhase.kind);
            Assert.IsTrue(seq.CurrentPhase.autoAdvanceAfterFocus, "Phase 0 Observe must have autoAdvanceAfterFocus=true.");
            Assert.IsNotNull(seq.CurrentPhase.observationTarget, "Phase 0 Observe requires an observationTarget.");
            Assert.IsNotNull(seq.CurrentPhase.radioClip, "Phase 0 Observe requires level08_observe radio clip.");

            yield return WaitForPhase(seq, 1, 10f);

            Assert.AreEqual(1, seq.PhaseIndex, "Phase 0 Observe must auto-advance to Phase 1.");
            Assert.IsNotNull(seq.CurrentPhase);
            Assert.AreEqual(MissionPhaseKind.ExternalStage, seq.CurrentPhase.kind);
            Assert.AreEqual(1, seq.CurrentPhase.stageId);
            Assert.AreSame(raidZone, seq.CurrentPhase.stageSource);
            Assert.AreEqual(HangarRaidPhase.ExteriorClearance, raidZone.RaidPhase);
        }

        [UnityTest]
        public IEnumerator Level08_TwinNightWatchtowerSentries_DeathDisablesSearchlights()
        {
            yield return LoadLevel08();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            WatchtowerSentry[] sentries = Object.FindObjectsByType<WatchtowerSentry>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            EnemySoldierAI[] initialSoldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            Assert.IsNotNull(mission);
            Assert.AreEqual(2, sentries.Length, "Level08 must have exactly 2 active night watchtower sentries.");
            Assert.AreEqual(8, initialSoldiers.Length, "Watchtower sentries must NOT change the 8 initial EnemySoldierAI count.");
            Assert.AreEqual(1, mission.TotalTargets, "Watchtower sentries must NOT change TotalTargets==1.");

            foreach (WatchtowerSentry sentry in sentries)
            {
                Assert.AreEqual(65f, sentry.MaxHealth, 0.1f, $"{sentry.name} maxHealth should be 65.");
                Assert.IsNotNull(sentry.Searchlight, $"{sentry.name} must be linked to a TowerSearchlight.");
                Assert.IsFalse(sentry.Searchlight.IsDisabled, $"{sentry.name} searchlight should start enabled.");

                KillSentry(sentry);
                yield return null;

                Assert.IsTrue(sentry.IsDead, $"{sentry.name} should be dead after lethal damage.");
                Assert.IsTrue(sentry.Searchlight.IsDisabled, $"{sentry.name} death must disable its searchlight.");
                if (sentry.Searchlight.SpotLight)
                    Assert.IsFalse(sentry.Searchlight.SpotLight.enabled, $"{sentry.name} SpotLight must be disabled.");
            }

            yield return null;
            EnemySoldierAI[] soldiersAfter = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Assert.AreEqual(8, soldiersAfter.Length, "Killing both watchtower sentries must leave the 8-soldier count unchanged.");
            Assert.AreEqual(1, mission.TotalTargets);
            Assert.AreEqual(MissionState.InProgress, mission.State);
        }

        [UnityTest]
        public IEnumerator Level08_ExteriorClearance_AdvancesSequenceToStage2()
        {
            yield return LoadLevel08();

            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            HangarCaptureZone raidZone = Object.FindAnyObjectByType<HangarCaptureZone>();
            Assert.IsNotNull(seq);
            Assert.IsNotNull(raidZone);

            yield return WaitForPhase(seq, 1, 10f);
            Assert.AreEqual(1, seq.PhaseIndex, "Expected Phase 1 (ExternalStage stageId=1) before clearing exterior.");

            foreach (WatchtowerSentry s in Object.FindObjectsByType<WatchtowerSentry>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                KillSentry(s);

            List<EnemySoldierAI> exteriorGuards = GetRaidGuardList(raidZone, "_exteriorGuards");
            Assert.Greater(exteriorGuards.Count, 0, "Expected at least 1 exterior guard in HangarCaptureZone.");

            foreach (EnemySoldierAI guard in exteriorGuards)
                KillSoldier(guard);

            float deadline = Time.time + 3f;
            while ((raidZone.RaidPhase != HangarRaidPhase.InfiltrationCapture || seq.PhaseIndex < 2) && Time.time < deadline)
                yield return null;

            Assert.AreEqual(0, raidZone.ExteriorGuardsRemaining, "All exterior guards should be cleared.");
            Assert.AreEqual(HangarRaidPhase.InfiltrationCapture, raidZone.RaidPhase);
            Assert.IsTrue(raidZone.IsStageComplete(1), "ExternalStage 1 must report complete.");
            Assert.AreEqual(2, seq.PhaseIndex, "MissionSequenceController must advance to PhaseIndex==2.");
            Assert.AreEqual(MissionPhaseKind.ExternalStage, seq.CurrentPhase.kind);
            Assert.AreEqual(2, seq.CurrentPhase.stageId);
        }

        [UnityTest]
        public IEnumerator Level08_FullCaptureAndCounterAttackWave_ReachesCompleted()
        {
            yield return LoadLevel08();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            HangarCaptureZone raidZone = Object.FindAnyObjectByType<HangarCaptureZone>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(seq);
            Assert.IsNotNull(raidZone);
            Assert.IsNotNull(player);

            yield return WaitForPhase(seq, 1, 10f);
            Assert.AreEqual(1, seq.PhaseIndex, "Expected Phase 1 before starting full raid completion test.");

            // Silence watchtower sentries so the stationary player survives the capture timer.
            foreach (WatchtowerSentry s in Object.FindObjectsByType<WatchtowerSentry>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                KillSentry(s);

            // Stage 1: Clear exterior guards
            foreach (EnemySoldierAI guard in GetRaidGuardList(raidZone, "_exteriorGuards"))
                KillSoldier(guard);

            float stage2Deadline = Time.time + 3f;
            while ((raidZone.RaidPhase != HangarRaidPhase.InfiltrationCapture || seq.PhaseIndex < 2) && Time.time < stage2Deadline)
                yield return null;

            Assert.AreEqual(HangarRaidPhase.InfiltrationCapture, raidZone.RaidPhase);
            Assert.AreEqual(2, seq.PhaseIndex);

            // Stage 2: Clear interior guards and hold inside HangarCaptureZone
            foreach (EnemySoldierAI guard in GetRaidGuardList(raidZone, "_interiorGuards"))
                KillSoldier(guard);

            yield return null;
            Assert.AreEqual(0, raidZone.InteriorGuardsRemaining, "All interior guards should be cleared.");

            Vector3 capturePos = new Vector3(raidZone.transform.position.x, 0.08f, raidZone.transform.position.z);
            TeleportPlayer(player, capturePos);

            float captureDeadline = Time.time + Mathf.Max(25f, mission.HangarCaptureDuration + 8f);
            bool sawCapturing = false;
            while (raidZone.RaidPhase != HangarRaidPhase.CounterAttackDefense && Time.time < captureDeadline)
            {
                if (raidZone.IsCapturing)
                    sawCapturing = true;
                yield return null;
            }

            Assert.IsTrue(sawCapturing, "Player inside cleared hangar zone should begin capturing.");
            Assert.AreEqual(HangarRaidPhase.CounterAttackDefense, raidZone.RaidPhase, "Capture completion must trigger CounterAttackDefense.");

            yield return WaitForPhase(seq, 3, 2f);
            Assert.AreEqual(3, seq.PhaseIndex, "MissionSequenceController must advance to PhaseIndex==3.");
            Assert.AreEqual(MissionPhaseKind.ExternalStage, seq.CurrentPhase.kind);
            Assert.AreEqual(3, seq.CurrentPhase.stageId);

            // Stage 3: Verify counter-attack waves spawn on NavMesh and defeat them all
            int expectedTotalWaves = mission.CounterAttackWaveSize * 2;
            var seenReinforcements = new HashSet<EnemySoldierAI>();
            float waveDeadline = Time.time + Mathf.Max(20f, mission.CounterAttackSecondDelay + mission.CounterAttackWaveSize * mission.CounterAttackSpawnStagger + 8f);

            while (mission.State != MissionState.Completed && Time.time < waveDeadline)
            {
                EnemySoldierAI[] liveSoldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                foreach (EnemySoldierAI soldier in liveSoldiers)
                {
                    if (!soldier || !soldier.name.StartsWith("HangarReinforcement_"))
                        continue;

                    if (seenReinforcements.Add(soldier))
                    {
                        bool onNavMesh = NavMesh.SamplePosition(soldier.transform.position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas);
                        Assert.IsTrue(onNavMesh, $"Reinforcement {soldier.name} spawned off NavMesh at {soldier.transform.position}.");
                        Assert.LessOrEqual(Mathf.Abs(soldier.transform.position.y - hit.position.y), 1.0f,
                            $"Reinforcement {soldier.name} height deviated from baked NavMesh.");
                    }

                    if (!soldier.IsDefeated)
                        KillSoldier(soldier);
                }

                yield return null;
            }

            Assert.AreEqual(expectedTotalWaves, seenReinforcements.Count, "Expected both counter-attack reinforcement waves to spawn.");
            Assert.IsTrue(raidZone.IsDefeated, "HangarCaptureZone must be defeated after counter-attack waves are cleared.");
            Assert.AreEqual(HangarRaidPhase.Completed, raidZone.RaidPhase);
            Assert.AreEqual(MissionState.Completed, mission.State, "Level08 must reach MissionState.Completed after all 3 stages.");
        }
    }
}
