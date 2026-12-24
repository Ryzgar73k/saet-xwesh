#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Permanently repairs Assets/_Game/Fonts/SegoeUI SDF.asset by baking a static 1024x1024
    /// SDF atlas containing full printable ASCII, Turkish letters, and tactical HUD symbols,
    /// preserving the original asset GUID and embedded material/texture sub-assets.
    /// </summary>
    public static class HudFontRepairUtility
    {
        public const string FontAssetPath = "Assets/_Game/Fonts/SegoeUI SDF.asset";
        public const string SourceFontPath = "Assets/_Game/Fonts/SegoeUI.ttf";
        public const string FallbackFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset";

        [MenuItem("MobileTacticalFPS/HUD/Repair SegoeUI Static SDF Atlas")]
        public static void RepairSegoeUiFontAtlas()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (!font)
                throw new InvalidOperationException($"Missing font asset at {FontAssetPath}");

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (!sourceFont)
                throw new InvalidOperationException($"Missing source TTF at {SourceFontPath}");

            // Ensure source reference & atlas config via SerializedObject before populating
            SerializedObject so = new SerializedObject(font);
            SerializedProperty srcProp = so.FindProperty("m_SourceFontFile");
            if (srcProp != null) srcProp.objectReferenceValue = sourceFont;
            SerializedProperty popProp = so.FindProperty("m_AtlasPopulationMode");
            if (popProp != null) popProp.intValue = (int)AtlasPopulationMode.Dynamic;
            SerializedProperty wProp = so.FindProperty("m_AtlasWidth");
            if (wProp != null) wProp.intValue = 1024;
            SerializedProperty hProp = so.FindProperty("m_AtlasHeight");
            if (hProp != null) hProp.intValue = 1024;
            SerializedProperty padProp = so.FindProperty("m_AtlasPadding");
            if (padProp != null) padProp.intValue = 9;
            SerializedProperty clearProp = so.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearProp != null) clearProp.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            EnsureAtlasTexture1024(font);
            font.ClearFontAssetData(false);
            EnsureAtlasTexture1024(font);

            // Re-apply Dynamic temporarily so TryAddCharacters rasterizes glyphs from SegoeUI.ttf
            so = new SerializedObject(font);
            so.FindProperty("m_AtlasPopulationMode").intValue = (int)AtlasPopulationMode.Dynamic;
            so.FindProperty("m_AtlasWidth").intValue = 1024;
            so.FindProperty("m_AtlasHeight").intValue = 1024;
            so.FindProperty("m_AtlasPadding").intValue = 9;
            so.FindProperty("m_ClearDynamicDataOnBuild").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            string charset = BuildTargetCharset();
            bool addedAll = font.TryAddCharacters(charset, out string missing, true);

            // Ensure LiberationSans SDF - Fallback is linked for rare symbols (e.g. U+25C6 ◆)
            TMP_FontAsset fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontPath);
            if (fallback)
            {
                if (font.fallbackFontAssetTable == null)
                    font.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (!font.fallbackFontAssetTable.Contains(fallback))
                    font.fallbackFontAssetTable.Add(fallback);
            }

            // Lock to Static so Unity/TMP NEVER wipes dynamic glyphs on build or scene save
            so = new SerializedObject(font);
            so.FindProperty("m_AtlasPopulationMode").intValue = (int)AtlasPopulationMode.Static;
            so.FindProperty("m_ClearDynamicDataOnBuild").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Force material metadata & texture linkage
            if (font.material && font.atlasTextures != null && font.atlasTextures.Length > 0 && font.atlasTextures[0])
            {
                Texture2D atlas = font.atlasTextures[0];
                atlas.Apply(false, false);
                font.material.SetTexture("_MainTex", atlas);
                font.material.SetFloat("_TextureWidth", atlas.width);
                font.material.SetFloat("_TextureHeight", atlas.height);
                font.material.SetFloat("_GradientScale", font.atlasPadding + 1);
                EditorUtility.SetDirty(atlas);
                EditorUtility.SetDirty(font.material);
            }

            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FontAssetPath, ImportAssetOptions.ForceUpdate);

            // Reload lookup tables in memory
            TMP_FontAsset reloaded = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (reloaded)
                reloaded.ReadFontAssetDefinition();

            Debug.Log($"[HudFontRepairUtility] Repaired SegoeUI SDF: mode={font.atlasPopulationMode}, " +
                      $"atlas={font.atlasTexture?.width}x{font.atlasTexture?.height}, " +
                      $"chars={font.characterTable?.Count}, glyphs={font.glyphTable?.Count}, " +
                      $"addedAll={addedAll}, missing='{missing}', " +
                      $"fallbacks={font.fallbackFontAssetTable?.Count}");
        }

        private static void EnsureAtlasTexture1024(TMP_FontAsset font)
        {
            if (font.atlasTextures == null || font.atlasTextures.Length == 0 || !font.atlasTextures[0])
            {
                Texture2D newAtlas = new Texture2D(1024, 1024, TextureFormat.Alpha8, false, true)
                {
                    name = "SegoeUI Atlas",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                ClearTexture(newAtlas);
                AssetDatabase.AddObjectToAsset(newAtlas, font);
                font.atlasTextures = new[] { newAtlas };
            }
            else
            {
                Texture2D tex = font.atlasTextures[0];
                if (tex.width != 1024 || tex.height != 1024 || tex.format != TextureFormat.Alpha8)
                    tex.Reinitialize(1024, 1024, TextureFormat.Alpha8, false);
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                ClearTexture(tex);
                tex.Apply(false, false);
                EditorUtility.SetDirty(tex);
            }

            if (font.material)
            {
                font.material.SetTexture("_MainTex", font.atlasTextures[0]);
                font.material.SetFloat("_TextureWidth", 1024f);
                font.material.SetFloat("_TextureHeight", 1024f);
                EditorUtility.SetDirty(font.material);
            }
        }

        private static void ClearTexture(Texture2D tex)
        {
            byte[] zeros = new byte[tex.width * tex.height];
            tex.LoadRawTextureData(zeros);
            tex.Apply(false, false);
        }

        private static string BuildTargetCharset()
        {
            StringBuilder sb = new StringBuilder(256);
            for (int c = 32; c <= 126; c++)
                sb.Append((char)c);
            sb.Append("ÇĞİÖŞÜçğıöşüÂÎÛâîû");
            sb.Append("·°•↑↓←→◆■□∞…—–×÷±%₺");
            return sb.ToString();
        }
    }
}
#endif
