using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Generates the procedural art used by the visual polish pass:
    /// seamless desert sand, cracked asphalt with potholes, matching normal
    /// maps, road-wear decals, rounded UI sprites and the main-menu backdrop.
    /// All textures are written as real PNG assets so they survive builds.
    /// </summary>
    public static class ProceduralTextureFactory
    {
        public const string TextureDir = "Assets/_Game/Textures";
        public const string UiDir = "Assets/_Game/UI";
        public const string MaterialDir = "Assets/_Game/Materials";

        public const string SandAlbedoPath = TextureDir + "/DesertSand_Albedo.png";
        public const string SandNormalPath = TextureDir + "/DesertSand_Normal.png";
        public const string AsphaltAlbedoPath = TextureDir + "/Asphalt_Albedo.png";
        public const string AsphaltNormalPath = TextureDir + "/Asphalt_Normal.png";
        public const string PotholeDecalPath = TextureDir + "/Decal_Pothole.png";
        public const string CrackDecalPath = TextureDir + "/Decal_Crack.png";
        public const string TireTrackPath = TextureDir + "/Decal_TireTrack.png";

        public const string UiPillPath = UiDir + "/UI_Pill.png";
        public const string UiRoundedPath = UiDir + "/UI_Rounded.png";
        public const string UiCirclePath = UiDir + "/UI_Circle.png";
        public const string MenuBackgroundPath = UiDir + "/Menu_Background.png";

        public const string GroundMaterialPath = MaterialDir + "/Desert_Ground.mat";
        public const string RoadMaterialPath = MaterialDir + "/Convoy_Road.mat";
        public const string CenterLineMaterialPath = MaterialDir + "/Road_LineCenter.mat";
        public const string EdgeLineMaterialPath = MaterialDir + "/Road_LineEdge.mat";
        public const string PotholeMaterialPath = MaterialDir + "/Road_PotholeDecal.mat";
        public const string CrackMaterialPath = MaterialDir + "/Road_CrackDecal.mat";
        public const string TireMaterialPath = MaterialDir + "/Road_TireTrack.mat";
        public const string SkyboxMaterialPath = MaterialDir + "/Desert_Skybox.mat";

        private const int TexSize = 1024;

        public static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder(TextureDir))
                AssetDatabase.CreateFolder("Assets/_Game", "Textures");
            if (!AssetDatabase.IsValidFolder(UiDir))
                AssetDatabase.CreateFolder("Assets/_Game", "UI");
        }

        public static void GenerateAll()
        {
            EnsureFolders();

            GenerateSand();
            GenerateAsphalt();
            GeneratePotholeDecal();
            GenerateCrackDecal();
            GenerateTireTrackDecal();
            GenerateUiSprites();
            GenerateMenuBackground();

            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------
        // Sand
        // ------------------------------------------------------------------
        private static void GenerateSand()
        {
            float[] height = new float[TexSize * TexSize];
            Color32[] pixels = new Color32[TexSize * TexSize];
            var rnd = new System.Random(7811);

            for (int y = 0; y < TexSize; y++)
            {
                float v = y / (float)TexSize;
                for (int x = 0; x < TexSize; x++)
                {
                    float u = x / (float)TexSize;

                    float dunes = Fbm(u, v, 4, 5, 41);
                    float duneRipples = 0.5f + 0.5f * Mathf.Sin((u * 54f + dunes * 9f) * Mathf.PI * 2f);
                    float rippleMask = SmoothStep(0.34f, 0.72f, Fbm(u, v, 7, 3, 57));
                    float grains = Fbm(u, v, 96, 2, 73);

                    float h = dunes * 0.52f + duneRipples * 0.14f * rippleMask + grains * 0.34f;
                    height[y * TexSize + x] = h;

                    float warm = Mathf.Lerp(0.0f, 1.0f, Mathf.Clamp01(h * 1.15f));
                    Color sandDark = new Color(0.48f, 0.38f, 0.26f);
                    Color sandLight = new Color(0.80f, 0.70f, 0.52f);
                    Color c = Color.Lerp(sandDark, sandLight, warm);

                    // Occasional darker gravel and lighter quartz grains.
                    float speck = Hash(x, y, 911);
                    if (speck > 0.9955f)
                        c = Color.Lerp(c, new Color(0.28f, 0.23f, 0.18f), 0.75f);
                    else if (speck < 0.0028f)
                        c = Color.Lerp(c, new Color(0.94f, 0.87f, 0.72f), 0.65f);

                    c *= 0.94f + grains * 0.12f;
                    pixels[y * TexSize + x] = ToColor32(c);
                }
            }

            SaveRgba(SandAlbedoPath, TexSize, TexSize, pixels, repeat: true);
            SaveNormal(SandNormalPath, TexSize, height, 3.2f);
        }

        // ------------------------------------------------------------------
        // Asphalt with cracks and potholes
        // ------------------------------------------------------------------
        private static void GenerateAsphalt()
        {
            float[] height = new float[TexSize * TexSize];
            Color32[] pixels = new Color32[TexSize * TexSize];
            var rnd = new System.Random(22041);

            for (int y = 0; y < TexSize; y++)
            {
                float v = y / (float)TexSize;
                for (int x = 0; x < TexSize; x++)
                {
                    float u = x / (float)TexSize;
                    float broad = Fbm(u, v, 8, 5, 13);
                    float grain = Fbm(u, v, 128, 2, 29);
                    float value = 0.30f + broad * 0.10f + grain * 0.09f;

                    float speck = Hash(x, y, 503);
                    if (speck > 0.988f)
                        value += 0.16f;
                    else if (speck < 0.010f)
                        value -= 0.05f;

                    var c = new Color(value, value * 0.985f, value * 0.965f);
                    pixels[y * TexSize + x] = ToColor32(c);
                    height[y * TexSize + x] = value;
                }
            }

            // Tar patches (large, very subtle plates).
            for (int i = 0; i < 7; i++)
            {
                int cx = rnd.Next(0, TexSize);
                int cy = rnd.Next(0, TexSize);
                int rx = rnd.Next(50, 150);
                int ry = rnd.Next(30, 100);
                float angle = (float)rnd.NextDouble() * Mathf.PI;
                DrawWrappedEllipse(pixels, height, TexSize, cx, cy, rx, ry, angle,
                    new Color32(28, 28, 30, 255), 0.35f, -0.03f);
            }

            // Potholes in the tile itself (the important ones are decals).
            for (int i = 0; i < 4; i++)
            {
                int cx = rnd.Next(80, TexSize - 80);
                int cy = rnd.Next(80, TexSize - 80);
                int radius = rnd.Next(22, 48);
                DrawWrappedBlob(pixels, height, TexSize, cx, cy, radius, rnd,
                    new Color32(16, 15, 15, 255), -0.16f);
            }

            // Cracks: long random walks with branches.
            for (int i = 0; i < 16; i++)
            {
                float x = rnd.Next(0, TexSize);
                float y = rnd.Next(0, TexSize);
                float angle = (float)rnd.NextDouble() * Mathf.PI * 2f;
                DrawCrackWalk(pixels, height, TexSize, x, y, angle, rnd, 3, 0.10f);
            }

            SaveRgba(AsphaltAlbedoPath, TexSize, TexSize, pixels, repeat: true);
            SaveNormal(AsphaltNormalPath, TexSize, height, 2.2f);
        }

        private static void DrawCrackWalk(Color32[] pixels, float[] height, int size,
            float startX, float startY, float angle, System.Random rnd, int depth, float brightness)
        {
            int segments = rnd.Next(10, 24);
            float x = startX;
            float y = startY;
            float step = 7f;
            float width = 1.6f;

            for (int i = 0; i < segments; i++)
            {
                angle += ((float)rnd.NextDouble() - 0.5f) * 0.85f;
                x += Mathf.Cos(angle) * step;
                y += Mathf.Sin(angle) * step;
                width = Mathf.Max(0.7f, width - 0.035f);

                DrawWrappedDisc(pixels, height, size, x, y, width + 1.1f,
                    new Color(0.06f, 0.06f, 0.065f), 0.35f, -0.25f);
                DrawWrappedDisc(pixels, height, size, x, y, width,
                    new Color(brightness * 0.28f, brightness * 0.28f, brightness * 0.29f), 0.9f, -0.35f);

                if (depth > 0 && rnd.NextDouble() < 0.16)
                {
                    float branchAngle = angle + ((float)rnd.NextDouble() - 0.5f) * 1.6f;
                    DrawCrackWalk(pixels, height, size, x, y, branchAngle, rnd, depth - 1, brightness * 0.7f);
                }
            }
        }

        // ------------------------------------------------------------------
        // Road decals
        // ------------------------------------------------------------------
        private static void GeneratePotholeDecal()
        {
            const int size = 512;
            Color32[] pixels = new Color32[size * size];
            var rnd = new System.Random(90210);

            float cx = size * 0.5f;
            float cy = size * 0.5f;
            float baseRadius = size * 0.25f;

            // Pre-compute a periodic edge profile.
            float[] edge = new float[360];
            for (int i = 0; i < 360; i++)
            {
                float a = i * Mathf.Deg2Rad;
                edge[i] = baseRadius * (1f
                    + 0.16f * Mathf.Sin(a * 3f + 0.7f)
                    + 0.10f * Mathf.Sin(a * 7f + 2.1f)
                    + 0.06f * Mathf.Sin(a * 13f + 4.4f));
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx);
                    int idx = Mathf.RoundToInt(Mathf.Repeat(angle, Mathf.PI * 2f) / (Mathf.PI * 2f) * 359f);
                    float r = edge[idx];

                    float n = Fbm(x / (float)size, y / (float)size, 16, 3, 771);
                    r += (n - 0.5f) * 14f;

                    float alpha;
                    Color c;
                    if (dist < r - 5f)
                    {
                        float t = Mathf.Clamp01(dist / Mathf.Max(1f, r));
                        float shade = Mathf.Lerp(0.015f, 0.075f, n) + t * 0.05f;
                        c = new Color(shade, shade * 0.97f, shade * 0.94f);
                        alpha = 1f;
                    }
                    else if (dist < r + 7f)
                    {
                        float t = Mathf.InverseLerp(r - 5f, r + 7f, dist);
                        c = Color.Lerp(new Color(0.07f, 0.065f, 0.06f), new Color(0.42f, 0.40f, 0.36f), t);
                        alpha = 1f - t * 0.85f;
                    }
                    else
                    {
                        continue;
                    }

                    pixels[y * size + x] = ToColor32(c, alpha);
                }
            }

            // Radial cracks escaping the pothole.
            for (int i = 0; i < 9; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float x = cx + Mathf.Cos(a) * baseRadius * 0.9f;
                float y = cy + Mathf.Sin(a) * baseRadius * 0.9f;
                for (int s = 0; s < 12; s++)
                {
                    a += ((float)rnd.NextDouble() - 0.5f) * 0.6f;
                    x += Mathf.Cos(a) * 7f;
                    y += Mathf.Sin(a) * 7f;
                    DrawDecalLine(pixels, size, x, y, 1.4f, new Color(0.03f, 0.03f, 0.03f, 0.8f));
                }
            }

            SaveRgba(PotholeDecalPath, size, size, pixels, repeat: false, alpha: true);
        }

        private static void GenerateCrackDecal()
        {
            const int size = 512;
            Color32[] pixels = new Color32[size * size];
            var rnd = new System.Random(31337);

            for (int i = 0; i < 7; i++)
            {
                float x = size * 0.5f + (float)(rnd.NextDouble() - 0.5) * 260f;
                float y = size * 0.5f + (float)(rnd.NextDouble() - 0.5) * 260f;
                float angle = (float)rnd.NextDouble() * Mathf.PI * 2f;
                DrawDecalCrack(pixels, size, x, y, angle, rnd, 3);
            }

            SaveRgba(CrackDecalPath, size, size, pixels, repeat: false, alpha: true);
        }

        private static void DrawDecalCrack(Color32[] pixels, int size, float x, float y,
            float angle, System.Random rnd, int depth)
        {
            int segments = rnd.Next(8, 18);
            for (int i = 0; i < segments; i++)
            {
                angle += ((float)rnd.NextDouble() - 0.5f) * 0.9f;
                x += Mathf.Cos(angle) * 9f;
                y += Mathf.Sin(angle) * 9f;

                // Soft concrete edge then dark fissure.
                DrawDecalLine(pixels, size, x, y, 2.6f, new Color(0.55f, 0.52f, 0.47f, 0.28f));
                DrawDecalLine(pixels, size, x, y, 1.4f, new Color(0.02f, 0.02f, 0.02f, 0.85f));

                if (depth > 0 && rnd.NextDouble() < 0.18)
                {
                    DrawDecalCrack(pixels, size, x, y, angle + ((float)rnd.NextDouble() - 0.5f) * 1.7f,
                        rnd, depth - 1);
                }
            }
        }

        private static void DrawDecalLine(Color32[] pixels, int size, float cx, float cy, float radius, Color color)
        {
            int minX = Mathf.FloorToInt(cx - radius - 1f);
            int maxX = Mathf.CeilToInt(cx + radius + 1f);
            int minY = Mathf.FloorToInt(cy - radius - 1f);
            int maxY = Mathf.CeilToInt(cy + radius + 1f);

            for (int y = minY; y <= maxY; y++)
            {
                if (y < 0 || y >= size) continue;
                for (int x = minX; x <= maxX; x++)
                {
                    if (x < 0 || x >= size) continue;
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > radius) continue;

                    float coverage = Mathf.Clamp01(radius - dist + 0.5f);
                    int index = y * size + x;
                    Color32 dst = pixels[index];
                    float srcA = color.a * coverage;
                    float dstA = dst.a / 255f;
                    float outA = srcA + dstA * (1f - srcA);
                    if (outA <= 0f)
                        continue;

                    float r = (color.r * srcA + (dst.r / 255f) * dstA * (1f - srcA)) / outA;
                    float g = (color.g * srcA + (dst.g / 255f) * dstA * (1f - srcA)) / outA;
                    float b = (color.b * srcA + (dst.b / 255f) * dstA * (1f - srcA)) / outA;
                    pixels[index] = new Color32((byte)(r * 255f), (byte)(g * 255f), (byte)(b * 255f), (byte)(outA * 255f));
                }
            }
        }

        private static void GenerateTireTrackDecal()
        {
            const int size = 256;
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float d1 = Mathf.Abs(v - 0.33f);
                    float d2 = Mathf.Abs(v - 0.67f);
                    float band = Mathf.Min(d1, d2);
                    float alpha = Mathf.Clamp01(1f - band / 0.10f);
                    alpha *= 0.42f;

                    // tread blocks
                    float tread = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 26f));
                    alpha *= tread;
                    float grain = Fbm(u, v, 32, 2, 91);
                    alpha *= 0.7f + grain * 0.6f;

                    pixels[y * size + x] = new Color32(18, 17, 17, (byte)(Mathf.Clamp01(alpha) * 255f));
                }
            }

            SaveRgba(TireTrackPath, size, size, pixels, repeat: true, alpha: true);
        }

        // ------------------------------------------------------------------
        // UI
        // ------------------------------------------------------------------
        private static void GenerateUiSprites()
        {
            Color32[] pill = BuildRoundedRect(256, 96, 46f);
            SaveSprite(UiPillPath, 256, 96, pill, new Vector4(46f, 46f, 46f, 46f));

            Color32[] rounded = BuildRoundedRect(256, 256, 46f);
            SaveSprite(UiRoundedPath, 256, 256, rounded, new Vector4(46f, 46f, 46f, 46f));

            Color32[] circle = BuildCircle(256);
            SaveSprite(UiCirclePath, 256, 256, circle, Vector4.zero);
        }

        private static Color32[] BuildRoundedRect(int width, int height, float radius)
        {
            Color32[] pixels = new Color32[width * height];
            float halfW = width * 0.5f;
            float halfH = height * 0.5f;

            for (int y = 0; y < height; y++)
            {
                float py = y + 0.5f - halfH;
                float v = y / (float)(height - 1);
                for (int x = 0; x < width; x++)
                {
                    float px = x + 0.5f - halfW;
                    float qx = Mathf.Abs(px) - (halfW - radius);
                    float qy = Mathf.Abs(py) - (halfH - radius);
                    float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
                    float dist = outside + inside - radius;
                    float coverage = Mathf.Clamp01(0.5f - dist);

                    float shade = Mathf.Lerp(0.72f, 1f, v);
                    if (v > 0.82f)
                        shade = Mathf.Lerp(shade, 1.12f, (v - 0.82f) / 0.18f);

                    byte g = (byte)(Mathf.Clamp01(shade) * 255f);
                    pixels[y * width + x] = new Color32(g, g, g, (byte)(coverage * 255f));
                }
            }

            return pixels;
        }

        private static Color32[] BuildCircle(int size)
        {
            Color32[] pixels = new Color32[size * size];
            float center = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - center;
                    float dy = y + 0.5f - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float coverage = Mathf.Clamp01(center - dist - 0.5f);
                    float t = Mathf.Clamp01(dist / center);
                    float shade = Mathf.Lerp(1f, 0.72f, t);
                    byte g = (byte)(shade * 255f);
                    pixels[y * size + x] = new Color32(g, g, g, (byte)(coverage * 255f));
                }
            }
            return pixels;
        }

        // ------------------------------------------------------------------
        // Main menu backdrop
        // ------------------------------------------------------------------
        private static void GenerateMenuBackground()
        {
            const int width = 1920;
            const int height = 1080;
            Color32[] pixels = new Color32[width * height];

            Color zenith = new Color(0.035f, 0.075f, 0.14f);
            Color upper = new Color(0.10f, 0.20f, 0.33f);
            Color horizon = new Color(0.82f, 0.50f, 0.26f);
            Color dunesFar = new Color(0.30f, 0.20f, 0.13f);
            Color dunesNear = new Color(0.12f, 0.085f, 0.06f);

            float sunX = width * 0.73f;
            float sunY = height * 0.60f;

            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1); // 0 = bottom
                float skyT = Mathf.Clamp01((t - 0.30f) / 0.70f);

                Color sky = Color.Lerp(horizon, upper, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(skyT * 1.5f)));
                sky = Color.Lerp(sky, zenith, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((skyT - 0.35f) / 0.65f)));

                for (int x = 0; x < width; x++)
                {
                    Color c = sky;

                    // Sun glow.
                    float dx = (x - sunX) / width * 1.8f;
                    float dy = (y - sunY) / height * 2.4f;
                    float sunDist = Mathf.Sqrt(dx * dx + dy * dy);
                    float glow = Mathf.Exp(-sunDist * 7.5f);
                    c += new Color(0.55f, 0.33f, 0.13f) * glow * 0.85f;
                    if (sunDist < 0.035f)
                        c = Color.Lerp(c, new Color(1f, 0.93f, 0.76f), 1f - sunDist / 0.035f);

                    // Dune silhouettes.
                    float duneLineFar = 0.235f + 0.020f * Mathf.Sin(x * 0.0045f + 1.3f)
                                              + 0.012f * Mathf.Sin(x * 0.011f + 0.2f);
                    float duneLineNear = 0.145f + 0.030f * Mathf.Sin(x * 0.0032f + 4.1f)
                                               + 0.014f * Mathf.Sin(x * 0.008f + 2.3f);
                    if (t < duneLineNear)
                        c = Color.Lerp(dunesNear, new Color(0.17f, 0.12f, 0.085f), Mathf.Clamp01(t / duneLineNear));
                    else if (t < duneLineFar)
                        c = Color.Lerp(dunesFar, new Color(0.24f, 0.16f, 0.11f), Mathf.Clamp01((t - duneLineNear) / (duneLineFar - duneLineNear)));

                    // Vignette and subtle grain.
                    float nx = (x / (float)width - 0.5f) * 2f;
                    float ny = (y / (float)height - 0.5f) * 2f;
                    float vignette = Mathf.Clamp01(1f - (nx * nx + ny * ny) * 0.28f);
                    c *= vignette;
                    c *= 0.96f + Hash(x, y, 177) * 0.08f;

                    pixels[y * width + x] = ToColor32(c);
                }
            }

            SaveSprite(MenuBackgroundPath, width, height, pixels, Vector4.zero, spriteMaxSize: 2048);
        }

        // ------------------------------------------------------------------
        // Materials
        // ------------------------------------------------------------------
        public static void CreateMaterials()
        {
            Texture2D sandAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(SandAlbedoPath);
            Texture2D sandNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(SandNormalPath);
            Texture2D asphaltAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AsphaltAlbedoPath);
            Texture2D asphaltNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(AsphaltNormalPath);
            Texture2D pothole = AssetDatabase.LoadAssetAtPath<Texture2D>(PotholeDecalPath);
            Texture2D crack = AssetDatabase.LoadAssetAtPath<Texture2D>(CrackDecalPath);
            Texture2D tire = AssetDatabase.LoadAssetAtPath<Texture2D>(TireTrackPath);

            Material ground = EnsureLitMaterial(GroundMaterialPath, new Color(0.91f, 0.88f, 0.82f), 0.16f, 0f);
            ApplyLitTexture(ground, sandAlbedo, sandNormal, new Vector2(10f, 10f), 0.40f);

            Material road = EnsureLitMaterial(RoadMaterialPath, new Color(0.95f, 0.95f, 0.97f), 0.28f, 0.05f);
            ApplyLitTexture(road, asphaltAlbedo, asphaltNormal, new Vector2(16f, 2.4f), 0.75f);

            Material center = EnsureLitMaterial(CenterLineMaterialPath, new Color(0.88f, 0.72f, 0.30f), 0.36f, 0f);
            Material edge = EnsureLitMaterial(EdgeLineMaterialPath, new Color(0.80f, 0.80f, 0.76f), 0.30f, 0f);

            Material potholeMat = EnsureDecalMaterial(PotholeMaterialPath, pothole, new Color(1f, 1f, 1f, 1f));
            Material crackMat = EnsureDecalMaterial(CrackMaterialPath, crack, new Color(1f, 1f, 1f, 1f));
            Material tireMat = EnsureDecalMaterial(TireMaterialPath, tire, new Color(1f, 1f, 1f, 0.85f));

            // Keep material references alive for the asset database.
            _ = center;
            _ = edge;
            _ = potholeMat;
            _ = crackMat;
            _ = tireMat;
        }

        private static Material EnsureLitMaterial(string path, Color color, float smoothness, float metallic)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (!mat.shader || mat.shader.name == "Hidden/InternalErrorShader")
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ApplyLitTexture(Material mat, Texture2D albedo, Texture2D normal, Vector2 tiling, float bumpScale)
        {
            if (!mat)
                return;

            if (albedo)
            {
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", albedo);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", albedo);
                    mat.SetTextureScale("_MainTex", tiling);
                }
            }

            if (normal && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            EditorUtility.SetDirty(mat);
        }

        private static Material EnsureDecalMaterial(string path, Texture2D texture, Color color)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (!mat.shader || mat.shader.name == "Hidden/InternalErrorShader")
            {
                mat.shader = shader;
            }

            if (texture)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", texture);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------
        // Skybox
        // ------------------------------------------------------------------
        public static Material CreateSkyboxMaterial(Vector3 sunDirection)
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Game/Shaders/DesertSkybox.shader");
            if (!shader)
                shader = Shader.Find("MobileTacticalFPS/DesertSkybox");
            if (!shader)
                return null;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, SkyboxMaterialPath);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_ZenithColor")) mat.SetColor("_ZenithColor", new Color(0.07f, 0.26f, 0.62f));
            if (mat.HasProperty("_HorizonColor")) mat.SetColor("_HorizonColor", new Color(0.80f, 0.67f, 0.51f));
            if (mat.HasProperty("_GroundColor")) mat.SetColor("_GroundColor", new Color(0.57f, 0.47f, 0.35f));
            if (mat.HasProperty("_SunColor")) mat.SetColor("_SunColor", new Color(1f, 0.92f, 0.74f));
            if (mat.HasProperty("_SunDirection")) mat.SetVector("_SunDirection", sunDirection.normalized);
            if (mat.HasProperty("_SunSize")) mat.SetFloat("_SunSize", 0.024f);
            if (mat.HasProperty("_SunGlow")) mat.SetFloat("_SunGlow", 0.85f);
            if (mat.HasProperty("_CloudColor")) mat.SetColor("_CloudColor", new Color(1f, 0.96f, 0.90f));
            if (mat.HasProperty("_CloudCover")) mat.SetFloat("_CloudCover", 0.52f);
            if (mat.HasProperty("_CloudOpacity")) mat.SetFloat("_CloudOpacity", 0.60f);
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 1f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------
        // Texture helpers
        // ------------------------------------------------------------------
        private static void SaveRgba(string path, int width, int height, Color32[] pixels, bool repeat, bool alpha = false)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            WritePng(path, tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = alpha;
                importer.mipmapEnabled = true;
                importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }

        private static void SaveNormal(string path, int size, float[] height, float strength)
        {
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int yDown = (y - 1 + size) % size;
                int yUp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xLeft = (x - 1 + size) % size;
                    int xRight = (x + 1) % size;

                    float hL = height[y * size + xLeft];
                    float hR = height[y * size + xRight];
                    float hD = height[yDown * size + x];
                    float hU = height[yUp * size + x];

                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    pixels[y * size + x] = new Color32(
                        (byte)((n.x * 0.5f + 0.5f) * 255f),
                        (byte)((n.y * 0.5f + 0.5f) * 255f),
                        (byte)((n.z * 0.5f + 0.5f) * 255f),
                        255);
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            WritePng(path, tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }

        private static void SaveSprite(string path, int width, int height, Color32[] pixels,
            Vector4 border, int spriteMaxSize = 256)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            WritePng(path, tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.spriteBorder = border;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = spriteMaxSize;
                importer.textureCompression = TextureImporterCompression.Uncompressed;

                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }

        private static void WritePng(string path, Texture2D tex)
        {
            string full = Path.Combine(Directory.GetCurrentDirectory(), path);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static Color32 ToColor32(Color c, float alpha = 1f)
        {
            return new Color32(
                (byte)(Mathf.Clamp01(c.r) * 255f),
                (byte)(Mathf.Clamp01(c.g) * 255f),
                (byte)(Mathf.Clamp01(c.b) * 255f),
                (byte)(Mathf.Clamp01(alpha) * 255f));
        }

        // ------------------------------------------------------------------
        // Noise and drawing helpers
        // ------------------------------------------------------------------
        private static int Mod(int value, int period)
        {
            int r = value % period;
            return r < 0 ? r + period : r;
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7fffffff) / (float)0x7fffffff;
            }
        }

        private static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);

            int xa = Mod(x0, period);
            int xb = Mod(x0 + 1, period);
            int ya = Mod(y0, period);
            int yb = Mod(y0 + 1, period);

            float a = Hash(xa, ya, seed);
            float b = Hash(xb, ya, seed);
            float c = Hash(xa, yb, seed);
            float d = Hash(xb, yb, seed);

            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float total = 0f;
            float amplitude = 0.5f;
            float norm = 0f;
            int period = basePeriod;

            for (int i = 0; i < octaves; i++)
            {
                total += ValueNoise(u * period, v * period, period, seed + i * 131) * amplitude;
                norm += amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }

            return total / norm;
        }

        private static float SmoothStep(float a, float b, float t)
        {
            t = Mathf.Clamp01((t - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static void DrawWrappedDisc(Color32[] pixels, float[] height, int size,
            float cx, float cy, float radius, Color color, float alpha, float heightDelta)
        {
            int minX = Mathf.FloorToInt(cx - radius - 1f);
            int maxX = Mathf.CeilToInt(cx + radius + 1f);
            int minY = Mathf.FloorToInt(cy - radius - 1f);
            int maxY = Mathf.CeilToInt(cy + radius + 1f);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > radius)
                        continue;

                    int wx = Mod(x, size);
                    int wy = Mod(y, size);
                    int index = wy * size + wx;
                    float coverage = Mathf.Clamp01(radius - dist + 0.5f) * alpha;
                    Color32 dst = pixels[index];

                    Color blended = Color.Lerp(dst, color, coverage);
                    pixels[index] = ToColor32(blended);
                    if (height != null)
                        height[index] = Mathf.Clamp01(height[index] + heightDelta * coverage);
                }
            }
        }

        private static void DrawWrappedEllipse(Color32[] pixels, float[] height, int size,
            int cx, int cy, int rx, int ry, float angle, Color32 color, float alpha, float heightDelta)
        {
            int radius = Mathf.Max(rx, ry) + 2;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);

            for (int y = cy - radius; y <= cy + radius; y++)
            {
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float rxRot = dx * cos + dy * sin;
                    float ryRot = -dx * sin + dy * cos;
                    float d = (rxRot * rxRot) / (rx * rx) + (ryRot * ryRot) / (ry * ry);
                    if (d > 1f)
                        continue;

                    int wx = Mod(x, size);
                    int wy = Mod(y, size);
                    int index = wy * size + wx;
                    float coverage = alpha * (1f - d * 0.55f);
                    Color blended = Color.Lerp(pixels[index], color, Mathf.Clamp01(coverage));
                    pixels[index] = ToColor32(blended);
                    if (height != null)
                        height[index] = Mathf.Clamp01(height[index] + heightDelta * coverage);
                }
            }
        }

        private static void DrawWrappedBlob(Color32[] pixels, float[] height, int size,
            int cx, int cy, int radius, System.Random rnd, Color32 color, float heightDelta)
        {
            float[] profile = new float[64];
            for (int i = 0; i < profile.Length; i++)
            {
                profile[i] = radius * (0.82f + (float)rnd.NextDouble() * 0.36f);
            }

            for (int y = cy - radius - 4; y <= cy + radius + 4; y++)
            {
                for (int x = cx - radius - 4; x <= cx + radius + 4; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx);
                    float idx = Mathf.Repeat(angle / (Mathf.PI * 2f), 1f) * 63f;
                    int i0 = Mathf.FloorToInt(idx);
                    int i1 = (i0 + 1) % 64;
                    float r = Mathf.Lerp(profile[i0], profile[i1], idx - i0);
                    if (dist > r)
                        continue;

                    int wx = Mod(x, size);
                    int wy = Mod(y, size);
                    int index = wy * size + wx;
                    float coverage = Mathf.Clamp01(r - dist);
                    pixels[index] = color;
                    if (height != null)
                        height[index] = Mathf.Clamp01(height[index] + heightDelta * coverage);
                }
            }
        }
    }
}
