using UnityEngine;
using UnityEngine.Rendering;

namespace Vanlife
{
    /// <summary>
    /// Day/night sky, sun and moon lighting, fog, rain, storm flashes and the night sky (stars and moon disc).
    /// The rain falls over the whole valley in a fixed world-space field, so it never follows the player,
    /// and it is hidden while the player stands under a roof or inside a vehicle.
    /// </summary>
    public class WeatherSystem : MonoBehaviour
    {
        GameManager game = null!;
        Light sun = null!, moon = null!;
        Material sky = null!;
        ParticleSystem rain = null!;
        ParticleSystemRenderer rainRenderer = null!;
        Transform rainRoot = null!;
        GameObject starDome = null!;
        Material starMat = null!;
        MeshRenderer starRend = null!;
        GameObject moonDisc = null!;
        MeshRenderer moonRend = null!, moonHaloRend = null!;
        Material moonMat = null!, moonHaloMat = null!;
        float lightningTimer = 7f, flash;
        float wet, wetTarget;           // rain blend 0..1
        float overcastNow, overcastTarget; // cloud/fog blend 0..1
        bool rainHidden;

        public const float RainFieldRadius = 150f, RainFieldHeight = 26f;
        /// <summary>Where the rain emitter sits. It stays at the valley centre and never moves with the player.</summary>
        public Vector3 RainFieldCenter => rainRoot != null ? rainRoot.position : Vector3.zero;
        /// <summary>Current rain strength blend (0 = dry, 1 = full storm rain).</summary>
        public float Rainness => wet;
        /// <summary>True while the rain is hidden because the player is under a roof.</summary>
        public bool RainHiddenIndoors => rainHidden;
        public bool StarsVisible => starRend != null && starRend.enabled;
        /// <summary>True when the star material has its texture and a transparent surface, so the stars draw over the sky.</summary>
        public bool StarMaterialReady => starMat != null && starMat.mainTexture != null && starMat.HasProperty("_Surface") && starMat.GetFloat("_Surface") > 0.5f;
        public bool MoonVisible => moonDisc != null && moonDisc.activeSelf;

        public void Initialize(GameManager gm, Light sunLight, Light moonLight)
        {
            game = gm; sun = sunLight; moon = moonLight;

            // The template material lives in Resources, so the procedural sky shader is always packed in the build.
            Material skyTemplate = Resources.Load<Material>("SkyTemplate");
            Shader skyShader = skyTemplate != null ? skyTemplate.shader : Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                sky = skyTemplate != null ? new Material(skyTemplate) : new Material(skyShader);
                sky.name = "RuntimeSky";
                sky.SetFloat("_SunSize", 0.035f); sky.SetFloat("_SunSizeConvergence", 7f);
                sky.SetFloat("_AtmosphereThickness", 1.05f);
                sky.SetColor("_SkyTint", new Color(0.42f, 0.56f, 0.78f));
                sky.SetColor("_GroundColor", new Color(0.32f, 0.35f, 0.28f));
                sky.SetFloat("_Exposure", 1.15f);
                RenderSettings.skybox = sky;
                Debug.Log("[Vanlife] Skybox ready via " + (skyTemplate != null ? "SkyTemplate" : "Shader.Find"));
            }
            else Debug.LogWarning("[Vanlife] Skybox/Procedural shader was not found in this build.");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.sun = sun;
            BuildRain();
            BuildNightSky();
            // Start with the current weather fully in place (no fade on the first frame).
            overcastTarget = OvercastTarget(game.Weather); overcastNow = overcastTarget;
            wetTarget = RainTarget(game.Weather); wet = wetTarget;
            ApplyRain();
            UpdateSky();
        }

        static float RainTarget(WeatherKind kind) => kind == WeatherKind.Storm ? 1f : kind == WeatherKind.Rain ? 0.62f : 0f;
        static float OvercastTarget(WeatherKind kind)
            => kind == WeatherKind.Clear ? 0f : kind == WeatherKind.Cloudy ? 0.4f : kind == WeatherKind.Fog ? 0.7f : kind == WeatherKind.Rain ? 0.78f : 0.95f;

