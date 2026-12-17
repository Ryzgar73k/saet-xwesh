#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using MobileTacticalFPS.Editor;
using MobileTacticalFPS.Gameplay;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>One-shot, repeatable mission-specific cover pass and navigation audit.</summary>
public static class MissionEnvironmentPass
{
    private const string SceneDir = "Assets/_Game/Scenes/";
    private const string RootPrefix = "MissionCover_L";
    private const string PrefabDir = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/";
    private const string Rock = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab";
    private const string Logs = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_logs.prefab";
    private const string Pine = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_green.prefab";
    private const string Barrier = PrefabDir + "Barrier_006.prefab";
    private const string Crate = PrefabDir + "Box_003.prefab";

    private struct Prop
    {
        public string Path;
        public float X, Z, Yaw, Scale;
        public Prop(string path, float x, float z, float yaw = 0f, float scale = 1f)
        { Path = path; X = x; Z = z; Yaw = yaw; Scale = scale; }
    }

    private sealed class Level
    {
        public string Scene, Id;
        public Color Fog;
        public float FogDensity, RoadZ;
        public Prop[] Props;
        public Level(string scene, string id, Color fog, float density, float roadZ, params Prop[] props)
        { Scene = scene; Id = id; Fog = fog; FogDensity = density; RoadZ = roadZ; Props = props; }
    }

    private static readonly Level[] Levels =
    {
        // RPG overlook: short cover steps on both flanks, open rocket lane to the convoy.
        new Level("Level02_RpgConvoy", "02", new Color(.53f,.57f,.54f), .005f, 28f,
            new Prop(Barrier,-13f,-4f,15f), new Prop(Crate,-15f,-6f,20f), new Prop(Rock,-20f,3f,60f,1.3f),
            new Prop(Logs,13f,-4f,-20f,1.1f), new Prop(Crate,16f,-6f,35f), new Prop(Rock,21f,4f,40f,1.25f),
            new Prop(Barrier,-33f,11f,10f), new Prop(Barrier,34f,12f,-10f)),
        // Drone defence: separated low shelters; centre stays open for looking up.
        new Level("Level03_DroneDefense", "03", new Color(.48f,.56f,.54f), .006f, -999f,
            new Prop(Barrier,-19f,6f,90f), new Prop(Crate,-22f,4f,20f), new Prop(Logs,19f,6f,-75f),
            new Prop(Crate,22f,4f,15f), new Prop(Rock,-7f,-17f,25f,1.25f), new Prop(Rock,7f,-17f,85f,1.25f),
            new Prop(Barrier,-5f,19f,10f), new Prop(Barrier,5f,19f,-10f)),
        // Helicopter hunt: low ridge cover, with the sky-facing centre unobstructed.
        new Level("Level04_HelicopterDown", "04", new Color(.61f,.59f,.52f), .004f, -999f,
            new Prop(Barrier,-13f,-5f,20f), new Prop(Crate,-16f,-7f,30f), new Prop(Rock,-21f,2f,50f,1.2f),
            new Prop(Barrier,13f,-5f,-20f), new Prop(Crate,16f,-7f,-30f), new Prop(Rock,21f,2f,40f,1.2f),
            new Prop(Logs,-24f,17f,45f,1.1f), new Prop(Logs,24f,17f,-45f,1.1f)),
        // Anti-air: props stay outside the emplacement's firing and access arc.
        new Level("Level05_BixiAntiAir", "05", new Color(.54f,.57f,.54f), .004f, -999f,
            new Prop(Barrier,-15f,-8f,15f), new Prop(Crate,-18f,-9f,25f), new Prop(Rock,-23f,4f,35f,1.25f),
            new Prop(Barrier,15f,-8f,-15f), new Prop(Crate,18f,-9f,-25f), new Prop(Rock,23f,4f,65f,1.25f),
            new Prop(Logs,-29f,15f,80f,1.1f), new Prop(Logs,29f,15f,-80f,1.1f)),
        // Convoy and infantry: staggered lateral cover, road corridor clear.
        new Level("Level06_ConvoyInfantry", "06", new Color(.52f,.56f,.51f), .006f, 26f,
            new Prop(Barrier,-24f,7f,15f), new Prop(Crate,-27f,6f,35f), new Prop(Rock,-28f,17f,65f,1.2f),
            new Prop(Barrier,24f,7f,-15f), new Prop(Crate,27f,6f,-35f), new Prop(Rock,28f,17f,65f,1.2f),
            new Prop(Logs,-17f,-7f,55f,1.1f), new Prop(Logs,17f,-7f,-55f,1.1f)),
        // Combined arms: low infantry cover, open upper sightline for the helicopter.
        new Level("Level07_CombinedArms", "07", new Color(.56f,.55f,.50f), .005f, 30f,
            new Prop(Barrier,-18f,6f,25f), new Prop(Crate,-20f,3f,30f), new Prop(Rock,-29f,9f,70f,1.3f),
            new Prop(Barrier,18f,6f,-25f), new Prop(Crate,20f,3f,-30f), new Prop(Rock,29f,9f,55f,1.3f),
            new Prop(Logs,-20f,-7f,35f,1.1f), new Prop(Logs,20f,-7f,-35f,1.1f))
    };

