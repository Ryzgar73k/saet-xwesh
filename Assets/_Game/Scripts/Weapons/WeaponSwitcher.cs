using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FpsGame.Weapons
{
    /// <summary>
    /// Manages the player's equipped weapons and switching via number keys (1-9), mouse scroll wheel,
    /// and quick-switch (Q). Uses procedural lower/raise transitions by default, which can be disabled
    /// once Mixamo animations are integrated.
    /// </summary>
    [DisallowMultipleComponent]
    public class WeaponSwitcher : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Parent transform holding WeaponItem children (usually under the FPS Camera).")]
        [SerializeField] private Transform weaponHolder;

        [Tooltip("Loadout list. If empty at Start, WeaponItem components under WeaponHolder are collected automatically.")]
        [SerializeField] private List<WeaponItem> weapons = new List<WeaponItem>();

        [Header("Initial State")]
        [SerializeField, Min(0)] private int startingWeaponIndex = 0;

        [Header("Switch Input")]
        [SerializeField] private bool enableNumberKeys = true;
        [SerializeField] private bool enableScrollWheel = true;
        [SerializeField] private bool enableQuickSwitchQ = true;
        [SerializeField, Min(0.05f)] private float scrollCooldown = 0.15f;

        [Header("Transition (Animation-Free Mode)")]
        [Tooltip("Smoothly lowers the old weapon and raises the new one. Turn off later if Mixamo animations handle transitions.")]
        [SerializeField] private bool useProceduralSwitchTransition = true;

        private int _currentIndex = -1;
        private int _previousIndex = -1;
        private float _nextScrollAllowedTime;
        private Coroutine _switchRoutine;

        public IReadOnlyList<WeaponItem> Weapons => weapons;
        public WeaponItem CurrentWeapon => (_currentIndex >= 0 && _currentIndex < weapons.Count) ? weapons[_currentIndex] : null;
        public int CurrentIndex => _currentIndex;
        public bool IsSwitching => _switchRoutine != null;

        /// <summary>Fired when switching starts: (fromWeapon, toWeapon).</summary>
        public event Action<WeaponItem, WeaponItem> WeaponSwitchStarted;

        /// <summary>Fired when the new weapon becomes active: (previousWeapon, newWeapon).</summary>
        public event Action<WeaponItem, WeaponItem> WeaponChanged;

        private void Awake()
        {
            if (!weaponHolder)
                weaponHolder = transform.Find("CameraPivot/Main Camera/WeaponHolder");

            RefreshWeaponsFromHolderIfEmpty();
        }

        private void Start()
        {
            InitializeLoadout();
        }

        private void Update()
        {
            if (weapons.Count == 0)
                return;

            HandleNumberKeyInput();
            HandleQuickSwitchInput();
            HandleScrollInput();
        }

        /// <summary>
        /// Collects child WeaponItems from WeaponHolder if the list is currently empty, sorted by SlotNumber.
        /// </summary>
        public void RefreshWeaponsFromHolderIfEmpty()
        {
            weapons.RemoveAll(w => w == null);

            if (weapons.Count == 0 && weaponHolder)
            {
                WeaponItem[] found = weaponHolder.GetComponentsInChildren<WeaponItem>(includeInactive: true);
                weapons.AddRange(found);
                weapons.Sort((a, b) => a.SlotNumber.CompareTo(b.SlotNumber));
            }
        }

        private void InitializeLoadout()
        {
            RefreshWeaponsFromHolderIfEmpty();

            for (int i = 0; i < weapons.Count; i++)
            {
                weapons[i].ApplyEquippedPose();
                weapons[i].NotifyUnequipped();
            }

            if (weapons.Count == 0)
                return;

            int initialIndex = Mathf.Clamp(startingWeaponIndex, 0, weapons.Count - 1);
            EquipImmediate(initialIndex);
        }

        private void HandleNumberKeyInput()
        {
            if (!enableNumberKeys || Keyboard.current == null)
                return;

            int pressedSlot = GetPressedDigitSlot(Keyboard.current);
            if (pressedSlot > 0)
                EquipBySlot(pressedSlot);
        }

        private void HandleQuickSwitchInput()
        {
            if (!enableQuickSwitchQ || Keyboard.current == null)
                return;

            if (Keyboard.current.qKey.wasPressedThisFrame)
                QuickSwitchPrevious();
        }

        private void HandleScrollInput()
        {
            if (!enableScrollWheel || Mouse.current == null || weapons.Count <= 1)
                return;

            if (Time.unscaledTime < _nextScrollAllowedTime)
                return;

            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) < 0.01f)
                return;

            _nextScrollAllowedTime = Time.unscaledTime + scrollCooldown;
            int direction = scrollY > 0f ? -1 : 1;
            CycleWeapon(direction);
        }

        public bool EquipBySlot(int slotNumber)
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] && weapons[i].SlotNumber == slotNumber)
                    return EquipByIndex(i);
            }

            return false;
        }

        public bool EquipById(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId))
                return false;

            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] && string.Equals(weapons[i].WeaponId, weaponId, StringComparison.OrdinalIgnoreCase))
                    return EquipByIndex(i);
            }

            return false;
        }

        public bool CycleWeapon(int direction)
        {
            if (weapons.Count <= 1 || direction == 0)
                return false;

            int baseIndex = _currentIndex < 0 ? 0 : _currentIndex;
            int nextIndex = (baseIndex + direction) % weapons.Count;
            if (nextIndex < 0)
                nextIndex += weapons.Count;

            return EquipByIndex(nextIndex);
        }

        public bool QuickSwitchPrevious()
        {
            if (_previousIndex >= 0 && _previousIndex < weapons.Count && _previousIndex != _currentIndex)
                return EquipByIndex(_previousIndex);

            if (weapons.Count > 1)
                return CycleWeapon(1);

            return false;
        }

        public bool EquipByIndex(int targetIndex)
        {
            if (targetIndex < 0 || targetIndex >= weapons.Count)
                return false;

            if (targetIndex == _currentIndex && _switchRoutine == null)
                return false;

            if (_switchRoutine != null)
            {
                StopCoroutine(_switchRoutine);
                _switchRoutine = null;
            }

            if (!useProceduralSwitchTransition)
            {
                EquipImmediate(targetIndex);
                return true;
            }

            _switchRoutine = StartCoroutine(SwitchWeaponRoutine(targetIndex));
            return true;
        }

        /// <summary>
        /// Adds a new weapon at runtime (e.g., picking up RPG-7 or rifles in later story chapters).
        /// </summary>
        public void AddWeapon(WeaponItem newWeapon, bool equipImmediately = false)
        {
            if (!newWeapon || weapons.Contains(newWeapon))
                return;

            if (weaponHolder && newWeapon.transform.parent != weaponHolder)
                newWeapon.transform.SetParent(weaponHolder, false);

            newWeapon.ApplyEquippedPose();
            newWeapon.NotifyUnequipped();

            weapons.Add(newWeapon);
            weapons.Sort((a, b) => a.SlotNumber.CompareTo(b.SlotNumber));

            if (equipImmediately || _currentIndex < 0)
                EquipByIndex(weapons.IndexOf(newWeapon));
        }

        public bool RemoveWeapon(string weaponId)
        {
            int idx = weapons.FindIndex(w => w && string.Equals(w.WeaponId, weaponId, StringComparison.OrdinalIgnoreCase));
            if (idx < 0)
                return false;

            WeaponItem removed = weapons[idx];
            removed.NotifyUnequipped();
            weapons.RemoveAt(idx);

            if (idx == _currentIndex)
            {
                _currentIndex = -1;
                if (weapons.Count > 0)
                    EquipImmediate(Mathf.Clamp(idx, 0, weapons.Count - 1));
            }
            else if (idx < _currentIndex)
            {
                _currentIndex--;
            }

            return true;
        }

        private void EquipImmediate(int targetIndex)
        {
            WeaponItem oldWeapon = CurrentWeapon;
            WeaponItem newWeapon = weapons[targetIndex];

            if (oldWeapon)
                oldWeapon.NotifyUnequipped();

            _previousIndex = _currentIndex;
            _currentIndex = targetIndex;

            newWeapon.ApplyEquippedPose();
            newWeapon.NotifyEquipped();

            WeaponSwitchStarted?.Invoke(oldWeapon, newWeapon);
            WeaponChanged?.Invoke(oldWeapon, newWeapon);
        }

        private IEnumerator SwitchWeaponRoutine(int targetIndex)
        {
            WeaponItem oldWeapon = CurrentWeapon;
            WeaponItem newWeapon = weapons[targetIndex];

            WeaponSwitchStarted?.Invoke(oldWeapon, newWeapon);

            if (oldWeapon && oldWeapon != newWeapon)
            {
                float duration = oldWeapon.UnequipDuration;
                if (duration > 0f)
                {
                    Vector3 startPos = oldWeapon.transform.localPosition;
                    Vector3 endPos = oldWeapon.HolsterLocalPosition;
                    float elapsed = 0f;

                    while (elapsed < duration)
                    {
                        elapsed += Time.deltaTime;
                        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                        oldWeapon.transform.localPosition = Vector3.Lerp(startPos, endPos, t);
                        yield return null;
                    }
                }

                oldWeapon.NotifyUnequipped();
            }

            _previousIndex = _currentIndex;
            _currentIndex = targetIndex;

            newWeapon.ApplyHolsteredPose();
            newWeapon.NotifyEquipped();

            float equipDuration = newWeapon.EquipDuration;
            if (equipDuration > 0f)
            {
                Vector3 startPos = newWeapon.HolsterLocalPosition;
                Vector3 endPos = newWeapon.EquipLocalPosition;
                float elapsed = 0f;

                while (elapsed < equipDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / equipDuration));
                    newWeapon.transform.localPosition = Vector3.Lerp(startPos, endPos, t);
                    yield return null;
                }
            }

            newWeapon.ApplyEquippedPose();
            _switchRoutine = null;

            WeaponChanged?.Invoke(oldWeapon, newWeapon);
        }

        private static int GetPressedDigitSlot(Keyboard keyboard)
        {
            if (keyboard.digit1Key.wasPressedThisFrame) return 1;
            if (keyboard.digit2Key.wasPressedThisFrame) return 2;
            if (keyboard.digit3Key.wasPressedThisFrame) return 3;
            if (keyboard.digit4Key.wasPressedThisFrame) return 4;
            if (keyboard.digit5Key.wasPressedThisFrame) return 5;
            if (keyboard.digit6Key.wasPressedThisFrame) return 6;
            if (keyboard.digit7Key.wasPressedThisFrame) return 7;
            if (keyboard.digit8Key.wasPressedThisFrame) return 8;
            if (keyboard.digit9Key.wasPressedThisFrame) return 9;
            return 0;
        }
    }
}