        // ------------------------------------------------------------------------------------
        // Rain: one big fixed field over the valley, slanted by a steady wind
        // ------------------------------------------------------------------------------------
        void BuildRain()
        {
            var go = new GameObject("RainField"); go.transform.SetParent(transform, false); rainRoot = go.transform;
            // World-fixed: the emitter sits above the middle of the valley and covers the whole play area.
            rainRoot.position = new Vector3(0f, RainFieldHeight, 0f);
            rain = go.AddComponent<ParticleSystem>();
            var main = rain.main;
            main.loop = true; main.playOnAwake = true; main.maxParticles = 9000;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(22f, 28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.034f);
            main.startColor = new Color(0.68f, 0.8f, 0.95f, 0.5f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.25f;
            var em = rain.emission; em.enabled = false; em.rateOverTime = 0f;
            var shape = rain.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(RainFieldRadius * 2f, 0.1f, RainFieldRadius * 2f); shape.rotation = new Vector3(90f, 0f, 0f);
            // A steady wind pushes the drops sideways, so the rain falls at a natural slant.
            var vel = rain.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            rainRenderer = go.GetComponent<ParticleSystemRenderer>();
            rainRenderer.renderMode = ParticleSystemRenderMode.Stretch; rainRenderer.lengthScale = 22f; rainRenderer.velocityScale = 0.075f;
            var dropMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "RainDrop" };
            dropMat.SetColor("_BaseColor", new Color(0.68f, 0.8f, 0.95f, 0.5f));
            dropMat.SetFloat("_Smoothness", 0.9f);
            rainRenderer.material = dropMat;
            rainRenderer.shadowCastingMode = ShadowCastingMode.Off; rainRenderer.receiveShadows = false;
        }

        void ApplyRain()
        {
            if (rain == null) return;
            var em = rain.emission;
            bool any = wet > 0.01f;
            em.enabled = any;
            em.rateOverTime = any ? wet * 5200f : 0f;
            if (any && !rain.isPlaying) rain.Play();
        }

        // ------------------------------------------------------------------------------------
        // Night sky: a star dome and a moon disc that turn slowly with the hour
        // ------------------------------------------------------------------------------------
        void BuildNightSky()
        {
            // --- Stars: a big inward sphere with a generated star texture ---
            starDome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            starDome.name = "StarDome";
            Destroy(starDome.GetComponent<Collider>());
            starDome.transform.SetParent(transform, false);
            starDome.transform.localScale = Vector3.one * 400f;   // radius 200 m, inside the 420 m view distance
            starMat = MakeSkyMaterial(MakeStarTexture(), new Color(1f, 1f, 1f, 0f), 2900, true);
            Debug.Log("[Vanlife] Night sky: shader=" + starMat.shader.name + " surface=" + (starMat.HasProperty("_Surface") ? starMat.GetFloat("_Surface").ToString("0") : "none")
                + " tex=" + (starMat.mainTexture != null ? starMat.mainTexture.width + "x" + starMat.mainTexture.height : "null") + " queue=" + starMat.renderQueue);
            starRend = starDome.GetComponent<MeshRenderer>();
            starRend.sharedMaterial = starMat;
            starRend.shadowCastingMode = ShadowCastingMode.Off; starRend.receiveShadows = false;
            starRend.enabled = false;

            // --- Moon disc with a soft halo ---
            moonDisc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            moonDisc.name = "MoonDisc";
            Destroy(moonDisc.GetComponent<Collider>());
            moonDisc.transform.localScale = Vector3.one * 15f;
            moonMat = MakeSkyMaterial(null, new Color(0.95f, 0.95f, 0.86f, 1f), 2880, false);
            moonRend = moonDisc.GetComponent<MeshRenderer>();
            moonRend.sharedMaterial = moonMat;
            moonRend.shadowCastingMode = ShadowCastingMode.Off; moonRend.receiveShadows = false;

            var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            halo.name = "MoonHalo";
            Destroy(halo.GetComponent<Collider>());
            halo.transform.SetParent(moonDisc.transform, false);
            halo.transform.localScale = Vector3.one * 2.6f;
            moonHaloMat = MakeSkyMaterial(MakeGlowTexture(), new Color(0.78f, 0.86f, 1f, 0.5f), 2875, true, true);
            moonHaloRend = halo.GetComponent<MeshRenderer>();
            moonHaloRend.sharedMaterial = moonHaloMat;
            moonHaloRend.shadowCastingMode = ShadowCastingMode.Off; moonHaloRend.receiveShadows = false;
            moonDisc.SetActive(false);
        }

