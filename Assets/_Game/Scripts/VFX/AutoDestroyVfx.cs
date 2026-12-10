using UnityEngine;

namespace MobileTacticalFPS.VFX
{
    [DisallowMultipleComponent]
    public class AutoDestroyVfx : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float lifetime = 2.5f;

        private void Start()
        {
            Destroy(gameObject, lifetime);
        }
    }
}
