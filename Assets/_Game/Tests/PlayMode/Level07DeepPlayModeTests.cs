using System.Collections;
using FpsGame.Gameplay;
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
    public class Level07DeepPlayModeTests
    {
        private static IEnumerator LoadLevel07()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level07_CombinedArms", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();
        }

        private static IEnumerator WaitForPhase(MissionSequenceController seq, int minPhaseIndex, float timeoutSeconds)
        {
            float deadline = Time.time + timeoutSeconds;
            while (seq && seq.PhaseIndex < minPhaseIndex && Time.time < deadline)
                yield return null;
        }

        [UnityTest]
        public IEnumerator Level07_OpeningObserve_AutoAdvancesAndPreserves9Targets()
        {
            yield return LoadLevel07();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            MissionPresentationController pres = Object.FindAnyObjectByType<MissionPresentationController>();
            AlarmReinforcementController reinf = Object.FindAnyObjectByType<AlarmReinforcementController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            HealthComponent playerHp = player ? player.GetComponent<HealthComponent>() : null;

            Assert.IsNotNull(mission);
            Assert.IsNotNull(seq);
            Assert.IsNotNull(pres);
            Assert.IsNotNull(reinf);
            Assert.IsNotNull(playerHp);

            Assert.AreEqual(9, mission.TotalTargets, "L07 must preserve 9 active mission targets (3 convoy + 5 infantry + 1 heli).");
            Assert.AreEqual(135f, playerHp.MaxHealth, 0.5f, "L07 player maxHealth should remain 135.");
            Assert.IsNotNull(seq.Phases);
            Assert.AreEqual(4, seq.Phases.Length, "L07 should wire Observe + Convoy + Infantry + Heli phases.");
            Assert.AreEqual(0, seq.PhaseIndex);
            Assert.AreEqual(MissionPhaseKind.Observe, seq.CurrentPhase.kind);
            Assert.IsTrue(seq.CurrentPhase.autoAdvanceAfterFocus);
            Assert.IsTrue(seq.IsObserveOrBriefingActive);
            Assert.IsFalse(reinf.ReinforcementsDeployed, "Flank reinforcements must start inactive.");
            Assert.AreEqual(2, reinf.ConfiguredCount, "L07 must configure 2 flank reinforcement soldiers.");

            yield return WaitForPhase(seq, 1, 14f);

            Assert.AreEqual(1, seq.PhaseIndex, "Phase 0 Observe should auto-advance to Phase 1.");
            Assert.AreEqual(MissionPhaseKind.DefeatTargets, seq.CurrentPhase.kind);
            Assert.AreEqual("ZIRHLI KONVOYU DURDUR", seq.CurrentPhase.objective);
            Assert.AreEqual(9, mission.TotalTargets);
            Assert.AreEqual(MissionState.InProgress, mission.State);
        }

        [UnityTest]
        public IEnumerator Level07_ConvoyPanic_ReturnFireAndFlankReinforcements()
        {
            yield return LoadLevel07();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            ConvoyAmbushDirector ambush = Object.FindAnyObjectByType<ConvoyAmbushDirector>();
            AlarmReinforcementController reinf = Object.FindAnyObjectByType<AlarmReinforcementController>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(seq);
            Assert.IsNotNull(ambush);
            Assert.IsNotNull(reinf);
            Assert.AreEqual(9, mission.TotalTargets);

            yield return WaitForPhase(seq, 1, 14f);
            Assert.GreaterOrEqual(seq.PhaseIndex, 1, "Must finish opening Observe before convoy ambush test.");

            ConvoyVehicle[] vehicles = Object.FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            Assert.AreEqual(3, vehicles.Length, "L07 must have 3 active convoy vehicles.");

            ConvoyVehicle struck = vehicles[0];
            float chipDamage = Mathf.Min(25f, struck.MaxHealth * 0.25f);
            struck.TakeDamage(new DamageInfo
            {
                Amount = chipDamage,
                Type = DamageType.Rocket,
                HitPoint = struck.transform.position + Vector3.up * 1.2f,
                HitNormal = Vector3.up,
                Direction = Vector3.forward
            });
            yield return null;

            Assert.IsTrue(ambush.IsConvoyAlerted, "First hit on convoy must alert ConvoyAmbushDirector.");
            Assert.IsTrue(ambush.HasAlarmedReinforcements, "First convoy alert must queue flank reinforcements.");

            bool anySurvivorInPanic = false;
            for (int i = 0; i < vehicles.Length; i++)
            {
                ConvoyVehicle v = vehicles[i];
                if (!v || v == struck || v.IsDefeated) continue;
                if (v.IsInPanicEscape && v.AlarmSpeedMultiplier > 1.2f)
                {
                    anySurvivorInPanic = true;
                    break;
                }
            }
            Assert.IsTrue(anySurvivorInPanic, "At least one surviving convoy vehicle must enter panic escape with boosted speed.");

            float deadline = Time.time + 6.5f;
            while ((!reinf.ReinforcementsDeployed || ambush.ReturnFireShotsFired == 0) && Time.time < deadline)
                yield return null;

            Assert.IsTrue(reinf.ReinforcementsDeployed, "Flank reinforcements must deploy after alarm delay.");
            Assert.AreEqual(2, reinf.DeployedCount, "Both flank reinforcement soldiers must deploy.");
            Assert.Greater(ambush.ReturnFireShotsFired, 0, "Alerted convoy must fire return shots when player is exposed on ridge.");

            EnemySoldierAI[] activeSoldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            int onNavMeshReinforcements = 0;
            foreach (EnemySoldierAI s in activeSoldiers)
            {
                if (!s || s.AlarmGroupId != "L07_FlankReinforcements") continue;
                NavMeshAgent agent = s.GetComponent<NavMeshAgent>();
                bool validNav = (agent && agent.isOnNavMesh) ||
                                NavMesh.SamplePosition(s.transform.position, out _, 2.5f, NavMesh.AllAreas);
                Assert.IsTrue(validNav, $"Reinforcement {s.name} must deploy onto baked NavMesh.");
                onNavMeshReinforcements++;
            }
            Assert.AreEqual(2, onNavMeshReinforcements, "Both deployed flank reinforcements must be active on NavMesh.");
        }

        [UnityTest]
        public IEnumerator Level07_EscortHelicopter_DamageStagesAndTelegraphSuppression()
        {
            yield return LoadLevel07();

            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            AirTarget heli = Object.FindAnyObjectByType<AirTarget>();

            Assert.IsNotNull(seq);
            Assert.IsNotNull(heli);
            Assert.IsFalse(heli.IsDefeated);
            Assert.AreEqual(0, heli.DamageStage);

            yield return WaitForPhase(seq, 1, 14f);
            Assert.GreaterOrEqual(seq.PhaseIndex, 1, "Must finish Observe so helicopter air attacks become active.");

            float telegraphDeadline = Time.time + 10f;
            while (!heli.IsTelegraphing && Time.time < telegraphDeadline)
                yield return null;

            Assert.IsTrue(heli.IsTelegraphing, "Escort helicopter should enter telegraphed air attack after Observe.");
            Assert.GreaterOrEqual(heli.TelegraphCount, 1);

            // Suppress attack (threshold = 25f) with non-stage-1 bullet damage
            float suppressDmg = Mathf.Clamp(heli.MaxHealth * 0.12f, 26f, heli.MaxHealth * 0.28f);
            heli.TakeDamage(new DamageInfo
            {
                Amount = suppressDmg,
                Type = DamageType.Bullet,
                HitPoint = heli.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward
            });
            yield return null;

            Assert.IsTrue(heli.WasAttackSuppressed, "Landing >= 25 damage during telegraph must suppress the helicopter attack.");
            Assert.IsFalse(heli.IsTelegraphing, "Suppressed attack must immediately cancel telegraph.");
            Assert.AreEqual(0, heli.DamageStage, "Helicopter should still be above 65% HP after suppression hit.");

            // Damage to ~55% -> Stage 1 (smoke)
            float toStage1 = Mathf.Max(1f, heli.CurrentHealth - heli.MaxHealth * 0.55f);
            heli.TakeDamage(new DamageInfo
            {
                Amount = toStage1,
                Type = DamageType.Bullet,
                HitPoint = heli.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward
            });
            yield return null;
            Assert.AreEqual(1, heli.DamageStage, "Helicopter at ~55% HP must enter DamageStage 1.");
            Assert.IsFalse(heli.IsDefeated);

            // Damage to ~25% -> Stage 2 (heavy smoke + fire light)
            float toStage2 = Mathf.Max(1f, heli.CurrentHealth - heli.MaxHealth * 0.25f);
            heli.TakeDamage(new DamageInfo
            {
                Amount = toStage2,
                Type = DamageType.Bullet,
                HitPoint = heli.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward
            });
            yield return null;
            Assert.AreEqual(2, heli.DamageStage, "Helicopter at ~25% HP must enter DamageStage 2.");
            Assert.IsFalse(heli.IsDefeated);

            // Lethal rocket -> Stage 3 (crash physics)
            heli.TakeDamage(new DamageInfo
            {
                Amount = heli.CurrentHealth + 50f,
                Type = DamageType.Rocket,
                HitPoint = heli.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward
            });
            yield return null;

            Assert.AreEqual(3, heli.DamageStage, "Destroyed helicopter must enter DamageStage 3.");
            Assert.IsTrue(heli.IsDefeated);
            Rigidbody rb = heli.GetComponent<Rigidbody>();
            Assert.IsNotNull(rb);
            Assert.IsFalse(rb.isKinematic, "Destroyed helicopter must switch to dynamic crash physics.");
        }

        [UnityTest]
        public IEnumerator Level07_TwinWatchtowerSentries_DefeatDisablesSearchlights()
        {
            yield return LoadLevel07();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            WatchtowerSentry[] sentries = Object.FindObjectsByType<WatchtowerSentry>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);

            Assert.IsNotNull(mission);
            Assert.AreEqual(9, mission.TotalTargets, "Adding twin watchtower sentries must keep TotalTargets == 9.");
            Assert.AreEqual(2, sentries.Length, "L07 must have exactly 2 active watchtower sentries.");

            foreach (WatchtowerSentry sentry in sentries)
            {
                Assert.IsNotNull(sentry);
                Assert.IsFalse(sentry.IsDead);
                Assert.AreEqual(65f, sentry.MaxHealth, 0.5f);
                Assert.IsNotNull(sentry.Searchlight, $"Sentry {sentry.name} must be linked to its TowerSearchlight.");
                Assert.IsFalse(sentry.Searchlight.IsDisabled);

                sentry.TakeDamage(new DamageInfo
                {
                    Amount = sentry.MaxHealth + 25f,
                    Type = DamageType.Bullet,
                    HitPoint = sentry.transform.position + Vector3.up * 0.9f,
                    HitNormal = Vector3.up,
                    Direction = Vector3.forward
                });
            }
            yield return null;

            foreach (WatchtowerSentry sentry in sentries)
            {
                Assert.IsTrue(sentry.IsDead, $"Sentry {sentry.name} must be dead after lethal damage.");
                Assert.IsTrue(sentry.Searchlight.IsDisabled, $"Killing sentry {sentry.name} must disable its searchlight.");
            }

            Assert.AreEqual(9, mission.TotalTargets, "TotalTargets must remain 9 after killing both sentries.");
            Assert.AreEqual(0, mission.DefeatedTargets, "Watchtower sentries must not count toward IMissionTarget defeats.");
        }
    }
}
