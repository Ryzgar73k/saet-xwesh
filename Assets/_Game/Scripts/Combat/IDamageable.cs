using UnityEngine;

namespace MobileTacticalFPS.Combat
{
    public enum DamageType
    {
        Bullet = 0,
        Explosion = 1,
        Melee = 2,
        Rocket = 3
    }

    public struct DamageInfo
    {
        public float Amount;
        public Vector3 HitPoint;
        public Vector3 HitNormal;
        public Vector3 Direction;
        public GameObject Source;
        public DamageType Type;
    }

    public interface IDamageable
    {
        void TakeDamage(DamageInfo damage);
    }
}
