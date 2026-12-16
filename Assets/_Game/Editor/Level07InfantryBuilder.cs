using System.Collections.Generic;
using System.Text;
using MobileTacticalFPS.Gameplay;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.EditorTools
{
    /// <summary>
    /// Level 7 (Combined Arms) shipped with an EnemyAssaultDirector but zero
    /// infantry, so the "combined arms" briefing had no foot soldiers at all.
    /// This one-shot editor pass bakes a NavMesh over the canyon ground and
    /// spawns a roadside infantry escort along the convoy route. Re-running it
    /// is safe: previously generated objects (Enemies_L7 / NavMeshSurface_L7)
    /// are replaced.
    /// </summary>
    public static class Level07InfantryBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Level07_CombinedArms.unity";
        private const string SoldierPrefabPath = "Assets/_Game/Prefabs/Enemies/EnemySoldier_LowPoly.prefab";
        private const string EnemiesRootName = "Enemies_L7";
        private const string NavRootName = "NavMeshSurface_L7";

        // Road centre is z = 30, road strip spans z = 25..35. Guards stand on
        // both shoulders so the convoy column passes between them.
        private static readonly Vector3[] SpawnPoints =
        {
            new Vector3(-16f, 0f, 23.4f),
            new Vector3(6f, 0f, 23.4f),
            new Vector3(24f, 0f, 23.4f),
            new Vector3(-26f, 0f, 36.6f),
            new Vector3(18f, 0f, 36.6f),
        };

        private static readonly float[] PatrolWidths = { 7f, 6f, 8f, 9f, 7f };

        private static void SetFloat(SerializedObject so, string name, float value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.floatValue = value;
        }

        private static void SetInt(SerializedObject so, string name, int value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.intValue = value;
        }

        public static string Apply()
        {
            StringBuilder report = new StringBuilder();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Remove previously generated objects so the pass is idempotent.
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == EnemiesRootName || root.name == NavRootName)
                    Object.DestroyImmediate(root);
            }

            // Remove any stray EnemySoldierAI that is not part of the generated root.
            foreach (EnemySoldierAI stray in Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include))
            {
                if (stray)
                    Object.DestroyImmediate(stray.gameObject);
            }

            // --- NavMesh over the whole canyon (ground, road, covers, ridge). ---
            GameObject navGo = new GameObject(NavRootName);
            NavMeshSurface surface = navGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~0;
            surface.BuildNavMesh();
            report.AppendLine("NavMesh baked, agentType=" + surface.agentTypeID);

            // --- Infantry escort. ---
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPrefabPath);
            if (!prefab)
            {
                report.AppendLine("ERROR: soldier prefab missing");
                return report.ToString();
            }

            GameObject enemiesRoot = new GameObject(EnemiesRootName);
            int placed = 0;
            for (int i = 0; i < SpawnPoints.Length; i++)
            {
                Vector3 desired = SpawnPoints[i];
                if (!NavMesh.SamplePosition(desired, out NavMeshHit hit, 8f, NavMesh.AllAreas))
                {
                    report.AppendLine($"  skip spawn {i}: no NavMesh near {desired}");
                    continue;
                }

                Vector3 pos = hit.position;
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, enemiesRoot.transform);
                go.name = $"EnemySoldier_{i + 1:00}";
                // Face the player ridge (south, -Z).
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 180f, 0f));

                EnemySoldierAI ai = go.GetComponent<EnemySoldierAI>();
                if (ai)
                {
                    // L7 infantry shares the scene with a convoy, a helicopter and drone
                    // rockets: per-instance tuning keeps them as pressure rather than a
                    // 10-second execution. Shots hit less hard, bursts are shorter-ranged
                    // and slower, and there is a longer reaction window.
                    SerializedObject aso = new SerializedObject(ai);
                    SetFloat(aso, "damagePerShot", 5f);
                    SetFloat(aso, "burstCooldown", 2.35f);
                    SetFloat(aso, "firstShotReactionDelay", 1.0f);
                    SetFloat(aso, "shotSpreadDegrees", 3.4f);
                    SetInt(aso, "shotsPerBurst", 2);
                    SetFloat(aso, "preferredAttackRange", 26f);
                    aso.ApplyModifiedPropertiesWithoutUndo();
                }
                if (ai && PatrolWidths[i] > 0.5f)
                {
                    float half = PatrolWidths[i] * 0.5f;
                    GameObject wpA = new GameObject($"{go.name}_WP_A");
                    wpA.transform.SetParent(enemiesRoot.transform, false);
                    GameObject wpB = new GameObject($"{go.name}_WP_B");
                    wpB.transform.SetParent(enemiesRoot.transform, false);

                    Vector3 a = pos + new Vector3(-half, 0f, 0f);
                    Vector3 b = pos + new Vector3(half, 0f, 0f);
                    wpA.transform.position = NavMesh.SamplePosition(a, out NavMeshHit ha, 6f, NavMesh.AllAreas) ? ha.position : a;
                    wpB.transform.position = NavMesh.SamplePosition(b, out NavMeshHit hb, 6f, NavMesh.AllAreas) ? hb.position : b;

                    SerializedObject so = new SerializedObject(ai);
                    SerializedProperty prop = so.FindProperty("patrolWaypoints");
                    prop.ClearArray();
                    prop.InsertArrayElementAtIndex(0);
                    prop.GetArrayElementAtIndex(0).objectReferenceValue = wpA.transform;
                    prop.InsertArrayElementAtIndex(1);
                    prop.GetArrayElementAtIndex(1).objectReferenceValue = wpB.transform;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                report.AppendLine($"  soldier {go.name} at {pos}");
                placed++;
            }

            // --- Director sanity: keep slot pacing on, engagement radius covers the road. ---
            EnemyAssaultDirector director = Object.FindFirstObjectByType<EnemyAssaultDirector>();
            if (director)
            {
                SerializedObject dso = new SerializedObject(director);
                SerializedProperty maxAtk = dso.FindProperty("maxSimultaneousAttackers");
                // L7 also throws a convoy (3 vehicles) and a helicopter at the player, so
                // infantry pressure is capped at 2 simultaneous shooters: the RPG is busy with
                // armour and standing still under 3 AKs killed the player in ~12 seconds.
                if (maxAtk != null) maxAtk.intValue = 2;
                SerializedProperty stealth = dso.FindProperty("stealthEncounterMode");
                if (stealth != null) stealth.boolValue = false;
                SerializedProperty radius = dso.FindProperty("activeEngagementRadius");
                if (radius != null) radius.floatValue = Mathf.Max(radius.floatValue, 85f);
                dso.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                report.AppendLine("WARNING: no EnemyAssaultDirector found in L7");
            }

            report.AppendLine("placed=" + placed);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return report.ToString();
        }
    }
}
