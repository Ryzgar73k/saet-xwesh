using System;
using System.Collections.Generic;
using System.IO;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Re-runnable tactical HUD pass (COD Mobile / Standoff 2 clean military style).
    /// Restyles the existing uGUI hierarchy in-place instead of rebuilding canvases:
    ///   • #0F141A translucent glass panels + thin amber / cold-white edge accents
    ///   • Top-center single-line mission pill with progress bar
    ///   • Bottom-right compact weapon/ammo card + clearly sized touch action buttons
    ///   • Result layer isolated above the HUD with a dimmer and evenly spaced buttons
    ///   • Turkish-capable font (Segoe UI SDF dynamic fallback) + no Ellipsis overflow warnings
    /// Menu: MobileTacticalFPS/Apply Tactical HUD Redesign
    /// </summary>
    public static class TacticalHudRedesignBuilder
    {
        // ── Palette ───────────────────────────────────────────────────────────
        static readonly Color ColPanel         = Hex("0F141A", 0.84f);
        static readonly Color ColPanelStrong   = Hex("0F141A", 0.96f);
        static readonly Color ColActionFill    = Hex("0F141A", 0.80f);
        static readonly Color ColActionFillLit = Hex("1A232D", 0.94f);
        static readonly Color ColBarTrack      = Hex("1B2632", 0.95f);
        static readonly Color ColAmber         = NewColor(0.95f, 0.72f, 0.20f, 1f);
        static readonly Color ColAmberPressed  = NewColor(0.95f, 0.72f, 0.20f, 0.92f);
        static readonly Color ColEmerald       = NewColor(0.20f, 0.78f, 0.46f, 0.98f);
        static readonly Color ColCyanGreen     = NewColor(0.22f, 0.90f, 0.72f, 0.92f);
        static readonly Color ColText          = NewColor(0.93f, 0.95f, 0.98f, 1f);
        static readonly Color ColTextSoft      = NewColor(0.86f, 0.90f, 0.94f, 0.92f);
        static readonly Color ColMuted         = NewColor(0.62f, 0.70f, 0.78f, 0.95f);
        static readonly Color ColColdWhite     = NewColor(0.82f, 0.88f, 0.94f, 0.78f);
        static readonly Color ColButtonPressed = new Color(0.26f, 0.34f, 0.42f, 0.94f);
        static readonly Color ColDarkText      = Hex("0F141A", 1f);
        static readonly Color ColDimmer        = new Color(0.015f, 0.022f, 0.032f, 0.78f);

        const string TacticalDir = "Assets/_Game/UI/Tactical";
        const string FontPath    = "Assets/_Game/Fonts/SegoeUI SDF.asset";
        const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        static readonly string[] SceneSearchDirs = { "Assets/_Game/Scenes" };

        // ── Cached assets ─────────────────────────────────────────────────────
        static TMP_FontAsset _font;
        static Sprite _sGlass, _sCircleRing, _sCircleSolid, _sHitmarker, _sDamageArc;
        static Sprite _sIconFire, _sIconAim, _sIconReload, _sIconCrouch, _sIconJump, _sIconSwap, _sIconDetonate, _sIconInteract, _sIconGear;

        // ── Menu entries ──────────────────────────────────────────────────────

        [MenuItem("MobileTacticalFPS/Apply Tactical HUD Redesign")]
        public static void ApplyAll()
        {
            ApplyInternal(null);
        }

        [MenuItem("MobileTacticalFPS/Apply Tactical HUD Redesign (Level01 Only)")]
        public static void ApplyLevel01()
        {
            ApplyInternal("Assets/_Game/Scenes/Level01_MineAmbush.unity");
        }

        // ── Entry point ───────────────────────────────────────────────────────

        static void ApplyInternal(string singleScenePath)
        {
            if (!LoadAssets())
                return;
            EnsureGlobalFontFallback();

            var scenePaths = new List<string>();
            if (!string.IsNullOrEmpty(singleScenePath))
            {
                scenePaths.Add(singleScenePath);
            }
            else
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Scene", SceneSearchDirs))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (string.IsNullOrEmpty(path) || path.EndsWith("MainMenu.unity", StringComparison.OrdinalIgnoreCase))
                        continue;
                    scenePaths.Add(path);
                }
                scenePaths.Sort(StringComparer.Ordinal);
            }

            int processed = 0;
            int skipped = 0;
            foreach (string path in scenePaths)
            {
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[TacticalHudRedesign] Scene not found: {path}");
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                try
                {
                    RectTransform safeArea = FindAnyRect(scene, "SafeAreaRoot");
                    if (safeArea == null || FindDeep(safeArea, "GameplayHUD") == null)
                    {
                        skipped++;
                        Debug.Log($"[TacticalHudRedesign] Skipped (no SafeAreaRoot/GameplayHUD): {path}");
                        continue;
                    }

                    ApplyToScene(scene, safeArea);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    processed++;
                    Debug.Log($"[TacticalHudRedesign] Applied: {path}");
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[TacticalHudRedesign] Failed on {path}: {ex}");
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[TacticalHudRedesign] Done. processed={processed}, skipped={skipped}, total={scenePaths.Count}");
        }

        static bool LoadAssets()
        {
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (_font == null)
                Debug.LogWarning($"[TacticalHudRedesign] Font asset not found at {FontPath}; TMP default font will be kept.");

            _sGlass      = LoadSprite("Tactical_GlassCard.png");
            _sCircleRing = LoadSprite("Tactical_CircleRing.png");
            _sCircleSolid= LoadSprite("Tactical_CircleSolid.png");
            _sHitmarker  = LoadSprite("Tactical_Hitmarker.png");
            _sDamageArc  = LoadSprite("Tactical_DamageArc.png");
            _sIconFire   = LoadSprite("Icon_Fire.png");
            _sIconAim    = LoadSprite("Icon_Aim.png");
            _sIconReload = LoadSprite("Icon_Reload.png");
            _sIconCrouch = LoadSprite("Icon_Crouch.png");
            _sIconJump   = LoadSprite("Icon_Jump.png");
            _sIconSwap   = LoadSprite("Icon_Swap.png");
            _sIconDetonate = LoadSprite("Icon_Detonate.png");
            _sIconInteract = LoadSprite("Icon_Interact.png");
            _sIconGear   = LoadSprite("Icon_Gear.png");
            return _sGlass != null;
        }

        static Sprite LoadSprite(string file) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{TacticalDir}/{file}");

        static void EnsureGlobalFontFallback()
        {
            if (_font == null)
                return;

            var settings = AssetDatabase.LoadAssetAtPath<Object>(TmpSettingsPath);
            if (settings == null)
                return;

            var so = new SerializedObject(settings);
            SerializedProperty fallbacks = so.FindProperty("m_fallbackFontAssets");
            if (fallbacks == null || !fallbacks.isArray)
                return;

            for (int i = 0; i < fallbacks.arraySize; i++)
            {
                if (fallbacks.GetArrayElementAtIndex(i).objectReferenceValue == _font)
                    return;
            }

            fallbacks.arraySize++;
            fallbacks.GetArrayElementAtIndex(fallbacks.arraySize - 1).objectReferenceValue = _font;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }

        // ── Per-scene pass ────────────────────────────────────────────────────

        static void ApplyToScene(Scene scene, RectTransform safeArea)
        {
            int layer = safeArea.gameObject.layer;
            ApplyFontsAndOverflow(scene);

            var playerHud    = FindComponentInScene<PlayerHudController>(scene);
            var missionHud   = FindComponentInScene<MissionHudController>(scene);
            var settingsCtrl = FindComponentInScene<SettingsPanelController>(scene);
            var touchInput   = FindComponentInScene<TouchInputSource>(scene);

            StyleCompass(safeArea, playerHud, layer);
            StyleTopMissionStrip(safeArea, missionHud, layer);
            StyleStealthAndCapture(safeArea, playerHud, layer);
            StyleWeaponCard(safeArea, playerHud, layer);
            StyleTouchControls(safeArea, touchInput, layer);
            StyleSettingsOpenButton(safeArea, layer);
            StyleCenterHud(safeArea, playerHud, layer);
            StyleInteractionPrompt(safeArea, layer);
            StyleResultLayer(safeArea, missionHud, playerHud, layer);
            WireIsolation(safeArea, missionHud, layer);
        }

        // ── Fonts / overflow ──────────────────────────────────────────────────

        static void ApplyFontsAndOverflow(Scene scene)
        {
            foreach (TMP_Text text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
            {
                if (!text || text.gameObject.scene != scene)
                    continue;

                if (_font != null && text.font != _font)
                {
                    text.font = _font;
                    if (_font.material != null)
                        text.fontSharedMaterial = _font.material;
                }

                // The TMP Ellipsis overflow emits "character U+2026 not found" warnings whenever a
                // label does not fit. Prefer truncation; specific HUD labels below use NoWrap + auto-size.
                if (text.overflowMode == TextOverflowModes.Ellipsis)
                    text.overflowMode = TextOverflowModes.Truncate;

                EditorUtility.SetDirty(text);
            }
        }

        // ── Compass ───────────────────────────────────────────────────────────

        static void StyleCompass(RectTransform safeArea, PlayerHudController playerHud, int layer)
        {
            GameObject compass = FindDeep(safeArea, "TacticalCompassBar");
            if (compass == null)
                compass = CreateGo("TacticalCompassBar", safeArea, layer);

            RectTransform rt = EnsureRect(compass);
            SetTopCenter(rt, 420f, 32f, new Vector2(0f, -12f));
            StyleGlass(compass, Hex("0F141A", 0.72f), false);

            TMP_Text compassText = FindOrCreateTmp(compass.transform, "CompassText", layer);
            StyleTmp(compassText, 16, FontStyles.Bold, ColText, TextAlignmentOptions.Center, true, 12f, 16f);
            FillParent(compassText.rectTransform);

            if (playerHud != null)
            {
                var so = new SerializedObject(playerHud);
                SetRef(so, "compassText", compassText);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(playerHud);
            }
        }

        // ── Top mission pill ──────────────────────────────────────────────────

        static void StyleTopMissionStrip(RectTransform safeArea, MissionHudController missionHud, int layer)
        {
            GameObject strip = FindDeep(safeArea, "TopMissionStrip");
            if (strip == null)
                strip = CreateGo("TopMissionStrip", safeArea, layer);

            strip.SetActive(true);
            RectTransform rt = EnsureRect(strip);
            SetTopCenter(rt, 860f, 104f, new Vector2(0f, -58f));
            StyleGlass(strip, ColPanel, false);

            // Left amber accent + thin top highlight
            EnsureAccent(strip.transform, "AccentBar", new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(20f, 18f), new Vector2(25f, -18f), ColAmber, layer);
            EnsureAccent(strip.transform, "AccentHairline", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(34f, -5f), new Vector2(-24f, -4f), new Color(0.86f, 0.91f, 0.96f, 0.18f), layer);

            TMP_Text title = FindOrCreateTmp(strip.transform, "MissionTitle", layer);
            TMP_Text progress = FindOrCreateTmp(strip.transform, "ObjectiveProgress", layer);
            TMP_Text resource = FindOrCreateTmp(strip.transform, "ResourceText", layer);

            StyleTmp(title, 24, FontStyles.Bold, ColAmber, TextAlignmentOptions.MidlineLeft, true, 13f, 24f);
            title.overflowMode = TextOverflowModes.Ellipsis;
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.44f, 1f);
            title.rectTransform.offsetMin = new Vector2(36f, -46f);
            title.rectTransform.offsetMax = new Vector2(-8f, -8f);

            StyleTmp(progress, 22, FontStyles.Bold, ColText, TextAlignmentOptions.MidlineRight, true, 12f, 22f);
            progress.overflowMode = TextOverflowModes.Ellipsis;
            progress.rectTransform.anchorMin = new Vector2(0.46f, 1f);
            progress.rectTransform.anchorMax = new Vector2(1f, 1f);
            progress.rectTransform.offsetMin = new Vector2(8f, -46f);
            progress.rectTransform.offsetMax = new Vector2(-34f, -8f);

            StyleTmp(resource, 18, FontStyles.Normal, ColTextSoft, TextAlignmentOptions.MidlineLeft, true, 12f, 18f);
            resource.rectTransform.anchorMin = new Vector2(0f, 0f);
            resource.rectTransform.anchorMax = new Vector2(1f, 0f);
            resource.rectTransform.offsetMin = new Vector2(38f, 32f);
            resource.rectTransform.offsetMax = new Vector2(-34f, 60f);

            // Progress bar track + fill
            GameObject barGo = FindOrCreateChild(strip.transform, "ObjectiveProgressBar", layer);
            RectTransform barRt = EnsureRect(barGo);
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.offsetMin = new Vector2(38f, 14f);
            barRt.offsetMax = new Vector2(-34f, 22f);
            Image barBg = EnsureImage(barGo, null, Image.Type.Simple, ColBarTrack, false);

            Image barFill = EnsureImage(FindOrCreateChild(barGo.transform, "Fill", layer), null, Image.Type.Simple, ColAmber, false);
            RectTransform fillRt = barFill.rectTransform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            // Keep title/progress/resource accessible even if the old builder parented them elsewhere.
            if (missionHud != null)
            {
                title.transform.SetParent(strip.transform, false);
                progress.transform.SetParent(strip.transform, false);
                resource.transform.SetParent(strip.transform, false);

                var so = new SerializedObject(missionHud);
                SetRef(so, "missionTitleText", title);
                SetRef(so, "objectiveProgressText", progress);
                SetRef(so, "resourceText", resource);
                SetRef(so, "objectiveProgressFill", barFill);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(missionHud);
            }

            // Ensure the pill renders above the compass / other top-center children.
            strip.transform.SetSiblingIndex(Mathf.Min(strip.transform.GetSiblingIndex(), safeArea.childCount - 1));
            HideChildIfExists(safeArea, "TopBar");
        }

        // ── Stealth / capture bars ────────────────────────────────────────────

        static void StyleStealthAndCapture(RectTransform safeArea, PlayerHudController playerHud, int layer)
        {
            GameObject stealth = FindDeep(safeArea, "StealthMeterRoot");
            if (stealth != null)
            {
                RectTransform rt = EnsureRect(stealth);
                SetTopCenter(rt, 320f, 36f, new Vector2(0f, -172f));
                StyleGlass(stealth, ColPanel, false);

                Image fill = FindDeep(stealth.transform, "StealthMeterFill")?.GetComponent<Image>();
                if (fill == null)
                    fill = EnsureImage(FindOrCreateChild(stealth.transform, "StealthMeterFill", layer), null, Image.Type.Simple, ColAmber, false);
                else
                {
                    fill.sprite = null;
                    fill.type = Image.Type.Simple;
                    fill.raycastTarget = false;
                }
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = Vector2.one;
                fill.rectTransform.offsetMin = new Vector2(5f, 5f);
                fill.rectTransform.offsetMax = new Vector2(-5f, -5f);
                EditorUtility.SetDirty(fill);

                TMP_Text status = FindDeep(stealth.transform, "StealthStatusText")?.GetComponent<TMP_Text>();
                if (status == null)
                    status = FindOrCreateTmp(stealth.transform, "StealthStatusText", layer);
                StyleTmp(status, 14, FontStyles.Bold, ColText, TextAlignmentOptions.Center, true, 10f, 14f);
                FillParent(status.rectTransform);

                if (playerHud != null)
                {
                    var so = new SerializedObject(playerHud);
                    SetGoRef(so, "stealthMeterRoot", stealth);
                    SetRef(so, "stealthMeterFill", fill);
                    SetRef(so, "stealthStatusText", status);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(playerHud);
                }
            }

            GameObject capture = FindDeep(safeArea, "CaptureBarRoot");
            if (capture != null)
            {
                RectTransform rt = EnsureRect(capture);
                SetTopCenter(rt, 380f, 44f, new Vector2(0f, -216f));
                StyleGlass(capture, ColPanel, false);

                Image fill = FindDeep(capture.transform, "CaptureBarFill")?.GetComponent<Image>();
                if (fill == null)
                    fill = EnsureImage(FindOrCreateChild(capture.transform, "CaptureBarFill", layer), null, Image.Type.Simple, ColEmerald, false);
                else
                {
                    fill.sprite = null;
                    fill.type = Image.Type.Simple;
                    fill.raycastTarget = false;
                }
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = Vector2.one;
                fill.rectTransform.offsetMin = new Vector2(5f, 5f);
                fill.rectTransform.offsetMax = new Vector2(-5f, -5f);
                EditorUtility.SetDirty(fill);

                TMP_Text status = FindDeep(capture.transform, "CaptureStatusText")?.GetComponent<TMP_Text>();
                if (status == null)
                    status = FindOrCreateTmp(capture.transform, "CaptureStatusText", layer);
                StyleTmp(status, 15, FontStyles.Bold, ColText, TextAlignmentOptions.Center, true, 10f, 15f);
                FillParent(status.rectTransform);

                if (playerHud != null)
                {
                    var so = new SerializedObject(playerHud);
                    SetGoRef(so, "stealthMeterRoot", stealth);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        // ── Bottom-right weapon / ammo card ───────────────────────────────────

        static void StyleWeaponCard(RectTransform safeArea, PlayerHudController playerHud, int layer)
        {
            GameObject card = FindDeep(safeArea, "TacticalWeaponHealthCard");
            if (card == null)
                card = CreateGo("TacticalWeaponHealthCard", safeArea, layer);

            RectTransform rt = EnsureRect(card);
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = new Vector2(360f, 126f);
            rt.anchoredPosition = new Vector2(-24f, 24f);
            StyleGlass(card, ColPanel, false);

            EnsureAccent(card.transform, "AccentBar", new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(8f, 16f), new Vector2(13f, -16f), ColAmber, layer);

            TMP_Text weaponName = FindOrCreateTmp(card.transform, "WeaponNameText", layer);
            StyleTmp(weaponName, 19, FontStyles.Bold, ColText, TextAlignmentOptions.MidlineLeft, true, 12f, 19f);
            StretchRegion(weaponName.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(26f, -40f), new Vector2(-16f, -10f));

            TMP_Text ammo = FindOrCreateTmp(card.transform, "AmmoText", layer);
            StyleTmp(ammo, 44, FontStyles.Bold, ColAmber, TextAlignmentOptions.MidlineRight, true, 18f, 44f);
            StretchRegion(ammo.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(26f, -86f), new Vector2(-16f, -42f));

            TMP_Text hp = FindOrCreateTmp(card.transform, "PlayerHpText", layer);
            StyleTmp(hp, 15, FontStyles.Bold, ColText, TextAlignmentOptions.MidlineLeft, true, 11f, 15f);
            StretchRegion(hp.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(26f, 20f), new Vector2(-16f, 38f));

            GameObject hpBgGo = FindOrCreateChild(card.transform, "PlayerHpBarBg", layer);
            RectTransform hpBgRt = EnsureRect(hpBgGo);
            hpBgRt.anchorMin = new Vector2(0f, 0f);
            hpBgRt.anchorMax = new Vector2(1f, 0f);
            hpBgRt.offsetMin = new Vector2(26f, 8f);
            hpBgRt.offsetMax = new Vector2(-16f, 16f);
            Image hpBg = EnsureImage(hpBgGo, null, Image.Type.Simple, ColBarTrack, false);

            // Collapse legacy duplicate fills (older builders created two children with the same name).
            Image hpFill = null;
            var duplicateFills = new List<GameObject>();
            foreach (Transform child in hpBgGo.transform)
            {
                if (child.name != "PlayerHpBarFill")
                    continue;
                Image childImg = child.GetComponent<Image>();
                if (hpFill == null && childImg != null)
                    hpFill = childImg;
                else
                    duplicateFills.Add(child.gameObject);
            }
            foreach (GameObject dup in duplicateFills)
                Object.DestroyImmediate(dup);

            if (hpFill == null)
                hpFill = EnsureImage(FindOrCreateChild(hpBgGo.transform, "PlayerHpBarFill", layer), null, Image.Type.Simple, ColEmerald, false);
            else
            {
                hpFill.sprite = null;
                hpFill.type = Image.Type.Simple;
                hpFill.raycastTarget = false;
                if (hpFill.transform.parent != hpBgGo.transform)
                    hpFill.transform.SetParent(hpBgGo.transform, false);
            }
            hpFill.color = ColEmerald;
            hpFill.rectTransform.anchorMin = Vector2.zero;
            hpFill.rectTransform.anchorMax = Vector2.one;
            hpFill.rectTransform.offsetMin = Vector2.zero;
            hpFill.rectTransform.offsetMax = Vector2.zero;
            EditorUtility.SetDirty(hpFill);

            // Keep visual order: accent, weapon, ammo, hp text, bar on top of card background.
            weaponName.transform.SetAsFirstSibling();
            EnsureAccent(card.transform, "AccentBar", new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(8f, 16f), new Vector2(13f, -16f), ColAmber, layer).transform.SetSiblingIndex(0);

            HideChildIfExists(card.transform, "HpPanel");
            HideChildIfExists(card.transform, "AmmoPanel");
            HideChildIfExists(safeArea, "HpBarBackground");
            HideChildIfExists(safeArea, "AmmoBackground");

            if (playerHud != null)
            {
                var so = new SerializedObject(playerHud);
                SetRef(so, "weaponNameText", weaponName);
                SetRef(so, "ammoText", ammo);
                SetRef(so, "playerHpText", hp);
                SetRef(so, "playerHpBarFill", hpFill);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(playerHud);
            }

            // Legacy duplicates under GameplayHUD stay hidden.
            GameObject legacyHud = FindDeep(safeArea, "GameplayHUD");
            if (legacyHud != null)
            {
                HideChildIfExists(legacyHud.transform, "CameraModeText");
                HideChildIfExists(legacyHud.transform, "WeaponNameText");
                HideChildIfExists(legacyHud.transform, "AmmoText");
                HideChildIfExists(legacyHud.transform, "PlayerHPBar");
            }
        }

        // ── Touch controls: joystick + bottom-right action cluster ────────────

        static void StyleTouchControls(RectTransform safeArea, TouchInputSource touchInput, int layer)
        {
            GameObject touchRoot = FindDeep(safeArea, "TouchControlsRoot");
            Transform searchRoot = touchRoot != null ? touchRoot.transform : safeArea;

            // Joystick
            GameObject joyBase = FindDeep(safeArea, "JoystickBase");
            if (joyBase != null)
            {
                var baseRt = joyBase.GetComponent<RectTransform>();
                if (baseRt) baseRt.sizeDelta = new Vector2(236f, 236f);
                Image baseImg = joyBase.GetComponent<Image>();
                if (baseImg)
                {
                    baseImg.sprite = _sCircleRing;
                    baseImg.type = Image.Type.Simple;
                    baseImg.color = new Color(0.82f, 0.88f, 0.94f, 0.42f);
                    EditorUtility.SetDirty(baseImg);
                }

                Transform handle = joyBase.transform.Find("Handle");
                if (handle != null)
                {
                    var handleRt = handle.GetComponent<RectTransform>();
                    if (handleRt) handleRt.sizeDelta = new Vector2(86f, 86f);
                    Image handleImg = handle.GetComponent<Image>();
                    if (handleImg)
                    {
                        handleImg.sprite = _sCircleSolid;
                        handleImg.type = Image.Type.Simple;
                        handleImg.color = new Color(0.93f, 0.95f, 0.98f, 0.78f);
                        EditorUtility.SetDirty(handleImg);
                    }
                }
            }

            // Legacy camera toggle stays hidden.
            HideChildIfExists(searchRoot, "CameraToggleButton");
            HideChildIfExists(searchRoot, "CameraModeText");

            GameObject fire = FindDeep(searchRoot, "FireButton");
            if (fire != null)
            {
                StyleDiscButton(fire, 168f, 168f, new Vector2(1f, 0f), new Vector2(-104f, 254f),
                    ColActionFill, ColAmber, ColAmberPressed, _sIconFire, 72f, 0f, null, layer);
                if (touchInput != null && touchInput.LookArea != null)
                {
                    TouchButton tb = fire.GetComponent<TouchButton>();
                    if (tb != null)
                        TouchHudBuilder.WireFireButtonDragLook(tb, touchInput.LookArea);
                }
            }

            GameObject aim = FindDeep(searchRoot, "AimButton");
            if (aim != null)
                StyleDiscButton(aim, 100f, 100f, new Vector2(1f, 0f), new Vector2(-252f, 288f),
                    ColActionFill, ColColdWhite, ColButtonPressed, _sIconAim, 50f, 0f, null, layer);

            GameObject reload = FindDeep(searchRoot, "ReloadButton");
            if (reload != null)
                StyleDiscButton(reload, 88f, 88f, new Vector2(1f, 0f), new Vector2(-254f, 394f),
                    ColActionFill, ColColdWhite, ColButtonPressed, _sIconReload, 42f, 0f, null, layer);

            GameObject crouch = FindDeep(searchRoot, "CrouchButton");
            if (crouch != null)
                StyleDiscButton(crouch, 88f, 88f, new Vector2(1f, 0f), new Vector2(-150f, 416f),
                    ColActionFill, ColColdWhite, ColButtonPressed, _sIconCrouch, 42f, 0f, null, layer);

            GameObject jump = FindDeep(searchRoot, "JumpButton");
            if (jump != null)
                StyleDiscButton(jump, 88f, 88f, new Vector2(1f, 0f), new Vector2(-54f, 396f),
                    ColActionFill, ColColdWhite, ColButtonPressed, _sIconJump, 42f, 0f, null, layer);

            GameObject detonate = FindDeep(searchRoot, "DetonateButton");
            if (detonate != null)
                StyleDiscButton(detonate, 100f, 100f, new Vector2(1f, 0f), new Vector2(-256f, 512f),
                    ColActionFill, ColAmber, ColAmberPressed, _sIconDetonate, 40f, 10f, "PATLAT", layer, ColAmber);

            GameObject interact = FindDeep(searchRoot, "InteractButton");
            if (interact != null)
                StyleDiscButton(interact, 112f, 112f, new Vector2(1f, 0f), new Vector2(-124f, 528f),
                    ColActionFill, ColCyanGreen, new Color(0.14f, 0.55f, 0.42f, 0.94f), _sIconInteract, 42f, 12f, "MEVZ\u0130", layer, ColCyanGreen);

            // Throw/switch weapon button sits left of the weapon card.
            GameObject swap = FindDeep(safeArea, "SwitchWeaponButton");
            if (swap != null)
            {
                StyleDiscButton(swap, 84f, 84f, new Vector2(1f, 0f), new Vector2(-438f, 80f),
                    ColActionFill, ColColdWhite, ColButtonPressed, _sIconSwap, 40f, 0f, null, layer);
                HideChildIfExists(swap.transform, "Label");
            }
        }

        // ── Settings gear button (top-right) ──────────────────────────────────

        static void StyleSettingsOpenButton(RectTransform safeArea, int layer)
        {
            GameObject openBtn = FindDeep(safeArea, "SettingsOpenButton");
            if (openBtn == null)
                openBtn = FindDeep(safeArea, "PauseButton");
            if (openBtn == null)
                return;

            StyleDiscButton(openBtn, 72f, 72f, new Vector2(1f, 1f), new Vector2(-48f, -48f),
                ColActionFill, ColColdWhite, ColButtonPressed, _sIconGear, 34f, 0f, null, layer);
            HideChildIfExists(openBtn.transform, "Label");
            HideChildIfExists(safeArea, "TopMenuButton");
        }

        // ── Center HUD (crosshair / hitmarker / damage / kill confirm) ────────

        static void StyleCenterHud(RectTransform safeArea, PlayerHudController playerHud, int layer)
        {
            if (playerHud == null)
                return;

            GameObject hitmarker = FindDeep(safeArea, "HitmarkerGraphic");
            if (hitmarker != null)
            {
                Image img = EnsureImage(hitmarker, _sHitmarker, Image.Type.Simple, new Color(1f, 0.32f, 0.30f, 1f), false);
                img.preserveAspect = true;
                var so = new SerializedObject(playerHud);
                SetRef(so, "hitmarkerGraphic", img);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            GameObject killBanner = FindDeep(safeArea, "KillConfirmBanner");
            if (killBanner != null)
            {
                TMP_Text killText = FindDeep(killBanner.transform, "KillConfirmText")?.GetComponent<TMP_Text>();
                if (killText != null)
                {
                    StyleTmp(killText, 18, FontStyles.Bold, ColAmber, TextAlignmentOptions.Center, true, 12f, 18f);
                    FillParent(killText.rectTransform);
                }
            }
        }

        static void StyleInteractionPrompt(RectTransform safeArea, int layer)
        {
            GameObject prompt = FindDeep(safeArea, "InteractionPromptText");
            if (prompt == null)
                return;

            TMP_Text tmp = prompt.GetComponent<TMP_Text>();
            if (tmp == null)
                return;

            StyleTmp(tmp, 20, FontStyles.Bold, ColCyanGreen, TextAlignmentOptions.Center, true, 14f, 20f);
            RectTransform rt = tmp.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(580f, 46f);
            rt.anchoredPosition = new Vector2(0f, 188f);

            Shadow shadow = prompt.GetComponent<Shadow>();
            if (shadow == null)
                shadow = prompt.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            shadow.useGraphicAlpha = true;
        }

        // ── Result layer (isolated above the whole gameplay HUD) ──────────────

        static void StyleResultLayer(RectTransform safeArea, MissionHudController missionHud, PlayerHudController playerHud, int layer)
        {
            if (missionHud == null)
                return;

            var mso = new SerializedObject(missionHud);
            SerializedProperty resultPanelProp = mso.FindProperty("resultPanel");
            GameObject resultPanel = resultPanelProp != null ? resultPanelProp.objectReferenceValue as GameObject : null;
            if (resultPanel == null)
                resultPanel = FindDeep(safeArea, "ResultPanel");
            if (resultPanel == null)
                return;

            // ResultLayer is the last child of SafeAreaRoot so it renders above every other HUD root.
            GameObject layerGo = FindOrCreateChild(safeArea, "ResultLayer", layer);
            RectTransform layerRt = EnsureRect(layerGo);
            FillParent(layerRt);
            layerGo.transform.SetAsLastSibling();

            GameObject dimmerGo = FindOrCreateChild(layerGo.transform, "ResultDimmer", layer);
            RectTransform dimmerRt = EnsureRect(dimmerGo);
            FillParent(dimmerRt);
            EnsureImage(dimmerGo, null, Image.Type.Simple, ColDimmer, true);
            dimmerGo.transform.SetSiblingIndex(0);
            if (IsEditorInactiveState(dimmerGo))
                dimmerGo.SetActive(true); // runtime Awake hides it again; keep scene preview clean

            if (resultPanel.transform.parent != layerGo.transform)
                resultPanel.transform.SetParent(layerGo.transform, false);
            resultPanel.transform.SetAsLastSibling();

            RectTransform panelRt = EnsureRect(resultPanel);
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.sizeDelta = new Vector2(900f, 470f);
            panelRt.anchoredPosition = Vector2.zero;
            StyleGlass(resultPanel, ColPanelStrong, true);

            EnsureAccent(resultPanel.transform, "ResultAccentTop", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(28f, -6f), new Vector2(-28f, -2f), ColAmber, layer);
            EnsureAccent(resultPanel.transform, "ResultDivider", new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(64f, 150f), new Vector2(-64f, 152f), new Color(0.82f, 0.88f, 0.94f, 0.22f), layer);

            TMP_Text eyebrow = FindOrCreateTmp(resultPanel.transform, "ResultEyebrow", layer);
            eyebrow.text = "G\u00D6REV RAPORU";
            StyleTmp(eyebrow, 16, FontStyles.Bold, ColMuted, TextAlignmentOptions.Center, false, 10f, 16f);
            eyebrow.characterSpacing = 8f;
            StretchRegion(eyebrow.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -54f), new Vector2(-24f, -24f));

            TMP_Text title = FindOrCreateTmp(resultPanel.transform, "ResultTitle", layer);
            StyleTmp(title, 46, FontStyles.Bold, ColAmber, TextAlignmentOptions.Center, true, 24f, 46f);
            StretchRegion(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -126f), new Vector2(-24f, -62f));

            TMP_Text reason = FindOrCreateTmp(resultPanel.transform, "ResultReason", layer);
            StyleTmp(reason, 21, FontStyles.Normal, ColTextSoft, TextAlignmentOptions.Top, true, 14f, 22f);
            reason.textWrappingMode = TextWrappingModes.Normal;
            reason.overflowMode = TextOverflowModes.Overflow;
            StretchRegion(reason.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -222f), new Vector2(-40f, -134f));

            Button restart = StyleResultButton(resultPanel.transform, "RestartButton", "YEN\u0130DEN BA\u015ELAT", ColAmber, ColDarkText, layer);
            Button mainMenu = StyleResultButton(resultPanel.transform, "MainMenuButton", "ANA MEN\u00DC", ColActionFillLit, ColText, layer);
            Button nextLevel = StyleResultButton(resultPanel.transform, "NextLevelButton", "SONRAK\u0130 B\u00D6L\u00DCM", ColEmerald, ColDarkText, layer);

            // Initial layout (runtime MissionHudController.LayoutResultButtons() re-centers dynamic rows).
            SetResultButtonRect(restart, -280f);
            SetResultButtonRect(mainMenu, 0f);
            SetResultButtonRect(nextLevel, 280f);

            mso = new SerializedObject(missionHud);
            SetGoRef(mso, "resultDimmer", dimmerGo);
            SetGoRef(mso, "resultPanel", resultPanel);
            SetRef(mso, "resultTitleText", title);
            SetRef(mso, "resultReasonText", reason);
            SetRef(mso, "restartButton", restart);
            SetRef(mso, "mainMenuButton", mainMenu);
            SetRef(mso, "nextLevelButton", nextLevel);
            mso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(missionHud);

            dimmerGo.SetActive(false);
            resultPanel.SetActive(false);
            EditorUtility.SetDirty(layerGo);
        }

        static Button StyleResultButton(Transform parent, string name, string text, Color fill, Color labelColor, int layer)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : CreateGo(name, parent, layer);
            RectTransform rt = EnsureRect(go);
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(252f, 72f);

            Image img = EnsureImage(go, _sGlass, Image.Type.Sliced, fill, true);
            Button btn = go.GetComponent<Button>();
            if (btn == null) btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.05f, 1.05f, 1.05f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            EditorUtility.SetDirty(btn);

            TMP_Text label = FindOrCreateTmp(go.transform, "Label", layer);
            label.text = text;
            StyleTmp(label, 22, FontStyles.Bold, labelColor, TextAlignmentOptions.Center, true, 14f, 24f);
            label.gameObject.SetActive(true);
            FillParent(label.rectTransform);
            EditorUtility.SetDirty(go);
            return btn;
        }

        static void SetResultButtonRect(Button button, float x)
        {
            if (!button) return;
            RectTransform rt = button.GetComponent<RectTransform>();
            if (!rt) return;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(252f, 72f);
            rt.anchoredPosition = new Vector2(x, 76f);
        }

        // ── HUD isolation wiring ──────────────────────────────────────────────

        static void WireIsolation(RectTransform safeArea, MissionHudController missionHud, int layer)
        {
            if (missionHud == null)
                return;

            var so = new SerializedObject(missionHud);

            GameObject gameplayHud = FindDeep(safeArea, "GameplayHUD");
            CanvasGroup gameplayGroup = EnsureCanvasGroup(gameplayHud);
            SetRef(so, "gameplayHudGroup", gameplayGroup);

            string[] isolateNames =
            {
                "GameplayHUD", "TouchControlsRoot", "TopMissionStrip", "TacticalCompassBar",
                "TacticalWeaponHealthCard", "SettingsOpenButton", "SwitchWeaponButton",
                "StealthMeterRoot", "CaptureBarRoot", "HeatBarRoot", "InteractionPromptText"
            };

            var groups = new List<CanvasGroup>();
            foreach (string name in isolateNames)
            {
                GameObject go = name == "GameplayHUD" ? gameplayHud : FindDeep(safeArea, name);
                if (go == null) continue;
                CanvasGroup group = EnsureCanvasGroup(go);
                if (group != null && !groups.Contains(group))
                    groups.Add(group);
            }

            SerializedProperty arr = so.FindProperty("hudIsolationGroups");
            if (arr != null && arr.isArray)
            {
                arr.arraySize = groups.Count;
                for (int i = 0; i < groups.Count; i++)
                    arr.GetArrayElementAtIndex(i).objectReferenceValue = groups[i];
            }

            string[] fadeNames = { "DirectionalDamageIndicator", "KillConfirmBanner" };
            var fadeGroups = new List<CanvasGroup>();
            foreach (string name in fadeNames)
            {
                GameObject go = FindDeep(safeArea, name);
                CanvasGroup group = go != null ? go.GetComponent<CanvasGroup>() : null;
                if (group != null)
                    fadeGroups.Add(group);
            }

            SerializedProperty fadeArr = so.FindProperty("hudFadeGroups");
            if (fadeArr != null && fadeArr.isArray)
            {
                fadeArr.arraySize = fadeGroups.Count;
                for (int i = 0; i < fadeGroups.Count; i++)
                    fadeArr.GetArrayElementAtIndex(i).objectReferenceValue = fadeGroups[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(missionHud);
        }

        static CanvasGroup EnsureCanvasGroup(GameObject go)
        {
            if (go == null) return null;
            CanvasGroup group = go.GetComponent<CanvasGroup>();
            if (group == null) group = go.AddComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            EditorUtility.SetDirty(group);
            return group;
        }

        // ── Disc button styling ───────────────────────────────────────────────

        static void StyleDiscButton(GameObject go, float w, float h, Vector2 anchor, Vector2 pos,
            Color fill, Color ringColor, Color pressedColor, Sprite icon, float iconSize,
            float iconYOffset, string labelText, int layer, Color? labelColor = null)
        {
            if (go == null) return;
            RectTransform rt = EnsureRect(go);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = pos;

            Image bg = EnsureImage(go, _sCircleSolid, Image.Type.Simple, fill, true);
            bg.preserveAspect = false;

            GameObject ringGo = FindOrCreateChild(go.transform, "Ring", layer);
            RectTransform ringRt = EnsureRect(ringGo);
            FillParent(ringRt);
            Image ringImg = EnsureImage(ringGo, _sCircleRing, Image.Type.Simple, ringColor, false);
            ringImg.preserveAspect = false;
            ringGo.transform.SetAsFirstSibling();

            GameObject iconGo = FindOrCreateChild(go.transform, "Icon", layer);
            RectTransform iconRt = EnsureRect(iconGo);
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.sizeDelta = new Vector2(iconSize, iconSize);
            iconRt.anchoredPosition = new Vector2(0f, iconYOffset);
            Image iconImg = EnsureImage(iconGo, icon, Image.Type.Simple, ColText, false);
            iconImg.preserveAspect = true;

            Transform labelT = go.transform.Find("Label");
            if (!string.IsNullOrEmpty(labelText))
            {
                TMP_Text label = labelT != null ? labelT.GetComponent<TMP_Text>() : null;
                if (label == null)
                {
                    label = FindOrCreateTmp(go.transform, "Label", layer);
                    labelT = label.transform;
                }
                label.text = labelText;
                StyleTmp(label, 12, FontStyles.Bold, labelColor ?? ColText, TextAlignmentOptions.Center, true, 9f, 12f);
                StretchRegion(label.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(8f, 6f), new Vector2(-8f, 32f));
                label.gameObject.SetActive(true);
            }
            else if (labelT != null)
            {
                labelT.gameObject.SetActive(false);
            }

            Button btn = go.GetComponent<Button>();
            if (btn != null)
            {
                // TouchButton drives the press color; disable Selectable transition to avoid fighting it.
                btn.transition = Selectable.Transition.None;
                btn.targetGraphic = bg;
                EditorUtility.SetDirty(btn);
            }

            TouchButton touch = go.GetComponent<TouchButton>();
            if (touch != null)
            {
                var tbSo = new SerializedObject(touch);
                SetRef(tbSo, "targetGraphic", bg);
                SerializedProperty normalProp = tbSo.FindProperty("normalColor");
                if (normalProp != null) normalProp.colorValue = fill;
                SerializedProperty pressedProp = tbSo.FindProperty("pressedColor");
                if (pressedProp != null) pressedProp.colorValue = pressedColor;
                tbSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(touch);
            }

            EditorUtility.SetDirty(go);
        }

        // ── UI helpers ────────────────────────────────────────────────────────

        static bool IsEditorInactiveState(GameObject go) => go != null && !go.activeSelf;

        static Color Hex(string hex, float alpha)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            c.a = alpha;
            return c;
        }

        static Color NewColor(float r, float g, float b, float a) => new Color(r, g, b, a);

        static GameObject CreateGo(string name, Transform parent, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            return go;
        }

        static RectTransform EnsureRect(GameObject go)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            return rt;
        }

        static void FillParent(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void SetTopCenter(RectTransform rt, float width, float height, Vector2 pos)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = pos;
        }

        static void StretchRegion(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        static Image EnsureImage(GameObject go, Sprite sprite, Image.Type type, Color color, bool raycast)
        {
            Image img = GetOrAdd<Image>(go);
            img.sprite = sprite;
            img.type = type;
            img.color = color;
            img.raycastTarget = raycast;
            img.preserveAspect = false;
            if (type == Image.Type.Sliced)
                img.fillCenter = true;
            EditorUtility.SetDirty(img);
            return img;
        }

        static void StyleGlass(GameObject go, Color color, bool raycast)
        {
            Image img = GetOrAdd<Image>(go);
            img.sprite = _sGlass;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = raycast;
            img.fillCenter = true;
            img.preserveAspect = false;
            EditorUtility.SetDirty(img);
        }

        static Image EnsureAccent(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Color color, int layer)
        {
            GameObject go = FindOrCreateChild(parent, name, layer);
            RectTransform rt = EnsureRect(go);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            Image img = GetOrAdd<Image>(go);
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            EditorUtility.SetDirty(img);
            return img;
        }

        static TMP_Text FindOrCreateTmp(Transform parent, string name, int layer)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                TMP_Text t = existing.GetComponent<TMP_Text>();
                if (t != null) return t;
                return existing.gameObject.AddComponent<TextMeshProUGUI>();
            }

            GameObject go = CreateGo(name, parent, layer);
            return go.AddComponent<TextMeshProUGUI>();
        }

        static void StyleTmp(TMP_Text t, int fontSize, FontStyles style, Color color,
            TextAlignmentOptions align, bool autoSize, float minSize, float maxSize)
        {
            if (_font != null)
            {
                t.font = _font;
                if (_font.material != null)
                    t.fontSharedMaterial = _font.material;
            }

            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.enableAutoSizing = autoSize;
            if (autoSize)
            {
                t.fontSizeMin = minSize;
                t.fontSizeMax = maxSize;
            }
            t.overflowMode = TextOverflowModes.Overflow;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            EditorUtility.SetDirty(t);
        }

        static GameObject FindOrCreateChild(Transform parent, string name, int layer)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return existing.gameObject;
            return CreateGo(name, parent, layer);
        }

        static void HideChildIfExists(Transform parent, string name)
        {
            if (parent == null) return;
            Transform child = parent.Find(name);
            if (child != null)
            {
                child.gameObject.SetActive(false);
                EditorUtility.SetDirty(child.gameObject);
            }
        }

        static GameObject FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root.gameObject;
            for (int i = 0; i < root.childCount; i++)
            {
                GameObject found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        static RectTransform FindAnyRect(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                GameObject found = FindDeep(root.transform, name);
                if (found != null)
                {
                    RectTransform rt = found.GetComponent<RectTransform>();
                    return rt != null ? rt : found.AddComponent<RectTransform>();
                }
            }
            return null;
        }

        static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            T[] results = Object.FindObjectsByType<T>(FindObjectsInactive.Include);
            foreach (T r in results)
            {
                if (r != null && r.gameObject.scene == scene)
                    return r;
            }
            return null;
        }

        static void SetRef(SerializedObject so, string fieldName, Object value)
        {
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
                prop.objectReferenceValue = value;
        }

        static void SetGoRef(SerializedObject so, string fieldName, GameObject value)
        {
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
                prop.objectReferenceValue = value;
        }
    }
}
