using System.IO;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Editor utility for applying tactical pacing and stealth settings across levels.
    /// </summary>
    public static class TacticalPacingSetupBuilder
    {
        [MenuItem("MobileTacticalFPS/Apply Tactical Pacing & Stealth", false, 100)]
        public static void ApplyAll()
        {
            ApplyToCombatLevels();
            ApplyToLevel08();
            Debug.Log("Tactical Pacing & Stealth configuration applied successfully!");
        }

        // ─────────────────────────────────────────────────────────────
        //  Combat Levels
        // ─────────────────────────────────────────────────────────────

        private static void ApplyToCombatLevels()
        {
            ApplyToScene("Assets/_Game/Scenes/Level06_ConvoyInfantry.unity");
            ApplyToScene("Assets/_Game/Scenes/Level07_CombinedArms.unity");
            ApplyToScene("Assets/_Game/Scenes/test-scene.unity");
        }

        private static void ApplyToScene(string scenePath)
        {
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"TacticalPacingSetupBuilder: scene not found, skipping — {scenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // ── EnemyAssaultDirector ──────────────────────────────────
            EnemyAssaultDirector director = FindOrCreateEnemyAssaultDirector();
            ApplyDirectorCombatSettings(director);

            // ── EnemySoldierAI instances ──────────────────────────────
            EnemySoldierAI[] soldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include);
            foreach (EnemySoldierAI soldier in soldiers)
                ApplySoldierCombatSettings(soldier);

            // ── Player HealthComponent ────────────────────────────────
            PlayerMotor motor = Object.FindAnyObjectByType<PlayerMotor>(FindObjectsInactive.Include);
            if (motor != null)
            {
                HealthComponent health = motor.GetComponent<HealthComponent>();
                if (health != null)
                    EnsureMinHealth(health, 135f);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ─────────────────────────────────────────────────────────────
        //  Level 08
        // ─────────────────────────────────────────────────────────────

        private static void ApplyToLevel08()
        {
            const string scenePath = "Assets/_Game/Scenes/Level08_HangarRaid.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"TacticalPacingSetupBuilder: Level08 scene not found — {scenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // ── EnemyAssaultDirector ──────────────────────────────────
            EnemyAssaultDirector director = FindOrCreateEnemyAssaultDirector();
            ApplyDirectorStealthSettings(director);

            // ── EnemySoldierAI instances ──────────────────────────────
            EnemySoldierAI[] soldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include);
            foreach (EnemySoldierAI soldier in soldiers)
                ApplySoldierStealthSettings(soldier);

            // ── Player HealthComponent ────────────────────────────────
            PlayerMotor motor = Object.FindAnyObjectByType<PlayerMotor>(FindObjectsInactive.Include);
            if (motor != null)
            {
                HealthComponent health = motor.GetComponent<HealthComponent>();
                if (health != null)
                    EnsureMinHealth(health, 140f);
            }

            // ── HangarCaptureZone ─────────────────────────────────────
            FindOrCreateHangarCaptureZone();

            // ── LevelConfig ───────────────────────────────────────────
            UpdateLevel08Config();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ─────────────────────────────────────────────────────────────
        //  SerializedObject helpers — EnemyAssaultDirector
        // ─────────────────────────────────────────────────────────────

        private static void ApplyDirectorCombatSettings(EnemyAssaultDirector director)
        {
            SerializedObject so = new SerializedObject(director);

            SetInt(so, "maxSimultaneousAttackers", 4);
            SetBool(so, "stealthEncounterMode", false);
            SetFloat(so, "activeEngagementRadius", 75f);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(director);
        }

        private static void ApplyDirectorStealthSettings(EnemyAssaultDirector director)
        {
            SerializedObject so = new SerializedObject(director);

            SetInt(so, "maxSimultaneousAttackers", 3);
            SetBool(so, "stealthEncounterMode", true);
            SetFloat(so, "activeEngagementRadius", 60f);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(director);
        }

        // ─────────────────────────────────────────────────────────────
        //  SerializedObject helpers — EnemySoldierAI
        // ─────────────────────────────────────────────────────────────

        private static void ApplySoldierCombatSettings(EnemySoldierAI soldier)
        {
            SerializedObject so = new SerializedObject(soldier);

            SetBool(so, "useCombatSlotBudget", true);
            SetBool(so, "stealthModeEnabled", false);
            SetFloat(so, "stealthFov", 92f);
            SetFloat(so, "stealthSightRange", 22f);
            SetFloat(so, "localAlarmRadius", 18f);
            SetFloat(so, "firstShotReactionDelay", 0.55f);
            SetInt(so, "shotsPerBurst", 3);
            SetFloat(so, "burstCooldown", 1.75f);
            SetFloat(so, "damagePerShot", 6f);
            SetFloat(so, "shotSpreadDegrees", 4.2f);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(soldier);
        }

        private static void ApplySoldierStealthSettings(EnemySoldierAI soldier)
        {
            SerializedObject so = new SerializedObject(soldier);

            SetBool(so, "useCombatSlotBudget", true);
            SetBool(so, "stealthModeEnabled", true);
            SetFloat(so, "stealthFov", 90f);
            SetFloat(so, "stealthSightRange", 22f);
            SetFloat(so, "localAlarmRadius", 18f);
            SetFloat(so, "firstShotReactionDelay", 0.55f);
            SetInt(so, "shotsPerBurst", 3);
            SetFloat(so, "burstCooldown", 1.75f);
            SetFloat(so, "damagePerShot", 6.5f);
            SetFloat(so, "shotSpreadDegrees", 4.2f);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(soldier);
        }

        // ─────────────────────────────────────────────────────────────
        //  SerializedObject helpers — HealthComponent
        // ─────────────────────────────────────────────────────────────

        private static void EnsureMinHealth(HealthComponent health, float minimum)
        {
            SerializedObject so = new SerializedObject(health);
            SerializedProperty prop = so.FindProperty("maxHealth");
            if (prop == null)
            {
                Debug.LogWarning("TacticalPacingSetupBuilder: 'maxHealth' property not found on HealthComponent.");
                return;
            }

            if (prop.floatValue < minimum)
            {
                prop.floatValue = minimum;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(health);
            }
        }

        // ─────────────────────────────────────────────────────────────
        //  Scene object helpers
        // ─────────────────────────────────────────────────────────────

        private static EnemyAssaultDirector FindOrCreateEnemyAssaultDirector()
        {
            EnemyAssaultDirector director = Object.FindAnyObjectByType<EnemyAssaultDirector>(FindObjectsInactive.Include);
            if (director == null)
            {
                GameObject go = new GameObject("EnemyAssaultDirector");
                director = go.AddComponent<EnemyAssaultDirector>();
            }
            return director;
        }

        private static void FindOrCreateHangarCaptureZone()
        {
            HangarCaptureZone captureZone = Object.FindAnyObjectByType<HangarCaptureZone>(FindObjectsInactive.Include);
            if (captureZone != null)
                return;

            // Search all Transform objects for Warehouse01 or Hangar by name.
            Transform hangarTransform = null;
            Transform[] allTransforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            foreach (Transform t in allTransforms)
            {
                string lower = t.name.ToLowerInvariant();
                if (lower.Contains("warehouse01") || lower.Contains("hangar"))
                {
                    hangarTransform = t;
                    break;
                }
            }

            Vector3 spawnPosition;
            if (hangarTransform != null)
            {
                spawnPosition = hangarTransform.position;
                spawnPosition.y = 0f;
            }
            else
            {
                spawnPosition = new Vector3(0f, 0f, 26f);
            }

            GameObject captureGO = new GameObject("HangarCaptureZone");
            captureGO.transform.position = spawnPosition;
            captureGO.AddComponent<HangarCaptureZone>();
        }

        private static void UpdateLevel08Config()
        {
            const string configPath = "Assets/_Game/Data/LevelConfig_08_HangarRaid.asset";
            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(configPath);
            if (config == null)
            {
                Debug.LogWarning($"TacticalPacingSetupBuilder: LevelConfig not found at {configPath}");
                return;
            }

            SerializedObject so = new SerializedObject(config);

            SerializedProperty targetCount = so.FindProperty("targetCountOverride");
            if (targetCount != null)
                targetCount.intValue = 0;
            else
                Debug.LogWarning("TacticalPacingSetupBuilder: 'targetCountOverride' not found on LevelConfig.");

            SerializedProperty summary = so.FindProperty("objectiveSummary");
            if (summary != null)
                summary.stringValue = "Gizlice sız, nöbetçileri temizle ve hangarı ele geçir.";
            else
                Debug.LogWarning("TacticalPacingSetupBuilder: 'objectiveSummary' not found on LevelConfig.");

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        // ─────────────────────────────────────────────────────────────
        //  SerializedProperty write helpers
        // ─────────────────────────────────────────────────────────────

        private static void SetInt(SerializedObject so, string fieldName, int value)
        {
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
                prop.intValue = value;
            else
                Debug.LogWarning($"TacticalPacingSetupBuilder: int property '{fieldName}' not found on {so.targetObject.GetType().Name}.");
        }

        private static void SetFloat(SerializedObject so, string fieldName, float value)
        {
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
                prop.floatValue = value;
            else
                Debug.LogWarning($"TacticalPacingSetupBuilder: float property '{fieldName}' not found on {so.targetObject.GetType().Name}.");
        }

        private static void SetBool(SerializedObject so, string fieldName, bool value)
        {
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
                prop.boolValue = value;
            else
                Debug.LogWarning($"TacticalPacingSetupBuilder: bool property '{fieldName}' not found on {so.targetObject.GetType().Name}.");
        }
    }
}
