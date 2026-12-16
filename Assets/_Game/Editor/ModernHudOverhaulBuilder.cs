using System;
using System.Collections.Generic;
using System.IO;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MobileTacticalFPS.Editor
{
    public static class ModernHudOverhaulBuilder
    {
        // ─────────────────────────────────────────────────────────────
        //  Palette
        // ─────────────────────────────────────────────────────────────
        static readonly Color ColDarkGlass      = new Color(0.06f, 0.09f, 0.14f, 0.62f);
        static readonly Color ColActionGlass    = new Color(0.09f, 0.13f, 0.19f, 0.56f);
        static readonly Color ColActionPressed  = new Color(0.96f, 0.76f, 0.22f, 0.85f);
        static readonly Color ColFireRing       = new Color(0.84f, 0.22f, 0.18f, 0.72f);
        static readonly Color ColFirePressed    = new Color(1f,    0.42f, 0.26f, 0.92f);
        static readonly Color ColAmber          = new Color(0.98f, 0.78f, 0.24f, 1f);
        static readonly Color ColEmerald        = new Color(0.22f, 0.86f, 0.48f, 1f);
        static readonly Color ColIconWhite      = new Color(0.95f, 0.97f, 1f,    0.96f);
        static readonly Color ColSubLabel       = new Color(0.75f, 0.80f, 0.90f, 0.80f);
        static readonly Color ColAmberGlass     = new Color(0.98f, 0.78f, 0.24f, 0.72f);
        static readonly Color ColEmeraldGlass   = new Color(0.22f, 0.86f, 0.48f, 0.60f);

        // ─────────────────────────────────────────────────────────────
        //  Scene list
        // ─────────────────────────────────────────────────────────────
        static readonly string[] ScenePaths =
        {
            "Assets/_Game/Scenes/Level01_MineAmbush.unity",
            "Assets/_Game/Scenes/Level02_RpgConvoy.unity",
            "Assets/_Game/Scenes/Level03_DroneDefense.unity",
            "Assets/_Game/Scenes/Level04_HelicopterDown.unity",
            "Assets/_Game/Scenes/Level05_BixiAntiAir.unity",
            "Assets/_Game/Scenes/Level06_ConvoyInfantry.unity",
            "Assets/_Game/Scenes/Level07_CombinedArms.unity",
            "Assets/_Game/Scenes/Level08_HangarRaid.unity",
            "Assets/_Game/Scenes/test-scene.unity",
            "Assets/_Game/Scenes/Phase1_Sandbox.unity",
        };

        const string SpriteDir = "Assets/_Game/UI/Tactical";

        // ─────────────────────────────────────────────────────────────
        //  Sprite cache
        // ─────────────────────────────────────────────────────────────
        static Sprite _sGlassCard;
        static Sprite _sCircleRing;
        static Sprite _sCircleSolid;
        static Sprite _sDamageArc;
        static Sprite _sHitmarker;
        static Sprite _sIconFire;
        static Sprite _sIconAim;
        static Sprite _sIconReload;
        static Sprite _sIconCrouch;
        static Sprite _sIconJump;
        static Sprite _sIconSwap;
        static Sprite _sIconDetonate;
        static Sprite _sIconInteract;
        static Sprite _sIconGear;

        // ─────────────────────────────────────────────────────────────
        //  Button names whose Label child must be hidden
        // ─────────────────────────────────────────────────────────────
        static readonly string[] ButtonsWithHiddenLabel =
        {
            "FireButton", "AimButton", "ReloadButton",
            "CrouchButton", "JumpButton", "SwitchWeaponButton"
        };

        // ─────────────────────────────────────────────────────────────
        //  Entry point
        // ─────────────────────────────────────────────────────────────
        [MenuItem("MobileTacticalFPS/Apply Modern Tactical HUD")]
        public static void ApplyAll()
        {
            Part1_GenerateSprites();
            LoadSpriteCache();

            int processed = 0;
            foreach (string path in ScenePaths)
            {
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[ModernHudOverhaul] Scene not found, skipping: {path}");
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                try
                {
                    Part2_ApplyHud(scene);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    processed++;
                    Debug.Log($"[ModernHudOverhaul] ✓ {path}");
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[ModernHudOverhaul] ✗ {path}: {ex}");
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[ModernHudOverhaul] Done. {processed}/{ScenePaths.Length} scenes updated.");
        }

        // ═════════════════════════════════════════════════════════════
        //  PART 1 – Sprite generation
        // ═════════════════════════════════════════════════════════════
        static void Part1_GenerateSprites()
        {
            if (!AssetDatabase.IsValidFolder(SpriteDir))
                AssetDatabase.CreateFolder("Assets/_Game/UI", "Tactical");

            SaveSprite("Tactical_GlassCard.png",    GenGlassCard(64, 64),          new Vector4(16,16,16,16));
            SaveSprite("Tactical_CircleRing.png",   GenCircleRing(128,128),        Vector4.zero);
            SaveSprite("Tactical_CircleSolid.png",  GenCircleSolid(128,128),       Vector4.zero);
            SaveSprite("Tactical_DamageArc.png",    GenDamageArc(128,128),         Vector4.zero);
            SaveSprite("Tactical_Hitmarker.png",    GenHitmarker(64,64),           Vector4.zero);
            SaveSprite("Icon_Fire.png",             GenIconFire(96,96),            Vector4.zero);
            SaveSprite("Icon_Aim.png",              GenIconAim(96,96),             Vector4.zero);
            SaveSprite("Icon_Reload.png",           GenIconReload(96,96),          Vector4.zero);
            SaveSprite("Icon_Crouch.png",           GenIconCrouch(96,96),          Vector4.zero);
            SaveSprite("Icon_Jump.png",             GenIconJump(96,96),            Vector4.zero);
            SaveSprite("Icon_Swap.png",             GenIconSwap(96,96),            Vector4.zero);
            SaveSprite("Icon_Detonate.png",         GenIconDetonate(96,96),        Vector4.zero);
            SaveSprite("Icon_Interact.png",         GenIconInteract(96,96),        Vector4.zero);
            SaveSprite("Icon_Gear.png",             GenIconGear(96,96),            Vector4.zero);

            AssetDatabase.Refresh();
        }

        static void SaveSprite(string filename, Texture2D tex, Vector4 border)
        {
            string fullPath = $"{SpriteDir}/{filename}";
            byte[] bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(fullPath, bytes);
            AssetDatabase.ImportAsset(fullPath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(fullPath);
            if (ti == null) return;
            ti.textureType             = TextureImporterType.Sprite;
            ti.spriteImportMode        = SpriteImportMode.Single;
            ti.alphaIsTransparency     = true;
            ti.mipmapEnabled           = false;
            ti.filterMode              = FilterMode.Bilinear;
            ti.textureCompression      = TextureImporterCompression.Uncompressed;
            ti.spriteBorder            = border;
            ti.spritePixelsPerUnit     = 100;
            EditorUtility.SetDirty(ti);
            ti.SaveAndReimport();
        }

        static void LoadSpriteCache()
        {
            _sGlassCard    = Load("Tactical_GlassCard.png");
            _sCircleRing   = Load("Tactical_CircleRing.png");
            _sCircleSolid  = Load("Tactical_CircleSolid.png");
            _sDamageArc    = Load("Tactical_DamageArc.png");
            _sHitmarker    = Load("Tactical_Hitmarker.png");
            _sIconFire     = Load("Icon_Fire.png");
            _sIconAim      = Load("Icon_Aim.png");
            _sIconReload   = Load("Icon_Reload.png");
            _sIconCrouch   = Load("Icon_Crouch.png");
            _sIconJump     = Load("Icon_Jump.png");
            _sIconSwap     = Load("Icon_Swap.png");
            _sIconDetonate = Load("Icon_Detonate.png");
            _sIconInteract = Load("Icon_Interact.png");
            _sIconGear     = Load("Icon_Gear.png");
        }

        static Sprite Load(string filename) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/{filename}");

        // ─────────────────────────────────────────────────────────────
        //  Texture generators
        // ─────────────────────────────────────────────────────────────

        static Texture2D NewTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0,0,0,0);
            t.SetPixels32(px);
            return t;
        }

        static void DrawAACircle(Texture2D t, float cx, float cy, float r, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 2));
            int x1 = Mathf.Min(t.width  - 1, Mathf.CeilToInt(cx + r + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 2));
            int y1 = Mathf.Min(t.height - 1, Mathf.CeilToInt(cy + r + 2));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                float a = Mathf.Clamp01(r - d + 0.5f);
                if (a <= 0f) continue;
                Color src = t.GetPixel(x, y);
                Color dst = Color.Lerp(src, col, col.a * a);
                dst.a = Mathf.Max(src.a, col.a * a);
                t.SetPixel(x, y, dst);
            }
        }

        static void DrawAALine(Texture2D t, float x0, float y0, float x1, float y1, float width, Color col)
        {
            float dx = x1 - x0, dy = y1 - y0;
            float len = Mathf.Sqrt(dx * dx + dy * dy);
            if (len < 0.001f) return;
            float nx = -dy / len, ny = dx / len;
            float hw = width * 0.5f;
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - hw - 2));
            int maxX = Mathf.Min(t.width  - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + hw + 2));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - hw - 2));
            int maxY = Mathf.Min(t.height - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + hw + 2));
            for (int py = minY; py <= maxY; py++)
            for (int px = minX; px <= maxX; px++)
            {
                float ex = px - x0, ey = py - y0;
                float t2 = Mathf.Clamp01((ex * dx + ey * dy) / (len * len));
                float closestX = x0 + t2 * dx - px;
                float closestY = y0 + t2 * dy - py;
                float dist = Mathf.Sqrt(closestX * closestX + closestY * closestY);
                float a = Mathf.Clamp01(hw - dist + 0.5f);
                if (a <= 0f) continue;
                Color src = t.GetPixel(px, py);
                Color dst = Color.Lerp(src, col, col.a * a);
                dst.a = Mathf.Max(src.a, col.a * a);
                t.SetPixel(px, py, dst);
            }
        }

        static void DrawAAArc(Texture2D t, float cx, float cy, float r, float startDeg, float endDeg, float lineWidth, Color col, int steps = 128)
        {
            float startRad = startDeg * Mathf.Deg2Rad;
            float endRad   = endDeg   * Mathf.Deg2Rad;
            float prev_x = cx + Mathf.Cos(startRad) * r;
            float prev_y = cy + Mathf.Sin(startRad) * r;
            for (int i = 1; i <= steps; i++)
            {
                float ang = Mathf.Lerp(startRad, endRad, (float)i / steps);
                float nx = cx + Mathf.Cos(ang) * r;
                float ny = cy + Mathf.Sin(ang) * r;
                DrawAALine(t, prev_x, prev_y, nx, ny, lineWidth, col);
                prev_x = nx; prev_y = ny;
            }
        }

        static void DrawRoundedRect(Texture2D t, float x, float y, float w, float h, float radius, Color fillCol, Color borderCol, float borderWidth)
        {
            for (int py = 0; py < t.height; py++)
            for (int px = 0; px < t.width; px++)
            {
                float fx = px - x, fy = py - y;
                float qx = Mathf.Max(0f, Mathf.Abs(fx - w * 0.5f) - (w * 0.5f - radius));
                float qy = Mathf.Max(0f, Mathf.Abs(fy - h * 0.5f) - (h * 0.5f - radius));
                float d  = Mathf.Sqrt(qx * qx + qy * qy) - radius;
                float fillA   = Mathf.Clamp01(-d + 0.5f);
                float borderA = Mathf.Clamp01(-Mathf.Abs(d + borderWidth * 0.5f) + 0.5f + borderWidth * 0.5f);
                Color src = t.GetPixel(px, py);
                Color dst = src;
                if (fillA > 0f)   { Color c = fillCol;   c.a *= fillA;   dst = BlendOver(dst, c); }
                if (borderA > 0f) { Color c = borderCol; c.a *= borderA; dst = BlendOver(dst, c); }
                if (dst != src) t.SetPixel(px, py, dst);
            }
        }

        static Color BlendOver(Color dst, Color src) =>
            new Color(
                dst.r * (1f - src.a) + src.r * src.a,
                dst.g * (1f - src.a) + src.g * src.a,
                dst.b * (1f - src.a) + src.b * src.a,
                dst.a + src.a * (1f - dst.a));

        static Texture2D GenGlassCard(int w, int h)
        {
            var t = NewTex(w, h);
            DrawRoundedRect(t, 0, 0, w, h, 12f,
                new Color(1f, 1f, 1f, 0.9f),
                new Color(1f, 1f, 1f, 1f),
                2f);
            t.Apply();
            return t;
        }

        static Texture2D GenCircleRing(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            float r = w * 0.5f - 4f;
            DrawAAArc(t, cx, cy, r, 0f, 360f, 3f, new Color(1f, 1f, 1f, 0.95f));
            t.Apply();
            return t;
        }

        static Texture2D GenCircleSolid(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            float r = w * 0.5f - 3f;
            DrawAACircle(t, cx, cy, r, new Color(1f, 1f, 1f, 1f));
            t.Apply();
            return t;
        }

        static Texture2D GenDamageArc(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            float r = w * 0.5f - 10f;
            DrawAAArc(t, cx, cy, r, 60f, 120f, 18f, new Color(1f, 0.15f, 0.1f, 0.9f), 64);
            DrawAAArc(t, cx, cy, r + 6f, 65f, 115f, 6f, new Color(1f, 0.4f, 0.2f, 0.6f), 32);
            t.Apply();
            return t;
        }

        static Texture2D GenHitmarker(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            float gap = 6f, arm = 14f;
            Color c = new Color(1f, 1f, 1f, 1f);
            DrawAALine(t, cx - gap * 0.707f - arm * 0.707f, cy - gap * 0.707f - arm * 0.707f,
                          cx - gap * 0.707f,                  cy - gap * 0.707f,                 2f, c);
            DrawAALine(t, cx + gap * 0.707f,                  cy + gap * 0.707f,
                          cx + gap * 0.707f + arm * 0.707f,  cy + gap * 0.707f + arm * 0.707f,  2f, c);
            DrawAALine(t, cx + gap * 0.707f,                  cy - gap * 0.707f,
                          cx + gap * 0.707f + arm * 0.707f,  cy - gap * 0.707f - arm * 0.707f,  2f, c);
            DrawAALine(t, cx - gap * 0.707f - arm * 0.707f,  cy + gap * 0.707f + arm * 0.707f,
                          cx - gap * 0.707f,                  cy + gap * 0.707f,                 2f, c);
            t.Apply();
            return t;
        }

        static Texture2D GenIconFire(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            Color c = Color.white;
            DrawAAArc(t, cx, cy, 32f, 0f, 360f, 2.5f, c);
            DrawAALine(t, cx, cy + 36f, cx, cy + 44f, 2.5f, c);
            DrawAALine(t, cx, cy - 36f, cx, cy - 44f, 2.5f, c);
            DrawAALine(t, cx - 36f, cy, cx - 44f, cy, 2.5f, c);
            DrawAALine(t, cx + 36f, cy, cx + 44f, cy, 2.5f, c);
            DrawAACircle(t, cx, cy, 4f, c);
            t.Apply();
            return t;
        }

        static Texture2D GenIconAim(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            Color c = Color.white;
            DrawAAArc(t, cx, cy, 36f, 0f, 360f, 2.5f, c);
            DrawAAArc(t, cx, cy, 18f, 0f, 360f, 1.5f, c);
            DrawAALine(t, cx, cy + 36f, cx, cy + 44f, 2f, c);
            DrawAALine(t, cx, cy - 36f, cx, cy - 44f, 2f, c);
            DrawAALine(t, cx - 36f, cy, cx - 44f, cy, 2f, c);
            DrawAALine(t, cx + 36f, cy, cx + 44f, cy, 2f, c);
            t.Apply();
            return t;
        }

        static Texture2D GenIconReload(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            Color c = Color.white;
            DrawAAArc(t, cx, cy, 32f, 90f, 390f, 3f, c);
            float ar = 32f;
            float ax = cx + Mathf.Cos(90f * Mathf.Deg2Rad) * ar;
            float ay = cy + Mathf.Sin(90f * Mathf.Deg2Rad) * ar;
            DrawAALine(t, ax, ay, ax - 10f, ay + 8f,  2f, c);
            DrawAALine(t, ax, ay, ax + 10f, ay + 8f,  2f, c);
            t.Apply();
            return t;
        }

        static Texture2D GenIconCrouch(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            Color c = Color.white;
            DrawAALine(t, cx - 28f, cy + 14f, cx, cy - 14f, 3f, c);
            DrawAALine(t, cx,       cy - 14f, cx + 28f, cy + 14f, 3f, c);
            DrawAALine(t, cx - 20f, cy + 32f, cx, cy + 10f, 2.5f, c);
            DrawAALine(t, cx,       cy + 10f, cx + 20f, cy + 32f, 2.5f, c);
            t.Apply();
            return t;
        }

        static Texture2D GenIconJump(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            Color c = Color.white;
            DrawAALine(t, cx - 28f, cy - 12f, cx, cy + 16f, 3f, c);
            DrawAALine(t, cx,       cy + 16f, cx + 28f, cy - 12f, 3f, c);
            DrawAALine(t, cx - 20f, cy - 30f, cx, cy - 8f, 2.5f, c);
            DrawAALine(t, cx,       cy - 8f,  cx + 20f, cy - 30f, 2.5f, c);
            t.Apply();
            return t;
        }

        static Texture2D GenIconSwap(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            Color c = Color.white;
            DrawAALine(t, cx - 32f, cy + 16f, cx + 24f, cy + 16f, 3f, c);
            DrawAALine(t, cx + 24f, cy + 16f, cx + 14f, cy + 24f, 3f, c);
            DrawAALine(t, cx + 24f, cy + 16f, cx + 14f, cy +  8f, 3f, c);
            DrawAALine(t, cx + 32f, cy - 16f, cx - 24f, cy - 16f, 3f, c);
            DrawAALine(t, cx - 24f, cy - 16f, cx - 14f, cy - 24f, 3f, c);
            DrawAALine(t, cx - 24f, cy - 16f, cx - 14f, cy -  8f, 3f, c);
            t.Apply();
            return t;
        }

        static Texture2D GenIconDetonate(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            Color c = Color.white;
            int arms = 8;
            for (int i = 0; i < arms; i++)
            {
                float ang  = (360f / arms) * i * Mathf.Deg2Rad;
                float ang2 = (360f / arms) * (i + 0.5f) * Mathf.Deg2Rad;
                float ox = Mathf.Cos(ang)  * 36f, oy = Mathf.Sin(ang)  * 36f;
                float ix = Mathf.Cos(ang2) * 14f, iy = Mathf.Sin(ang2) * 14f;
                DrawAALine(t, cx, cy, cx + ox, cy + oy, 3f, c);
                DrawAALine(t, cx + ox, cy + oy, cx + ix, cy + iy, 2f, c);
            }
            DrawAACircle(t, cx, cy, 7f, c);
            t.Apply();
            return t;
        }

        static Texture2D GenIconInteract(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            Color c = Color.white;
            float bs = 28f;
            float bt = 3f;
            DrawAALine(t, cx - bs, cy + bs, cx - bs, cy + bs - 14f, bt, c);
            DrawAALine(t, cx - bs, cy + bs, cx - bs + 14f, cy + bs, bt, c);
            DrawAALine(t, cx + bs, cy + bs, cx + bs, cy + bs - 14f, bt, c);
            DrawAALine(t, cx + bs, cy + bs, cx + bs - 14f, cy + bs, bt, c);
            DrawAALine(t, cx - bs, cy - bs, cx - bs, cy - bs + 14f, bt, c);
            DrawAALine(t, cx - bs, cy - bs, cx - bs + 14f, cy - bs, bt, c);
            DrawAALine(t, cx + bs, cy - bs, cx + bs, cy - bs + 14f, bt, c);
            DrawAALine(t, cx + bs, cy - bs, cx + bs - 14f, cy - bs, bt, c);
            DrawAACircle(t, cx, cy, 5f, c);
            t.Apply();
            return t;
        }

        static Texture2D GenIconGear(int w, int h)
        {
            var t = NewTex(w, h);
            float cx = w * 0.5f - 0.5f, cy = h * 0.5f - 0.5f;
            Color c = Color.white;
            DrawAALine(t, cx - 28f, cy + 20f, cx + 28f, cy + 20f, 5f, c);
            DrawAALine(t, cx - 28f, cy,       cx + 28f, cy,       5f, c);
            DrawAALine(t, cx - 28f, cy - 20f, cx + 28f, cy - 20f, 5f, c);
            t.Apply();
            return t;
        }

        // ═════════════════════════════════════════════════════════════
        //  PART 2 – Apply HUD to scene
        // ═════════════════════════════════════════════════════════════
        static void Part2_ApplyHud(Scene scene)
        {
            var safeArea = FindAny<RectTransform>(scene, "SafeAreaRoot");
            if (safeArea == null)
            {
                Debug.LogWarning($"[ModernHudOverhaul] SafeAreaRoot not found in {scene.name}, skipping.");
                return;
            }

            int uiLayer = safeArea.gameObject.layer;

            var touchInputSource = FindComponent<TouchInputSource>(scene);
            var playerHud        = FindComponent<PlayerHudController>(scene);
            var missionHud       = FindComponent<MissionHudController>(scene);
            var settingsPanel    = FindComponent<SettingsPanelController>(scene);

            var touchRoot = FindAny<RectTransform>(scene, "TouchControlsRoot");

            // Fix #1: disable legacy GameplayHUD duplicates
            DisableLegacyGameplayHudElements(safeArea);

            // Fix #2: disable legacy MissionHUD/TopObjectiveBar
            DisableLegacyMissionHudElements(safeArea);

            // Fix #3: disable legacy SettingsRoot/SettingsButton
            DisableLegacySettingsButton(safeArea);

            // Fix #4: hide Label on icon-only buttons
            DisableLabelOnIconOnlyButtons(safeArea, touchRoot);

            ApplyJoystick(safeArea, touchInputSource, uiLayer);
            ApplyBottomRightButtons(safeArea, touchRoot, touchInputSource, uiLayer);
            ApplyBottomCenterCard(safeArea, playerHud, touchInputSource, uiLayer);
            ApplyTopCenter(safeArea, playerHud, missionHud, uiLayer);
            ApplySettingsButton(safeArea, settingsPanel, missionHud, uiLayer);
            ApplyCenterHud(safeArea, playerHud, uiLayer);
            ApplyResultPanel(missionHud, uiLayer);
        }

        // ─────────────────────────────────────────────────────────────
        //  Fix #1 – Disable legacy GameplayHUD duplicate elements
        // ─────────────────────────────────────────────────────────────
        static void DisableLegacyGameplayHudElements(RectTransform safeArea)
        {
            // Locate GameplayHUD under SafeAreaRoot (direct child or one level deep)
            Transform gameplayHud = safeArea.Find("GameplayHUD");
            if (gameplayHud == null)
                gameplayHud = FindInHierarchy(safeArea, "GameplayHUD");

            if (gameplayHud == null) return;

            // Disable these legacy text/bar elements that are replaced by TacticalWeaponHealthCard
            SetChildInactive(gameplayHud, "CameraModeText");
            SetChildInactive(gameplayHud, "WeaponNameText");
            SetChildInactive(gameplayHud, "AmmoText");
            SetChildInactive(gameplayHud, "PlayerHPBar");

            // ScopeOverlay and CrosshairRoot must remain active — do NOT touch them.
        }

        // ─────────────────────────────────────────────────────────────
        //  Fix #2 – Disable legacy MissionHUD/TopObjectiveBar
        // ─────────────────────────────────────────────────────────────
        static void DisableLegacyMissionHudElements(RectTransform safeArea)
        {
            Transform missionHudT = safeArea.Find("MissionHUD");
            if (missionHudT == null)
                missionHudT = FindInHierarchy(safeArea, "MissionHUD");

            if (missionHudT != null)
            {
                SetChildInactive(missionHudT, "TopObjectiveBar");
                SetChildInactive(missionHudT, "TopBar");
            }

            // Also hide any TopBar that is a direct child of SafeAreaRoot
            SetChildInactive(safeArea, "TopBar");
        }

        // ─────────────────────────────────────────────────────────────
        //  Fix #3 – Disable legacy SettingsRoot/SettingsButton
        // ─────────────────────────────────────────────────────────────
        static void DisableLegacySettingsButton(RectTransform safeArea)
        {
            Transform settingsRoot = safeArea.Find("SettingsRoot");
            if (settingsRoot == null)
                settingsRoot = FindInHierarchy(safeArea, "SettingsRoot");

            if (settingsRoot != null)
                SetChildInactive(settingsRoot, "SettingsButton");
        }

        // ─────────────────────────────────────────────────────────────
        //  Fix #4 – Hide Label child on icon-only buttons
        //
        //  Rules:
        //   • FireButton, AimButton, ReloadButton, CrouchButton,
        //     JumpButton, SwitchWeaponButton  → Label SetActive(false)
        //   • DetonateButton, InteractButton  → Label stays active
        //     (sub-labels "PATLAT" / "MEVZİ" are intentional)
        // ─────────────────────────────────────────────────────────────
        static void DisableLabelOnIconOnlyButtons(RectTransform safeArea, RectTransform touchRoot)
        {
            Transform searchRoot = touchRoot != null ? touchRoot as Transform : safeArea as Transform;

            foreach (string btnName in ButtonsWithHiddenLabel)
            {
                // Search both touchRoot and safeArea so we never miss a relocated button
                GameObject btn = FindGoInChildren(searchRoot, btnName);
                if (btn == null && touchRoot != null)
                    btn = FindGoInChildren(safeArea as Transform, btnName);

                if (btn == null) continue;

                Transform labelT = btn.transform.Find("Label");
                if (labelT != null)
                {
                    labelT.gameObject.SetActive(false);
                    EditorUtility.SetDirty(labelT.gameObject);
                }
            }
        }

        // ─────────────────────────────────────────────────────────────
        //  2.1 Joystick
        // ─────────────────────────────────────────────────────────────
        static void ApplyJoystick(RectTransform safeArea, TouchInputSource touchInput, int layer)
        {
            if (touchInput == null) return;

            VirtualJoystick joystick = touchInput.MoveJoystick;
            if (joystick == null) return;

            Transform baseT = joystick.transform.Find("JoystickBase");
            if (baseT != null)
            {
                var rt = baseT.GetComponent<RectTransform>();
                if (rt) rt.sizeDelta = new Vector2(236f, 236f);
                var img = baseT.GetComponent<Image>();
                if (img)
                {
                    img.sprite = _sCircleRing;
                    img.type   = Image.Type.Simple;
                    img.color  = new Color(1f, 1f, 1f, 0.34f);
                    EditorUtility.SetDirty(img);
                }
            }

            Transform handleT = joystick.transform.Find("JoystickBase/Handle");
            if (handleT == null) handleT = joystick.transform.Find("Handle");
            if (handleT != null)
            {
                var rt = handleT.GetComponent<RectTransform>();
                if (rt) rt.sizeDelta = new Vector2(88f, 88f);
                var img = handleT.GetComponent<Image>();
                if (img)
                {
                    img.sprite = _sCircleSolid;
                    img.type   = Image.Type.Simple;
                    img.color  = new Color(1f, 1f, 1f, 0.78f);
                    EditorUtility.SetDirty(img);
                }
            }

            EditorUtility.SetDirty(joystick);
        }

        // ─────────────────────────────────────────────────────────────
        //  2.2 Bottom-right thumb arc buttons
        // ─────────────────────────────────────────────────────────────
        static void ApplyBottomRightButtons(RectTransform safeArea, RectTransform touchRoot, TouchInputSource touchInput, int layer)
        {
            Transform buttonRoot = touchRoot != null ? touchRoot : safeArea;

            var fireBtn     = FindButtonInChildren(buttonRoot, "FireButton");
            var aimBtn      = FindButtonInChildren(buttonRoot, "AimButton");
            var reloadBtn   = FindButtonInChildren(buttonRoot, "ReloadButton");
            var crouchBtn   = FindButtonInChildren(buttonRoot, "CrouchButton");
            var detonateBtn = FindButtonInChildren(buttonRoot, "DetonateButton");
            var interactBtn = FindButtonInChildren(buttonRoot, "InteractButton");
            var camToggle   = FindGoInChildren(buttonRoot, "CameraToggleButton");
            var camModeText = FindGoInChildren(buttonRoot, "CameraModeText");

            if (camToggle   != null) { camToggle.SetActive(false);   EditorUtility.SetDirty(camToggle); }
            if (camModeText != null) { camModeText.SetActive(false); EditorUtility.SetDirty(camModeText); }

            if (fireBtn != null)
            {
                StyleActionButton(fireBtn, 184f, 184f, new Vector2(-168f, 200f), ColFireRing, ColFirePressed, _sIconFire, 84f, null, layer, bottomRight: true);
                if (touchInput != null && touchInput.LookArea != null)
                    TouchHudBuilder.WireFireButtonDragLook(fireBtn.GetComponent<TouchButton>(), touchInput.LookArea);
            }

            if (aimBtn != null)
                StyleActionButton(aimBtn, 114f, 114f, new Vector2(-348f, 228f), ColActionGlass, ColActionPressed, _sIconAim, 58f, null, layer, bottomRight: true);

            if (reloadBtn != null)
                StyleActionButton(reloadBtn, 94f, 94f, new Vector2(-332f, 366f), ColActionGlass, ColActionPressed, _sIconReload, 48f, null, layer, bottomRight: true);

            if (crouchBtn != null)
                StyleActionButton(crouchBtn, 94f, 94f, new Vector2(-214f, 398f), ColActionGlass, ColActionPressed, _sIconCrouch, 48f, null, layer, bottomRight: true);

            var jumpGo = FindGoInChildren(buttonRoot, "JumpButton");
            if (jumpGo == null)
            {
                jumpGo = CreateRoundButton("JumpButton", buttonRoot, 94f, 94f, new Vector2(-100f, 370f), ColActionGlass, ColActionPressed, layer, bottomRight: true);
                if (touchInput != null)
                {
                    var tb = jumpGo.GetComponent<TouchButton>();
                    if (tb == null) tb = jumpGo.AddComponent<TouchButton>();
                    var so = new SerializedObject(touchInput);
                    var prop = so.FindProperty("jumpButton");
                    if (prop != null) { prop.objectReferenceValue = tb; so.ApplyModifiedPropertiesWithoutUndo(); }
                    EditorUtility.SetDirty(touchInput);
                }
            }
            StyleActionButton(jumpGo, 94f, 94f, new Vector2(-100f, 370f), ColActionGlass, ColActionPressed, _sIconJump, 48f, null, layer, bottomRight: true);

            // Detonate and Interact keep their sub-labels — pass the label text so it stays active
            if (detonateBtn != null)
                StyleActionButton(detonateBtn, 110f, 110f, new Vector2(-348f, 502f), ColAmberGlass, ColActionPressed, _sIconDetonate, 48f, "PATLAT", layer, bottomRight: true);

            if (interactBtn != null)
                StyleActionButton(interactBtn, 146f, 82f, new Vector2(-198f, 504f), ColEmeraldGlass, ColActionPressed, _sIconInteract, 40f, "MEVZİ", layer, bottomRight: true);
        }

        // ─────────────────────────────────────────────────────────────
        //  2.3 Bottom-center tactical card
        // ─────────────────────────────────────────────────────────────
        static void ApplyBottomCenterCard(RectTransform safeArea, PlayerHudController playerHud, TouchInputSource touchInput, int layer)
        {
            Transform cardT = safeArea.Find("TacticalWeaponHealthCard");
            GameObject cardGo;
            if (cardT == null)
            {
                cardGo = CreateGo("TacticalWeaponHealthCard", safeArea, layer);
                SetAnchored(cardGo, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(520f, 120f), new Vector2(0f, 72f));
            }
            else
            {
                cardGo = cardT.gameObject;
                var rt = cardGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot     = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(520f, 120f);
                rt.anchoredPosition = new Vector2(0f, 72f);
            }

            var cardImg = GetOrAdd<Image>(cardGo);
            cardImg.sprite = _sGlassCard;
            cardImg.type   = Image.Type.Sliced;
            cardImg.color  = ColDarkGlass;
            cardImg.raycastTarget = false;
            EditorUtility.SetDirty(cardImg);

            TMP_Text weaponNameText = FindOrCreateTmp(cardGo.transform, "WeaponNameText",  layer);
            TMP_Text ammoText       = FindOrCreateTmp(cardGo.transform, "AmmoText",        layer);
            TMP_Text playerHpText   = FindOrCreateTmp(cardGo.transform, "PlayerHpText",    layer);
            var hpBarBg   = FindOrCreateImage(cardGo.transform, "PlayerHpBarBg",   layer);
            var hpBarFill = FindOrCreateImage(cardGo.transform, "PlayerHpBarFill", layer);

            StyleText(weaponNameText, 20, FontStyles.Bold, ColIconWhite, TextAlignmentOptions.TopLeft);
            SetAnchored(weaponNameText.gameObject, new Vector2(0f, 0.5f), new Vector2(0.5f, 1f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(16f, -10f));
            weaponNameText.rectTransform.offsetMin = new Vector2(16f,  10f);
            weaponNameText.rectTransform.offsetMax = new Vector2(-8f, -10f);

            StyleText(ammoText, 38, FontStyles.Bold, ColAmber, TextAlignmentOptions.TopRight);
            ammoText.overflowMode = TextOverflowModes.Overflow;
#if UNITY_6000_0_OR_NEWER
            ammoText.textWrappingMode = TextWrappingModes.NoWrap;
#else
            ammoText.enableWordWrapping = false;
#endif
            ammoText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            ammoText.rectTransform.anchorMax = new Vector2(1f,   1f);
            ammoText.rectTransform.pivot     = new Vector2(1f,   1f);
            ammoText.rectTransform.offsetMin = new Vector2(0f,   0f);
            ammoText.rectTransform.offsetMax = new Vector2(-12f,-10f);

            StyleText(playerHpText, 18, FontStyles.Bold, ColIconWhite, TextAlignmentOptions.BottomLeft);
            playerHpText.rectTransform.anchorMin = new Vector2(0f, 0f);
            playerHpText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            playerHpText.rectTransform.pivot     = new Vector2(0f, 0f);
            playerHpText.rectTransform.offsetMin = new Vector2(16f,  22f);
            playerHpText.rectTransform.offsetMax = new Vector2(-8f, -4f);

            StyleBar(hpBarBg, new Color(0.1f, 0.1f, 0.15f, 0.8f), layer);
            hpBarBg.rectTransform.anchorMin = new Vector2(0f, 0f);
            hpBarBg.rectTransform.anchorMax = new Vector2(1f, 0f);
            hpBarBg.rectTransform.pivot     = new Vector2(0.5f, 0f);
            hpBarBg.rectTransform.offsetMin = new Vector2(10f, 6f);
            hpBarBg.rectTransform.offsetMax = new Vector2(-10f, 16f);

            StyleBar(hpBarFill, ColEmerald, layer);
            RectTransform fillRt = hpBarFill.rectTransform;
            if (hpBarFill.transform.parent != hpBarBg.transform)
                hpBarFill.transform.SetParent(hpBarBg.transform, false);
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            HideChildIfExists(cardGo.transform, "HpPanel");
            HideChildIfExists(cardGo.transform, "AmmoPanel");
            HideChildIfExists(safeArea, "HpBarBackground");
            HideChildIfExists(safeArea, "AmmoBackground");

            if (playerHud != null)
            {
                var so = new SerializedObject(playerHud);
                SetSerializedRef(so, "weaponNameText",  weaponNameText);
                SetSerializedRef(so, "ammoText",        ammoText);
                SetSerializedRef(so, "playerHpText",    playerHpText);
                SetSerializedRef(so, "playerHpBarFill", hpBarFill);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(playerHud);
            }

            var swBtn = FindGoInChildren(safeArea, "SwitchWeaponButton");
            if (swBtn == null && touchInput != null)
                swBtn = FindGoInChildren(safeArea, "switchWeaponButton");

            if (swBtn == null)
            {
                swBtn = CreateRoundButton("SwitchWeaponButton", safeArea, 92f, 92f, new Vector2(324f, 72f), ColActionGlass, ColActionPressed, layer, bottomRight: false);
            }

            swBtn.transform.SetParent(safeArea, false);
            var swRt = swBtn.GetComponent<RectTransform>();
            swRt.anchorMin        = new Vector2(0.5f, 0f);
            swRt.anchorMax        = new Vector2(0.5f, 0f);
            swRt.pivot            = new Vector2(0.5f, 0.5f);
            swRt.sizeDelta        = new Vector2(92f, 92f);
            swRt.anchoredPosition = new Vector2(324f, 72f);

            EnsureIcon(swBtn, _sIconSwap, 44f, layer);

            var swImg = swBtn.GetComponent<Image>();
            if (swImg)
            {
                swImg.sprite = _sCircleRing;
                swImg.color  = ColActionGlass;
                EditorUtility.SetDirty(swImg);
            }

            // Explicitly hide SwitchWeaponButton/Label (icon-only)
            Transform swLabel = swBtn.transform.Find("Label");
            if (swLabel != null)
            {
                swLabel.gameObject.SetActive(false);
                EditorUtility.SetDirty(swLabel.gameObject);
            }

            if (touchInput != null)
            {
                var tb = swBtn.GetComponent<TouchButton>();
                if (tb == null) tb = swBtn.AddComponent<TouchButton>();
                var so2 = new SerializedObject(touchInput);
                SetSerializedRef(so2, "switchWeaponButton", tb);
                so2.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(touchInput);
            }

            EditorUtility.SetDirty(cardGo);
        }

        // ─────────────────────────────────────────────────────────────
        //  2.4 Top-center compass + mission strip
        // ─────────────────────────────────────────────────────────────
        static void ApplyTopCenter(RectTransform safeArea, PlayerHudController playerHud, MissionHudController missionHud, int layer)
        {
            // ── Compass bar ──
            var compassGo = FindOrCreateChild(safeArea, "TacticalCompassBar", layer);
            SetTopCenter(compassGo, 520f, 30f, new Vector2(0f, -22f));
            var compassImg = GetOrAdd<Image>(compassGo);
            compassImg.sprite = _sGlassCard; compassImg.type = Image.Type.Sliced;
            compassImg.color = new Color(0.06f, 0.09f, 0.14f, 0.45f); compassImg.raycastTarget = false;
            EditorUtility.SetDirty(compassImg);

            var compassTextTmp = FindOrCreateTmp(compassGo.transform, "CompassText", layer);
            StyleText(compassTextTmp, 17, FontStyles.Bold, ColIconWhite, TextAlignmentOptions.Center);
            FillParent(compassTextTmp.rectTransform);
            if (playerHud != null)
            {
                var so = new SerializedObject(playerHud);
                SetSerializedRef(so, "compassText", compassTextTmp);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(playerHud);
            }

            // ── Top mission strip ──
            // Destroy duplicate children before rebuilding so we end up with exactly one of each.
            var stripGo = FindOrCreateChild(safeArea, "TopMissionStrip", layer);
            SetTopCenter(stripGo, 580f, 82f, new Vector2(0f, -86f));
            var stripImg = GetOrAdd<Image>(stripGo);
            stripImg.sprite = _sGlassCard; stripImg.type = Image.Type.Sliced;
            stripImg.color = ColDarkGlass; stripImg.raycastTarget = false;
            EditorUtility.SetDirty(stripImg);

            DestroyDuplicateChildren(stripGo.transform, "MissionTitle");
            DestroyDuplicateChildren(stripGo.transform, "ObjectiveProgress");
            DestroyDuplicateChildren(stripGo.transform, "ResourceText");

            var missionTitle      = FindOrCreateTmp(stripGo.transform, "MissionTitle",       layer);
            var objectiveProgress = FindOrCreateTmp(stripGo.transform, "ObjectiveProgress",  layer);
            var resourceText      = FindOrCreateTmp(stripGo.transform, "ResourceText",        layer);

            // If missionHud has them in a different parent, reparent
            if (missionHud != null)
            {
                ReparentIfFound(missionHud, "missionTitleText",      stripGo.transform);
                ReparentIfFound(missionHud, "objectiveProgressText", stripGo.transform);
                ReparentIfFound(missionHud, "resourceText",          stripGo.transform);
            }

            StyleText(missionTitle,      20, FontStyles.Bold,   ColAmber,     TextAlignmentOptions.TopLeft);
            StyleText(objectiveProgress, 20, FontStyles.Bold,   ColIconWhite, TextAlignmentOptions.TopRight);
            StyleText(resourceText,      16, FontStyles.Normal, ColSubLabel,  TextAlignmentOptions.BottomLeft);

            missionTitle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            missionTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            missionTitle.rectTransform.offsetMin = new Vector2(12f, 0f);
            missionTitle.rectTransform.offsetMax = new Vector2(-4f, -6f);

            objectiveProgress.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            objectiveProgress.rectTransform.anchorMax = new Vector2(1f,   1f);
            objectiveProgress.rectTransform.offsetMin = new Vector2(4f,   0f);
            objectiveProgress.rectTransform.offsetMax = new Vector2(-12f, -6f);

            resourceText.rectTransform.anchorMin = new Vector2(0f, 0f);
            resourceText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            resourceText.rectTransform.offsetMin = new Vector2(12f, 4f);
            resourceText.rectTransform.offsetMax = new Vector2(-12f, 0f);

            if (missionHud != null)
            {
                var so = new SerializedObject(missionHud);
                SetSerializedRef(so, "missionTitleText",      missionTitle);
                SetSerializedRef(so, "objectiveProgressText", objectiveProgress);
                SetSerializedRef(so, "resourceText",          resourceText);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(missionHud);
            }

            // Hide any remaining legacy TopBar directly under SafeAreaRoot
            HideChildIfExists(safeArea, "TopBar");

            // ── Stealth meter ──
            var stealthRoot = FindOrCreateChild(safeArea, "StealthMeterRoot", layer);
            SetTopCenter(stealthRoot, 300f, 34f, new Vector2(0f, -142f));
            stealthRoot.SetActive(false);
            var stealthBgImg = GetOrAdd<Image>(stealthRoot);
            stealthBgImg.sprite = _sGlassCard; stealthBgImg.type = Image.Type.Sliced;
            stealthBgImg.color = ColDarkGlass; stealthBgImg.raycastTarget = false;
            EditorUtility.SetDirty(stealthBgImg);

            var stealthFillImg = FindOrCreateImage(stealthRoot.transform, "StealthMeterFill", layer);
            StyleBar(stealthFillImg, ColAmber, layer);
            stealthFillImg.rectTransform.anchorMin = new Vector2(0f, 0f);
            stealthFillImg.rectTransform.anchorMax = new Vector2(1f, 1f);
            stealthFillImg.rectTransform.offsetMin = new Vector2(4f, 4f);
            stealthFillImg.rectTransform.offsetMax = new Vector2(-4f,-4f);

            var stealthStatusTmp = FindOrCreateTmp(stealthRoot.transform, "StealthStatusText", layer);
            StyleText(stealthStatusTmp, 14, FontStyles.Bold, ColIconWhite, TextAlignmentOptions.Center);
            FillParent(stealthStatusTmp.rectTransform);

            if (playerHud != null)
            {
                var so = new SerializedObject(playerHud);
                SetSerializedRef(so, "stealthMeterRoot",  stealthRoot.GetComponent<RectTransform>() ?? stealthRoot.AddComponent<RectTransform>());
                SetSerializedRef(so, "stealthMeterFill",  stealthFillImg);
                SetSerializedRef(so, "stealthStatusText", stealthStatusTmp);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(playerHud);
            }

            // ── Capture bar ──
            var captureRoot = FindOrCreateChild(safeArea, "CaptureBarRoot", layer);
            SetTopCenter(captureRoot, 360f, 42f, new Vector2(0f, -186f));
            captureRoot.SetActive(false);
            var captureBgImg = GetOrAdd<Image>(captureRoot);
            captureBgImg.sprite = _sGlassCard; captureBgImg.type = Image.Type.Sliced;
            captureBgImg.color = ColDarkGlass; captureBgImg.raycastTarget = false;
            EditorUtility.SetDirty(captureBgImg);

            var captureFillImg = FindOrCreateImage(captureRoot.transform, "CaptureBarFill", layer);
            StyleBar(captureFillImg, ColEmerald, layer);
            captureFillImg.rectTransform.anchorMin = new Vector2(0f, 0f);
            captureFillImg.rectTransform.anchorMax = new Vector2(1f, 1f);
            captureFillImg.rectTransform.offsetMin = new Vector2(4f, 4f);
            captureFillImg.rectTransform.offsetMax = new Vector2(-4f,-4f);

            var captureStatusTmp = FindOrCreateTmp(captureRoot.transform, "CaptureStatusText", layer);
            StyleText(captureStatusTmp, 15, FontStyles.Bold, ColIconWhite, TextAlignmentOptions.Center);
            FillParent(captureStatusTmp.rectTransform);

            if (missionHud != null)
            {
                var so = new SerializedObject(missionHud);
                SetSerializedRef(so, "captureBarRoot",    captureRoot.GetComponent<RectTransform>() ?? captureRoot.AddComponent<RectTransform>());
                SetSerializedRef(so, "captureBarFill",    captureFillImg);
                SetSerializedRef(so, "captureStatusText", captureStatusTmp);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(missionHud);
            }
        }

        // ─────────────────────────────────────────────────────────────
        //  2.5 Settings button + frosted modal
        // ─────────────────────────────────────────────────────────────
        static void ApplySettingsButton(RectTransform safeArea, SettingsPanelController settingsCtrl, MissionHudController missionHud, int layer)
        {
            var openBtnGo = FindGoInChildren(safeArea, "SettingsOpenButton");
            if (openBtnGo == null) openBtnGo = FindGoInChildren(safeArea, "PauseButton");
            if (openBtnGo == null)
            {
                openBtnGo = CreateRoundButton("SettingsOpenButton", safeArea, 74f, 74f, Vector2.zero, ColActionGlass, ColActionPressed, layer, bottomRight: false);
            }

            var openBtnRt = openBtnGo.GetComponent<RectTransform>();
            openBtnRt.anchorMin        = new Vector2(1f, 1f);
            openBtnRt.anchorMax        = new Vector2(1f, 1f);
            openBtnRt.pivot            = new Vector2(0.5f, 0.5f);
            openBtnRt.sizeDelta        = new Vector2(74f, 74f);
            openBtnRt.anchoredPosition = new Vector2(-54f, -54f);
            var openImg = openBtnGo.GetComponent<Image>();
            if (openImg) { openImg.sprite = _sCircleRing; openImg.color = ColActionGlass; EditorUtility.SetDirty(openImg); }
            EnsureIcon(openBtnGo, _sIconGear, 36f, layer);

            if (settingsCtrl != null)
            {
                var topMenu = FindGoInChildren(safeArea, "TopMenuButton");
                if (topMenu != null && topMenu != openBtnGo) { topMenu.SetActive(false); EditorUtility.SetDirty(topMenu); }

                if (missionHud != null)
                {
                    var so = new SerializedObject(missionHud);
                    var topMenuProp = so.FindProperty("topMenuButton");
                    if (topMenuProp != null && topMenuProp.objectReferenceValue != null)
                    {
                        var tmb = topMenuProp.objectReferenceValue as GameObject;
                        if (tmb == null)
                        {
                            var tmcomp = topMenuProp.objectReferenceValue as Component;
                            if (tmcomp) tmb = tmcomp.gameObject;
                        }
                        if (tmb != null && tmb != openBtnGo) { tmb.SetActive(false); EditorUtility.SetDirty(tmb); }
                    }
                }
            }

            if (settingsCtrl == null) return;

            // ── Settings panel modal ──
            var panelProp = new SerializedObject(settingsCtrl).FindProperty("panelRoot");
            GameObject panelGo = panelProp?.objectReferenceValue as GameObject;
            if (panelGo == null)
            {
                panelGo = FindGoInChildren(safeArea, "SettingsPanel");
                if (panelGo == null)
                    panelGo = FindGoInChildren(safeArea, "PausePanel");
            }
            if (panelGo == null)
            {
                panelGo = CreateGo("SettingsPanel", safeArea, layer);
                SetAnchored(panelGo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(660f, 540f), Vector2.zero);
            }
            else
            {
                var prt = panelGo.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.5f, 0.5f); prt.anchorMax = new Vector2(0.5f, 0.5f);
                prt.pivot = new Vector2(0.5f, 0.5f); prt.sizeDelta = new Vector2(660f, 540f);
                prt.anchoredPosition = Vector2.zero;
            }

            var panelImg = GetOrAdd<Image>(panelGo);
            panelImg.sprite = _sGlassCard; panelImg.type = Image.Type.Sliced;
            panelImg.color = new Color(0.05f, 0.07f, 0.12f, 0.94f); panelImg.raycastTarget = true;
            EditorUtility.SetDirty(panelImg);

            // ── Disable/remove legacy floating text elements that cause overlap ──
            DisableLegacySettingsPanelElements(panelGo);

            // ── Ensure a clean VerticalLayoutGroup for the button rows ──
            EnsureSettingsPanelLayout(panelGo, layer);

            // Title
            var titleTmp = FindOrCreateTmp(panelGo.transform, "SettingsPanelTitle", layer);
            StyleText(titleTmp, 22, FontStyles.Bold, ColAmber, TextAlignmentOptions.Center);
            titleTmp.text = "DURAKLAT / AYARLAR";
            titleTmp.rectTransform.anchorMin = new Vector2(0f, 1f); titleTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
            titleTmp.rectTransform.pivot = new Vector2(0.5f, 1f);
            titleTmp.rectTransform.offsetMin = new Vector2(16f, -72f); titleTmp.rectTransform.offsetMax = new Vector2(-16f, -16f);

            // Sensitivity slider
            var sliderGo = FindOrCreateChild(panelGo.transform.gameObject, "SensitivitySlider", layer);
            sliderGo.transform.SetParent(panelGo.transform, false);
            var sliderRt = sliderGo.GetComponent<RectTransform>();
            sliderRt.anchorMin = new Vector2(0.05f, 1f); sliderRt.anchorMax = new Vector2(0.95f, 1f);
            sliderRt.pivot = new Vector2(0.5f, 1f);
            sliderRt.sizeDelta = new Vector2(0f, 36f);
            sliderRt.anchoredPosition = new Vector2(0f, -92f);
            var slider = GetOrAdd<Slider>(sliderGo);
            slider.minValue = 0.1f; slider.maxValue = 2f; slider.value = 1f;
            SetupSliderVisuals(slider, sliderGo, layer);
            EditorUtility.SetDirty(slider);

            var sensValueTmp = FindOrCreateTmp(panelGo.transform, "SensitivityValueText", layer);
            StyleText(sensValueTmp, 16, FontStyles.Normal, ColIconWhite, TextAlignmentOptions.Center);
            sensValueTmp.text = "1.0";
            sensValueTmp.rectTransform.anchorMin = new Vector2(0.75f, 1f); sensValueTmp.rectTransform.anchorMax = new Vector2(0.95f, 1f);
            sensValueTmp.rectTransform.pivot = new Vector2(0.5f, 1f);
            sensValueTmp.rectTransform.offsetMin = new Vector2(0f, -130f); sensValueTmp.rectTransform.offsetMax = new Vector2(0f, -100f);

            // ── Toggle buttons: value text lives INSIDE the button, not floating outside ──
            Button aimAssistBtn = BuildSettingsToggleButton(panelGo.transform, "AimAssistButton", "AİM ASİST", "AÇIK", layer, new Vector2(0f, -152f));
            Button sfxBtn       = BuildSettingsToggleButton(panelGo.transform, "SfxButton",       "SES",       "AÇIK", layer, new Vector2(0f, -208f));
            Button musicBtn     = BuildSettingsToggleButton(panelGo.transform, "MusicButton",     "MÜZİK",     "AÇIK", layer, new Vector2(0f, -256f));

            // Retrieve the value TMP_Texts from inside the buttons for wiring
            var aimAssistValTmp = GetButtonValueText(aimAssistBtn);
            var sfxValTmp       = GetButtonValueText(sfxBtn);
            var musicValTmp     = GetButtonValueText(musicBtn);

            // Action buttons
            Button restartBtn  = FindOrCreateModalButton(panelGo.transform, "RestartMissionButton", "YENİDEN BAŞLAT", layer, new Vector2(-136f, -314f));
            Button mainMenuBtn = FindOrCreateModalButton(panelGo.transform, "MainMenuNavButton",     "ANA MENÜ",       layer, new Vector2( 136f, -314f));
            Button resetBtn    = FindOrCreateModalButton(panelGo.transform, "ResetButton",           "SIFIRLA",        layer, new Vector2(-136f, -370f));
            Button closeBtn    = FindOrCreateModalButton(panelGo.transform, "CloseButton",           "DEVAM ET",       layer, new Vector2( 136f, -370f));

            ColorModalButton(restartBtn, ColAmber);
            ColorModalButton(mainMenuBtn, ColActionGlass);
            ColorModalButton(resetBtn,   ColActionGlass);
            ColorModalButton(closeBtn,   ColEmerald);

            var settingsSO = new SerializedObject(settingsCtrl);
            SetSerializedRef(settingsSO, "panelRoot",             panelGo);
            SetSerializedRef(settingsSO, "sensitivitySlider",     slider);
            SetSerializedRef(settingsSO, "sensitivityValueText",  sensValueTmp);
            SetSerializedRef(settingsSO, "openButton",            openBtnGo.GetComponent<Button>() ?? openBtnGo.AddComponent<Button>());
            SetSerializedRef(settingsSO, "closeButton",           closeBtn);
            SetSerializedRef(settingsSO, "resetButton",           resetBtn);
            SetSerializedRef(settingsSO, "sfxButton",             sfxBtn);
            SetSerializedRef(settingsSO, "sfxValueText",          sfxValTmp);
            SetSerializedRef(settingsSO, "musicButton",           musicBtn);
            SetSerializedRef(settingsSO, "musicValueText",        musicValTmp);
            SetSerializedRef(settingsSO, "aimAssistButton",       aimAssistBtn);
            SetSerializedRef(settingsSO, "aimAssistValueText",    aimAssistValTmp);
            SetSerializedRef(settingsSO, "restartMissionButton",  restartBtn);
            SetSerializedRef(settingsSO, "mainMenuNavButton",     mainMenuBtn);
            settingsSO.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settingsCtrl);

            EnsureOpenButtonListener(openBtnGo.GetComponent<Button>() ?? openBtnGo.AddComponent<Button>(), panelGo);
            EnsureCloseButtonListener(closeBtn, panelGo);

            panelGo.SetActive(false);
        }

        // ─────────────────────────────────────────────────────────────
        //  2.6 Center crosshair + hitmarker + damage indicator + kill banner
        // ─────────────────────────────────────────────────────────────
        static void ApplyCenterHud(RectTransform safeArea, PlayerHudController playerHud, int layer)
        {
            if (playerHud == null) return;

            var crossRoot = FindGoInChildren(safeArea, "CrosshairRoot");
            if (crossRoot == null)
            {
                crossRoot = CreateGo("CrosshairRoot", safeArea, layer);
                SetCentered(crossRoot, 100f, 100f, Vector2.zero);
            }

            List<string> tickNames = new List<string> { "TickTop", "TickBottom", "TickLeft", "TickRight" };
            var toRemove = new List<Transform>();
            foreach (Transform ch in crossRoot.transform)
                if (!tickNames.Contains(ch.name) && ch.name != "CenterDot") toRemove.Add(ch);
            foreach (var r in toRemove)
            {
                if (Application.isPlaying) Object.Destroy(r.gameObject);
                else Object.DestroyImmediate(r.gameObject);
            }

            var ticks = new Image[4];
            ticks[0] = EnsureTick(crossRoot.transform, "TickTop",    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(2f, 10f), new Vector2(0f, 0f),   layer);
            ticks[1] = EnsureTick(crossRoot.transform, "TickBottom", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(2f, 10f), new Vector2(0f, 0f),   layer);
            ticks[2] = EnsureTick(crossRoot.transform, "TickLeft",   new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 2f), new Vector2(0f, 0f),   layer);
            ticks[3] = EnsureTick(crossRoot.transform, "TickRight",  new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(10f, 2f), new Vector2(0f, 0f),   layer);

            var dotGo = FindOrCreateChild(crossRoot, "CenterDot", layer);
            SetCentered(dotGo, 6f, 6f, Vector2.zero);
            var dotImg = GetOrAdd<Image>(dotGo);
            dotImg.sprite = _sCircleSolid; dotImg.color = ColIconWhite; dotImg.raycastTarget = false;
            EditorUtility.SetDirty(dotImg);

            var pso = new SerializedObject(playerHud);
            SetSerializedRef(pso, "crosshairRoot", crossRoot.GetComponent<RectTransform>() ?? crossRoot.AddComponent<RectTransform>());
            var ticksArrProp = pso.FindProperty("crosshairTicks");
            if (ticksArrProp != null)
            {
                ticksArrProp.arraySize = 4;
                for (int i = 0; i < 4; i++)
                    ticksArrProp.GetArrayElementAtIndex(i).objectReferenceValue = ticks[i];
            }
            pso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(playerHud);

            // ── Hitmarker ──
            var hitmarkerGo = FindGoInChildren(safeArea, "HitmarkerGraphic");
            if (hitmarkerGo == null) hitmarkerGo = FindGoInChildren(crossRoot.transform, "HitmarkerGraphic");
            if (hitmarkerGo == null) hitmarkerGo = CreateGo("HitmarkerGraphic", safeArea, layer);
            SetCentered(hitmarkerGo, 40f, 40f, Vector2.zero);
            var hitImg = GetOrAdd<Image>(hitmarkerGo);
            hitImg.sprite = _sHitmarker; hitImg.color = new Color(1f, 0.3f, 0.3f, 1f); hitImg.raycastTarget = false;
            EditorUtility.SetDirty(hitImg);
            var hitPso = new SerializedObject(playerHud);
            SetSerializedRef(hitPso, "hitmarkerGraphic", hitImg);
            hitPso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(playerHud);

            // ── Directional damage indicator ──
            var ddGo = FindOrCreateChild(safeArea, "DirectionalDamageIndicator", layer);
            SetCentered(ddGo, 220f, 220f, Vector2.zero);
            var ddCg = GetOrAdd<CanvasGroup>(ddGo);
            ddCg.alpha = 0f;
            var arcGo = FindOrCreateChild(ddGo, "DamageArc", layer);
            var arcRt = arcGo.GetComponent<RectTransform>();
            arcRt.anchorMin = new Vector2(0.5f, 1f); arcRt.anchorMax = new Vector2(0.5f, 1f);
            arcRt.pivot = new Vector2(0.5f, 1f); arcRt.sizeDelta = new Vector2(90f, 36f); arcRt.anchoredPosition = Vector2.zero;
            var arcImg = GetOrAdd<Image>(arcGo);
            arcImg.sprite = _sDamageArc; arcImg.color = new Color(0.9f, 0.1f, 0.1f, 1f); arcImg.raycastTarget = false;
            EditorUtility.SetDirty(arcImg);
            EditorUtility.SetDirty(ddGo);

            var ddPso = new SerializedObject(playerHud);
            SetSerializedRef(ddPso, "directionalDamageIndicator", arcRt);
            SetSerializedRef(ddPso, "directionalDamageGroup",    ddCg);
            ddPso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(playerHud);

            // ── Kill confirm banner ──
            var killGo = FindOrCreateChild(safeArea, "KillConfirmBanner", layer);
            SetCentered(killGo, 320f, 34f, new Vector2(0f, -78f));
            var killCg = GetOrAdd<CanvasGroup>(killGo);
            killCg.alpha = 0f;
            var killTmp = FindOrCreateTmp(killGo.transform, "KillConfirmText", layer);
            StyleText(killTmp, 18, FontStyles.Bold, ColAmber, TextAlignmentOptions.Center);
            killTmp.text = "DÜŞMAN ÖLDÜRÜLDÜ";
            FillParent(killTmp.rectTransform);
            EditorUtility.SetDirty(killGo);

            var killPso = new SerializedObject(playerHud);
            SetSerializedRef(killPso, "killConfirmText",  killTmp);
            SetSerializedRef(killPso, "killConfirmGroup", killCg);
            killPso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(playerHud);
        }

        // ─────────────────────────────────────────────────────────────
        //  2.7 Result panel polish
        // ─────────────────────────────────────────────────────────────
        static void ApplyResultPanel(MissionHudController missionHud, int layer)
        {
            if (missionHud == null) return;

            var so = new SerializedObject(missionHud);
            var resultProp = so.FindProperty("resultPanel");
            if (resultProp == null || resultProp.objectReferenceValue == null) return;

            var resultPanelGo = resultProp.objectReferenceValue as GameObject;
            if (resultPanelGo == null)
            {
                var comp = resultProp.objectReferenceValue as Component;
                if (comp) resultPanelGo = comp.gameObject;
            }
            if (resultPanelGo == null) return;

            var panelImg = GetOrAdd<Image>(resultPanelGo);
            panelImg.sprite = _sGlassCard; panelImg.type = Image.Type.Sliced;
            panelImg.color = new Color(0.04f, 0.06f, 0.10f, 0.95f);
            EditorUtility.SetDirty(panelImg);

            var titleTmp = GetOrCreateTmpInChildren(resultPanelGo.transform, "ResultTitle", layer);
            StyleText(titleTmp, 32, FontStyles.Bold, ColAmber, TextAlignmentOptions.Center);
            titleTmp.rectTransform.anchorMin = new Vector2(0f, 1f); titleTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
            titleTmp.rectTransform.pivot = new Vector2(0.5f, 1f);
            titleTmp.rectTransform.offsetMin = new Vector2(16f, -80f); titleTmp.rectTransform.offsetMax = new Vector2(-16f, -16f);

            var reasonTmp = GetOrCreateTmpInChildren(resultPanelGo.transform, "ResultReason", layer);
            StyleText(reasonTmp, 20, FontStyles.Normal, ColIconWhite, TextAlignmentOptions.Center);
            reasonTmp.rectTransform.anchorMin = new Vector2(0f, 1f); reasonTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
            reasonTmp.rectTransform.pivot = new Vector2(0.5f, 1f);
            reasonTmp.rectTransform.offsetMin = new Vector2(16f, -130f); reasonTmp.rectTransform.offsetMax = new Vector2(-16f, -86f);

            // Three-button row, bottom-anchored on the 920x440 result card:
            // Restart | Main Menu | Next Level. Keep in sync with VisualUpgradeBuilder.StyleMenuButton.
            StyleResultButton(resultPanelGo.transform, "RestartButton",  "YENİDEN BAŞLAT", ColAmber,     layer, new Vector2(-272f, -112f));
            StyleResultButton(resultPanelGo.transform, "MainMenuButton", "ANA MENÜ",        ColDarkGlass, layer, new Vector2(   0f, -112f));
            StyleResultButton(resultPanelGo.transform, "NextLevelButton", "SONRAKİ BÖLÜM",  new Color(0.16f, 0.62f, 0.30f), layer, new Vector2(272f, -112f));

            EditorUtility.SetDirty(resultPanelGo);
        }

        // ═════════════════════════════════════════════════════════════
        //  Settings panel helpers
        // ═════════════════════════════════════════════════════════════

        // Disable legacy floating text children that overlap the new button layout.
        static void DisableLegacySettingsPanelElements(GameObject panelGo)
        {
            string[] legacyNames = { "Title", "SensitivityLabel", "SensitivityValue", "Hint" };
            foreach (string n in legacyNames)
                SetChildInactive(panelGo.transform, n);
        }

        // Ensure the SettingsPanel has a clean content area with a VerticalLayoutGroup
        // so buttons cannot overlap. The VLG is placed on a "ButtonsContainer" child,
        // leaving room for the title and sensitivity slider above.
        static void EnsureSettingsPanelLayout(GameObject panelGo, int layer)
        {
            // We use explicit anchor-based positioning for all rows instead of a
            // runtime VerticalLayoutGroup (which would fight the editor-set positions).
            // Nothing to build here beyond what BuildSettingsToggleButton already does;
            // the method exists so future layout changes are centralised.
        }

        // Build (or rebuild) a two-column toggle button whose right half shows the value.
        // SfxValueText / MusicValueText / AimAssistValueText are the Label-named child
        // "ValueText" INSIDE the button, not floating siblings.
        static Button BuildSettingsToggleButton(Transform parent, string name, string labelText, string valueText, int layer, Vector2 anchoredPos)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : CreateGo(name, parent, layer);

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.05f, 1f);
            rt.anchorMax = new Vector2(0.95f, 1f);
            rt.pivot     = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, 44f);
            rt.anchoredPosition = anchoredPos;

            var img = GetOrAdd<Image>(go);
            img.sprite = _sGlassCard; img.type = Image.Type.Sliced; img.color = ColActionGlass;
            EditorUtility.SetDirty(img);

            var btn = GetOrAdd<Button>(go);
            btn.targetGraphic = img;
            var cs = btn.colors;
            cs.normalColor   = ColActionGlass;
            cs.pressedColor  = ColActionPressed;
            btn.colors = cs;
            EditorUtility.SetDirty(btn);

            // Left label
            var lblTmp = FindOrCreateTmp(go.transform, "Label", layer);
            StyleText(lblTmp, 15, FontStyles.Bold, ColIconWhite, TextAlignmentOptions.MidlineLeft);
            lblTmp.text = labelText;
            lblTmp.rectTransform.anchorMin = new Vector2(0f, 0f);
            lblTmp.rectTransform.anchorMax = new Vector2(0.6f, 1f);
            lblTmp.rectTransform.offsetMin = new Vector2(14f, 0f);
            lblTmp.rectTransform.offsetMax = new Vector2(0f,  0f);
            // Ensure the label is active inside the button
            lblTmp.gameObject.SetActive(true);
            EditorUtility.SetDirty(lblTmp.gameObject);

            // Right value text
            var valTmp = FindOrCreateTmp(go.transform, "ValueText", layer);
            StyleText(valTmp, 15, FontStyles.Normal, ColSubLabel, TextAlignmentOptions.MidlineRight);
            valTmp.text = valueText;
            valTmp.rectTransform.anchorMin = new Vector2(0.6f, 0f);
            valTmp.rectTransform.anchorMax = new Vector2(1f,   1f);
            valTmp.rectTransform.offsetMin = new Vector2(0f,   0f);
            valTmp.rectTransform.offsetMax = new Vector2(-14f, 0f);
            valTmp.gameObject.SetActive(true);
            EditorUtility.SetDirty(valTmp.gameObject);

            return btn;
        }

        // Returns the "ValueText" TMP_Text child from inside a settings toggle button.
        static TMP_Text GetButtonValueText(Button btn)
        {
            if (btn == null) return null;
            Transform vt = btn.transform.Find("ValueText");
            if (vt != null) return vt.GetComponent<TMP_Text>();
            return null;
        }

        // ═════════════════════════════════════════════════════════════
        //  Helpers – UI construction
        // ═════════════════════════════════════════════════════════════

        static GameObject CreateGo(string name, Transform parent, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            return go;
        }

        static void SetAnchored(GameObject go, Vector2 ancMin, Vector2 ancMax, Vector2 pivot, Vector2 size, Vector2 pos)
        {
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = ancMin; rt.anchorMax = ancMax; rt.pivot = pivot;
            rt.sizeDelta = size; rt.anchoredPosition = pos;
        }

        static void SetCentered(GameObject go, float w, float h, Vector2 offset)
        {
            SetAnchored(go, new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f), new Vector2(w,h), offset);
        }

        static void SetTopCenter(GameObject go, float w, float h, Vector2 pos)
        {
            SetAnchored(go, new Vector2(0.5f,1f), new Vector2(0.5f,1f), new Vector2(0.5f,1f), new Vector2(w,h), pos);
        }

        static void FillParent(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c ? c : go.AddComponent<T>();
        }

        static void StyleText(TMP_Text t, int size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            t.fontSize    = size;
            t.fontStyle   = style;
            t.color       = color;
            t.alignment   = align;
            t.raycastTarget = false;
            EditorUtility.SetDirty(t);
        }

        static void StyleBar(Image img, Color color, int layer)
        {
            img.sprite = null; img.color = color; img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal; img.fillAmount = 1f;
            img.raycastTarget = false;
            EditorUtility.SetDirty(img);
        }

        static TMP_Text FindOrCreateTmp(Transform parent, string name, int layer)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                var t = existing.GetComponent<TMP_Text>();
                if (t) return t;
                return existing.gameObject.AddComponent<TextMeshProUGUI>();
            }
            var go = CreateGo(name, parent, layer);
            return go.AddComponent<TextMeshProUGUI>();
        }

        static TMP_Text GetOrCreateTmpInChildren(Transform parent, string name, int layer)
        {
            var found = parent.Find(name);
            if (found)
            {
                var t = found.GetComponent<TMP_Text>();
                if (t) return t;
                return found.gameObject.AddComponent<TextMeshProUGUI>();
            }
            return FindOrCreateTmp(parent, name, layer);
        }

        static Image FindOrCreateImage(Transform parent, string name, int layer)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                var img = existing.GetComponent<Image>();
                if (img) return img;
                return existing.gameObject.AddComponent<Image>();
            }
            var go = CreateGo(name, parent, layer);
            return go.AddComponent<Image>();
        }

        static GameObject FindOrCreateChild(GameObject parent, string name, int layer) =>
            FindOrCreateChild(parent.transform, name, layer);

        static GameObject FindOrCreateChild(Transform parent, string name, int layer)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return existing.gameObject;
            return CreateGo(name, parent, layer);
        }

        static Image EnsureTick(Transform parent, string name, Vector2 ancMin, Vector2 ancMax, Vector2 pivot, Vector2 size, Vector2 pos, int layer)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : CreateGo(name, parent, layer);
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = ancMin; rt.anchorMax = ancMax; rt.pivot = pivot;
            rt.sizeDelta = size; rt.anchoredPosition = pos;
            var img = GetOrAdd<Image>(go);
            img.color = ColIconWhite; img.raycastTarget = false;
            EditorUtility.SetDirty(img);
            return img;
        }

        static void EnsureIcon(GameObject parent, Sprite sprite, float size, int layer)
        {
            Transform existing = parent.transform.Find("Icon");
            GameObject iconGo = existing != null ? existing.gameObject : CreateGo("Icon", parent.transform, layer);
            SetCentered(iconGo, size, size, Vector2.zero);
            var img = GetOrAdd<Image>(iconGo);
            img.sprite = sprite; img.preserveAspect = true; img.raycastTarget = false;
            img.color = ColIconWhite;
            EditorUtility.SetDirty(img);
        }

        static GameObject CreateRoundButton(string name, Transform parent, float w, float h, Vector2 pos, Color normalCol, Color pressedCol, int layer, bool bottomRight)
        {
            var go = CreateGo(name, parent, layer);
            var rt = go.GetComponent<RectTransform>();
            if (bottomRight)
            {
                rt.anchorMin = new Vector2(1f, 0f); rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
            }
            rt.sizeDelta = new Vector2(w, h); rt.anchoredPosition = pos;

            var img = go.AddComponent<Image>();
            img.sprite = _sCircleRing; img.type = Image.Type.Simple; img.color = normalCol;

            var btn = go.AddComponent<Button>();
            var cs  = btn.colors;
            cs.normalColor      = normalCol;
            cs.pressedColor     = pressedCol;
            cs.highlightedColor = normalCol;
            btn.colors = cs;
            btn.targetGraphic = img;
            EditorUtility.SetDirty(btn);

            var tb = go.AddComponent<TouchButton>();
            var tbSO = new SerializedObject(tb);
            var normProp = tbSO.FindProperty("normalColor");   if (normProp != null) normProp.colorValue  = normalCol;
            var presProp = tbSO.FindProperty("pressedColor");  if (presProp != null) presProp.colorValue  = pressedCol;
            var tgProp   = tbSO.FindProperty("targetGraphic"); if (tgProp   != null) tgProp.objectReferenceValue = img;
            tbSO.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tb);
            return go;
        }

        static void StyleActionButton(GameObject go, float w, float h, Vector2 pos, Color normalCol, Color pressedCol, Sprite icon, float iconSize, string labelText, int layer, bool bottomRight)
        {
            if (go == null) return;
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            if (bottomRight)
            {
                rt.anchorMin = new Vector2(1f, 0f); rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
            }
            rt.sizeDelta = new Vector2(w, h); rt.anchoredPosition = pos;

            var img = GetOrAdd<Image>(go);
            img.sprite = _sCircleRing; img.type = Image.Type.Simple; img.color = normalCol;
            EditorUtility.SetDirty(img);

            var tb = go.GetComponent<TouchButton>();
            if (tb != null)
            {
                var tbSO = new SerializedObject(tb);
                var normProp = tbSO.FindProperty("normalColor");   if (normProp != null) normProp.colorValue  = normalCol;
                var presProp = tbSO.FindProperty("pressedColor");  if (presProp != null) presProp.colorValue  = pressedCol;
                var tgProp   = tbSO.FindProperty("targetGraphic"); if (tgProp   != null) tgProp.objectReferenceValue = img;
                tbSO.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tb);
            }

            if (icon != null) EnsureIcon(go, icon, iconSize, layer);

            if (!string.IsNullOrEmpty(labelText))
            {
                // Sub-label is intentional (DetonateButton / InteractButton): create or update it, keep it active.
                var labelTmp = FindOrCreateTmp(go.transform, "Label", layer);
                StyleText(labelTmp, 11, FontStyles.Bold, ColSubLabel, TextAlignmentOptions.Bottom);
                labelTmp.text = labelText;
                labelTmp.rectTransform.anchorMin = new Vector2(0f, 0f);
                labelTmp.rectTransform.anchorMax = new Vector2(1f, 0.4f);
                labelTmp.rectTransform.offsetMin = new Vector2(2f, 2f);
                labelTmp.rectTransform.offsetMax = new Vector2(-2f, 0f);
                labelTmp.gameObject.SetActive(true);
                EditorUtility.SetDirty(labelTmp.gameObject);
            }
            else
            {
                // Icon-only button: disable any existing Label child.
                Transform existingLabel = go.transform.Find("Label");
                if (existingLabel != null)
                {
                    existingLabel.gameObject.SetActive(false);
                    EditorUtility.SetDirty(existingLabel.gameObject);
                }
            }

            EditorUtility.SetDirty(go);
        }

        static GameObject FindButtonInChildren(Transform root, string name)
        {
            if (root == null) return null;
            var found = root.Find(name);
            if (found) return found.gameObject;
            foreach (Transform child in root)
            {
                var result = FindGoInChildren(child, name);
                if (result) return result;
            }
            return null;
        }

        static GameObject FindGoInChildren(Transform root, string name)
        {
            if (root == null) return null;
            var found = root.Find(name);
            if (found) return found.gameObject;
            foreach (Transform child in root)
            {
                var result = FindGoInChildren(child, name);
                if (result) return result;
            }
            return null;
        }

        static GameObject FindGoInChildren(RectTransform root, string name) =>
            root != null ? FindGoInChildren(root as Transform, name) : null;

        static void HideChildIfExists(Transform parent, string name)
        {
            if (parent == null) return;
            var t = parent.Find(name);
            if (t != null) { t.gameObject.SetActive(false); EditorUtility.SetDirty(t.gameObject); }
        }

        static void HideChildIfExists(RectTransform parent, string name) =>
            HideChildIfExists(parent as Transform, name);

        // Disable a direct child by name (non-recursive); safe if not found.
        static void SetChildInactive(Transform parent, string name)
        {
            if (parent == null) return;
            Transform child = parent.Find(name);
            if (child != null)
            {
                child.gameObject.SetActive(false);
                EditorUtility.SetDirty(child.gameObject);
            }
        }

        // Destroy all but the first child with the given name so exactly one remains.
        static void DestroyDuplicateChildren(Transform parent, string name)
        {
            if (parent == null) return;
            bool foundFirst = false;
            var toDestroy = new List<Transform>();
            foreach (Transform child in parent)
            {
                if (child.name != name) continue;
                if (!foundFirst) { foundFirst = true; continue; }
                toDestroy.Add(child);
            }
            foreach (Transform t in toDestroy)
                Object.DestroyImmediate(t.gameObject);
        }

        static void SetupSliderVisuals(Slider slider, GameObject sliderGo, int layer)
        {
            if (!sliderGo.transform.Find("Background"))
            {
                var bgGo = CreateGo("Background", sliderGo.transform, layer);
                SetAnchored(bgGo, new Vector2(0f,0.25f), new Vector2(1f,0.75f), new Vector2(0.5f,0.5f), Vector2.zero, Vector2.zero);
                var bgImg = bgGo.AddComponent<Image>();
                bgImg.color = new Color(0.1f,0.1f,0.15f,0.8f);
                slider.targetGraphic = bgImg;
            }
            if (!sliderGo.transform.Find("Fill Area"))
            {
                var fillAreaGo = CreateGo("Fill Area", sliderGo.transform, layer);
                SetAnchored(fillAreaGo, new Vector2(0f,0.25f), new Vector2(1f,0.75f), new Vector2(0.5f,0.5f), new Vector2(-20f,0f), new Vector2(-5f,0f));
                var fillGo = CreateGo("Fill", fillAreaGo.transform, layer);
                SetAnchored(fillGo, Vector2.zero, Vector2.one, new Vector2(0.5f,0.5f), new Vector2(10f,0f), Vector2.zero);
                var fillImg = fillGo.AddComponent<Image>();
                fillImg.color = ColAmber;
                slider.fillRect = fillGo.GetComponent<RectTransform>();
                EditorUtility.SetDirty(slider);
            }
            if (!sliderGo.transform.Find("Handle Slide Area"))
            {
                var handleAreaGo = CreateGo("Handle Slide Area", sliderGo.transform, layer);
                SetAnchored(handleAreaGo, new Vector2(0f,0f), new Vector2(1f,1f), new Vector2(0.5f,0.5f), new Vector2(-20f,0f), Vector2.zero);
                var handleGo = CreateGo("Handle", handleAreaGo.transform, layer);
                SetAnchored(handleGo, new Vector2(0f,0.5f), new Vector2(0f,0.5f), new Vector2(0.5f,0.5f), new Vector2(20f,20f), Vector2.zero);
                var handleImg = handleGo.AddComponent<Image>();
                handleImg.sprite = _sCircleSolid;
                handleImg.color = ColIconWhite;
                slider.handleRect = handleGo.GetComponent<RectTransform>();
                EditorUtility.SetDirty(slider);
            }
        }

        static Button FindOrCreateModalButton(Transform parent, string name, string text, int layer, Vector2 pos)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : CreateGo(name, parent, layer);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(240f, 48f);
            rt.anchoredPosition = new Vector2(pos.x, pos.y + 260f);

            var img = GetOrAdd<Image>(go);
            img.sprite = _sGlassCard; img.type = Image.Type.Sliced; img.color = ColActionGlass;
            EditorUtility.SetDirty(img);

            var btn = GetOrAdd<Button>(go);
            btn.targetGraphic = img;
            var cs = btn.colors; cs.normalColor = ColActionGlass; cs.pressedColor = ColActionPressed; btn.colors = cs;
            EditorUtility.SetDirty(btn);

            var labelTmp = FindOrCreateTmp(go.transform, "Label", layer);
            StyleText(labelTmp, 15, FontStyles.Bold, ColIconWhite, TextAlignmentOptions.Center);
            labelTmp.text = text;
            FillParent(labelTmp.rectTransform);

            return btn;
        }

        static void ColorModalButton(Button btn, Color color)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img) { img.color = new Color(color.r, color.g, color.b, 0.72f); EditorUtility.SetDirty(img); }
            var cs = btn.colors; cs.normalColor = new Color(color.r, color.g, color.b, 0.72f);
            cs.pressedColor = color; btn.colors = cs; EditorUtility.SetDirty(btn);
        }

        static void StyleResultButton(Transform parent, string name, string text, Color color, int layer, Vector2 anchoredPos)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : CreateGo(name, parent, layer);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(244f, 74f);
            rt.anchoredPosition = anchoredPos;
            var img = GetOrAdd<Image>(go);
            img.sprite = _sGlassCard; img.type = Image.Type.Sliced;
            img.color = new Color(color.r, color.g, color.b, 0.94f);
            EditorUtility.SetDirty(img);
            var btn = GetOrAdd<Button>(go);
            btn.targetGraphic = img;
            var cs = btn.colors; cs.normalColor = Color.white; cs.highlightedColor = new Color(1.05f, 1.05f, 1.05f, 1f);
            cs.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f); cs.selectedColor = Color.white; cs.fadeDuration = 0.08f;
            btn.colors = cs; EditorUtility.SetDirty(btn);
            var labelTmp = FindOrCreateTmp(go.transform, "Label", layer);
            StyleText(labelTmp, 22, FontStyles.Bold, ColIconWhite, TextAlignmentOptions.Center);
            labelTmp.text = text;
            FillParent(labelTmp.rectTransform);
        }

        static void EnsureOpenButtonListener(Button openBtn, GameObject panel)
        {
            if (openBtn == null || panel == null) return;
            var persistentEvents = new SerializedObject(openBtn).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            if (persistentEvents == null) return;
            if (persistentEvents.arraySize == 0)
            {
                openBtn.onClick.AddListener(() => { if (panel) panel.SetActive(true); });
                EditorUtility.SetDirty(openBtn);
            }
        }

        static void EnsureCloseButtonListener(Button closeBtn, GameObject panel)
        {
            if (closeBtn == null || panel == null) return;
            var persistentEvents = new SerializedObject(closeBtn).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            if (persistentEvents == null) return;
            if (persistentEvents.arraySize == 0)
            {
                closeBtn.onClick.AddListener(() => { if (panel) panel.SetActive(false); });
                EditorUtility.SetDirty(closeBtn);
            }
        }

        static void ReparentIfFound(Component controller, string fieldName, Transform newParent)
        {
            var so = new SerializedObject(controller);
            var prop = so.FindProperty(fieldName);
            if (prop == null || prop.objectReferenceValue == null) return;
            var target = prop.objectReferenceValue as Component;
            if (target == null) return;
            if (target.transform.parent != newParent)
                target.transform.SetParent(newParent, false);
        }

        // ═════════════════════════════════════════════════════════════
        //  Helpers – scene searching
        // ═════════════════════════════════════════════════════════════

        static RectTransform FindAny<T>(Scene scene, string name) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = root.transform.Find(name);
                if (found) return found.GetComponent<RectTransform>() ?? found.gameObject.AddComponent<RectTransform>();
                var deep = FindInHierarchy(root.transform, name);
                if (deep) return deep.GetComponent<RectTransform>() ?? deep.gameObject.AddComponent<RectTransform>();
            }
            return null;
        }

        static Transform FindInHierarchy(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var r = FindInHierarchy(c, name);
                if (r) return r;
            }
            return null;
        }

        // Fix #5: use the two-parameter overload without FindObjectsSortMode to avoid the deprecated API warning.
        static T FindComponent<T>(Scene scene) where T : Component
        {
            var results = Object.FindObjectsByType<T>(FindObjectsInactive.Include);
            foreach (var r in results)
                if (r.gameObject.scene == scene) return r;
            return null;
        }

        // ═════════════════════════════════════════════════════════════
        //  Helpers – SerializedObject
        // ═════════════════════════════════════════════════════════════

        static void SetSerializedRef(SerializedObject so, string field, Object value)
        {
            var prop = so.FindProperty(field);
            if (prop != null)
                prop.objectReferenceValue = value;
        }
    }
}
