using System;
using UnityEngine;

namespace MobileTacticalFPS.Input
{
    /// <summary>
    /// Persistent look/touch sensitivity shared by every input source.
    /// Values are stored in PlayerPrefs so the player keeps their preference
    /// between sessions. The multiplier is applied once inside the input
    /// sources, before camera control consumes the look delta.
    /// </summary>
    public static class LookSensitivitySettings
    {
        public const string PrefsKey = "mtfps.look_sensitivity";
        public const float MinValue = 0.25f;
        public const float MaxValue = 3.0f;
        public const float DefaultValue = 1.0f;

        public const string AimAssistPrefsKey = "mtfps.aim_assist_enabled";

        private static bool _loaded;
        private static float _value = DefaultValue;

        private static bool _aimAssistLoaded;
        private static bool _aimAssistEnabled;

        /// <summary>Raised whenever the sensitivity changes (value is the new multiplier).</summary>
        public static event Action<float> Changed;

        /// <summary>Raised whenever the aim assist setting changes.</summary>
        public static event Action<bool> AimAssistChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Changed = null;
            AimAssistChanged = null;
            _loaded = false;
            _value = DefaultValue;
            _aimAssistLoaded = false;
            _aimAssistEnabled = false;
        }

        public static float Value
        {
            get
            {
                if (!_loaded)
                {
                    _value = Mathf.Clamp(PlayerPrefs.GetFloat(PrefsKey, DefaultValue), MinValue, MaxValue);
                    _loaded = true;
                }

                return _value;
            }
        }

        public static float Multiplier => Value;

        public static bool AimAssistEnabled
        {
            get
            {
                if (!_aimAssistLoaded)
                {
                    _aimAssistEnabled = PlayerPrefs.GetInt(AimAssistPrefsKey, 1) == 1;
                    _aimAssistLoaded = true;
                }

                return _aimAssistEnabled;
            }
        }

        /// <summary>
        /// Updates the sensitivity. Pass <paramref name="persist"/> = false while a slider is
        /// being dragged and call <see cref="Flush"/> once the interaction ends, so a drag does
        /// not hit the disk on every frame.
        /// </summary>
        public static void SetValue(float value, bool persist = true)
        {
            float clamped = Mathf.Clamp(value, MinValue, MaxValue);
            _value = clamped;
            _loaded = true;
            PlayerPrefs.SetFloat(PrefsKey, clamped);
            if (persist)
                PlayerPrefs.Save();
            Changed?.Invoke(clamped);
        }

        /// <summary>Writes pending PlayerPrefs changes to disk.</summary>
        public static void Flush()
        {
            PlayerPrefs.Save();
        }

        public static void SetAimAssistEnabled(bool enabled)
        {
            _aimAssistEnabled = enabled;
            _aimAssistLoaded = true;
            PlayerPrefs.SetInt(AimAssistPrefsKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            AimAssistChanged?.Invoke(enabled);
        }

        public static void ResetToDefault()
        {
            SetValue(DefaultValue);
            SetAimAssistEnabled(true);
        }
    }
}
