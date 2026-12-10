using System;
using FpsGame.Weapons;
using UnityEngine;

namespace MobileTacticalFPS.Weapons
{
    public enum WeaponArchetype
    {
        Hitscan = 0,
        Mine = 1,
        RocketLauncher = 2,
        Melee = 3
    }

    public enum FireMode
    {
        SemiAuto = 0,
        FullAuto = 1,
        Burst = 2
    }

    [Serializable]
    public struct AimAssistProfile
    {
        public bool enabled;
        [Range(0f, 15f)] public float magnetismAngle;
        [Range(0f, 10f)] public float slowdownRadius;
        [Range(0f, 1f)] public float strength;
    }

    [CreateAssetMenu(fileName = "WeaponData", menuName = "MobileTacticalFPS/Weapon Data")]
    public class WeaponData : ScriptableObject
    {
        [Header("Identity")]
        public string weaponId = "ak74";
        public string displayName = "AK-74";
        public WeaponCategory category = WeaponCategory.Primary;
        public WeaponArchetype archetype = WeaponArchetype.Hitscan;

        [Header("Ballistics & Ammo")]
        public FireMode fireMode = FireMode.FullAuto;
        [Min(0.1f)] public float fireRate = 10f;
        [Min(1f)] public float damage = 28f;
        [Min(5f)] public float range = 180f;
        [Min(1)] public int magazineSize = 30;
        public bool infiniteReserve = true;
        [Min(0)] public int startingReserveAmmo = 120;
        [Min(0.2f)] public float reloadDuration = 1.6f;

        [Header("Projectile / Explosive (RPG / Mine)")]
        [Min(5f)] public float projectileSpeed = 46f;
        [Min(0f)] public float projectileGravityDrop = 2.4f;
        [Min(0.5f)] public float explosionRadius = 8f;
        [Min(1f)] public float explosionDamage = 120f;
        [Min(0f)] public float explosionForce = 12f;
        [Min(0f)] public float explosionUpwardImpulse = 11f;

        [Header("Camera & Viewmodel Recoil")]
        [Tooltip("X = upward pitch kick (deg), Y = horizontal yaw variance (deg).")]
        public Vector2 recoilKick = new Vector2(1.4f, 0.45f);
        [Min(0f)] public float viewmodelRecoilBack = 0.045f;
        [Min(0f)] public float viewmodelRecoilUp = 2.5f;

        [Header("ADS")]
        public Vector3 adsPositionOffset = new Vector3(0f, -0.14f, 0.36f);
        [Range(25f, 90f)] public float adsFov = 52f;
        [Min(1f)] public float adsSpeed = 14f;

        [Header("Future Hooks (Phase 2+)")]
        public AimAssistProfile aimAssistProfile;
    }
}
