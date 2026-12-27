using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    public static class WorldBuilder
    {
        public static void Build(Game game, Transform root)
        {
            BuildTerrain(root);
            BuildWater(root);
            BuildRoadDashes(root);
            BuildTrees(root);
            BuildRocks(root);
            BuildResourceNodes(root);
            BuildCamp(game, root);
            BuildHouses(game, root);
            BuildWrecks(game, root);
            BuildWaterSources(root);
            BuildNPCs(root);
        }

        // ---------- Terrain ----------
        static void BuildTerrain(Transform root)
        {
            int res = 180;
            int n = res + 1;
            float[,] hs = new float[n, n];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    float wx = -WorldData.Half + (x / (float)res) * WorldData.Size;
                    float wz = -WorldData.Half + (z / (float)res) * WorldData.Size;
                    hs[x, z] = WorldData.Height(wx, wz);
                }
            Vector3[] verts = new Vector3[n * n];
            Vector2[] uvs = new Vector2[n * n];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    int i = z * n + x;
                    float wx = -WorldData.Half + (x / (float)res) * WorldData.Size;
                    float wz = -WorldData.Half + (z / (float)res) * WorldData.Size;
                    verts[i] = new Vector3(wx, hs[x, z], wz);
                    uvs[i] = new Vector2(wx / WorldData.Size + 0.5f, wz / WorldData.Size + 0.5f);
                }
            int[] tris = new int[res * res * 6];
            int ti = 0;
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    int a = z * n + x, b = a + 1, c = a + n, d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            Mesh mesh = new Mesh();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("Terrain");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            Texture2D tex = BuildTerrainTexture(384);
            Material m = Mats.LitTextured(Color.white, tex, 0.05f);
            if (m != null) mr.sharedMaterial = m;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }

        static Texture2D BuildTerrainTexture(int size)
        {
            Color[] px = new Color[size * size];
            for (int z = 0; z < size; z++)
                for (int x = 0; x < size; x++)
                {
                    float wx = -WorldData.Half + (x + 0.5f) / size * WorldData.Size;
                    float wz = -WorldData.Half + (z + 0.5f) / size * WorldData.Size;
                    float H = WorldData.Height(wx, wz);
                    float rd = WorldData.DistToRoad(wx, wz);
                    float dl = WorldData.DistToLake(wx, wz);
                    float n1 = Mathf.PerlinNoise(wx * 0.05f + 11f, wz * 0.05f + 11f);
                    float n2 = Mathf.PerlinNoise(wx * 0.21f + 77f, wz * 0.21f + 77f);
                    Color grass = Color.Lerp(new Color(0.22f, 0.34f, 0.13f), new Color(0.37f, 0.45f, 0.18f), n1);
                    grass = Color.Lerp(grass, new Color(0.15f, 0.27f, 0.11f), n2 * 0.25f);
                    Color dry = new Color(0.55f, 0.47f, 0.28f);
                    Color rock = Color.Lerp(new Color(0.34f, 0.32f, 0.30f), new Color(0.5f, 0.48f, 0.45f), n1);
                    Color snow = new Color(0.9f, 0.92f, 0.95f);
                    Color c = Color.Lerp(grass, dry, Mathf.Clamp01((H - 10f) / 18f) * 0.6f);
                    c = Color.Lerp(c, rock, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22f, 34f, H)));
                    c = Color.Lerp(c, snow, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(42f, 50f, H)));
                    if (dl < 54f) c = Color.Lerp(new Color(0.6f, 0.54f, 0.38f), c, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(38f, 54f, dl)));
                    if (rd < 7.5f) c = Color.Lerp(new Color(0.42f, 0.36f, 0.27f), c, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.6f, 7.5f, rd)));
                    if (rd < 4.6f) c = Color.Lerp(new Color(0.15f, 0.15f, 0.16f), new Color(0.22f, 0.22f, 0.23f), n2);
                    px[z * size + x] = c;
                }
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            return tex;
        }

        static void BuildWater(Transform root)
        {
            GameObject w = Make.Cyl("LakeWater", root, new Vector3(WorldData.Lake.x, WorldData.WaterY, WorldData.Lake.y), WorldData.LakeRadius - 1f, 0.04f, new Color(0.15f, 0.4f, 0.55f), 0f, 0.9f);
            Make.NoCollider(w);
            Material wm = Mats.Water();
            if (wm != null) w.GetComponent<Renderer>().sharedMaterial = wm;
        }

        static void BuildRoadDashes(Transform root)
        {
            var parent = new GameObject("RoadDashes").transform;
            parent.SetParent(root, false);
            int count = 96;
            for (int i = 0; i < count; i++)
            {
                float t = (i / (float)count) * Mathf.PI * 2f;
                float e;
                Vector3 p = WorldData.RoadPos(t, out e);
                Vector3 p2 = WorldData.RoadPos(t + 0.02f, out e);
                Vector3 dir = p2 - p; dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) continue;
                GameObject d = Make.Box("Dash", parent, p + Vector3.up * 0.05f, new Vector3(0.18f, 0.04f, 2.0f), new Color(0.9f, 0.85f, 0.6f), 0f, 0.1f);
                d.transform.rotation = Quaternion.LookRotation(dir.normalized);
                Make.NoCollider(d);
            }
        }

        // ---------- Vegetation ----------
        static void BuildTrees(Transform root)
        {
            var parent = new GameObject("Trees").transform;
            parent.SetParent(root, false);
            var rng = new System.Random(1234);
            int count = 0, tries = 0;
            while (count < 270 && tries < 9000)
            {
                tries++;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rr = 34f + (float)rng.NextDouble() * 205f;
                float x = Mathf.Cos(ang) * rr, z = Mathf.Sin(ang) * rr;
                if (Mathf.Abs(x) > 280f || Mathf.Abs(z) > 280f) continue;
                if (WorldData.DistToRoad(x, z) < 9f) continue;
                if (WorldData.DistToLake(x, z) < 54f) continue;
                if (WorldData.DistToNearestHouse(x, z) < 15f) continue;
                float h = WorldData.Height(x, z);
                if (h > 38f) continue;
                float dens = Mathf.PerlinNoise(x * 0.012f + 40f, z * 0.012f + 40f);
                if (dens < 0.42f) continue;
                MakeTree(parent, new Vector3(x, h, z), rng, 0.8f + (float)rng.NextDouble() * 0.6f);
                count++;
            }
        }

        static void MakeTree(Transform parent, Vector3 pos, System.Random rng, float s)
        {
            var rootGo = new GameObject("Tree");
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.position = pos;
            rootGo.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            rootGo.transform.localScale = Vector3.one * s;
            Transform tr = rootGo.transform;
            Make.Cyl("Trunk", tr, new Vector3(0f, 1.6f, 0f), 0.22f, 3.2f, new Color(0.28f, 0.2f, 0.13f), 0f, 0.1f);
            if (rng.NextDouble() < 0.65)
            {
                Color g = Color.Lerp(new Color(0.1f, 0.24f, 0.11f), new Color(0.2f, 0.34f, 0.16f), (float)rng.NextDouble());
                Make.Cone("L1", tr, new Vector3(0f, 2.2f, 0f), 1.9f, 2.6f, g);
                Make.Cone("L2", tr, new Vector3(0f, 3.6f, 0f), 1.5f, 2.3f, g);
                Make.Cone("L3", tr, new Vector3(0f, 4.9f, 0f), 1.0f, 2.0f, g);
            }
            else
            {
                Color g = Color.Lerp(new Color(0.2f, 0.36f, 0.14f), new Color(0.34f, 0.44f, 0.16f), (float)rng.NextDouble());
                GameObject a = Make.Ball("Crown", tr, new Vector3(0f, 4.2f, 0f), new Vector3(3.4f, 3.0f, 3.4f), g);
                GameObject b = Make.Ball("Crown2", tr, new Vector3(0.9f, 3.4f, 0.4f), new Vector3(2.2f, 2.0f, 2.2f), g);
                GameObject c = Make.Ball("Crown3", tr, new Vector3(-0.7f, 3.5f, -0.5f), new Vector3(2.0f, 1.8f, 2.0f), g);
                Make.NoCollider(a); Make.NoCollider(b); Make.NoCollider(c);
            }
        }

        static void BuildRocks(Transform root)
        {
            var parent = new GameObject("Rocks").transform;
            parent.SetParent(root, false);
            var rng = new System.Random(99);
            int count = 0, tries = 0;
            while (count < 55 && tries < 2000)
            {
                tries++;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rr = 22f + (float)rng.NextDouble() * 190f;
                float x = Mathf.Cos(ang) * rr, z = Mathf.Sin(ang) * rr;
                if (WorldData.DistToRoad(x, z) < 9f) continue;
                if (WorldData.DistToLake(x, z) < 52f) continue;
                if (WorldData.DistToNearestHouse(x, z) < 16f) continue;
                float h = WorldData.Height(x, z);
                float s = 1.4f + (float)rng.NextDouble() * 2.6f;
                Color c = Color.Lerp(new Color(0.36f, 0.35f, 0.33f), new Color(0.5f, 0.48f, 0.45f), (float)rng.NextDouble());
                GameObject r = Make.Ball("Rock", parent, new Vector3(x, h + s * 0.25f, z), new Vector3(s * 1.3f, s, s * 1.1f), c, 0f, 0.12f);
                r.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 40f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 40f);
                count++;
            }
        }

        static bool ValidSpot(float x, float z, float minRoad, float minLake, float minHouse, float minCamp)
        {
            if (Mathf.Abs(x) > 250f || Mathf.Abs(z) > 250f) return false;
            if (WorldData.DistToRoad(x, z) < minRoad) return false;
            if (WorldData.DistToLake(x, z) < minLake) return false;
            if (WorldData.DistToNearestHouse(x, z) < minHouse) return false;
            if (Mathf.Sqrt(x * x + z * z) < minCamp) return false;
            return true;
        }

        // ---------- Resource nodes ----------
        static void BuildResourceNodes(Transform root)
        {
            var parent = new GameObject("Resources").transform;
            parent.SetParent(root, false);
            var rng = new System.Random(4242);
            // Hand placed near camp
            BerryBush(parent, new Vector3(13f, WorldData.CampY, 9f));
            BerryBush(parent, new Vector3(-11f, WorldData.CampY, 11f));
            ScrapPile(parent, new Vector3(6f, WorldData.CampY, 9f));
            WoodPile(parent, new Vector3(-5f, WorldData.CampY, 8f));

            int placed = 0, tries = 0;
            while (placed < 18 && tries < 3000)
            {
                tries++;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rr = 30f + (float)rng.NextDouble() * 150f;
                float x = Mathf.Cos(ang) * rr, z = Mathf.Sin(ang) * rr;
                if (!ValidSpot(x, z, 7f, 55f, 14f, 30f)) continue;
                float h = WorldData.Height(x, z);
                if (h > 30f) continue;
                BerryBush(parent, new Vector3(x, h, z));
                placed++;
            }
            placed = 0; tries = 0;
            while (placed < 12 && tries < 3000)
            {
                tries++;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rr = 30f + (float)rng.NextDouble() * 170f;
                float x = Mathf.Cos(ang) * rr, z = Mathf.Sin(ang) * rr;
                if (!ValidSpot(x, z, 6f, 55f, 12f, 30f)) continue;
                ScrapPile(parent, new Vector3(x, WorldData.Height(x, z), z));
                placed++;
            }
            placed = 0; tries = 0;
            while (placed < 16 && tries < 3000)
            {
                tries++;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rr = 28f + (float)rng.NextDouble() * 170f;
                float x = Mathf.Cos(ang) * rr, z = Mathf.Sin(ang) * rr;
                if (!ValidSpot(x, z, 6f, 55f, 12f, 28f)) continue;
                if (WorldData.Height(x, z) > 35f) continue;
                WoodPile(parent, new Vector3(x, WorldData.Height(x, z), z));
                placed++;
            }
        }

        static void BerryBush(Transform parent, Vector3 pos)
        {
            GameObject rootGo = Make.Root("BerryBush", parent, pos, new Vector3(1.8f, 1.2f, 1.8f), new Vector3(0f, 0.6f, 0f));
            Transform t = rootGo.transform;
            Make.Ball("Leaves", t, new Vector3(0f, 0.65f, 0f), new Vector3(1.7f, 1.15f, 1.7f), new Color(0.14f, 0.3f, 0.12f), 0f, 0.1f);
            var berries = new List<GameObject>();
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f;
                float y = 0.7f + 0.3f * Mathf.Sin(i * 2.1f);
                GameObject b = Make.Ball("Berry", t, new Vector3(Mathf.Cos(a) * 0.72f, y, Mathf.Sin(a) * 0.72f), Vector3.one * 0.16f, new Color(0.75f, 0.1f, 0.2f), 0f, 0.5f);
                berries.Add(b);
            }
            Make.NoRay(rootGo);
            Make.StripChildColliders(rootGo);
            var rn = rootGo.AddComponent<ResourceNode>();
            rn.item = ItemId.Berry; rn.amount = 2; rn.respawn = 120f; rn.hideOnDeplete = berries.ToArray();
        }

        static void ScrapPile(Transform parent, Vector3 pos)
        {
            GameObject rootGo = Make.Root("ScrapPile", parent, pos, new Vector3(1.3f, 0.7f, 1.3f), new Vector3(0f, 0.35f, 0f));
            Transform t = rootGo.transform;
            Color rust = new Color(0.45f, 0.28f, 0.18f);
            Color rust2 = new Color(0.35f, 0.36f, 0.38f);
            GameObject a = Make.Box("S1", t, new Vector3(0f, 0.18f, 0f), new Vector3(1.0f, 0.14f, 0.7f), rust, 0.4f, 0.25f);
            GameObject b = Make.Box("S2", t, new Vector3(0.1f, 0.36f, 0.1f), new Vector3(0.8f, 0.12f, 0.6f), rust2, 0.5f, 0.3f);
            GameObject c = Make.Cyl("S3", t, new Vector3(-0.25f, 0.5f, -0.1f), 0.1f, 0.7f, rust, 0.4f, 0.2f);
            a.transform.localRotation = Quaternion.Euler(8f, 20f, 4f);
            b.transform.localRotation = Quaternion.Euler(-6f, -30f, 5f);
            c.transform.localRotation = Quaternion.Euler(70f, 0f, 20f);
            Make.NoRay(rootGo);
            Make.StripChildColliders(rootGo);
            var rn = rootGo.AddComponent<ResourceNode>();
            rn.item = ItemId.Scrap; rn.amount = 2; rn.respawn = 240f; rn.hideOnDeplete = new GameObject[] { a, b, c };
        }

        static void WoodPile(Transform parent, Vector3 pos)
        {
            GameObject rootGo = Make.Root("WoodPile", parent, pos, new Vector3(1.3f, 0.6f, 0.9f), new Vector3(0f, 0.3f, 0f));
            Transform t = rootGo.transform;
            Color wood = new Color(0.42f, 0.3f, 0.18f);
            GameObject a = Make.Cyl("W1", t, new Vector3(0f, 0.12f, 0f), 0.11f, 1.1f, wood, 0f, 0.1f);
            GameObject b = Make.Cyl("W2", t, new Vector3(0.05f, 0.12f, 0.24f), 0.1f, 1.0f, wood, 0f, 0.1f);
            GameObject c = Make.Cyl("W3", t, new Vector3(-0.04f, 0.32f, 0.1f), 0.11f, 1.1f, wood, 0f, 0.1f);
            a.transform.localRotation = Quaternion.Euler(0f, 12f, 90f);
            b.transform.localRotation = Quaternion.Euler(0f, -8f, 90f);
            c.transform.localRotation = Quaternion.Euler(0f, 4f, 90f);
            Make.NoRay(rootGo);
            Make.StripChildColliders(rootGo);
            var rn = rootGo.AddComponent<ResourceNode>();
            rn.item = ItemId.Wood; rn.amount = 2; rn.respawn = 180f; rn.hideOnDeplete = new GameObject[] { a, b, c };
        }

        // ---------- Camp ----------
        static void BuildCamp(Game game, Transform root)
        {
            var parent = new GameObject("Camp").transform;
            parent.SetParent(root, false);
            float y = WorldData.CampY;

            // Campfire
            GameObject fire = Make.Root("Campfire", parent, new Vector3(0f, y, -3f), new Vector3(1.2f, 0.7f, 1.2f), new Vector3(0f, 0.35f, 0f));
            Transform ft = fire.transform;
            Color log = new Color(0.3f, 0.2f, 0.12f);
            for (int i = 0; i < 3; i++)
            {
                GameObject l = Make.Cyl("Log", ft, new Vector3(0f, 0.16f + i * 0.07f, 0f), 0.09f, 0.9f, log, 0f, 0.1f);
                l.transform.localRotation = Quaternion.Euler(0f, i * 60f, 80f);
            }
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f;
                Make.Ball("Stone", ft, new Vector3(Mathf.Cos(a) * 0.55f, 0.08f, Mathf.Sin(a) * 0.55f), new Vector3(0.3f, 0.22f, 0.3f), new Color(0.4f, 0.39f, 0.37f), 0f, 0.1f);
            }
            Make.Ball("Embers", ft, new Vector3(0f, 0.2f, 0f), new Vector3(0.45f, 0.18f, 0.45f), new Color(0.2f, 0.1f, 0.05f), 0f, 0.1f).GetComponent<Renderer>().sharedMaterial = Mats.Emissive(new Color(0.2f, 0.1f, 0.05f), new Color(1f, 0.45f, 0.1f), 3f);
            Light fl = Make.PointLight("FireLight", ft, new Vector3(0f, 0.9f, 0f), new Color(1f, 0.55f, 0.22f), 7f, 16f);
            Make.NoRay(fire);
            Make.StripChildColliders(fire);
            var cf = fire.AddComponent<Campfire>();
            cf.fireLight = fl;
            game.campfires.Add(cf);

            // Tent
            GameObject tent = new GameObject("Tent");
            tent.transform.SetParent(parent, false);
            tent.transform.position = new Vector3(-7f, y, 2f);
            tent.transform.rotation = Quaternion.Euler(0f, 70f, 0f);
            Color canvas = new Color(0.36f, 0.42f, 0.28f);
            GameObject sideA = Make.Box("TentA", tent.transform, new Vector3(-0.95f, 0.95f, 0f), new Vector3(0.08f, 2.35f, 3.2f), canvas, 0f, 0.1f);
            sideA.transform.localRotation = Quaternion.Euler(0f, 0f, -52f);
            GameObject sideB = Make.Box("TentB", tent.transform, new Vector3(0.95f, 0.95f, 0f), new Vector3(0.08f, 2.35f, 3.2f), canvas, 0f, 0.1f);
            sideB.transform.localRotation = Quaternion.Euler(0f, 0f, 52f);
            Make.Box("Bedroll", tent.transform, new Vector3(0f, 0.08f, 0f), new Vector3(1.3f, 0.12f, 2.4f), new Color(0.45f, 0.2f, 0.18f), 0f, 0.1f);

            // Starter crate
            LootContainer crate = MakeCrate(parent, new Vector3(3f, y, 3f), 0.95f, 0.75f, 0.95f, new Color(0.5f, 0.36f, 0.2f));
            crate.id = "starter";
            crate.label = "Supply Crate";
            crate.table = new LootEntry[]
            {
                new LootEntry { id = ItemId.DuctTape, min = 2, max = 2 },
                new LootEntry { id = ItemId.Scrap, min = 4, max = 4 },
                new LootEntry { id = ItemId.CannedBeans, min = 2, max = 2 },
                new LootEntry { id = ItemId.WaterBottle, min = 2, max = 2 },
                new LootEntry { id = ItemId.Cloth, min = 2, max = 2 },
                new LootEntry { id = ItemId.Wood, min = 4, max = 4 },
            };
            game.containers.Add(crate);

            // Rain barrel
            GameObject barrel = Make.Root("RainBarrel", parent, new Vector3(-3.5f, y, 0.5f), new Vector3(0.95f, 1.15f, 0.95f), new Vector3(0f, 0.6f, 0f));
            Make.Cyl("BarrelBody", barrel.transform, new Vector3(0f, 0.57f, 0f), 0.45f, 1.1f, new Color(0.2f, 0.32f, 0.42f), 0.3f, 0.35f);
            Make.Cyl("BarrelTop", barrel.transform, new Vector3(0f, 1.1f, 0f), 0.47f, 0.06f, new Color(0.16f, 0.25f, 0.33f), 0.3f, 0.3f);
            Make.NoRay(barrel);
            Make.StripChildColliders(barrel);
            var ws = barrel.AddComponent<WaterSource>();
            ws.gives = ItemId.WaterBottle; ws.amount = 1; ws.label = "Rain Barrel";
        }

        static LootContainer MakeCrate(Transform parent, Vector3 pos, float w, float h, float d, Color c)
        {
            GameObject rootGo = Make.Root("Crate", parent, pos, new Vector3(w, h, d), new Vector3(0f, h * 0.5f, 0f));
            Transform t = rootGo.transform;
            Make.Box("Body", t, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), c, 0f, 0.15f);
            Make.Box("Lid", t, new Vector3(0f, h + 0.03f, 0f), new Vector3(w + 0.06f, 0.07f, d + 0.06f), c * 0.8f, 0f, 0.15f);
            Make.NoRay(rootGo);
            Make.StripChildColliders(rootGo);
            return rootGo.AddComponent<LootContainer>();
        }

        // ---------- Abandoned houses ----------
        static void BuildHouses(Game game, Transform root)
        {
            var parent = new GameObject("Houses").transform;
            parent.SetParent(root, false);
            var rng = new System.Random(777);
            Color[] walls = { new Color(0.62f, 0.58f, 0.5f), new Color(0.5f, 0.45f, 0.4f), new Color(0.55f, 0.5f, 0.42f), new Color(0.42f, 0.44f, 0.44f), new Color(0.58f, 0.48f, 0.4f) };
            for (int i = 0; i < WorldData.HousePos.Length; i++)
            {
                Vector2 hp = WorldData.HousePos[i];
                float y = WorldData.PadY(i);
                float yaw = (float)rng.NextDouble() * 360f;
                GameObject house = new GameObject("House" + i);
                house.transform.SetParent(parent, false);
                house.transform.position = new Vector3(hp.x, y, hp.y);
                house.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                Transform t = house.transform;
                Color wc = walls[i % walls.Length];
                Color roofC = new Color(0.25f, 0.25f, 0.27f);
                // Floor
                Make.Box("Floor", t, new Vector3(0f, 0.12f, 0f), new Vector3(9.2f, 0.25f, 7.2f), new Color(0.45f, 0.44f, 0.42f), 0f, 0.1f);
                // Walls
                Make.Box("WallBack", t, new Vector3(0f, 1.62f, -3.475f), new Vector3(9f, 3f, 0.25f), wc, 0f, 0.08f);
                Make.Box("WallLeft", t, new Vector3(-4.475f, 1.62f, 0f), new Vector3(0.25f, 3f, 7f), wc, 0f, 0.08f);
                Make.Box("WallRight", t, new Vector3(4.475f, 1.62f, 0f), new Vector3(0.25f, 3f, 7f), wc, 0f, 0.08f);
                Make.Box("WallFrontL", t, new Vector3(-2.7f, 1.62f, 3.475f), new Vector3(3.6f, 3f, 0.25f), wc, 0f, 0.08f);
                Make.Box("WallFrontR", t, new Vector3(2.7f, 1.62f, 3.475f), new Vector3(3.6f, 3f, 0.25f), wc, 0f, 0.08f);
                Make.Box("Lintel", t, new Vector3(0f, 2.72f, 3.475f), new Vector3(1.8f, 0.8f, 0.25f), wc, 0f, 0.08f);
                // Roof
                Make.Box("Roof", t, new Vector3(0f, 3.32f, 0f), new Vector3(9.8f, 0.3f, 7.8f), roofC, 0f, 0.12f);
                // Windows (dark glass boxes)
                Color glass = new Color(0.08f, 0.12f, 0.16f);
                Make.Box("WinL", t, new Vector3(-4.62f, 1.85f, 1.2f), new Vector3(0.05f, 0.9f, 1.2f), glass, 0f, 0.9f);
                Make.Box("WinR", t, new Vector3(4.62f, 1.85f, -1.2f), new Vector3(0.05f, 0.9f, 1.2f), glass, 0f, 0.9f);
                Make.Box("WinB", t, new Vector3(1.8f, 1.85f, -3.62f), new Vector3(1.2f, 0.9f, 0.05f), glass, 0f, 0.9f);

                // Loot crate inside
                LootContainer crate = MakeCrate(t, new Vector3(2.6f, 0f, -2.2f), 0.95f, 0.75f, 0.95f, new Color(0.42f, 0.3f, 0.18f));
                crate.id = "house_" + i;
                crate.label = "Old Crate";
                var table = new List<LootEntry>
                {
                    new LootEntry { id = ItemId.Scrap, min = 2, max = 5 },
                    new LootEntry { id = ItemId.Cloth, min = 1, max = 3, chance = 0.8f },
                    new LootEntry { id = ItemId.DuctTape, min = 1, max = 2, chance = 0.6f },
                    new LootEntry { id = ItemId.CannedBeans, min = 1, max = 2, chance = 0.7f },
                    new LootEntry { id = ItemId.Wood, min = 1, max = 4, chance = 0.6f },
                    new LootEntry { id = ItemId.Berry, min = 1, max = 3, chance = 0.4f },
                };
                crate.table = table.ToArray();
                game.containers.Add(crate);

                // Old backpack
                GameObject bp = Make.Root("OldBackpack", t, new Vector3(-2.9f, 0f, 1.8f), new Vector3(0.7f, 0.6f, 0.5f), new Vector3(0f, 0.3f, 0f));
                Make.Box("Bag", bp.transform, new Vector3(0f, 0.3f, 0f), new Vector3(0.55f, 0.55f, 0.35f), new Color(0.3f, 0.25f, 0.18f), 0f, 0.1f);
                Make.NoRay(bp);
                Make.StripChildColliders(bp);
                LootContainer bag = bp.AddComponent<LootContainer>();
                bag.id = "house_backpack_" + i;
                bag.label = "Old Backpack";
                bag.table = new LootEntry[]
                {
                    new LootEntry { id = ItemId.Cloth, min = 1, max = 2, chance = 0.8f },
                    new LootEntry { id = ItemId.DuctTape, min = 1, max = 1, chance = 0.5f },
                    new LootEntry { id = ItemId.CannedBeans, min = 1, max = 1, chance = 0.5f },
                    new LootEntry { id = ItemId.WaterBottle, min = 1, max = 1, chance = 0.5f },
                    new LootEntry { id = ItemId.Medicine, min = 1, max = 1, chance = 0.25f },
                };
                game.containers.Add(bag);
            }
        }

        // ---------- Road wrecks ----------
        static void BuildWrecks(Game game, Transform root)
        {
            var parent = new GameObject("Wrecks").transform;
            parent.SetParent(root, false);
            float[] ts = { 0.4f, 1.6f, 2.7f, 3.9f, 5.1f };
            float[] side = { 2.5f, -2.5f, 2.5f, -2.5f, 2.5f };
            ItemId[] guaranteed = { ItemId.Battery, ItemId.Tire, ItemId.Radiator, ItemId.EnginePart, ItemId.FuelCan };
            Color[] paints = { new Color(0.42f, 0.3f, 0.22f), new Color(0.3f, 0.36f, 0.38f), new Color(0.45f, 0.4f, 0.3f), new Color(0.36f, 0.28f, 0.25f), new Color(0.3f, 0.32f, 0.28f) };
            var rng = new System.Random(555);
            for (int i = 0; i < ts.Length; i++)
            {
                float t = ts[i];
                float e;
                Vector3 p = WorldData.RoadPos(t, out e);
                Vector3 p2;
                float e2;
                p2 = WorldData.RoadPos(t + 0.02f, out e2);
                Vector3 dir = p2 - p; dir.y = 0f; dir.Normalize();
                Vector3 normal = new Vector3(dir.z, 0f, -dir.x);
                Vector3 pos = p + normal * side[i];
                GameObject wreck = new GameObject("Wreck" + i);
                wreck.transform.SetParent(parent, false);
                wreck.transform.position = new Vector3(pos.x, e - 0.05f, pos.z);
                wreck.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + ((float)rng.NextDouble() * 16f - 8f), 0f);
                Transform wt = wreck.transform;
                Color paint = paints[i];
                Make.Box("Body", wt, new Vector3(0f, 0.85f, 0f), new Vector3(1.9f, 1.2f, 4.2f), paint, 0.3f, 0.2f);
                Make.Box("Cab", wt, new Vector3(0f, 1.62f, -0.3f), new Vector3(1.75f, 0.62f, 1.9f), paint * 0.9f, 0.3f, 0.2f);
                Make.Box("Windshield", wt, new Vector3(0f, 1.6f, 0.72f), new Vector3(1.55f, 0.45f, 0.06f), new Color(0.1f, 0.14f, 0.18f), 0f, 0.9f);
                Color tireC = new Color(0.08f, 0.08f, 0.09f);
                for (int w = 0; w < 4; w++)
                {
                    float sx = (w % 2 == 0) ? -0.95f : 0.95f;
                    float sz = w < 2 ? 1.35f : -1.35f;
                    GameObject wheel = Make.Cyl("Wheel", wt, new Vector3(sx, 0.38f, sz), 0.38f, 0.28f, tireC, 0f, 0.05f);
                    wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
                Make.RemoveColliders(wt);

                GameObject rootGo = Make.Root("WreckLoot" + i, wt, Vector3.zero, new Vector3(2.2f, 1.9f, 4.4f), new Vector3(0f, 1.0f, 0f));
                var lc = rootGo.AddComponent<LootContainer>();
                lc.id = "wreck_" + i;
                lc.label = "Wrecked Van";
                lc.table = new LootEntry[]
                {
                    new LootEntry { id = guaranteed[i], min = 1, max = 1 },
                    new LootEntry { id = ItemId.Scrap, min = 2, max = 4 },
                    new LootEntry { id = ItemId.FuelCan, min = 1, max = 1, chance = 0.8f },
                    new LootEntry { id = ItemId.DuctTape, min = 1, max = 1, chance = 0.5f },
                };
                game.containers.Add(lc);
            }
        }

        // ---------- Water sources at the lake ----------
        static void BuildWaterSources(Transform root)
        {
            var parent = new GameObject("WaterSources").transform;
            parent.SetParent(root, false);
            Vector2[] dirs = { new Vector2(0.79f, -0.61f), new Vector2(0.15f, 1f), new Vector2(-1f, -0.1f) };
            for (int i = 0; i < dirs.Length; i++)
            {
                Vector2 d = dirs[i].normalized;
                float x = WorldData.Lake.x + d.x * 42f;
                float z = WorldData.Lake.y + d.y * 42f;
                float y = Mathf.Max(WorldData.Height(x, z), WorldData.WaterY);
                GameObject w = Make.Root("LakeWaterSource" + i, parent, new Vector3(x, y, z), new Vector3(4.5f, 1.6f, 4.5f), new Vector3(0f, 0.6f, 0f));
                GameObject disc = Make.Cyl("WaterDisc", w.transform, new Vector3(0f, 0.08f, 0f), 2.2f, 0.06f, new Color(0.2f, 0.5f, 0.65f), 0f, 0.9f);
                Material wm = Mats.Water();
                if (wm != null) disc.GetComponent<Renderer>().sharedMaterial = wm;
                Make.NoRay(w);
                Make.StripChildColliders(w);
                var ws = w.AddComponent<WaterSource>();
                ws.gives = ItemId.DirtyWater; ws.amount = 1; ws.label = "Lake";
            }
        }

        // ---------- NPCs ----------
        static void BuildNPCs(Transform root)
        {
            var parent = new GameObject("NPCs").transform;
            parent.SetParent(root, false);

            NPCController.Create(parent, "Maya", new Vector3(5f, WorldData.CampY, 9f), new string[]
            {
                "Oh, a new face! Welcome to the camp. The van is yours now. It needs work.",
                "There are old wrecks on the road loop. Search them for a battery, tires, a radiator and an engine part.",
                "Bring the parts to the van and press V to install them. Then add fuel and water.",
                "At night, you can sleep in the van once you build a bed. Stay warm!",
            }, 8f);

            Vector2 h0 = WorldData.HousePos[0];
            NPCController.Create(parent, "Old Tom", new Vector3(h0.x + 7f, WorldData.PadY(0), h0.y + 6f), new string[]
            {
                "These houses were full of life once. Now they are full of scrap.",
                "Search the old crates inside. You never know what is left.",
                "I heard an engine rumbling on the north road. Might be a wreck worth checking.",
            }, 9f);

            Vector2 lk = WorldData.Lake;
            NPCController.Create(parent, "Rosa", new Vector3(lk.x + 40f, WorldData.Height(lk.x + 40f, lk.y - 18f), lk.y - 18f), new string[]
            {
                "The lake water is dirty. Boil it with wood before you drink it.",
                "I saw berries in the bushes east of here. Good for a snack, or for medicine.",
                "When it snows, sit by a fire. The cold takes you fast.",
            }, 8f);

            Vector2 h3 = WorldData.HousePos[3];
            NPCController.Create(parent, "Kai", new Vector3(h3.x + 7f, WorldData.PadY(3), h3.y - 5f), new string[]
            {
                "You can build a cabin anywhere. Press B, pick a piece and place it.",
                "You need wall, floor and roof kits. Craft them from wood with C.",
                "My cabin keeps the rain off. Yours can too.",
            }, 9f);

            float e;
            Vector3 rp = WorldData.RoadPos(2.15f, out e);
            Vector3 rp2 = WorldData.RoadPos(2.17f, out e);
            Vector3 dir = (rp2 - rp); dir.y = 0f; dir.Normalize();
            Vector3 jp = rp + new Vector3(dir.z, 0f, -dir.x) * 4.5f;
            NPCController.Create(parent, "June", new Vector3(jp.x, WorldData.Height(jp.x, jp.z), jp.z), new string[]
            {
                "I walk this road every day. The wrecks never move, but the weather always does.",
                "Seasons change every two days. Winter is hard without a warm spot.",
                "If your engine overheats, stop and let it cool. A radiator helps a lot.",
            }, 10f);
        }
    }
}
