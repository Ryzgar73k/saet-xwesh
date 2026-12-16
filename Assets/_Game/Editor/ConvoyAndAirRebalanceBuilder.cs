using System;
using System.Collections.Generic;
using MobileTacticalFPS.Combat;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Editor tool to apply convoy spacing and air target rebalancing across all levels.
    /// Configures ConvoyVehicle anti-stacking physics and AirTarget tactical pacing.
    /// </summary>
    public static class ConvoyAndAirRebalanceBuilder
    {
        [MenuItem("MobileTacticalFPS/Apply Convoy & Air Rebalance")]
        public static void ApplyAll()
        {
            Debug.Log("Applying Convoy & Air Rebalance...");

            // Level 1: MineAmbush
            ApplyLevel01_MineAmbush();

            // Level 2: RPG Convoy
            ApplyLevel02_RpgConvoy();

            // Level 6: Convoy Infantry
            ApplyLevel06_ConvoyInfantry();

            // Level 7: Combined Arms
            ApplyLevel07_CombinedArms();

            // Level 3: Drone Defense
            ApplyLevel03_DroneDefense();

            // Level 4: Helicopter Down
            ApplyLevel04_HelicopterDown();

            // Level 5: Bixi Anti-Air
            ApplyLevel05_BixiAntiAir();

            Debug.Log("Convoy & Air Rebalance complete.");
        }

        private static void ApplyLevel01_MineAmbush()
        {
            var vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include);
            if (vehicles.Length == 0)
                return;

            // Sort by startProgressOffset (or name fallback)
            Array.Sort(vehicles, (a, b) =>
            {
                float aVal = a.startProgressOffset;
                float bVal = b.startProgressOffset;
                if (Mathf.Abs(aVal - bVal) > 0.001f)
                    return aVal.CompareTo(bVal);
                return string.Compare(a.name, b.name, StringComparison.Ordinal);
            });

            // Assign clean non-overlapping offsets
            float offset = 0.02f;
            foreach (var vehicle in vehicles)
            {
                var so = new SerializedObject(vehicle);
                so.FindProperty("startProgressOffset").floatValue = Mathf.Min(offset, 0.84f);
                so.FindProperty("moveSpeed").floatValue = 4.6f;
                so.FindProperty("minFollowingDistance").floatValue = 13.0f;
                so.FindProperty("brakeDistance").floatValue = 20.0f;
                so.ApplyModifiedProperties();
                offset += 0.13f;
            }

            MarkSceneDirty();
        }

        private static void ApplyLevel02_RpgConvoy()
        {
            var vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include);
            ApplyCommonConvoySettings(vehicles, 12.5f, 19.5f);
            MarkSceneDirty();
        }

        private static void ApplyLevel06_ConvoyInfantry()
        {
            var vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include);
            ApplyCommonConvoySettings(vehicles, 12.5f, 19.5f);
            MarkSceneDirty();
        }

        private static void ApplyLevel07_CombinedArms()
        {
            var vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include);
            ApplyCommonConvoySettings(vehicles, 12.5f, 19.5f);
            MarkSceneDirty();
        }

        private static void ApplyCommonConvoySettings(ConvoyVehicle[] vehicles, float minFollow, float brake)
        {
            if (vehicles.Length == 0)
                return;

            // Sort by startProgressOffset to ensure clean spacing
            Array.Sort(vehicles, (a, b) => a.startProgressOffset.CompareTo(b.startProgressOffset));

            float offset = 0.02f;
            foreach (var vehicle in vehicles)
            {
                var so = new SerializedObject(vehicle);
                so.FindProperty("startProgressOffset").floatValue = Mathf.Min(offset, 0.84f);
                so.FindProperty("minFollowingDistance").floatValue = minFollow;
                so.FindProperty("brakeDistance").floatValue = brake;
                so.ApplyModifiedProperties();
                offset += 0.13f;
            }
        }

        private static void ApplyLevel03_DroneDefense()
        {
            // Find all AirTarget drones
            var drones = FindObjectsByType<AirTarget>(FindObjectsInactive.Include);
            foreach (var drone in drones)
            {
                var so = new SerializedObject(drone);
                so.FindProperty("maxHealth").floatValue = 68f;
                so.FindProperty("chaseSpeed").floatValue = 8.4f;
                so.FindProperty("chasePreferredDistance").floatValue = 19.5f;
                so.FindProperty("chaseHeightOffset").floatValue = 6.2f;
                so.FindProperty("chaseWeaveAmplitude").floatValue = 5.2f;
                so.FindProperty("chaseWeaveFrequency").floatValue = 0.75f;
                so.FindProperty("chaseRocketInterval").floatValue = 8.0f;
                so.FindProperty("minFireInterval").floatValue = 7.0f;
                so.FindProperty("maxFireInterval").floatValue = 11.5f;
                so.FindProperty("chaseRocketSpeed").floatValue = 14.5f;
                so.FindProperty("chaseRocketDamage").floatValue = 9f;
                so.FindProperty("chaseRocketRadius").floatValue = 3.2f;
                so.FindProperty("requireLineOfSightToFire").boolValue = true;
                so.ApplyModifiedProperties();
            }

            // Update Player HealthComponent in Level 3
            var playerHealths = FindObjectsByType<HealthComponent>(FindObjectsInactive.Include);
            foreach (var hc in playerHealths)
            {
                // Check if this is in Level 3 by checking scene or parent structure
                if (hc.transform.parent == null || !hc.transform.parent.name.Contains("Player"))
                    continue;

                var so = new SerializedObject(hc);
                so.FindProperty("maxHealth").floatValue = 140f;
                so.ApplyModifiedProperties();
            }

            MarkSceneDirty();
        }

        private static void ApplyLevel04_HelicopterDown()
        {
            var helicopters = FindObjectsByType<AirTarget>(FindObjectsInactive.Include);
            foreach (var heli in helicopters)
            {
                var so = new SerializedObject(heli);
                so.FindProperty("maxHealth").floatValue = 460f;
                so.FindProperty("bulletMultiplier").floatValue = 0.55f;
                so.FindProperty("rocketMultiplier").floatValue = 1.95f;
                so.FindProperty("explosionMultiplier").floatValue = 1.5f;
                so.FindProperty("speed").floatValue = 18.5f;
                so.FindProperty("evasionAmplitude").floatValue = 4.0f;
                so.FindProperty("evasionFrequency").floatValue = 0.72f;
                so.FindProperty("generousHitRadius").floatValue = 1.6f;
                so.ApplyModifiedProperties();
            }

            MarkSceneDirty();
        }

        private static void ApplyLevel05_BixiAntiAir()
        {
            var jets = FindObjectsByType<AirTarget>(FindObjectsInactive.Include);
            for (int i = 0; i < jets.Length; i++)
            {
                var jet = jets[i];
                var so = new SerializedObject(jet);
                so.FindProperty("maxHealth").floatValue = 185f;
                so.FindProperty("bulletMultiplier").floatValue = 0.85f;
                so.FindProperty("speed").floatValue = 36f + i * 2.2f;
                so.FindProperty("startNormalizedT").floatValue = i / (float)jets.Length;
                so.FindProperty("evasionAmplitude").floatValue = 2.8f;
                so.FindProperty("evasionFrequency").floatValue = 0.82f;
                so.FindProperty("generousHitRadius").floatValue = 1.75f;
                so.ApplyModifiedProperties();
            }

            MarkSceneDirty();
        }

        private static T[] FindObjectsByType<T>(FindObjectsInactive inactive) where T : UnityEngine.Object
        {
            return UnityEngine.Object.FindObjectsByType<T>(inactive);
        }

        private static void MarkSceneDirty()
        {
            SceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }
    }
}
