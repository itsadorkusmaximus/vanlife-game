using UnityEngine;
using UnityEngine.Rendering;

namespace Vanlife
{
    public enum WeatherType { Clear, Cloudy, Fog, Rain, Storm, Snow }

    public class DayNightWeather : MonoBehaviour
    {
        public float hour = 8f;
        public int day = 1;
        public const float DayLengthMinutes = 20f;
        public WeatherType weather = WeatherType.Clear;
        float weatherTimer = 150f;
        public Light sun, moon;
        Camera cam;
        ParticleSystem fx;
        ParticleSystemRenderer fxR;
        Transform fxT;
        float flash;
        bool fxSnow;
        bool fxActive;
        public float Temperature { get; private set; }

        static readonly string[] SeasonNames = { "Spring", "Summer", "Autumn", "Winter" };

        public bool IsNight { get { return hour < 6f || hour >= 18.5f; } }
        public string SeasonName { get { return SeasonNames[((day - 1) / 2) % 4]; } }
        int SeasonIndex { get { return ((day - 1) / 2) % 4; } }

        public string TimeString
        {
            get
            {
                int h = Mathf.FloorToInt(hour);
                int m = Mathf.FloorToInt((hour - h) * 60f);
                return "Day " + day + "  " + h.ToString("00") + ":" + m.ToString("00");
            }
        }

        public void Init(Camera c)
        {
            cam = c;
            sun = MakeDirLight("Sun", new Color(1f, 0.95f, 0.85f), 1.2f, true);
            moon = MakeDirLight("Moon", new Color(0.6f, 0.7f, 1f), 0.25f, false);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = AmbientMode.Flat;
            BuildFX();
            RollWeather(true);
            Apply();
        }

