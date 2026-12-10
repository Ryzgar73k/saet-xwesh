using System;
using System.IO;
using FpsGame.Weapons;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using MobileTacticalFPS.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileTacticalFPS.Editor
{
    public static class Phase1SetupBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Phase1_Sandbox.unity";
        private const string PlayerPrefabPath = "Assets/_Game/Prefabs/Player.prefab";
        private const string AkDataPath = "Assets/_Game/Data/WeaponData_AK74.asset";
        private const string PistolDataPath = "Assets/_Game/Data/WeaponData_M1911.asset";
        private const string AkPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/AK74.prefab";
        private const string PistolPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/M1911.prefab";

        [MenuItem("Tools/MobileTacticalFPS/Build Phase 1 Sandbox")]
        public static void BuildAllMenu()
        {
            BuildAllInternal();
            EditorApplication.Exit(0);
        }

        public static void BuildAllHeadless()
        {
            try
            {
                BuildAllInternal();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAllInternal()
        {
            EnsureDirectories();
            EnsureTmpResources();

            // 1. Create WeaponData ScriptableObjects
            WeaponData akData = CreateOrUpdateWeaponData(
                AkDataPath,
                "ak74",
                "AK-74",
                WeaponCategory.Primary,
                FireMode.FullAuto,
                fireRate: 10f,
                damage: 30f,
                range: 180f,
                magSize: 30,
                reloadDuration: 1.55f,
                recoilKick: new Vector2(1.25f, 0.45f),
                vmBack: 0.045f,
                vmUp: 2.5f,
                adsOffset: new Vector3(0f, -0.145f, 0.35f),
                adsFov: 52f);

            WeaponData pistolData = CreateOrUpdateWeaponData(
                PistolDataPath,
                "m1911",
                "M1911",
                WeaponCategory.Secondary,
                FireMode.SemiAuto,
                fireRate: 6f,
                damage: 35f,
                range: 120f,
                magSize: 12,
                reloadDuration: 1.2f,
                recoilKick: new Vector2(1.75f, 0.3f),
                vmBack: 0.055f,
                vmUp: 4f,
                adsOffset: new Vector3(0f, -0.14f, 0.39f),
                adsFov: 58f);

            // 2. Create clean URP materials for sandbox
            Material floorMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Sandbox_Floor.mat", new Color(0.28f, 0.29f, 0.26f, 1f), 0.15f);
            Material coverMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Sandbox_Cover.mat", new Color(0.45f, 0.42f, 0.36f, 1f), 0.2f);
            Material targetMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Sandbox_Target.mat", new Color(0.85f, 0.25f, 0.22f, 1f), 0.25f);
            Material playerTpsMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Player_TPS_Placeholder.mat", new Color(0.22f, 0.36f, 0.24f, 1f), 0.2f);
            Material visorMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Player_Visor_Placeholder.mat", new Color(0.12f, 0.14f, 0.18f, 1f), 0.5f);

            // 3. Create new Scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.48f, 1f);

            // Lighting
            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.25f;
            dirLight.color = new Color(1f, 0.96f, 0.88f, 1f);
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            // Environment geometry
            GameObject envRoot = new GameObject("Environment");
            CreateBox("Ground", envRoot.transform, new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f), floorMat);

            // Cover blocks & crouch ceiling arch
            CreateBox("Cover_Left", envRoot.transform, new Vector3(-4.5f, 0.65f, 6f), new Vector3(3.5f, 1.3f, 0.8f), coverMat);
            CreateBox("Cover_Right", envRoot.transform, new Vector3(4.5f, 1.0f, 9f), new Vector3(3.5f, 2.0f, 0.8f), coverMat);
            CreateBox("Cover_CenterLow", envRoot.transform, new Vector3(0f, 0.5f, 4.5f), new Vector3(2.4f, 1.0f, 0.7f), coverMat);
            CreateBox("CrouchArch_PillarL", envRoot.transform, new Vector3(-4.2f, 1.1f, -3f), new Vector3(0.6f, 2.2f, 2.5f), coverMat);
            CreateBox("CrouchArch_PillarR", envRoot.transform, new Vector3(-1.8f, 1.1f, -3f), new Vector3(0.6f, 2.2f, 2.5f), coverMat);
            CreateBox("CrouchArch_Roof", envRoot.transform, new Vector3(-3f, 1.75f, -3f), new Vector3(3.0f, 0.8f, 2.5f), coverMat);

            // Sample ThirdParty props to verify URP rendering
            InstantiatePropIfPresent("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_004.prefab", envRoot.transform, new Vector3(-2.5f, 0f, 10f), Quaternion.identity);
            InstantiatePropIfPresent("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrel_005.prefab", envRoot.transform, new Vector3(2.8f, 0f, 7.5f), Quaternion.identity);

            // Shootable Targets
            GameObject targetsRoot = new GameObject("Targets");
            CreateTarget("Target_01_Cube", targetsRoot.transform, PrimitiveType.Cube, new Vector3(-3f, 1.0f, 15f), new Vector3(1.1f, 2.0f, 0.6f), targetMat, 90f);
            CreateTarget("Target_02_Cylinder", targetsRoot.transform, PrimitiveType.Cylinder, new Vector3(0f, 1.0f, 18f), new Vector3(1.0f, 1.0f, 1.0f), targetMat, 100f);
            CreateTarget("Target_03_Cube", targetsRoot.transform, PrimitiveType.Cube, new Vector3(3.5f, 1.0f, 14f), new Vector3(1.1f, 2.0f, 0.6f), targetMat, 60f);
            CreateTarget("Target_04_Far", targetsRoot.transform, PrimitiveType.Cube, new Vector3(1.5f, 1.2f, 24f), new Vector3(1.3f, 2.4f, 0.6f), targetMat, 120f);

            // 4. Build Player hierarchy & save Prefab
            GameObject playerGo = BuildPlayerObject(akData, pistolData, playerTpsMat, visorMat);
            playerGo.transform.position = new Vector3(0f, 0.05f, 0f);
            GameObject playerPrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(playerGo, PlayerPrefabPath, InteractionMode.AutomatedAction);
            Debug.Log($"[Phase1Setup] Saved Player prefab at {PlayerPrefabPath} ({playerPrefab.name})");

            // 5. Build HUD + Multi-Touch Canvas + EventSystem
            BuildHudAndTouchCanvas(playerGo);

            // 6. Save Scene and register in EditorBuildSettings
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 7. Log weapon bounds for reference
            LogWeaponBounds(playerGo);
            Debug.Log("[Phase1Setup] Phase1_Sandbox built and registered as build scene #0.");
        }

        private static GameObject BuildPlayerObject(WeaponData akData, WeaponData pistolData, Material tpsBodyMat, Material visorMat)
        {
            GameObject player = new GameObject("Player");
            player.tag = "Player";

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.35f;

            DesktopInputSource desktop = player.AddComponent<DesktopInputSource>();
            CombinedPlayerInputSource combined = player.AddComponent<CombinedPlayerInputSource>();
            PlayerMotor motor = player.AddComponent<PlayerMotor>();
            CameraModeController camMode = player.AddComponent<CameraModeController>();
            WeaponSwitcher switcher = player.AddComponent<WeaponSwitcher>();
            WeaponController weaponCtrl = player.AddComponent<WeaponController>();

            // CameraPivot & Main Camera
            GameObject pivot = new GameObject("CameraPivot");
            pivot.transform.SetParent(player.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 1.6f, 0f);

            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(pivot.transform, false);
            Camera cam = camObj.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 350f;
            cam.fieldOfView = 70f;
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<UniversalAdditionalCameraData>();

            // WeaponHolder under CameraPivot
            GameObject holder = new GameObject("WeaponHolder");
            holder.transform.SetParent(pivot.transform, false);

            WeaponItem akItem = CreateWeaponSlot(
                holder.transform,
                "Weapon_AK74",
                AkPrefabPath,
                akData,
                slot: 1,
                equipPos: new Vector3(0.24f, -0.22f, 0.45f),
                equipEuler: Vector3.zero,
                muzzleLocalPos: new Vector3(0f, 0.05f, 0.55f));

            WeaponItem pistolItem = CreateWeaponSlot(
                holder.transform,
                "Weapon_M1911",
                PistolPrefabPath,
                pistolData,
                slot: 2,
                equipPos: new Vector3(0.22f, -0.20f, 0.46f),
                equipEuler: Vector3.zero,
                muzzleLocalPos: new Vector3(0f, 0.04f, 0.24f));

            // Minimal TPS Body Placeholder
            GameObject tpsBody = new GameObject("TpsBodyVisual");
            tpsBody.transform.SetParent(player.transform, false);

            GameObject torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torso.name = "Torso";
            UnityEngine.Object.DestroyImmediate(torso.GetComponent<Collider>());
            torso.transform.SetParent(tpsBody.transform, false);
            torso.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            torso.transform.localScale = new Vector3(0.62f, 0.92f, 0.62f);
            torso.GetComponent<Renderer>().sharedMaterial = tpsBodyMat;

            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor";
            UnityEngine.Object.DestroyImmediate(visor.GetComponent<Collider>());
            visor.transform.SetParent(tpsBody.transform, false);
            visor.transform.localPosition = new Vector3(0f, 1.56f, 0.22f);
            visor.transform.localScale = new Vector3(0.32f, 0.14f, 0.18f);
            visor.GetComponent<Renderer>().sharedMaterial = visorMat;

            GameObject tpsGun = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tpsGun.name = "TpsWeaponPlaceholder";
            UnityEngine.Object.DestroyImmediate(tpsGun.GetComponent<Collider>());
            tpsGun.transform.SetParent(tpsBody.transform, false);
            tpsGun.transform.localPosition = new Vector3(0.24f, 1.18f, 0.36f);
            tpsGun.transform.localScale = new Vector3(0.08f, 0.12f, 0.6f);
            tpsGun.GetComponent<Renderer>().sharedMaterial = visorMat;

            GameObject tpsMuzzle = new GameObject("TpsMuzzle");
            tpsMuzzle.transform.SetParent(tpsGun.transform, false);
            tpsMuzzle.transform.localPosition = new Vector3(0f, 0f, 0.55f);

            tpsBody.SetActive(false);

            // Wire serialized fields cleanly
            WireField(combined, "desktopInput", desktop);
            WireField(motor, "inputSourceBehaviour", combined);

            WireField(camMode, "inputSourceBehaviour", combined);
            WireField(camMode, "playerMotor", motor);
            WireField(camMode, "cameraPivot", pivot.transform);
            WireField(camMode, "activeCamera", cam);
            WireField(camMode, "weaponHolder", holder.transform);
            WireField(camMode, "tpsBodyVisual", tpsBody);

            WireField(switcher, "inputSourceBehaviour", combined);
            WireField(switcher, "weaponHolder", holder.transform);
            SerializedObject swSo = new SerializedObject(switcher);
            SerializedProperty listProp = swSo.FindProperty("weapons");
            listProp.ClearArray();
            listProp.InsertArrayElementAtIndex(0);
            listProp.GetArrayElementAtIndex(0).objectReferenceValue = akItem;
            listProp.InsertArrayElementAtIndex(1);
            listProp.GetArrayElementAtIndex(1).objectReferenceValue = pistolItem;
            swSo.ApplyModifiedPropertiesWithoutUndo();

            WireField(weaponCtrl, "inputSourceBehaviour", combined);
            WireField(weaponCtrl, "weaponSwitcher", switcher);
            WireField(weaponCtrl, "cameraController", camMode);
            WireField(weaponCtrl, "playerMotor", motor);
            WireField(weaponCtrl, "tpsMuzzleFallback", tpsMuzzle.transform);

            return player;
        }

        private static WeaponItem CreateWeaponSlot(
            Transform holder,
            string slotName,
            string prefabPath,
            WeaponData data,
            int slot,
            Vector3 equipPos,
            Vector3 equipEuler,
            Vector3 muzzleLocalPos)
        {
            GameObject slotGo = new GameObject(slotName);
            slotGo.transform.SetParent(holder, false);
            slotGo.transform.localPosition = equipPos;
            slotGo.transform.localRotation = Quaternion.Euler(equipEuler);

            WeaponItem item = slotGo.AddComponent<WeaponItem>();

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab)
            {
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, slotGo.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                foreach (Collider col in model.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(col);

                // Auto-orient if model forward faces -Z or +X; inspect bounds
                Bounds b = CalculateBounds(model);
                Vector3 centerOffset = slotGo.transform.InverseTransformPoint(b.center);
                if (b.size.x > b.size.z * 1.4f)
                {
                    model.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                }
                Debug.Log($"[Phase1Setup] Weapon {slotName} bounds size={b.size}, centerOffset={centerOffset}, rot={model.transform.localEulerAngles}");
            }
            else
            {
                Debug.LogWarning($"[Phase1Setup] Weapon prefab not found: {prefabPath}");
            }

            GameObject muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(slotGo.transform, false);
            muzzle.transform.localPosition = muzzleLocalPos;

            item.Configure(data.weaponId, data.displayName, data.category, slot, equipPos, equipEuler, data, muzzle.transform);
            return item;
        }

        private static void BuildHudAndTouchCanvas(GameObject playerGo)
        {
            // EventSystem with InputSystemUIInputModule ONLY
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            InputSystemUIInputModule uiModule = esGo.AddComponent<InputSystemUIInputModule>();
            var actionsAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            if (actionsAsset)
                uiModule.actionsAsset = actionsAsset;

            // Main Canvas
            GameObject canvasGo = new GameObject("HUDCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Safe Area Root
            GameObject safeRoot = CreateUiRect("SafeAreaRoot", canvasGo.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            // Touch Controls Root (under SafeArea)
            GameObject touchRoot = CreateUiRect("TouchControlsRoot", safeRoot.transform);
            StretchFull(touchRoot.GetComponent<RectTransform>());
            TouchInputSource touchInput = touchRoot.AddComponent<TouchInputSource>();

            // Right half Touch Look Area (behind right buttons, raycastTarget = true)
            GameObject lookGo = CreateUiRect("TouchLookArea", touchRoot.transform);
            RectTransform lookRt = lookGo.GetComponent<RectTransform>();
            lookRt.anchorMin = new Vector2(0.45f, 0f);
            lookRt.anchorMax = new Vector2(1f, 1f);
            lookRt.offsetMin = Vector2.zero;
            lookRt.offsetMax = Vector2.zero;
            Image lookImg = lookGo.AddComponent<Image>();
            lookImg.color = new Color(0f, 0f, 0f, 0f);
            lookImg.raycastTarget = true;
            TouchLookArea lookArea = lookGo.AddComponent<TouchLookArea>();

            // Left-bottom Virtual Joystick
            GameObject joyBg = CreateUiRect("VirtualJoystick", touchRoot.transform);
            RectTransform joyRt = joyBg.GetComponent<RectTransform>();
            joyRt.anchorMin = new Vector2(0f, 0f);
            joyRt.anchorMax = new Vector2(0f, 0f);
            joyRt.pivot = new Vector2(0.5f, 0.5f);
            joyRt.anchoredPosition = new Vector2(210f, 210f);
            joyRt.sizeDelta = new Vector2(240f, 240f);
            Image joyBgImg = joyBg.AddComponent<Image>();
            joyBgImg.color = new Color(1f, 1f, 1f, 0.16f);
            joyBgImg.raycastTarget = true;

            GameObject joyHandle = CreateUiRect("Handle", joyBg.transform);
            RectTransform handleRt = joyHandle.GetComponent<RectTransform>();
            handleRt.anchorMin = new Vector2(0.5f, 0.5f);
            handleRt.anchorMax = new Vector2(0.5f, 0.5f);
            handleRt.pivot = new Vector2(0.5f, 0.5f);
            handleRt.sizeDelta = new Vector2(96f, 96f);
            Image handleImg = joyHandle.AddComponent<Image>();
            handleImg.color = new Color(1f, 1f, 1f, 0.55f);
            handleImg.raycastTarget = false;

            VirtualJoystick joystick = joyBg.AddComponent<VirtualJoystick>();
            WireField(joystick, "background", joyRt);
            WireField(joystick, "handle", handleRt);

            // Right-side Touch Buttons
            TouchButton fireBtn = CreateTouchButton("FireButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-190f, 210f), new Vector2(180f, 180f), "FIRE", new Color(0.9f, 0.25f, 0.2f, 0.45f), forwardDrag: true);
            TouchButton aimBtn = CreateTouchButton("AimButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-390f, 230f), new Vector2(130f, 130f), "ADS", new Color(0.2f, 0.55f, 0.9f, 0.4f), forwardDrag: false);
            TouchButton reloadBtn = CreateTouchButton("ReloadButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-370f, 385f), new Vector2(120f, 100f), "RELOAD", new Color(0.25f, 0.25f, 0.25f, 0.45f), forwardDrag: false);
            TouchButton crouchBtn = CreateTouchButton("CrouchButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-190f, 420f), new Vector2(125f, 100f), "CROUCH", new Color(0.25f, 0.25f, 0.25f, 0.45f), forwardDrag: false);
            TouchButton switchBtn = CreateTouchButton("SwitchWeaponButton", touchRoot.transform, new Vector2(1f, 1f), new Vector2(-150f, -150f), new Vector2(160f, 80f), "SWITCH", new Color(0.2f, 0.2f, 0.22f, 0.55f), forwardDrag: false);
            TouchButton camBtn = CreateTouchButton("CameraToggleButton", touchRoot.transform, new Vector2(0f, 1f), new Vector2(150f, -140f), new Vector2(160f, 75f), "FPS/TPS", new Color(0.2f, 0.2f, 0.22f, 0.55f), forwardDrag: false);

            WireField(touchInput, "touchControlsRoot", touchRoot);
            WireField(touchInput, "moveJoystick", joystick);
            WireField(touchInput, "touchLookArea", lookArea);
            WireField(touchInput, "fireButton", fireBtn);
            WireField(touchInput, "aimButton", aimBtn);
            WireField(touchInput, "reloadButton", reloadBtn);
            WireField(touchInput, "crouchButton", crouchBtn);
            WireField(touchInput, "switchWeaponButton", switchBtn);
            WireField(touchInput, "cameraToggleButton", camBtn);

            CombinedPlayerInputSource combined = playerGo.GetComponent<CombinedPlayerInputSource>();
            WireField(combined, "touchInput", touchInput);

            // Always-on Gameplay HUD (non-blocking raycastTarget = false)
            GameObject hudRoot = CreateUiRect("GameplayHUD", safeRoot.transform);
            StretchFull(hudRoot.GetComponent<RectTransform>());
            PlayerHudController hudCtrl = hudRoot.AddComponent<PlayerHudController>();

            // Crosshair
            GameObject crosshair = CreateUiRect("CrosshairRoot", hudRoot.transform);
            RectTransform chRt = crosshair.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0.5f, 0.5f);
            chRt.anchorMax = new Vector2(0.5f, 0.5f);
            chRt.pivot = new Vector2(0.5f, 0.5f);
            chRt.sizeDelta = new Vector2(26f, 26f);

            CreateCrosshairTick("Top", chRt, new Vector2(0.5f, 1f), new Vector2(2f, 8f), Color.white);
            CreateCrosshairTick("Bottom", chRt, new Vector2(0.5f, 0f), new Vector2(2f, 8f), Color.white);
            CreateCrosshairTick("Left", chRt, new Vector2(0f, 0.5f), new Vector2(8f, 2f), Color.white);
            CreateCrosshairTick("Right", chRt, new Vector2(1f, 0.5f), new Vector2(8f, 2f), Color.white);

            GameObject hitGo = CreateUiRect("Hitmarker", crosshair.transform);
            RectTransform hitRt = hitGo.GetComponent<RectTransform>();
            hitRt.anchorMin = new Vector2(0.5f, 0.5f);
            hitRt.anchorMax = new Vector2(0.5f, 0.5f);
            hitRt.sizeDelta = new Vector2(14f, 14f);
            hitRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image hitImg = hitGo.AddComponent<Image>();
            hitImg.color = new Color(1f, 0.25f, 0.2f, 0.95f);
            hitImg.raycastTarget = false;

            // Top-left Camera Mode badge
            TMP_Text camText = CreateHudText("CameraModeText", hudRoot.transform, new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(360f, 44f), "CAM: FPS", 26f, TextAlignmentOptions.TopLeft, new Color(0.95f, 0.9f, 0.3f, 1f));

            // Bottom-right Weapon & Ammo
            TMP_Text weaponText = CreateHudText("WeaponNameText", hudRoot.transform, new Vector2(1f, 0f), new Vector2(-24f, 76f), new Vector2(340f, 42f), "AK-74", 26f, TextAlignmentOptions.BottomRight, Color.white);
            TMP_Text ammoText = CreateHudText("AmmoText", hudRoot.transform, new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(340f, 52f), "30 / 30", 38f, TextAlignmentOptions.BottomRight, new Color(1f, 0.88f, 0.25f, 1f));

            WireField(hudCtrl, "weaponController", playerGo.GetComponent<WeaponController>());
            WireField(hudCtrl, "weaponSwitcher", playerGo.GetComponent<WeaponSwitcher>());
            WireField(hudCtrl, "cameraController", playerGo.GetComponent<CameraModeController>());
            WireField(hudCtrl, "playerMotor", playerGo.GetComponent<PlayerMotor>());
            WireField(hudCtrl, "crosshairRoot", chRt);
            WireField(hudCtrl, "hitmarkerGraphic", hitImg);
            WireField(hudCtrl, "weaponNameText", weaponText);
            WireField(hudCtrl, "ammoText", ammoText);
            WireField(hudCtrl, "cameraModeText", camText);
        }

        private static TouchButton CreateTouchButton(
            string name,
            Transform parent,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            string label,
            Color bgColor,
            bool forwardDrag)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = true;

            TouchButton btn = go.AddComponent<TouchButton>();
            WireField(btn, "targetGraphic", img);
            WireField(btn, "normalColor", bgColor);
            WireField(btn, "pressedColor", new Color(Mathf.Min(1f, bgColor.r + 0.25f), Mathf.Min(1f, bgColor.g + 0.25f), Mathf.Min(1f, bgColor.b + 0.25f), 0.85f));
            WireField(btn, "forwardDragToLook", forwardDrag);

            GameObject txtGo = CreateUiRect("Label", go.transform);
            StretchFull(txtGo.GetComponent<RectTransform>());
            TextMeshProUGUI txt = txtGo.AddComponent<TextMeshProUGUI>();
            txt.text = label;
            txt.fontSize = 24f;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = Color.white;
            txt.raycastTarget = false;

            return btn;
        }

        private static TMP_Text CreateHudText(
            string name,
            Transform parent,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            string text,
            float fontSize,
            TextAlignmentOptions alignment,
            Color color)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void CreateCrosshairTick(string name, RectTransform parent, Vector2 anchor, Vector2 size, Color color)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static GameObject CreateUiRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static WeaponData CreateOrUpdateWeaponData(
            string assetPath,
            string id,
            string displayName,
            WeaponCategory cat,
            FireMode fireMode,
            float fireRate,
            float damage,
            float range,
            int magSize,
            float reloadDuration,
            Vector2 recoilKick,
            float vmBack,
            float vmUp,
            Vector3 adsOffset,
            float adsFov)
        {
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(assetPath);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<WeaponData>();
                AssetDatabase.CreateAsset(data, assetPath);
            }

            data.weaponId = id;
            data.displayName = displayName;
            data.category = cat;
            data.fireMode = fireMode;
            data.fireRate = fireRate;
            data.damage = damage;
            data.range = range;
            data.magazineSize = magSize;
            data.reloadDuration = reloadDuration;
            data.recoilKick = recoilKick;
            data.viewmodelRecoilBack = vmBack;
            data.viewmodelRecoilUp = vmUp;
            data.adsPositionOffset = adsOffset;
            data.adsFov = adsFov;
            EditorUtility.SetDirty(data);
            return data;
        }

        private static Material CreateOrUpdateUrpMat(string path, Color color, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (!mat)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreateTarget(string name, Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, float hp)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;

            HealthComponent health = go.AddComponent<HealthComponent>();
            WireField(health, "maxHealth", hp);
            TargetFeedback fb = go.AddComponent<TargetFeedback>();
            WireField(fb, "targetRenderer", go.GetComponent<Renderer>());
        }

        private static void InstantiatePropIfPresent(string assetPath, Transform parent, Vector3 pos, Quaternion rot)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (!prefab)
                return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.SetPositionAndRotation(pos, rot);
        }

        private static Bounds CalculateBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(root.transform.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static void LogWeaponBounds(GameObject playerGo)
        {
            WeaponSwitcher sw = playerGo.GetComponent<WeaponSwitcher>();
            if (!sw) return;
            foreach (WeaponItem w in sw.Weapons)
            {
                if (!w) continue;
                Bounds b = CalculateBounds(w.gameObject);
                Debug.Log($"[Phase1Setup] WeaponSlot {w.WeaponId}: worldBoundsCenter={b.center}, size={b.size}");
            }
        }

        private static void WireField(UnityEngine.Object target, string fieldName, object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogWarning($"[Phase1Setup] Property '{fieldName}' not found on {target.GetType().Name}");
                return;
            }

            switch (value)
            {
                case UnityEngine.Object objVal:
                    prop.objectReferenceValue = objVal;
                    break;
                case float fVal:
                    prop.floatValue = fVal;
                    break;
                case int iVal:
                    prop.intValue = iVal;
                    break;
                case bool bVal:
                    prop.boolValue = bVal;
                    break;
                case Color cVal:
                    prop.colorValue = cVal;
                    break;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureDirectories()
        {
            string[] dirs =
            {
                "Assets/_Game",
                "Assets/_Game/Scenes",
                "Assets/_Game/Prefabs",
                "Assets/_Game/Data",
                "Assets/_Game/Materials",
                "Assets/_Game/Editor"
            };

            foreach (string d in dirs)
            {
                if (!AssetDatabase.IsValidFolder(d))
                {
                    string parent = Path.GetDirectoryName(d)?.Replace("\\", "/");
                    string leaf = Path.GetFileName(d);
                    AssetDatabase.CreateFolder(parent, leaf);
                }
            }
        }

        private static void EnsureTmpResources()
        {
            if (!AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            {
                TMP_PackageResourceImporter.ImportResources(importEssentials: true, importExamples: false, interactive: false);
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                Debug.Log("[Phase1Setup] Imported TMP Essentials silently.");
            }
        }
    }
}
