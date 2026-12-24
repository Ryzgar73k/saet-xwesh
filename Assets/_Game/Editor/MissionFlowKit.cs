#if UNITY_EDITOR
using System.Collections.Generic;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Shared Editor helper to wire Level 1-quality MissionSequenceController,
    /// MissionPresentationController, radio filters, subtitle/route HUD anchors and
    /// placeholder TTS voice clips cleanly into Levels 02-08.
    /// </summary>
    public static class MissionFlowKit
    {
        private const string VoiceRoot = "Assets/_Game/Audio/Voice/";

        public static AudioClip LoadVoice(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            string path = fileName.StartsWith("Assets/") ? fileName : VoiceRoot + fileName;
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        public static Transform CreateFocusPoint(Transform parent, string name, Vector3 worldPosition)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            return go.transform;
        }

        public static (MissionSequenceController seq, MissionPresentationController pres, AudioSource radio)
            SetupSequenceAndHud(Scene scene, string rootName, out Transform flowRoot)
        {
            GameObject missionObject = GameObject.Find("MissionManager");
            GameObject canvas = GameObject.Find("GameHudCanvas");
            if (!missionObject)
                throw new System.InvalidOperationException($"Scene {scene.name} is missing MissionManager.");

            GameObject prior = GameObject.Find(rootName);
            if (prior) Object.DestroyImmediate(prior);
            GameObject root = new GameObject(rootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            flowRoot = root.transform;

            MissionSequenceController seq = missionObject.GetComponent<MissionSequenceController>();
            if (!seq) seq = missionObject.AddComponent<MissionSequenceController>();
            MissionPresentationController pres = missionObject.GetComponent<MissionPresentationController>();
            if (!pres) pres = missionObject.AddComponent<MissionPresentationController>();

            AudioSource radio = missionObject.GetComponent<AudioSource>();
            if (!radio) radio = missionObject.AddComponent<AudioSource>();
            radio.playOnAwake = false;
            radio.spatialBlend = 0f;
            radio.volume = 0.9f;

            AudioVolumeBinder binder = missionObject.GetComponent<AudioVolumeBinder>();
            if (!binder) binder = missionObject.AddComponent<AudioVolumeBinder>();
            binder.Configure(0.9f, false);

            AudioHighPassFilter hp = missionObject.GetComponent<AudioHighPassFilter>();
            if (!hp) hp = missionObject.AddComponent<AudioHighPassFilter>();
            hp.cutoffFrequency = 350f;

            AudioLowPassFilter lp = missionObject.GetComponent<AudioLowPassFilter>();
            if (!lp) lp = missionObject.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 3900f;

            TMP_Text subtitle = null;
            TMP_Text routeText = null;
            TMP_Text arrowText = null;

            if (canvas)
            {
                Transform safeArea = canvas.transform.Find("SafeAreaRoot");
                if (safeArea)
                {
                    TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Game/Fonts/SegoeUI SDF.asset")
                        ?? safeArea.GetComponentInChildren<TMP_Text>(true)?.font;

                    Sprite cardSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/UI/Tactical_GlassCard.png");
                    if (!cardSprite)
                    {
                        foreach (Image img in safeArea.GetComponentsInChildren<Image>(true))
                            if (img.sprite && img.sprite.name == "Tactical_GlassCard") { cardSprite = img.sprite; break; }
                    }

                    // RadioSubtitle with dark glass pill backdrop for high contrast over bright desert sand
                    Transform priorSub = safeArea.Find("RadioSubtitle");
                    if (priorSub) Object.DestroyImmediate(priorSub.gameObject);
                    Transform priorSubBg = safeArea.Find("RadioSubtitleBg");
                    if (priorSubBg) Object.DestroyImmediate(priorSubBg.gameObject);

                    GameObject subRoot = new GameObject("RadioSubtitle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
                    subRoot.transform.SetParent(safeArea, false);
                    RectTransform subRt = subRoot.GetComponent<RectTransform>();
                    subRt.anchorMin = new Vector2(0.5f, 0f);
                    subRt.anchorMax = new Vector2(0.5f, 0f);
                    subRt.pivot = new Vector2(0.5f, 0f);
                    subRt.anchoredPosition = new Vector2(0f, 148f);
                    subRt.sizeDelta = new Vector2(920f, 76f);
                    Image subBg = subRoot.GetComponent<Image>();
                    subBg.sprite = cardSprite;
                    subBg.type = cardSprite ? Image.Type.Sliced : Image.Type.Simple;
                    subBg.color = new Color(0.05f, 0.08f, 0.12f, 0.80f);
                    subBg.raycastTarget = false;

                    GameObject subTextGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    subTextGo.transform.SetParent(subRoot.transform, false);
                    RectTransform stRt = subTextGo.GetComponent<RectTransform>();
                    stRt.anchorMin = Vector2.zero;
                    stRt.anchorMax = Vector2.one;
                    stRt.offsetMin = new Vector2(22f, 8f);
                    stRt.offsetMax = new Vector2(-22f, -8f);
                    TextMeshProUGUI subTmp = subTextGo.GetComponent<TextMeshProUGUI>();
                    if (font) subTmp.font = font;
                    subTmp.fontSize = 21f;
                    subTmp.enableAutoSizing = true;
                    subTmp.fontSizeMin = 13f;
                    subTmp.fontSizeMax = 21f;
                    subTmp.fontStyle = FontStyles.Bold;
                    subTmp.alignment = TextAlignmentOptions.Center;
                    subTmp.color = new Color(0.97f, 0.95f, 0.88f, 1f);
                    subTmp.textWrappingMode = TextWrappingModes.Normal;
                    subTmp.overflowMode = TextOverflowModes.Truncate;
                    subTmp.outlineWidth = 0.22f;
                    subTmp.outlineColor = new Color(0f, 0f, 0f, 0.9f);
                    subTmp.raycastTarget = false;
                    subRoot.SetActive(false);
                    subtitle = subTmp;

                    routeText = RecreateHudLabel(safeArea, "MissionRouteText",
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(26f, -218f), new Vector2(720f, 44f),
                        font, 20f, Color.white, false);

                    arrowText = RecreateHudLabel(safeArea, "MissionRouteArrow",
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                        new Vector2(-215f, -240f), new Vector2(56f, 56f),
                        font, 46f, new Color(1f, 0.82f, 0.22f), false);
                    arrowText.text = "↑";

                    // Keep transient radio/route elements BELOW ResultLayer so they never cover ResultPanel/SettingsPanel
                    Transform resultLayer = safeArea.Find("ResultLayer");
                    if (resultLayer)
                    {
                        int rIdx = resultLayer.GetSiblingIndex();
                        subRoot.transform.SetSiblingIndex(rIdx);
                        routeText.transform.SetSiblingIndex(rIdx + 1);
                        arrowText.transform.SetSiblingIndex(rIdx + 2);
                    }

                    // Ensure CanvasGroups are registered in MissionHudController.hudIsolationGroups
                    RegisterIsolationGroups(safeArea, new[] { subRoot, routeText.gameObject, arrowText.gameObject });

                    Transform topStrip = safeArea.Find("TopMissionStrip");
                    if (topStrip)
                    {
                        TMP_Text mTitle = topStrip.Find("MissionTitle")?.GetComponent<TMP_Text>();
                        if (mTitle)
                        {
                            if (font) mTitle.font = font;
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
                            if (font) mProg.font = font;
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
                }
            }

            pres.Configure(null, subtitle, routeText, radio, arrowText);
            EditorUtility.SetDirty(missionObject);
            return (seq, pres, radio);
        }

        public static void RegisterIsolationGroups(Transform safeArea, GameObject[] objects)
        {
            MissionHudController hud = Object.FindAnyObjectByType<MissionHudController>();
            if (!hud || objects == null || objects.Length == 0) return;
            SerializedObject so = new SerializedObject(hud);
            SerializedProperty arr = so.FindProperty("hudIsolationGroups");
            if (arr == null || !arr.isArray) return;

            var existing = new HashSet<Object>();
            for (int i = 0; i < arr.arraySize; i++)
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue != null)
                    existing.Add(arr.GetArrayElementAtIndex(i).objectReferenceValue);

            foreach (GameObject go in objects)
            {
                if (!go) continue;
                CanvasGroup cg = go.GetComponent<CanvasGroup>();
                if (!cg) cg = go.AddComponent<CanvasGroup>();
                if (existing.Contains(cg)) continue;
                int idx = arr.arraySize;
                arr.InsertArrayElementAtIndex(idx);
                arr.GetArrayElementAtIndex(idx).objectReferenceValue = cg;
                existing.Add(cg);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);
        }

        private static TextMeshProUGUI RecreateHudLabel(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta,
            TMP_FontAsset font, float fontSize, Color color, bool wrap)
        {
            Transform prior = parent.Find(name);
            if (prior) Object.DestroyImmediate(prior.gameObject);

            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.outlineWidth = 0.28f;
            tmp.outlineColor = new Color(0f, 0f, 0f, 0.96f);
            tmp.raycastTarget = false;
            go.SetActive(false);
            return tmp;
        }
    }
}
#endif
