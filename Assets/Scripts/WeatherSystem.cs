using UnityEngine;
using UnityEngine.Rendering;

namespace Vanlife
{
    /// <summary>Day/night sky, sun and moon lighting, fog, rain particles and storm flashes.</summary>
    public class WeatherSystem : MonoBehaviour
    {
        GameManager game = null!;
        Light sun = null!, moon = null!;
        Material sky = null!;
        ParticleSystem rain = null!;
        Transform rainRoot = null!;
        float lightningTimer = 7f, flash;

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
            ApplyRain(game.Weather);
            UpdateSky();
        }

        void BuildRain()
        {
            var go = new GameObject("Rain"); go.transform.SetParent(transform, false); rainRoot = go.transform;
            rain = go.AddComponent<ParticleSystem>();
            var main = rain.main;
            main.loop = true; main.playOnAwake = true; main.maxParticles = 4200;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(22f, 28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.036f);
            main.startColor = new Color(0.68f, 0.8f, 0.95f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.25f;
            var em = rain.emission; em.enabled = false; em.rateOverTime = 0f;
            var shape = rain.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(46f, 0.1f, 46f); shape.rotation = new Vector3(90f, 0f, 0f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 22f; r.velocityScale = 0.075f;
            r.material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "RainDrop" };
            r.material.SetColor("_BaseColor", new Color(0.68f, 0.8f, 0.95f, 0.55f));
            r.material.SetFloat("_Smoothness", 0.9f);
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        public void SetWeather(WeatherKind kind)
        {
            game.Weather = kind;
            ApplyRain(kind);
        }

        void ApplyRain(WeatherKind kind)
        {
            if (rain == null) return;
            var em = rain.emission;
            if (kind == WeatherKind.Rain || kind == WeatherKind.Storm)
            {
                em.enabled = true; em.rateOverTime = kind == WeatherKind.Storm ? 3600f : 1900f;
                if (!rain.isPlaying) rain.Play();
            }
            else { em.enabled = false; em.rateOverTime = 0f; }
        }

        void LateUpdate()
        {
            if (rainRoot != null && game != null && game.Player != null)
            {
                Vector3 p = game.Player.transform.position;
                rainRoot.position = new Vector3(p.x, WorldBuilder.HeightAt(p.x, p.z) + 19f, p.z);
            }
        }

        void Update()
        {
            if (game == null || sun == null) return;
            float dt = Time.deltaTime;
            if (game.Started && !game.Ui.PauseMenuOpen && game.Weather == WeatherKind.Storm)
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

            float overcast = game.Weather == WeatherKind.Clear ? 0f : game.Weather == WeatherKind.Cloudy ? 0.4f : game.Weather == WeatherKind.Fog ? 0.7f : game.Weather == WeatherKind.Rain ? 0.78f : 0.95f;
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

            Color nightSky = new Color(0.05f, 0.075f, 0.14f);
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
        }
    }
}
