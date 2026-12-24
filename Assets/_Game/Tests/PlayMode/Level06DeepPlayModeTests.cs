using System.Collections;
using System.Collections.Generic;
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
    public class Level06DeepPlayModeTests
    {
        private const string SceneName = "Level06_ConvoyInfantry";

        private static IEnumerator LoadLevel06()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();
        }

        private static IEnumerator WaitForPhase(MissionSequenceController seq, int minPhaseIndex, float timeoutSeconds = 12f)
        {
            float elapsed = 0f;
            while (seq.PhaseIndex < minPhaseIndex && elapsed < timeoutSeconds)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Level06_OpeningObserve_AutoAdvancesAndPreserves7Targets()
        {
            yield return LoadLevel06();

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

            Assert.AreEqual(135f, playerHp.MaxHealth, 0.01f, "Level 06 player maxHealth must stay 135.");
            Assert.AreEqual(7, mission.TotalTargets, "Initial TotalTargets must remain 7 (5 soldiers + 2 Hummers).");
            Assert.AreEqual(2, reinf.ConfiguredCount, "2 reinforcements must be preconfigured inactive.");
            Assert.IsFalse(reinf.ReinforcementsDeployed, "Reinforcements must start inactive before alarm.");

            EnemySoldierAI[] activeSoldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            ConvoyVehicle[] activeConvoy = Object.FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            Assert.AreEqual(5, activeSoldiers.Length, "5 initial soldiers must be active.");
            Assert.AreEqual(2, activeConvoy.Length, "2 Hummers must be active.");

            Assert.AreEqual(0, seq.PhaseIndex, "Level 06 must start in Phase 0 (Observe).");
            Assert.IsNotNull(seq.CurrentPhase);
            Assert.AreEqual(MissionPhaseKind.Observe, seq.CurrentPhase.kind);
            Assert.AreEqual("GÜN BATIMI VADİSİNİ GÖZLE", seq.CurrentPhase.objective);
            Assert.IsTrue(seq.IsObserveOrBriefingActive);

            yield return WaitForPhase(seq, 1, 12f);

            Assert.AreEqual(1, seq.PhaseIndex, "Observe phase must auto-advance to Phase 1 (infantry).");
            Assert.IsNotNull(seq.CurrentPhase);
            Assert.AreEqual(MissionPhaseKind.DefeatTargets, seq.CurrentPhase.kind);
            Assert.AreEqual("VADİ PİYADESİNİ TEMİZLE", seq.CurrentPhase.objective);
            Assert.IsFalse(seq.IsObserveOrBriefingActive);
            Assert.AreEqual(7, mission.TotalTargets, "TotalTargets must remain 7 after Observe ends.");
        }

        [UnityTest]
        public IEnumerator Level06_ConvoyHit_TriggersPanicSpeedReturnFireAndReinforcements()
        {
            yield return LoadLevel06();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            ConvoyAmbushDirector ambush = Object.FindAnyObjectByType<ConvoyAmbushDirector>();
            AlarmReinforcementController reinf = Object.FindAnyObjectByType<AlarmReinforcementController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            HealthComponent playerHp = player ? player.GetComponent<HealthComponent>() : null;
            ConvoyVehicle[] convoy = Object.FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);

            Assert.IsNotNull(mission);
            Assert.IsNotNull(seq);
            Assert.IsNotNull(ambush);
            Assert.IsNotNull(reinf);
            Assert.IsNotNull(player);
            Assert.IsNotNull(playerHp);
            Assert.AreEqual(2, convoy.Length);

            yield return WaitForPhase(seq, 1, 12f);
            Assert.GreaterOrEqual(seq.PhaseIndex, 1, "Must advance past Observe before testing convoy hit.");

            Assert.IsFalse(ambush.IsConvoyAlerted);
            Assert.IsFalse(reinf.ReinforcementsDeployed);

            ConvoyVehicle targetHummer = convoy[0];
            ConvoyVehicle survivingHummer = convoy[1];

            targetHummer.TakeDamage(new DamageInfo
            {
                Amount = 25f,
                Type = DamageType.Rocket,
                Source = player.gameObject,
                Victim = targetHummer.gameObject,
                HitPoint = targetHummer.transform.position + Vector3.up * 1.2f,
                HitNormal = Vector3.back,
                Direction = Vector3.forward
            });

            yield return null;
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(ambush.IsConvoyAlerted, "Damaging a Hummer must alert ConvoyAmbushDirector.");
            Assert.IsTrue(survivingHummer.IsInPanicEscape, "Surviving Hummer must enter panic escape.");
            Assert.Greater(survivingHummer.AlarmSpeedMultiplier, 1.2f, "Surviving Hummer panic speed multiplier must increase.");

            float elapsed = 0f;
            while ((!reinf.ReinforcementsDeployed || ambush.ReturnFireShotsFired <= 0) && elapsed < 8f)
            {
                if (playerHp.CurrentHealth < 50f) playerHp.ResetHealth();
                elapsed += Time.deltaTime;
                yield return null;
            }

            Assert.IsTrue(reinf.ReinforcementsDeployed, "AlarmReinforcementController must deploy after delay.");
            Assert.AreEqual(2, reinf.DeployedCount, "Both reinforcement soldiers must be deployed.");
            Assert.Greater(ambush.ReturnFireShotsFired, 0, "Alerted convoy must fire return shots at exposed player.");

            EnemySoldierAI[] allSoldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            var deployed = new List<EnemySoldierAI>();
            foreach (EnemySoldierAI s in allSoldiers)
            {
                if (s && s.AlarmGroupId == "L06_Reinforcements")
                    deployed.Add(s);
            }

            Assert.AreEqual(2, deployed.Count, "Expected 2 active reinforcement soldiers with L06_Reinforcements group ID.");
            foreach (EnemySoldierAI r in deployed)
            {
                NavMeshAgent agent = r.GetComponent<NavMeshAgent>();
                Assert.IsNotNull(agent, $"Reinforcement {r.name} must have a NavMeshAgent.");
                Assert.IsTrue(agent.enabled, $"Reinforcement {r.name} NavMeshAgent must be enabled.");
                Assert.IsTrue(agent.isOnNavMesh, $"Reinforcement {r.name} must be on baked NavMesh.");
            }
        }

        [UnityTest]
        public IEnumerator Level06_WatchtowerSentry_DeathDisablesSearchlight()
        {
            yield return LoadLevel06();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            WatchtowerSentry sentry = Object.FindAnyObjectByType<WatchtowerSentry>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(sentry, "Level 06 valley watchtower must have an active WatchtowerSentry.");
            Assert.IsNotNull(sentry.Searchlight, "WatchtowerSentry must be linked to the tower searchlight.");
            Assert.IsFalse(sentry.Searchlight.IsDisabled, "Searchlight should start enabled.");
            Assert.IsFalse(sentry.IsDead, "Sentry should start alive.");
            Assert.AreEqual(7, mission.TotalTargets, "WatchtowerSentry must NOT change TotalTargets.");

            sentry.TakeDamage(new DamageInfo
            {
                Amount = sentry.MaxHealth + 25f,
                Type = DamageType.Bullet,
                Source = player ? player.gameObject : null,
                Victim = sentry.gameObject,
                HitPoint = sentry.transform.position + Vector3.up * 1.0f,
                HitNormal = Vector3.back,
                Direction = Vector3.forward
            });

            yield return null;

            Assert.IsTrue(sentry.IsDead, "Sentry must die after lethal damage.");
            Assert.IsTrue(sentry.Searchlight.IsDisabled, "Killing sentry must disable the tower searchlight.");
            Assert.AreEqual(7, mission.TotalTargets, "TotalTargets must stay 7 after sentry dies.");
        }

        [UnityTest]
        public IEnumerator Level06_ClearingInfantryAdvancesToConvoyPhase()
        {
            yield return LoadLevel06();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(seq);
            Assert.IsNotNull(player);

            yield return WaitForPhase(seq, 1, 12f);
            Assert.AreEqual(1, seq.PhaseIndex, "Must be on infantry phase (index 1) after Observe.");
            Assert.AreEqual("VADİ PİYADESİNİ TEMİZLE", seq.CurrentPhase.objective);

            EnemySoldierAI[] soldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            Assert.AreEqual(5, soldiers.Length, "Expected 5 active valley infantry soldiers.");

            foreach (EnemySoldierAI s in soldiers)
            {
                s.TakeDamage(new DamageInfo
                {
                    Amount = s.MaxHealth + 50f,
                    Type = DamageType.Bullet,
                    Source = player.gameObject,
                    Victim = s.gameObject,
                    HitPoint = s.transform.position + Vector3.up * 1.0f,
                    HitNormal = Vector3.back,
                    Direction = Vector3.forward
                });
            }

            float elapsed = 0f;
            while (seq.PhaseIndex < 2 && elapsed < 3f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            Assert.AreEqual(2, seq.PhaseIndex, "Clearing all 5 infantry soldiers must advance sequence to Phase 2.");
            Assert.IsNotNull(seq.CurrentPhase);
            Assert.AreEqual(MissionPhaseKind.DefeatTargets, seq.CurrentPhase.kind);
            Assert.AreEqual("ZIRHLI KONVOYU İMHA ET", seq.CurrentPhase.objective);
            Assert.AreEqual(5, mission.DefeatedTargets);
            Assert.AreEqual(MissionState.InProgress, mission.State);
        }
    }
}
