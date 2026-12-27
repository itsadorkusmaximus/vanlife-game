using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    /// <summary>Small procedural mesh helpers for rounded props, trunks and foliage.</summary>
    public static class MeshFactory
    {
        static readonly Dictionary<string, Mesh> roundedCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Mesh> foliageCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<int, Mesh> cylinderCache = new Dictionary<int, Mesh>();

        public static Mesh RoundedBox(Vector3 size, float radius, int seg = 2)
        {
            string key = $"{size.x:F3}_{size.y:F3}_{size.z:F3}_{radius:F3}_{seg}";
            if (roundedCache.TryGetValue(key, out var cached)) return cached;

            float r = Mathf.Min(radius, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.49f);
            Vector3 half = size * 0.5f;
            Vector3 inner = Vector3.Max(half - Vector3.one * r, Vector3.zero);
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();

            for (int axis = 0; axis < 3; axis++)
            {
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int start = verts.Count;
                    for (int iv = 0; iv <= seg; iv++)
                    for (int iu = 0; iu <= seg; iu++)
                    {
                        float u = iu / (float)seg, v = iv / (float)seg;
                        Vector3 p = Vector3.zero;
                        p[axis] = sign; p[ua] = u * 2f - 1f; p[va] = v * 2f - 1f;
                        Vector3 scaled = Vector3.Scale(p, half);
                        Vector3 clamped = new Vector3(Mathf.Clamp(scaled.x, -inner.x, inner.x), Mathf.Clamp(scaled.y, -inner.y, inner.y), Mathf.Clamp(scaled.z, -inner.z, inner.z));
                        Vector3 dir = (scaled - clamped).normalized;
                        verts.Add(clamped + dir * r);
                        norms.Add(dir.sqrMagnitude < 0.001f ? Vector3.up : dir);
                        uvs.Add(new Vector2(u, v));
                    }
                    for (int iv = 0; iv < seg; iv++)
                    for (int iu = 0; iu < seg; iu++)
                    {
                        int i00 = start + iv * (seg + 1) + iu;
                        int i10 = i00 + 1;
                        int i01 = i00 + (seg + 1);
                        int i11 = i01 + 1;
                        if (sign > 0) { tris.Add(i00); tris.Add(i10); tris.Add(i11); tris.Add(i00); tris.Add(i11); tris.Add(i01); }
                        else { tris.Add(i00); tris.Add(i11); tris.Add(i10); tris.Add(i00); tris.Add(i01); tris.Add(i11); }
                    }
                }
            }
            var m = new Mesh { name = "Rounded_" + key };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            roundedCache[key] = m;
            return m;
        }

        public static Mesh TaperedCylinder(float radiusBottom, float radiusTop, float height, int segments = 8)
        {
            int key = Mathf.RoundToInt(height * 1000) * 31 + Mathf.RoundToInt(radiusBottom * 1000) * 7 + Mathf.RoundToInt(radiusTop * 1000) + segments * 13;
            if (cylinderCache.TryGetValue(key, out var cached)) return cached;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float half = height * 0.5f;
            float slope = (radiusBottom - radiusTop) / Mathf.Max(0.001f, height);
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments; float a = t * Mathf.PI * 2f;
                Vector3 n = new Vector3(Mathf.Cos(a), slope, Mathf.Sin(a)).normalized;
                verts.Add(new Vector3(Mathf.Cos(a) * radiusBottom, -half, Mathf.Sin(a) * radiusBottom)); norms.Add(n); uvs.Add(new Vector2(t, 0));
                verts.Add(new Vector3(Mathf.Cos(a) * radiusTop, half, Mathf.Sin(a) * radiusTop)); norms.Add(n); uvs.Add(new Vector2(t, 1));
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
            }
            // caps (separate vertices give crisp edge)
            AddCap(verts, norms, uvs, tris, half, radiusTop, segments, true);
            AddCap(verts, norms, uvs, tris, -half, radiusBottom, segments, false);
            var m = new Mesh { name = "Cylinder" }; m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.RecalculateBounds();
            cylinderCache[key] = m; return m;
        }

        static void AddCap(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris, float y, float radius, int segments, bool up)
        {
            if (radius <= 0.0001f) return;
            int start = verts.Count; Vector3 n = up ? Vector3.up : Vector3.down;
            verts.Add(new Vector3(0, y, 0)); norms.Add(n); uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius)); norms.Add(n); uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < segments; i++)
            {
                int a = start + 1 + i, b = a + 1;
                if (up) { tris.Add(start); tris.Add(b); tris.Add(a); } else { tris.Add(start); tris.Add(a); tris.Add(b); }
            }
        }

        /// <summary>An irregular sphere used as a foliage cluster or rock.</summary>
        public static Mesh NoisySphere(int seed, float roughness = 0.24f, int lon = 10, int lat = 7)
        {
            string key = seed + "_" + roughness.ToString("F2") + "_" + lon + "_" + lat;
            if (foliageCache.TryGetValue(key, out var cached)) return cached;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int y = 0; y <= lat; y++)
            {
                float v = y / (float)lat; float phi = (v - 0.5f) * Mathf.PI;
                for (int x = 0; x <= lon; x++)
                {
                    float u = x / (float)lon; float theta = u * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(phi) * Mathf.Cos(theta), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Sin(theta));
                    float n = Mathf.PerlinNoise(dir.x * 2.3f + seed * 1.7f + 10f, dir.y * 2.3f + dir.z * 2.1f + seed * 0.9f);
                    float n2 = Mathf.PerlinNoise(dir.x * 5.1f + 2f, (dir.y + dir.z) * 4.7f + seed);
                    float r = 1f + (n - 0.5f) * 2f * roughness + (n2 - 0.5f) * roughness * 0.55f;
                    verts.Add(dir * r); uvs.Add(new Vector2(u * 2f, v * 2f));
                }
            }
            for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int a = y * (lon + 1) + x, b = a + 1, c = a + lon + 1, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
            }
            var m = new Mesh { name = "Foliage" }; m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            foliageCache[key] = m; return m;
        }

        public static Mesh Ribbon(Vector3[] center, float width)
        {
            var verts = new Vector3[center.Length * 2]; var uvs = new Vector2[center.Length * 2]; var tris = new int[(center.Length - 1) * 6];
            float dist = 0;
            for (int i = 0; i < center.Length; i++)
            {
                Vector3 forward = i == 0 ? center[1] - center[0] : i == center.Length - 1 ? center[i] - center[i - 1] : center[i + 1] - center[i - 1];
                forward.y = 0; forward.Normalize();
                Vector3 right = new Vector3(forward.z, 0, -forward.x);
                if (i > 0) dist += Vector3.Distance(center[i], center[i - 1]);
                verts[i * 2] = center[i] - right * width * 0.5f; verts[i * 2 + 1] = center[i] + right * width * 0.5f;
                uvs[i * 2] = new Vector2(0, dist / 4f); uvs[i * 2 + 1] = new Vector2(width / 4f, dist / 4f);
                if (i < center.Length - 1)
                {
                    int t = i * 6; int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                    tris[t] = a; tris[t + 1] = c; tris[t + 2] = b; tris[t + 3] = b; tris[t + 4] = c; tris[t + 5] = d;
                }
            }
            var m = new Mesh { name = "Ribbon" }; m.vertices = verts; m.uv = uvs; m.triangles = tris; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>A clump of thin grass, reed or fern blades. Each blade is a bent, tapered strip with two faces.</summary>
        public static Mesh GrassClump(int seed, int blades, float height, float width, float spread)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var rng = new System.Random(seed * 7919 + 13);
            for (int b = 0; b < blades; b++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rad = (float)rng.NextDouble() * spread;
                Vector3 b0 = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
                float lean = ((float)rng.NextDouble() - 0.5f) * 0.85f;
                float h = height * (0.62f + (float)rng.NextDouble() * 0.55f);
                float w = width * (0.75f + (float)rng.NextDouble() * 0.5f);
                Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Vector3 leanDir = new Vector3(-side.z, 0f, side.x);
                int start = verts.Count;
                const int segs = 3;
                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    float hw = w * 0.5f * Mathf.Pow(1f - t, 0.85f);
                    Vector3 c = b0 + Vector3.up * (h * t) + leanDir * (lean * h * t * t);
                    verts.Add(c - side * hw); uvs.Add(new Vector2(0f, t));
                    verts.Add(c + side * hw); uvs.Add(new Vector2(1f, t));
                }
                for (int s = 0; s < segs; s++)
                {
                    int a = start + s * 2, b1 = a + 1, c1 = a + 2, d = a + 3;
                    tris.Add(a); tris.Add(c1); tris.Add(b1); tris.Add(b1); tris.Add(c1); tris.Add(d);
                    tris.Add(a); tris.Add(b1); tris.Add(c1); tris.Add(b1); tris.Add(d); tris.Add(c1);
                }
            }
            var m = new Mesh { name = "GrassClump" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
