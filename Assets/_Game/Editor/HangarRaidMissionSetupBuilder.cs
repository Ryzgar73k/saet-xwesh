using System.IO;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Applies fire desynchronization / tactical token / gradual aggro settings to
    /// Level06 and configures the three-phase tactical hangar raid in Level08.
    /// </summary>
    public static class HangarRaidMissionSetupBuilder
    {
        private const string Level06Scene = "Assets/_Game/Scenes/Level06_ConvoyInfantry.unity";
        private const string Level08Scene = "Assets/_Game/Scenes/Level08_HangarRaid.unity";
        private const string EnemyPrefabPath = "Assets/_Game/Prefabs/Enemies/EnemySoldier_LowPoly.prefab";
        private const string Level06ConfigPath = "Assets/_Game/Data/LevelConfig_06_ConvoyInfantry.asset";
        private const string Level08ConfigPath = "Assets/_Game/Data/LevelConfig_08_HangarRaid.asset";

        [MenuItem("MobileTacticalFPS/Apply Hangar Raid & AI Pacing", false, 101)]
        public static void ApplyAll()
        {
            ApplyLevel06();
            ApplyLevel08();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[HangarRaidMissionSetupBuilder] Level06 AI pacing and Level08 three-phase mission applied.");
        }

        private static void ApplyLevel06()
        {
            if (!File.Exists(Level06Scene))
            {
                Debug.LogWarning("[HangarRaidMissionSetupBuilder] Level06 scene not found.");
                return;
            }

            var scene = EditorSceneManager.OpenScene(Level06Scene, OpenSceneMode.Single);

            EnemyAssaultDirector director = Object.FindAnyObjectByType<EnemyAssaultDirector>(FindObjectsInactive.Include);
            if (director)
            {
                SerializedObject so = new SerializedObject(director);
                SetInt(so, "maxSimultaneousAttackers", 3);
                SetBool(so, "stealthEncounterMode", false);
                SetFloat(so, "activeEngagementRadius", 75f);
                SetFloat(so, "maxSlotHoldSeconds", 5.0f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(director);
            }

            foreach (EnemySoldierAI soldier in Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include))
            {
                SerializedObject so = new SerializedObject(soldier);
                SetBool(so, "useCombatSlotBudget", true);
                SetBool(so, "stealthModeEnabled", false);
                SetFloat(so, "gunshotHearingRadius", 20f);
                SetFloat(so, "localAlarmRadius", 14f);
                SetFloat(so, "firstShotReactionDelay", 0.55f);
                SetInt(so, "shotsPerBurst", 3);
                SetFloat(so, "burstCooldown", 1.75f);
                SetFloat(so, "reactionDelayRandomness", 0.55f);
                SetFloat(so, "burstCooldownRandomness", 0.95f);
                SetInt(so, "burstShotJitter", 1);
                SetFloat(so, "allyAlarmReactDelay", 1.2f);
                SetFloat(so, "coverMoveInterval", 2.6f);
                SetFloat(so, "coverMoveDuration", 2.2f);
                SetFloat(so, "flankMoveDistance", 5.5f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(soldier);
            }

            EnemyAssaultDirector[] directors = Object.FindObjectsByType<EnemyAssaultDirector>(FindObjectsInactive.Include);
            foreach (EnemyAssaultDirector d in directors)
            {
                SerializedObject so = new SerializedObject(d);
                SetInt(so, "maxSimultaneousAttackers", 3);
                SetBool(so, "stealthEncounterMode", false);
                SetFloat(so, "activeEngagementRadius", 75f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(d);
            }

            UpdateConfigSummary(Level06ConfigPath, "2 aracı ve 5 düşman askerini etkisiz hale getir.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyLevel08()
        {
            if (!File.Exists(Level08Scene))
            {
                Debug.LogWarning("[HangarRaidMissionSetupBuilder] Level08 scene not found.");
                return;
            }

            var scene = EditorSceneManager.OpenScene(Level08Scene, OpenSceneMode.Single);

            Vector3 hangarCenter = ResolveHangarCenter();
            Debug.Log($"[HangarRaidMissionSetupBuilder] Level08 hangar center resolved: {hangarCenter}");

            // Markers: two distinct reinforcement approach lanes at the hangar doorway flanks.
            Transform markersRoot = GameObject.Find("HangarRaidMarkers")?.transform;
            if (!markersRoot)
                markersRoot = new GameObject("HangarRaidMarkers").transform;

            Transform entranceA = EnsureMarker(markersRoot, "ReinforcementEntrance_A", hangarCenter + new Vector3(-3.5f, 0f, -14.8f));
            Transform entranceB = EnsureMarker(markersRoot, "ReinforcementEntrance_B", hangarCenter + new Vector3(3.5f, 0f, -14.8f));

            HangarCaptureZone zone = Object.FindAnyObjectByType<HangarCaptureZone>(FindObjectsInactive.Include);
            if (!zone)
            {
                GameObject zoneGo = new GameObject("HangarCaptureZone");
                zone = zoneGo.AddComponent<HangarCaptureZone>();
            }
            zone.transform.position = hangarCenter;

            GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            if (!enemyPrefab)
                Debug.LogWarning("[HangarRaidMissionSetupBuilder] Enemy reinforcement prefab not found: " + EnemyPrefabPath);

            SerializedObject zoneSo = new SerializedObject(zone);
            SetBool(zoneSo, "useThreePhaseRaid", true);
            SetFloat(zoneSo, "captureDuration", 18f);
            SetFloat(zoneSo, "captureRadius", 9.5f);
            SetFloat(zoneSo, "hangarInteriorRadius", 13f);
            SetFloat(zoneSo, "reinforcementSpawnSpread", 2.2f);
            SetRef(zoneSo, "reinforcementPrefab", enemyPrefab);
            SetRef(zoneSo, "reinforcementEntranceA", entranceA);
            SetRef(zoneSo, "reinforcementEntranceB", entranceB);
            zoneSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(zone);

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>(FindObjectsInactive.Include);
            if (mission)
            {
                SerializedObject mmSo = new SerializedObject(mission);
                SetBool(mmSo, "useStagedHangarMission", true);
                SetFloat(mmSo, "hangarCaptureDuration", 18f);
                SetInt(mmSo, "counterAttackWaveSize", 2);
                SetFloat(mmSo, "counterAttackFirstDelay", 2.5f);
                SetFloat(mmSo, "counterAttackSecondDelay", 9f);
                SetFloat(mmSo, "counterAttackSpawnStagger", 0.9f);
                mmSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(mission);
            }
            else
            {
                Debug.LogWarning("[HangarRaidMissionSetupBuilder] Level08 MissionManager not found.");
            }

            foreach (EnemyAssaultDirector director in Object.FindObjectsByType<EnemyAssaultDirector>(FindObjectsInactive.Include))
            {
                SerializedObject so = new SerializedObject(director);
                SetInt(so, "maxSimultaneousAttackers", 2);
                SetBool(so, "stealthEncounterMode", true);
                SetFloat(so, "activeEngagementRadius", 60f);
                SetFloat(so, "maxSlotHoldSeconds", 5.0f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(director);
            }

            foreach (EnemySoldierAI soldier in Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include))
            {
                Vector3 delta = soldier.transform.position - hangarCenter;
                delta.y = 0f;
                bool exterior = delta.magnitude > 13f;

                SerializedObject so = new SerializedObject(soldier);
                SetBool(so, "useCombatSlotBudget", true);
                SetBool(so, "stealthModeEnabled", true);
                SetFloat(so, "stealthFov", exterior ? 88f : 90f);
                SetFloat(so, "stealthSightRange", exterior ? 20f : 22f);
                // Keep courtyard gunfire from waking the whole hangar; interior guards
                // still react to their own sightline, close gunfire or local ally alarm.
                SetFloat(so, "gunshotHearingRadius", exterior ? 10f : 9f);
                SetFloat(so, "localAlarmRadius", 7.5f);
                SetFloat(so, "firstShotReactionDelay", 0.55f);
                SetInt(so, "shotsPerBurst", 3);
                SetFloat(so, "burstCooldown", 1.75f);
                SetFloat(so, "reactionDelayRandomness", 0.55f);
                SetFloat(so, "burstCooldownRandomness", 0.95f);
                SetInt(so, "burstShotJitter", 1);
                SetFloat(so, "allyAlarmReactDelay", 1.1f);
                SetFloat(so, "coverMoveInterval", 2.6f);
                SetFloat(so, "coverMoveDuration", 2.2f);
                SetFloat(so, "flankMoveDistance", 5.5f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(soldier);
            }

            UpdateConfigSummary(Level08ConfigPath, "Çevreyi temizle, hangarı ele geçir ve karşı saldırıyı püskürt.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static Vector3 ResolveHangarCenter()
        {
            GameObject backWall = GameObject.Find("HangarWall_Back");
            if (backWall)
            {
                Vector3 p = backWall.transform.position;
                return new Vector3(p.x, 0f, p.z - 13f);
            }

            GameObject hangarRoot = GameObject.Find("ProBuilder_MilitaryHangar");
            if (hangarRoot)
                return new Vector3(hangarRoot.transform.position.x, 0f, 25f);

            return new Vector3(0f, 0f, 25f);
        }

        private static Transform EnsureMarker(Transform parent, string name, Vector3 pos)
        {
            Transform t = parent.Find(name);
            if (!t)
            {
                GameObject go = new GameObject(name);
                go.transform.SetParent(parent, false);
                t = go.transform;
            }
            t.position = pos;
            t.rotation = Quaternion.identity;
            EditorUtility.SetDirty(t);
            return t;
        }

        private static void UpdateConfigSummary(string path, string summary)
        {
            LevelConfig cfg = AssetDatabase.LoadAssetAtPath<LevelConfig>(path);
            if (!cfg)
                return;
            SerializedObject so = new SerializedObject(cfg);
            SerializedProperty prop = so.FindProperty("objectiveSummary");
            if (prop != null)
                prop.stringValue = summary;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cfg);
        }

        private static void SetInt(SerializedObject so, string name, int value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.intValue = value;
            else Debug.LogWarning($"[HangarRaidMissionSetupBuilder] int '{name}' not found on {so.targetObject.GetType().Name}");
        }

        private static void SetFloat(SerializedObject so, string name, float value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.floatValue = value;
            else Debug.LogWarning($"[HangarRaidMissionSetupBuilder] float '{name}' not found on {so.targetObject.GetType().Name}");
        }

        private static void SetBool(SerializedObject so, string name, bool value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.boolValue = value;
            else Debug.LogWarning($"[HangarRaidMissionSetupBuilder] bool '{name}' not found on {so.targetObject.GetType().Name}");
        }

        private static void SetRef(SerializedObject so, string name, Object value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.objectReferenceValue = value;
            else Debug.LogWarning($"[HangarRaidMissionSetupBuilder] ref '{name}' not found on {so.targetObject.GetType().Name}");
        }
    }
}
