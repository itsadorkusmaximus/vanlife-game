using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    /// <summary>All runtime materials and generated textures.</summary>
    public static class AssetLibrary
    {
        static bool ready;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        // World / building
        public static Material Grass, Dirt, Sand, Rock, Concrete, Plaster, WoodSiding, WoodFloor, WoodTrim, Roof,
            Bark, TrimWhite, MetalDark, MetalLight, Chrome, BlackPlastic, Glass, Water, FHRoof, FHRoofDark;
        public static Material[] Foliage, GrassVariants;
        public static Material FoliageBerry, Flower;
        // Furniture / devices
        public static Material FabricDark, FabricLight, Leather, AccentRed, AccentTeal, BedSheet, BedBlanket, PotCeramic, Soil,
            WoodFurniture, WoodDark, StoneTop, Cream, BodyTeal, BodyWhite, BodyStripe, InteriorWood, Rubber, Copper, BluePlastic, WhitePlastic, Skin;
        public static Material ScreenOff, LampOff, LampOn, RgbOn, RgbDim, StoveOn, StoveOff, FanOn, FanOff;
        public static Material[] ScreenOn;
        public static Material GhostGreen, GhostRed, GridLine;
        // Abandoned vehicle wrecks and their upgrades
        public static Material RustBody, RustStripe, RustMetal, BrokenGlass, FadedPaint, GrimePaint, DirtWood, DirtFloor, TarpCloth, SolarPanel;
        // Lifelike details: faces, fur, vehicle paint and lamps
        public static Material EyeWhite, IrisAmber, Pupil, Lips, BodyCream, HeadlightOn, TailLightOn, IndicatorAmber, BrakeDisc, Curtain;
        public static Material MuzzleFlash, GrassBladeA, GrassBladeB, GrassBladeC, ReedBlade, YellowFlower, WhiteFlower, Moss;
        // Lifelike effects: bright brake lamps, soft dust/smoke puffs and animal tracks
        public static Material BrakeLightOn, Puff, Footprint;
        public static Texture2D GrassTex, DirtTex, SandTex, RockTex, WoodSidingTex, WoodFloorTex, RoofTex, BarkTex, FabricTex, ConcreteTex, PlasterTex, FurTex, PuffTex;

        static readonly string LitShader = "Universal Render Pipeline/Lit";

        public static void EnsureReady()
        {
            if (ready) return;
            ready = true;
            BuildTextures();
            BuildMaterials();
        }

        static float Hash(float x, float y) => Mathf.Abs(Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f) % 1f;

        static Texture2D MakeTex(int w, int h, Func<int, int, Color> fn, bool repeat = true)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = fn(x, y);
            t.SetPixels(px); t.Apply(true, false);
            return t;
        }

        static Color Mix(Color a, Color b, float t) => Color.LerpUnclamped(a, b, Mathf.Clamp01(t));

        static void BuildTextures()
        {
            // Grass: dark and light green patches, dry straw patches and fine blade streaks at three scales.
            GrassTex = MakeTex(512, 512, (x, y) =>
            {
                float big = Mathf.PerlinNoise(x * 0.012f + 3.1f, y * 0.012f + 9.4f);
                float mid = Mathf.PerlinNoise(x * 0.05f + 3.1f, y * 0.05f + 9.4f);
                float fine = Mathf.PerlinNoise(x * 0.24f + 17f, y * 0.24f + 2f);
                float blade = Mathf.PerlinNoise(x * 0.55f + 1f, y * 0.06f + 4f) * 0.16f;
                float grain = Hash(x * 1.3f, y * 1.3f) * 0.05f;
                Color dark = new Color(0.11f, 0.21f, 0.07f), light = new Color(0.39f, 0.5f, 0.19f), dry = new Color(0.52f, 0.46f, 0.24f);
                Color c = Mix(dark, light, Mathf.Clamp01(big * 0.42f + mid * 0.32f + fine * 0.2f + blade + grain));
                float dryT = Mathf.Clamp01((Mathf.PerlinNoise(x * 0.02f + 31f, y * 0.02f + 12f) - 0.55f) * 3f);
                return Color.Lerp(c, dry, dryT * 0.32f);
            });
            DirtTex = MakeTex(256, 256, (x, y) =>
            {
                float n = Mathf.PerlinNoise(x * 0.06f + 1f, y * 0.06f + 8f);
                float p = Mathf.PerlinNoise(x * 0.25f, y * 0.25f);
                return Mix(new Color(0.25f, 0.18f, 0.11f), new Color(0.46f, 0.36f, 0.24f), n * 0.65f + p * 0.35f);
            });
            SandTex = MakeTex(256, 256, (x, y) =>
            {
                float n = Mathf.PerlinNoise(x * 0.08f + 5f, y * 0.08f + 1f);
                float g = Hash(x, y) * 0.08f;
                return Mix(new Color(0.62f, 0.54f, 0.38f), new Color(0.82f, 0.75f, 0.58f), n) + new Color(g, g, g, 0);
            });
            RockTex = MakeTex(256, 256, (x, y) =>
            {
                float n = Mathf.PerlinNoise(x * 0.035f + 2f, y * 0.05f + 6f);
                float crack = Mathf.Abs(Mathf.PerlinNoise(x * 0.09f + 20f, y * 0.025f + 5f) - 0.5f) * 2f;
                return Mix(new Color(0.28f, 0.29f, 0.3f), new Color(0.56f, 0.55f, 0.52f), n * 0.75f + (1f - crack) * 0.25f);
            });
            ConcreteTex = MakeTex(128, 128, (x, y) =>
            {
                float n = Mathf.PerlinNoise(x * 0.12f, y * 0.12f) * 0.4f + Hash(x * 1.3f, y * 1.3f) * 0.15f;
                return new Color(0.47f + n * 0.28f, 0.47f + n * 0.28f, 0.46f + n * 0.27f, 1f);
            });
            PlasterTex = MakeTex(128, 128, (x, y) =>
            {
                float n = Mathf.PerlinNoise(x * 0.1f, y * 0.1f) * 0.05f;
                return new Color(0.83f + n, 0.81f + n, 0.76f + n, 1f);
            });
            WoodSidingTex = MakeTex(256, 256, (x, y) =>
            {
                int plank = y / 32;
                float seam = (y % 32) < 2 ? 0.55f : 1f;
                float grain = Mathf.PerlinNoise(x * 0.02f + plank * 7f, y * 0.19f + plank) * 0.25f + 0.8f;
                float seg = Hash((x / 128) + plank * 9f, plank) * 0.12f + 0.94f;
                Color c = new Color(0.43f, 0.28f, 0.15f) * grain * seam * seg;
                c.a = 1f; return c;
            });
            WoodFloorTex = MakeTex(256, 256, (x, y) =>
            {
                int plank = x / 32;
                float seam = (x % 32) < 2 ? 0.5f : 1f;
                float grain = Mathf.PerlinNoise(x * 0.17f + plank * 3f, y * 0.025f + plank * 11f) * 0.3f + 0.82f;
                float tone = 0.85f + Hash(plank, y > 128 ? 3 : 7) * 0.25f;
                Color c = new Color(0.56f, 0.38f, 0.21f) * grain * seam * tone; c.a = 1f; return c;
            });
            RoofTex = MakeTex(256, 256, (x, y) =>
            {
                int row = y / 32; int xo = (x + (row % 2) * 24) % 48; int col = xo / 48;
                float seam = (y % 32) < 3 || xo < 3 ? 0.5f : 1f;
                float tone = 0.75f + Hash(col + row * 13, row) * 0.35f;
                float grain = 0.9f + Hash(x * 0.9f, y * 0.9f) * 0.15f;
                Color c = new Color(0.2f, 0.2f, 0.22f) * tone * seam * grain; c.a = 1f; return c;
            });
            // Bark: deep vertical furrows, raised plates and a little green moss.
            BarkTex = MakeTex(256, 256, (x, y) =>
            {
                float n = Mathf.PerlinNoise(x * 0.06f, y * 0.022f + 8f);
                float ridge = Mathf.Abs(Mathf.PerlinNoise(x * 0.12f + 5f, y * 0.018f) - 0.5f) * 2f;
                float moss = Mathf.PerlinNoise(x * 0.03f + 11f, y * 0.03f + 4f);
                Color bark = Mix(new Color(0.11f, 0.075f, 0.05f), new Color(0.43f, 0.33f, 0.23f), n * 0.5f + (1f - ridge) * 0.5f);
                return Color.Lerp(bark, new Color(0.2f, 0.3f, 0.14f), Mathf.Clamp01((moss - 0.6f) * 2.5f) * 0.6f);
            });
            FabricTex = MakeTex(64, 64, (x, y) =>
            {
                float w = ((x / 2 + y / 2) % 2 == 0 ? 0.88f : 1f) * (0.93f + Hash(x, y) * 0.1f);
                return new Color(w, w, w, 1f);
            });
            // Fur coat: fine strands flowing down the body with soft clumps.
            FurTex = MakeTex(128, 128, (x, y) =>
            {
                float strand = Mathf.PerlinNoise(x * 0.62f + 3f, y * 0.08f + 1f);
                float clump = Mathf.PerlinNoise(x * 0.14f + 8f, y * 0.14f + 4f);
                float tip = Mathf.PerlinNoise(x * 0.45f, y * 0.45f);
                float v = 0.7f + strand * 0.24f + clump * 0.14f - tip * 0.08f;
                return new Color(v, v, v, 1f);
            });
        }

        static Material Make(string name, Color c, float metallic, float smoothness, Texture2D tex = null, bool transparent = false)
        {
            var m = new Material(Shader.Find(LitShader)) { name = name };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_ReceiveShadows", 1f);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 2f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = 3000;
            }
            cache[name] = m;
            return m;
        }

        static Material Emissive(string name, Color baseCol, Color emission, float intensity, Texture2D tex = null, float smoothness = 0.35f)
        {
            var m = Make(name, baseCol, 0f, smoothness, tex);
            if (tex != null) { m.SetTexture("_EmissionMap", tex); m.EnableKeyword("_EMISSION"); }
            m.SetColor("_EmissionColor", emission * intensity);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        static Texture2D MakeScreenTex(int style)
        {
            Color a, b, accent;
            if (style == 0) { a = new Color(0.04f, 0.16f, 0.34f); b = new Color(0.1f, 0.55f, 0.72f); accent = new Color(0.24f, 0.88f, 0.95f); }
            else if (style == 1) { a = new Color(0.2f, 0.07f, 0.35f); b = new Color(0.72f, 0.26f, 0.52f); accent = new Color(0.98f, 0.55f, 0.3f); }
            else { a = new Color(0.03f, 0.2f, 0.19f); b = new Color(0.1f, 0.56f, 0.4f); accent = new Color(0.55f, 0.95f, 0.6f); }
            return MakeTex(384, 216, (x, y) =>
            {
                float u = x / 383f, v = y / 215f;
                Color c = Color.Lerp(a, b, Mathf.Clamp01(u * 0.65f + (1f - v) * 0.35f));
                // diagonal light shapes
                float d = Mathf.Abs(u - v * 0.9f - 0.08f);
                if (d < 0.035f) c = Color.Lerp(c, accent, 0.35f);
                // mock window
                if (u > 0.2f && u < 0.76f && v > 0.24f && v < 0.82f)
                {
                    c = Color.Lerp(c, new Color(0.05f, 0.08f, 0.13f), 0.82f);
                    if (v > 0.75f) c = Color.Lerp(c, accent, 0.3f); // title bar
                    if (u > 0.23f && u < 0.40f && v > 0.35f && v < 0.70f) c = Color.Lerp(c, accent, 0.45f);
                    if (u > 0.43f && u < 0.73f && ((int)(v * 30) % 4 < 2) && v > 0.32f && v < 0.68f) c = new Color(0.55f, 0.7f, 0.82f);
                    if (Mathf.Abs(u - 0.21f) < 0.002f || Mathf.Abs(u - 0.75f) < 0.002f || Mathf.Abs(v - 0.25f) < 0.004f || Mathf.Abs(v - 0.81f) < 0.003f) c = accent;
                }
                // desktop icons
                if (u < 0.12f && v > 0.3f && v < 0.86f && ((int)(v * 16) % 5) < 2 && ((int)(u * 22) % 9) < 5) c = Color.Lerp(c, accent, 0.8f);
                // taskbar
                if (v < 0.09f) c = new Color(0.025f, 0.035f, 0.055f);
                if (v < 0.09f && u > 0.43f && u < 0.57f && ((int)(u * 40) % 2 == 0)) c = accent;
                return c;
            }, false);
        }

        static Texture2D MakeWhite()
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white }); t.Apply();
            return t;
        }

        static void BuildMaterials()
        {
            var white = MakeWhite();
            Grass = Make("Grass", new Color(0.95f, 0.98f, 0.9f), 0f, 0.08f, GrassTex);
            Dirt = Make("Dirt", Color.white, 0f, 0.06f, DirtTex);
            Sand = Make("Sand", Color.white, 0f, 0.1f, SandTex);
            Rock = Make("Rock", Color.white, 0f, 0.12f, RockTex);
            Concrete = Make("Concrete", Color.white, 0f, 0.2f, ConcreteTex);
            Plaster = Make("Plaster", Color.white, 0f, 0.12f, PlasterTex);
            WoodSiding = Make("WoodSiding", Color.white, 0f, 0.22f, WoodSidingTex);
            WoodFloor = Make("WoodFloor", Color.white, 0f, 0.34f, WoodFloorTex);
            WoodTrim = Make("WoodTrim", new Color(0.27f, 0.18f, 0.11f), 0f, 0.28f, FabricTex);
            Roof = Make("Roof", Color.white, 0.05f, 0.25f, RoofTex);
            Bark = Make("Bark", Color.white, 0f, 0.08f, BarkTex);
            TrimWhite = Make("TrimWhite", new Color(0.86f, 0.85f, 0.81f), 0f, 0.35f, FabricTex);
            MetalDark = Make("MetalDark", new Color(0.1f, 0.11f, 0.13f), 0.65f, 0.45f);
            MetalLight = Make("MetalLight", new Color(0.62f, 0.64f, 0.67f), 0.8f, 0.58f);
            Chrome = Make("Chrome", new Color(0.82f, 0.83f, 0.85f), 0.95f, 0.86f);
            BlackPlastic = Make("BlackPlastic", new Color(0.035f, 0.038f, 0.045f), 0.1f, 0.55f);
            Glass = Make("Glass", new Color(0.2f, 0.35f, 0.42f, 0.32f), 0.2f, 0.94f, null, true);
            Water = Make("Water", new Color(0.05f, 0.23f, 0.29f, 0.8f), 0.05f, 0.95f, null, true);
            Water.SetColor("_BaseColor", new Color(0.05f, 0.23f, 0.29f, 0.8f));
            FHRoof = Roof; FHRoofDark = MetalDark;

            // foliage: mottled leaf textures baked into colour noise texture
            var leafTex = MakeTex(128, 128, (x, y) =>
            {
                float n = Mathf.PerlinNoise(x * 0.12f + 1f, y * 0.12f + 4f);
                float s = Mathf.PerlinNoise(x * 0.45f, y * 0.45f);
                float v = 0.42f + n * 0.35f + s * 0.35f;
                return new Color(v * 0.85f, v, v * 0.62f, 1f);
            });
            Foliage = new[]
            {
                Make("FoliageA", new Color(0.22f, 0.36f, 0.14f), 0f, 0.12f, leafTex),
                Make("FoliageB", new Color(0.28f, 0.42f, 0.16f), 0f, 0.12f, leafTex),
                Make("FoliageC", new Color(0.16f, 0.29f, 0.12f), 0f, 0.12f, leafTex),
                Make("FoliageD", new Color(0.33f, 0.43f, 0.18f), 0f, 0.12f, leafTex),
            };
            FoliageBerry = Make("FoliageBerry", new Color(0.24f, 0.38f, 0.18f), 0f, 0.12f, leafTex);
            Flower = Emissive("BerryRed", new Color(0.55f, 0.06f, 0.08f), new Color(0.65f, 0.08f, 0.12f), 0.35f, null, 0.45f);

            FabricDark = Make("FabricDark", new Color(0.11f, 0.12f, 0.15f), 0f, 0.1f, FabricTex);
            FabricLight = Make("FabricLight", new Color(0.64f, 0.62f, 0.57f), 0f, 0.1f, FabricTex);
            Leather = Make("Leather", new Color(0.055f, 0.055f, 0.06f), 0f, 0.45f, FabricTex);
            AccentRed = Make("AccentRed", new Color(0.55f, 0.06f, 0.07f), 0.1f, 0.42f, FabricTex);
            AccentTeal = Make("AccentTeal", new Color(0.05f, 0.42f, 0.45f), 0.1f, 0.42f, FabricTex);
            BedSheet = Make("BedSheet", new Color(0.82f, 0.82f, 0.77f), 0f, 0.1f, FabricTex);
            BedBlanket = Make("BedBlanket", new Color(0.17f, 0.33f, 0.39f), 0f, 0.12f, FabricTex);
            PotCeramic = Make("PotCeramic", new Color(0.67f, 0.45f, 0.32f), 0f, 0.55f, ConcreteTex);
            Soil = Make("Soil", new Color(0.16f, 0.11f, 0.08f), 0f, 0.05f);
            WoodFurniture = Make("WoodFurniture", new Color(0.45f, 0.3f, 0.18f), 0f, 0.3f, WoodFloorTex);
            WoodDark = Make("WoodDark", new Color(0.21f, 0.15f, 0.1f), 0f, 0.32f, WoodSidingTex);
            StoneTop = Make("StoneTop", new Color(0.15f, 0.16f, 0.18f), 0.05f, 0.62f, ConcreteTex);
            Cream = Make("Cream", new Color(0.82f, 0.78f, 0.68f), 0f, 0.35f, PlasterTex);
            BodyTeal = Make("BodyTeal", new Color(0.07f, 0.3f, 0.33f), 0.35f, 0.72f, white);
            BodyWhite = Make("BodyWhite", new Color(0.82f, 0.8f, 0.74f), 0.15f, 0.7f, white);
            BodyStripe = Make("BodyStripe", new Color(0.48f, 0.12f, 0.09f), 0.25f, 0.68f, white);
            InteriorWood = Make("InteriorWood", new Color(0.52f, 0.38f, 0.24f), 0f, 0.38f, WoodFloorTex);
            Rubber = Make("Rubber", new Color(0.022f, 0.023f, 0.026f), 0f, 0.2f);
            Copper = Make("Copper", new Color(0.68f, 0.36f, 0.2f), 0.9f, 0.68f);
            BluePlastic = Make("BluePlastic", new Color(0.12f, 0.36f, 0.58f), 0f, 0.55f);
            WhitePlastic = Make("WhitePlastic", new Color(0.86f, 0.87f, 0.86f), 0f, 0.5f);

            ScreenOff = Make("ScreenOff", new Color(0.012f, 0.016f, 0.022f), 0.25f, 0.88f);
            ScreenOn = new Material[3];
            for (int i = 0; i < 3; i++)
            {
                var tex = MakeScreenTex(i);
                ScreenOn[i] = Emissive("ScreenOn" + i, Color.white, new Color(1f, 1f, 1f), 1.75f, tex, 0.25f);
            }
            LampOff = Make("LampOff", new Color(0.15f, 0.14f, 0.12f), 0f, 0.55f);
            LampOn = Emissive("LampOn", new Color(1f, 0.85f, 0.62f), new Color(1f, 0.72f, 0.4f), 3.5f, null, 0.4f);
            RgbOn = Emissive("RgbOn", new Color(0.9f, 0.3f, 1f), new Color(0.85f, 0.22f, 1f), 2.8f, null, 0.5f);
            RgbDim = Emissive("RgbDim", new Color(0.25f, 0.08f, 0.32f), new Color(0.5f, 0.12f, 0.7f), 0.45f, null, 0.5f);
            StoveOn = Emissive("StoveOn", new Color(0.9f, 0.25f, 0.04f), new Color(1f, 0.24f, 0.03f), 2.2f, null, 0.4f);
            StoveOff = Make("StoveOff", new Color(0.08f, 0.08f, 0.085f), 0.2f, 0.45f);
            FanOn = Emissive("FanOn", new Color(0.15f, 0.75f, 0.95f), new Color(0.15f, 0.72f, 1f), 2.1f, null, 0.5f);
            FanOff = Make("FanOff", new Color(0.11f, 0.12f, 0.15f), 0.2f, 0.5f);

            GhostGreen = Make("GhostGreen", new Color(0.25f, 1f, 0.5f, 0.45f), 0f, 0.1f, null, true);
            GhostRed = Make("GhostRed", new Color(1f, 0.25f, 0.2f, 0.45f), 0f, 0.1f, null, true);
            // Placement grid lines: warm amber, self-lit so they stay readable on grass, wood floors, in shade and at night.
            GridLine = Make("GridLine", new Color(1f, 0.8f, 0.45f, 0.62f), 0f, 0f, null, true);
            GridLine.SetColor("_EmissionColor", new Color(0.5f, 0.33f, 0.12f)); GridLine.EnableKeyword("_EMISSION");

            // Wreck look: sun-bleached rust, dirt, a faded tarp and a dark solar panel.
            RustBody = Make("RustBody", new Color(0.72f, 0.46f, 0.28f), 0.15f, 0.22f, ConcreteTex);
            RustStripe = Make("RustStripe", new Color(0.66f, 0.38f, 0.24f), 0.1f, 0.2f, PlasterTex);
            RustMetal = Make("RustMetal", new Color(0.48f, 0.3f, 0.2f), 0.45f, 0.3f, ConcreteTex);
            BrokenGlass = Make("BrokenGlass", new Color(0.3f, 0.32f, 0.29f), 0.25f, 0.4f, FabricTex);
            FadedPaint = Make("FadedPaint", new Color(0.76f, 0.72f, 0.6f), 0.05f, 0.3f, ConcreteTex);
            GrimePaint = Make("GrimePaint", new Color(0.68f, 0.64f, 0.54f), 0f, 0.22f, PlasterTex);
            DirtWood = Make("DirtWood", new Color(0.46f, 0.34f, 0.24f), 0f, 0.18f, WoodFloorTex);
            DirtFloor = Make("DirtFloor", new Color(0.56f, 0.47f, 0.36f), 0f, 0.18f, WoodFloorTex);
            TarpCloth = Make("TarpCloth", new Color(0.24f, 0.38f, 0.35f), 0f, 0.12f, FabricTex);
            SolarPanel = Make("SolarPanel", new Color(0.03f, 0.07f, 0.2f), 0.6f, 0.86f, null);
            Skin = Make("Skin", new Color(0.8f, 0.6f, 0.47f), 0f, 0.28f, null);

            // Lifelike details: eyes, lips, two-tone camper paint, lamps and brakes.
            EyeWhite = Make("EyeWhite", new Color(0.89f, 0.87f, 0.83f), 0f, 0.8f);
            IrisAmber = Make("IrisAmber", new Color(0.4f, 0.23f, 0.08f), 0f, 0.82f);
            Pupil = Make("Pupil", new Color(0.015f, 0.012f, 0.01f), 0f, 0.9f);
            Lips = Make("Lips", new Color(0.52f, 0.3f, 0.27f), 0f, 0.42f);
            BodyCream = Make("BodyCream", new Color(0.86f, 0.83f, 0.75f), 0.1f, 0.72f, white);
            BrakeDisc = Make("BrakeDisc", new Color(0.43f, 0.44f, 0.46f), 0.85f, 0.5f, ConcreteTex);
            Curtain = Make("Curtain", new Color(0.74f, 0.68f, 0.56f), 0f, 0.08f, FabricTex);
            HeadlightOn = Emissive("HeadlightOn", new Color(1f, 0.96f, 0.88f), new Color(1f, 0.93f, 0.78f), 1.4f, null, 0.85f);
            TailLightOn = Emissive("TailLightOn", new Color(0.78f, 0.06f, 0.05f), new Color(1f, 0.08f, 0.04f), 1.2f, null, 0.75f);
            IndicatorAmber = Emissive("IndicatorAmber", new Color(0.92f, 0.5f, 0.06f), new Color(1f, 0.45f, 0.03f), 0.85f, null, 0.75f);

            // Muzzle flash, ground cover, wildflowers and moss.
            MuzzleFlash = Emissive("MuzzleFlash", new Color(1f, 0.85f, 0.4f), new Color(1f, 0.72f, 0.25f), 5.5f, null, 0.2f);
            GrassBladeA = Make("GrassBladeA", new Color(0.34f, 0.46f, 0.17f), 0f, 0.1f, GrassTex); GrassBladeA.SetFloat("_Cull", 0f);
            GrassBladeB = Make("GrassBladeB", new Color(0.42f, 0.5f, 0.2f), 0f, 0.1f, GrassTex); GrassBladeB.SetFloat("_Cull", 0f);
            GrassBladeC = Make("GrassBladeC", new Color(0.28f, 0.4f, 0.14f), 0f, 0.1f, GrassTex); GrassBladeC.SetFloat("_Cull", 0f);
            ReedBlade = Make("ReedBlade", new Color(0.5f, 0.52f, 0.24f), 0f, 0.1f, GrassTex); ReedBlade.SetFloat("_Cull", 0f);
            YellowFlower = Emissive("YellowFlower", new Color(0.95f, 0.8f, 0.22f), new Color(0.7f, 0.55f, 0.12f), 0.25f, null, 0.4f);
            WhiteFlower = Emissive("WhiteFlower", new Color(0.93f, 0.92f, 0.86f), new Color(0.45f, 0.45f, 0.4f), 0.2f, null, 0.4f);
            Moss = Make("Moss", new Color(0.25f, 0.36f, 0.15f), 0f, 0.06f, GrassTex);

            // Effects: brake lamps glow brighter than the tail lamps; one soft round puff texture is used for
            // dust, tyre dust, exhaust smoke and animal prints (tinted when it is emitted).
            BrakeLightOn = Emissive("BrakeLightOn", new Color(1f, 0.14f, 0.1f), new Color(1f, 0.12f, 0.06f), 3.4f, null, 0.8f);
            PuffTex = MakeTex(64, 64, (x, y) =>
            {
                float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r); a = a * a * (3f - 2f * a);
                return new Color(1f, 1f, 1f, a);
            }, false);
            Puff = Make("Puff", Color.white, 0f, 0f, PuffTex, true);
            Footprint = Make("Footprint", new Color(1f, 1f, 1f, 1f), 0f, 0f, PuffTex, true);
        }

        public static Material Get(string name) => cache.TryGetValue(name, out var m) ? m : null;

        public static Material GetPHMaterial(string key)
        {
            EnsureReady();
            string ck = "PH:" + key;
            if (cache.TryGetValue(ck, out var m)) return m;
            Texture2D diff = Resources.Load<Texture2D>("PolyHaven/Tex/" + key + "_diff");
            Texture2D nor = Resources.Load<Texture2D>("PolyHaven/Tex/" + key + "_nor_gl");
            m = Make(ck, Color.white, 0.05f, 0.32f, diff);
            if (nor != null)
            {
                m.SetTexture("_BumpMap", nor);
                m.SetFloat("_BumpScale", 0.9f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (diff == null) m.SetColor("_BaseColor", new Color(0.55f, 0.54f, 0.52f));
            cache[ck] = m;
            return m;
        }

        /// <summary>URP Lit material for a model from a free Asset Store pack (Resources/AssetStore/&lt;key&gt;/albedo + normal).</summary>
        public static Material GetAssetStoreMaterial(string key)
        {
            EnsureReady();
            string ck = "AS:" + key;
            if (cache.TryGetValue(ck, out var m)) return m;
            Texture2D albedo = Resources.Load<Texture2D>("AssetStore/" + key + "/albedo");
            Texture2D normal = Resources.Load<Texture2D>("AssetStore/" + key + "/normal");
            m = Make(ck, Color.white, 0.08f, 0.3f, albedo);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1.0f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (albedo == null) m.SetColor("_BaseColor", new Color(0.55f, 0.54f, 0.52f));
            cache[ck] = m;
            return m;
        }
    }
}