        static Material MakeSkyMaterial(Texture2D tex, Color color, int queue, bool transparent, bool additive = false)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = new Material(sh) { name = "SkyObject" };
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                m.mainTexture = tex;   // also set the generic slot, so the texture is used by any shader variant
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);   // Sprites/Default uses _Color for the tint
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
            }
            m.SetFloat("_Cull", 0f);
            m.renderQueue = queue;
            return m;
        }

        /// <summary>
        /// A generated night-sky texture on the sphere's UV map: dark transparent sky, a faint milky band and
        /// fine stars. Stars are scattered evenly over the sphere and stamped in texel space scaled by 1/cos(lat),
        /// so every star keeps the same small round shape instead of stretching near the poles.
        /// </summary>
        static Texture2D MakeStarTexture()
        {
            const int W = 2048, H = 1024;
            // No mipmaps: small stars would blur away in the lower mips and vanish.
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "StarTex" };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = y / (float)H;
                float lat = (v - 0.5f) * Mathf.PI;          // -90..90 degrees
                float band = 0.5f + 0.09f * Mathf.Sin(lat * 2f) + 0.04f * Mathf.Sin(lat * 5f + 1f);
                float d = (v - band) / 0.085f;
                float mwBase = Mathf.Exp(-d * d);
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    float mw = mwBase * (0.3f + 0.7f * Mathf.PerlinNoise(u * 36f, lat * 5f));
                    px[y * W + x] = new Color(0.62f, 0.7f, 0.88f, Mathf.Clamp01(mw * 0.3f));
                }
            }
            // Stars: fixed seed, so every run shows the same sky.
            var rng = new System.Random(20261227);
            for (int i = 0; i < 4200; i++)
            {
                double u = rng.NextDouble();
                float sinLat = (float)(rng.NextDouble() * 2.0 - 1.0);
                float lat = Mathf.Asin(sinLat) * Mathf.Rad2Deg;      // uniform over the sphere
                float mag = (float)rng.NextDouble();
                int sx = (int)(u * W), sy = (int)((lat / 180f + 0.5f) * H);
                float size = 1.0f + mag * 0.9f;                      // texels: small round points, the brightest ones a little bigger
                float bright = 0.4f + 0.6f * mag;
                Color tint = rng.NextDouble() < 0.2 ? new Color(0.78f, 0.86f, 1f) : rng.NextDouble() < 0.3 ? new Color(1f, 0.92f, 0.78f) : Color.white;
                float cosLat = Mathf.Max(0.12f, Mathf.Cos(lat * Mathf.Deg2Rad));
                float rx = size / cosLat, ry = size;
                int ix = Mathf.CeilToInt(rx), iy = Mathf.CeilToInt(ry);
                for (int dy = -iy; dy <= iy; dy++) for (int dx = -ix; dx <= ix; dx++)
                {
                    float qx = dx / rx, qy = dy / ry;
                    float dist = Mathf.Sqrt(qx * qx + qy * qy);
                    float a = Mathf.Clamp01(1f - dist) * bright;
                    if (a <= 0.03f) continue;
                    int x = ((sx + dx) % W + W) % W, y = Mathf.Clamp(sy + dy, 0, H - 1);
                    Color old = px[y * W + x];
                    if (a > old.a) px[y * W + x] = new Color(tint.r, tint.g, tint.b, a);
                }
            }
            t.SetPixels(px); t.Apply(false);
            return t;
        }

        static Texture2D MakeGlowTexture()
        {
            const int S = 128;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "MoonGlow" };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r); a = a * a * a;
                px[y * S + x] = new Color(1f, 1f, 1f, a);
            }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        // ------------------------------------------------------------------------------------
        // Weather changes
        // ------------------------------------------------------------------------------------
        public void SetWeather(WeatherKind kind)
        {
            game.Weather = kind;
            wetTarget = RainTarget(kind);
            overcastTarget = OvercastTarget(kind);
            if (wetTarget > 0.01f && rain != null && !rain.isPlaying) rain.Play();
        }

        void LateUpdate()
        {
            if (game == null) return;
            float dt = Time.deltaTime;
            wet = Mathf.MoveTowards(wet, wetTarget, dt * 0.3f);
            overcastNow = Mathf.MoveTowards(overcastNow, overcastTarget, dt * 0.1f);
            ApplyRain();
            // Rain does not enter buildings or vehicles: while the player is under a roof the rain is hidden.
            bool sheltered = game.Started && game.Player != null && game.Player.IsSheltered;
            rainHidden = sheltered;
            if (rainRenderer != null && rainRenderer.enabled == sheltered) rainRenderer.enabled = !sheltered;
        }

        void Update()
        {
            if (game == null || sun == null) return;
            float dt = Time.deltaTime;
            if (game.Started && !game.Ui.PauseMenuOpen && game.Weather == WeatherKind.Storm && wet > 0.5f)
            {
                lightningTimer -= dt;
                if (lightningTimer <= 0f) { lightningTimer = Random.Range(5.5f, 13f); flash = 1f; }
            }
            flash = Mathf.Max(0f, flash - dt * 5.5f);
            UpdateSky();
        }

        public void UpdateSky()
        {
            if (sun == null || moon == null) return;
            float hour = game.TimeOfDay;
            float elev = (hour - 6f) / 24f * 360f;
            float sinElev = Mathf.Sin(elev * Mathf.Deg2Rad);
            float day = Mathf.Clamp01(sinElev);
            // Smoothly go from 0 at the horizon to full daylight when the sun is about 13 degrees high.
            float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.22f, day));

            float overcast = overcastNow;
            float foggy = game.Weather == WeatherKind.Fog ? 1f : 0f;

            sun.transform.rotation = Quaternion.Euler(elev, -32f, 0f);
            moon.transform.rotation = Quaternion.Euler(elev + 180f, 140f, 0f);

            float sunBase = daylight * Mathf.Lerp(1.55f, 0.36f, overcast) + (foggy * 0.15f * daylight);
            sun.intensity = Mathf.Max(0f, sunBase) + flash * 3f;
            // Warm sunrise/sunset colour near the horizon, neutral sunlight once the sun is about 25 degrees high.
            float warm = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.42f, day));
            sun.color = Color.Lerp(new Color(1f, 0.95f, 0.87f), new Color(1f, 0.58f, 0.32f), warm);
            // Moonlight and night ambient are kept high enough to see the camp, but still clearly blue night.
            moon.intensity = (1f - daylight) * 0.55f * Mathf.Lerp(1f, 0.45f, overcast) + flash * 0.5f;

            Color nightSky = new Color(0.045f, 0.065f, 0.13f);
            Color daySky = new Color(0.36f, 0.52f, 0.76f);
            Color overcastSky = new Color(0.38f, 0.41f, 0.46f);
            Color skyCol = Color.Lerp(nightSky, daySky, daylight);
            skyCol = Color.Lerp(skyCol, overcastSky * Mathf.Lerp(0.22f, 0.92f, daylight), Mathf.Clamp01(overcast * 1.1f));
            Color groundCol = Color.Lerp(new Color(0.025f, 0.03f, 0.035f), new Color(0.30f, 0.34f, 0.27f), daylight) * Mathf.Lerp(1f, 0.6f, overcast);

            if (sky != null)
            {
                sky.SetColor("_SkyTint", skyCol);
                sky.SetColor("_GroundColor", groundCol);
                sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(0.92f, 1.05f, daylight) + overcast * 0.8f + foggy * 0.6f);
                sky.SetFloat("_Exposure", Mathf.Lerp(0.46f, 1.18f, daylight) - overcast * 0.18f + flash * 0.9f);
            }

            Color nightFog = new Color(0.018f, 0.03f, 0.06f);
            Color dayFog = new Color(0.6f, 0.7f, 0.82f);
            Color weatherFog = new Color(0.5f, 0.54f, 0.6f) * Mathf.Lerp(0.22f, 0.95f, daylight);
            Color fogCol = Color.Lerp(nightFog, dayFog, daylight);
            fogCol = Color.Lerp(fogCol, weatherFog, Mathf.Clamp01(overcast * 1.15f));
            if (game.Weather == WeatherKind.Storm) fogCol *= 0.55f;
            RenderSettings.fogColor = fogCol;
            float baseDensity = game.Weather == WeatherKind.Clear ? 0.0016f : game.Weather == WeatherKind.Cloudy ? 0.0036f : game.Weather == WeatherKind.Rain ? 0.0062f : game.Weather == WeatherKind.Fog ? 0.021f : 0.0105f;
            RenderSettings.fogDensity = baseDensity + (1f - daylight) * 0.0012f;
            RenderSettings.ambientSkyColor = skyCol * Mathf.Lerp(0.65f, 1.0f, daylight) + new Color(flash * 0.6f, flash * 0.6f, flash * 0.65f);
            RenderSettings.ambientEquatorColor = Color.Lerp(groundCol, skyCol, 0.5f) * 0.86f;
            RenderSettings.ambientGroundColor = groundCol * 0.7f;
            RenderSettings.ambientIntensity = Mathf.Lerp(0.9f, 1f, daylight) + flash * 1.2f;
            RenderSettings.reflectionIntensity = Mathf.Lerp(0.38f, 0.95f, daylight);
            RenderSettings.sun = daylight > 0.05f ? sun : moon;

            ApplyNightSky(daylight, overcast, hour);
        }

        /// <summary>Sets the colour on both keys: URP/Unlit reads _BaseColor, Sprites/Default (the fallback shader) reads _Color.</summary>
        static void SetSkyColor(Material m, Color c)
        {
            if (m == null) return;
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
        }

        /// <summary>Shows the stars and the moon at night, clear of the clouds, and turns them with the hour.</summary>
        void ApplyNightSky(float daylight, float overcast, float hour)
        {
            Transform cam = game.Player != null && game.Player.Cam != null ? game.Player.Cam.transform : null;
            Vector3 viewPos = cam != null ? cam.position : new Vector3(0f, 20f, 0f);
            float night = 1f - Mathf.Clamp01(daylight);
            float starAlpha = Mathf.Clamp01(night * 1.15f - 0.08f) * Mathf.Clamp01(1f - overcast * 0.93f) * (1f - flash * 0.7f);

            if (starDome != null)
            {
                bool show = starAlpha > 0.02f;
                if (starRend.enabled != show) starRend.enabled = show;
                if (show)
                {
                    // The star dome stays centred on the view like a skybox, but the stars themselves are fixed:
                    // the dome only turns slowly with the hour, so the sky moves the way a real night sky does.
                    starDome.transform.position = viewPos;
                    starDome.transform.rotation = Quaternion.Euler(24f, 0f, 0f) * Quaternion.Euler(hour * 15f + 40f, 0f, 0f);
                    SetSkyColor(starMat, new Color(1f, 1f, 1f, starAlpha));
                }
            }

            if (moonDisc != null)
            {
                // The moon sits opposite the sun, along the direction the moonlight shines from.
                Vector3 moonDir = -(moon.transform.rotation * Vector3.forward);
                bool show = night > 0.2f && moonDir.y > -0.12f && overcast < 0.88f;
                if (moonDisc.activeSelf != show) moonDisc.SetActive(show);
                if (show)
                {
                    moonDisc.transform.position = viewPos + moonDir.normalized * 232f;
                    moonDisc.transform.rotation = Quaternion.identity;
                    float vis = Mathf.Clamp01((night - 0.2f) / 0.4f) * Mathf.Clamp01(1f - overcast * 0.8f);
                    SetSkyColor(moonMat, new Color(0.95f, 0.95f, 0.86f, 1f) * Mathf.Lerp(0.55f, 1f, vis));
                    float halo = 0.55f * vis * (1f + flash * 0.5f);
                    SetSkyColor(moonHaloMat, new Color(0.72f, 0.82f, 1f, halo));
                }
            }
        }
    }
}
