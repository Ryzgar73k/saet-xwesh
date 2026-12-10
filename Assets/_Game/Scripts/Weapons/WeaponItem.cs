using System;
using UnityEngine;

namespace FpsGame.Weapons
{
    /// <summary>
    /// Base component attached to each equippable weapon/tool under the player's WeaponHolder.
    /// Keeps animation-free procedural equip/holster offsets and clean lifecycle hooks
    /// so Mixamo animations and weapon-specific gameplay (swing, plant mine, fire RPG) can be plugged in later.
    /// </summary>
    [DisallowMultipleComponent]
    public class WeaponItem : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private string weaponId = "crowbar";
        [SerializeField] private string displayName = "Levye";
        [SerializeField] private WeaponCategory category = WeaponCategory.Melee;

        [Tooltip("Keyboard number slot (1-9).")]
        [SerializeField, Range(1, 9)] private int slotNumber = 1;

        [Header("First-Person Placement")]
        [Tooltip("Local position relative to WeaponHolder when equipped.")]
        [SerializeField] private Vector3 equipLocalPosition = new Vector3(0.32f, -0.28f, 0.55f);

        [Tooltip("Local Euler rotation relative to WeaponHolder when equipped.")]
        [SerializeField] private Vector3 equipLocalEuler = Vector3.zero;

        [Tooltip("Additional local offset applied when lowered during equip/unequip transitions.")]
        [SerializeField] private Vector3 holsterOffset = new Vector3(0f, -0.35f, -0.1f);

        [Header("Switch Timing")]
        [SerializeField, Min(0f)] private float equipDuration = 0.18f;
        [SerializeField, Min(0f)] private float unequipDuration = 0.14f;

        [Header("Visual")]
        [Tooltip("Optional child object containing the weapon mesh. Defaults to this GameObject.")]
        [SerializeField] private GameObject visualRoot;

        public string WeaponId => weaponId;
        public string DisplayName => displayName;
        public WeaponCategory Category => category;
        public int SlotNumber => slotNumber;
        public Vector3 EquipLocalPosition => equipLocalPosition;
        public Quaternion EquipLocalRotation => Quaternion.Euler(equipLocalEuler);
        public Vector3 HolsterLocalPosition => equipLocalPosition + holsterOffset;
        public float EquipDuration => equipDuration;
        public float UnequipDuration => unequipDuration;
        public bool IsEquipped { get; private set; }

        public event Action<WeaponItem> Equipped;
        public event Action<WeaponItem> Unequipped;

        private GameObject TargetVisual => visualRoot ? visualRoot : gameObject;

        /// <summary>
        /// Helper used by editor setup tools or runtime pickups to configure weapon metadata.
        /// </summary>
        public void Configure(
            string id,
            string label,
            WeaponCategory weaponCategory,
            int slot,
            Vector3 equipPosition,
            Vector3 equipEuler)
        {
            weaponId = id;
            displayName = label;
            category = weaponCategory;
            slotNumber = Mathf.Clamp(slot, 1, 9);
            equipLocalPosition = equipPosition;
            equipLocalEuler = equipEuler;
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
