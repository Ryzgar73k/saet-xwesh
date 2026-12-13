using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileTacticalFPS.Progression
{
    /// <summary>
    /// Builds the skin store cards at runtime for both weapons, handles buying
    /// with gold and equipping owned skins. The menu scene only provides the
    /// empty columns and the gold label.
    /// </summary>
    [DisallowMultipleComponent]
    public class SkinShopController : MonoBehaviour
    {
        [SerializeField] private TMP_Text goldText;
        [SerializeField] private RectTransform akColumn;
        [SerializeField] private RectTransform rpgColumn;

        private void OnEnable()
        {
            PlayerProgress.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            PlayerProgress.Changed -= Refresh;
        }

        public void Refresh()
        {
            if (goldText)
                goldText.text = "ALTIN  " + PlayerProgress.Gold;

            BuildColumn(akColumn, SkinWeapon.AK74);
            BuildColumn(rpgColumn, SkinWeapon.RPG7);
        }

        private void BuildColumn(RectTransform column, SkinWeapon weapon)
        {
            if (!column)
                return;

            for (int i = column.childCount - 1; i >= 0; i--)
                Destroy(column.GetChild(i).gameObject);

            TMP_FontAsset font = goldText ? goldText.font : TMP_Settings.defaultFontAsset;
            int count = WeaponSkinCatalog.Count(weapon);
            for (int i = 0; i < count; i++)
            {
                SkinDefinition skin = WeaponSkinCatalog.Get(weapon, i);
                bool owned = PlayerProgress.IsOwned(weapon, i);
                bool equipped = PlayerProgress.Selected(weapon) == i;

                GameObject cardGo = new GameObject("SkinCard_" + skin.id, typeof(RectTransform), typeof(Image), typeof(Button));
                RectTransform rt = cardGo.GetComponent<RectTransform>();
                rt.SetParent(column, false);
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(0f, 76f);
                rt.anchoredPosition = new Vector2(0f, -i * 86f);

                Image bg = cardGo.GetComponent<Image>();
                bg.color = equipped
                    ? new Color(0.22f, 0.38f, 0.30f, 0.98f)
                    : new Color(0.10f, 0.13f, 0.18f, 0.96f);

                Button button = cardGo.GetComponent<Button>();
                int index = i;
                button.onClick.AddListener(() => BuyOrEquip(weapon, index));

                GameObject swatchGo = new GameObject("Swatch", typeof(RectTransform), typeof(Image));
                RectTransform swatchRt = swatchGo.GetComponent<RectTransform>();
                swatchRt.SetParent(rt, false);
                swatchRt.anchorMin = swatchRt.anchorMax = new Vector2(0f, 0.5f);
                swatchRt.pivot = new Vector2(0f, 0.5f);
                swatchRt.sizeDelta = new Vector2(50f, 50f);
                swatchRt.anchoredPosition = new Vector2(14f, 0f);
                swatchGo.GetComponent<Image>().color = skin.bodyColor;

                CreateLabel(rt, "Name", skin.displayName, font, 24f, TextAlignmentOptions.Left,
                    new Vector2(78f, 20f), new Vector2(0f, 0.5f), new Vector2(0.62f, 0.5f), new Color(0.95f, 0.96f, 0.98f));

                string status = equipped ? "KU\u015EANILDI" : owned ? "SE\u00C7" : skin.price + " ALTIN";
                Color statusColor = equipped
                    ? new Color(0.55f, 0.95f, 0.65f)
                    : owned ? new Color(0.85f, 0.88f, 0.92f) : new Color(1f, 0.78f, 0.28f);
                CreateLabel(rt, "Status", status, font, 22f, TextAlignmentOptions.Right,
                    new Vector2(170f, 40f), new Vector2(0.62f, 0.5f), new Vector2(1f, 0.5f), statusColor);
            }
        }

        private static void CreateLabel(RectTransform parent, string name, string text, TMP_FontAsset font,
            float size, TextAlignmentOptions alignment, Vector2 sizeDelta, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = new Vector2(0f, 0f);

            TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
            if (font)
                label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void BuyOrEquip(SkinWeapon weapon, int index)
        {
            SkinDefinition skin = WeaponSkinCatalog.Get(weapon, index);
            if (PlayerProgress.IsOwned(weapon, index))
            {
                PlayerProgress.Select(weapon, index);
                return;
            }

            if (PlayerProgress.TrySpend(skin.price))
            {
                PlayerProgress.MarkOwned(weapon, index);
                PlayerProgress.Select(weapon, index);
            }
        }
    }
}
