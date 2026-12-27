using UnityEngine;

namespace Vanlife
{
    public static class WorldData
    {
        public const float Size = 600f;
        public const float Half = 300f;
        public static readonly Vector2 Lake = new Vector2(-152f, 118f);
        public const float LakeRadius = 46f;
        public const float WaterY = 1.0f;
        public const float CampY = 3.0f;
        public static readonly Vector2[] HousePos = new Vector2[]
        {
            new Vector2(62f, 42f), new Vector2(-72f, -32f), new Vector2(28f, -88f), new Vector2(-45f, 82f), new Vector2(112f, -52f)
        };
        const int RoadSamples = 96;

        public static Vector3 RoadPos(float t, out float elev)
        {
            float x = 122f * Mathf.Cos(t) + 16f * Mathf.Sin(3f * t);
            float z = 90f * Mathf.Sin(t) + 10f * Mathf.Cos(2f * t);
            elev = 2.6f + 1.3f * Mathf.Sin(2f * t + 0.6f);
            return new Vector3(x, elev, z);
        }

        public static float RoadDist(float x, float z, out float roadY)
        {
            float best = float.MaxValue;
            roadY = 2.6f;
            for (int i = 0; i < RoadSamples; i++)
            {
                float t = (i / (float)RoadSamples) * Mathf.PI * 2f;
                float e;
                Vector3 p = RoadPos(t, out e);
                float dx = p.x - x, dz = p.z - z;
                float d = dx * dx + dz * dz;
                if (d < best) { best = d; roadY = e; }
            }
            return Mathf.Sqrt(best);
        }

        public static float RawHeight(float x, float z)
        {
            float h = 7f;
            h += (Mathf.PerlinNoise(x * 0.008f + 100f, z * 0.008f + 100f) - 0.5f) * 16f;
            h += (Mathf.PerlinNoise(x * 0.021f + 300f, z * 0.021f + 300f) - 0.5f) * 5f;
            h += (Mathf.PerlinNoise(x * 0.07f + 500f, z * 0.07f + 500f) - 0.5f) * 1.2f;
            float r = Mathf.Sqrt(x * x + z * z);
            float m = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(200f, 285f, r));
            h += m * m * 58f;
            return Mathf.Max(h, 2.2f);
        }

        static float[] padY;
        static void EnsurePads()
        {
            if (padY != null) return;
            padY = new float[HousePos.Length];
            for (int i = 0; i < HousePos.Length; i++) padY[i] = RawHeight(HousePos[i].x, HousePos[i].y);
        }
        public static float PadY(int i) { EnsurePads(); return padY[i]; }

        public static float Height(float x, float z)
        {
            float h = RawHeight(x, z);

            float roadY;
            float rd = RoadDist(x, z, out roadY);
            float rw = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 15f, rd));
            h = Mathf.Lerp(h, roadY, rw);

            float dc = Mathf.Sqrt(x * x + z * z);
            float cw = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 42f, dc));
            h = Mathf.Lerp(h, CampY, cw);

            float ldx = x - Lake.x, ldz = z - Lake.y;
            float ld = Mathf.Sqrt(ldx * ldx + ldz * ldz);
            if (ld < 72f)
            {
                float shore = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(28f, 50f, ld));
                float bed = Mathf.Lerp(-4f, Mathf.Max(h, 1.7f), shore);
                float outer = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(50f, 72f, ld));
                h = Mathf.Lerp(bed, h, outer);
            }

            EnsurePads();
            for (int i = 0; i < HousePos.Length; i++)
            {
                float dx = x - HousePos[i].x, dz = z - HousePos[i].y;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < 30f)
                {
                    float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11f, 30f, d));
                    h = Mathf.Lerp(h, padY[i], w);
                }
            }
            return h;
        }

        public static Vector3 OnGround(float x, float z) { return new Vector3(x, Height(x, z), z); }

        public static float DistToRoad(float x, float z) { float y; return RoadDist(x, z, out y); }

        public static float DistToLake(float x, float z)
        {
            float dx = x - Lake.x, dz = z - Lake.y;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static float DistToNearestHouse(float x, float z)
        {
            float best = float.MaxValue;
            for (int i = 0; i < HousePos.Length; i++)
            {
                float dx = x - HousePos[i].x, dz = z - HousePos[i].y;
                best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
            }
            return best;
        }
    }
}
