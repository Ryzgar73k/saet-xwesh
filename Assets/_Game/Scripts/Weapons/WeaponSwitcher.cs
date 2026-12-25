using System;
using System.Collections;
using System.Collections.Generic;
using MobileTacticalFPS.Input;
using UnityEngine;

namespace FpsGame.Weapons
{
    /// <summary>
    /// Manages the player's equipped weapons and switching via IPlayerInputSource
    /// or public API methods (mobile touch buttons & PC keys alike).
    /// </summary>
    [DisallowMultipleComponent]
    public class WeaponSwitcher : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MonoBehaviour inputSourceBehaviour;
        [SerializeField] private Transform weaponHolder;
        [SerializeField] private List<WeaponItem> weapons = new List<WeaponItem>();

        [Header("Initial State")]
        [SerializeField, Min(0)] private int startingWeaponIndex = 0;

        [Header("Switch Input")]
        [SerializeField] private bool enableInputSourceSwitching = true;
        [SerializeField, Min(0.05f)] private float switchCooldown = 0.12f;

        [Header("Transition (Procedural)")]
        [SerializeField] private bool useProceduralSwitchTransition = true;

        private IPlayerInputSource _inputSource;
        private int _currentIndex = -1;
        private int _previousIndex = -1;
        private int _pendingIndex = -1;
        private float _nextSwitchAllowedTime;
        private Coroutine _switchRoutine;

        public IReadOnlyList<WeaponItem> Weapons => weapons;
        public WeaponItem CurrentWeapon => (_currentIndex >= 0 && _currentIndex < weapons.Count) ? weapons[_currentIndex] : null;
        public int CurrentIndex => _currentIndex;
        public bool IsSwitching => _switchRoutine != null;

        public event Action<WeaponItem, WeaponItem> WeaponSwitchStarted;
        public event Action<WeaponItem, WeaponItem> WeaponChanged;

        private void Awake()
        {
            if (!weaponHolder)
                weaponHolder = transform.Find("CameraPivot/WeaponHolder");

            ResolveInputSource();
            RefreshWeaponsFromHolderIfEmpty();
        }

        private void Start()
        {
            InitializeLoadout();
        }

        private MobileTacticalFPS.Weapons.WeaponController _weaponController;

        private bool IsExternallyLocked()
        {
            if (!_weaponController)
                _weaponController = GetComponent<MobileTacticalFPS.Weapons.WeaponController>();
            return _weaponController && _weaponController.IsExternallyLocked;
        }

        private void OnDisable()
        {
            if (_switchRoutine != null)
            {
                StopCoroutine(_switchRoutine);
                _switchRoutine = null;
            }
            _pendingIndex = -1;
        }

        private void Update()
        {
            if (!enableInputSourceSwitching || weapons.Count == 0 || Time.timeScale <= 0f)
                return;

            // While mounted on the Bixi emplacement (or after death / mission end) the
            // player cannot cycle weapons from the keyboard.
            if (IsExternallyLocked())
                return;

            if (_inputSource == null)
                ResolveInputSource();

            if (_inputSource == null || Time.unscaledTime < _nextSwitchAllowedTime)
                return;

            if (_inputSource.RequestedWeaponSlot > 0)
            {
                if (EquipBySlot(_inputSource.RequestedWeaponSlot))
                    _nextSwitchAllowedTime = Time.unscaledTime + switchCooldown;
            }
            else if (_inputSource.SwitchWeaponNextPressed)
            {
                if (CycleWeapon(1))
                    _nextSwitchAllowedTime = Time.unscaledTime + switchCooldown;
            }
        }

        private void ResolveInputSource()
        {
            if (inputSourceBehaviour is IPlayerInputSource assigned)
            {
                _inputSource = assigned;
                return;
            }

            _inputSource = GetComponent<IPlayerInputSource>();
        }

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
            if (IsExternallyLocked())
                return false;

            if (targetIndex < 0 || targetIndex >= weapons.Count)
                return false;

            if (targetIndex == _currentIndex && _switchRoutine == null)
                return false;
            if (_switchRoutine != null && targetIndex == _pendingIndex)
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

            _pendingIndex = targetIndex;
            _switchRoutine = StartCoroutine(SwitchWeaponRoutine(targetIndex));
            return true;
        }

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

            bool removedCurrent = idx == _currentIndex;
            bool cancelSwitch = _switchRoutine != null && (removedCurrent || (_pendingIndex >= 0 && idx <= _pendingIndex));
            if (cancelSwitch)
            {
                StopCoroutine(_switchRoutine);
                _switchRoutine = null;
                _pendingIndex = -1;
            }

            WeaponItem removed = weapons[idx];
            removed.NotifyUnequipped();
            weapons.RemoveAt(idx);

            if (removedCurrent)
            {
                _currentIndex = -1;
                if (weapons.Count > 0)
                    EquipImmediate(Mathf.Clamp(idx, 0, weapons.Count - 1));
            }
            else if (idx < _currentIndex)
            {
                _currentIndex--;
            }

            if (cancelSwitch && !removedCurrent && _currentIndex >= 0 && _currentIndex < weapons.Count && weapons[_currentIndex])
            {
                weapons[_currentIndex].ApplyEquippedPose();
                weapons[_currentIndex].NotifyEquipped();
                WeaponChanged?.Invoke(null, weapons[_currentIndex]);
            }

            return true;
        }

        private void EquipImmediate(int targetIndex)
        {
            _pendingIndex = -1;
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
            _pendingIndex = -1;

            WeaponChanged?.Invoke(oldWeapon, newWeapon);
        }
    }
}
