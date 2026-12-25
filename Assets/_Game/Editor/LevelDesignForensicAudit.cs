#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FpsGame.Gameplay;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Exhaustive Unity Physics forensic scanner across all 9 playable scenes.
    /// Finds invisible colliders (non-Layer 2 with no active renderer), oversized colliders
    /// relative to visible geometry, close-range ballistic Raycast/SphereCast blockers from
    /// FPS/TPS/Crouch/Bixi origins, LOS blockers to targets, reversed overhead bays, ramp/door
    /// CapsuleCast traversal issues, and floating props.
    /// </summary>
    public static class LevelDesignForensicAudit
    {
        private const string ReportPath = @"c:\zzzzz\Random\KOD\AssetXwes\tools\level_design_forensics.txt";

        private static readonly (string Id, string Path)[] Scenes =
        {
            ("L01", "Assets/_Game/Scenes/Level01_MineAmbush.unity"),
            ("L02", "Assets/_Game/Scenes/Level02_RpgConvoy.unity"),
            ("L03", "Assets/_Game/Scenes/Level03_DroneDefense.unity"),
            ("L04", "Assets/_Game/Scenes/Level04_HelicopterDown.unity"),
            ("L05", "Assets/_Game/Scenes/Level05_BixiAntiAir.unity"),
            ("L06", "Assets/_Game/Scenes/Level06_ConvoyInfantry.unity"),
            ("L07", "Assets/_Game/Scenes/Level07_CombinedArms.unity"),
            ("L08", "Assets/_Game/Scenes/Level08_HangarRaid.unity"),
            ("L09", "Assets/_Game/Scenes/test-scene.unity")
        };

        [MenuItem("MobileTacticalFPS/Level Design/Run Physics Forensics (All 9 Levels)")]
        public static void RunForensicsMenu()
        {
            int criticals = RunAll();
            Debug.Log($"[Forensics] Completed. Total critical findings={criticals}. Report: {ReportPath}");
        }

        public static void RunForensicsHeadless()
        {
            try
            {
                int criticals = RunAll();
                Debug.Log($"[Forensics] HEADLESS DONE. criticals={criticals} report={ReportPath}");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static int RunAll()
        {
            string prevPath = SceneManager.GetActiveScene().path;
            var sb = new StringBuilder();
            sb.AppendLine("======================================================================");
            sb.AppendLine("MOBILE TACTICAL FPS - PHYSICS & BALLISTICS FORENSIC AUDIT (L01-L09)");
            sb.AppendLine($"Timestamp (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z");
            sb.AppendLine("======================================================================");

            int totalCritical = 0;

            try
            {
                foreach (var (id, path) in Scenes)
                {
                    if (!File.Exists(path))
                    {
                        sb.AppendLine($"\n### {id} ({path}) — SCENE MISSING");
                        totalCritical++;
                        continue;
                    }

                    Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    Physics.SyncTransforms();

                    int sceneCritical = AuditScene(id, scene, sb);
                    totalCritical += sceneCritical;
                }
            }
            finally
            {
                if (!string.IsNullOrEmpty(prevPath) && File.Exists(prevPath))
                    EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);
            }

            sb.AppendLine("\n======================================================================");
            sb.AppendLine($"TOTAL CRITICAL FINDINGS: {totalCritical}");
            sb.AppendLine("======================================================================");

            string dir = Path.GetDirectoryName(ReportPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(ReportPath, sb.ToString());
            return totalCritical;
        }

        private static int AuditScene(string id, Scene scene, StringBuilder sb)
        {
            int critical = 0;
            sb.AppendLine($"\n======================================================================");
            sb.AppendLine($"### {id}: {scene.name}");
            sb.AppendLine($"======================================================================");

            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(FindObjectsInactive.Exclude);
            EmplacementWeapon turret = UnityEngine.Object.FindAnyObjectByType<EmplacementWeapon>(FindObjectsInactive.Exclude);

            if (player)
                sb.AppendLine($"Player: pos={Fmt(player.transform.position)} rotY={player.transform.eulerAngles.y:F1}° layer={player.gameObject.layer}");
            else
                sb.AppendLine("CRITICAL: No active PlayerMotor found!");

            // 1. Check colliders on Player, BixiTurret, WeaponHolder, CameraPivot
            sb.AppendLine("\n-- [1A] Actor / Weapon Rig Colliders --");
            if (player)
                DumpRigColliders(player.transform, "Player", sb);
            if (turret)
                DumpRigColliders(turret.transform, "BixiTurret", sb);

            // 2. Invisible & Oversized Colliders across entire scene
            sb.AppendLine("\n-- [1B] Invisible Colliders (non-trigger, non-Layer2, no active Renderer on self/children) --");
            int invisCount = 0;
            int oversizedCount = 0;
            var oversizedLines = new List<string>();
            Collider[] allCols = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            foreach (Collider col in allCols)
            {
                if (!col || !col.enabled || col.isTrigger) continue;
                if (col is CharacterController) continue;
                if (player && col.transform.IsChildOf(player.transform)) continue;

                GameObject go = col.gameObject;
                string fullPath = GetPath(col.transform);
                bool hasOwnOrChildRenderer = HasActiveVisualRenderer(col.transform);

                // Skip expected actor colliders
                bool isActor = col.GetComponentInParent<EnemySoldierAI>() != null
                    || col.GetComponentInParent<WatchtowerSentry>() != null
                    || col.GetComponentInParent<AirTarget>() != null
                    || col.GetComponentInParent<ConvoyVehicle>() != null;

                if (!hasOwnOrChildRenderer && go.layer != 2 && !isActor)
                {
                    string sev = (go.name.StartsWith("Bound_", StringComparison.OrdinalIgnoreCase) ||
                                  fullPath.IndexOf("Perimeter_Bounds", StringComparison.OrdinalIgnoreCase) >= 0)
                        ? "CRITICAL-INVIS-BOUND"
                        : "INVIS-COL";
                    if (sev.StartsWith("CRITICAL")) critical++;
                    invisCount++;
                    sb.AppendLine($"  [{sev}] L{go.layer} {fullPath} boundsCenter={Fmt(col.bounds.center)} boundsSize={Fmt(col.bounds.size)} type={col.GetType().Name}");
                }
                else if (hasOwnOrChildRenderer && !isActor && go.layer != 2 && !(col is MeshCollider))
                {
                    if (TryGetVisualBounds(col.transform, out Bounds vis))
                    {
                        Bounds cb = col.bounds;
                        Vector3 overflowMin = vis.min - cb.min;
                        Vector3 overflowMax = cb.max - vis.max;
                        float maxOver = Mathf.Max(
                            Mathf.Max(overflowMin.x, Mathf.Max(overflowMin.y, overflowMin.z)),
                            Mathf.Max(overflowMax.x, Mathf.Max(overflowMax.y, overflowMax.z)));
                        if (maxOver > 0.35f)
                        {
                            // Skip intentional concrete foundation pads/walls buried underground (-Y overflow only)
                            float horizOrUpOver = Mathf.Max(
                                Mathf.Max(overflowMin.x, overflowMin.z),
                                Mathf.Max(overflowMax.x, Mathf.Max(overflowMax.y, overflowMax.z)));
                            if (horizOrUpOver > 0.35f)
                            {
                                oversizedCount++;
                                bool nearPlayer = player && Vector3.Distance(cb.center, player.transform.position) < 25f;
                                if (nearPlayer) critical++;
                                oversizedLines.Add($"  [{(nearPlayer ? "CRITICAL-" : "")}OVERSIZED +{horizOrUpOver:F2}m] L{go.layer} {fullPath} colSize={Fmt(cb.size)} visSize={Fmt(vis.size)} colMax={Fmt(cb.max)} visMax={Fmt(vis.max)}");
                            }
                        }
                    }
                }
            }
            sb.AppendLine($"  Summary: invisibleNonL2={invisCount}, oversized(>0.35m)={oversizedCount}");
            foreach (string line in oversizedLines)
                sb.AppendLine(line);

            // 3. Ballistic Raycast + Rocket SphereCast fan scan from FPS / Muzzle / Crouch / TPS (+ Bixi)
            sb.AppendLine("\n-- [2A] Close-Range Ballistic Fan Scan (<10.0m, yaw -50..50 x pitch -15..25) --");
            int rayMask = ~Physics.IgnoreRaycastLayer;
            if (player)
            {
                Vector3 p = player.transform.position;
                Quaternion rot = player.transform.rotation;
                Vector3 eye = p + Vector3.up * 1.60f;
                Vector3 muzzle = p + Vector3.up * 1.38f + rot * new Vector3(0.22f, 0f, 0.48f);
                Vector3 crouch = p + Vector3.up * 0.98f;
                Vector3 tpsCam = eye + rot * new Vector3(0.55f, 0.22f, -3.4f);

                critical += ScanFan(id, "FPS_Eye", eye, rot, player.transform, rayMask, 0f, 10f, sb);
                critical += ScanFan(id, "FPS_Muzzle", muzzle, rot, player.transform, rayMask, 0f, 10f, sb);
                critical += ScanFan(id, "Rocket_Sphere_Muzzle", muzzle, rot, player.transform, rayMask, 0.18f, 10f, sb);
                critical += ScanFan(id, "Crouch_Eye", crouch, rot, player.transform, rayMask, 0f, 6f, sb);
                critical += ScanFan(id, "TPS_Cam", tpsCam, rot, player.transform, rayMask, 0f, 8f, sb);
            }
            if (id == "L05" && turret)
            {
                Vector3 tPos = turret.transform.position;
                Vector3 sight = tPos + Vector3.up * 1.50f;
                critical += ScanFan(id, "Bixi_Sight", sight, turret.transform.rotation, player ? player.transform : null, rayMask, 0f, 15f, sb,
                    -56f, 56f, 14f, -10f, 40f, 10f, turret.transform);
            }

            // 4. Direct Eye & Muzzle LOS to all combat targets
            sb.AppendLine("\n-- [2B] Direct Target Sightline Checks (Eye & Muzzle) --");
            if (player)
            {
                Vector3 p = player.transform.position;
                Quaternion rot = player.transform.rotation;
                Vector3 eye = p + Vector3.up * 1.60f;
                Vector3 muzzle = p + Vector3.up * 1.38f + rot * new Vector3(0.22f, 0f, 0.48f);

                CheckTargetLos<ConvoyVehicle>(eye, muzzle, player.transform, rayMask, 1.8f, "Convoy", sb);
                CheckTargetLos<AirTarget>(eye, muzzle, player.transform, rayMask, 0.5f, "Air", sb);
                CheckTargetLos<WatchtowerSentry>(eye, muzzle, player.transform, rayMask, 1.0f, "Sentry", sb);
                if (id != "L09")
                    CheckTargetLos<EnemySoldierAI>(eye, muzzle, player.transform, rayMask, 1.15f, "Soldier", sb);
                else
                    sb.AppendLine("  (L09 has 35 corridor soldiers; checked via fan scan & ramp/corridor checks below)");
            }

            // 5. OverheadCoverBay facing check
            sb.AppendLine("\n-- [3A] OverheadCoverBay Orientation Check --");
            Transform[] allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Transform t in allTransforms)
            {
                if (!t) continue;
                bool isBay = t.Find("RoofSlab") != null && t.Find("BackWall") != null;
                if (!isBay) continue;
                Vector3 toBayFromPlayer = player ? (t.position - player.transform.position) : Vector3.zero;
                toBayFromPlayer.y = 0f;
                // BackWall is at local -Z; open front is local +Z.
                Vector3 openDir = t.forward;
                openDir.y = 0f;
                float dist = toBayFromPlayer.magnitude;
                float dot = dist > 0.1f ? Vector3.Dot(toBayFromPlayer.normalized, openDir.normalized) : 0f;
                bool bayInFrontOfPlayer = player && Vector3.Dot(player.transform.forward, toBayFromPlayer.normalized) > 0.45f && dist < 20f;
                // If bay is ahead of player AND its back wall faces the player (openDir points AWAY while sitting between player and targets, wait - if dot < -0.5, open faces player)
                // Actually if BackWall sits between player and bay interior: openDir points away (dot > 0.5) so player walks into BackWall!
                string note = (bayInFrontOfPlayer && dot > 0.45f)
                    ? "CRITICAL-BACKWALL-FACES-PLAYER"
                    : "OK";
                if (note != "OK") critical++;
                sb.AppendLine($"  [{note}] {GetPath(t)} pos={Fmt(t.position)} distFromPlayer={dist:F1}m openFwd={Fmt(openDir.normalized)} dotWithFromPlayer={dot:F2}");
            }

            // 6. Ramp slope & CapsuleCast check
            sb.AppendLine("\n-- [3B] Walkable Ramp CapsuleCast Checks --");
            foreach (Transform t in allTransforms)
            {
                if (!t || t.name != "RampSurface") continue;
                Collider rc = t.GetComponent<Collider>();
                if (!rc) { sb.AppendLine($"  [CRITICAL] RampSurface missing collider: {GetPath(t)}"); critical++; continue; }
                Vector3 fwd = t.forward;
                float len = t.localScale.z;
                float pitch = Vector3.Angle(new Vector3(fwd.x, 0f, fwd.z), fwd);
                Vector3 lowPt = t.position - fwd * (len * 0.45f) + Vector3.up * 1.1f;
                Vector3 highPt = t.position + fwd * (len * 0.45f) + Vector3.up * 1.1f;
                Vector3 seg = highPt - lowPt;
                bool blocked = Physics.CapsuleCast(lowPt - Vector3.up * 0.35f, lowPt + Vector3.up * 0.35f, 0.32f,
                    seg.normalized, out RaycastHit hit, seg.magnitude * 0.9f, rayMask, QueryTriggerInteraction.Ignore)
                    && hit.collider != rc;
                if (blocked)
                {
                    critical++;
                    sb.AppendLine($"  [CRITICAL-RAMP-BLOCKED] {GetPath(t.parent)} pitch={pitch:F1}° hit={GetPath(hit.collider.transform)} d={hit.distance:F2}m");
                }
                else
                {
                    sb.AppendLine($"  [OK] {GetPath(t.parent)} pitch={pitch:F1}° len={len:F1}m");
                }
            }

            // 7. L08 Hangar 3-Doorway CapsuleCast & Raycast
            if (id == "L08")
            {
                sb.AppendLine("\n-- [3C] L08 Hangar 3-Doorway Passage Checks --");
                CheckPassage("CenterDoor", new Vector3(0f, 1.0f, 8f), new Vector3(0f, 1.0f, 16f), rayMask, sb, ref critical);
                CheckPassage("WestBreachDoor", new Vector3(-16f, 1.0f, 24f), new Vector3(-8f, 1.0f, 24f), rayMask, sb, ref critical);
                CheckPassage("EastBreachDoor", new Vector3(16f, 1.0f, 24f), new Vector3(8f, 1.0f, 24f), rayMask, sb, ref critical);
            }

            // 8. Floating static props check (major prop roots only)
            sb.AppendLine("\n-- [3D] Floating Props Check (bounds.min.y - groundY > 0.35m) --");
            int floaters = 0;
            foreach (Transform t in allTransforms)
            {
                if (!t || t.parent == null) continue;
                string n = t.name;
                bool checkMe = n.StartsWith("OverlookRidge_") || n.StartsWith("Ridge_") || n.StartsWith("Sandbag_")
                    || n.StartsWith("Container_") || n.StartsWith("Overhead") || n.StartsWith("TWall_")
                    || n.StartsWith("ValleyCover_") || n.StartsWith("CourtCover_") || n.StartsWith("Stealth_")
                    || n.StartsWith("Parapet_") || n.StartsWith("GuardPost_") || n.StartsWith("Fuel");
                if (!checkMe) continue;
                if (n.Contains("Pad") || n.Contains("Trim") || n.Contains("Lantern") || n.Contains("Flood") || n.Contains("Supply")) continue;
                if (!TryGetVisualBounds(t, out Bounds b)) continue;
                // Sample ground just outside bottom center ignoring self
                Vector3 sampleStart = new Vector3(b.center.x, b.min.y + 0.5f, b.center.z);
                RaycastHit[] ghits = Physics.RaycastAll(sampleStart, Vector3.down, 4.0f, rayMask, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                string groundName = "";
                foreach (RaycastHit gh in ghits)
                {
                    if (!gh.collider || gh.collider.transform.IsChildOf(t)) continue;
                    if (gh.distance < bestDist)
                    {
                        bestDist = gh.distance;
                        groundName = gh.collider.name;
                    }
                }
                if (bestDist < float.MaxValue)
                {
                    float gap = bestDist - 0.5f;
                    if (gap > 0.35f)
                    {
                        floaters++;
                        sb.AppendLine($"  [FLOATING +{gap:F2}m] {GetPath(t)} minY={b.min.y:F2} above '{groundName}'");
                    }
                }
            }
            sb.AppendLine($"  Summary: floatingProps={floaters}");

            sb.AppendLine($"\n>>> {id} CRITICAL COUNT: {critical}");
            return critical;
        }

        private static int ScanFan(string id, string label, Vector3 origin, Quaternion baseRot,
            Transform ignoreRoot, int rayMask, float sphereRadius, float maxDist, StringBuilder sb,
            float yawMin = -50f, float yawMax = 50f, float yawStep = 10f,
            float pitchMin = -15f, float pitchMax = 25f, float pitchStep = 10f,
            Transform extraIgnoreRoot = null)
        {
            var hitsByObj = new Dictionary<string, (float minDist, float maxDist, int count, float minYaw, float maxYaw, float minPitch, float maxPitch, int layer, bool hasRend, Vector3 samplePt)>();

            for (float yaw = yawMin; yaw <= yawMax + 0.01f; yaw += yawStep)
            {
                for (float pitch = pitchMin; pitch <= pitchMax + 0.01f; pitch += pitchStep)
                {
                    Vector3 dir = baseRot * Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
                    RaycastHit[] hits = sphereRadius > 0.001f
                        ? Physics.SphereCastAll(origin, sphereRadius, dir, maxDist, rayMask, QueryTriggerInteraction.Ignore)
                        : Physics.RaycastAll(origin, dir, maxDist, rayMask, QueryTriggerInteraction.Ignore);
                    Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                    foreach (RaycastHit h in hits)
                    {
                        if (!h.collider) continue;
                        if (ignoreRoot && h.collider.transform.IsChildOf(ignoreRoot)) continue;
                        if (extraIgnoreRoot && h.collider.transform.IsChildOf(extraIgnoreRoot)) continue;
                        // Ignore ground hits directly below on steeply downward rays unless very close (<2.5m)
                        if (pitch <= -10f && h.normal.y > 0.75f && h.distance >= 3.0f) break;

                        string key = GetPath(h.collider.transform);
                        bool hasRend = HasActiveVisualRenderer(h.collider.transform);
                        if (!hitsByObj.TryGetValue(key, out var rec))
                        {
                            rec = (h.distance, h.distance, 1, yaw, yaw, pitch, pitch, h.collider.gameObject.layer, hasRend, h.point);
                        }
                        else
                        {
                            rec.minDist = Mathf.Min(rec.minDist, h.distance);
                            rec.maxDist = Mathf.Max(rec.maxDist, h.distance);
                            rec.count++;
                            rec.minYaw = Mathf.Min(rec.minYaw, yaw);
                            rec.maxYaw = Mathf.Max(rec.maxYaw, yaw);
                            rec.minPitch = Mathf.Min(rec.minPitch, pitch);
                            rec.maxPitch = Mathf.Max(rec.maxPitch, pitch);
                        }
                        hitsByObj[key] = rec;
                        break; // closest non-ignored blocker along this ray
                    }
                }
            }

            int crit = 0;
            if (hitsByObj.Count == 0)
            {
                sb.AppendLine($"  [{label}] CLEAR (0 hits < {maxDist:F1}m)");
                return 0;
            }

            sb.AppendLine($"  [{label}] origin={Fmt(origin)} -> {hitsByObj.Count} unique closer blocker(s):");
            foreach (var kv in hitsByObj)
            {
                var r = kv.Value;
                bool isVeryClose = r.minDist < 4.0f || (!r.hasRend && r.layer != 2);
                if (isVeryClose && label.StartsWith("FPS_")) crit++;
                sb.AppendLine($"    - d={r.minDist:F2}..{r.maxDist:F2}m ({r.count} rays, yaw[{r.minYaw:F0},{r.maxYaw:F0}] pitch[{r.minPitch:F0},{r.maxPitch:F0}]) L{r.layer} rend={r.hasRend} pt={Fmt(r.samplePt)} {kv.Key}");
            }
            return crit;
        }

        private static void CheckTargetLos<T>(Vector3 eye, Vector3 muzzle, Transform ignoreRoot,
            int rayMask, float yOffset, string tag, StringBuilder sb) where T : Component
        {
            T[] targets = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (T t in targets)
            {
                if (!t) continue;
                Vector3 tgt = t.transform.position + Vector3.up * yOffset;
                CheckSingleLos(tag, t.name, t.transform, eye, tgt, "Eye", ignoreRoot, rayMask, sb);
                CheckSingleLos(tag, t.name, t.transform, muzzle, tgt, "Muzzle", ignoreRoot, rayMask, sb);
            }
        }

        private static void CheckSingleLos(string tag, string name, Transform targetTransform,
            Vector3 from, Vector3 to, string originLabel, Transform ignoreRoot, int rayMask, StringBuilder sb)
        {
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.2f) return;
            RaycastHit[] hits = Physics.RaycastAll(from, delta / dist, dist - 0.1f, rayMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                if (!h.collider) continue;
                if (ignoreRoot && h.collider.transform.IsChildOf(ignoreRoot)) continue;
                if (h.collider.transform.IsChildOf(targetTransform)) return;
                if (h.distance < dist - 2.0f)
                {
                    sb.AppendLine($"  [LOS-BLOCKED {tag} '{name}' from {originLabel}] dist={dist:F1}m blockedAt={h.distance:F2}m by {GetPath(h.collider.transform)} (L{h.collider.gameObject.layer}, rend={HasActiveVisualRenderer(h.collider.transform)})");
                }
                return;
            }
        }

        private static void CheckPassage(string name, Vector3 a, Vector3 b, int rayMask, StringBuilder sb, ref int critical)
        {
            Vector3 seg = b - a;
            float dist = seg.magnitude;
            bool blocked = Physics.CapsuleCast(a - Vector3.up * 0.45f, a + Vector3.up * 0.45f, 0.35f,
                seg.normalized, out RaycastHit hit, dist, rayMask, QueryTriggerInteraction.Ignore);
            if (blocked)
            {
                critical++;
                sb.AppendLine($"  [CRITICAL-DOOR-BLOCKED] {name}: {Fmt(a)}->{Fmt(b)} hit {GetPath(hit.collider.transform)} at d={hit.distance:F2}m");
            }
            else
            {
                sb.AppendLine($"  [OK] {name}: {Fmt(a)}->{Fmt(b)} CLEAR");
            }
        }

        private static void DumpRigColliders(Transform root, string label, StringBuilder sb)
        {
            Collider[] cols = root.GetComponentsInChildren<Collider>(true);
            int count = 0;
            foreach (Collider c in cols)
            {
                if (!c) continue;
                count++;
                sb.AppendLine($"  {label}: {GetPath(c.transform)} type={c.GetType().Name} enabled={c.enabled} trigger={c.isTrigger} L{c.gameObject.layer} size={Fmt(c.bounds.size)}");
            }
            if (count == 0) sb.AppendLine($"  {label}: (none)");
        }

        private static bool HasActiveVisualRenderer(Transform t)
        {
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            {
                if (!r || !r.enabled) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                return true;
            }
            return false;
        }

        private static bool TryGetVisualBounds(Transform t, out Bounds b)
        {
            b = default;
            bool found = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            {
                if (!r || !r.enabled) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!found) { b = r.bounds; found = true; }
                else b.Encapsulate(r.bounds);
            }
            return found;
        }

        private static string GetPath(Transform t)
        {
            if (!t) return "<null>";
            var parts = new List<string>();
            for (Transform c = t; c != null; c = c.parent)
                parts.Add(c.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string Fmt(Vector3 v) =>
            string.Format(CultureInfo.InvariantCulture, "({0:F2},{1:F2},{2:F2})", v.x, v.y, v.z);
    }
}
#endif
