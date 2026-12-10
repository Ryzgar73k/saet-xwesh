using System.Collections.Generic;
using UnityEngine;

namespace FpsGame.Gameplay
{
    /// <summary>
    /// Ordered waypoint path for convoy vehicles. Assign the waypoint transforms
    /// manually in the Inspector or leave the list empty and let the component
    /// collect its direct children in sibling order on Awake.
    /// </summary>
    [DisallowMultipleComponent]
    public class ConvoyWaypointPath : MonoBehaviour
    {
        [Header("Waypoints")]
        [Tooltip("Waypoints in driving order. If empty, direct children are used instead.")]
        [SerializeField] private List<Transform> waypoints = new List<Transform>();

        [Header("Authoring")]
        [Tooltip("When the list is empty, collect direct children (top to bottom) as waypoints on Awake.")]
        [SerializeField] private bool autoCollectChildren = true;

        [Tooltip("Draw the closing segment between the last and first waypoint in the Scene view.")]
        [SerializeField] private bool closeLoopInGizmos = true;

        public IReadOnlyList<Transform> Waypoints => waypoints;
        public int Count => waypoints != null ? waypoints.Count : 0;
        public bool IsValid => Count > 0;

        private void Awake()
        {
            CollectChildrenIfNeeded();
        }

        /// <summary>
        /// Drops missing entries and, when the list is empty, collects the direct
        /// children of this object as the waypoint sequence.
        /// </summary>
        public void CollectChildrenIfNeeded()
        {
            if (waypoints == null)
                waypoints = new List<Transform>();

            for (int i = waypoints.Count - 1; i >= 0; i--)
            {
                if (!waypoints[i])
                    waypoints.RemoveAt(i);
            }

            if (!autoCollectChildren || waypoints.Count > 0)
                return;

            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child)
                    waypoints.Add(child);
            }
        }

        /// <summary>Returns the waypoint at <paramref name="index"/>, wrapping around the list.</summary>
        public Transform GetWaypoint(int index)
        {
            if (Count == 0)
                return null;

            return waypoints[WrapIndex(index)];
        }

        /// <summary>Returns the world position of the waypoint at <paramref name="index"/>.</summary>
        public Vector3 GetWaypointPosition(int index)
        {
            Transform waypoint = GetWaypoint(index);
            return waypoint ? waypoint.position : Vector3.zero;
        }

        /// <summary>Wraps any index into the valid waypoint range.</summary>
        public int WrapIndex(int index)
        {
            int count = Count;
            if (count == 0)
                return 0;

            int wrapped = index % count;
            return wrapped < 0 ? wrapped + count : wrapped;
        }

        /// <summary>
        /// Converts normalized progress (0-1) to a waypoint index. Used by
        /// <see cref="ConvoyVehicle.startProgressOffset"/> to spread vehicles out.
        /// </summary>
        public int GetIndexAtNormalizedProgress(float normalizedProgress)
        {
            int count = Count;
            if (count == 0)
                return 0;

            float clamped = Mathf.Clamp01(normalizedProgress);
            int index = Mathf.FloorToInt(clamped * count);
            return Mathf.Clamp(index, 0, count - 1);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            List<Transform> points = Application.isPlaying ? new List<Transform>(waypoints) : CollectGizmoWaypoints();
            if (points == null || points.Count == 0)
                return;

            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);
            for (int i = 0; i < points.Count; i++)
            {
                if (!points[i])
                    continue;

                Gizmos.DrawWireSphere(points[i].position, 0.4f);
            }

            for (int i = 0; i < points.Count - 1; i++)
            {
                if (!points[i] || !points[i + 1])
                    continue;

                Gizmos.DrawLine(points[i].position, points[i + 1].position);
                DrawDirectionArrow(points[i].position, points[i + 1].position);
            }

            if (closeLoopInGizmos && points.Count > 2 && points[0] && points[points.Count - 1])
            {
                Gizmos.DrawLine(points[points.Count - 1].position, points[0].position);
                DrawDirectionArrow(points[points.Count - 1].position, points[0].position);
            }
        }

        private List<Transform> CollectGizmoWaypoints()
        {
            List<Transform> points = new List<Transform>();
            if (waypoints != null)
            {
                foreach (Transform waypoint in waypoints)
                {
                    if (waypoint)
                        points.Add(waypoint);
                }
            }

            if (points.Count == 0 && autoCollectChildren)
            {
                for (int i = 0; i < transform.childCount; i++)
                {
                    Transform child = transform.GetChild(i);
                    if (child)
                        points.Add(child);
                }
            }

            return points;
        }

        private static void DrawDirectionArrow(Vector3 from, Vector3 to)
        {
            Vector3 direction = to - from;
            if (direction.sqrMagnitude < 0.0001f)
                return;

            Vector3 middle = Vector3.Lerp(from, to, 0.5f);
            Quaternion rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            float size = Mathf.Min(1.2f, direction.magnitude * 0.25f);
            size = Mathf.Max(size, 0.3f);

            Vector3 tip = middle + rotation * Vector3.forward * size;
            Gizmos.DrawLine(middle, tip);
            Gizmos.DrawLine(tip, middle - rotation * Vector3.forward * (size * 0.35f) + rotation * Vector3.right * (size * 0.5f));
            Gizmos.DrawLine(tip, middle - rotation * Vector3.forward * (size * 0.35f) - rotation * Vector3.right * (size * 0.5f));
        }
#endif
    }
}
