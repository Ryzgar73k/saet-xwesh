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

        private static bool _loaded;
        private static float _value = DefaultValue;

        /// <summary>Raised whenever the sensitivity changes (value is the new multiplier).</summary>
        public static event Action<float> Changed;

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

        public static void SetValue(float value)
        {
            float clamped = Mathf.Clamp(value, MinValue, MaxValue);
            _value = clamped;
            _loaded = true;
            PlayerPrefs.SetFloat(PrefsKey, clamped);
            PlayerPrefs.Save();
            Changed?.Invoke(clamped);
        }

        public static void ResetToDefault()
        {
            SetValue(DefaultValue);
        }
    }
}
