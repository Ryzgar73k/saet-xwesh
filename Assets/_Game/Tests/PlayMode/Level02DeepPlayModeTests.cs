using System;
using System.Collections;
using System.Collections.Generic;
using FpsGame.Gameplay;
using FpsGame.Weapons;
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
    public class Level02DeepPlayModeTests
    {
        private const string Level02Scene = "Level02_RpgConvoy";

        private static IEnumerator LoadLevel02()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            AsyncOperation op = SceneManager.LoadSceneAsync(Level02Scene, LoadSceneMode.Single);
            Assert.IsNotNull(op, $"Scene '{Level02Scene}' must be in Build Settings.");
            while (!op.isDone) yield return null;
            yield return null;
            yield return null;
        }

        private static IEnumerator WaitPastObserve(MissionSequenceController seq, float timeoutSeconds = 12f)
        {
            float elapsed = 0f;
            while (seq && seq.PhaseIndex == 0 && elapsed < timeoutSeconds)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private static void PlacePlayer(PlayerMotor player, Vector3 worldPos)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.transform.position = worldPos;
            Physics.SyncTransforms();
            if (cc) cc.enabled = true;
        }

        private static bool IsTankVehicle(ConvoyVehicle v)
        {
            if (!v) return false;
            return v.name.IndexOf("Tank", StringComparison.OrdinalIgnoreCase) >= 0
                || (!string.IsNullOrEmpty(v.TargetDisplayName) && v.TargetDisplayName.IndexOf("Tank", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static void SeparateConvoyVehicles(out List<ConvoyVehicle> hummers, out ConvoyVehicle tank)
        {
            hummers = new List<ConvoyVehicle>();
            tank = null;
            ConvoyVehicle[] all = UnityEngine.Object.FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude);
            foreach (ConvoyVehicle v in all)
            {
                if (!v) continue;
                if (IsTankVehicle(v) && !tank) tank = v;
                else hummers.Add(v);
            }
            if (!tank && hummers.Count > 1)
            {
                hummers.Sort((a, b) => a.MaxHealth.CompareTo(b.MaxHealth));
                tank = hummers[hummers.Count - 1];
                hummers.RemoveAt(hummers.Count - 1);
            }
        }

        private static float ResolveRpgDamage(PlayerMotor player)
        {
            WeaponSwitcher switcher = player ? player.GetComponent<WeaponSwitcher>() : null;
            if (switcher && switcher.Weapons != null)
            {
                foreach (WeaponItem item in switcher.Weapons)
                {
                    if (item && item.Data && item.Data.archetype == WeaponArchetype.RocketLauncher)
                        return item.Data.explosionDamage;
                }
            }
            return 120f;
        }

        private static void DetonateRocketAt(Vector3 hitPoint, float damage, float radius, Transform ownerRoot)
        {
            GameObject go = new GameObject("TestRocketProjectile");
            go.transform.position = hitPoint;
            RocketProjectile rocket = go.AddComponent<RocketProjectile>();
            rocket.Launch(
                direction: Vector3.down,
                speed: 54f,
                gravityDrop: 0f,
                explosionRadius: radius,
                explosionDamage: damage,
                explosionForce: 12f,
                explosionUpward: 11f,
                ownerRoot: ownerRoot,
                hitMask: ~0,
                explosionVfxPrefab: null,
                explosionClip: null);
            rocket.Detonate(hitPoint, Vector3.up);
        }

        private static bool HasActiveBlastCrater()
        {
            Transform[] transforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            foreach (Transform t in transforms)
            {
                if (t && t.gameObject.activeInHierarchy && t.name.StartsWith("BlastScorch_", StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        [UnityTest]
        public IEnumerator Level02_OpeningObserveAndRadio_LocksBrieflyThenAdvancesToEngage()
        {
            yield return LoadLevel02();

            MissionSequenceController seq = UnityEngine.Object.FindAnyObjectByType<MissionSequenceController>();
            MissionPresentationController pres = UnityEngine.Object.FindAnyObjectByType<MissionPresentationController>();
            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();

            Assert.IsNotNull(seq, "Level 02 must have MissionSequenceController.");
            Assert.IsNotNull(pres, "Level 02 must have MissionPresentationController.");
            Assert.IsNotNull(player, "Level 02 must have PlayerMotor.");

            Assert.AreEqual(0, seq.PhaseIndex, "Level 02 must start on Phase 0.");
            Assert.AreEqual(MissionPhaseKind.Observe, seq.CurrentPhase.kind, "Phase 0 must be Observe.");
            Assert.IsTrue(seq.IsObserveOrBriefingActive, "Observe/briefing state must be active at start.");
            Assert.IsTrue(pres.IsCameraFocusActive || pres.IsBriefingHeld,
                "Phase 0 must hold camera focus or radio briefing lock.");
            Assert.IsTrue(player.IsMovementLocked, "Player movement must be locked during opening briefing/focus.");

            yield return WaitPastObserve(seq, 12f);

            Assert.AreEqual(1, seq.PhaseIndex, "Phase 0 Observe must auto-advance to Phase 1.");
            Assert.AreEqual(MissionPhaseKind.DefeatTargets, seq.CurrentPhase.kind, "Phase 1 must be DefeatTargets.");
            Assert.IsFalse(seq.IsObserveOrBriefingActive, "Observe flag must clear after Phase 0.");
            Assert.IsFalse(pres.IsCameraFocusActive, "Camera focus must release after Phase 0.");
            Assert.IsFalse(pres.IsBriefingHeld, "Briefing lock must release after Phase 0.");
            Assert.IsFalse(player.IsMovementLocked, "Player movement must unlock after Phase 0.");
            Assert.GreaterOrEqual(pres.TaggedReconCount, 1,
                "Opening Observe should tag at least one convoy or tower recon target.");
        }

        [UnityTest]
        public IEnumerator Level02_FirstHit_TriggersConvoyPanicSpeedAndReturnFire()
        {
            yield return LoadLevel02();

            MissionSequenceController seq = UnityEngine.Object.FindAnyObjectByType<MissionSequenceController>();
            ConvoyAmbushDirector director = UnityEngine.Object.FindAnyObjectByType<ConvoyAmbushDirector>();
            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();

            Assert.IsNotNull(seq);
            Assert.IsNotNull(director, "Level 02 must have ConvoyAmbushDirector on MissionManager.");
            Assert.IsNotNull(player);

            yield return WaitPastObserve(seq, 12f);
            Assert.GreaterOrEqual(seq.PhaseIndex, 1, "Must advance past Observe before ambush test.");

            SeparateConvoyVehicles(out List<ConvoyVehicle> hummers, out ConvoyVehicle tank);
            Assert.GreaterOrEqual(hummers.Count, 1, "Level 02 must have at least one Hummer.");

            ConvoyVehicle hitTarget = hummers[0];
            ConvoyVehicle survivor = hummers.Count > 1 ? hummers[1] : tank;
            Assert.IsNotNull(survivor, "Level 02 must have a surviving vehicle to enter panic escape.");

            // Place player at clear ridge front vantage (in front of parapets at z=2.6).
            PlacePlayer(player, new Vector3(0f, 4.02f, 2.8f));
            yield return null;

            hitTarget.TakeDamage(new DamageInfo
            {
                Amount = 40f,
                Type = DamageType.Rocket,
                Source = player.gameObject,
                Victim = hitTarget.gameObject,
                HitPoint = hitTarget.transform.position + Vector3.up * 1.2f,
                HitNormal = Vector3.back,
                Direction = (hitTarget.transform.position - player.transform.position).normalized
            });

            Assert.IsTrue(director.IsConvoyAlerted, "First hit must alert ConvoyAmbushDirector.");
            Assert.IsTrue(survivor.IsInPanicEscape, "Surviving vehicle must enter panic escape on first hit.");
            Assert.Greater(survivor.AlarmSpeedMultiplier, 1.2f,
                "Surviving vehicle AlarmSpeedMultiplier must exceed 1.2x during panic escape.");

            float wait = 0f;
            while (director.ReturnFireShotsFired == 0 && wait < 6f)
            {
                wait += Time.deltaTime;
                yield return null;
            }

            Assert.Greater(director.ReturnFireShotsFired, 0,
                "Alerted convoy must fire return shots when player is exposed on the ridge.");
        }

        [UnityTest]
        public IEnumerator Level02_WatchtowerSentry_DeathDisablesSearchlight()
        {
            yield return LoadLevel02();

            MissionManager mission = UnityEngine.Object.FindAnyObjectByType<MissionManager>();
            WatchtowerSentry sentry = UnityEngine.Object.FindAnyObjectByType<WatchtowerSentry>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(sentry, "Level 02 must have a WatchtowerSentry on Valley_Watchtower.");
            Assert.IsNotNull(sentry.Searchlight, "WatchtowerSentry must reference a TowerSearchlight.");
            Assert.IsFalse(sentry.Searchlight.IsDisabled, "Searchlight must start enabled.");

            int initialTargets = mission.TotalTargets;
            Assert.AreEqual(3, initialTargets, "Level 02 must have 3 IMissionTarget vehicles (sentry excluded).");

            IDamageable damageable = sentry;
            damageable.TakeDamage(new DamageInfo
            {
                Amount = sentry.MaxHealth + 25f,
                Type = DamageType.Bullet,
                Victim = sentry.gameObject,
                HitPoint = sentry.transform.position + Vector3.up * 1.0f,
                HitNormal = Vector3.back,
                Direction = Vector3.forward
            });
            yield return null;

            Assert.IsTrue(sentry.IsDead, "WatchtowerSentry must die from lethal damage.");
            Assert.IsTrue(sentry.Searchlight.IsDisabled, "Searchlight must disable when sentry is killed.");

            mission.RefreshTargets();
            Assert.AreEqual(initialTargets, mission.TotalTargets,
                "WatchtowerSentry must never change IMissionTarget count.");
        }

        [UnityTest]
        public IEnumerator Level02_TankRequiresTwoRockets_AndMissionCompletesWithCrater()
        {
            yield return LoadLevel02();

            MissionManager mission = UnityEngine.Object.FindAnyObjectByType<MissionManager>();
            MissionSequenceController seq = UnityEngine.Object.FindAnyObjectByType<MissionSequenceController>();
            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(seq);
            Assert.IsNotNull(player);

            yield return WaitPastObserve(seq, 12f);
            Assert.GreaterOrEqual(seq.PhaseIndex, 1, "Must advance past Observe before combat test.");

            SeparateConvoyVehicles(out List<ConvoyVehicle> hummers, out ConvoyVehicle tank);
            Assert.GreaterOrEqual(hummers.Count, 1, "Expected Hummer vehicles in Level 02.");
            Assert.IsNotNull(tank, "Expected Tank vehicle in Level 02.");

            float rpgDamage = ResolveRpgDamage(player);
            Assert.GreaterOrEqual(rpgDamage, 100f, "RPG-7 explosionDamage must be at least 100.");
            Assert.Greater(tank.MaxHealth, rpgDamage, "Tank MaxHealth must survive a single RPG-7 rocket.");

            // Destroy Hummers first with real RocketProjectile detonations (tight radius avoids grazing Tank).
            foreach (ConvoyVehicle hummer in hummers)
            {
                DetonateRocketAt(hummer.transform.position + Vector3.up * 0.9f, rpgDamage, 4f, player.transform);
                Assert.IsTrue(hummer.IsDefeated, $"Hummer '{hummer.TargetDisplayName}' must be defeated by one RPG-7 rocket.");
            }
            yield return null;
            Assert.AreEqual(2, seq.PhaseIndex, "Defeating all Hummers must advance sequence to Phase 2 (Tank).");

            // 1st RPG-7 rocket on Tank: must survive and spawn a ground blast crater.
            float tankHpBefore = tank.CurrentHealth;
            DetonateRocketAt(tank.transform.position + Vector3.up * 1.0f, rpgDamage, 4.5f, player.transform);
            Assert.IsFalse(tank.IsDefeated, "Tank must survive the first RPG-7 hit.");
            Assert.Greater(tank.CurrentHealth, 0f, "Tank HP must remain positive after first hit.");
            Assert.Less(tank.CurrentHealth, tankHpBefore, "Tank HP must drop after first hit.");
            Assert.IsTrue(HasActiveBlastCrater(), "RPG-7 detonation must spawn a BlastScorch crater on the ground.");
            yield return null;

            // 2nd RPG-7 rocket on Tank: must destroy Tank and complete mission.
            DetonateRocketAt(tank.transform.position + Vector3.up * 1.0f, rpgDamage, 4.5f, player.transform);
            Assert.IsTrue(tank.IsDefeated, "Tank must be destroyed by the second RPG-7 hit.");

            float wait = 0f;
            while (mission.State == MissionState.InProgress && wait < 3f)
            {
                wait += Time.deltaTime;
                yield return null;
            }

            Assert.AreEqual(MissionState.Completed, mission.State, "Mission must complete once all vehicles are destroyed.");
            Assert.AreEqual(mission.TotalTargets, mission.DefeatedTargets, "All targets must be marked defeated.");
        }
    }
}
