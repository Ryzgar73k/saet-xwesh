using System.Collections;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MobileTacticalFPS.Tests
{
    public class Level05DeepPlayModeTests
    {
        private const string SceneName = "Level05_BixiAntiAir";

        private static IEnumerator LoadLevel05()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            Assert.IsNotNull(load, $"Failed to start loading {SceneName}.");
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator Level05_OpeningObserve_LocksBixiFireThenUnlocks()
        {
            yield return LoadLevel05();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            MissionPresentationController pres = Object.FindAnyObjectByType<MissionPresentationController>();
            EmplacementWeapon turret = Object.FindAnyObjectByType<EmplacementWeapon>();
            PlayerMotor motor = Object.FindAnyObjectByType<PlayerMotor>();

            Assert.IsNotNull(mission, "MissionManager missing in Level 05.");
            Assert.IsNotNull(seq, "MissionSequenceController missing in Level 05.");
            Assert.IsNotNull(pres, "MissionPresentationController missing in Level 05.");
            Assert.IsNotNull(turret, "Bixi EmplacementWeapon missing in Level 05.");
            Assert.IsNotNull(motor, "PlayerMotor missing in Level 05.");

            Assert.AreEqual(5, mission.TotalTargets, "Level 05 TotalTargets must remain 5.");
            Assert.AreEqual(0, seq.PhaseIndex, "Level 05 should start on Phase 0 (Observe).");
            Assert.AreEqual(MissionPhaseKind.Observe, seq.CurrentPhase.kind, "Phase 0 must be Observe.");
            Assert.IsTrue(turret.IsMounted, "Bixi turret should auto-mount on start.");
            Assert.IsTrue(turret.IsFireExternallyLocked, "Bixi turret fire must be externally locked during Observe briefing.");
            Assert.IsFalse(turret.TryFireOncePublic(), "Bixi turret must refuse firing while externally locked.");
            Assert.IsTrue(motor.IsMovementLocked, "Player movement must stay locked while mounted during Observe.");

            float elapsed = 0f;
            while (seq.IsObserveOrBriefingActive && elapsed < 20f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            Assert.IsFalse(seq.IsObserveOrBriefingActive, "Observe phase should auto-advance after focus and radio briefing.");
            Assert.AreEqual(1, seq.PhaseIndex, "After Observe, sequence should enter Phase 1 (Wave 1 jets).");
            Assert.IsTrue(turret.IsMounted, "Player should remain mounted on Bixi turret after Observe.");
            Assert.IsFalse(turret.IsFireExternallyLocked, "Bixi turret fire must unlock once Observe ends.");
            Assert.IsTrue(turret.TryFireOncePublic(), "Bixi turret TryFireOncePublic() must succeed after Observe unlocks fire.");
            Assert.Greater(turret.ShotsFired, 0, "ShotsFired should increment after firing.");
            Assert.IsTrue(motor.IsMovementLocked, "Player movement must remain locked because still mounted on Bixi turret.");
        }

        [UnityTest]
        public IEnumerator Level05_JetDamageStages_SmokeFireCrash()
        {
            yield return LoadLevel05();

            AirTarget[] jets = Object.FindObjectsByType<AirTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            Assert.AreEqual(5, jets.Length, "Level 05 must have 5 active F-16 AirTargets.");

            AirTarget jet = jets[0];
            Assert.AreEqual(0, jet.DamageStage, "Fresh jet should start at DamageStage 0.");
            Assert.IsFalse(jet.IsDefeated, "Fresh jet must not be defeated.");

            // Stage 1: <= 65% HP triggers damage smoke. (L5 jets have bulletMultiplier=0.22, so use Rocket/Explosion or scale accordingly.)
            const float bulletMult = 0.22f;
            jet.TakeDamage(new DamageInfo
            {
                Amount = (jet.MaxHealth * 0.40f) / bulletMult,
                Type = DamageType.Bullet,
                HitPoint = jet.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward
            });
            yield return null;
            Assert.AreEqual(1, jet.DamageStage, "Jet should enter DamageStage 1 (smoke) at ~60% HP.");
            Assert.IsNotNull(jet.transform.Find("AirDamageSmoke"), "Stage 1 should create AirDamageSmoke VFX.");
            Assert.IsFalse(jet.IsDefeated, "Jet should still be alive at ~60% HP.");

            // Stage 2: <= 35% HP triggers heavy smoke and fire light.
            jet.TakeDamage(new DamageInfo
            {
                Amount = (jet.MaxHealth * 0.30f) / bulletMult,
                Type = DamageType.Bullet,
                HitPoint = jet.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward
            });
            yield return null;
            Assert.AreEqual(2, jet.DamageStage, "Jet should enter DamageStage 2 (fire) at ~30% HP.");
            Assert.IsNotNull(jet.transform.Find("AirDamageFireLight"), "Stage 2 should create AirDamageFireLight.");
            Assert.IsFalse(jet.IsDefeated, "Jet should still be alive at ~30% HP.");

            // Stage 3: <= 0 HP triggers crash physics.
            jet.TakeDamage(new DamageInfo
            {
                Amount = (jet.CurrentHealth + 25f) / bulletMult,
                Type = DamageType.Bullet,
                HitPoint = jet.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward
            });
            yield return null;
            Assert.AreEqual(3, jet.DamageStage, "Destroyed jet should enter DamageStage 3 (crash).");
            Assert.IsTrue(jet.IsDefeated, "Destroyed jet must report IsDefeated == true.");
            Assert.IsTrue(jet.IsCrashing || jet.HasImpactedGround, "Destroyed jet must transition to crashing or impacted state.");
        }

        [UnityTest]
        public IEnumerator Level05_JetTelegraph_CanBeSuppressedByDamage()
        {
            yield return LoadLevel05();

            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor motor = Object.FindAnyObjectByType<PlayerMotor>();
            HealthComponent playerHp = motor ? motor.GetComponent<HealthComponent>() : null;
            AirTarget[] jets = Object.FindObjectsByType<AirTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);

            Assert.IsNotNull(seq, "MissionSequenceController missing in Level 05.");
            Assert.IsNotNull(playerHp, "Player HealthComponent missing in Level 05.");
            Assert.AreEqual(5, jets.Length, "Level 05 must have 5 active F-16 AirTargets.");

            // Wait past Observe phase so spline air attacks are permitted.
            float observeWait = 0f;
            while (seq.IsObserveOrBriefingActive && observeWait < 20f)
            {
                observeWait += Time.deltaTime;
                yield return null;
            }
            Assert.IsFalse(seq.IsObserveOrBriefingActive, "Observe phase must finish before testing jet telegraph.");

            AirTarget telegraphing = null;
            float wait = 0f;
            while (telegraphing == null && wait < 20f)
            {
                if (playerHp.CurrentHealth < playerHp.MaxHealth * 0.5f)
                    playerHp.ResetHealth();

                foreach (AirTarget jet in jets)
                {
                    if (jet && !jet.IsDefeated && jet.IsTelegraphing)
                    {
                        telegraphing = jet;
                        break;
                    }
                }
                if (telegraphing == null)
                {
                    wait += Time.deltaTime;
                    yield return null;
                }
            }

            Assert.IsNotNull(telegraphing, "Expected at least one F-16 jet to begin telegraphing an attack within 20s after Observe.");
            Assert.Greater(telegraphing.CurrentHealth, 35f, "Telegraphing jet should survive suppression shot.");

            // L5 jets have bulletMultiplier=0.22; deliver ~33 effective damage (150 raw bullet dmg, equivalent to ~4-5 Bixi hits) to pass the 25 suppression threshold.
            telegraphing.TakeDamage(new DamageInfo
            {
                Amount = 150f,
                Type = DamageType.Bullet,
                HitPoint = telegraphing.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward
            });
            yield return null;

            Assert.IsTrue(telegraphing.WasAttackSuppressed, "Applying >=30 damage during telegraph must suppress the jet attack.");
            Assert.IsFalse(telegraphing.IsTelegraphing, "Suppressed jet should immediately end its telegraph.");
        }

        [UnityTest]
        public IEnumerator Level05_TwinWatchtowerSentries_DefeatDisablesSearchlights()
        {
            yield return LoadLevel05();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            EmplacementWeapon turret = Object.FindAnyObjectByType<EmplacementWeapon>();
            WatchtowerSentry[] sentries = Object.FindObjectsByType<WatchtowerSentry>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);

            Assert.IsNotNull(mission, "MissionManager missing in Level 05.");
            Assert.IsNotNull(turret, "Bixi EmplacementWeapon missing in Level 05.");
            Assert.AreEqual(5, mission.TotalTargets, "TotalTargets must remain 5 with watchtower sentries present.");
            Assert.AreEqual(2, sentries.Length, "Level 05 must have exactly 2 WatchtowerSentry instances.");

            Vector3 sightOrigin = turret.transform.position + Vector3.up * 1.5f;
            foreach (WatchtowerSentry sentry in sentries)
            {
                Assert.IsNotNull(sentry.Searchlight, $"Sentry {sentry.name} must be linked to a TowerSearchlight.");
                Assert.IsFalse(sentry.Searchlight.IsDisabled, $"Searchlight on {sentry.name} should start enabled.");

                Vector3 targetPos = sentry.transform.position + Vector3.up * 1.0f;
                Vector3 localDir = turret.transform.InverseTransformPoint(targetPos) - turret.transform.InverseTransformPoint(sightOrigin);
                float horizDist = new Vector2(localDir.x, localDir.z).magnitude;
                float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                float pitch = Mathf.Atan2(localDir.y, Mathf.Max(0.01f, horizDist)) * Mathf.Rad2Deg;
                Assert.IsTrue(yaw >= turret.MinYaw && yaw <= turret.MaxYaw,
                    $"Sentry {sentry.name} yaw {yaw:F1}° outside Bixi envelope [{turret.MinYaw}, {turret.MaxYaw}].");
                Assert.IsTrue(pitch >= turret.MinPitch && pitch <= turret.MaxPitch,
                    $"Sentry {sentry.name} pitch {pitch:F1}° outside Bixi envelope [{turret.MinPitch}, {turret.MaxPitch}].");

                sentry.TakeDamage(new DamageInfo
                {
                    Amount = sentry.MaxHealth + 25f,
                    Type = DamageType.Bullet,
                    HitPoint = sentry.transform.position + Vector3.up * 1.0f,
                    HitNormal = Vector3.up,
                    Direction = Vector3.forward
                });
            }

            yield return null;

            foreach (WatchtowerSentry sentry in sentries)
            {
                Assert.IsTrue(sentry.IsDead, $"Sentry {sentry.name} should be dead after fatal damage.");
                Assert.IsTrue(sentry.Searchlight.IsDisabled, $"Killing {sentry.name} must disable its TowerSearchlight.");
                Assert.IsTrue(!sentry.Searchlight.SpotLight || !sentry.Searchlight.SpotLight.enabled,
                    $"SpotLight on {sentry.name} must be turned off after sentry defeat.");
            }

            Assert.AreEqual(5, mission.TotalTargets, "Killing watchtower sentries must keep TotalTargets == 5.");
            Assert.AreEqual(MissionState.InProgress, mission.State, "Killing watchtower sentries alone must not finish the mission.");
        }
    }
}
