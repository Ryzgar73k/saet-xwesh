using System.Collections;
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
    public class Level03DeepPlayModeTests
    {
        private const string SceneName = "Level03_DroneDefense";

        private static IEnumerator LoadLevel03()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            Assert.IsNotNull(load, $"Failed to start loading {SceneName}.");
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator Level03_OpeningObserve_TagsAirTargetsAndAdvancesToWave1()
        {
            yield return LoadLevel03();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            MissionPresentationController pres = Object.FindAnyObjectByType<MissionPresentationController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            HealthComponent playerHp = player ? player.GetComponent<HealthComponent>() : null;

            Assert.IsNotNull(mission);
            Assert.IsNotNull(seq);
            Assert.IsNotNull(pres);
            Assert.IsNotNull(playerHp);

            Assert.AreEqual(6, mission.TotalTargets, "All 6 drones must remain active at mission start.");
            Assert.AreEqual(125f, playerHp.MaxHealth, 0.01f, "Level 03 player maxHealth should be balanced to 125.");
            Assert.AreEqual(0, seq.PhaseIndex, "Level 03 should start in Phase 0 (Observe).");
            Assert.IsNotNull(seq.CurrentPhase);
            Assert.AreEqual(MissionPhaseKind.Observe, seq.CurrentPhase.kind);
            Assert.IsTrue(seq.CurrentPhase.autoAdvanceAfterFocus, "Phase 0 Observe should auto-advance after focus/radio.");
            Assert.IsTrue(seq.IsObserveOrBriefingActive);

            int peakTagged = pres.TaggedReconCount;
            float elapsed = 0f;
            while (seq.PhaseIndex == 0 && elapsed < 14f)
            {
                if (pres.TaggedReconCount > peakTagged)
                    peakTagged = pres.TaggedReconCount;
                elapsed += Time.deltaTime;
                yield return null;
            }

            Assert.Greater(peakTagged, 0, "Opening Observe camera should recon-tag at least one AirTarget.");
            Assert.AreEqual(1, seq.PhaseIndex, $"Observe should auto-advance to Phase 1 (elapsed={elapsed:F2}s).");
            Assert.AreEqual(MissionPhaseKind.DefeatTargets, seq.CurrentPhase.kind);
            Assert.IsNotNull(seq.CurrentPhase.targets);
            Assert.AreEqual(3, seq.CurrentPhase.targets.Length, "Wave 1 should target the 3 closest drones.");
            Assert.IsFalse(seq.IsObserveOrBriefingActive);
            Assert.AreEqual(6, mission.TotalTargets);
        }

        [UnityTest]
        public IEnumerator Level03_DroneDamageStages_SmokeThenFireThenCrash()
        {
            yield return LoadLevel03();

            AirTarget[] drones = Object.FindObjectsByType<AirTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            Assert.AreEqual(6, drones.Length, "Expected 6 active AirTarget drones in Level 03.");

            AirTarget target = drones[0];
            Assert.AreEqual(0, target.DamageStage);
            Assert.IsFalse(target.IsDefeated);
            float maxHp = target.MaxHealth;
            Assert.Greater(maxHp, 1f);

            // Stage 1: damage to ~55% HP -> smoke
            target.TakeDamage(new DamageInfo
            {
                Amount = maxHp * 0.45f,
                Type = DamageType.Bullet,
                HitPoint = target.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward,
                Victim = target.gameObject
            });
            yield return null;
            Assert.AreEqual(1, target.DamageStage, $"Expected DamageStage 1 at ~55% HP (hp={target.CurrentHealth}/{maxHp}).");
            Assert.IsNotNull(target.transform.Find("AirDamageSmoke"), "Stage 1 should enable AirDamageSmoke.");
            Assert.IsFalse(target.IsDefeated);

            // Stage 2: damage to ~25% HP -> heavy smoke + fire light
            target.TakeDamage(new DamageInfo
            {
                Amount = maxHp * 0.30f,
                Type = DamageType.Bullet,
                HitPoint = target.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward,
                Victim = target.gameObject
            });
            yield return null;
            Assert.AreEqual(2, target.DamageStage, $"Expected DamageStage 2 at ~25% HP (hp={target.CurrentHealth}/{maxHp}).");
            Assert.IsNotNull(target.transform.Find("AirDamageFireLight"), "Stage 2 should enable AirDamageFireLight.");
            Assert.IsFalse(target.IsDefeated);

            // Stage 3: lethal damage -> crash physics active
            target.TakeDamage(new DamageInfo
            {
                Amount = maxHp,
                Type = DamageType.Bullet,
                HitPoint = target.transform.position,
                HitNormal = Vector3.up,
                Direction = Vector3.forward,
                Victim = target.gameObject
            });
            yield return null;
            yield return new WaitForFixedUpdate();

            Rigidbody rb = target.GetComponent<Rigidbody>();
            Assert.AreEqual(3, target.DamageStage, "Destroyed drone must reach DamageStage 3.");
            Assert.IsTrue(target.IsDefeated, "Destroyed drone must report IsDefeated.");
            Assert.IsNotNull(rb, "Drone must have a Rigidbody for crash physics.");
            Assert.IsFalse(rb.isKinematic, "Destroyed drone Rigidbody must become non-kinematic to crash.");
            Assert.IsTrue(rb.useGravity, "Destroyed drone Rigidbody must enable gravity.");
        }

        [UnityTest]
        public IEnumerator Level03_DroneTelegraph_ActivatesAndBlocksDuringObserve()
        {
            yield return LoadLevel03();

            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            HealthComponent playerHp = player ? player.GetComponent<HealthComponent>() : null;
            AirTarget[] drones = Object.FindObjectsByType<AirTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);

            Assert.IsNotNull(seq);
            Assert.IsNotNull(player);
            Assert.IsNotNull(playerHp);
            Assert.AreEqual(6, drones.Length);
            Assert.IsTrue(seq.IsObserveOrBriefingActive);

            // Verify no drone telegraphs or fires throughout Phase 0 Observe
            float observeElapsed = 0f;
            while (seq.IsObserveOrBriefingActive && observeElapsed < 14f)
            {
                foreach (AirTarget d in drones)
                {
                    Assert.IsFalse(d.IsTelegraphing, $"{d.name} must not telegraph during Observe.");
                    Assert.AreEqual(0, d.TelegraphCount, $"{d.name} TelegraphCount must remain 0 during Observe.");
                    Assert.AreEqual(0, d.AttacksFiredCount, $"{d.name} AttacksFiredCount must remain 0 during Observe.");
                }
                observeElapsed += Time.deltaTime;
                yield return null;
            }
            Assert.IsFalse(seq.IsObserveOrBriefingActive, $"Observe should finish within 14s (elapsed={observeElapsed:F2}s).");

            // Verify outpost FrontParapet blocks elevated drone LOS cleanly via raycast
            GameObject parapet = GameObject.Find("FrontParapet");
            Assert.IsNotNull(parapet, "Level 03 outpost must include FrontParapet cover.");
            Collider parapetCol = parapet.GetComponent<Collider>();
            Assert.IsNotNull(parapetCol, "FrontParapet must have a solid Collider.");

            Vector3 elevatedDronePos = new Vector3(0f, 7.38f, 18.5f);
            Vector3 tuckedPlayerTorso = new Vector3(0f, 1.08f, 5.3f);
            Vector3 rayDir = tuckedPlayerTorso - elevatedDronePos;
            bool blocked = Physics.Raycast(elevatedDronePos, rayDir.normalized, out RaycastHit hit,
                rayDir.magnitude, ~0, QueryTriggerInteraction.Ignore);
            Assert.IsTrue(blocked, "FrontParapet must intercept drone-to-tucked-player LOS raycast.");
            Assert.IsTrue(hit.collider.transform.IsChildOf(parapet.transform),
                $"Expected FrontParapet to block LOS, but hit '{hit.collider.name}'.");

            // After Observe, with player exposed at pad center, at least one drone must telegraph or fire
            bool anyTelegraphOrFire = false;
            float combatElapsed = 0f;
            while (!anyTelegraphOrFire && combatElapsed < 14f)
            {
                if (playerHp.CurrentHealth < 60f)
                    playerHp.ResetHealth();

                foreach (AirTarget d in drones)
                {
                    if (d && (d.TelegraphCount > 0 || d.AttacksFiredCount > 0))
                    {
                        anyTelegraphOrFire = true;
                        break;
                    }
                }
                combatElapsed += Time.deltaTime;
                yield return null;
            }

            Assert.IsTrue(anyTelegraphOrFire,
                $"Expected at least one drone to telegraph or fire within 14s after Observe (elapsed={combatElapsed:F2}s).");
        }

        [UnityTest]
        public IEnumerator Level03_TwoWavePhases_CompleteMissionAfterAll6Drones()
        {
            yield return LoadLevel03();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = Object.FindAnyObjectByType<PlayerMotor>();
            HealthComponent playerHp = player ? player.GetComponent<HealthComponent>() : null;

            Assert.IsNotNull(mission);
            Assert.IsNotNull(seq);
            Assert.IsNotNull(playerHp);
            Assert.AreEqual(6, mission.TotalTargets);

            // Wait for Observe -> Wave 1
            float wait = 0f;
            while (seq.PhaseIndex < 1 && wait < 14f)
            {
                wait += Time.deltaTime;
                yield return null;
            }
            Assert.AreEqual(1, seq.PhaseIndex, "Should advance to Wave 1 (Phase 1) after Observe.");
            Assert.AreEqual(MissionPhaseKind.DefeatTargets, seq.CurrentPhase.kind);
            Assert.AreEqual(3, seq.CurrentPhase.targets.Length);

            // Defeat Wave 1 drones
            foreach (MonoBehaviour mb in seq.CurrentPhase.targets)
            {
                if (playerHp.CurrentHealth < 60f) playerHp.ResetHealth();
                AirTarget air = mb as AirTarget;
                Assert.IsNotNull(air, "Wave 1 target must be an AirTarget.");
                air.TakeDamage(new DamageInfo
                {
                    Amount = air.MaxHealth * 2f,
                    Type = DamageType.Bullet,
                    HitPoint = air.transform.position,
                    HitNormal = Vector3.up,
                    Direction = Vector3.forward,
                    Victim = air.gameObject
                });
            }

            yield return null;
            yield return null;

            Assert.AreEqual(2, seq.PhaseIndex, "Defeating Wave 1 must advance sequence to Wave 2 (Phase 2).");
            Assert.AreEqual(MissionPhaseKind.DefeatTargets, seq.CurrentPhase.kind);
            Assert.AreEqual(3, seq.CurrentPhase.targets.Length);
            Assert.AreEqual(3, mission.DefeatedTargets);
            Assert.AreEqual(MissionState.InProgress, mission.State);

            // Defeat Wave 2 drones
            foreach (MonoBehaviour mb in seq.CurrentPhase.targets)
            {
                if (playerHp.CurrentHealth < 60f) playerHp.ResetHealth();
                AirTarget air = mb as AirTarget;
                Assert.IsNotNull(air, "Wave 2 target must be an AirTarget.");
                air.TakeDamage(new DamageInfo
                {
                    Amount = air.MaxHealth * 2f,
                    Type = DamageType.Bullet,
                    HitPoint = air.transform.position,
                    HitNormal = Vector3.up,
                    Direction = Vector3.forward,
                    Victim = air.gameObject
                });
            }

            yield return null;
            yield return null;

            Assert.AreEqual(6, mission.DefeatedTargets, "All 6 drones must be defeated.");
            Assert.AreEqual(MissionState.Completed, mission.State, "Defeating both waves must complete the mission.");
        }
    }
}