        Light MakeDirLight(string name, Color c, float intensity, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = c;
            l.intensity = intensity;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        void BuildFX()
        {
            var go = new GameObject("WeatherFX");
            go.transform.SetParent(transform, false);
            fxT = go.transform;
            fx = go.AddComponent<ParticleSystem>();
            fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = fx.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 2000;
            var em = fx.emission;
            em.rateOverTime = 0f;
            var sh = fx.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            fxR = go.GetComponent<ParticleSystemRenderer>();
            fxR.material = Mats.Particle();
            fxR.renderMode = ParticleSystemRenderMode.Stretch;
        }

        void ConfigureFX(bool snow)
        {
            if (fx == null || (fxActive && fxSnow == snow)) return;
            fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = fx.main;
            var em = fx.emission;
            var sh = fx.shape;
            if (snow)
            {
                main.startLifetime = 6f;
                main.startSpeed = 1.2f;
                main.startSize = 0.07f;
                main.startColor = new Color(1f, 1f, 1f, 0.9f);
                main.gravityModifier = 0.06f;
                sh.scale = new Vector3(38f, 1f, 38f);
                em.rateOverTime = 420f;
                fxR.renderMode = ParticleSystemRenderMode.Billboard;
                fxT.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            else
            {
                main.startLifetime = 0.85f;
                main.startSpeed = 24f;
                main.startSize = 0.035f;
                main.startColor = new Color(0.65f, 0.75f, 0.95f, 0.55f);
                main.gravityModifier = 0f;
                sh.scale = new Vector3(32f, 1f, 32f);
                em.rateOverTime = weather == WeatherType.Storm ? 1800f : 1200f;
                fxR.renderMode = ParticleSystemRenderMode.Stretch;
                fxR.velocityScale = 0.05f;
                fxR.lengthScale = 1.4f;
                fxT.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            fx.Play();
            fxActive = true;
            fxSnow = snow;
        }

        void StopFX()
        {
            if (fx == null || !fxActive) return;
            fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            fxActive = false;
        }

        void RollWeather(bool first = false)
        {
            if (first) weatherTimer = 90f;
            else weatherTimer = Random.Range(120f, 240f);
            int s = SeasonIndex;
            float[] w;
            if (s == 0) w = new float[] { 35, 25, 10, 20, 5, 5 };      // Spring: Clear, Cloudy, Fog, Rain, Storm, Snow
            else if (s == 1) w = new float[] { 50, 20, 8, 12, 10, 0 };  // Summer
            else if (s == 2) w = new float[] { 30, 25, 15, 20, 5, 5 };  // Autumn
            else w = new float[] { 20, 25, 12, 0, 8, 35 };              // Winter
            float total = 0f;
            for (int i = 0; i < w.Length; i++) total += w[i];
            float r = Random.value * total;
            for (int i = 0; i < w.Length; i++)
            {
                r -= w[i];
                if (r <= 0f) { weather = (WeatherType)i; break; }
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            hour += dt * (24f / (DayLengthMinutes * 60f));
            if (hour >= 24f) { hour -= 24f; day++; }
            weatherTimer -= dt;
            if (weatherTimer <= 0f) RollWeather();
            Apply();
        }

        public void SkipToMorning()
        {
            if (hour >= 6f) day++;
            hour = 7f;
            weatherTimer = 90f;
            Apply();
        }

        public void RefreshNow() { Apply(); }

        public bool skyOk() { return sun != null && moon != null && RenderSettings.fog && RenderSettings.ambientLight.maxColorComponent > 0f; }

        void Apply()
        {
            float dt = Time.deltaTime;
            float e = Mathf.Sin((hour - 6f) / 12f * Mathf.PI);
            float daylight = Mathf.Clamp01(e * 2f);
            float twilight = Mathf.Clamp01(1f - Mathf.Abs(e) * 4f) * Mathf.Clamp01(e + 0.35f) * 2f;

            Color sky = Color.Lerp(new Color(0.02f, 0.03f, 0.07f), new Color(0.42f, 0.66f, 0.92f), daylight);
            sky = Color.Lerp(sky, new Color(0.95f, 0.55f, 0.35f), Mathf.Clamp01(twilight) * 0.7f);

            float overcast = 0f, fogDensity = Mathf.Lerp(0.0022f, 0.0012f, daylight);
            float tempMod = 0f;
            bool rainFx = false, snowFx = false;
            switch (weather)
            {
                case WeatherType.Cloudy: overcast = 0.55f; tempMod = -2f; break;
                case WeatherType.Fog: overcast = 0.6f; fogDensity = 0.014f; tempMod = -3f; break;
                case WeatherType.Rain: overcast = 0.75f; fogDensity = 0.005f; tempMod = -4f; rainFx = true; break;
                case WeatherType.Storm: overcast = 0.9f; fogDensity = 0.007f; tempMod = -5f; rainFx = true; break;
                case WeatherType.Snow: overcast = 0.7f; fogDensity = 0.011f; tempMod = -8f; snowFx = true; break;
            }
            Color gray = new Color(0.5f, 0.54f, 0.58f) * Mathf.Lerp(0.22f, 1f, daylight);
            sky = Color.Lerp(sky, gray, overcast);

            // lightning flash for storms
            if (weather == WeatherType.Storm && Random.value < dt * 0.08f) flash = 1f;
            if (flash > 0f) flash = Mathf.Max(0f, flash - dt * 5f);

            Color ambDay = new Color(0.5f, 0.52f, 0.56f);
            Color ambNight = new Color(0.06f, 0.07f, 0.13f);
            Color amb = Color.Lerp(ambNight, ambDay, daylight);
            amb = Color.Lerp(amb, new Color(0.3f, 0.32f, 0.35f) * Mathf.Lerp(0.3f, 1f, daylight), overcast);
            amb += new Color(0.5f, 0.55f, 0.7f) * flash;
            RenderSettings.ambientLight = amb;

            sky += new Color(0.4f, 0.45f, 0.6f) * flash;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.fogColor = sky;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = sky;
                if (fxT != null) fxT.position = cam.transform.position + Vector3.up * 14f;
            }

            if (sun != null)
            {
                float sunElev = Mathf.Sin((hour - 6f) / 12f * Mathf.PI) * 68f;
                sun.transform.rotation = Quaternion.Euler(Mathf.Max(sunElev, -5f), -30f, 0f);
                float si = Mathf.Clamp01(e * 3f) * Mathf.Lerp(1.25f, 0.35f, overcast) + flash * 0.8f;
                sun.intensity = si;
                sun.color = Color.Lerp(new Color(1f, 0.6f, 0.35f), new Color(1f, 0.96f, 0.88f), daylight);
                sun.enabled = si > 0.01f;
            }
            if (moon != null)
            {
                float me = Mathf.Sin((hour - 18f) / 12f * Mathf.PI);
                bool up = me > 0f;
                moon.transform.rotation = Quaternion.Euler(Mathf.Max(me * 55f, 5f), 140f, 0f);
                float mi = up ? 0.28f * Mathf.Clamp01(me * 3f) * (1f - overcast * 0.5f) : 0f;
                moon.intensity = mi;
                moon.enabled = mi > 0.01f;
            }

            if (rainFx) ConfigureFX(false);
            else if (snowFx) ConfigureFX(true);
            else StopFX();

            // temperature
            int s = SeasonIndex;
            float baseT = s == 0 ? 16f : s == 1 ? 27f : s == 2 ? 14f : 2f;
            float diurnal = Mathf.Sin((hour - 9f) / 24f * 2f * Mathf.PI) * 6f;
            float t = baseT + diurnal + tempMod;
            if (weather == WeatherType.Snow) t = Mathf.Min(t, 1f);
            Temperature = t;
        }
    }
}