    [MenuItem("MobileTacticalFPS/Visual Standard/Apply Level02-07 and Audit NavMesh")]
    public static void ApplyAndAudit()
    {
        string previous = SceneManager.GetActiveScene().path;
        var report = new StringBuilder();
        try
        {
            // Rebind the forest scene to its own TerrainData before touching any
            // source assets from the imported Polytope package again.
            LevelEnvironmentStandardBuilder.ApplyTestScene();
            foreach (Level level in Levels) ApplyLevel(level, report);
            AuditNavigation("Level08_HangarRaid", report, true);
            AuditNavigation("test-scene", report, true);
            AssetDatabase.SaveAssets();
            Debug.Log(report.ToString());
        }
        finally
        {
            if (!string.IsNullOrEmpty(previous) && AssetDatabase.LoadAssetAtPath<SceneAsset>(previous))
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }
    }

    private static void ApplyLevel(Level level, StringBuilder report)
    {
        string path = SceneDir + level.Scene + ".unity";
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
        { report.AppendLine("MISSING " + path); return; }
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        string rootName = RootPrefix + level.Id;
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == rootName) UnityEngine.Object.DestroyImmediate(go);
        var root = new GameObject(rootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Physics.SyncTransforms();
        int placed = 0, skipped = 0;
        foreach (Prop spec in level.Props)
        {
            if (Place(root.transform, spec, level.RoadZ)) placed++;
            else skipped++;
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = level.Fog;
        RenderSettings.fogDensity = level.FogDensity;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report.AppendLine(level.Scene + ": placed=" + placed + " skipped=" + skipped);
        if (level.Id == "06" || level.Id == "07") AuditCurrentNavMesh(scene, report, true);
    }

    private static bool Place(Transform root, Prop spec, float roadZ)
    {
        if (roadZ > -900f && Mathf.Abs(spec.Z - roadZ) < 7f) return false;
        GameObject player = GameObject.FindWithTag("Player");
        if (player && Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z), new Vector2(spec.X, spec.Z)) < 5f)
            return false;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.Path);
        if (!prefab) { Debug.LogWarning("[MissionEnvironmentPass] Missing " + spec.Path); return false; }
        if (!TryGround(spec.X, spec.Z, out float groundY)) return false;
        Vector3 probe = new Vector3(spec.X, groundY + 1f, spec.Z);
        foreach (Collider c in Physics.OverlapSphere(probe, 1.2f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!c || c is TerrainCollider || c.transform.IsChildOf(root)) continue;
            string n = c.gameObject.name.ToLowerInvariant();
            if (n.Contains("ground") || n.Contains("floor") || n.Contains("plane") || n.Contains("road")) continue;
            return false;
        }
        GameObject go = PrefabUtility.InstantiatePrefab(prefab, root) as GameObject;
        if (!go) return false;
        go.transform.SetPositionAndRotation(new Vector3(spec.X, groundY, spec.Z), Quaternion.Euler(0f, spec.Yaw, 0f));
        go.transform.localScale = Vector3.one * spec.Scale;
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            go.transform.position += Vector3.up * (groundY - bounds.min.y - .03f);
            if (go.GetComponentInChildren<Collider>(true) == null && spec.Path != Pine)
            {
                bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                Vector3 min = bounds.min, max = bounds.max;
                Vector3[] corners =
                {
                    new Vector3(min.x,min.y,min.z), new Vector3(max.x,min.y,min.z),
                    new Vector3(min.x,max.y,min.z), new Vector3(max.x,max.y,min.z),
                    new Vector3(min.x,min.y,max.z), new Vector3(max.x,min.y,max.z),
                    new Vector3(min.x,max.y,max.z), new Vector3(max.x,max.y,max.z)
                };
                Bounds local = new Bounds(go.transform.InverseTransformPoint(corners[0]), Vector3.zero);
                for (int i = 1; i < corners.Length; i++) local.Encapsulate(go.transform.InverseTransformPoint(corners[i]));
                BoxCollider box = go.AddComponent<BoxCollider>();
                box.center = local.center;
                box.size = new Vector3(Mathf.Max(.2f, local.size.x), Mathf.Max(.2f, local.size.y), Mathf.Max(.2f, local.size.z));
            }
        }
        foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(child.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        return true;
    }

    private static bool TryGround(float x, float z, out float y)
    {
        y = 0f;
        RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, 150f, z), Vector3.down, 300f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        foreach (RaycastHit hit in hits)
        {
            string n = hit.collider.gameObject.name.ToLowerInvariant();
            if (!(hit.collider is TerrainCollider) && !n.Contains("ground") && !n.Contains("floor") && !n.Contains("plane") && !n.Contains("road")) continue;
            if (hit.point.y > best) best = hit.point.y;
        }
        if (best == float.NegativeInfinity) return false;
        y = best;
        return true;
    }

    private static void AuditNavigation(string sceneName, StringBuilder report, bool bake)
    {
        string path = SceneDir + sceneName + ".unity";
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
        { report.AppendLine("MISSING " + path); return; }
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        AuditCurrentNavMesh(scene, report, bake);
    }

    private static void AuditCurrentNavMesh(Scene scene, StringBuilder report, bool bake)
    {
        NavMeshSurface[] surfaces = UnityEngine.Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (surfaces.Length == 0) { report.AppendLine(scene.name + ": no NavMeshSurface"); return; }
        if (bake)
        {
            foreach (NavMeshSurface surface in surfaces) surface.BuildNavMesh();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        int offMesh = 0, agents = 0;
        foreach (EnemySoldierAI enemy in UnityEngine.Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            agents++;
            if (!NavMesh.SamplePosition(enemy.transform.position, out _, 2f, NavMesh.AllAreas)) offMesh++;
        }
        int entrancesOffMesh = 0;
        foreach (Transform tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!tr.name.StartsWith("ReinforcementEntrance_", StringComparison.Ordinal)) continue;
            if (!NavMesh.SamplePosition(tr.position, out NavMeshHit hit, 4f, NavMesh.AllAreas)) entrancesOffMesh++;
            else if (bake) { tr.position = hit.position; EditorUtility.SetDirty(tr); }
        }
        if (bake && entrancesOffMesh == 0) EditorSceneManager.SaveScene(scene);
        report.AppendLine(scene.name + ": surfaces=" + surfaces.Length + " agents=" + agents + " offMesh=" + offMesh + " entrancesOffMesh=" + entrancesOffMesh);
        if (offMesh > 0 || entrancesOffMesh > 0) Debug.LogWarning("[MissionEnvironmentPass] Navigation audit failed in " + scene.name);
    }
}
#endif
