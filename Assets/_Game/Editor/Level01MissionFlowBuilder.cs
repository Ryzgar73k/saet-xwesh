#if UNITY_EDITOR
using System;
using FpsGame.Gameplay;
using MobileTacticalFPS.Mission;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    /// <summary>Rebuilds only Level 01's logical mission flow and guide objects.</summary>
    public static class Level01MissionFlowBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Level01_MineAmbush.unity";
        private const string RootName = "MissionFlow_L01";
        private const string VoiceRoot = "Assets/_Game/Audio/Voice/";
        private const string MarkerMaterialPath = "Assets/_Game/Materials/MissionWaypoint_Mat.mat";

        [MenuItem("MobileTacticalFPS/Mission Flow/Rebuild Level 01")]
        public static void Rebuild()
        {
            Scene previous = SceneManager.GetActiveScene();
            if (previous.IsValid() && previous.isDirty)
                throw new InvalidOperationException("Save the open scene before rebuilding Level 01.");

            string previousPath = previous.IsValid() ? previous.path : string.Empty;
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            try
            {
                Build(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[MissionFlow] Level 01 approach, preparation, convoy and extraction configured.");
            }
            finally
            {
                if (!string.IsNullOrEmpty(previousPath) && previousPath != ScenePath)
                    EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
            }
        }

        private static void Build(Scene scene)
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

            Transform approach = Point(root.transform, "Approach_LeftOfCliff", 9f, -4f);
            Transform lookout = Point(root.transform, "Lookout", 16f, 6.5f);
            Transform mineArea = Point(root.transform, "MineArea_Road", 14f, 18f);
            Transform[] mineSites =
            {
                Point(root.transform, "MineSite_1", 0f, 18f),
                Point(root.transform, "MineSite_2", 14f, 18f),
                Point(root.transform, "MineSite_3", 28f, 18f)
            };
            Transform cover = Point(root.transform, "ReturnToCover", 16.25f, 7.73f);
            Transform exitLane = Point(root.transform, "ExitLane_SouthOfBarrier", 20f, 4f);
            Transform extraction = Point(root.transform, "Extraction_Southeast", 38f, 4f);

            // Spawn behind the first rock line. The route around its left side is walkable.
            CharacterController controller = player.GetComponent<CharacterController>();
            if (controller) controller.enabled = false;
            player.transform.position = new Vector3(16f, 0.15f, -13f);
            player.transform.rotation = Quaternion.identity;
            if (controller) controller.enabled = true;
            EditorUtility.SetDirty(player.transform);

            ConvoyVehicle[] vehicles = convoyRoot.GetComponentsInChildren<ConvoyVehicle>(true);
            if (vehicles.Length != 3)
                throw new InvalidOperationException("Level 01 requires exactly three convoy vehicles.");
            ConvoyVehicle observedVehicle = vehicles[0];
            foreach (ConvoyVehicle vehicle in vehicles)
                if ((vehicle.transform.position - lookout.position).sqrMagnitude <
                    (observedVehicle.transform.position - lookout.position).sqrMagnitude)
                    observedVehicle = vehicle;

            Material markerMaterial = AssetDatabase.LoadAssetAtPath<Material>(MarkerMaterialPath);
            if (!markerMaterial)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader) shader = Shader.Find("Unlit/Color");
                markerMaterial = new Material(shader) { name = "MissionWaypoint_Mat" };
                markerMaterial.color = new Color(1f, 0.72f, 0.13f);
                AssetDatabase.CreateAsset(markerMaterial, MarkerMaterialPath);
            }
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "ObjectiveMarker";
            marker.transform.SetParent(root.transform, false);
            marker.transform.localScale = Vector3.one * 0.55f;
            UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.GetComponent<MeshRenderer>().sharedMaterial = markerMaterial;
            marker.SetActive(false);

            Transform safeArea = canvas.transform.Find("SafeAreaRoot");
            if (!safeArea) throw new InvalidOperationException("Level 01 HUD is missing SafeAreaRoot.");
            Transform previousSubtitle = safeArea.Find("RadioSubtitle");
            if (previousSubtitle) UnityEngine.Object.DestroyImmediate(previousSubtitle.gameObject);
            GameObject subtitleObject = new GameObject("RadioSubtitle", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            subtitleObject.transform.SetParent(safeArea, false);
            RectTransform rect = subtitleObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -170f);
            rect.sizeDelta = new Vector2(860f, 95f);
            TextMeshProUGUI subtitle = subtitleObject.GetComponent<TextMeshProUGUI>();
            TMP_Text existing = safeArea.GetComponentInChildren<TMP_Text>(true);
            if (existing) subtitle.font = existing.font;
            subtitle.fontSize = 25f;
            subtitle.alignment = TextAlignmentOptions.Center;
            subtitle.color = Color.white;
            subtitle.textWrappingMode = TextWrappingModes.Normal;
            subtitle.raycastTarget = false;
            subtitleObject.SetActive(false);

            Transform previousRoute = safeArea.Find("MissionRouteText");
            if (previousRoute) UnityEngine.Object.DestroyImmediate(previousRoute.gameObject);
            GameObject routeObject = new GameObject("MissionRouteText", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            routeObject.transform.SetParent(safeArea, false);
            RectTransform routeRect = routeObject.GetComponent<RectTransform>();
            routeRect.anchorMin = new Vector2(0.5f, 1f);
            routeRect.anchorMax = new Vector2(0.5f, 1f);
            routeRect.pivot = new Vector2(0.5f, 1f);
            routeRect.anchoredPosition = new Vector2(0f, -270f);
            routeRect.sizeDelta = new Vector2(800f, 50f);
            TextMeshProUGUI routeText = routeObject.GetComponent<TextMeshProUGUI>();
            routeText.font = subtitle.font;
            routeText.fontSize = 21f;
            routeText.alignment = TextAlignmentOptions.Center;
            routeText.color = Color.white;
            routeText.raycastTarget = false;
            routeObject.SetActive(false);

            AudioSource radio = missionObject.GetComponent<AudioSource>();
            if (!radio) radio = missionObject.AddComponent<AudioSource>();
            radio.playOnAwake = false;
            radio.spatialBlend = 0f;
            radio.volume = 0.9f;
            AudioHighPassFilter highPass = missionObject.GetComponent<AudioHighPassFilter>();
            if (!highPass) highPass = missionObject.AddComponent<AudioHighPassFilter>();
            highPass.cutoffFrequency = 350f;
            AudioLowPassFilter lowPass = missionObject.GetComponent<AudioLowPassFilter>();
            if (!lowPass) lowPass = missionObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 3900f;

            MonoBehaviour[] targetBehaviours = Array.ConvertAll(vehicles, v => (MonoBehaviour)v);
            MissionPhase[] phases =
            {
                new MissionPhase {
                    kind = MissionPhaseKind.ReachPoint, objective = "SOL PATİKADAN GÖZLEM NOKTASINA İLERLE",
                    location = approach, radius = 3f, radioClip = Voice("level01_approach.wav"),
                    radioSubtitle = "Komuta: Konvoy yaklaşmadan sol patikadan gözlem noktasına ilerle."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.ReachPoint, objective = "YOLU GÖZLE VE PUSU NOKTASINA ULAŞ",
                    location = lookout, radius = 3f,
                    radioSubtitle = "Komuta: Gözlem noktasına çık; konvoyun yolunu incele."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.Observe, objective = "KONVOYU GÖZLE VE GÜZERGÂHINI ÖĞREN",
                    location = lookout, observationTarget = observedVehicle.transform,
                    radius = 3f, cameraFocusSeconds = 2.2f, holdSeconds = 2.5f,
                    radioClip = Voice("level01_lookout.wav"),
                    radioSubtitle = "Komuta: Konvoyu izle. Bu yol onların güzergâhı; mayınları araçların geçeceği hatta kuracağız."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.PlantMines, objective = "ÜÇ AYRI NOKTAYA MAYIN YERLEŞTİR",
                    location = mineArea, requiredMines = 3, mineSites = mineSites,
                    mineSiteRadius = 4f,
                    mineAreaHalfExtents = new Vector3(24f, 3f, 4.2f),
                    radioClip = Voice("level01_mines.wav"),
                    radioSubtitle = "Komuta: İşaretlenen üç ayrı yol noktasına birer mayın kur. Her patlatma yalnız bir mayını kullanacak."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.ReachPoint, objective = "GÜVENLİ SİPERE GERİ ÇEKİL",
                    location = cover, radius = 2.7f, radioClip = Voice("level01_cover.wav"),
                    radioSubtitle = "Komuta: Mayınlar hazır. Konvoy gelmeden sipere dön."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.DefeatTargets, objective = "ÜÇ KONVOY ARACINI DURDUR",
                    targets = targetBehaviours, releaseConvoyOnEnter = true,
                    radioClip = Voice("level01_attack.wav"),
                    radioSubtitle = "Komuta: Konvoy geliyor. Patlatmak istediğin mayına bak ve tuşa bas; her seferinde yalnız o mayın patlar."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.ReachPoint, objective = "BARİKATLARIN GÜNEYİNDEN ÇIKIŞA İLERLE",
                    location = exitLane, radius = 3.5f, radioClip = Voice("level01_extract.wav"),
                    radioSubtitle = "Komuta: Hedefler durduruldu. Barikatların güneyinden çıkışa ilerle."
                },
                new MissionPhase {
                    kind = MissionPhaseKind.Extract, objective = "ÇIKIŞ NOKTASINA ULAŞ",
                    location = extraction, radius = 3.5f
                }
            };

            MissionSequenceController sequence = missionObject.GetComponent<MissionSequenceController>();
            if (!sequence) sequence = missionObject.AddComponent<MissionSequenceController>();
            sequence.Configure(phases);
            MissionPresentationController presentation =
                missionObject.GetComponent<MissionPresentationController>();
            if (!presentation) presentation = missionObject.AddComponent<MissionPresentationController>();
            presentation.Configure(marker.transform, subtitle, routeText, radio);
            ConvoyEncounterController encounter = missionObject.GetComponent<ConvoyEncounterController>();
            if (!encounter) encounter = missionObject.AddComponent<ConvoyEncounterController>();
            encounter.Configure(vehicles);
            EditorUtility.SetDirty(sequence);
            EditorUtility.SetDirty(presentation);
            EditorUtility.SetDirty(encounter);
            EditorUtility.SetDirty(radio);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Transform Point(Transform parent, string name, float x, float z)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.position = new Vector3(x, 0.1f, z);
            return obj.transform;
        }

        private static AudioClip Voice(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceRoot + fileName);
        }
    }
}
#endif
