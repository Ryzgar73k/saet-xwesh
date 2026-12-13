using UnityEngine;

namespace MobileTacticalFPS.Input
{
    /// <summary>
    /// Platform-agnostic player input contract consumed by locomotion, camera, and weapon systems.
    /// Implemented by Desktop, Touch, and Combined providers.
    /// </summary>
    public interface IPlayerInputSource
    {
        Vector2 Move { get; }
        Vector2 LookDelta { get; }
        bool Sprint { get; }
        bool JumpPressed { get; }
        bool IsCrouching { get; }
        bool CrouchTogglePressed { get; }
        bool FireHeld { get; }
        bool FirePressed { get; }
        bool AimHeld { get; }
        bool ReloadPressed { get; }
        bool InteractPressed { get; }
        bool DetonatePressed { get; }
        bool SwitchWeaponNextPressed { get; }
        int RequestedWeaponSlot { get; }
        bool CameraTogglePressed { get; }

        void SetCrouching(bool crouching);
        void SetCursorLocked(bool locked);
    }
}
