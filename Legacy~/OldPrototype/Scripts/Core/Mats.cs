using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    public static class Mats
    {
        static Material litTemplate;
        static Material transTemplate;
        static Dictionary<string, Material> cache = new Dictionary<string, Material>();

        static void Ensure()
        {
            if (litTemplate == null) litTemplate = Resources.Load<Material>("LitTemplate");
            if (transTemplate == null) transTemplate = Resources.Load<Material>("ParticleMat");
        }

        public static Material Lit(Color c, float metallic = 0f, float smoothness = 0.25f)
        {
            Ensure();
            string key = "L" + ColorKey(c) + "_" + metallic.ToString("0.00") + "_" + smoothness.ToString("0.00");
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            if (litTemplate == null) return null;
            m = new Material(litTemplate);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            cache[key] = m;
            return m;
        }

        public static Material LitTextured(Color c, Texture2D tex, float smoothness = 0.08f)
        {
            Ensure();
            if (litTemplate == null) return null;
            Material m = new Material(litTemplate);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetTexture("_BaseMap", tex);
            return m;
        }

        public static Material Emissive(Color c, Color emission, float intensity = 2f)
        {
            Ensure();
            string key = "E" + ColorKey(c) + ColorKey(emission) + intensity.ToString("0.00");
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            if (litTemplate == null) return null;
            m = new Material(litTemplate);
            m.SetColor("_BaseColor", c);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            cache[key] = m;
            return m;
        }

        public static Material Transparent(Color c)
        {
            Ensure();
            string key = "T" + ColorKey(c);
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            if (transTemplate == null) return null;
            m = new Material(transTemplate);
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            cache[key] = m;
            return m;
        }

        public static Material Water() { return Resources.Load<Material>("WaterMat"); }
        public static Material Particle() { return Resources.Load<Material>("ParticleMat"); }

        static string ColorKey(Color c)
        {
            return Mathf.RoundToInt(c.r * 255) + "_" + Mathf.RoundToInt(c.g * 255) + "_" + Mathf.RoundToInt(c.b * 255) + "_" + Mathf.RoundToInt(c.a * 255);
        }
    }
}
