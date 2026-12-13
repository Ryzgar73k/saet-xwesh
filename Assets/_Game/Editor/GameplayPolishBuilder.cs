using System;
using System.Collections.Generic;
using System.IO;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Progression;
using MobileTacticalFPS.UI;
using MobileTacticalFPS.Weapons;
using FpsGame.Gameplay;
using FpsGame.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Second polish pass over the already-built scenes: label fitting, a jump
    /// button above the left joystick, a real main-menu front page, brighter
    /// enemies, scattered desert vegetation and missing level config links.
    /// </summary>
    public static class GameplayPolishBuilder
    {
        private const string SceneDir = "Assets/_Game/Scenes";
        private const string MaterialDir = "Assets/_Game/Materials";

        private static readonly string[] GameplayScenes =
        {
            SceneDir + "/Level01_MineAmbush.unity",
            SceneDir + "/Level02_RpgConvoy.unity",
            SceneDir + "/Level03_DroneDefense.unity",
            SceneDir + "/Level04_HelicopterDown.unity",
            SceneDir + "/Level05_BixiAntiAir.unity",
            SceneDir + "/Level06_ConvoyInfantry.unity",
            SceneDir + "/Level07_CombinedArms.unity",
            SceneDir + "/Level08_HangarRaid.unity",
            SceneDir + "/Phase1_Sandbox.unity"
        };

        private const string MainMenuScene = SceneDir + "/MainMenu.unity";

        private static readonly Dictionary<string, string> LevelConfigByScene = new Dictionary<string, string>
        {
            { "Level01_MineAmbush", "Assets/_Game/Data/LevelConfig_01_MineAmbush.asset" },
            { "Level02_RpgConvoy", "Assets/_Game/Data/LevelConfig_02_RpgConvoy.asset" },
            { "Level03_DroneDefense", "Assets/_Game/Data/LevelConfig_03_DroneDefense.asset" },
            { "Level04_HelicopterDown", "Assets/_Game/Data/LevelConfig_04_HelicopterDown.asset" },
            { "Level05_BixiAntiAir", "Assets/_Game/Data/LevelConfig_05_BixiAntiAir.asset" },
            { "Level06_ConvoyInfantry", "Assets/_Game/Data/LevelConfig_06_ConvoyInfantry.asset" },
            { "Level07_CombinedArms", "Assets/_Game/Data/LevelConfig_07_CombinedArms.asset" },
            { "Level08_HangarRaid", "Assets/_Game/Data/LevelConfig_08_HangarRaid.asset" }
        };

        private static Sprite _pillSprite;
        private static Sprite _roundedSprite;
        private static Sprite _circleSprite;
        private static TMP_FontAsset _uiFont;
        private static Material _enemyMarkerMaterial;
        private static Material _barkMaterial;
        private static Material _leafMaterialA;
        private static Material _leafMaterialB;
        private static Material _leafMaterialC;
        private static Material _rockMaterial;
        private static Material _bushMaterial;

        [MenuItem("MobileTacticalFPS/Apply Gameplay Polish")]
        public static void ApplyAll()
        {
            try
            {
                EditorSceneManager.SaveOpenScenes();
                LoadUiAssets();
                UpgradePlayerPrefab();
                UpgradeEnemyPrefab();

                foreach (string path in GameplayScenes)
                {
                    if (File.Exists(path))
                        PolishGameplayScene(path);
                }

                PolishMainMenu();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[Polish] COMPLETE: labels, jump button, menu pages, enemies and vegetation updated.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[Polish] FAILED: " + ex);
                throw;
            }
        }

        private static void LoadUiAssets()
        {
            _pillSprite = LoadSprite("Assets/_Game/UI/UI_Pill.png");
            _roundedSprite = LoadSprite("Assets/_Game/UI/UI_Rounded.png");
            _circleSprite = LoadSprite("Assets/_Game/UI/UI_Circle.png");
            _uiFont = TMP_Settings.defaultFontAsset;
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite)
                return sprite;

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ------------------------------------------------------------------
        // Gameplay scenes
        // ------------------------------------------------------------------
        private static void PolishGameplayScene(string path)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            EnsureMissionSetup(scene);
            TuneLevelSpecifics(scene);
            EnsureJumpButton(scene);
            AddScopeOverlay(scene);
            EnsureAudioControls(scene);
            FitAllLabels(scene);
            BrightenEnemies(scene);
            AddVegetation(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void EnsureMissionSetup(Scene scene)
        {
            if (scene.name == "Phase1_Sandbox")
            {
                // The sandbox is a free-play scene and intentionally has no mission flow.
                MissionManager sandboxMission = UnityEngine.Object.FindAnyObjectByType<MissionManager>(FindObjectsInactive.Include);
                if (sandboxMission && sandboxMission.Config == null)
                    UnityEngine.Object.DestroyImmediate(sandboxMission.gameObject);
                return;
            }

            string configPath;
            LevelConfigByScene.TryGetValue(scene.name, out configPath);
            LevelConfig config = string.IsNullOrEmpty(configPath)
                ? null
                : AssetDatabase.LoadAssetAtPath<LevelConfig>(configPath);

            MissionManager mission = UnityEngine.Object.FindAnyObjectByType<MissionManager>(FindObjectsInactive.Include);
            if (!mission)
            {
                GameObject missionGo = new GameObject("MissionManager");
                mission = missionGo.AddComponent<MissionManager>();
                Debug.Log("[Polish] " + scene.name + ": MissionManager was missing, added.");
            }

            if (!mission)
                return;

            MobileTacticalFPS.Player.PlayerMotor motor =
                UnityEngine.Object.FindAnyObjectByType<MobileTacticalFPS.Player.PlayerMotor>(FindObjectsInactive.Include);

            SerializedObject so = new SerializedObject(mission);
            if (motor)
            {
                SetObjectReferenceIfEmpty(so, "playerMotor", motor);
                SetObjectReferenceIfEmpty(so, "playerHealth", motor.GetComponent<MobileTacticalFPS.Combat.HealthComponent>());
                SetObjectReferenceIfEmpty(so, "cameraController", motor.GetComponent<MobileTacticalFPS.Player.CameraModeController>());
                SetObjectReferenceIfEmpty(so, "inputSource", motor.GetComponent<MobileTacticalFPS.Input.CombinedPlayerInputSource>());
                SetObjectReferenceIfEmpty(so, "weaponController", motor.GetComponent<MobileTacticalFPS.Weapons.WeaponController>());
                SetObjectReferenceIfEmpty(so, "mineController", motor.GetComponent<MobileTacticalFPS.Weapons.MinePlantingController>());
            }

            if (config)
                SetObjectReferenceIfEmpty(so, "levelConfig", config);
            so.ApplyModifiedPropertiesWithoutUndo();

            MissionHudController hud = UnityEngine.Object.FindAnyObjectByType<MissionHudController>(FindObjectsInactive.Include);
            if (hud)
            {
                SerializedObject hudSo = new SerializedObject(hud);
                SetObjectReferenceIfEmpty(hudSo, "missionManager", mission);
                hudSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetObjectReferenceIfEmpty(SerializedObject so, string field, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(field);
            if (prop != null && prop.objectReferenceValue == null && value != null)
                prop.objectReferenceValue = value;
        }

        private static void EnsureJumpButton(Scene scene)
        {
            Transform touchRoot = FindNamedTransform(scene, "TouchControlsRoot");
            if (!touchRoot)
                return;

            TouchInputSource touch = touchRoot.GetComponent<TouchInputSource>();
            if (!touch)
                return;

            Transform existing = touchRoot.Find("JumpButton");
            if (existing)
            {
                WireJumpButton(touch, existing.GetComponent<TouchButton>());
                return;
            }

            GameObject go = CreateUi("JumpButton", touchRoot);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(292f, 486f);
            rt.sizeDelta = new Vector2(156f, 156f);

            Image image = go.AddComponent<Image>();
            image.sprite = _circleSprite;
            image.type = Image.Type.Simple;
            image.color = new Color(0.16f, 0.56f, 0.31f, 0.94f);
            image.raycastTarget = true;

            TouchButton button = go.AddComponent<TouchButton>();
            TMP_Text label = CreateText("Label", go.transform, "ZIPLA", 30f, Color.white, TextAlignmentOptions.Center);
            StretchMargin(label.rectTransform, 0.14f, 0.18f);

            SerializedObject so = new SerializedObject(button);
            SerializedProperty target = so.FindProperty("targetGraphic");
            if (target != null)
                target.objectReferenceValue = image;
            SetColor(so, "normalColor", image.color);
            SetColor(so, "pressedColor", Color.Lerp(image.color, Color.white, 0.35f));
            so.ApplyModifiedPropertiesWithoutUndo();

            WireJumpButton(touch, button);
        }

        private static void WireJumpButton(TouchInputSource touch, TouchButton button)
        {
            if (!touch || !button)
                return;

            SerializedObject so = new SerializedObject(touch);
            SerializedProperty prop = so.FindProperty("jumpButton");
            if (prop == null)
                return;

            if (prop.objectReferenceValue == null)
            {
                prop.objectReferenceValue = button;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ------------------------------------------------------------------
        // Level-specific tuning
        // ------------------------------------------------------------------
        private static void TuneLevelSpecifics(Scene scene)
        {
            switch (scene.name)
            {
                case "Level01_MineAmbush":
                {
                    LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/_Game/Data/LevelConfig_01_MineAmbush.asset");
                    if (config)
                    {
                        config.startingMines = 4;
                        EditorUtility.SetDirty(config);
                    }

                    foreach (ConvoyVehicle vehicle in FindAll<ConvoyVehicle>(scene))
                    {
                        SerializedObject so = new SerializedObject(vehicle);
                        SerializedProperty offset = so.FindProperty("startProgressOffset");
                        if (offset != null && offset.floatValue > 0.06f)
                            offset.floatValue = Mathf.Max(0f, offset.floatValue - 0.08f);
                        SerializedProperty speed = so.FindProperty("moveSpeed");
                        if (speed != null && speed.floatValue > 4.6f)
                            speed.floatValue = 4.6f;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    break;
                }

                case "Level04_HelicopterDown":
                {
                    foreach (AirTarget target in FindAll<AirTarget>(scene))
                    {
                        SerializedObject so = new SerializedObject(target);
                        SerializedProperty speed = so.FindProperty("speed");
                        if (speed != null)
                            speed.floatValue = Mathf.Max(speed.floatValue, 16.5f);
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    break;
                }

                case "Level03_DroneDefense":
                    ExpandAssaultDrones(scene, 6, "Assets/_Game/Data/LevelConfig_03_DroneDefense.asset");
                    break;

                case "Level05_BixiAntiAir":
                    ExpandJets(scene, 5, "Assets/_Game/Data/LevelConfig_05_BixiAntiAir.asset");
                    break;
            }

            AssetDatabase.SaveAssets();
        }

        private static void ExpandAssaultDrones(Scene scene, int wantedCount, string configPath)
        {
            List<AirTarget> drones = new List<AirTarget>();
            foreach (AirTarget target in FindAll<AirTarget>(scene))
            {
                string objectName = target.gameObject.name.ToLowerInvariant();
                string display = target.TargetDisplayName.ToLowerInvariant();
                if (objectName.Contains("drone") || display.Contains("dron"))
                    drones.Add(target);
            }

            if (drones.Count == 0)
                return;

            int originals = drones.Count;
            int guard = 0;
            while (drones.Count < wantedCount && guard++ < 12)
            {
                AirTarget source = drones[drones.Count % originals];
                GameObject clone = UnityEngine.Object.Instantiate(source.gameObject, source.transform.parent);
                clone.name = source.gameObject.name + "_Assault" + drones.Count;
                clone.transform.position = source.transform.position + new Vector3(8f * drones.Count, 3.5f, 0f);

                AirTarget target = clone.GetComponent<AirTarget>();
                if (!target)
                {
                    UnityEngine.Object.DestroyImmediate(clone);
                    break;
                }
                drones.Add(target);
            }

            for (int i = 0; i < drones.Count; i++)
            {
                AirTarget drone = drones[i];
                SerializedObject so = new SerializedObject(drone);
                SetInt(so, "movementMode", 2);
                SetFloat(so, "maxHealth", 90f);
                SetFloat(so, "chaseSpeed", 9.5f + i * 0.45f);
                SetFloat(so, "chasePreferredDistance", 12f + (i % 3) * 2.5f);
                SetFloat(so, "chaseHeightOffset", 3.5f + (i % 2) * 1.8f);
                SetFloat(so, "chaseRocketInterval", Mathf.Max(3.4f, 5.4f - i * 0.2f));
                SetFloat(so, "chaseRocketSpeed", 18f);
                SetFloat(so, "chaseRocketDamage", 12f);
                SetString(so, "targetDisplayName", "Sald\u0131r\u0131 Dronu " + (i + 1));
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(configPath);
            if (config)
            {
                config.targetCountOverride = drones.Count;
                config.objectiveSummary = drones.Count + " sald\u0131r\u0131 dronunu d\u00FC\u015F\u00FCr, \u00FCss\u00FC koru.";
                EditorUtility.SetDirty(config);
            }

            Debug.Log("[Polish] Level03 assault drones: " + drones.Count);
        }

        private static void ExpandJets(Scene scene, int wantedCount, string configPath)
        {
            List<AirTarget> jets = new List<AirTarget>();
            foreach (AirTarget target in FindAll<AirTarget>(scene))
            {
                string objectName = target.gameObject.name.ToLowerInvariant();
                string display = target.TargetDisplayName.ToLowerInvariant();
                if (objectName.Contains("jet") || objectName.Contains("fighter") ||
                    display.Contains("u\u00E7a") || display.Contains("fighter"))
                    jets.Add(target);
            }

            if (jets.Count == 0)
                return;

            int originals = jets.Count;
            int guard = 0;
            while (jets.Count < wantedCount && guard++ < 12)
            {
                AirTarget source = jets[jets.Count % originals];
                GameObject clone = UnityEngine.Object.Instantiate(source.gameObject, source.transform.parent);
                clone.name = source.gameObject.name + "_Escort" + jets.Count;
                clone.transform.position = source.transform.position + new Vector3(-18f * jets.Count, 7f, 0f);

                AirTarget target = clone.GetComponent<AirTarget>();
                if (!target)
                {
                    UnityEngine.Object.DestroyImmediate(clone);
                    break;
                }
                jets.Add(target);
            }

            for (int i = 0; i < jets.Count; i++)
            {
                AirTarget jet = jets[i];
                SerializedObject so = new SerializedObject(jet);
                SetFloat(so, "maxHealth", 140f);
                SetFloat(so, "bulletMultiplier", 1f);
                // Loop the flight path: a jet must never escape and fail the
                // mission before the player has a chance to shoot it down.
                SetInt(so, "endOfPathBehavior", 0);
                SetFloat(so, "speed", 20f + i * 1.5f);
                SetFloat(so, "startNormalizedT", Mathf.Min(0.88f, 0.05f + i * 0.20f));
                SetString(so, "targetDisplayName", "F-16 Sava\u015F U\u00E7a\u011F\u0131 " + (i + 1));
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(configPath);
            if (config)
            {
                config.targetCountOverride = jets.Count;
                config.objectiveSummary = jets.Count + " F-16 sava\u015F u\u00E7a\u011F\u0131n\u0131 indir.";
                EditorUtility.SetDirty(config);
            }

            Debug.Log("[Polish] Level05 jets: " + jets.Count);
        }

        private static void SetInt(SerializedObject so, string field, int value)
        {
            SerializedProperty prop = so.FindProperty(field);
            if (prop != null)
                prop.intValue = value;
        }

        private static void SetFloat(SerializedObject so, string field, float value)
        {
            SerializedProperty prop = so.FindProperty(field);
            if (prop != null)
                prop.floatValue = value;
        }

        private static void SetString(SerializedObject so, string field, string value)
        {
            SerializedProperty prop = so.FindProperty(field);
            if (prop != null)
                prop.stringValue = value;
        }

        // ------------------------------------------------------------------
        // Scope reticle
        // ------------------------------------------------------------------
        private static Sprite _scopeSprite;

        private static void AddScopeOverlay(Scene scene)
        {
            Transform hud = FindNamedTransform(scene, "GameplayHUD");
            PlayerHudController controller = hud ? hud.GetComponent<PlayerHudController>() : null;
            if (!hud || !controller)
                return;

            Transform existing = hud.Find("ScopeOverlay");
            GameObject overlay;
            if (existing)
            {
                overlay = existing.gameObject;
            }
            else
            {
                overlay = CreateUi("ScopeOverlay", hud);
                Stretch(overlay.GetComponent<RectTransform>());
                Image image = overlay.AddComponent<Image>();
                image.sprite = LoadScopeSprite();
                image.color = Color.white;
                image.raycastTarget = false;
                overlay.transform.SetAsFirstSibling();
            }

            SerializedObject so = new SerializedObject(controller);
            SerializedProperty prop = so.FindProperty("scopeOverlay");
            if (prop != null && prop.objectReferenceValue == null)
            {
                prop.objectReferenceValue = overlay;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            overlay.SetActive(false);
        }

        private static Sprite LoadScopeSprite()
        {
            const string path = "Assets/_Game/UI/Scope_Reticle.png";
            if (_scopeSprite)
                return _scopeSprite;

            _scopeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (_scopeSprite)
                return _scopeSprite;

            const int size = 1024;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float half = size * 0.5f;
            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int i = 0; i < px.Length; i++)
                px[i] = clear;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half + 0.5f;
                    float dy = y - half + 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.SmoothStep(0f, 1f, (d - 455f) / 45f) * 0.97f;
                    if (alpha > 0.001f)
                        px[y * size + x] = new Color(0f, 0f, 0f, alpha);
                }
            }

            Color line = new Color(0.92f, 0.95f, 0.98f, 0.9f);
            Color faint = new Color(0.92f, 0.95f, 0.98f, 0.45f);
            for (int r = -440; r <= 440; r++)
            {
                if (Mathf.Abs(r) < 16)
                    continue;
                float thickness = Mathf.Abs(r) < 180 ? 1.6f : 1.1f;
                for (int t = 0; t < 3; t++)
                {
                    int ox = (int)(half + r);
                    int oy = (int)(half + t);
                    SafeSet(px, size, ox, oy, line);
                    SafeSet(px, size, oy, ox, line);
                }

                if (Mathf.Abs(r) % 80 < 2)
                {
                    for (int t = -5; t <= 5; t++)
                    {
                        SafeSet(px, size, (int)(half + r), (int)(half + t), faint);
                        SafeSet(px, size, (int)(half + t), (int)(half + r), faint);
                    }
                }

                if (thickness < 1.2f)
                    continue;
            }

            // Lower range ladder.
            for (int i = 1; i <= 4; i++)
            {
                int y = (int)(half - 70 * i);
                int halfWidth = 8 + i * 7;
                for (int x = -halfWidth; x <= halfWidth; x++)
                    SafeSet(px, size, (int)(half + x), y, faint);
            }

            SafeSet(px, size, (int)half, (int)(half - 4), new Color(1f, 0.35f, 0.25f, 0.95f));

            tex.SetPixels(px);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            _scopeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            return _scopeSprite;
        }

        private static void SafeSet(Color[] pixels, int size, int x, int y, Color color)
        {
            if (x < 0 || y < 0 || x >= size || y >= size)
                return;

            int index = y * size + x;
            Color existing = pixels[index];
            pixels[index] = existing.a > 0.01f && color.a < 0.6f
                ? Color.Lerp(existing, color, color.a)
                : Color.Lerp(existing, color, color.a);
        }

        // ------------------------------------------------------------------
        // Audio settings buttons
        // ------------------------------------------------------------------
        private static void EnsureAudioControls(Scene scene)
        {
            SettingsPanelController settings = null;
            foreach (SettingsPanelController candidate in FindAll<SettingsPanelController>(scene))
            {
                settings = candidate;
                break;
            }

            if (!settings)
                return;

            Transform panel = FindNamedTransform(scene, "SettingsPanel");
            if (!panel)
                return;

            EnsureAudioControlsForPanel(panel, settings);
        }

        private static void EnsureAudioControlsForPanel(Transform panel, SettingsPanelController settings)
        {
            Button sfxButton = FindButton(panel, "SfxButton");
            if (!sfxButton)
            {
                sfxButton = CreatePillButton("SfxButton", panel, "SES  100%",
                    new Vector2(280f, 64f), new Vector2(-150f, -106f), new Color(0.18f, 0.26f, 0.36f, 0.98f), 24f);
            }

            Button musicButton = FindButton(panel, "MusicButton");
            if (!musicButton)
            {
                musicButton = CreatePillButton("MusicButton", panel, "M\u00DCZ\u0130K  100%",
                    new Vector2(280f, 64f), new Vector2(150f, -106f), new Color(0.18f, 0.26f, 0.36f, 0.98f), 24f);
            }

            // Keep the reset/close row below the new audio row.
            MoveButton(panel, "ResetButton", new Vector2(-172f, -192f));
            MoveButton(panel, "CloseButton", new Vector2(172f, -192f));

            SerializedObject so = new SerializedObject(settings);
            SetObjectReferenceIfEmpty(so, "sfxButton", sfxButton);
            SetObjectReferenceIfEmpty(so, "musicButton", musicButton);
            SetObjectReferenceIfEmpty(so, "sfxValueText", sfxButton.GetComponentInChildren<TMP_Text>(true));
            SetObjectReferenceIfEmpty(so, "musicValueText", musicButton.GetComponentInChildren<TMP_Text>(true));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Button FindButton(Transform root, string name)
        {
            Transform child = root.Find(name);
            return child ? child.GetComponent<Button>() : null;
        }

        private static void MoveButton(Transform root, string name, Vector2 position)
        {
            Transform child = root.Find(name);
            if (!child)
                return;

            RectTransform rt = child as RectTransform;
            if (rt)
                rt.anchoredPosition = position;
        }

        // ------------------------------------------------------------------
        // Player prefab: TPS soldier body + skin applier
        // ------------------------------------------------------------------
        private static void UpgradePlayerPrefab()
        {
            const string prefabPath = "Assets/_Game/Prefabs/Player.prefab";
            if (!File.Exists(prefabPath))
                return;

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Transform tps = FindDeep(contents.transform, "TpsBodyVisual");
                if (tps)
                    BuildSoldierBody(tps);

                WeaponSwitcher switcher = contents.GetComponentInChildren<WeaponSwitcher>(true);
                WeaponSkinApplier applier = contents.GetComponent<WeaponSkinApplier>();
                if (!applier)
                    applier = contents.AddComponent<WeaponSkinApplier>();

                SerializedObject so = new SerializedObject(applier);
                SerializedProperty prop = so.FindProperty("weaponSwitcher");
                if (prop != null && prop.objectReferenceValue == null)
                    prop.objectReferenceValue = switcher;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void UpgradeEnemyPrefab()
        {
            const string prefabPath = "Assets/_Game/Prefabs/Enemies/EnemySoldier_LowPoly.prefab";
            if (!File.Exists(prefabPath))
                return;

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                foreach (EnemySoldierAI enemy in contents.GetComponentsInChildren<EnemySoldierAI>(true))
                {
                    SerializedObject so = new SerializedObject(enemy);
                    SetFloat(so, "shotSpreadDegrees", 2.2f);
                    SerializedProperty between = so.FindProperty("timeBetweenBurstShots");
                    if (between != null)
                        between.floatValue = Mathf.Min(between.floatValue, 0.11f);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void BuildSoldierBody(Transform tps)
        {
            if (tps.Find("PlayerSoldierVisual"))
                return;

            Transform torso = FindDeep(tps, "Torso");
            Transform visor = FindDeep(tps, "Visor");
            if (torso) torso.gameObject.SetActive(false);
            if (visor) visor.gameObject.SetActive(false);

            Material uniform = CreateMaterialAsset("Player_Uniform", new Color(0.13f, 0.20f, 0.26f), 0.25f, Color.black);
            Material skin = CreateMaterialAsset("Player_Skin", new Color(0.72f, 0.55f, 0.40f), 0.15f, Color.black);
            Material gear = CreateMaterialAsset("Player_Gear", new Color(0.08f, 0.10f, 0.12f), 0.45f, Color.black);
            Material visorMat = CreateMaterialAsset("Player_Visor", new Color(0.30f, 0.65f, 0.90f), 0.9f, new Color(0.10f, 0.35f, 0.55f));

            GameObject root = new GameObject("PlayerSoldierVisual");
            root.transform.SetParent(tps, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            // Chest, abdomen and tactical vest.
            AddPart(root.transform, "Chest", PrimitiveType.Cube, new Vector3(0f, 1.20f, 0f), new Vector3(0.52f, 0.44f, 0.30f), uniform);
            AddPart(root.transform, "Abdomen", PrimitiveType.Cube, new Vector3(0f, 0.90f, 0f), new Vector3(0.42f, 0.26f, 0.26f), uniform);
            AddPart(root.transform, "Vest", PrimitiveType.Cube, new Vector3(0f, 1.22f, -0.035f), new Vector3(0.56f, 0.38f, 0.34f), gear);
            AddPart(root.transform, "Waist", PrimitiveType.Cube, new Vector3(0f, 0.72f, 0f), new Vector3(0.38f, 0.18f, 0.24f), gear);

            // Head, helmet and goggles.
            AddPart(root.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.62f, 0f), new Vector3(0.25f, 0.27f, 0.25f), skin);
            AddPart(root.transform, "Helmet", PrimitiveType.Sphere, new Vector3(0f, 1.70f, 0f), new Vector3(0.31f, 0.20f, 0.31f), gear);
            AddPart(root.transform, "Goggles", PrimitiveType.Cube, new Vector3(0f, 1.63f, 0.115f), new Vector3(0.22f, 0.07f, 0.045f), visorMat);

            // Arms.
            AddPart(root.transform, "LeftUpperArm", PrimitiveType.Capsule, new Vector3(-0.34f, 1.20f, 0f), new Vector3(0.10f, 0.20f, 0.10f), uniform, new Vector3(0f, 0f, -12f));
            AddPart(root.transform, "RightUpperArm", PrimitiveType.Capsule, new Vector3(0.34f, 1.20f, 0f), new Vector3(0.10f, 0.20f, 0.10f), uniform, new Vector3(0f, 0f, 12f));
            AddPart(root.transform, "LeftForearm", PrimitiveType.Capsule, new Vector3(-0.40f, 0.90f, 0.06f), new Vector3(0.09f, 0.18f, 0.09f), uniform, new Vector3(18f, 0f, -6f));
            AddPart(root.transform, "RightForearm", PrimitiveType.Capsule, new Vector3(0.40f, 0.90f, 0.06f), new Vector3(0.09f, 0.18f, 0.09f), uniform, new Vector3(18f, 0f, 6f));
            AddPart(root.transform, "LeftHand", PrimitiveType.Sphere, new Vector3(-0.42f, 0.73f, 0.10f), new Vector3(0.09f, 0.09f, 0.09f), skin);
            AddPart(root.transform, "RightHand", PrimitiveType.Sphere, new Vector3(0.42f, 0.73f, 0.10f), new Vector3(0.09f, 0.09f, 0.09f), skin);

            // Legs and boots.
            AddPart(root.transform, "LeftThigh", PrimitiveType.Capsule, new Vector3(-0.14f, 0.52f, 0f), new Vector3(0.11f, 0.24f, 0.11f), uniform);
            AddPart(root.transform, "RightThigh", PrimitiveType.Capsule, new Vector3(0.14f, 0.52f, 0f), new Vector3(0.11f, 0.24f, 0.11f), uniform);
            AddPart(root.transform, "LeftShin", PrimitiveType.Capsule, new Vector3(-0.14f, 0.22f, 0f), new Vector3(0.10f, 0.20f, 0.10f), gear);
            AddPart(root.transform, "RightShin", PrimitiveType.Capsule, new Vector3(0.14f, 0.22f, 0f), new Vector3(0.10f, 0.20f, 0.10f), gear);
            AddPart(root.transform, "LeftBoot", PrimitiveType.Cube, new Vector3(-0.14f, 0.055f, 0.05f), new Vector3(0.16f, 0.11f, 0.29f), gear);
            AddPart(root.transform, "RightBoot", PrimitiveType.Cube, new Vector3(0.14f, 0.055f, 0.05f), new Vector3(0.16f, 0.11f, 0.29f), gear);
        }

        private static GameObject AddPart(Transform parent, string name, PrimitiveType type, Vector3 position,
            Vector3 scale, Material material, Vector3? euler = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            if (euler.HasValue)
                go.transform.localRotation = Quaternion.Euler(euler.Value);

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer && material)
                renderer.sharedMaterial = material;
            return go;
        }

        private static Material CreateMaterialAsset(string name, Color color, float smoothness, Color emission)
        {
            string path = MaterialDir + "/Player/" + name + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing)
                return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }
            return null;
        }

        private static void FitAllLabels(Scene scene)
        {
            foreach (TouchButton button in FindAll<TouchButton>(scene))
            {
                TMP_Text label = FindChildText(button.transform, "Label");
                if (label)
                    FitText(label, 12f, Mathf.Max(18f, label.fontSize), false);
            }

            foreach (Button button in FindAll<Button>(scene))
            {
                string name = button.gameObject.name;
                if (name.StartsWith("LevelButton_", StringComparison.Ordinal))
                    continue;

                TMP_Text label = FindChildText(button.transform, "Label");
                if (label)
                    FitText(label, 10f, Mathf.Max(16f, label.fontSize), false);
            }
        }

        private static void FitText(TMP_Text text, float min, float max, bool wrap)
        {
            if (!text)
                return;

            RectTransform rt = text.rectTransform;
            rt.anchorMin = new Vector2(0.08f, 0.12f);
            rt.anchorMax = new Vector2(0.92f, 0.88f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            text.enableAutoSizing = true;
            text.fontSizeMin = min;
            text.fontSizeMax = Mathf.Max(min + 1f, max);
            text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.alignment = TextAlignmentOptions.Center;
            text.margin = new Vector4(2f, 0f, 2f, 0f);
            MarkDirty(text);
        }

        // ------------------------------------------------------------------
        // Enemy visibility
        // ------------------------------------------------------------------
        private static void BrightenEnemies(Scene scene)
        {
            EnsureEnemyMarkerMaterial();

            foreach (EnemySoldierAI enemy in FindAll<EnemySoldierAI>(scene))
            {
                Transform root = enemy.transform;
                if (!root.Find("EnemyMarker"))
                {
                    GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    marker.name = "EnemyMarker";
                    UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
                    marker.transform.SetParent(root, false);
                    marker.transform.localPosition = new Vector3(0f, 2.25f, 0f);
                    marker.transform.localScale = Vector3.one * 0.17f;
                    Renderer markerRenderer = marker.GetComponent<Renderer>();
                    if (markerRenderer)
                    {
                        markerRenderer.sharedMaterial = _enemyMarkerMaterial;
                        markerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }

                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!renderer || renderer.gameObject.name == "EnemyMarker")
                        continue;

                    Material[] materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        if (materials[i])
                            materials[i] = GetBrighterMaterial(materials[i]);
                    }
                    renderer.sharedMaterials = materials;
                    MarkDirty(renderer);
                }
            }
        }

        private static readonly Dictionary<Material, Material> VisibleMaterials = new Dictionary<Material, Material>();

        private static Material GetBrighterMaterial(Material source)
        {
            Material cached;
            if (VisibleMaterials.TryGetValue(source, out cached) && cached)
                return cached;

            string sourcePath = AssetDatabase.GetAssetPath(source);
            string key = string.IsNullOrEmpty(sourcePath) ? source.name : sourcePath;
            int hash = StableHash(key) & 0x7fffffff;
            string fileName = Sanitize(source.name) + "_HV" + hash.ToString("X6") + ".mat";
            string assetPath = MaterialDir + "/EnemyHighVis/" + fileName;

            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing)
            {
                VisibleMaterials[source] = existing;
                return existing;
            }

            Material copy = new Material(source);
            copy.name = Path.GetFileNameWithoutExtension(fileName);

            Color baseColor = copy.HasProperty("_BaseColor") ? copy.GetColor("_BaseColor") : copy.color;
            Color brighter = Color.Lerp(baseColor, new Color(0.88f, 0.73f, 0.46f, baseColor.a), 0.30f);
            brighter = new Color(brighter.r * 1.18f, brighter.g * 1.18f, brighter.b * 1.18f, baseColor.a);

            if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", brighter);
            if (copy.HasProperty("_Color")) copy.SetColor("_Color", brighter);
            if (copy.HasProperty("_EmissionColor"))
            {
                copy.EnableKeyword("_EMISSION");
                copy.SetColor("_EmissionColor", new Color(0.20f, 0.08f, 0.03f));
            }
            if (copy.HasProperty("_Smoothness")) copy.SetFloat("_Smoothness", 0.35f);

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            AssetDatabase.CreateAsset(copy, assetPath);
            VisibleMaterials[source] = copy;
            return copy;
        }

        private static void EnsureEnemyMarkerMaterial()
        {
            if (_enemyMarkerMaterial)
                return;

            _enemyMarkerMaterial = CreateOrLoadMaterial(
                "Enemy_Marker",
                new Color(1f, 0.25f, 0.12f, 1f),
                0f,
                new Color(1.4f, 0.35f, 0.10f));
        }

        // ------------------------------------------------------------------
        // Vegetation and props
        // ------------------------------------------------------------------
        private static void AddVegetation(Scene scene)
        {
            if (FindNamedTransform(scene, "Environment_Vegetation"))
                return;

            EnsureVegetationMaterials();

            GameObject root = new GameObject("Environment_Vegetation");
            UnityEngine.Random.InitState(StableHash(scene.name));

            int trees = 0;
            int bushes = 0;
            int rocks = 0;
            int attempts = 0;

            while (attempts < 700 && (trees < 16 || bushes < 10 || rocks < 8))
            {
                attempts++;
                float x = UnityEngine.Random.Range(-82f, 82f);
                float z = UnityEngine.Random.Range(-82f, 82f);
                Vector3 origin = new Vector3(x, 120f, z);
                Ray ray = new Ray(origin, Vector3.down);
                RaycastHit hit;
                if (!Physics.Raycast(ray, out hit, 260f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                if (hit.point.y < -5f || hit.point.y > 12f)
                    continue;
                if (IsRoadSurface(hit.collider))
                    continue;
                if (Vector3.Distance(hit.point, GetPlayerSpawn(scene)) < 13f)
                    continue;

                float roll = UnityEngine.Random.value;
                if (roll < 0.50f && trees < 16)
                {
                    BuildTree(root.transform, hit.point, trees);
                    trees++;
                }
                else if (roll < 0.78f && bushes < 10)
                {
                    BuildBush(root.transform, hit.point, bushes);
                    bushes++;
                }
                else if (rocks < 8)
                {
                    BuildRock(root.transform, hit.point, rocks);
                    rocks++;
                }
            }

            Debug.Log("[Polish] " + scene.name + ": trees=" + trees + " bushes=" + bushes + " rocks=" + rocks);
        }

        private static Vector3 GetPlayerSpawn(Scene scene)
        {
            foreach (MobileTacticalFPS.Player.PlayerMotor motor in FindAll<MobileTacticalFPS.Player.PlayerMotor>(scene))
                return motor.transform.position;
            return Vector3.zero;
        }

        private static bool IsRoadSurface(Collider collider)
        {
            if (!collider)
                return false;

            Transform t = collider.transform;
            while (t)
            {
                if (t.name.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.name.IndexOf("Asphalt", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                t = t.parent;
            }

            Renderer renderer = collider.GetComponent<Renderer>();
            if (renderer && renderer.sharedMaterial)
            {
                string materialName = renderer.sharedMaterial.name;
                if (materialName.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    materialName.IndexOf("Asphalt", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private static void EnsureVegetationMaterials()
        {
            if (_barkMaterial)
                return;

            _barkMaterial = CreateOrLoadMaterial("Veg_Bark", new Color(0.32f, 0.22f, 0.13f), 0.1f, Color.black);
            _leafMaterialA = CreateOrLoadMaterial("Veg_Leaf_DryGreen", new Color(0.30f, 0.40f, 0.16f), 0.05f, Color.black);
            _leafMaterialB = CreateOrLoadMaterial("Veg_Leaf_Palm", new Color(0.36f, 0.48f, 0.17f), 0.05f, Color.black);
            _leafMaterialC = CreateOrLoadMaterial("Veg_Leaf_Olive", new Color(0.42f, 0.44f, 0.22f), 0.05f, Color.black);
            _rockMaterial = CreateOrLoadMaterial("Veg_Rock", new Color(0.43f, 0.38f, 0.31f), 0.18f, Color.black);
            _bushMaterial = CreateOrLoadMaterial("Veg_Bush", new Color(0.27f, 0.35f, 0.14f), 0.05f, Color.black);
        }

        private static void BuildTree(Transform root, Vector3 position, int index)
        {
            GameObject tree = new GameObject("Tree_" + index.ToString("00"));
            tree.transform.SetParent(root, false);
            tree.transform.position = position;
            tree.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);

            float scale = UnityEngine.Random.Range(0.85f, 1.35f);
            int type = UnityEngine.Random.Range(0, 3);

            if (type == 0)
                BuildPalm(tree.transform, scale);
            else if (type == 1)
                BuildAcacia(tree.transform, scale);
            else
                BuildDryTree(tree.transform, scale);
        }

        private static void BuildPalm(Transform parent, float scale)
        {
            float trunkHeight = 5.0f * scale;
            GameObject trunk = CreatePrimitive("Trunk", PrimitiveType.Cylinder, parent, _barkMaterial);
            trunk.transform.localPosition = new Vector3(0f, trunkHeight * 0.5f, 0f);
            trunk.transform.localScale = new Vector3(0.22f * scale, trunkHeight * 0.5f, 0.22f * scale);

            int leaves = 7;
            for (int i = 0; i < leaves; i++)
            {
                float angle = i * (360f / leaves);
                GameObject leaf = CreatePrimitive("Leaf_" + i, PrimitiveType.Sphere, parent, _leafMaterialB);
                leaf.transform.localPosition = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 0.85f * scale) +
                                               new Vector3(0f, trunkHeight, 0f);
                leaf.transform.localRotation = Quaternion.Euler(0f, angle, -22f);
                leaf.transform.localScale = new Vector3(0.32f * scale, 0.07f * scale, 1.45f * scale);
            }
        }

        private static void BuildAcacia(Transform parent, float scale)
        {
            float trunkHeight = 3.2f * scale;
            GameObject trunk = CreatePrimitive("Trunk", PrimitiveType.Cylinder, parent, _barkMaterial);
            trunk.transform.localPosition = new Vector3(0f, trunkHeight * 0.5f, 0f);
            trunk.transform.localScale = new Vector3(0.26f * scale, trunkHeight * 0.5f, 0.26f * scale);

            GameObject canopyA = CreatePrimitive("Canopy_A", PrimitiveType.Sphere, parent, _leafMaterialC);
            canopyA.transform.localPosition = new Vector3(0f, trunkHeight + 0.55f * scale, 0f);
            canopyA.transform.localScale = new Vector3(2.7f, 0.75f, 2.5f) * scale;

            GameObject canopyB = CreatePrimitive("Canopy_B", PrimitiveType.Sphere, parent, _leafMaterialA);
            canopyB.transform.localPosition = new Vector3(0.9f * scale, trunkHeight + 0.20f * scale, 0.5f * scale);
            canopyB.transform.localScale = new Vector3(1.5f, 0.55f, 1.6f) * scale;

            GameObject canopyC = CreatePrimitive("Canopy_C", PrimitiveType.Sphere, parent, _leafMaterialA);
            canopyC.transform.localPosition = new Vector3(-0.8f * scale, trunkHeight + 0.35f * scale, -0.4f * scale);
            canopyC.transform.localScale = new Vector3(1.3f, 0.5f, 1.4f) * scale;
        }

        private static void BuildDryTree(Transform parent, float scale)
        {
            float trunkHeight = 2.8f * scale;
            GameObject trunk = CreatePrimitive("Trunk", PrimitiveType.Cylinder, parent, _barkMaterial);
            trunk.transform.localPosition = new Vector3(0f, trunkHeight * 0.5f, 0f);
            trunk.transform.localScale = new Vector3(0.18f * scale, trunkHeight * 0.5f, 0.18f * scale);

            for (int i = 0; i < 3; i++)
            {
                float angle = i * 120f + UnityEngine.Random.Range(-20f, 20f);
                GameObject branch = CreatePrimitive("Branch_" + i, PrimitiveType.Cylinder, parent, _barkMaterial);
                branch.transform.localPosition = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, trunkHeight * 0.72f, 0.55f * scale);
                branch.transform.localRotation = Quaternion.Euler(55f, angle, 0f);
                branch.transform.localScale = new Vector3(0.09f * scale, 0.85f * scale, 0.09f * scale);

                GameObject tuft = CreatePrimitive("Tuft_" + i, PrimitiveType.Sphere, parent, _leafMaterialA);
                tuft.transform.localPosition = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, trunkHeight * 0.95f, 1.25f * scale);
                tuft.transform.localScale = new Vector3(0.9f, 0.35f, 0.9f) * scale;
            }
        }

        private static void BuildBush(Transform root, Vector3 position, int index)
        {
            GameObject bush = new GameObject("Bush_" + index.ToString("00"));
            bush.transform.SetParent(root, false);
            bush.transform.position = position;
            bush.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);

            float scale = UnityEngine.Random.Range(0.6f, 1.2f);
            int blobs = UnityEngine.Random.Range(2, 4);
            for (int i = 0; i < blobs; i++)
            {
                GameObject blob = CreatePrimitive("Blob_" + i, PrimitiveType.Sphere, bush.transform, _bushMaterial);
                blob.transform.localPosition = new Vector3(UnityEngine.Random.Range(-0.45f, 0.45f), 0.25f + i * 0.18f, UnityEngine.Random.Range(-0.45f, 0.45f)) * scale;
                blob.transform.localScale = new Vector3(0.9f, 0.6f, 0.9f) * scale * UnityEngine.Random.Range(0.8f, 1.2f);
            }
        }

        private static void BuildRock(Transform root, Vector3 position, int index)
        {
            GameObject rock = CreatePrimitive("Rock_" + index.ToString("00"), PrimitiveType.Sphere, root, _rockMaterial);
            rock.transform.position = position + Vector3.up * 0.25f;
            rock.transform.rotation = Quaternion.Euler(UnityEngine.Random.Range(-15f, 15f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-15f, 15f));
            float scale = UnityEngine.Random.Range(0.5f, 1.8f);
            rock.transform.localScale = new Vector3(1.4f * scale, 0.55f * scale, 1.1f * scale);
        }

        private static GameObject CreatePrimitive(string name, PrimitiveType type, Transform parent, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            if (type != PrimitiveType.Cylinder)
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer && material)
                renderer.sharedMaterial = material;
            return go;
        }

        private static Material CreateOrLoadMaterial(string name, Color color, float smoothness, Color emission)
        {
            string path = MaterialDir + "/Environment/" + name + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing)
                return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ------------------------------------------------------------------
        // Main menu front page
        // ------------------------------------------------------------------
        private static void PolishMainMenu()
        {
            Scene scene = EditorSceneManager.OpenScene(MainMenuScene, OpenSceneMode.Single);
            Transform safeArea = FindNamedTransform(scene, "SafeAreaRoot");
            if (!safeArea)
            {
                Debug.LogWarning("[Polish] MainMenu SafeAreaRoot not found.");
                return;
            }

            if (!_uiFont)
            {
                TMP_Text anyText = safeArea.GetComponentInChildren<TMP_Text>(true);
                if (anyText)
                    _uiFont = anyText.font;
            }

            MainMenuController controller = safeArea.GetComponent<MainMenuController>() ??
                                             safeArea.gameObject.AddComponent<MainMenuController>();

            _corporateFont = EnsureCorporateFont();
            _uiFont = _corporateFont;

            GameObject mainPage = EnsurePanel(safeArea, "MainPagePanel");
            GameObject levelSelect = EnsurePanel(safeArea, "LevelSelectPanel");
            GameObject otherGames = EnsurePanel(safeArea, "OtherGamesPanel");
            GameObject skinShop = EnsurePanel(safeArea, "SkinShopPanel");

            // Move the existing level grid into the level select page.
            Transform grid = safeArea.Find("LevelGrid");
            if (grid && grid.parent != levelSelect.transform)
            {
                grid.SetParent(levelSelect.transform, false);
                RectTransform gridRt = grid as RectTransform;
                if (gridRt)
                {
                    gridRt.anchorMin = new Vector2(0.5f, 0.5f);
                    gridRt.anchorMax = new Vector2(0.5f, 0.5f);
                    gridRt.pivot = new Vector2(0.5f, 0.5f);
                    gridRt.anchoredPosition = new Vector2(0f, -32f);
                }
            }

            BuildMainPage(mainPage.transform);
            BuildLevelSelectPage(levelSelect.transform);
            BuildOtherGamesPage(otherGames.transform);
            BuildSkinShopPage(skinShop.transform);

            EnsureFadeOverlay(safeArea, controller);
            EnsureMenuAudioControls(safeArea);
            ApplyCorporateTheme(safeArea);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            DecorateLevelCards(safeArea);

            WireMenuController(controller, mainPage, levelSelect, otherGames, skinShop);

            // Keep the settings overlay clickable above every page.
            Transform settingsRoot = safeArea.Find("SettingsRoot");
            if (settingsRoot)
                settingsRoot.SetAsLastSibling();

            mainPage.SetActive(true);
            levelSelect.SetActive(false);
            otherGames.SetActive(false);
            skinShop.SetActive(false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Polish] Main menu front page rebuilt.");
        }

        private static GameObject EnsurePanel(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing)
                return existing.gameObject;

            GameObject go = CreateUi(name, parent);
            Stretch(go.GetComponent<RectTransform>());
            return go;
        }

        private static void BuildMainPage(Transform parent)
        {
            ClearChildren(parent);

            TMP_Text heading = CreateText("MainHeading", parent, "G\u00D6REV SE\u00C7", 40f,
                new Color(0.96f, 0.82f, 0.32f, 1f), TextAlignmentOptions.Center);
            RectTransform headingRt = heading.rectTransform;
            headingRt.anchorMin = headingRt.anchorMax = new Vector2(0.5f, 0.5f);
            headingRt.sizeDelta = new Vector2(900f, 70f);
            headingRt.anchoredPosition = new Vector2(0f, 205f);

            Button play = CreatePillButton("PlayButton", parent, "B\u00D6L\u00DCM SE\u00C7", new Vector2(560f, 92f),
                new Vector2(0f, 110f), new Color(0.86f, 0.42f, 0.12f, 0.98f), 34f);
            Button skins = CreatePillButton("SkinShopButton", parent, "KAPLAMA MA\u011EAZASI", new Vector2(560f, 92f),
                new Vector2(0f, 8f), new Color(0.16f, 0.34f, 0.52f, 0.98f), 32f);
            Button other = CreatePillButton("OtherGamesButton", parent, "D\u0130\u011FER OYUNLAR", new Vector2(560f, 92f),
                new Vector2(0f, -94f), new Color(0.16f, 0.34f, 0.52f, 0.98f), 32f);
            Button quit = CreatePillButton("QuitButton", parent, "\u00C7IKI\u015E", new Vector2(560f, 92f),
                new Vector2(0f, -196f), new Color(0.48f, 0.15f, 0.15f, 0.98f), 32f);

            TMP_Text hint = CreateText("MainHint", parent, "Bir b\u00F6l\u00FCm se\u00E7, g\u00F6revi tamamla ve bir sonrakine ge\u00E7.",
                22f, new Color(0.78f, 0.83f, 0.88f, 1f), TextAlignmentOptions.Center);
            RectTransform hintRt = hint.rectTransform;
            hintRt.anchorMin = hintRt.anchorMax = new Vector2(0.5f, 0f);
            hintRt.sizeDelta = new Vector2(1100f, 40f);
            hintRt.anchoredPosition = new Vector2(0f, 64f);

            MainMenuController controller = parent.GetComponentInParent<MainMenuController>();
            WireClick(play, controller.ShowLevelSelect);
            WireClick(skins, controller.ShowSkins);
            WireClick(other, controller.ShowOtherGames);
            WireClick(quit, controller.QuitGame);
        }

        private static void BuildLevelSelectPage(Transform parent)
        {
            Transform oldBack = parent.Find("BackToMainButton");
            if (oldBack) UnityEngine.Object.DestroyImmediate(oldBack.gameObject);
            Transform oldTitle = parent.Find("LevelSelectTitle");
            if (oldTitle) UnityEngine.Object.DestroyImmediate(oldTitle.gameObject);

            Button back = CreatePillButton("BackToMainButton", parent, "GER\u0130", new Vector2(170f, 62f),
                Vector2.zero, new Color(0.20f, 0.24f, 0.30f, 0.95f), 24f);
            RectTransform rt = back.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(30f, -28f);

            TMP_Text title = CreateText("LevelSelectTitle", parent, "B\u00D6L\u00DCM SE\u00C7", 34f,
                new Color(0.96f, 0.82f, 0.32f, 1f), TextAlignmentOptions.Center);
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.sizeDelta = new Vector2(700f, 52f);
            titleRt.anchoredPosition = new Vector2(0f, -20f);

            MainMenuController controller = parent.GetComponentInParent<MainMenuController>();
            WireClick(back, controller.ShowMainPage);
        }

        private static void BuildOtherGamesPage(Transform parent)
        {
            ClearChildren(parent);

            Image dim = parent.gameObject.GetComponent<Image>();
            if (!dim)
                dim = parent.gameObject.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.03f, 0.05f, 0.97f);
            dim.raycastTarget = true;

            TMP_Text title = CreateText("OtherGamesTitle", parent, "D\u0130\u011FER OYUNLAR", 42f,
                new Color(0.96f, 0.82f, 0.32f, 1f), TextAlignmentOptions.Center);
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.sizeDelta = new Vector2(900f, 64f);
            titleRt.anchoredPosition = new Vector2(0f, -70f);

            CreateGameCard(parent, "PARKOUR", "Web tabanl\u0131 parkur deneyi", new Vector2(-250f, 30f));
            CreateGameCard(parent, "YAKINDA", "Yeni oyunlar yolda", new Vector2(250f, 30f));

            TMP_Text note = CreateText("OtherGamesNote", parent,
                "T\u00FCm oyunlar i\u00E7in ana sayfa: ryzgar oyun st\u00FCdyosu",
                22f, new Color(0.78f, 0.83f, 0.88f, 1f), TextAlignmentOptions.Center);
            RectTransform noteRt = note.rectTransform;
            noteRt.anchorMin = noteRt.anchorMax = new Vector2(0.5f, 0f);
            noteRt.sizeDelta = new Vector2(1000f, 40f);
            noteRt.anchoredPosition = new Vector2(0f, 150f);

            Button back = CreatePillButton("BackFromOtherGamesButton", parent, "GER\u0130", new Vector2(220f, 68f),
                new Vector2(0f, -150f), new Color(0.20f, 0.24f, 0.30f, 0.95f), 26f);

            MainMenuController controller = parent.GetComponentInParent<MainMenuController>();
            WireClick(back, controller.ShowMainPage);
        }

        private static void CreateGameCard(Transform parent, string name, string description, Vector2 position)
        {
            GameObject card = CreateUi("OtherGameCard_" + name, parent);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(400f, 230f);
            rt.anchoredPosition = position;

            Image image = card.AddComponent<Image>();
            image.sprite = _roundedSprite;
            image.type = Image.Type.Sliced;
            image.color = new Color(0.10f, 0.13f, 0.18f, 0.96f);

            TMP_Text title = CreateText("Title", card.transform, name, 32f, Color.white, TextAlignmentOptions.Center);
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = titleRt.anchorMax = new Vector2(0.5f, 0.5f);
            titleRt.sizeDelta = new Vector2(340f, 60f);
            titleRt.anchoredPosition = new Vector2(0f, 42f);

            TMP_Text desc = CreateText("Description", card.transform, description, 22f,
                new Color(0.80f, 0.85f, 0.90f, 1f), TextAlignmentOptions.Center);
            RectTransform descRt = desc.rectTransform;
            descRt.anchorMin = descRt.anchorMax = new Vector2(0.5f, 0.5f);
            descRt.sizeDelta = new Vector2(330f, 80f);
            descRt.anchoredPosition = new Vector2(0f, -40f);
        }

        private static void WireMenuController(MainMenuController controller, GameObject mainPage, GameObject levelSelect, GameObject otherGames, GameObject skinShop)
        {
            SerializedObject so = new SerializedObject(controller);
            SetObjectReference(so, "mainPagePanel", mainPage);
            SetObjectReference(so, "levelSelectPanel", levelSelect);
            SetObjectReference(so, "otherGamesPanel", otherGames);
            SetObjectReference(so, "skinShopPanel", skinShop);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
        }

        private static void WireClick(Button button, UnityEngine.Events.UnityAction action)
        {
            if (!button || action == null)
                return;

            button.onClick.RemoveAllListeners();
            UnityEventTools.AddPersistentListener(button.onClick, action);
            EditorUtility.SetDirty(button);
        }

        // ------------------------------------------------------------------
        // Corporate menu theme, font, icons, skins and transitions
        // ------------------------------------------------------------------
        private static TMP_FontAsset _corporateFont;
        private static Sprite _corporateBackground;
        private static readonly Sprite[] LevelIcons = new Sprite[9];

        private static TMP_FontAsset EnsureCorporateFont()
        {
            const string ttfPath = "Assets/_Game/Fonts/SegoeUI.ttf";
            const string tmpPath = "Assets/_Game/Fonts/SegoeUI SDF.asset";

            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(tmpPath);
            if (existing)
                return existing;

            Directory.CreateDirectory("Assets/_Game/Fonts");
            string source = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts", "segoeui.ttf");
            if (!File.Exists(ttfPath) && File.Exists(source))
                File.Copy(source, ttfPath);

            if (!File.Exists(ttfPath))
                return TMP_Settings.defaultFontAsset;

            AssetDatabase.ImportAsset(ttfPath, ImportAssetOptions.ForceUpdate);
            Font font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (!font)
                return TMP_Settings.defaultFontAsset;

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font);
            asset.name = "SegoeUI SDF";
            AssetDatabase.CreateAsset(asset, tmpPath);

            if (asset.atlasTextures != null && asset.atlasTextures.Length > 0)
            {
                Texture2D atlas = asset.atlasTextures[0];
                atlas.name = "SegoeUI Atlas";
                AssetDatabase.AddObjectToAsset(atlas, asset);
            }

            if (asset.material)
            {
                asset.material.name = "SegoeUI Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }

            string missing;
            asset.TryAddCharacters("\u011E\u00DC\u015E\u0130\u00D6\u00C7\u011F\u00FC\u015F\u0131\u00F6\u00E7\u00C2\u00CE", out missing);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static void ApplyCorporateTheme(Transform safeArea)
        {
            Image background = safeArea.GetComponent<Image>();
            if (background)
            {
                background.sprite = LoadCorporateBackground();
                background.type = Image.Type.Simple;
                background.color = Color.white;
                MarkDirty(background);
            }

            int totalTexts = 0;
            int themedTexts = 0;

            Color gold = new Color(0.85f, 0.68f, 0.26f, 1f);
            foreach (TMP_Text text in safeArea.GetComponentsInChildren<TMP_Text>(true))
            {
                totalTexts++;
                text.font = _corporateFont ? _corporateFont : text.font;

                switch (text.gameObject.name)
                {
                    case "GameTitle":
                        text.fontSize = 62f;
                        text.color = Color.white;
                        text.alignment = TextAlignmentOptions.Center;
                        break;
                    case "GameSubtitle":
                        text.fontSize = 26f;
                        text.color = new Color(0.72f, 0.78f, 0.84f, 1f);
                        break;
                    case "Title":
                    case "PlayText":
                        text.enableAutoSizing = true;
                        text.fontSizeMin = 12f;
                        text.fontSizeMax = Mathf.Max(14f, text.fontSize);
                        text.textWrappingMode = TextWrappingModes.NoWrap;
                        break;
                    case "Description":
                        text.enableAutoSizing = true;
                        text.fontSizeMin = 11f;
                        text.fontSizeMax = Mathf.Max(13f, text.fontSize);
                        break;
                    case "MainHeading":
                    case "LevelSelectTitle":
                    case "OtherGamesTitle":
                    case "SkinShopTitle":
                        text.color = gold;
                        break;
                }

                MarkDirty(text);
                if (_corporateFont && text.font == _corporateFont)
                    themedTexts++;
            }

            Debug.Log($"[Polish] Corporate font applied to {themedTexts}/{totalTexts} menu texts.");

            // One single button colour across the whole menu.
            Color buttonColor = new Color(0.105f, 0.19f, 0.29f, 0.98f);
            foreach (Button button in safeArea.GetComponentsInChildren<Button>(true))
            {
                Image image = button.GetComponent<Image>();
                if (image)
                {
                    image.color = buttonColor;
                    MarkDirty(image);
                }

                foreach (TMP_Text label in button.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (label.name == "Label")
                    {
                        label.color = new Color(0.93f, 0.95f, 0.97f, 1f);
                        MarkDirty(label);
                    }
                }
            }
        }

        private static Sprite LoadCorporateBackground()
        {
            if (_corporateBackground)
                return _corporateBackground;

            const string path = "Assets/_Game/UI/Menu_Background_Corporate.png";
            _corporateBackground = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (_corporateBackground)
                return _corporateBackground;

            const int width = 1920;
            const int height = 1080;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color[] px = new Color[width * height];
            Color bottom = new Color(0.045f, 0.070f, 0.105f);
            Color top = new Color(0.020f, 0.032f, 0.055f);
            Color line = new Color(0.12f, 0.17f, 0.23f);

            for (int y = 0; y < height; y++)
            {
                float t = y / (float)height;
                Color row = Color.Lerp(bottom, top, t);
                for (int x = 0; x < width; x++)
                {
                    float dx = (x - width * 0.5f) / (width * 0.5f);
                    float dy = (y - height * 0.5f) / (height * 0.5f);
                    float vignette = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) * 0.5f);
                    Color color = Color.Lerp(row, new Color(0.012f, 0.018f, 0.030f), vignette);
                    px[y * width + x] = color;
                }
            }

            for (int offset = -height; offset < width; offset += 96)
            {
                for (int y = 0; y < height; y++)
                {
                    int x = offset + y;
                    if (x >= 0 && x < width)
                        px[y * width + x] = Color.Lerp(px[y * width + x], line, 0.28f);
                }
            }

            // Thin corporate accent line near the top.
            for (int x = 0; x < width; x++)
            {
                for (int y = height - 6; y < height; y++)
                    px[y * width + x] = new Color(0.55f, 0.44f, 0.17f, 1f);
            }

            tex.SetPixels(px);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.maxTextureSize = 2048;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            _corporateBackground = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            return _corporateBackground;
        }

        private static void DecorateLevelCards(Transform safeArea)
        {
            for (int i = 0; i < 8; i++)
            {
                Transform card = FindDeep(safeArea, "LevelButton_" + (i + 1).ToString("00"));
                if (!card)
                    continue;

                Transform iconTransform = card.Find("LevelIcon");
                GameObject iconGo;
                if (iconTransform)
                {
                    iconGo = iconTransform.gameObject;
                }
                else
                {
                    iconGo = CreateUi("LevelIcon", card);
                    RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                    iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 1f);
                    iconRt.pivot = new Vector2(0.5f, 1f);
                    iconRt.sizeDelta = new Vector2(64f, 64f);
                    iconRt.anchoredPosition = new Vector2(0f, -14f);
                    Image iconImage = iconGo.AddComponent<Image>();
                    iconImage.raycastTarget = false;
                }

                Image image = iconGo.GetComponent<Image>();
                if (image)
                {
                    image.sprite = LoadLevelIcon(i);
                    image.raycastTarget = false;
                }

                Transform title = card.Find("Title");
                if (title)
                {
                    RectTransform rt = title as RectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.anchoredPosition = new Vector2(0f, -84f);
                    rt.sizeDelta = new Vector2(350f, 48f);
                    MarkDirty(rt);
                }

                Transform description = card.Find("Description");
                if (description)
                {
                    RectTransform rt = description as RectTransform;
                    rt.sizeDelta = new Vector2(342f, 96f);
                    rt.anchoredPosition = new Vector2(0f, -6f);
                    MarkDirty(rt);
                }
            }
        }

        public static Sprite LoadLevelIcon(int index)
        {
            if (LevelIcons[index])
                return LevelIcons[index];

            string path = "Assets/_Game/UI/Icon_Level" + (index + 1).ToString("00") + ".png";
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing)
            {
                LevelIcons[index] = existing;
                return existing;
            }

            const int size = 128;
            Color[] px = new Color[size * size];
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color(0f, 0f, 0f, 0f);

            Color white = new Color(0.92f, 0.95f, 0.98f, 1f);
            Color gold = new Color(0.88f, 0.68f, 0.20f, 1f);
            Color dark = new Color(0.09f, 0.13f, 0.19f, 1f);

            switch (index)
            {
                case 0: // Mine
                    FillCircle(px, size, 64, 64, 25, dark);
                    Ring(px, size, 64, 64, 25, 3, white);
                    for (int a = 0; a < 360; a += 45)
                    {
                        float rad = a * Mathf.Deg2Rad;
                        Line(px, size,
                            (int)(64 + Mathf.Cos(rad) * 26), (int)(64 + Mathf.Sin(rad) * 26),
                            (int)(64 + Mathf.Cos(rad) * 45), (int)(64 + Mathf.Sin(rad) * 45), 4, white);
                    }
                    FillCircle(px, size, 64, 64, 8, gold);
                    break;

                case 1: // RPG
                    Rect(px, size, 28, 55, 86, 72, white);
                    Triangle(px, size, 86, 51, 112, 64, 86, 77, white);
                    Triangle(px, size, 28, 55, 16, 46, 30, 66, gold);
                    Triangle(px, size, 28, 72, 16, 81, 30, 61, gold);
                    FillCircle(px, size, 22, 64, 8, gold);
                    FillCircle(px, size, 54, 64, 5, dark);
                    break;

                case 2: // Drone
                    Line(px, size, 43, 43, 85, 85, 5, white);
                    Line(px, size, 85, 43, 43, 85, 5, white);
                    FillCircle(px, size, 64, 64, 13, white);
                    FillCircle(px, size, 64, 64, 6, gold);
                    Ring(px, size, 32, 32, 12, 3, white);
                    Ring(px, size, 96, 32, 12, 3, white);
                    Ring(px, size, 32, 96, 12, 3, white);
                    Ring(px, size, 96, 96, 12, 3, white);
                    break;

                case 3: // Helicopter
                    Ellipse(px, size, 52, 68, 22, 15, white);
                    Rect(px, size, 52, 64, 98, 71, white);
                    Triangle(px, size, 98, 63, 114, 51, 99, 73, white);
                    Rect(px, size, 26, 34, 98, 39, white);
                    Rect(px, size, 60, 39, 64, 55, white);
                    FillCircle(px, size, 45, 68, 6, dark);
                    Ring(px, size, 108, 60, 6, 2, white);
                    break;

                case 4: // Jet
                    Triangle(px, size, 12, 94, 64, 26, 116, 94, white);
                    Triangle(px, size, 64, 44, 48, 94, 80, 94, dark);
                    FillCircle(px, size, 64, 72, 6, gold);
                    break;

                case 5: // Infantry
                    Ellipse(px, size, 64, 32, 19, 11, white);
                    FillCircle(px, size, 64, 42, 13, white);
                    Triangle(px, size, 26, 104, 46, 60, 82, 60, white);
                    Triangle(px, size, 102, 104, 82, 60, 46, 60, white);
                    Rect(px, size, 52, 62, 76, 88, white);
                    FillCircle(px, size, 64, 46, 9, dark);
                    Rect(px, size, 58, 72, 70, 80, gold);
                    break;

                case 6: // Combined arms
                    Ring(px, size, 64, 64, 33, 3, white);
                    Line(px, size, 64, 14, 64, 46, 3, white);
                    Line(px, size, 64, 82, 64, 114, 3, white);
                    Line(px, size, 14, 64, 46, 64, 3, white);
                    Line(px, size, 82, 64, 114, 64, 3, white);
                    FillCircle(px, size, 64, 64, 6, gold);
                    Ring(px, size, 64, 64, 18, 2, white);
                    break;

                case 7: // Hangar
                    Triangle(px, size, 12, 60, 64, 18, 116, 60, white);
                    Rect(px, size, 24, 60, 104, 108, white);
                    Rect(px, size, 44, 74, 84, 108, dark);
                    Rect(px, size, 58, 86, 70, 108, gold);
                    break;

                case 8: // Hilltop defense
                    Triangle(px, size, 8, 112, 64, 52, 120, 112, white);
                    Rect(px, size, 54, 38, 74, 62, white);
                    FillCircle(px, size, 64, 30, 10, white);
                    Ring(px, size, 64, 62, 26, 2, gold);
                    Line(px, size, 64, 36, 64, 20, 2, gold);
                    Line(px, size, 38, 62, 22, 62, 2, gold);
                    Line(px, size, 90, 62, 106, 62, 2, gold);
                    Line(px, size, 46, 44, 34, 32, 2, gold);
                    Line(px, size, 82, 44, 94, 32, 2, gold);
                    break;
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 256;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            LevelIcons[index] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            return LevelIcons[index];
        }

        private static void BuildSkinShopPage(Transform parent)
        {
            ClearChildren(parent);

            Image background = parent.GetComponent<Image>();
            if (!background)
                background = parent.gameObject.AddComponent<Image>();
            background.color = new Color(0.025f, 0.038f, 0.060f, 0.99f);
            background.raycastTarget = true;

            TMP_Text title = CreateText("SkinShopTitle", parent, "KAPLAMA MA\u011EAZASI", 42f,
                new Color(0.85f, 0.68f, 0.26f, 1f), TextAlignmentOptions.Center);
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.sizeDelta = new Vector2(900f, 62f);
            titleRt.anchoredPosition = new Vector2(0f, -28f);

            TMP_Text goldText = CreateText("GoldText", parent, "ALTIN  0", 30f,
                new Color(0.95f, 0.78f, 0.30f, 1f), TextAlignmentOptions.Right);
            RectTransform goldRt = goldText.rectTransform;
            goldRt.anchorMin = goldRt.anchorMax = new Vector2(1f, 1f);
            goldRt.pivot = new Vector2(1f, 1f);
            goldRt.sizeDelta = new Vector2(320f, 50f);
            goldRt.anchoredPosition = new Vector2(-34f, -34f);

            TMP_Text akHeader = CreateText("AkHeader", parent, "AK-74", 32f, Color.white, TextAlignmentOptions.Center);
            RectTransform akHeaderRt = akHeader.rectTransform;
            akHeaderRt.anchorMin = akHeaderRt.anchorMax = new Vector2(0.5f, 0.5f);
            akHeaderRt.sizeDelta = new Vector2(400f, 48f);
            akHeaderRt.anchoredPosition = new Vector2(-330f, 352f);

            TMP_Text rpgHeader = CreateText("RpgHeader", parent, "RPG-7", 32f, Color.white, TextAlignmentOptions.Center);
            RectTransform rpgHeaderRt = rpgHeader.rectTransform;
            rpgHeaderRt.anchorMin = rpgHeaderRt.anchorMax = new Vector2(0.5f, 0.5f);
            rpgHeaderRt.sizeDelta = new Vector2(400f, 48f);
            rpgHeaderRt.anchoredPosition = new Vector2(330f, 352f);

            RectTransform akColumn = CreateColumn(parent, "AkSkinColumn", new Vector2(-330f, 314f));
            RectTransform rpgColumn = CreateColumn(parent, "RpgSkinColumn", new Vector2(330f, 314f));

            TMP_Text hint = CreateText("SkinHint", parent,
                "Kaplamalar alt\u0131nla a\u00E7\u0131l\u0131r. G\u00F6rev tamamlay\u0131nca alt\u0131n kazan\u0131rs\u0131n.", 22f,
                new Color(0.70f, 0.76f, 0.82f, 1f), TextAlignmentOptions.Center);
            RectTransform hintRt = hint.rectTransform;
            hintRt.anchorMin = hintRt.anchorMax = new Vector2(0.5f, 0f);
            hintRt.sizeDelta = new Vector2(1100f, 38f);
            hintRt.anchoredPosition = new Vector2(0f, 122f);

            Button back = CreatePillButton("BackFromSkinsButton", parent, "GER\u0130", new Vector2(220f, 68f),
                new Vector2(0f, -440f), new Color(0.16f, 0.34f, 0.52f, 0.98f), 26f);

            SkinShopController shop = parent.GetComponent<SkinShopController>() ?? parent.gameObject.AddComponent<SkinShopController>();
            SerializedObject so = new SerializedObject(shop);
            SetObjectReference(so, "goldText", goldText);
            SetObjectReference(so, "akColumn", akColumn);
            SetObjectReference(so, "rpgColumn", rpgColumn);
            so.ApplyModifiedPropertiesWithoutUndo();

            MainMenuController controller = parent.GetComponentInParent<MainMenuController>();
            WireClick(back, controller.ShowMainPage);
        }

        private static RectTransform CreateColumn(Transform parent, string name, Vector2 position)
        {
            GameObject go = CreateUi(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(560f, 500f);
            rt.anchoredPosition = position;
            return rt;
        }

        private static void EnsureFadeOverlay(Transform safeArea, MainMenuController controller)
        {
            Transform existing = FindDeep(safeArea, "FadeOverlay");
            GameObject overlay;
            if (existing)
            {
                overlay = existing.gameObject;
            }
            else
            {
                overlay = CreateUi("FadeOverlay", safeArea);
                Stretch(overlay.GetComponent<RectTransform>());
                Image image = overlay.AddComponent<Image>();
                image.color = Color.black;
                image.raycastTarget = false;
                CanvasGroup group = overlay.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.blocksRaycasts = false;
                group.interactable = false;
            }

            overlay.transform.SetAsLastSibling();

            SerializedObject so = new SerializedObject(controller);
            SetObjectReference(so, "fadeGroup", overlay.GetComponent<CanvasGroup>());
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureMenuAudioControls(Transform safeArea)
        {
            Transform panel = FindDeep(safeArea, "SettingsPanel");
            SettingsPanelController settings = safeArea.GetComponentInChildren<SettingsPanelController>(true);
            if (panel && settings)
                EnsureAudioControlsForPanel(panel, settings);
        }

        // ------------------------------------------------------------------
        // Icon drawing helpers (top-left origin)
        // ------------------------------------------------------------------
        private static void IconPixel(Color[] px, int size, int x, int y, Color color)
        {
            if (x < 0 || y < 0 || x >= size || y >= size)
                return;

            int index = (size - 1 - y) * size + x;
            px[index] = color.a >= 0.999f ? color : Color.Lerp(px[index], color, color.a);
        }

        private static void FillCircle(Color[] px, int size, int cx, int cy, int radius, Color color)
        {
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    if (x * x + y * y <= radius * radius)
                        IconPixel(px, size, cx + x, cy + y, color);
                }
            }
        }

        private static void Ellipse(Color[] px, int size, int cx, int cy, int rx, int ry, Color color)
        {
            for (int y = -ry; y <= ry; y++)
            {
                for (int x = -rx; x <= rx; x++)
                {
                    float nx = x / (float)rx;
                    float ny = y / (float)ry;
                    if (nx * nx + ny * ny <= 1f)
                        IconPixel(px, size, cx + x, cy + y, color);
                }
            }
        }

        private static void Ring(Color[] px, int size, int cx, int cy, int radius, int thickness, Color color)
        {
            int inner = Mathf.Max(0, radius - thickness);
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    int d = x * x + y * y;
                    if (d <= radius * radius && d >= inner * inner)
                        IconPixel(px, size, cx + x, cy + y, color);
                }
            }
        }

        private static void Rect(Color[] px, int size, int x0, int y0, int x1, int y1, Color color)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                    IconPixel(px, size, x, y, color);
            }
        }

        private static void Line(Color[] px, int size, int x0, int y0, int x1, int y1, int thickness, Color color)
        {
            int dx = Mathf.Abs(x1 - x0);
            int dy = Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int err = dx - dy;
            int radius = Mathf.Max(0, thickness / 2);
            while (true)
            {
                FillCircle(px, size, x0, y0, radius, color);
                if (x0 == x1 && y0 == y1)
                    break;
                int e2 = err * 2;
                if (e2 > -dy) { err -= dy; x0 += sx; }
                if (e2 < dx) { err += dx; y0 += sy; }
            }
        }

        private static void Triangle(Color[] px, int size, int x0, int y0, int x1, int y1, int x2, int y2, Color color)
        {
            int minX = Mathf.Min(x0, Mathf.Min(x1, x2));
            int maxX = Mathf.Max(x0, Mathf.Max(x1, x2));
            int minY = Mathf.Min(y0, Mathf.Min(y1, y2));
            int maxY = Mathf.Max(y0, Mathf.Max(y1, y2));
            float area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
            if (Mathf.Abs(area) < 0.001f)
                return;

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float w0 = ((x1 - x) * (y2 - y) - (x2 - x) * (y1 - y)) / area;
                    float w1 = ((x2 - x) * (y0 - y) - (x0 - x) * (y2 - y)) / area;
                    float w2 = 1f - w0 - w1;
                    if (w0 >= -0.001f && w1 >= -0.001f && w2 >= -0.001f)
                        IconPixel(px, size, x, y, color);
                }
            }
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------
        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(parent.GetChild(i).gameObject);
        }

        private static GameObject CreateUi(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size,
            Color color, TextAlignmentOptions alignment)
        {
            GameObject go = CreateUi(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (_uiFont)
                tmp.font = _uiFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        private static Button CreatePillButton(string name, Transform parent, string label, Vector2 size,
            Vector2 position, Color color, float fontSize)
        {
            GameObject go = CreateUi(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = position;

            Image image = go.AddComponent<Image>();
            image.sprite = _pillSprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = true;

            Button button = go.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            button.colors = colors;

            TMP_Text text = CreateText("Label", go.transform, label, fontSize, Color.white, TextAlignmentOptions.Center);
            StretchMargin(text.rectTransform, 0.07f, 0.16f);
            text.enableAutoSizing = true;
            text.fontSizeMin = 12f;
            text.fontSizeMax = fontSize;

            return button;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchMargin(RectTransform rt, float horizontal, float vertical)
        {
            rt.anchorMin = new Vector2(horizontal, vertical);
            rt.anchorMax = new Vector2(1f - horizontal, 1f - vertical);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static TMP_Text FindChildText(Transform root, string name)
        {
            Transform child = root.Find(name);
            if (child)
                return child.GetComponent<TMP_Text>();
            return root.GetComponentInChildren<TMP_Text>(true);
        }

        private static Transform FindNamedTransform(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == name)
                        return t;
                }
            }
            return null;
        }

        private static List<T> FindAll<T>(Scene scene) where T : Component
        {
            List<T> list = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
                list.AddRange(root.GetComponentsInChildren<T>(true));
            return list;
        }

        private static void SetObjectReference(SerializedObject so, string field, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(field);
            if (prop != null)
                prop.objectReferenceValue = value;
        }

        private static void MarkDirty(UnityEngine.Object obj)
        {
            if (!obj)
                return;

            EditorUtility.SetDirty(obj);
            if (PrefabUtility.IsPartOfPrefabInstance(obj))
                PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
        }

        private static void SetColor(SerializedObject so, string field, Color color)
        {
            SerializedProperty prop = so.FindProperty(field);
            if (prop != null)
                prop.colorValue = color;
        }

        private static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "Material";

            char[] chars = value.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
            if (chars[i] != '_' && chars[i] != '-' && !(chars[i] >= 'a' && chars[i] <= 'z') &&
                !(chars[i] >= 'A' && chars[i] <= 'Z') && !(chars[i] >= '0' && chars[i] <= '9'))
                chars[i] = '_';
            }
            return new string(chars);
        }

        private static int StableHash(string value)
        {
            unchecked
            {
                int hash = 23;
                foreach (char c in value)
                    hash = hash * 31 + c;
                return hash & 0x7fffffff;
            }
        }
    }
}
