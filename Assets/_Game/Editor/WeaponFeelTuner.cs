using UnityEditor;
using UnityEngine;
using MobileTacticalFPS.Weapons;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// One-click tool that stamps COD-style feel values onto every WeaponData asset
    /// found under Assets/_Game/.
    /// </summary>
    public static class WeaponFeelTuner
    {
        [MenuItem("MobileTacticalFPS/Tune COD Weapon Feel")]
        public static void ApplyAll()
        {
            string[] guids = AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/_Game" });
            int changed = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
                if (!data)
                    continue;

                bool dirty = false;

                switch (data.archetype)
                {
                    case WeaponArchetype.Melee:
                        dirty |= SetIfChanged(ref data.damage,   50f);
                        dirty |= SetIfChanged(ref data.range,    2.8f);
                        dirty |= SetIfChanged(ref data.fireRate, 2.2f);
                        break;

                    case WeaponArchetype.RocketLauncher:
                        dirty |= SetIfChanged(ref data.projectileSpeed,       54f);
                        dirty |= SetIfChanged(ref data.projectileGravityDrop, 1.4f);
                        dirty |= SetVector2Changed(ref data.recoilKick, new Vector2(2.6f, 0.5f));
                        dirty |= SetIfChanged(ref data.adsFov,   46f);
                        dirty |= SetIfChanged(ref data.adsSpeed, 12f);
                        dirty |= ApplyAimAssistProfile(data, enabled: true,
                            magnetismAngle: 5.0f, slowdownRadius: 8.0f, strength: 0.55f);
                        break;

                    case WeaponArchetype.Hitscan:
                        // Identify AK-74 / rifles by id prefix or category.
                        bool isRifle = IsRifle(data);

                        if (isRifle)
                        {
                            dirty |= SetIfChanged(ref data.fireRate, 9.5f);
                            dirty |= SetIfChanged(ref data.damage,   30f);
                            dirty |= SetVector2Changed(ref data.recoilKick, new Vector2(0.85f, 0.28f));
                            dirty |= SetIfChanged(ref data.adsFov,   54f);
                            dirty |= SetIfChanged(ref data.adsSpeed, 15f);
                            dirty |= ApplyAimAssistProfile(data, enabled: true,
                                magnetismAngle: 4.5f, slowdownRadius: 7.5f, strength: 0.68f);
                        }
                        else
                        {
                            // Pistols / SMGs / LMGs: controlled recoil, responsive ADS.
                            Vector2 clampedRecoil = new Vector2(
                                Mathf.Min(data.recoilKick.x, 1.0f),
                                Mathf.Min(data.recoilKick.y, 0.35f));
                            dirty |= SetVector2Changed(ref data.recoilKick, clampedRecoil);

                            if (data.adsSpeed < 14f)
                            {
                                dirty |= SetIfChanged(ref data.adsSpeed, 14f);
                            }

                            dirty |= ApplyAimAssistProfile(data, enabled: true,
                                magnetismAngle: 4.5f, slowdownRadius: 7.5f, strength: 0.65f);
                        }
                        break;

                    // Mine: no feel tuning needed.
                    case WeaponArchetype.Mine:
                        break;
                }

                if (dirty)
                {
                    EditorUtility.SetDirty(data);
                    changed++;
                    Debug.Log($"[WeaponFeelTuner] Tuned: {data.name} ({path})");
                }
            }

            if (changed > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Debug.Log($"[WeaponFeelTuner] Done. {changed}/{guids.Length} assets modified.");
        }

        // ── Helpers ────────────────────────────────────────────────────────────────

        private static bool IsRifle(WeaponData data)
        {
            if (data.weaponId == null)
                return false;

            string id = data.weaponId.ToLowerInvariant();

            // Match ak74, ak47, m4, rifle, lmg-style IDs.
            if (id.Contains("ak") || id.Contains("rifle") || id.Contains("m4") ||
                id.Contains("m16") || id.Contains("scar") || id.Contains("lmg") ||
                id.Contains("mg") || id.Contains("hmg"))
                return true;

            // Fall back to Primary category with FullAuto.
            return data.category == FpsGame.Weapons.WeaponCategory.Primary &&
                   data.fireMode == FireMode.FullAuto;
        }

        /// <summary>Returns true if the value was actually changed.</summary>
        private static bool SetIfChanged(ref float field, float value)
        {
            if (Mathf.Approximately(field, value))
                return false;
            field = value;
            return true;
        }

        private static bool SetVector2Changed(ref Vector2 field, Vector2 value)
        {
            if (Mathf.Approximately(field.x, value.x) && Mathf.Approximately(field.y, value.y))
                return false;
            field = value;
            return true;
        }

        /// <summary>
        /// Stamps aim assist values. Returns true if anything changed.
        /// </summary>
        private static bool ApplyAimAssistProfile(
            WeaponData data,
            bool  enabled,
            float magnetismAngle,
            float slowdownRadius,
            float strength)
        {
            AimAssistProfile current = data.aimAssistProfile;

            bool changed =
                current.enabled       != enabled       ||
                !Mathf.Approximately(current.magnetismAngle,  magnetismAngle)  ||
                !Mathf.Approximately(current.slowdownRadius,  slowdownRadius)  ||
                !Mathf.Approximately(current.magnetismStrength, strength);

            if (!changed)
                return false;

            AimAssistProfile updated = current;
            updated.enabled          = enabled;
            updated.magnetismAngle   = magnetismAngle;
            updated.slowdownRadius   = slowdownRadius;
            updated.magnetismStrength = strength;
            data.aimAssistProfile = updated;
            return true;
        }
    }
}
