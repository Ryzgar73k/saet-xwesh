using UnityEngine;

namespace FpsGame.Player
{
    /// <summary>
    /// Marks one selectable spawn region (A / B / C) at a cliff base.
    /// The marker's position is the spawn point and its forward is the
    /// direction the player faces after spawning. Move these objects in the
    /// Hierarchy (SpawnPoints/Spawn_A, ...) to relocate regions.
    /// </summary>
    public class SpawnPointMarker : MonoBehaviour
    {
        [SerializeField] private string regionName = "A";

        public string RegionName => regionName;

        public void SetRegionName(string name)
        {
            regionName = name;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.9f, 0.3f, 0.9f);
            Gizmos.DrawSphere(transform.position + Vector3.up * 0.5f, 0.6f);
            Gizmos.color = new Color(0.2f, 0.9f, 0.3f, 0.5f);
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * 3f);

#if UNITY_EDITOR
            UnityEditor.Handles.Label(
                transform.position + Vector3.up * 1.6f,
                $"Spawn {regionName}");
#endif
        }
    }
}
