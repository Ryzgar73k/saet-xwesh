using System.Collections;
using FpsGame.Gameplay;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MobileTacticalFPS.Tests
{
    public class Level04DeepPlayModeTests
    {
        private const string SceneName = "Level04_HelicopterDown";

        private static IEnumerator LoadLevel04()
        {
            Time.timeScale = 1f;
            AsyncOperation load = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            Assert.IsNotNull(load, $"Failed to start loading scene {SceneName}.");
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();
        }

        private static IEnumerator WaitForPhase(MissionSequenceController seq, int targetPhase, float timeoutSeconds)
        {
            float elapsed = 0f;
            while (seq.PhaseIndex < targetPhase && elapsed < timeoutSeconds)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Level04_OpeningObserve_AutoAdvancesAndPreservesSingleTarget()
        {
            yield return LoadLevel04();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            MissionPresentationController pres = Object.FindAnyObjectByType<MissionPresentationController>();
            AirTarget heli = Object.FindAnyObjectByType<AirTarget>();

            Assert.IsNotNull(mission, "MissionManager must exist in Level 04.");
            Assert.IsNotNull(seq, "MissionSequenceController must exist in Level 04.");
            Assert.IsNotNull(pres, "MissionPresentationController must exist in Level 04.");
            Assert.IsNotNull(heli, "Target_Helicopter_001 AirTarget must exist in Level 04.");

            Assert.AreEqual(1, mission.TotalTargets, "WatchtowerSentry must not affect Level 04 TotalTargets == 1.");
            Assert.AreEqual(0, seq.PhaseIndex, "Level 04 should start in Phase 0 (Observe).");
            Assert.AreEqual(MissionPhaseKind.Observe, seq.CurrentPhase.kind);
            Assert.IsTrue(seq.IsObserveOrBriefingActive, "Observe/briefing should be active at mission start.");
            Assert.AreEqual(0, heli.AttacksFiredCount, "Helicopter must not fire during Observe.");

            yield return WaitForPhase(seq, 1, 15f);

            Assert.AreEqual(1, seq.PhaseIndex, "Phase 0 Observe should auto-advance to Phase 1.");
            Assert.AreEqual(MissionPhaseKind.DefeatTargets, seq.CurrentPhase.kind);
            Assert.IsFalse(seq.IsObserveOrBriefingActive, "Observe/briefing must end once Phase 1 starts.");
            Assert.AreEqual(1, mission.TotalTargets, "TotalTargets must remain 1 after advancing to Phase 1.");
            Assert.AreEqual(0, heli.AttacksFiredCount, "Helicopter must not fire before Observe ends.");
        }

        [UnityTest]
        public IEnumerator Level04_HelicopterDamageStages_SmokeThenFireThenCrash()
        {
            yield return LoadLevel04();

            AirTarget heli = Object.FindAnyObjectByType<AirTarget>();
            Assert.IsNotNull(heli, "Target_Helicopter_001 AirTarget must exist in Level 04.");
            Assert.AreEqual(0, heli.DamageStage, "Helicopter should start at DamageStage 0.");
            Assert.IsFalse(heli.IsDefeated);

            // Step 1: bring HP down to ~55% (inside (35%, 65%]) -> DamageStage 1 (smoke)
            float stage1Target = heli.MaxHealth * 0.55f;
            int guard = 0;
            while (heli.CurrentHealth > stage1Target && guard++ < 120)
            {
                heli.TakeDamage(new DamageInfo
                {
                    Amount = 10f,
                    Type = DamageType.Bullet,
                    HitPoint = heli.transform.position,
                    HitNormal = Vector3.up,
                    Direction = Vector3.forward
                });
            }
            yield return null;
            Assert.Greater(heli.CurrentHealth, heli.MaxHealth * 0.35f, "Helicopter HP should still be above Stage 2 threshold.");
            Assert.LessOrEqual(heli.CurrentHealth, heli.MaxHealth * 0.65f, "Helicopter HP should be at or below Stage 1 threshold.");
            Assert.AreEqual(1, heli.DamageStage, "Helicopter at ~55% HP must enter DamageStage 1 (smoke).");
            Assert.IsFalse(heli.IsDefeated);

            // Step 2: bring HP down to ~25% (inside (0%, 35%]) -> DamageStage 2 (heavy smoke + fire)
            float stage2Target = heli.MaxHealth * 0.25f;
            guard = 0;
            while (heli.CurrentHealth > stage2Target && guard++ < 120)
            {
                heli.TakeDamage(new DamageInfo
                {
                    Amount = 10f,
                    Type = DamageType.Bullet,
                    HitPoint = heli.transform.position,
                    HitNormal = Vector3.up,
                    Direction = Vector3.forward
                });
            }
            yield return null;
            Assert.Greater(heli.CurrentHealth, 0f, "Helicopter should still be airborne at ~25% HP.");
            Assert.LessOrEqual(heli.CurrentHealth, heli.MaxHealth * 0.35f, "Helicopter HP should be at or below Stage 2 threshold.");
            Assert.AreEqual(2, heli.DamageStage, "Helicopter at ~25% HP must enter DamageStage 2 (fire).");
            Assert.IsFalse(heli.IsDefeated);

            // Step 3: lethal damage -> DamageStage 3 & IsDefeated
            heli.TakeDamage(new DamageInfo
            {
                Amount = heli.MaxHealth * 4f,
                Type = DamageType.Rocket,
                HitPoint = heli.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward
            });
            yield return null;
            Assert.AreEqual(0f, heli.CurrentHealth, 0.01f);
            Assert.AreEqual(3, heli.DamageStage, "Destroyed helicopter must be at DamageStage 3.");
            Assert.IsTrue(heli.IsDefeated, "Destroyed helicopter must report IsDefeated == true.");
        }

        [UnityTest]
        public IEnumerator Level04_HelicopterAirAttackTelegraph_CanBeSuppressed()
        {
            yield return LoadLevel04();

            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            AirTarget heli = Object.FindAnyObjectByType<AirTarget>();
            PlayerMotor motor = Object.FindAnyObjectByType<PlayerMotor>();
            HealthComponent playerHp = motor ? motor.GetComponent<HealthComponent>() : null;

            Assert.IsNotNull(seq);
            Assert.IsNotNull(heli);
            Assert.IsNotNull(playerHp);

            // Wait past Phase 0 Observe
            yield return WaitForPhase(seq, 1, 15f);
            Assert.GreaterOrEqual(seq.PhaseIndex, 1, "Observe phase must advance before helicopter air attacks.");

            // Wait for the helicopter to enter its telegraphed air attack window
            float waitElapsed = 0f;
            while (!heli.IsTelegraphing && heli.TelegraphCount == 0 && waitElapsed < 16f)
            {
                if (playerHp.CurrentHealth < playerHp.MaxHealth * 0.6f)
                    playerHp.ResetHealth();
                waitElapsed += Time.deltaTime;
                yield return null;
            }

            Assert.Greater(heli.TelegraphCount, 0, "Helicopter must enter a telegraphed air attack after Observe.");
            Assert.IsTrue(heli.IsTelegraphing, "Helicopter should still be telegraphing when suppression damage is applied.");

            // Apply >=30 effective damage (bulletMultiplier is 0.55 on L04 heli, so 65 raw -> ~35.75 effective >= 25 threshold)
            heli.TakeDamage(new DamageInfo
            {
                Amount = 65f,
                Type = DamageType.Bullet,
                HitPoint = heli.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward
            });
            yield return null;

            Assert.IsTrue(heli.WasAttackSuppressed, "Applying >=30 effective damage during telegraph must suppress the attack.");
            Assert.IsFalse(heli.IsTelegraphing, "Suppressed attack must immediately cancel the telegraph state.");
            Assert.IsFalse(heli.IsDefeated, "Suppressing the attack must not destroy the helicopter.");
        }

        [UnityTest]
        public IEnumerator Level04_ValleyWatchtowerSentry_DeathDisablesSearchlight()
        {
            yield return LoadLevel04();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            WatchtowerSentry sentry = Object.FindAnyObjectByType<WatchtowerSentry>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(sentry, "Valley watchtower must have an active WatchtowerSentry.");
            Assert.IsNotNull(sentry.Searchlight, "Valley WatchtowerSentry must be linked to its TowerSearchlight.");
            Assert.IsFalse(sentry.IsDead);
            Assert.IsFalse(sentry.Searchlight.IsDisabled, "Searchlight should start active while sentry is alive.");
            Assert.AreEqual(1, mission.TotalTargets, "WatchtowerSentry must not be counted as an IMissionTarget.");

            IDamageable damageable = sentry;
            damageable.TakeDamage(new DamageInfo
            {
                Amount = sentry.MaxHealth + 25f,
                Type = DamageType.Bullet,
                HitPoint = sentry.transform.position + Vector3.up * 1.0f,
                HitNormal = Vector3.back,
                Direction = Vector3.forward
            });
            yield return null;

            Assert.IsTrue(sentry.IsDead, "WatchtowerSentry must die after lethal IDamageable hit.");
            Assert.IsTrue(sentry.Searchlight.IsDisabled, "Killing the watchtower sentry must disable its searchlight.");
            Assert.AreEqual(1, mission.TotalTargets, "TotalTargets must stay 1 after killing the sentry.");
        }
    }
}
