using System.IO;
using MobileTacticalFPS.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// One-shot editor tool that tunes Level03 drones (readable attack arcs + telegraph)
    /// and Level04 helicopter (closed curved loop, banking/pitch, slowdown aiming window).
    /// </summary>
    public static class AirFlightTuningBuilder
    {
        private const string L3ScenePath = "Assets/_Game/Scenes/Level03_DroneDefense.unity";
        private const string L4ScenePath = "Assets/_Game/Scenes/Level04_HelicopterDown.unity";

        [MenuItem("MobileTacticalFPS/Apply Air Flight Tuning (L3 L4)")]
        public static void ApplyAll()
        {
            TuneLevel03();
            TuneLevel04();
            AssetDatabase.SaveAssets();
            Debug.Log("[AirFlightTuning] Level03 and Level04 air target tuning applied.");
        }

        private static void TuneLevel03()
        {
            if (!File.Exists(L3ScenePath))
            {
                Debug.LogWarning($"[AirFlightTuning] Scene not found: {L3ScenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(L3ScenePath, OpenSceneMode.Single);
            AirTarget[] drones = Object.FindObjectsByType<AirTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (AirTarget drone in drones)
            {
                SerializedObject so = new SerializedObject(drone);
                SetFloat(so, "chaseSpeed", 5.4f);
                SetFloat(so, "chasePreferredDistance", 18.5f);
                SetFloat(so, "chaseHeightOffset", 5.8f);
                SetFloat(so, "chaseWeaveAmplitude", 2.4f);
                SetFloat(so, "chaseWeaveFrequency", 0.5f);
                SetFloat(so, "chaseSteerResponse", 1.7f);
                SetFloat(so, "attackTelegraphDuration", 1.1f);
                SetFloat(so, "telegraphSlowFactor", 0.2f);
                SetFloat(so, "turnSmoothSpeed", 3.8f);
                SetFloat(so, "maxPitchAngle", 10f);
                SetFloat(so, "pitchSensitivity", 0.3f);
                SetBool(so, "useLoopedFlightPath", false);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(drone);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[AirFlightTuning] Level03: tuned {drones.Length} drones.");
        }

        private static void TuneLevel04()
        {
            if (!File.Exists(L4ScenePath))
            {
                Debug.LogWarning($"[AirFlightTuning] Scene not found: {L4ScenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(L4ScenePath, OpenSceneMode.Single);
            AirTarget[] helis = Object.FindObjectsByType<AirTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (AirTarget heli in helis)
            {
                SerializedObject so = new SerializedObject(heli);
                SplineContainer spline = so.FindProperty("splineContainer")?.objectReferenceValue as SplineContainer;

                Vector3 center = new Vector3(28f, 25f, 50f);
                float halfX = 90f;
                float halfZ = 18f;
                float avgY = 25f;
                if (spline && spline.Spline != null && spline.Spline.Count > 0)
                {
                    Vector3 min = Vector3.positiveInfinity;
                    Vector3 max = Vector3.negativeInfinity;
                    foreach (BezierKnot knot in spline.Spline.Knots)
                    {
                        Vector3 w = spline.transform.TransformPoint((Vector3)knot.Position);
                        min = Vector3.Min(min, w);
                        max = Vector3.Max(max, w);
                    }
                    center = (min + max) * 0.5f;
                    halfX = (max.x - min.x) * 0.5f;
                    halfZ = (max.z - min.z) * 0.5f;
                    avgY = (min.y + max.y) * 0.5f;
                }

                float rx = Mathf.Clamp(halfX * 0.75f, 45f, 85f);
                float rz = Mathf.Max(34f, halfZ * 1.35f);
                const int pointCount = 18;
                Vector3[] waypoints = new Vector3[pointCount];
                for (int i = 0; i < pointCount; i++)
                {
                    float theta = (i / (float)pointCount) * Mathf.PI * 2f;
                    float x = center.x + Mathf.Cos(theta) * rx;
                    float z = center.z + Mathf.Sin(theta) * rz * 1.12f;
                    float y = avgY + Mathf.Sin(theta * 2f) * 2.0f + Mathf.Sin(theta * 3f + 0.6f) * 0.8f;
                    waypoints[i] = new Vector3(x, y, z);
                }

                SetBool(so, "useLoopedFlightPath", true);
                SerializedProperty wp = so.FindProperty("loopWaypoints");
                if (wp != null)
                {
                    wp.arraySize = waypoints.Length;
                    for (int i = 0; i < waypoints.Length; i++)
                        wp.GetArrayElementAtIndex(i).vector3Value = waypoints[i];
                }

                SetFloat(so, "startNormalizedT", 0.05f);
                SetFloat(so, "speed", 16.5f);
                SetBool(so, "alignToSplineTangent", true);
                SetFloat(so, "turnSmoothSpeed", 4.2f);
                SetFloat(so, "bankSensitivity", 1.5f);
                SetFloat(so, "maxBankAngle", 32f);
                SetFloat(so, "maxPitchAngle", 12f);
                SetFloat(so, "pitchSensitivity", 0.35f);
                SetFloat(so, "loopSlowdownCenterT", 0.62f);
                SetFloat(so, "loopSlowdownHalfWidth", 0.16f);
                SetFloat(so, "loopSlowdownSpeedFactor", 0.1f);
                SetFloat(so, "loopSpeedChangeRate", 1.8f);
                SetFloat(so, "evasionAmplitude", 1.5f);
                SetFloat(so, "evasionFrequency", 0.5f);

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(heli);
                Debug.Log($"[AirFlightTuning] Level04 helicopter loop: center={center}, rx={rx:F1}, rz={rz:F1}, points={pointCount}");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[AirFlightTuning] Level04: tuned {helis.Length} helicopters.");
        }

        private static void SetFloat(SerializedObject so, string name, float value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null)
                p.floatValue = value;
        }

        private static void SetBool(SerializedObject so, string name, bool value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null)
                p.boolValue = value;
        }
    }
}
