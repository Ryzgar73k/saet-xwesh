#if UNITY_EDITOR
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Mission;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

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
                    TMP_FontAsset font = safeArea.GetComponentInChildren<TMP_Text>(true)?.font;

                    subtitle = RecreateHudLabel(safeArea, "RadioSubtitle",
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 155f), new Vector2(880f, 78f),
                        font, 22f, new Color(0.97f, 0.95f, 0.88f, 1f), true);

                    routeText = RecreateHudLabel(safeArea, "MissionRouteText",
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(26f, -218f), new Vector2(720f, 44f),
                        font, 20f, Color.white, false);

                    arrowText = RecreateHudLabel(safeArea, "MissionRouteArrow",
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                        new Vector2(-215f, -240f), new Vector2(56f, 56f),
                        font, 46f, new Color(1f, 0.82f, 0.22f), false);
                    arrowText.text = "↑";

                    Transform topStrip = safeArea.Find("TopMissionStrip");
                    if (topStrip)
                    {
                        TMP_Text mTitle = topStrip.Find("MissionTitle")?.GetComponent<TMP_Text>();
                        if (mTitle)
                        {
                            mTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
                            mTitle.rectTransform.anchorMax = new Vector2(0.44f, 1f);
                            mTitle.rectTransform.offsetMin = new Vector2(36f, -46f);
                            mTitle.rectTransform.offsetMax = new Vector2(-8f, -8f);
                            mTitle.fontSizeMin = 13f;
                            mTitle.overflowMode = TextOverflowModes.Ellipsis;
                        }
                        TMP_Text mProg = topStrip.Find("ObjectiveProgress")?.GetComponent<TMP_Text>();
                        if (mProg)
                        {
                            mProg.rectTransform.anchorMin = new Vector2(0.46f, 1f);
                            mProg.rectTransform.anchorMax = new Vector2(1f, 1f);
                            mProg.rectTransform.offsetMin = new Vector2(8f, -46f);
                            mProg.rectTransform.offsetMax = new Vector2(-34f, -8f);
                            mProg.fontSizeMin = 12f;
                            mProg.overflowMode = TextOverflowModes.Ellipsis;
                        }
                    }
                }
            }

            pres.Configure(null, subtitle, routeText, radio, arrowText);
            EditorUtility.SetDirty(missionObject);
            return (seq, pres, radio);
        }

        private static TextMeshProUGUI RecreateHudLabel(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta,
            TMP_FontAsset font, float fontSize, Color color, bool wrap)
        {
            Transform prior = parent.Find(name);
            if (prior) Object.DestroyImmediate(prior.gameObject);

            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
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
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color(0f, 0f, 0f, 0.9f);
            tmp.raycastTarget = false;
            go.SetActive(false);
            return tmp;
        }
    }
}
#endif
