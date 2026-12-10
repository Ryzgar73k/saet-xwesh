using System;
using MobileTacticalFPS.Weapons;
using UnityEngine;

namespace FpsGame.Weapons
{
    /// <summary>
    /// Equippable weapon instance under WeaponHolder.
    /// Holds procedural hip/holster poses plus optional WeaponData & muzzle transform.
    /// </summary>
    [DisallowMultipleComponent]
    public class WeaponItem : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private string weaponId = "ak74";
        [SerializeField] private string displayName = "AK-74";
        [SerializeField] private WeaponCategory category = WeaponCategory.Primary;

        [Tooltip("Weapon slot (1-9).")]
        [SerializeField, Range(1, 9)] private int slotNumber = 1;

        [Header("Data & Muzzle")]
        [SerializeField] private WeaponData weaponData;
        [SerializeField] private Transform muzzlePoint;

        [Header("First-Person Placement")]
        [Tooltip("Local position relative to WeaponHolder when equipped.")]
        [SerializeField] private Vector3 equipLocalPosition = new Vector3(0.26f, -0.22f, 0.48f);

        [Tooltip("Local Euler rotation relative to WeaponHolder when equipped.")]
        [SerializeField] private Vector3 equipLocalEuler = Vector3.zero;

        [Tooltip("Additional local offset applied when lowered during equip/unequip transitions.")]
        [SerializeField] private Vector3 holsterOffset = new Vector3(0f, -0.35f, -0.1f);

        [Header("Switch Timing")]
        [SerializeField, Min(0f)] private float equipDuration = 0.16f;
        [SerializeField, Min(0f)] private float unequipDuration = 0.12f;

        [Header("Visual")]
        [Tooltip("Optional child object containing the weapon mesh. Defaults to this GameObject.")]
        [SerializeField] private GameObject visualRoot;

        public string WeaponId => weaponData ? weaponData.weaponId : weaponId;
        public string DisplayName => weaponData ? weaponData.displayName : displayName;
        public WeaponCategory Category => weaponData ? weaponData.category : category;
        public int SlotNumber => slotNumber;
        public WeaponData Data => weaponData;
        public Transform MuzzlePoint => muzzlePoint;
        public Vector3 EquipLocalPosition => equipLocalPosition;
        public Quaternion EquipLocalRotation => Quaternion.Euler(equipLocalEuler);
        public Vector3 HolsterLocalPosition => equipLocalPosition + holsterOffset;
        public float EquipDuration => equipDuration;
        public float UnequipDuration => unequipDuration;
        public bool IsEquipped { get; private set; }

        public event Action<WeaponItem> Equipped;
        public event Action<WeaponItem> Unequipped;

        private GameObject TargetVisual => visualRoot ? visualRoot : gameObject;

        public void Configure(
            string id,
            string label,
            WeaponCategory weaponCategory,
            int slot,
            Vector3 equipPosition,
            Vector3 equipEuler,
            WeaponData data = null,
            Transform muzzle = null)
        {
            weaponId = id;
            displayName = label;
            category = weaponCategory;
            slotNumber = Mathf.Clamp(slot, 1, 9);
            equipLocalPosition = equipPosition;
            equipLocalEuler = equipEuler;
            if (data) weaponData = data;
            if (muzzle) muzzlePoint = muzzle;
        }

        public void SetVisualVisible(bool visible)
        {
            TargetVisual.SetActive(visible);
        }

        public void ApplyEquippedPose()
        {
            transform.localPosition = equipLocalPosition;
            transform.localRotation = EquipLocalRotation;
        }

        public void ApplyHolsteredPose()
        {
            transform.localPosition = HolsterLocalPosition;
            transform.localRotation = EquipLocalRotation;
        }

        public virtual void NotifyEquipped()
        {
            IsEquipped = true;
            SetVisualVisible(true);
            Equipped?.Invoke(this);
        }

        public virtual void NotifyUnequipped()
        {
            IsEquipped = false;
            SetVisualVisible(false);
            Unequipped?.Invoke(this);
        }
    }
}
