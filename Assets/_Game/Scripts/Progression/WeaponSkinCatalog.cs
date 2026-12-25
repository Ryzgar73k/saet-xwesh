using System;
using UnityEngine;

namespace MobileTacticalFPS.Progression
{
    public enum SkinWeapon
    {
        AK74 = 0,
        RPG7 = 1
    }

    [Serializable]
    public struct SkinDefinition
    {
        public string id;
        public string displayName;
        public int price;
        public Color bodyColor;
        public Color accentColor;
        public bool metallic;
    }

    /// <summary>
    /// Static catalogue of weapon skins plus the persistent gold / ownership
    /// state. Keeping this data in PlayerPrefs means it works identically in
    /// the menu and inside every gameplay scene without a save system.
    /// </summary>
    public static class WeaponSkinCatalog
    {
        public static readonly SkinDefinition[] AkSkins =
        {
            new SkinDefinition { id = "ak_standard", displayName = "STANDART", price = 0, bodyColor = new Color(0.30f, 0.26f, 0.20f), accentColor = new Color(0.55f, 0.42f, 0.24f), metallic = false },
            new SkinDefinition { id = "ak_desert", displayName = "\u00C7\u00D6L", price = 120, bodyColor = new Color(0.72f, 0.58f, 0.34f), accentColor = new Color(0.42f, 0.34f, 0.20f), metallic = false },
            new SkinDefinition { id = "ak_forest", displayName = "ORMAN", price = 220, bodyColor = new Color(0.22f, 0.36f, 0.20f), accentColor = new Color(0.16f, 0.22f, 0.14f), metallic = false },
            new SkinDefinition { id = "ak_gold", displayName = "ALTIN", price = 500, bodyColor = new Color(0.95f, 0.74f, 0.22f), accentColor = new Color(1f, 0.92f, 0.55f), metallic = true }
        };

        public static readonly SkinDefinition[] RpgSkins =
        {
            new SkinDefinition { id = "rpg_standard", displayName = "STANDART", price = 0, bodyColor = new Color(0.30f, 0.32f, 0.24f), accentColor = new Color(0.18f, 0.18f, 0.14f), metallic = false },
            new SkinDefinition { id = "rpg_urban", displayName = "\u015EEH\u0130R", price = 150, bodyColor = new Color(0.34f, 0.38f, 0.44f), accentColor = new Color(0.18f, 0.20f, 0.24f), metallic = true },
            new SkinDefinition { id = "rpg_desert", displayName = "\u00C7\u00D6L", price = 260, bodyColor = new Color(0.70f, 0.56f, 0.32f), accentColor = new Color(0.40f, 0.32f, 0.18f), metallic = false },
            new SkinDefinition { id = "rpg_gold", displayName = "ALTIN", price = 520, bodyColor = new Color(0.95f, 0.74f, 0.22f), accentColor = new Color(1f, 0.92f, 0.55f), metallic = true }
        };

        public static SkinDefinition[] GetList(SkinWeapon weapon)
        {
            return weapon == SkinWeapon.AK74 ? AkSkins : RpgSkins;
        }

        public static SkinDefinition Get(SkinWeapon weapon, int index)
        {
            SkinDefinition[] list = GetList(weapon);
            return list[Mathf.Clamp(index, 0, list.Length - 1)];
        }

        public static int Count(SkinWeapon weapon)
        {
            return GetList(weapon).Length;
        }
    }

    public static class PlayerProgress
    {
        private const string GoldKey = "progress.gold";

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Changed = null;
        }

        public static int Gold => PlayerPrefs.GetInt(GoldKey, 0);

        public static void AddGold(int amount)
        {
            if (amount <= 0)
                return;

            PlayerPrefs.SetInt(GoldKey, Mathf.Max(0, Gold + amount));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static bool TrySpend(int amount)
        {
            if (amount < 0 || Gold < amount)
                return false;

            PlayerPrefs.SetInt(GoldKey, Gold - amount);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }

        public static bool IsOwned(SkinWeapon weapon, int index)
        {
            if (index <= 0)
                return true;

            return PlayerPrefs.GetInt(OwnedKey(weapon, index), 0) == 1;
        }

        public static void MarkOwned(SkinWeapon weapon, int index)
        {
            PlayerPrefs.SetInt(OwnedKey(weapon, index), 1);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static bool TryBuyAndSelect(SkinWeapon weapon, int index, int price)
        {
            if (IsOwned(weapon, index))
            {
                Select(weapon, index);
                return true;
            }

            int gold = Gold;
            if (price < 0 || gold < price)
                return false;

            int clampedIndex = Mathf.Clamp(index, 0, WeaponSkinCatalog.Count(weapon) - 1);
            PlayerPrefs.SetInt(GoldKey, gold - price);
            PlayerPrefs.SetInt(OwnedKey(weapon, clampedIndex), 1);
            PlayerPrefs.SetInt(SelectedKey(weapon), clampedIndex);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }

        public static int Selected(SkinWeapon weapon)
        {
            int count = WeaponSkinCatalog.Count(weapon);
            if (count <= 0)
                return 0;
            return Mathf.Clamp(PlayerPrefs.GetInt(SelectedKey(weapon), 0), 0, count - 1);
        }

        public static void Select(SkinWeapon weapon, int index)
        {
            PlayerPrefs.SetInt(SelectedKey(weapon), Mathf.Max(0, index));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static string OwnedKey(SkinWeapon weapon, int index) => "skin." + weapon + "." + index + ".owned";
        private static string SelectedKey(SkinWeapon weapon) => "skin." + weapon + ".selected";
    }
}
