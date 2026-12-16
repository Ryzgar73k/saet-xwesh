using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using FpsGame.Weapons;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// One-shot layout/art pass applied to the already-built scenes:
    /// realistic desert + cracked asphalt materials, a new procedural sky,
    /// road markings and pothole decals, redesigned oval touch buttons with
    /// larger fonts, and the persistent sensitivity settings panel.
    /// </summary>
    public static class VisualUpgradeBuilder
    {
        private const string SceneDir = "Assets/_Game/Scenes";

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

        private static readonly Vector3 SunEuler = new Vector3(38f, -40f, 0f);

        private static Sprite _pillSprite;
        private static Sprite _roundedSprite;
        private static Sprite _circleSprite;
        private static Sprite _menuBackgroundSprite;
        private static TMP_FontAsset _uiFont;

        [MenuItem("MobileTacticalFPS/Apply Visual & UX Upgrade")]
        public static void ApplyAll()
        {
            try
            {
                EditorSceneManager.SaveOpenScenes();

                Debug.Log("[VisualUpgrade] Generating procedural textures...");
                ProceduralTextureFactory.GenerateAll();

                Debug.Log("[VisualUpgrade] Creating materials...");
                ProceduralTextureFactory.CreateMaterials();

                Vector3 sunDir = -(Quaternion.Euler(SunEuler) * Vector3.forward).normalized;
                Material sky = ProceduralTextureFactory.CreateSkyboxMaterial(sunDir);
                if (!sky)
                    Debug.LogWarning("[VisualUpgrade] Skybox material could not be created.");

                LoadUiSprites();

                foreach (string path in GameplayScenes)
                    UpgradeGameplayScene(path, sky);

                UpgradeMainMenu();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[VisualUpgrade] COMPLETE: textures, materials, sky, roads, HUD, menu and sensitivity UI updated.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[VisualUpgrade] FAILED: " + ex);
                throw;
            }
        }

        private static void LoadUiSprites()
        {
            _pillSprite = LoadSprite(ProceduralTextureFactory.UiPillPath);
            _roundedSprite = LoadSprite(ProceduralTextureFactory.UiRoundedPath);
            _circleSprite = LoadSprite(ProceduralTextureFactory.UiCirclePath);
            _menuBackgroundSprite = LoadSprite(ProceduralTextureFactory.MenuBackgroundPath);
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite)
                return sprite;

            // Fallback: ensure the texture is imported as a sprite.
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
        private static void UpgradeGameplayScene(string path, Material skybox)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[VisualUpgrade] Missing scene: {path}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            ApplyLightingAndSky(skybox);
            AddRoadDetails(scene);
            ApplyHudDesign(scene);
            TuneWeaponViewmodels(scene);
            Transform safeArea = FindNamedTransform(scene, "SafeAreaRoot");
            if (safeArea)
                EnsureSettingsUi(safeArea, inGame: true);
            else
                Debug.LogWarning($"[VisualUpgrade] SafeAreaRoot not found in {path}");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[VisualUpgrade] Scene upgraded: {path}");
        }

        private static void ApplyLightingAndSky(Material skybox)
        {
            if (skybox)
                RenderSettings.skybox = skybox;

            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.reflectionIntensity = 0.55f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 110f;
            RenderSettings.fogEndDistance = 560f;
            RenderSettings.fogColor = new Color(0.78f, 0.70f, 0.59f, 1f);

            Light sun = null;
            foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional)
                {
                    sun = light;
                    break;
                }
            }

            if (sun)
            {
                sun.transform.rotation = Quaternion.Euler(SunEuler);
                sun.color = new Color(1f, 0.95f, 0.85f);
                sun.intensity = 1.22f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.85f;
                RenderSettings.sun = sun;
            }

            Camera camera = Camera.main;
            if (!camera)
            {
                Camera[] cameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (cameras.Length > 0)
                    camera = cameras[0];
            }

            if (camera)
            {
                camera.clearFlags = CameraClearFlags.Skybox;
                camera.farClipPlane = Mathf.Max(camera.farClipPlane, 600f);
                camera.allowHDR = true;
            }
        }

        // ------------------------------------------------------------------
        // Road detailing
        // ------------------------------------------------------------------
        private static void AddRoadDetails(Scene scene)
        {
            Material centerMat = AssetDatabase.LoadAssetAtPath<Material>(ProceduralTextureFactory.CenterLineMaterialPath);
            Material edgeMat = AssetDatabase.LoadAssetAtPath<Material>(ProceduralTextureFactory.EdgeLineMaterialPath);
            Material potholeMat = AssetDatabase.LoadAssetAtPath<Material>(ProceduralTextureFactory.PotholeMaterialPath);
            Material crackMat = AssetDatabase.LoadAssetAtPath<Material>(ProceduralTextureFactory.CrackMaterialPath);
            Material tireMat = AssetDatabase.LoadAssetAtPath<Material>(ProceduralTextureFactory.TireMaterialPath);

            int roads = 0;
            var strips = new List<Transform>();
            foreach (Transform candidate in FindAllTransforms(scene))
            {
                if (!candidate)
                    continue;
                if (candidate.name.Contains("ConvoyRoadStrip") || candidate.name.Contains("RoadStrip"))
                    strips.Add(candidate);
            }

            foreach (Transform t in strips)
            {
                if (!t)
                    continue;

                Transform parent = t.parent ? t.parent : t.root;
                Transform old = parent.Find("RoadDetail");
                if (old)
                    UnityEngine.Object.DestroyImmediate(old.gameObject);

                GameObject detailRoot = new GameObject("RoadDetail");
                detailRoot.transform.SetParent(parent, false);
                detailRoot.transform.localPosition = Vector3.zero;
                detailRoot.transform.localRotation = Quaternion.identity;
                detailRoot.transform.localScale = Vector3.one;

                Vector3 right = t.right.normalized;
                Vector3 forward = t.forward.normalized;
                Vector3 up = Vector3.up;
                Vector3 center = t.position + up * (t.lossyScale.y * 0.5f);
                float length = Mathf.Abs(t.lossyScale.x);
                float width = Mathf.Abs(t.lossyScale.z);
                if (length < 4f || width < 2f)
                    continue;

                Quaternion flatRotation = Quaternion.LookRotation(Vector3.down, forward);
                var rnd = new System.Random(StableHash(scene.name) + roads * 977);

                // Center dashed line (lifted slightly to avoid z-fighting with the road top).
                const float dashLength = 2.8f;
                const float dashGap = 3.6f;
                float step = dashLength + dashGap;
                for (float x = -length * 0.5f + 2f; x < length * 0.5f - 2f; x += step)
                {
                    CreateQuad(detailRoot.transform,
                        center + right * (x + dashLength * 0.5f) + up * 0.006f,
                        flatRotation,
                        new Vector3(dashLength, 0.16f, 1f),
                        centerMat, "CenterDash");
                }

                // Solid edge lines.
                float edgeOffset = Mathf.Max(1f, width * 0.5f - 0.42f);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    CreateQuad(detailRoot.transform,
                        center + forward * (edgeOffset * sign) + up * 0.004f,
                        flatRotation,
                        new Vector3(Mathf.Max(1f, length - 1.5f), 0.18f, 1f),
                        edgeMat, "EdgeLine");
                }

                // Worn tire tracks (two lanes).
                if (tireMat)
                {
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        CreateQuad(detailRoot.transform,
                            center + forward * (width * 0.21f * sign) + up * 0.008f,
                            flatRotation,
                            new Vector3(Mathf.Max(1f, length - 4f), 1.95f, 1f),
                            tireMat, "TireTrack", castShadows: false);
                    }
                }

                // Potholes.
                if (potholeMat)
                {
                    int potholes = Mathf.Clamp(Mathf.RoundToInt(length / 13f), 6, 16);
                    for (int i = 0; i < potholes; i++)
                    {
                        float x = Mathf.Lerp(-length * 0.5f + 8f, length * 0.5f - 8f, (float)rnd.NextDouble());
                        float z = Mathf.Lerp(-width * 0.5f + 1.1f, width * 0.5f - 1.1f, (float)rnd.NextDouble());
                        float scale = Mathf.Lerp(1.5f, 3.4f, (float)rnd.NextDouble());
                        float angle = (float)rnd.NextDouble() * 360f;
                        CreateQuad(detailRoot.transform,
                            center + right * x + forward * z + up * 0.012f,
                            flatRotation * Quaternion.Euler(0f, 0f, angle),
                            new Vector3(scale, scale * Mathf.Lerp(0.7f, 1.2f, (float)rnd.NextDouble()), 1f),
                            potholeMat, "Pothole", castShadows: false);
                    }
                }

                // Cracks.
                if (crackMat)
                {
                    int cracks = Mathf.Clamp(Mathf.RoundToInt(length / 16f), 5, 13);
                    for (int i = 0; i < cracks; i++)
                    {
                        float x = Mathf.Lerp(-length * 0.5f + 6f, length * 0.5f - 6f, (float)rnd.NextDouble());
                        float z = Mathf.Lerp(-width * 0.5f + 0.8f, width * 0.5f - 0.8f, (float)rnd.NextDouble());
                        float lengthScale = Mathf.Lerp(3f, 8f, (float)rnd.NextDouble());
                        float widthScale = Mathf.Lerp(0.9f, 2.2f, (float)rnd.NextDouble());
                        float angle = (float)rnd.NextDouble() * 360f;
                        CreateQuad(detailRoot.transform,
                            center + right * x + forward * z + up * 0.014f,
                            flatRotation * Quaternion.Euler(0f, 0f, angle),
                            new Vector3(lengthScale, widthScale, 1f),
                            crackMat, "Crack", castShadows: false);
                    }
                }

                roads++;
            }

            if (roads == 0)
                Debug.LogWarning("[VisualUpgrade] No convoy road strip found in " + scene.name);
        }

        private static GameObject CreateQuad(Transform parent, Vector3 worldPosition, Quaternion rotation,
            Vector3 scale, Material material, string name, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            go.transform.rotation = rotation;
            go.transform.localScale = scale;

            Collider collider = go.GetComponent<Collider>();
            if (collider)
                UnityEngine.Object.DestroyImmediate(collider);

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            return go;
        }

        // ------------------------------------------------------------------
        // HUD
        // ------------------------------------------------------------------
        /// <summary>
        /// The imported third-person weapon meshes sit straight up in front of
        /// the camera; nudge them into a believable first-person viewmodel pose
        /// and trim the scale so they no longer block the screen.
        /// </summary>
        private static void TuneWeaponViewmodels(Scene scene)
        {
            foreach (WeaponItem item in FindAll<WeaponItem>(scene))
            {
                if (!item)
                    continue;

                SerializedObject serialized = new SerializedObject(item);
                SerializedProperty idProperty = serialized.FindProperty("weaponId");
                string id = idProperty != null ? idProperty.stringValue : string.Empty;

                Vector3 position;
                Vector3 euler;
                switch (id)
                {
                    case "crowbar":
                        position = new Vector3(0.30f, -0.28f, 0.70f);
                        euler = new Vector3(-10f, -30f, 32f);
                        break;
                    case "mine":
                        position = new Vector3(0.27f, -0.28f, 0.62f);
                        euler = new Vector3(14f, -22f, 4f);
                        break;
                    case "ak74":
                        position = new Vector3(0.23f, -0.22f, 0.50f);
                        euler = new Vector3(2f, -4f, 0f);
                        break;
                    case "rpg7":
                        position = new Vector3(0.23f, -0.22f, 0.50f);
                        euler = new Vector3(0f, -2f, 0f);
                        break;
                    case "m1911":
                        position = new Vector3(0.20f, -0.20f, 0.42f);
                        euler = new Vector3(2f, -6f, 0f);
                        break;
                    default:
                        continue;
                }

                SerializedProperty field = serialized.FindProperty("equipLocalPosition");
                if (field != null)
                    field.vector3Value = position;
                field = serialized.FindProperty("equipLocalEuler");
                if (field != null)
                    field.vector3Value = euler;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                // Keep the edit-mode scene view in sync with the runtime pose so
                // screenshots and manual inspection match gameplay.
                item.transform.localPosition = position;
                item.transform.localRotation = Quaternion.Euler(euler);

                float scale = id == "crowbar" ? 0.55f : id == "mine" ? 0.70f : id == "m1911" ? 0.85f : 0.92f;
                foreach (Transform child in item.transform)
                {
                    if (id == "m1911")
                    {
                        if (!child.name.ToLowerInvariant().Contains("muzzle"))
                            child.localScale = Vector3.one * scale;
                        continue;
                    }
                    if (child.name == "crowbar_prefab" || child.name == "Blast_set_prefab" ||
                        child.name == "AK74" || child.name == "RPG7")
                        child.localScale = Vector3.one * scale;
                }
            }
        }

        private static void ApplyHudDesign(Scene scene)
        {
            List<TouchButton> touchButtons = FindAll<TouchButton>(scene);
            foreach (TouchButton button in touchButtons)
                StyleTouchButton(button);

            foreach (VirtualJoystick joystick in FindAll<VirtualJoystick>(scene))
                StyleJoystick(joystick);

            foreach (TMP_Text text in FindAll<TMP_Text>(scene))
                StyleHudText(text);

            foreach (Image image in FindAll<Image>(scene))
                StyleNamedPanel(image);

            foreach (Button button in FindAll<Button>(scene))
                StyleMenuButton(button);
        }

        private static void StyleTouchButton(TouchButton button)
        {
            if (!button)
                return;

            RectTransform rt = button.GetComponent<RectTransform>();
            Image image = button.GetComponent<Image>();
            TMP_Text label = button.transform.Find("Label")?.GetComponent<TMP_Text>();

            string display = null;
            Color color = image ? image.color : new Color(0.18f, 0.22f, 0.28f, 0.92f);
            bool circle = false;
            bool known = true;
            float fontSize = label ? label.fontSize : 28f;
            Vector2 size = rt ? rt.sizeDelta : new Vector2(160f, 90f);
            Vector2 position = rt ? rt.anchoredPosition : Vector2.zero;

            switch (button.gameObject.name)
            {
                case "FireButton":
                    display = "ATE\u015E";
                    color = new Color(0.86f, 0.18f, 0.14f, 0.94f);
                    circle = true;
                    fontSize = 42f;
                    size = new Vector2(212f, 212f);
                    position = new Vector2(-186f, 250f);
                    break;
                case "AimButton":
                    display = "N\u0130\u015EAN";
                    color = new Color(0.13f, 0.48f, 0.86f, 0.90f);
                    circle = true;
                    fontSize = 29f;
                    size = new Vector2(152f, 152f);
                    position = new Vector2(-376f, 306f);
                    break;
                case "ReloadButton":
                    display = "\u015EARJ\u00D6R";
                    color = new Color(0.20f, 0.24f, 0.30f, 0.94f);
                    fontSize = 26f;
                    size = new Vector2(160f, 104f);
                    position = new Vector2(-384f, 462f);
                    break;
                case "CrouchButton":
                    display = "E\u011E\u0130L";
                    color = new Color(0.20f, 0.24f, 0.30f, 0.94f);
                    fontSize = 26f;
                    size = new Vector2(152f, 104f);
                    position = new Vector2(-198f, 470f);
                    break;
                case "DetonateButton":
                    display = "PATLAT";
                    color = new Color(0.95f, 0.44f, 0.10f, 0.96f);
                    fontSize = 29f;
                    size = new Vector2(190f, 102f);
                    position = new Vector2(-384f, 624f);
                    break;
                case "InteractButton":
                    display = "MEVZ\u0130";
                    color = new Color(0.12f, 0.62f, 0.36f, 0.96f);
                    fontSize = 28f;
                    size = new Vector2(196f, 102f);
                    position = new Vector2(-188f, 624f);
                    break;
                case "SwitchWeaponButton":
                    display = "S\u0130LAH";
                    color = new Color(0.17f, 0.20f, 0.25f, 0.92f);
                    fontSize = 26f;
                    size = new Vector2(196f, 92f);
                    position = new Vector2(-600f, 360f);
                    break;
                case "CameraToggleButton":
                    display = "KAMERA";
                    color = new Color(0.17f, 0.20f, 0.25f, 0.92f);
                    fontSize = 24f;
                    size = new Vector2(196f, 86f);
                    position = new Vector2(-600f, 240f);
                    break;
                default:
                    display = null;
                    known = false;
                    break;
            }

            if (rt)
            {
                // Normalise every action button to the same bottom-right anchor so
                // the layout is identical on all levels and aspect ratios.
                if (known)
                {
                    rt.anchorMin = new Vector2(1f, 0f);
                    rt.anchorMax = new Vector2(1f, 0f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                }
                rt.sizeDelta = size;
                rt.anchoredPosition = position;
            }

            if (image)
            {
                image.sprite = circle ? _circleSprite : _pillSprite;
                image.type = circle ? Image.Type.Simple : Image.Type.Sliced;
                image.color = color;
                image.raycastTarget = true;
                EnsureShadow(image, new Vector2(0f, -3f), 0.45f);
            }

            SerializedObject serialized = new SerializedObject(button);
            SerializedProperty target = serialized.FindProperty("targetGraphic");
            if (target != null && image != null)
                target.objectReferenceValue = image;
            SetColor(serialized, "normalColor", color);
            SetColor(serialized, "pressedColor", Color.Lerp(color, Color.white, 0.35f));
            serialized.ApplyModifiedPropertiesWithoutUndo();

            if (label)
            {
                if (!string.IsNullOrEmpty(display))
                    label.text = display;
                label.fontSize = fontSize;
                TrySetBold(label);
                label.color = Color.white;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                TryApplyOutline(label, 0.14f, 180);
                label.raycastTarget = false;
            }
        }

        private static void StyleJoystick(VirtualJoystick joystick)
        {
            if (!joystick)
                return;

            Transform baseTransform = joystick.transform.Find("JoystickBase");
            Transform handleTransform = baseTransform ? baseTransform.Find("Handle") : null;

            if (baseTransform)
            {
                RectTransform rt = baseTransform.GetComponent<RectTransform>();
                if (rt)
                {
                    rt.sizeDelta = new Vector2(268f, 268f);
                    rt.anchoredPosition = new Vector2(214f, 214f);
                }

                Image image = baseTransform.GetComponent<Image>();
                if (image)
                {
                    image.sprite = _circleSprite;
                    image.type = Image.Type.Simple;
                    image.color = new Color(0.08f, 0.11f, 0.15f, 0.38f);
                    EnsureOutline(image, new Color(1f, 1f, 1f, 0.22f), new Vector2(2f, -2f));
                }
            }

            if (handleTransform)
            {
                RectTransform rt = handleTransform.GetComponent<RectTransform>();
                if (rt)
                    rt.sizeDelta = new Vector2(112f, 112f);

                Image image = handleTransform.GetComponent<Image>();
                if (image)
                {
                    image.sprite = _circleSprite;
                    image.type = Image.Type.Simple;
                    image.color = new Color(0.92f, 0.94f, 0.97f, 0.70f);
                    EnsureOutline(image, new Color(0f, 0f, 0f, 0.28f), new Vector2(1.5f, -1.5f));
                }
            }

            SerializedObject serialized = new SerializedObject(joystick);
            SetColor(serialized, "restingBackgroundColor", new Color(0.08f, 0.11f, 0.15f, 0.38f));
            SetColor(serialized, "activeBackgroundColor", new Color(0.12f, 0.18f, 0.26f, 0.58f));
            SetColor(serialized, "restingHandleColor", new Color(0.92f, 0.94f, 0.97f, 0.70f));
            SetColor(serialized, "activeHandleColor", new Color(1f, 1f, 1f, 0.95f));
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void StyleHudText(TMP_Text text)
        {
            if (!text)
                return;

            switch (text.gameObject.name)
            {
                case "AmmoText":
                    text.fontSize = 46f;
                    TrySetBold(text);
                    text.color = new Color(1f, 0.86f, 0.24f, 1f);
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    TryApplyOutline(text, 0.16f, 170);
                    SetBottomRight(text.rectTransform, new Vector2(460f, 64f), new Vector2(-26f, 22f));
                    break;
                case "WeaponNameText":
                    text.fontSize = 27f;
                    TrySetBold(text);
                    text.color = new Color(0.96f, 0.96f, 0.94f, 1f);
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    TryApplyOutline(text, 0.14f, 170);
                    SetBottomRight(text.rectTransform, new Vector2(460f, 42f), new Vector2(-26f, 90f));
                    break;
                case "CameraModeText":
                    text.fontSize = 27f;
                    TrySetBold(text);
                    text.color = new Color(0.95f, 0.90f, 0.32f, 1f);
                    TryApplyOutline(text, 0.14f, 170);
                    break;
                case "MissionTitle":
                    text.fontSize = 30f;
                    TrySetBold(text);
                    text.color = new Color(0.98f, 0.83f, 0.29f, 1f);
                    TryApplyOutline(text, 0.14f, 170);
                    break;
                case "ObjectiveProgress":
                    text.fontSize = 29f;
                    TrySetBold(text);
                    TryApplyOutline(text, 0.12f, 170);
                    break;
                case "ResourceText":
                    text.fontSize = 27f;
                    TrySetBold(text);
                    TryApplyOutline(text, 0.12f, 170);
                    break;
                case "InteractionPromptText":
                    text.fontSize = 29f;
                    TrySetBold(text);
                    text.color = new Color(0.55f, 1f, 0.70f, 1f);
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    TryApplyOutline(text, 0.14f, 170);
                    SetRect(text.rectTransform, new Vector2(640f, 52f), new Vector2(0f, 138f));
                    break;
                case "HPText":
                    text.fontSize = 26f;
                    TrySetBold(text);
                    TryApplyOutline(text, 0.12f, 170);
                    break;
                case "ResultTitle":
                    text.fontSize = 52f;
                    TrySetBold(text);
                    TryApplyOutline(text, 0.16f, 170);
                    break;
                case "ResultReason":
                    text.fontSize = 30f;
                    TrySetBold(text);
                    TryApplyOutline(text, 0.12f, 170);
                    break;
            }
        }

        private static void StyleNamedPanel(Image image)
        {
            if (!image)
                return;

            string name = image.gameObject.name;
            switch (name)
            {
                case "TopObjectiveBar":
                    image.sprite = _roundedSprite;
                    image.type = Image.Type.Sliced;
                    image.color = new Color(0.035f, 0.05f, 0.075f, 0.84f);
                    SetRect(image.rectTransform, new Vector2(892f, 112f), new Vector2(0f, -16f));
                    EnsureShadow(image, new Vector2(0f, -4f), 0.35f);
                    break;
                case "ResultPanel":
                    image.sprite = _roundedSprite;
                    image.type = Image.Type.Sliced;
                    image.color = new Color(0.025f, 0.04f, 0.06f, 0.97f);
                    SetRect(image.rectTransform, new Vector2(920f, 440f), Vector2.zero);
                    EnsureShadow(image, new Vector2(0f, -6f), 0.50f);
                    break;
                case "PlayerHPBar":
                    image.sprite = _roundedSprite;
                    image.type = Image.Type.Sliced;
                    image.color = new Color(0.04f, 0.06f, 0.08f, 0.86f);
                    SetRect(image.rectTransform, new Vector2(304f, 42f), new Vector2(24f, -78f));
                    break;
                case "Fill":
                    if (image.transform.parent && image.transform.parent.name == "PlayerHPBar")
                    {
                        image.sprite = _roundedSprite;
                        image.type = Image.Type.Sliced;
                        image.color = new Color(0.24f, 0.86f, 0.38f, 1f);
                    }
                    break;
                case "HeatBarRoot":
                    image.sprite = _pillSprite;
                    image.type = Image.Type.Sliced;
                    image.color = new Color(0.05f, 0.06f, 0.08f, 0.88f);
                    SetRect(image.rectTransform, new Vector2(392f, 26f), new Vector2(0f, 92f));
                    break;
                case "HeatBarFill":
                    image.sprite = _pillSprite;
                    image.type = Image.Type.Sliced;
                    break;
            }
        }

        private static void StyleMenuButton(Button button)
        {
            if (!button)
                return;

            string name = button.gameObject.name;
            Image image = button.GetComponent<Image>();
            TMP_Text label = button.transform.Find("Label")?.GetComponent<TMP_Text>();

            if (name == "TopMenuButton")
            {
                if (image)
                {
                    image.sprite = _pillSprite;
                    image.type = Image.Type.Sliced;
                    image.color = new Color(0.16f, 0.20f, 0.27f, 0.94f);
                    SetRect(image.rectTransform, new Vector2(196f, 66f), new Vector2(-24f, -20f));
                    EnsureShadow(image, new Vector2(0f, -3f), 0.35f);
                }
                if (label)
                {
                    label.text = "MEN\u00DC";
                    label.fontSize = 28f;
                    TrySetBold(label);
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    TryApplyOutline(label, 0.12f, 160);
                }
            }
            else if (name == "RestartButton" || name == "MainMenuButton" || name == "NextLevelButton")
            {
                if (image)
                {
                    image.sprite = _pillSprite;
                    image.type = Image.Type.Sliced;
                    EnsureShadow(image, new Vector2(0f, -4f), 0.4f);
                    // Keep in sync with ModernHudOverhaulBuilder.ApplyResultPanel (three-button row).
                    Vector2 position = name == "RestartButton" ? new Vector2(-272f, -112f)
                        : name == "NextLevelButton" ? new Vector2(272f, -112f)
                        : new Vector2(0f, -112f);
                    SetRect(image.rectTransform, new Vector2(244f, 74f), position);
                }
                if (label)
                {
                    label.fontSize = 22f;
                    TrySetBold(label);
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    TryApplyOutline(label, 0.12f, 160);
                }
            }
        }

        // ------------------------------------------------------------------
        // Main menu
        // ------------------------------------------------------------------
        private static void UpgradeMainMenu()
        {
            if (!File.Exists(MainMenuScene))
                return;

            Scene scene = EditorSceneManager.OpenScene(MainMenuScene, OpenSceneMode.Single);
            Transform safeArea = FindNamedTransform(scene, "SafeAreaRoot");

            if (safeArea)
            {
                Image background = safeArea.GetComponent<Image>();
                if (background && _menuBackgroundSprite)
                {
                    background.sprite = _menuBackgroundSprite;
                    background.type = Image.Type.Simple;
                    background.color = new Color(1f, 1f, 1f, 1f);
                }

                foreach (TMP_Text text in safeArea.GetComponentsInChildren<TMP_Text>(true))
                    StyleMenuText(text);

                foreach (Image image in safeArea.GetComponentsInChildren<Image>(true))
                    StyleMenuImage(image);

                GridLayoutGroup grid = safeArea.GetComponentInChildren<GridLayoutGroup>(true);
                if (grid)
                {
                    grid.cellSize = new Vector2(398f, 300f);
                    grid.spacing = new Vector2(26f, 30f);
                    RectTransform gridRt = grid.GetComponent<RectTransform>();
                    if (gridRt)
                        gridRt.sizeDelta = new Vector2(1678f, 650f);
                }

                EnsureSettingsUi(safeArea, inGame: false);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[VisualUpgrade] Main menu upgraded.");
        }

        private static void StyleMenuText(TMP_Text text)
        {
            switch (text.gameObject.name)
            {
                case "GameTitle":
                    text.fontSize = 72f;
                    TrySetBold(text);
                    text.color = new Color(0.98f, 0.80f, 0.24f, 1f);
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    TryApplyOutline(text, 0.18f, 160);
                    SetRect(text.rectTransform, new Vector2(1500f, 100f), new Vector2(0f, -40f));
                    break;
                case "GameSubtitle":
                    text.fontSize = 31f;
                    TrySetBold(text);
                    text.color = new Color(0.86f, 0.89f, 0.93f, 1f);
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    TryApplyOutline(text, 0.10f, 120);
                    SetRect(text.rectTransform, new Vector2(1300f, 50f), new Vector2(0f, -152f));
                    break;
                case "Title":
                    text.fontSize = 31f;
                    TrySetBold(text);
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    TryApplyOutline(text, 0.12f, 150);
                    SetRect(text.rectTransform, new Vector2(360f, 58f), new Vector2(0f, -30f));
                    break;
                case "Description":
                    text.fontSize = 23f;
                    text.color = new Color(0.86f, 0.89f, 0.93f, 1f);
                    SetRect(text.rectTransform, new Vector2(350f, 110f), new Vector2(0f, 14f));
                    break;
                case "PlayText":
                    text.fontSize = 28f;
                    TrySetBold(text);
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    TryApplyOutline(text, 0.10f, 130);
                    break;
            }
        }

        private static void StyleMenuImage(Image image)
        {
            if (!image)
                return;

            string name = image.gameObject.name;
            if (name.StartsWith("LevelButton_", StringComparison.Ordinal))
            {
                image.sprite = _roundedSprite;
                image.type = Image.Type.Sliced;
                image.color = new Color(0.09f, 0.12f, 0.17f, 0.94f);
                EnsureShadow(image, new Vector2(0f, -5f), 0.45f);
            }
            else if (name == "PlayBadge")
            {
                image.sprite = _pillSprite;
                image.type = Image.Type.Sliced;
                image.color = new Color(image.color.r, image.color.g, image.color.b, 0.96f);
                EnsureShadow(image, new Vector2(0f, -3f), 0.35f);
                SetRect(image.rectTransform, new Vector2(216f, 46f), new Vector2(0f, 16f));
            }
            else if (name == "AccentStripe")
            {
                image.color = new Color(image.color.r, image.color.g, image.color.b, 0.95f);
            }
        }

        // ------------------------------------------------------------------
        // Settings overlay (menu + in-game)
        // ------------------------------------------------------------------
        private static void EnsureSettingsUi(Transform safeArea, bool inGame)
        {
            Transform old = safeArea.Find("SettingsRoot");
            if (old)
                UnityEngine.Object.DestroyImmediate(old.gameObject);

            _uiFont = ResolveUiFont(safeArea);

            GameObject root = CreateUi("SettingsRoot", safeArea);
            Stretch(root.GetComponent<RectTransform>());

            Color accent = inGame
                ? new Color(0.95f, 0.55f, 0.16f, 0.96f)
                : new Color(0.96f, 0.72f, 0.20f, 0.98f);

            // Open button.
            GameObject openGo = CreateUi("SettingsButton", root.transform);
            RectTransform openRt = openGo.GetComponent<RectTransform>();
            openRt.anchorMin = new Vector2(1f, 1f);
            openRt.anchorMax = new Vector2(1f, 1f);
            openRt.pivot = new Vector2(1f, 1f);
            openRt.anchoredPosition = inGame ? new Vector2(-236f, -20f) : new Vector2(-36f, -36f);
            openRt.sizeDelta = inGame ? new Vector2(190f, 66f) : new Vector2(216f, 68f);

            Image openImage = openGo.AddComponent<Image>();
            openImage.sprite = _pillSprite;
            openImage.type = Image.Type.Sliced;
            openImage.color = new Color(0.14f, 0.18f, 0.24f, 0.94f);
            EnsureShadow(openImage, new Vector2(0f, -3f), 0.4f);

            Button openButton = openGo.AddComponent<Button>();
            ColorBlock openColors = openButton.colors;
            openColors.normalColor = Color.white;
            openColors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            openColors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            openButton.colors = openColors;

            CreateText("Label", openGo.transform, Vector2.zero, new Vector2(184f, 56f),
                inGame ? "AYAR" : "AYARLAR", 28f, TextAlignmentOptions.Center, Color.white, bold: true, outline: true);

            // Dimmer + panel.
            GameObject dimGo = CreateUi("SettingsDimmer", root.transform);
            Stretch(dimGo.GetComponent<RectTransform>());
            Image dimImage = dimGo.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.62f);
            dimImage.raycastTarget = false;
            dimImage.enabled = false;

            GameObject panelGo = CreateUi("SettingsPanel", root.transform);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.sizeDelta = new Vector2(820f, 470f);
            panelRt.anchoredPosition = Vector2.zero;

            Image panelImage = panelGo.AddComponent<Image>();
            panelImage.sprite = _roundedSprite;
            panelImage.type = Image.Type.Sliced;
            panelImage.color = new Color(0.03f, 0.045f, 0.07f, 1f);
            EnsureShadow(panelImage, new Vector2(0f, -8f), 0.55f);

            CreateText("Title", panelGo.transform, new Vector2(0f, 158f), new Vector2(760f, 62f),
                "AYARLAR", 44f, TextAlignmentOptions.Center, new Color(0.98f, 0.80f, 0.24f, 1f), bold: true, outline: true);

            CreateText("SensitivityLabel", panelGo.transform, new Vector2(-150f, 66f), new Vector2(420f, 44f),
                "BAKI\u015E HASSAS\u0130YET\u0130", 29f, TextAlignmentOptions.Left, new Color(0.92f, 0.94f, 0.97f, 1f), bold: true);

            TMP_Text valueText = CreateText("SensitivityValue", panelGo.transform, new Vector2(300f, 66f), new Vector2(150f, 44f),
                FormatSensitivity(LookSensitivitySettings.Value), 32f, TextAlignmentOptions.Right, new Color(1f, 0.80f, 0.28f, 1f), bold: true);

            Slider slider = CreateSensitivitySlider(panelGo.transform, new Vector2(0f, 4f));

            CreateText("Hint", panelGo.transform, new Vector2(0f, -66f), new Vector2(720f, 40f),
                "D\u00FC\u015F\u00FCk = yava\u015F d\u00F6n\u00FC\u015F   \u2022   Y\u00FCksek = h\u0131zl\u0131 d\u00F6n\u00FC\u015F", 21f, TextAlignmentOptions.Center,
                new Color(0.68f, 0.73f, 0.80f, 1f));

            Button resetButton = CreatePillButton("ResetButton", panelGo.transform, new Vector2(-172f, -150f),
                new Vector2(280f, 82f), "SIFIRLA", new Color(0.24f, 0.28f, 0.35f, 0.98f), 28f);
            Button closeButton = CreatePillButton("CloseButton", panelGo.transform, new Vector2(172f, -150f),
                new Vector2(280f, 82f), "KAPAT", accent, 29f);

            panelGo.SetActive(false);

            SettingsPanelController controller = root.AddComponent<SettingsPanelController>();
            SerializedObject serialized = new SerializedObject(controller);
            SetObject(serialized, "panelRoot", panelGo);
            SetObject(serialized, "sensitivitySlider", slider);
            SetObject(serialized, "sensitivityValueText", valueText);
            SetObject(serialized, "openButton", openButton);
            SetObject(serialized, "closeButton", closeButton);
            SetObject(serialized, "resetButton", resetButton);
            // The dimmer is driven directly by SettingsPanelController (no helper component needed).
            SetObject(serialized, "dimmerImage", dimImage);

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static string FormatSensitivity(float value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture) + "x";
        }

        private static Slider CreateSensitivitySlider(Transform parent, Vector2 anchoredPosition)
        {
            GameObject sliderGo = CreateUi("SensitivitySlider", parent);
            RectTransform rt = sliderGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(660f, 70f);
            rt.anchoredPosition = anchoredPosition;

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.minValue = LookSensitivitySettings.MinValue;
            slider.maxValue = LookSensitivitySettings.MaxValue;
            slider.wholeNumbers = false;
            slider.value = LookSensitivitySettings.Value;
            slider.direction = Slider.Direction.LeftToRight;

            GameObject bgGo = CreateUi("Background", sliderGo.transform);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.5f);
            bgRt.anchorMax = new Vector2(1f, 0.5f);
            bgRt.sizeDelta = new Vector2(-28f, 20f);
            bgRt.anchoredPosition = Vector2.zero;
            Image bgImage = bgGo.AddComponent<Image>();
            bgImage.sprite = _pillSprite;
            bgImage.type = Image.Type.Sliced;
            bgImage.color = new Color(0.11f, 0.14f, 0.19f, 0.96f);
            bgImage.raycastTarget = false;

            GameObject fillArea = CreateUi("Fill Area", sliderGo.transform);
            RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
            fillAreaRt.sizeDelta = new Vector2(-40f, 20f);
            fillAreaRt.anchoredPosition = Vector2.zero;

            GameObject fillGo = CreateUi("Fill", fillArea.transform);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(1f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            Image fillImage = fillGo.AddComponent<Image>();
            fillImage.sprite = _pillSprite;
            fillImage.type = Image.Type.Sliced;
            fillImage.color = new Color(0.96f, 0.58f, 0.16f, 1f);
            fillImage.raycastTarget = false;

            GameObject handleArea = CreateUi("Handle Slide Area", sliderGo.transform);
            RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = new Vector2(0f, 0f);
            handleAreaRt.anchorMax = new Vector2(1f, 1f);
            handleAreaRt.offsetMin = new Vector2(16f, 0f);
            handleAreaRt.offsetMax = new Vector2(-16f, 0f);

            GameObject handleGo = CreateUi("Handle", handleArea.transform);
            RectTransform handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.anchorMin = new Vector2(0f, 0.5f);
            handleRt.anchorMax = new Vector2(0f, 0.5f);
            handleRt.pivot = new Vector2(0.5f, 0.5f);
            handleRt.sizeDelta = new Vector2(58f, 58f);
            handleRt.anchoredPosition = Vector2.zero;
            Image handleImage = handleGo.AddComponent<Image>();
            handleImage.sprite = _circleSprite;
            handleImage.type = Image.Type.Simple;
            handleImage.color = new Color(0.98f, 0.98f, 0.98f, 1f);
            EnsureShadow(handleImage, new Vector2(0f, -3f), 0.45f);

            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImage;
            return slider;
        }

        // ------------------------------------------------------------------
        // Generic helpers
        // ------------------------------------------------------------------
        private static GameObject CreateUi(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static TMP_Text CreateText(string name, Transform parent, Vector2 anchorPosition, Vector2 size,
            string content, float fontSize, TextAlignmentOptions alignment, Color color,
            bool bold = false, bool outline = false)
        {
            GameObject go = CreateUi(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchorPosition;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (_uiFont)
                tmp.font = _uiFont;
            else if (TMP_Settings.defaultFontAsset)
                tmp.font = TMP_Settings.defaultFontAsset;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            if (bold)
                TrySetBold(tmp);
            if (outline)
                TryApplyOutline(tmp, 0.12f, 160);

            return tmp;
        }

        private static Button CreatePillButton(string name, Transform parent, Vector2 anchoredPosition,
            Vector2 size, string label, Color color, float fontSize)
        {
            GameObject go = CreateUi(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;

            Image image = go.AddComponent<Image>();
            image.sprite = _pillSprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            EnsureShadow(image, new Vector2(0f, -4f), 0.45f);

            Button button = go.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            button.colors = colors;

            CreateText("Label", go.transform, Vector2.zero, size - new Vector2(12f, 8f),
                label, fontSize, TextAlignmentOptions.Center, Color.white, bold: true, outline: true);

            return button;
        }

        private static void EnsureShadow(Image image, Vector2 distance, float alpha)
        {
            if (!image)
                return;

            Shadow shadow = image.GetComponent<Shadow>();
            if (!shadow)
                shadow = image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, alpha);
            shadow.effectDistance = distance;
            shadow.useGraphicAlpha = true;
        }

        private static void EnsureOutline(Image image, Color color, Vector2 distance)
        {
            if (!image)
                return;

            Outline outline = image.GetComponent<Outline>();
            if (!outline)
                outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = distance;
            outline.useGraphicAlpha = true;
        }

        private static void ApplyTmpOutline(TMP_Text text, float width)
        {
            TryApplyOutline(text, width, 170);
        }

        /// <summary>
        /// TMP outline edits the text's material; when a label has no material
        /// instance yet the setter throws in the editor. Fall back to a mesh
        /// shadow so every label still reads clearly on the HUD.
        /// </summary>
        private static void TryApplyOutline(TMP_Text text, float width, byte alpha)
        {
            if (!text)
                return;

            if (text.font && text.fontSharedMaterial)
            {
                try
                {
                    text.outlineWidth = width;
                    text.outlineColor = new Color32(0, 0, 0, alpha);
                    return;
                }
                catch (Exception)
                {
                    // Fall through to the shadow based outline.
                }
            }

            Shadow shadow = text.GetComponent<Shadow>();
            if (!shadow)
                shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color32(0, 0, 0, alpha);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            shadow.useGraphicAlpha = true;
        }

        private static void TrySetBold(TMP_Text text)
        {
            if (!text || !text.font)
                return;

            try
            {
                text.fontStyle = FontStyles.Bold;
            }
            catch (Exception)
            {
                // Some generated labels have no material instance in edit mode.
            }
        }

        private static TMP_FontAsset ResolveUiFont(Transform root)
        {
            if (root)
            {
                TMP_Text sample = root.GetComponentInChildren<TMP_Text>(true);
                if (sample && sample.font)
                    return sample.font;
            }

            return TMP_Settings.defaultFontAsset;
        }

        private static void SetRect(RectTransform rt, Vector2 size, Vector2 anchoredPosition)
        {
            if (!rt)
                return;
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPosition;
        }

        private static void SetBottomRight(RectTransform rt, Vector2 size, Vector2 anchoredPosition)
        {
            if (!rt)
                return;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPosition;
        }

        private static Transform FindNamedTransform(Scene scene, string name)
        {
            foreach (Transform t in FindAllTransforms(scene))
            {
                if (t.name == name)
                    return t;
            }
            return null;
        }

        private static List<Transform> FindAllTransforms(Scene scene)
        {
            var list = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
                list.AddRange(root.GetComponentsInChildren<Transform>(true));
            return list;
        }

        private static List<T> FindAll<T>(Scene scene) where T : Component
        {
            var list = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
                list.AddRange(root.GetComponentsInChildren<T>(true));
            return list;
        }

        private static int StableHash(string value)
        {
            unchecked
            {
                int hash = 17;
                foreach (char c in value)
                    hash = hash * 31 + c;
                return hash;
            }
        }

        private static void SetObject(SerializedObject serialized, string field, UnityEngine.Object value)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property != null)
                property.objectReferenceValue = value;
        }

        private static void SetColor(SerializedObject serialized, string field, Color color)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property != null)
                property.colorValue = color;
        }
    }
}
