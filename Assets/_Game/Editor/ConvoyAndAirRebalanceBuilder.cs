using System;
using System.Collections.Generic;
using System.IO;
using FpsGame.Gameplay;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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

            AssetDatabase.SaveAssets();

            Debug.Log("Convoy & Air Rebalance complete.");
        }

        private static void ApplyLevel01_MineAmbush()
        {
            string scenePath = "Assets/_Game/Scenes/Level01_MineAmbush.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"Scene not found: {scenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (scene.buildIndex == -1)
            {
                Debug.LogWarning($"Failed to open scene: {scenePath}");
                return;
            }

            var vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include);
            if (vehicles.Length == 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return;
            }

            // Sort by startProgressOffset (or name fallback)
            Array.Sort(vehicles, (a, b) =>
            {
                float aVal = new SerializedObject(a).FindProperty("startProgressOffset")?.floatValue ?? 0f;
                float bVal = new SerializedObject(b).FindProperty("startProgressOffset")?.floatValue ?? 0f;
                if (Mathf.Abs(aVal - bVal) > 0.001f)
                    return aVal.CompareTo(bVal);
                return string.Compare(a.name, b.name, StringComparison.Ordinal);
            });

            // Assign clean non-overlapping offsets
            float offset = 0.02f;
            foreach (var vehicle in vehicles)
            {
                var so = new SerializedObject(vehicle);
                var startProgressOffsetProp = so.FindProperty("startProgressOffset");
                if (startProgressOffsetProp != null)
                    startProgressOffsetProp.floatValue = Mathf.Min(offset, 0.84f);

                var moveSpeedProp = so.FindProperty("moveSpeed");
                if (moveSpeedProp != null)
                    moveSpeedProp.floatValue = 4.6f;

                var minFollowingDistanceProp = so.FindProperty("minFollowingDistance");
                if (minFollowingDistanceProp != null)
                    minFollowingDistanceProp.floatValue = 13.0f;

                var brakeDistanceProp = so.FindProperty("brakeDistance");
                if (brakeDistanceProp != null)
                    brakeDistanceProp.floatValue = 20.0f;

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(vehicle);
                offset += 0.13f;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyLevel02_RpgConvoy()
        {
            string scenePath = "Assets/_Game/Scenes/Level02_RpgConvoy.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"Scene not found: {scenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (scene.buildIndex == -1)
            {
                Debug.LogWarning($"Failed to open scene: {scenePath}");
                return;
            }

            var vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include);
            ApplyCommonConvoySettings(vehicles);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyLevel03_DroneDefense()
        {
            string scenePath = "Assets/_Game/Scenes/Level03_DroneDefense.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"Scene not found: {scenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (scene.buildIndex == -1)
            {
                Debug.LogWarning($"Failed to open scene: {scenePath}");
                return;
            }

            // Find all AirTarget drones
            var drones = FindObjectsByType<AirTarget>(FindObjectsInactive.Include);
            foreach (var drone in drones)
            {
                var so = new SerializedObject(drone);
                var maxHealthProp = so.FindProperty("maxHealth");
                if (maxHealthProp != null)
                    maxHealthProp.floatValue = 68f;

                var chaseSpeedProp = so.FindProperty("chaseSpeed");
                if (chaseSpeedProp != null)
                    chaseSpeedProp.floatValue = 8.4f;

                var chasePreferredDistanceProp = so.FindProperty("chasePreferredDistance");
                if (chasePreferredDistanceProp != null)
                    chasePreferredDistanceProp.floatValue = 19.5f;

                var chaseHeightOffsetProp = so.FindProperty("chaseHeightOffset");
                if (chaseHeightOffsetProp != null)
                    chaseHeightOffsetProp.floatValue = 6.2f;

                var chaseWeaveAmplitudeProp = so.FindProperty("chaseWeaveAmplitude");
                if (chaseWeaveAmplitudeProp != null)
                    chaseWeaveAmplitudeProp.floatValue = 5.2f;

                var chaseWeaveFrequencyProp = so.FindProperty("chaseWeaveFrequency");
                if (chaseWeaveFrequencyProp != null)
                    chaseWeaveFrequencyProp.floatValue = 0.75f;

                var chaseRocketIntervalProp = so.FindProperty("chaseRocketInterval");
                if (chaseRocketIntervalProp != null)
                    chaseRocketIntervalProp.floatValue = 8.0f;

                var minFireIntervalProp = so.FindProperty("minFireInterval");
                if (minFireIntervalProp != null)
                    minFireIntervalProp.floatValue = 7.0f;

                var maxFireIntervalProp = so.FindProperty("maxFireInterval");
                if (maxFireIntervalProp != null)
                    maxFireIntervalProp.floatValue = 11.5f;

                var chaseRocketSpeedProp = so.FindProperty("chaseRocketSpeed");
                if (chaseRocketSpeedProp != null)
                    chaseRocketSpeedProp.floatValue = 14.5f;

                var chaseRocketDamageProp = so.FindProperty("chaseRocketDamage");
                if (chaseRocketDamageProp != null)
                    chaseRocketDamageProp.floatValue = 9f;

                var chaseRocketRadiusProp = so.FindProperty("chaseRocketRadius");
                if (chaseRocketRadiusProp != null)
                    chaseRocketRadiusProp.floatValue = 3.2f;

                var requireLineOfSightToFireProp = so.FindProperty("requireLineOfSightToFire");
                if (requireLineOfSightToFireProp != null)
                    requireLineOfSightToFireProp.boolValue = true;

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(drone);
            }

            // Update Player HealthComponent in Level 3 using PlayerMotor
            var motor = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(FindObjectsInactive.Include);
            if (motor != null)
            {
                var healthComponent = motor.GetComponent<HealthComponent>();
                if (healthComponent != null)
                {
                    var so = new SerializedObject(healthComponent);
                    var maxHealthProp = so.FindProperty("maxHealth");
                    if (maxHealthProp != null)
                        maxHealthProp.floatValue = 140f;

                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(healthComponent);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyLevel04_HelicopterDown()
        {
            string scenePath = "Assets/_Game/Scenes/Level04_HelicopterDown.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"Scene not found: {scenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (scene.buildIndex == -1)
            {
                Debug.LogWarning($"Failed to open scene: {scenePath}");
                return;
            }

            var helicopters = FindObjectsByType<AirTarget>(FindObjectsInactive.Include);
            foreach (var heli in helicopters)
            {
                var so = new SerializedObject(heli);
                var maxHealthProp = so.FindProperty("maxHealth");
                if (maxHealthProp != null)
                    maxHealthProp.floatValue = 460f;

                var bulletMultiplierProp = so.FindProperty("bulletMultiplier");
                if (bulletMultiplierProp != null)
                    bulletMultiplierProp.floatValue = 0.55f;

                var rocketMultiplierProp = so.FindProperty("rocketMultiplier");
                if (rocketMultiplierProp != null)
                    rocketMultiplierProp.floatValue = 1.95f;

                var explosionMultiplierProp = so.FindProperty("explosionMultiplier");
                if (explosionMultiplierProp != null)
                    explosionMultiplierProp.floatValue = 1.5f;

                var speedProp = so.FindProperty("speed");
                if (speedProp != null)
                    speedProp.floatValue = 18.5f;

                var evasionAmplitudeProp = so.FindProperty("evasionAmplitude");
                if (evasionAmplitudeProp != null)
                    evasionAmplitudeProp.floatValue = 4.0f;

                var evasionFrequencyProp = so.FindProperty("evasionFrequency");
                if (evasionFrequencyProp != null)
                    evasionFrequencyProp.floatValue = 0.72f;

                var generousHitRadiusProp = so.FindProperty("generousHitRadius");
                if (generousHitRadiusProp != null)
                    generousHitRadiusProp.floatValue = 1.6f;

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(heli);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyLevel05_BixiAntiAir()
        {
            string scenePath = "Assets/_Game/Scenes/Level05_BixiAntiAir.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"Scene not found: {scenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (scene.buildIndex == -1)
            {
                Debug.LogWarning($"Failed to open scene: {scenePath}");
                return;
            }

            var jets = FindObjectsByType<AirTarget>(FindObjectsInactive.Include);
            for (int i = 0; i < jets.Length; i++)
            {
                var jet = jets[i];
                var so = new SerializedObject(jet);
                var maxHealthProp = so.FindProperty("maxHealth");
                if (maxHealthProp != null)
                    maxHealthProp.floatValue = 185f;

                var bulletMultiplierProp = so.FindProperty("bulletMultiplier");
                if (bulletMultiplierProp != null)
                    bulletMultiplierProp.floatValue = 0.85f;

                var speedProp = so.FindProperty("speed");
                if (speedProp != null)
                    speedProp.floatValue = 36f + i * 2.2f;

                var startNormalizedTProp = so.FindProperty("startNormalizedT");
                if (startNormalizedTProp != null)
                    startNormalizedTProp.floatValue = i / (float)jets.Length;

                var evasionAmplitudeProp = so.FindProperty("evasionAmplitude");
                if (evasionAmplitudeProp != null)
                    evasionAmplitudeProp.floatValue = 2.8f;

                var evasionFrequencyProp = so.FindProperty("evasionFrequency");
                if (evasionFrequencyProp != null)
                    evasionFrequencyProp.floatValue = 0.82f;

                var generousHitRadiusProp = so.FindProperty("generousHitRadius");
                if (generousHitRadiusProp != null)
                    generousHitRadiusProp.floatValue = 1.75f;

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(jet);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyLevel06_ConvoyInfantry()
        {
            string scenePath = "Assets/_Game/Scenes/Level06_ConvoyInfantry.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"Scene not found: {scenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (scene.buildIndex == -1)
            {
                Debug.LogWarning($"Failed to open scene: {scenePath}");
                return;
            }

            var vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include);
            ApplyCommonConvoySettings(vehicles);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyLevel07_CombinedArms()
        {
            string scenePath = "Assets/_Game/Scenes/Level07_CombinedArms.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"Scene not found: {scenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (scene.buildIndex == -1)
            {
                Debug.LogWarning($"Failed to open scene: {scenePath}");
                return;
            }

            var vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include);
            ApplyCommonConvoySettings(vehicles);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyCommonConvoySettings(ConvoyVehicle[] vehicles)
        {
            if (vehicles.Length == 0)
                return;

            // Sort by startProgressOffset to ensure clean spacing
            Array.Sort(vehicles, (a, b) =>
            {
                float aVal = new SerializedObject(a).FindProperty("startProgressOffset")?.floatValue ?? 0f;
                float bVal = new SerializedObject(b).FindProperty("startProgressOffset")?.floatValue ?? 0f;
                return aVal.CompareTo(bVal);
            });

            float offset = 0.02f;
            foreach (var vehicle in vehicles)
            {
                var so = new SerializedObject(vehicle);
                var startProgressOffsetProp = so.FindProperty("startProgressOffset");
                if (startProgressOffsetProp != null)
                    startProgressOffsetProp.floatValue = Mathf.Min(offset, 0.84f);

                var minFollowingDistanceProp = so.FindProperty("minFollowingDistance");
                if (minFollowingDistanceProp != null)
                    minFollowingDistanceProp.floatValue = 12.5f;

                var brakeDistanceProp = so.FindProperty("brakeDistance");
                if (brakeDistanceProp != null)
                    brakeDistanceProp.floatValue = 19.5f;

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(vehicle);
                offset += 0.13f;
            }
        }

        private static T[] FindObjectsByType<T>(FindObjectsInactive inactive) where T : UnityEngine.Object
        {
            return UnityEngine.Object.FindObjectsByType<T>(inactive);
        }
    }
}
