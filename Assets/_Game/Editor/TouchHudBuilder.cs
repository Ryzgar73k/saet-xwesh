using MobileTacticalFPS.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Shared HUD construction helpers so every phase builder produces the same
    /// floating joystick and fire-button drag-look setup as the patched scenes.
    /// </summary>
    public static class TouchHudBuilder
    {
        public static VirtualJoystick CreateFloatingJoystick(Transform parent)
        {
            GameObject zoneGo = new GameObject("LeftMoveTouchZone", typeof(RectTransform), typeof(Image));
            zoneGo.layer = parent.gameObject.layer;
            zoneGo.transform.SetParent(parent, false);

            RectTransform zone = (RectTransform)zoneGo.transform;
            zone.anchorMin = Vector2.zero;
            // Bottom-left only: left third of the width, bottom half of the height.
            zone.anchorMax = new Vector2(1f / 3f, 0.5f);
            zone.pivot = Vector2.zero;
            zone.offsetMin = Vector2.zero;
            zone.offsetMax = Vector2.zero;

            Image zoneImage = zoneGo.GetComponent<Image>();
            zoneImage.color = new Color(1f, 1f, 1f, 0f);
            zoneImage.raycastTarget = true;

            GameObject baseGo = new GameObject("JoystickBase", typeof(RectTransform), typeof(Image));
            baseGo.layer = parent.gameObject.layer;
            baseGo.transform.SetParent(zoneGo.transform, false);

            RectTransform baseRt = (RectTransform)baseGo.transform;
            baseRt.anchorMin = Vector2.zero;
            baseRt.anchorMax = Vector2.zero;
            baseRt.pivot = new Vector2(0.5f, 0.5f);
            baseRt.anchoredPosition = new Vector2(210f, 210f);
            baseRt.sizeDelta = new Vector2(240f, 240f);
            baseRt.SetSiblingIndex(0);

            Image baseImage = baseGo.GetComponent<Image>();
            baseImage.color = new Color(1f, 1f, 1f, 0.16f);
            baseImage.raycastTarget = false;

            GameObject handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.layer = parent.gameObject.layer;
            handleGo.transform.SetParent(baseGo.transform, false);

            RectTransform handleRt = (RectTransform)handleGo.transform;
            handleRt.anchorMin = new Vector2(0.5f, 0.5f);
            handleRt.anchorMax = new Vector2(0.5f, 0.5f);
            handleRt.pivot = new Vector2(0.5f, 0.5f);
            handleRt.anchoredPosition = Vector2.zero;
            handleRt.sizeDelta = new Vector2(96f, 96f);

            Image handleImage = handleGo.GetComponent<Image>();
            handleImage.color = new Color(1f, 1f, 1f, 0.55f);
            handleImage.raycastTarget = false;

            VirtualJoystick joystick = zoneGo.AddComponent<VirtualJoystick>();
            SerializedObject serialized = new SerializedObject(joystick);
            SetReference(serialized, "background", baseRt);
            SetReference(serialized, "handle", handleRt);
            SetReference(serialized, "touchArea", zone);
            SetReference(serialized, "backgroundImage", baseImage);
            SetReference(serialized, "handleImage", handleImage);
            SetBool(serialized, "floatingBase", true);
            SetFloat(serialized, "edgePadding", 8f);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return joystick;
        }

        public static void WireFireButtonDragLook(TouchButton fireButton, TouchLookArea lookArea)
        {
            SerializedObject serialized = new SerializedObject(fireButton);
            SetBool(serialized, "forwardDragToLook", true);
            SetFloat(serialized, "dragSensitivity", 0.30f);
            SetReference(serialized, "lookArea", lookArea);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(fireButton);
        }

        private static void SetReference(SerializedObject serialized, string field, Object value)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property != null)
                property.objectReferenceValue = value;
        }

        private static void SetBool(SerializedObject serialized, string field, bool value)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property != null)
                property.boolValue = value;
        }

        private static void SetFloat(SerializedObject serialized, string field, float value)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property != null)
                property.floatValue = value;
        }
    }
}
