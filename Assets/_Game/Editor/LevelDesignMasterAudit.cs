#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using FpsGame.Gameplay;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Master Level Design rebuild & QA audit runner for all 9 playable levels.
    /// Supports interactive MenuItems and headless -batchmode execution with exit codes.
    /// </summary>
    public static class LevelDesignMasterAudit
    {
        private const string ReportPath = @"c:\zzzzz\Random\KOD\AssetXwes\tools\level_design_master_audit.txt";
        private const string MainMenuSceneName = "MainMenu";
        private const string MainMenuScenePath = "Assets/_Game/Scenes/MainMenu.unity";

        private sealed class LevelSpec
        {
            public string Id;
            public string SceneName;
            public string ScenePath;
            public int? ExpectedTargets;
            public bool IsInfantry;
            public bool IsConvoy;
            public bool IsL05Bixi;
            public bool IsL08Hangar;
        }

        private sealed class RebuildRecord
        {
            public string LevelId;
            public bool Succeeded;
            public bool Skipped;
            public double ElapsedSeconds;
            public string Message;
        }

        private sealed class LevelAuditResult
        {
            public LevelSpec Spec;
            public bool Passed;
            public readonly List<string> Failures = new List<string>();
            public readonly List<string> Warnings = new List<string>();
            public readonly List<string> Notes = new List<string>();
        }

        private static readonly LevelSpec[] Levels =
        {
            new LevelSpec
            {
                Id = "L01",
                SceneName = "Level01_MineAmbush",
                ScenePath = "Assets/_Game/Scenes/Level01_MineAmbush.unity",
                ExpectedTargets = null, // Logged dynamically
                IsInfantry = true,
                IsConvoy = true
            },
            new LevelSpec
            {
                Id = "L02",
                SceneName = "Level02_RpgConvoy",
                ScenePath = "Assets/_Game/Scenes/Level02_RpgConvoy.unity",
                ExpectedTargets = 3,
                IsConvoy = true
            },
            new LevelSpec
            {
                Id = "L03",
                SceneName = "Level03_DroneDefense",
                ScenePath = "Assets/_Game/Scenes/Level03_DroneDefense.unity",
                ExpectedTargets = 6
            },
            new LevelSpec
            {
                Id = "L04",
                SceneName = "Level04_HelicopterDown",
                ScenePath = "Assets/_Game/Scenes/Level04_HelicopterDown.unity",
                ExpectedTargets = 1
            },
            new LevelSpec
            {
                Id = "L05",
                SceneName = "Level05_BixiAntiAir",
                ScenePath = "Assets/_Game/Scenes/Level05_BixiAntiAir.unity",
                ExpectedTargets = 5,
                IsL05Bixi = true
            },
            new LevelSpec
            {
                Id = "L06",
                SceneName = "Level06_ConvoyInfantry",
                ScenePath = "Assets/_Game/Scenes/Level06_ConvoyInfantry.unity",
                ExpectedTargets = 7,
                IsInfantry = true,
                IsConvoy = true
            },
            new LevelSpec
            {
                Id = "L07",
                SceneName = "Level07_CombinedArms",
                ScenePath = "Assets/_Game/Scenes/Level07_CombinedArms.unity",
                ExpectedTargets = 9,
                IsInfantry = true,
                IsConvoy = true
            },
            new LevelSpec
            {
                Id = "L08",
                SceneName = "Level08_HangarRaid",
                ScenePath = "Assets/_Game/Scenes/Level08_HangarRaid.unity",
                ExpectedTargets = 1,
                IsInfantry = true,
                IsL08Hangar = true
            },
            new LevelSpec
            {
                Id = "L09",
                SceneName = "test-scene",
                ScenePath = "Assets/_Game/Scenes/test-scene.unity",
                ExpectedTargets = 35,
                IsInfantry = true
            }
        };

        // ------------------------------------------------------------------
        // Public MenuItems & Headless Entry Points
        // ------------------------------------------------------------------

        [MenuItem("MobileTacticalFPS/Level Design/Rebuild All 9 Levels")]
        public static void RebuildAllLevels()
        {
            List<RebuildRecord> records = RunRebuildAll();
            int failures = 0;
            foreach (RebuildRecord r in records)
            {
                if (!r.Succeeded && !r.Skipped)
                    failures++;
            }

            if (failures == 0)
                Debug.Log("[LevelDesignMasterAudit] RebuildAllLevels completed cleanly.");
            else
                Debug.LogError($"[LevelDesignMasterAudit] RebuildAllLevels finished with {failures} failure(s).");
        }

        [MenuItem("MobileTacticalFPS/Level Design/Audit All 9 Levels")]
        public static void AuditAllLevelsMenu()
        {
            AuditAllLevels();
        }

        public static void RebuildAndAuditAllHeadless()
        {
            try
            {
                List<RebuildRecord> rebuildRecords = RunRebuildAll();
                bool auditOk = RunAuditAll(rebuildRecords, out int passedCount, out int rebuildFailures, out bool buildSettingsOk);
                bool allOk = auditOk && rebuildFailures == 0 && buildSettingsOk;

                string summary = $"[LevelDesignMasterAudit] Headless Rebuild+Audit complete: {passedCount}/{Levels.Length} PASS, rebuildFailures={rebuildFailures}, buildSettingsOk={buildSettingsOk}. Report: {ReportPath}";
                if (allOk)
                    Debug.Log(summary);
                else
                    Debug.LogError(summary);

                EditorApplication.Exit(allOk ? 0 : 1);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        public static void AuditAllLevelsHeadless()
        {
            try
            {
                bool auditOk = RunAuditAll(null, out int passedCount, out _, out bool buildSettingsOk);
                bool allOk = auditOk && buildSettingsOk;

                string summary = $"[LevelDesignMasterAudit] Headless Audit complete: {passedCount}/{Levels.Length} PASS, buildSettingsOk={buildSettingsOk}. Report: {ReportPath}";
                if (allOk)
                    Debug.Log(summary);
                else
                    Debug.LogError(summary);

                EditorApplication.Exit(allOk ? 0 : 1);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        public static bool AuditAllLevels()
        {
            bool auditOk = RunAuditAll(null, out int passedCount, out _, out bool buildSettingsOk);
            bool allOk = auditOk && buildSettingsOk;

            string summary = $"[LevelDesignMasterAudit] Audit complete: {passedCount}/{Levels.Length} PASS, buildSettingsOk={buildSettingsOk}. Report: {ReportPath}";
            if (allOk)
                Debug.Log(summary);
            else
                Debug.LogError(summary);

            return allOk;
        }

        // ------------------------------------------------------------------
        // Rebuild Implementation
        // ------------------------------------------------------------------

        private static List<RebuildRecord> RunRebuildAll()
        {
            var records = new List<RebuildRecord>(Levels.Length);

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                const string msg = "Cannot rebuild levels while in Play Mode.";
                Debug.LogError("[LevelDesignMasterAudit] " + msg);
                records.Add(new RebuildRecord { LevelId = "ALL", Succeeded = false, Message = msg });
                return records;
            }

            Scene initialScene = SceneManager.GetActiveScene();
            string restorePath = initialScene.IsValid() ? initialScene.path : string.Empty;

            // Ensure a clean, saved scene is open before L01 runs (Level01FullRebuildBuilder rejects dirty scenes).
            EnsureCleanSceneBeforeBatch();

            try
            {
                records.Add(ExecuteRebuildStep("L01", Level01FullRebuildBuilder.Rebuild));
                records.Add(ExecuteRebuildStep("L02", Level02RebuildBuilder.Rebuild));
                records.Add(ExecuteRebuildStep("L03", Level03RebuildBuilder.Rebuild));
                records.Add(ExecuteRebuildStep("L04", Level04RebuildBuilder.Rebuild));
                records.Add(ExecuteRebuildStep("L05", Level05RebuildBuilder.Rebuild));
                records.Add(ExecuteRebuildStep("L06", Level06RebuildBuilder.Rebuild));
                records.Add(ExecuteRebuildStep("L07", Level07RebuildBuilder.Rebuild));
                records.Add(ExecuteRebuildStep("L08", Level08RebuildBuilder.Rebuild));
                records.Add(ExecuteLevel09ReflectionRebuild());
            }
            finally
            {
                AssetDatabase.SaveAssets();
                if (!Application.isBatchMode && !string.IsNullOrEmpty(restorePath) && File.Exists(restorePath))
                    EditorSceneManager.OpenScene(restorePath, OpenSceneMode.Single);
            }

            return records;
        }

        private static void EnsureCleanSceneBeforeBatch()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && !active.isDirty)
                return;

            if (!Application.isBatchMode && active.IsValid() && active.isDirty && !string.IsNullOrEmpty(active.path))
            {
                EditorSceneManager.SaveScene(active);
                return;
            }

            if (File.Exists(MainMenuScenePath))
                EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
        }

        private static RebuildRecord ExecuteRebuildStep(string levelId, Action action)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                Debug.Log($"[LevelDesignMasterAudit] Rebuilding {levelId}...");
                action();
                sw.Stop();
                string okMsg = $"OK ({sw.Elapsed.TotalSeconds.ToString("F2", CultureInfo.InvariantCulture)}s)";
                Debug.Log($"[LevelDesignMasterAudit] {levelId} rebuild {okMsg}");
                return new RebuildRecord
                {
                    LevelId = levelId,
                    Succeeded = true,
                    ElapsedSeconds = sw.Elapsed.TotalSeconds,
                    Message = okMsg
                };
            }
            catch (Exception ex)
            {
                sw.Stop();
                Exception root = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                string errMsg = $"{root.GetType().Name}: {root.Message}";
                Debug.LogError($"[LevelDesignMasterAudit] {levelId} rebuild FAILED ({sw.Elapsed.TotalSeconds:F2}s): {errMsg}\n{root.StackTrace}");
                return new RebuildRecord
                {
                    LevelId = levelId,
                    Succeeded = false,
                    ElapsedSeconds = sw.Elapsed.TotalSeconds,
                    Message = errMsg
                };
            }
        }

        private static RebuildRecord ExecuteLevel09ReflectionRebuild()
        {
            const string typeName = "MobileTacticalFPS.Editor.Level09RebuildBuilder";
            Type builderType = FindTypeAcrossAssemblies(typeName);
            MethodInfo rebuildMethod = builderType?.GetMethod(
                "Rebuild",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null,
                Type.EmptyTypes,
                null);

            if (builderType == null || rebuildMethod == null)
            {
                string warn = $"{typeName}.Rebuild() not found; skipped L09 rebuild (fallback warning).";
                Debug.LogWarning("[LevelDesignMasterAudit] " + warn);
                return new RebuildRecord
                {
                    LevelId = "L09",
                    Succeeded = true,
                    Skipped = true,
                    ElapsedSeconds = 0.0,
                    Message = "SKIPPED: " + warn
                };
            }

            return ExecuteRebuildStep("L09", () => rebuildMethod.Invoke(null, null));
        }

        private static Type FindTypeAcrossAssemblies(string fullTypeName)
        {
            Type sameAsm = typeof(LevelDesignMasterAudit).Assembly.GetType(fullTypeName, false);
            if (sameAsm != null)
                return sameAsm;

            return Type.GetType(fullTypeName + ", MobileTacticalFPS.Editor", false);
        }

        // ------------------------------------------------------------------
        // Audit Implementation
        // ------------------------------------------------------------------

        private static bool RunAuditAll(
            List<RebuildRecord> rebuildRecords,
            out int passedCount,
            out int rebuildFailureCount,
            out bool buildSettingsOk)
        {
            passedCount = 0;
            rebuildFailureCount = 0;
            if (rebuildRecords != null)
            {
                foreach (RebuildRecord r in rebuildRecords)
                {
                    if (!r.Succeeded && !r.Skipped)
                        rebuildFailureCount++;
                }
            }

            Scene initialScene = SceneManager.GetActiveScene();
            string restorePath = initialScene.IsValid() ? initialScene.path : string.Empty;

            List<string> buildSettingsErrors = VerifyBuildSettings();
            buildSettingsOk = buildSettingsErrors.Count == 0;

            var results = new List<LevelAuditResult>(Levels.Length);
            try
            {
                foreach (LevelSpec spec in Levels)
                {
                    LevelAuditResult result = AuditSingleLevel(spec);
                    results.Add(result);
                    if (result.Passed)
                        passedCount++;
                }
            }
            finally
            {
                if (!Application.isBatchMode && !string.IsNullOrEmpty(restorePath) && File.Exists(restorePath))
                    EditorSceneManager.OpenScene(restorePath, OpenSceneMode.Single);
            }

            WriteReport(rebuildRecords, buildSettingsErrors, results, passedCount);
            return passedCount == Levels.Length;
        }

        private static LevelAuditResult AuditSingleLevel(LevelSpec spec)
        {
            var result = new LevelAuditResult { Spec = spec };

            if (!File.Exists(spec.ScenePath))
            {
                result.Failures.Add($"Scene asset missing on disk: {spec.ScenePath}");
                result.Passed = false;
                return result;
            }

            Scene scene;
            try
            {
                scene = EditorSceneManager.OpenScene(spec.ScenePath, OpenSceneMode.Single);
                Physics.SyncTransforms();
            }
            catch (Exception ex)
            {
                result.Failures.Add($"Failed to open scene: {ex.GetType().Name}: {ex.Message}");
                result.Passed = false;
                return result;
            }

            // Collect all scene transforms once
            GameObject[] roots = scene.GetRootGameObjects();
            var allTransforms = new List<Transform>(2048);
            foreach (GameObject root in roots)
            {
                if (!root) continue;
                allTransforms.AddRange(root.GetComponentsInChildren<Transform>(true));
            }

            // 1. Missing Scripts == 0
            CheckMissingScripts(allTransforms, result);

            // 2. Missing / Error Shaders or null Materials == 0
            CheckRenderersAndMaterials(allTransforms, result, out int activeRenderers, out int totalRenderers);

            // 3. PlayerMotor exists, grounded <= 1.5m, no eye-height blockage <= 2.5m, pos & maxHealth
            CheckPlayer(result);

            // 4. MissionManager, MissionSequenceController, MissionPresentationController, phases > 0, TotalTargets
            CheckMissionSetup(spec, result);

            // 5. Infantry NavMesh checks (L01, L06, L07, L08, L09 + L08 breach paths)
            if (spec.IsInfantry)
                CheckInfantryNavMesh(spec, result);

            // 6. Convoy spline ground deviation <= 2.5m (L01, L02, L06, L07)
            if (spec.IsConvoy)
                CheckConvoySpline(result);

            // 7. L05 Bixi Anti-Air WatchtowerSentry envelope
            if (spec.IsL05Bixi)
                CheckL05BixiEnvelope(result);

            // 8. Scene metrics (lights, renderers, colliders, static flags)
            CollectSceneMetrics(allTransforms, activeRenderers, totalRenderers, result);

            result.Passed = result.Failures.Count == 0;
            return result;
        }

        // ------------------------------------------------------------------
        // Check 1: Missing Scripts
        // ------------------------------------------------------------------

        private static void CheckMissingScripts(List<Transform> allTransforms, LevelAuditResult result)
        {
            int missingCount = 0;
            var samples = new List<string>(10);

            foreach (Transform t in allTransforms)
            {
                if (!t) continue;
                int c = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if (c > 0)
                {
                    missingCount += c;
                    if (samples.Count < 10)
                        samples.Add($"{GetHierarchyPath(t)} ({c})");
                }
            }

            if (missingCount > 0)
                result.Failures.Add($"Missing Scripts: {missingCount} [samples: {string.Join(", ", samples)}]");
            else
                result.Notes.Add("Missing Scripts: 0");
        }

        // ------------------------------------------------------------------
        // Check 2: Materials & Shaders
        // ------------------------------------------------------------------

        private static void CheckRenderersAndMaterials(
            List<Transform> allTransforms,
            LevelAuditResult result,
            out int activeRenderers,
            out int totalRenderers)
        {
            activeRenderers = 0;
            totalRenderers = 0;
            int brokenCount = 0;
            var samples = new List<string>(10);

            foreach (Transform t in allTransforms)
            {
                if (!t) continue;
                Renderer[] renderers = t.GetComponents<Renderer>();
                foreach (Renderer r in renderers)
                {
                    if (!r) continue;
                    totalRenderers++;
                    if (r.enabled && r.gameObject.activeInHierarchy)
                        activeRenderers++;

                    Material[] mats = r.sharedMaterials;
                    if (mats == null || mats.Length == 0)
                    {
                        if (r is MeshRenderer || r is SkinnedMeshRenderer)
                        {
                            brokenCount++;
                            if (samples.Count < 10)
                                samples.Add($"{GetHierarchyPath(t)} (empty sharedMaterials)");
                        }
                        continue;
                    }

                    ParticleSystem ps = r is ParticleSystemRenderer ? r.GetComponent<ParticleSystem>() : null;
                    bool psTrailsEnabled = ps != null && ps.trails.enabled;

                    for (int i = 0; i < mats.Length; i++)
                    {
                        // Unity ParticleSystemRenderer always exposes slot 1 for trails even when trails are disabled.
                        if (r is ParticleSystemRenderer && i == 1 && !psTrailsEnabled)
                            continue;

                        Material mat = mats[i];
                        if (mat == null)
                        {
                            brokenCount++;
                            if (samples.Count < 10)
                                samples.Add($"{GetHierarchyPath(t)}[slot {i}] (null material)");
                            continue;
                        }

                        Shader shader = mat.shader;
                        if (shader == null ||
                            string.Equals(shader.name, "Hidden/InternalErrorShader", StringComparison.Ordinal) ||
                            shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            brokenCount++;
                            string sName = shader != null ? shader.name : "null";
                            if (samples.Count < 10)
                                samples.Add($"{GetHierarchyPath(t)}[slot {i}] (shader={sName})");
                        }
                    }
                }
            }

            if (brokenCount > 0)
                result.Failures.Add($"Missing/Error Materials or Shaders: {brokenCount} [samples: {string.Join(", ", samples)}]");
            else
                result.Notes.Add("Materials/Shaders: 0 errors");
        }

        // ------------------------------------------------------------------
        // Check 3: PlayerMotor Grounding & Eye-Height Clearance
        // ------------------------------------------------------------------

        private static void CheckPlayer(LevelAuditResult result)
        {
            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(FindObjectsInactive.Exclude);
            if (!player)
            {
                result.Failures.Add("PlayerMotor: missing (active PlayerMotor not found).");
                return;
            }

            Vector3 pos = player.transform.position;
            HealthComponent hp = player.GetComponent<HealthComponent>();
            string hpStr = hp ? hp.MaxHealth.ToString("F0", CultureInfo.InvariantCulture) : "N/A";
            result.Notes.Add($"Player: pos=({pos.x:F2}, {pos.y:F2}, {pos.z:F2}), maxHealth={hpStr}");

            // Grounded check: raycast downward <= 1.5m below player feet (start 0.35m above feet to handle flush colliders)
            const float startOffset = 0.35f;
            const float maxGroundDist = 1.5f;
            Vector3 downOrigin = pos + Vector3.up * startOffset;
            RaycastHit[] downHits = Physics.RaycastAll(downOrigin, Vector3.down, startOffset + maxGroundDist, ~0, QueryTriggerInteraction.Ignore);

            bool foundGround = false;
            float bestGroundDist = float.MaxValue;
            string groundName = string.Empty;

            foreach (RaycastHit hit in downHits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(player.transform))
                    continue;
                if (hit.distance < bestGroundDist)
                {
                    bestGroundDist = hit.distance;
                    groundName = hit.collider.name;
                    foundGround = true;
                }
            }

            if (!foundGround)
            {
                result.Failures.Add($"Player Grounded: FAIL (no solid ground within {maxGroundDist:F1}m below feet at {pos})");
            }
            else
            {
                float belowFeet = pos.y - (downOrigin.y - bestGroundDist);
                if (belowFeet > maxGroundDist)
                    result.Failures.Add($"Player Grounded: FAIL (ground '{groundName}' is {belowFeet:F2}m below feet > {maxGroundDist:F1}m)");
                else
                    result.Notes.Add($"Player Grounded: OK (ground='{groundName}', deltaY={belowFeet:F2}m)");
            }

            // Eye-height forward clearance check within 2.5m (ignore triggers & player colliders)
            const float eyeHeight = 1.6f;
            const float forwardCheckDist = 2.5f;
            Vector3 eyeOrigin = pos + Vector3.up * eyeHeight;
            Vector3 forwardDir = player.transform.forward;
            RaycastHit[] fwdHits = Physics.RaycastAll(eyeOrigin, forwardDir, forwardCheckDist, ~0, QueryTriggerInteraction.Ignore);

            bool blocked = false;
            float closestBlockDist = float.MaxValue;
            string blockerPath = string.Empty;

            foreach (RaycastHit hit in fwdHits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(player.transform))
                    continue;
                if (hit.distance < closestBlockDist)
                {
                    closestBlockDist = hit.distance;
                    blockerPath = GetHierarchyPath(hit.collider.transform);
                    blocked = true;
                }
            }

            if (blocked)
                result.Failures.Add($"Player Sightline: BLOCKED at eye height ({closestBlockDist:F2}m <= {forwardCheckDist:F1}m) by '{blockerPath}'");
            else
                result.Notes.Add($"Player Sightline: CLEAR (> {forwardCheckDist:F1}m ahead at eye height)");
        }

        // ------------------------------------------------------------------
        // Check 4: Mission Systems & Target Counts
        // ------------------------------------------------------------------

        private static void CheckMissionSetup(LevelSpec spec, LevelAuditResult result)
        {
            MissionManager mission = UnityEngine.Object.FindAnyObjectByType<MissionManager>(FindObjectsInactive.Exclude);
            MissionSequenceController sequence = UnityEngine.Object.FindAnyObjectByType<MissionSequenceController>(FindObjectsInactive.Exclude);
            MissionPresentationController presentation = UnityEngine.Object.FindAnyObjectByType<MissionPresentationController>(FindObjectsInactive.Exclude);

            if (!mission) result.Failures.Add("MissionManager: missing");
            if (!sequence) result.Failures.Add("MissionSequenceController: missing");
            if (!presentation) result.Failures.Add("MissionPresentationController: missing");

            int phaseCount = sequence && sequence.Phases != null ? sequence.Phases.Length : 0;
            if (sequence)
            {
                if (phaseCount <= 0)
                    result.Failures.Add("MissionSequenceController: phase count == 0");
                else
                    result.Notes.Add($"Mission Phases: {phaseCount}");
            }

            if (mission)
            {
                int totalTargets = ComputeEditModeTotalTargets(mission, out int discovered, out int overrideCount);
                if (spec.ExpectedTargets.HasValue)
                {
                    if (totalTargets != spec.ExpectedTargets.Value)
                    {
                        result.Failures.Add(
                            $"TotalTargets: {totalTargets} (expected {spec.ExpectedTargets.Value}; discovered={discovered}, override={overrideCount})");
                    }
                    else
                    {
                        result.Notes.Add(
                            $"TotalTargets: {totalTargets} == expected {spec.ExpectedTargets.Value} (discovered={discovered}, override={overrideCount})");
                    }
                }
                else
                {
                    // L01: log target count (require > 0 as sanity check)
                    if (totalTargets <= 0)
                        result.Failures.Add($"TotalTargets: {totalTargets} (expected > 0; discovered={discovered}, override={overrideCount})");
                    else
                        result.Notes.Add($"TotalTargets: {totalTargets} (logged; discovered={discovered}, override={overrideCount})");
                }
            }
        }

        /// <summary>
        /// Mirrors MissionManager.DiscoverTargets() in EditMode (since Awake has not run).
        /// </summary>
        private static int ComputeEditModeTotalTargets(MissionManager mission, out int discovered, out int overrideCount)
        {
            bool stagedHangar = mission.UseStagedHangarMission &&
                UnityEngine.Object.FindAnyObjectByType<HangarCaptureZone>(FindObjectsInactive.Exclude) != null;

            var uniqueTargets = new HashSet<IMissionTarget>();
            MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Exclude);

            foreach (MonoBehaviour mb in behaviours)
            {
                if (mb is IMissionTarget target)
                {
                    if (stagedHangar && mb is EnemySoldierAI)
                        continue;
                    uniqueTargets.Add(target);
                }
            }

            discovered = uniqueTargets.Count;
            overrideCount = mission.Config ? mission.Config.targetCountOverride : 0;
            return discovered > 0 ? discovered : Mathf.Max(0, overrideCount);
        }

        // ------------------------------------------------------------------
        // Check 5: Infantry NavMesh & L08 Breach Paths
        // ------------------------------------------------------------------

        private static void CheckInfantryNavMesh(LevelSpec spec, LevelAuditResult result)
        {
            NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
            int vertCount = tri.vertices != null ? tri.vertices.Length : 0;
            if (vertCount <= 0)
                result.Failures.Add("NavMesh: triangulation has 0 vertices (unbaked or empty).");
            else
                result.Notes.Add($"NavMesh: {vertCount} vertices");

            EnemySoldierAI[] activeSoldiers = UnityEngine.Object.FindObjectsByType<EnemySoldierAI>(
                FindObjectsInactive.Exclude);
            EnemySoldierAI[] allSoldiers = UnityEngine.Object.FindObjectsByType<EnemySoldierAI>(
                FindObjectsInactive.Include);

            const float maxNavSampleDist = 1.2f;
            int offNavCount = 0;
            var offNavSamples = new List<string>(10);

            foreach (EnemySoldierAI soldier in activeSoldiers)
            {
                if (!soldier) continue;
                Vector3 sp = soldier.transform.position;
                if (!NavMesh.SamplePosition(sp, out _, maxNavSampleDist, NavMesh.AllAreas))
                {
                    offNavCount++;
                    if (offNavSamples.Count < 10)
                        offNavSamples.Add($"{soldier.name}@({sp.x:F1},{sp.y:F1},{sp.z:F1})");
                }
            }

            if (offNavCount > 0)
                result.Failures.Add($"EnemySoldierAI off-NavMesh (> {maxNavSampleDist:F1}m): {offNavCount}/{activeSoldiers.Length} [{string.Join(", ", offNavSamples)}]");
            else
                result.Notes.Add($"EnemySoldierAI on-NavMesh: {activeSoldiers.Length}/{activeSoldiers.Length} active (total incl. inactive={allSoldiers.Length})");

            if (spec.IsL08Hangar)
            {
                VerifyL08NavPath("Center", new Vector3(0f, 0f, -11f), new Vector3(0f, 0f, 32f), result);
                VerifyL08NavPath("WestBreach", new Vector3(-16f, 0f, 24f), new Vector3(0f, 0f, 24f), result);
                VerifyL08NavPath("EastBreach", new Vector3(16f, 0f, 24f), new Vector3(0f, 0f, 24f), result);
            }
        }

        private static void VerifyL08NavPath(string label, Vector3 from, Vector3 to, LevelAuditResult result)
        {
            if (!NavMesh.SamplePosition(from, out NavMeshHit fromHit, 2.0f, NavMesh.AllAreas))
            {
                result.Failures.Add($"L08 NavPath [{label}]: start {from} not on NavMesh (within 2.0m)");
                return;
            }
            if (!NavMesh.SamplePosition(to, out NavMeshHit toHit, 2.0f, NavMesh.AllAreas))
            {
                result.Failures.Add($"L08 NavPath [{label}]: end {to} not on NavMesh (within 2.0m)");
                return;
            }

            var path = new NavMeshPath();
            bool calcOk = NavMesh.CalculatePath(fromHit.position, toHit.position, NavMesh.AllAreas, path);
            if (!calcOk || path.status != NavMeshPathStatus.PathComplete)
            {
                result.Failures.Add($"L08 NavPath [{label}] {from}->{to}: status={path.status} (expected PathComplete)");
            }
            else
            {
                result.Notes.Add($"L08 NavPath [{label}] {from}->{to}: PathComplete ({path.corners.Length} corners)");
            }
        }

        // ------------------------------------------------------------------
        // Check 6: Convoy Spline Ground Deviation
        // ------------------------------------------------------------------

        private static void CheckConvoySpline(LevelAuditResult result)
        {
            SplineContainer container = FindConvoySplineContainer();
            if (!container || container.Spline == null || container.Spline.Count < 2)
            {
                result.Failures.Add("ConvoySpline: ConvoySpline / GroundConvoySpline SplineContainer missing or < 2 knots.");
                return;
            }

            const int sampleCount = 25;
            const float maxAllowedDeviation = 2.5f;
            float maxDeviation = 0f;
            int missingGroundSamples = 0;
            int exceedCount = 0;
            var worstSamples = new List<string>(5);

            for (int i = 0; i < sampleCount; i++)
            {
                float t = sampleCount > 1 ? (float)i / (sampleCount - 1) : 0f;
                Vector3 p = container.EvaluatePosition(t);

                if (!TryFindGroundBeneathSpline(p, out float groundY))
                {
                    missingGroundSamples++;
                    if (worstSamples.Count < 5)
                        worstSamples.Add($"t={t:F2}@({p.x:F1},{p.y:F1},{p.z:F1}):no-ground");
                    continue;
                }

                float dev = Mathf.Abs(p.y - groundY);
                if (dev > maxDeviation)
                    maxDeviation = dev;

                if (dev > maxAllowedDeviation)
                {
                    exceedCount++;
                    if (worstSamples.Count < 5)
                        worstSamples.Add($"t={t:F2}@({p.x:F1},{p.y:F1},{p.z:F1}):dev={dev:F2}m(gY={groundY:F1})");
                }
            }

            if (missingGroundSamples > 0 || exceedCount > 0)
            {
                result.Failures.Add(
                    $"ConvoySpline '{container.name}': maxDev={maxDeviation:F2}m (> {maxAllowedDeviation:F1}m), exceed={exceedCount}, noGround={missingGroundSamples} [{string.Join(", ", worstSamples)}]");
            }
            else
            {
                result.Notes.Add(
                    $"ConvoySpline '{container.name}': OK ({sampleCount} samples, maxDev={maxDeviation:F2}m <= {maxAllowedDeviation:F1}m)");
            }
        }

        private static SplineContainer FindConvoySplineContainer()
        {
            GameObject go = GameObject.Find("ConvoySpline") ?? GameObject.Find("GroundConvoySpline");
            if (go && go.TryGetComponent(out SplineContainer direct))
                return direct;

            SplineContainer[] all = UnityEngine.Object.FindObjectsByType<SplineContainer>(
                FindObjectsInactive.Exclude);

            foreach (SplineContainer sc in all)
            {
                if (sc && sc.name.IndexOf("Convoy", StringComparison.OrdinalIgnoreCase) >= 0)
                    return sc;
            }
            return all.Length > 0 ? all[0] : null;
        }

        private static bool TryFindGroundBeneathSpline(Vector3 samplePos, out float groundY)
        {
            const float overheadTolerance = 3.5f;
            Vector3 rayOrigin = new Vector3(samplePos.x, samplePos.y + 40f, samplePos.z);
            RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore);

            bool foundBelowOrNear = false;
            float highestBelowOrNearY = float.MinValue;

            bool foundAbove = false;
            float lowestAboveY = float.MaxValue;

            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider) continue;
                Transform tr = hit.collider.transform;
                // Ignore vehicles and actors so we measure actual road/terrain height
                if (tr.GetComponentInParent<ConvoyVehicle>() != null ||
                    tr.GetComponentInParent<PlayerMotor>() != null ||
                    tr.GetComponentInParent<EnemySoldierAI>() != null)
                {
                    continue;
                }

                float hy = hit.point.y;
                if (hy <= samplePos.y + overheadTolerance)
                {
                    if (!foundBelowOrNear || hy > highestBelowOrNearY)
                    {
                        highestBelowOrNearY = hy;
                        foundBelowOrNear = true;
                    }
                }
                else
                {
                    if (!foundAbove || hy < lowestAboveY)
                    {
                        lowestAboveY = hy;
                        foundAbove = true;
                    }
                }
            }

            if (foundBelowOrNear)
            {
                groundY = highestBelowOrNearY;
                return true;
            }
            if (foundAbove)
            {
                // Spline is buried beneath terrain; return surface above so deviation check flags it
                groundY = lowestAboveY;
                return true;
            }

            groundY = 0f;
            return false;
        }

        // ------------------------------------------------------------------
        // Check 7: L05 Bixi Anti-Air WatchtowerSentry Envelope
        // ------------------------------------------------------------------

        private static void CheckL05BixiEnvelope(LevelAuditResult result)
        {
            EmplacementWeapon turret = UnityEngine.Object.FindAnyObjectByType<EmplacementWeapon>(FindObjectsInactive.Exclude);
            if (!turret)
            {
                result.Failures.Add("L05 Bixi: active EmplacementWeapon not found.");
                return;
            }

            WatchtowerSentry[] sentries = UnityEngine.Object.FindObjectsByType<WatchtowerSentry>(
                FindObjectsInactive.Exclude);

            if (sentries.Length == 0)
            {
                result.Warnings.Add("L05 Bixi: 0 active WatchtowerSentry instances found.");
                return;
            }

            Vector3 sightOrigin = turret.transform.position + Vector3.up * 1.5f;
            int outsideCount = 0;

            foreach (WatchtowerSentry sentry in sentries)
            {
                if (!sentry) continue;
                Vector3 targetPos = sentry.transform.position + Vector3.up * 1.0f;
                Vector3 localDir = turret.transform.InverseTransformPoint(targetPos) -
                                   turret.transform.InverseTransformPoint(sightOrigin);
                float horizDist = new Vector2(localDir.x, localDir.z).magnitude;
                float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                float pitch = Mathf.Atan2(localDir.y, Mathf.Max(0.01f, horizDist)) * Mathf.Rad2Deg;

                bool inEnvelope = yaw >= turret.MinYaw && yaw <= turret.MaxYaw &&
                                  pitch >= turret.MinPitch && pitch <= turret.MaxPitch;

                string info = $"{sentry.name} (dist={horizDist:F1}m, yaw={yaw:F1}°, pitch={pitch:F1}° vs yaw=[{turret.MinYaw:F0},{turret.MaxYaw:F0}] pitch=[{turret.MinPitch:F0},{turret.MaxPitch:F0}])";
                if (!inEnvelope)
                {
                    outsideCount++;
                    result.Failures.Add("L05 Bixi Sentry OUTSIDE envelope: " + info);
                }
                else
                {
                    result.Notes.Add("L05 Bixi Sentry IN envelope: " + info);
                }
            }

            if (outsideCount == 0)
                result.Notes.Add($"L05 Bixi Envelope: ALL {sentries.Length}/{sentries.Length} WatchtowerSentries inside firing envelope.");
        }

        // ------------------------------------------------------------------
        // Check 8: Scene Metrics & Build Settings
        // ------------------------------------------------------------------

        private static void CollectSceneMetrics(
            List<Transform> allTransforms,
            int activeRenderers,
            int totalRenderers,
            LevelAuditResult result)
        {
            int realtimeShadowedLights = 0;
            int realtimeUnshadowedLights = 0;
            int bakedLights = 0;
            int activeColliders = 0;
            int totalColliders = 0;
            int batchingStaticCount = 0;
            int occluderStaticCount = 0;

            foreach (Transform t in allTransforms)
            {
                if (!t) continue;
                GameObject go = t.gameObject;

                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0)
                    batchingStaticCount++;
                if ((flags & StaticEditorFlags.OccluderStatic) != 0)
                    occluderStaticCount++;

                Collider[] cols = go.GetComponents<Collider>();
                foreach (Collider col in cols)
                {
                    if (!col) continue;
                    totalColliders++;
                    if (col.enabled && go.activeInHierarchy)
                        activeColliders++;
                }

                Light light = go.GetComponent<Light>();
                if (light && light.enabled && go.activeInHierarchy)
                {
                    if (light.lightmapBakeType == LightmapBakeType.Baked)
                    {
                        bakedLights++;
                    }
                    else if (light.shadows != LightShadows.None)
                    {
                        realtimeShadowedLights++;
                    }
                    else
                    {
                        realtimeUnshadowedLights++;
                    }
                }
            }

            result.Notes.Add(
                $"Metrics: RealtimeLights(shadowed={realtimeShadowedLights}, unshadowed={realtimeUnshadowedLights}, baked={bakedLights}), " +
                $"Renderers(active={activeRenderers}, total={totalRenderers}), " +
                $"Colliders(active={activeColliders}, total={totalColliders}), " +
                $"StaticFlags(BatchingStatic={batchingStaticCount}, OccluderStatic={occluderStaticCount})");
        }

        private static List<string> VerifyBuildSettings()
        {
            var errors = new List<string>();
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

            var enabledNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (EditorBuildSettingsScene s in scenes)
            {
                if (s != null && s.enabled && !string.IsNullOrEmpty(s.path))
                {
                    string name = Path.GetFileNameWithoutExtension(s.path);
                    enabledNames.Add(name);
                }
            }

            if (!enabledNames.Contains(MainMenuSceneName))
                errors.Add($"Missing or disabled in BuildSettings: {MainMenuSceneName}");

            foreach (LevelSpec spec in Levels)
            {
                if (!enabledNames.Contains(spec.SceneName))
                    errors.Add($"Missing or disabled in BuildSettings: {spec.SceneName} ({spec.Id})");
            }

            return errors;
        }

        // ------------------------------------------------------------------
        // Report Writer & Helpers
        // ------------------------------------------------------------------

        private static void WriteReport(
            List<RebuildRecord> rebuildRecords,
            List<string> buildSettingsErrors,
            List<LevelAuditResult> results,
            int passedCount)
        {
            var sb = new StringBuilder(4096);
            sb.AppendLine("======================================================================");
            sb.AppendLine("MOBILE TACTICAL FPS - LEVEL DESIGN MASTER AUDIT REPORT");
            sb.AppendLine($"Timestamp (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z");
            sb.AppendLine($"Unity Version  : {Application.unityVersion}");
            sb.AppendLine("======================================================================");
            sb.AppendLine();

            if (rebuildRecords != null && rebuildRecords.Count > 0)
            {
                sb.AppendLine("--- REBUILD SUMMARY ---");
                foreach (RebuildRecord r in rebuildRecords)
                {
                    string status = r.Skipped ? "WARN" : (r.Succeeded ? "OK" : "FAIL");
                    sb.AppendLine($"  [{status}] {r.LevelId}: {r.Message}");
                }
                sb.AppendLine();
            }

            sb.AppendLine("--- BUILD SETTINGS ---");
            if (buildSettingsErrors.Count == 0)
            {
                sb.AppendLine($"  [PASS] MainMenu + all {Levels.Length} playable scenes present and enabled in EditorBuildSettings.");
            }
            else
            {
                sb.AppendLine($"  [FAIL] {buildSettingsErrors.Count} BuildSettings issue(s):");
                foreach (string err in buildSettingsErrors)
                    sb.AppendLine("    - " + err);
            }
            sb.AppendLine();

            sb.AppendLine("--- PER-LEVEL AUDIT ---");
            foreach (LevelAuditResult res in results)
            {
                string verdict = res.Passed ? "PASS" : "FAIL";
                sb.AppendLine($"[{verdict}] {res.Spec.Id} ({res.Spec.SceneName})");

                foreach (string fail in res.Failures)
                    sb.AppendLine("  FAIL: " + fail);
                foreach (string warn in res.Warnings)
                    sb.AppendLine("  WARN: " + warn);
                foreach (string note in res.Notes)
                    sb.AppendLine("  INFO: " + note);

                sb.AppendLine();
            }

            sb.AppendLine("======================================================================");
            sb.AppendLine($"SUMMARY: {passedCount}/{Levels.Length} PASS");
            sb.AppendLine("======================================================================");

            string dir = Path.GetDirectoryName(ReportPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(ReportPath, sb.ToString(), new UTF8Encoding(false));
        }

        private static string GetHierarchyPath(Transform t)
        {
            if (!t) return "<null>";
            var stack = new Stack<string>();
            Transform cur = t;
            while (cur != null)
            {
                stack.Push(cur.name);
                cur = cur.parent;
            }
            return string.Join("/", stack);
        }
    }
}
#endif
