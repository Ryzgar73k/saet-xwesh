using FpsGame.Weapons;
using UnityEngine;

namespace MobileTacticalFPS.Progression
{
    /// <summary>
    /// Applies the selected skin colours to the currently equipped weapon's
    /// renderers. Materials are cloned per renderer so the shared prefab assets
    /// are never modified.
    /// </summary>
    [DisallowMultipleComponent]
    public class WeaponSkinApplier : MonoBehaviour
    {
        [SerializeField] private WeaponSwitcher weaponSwitcher;
        [SerializeField, Min(0.1f)] private float checkInterval = 0.5f;

        private WeaponItem _lastWeapon;
        private float _nextCheck;

        private void Awake()
        {
            if (!weaponSwitcher)
                weaponSwitcher = GetComponent<WeaponSwitcher>();
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextCheck)
                return;

            _nextCheck = Time.unscaledTime + checkInterval;
            WeaponItem current = weaponSwitcher ? weaponSwitcher.CurrentWeapon : null;
            if (!current || current == _lastWeapon)
                return;

            _lastWeapon = current;
            Apply(current);
        }

        public void Apply(WeaponItem weapon)
        {
            if (!weapon)
                return;

            SkinWeapon type;
            string id = weapon.WeaponId.ToLowerInvariant();
            if (id.Contains("ak"))
                type = SkinWeapon.AK74;
            else if (id.Contains("rpg"))
                type = SkinWeapon.RPG7;
            else
                return;

            SkinDefinition skin = WeaponSkinCatalog.Get(type, PlayerProgress.Selected(type));

            // The default skin keeps the original weapon colours untouched.
            if (skin.id.EndsWith("standard", System.StringComparison.Ordinal))
                return;

            foreach (Renderer renderer in weapon.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer)
                    continue;

                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material source = materials[i];
                    if (!source)
                        continue;

                    Material inst = new Material(source);
                    inst.name = source.name + "_Skin";
                    Color baseColor = inst.HasProperty("_BaseColor") ? inst.GetColor("_BaseColor") : inst.color;
                    Color tinted = Color.Lerp(baseColor, skin.bodyColor, 0.45f);
                    if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", tinted);
                    if (inst.HasProperty("_Color")) inst.SetColor("_Color", tinted);
                    if (inst.HasProperty("_Metallic")) inst.SetFloat("_Metallic", skin.metallic ? 0.85f : 0.25f);
                    if (inst.HasProperty("_Smoothness")) inst.SetFloat("_Smoothness", skin.metallic ? 0.9f : 0.45f);
                    if (skin.metallic && inst.HasProperty("_EmissionColor"))
                    {
                        inst.EnableKeyword("_EMISSION");
                        inst.SetColor("_EmissionColor", skin.accentColor * 0.35f);
                    }
                    materials[i] = inst;
                }
                renderer.sharedMaterials = materials;
            }
        }
    }
}
