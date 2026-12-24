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
        /// <summary>Attacker / weapon owner. Used for blast ownership and friendly-fire exclusion.</summary>
        public GameObject Source;
        public DamageType Type;
        /// <summary>Optional: the GameObject that actually took the damage (for kill confirm / feedback).</summary>
        public GameObject Victim;
        /// <summary>Optional: whether the victim was already dead before this damage was applied.</summary>
        public bool VictimWasDead;
        /// <summary>True when a bullet struck the target's head hitbox.</summary>
        public bool IsHeadshot;
    }

    public interface IDamageable
    {
        void TakeDamage(DamageInfo damage);
    }
}
