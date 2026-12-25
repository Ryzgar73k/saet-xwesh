using System.Collections.Generic;
using FpsGame.Weapons;
using UnityEngine;

namespace MobileTacticalFPS.Progression
{
    /// <summary>
    /// Applies the selected skin colours to the currently equipped weapon's
    /// renderers. Materials are cloned per renderer so the shared prefab assets
    /// are never modified; the original materials are snapshotted before the
    /// first change so re-skinning (weapon switch or shop purchase) always
    /// starts from the untouched palette and never leaks runtime instances.
    /// </summary>
    [DisallowMultipleComponent]
    public class WeaponSkinApplier : MonoBehaviour
    {
        [SerializeField] private WeaponSwitcher weaponSwitcher;
        [SerializeField, Min(0.1f)] private float checkInterval = 0.5f;

        private WeaponItem _lastWeapon;
        private float _nextCheck;

        private struct RendererSnapshot
        {
            public Renderer renderer;
            public Material[] original;
        }

        private readonly List<RendererSnapshot> _snapshots = new List<RendererSnapshot>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();

        private void Awake()
        {
            if (!weaponSwitcher)
                weaponSwitcher = GetComponent<WeaponSwitcher>();
        }

        private void OnEnable()
        {
            PlayerProgress.Changed += HandleProgressChanged;
            HandleProgressChanged();
        }

        private void OnDisable()
        {
            PlayerProgress.Changed -= HandleProgressChanged;
        }

        private void OnDestroy()
        {
            RestoreOriginals();
        }

        private void HandleProgressChanged()
        {
            // A skin was bought/equipped: re-apply immediately to the held weapon.
            WeaponItem current = weaponSwitcher ? weaponSwitcher.CurrentWeapon : _lastWeapon;
            if (current)
            {
                _lastWeapon = current;
                Apply(current);
            }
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

        private void RestoreOriginals()
        {
            for (int i = 0; i < _snapshots.Count; i++)
            {
                RendererSnapshot snap = _snapshots[i];
                if (snap.renderer)
                    snap.renderer.sharedMaterials = snap.original;
            }
            _snapshots.Clear();

            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i])
                    Destroy(_runtimeMaterials[i]);
            }
            _runtimeMaterials.Clear();
        }

        public void Apply(WeaponItem weapon)
        {
            // Put the previous weapon/skin back to its shared assets and free the clones.
            RestoreOriginals();

            if (!weapon)
                return;

            SkinWeapon type;
            string id = (weapon.WeaponId ?? string.Empty).ToLowerInvariant();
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

                Material[] original = renderer.sharedMaterials;
                Material[] materials = new Material[original.Length];
                for (int i = 0; i < original.Length; i++)
                {
                    Material source = original[i];
                    if (!source)
                        continue;

                    Material inst = new Material(source);
                    inst.name = source.name + "_Skin";
                    Color baseColor = inst.HasProperty("_BaseColor")
                        ? inst.GetColor("_BaseColor")
                        : (inst.HasProperty("_Color") ? inst.GetColor("_Color") : Color.white);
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
                    _runtimeMaterials.Add(inst);
                }
                _snapshots.Add(new RendererSnapshot { renderer = renderer, original = original });
                renderer.sharedMaterials = materials;
            }
        }
    }
}
