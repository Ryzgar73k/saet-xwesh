#if UNITY_EDITOR
using System;
using FpsGame.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    /// <summary>Mission definitions and presentation for the Level 01 spatial rebuild.</summary>
    public static class Level01MissionFlowBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Level01_MineAmbush.unity";
        private const string RootName = "MissionFlow_L01";
        private const string VoiceRoot = "Assets/_Game/Audio/Voice/";
        private const string MarkerMaterialPath = "Assets/_Game/Materials/MissionWaypoint_Mat.mat";

        [MenuItem("MobileTacticalFPS/Mission Flow/Rebuild Level 01")]
        public static void Rebuild()
        {
            Level01FullRebuildBuilder.Rebuild();
        }

        internal static void BuildIntoScene(Scene scene, GameObject infantryRoot,
            GameObject extractionInfantryRoot, GameObject[] alarmReinforcements = null)
        {
            GameObject player = GameObject.Find("Player");
            GameObject missionObject = GameObject.Find("MissionManager");
            GameObject canvas = GameObject.Find("GameHudCanvas");
            GameObject convoyRoot = GameObject.Find("Convoy");
            if (!player || !missionObject || !canvas || !convoyRoot)
                throw new InvalidOperationException("Level 01 is missing Player, MissionManager, Convoy or GameHudCanvas.");

            GameObject prior = GameObject.Find(RootName);
            if (prior) UnityEngine.Object.DestroyImmediate(prior);
            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Transform approach = Point(root.transform, "Approach_DryCreek", Level01FullRebuildBuilder.Approach);
            Transform lookout = Point(root.transform, "Lookout", Level01FullRebuildBuilder.Lookout);
            Transform mineArea = Point(root.transform, "MineArea_Road", new Vector3(20f, 0f, 18f));
            Transform[] mineSites =
            {
                Point(root.transform, "MineSite_1", Level01FullRebuildBuilder.Sites[0]),
                Point(root.transform, "MineSite_2", Level01FullRebuildBuilder.Sites[1]),
                Point(root.transform, "MineSite_3", Level01FullRebuildBuilder.Sites[2])
            };
            Transform cover = Point(root.transform, "DetonationCover", Level01FullRebuildBuilder.Cover);
            Transform coverEntry = Point(root.transform, "DetonationCoverEntry", new Vector3(40f, 0f, 3.5f));
            Transform counterattackCue = Point(root.transform, "Counterattack_EastBunker", new Vector3(62f, 0f, -7f));
            Transform extractionThreat = Point(root.transform, "Extraction_RelayThreat", new Vector3(108f, 0f, -29f));
            Transform extraction = Point(root.transform, "Extraction_EastGate", Level01FullRebuildBuilder.Extraction);
            Transform bendApproachGate = Point(root.transform, "Convoy_BendApproachGate", new Vector3(-42f, 0f, 65f));
            bendApproachGate.rotation = Quaternion.Euler(0f, 180f, 0f);
            Transform trapExitGate = Point(root.transform, "Convoy_TrapExitGate", new Vector3(51f, 0f, 18f));
            trapExitGate.rotation = Quaternion.Euler(0f, 90f, 0f);
            GameObject exposureObject = new GameObject("RoadExposureZone", typeof(BoxCollider));
            exposureObject.transform.SetParent(root.transform, false);
            exposureObject.transform.position = new Vector3(10f, 1.5f, 18f);
            BoxCollider exposureZone = exposureObject.GetComponent<BoxCollider>();
            exposureZone.size = new Vector3(120f, 4f, 12f);
            exposureZone.isTrigger = true;

            // Spawn behind the first rock line. The route around its left side is walkable.
            CharacterController controller = player.GetComponent<CharacterController>();
            if (controller) controller.enabled = false;
            player.transform.position = Level01FullRebuildBuilder.OnGround(Level01FullRebuildBuilder.Spawn, 0.25f);
            player.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
            if (controller) controller.enabled = true;
            EditorUtility.SetDirty(player.transform);

            ConvoyVehicle[] vehicles = convoyRoot.GetComponentsInChildren<ConvoyVehicle>(true);
            if (vehicles.Length != 3)
                throw new InvalidOperationException("Level 01 requires exactly three convoy vehicles.");
            ConvoyVehicle observedVehicle = Array.Find(vehicles, v => v.name == "Convoy_Hummer_01") ?? vehicles[0];
            // Observation focus aims forward-east across the mine lane so the player watches
            // BOTH towers' sweeping beams instead of staring straight up behind the lookout.
            Transform sweepFocus = Point(root.transform, "Observation_SweepFocus", new Vector3(10f, 0f, 16f));
            sweepFocus.position = new Vector3(10f, 1.5f, 16f);

            Material markerMaterial = AssetDatabase.LoadAssetAtPath<Material>(MarkerMaterialPath);
            if (!markerMaterial)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader) shader = Shader.Find("Unlit/Color");
                markerMaterial = new Material(shader) { name = "MissionWaypoint_Mat" };
                markerMaterial.color = new Color(1f, 0.72f, 0.13f);
                AssetDatabase.CreateAsset(markerMaterial, MarkerMaterialPath);
            }
            GameObject marker = BuildCyanObjectiveMarker(root.transform);
            marker.SetActive(false);

            MinePlantingController mineController = player.GetComponent<MinePlantingController>();
            if (!mineController) throw new InvalidOperationException("Level 01 player is missing MinePlantingController.");
            mineController.SetStartingMines(3);
            mineController.ConfigureExplosion(10f, 150f);
            EditorUtility.SetDirty(mineController);
            for (int i = 0; i < mineSites.Length; i++)
                CreateMineSiteMarker(root.transform, mineSites[i], i + 1, markerMaterial);

            Transform safeArea = canvas.transform.Find("SafeAreaRoot");
            if (!safeArea) throw new InvalidOperationException("Level 01 HUD is missing SafeAreaRoot.");
            // Bottom-center radio subtitle card with dark glass backdrop (never overlaps StealthMeterRoot or ResultLayer).
            Transform previousSubtitle = safeArea.Find("RadioSubtitle");
            if (previousSubtitle) UnityEngine.Object.DestroyImmediate(previousSubtitle.gameObject);
            Transform previousSubBg = safeArea.Find("RadioSubtitleBg");
            if (previousSubBg) UnityEngine.Object.DestroyImmediate(previousSubBg.gameObject);

            TMP_FontAsset hudFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Game/Fonts/SegoeUI SDF.asset")
                ?? safeArea.GetComponentInChildren<TMP_Text>(true)?.font;
            Sprite cardSprite = null;
            foreach (UnityEngine.UI.Image img in safeArea.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                if (img.sprite && img.sprite.name == "Tactical_GlassCard") { cardSprite = img.sprite; break; }

            GameObject subtitleObject = new GameObject("RadioSubtitle", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(UnityEngine.UI.Image), typeof(CanvasGroup));
            subtitleObject.transform.SetParent(safeArea, false);
            RectTransform rect = subtitleObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 148f);
            rect.sizeDelta = new Vector2(920f, 76f);
            UnityEngine.UI.Image subBg = subtitleObject.GetComponent<UnityEngine.UI.Image>();
            subBg.sprite = cardSprite;
            subBg.type = cardSprite ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            subBg.color = new Color(0.05f, 0.08f, 0.12f, 0.80f);
            subBg.raycastTarget = false;

            GameObject subLabelGo = new GameObject("Label", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            subLabelGo.transform.SetParent(subtitleObject.transform, false);
            RectTransform stRt = subLabelGo.GetComponent<RectTransform>();
            stRt.anchorMin = Vector2.zero;
            stRt.anchorMax = Vector2.one;
            stRt.offsetMin = new Vector2(22f, 8f);
            stRt.offsetMax = new Vector2(-22f, -8f);
            TextMeshProUGUI subtitle = subLabelGo.GetComponent<TextMeshProUGUI>();
            if (hudFont) subtitle.font = hudFont;
            subtitle.fontSize = 21f;
            subtitle.enableAutoSizing = true;
            subtitle.fontSizeMin = 13f;
            subtitle.fontSizeMax = 21f;
            subtitle.fontStyle = FontStyles.Bold;
            subtitle.alignment = TextAlignmentOptions.Center;
            subtitle.color = new Color(0.97f, 0.95f, 0.88f, 1f);
            subtitle.textWrappingMode = TextWrappingModes.Normal;
            subtitle.overflowMode = TextOverflowModes.Truncate;
            subtitle.outlineWidth = 0.22f;
            subtitle.outlineColor = new Color(0f, 0f, 0f, 0.9f);
            subtitle.raycastTarget = false;
            subtitleObject.SetActive(false);

            // Route banner cleanly below StealthMeterRoot (y = -172..-208 -> route at -218..-260).
            Transform previousRoute = safeArea.Find("MissionRouteText");
            if (previousRoute) UnityEngine.Object.DestroyImmediate(previousRoute.gameObject);
            GameObject routeObject = new GameObject("MissionRouteText", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(CanvasGroup));
            routeObject.transform.SetParent(safeArea, false);
            RectTransform routeRect = routeObject.GetComponent<RectTransform>();
            routeRect.anchorMin = new Vector2(0.5f, 1f);
            routeRect.anchorMax = new Vector2(0.5f, 1f);
            routeRect.pivot = new Vector2(0.5f, 1f);
            routeRect.anchoredPosition = new Vector2(26f, -218f);
            routeRect.sizeDelta = new Vector2(720f, 44f);
            TextMeshProUGUI routeText = routeObject.GetComponent<TextMeshProUGUI>();
            if (hudFont) routeText.font = hudFont;
            routeText.fontSize = 20f;
            routeText.fontStyle = FontStyles.Bold;
            routeText.alignment = TextAlignmentOptions.Center;
            routeText.color = Color.white;
            routeText.overflowMode = TextOverflowModes.Truncate;
            routeText.outlineWidth = 0.28f;
            routeText.outlineColor = new Color(0f, 0f, 0f, 0.96f);
            routeText.raycastTarget = false;
            routeObject.SetActive(false);

            Transform previousArrow = safeArea.Find("MissionRouteArrow");
            if (previousArrow) UnityEngine.Object.DestroyImmediate(previousArrow.gameObject);
            GameObject arrowObject = new GameObject("MissionRouteArrow", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(CanvasGroup));
            arrowObject.transform.SetParent(safeArea, false);
            RectTransform arrowRect = arrowObject.GetComponent<RectTransform>();
            arrowRect.anchorMin = new Vector2(0.5f, 1f);
            arrowRect.anchorMax = new Vector2(0.5f, 1f);
            arrowRect.pivot = new Vector2(0.5f, 0.5f);
            arrowRect.anchoredPosition = new Vector2(-215f, -240f);
            arrowRect.sizeDelta = new Vector2(56f, 56f);
            TextMeshProUGUI arrowText = arrowObject.GetComponent<TextMeshProUGUI>();
            if (hudFont) arrowText.font = hudFont;
            arrowText.fontSize = 46f;
            arrowText.alignment = TextAlignmentOptions.Center;
            arrowText.color = new Color(1f, 0.82f, 0.22f);
            arrowText.fontStyle = FontStyles.Bold;
            arrowText.text = "↑";
            arrowText.overflowMode = TextOverflowModes.Truncate;
            arrowText.outlineWidth = 0.2f;
            arrowText.outlineColor = new Color(0f, 0f, 0f, 0.9f);
            arrowText.raycastTarget = false;
            arrowObject.SetActive(false);

            Transform resultLayer = safeArea.Find("ResultLayer");
            if (resultLayer)
            {
                int rIdx = resultLayer.GetSiblingIndex();
                subtitleObject.transform.SetSiblingIndex(rIdx);
                routeObject.transform.SetSiblingIndex(rIdx + 1);
                arrowObject.transform.SetSiblingIndex(rIdx + 2);
            }
            MissionFlowKit.RegisterIsolationGroups(safeArea, new[] { subtitleObject, routeObject, arrowObject });

            AudioSource radio = missionObject.GetComponent<AudioSource>();
            if (!radio) radio = missionObject.AddComponent<AudioSource>();
            radio.playOnAwake = false;
            radio.spatialBlend = 0f;
            radio.volume = 0.9f;
            var radioBinder = missionObject.GetComponent<MobileTacticalFPS.Audio.AudioVolumeBinder>();
            if (!radioBinder) radioBinder = missionObject.AddComponent<MobileTacticalFPS.Audio.AudioVolumeBinder>();
            radioBinder.Configure(0.9f, false);

            // Prevent MissionTitle / ObjectiveProgress overlap on TopMissionStrip.
            Transform topStrip = safeArea.Find("TopMissionStrip");
            if (topStrip)
            {
                TMP_Text mTitle = topStrip.Find("MissionTitle")?.GetComponent<TMP_Text>();
                if (mTitle)
                {
                    if (hudFont) mTitle.font = hudFont;
                    mTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
                    mTitle.rectTransform.anchorMax = new Vector2(0.44f, 1f);
                    mTitle.rectTransform.offsetMin = new Vector2(36f, -46f);
                    mTitle.rectTransform.offsetMax = new Vector2(-8f, -8f);
                    mTitle.enableAutoSizing = true;
                    mTitle.fontSizeMin = 12f;
                    mTitle.fontSizeMax = 22f;
                    mTitle.overflowMode = TextOverflowModes.Truncate;
                }
                TMP_Text mProg = topStrip.Find("ObjectiveProgress")?.GetComponent<TMP_Text>();
                if (mProg)
                {
                    if (hudFont) mProg.font = hudFont;
                    mProg.rectTransform.anchorMin = new Vector2(0.46f, 1f);
                    mProg.rectTransform.anchorMax = new Vector2(1f, 1f);
                    mProg.rectTransform.offsetMin = new Vector2(8f, -46f);
                    mProg.rectTransform.offsetMax = new Vector2(-34f, -8f);
                    mProg.enableAutoSizing = true;
                    mProg.fontSizeMin = 12f;
                    mProg.fontSizeMax = 20f;
                    mProg.overflowMode = TextOverflowModes.Truncate;
                }
            }
            AudioHighPassFilter highPass = missionObject.GetComponent<AudioHighPassFilter>();
            if (!highPass) highPass = missionObject.AddComponent<AudioHighPassFilter>();
            highPass.cutoffFrequency = 350f;
            AudioLowPassFilter lowPass = missionObject.GetComponent<AudioLowPassFilter>();
            if (!lowPass) lowPass = missionObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 3900f;

            MonoBehaviour[] targetBehaviours = Array.ConvertAll(vehicles, v => (MonoBehaviour)v);
            if (!infantryRoot) throw new InvalidOperationException("Level 01 infantry root is missing.");
            MobileTacticalFPS.Gameplay.EnemySoldierAI[] infantry = infantryRoot.GetComponentsInChildren<MobileTacticalFPS.Gameplay.EnemySoldierAI>(true);
            if (infantry.Length != 2) throw new InvalidOperationException("Level 01 requires two counterattack soldiers.");
            MonoBehaviour[] infantryTargets = Array.ConvertAll(infantry, v => (MonoBehaviour)v);
            if (!extractionInfantryRoot)
                throw new InvalidOperationException("Level 01 extraction infantry root is missing.");
            MobileTacticalFPS.Gameplay.EnemySoldierAI[] extractionInfantry =
                extractionInfantryRoot.GetComponentsInChildren<MobileTacticalFPS.Gameplay.EnemySoldierAI>(true);
            if (extractionInfantry.Length != 2)
                throw new InvalidOperationException("Level 01 requires two extraction guards.");
            MonoBehaviour[] extractionTargets = Array.ConvertAll(extractionInfantry, v => (MonoBehaviour)v);
            AudioClip observeVoice = Voice("level01_observe.wav");
            const float observationFocusSeconds = 0f;
            MissionPhase[] phases =
            {
                new MissionPhase {
                    kind = MissionPhaseKind.ReachPoint, objective = "KURU DERE YATAĞINDAN GÖZLEM NOKTASINA İLERLE",
                    location = approach, radius = 3f, radioClip = Voice("level01_approach.wav"),
                    lockUntilRadioEnds = false,
                    radioSubtitle = "Komuta: Konvoy yaklaşmadan sol patikadan gözlem noktasına ilerle."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.ReachPoint, objective = "GÖZLEM SİPERİNE ULAŞ",
                    location = lookout, radius = 3f,
                    radioClip = null,
                    radioSubtitle = string.Empty
                },
                new MissionPhase {
                    kind = MissionPhaseKind.Observe, objective = "KULELERİN TARAMA DÜZENİNİ GÖZLE",
                    location = lookout, observationTarget = sweepFocus,
                    radius = 3f, cameraFocusSeconds = observationFocusSeconds,
                    holdSeconds = 0.65f,
                    radioClip = observeVoice,
                    radioSubtitle = "Komuta: Kule ışıklarını izle. Boşlukta üç mayını kur."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.PlantMines, objective = "ÜÇ AYRI NOKTAYA MAYIN YERLEŞTİR",
                    location = mineArea, requiredMines = 3, mineSites = mineSites,
                    mineSiteRadius = 4f,
                    snapMinesToSites = true, plantSitesInOrder = false, detonateAllMines = true,
                    mineAreaHalfExtents = new Vector3(25f, 3f, 4.2f),
                    radioClip = Voice("level01_mines.wav"),
                    radioSubtitle = "Komuta: Yol üzerindeki üç işaretli noktaya birer mayın yerleştir. Araçlar aralıklı ilerleyecek."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.ReachPoint, objective = "PATLATMA MEVZİSİNE GEÇ",
                    location = cover, routeVia = coverEntry, routeViaRadius = 3f,
                    radius = 6.5f, radioClip = Voice("level01_cover.wav"),
                    radioSubtitle = "Komuta: Mayınlar hazır. Konvoy gelmeden sipere dön."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.DefeatTargets, objective = "ÜÇ KONVOY ARACINI DURDUR",
                    targets = targetBehaviours, releaseConvoyOnEnter = true,
                    detonateAllMines = true,
                    radioClip = Voice("level01_attack_all.wav"),
                    radioSubtitle = "Komuta: Üç araç mayın hattında. Tek komutla üç mayını patlat. Erken ya da geç davranırsan araç kaçabilir."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.DefeatTargets, objective = "KARŞI SALDIRIYI PÜSKÜRT",
                    location = counterattackCue, targets = infantryTargets,
                    activateOnEnter = new[] { infantryRoot },
                    radioClip = Voice("level01_counterattack.wav"),
                    radioSubtitle = "Komuta: Doğu sığınağından iki asker çıkıyor. Karşı saldırıyı durdur."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.DefeatTargets, objective = "TAHLİYE HATTINDAKİ NÖBETÇİLERİ DURDUR",
                    location = extractionThreat, targets = extractionTargets,
                    activateOnEnter = new[] { extractionInfantryRoot },
                    radioClip = Voice("level01_extraction_guard.wav"),
                    radioSubtitle = "Komuta: Tahliye hattında iki nöbetçi var. Onları etkisiz hale getir, sonra kapıya ilerle."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.Extract, objective = "ÇIKIŞ NOKTASINA ULAŞ",
                    location = extraction, radius = 3.5f, radioClip = Voice("level01_extract_clear.wav"),
                    radioSubtitle = "Komuta: Hedefler durduruldu. Tahliye kapısına ilerle."
                }
            };

            MissionSequenceController sequence = missionObject.GetComponent<MissionSequenceController>();
            if (!sequence) sequence = missionObject.AddComponent<MissionSequenceController>();
            sequence.Configure(phases);
            MissionPresentationController presentation =
                missionObject.GetComponent<MissionPresentationController>();
            if (!presentation) presentation = missionObject.AddComponent<MissionPresentationController>();
            presentation.Configure(marker.transform, subtitle, routeText, radio, arrowText);
            ConvoyEncounterController encounter = missionObject.GetComponent<ConvoyEncounterController>();
            if (!encounter) encounter = missionObject.AddComponent<ConvoyEncounterController>();
            encounter.Configure(vehicles);
            encounter.ConfigureEarlyExposureZone(exposureZone);
            encounter.ConfigureRoadGates(bendApproachGate, trapExitGate);
            encounter.ConfigureGuard(22f, 0.85f, 1.5f);
            encounter.ConfigureSight(26f, 32f);
            encounter.ConfigureAlarm(2.40f, 1.4f, 1.4f,
                Voice("level01_alarm_spotted.wav"), Voice("level01_alarm_early.wav"));
            AlarmReinforcementController reinforcementsCtrl = missionObject.GetComponent<AlarmReinforcementController>();
            if (!reinforcementsCtrl) reinforcementsCtrl = missionObject.AddComponent<AlarmReinforcementController>();
            reinforcementsCtrl.Configure(alarmReinforcements, 2.2f);
            encounter.ConfigureReinforcements(reinforcementsCtrl);
            EditorUtility.SetDirty(reinforcementsCtrl);
            EditorUtility.SetDirty(sequence);
            EditorUtility.SetDirty(presentation);
            EditorUtility.SetDirty(encounter);
            EditorUtility.SetDirty(radio);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Transform Point(Transform parent, string name, Vector3 position)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.position = Level01FullRebuildBuilder.OnGround(position, 0.1f);
            return obj.transform;
        }

        private static void CreateMineSiteMarker(Transform parent, Transform site, int number, Material material)
        {
            const string meshPath = "Assets/_Game/Generated/L01_MineSiteRing.asset";
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Generated"))
                AssetDatabase.CreateFolder("Assets/_Game", "Generated");
            Mesh ringMesh = BuildMineSiteRingMesh();
            Mesh existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existingMesh)
            {
                EditorUtility.CopySerialized(ringMesh, existingMesh);
                EditorUtility.SetDirty(existingMesh);
                UnityEngine.Object.DestroyImmediate(ringMesh);
                ringMesh = existingMesh;
            }
            else
            {
                AssetDatabase.CreateAsset(ringMesh, meshPath);
            }

            const string matPath = "Assets/_Game/Materials/Level01/L01_MineSiteRing.mat";
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Materials/Level01"))
                AssetDatabase.CreateFolder("Assets/_Game/Materials", "Level01");
            Material ringMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (!ringMat)
            {
                ringMat = new Material(unlitShader) { name = "L01_MineSiteRing" };
                AssetDatabase.CreateAsset(ringMat, matPath);
            }
            else if (ringMat.shader != unlitShader)
            {
                ringMat.shader = unlitShader;
            }
            if (ringMat.HasProperty("_Surface"))
            {
                ringMat.SetFloat("_Surface", 1f);
                ringMat.SetFloat("_Blend", 0f);
                ringMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                ringMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                ringMat.SetFloat("_ZWrite", 0f);
                ringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                ringMat.SetOverrideTag("RenderType", "Transparent");
                ringMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", new Color(1f, 0.78f, 0.16f, 0.85f));
            if (ringMat.HasProperty("_Color")) ringMat.SetColor("_Color", new Color(1f, 0.78f, 0.16f, 0.85f));
            if (ringMat.HasProperty("_Cull")) ringMat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(ringMat);

            GameObject ring = new GameObject("MineSite_GroundMarker_" + number, typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(parent, false);
            ring.transform.position = new Vector3(
                site.position.x,
                Level01FullRebuildBuilder.GroundHeight(site.position.x, site.position.z) + 0.065f,
                site.position.z);
            ring.GetComponent<MeshFilter>().sharedMesh = ringMesh;
            MeshRenderer mr = ring.GetComponent<MeshRenderer>();
            mr.sharedMaterial = ringMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            MineSiteGroundMarker state = ring.AddComponent<MineSiteGroundMarker>();

            GameObject label = new GameObject("SiteNumber", typeof(TextMeshPro));
            label.transform.SetParent(parent, false);
            label.transform.position = new Vector3(
                site.position.x,
                Level01FullRebuildBuilder.GroundHeight(site.position.x, site.position.z) + 0.09f,
                site.position.z);
            label.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            label.transform.localScale = Vector3.one * 0.8f;
            TextMeshPro text = label.GetComponent<TextMeshPro>();
            text.font = TMPro.TMP_Settings.defaultFontAsset;
            text.fontSize = 8.5f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(2f, 2f);
            text.color = new Color(1f, 0.96f, 0.84f, 1f);
            text.text = number.ToString();
            state.Configure(site, number, label);
        }

        private static Mesh BuildMineSiteRingMesh()
        {
            const int segments = 36;
            var verts = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();

            void AddAnnulus(float innerR, float outerR)
            {
                int baseIdx = verts.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    float a = t * Mathf.PI * 2f;
                    float c = Mathf.Cos(a);
                    float s = Mathf.Sin(a);
                    verts.Add(new Vector3(c * innerR, 0f, s * innerR));
                    verts.Add(new Vector3(c * outerR, 0f, s * outerR));
                    uvs.Add(new Vector2(t, 0f));
                    uvs.Add(new Vector2(t, 1f));
                    if (i < segments)
                    {
                        int v0 = baseIdx + i * 2;
                        tris.Add(v0); tris.Add(v0 + 2); tris.Add(v0 + 1);
                        tris.Add(v0 + 1); tris.Add(v0 + 2); tris.Add(v0 + 3);
                    }
                }
            }

            void AddTick(float angleRad, float rStart, float rEnd, float halfWidth)
            {
                Vector3 dir = new Vector3(Mathf.Cos(angleRad), 0f, Mathf.Sin(angleRad));
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x) * halfWidth;
                int baseIdx = verts.Count;
                verts.Add(dir * rStart - perp);
                verts.Add(dir * rStart + perp);
                verts.Add(dir * rEnd - perp);
                verts.Add(dir * rEnd + perp);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 1f));
                tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                tris.Add(baseIdx + 1); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
            }

            AddAnnulus(1.05f, 1.25f);
            AddAnnulus(0.62f, 0.70f);
            for (int k = 0; k < 4; k++)
                AddTick(k * Mathf.PI * 0.5f, 0.72f, 1.04f, 0.055f);

            Mesh mesh = new Mesh { name = "L01_MineSiteRing" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static GameObject BuildCyanObjectiveMarker(Transform parent)
        {
            const string diamondMeshPath = "Assets/_Game/Generated/L01_ObjectiveDiamond.asset";
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Generated"))
                AssetDatabase.CreateFolder("Assets/_Game", "Generated");
            Mesh diamondMesh = BuildDiamondMesh(0.42f, 0.95f);
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(diamondMeshPath);
            if (existing)
            {
                EditorUtility.CopySerialized(diamondMesh, existing);
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(diamondMesh);
                diamondMesh = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(diamondMesh, diamondMeshPath);
            }

            Material diamondMat = CreateTransparentUnlitMat("Assets/_Game/Materials/Level01/L01_ObjectiveBeacon.mat", "L01_ObjectiveBeacon", new Color(0.14f, 0.94f, 1.0f, 0.90f));
            Material beamMat = CreateTransparentUnlitMat("Assets/_Game/Materials/Level01/L01_ObjectiveBeam.mat", "L01_ObjectiveBeam", new Color(0.14f, 0.94f, 1.0f, 0.22f));

            GameObject root = new GameObject("ObjectiveMarker");
            root.transform.SetParent(parent, false);

            GameObject diamond = new GameObject("Diamond", typeof(MeshFilter), typeof(MeshRenderer));
            diamond.transform.SetParent(root.transform, false);
            diamond.GetComponent<MeshFilter>().sharedMesh = diamondMesh;
            MeshRenderer dmr = diamond.GetComponent<MeshRenderer>();
            dmr.sharedMaterial = diamondMat;
            dmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dmr.receiveShadows = false;
            diamond.AddComponent<ObjectiveBeaconVisual>();

            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(beam.GetComponent<Collider>());
            beam.name = "BeaconBeam";
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            beam.transform.localScale = new Vector3(0.14f, 3.2f, 0.14f);
            MeshRenderer bmr = beam.GetComponent<MeshRenderer>();
            bmr.sharedMaterial = beamMat;
            bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bmr.receiveShadows = false;

            return root;
        }

        private static Material CreateTransparentUnlitMat(string matPath, string matName, Color col)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Materials/Level01"))
                AssetDatabase.CreateFolder("Assets/_Game/Materials", "Level01");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (!mat)
            {
                mat = new Material(sh) { name = matName };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh BuildDiamondMesh(float radius, float height)
        {
            float hy = height * 0.5f;
            Vector3 top = new Vector3(0f, hy, 0f);
            Vector3 bot = new Vector3(0f, -hy, 0f);
            Vector3[] ring =
            {
                new Vector3(0f, 0f, radius),
                new Vector3(radius, 0f, 0f),
                new Vector3(0f, 0f, -radius),
                new Vector3(-radius, 0f, 0f)
            };
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                int b = verts.Count;
                verts.Add(top); verts.Add(ring[next]); verts.Add(ring[i]);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                int c = verts.Count;
                verts.Add(bot); verts.Add(ring[i]); verts.Add(ring[next]);
                tris.Add(c); tris.Add(c + 1); tris.Add(c + 2);
            }
            Mesh mesh = new Mesh { name = "L01_ObjectiveDiamond" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static AudioClip Voice(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceRoot + fileName);
        }
    }
}
#endif
