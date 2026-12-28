using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    /// <summary>Generates the 240 m open world at runtime. Everything is deterministic, so saves only store changes.</summary>
    public class WorldBuilder : MonoBehaviour
    {
        public const float WorldSize = 240f;
        public const float WaterLevel = -0.6f;
        public const float CampHeight = 3.0f;
        public const float TownHeight = 3.6f;
        public const float StairsTop = 3.24f;   // landing height of the timber stairs above their base
        public static readonly Vector3 CampCenter = new Vector3(0f, 3f, -38f);
        public static readonly Vector3 TownCenter = new Vector3(42f, 3.6f, 33f);
        public static readonly Vector2 LakeCenter = new Vector2(-48f, 26f);

        public Light Sun;
        public Light Moon;
        public readonly List<BuildingPiece> StaticPieces = new List<BuildingPiece>();
        public readonly List<VehicleHome> Vehicles = new List<VehicleHome>();
        public readonly List<ResourceNode> Nodes = new List<ResourceNode>();
        public readonly List<PlacedObject> StaticPlaced = new List<PlacedObject>();
        public readonly List<AnimalAI> Animals = new List<AnimalAI>();
        public readonly List<NpcController> Npcs = new List<NpcController>();
        public readonly List<Destructible> Destructibles = new List<Destructible>();

        Transform terrainRoot, natureRoot, townRoot, resourcesRoot, animalsRoot, npcsRoot;

        public static float HeightAt(float x, float z)
        {
            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float hills = Mathf.PerlinNoise(x * 0.018f + 13.1f, z * 0.018f + 7.7f) * 7.8f
                        + Mathf.PerlinNoise(x * 0.052f + 3.3f, z * 0.052f + 9.1f) * 1.7f - 1.0f;
            float h = 2.8f + hills;
            float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(94f, 123f, edge));
            h += rim * rim * 34f;

            float dc = Mathf.Sqrt((x - CampCenter.x) * (x - CampCenter.x) + (z - CampCenter.z) * (z - CampCenter.z));
            float camp = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(19f, 31f, dc));
            h = Mathf.Lerp(h, CampHeight, camp);

            float dt = Mathf.Sqrt((x - TownCenter.x) * (x - TownCenter.x) + (z - TownCenter.z) * (z - TownCenter.z));
            float town = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 39f, dt));
            h = Mathf.Lerp(h, TownHeight, town);

            float dl = Mathf.Sqrt((x - LakeCenter.x) * (x - LakeCenter.x) + (z - LakeCenter.y) * (z - LakeCenter.y));
            float lake = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(15f, 29f, dl));
            h = Mathf.Lerp(h, -4.2f, lake);
            return h;
        }

        static float Dist2(float x, float z, float cx, float cz) => Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));

        public void Build()
        {
            AssetLibrary.EnsureReady();
            terrainRoot = Child("Terrain"); natureRoot = Child("Nature"); townRoot = Child("Hamlet"); resourcesRoot = Child("Resources"); animalsRoot = Child("Animals"); npcsRoot = Child("Villagers");
            BuildTerrain();
            BuildWater();
            BuildRoads();
            BuildSunAndMoon();
            BuildTrees();
            BuildRocks();
            BuildShrubs();
            BuildGroundCover();
            BuildStarterCamp();
            BuildHamlet();
            BuildWrecks();
            BuildDestructibles();
            BuildWildlifeAmbience();
            SpawnAnimals();
            NpcRoster.SpawnAll(npcsRoot, Npcs);
        }

        Transform Child(string name)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); return go.transform;
        }

        // --------------------------------------------------------------------------------------
        // Excavations: 4 x 4 m holes cut in the terrain for basements and bunkers
        // --------------------------------------------------------------------------------------
        readonly List<Vector4> excavations = new List<Vector4>();   // x, z, half size, floor height
        public int ExcavationCount => excavations.Count;
        GameObject? groundGo; Mesh? terrainMesh; MeshCollider? terrainCollider;

        public bool HasExcavationNear(Vector3 centre, float within = 4.2f)
        {
            for (int i = 0; i < excavations.Count; i++)
            {
                var ex = excavations[i];
                if (Mathf.Abs(ex.x - centre.x) < within && Mathf.Abs(ex.y - centre.z) < within) return true;
            }
            return false;
        }

        /// <summary>True when a room already exists at this cell centre on the level with this floor height.</summary>
        public bool HasExcavation(Vector3 centre, float floorY, float within = 0.6f, float floorTol = 0.8f)
        {
            for (int i = 0; i < excavations.Count; i++)
            {
                var ex = excavations[i];
                if (Mathf.Abs(ex.x - centre.x) < within && Mathf.Abs(ex.y - centre.z) < within && Mathf.Abs(ex.w - floorY) < floorTol) return true;
            }
            return false;
        }

        /// <summary>Cuts a square hole (edge = 2 x half) in the terrain mesh for a basement or bunker.</summary>
        public bool AddExcavation(Vector3 centre, float half, float floorY)
        {
            // Rooms on the same level use one cell each; a lower level can sit under a room. The hole in the
            // terrain is cut only for the top level, so a room under another room keeps its ceiling.
            for (int i = 0; i < excavations.Count; i++)
            {
                var ex = excavations[i];
                if (Mathf.Abs(ex.x - centre.x) < 0.5f && Mathf.Abs(ex.y - centre.z) < 0.5f && Mathf.Abs(ex.w - floorY) < 0.5f) return false;
            }
            excavations.Add(new Vector4(centre.x, centre.z, half, floorY));
            RebuildTerrain();
            return true;
        }

        public bool RemoveExcavation(Vector3 centre, float floorY)
        {
            bool removed = false;
            for (int i = excavations.Count - 1; i >= 0; i--)
                if (Mathf.Abs(excavations[i].x - centre.x) < 0.2f && Mathf.Abs(excavations[i].y - centre.z) < 0.2f && Mathf.Abs(excavations[i].w - floorY) < 0.5f) { excavations.RemoveAt(i); removed = true; }
            if (removed) RebuildTerrain();
            return removed;
        }

        public void ClearExcavations()
        {
            if (excavations.Count == 0) return;
            excavations.Clear(); RebuildTerrain();
        }

        // --------------------------------------------------------------------------------------
        // Terrain and water
        // --------------------------------------------------------------------------------------
        void BuildTerrain()
        {
            groundGo = new GameObject("GroundMesh"); groundGo.transform.SetParent(terrainRoot, false);
            groundGo.layer = Layers.Ground;
            groundGo.AddComponent<MeshFilter>();
            var mr = groundGo.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { AssetLibrary.Grass, AssetLibrary.Rock, AssetLibrary.Sand };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            terrainCollider = groundGo.AddComponent<MeshCollider>();
            RebuildTerrain();
        }

        /// <summary>
        /// Builds the terrain mesh (2 m grid, aligned to the 4 m build grid) from the height function and leaves
        /// out the quads that sit inside a basement or bunker, so the room below is a real hole in the ground.
        /// </summary>
        void RebuildTerrain()
        {
            const int N = 120; float cell = WorldSize / N; float half = WorldSize * 0.5f;
            var verts = new Vector3[(N + 1) * (N + 1)]; var uvs = new Vector2[verts.Length];
            for (int z = 0; z <= N; z++)
            for (int x = 0; x <= N; x++)
            {
                float wx = -half + x * cell, wz = -half + z * cell;
                int i = z * (N + 1) + x;
                verts[i] = new Vector3(wx, HeightAt(wx, wz), wz);
                uvs[i] = new Vector2(wx / 6.2f, wz / 6.2f);
            }
            var triGrass = new List<int>(); var triRock = new List<int>(); var triSand = new List<int>();
            for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                float qcx = -half + (x + 0.5f) * cell, qcz = -half + (z + 0.5f) * cell;
                bool dug = false;
                for (int e = 0; e < excavations.Count; e++)
                {
                    var ex = excavations[e];
                    // Only the top-most room of a cell opens the terrain; deeper levels keep the room above as their ceiling.
                    if (Mathf.Abs(qcx - ex.x) < ex.z && Mathf.Abs(qcz - ex.y) < ex.z && HeightAt(ex.x, ex.y) - ex.w < 4.2f) { dug = true; break; }
                }
                if (dug) continue;      // hole for a basement or bunker: the room below fills this spot
                int v00 = z * (N + 1) + x, v10 = v00 + 1, v01 = v00 + N + 1, v11 = v01 + 1;
                Vector3 a = verts[v00], b = verts[v10], c = verts[v01];
                Vector3 n = Vector3.Cross(c - a, b - a).normalized;
                float cy = (a.y + verts[v10].y + verts[v01].y + verts[v11].y) * 0.25f;
                float cx = (a.x + verts[v10].x + verts[v01].x + verts[v11].x) * 0.25f;
                float cz = (a.z + verts[v10].z + verts[v01].z + verts[v11].z) * 0.25f;
                float dl = Dist2(cx, cz, LakeCenter.x, LakeCenter.y);
                List<int> target;
                if (dl < 33f && cy > WaterLevel - 0.9f && cy < WaterLevel + 1.05f) target = triSand;
                else if (n.y < 0.78f || cy > 18.5f) target = triRock;
                else target = triGrass;
                target.Add(v00); target.Add(v01); target.Add(v11);
                target.Add(v00); target.Add(v11); target.Add(v10);
            }
            var mesh = new Mesh { name = "Terrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.uv = uvs;
            mesh.subMeshCount = 3;
            mesh.SetTriangles(triGrass, 0); mesh.SetTriangles(triRock, 1); mesh.SetTriangles(triSand, 2);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            if (groundGo != null) groundGo.GetComponent<MeshFilter>().sharedMesh = mesh;
            if (terrainCollider != null) terrainCollider.sharedMesh = mesh;
            if (terrainMesh != null) Destroy(terrainMesh);
            terrainMesh = mesh;
        }

        void BuildWater()
        {
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "LakeWater"; water.transform.SetParent(terrainRoot, false);
            water.transform.position = new Vector3(LakeCenter.x, WaterLevel, LakeCenter.y);
            water.transform.localScale = new Vector3(7f, 1f, 7f);
            var mr = water.GetComponent<MeshRenderer>(); mr.sharedMaterial = AssetLibrary.Water; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var oldCol = water.GetComponent<Collider>(); if (oldCol != null) Destroy(oldCol);
            var bc = water.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.center = new Vector3(0, 0.02f, 0); bc.size = new Vector3(10f, 0.04f, 10f);
            water.layer = Layers.Interact;
            var node = water.AddComponent<ResourceNode>();
            node.Initialize("water_lake", ResourceKind.Water, 999999f, "Lake water", false);
            Nodes.Add(node);

            // Reachable water interaction zones along the shoreline (lake radius is about 22 m).
            Vector2[] shoreDirs = { new Vector2(0.6f, -0.8f), new Vector2(0.05f, 1f), new Vector2(-1f, -0.15f) };
            for (int i = 0; i < shoreDirs.Length; i++)
            {
                Vector2 d = shoreDirs[i].normalized;
                var edge = new GameObject("WaterEdge_" + i);
                edge.transform.SetParent(resourcesRoot, false);
                edge.transform.position = new Vector3(LakeCenter.x + d.x * 21.9f, WaterLevel + 0.05f, LakeCenter.y + d.y * 21.9f);
                edge.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 0f);
                edge.layer = Layers.Interact;
                var ec = edge.AddComponent<BoxCollider>();
                ec.center = new Vector3(0f, 0.4f, 0f); ec.size = new Vector3(4.2f, 1.0f, 2.2f);
                var en = edge.AddComponent<ResourceNode>();
                en.Initialize("water_edge_" + i, ResourceKind.Water, 999999f, "Lake shore", false);
                Nodes.Add(en);
            }
        }

        static Vector3[] Resample(Vector3[] pts, float step)
        {
            var list = new List<Vector3> { pts[0] };
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1]; float len = Vector3.Distance(a, b); int n = Mathf.Max(1, Mathf.CeilToInt(len / step));
                for (int k = 1; k <= n; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, k / (float)n);
                    p.y = HeightAt(p.x, p.z) + 0.065f;
                    list.Add(p);
                }
            }
            return list.ToArray();
        }

        void BuildRoads()
        {
            var road = new GameObject("DirtRoads"); road.transform.SetParent(terrainRoot, false);
            Vector3[] main = { new Vector3(2, 0, -45), new Vector3(2, 0, -28), new Vector3(11, 0, -16), new Vector3(23, 0, -4), new Vector3(31, 0, 9), new Vector3(36, 0, 21), new Vector3(42, 0, 30) };
            AddRibbon(road.transform, "CampToHamletRoad", Resample(main, 1.4f), 4.8f);
            Vector3[] town = { new Vector3(29, 0, 33), new Vector3(38, 0, 33), new Vector3(46, 0, 34.5f), new Vector3(55, 0, 35.5f) };
            AddRibbon(road.transform, "HamletStreet", Resample(town, 1.4f), 4.2f);
            Vector3[] camp = { new Vector3(2, 0, -43), new Vector3(-2, 0, -38), new Vector3(-1.8f, 0, -34.4f) };
            AddRibbon(road.transform, "CampPath", Resample(camp, 1.0f), 2.2f);
        }

        void AddRibbon(Transform parent, string name, Vector3[] pts, float width)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var mesh = MeshFactory.Ribbon(pts, width);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = AssetLibrary.Dirt; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // The road is part of the ground: the player walks on it and items placed on it sit on the road
            // surface instead of sinking to the terrain below.
            go.layer = Layers.Ground;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // --------------------------------------------------------------------------------------
        // Sun and moon
        // --------------------------------------------------------------------------------------
        void BuildSunAndMoon()
        {
            var sunGo = new GameObject("Sun"); sunGo.transform.SetParent(transform, false);
            Sun = sunGo.AddComponent<Light>(); Sun.type = LightType.Directional; Sun.intensity = 1.25f; Sun.color = new Color(1f, 0.95f, 0.86f);
            Sun.shadows = LightShadows.Soft; Sun.shadowStrength = 0.86f; Sun.shadowBias = 0.05f; Sun.shadowNormalBias = 0.5f;
            var moonGo = new GameObject("Moon"); moonGo.transform.SetParent(transform, false);
            Moon = moonGo.AddComponent<Light>(); Moon.type = LightType.Directional; Moon.intensity = 0.18f; Moon.color = new Color(0.55f, 0.68f, 0.95f); Moon.shadows = LightShadows.None;
        }

        // --------------------------------------------------------------------------------------
        // Forest
        // --------------------------------------------------------------------------------------
        bool NearRoad(float x, float z)
        {
            Vector2[] pts = { new Vector2(2, -45), new Vector2(2, -28), new Vector2(11, -16), new Vector2(23, -4), new Vector2(31, 9), new Vector2(36, 21), new Vector2(42, 30), new Vector2(29, 33), new Vector2(38, 33), new Vector2(46, 34.5f), new Vector2(55, 35.5f) };
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1], p = new Vector2(x, z);
                Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                if (Vector2.Distance(p, a + ab * t) < 5.6f) return true;
            }
            return false;
        }

        void BuildTrees()
        {
            var rng = new System.Random(27);
            int count = 0, attempts = 0, index = 0;
            while (count < 100 && attempts++ < 2400)
            {
                float x = (float)(rng.NextDouble() * 204 - 102), z = (float)(rng.NextDouble() * 204 - 102);
                if (Mathf.Abs(x) > 104 || Mathf.Abs(z) > 104) continue;
                float h = HeightAt(x, z);
                if (h < 0.3f || h > 15f) continue;
                if (Dist2(x, z, CampCenter.x, CampCenter.z) < 24f) continue;
                if (Dist2(x, z, TownCenter.x, TownCenter.z) < 31f) continue;
                if (Dist2(x, z, LakeCenter.x, LakeCenter.y) < 29f) continue;
                if (NearRoad(x, z)) continue;
                // Keep a few clearings in the forest for wildlife and views.
                if (!(count < 12)) { float clear = Mathf.PerlinNoise(x * 0.03f + 4.2f, z * 0.03f + 8.8f); if (clear > 0.61f) continue; }
                float scale = 0.82f + (float)rng.NextDouble() * 0.48f;
                CreateTree(new Vector3(x, h, z), scale, index, rng);
                index++; count++;
            }
        }

        void CreateTree(Vector3 pos, float scale, int index, System.Random rng)
        {
            var root = new GameObject("Tree_" + index); root.transform.SetParent(resourcesRoot, false);
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0); root.layer = Layers.Interact;

            var full = new GameObject("FullTree"); full.transform.SetParent(root.transform, false); full.transform.localScale = Vector3.one * scale;
            // The crown sways a little in the wind.
            var treeSway = full.AddComponent<WindSway>(); treeSway.Amp = 0.5f; treeSway.Freq = 0.5f;
            // Two tree kinds: tall dark conifers (pine) and wide broadleaf trees (oak and beech).
            bool pine = rng.NextDouble() < 0.42;
            float trunkH = pine ? 7.8f : 4.9f;
            float trunkBase = pine ? 0.3f : 0.44f;
            float trunkTop = pine ? 0.09f : 0.22f;

            // Trunk with a flared base and buttress roots that grip the ground.
            VisualFactory.MeshObject(full.transform, "Trunk", MeshFactory.TaperedCylinder(trunkBase, trunkTop, trunkH, 12), new Vector3(0, trunkH * 0.5f, 0), Vector3.one, AssetLibrary.Bark);
            VisualFactory.MeshObject(full.transform, "RootFlare", MeshFactory.TaperedCylinder(trunkBase * 1.8f, trunkBase * 1.02f, 0.8f, 12), new Vector3(0, 0.36f, 0), Vector3.one, AssetLibrary.Bark);
            for (int r = 0; r < 5; r++)
            {
                float ang = r * 1.257f + (float)rng.NextDouble() * 0.5f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 axis = (dir + Vector3.down * 0.38f).normalized;
                Vector3 p = dir * (trunkBase * 1.35f) + Vector3.up * 0.2f;
                VisualFactory.MeshObject(full.transform, "Root", MeshFactory.TaperedCylinder(trunkBase * 0.36f, trunkBase * 0.1f, 1.0f, 7), p, Vector3.one, AssetLibrary.Bark, Quaternion.FromToRotation(Vector3.up, axis).eulerAngles);
            }

            if (pine)
            {
                // Stacked, drooping needle tiers. Each tier is a cone with a ring of boughs at its rim.
                int tiers = 8;
                for (int t = 0; t < tiers; t++)
                {
                    float f = t / (float)(tiers - 1);
                    float y = 1.6f + f * (trunkH - 2.4f);
                    float r = Mathf.Lerp(2.4f, 0.36f, f) * (0.9f + (float)rng.NextDouble() * 0.2f);
                    float h = Mathf.Lerp(2.5f, 1.3f, f);
                    VisualFactory.MeshObject(full.transform, "Needles", MeshFactory.TaperedCylinder(r, 0.02f, h, 12), new Vector3(0, y + h * 0.5f, 0), Vector3.one,
                        AssetLibrary.Foliage[(index + t) % 2 == 0 ? 2 : 0], new Vector3(0f, index * 37f + t * 53f, 0f));
                    for (int b = 0; b < 4; b++)
                    {
                        float a = b * 1.5708f + t * 0.7f + index * 0.6f;
                        Vector3 bp = new Vector3(Mathf.Cos(a) * r * 0.6f, y + h * 0.2f, Mathf.Sin(a) * r * 0.6f);
                        VisualFactory.MeshObject(full.transform, "Bough", MeshFactory.NoisySphere(20 + (index + t + b) % 9, 0.3f, 9, 6), bp,
                            new Vector3(r * 0.62f, h * 0.3f, r * 0.62f), AssetLibrary.Foliage[(index + t + b) % 4], new Vector3(a * 57f, t * 31f, b * 43f));
                    }
                }
                VisualFactory.MeshObject(full.transform, "Spire", MeshFactory.TaperedCylinder(0.3f, 0.01f, 1.2f, 9), new Vector3(0, trunkH + 0.35f, 0), Vector3.one, AssetLibrary.Foliage[index % 2 == 0 ? 2 : 0]);
            }
            else
            {
                // Broadleaf: spreading limbs, each with its own leaf spray, under a rounded crown.
                for (int b = 0; b < 6; b++)
                {
                    float ang = b * 1.047f + index * 0.7f;
                    float tilt = 0.55f + (b % 3) * 0.13f + (float)rng.NextDouble() * 0.08f;
                    Vector3 dir = new Vector3(Mathf.Cos(ang) * Mathf.Sin(tilt), Mathf.Cos(tilt), Mathf.Sin(ang) * Mathf.Sin(tilt)).normalized;
                    Vector3 basePos = new Vector3(0, 3.0f + b * 0.26f, 0);
                    VisualFactory.MeshObject(full.transform, "Branch", MeshFactory.TaperedCylinder(0.14f, 0.04f, 2.5f, 7), basePos + dir * 1.1f, Vector3.one, AssetLibrary.Bark,
                        Quaternion.FromToRotation(Vector3.up, dir).eulerAngles);
                    Vector3 tip = basePos + dir * 2.15f;
                    float tr = 0.95f + (float)rng.NextDouble() * 0.35f;
                    VisualFactory.MeshObject(full.transform, "BranchLeaves", MeshFactory.NoisySphere(20 + (index + b) % 9, 0.3f, 10, 7), tip,
                        new Vector3(tr, tr * 0.8f, tr), AssetLibrary.Foliage[(index + b) % 4], new Vector3(index * 13f + b * 21f, b * 47f, b * 31f));
                }
                int clusters = 11;
                for (int c = 0; c < clusters; c++)
                {
                    float ang = c * 2.399f + index * 0.37f;
                    float rad = c == 0 ? 0f : 1.0f + (c % 4) * 0.34f;
                    Vector3 p = new Vector3(Mathf.Cos(ang) * rad, 5.5f + (c == 0 ? 1.0f : (c % 4) * 0.34f - 0.55f), Mathf.Sin(ang) * rad);
                    float r = c == 0 ? 2.05f : 1.15f + (c % 4) * 0.2f;
                    VisualFactory.MeshObject(full.transform, "Canopy", MeshFactory.NoisySphere(20 + (index + c) % 9, 0.3f, 11, 8), p, new Vector3(r, r * 0.8f, r),
                        AssetLibrary.Foliage[(index + c) % AssetLibrary.Foliage.Length], new Vector3(index * 13f + c * 21f, c * 47f, c * 31f));
                }
            }
            var stump = new GameObject("Stump"); stump.transform.SetParent(root.transform, false);
            float stumpR = trunkBase * 1.08f;
            VisualFactory.MeshObject(stump.transform, "StumpMesh", MeshFactory.TaperedCylinder(stumpR * 1.2f, stumpR, 0.85f, 10), new Vector3(0, 0.425f, 0), Vector3.one, AssetLibrary.Bark);
            VisualFactory.Prim(stump.transform, PrimitiveType.Cylinder, "Cut", new Vector3(0, 0.86f, 0), new Vector3(stumpR * 1.9f, 0.012f, stumpR * 1.9f), AssetLibrary.WoodFurniture);
            stump.SetActive(false);

            var cap = root.AddComponent<CapsuleCollider>(); cap.radius = Mathf.Max(0.3f, trunkBase * scale + 0.06f); cap.height = 4.2f * scale; cap.center = new Vector3(0, 2.1f * scale, 0);
            var node = root.AddComponent<ResourceNode>(); node.FullVisual = full; node.StumpVisual = stump;
            node.Initialize("tree_" + index, ResourceKind.Wood, 8 + rng.Next(0, 5), "Tree", true);
            Nodes.Add(node);
        }

        /// <summary>Grass tufts, wildflowers, lakeside reeds, pebbles and fallen mossy logs. No colliders, so they never block building or driving.</summary>
        void BuildGroundCover()
        {
            var rng = new System.Random(2468);
            var cover = new GameObject("GroundCover"); cover.transform.SetParent(natureRoot, false);
            Material[] grassMats = { AssetLibrary.GrassBladeA, AssetLibrary.GrassBladeB, AssetLibrary.GrassBladeC };
            Material[] flowerMats = { AssetLibrary.YellowFlower, AssetLibrary.WhiteFlower, AssetLibrary.Flower };

            bool Open(float x, float z, float campClear, float townClear, float lakeClear, out float h)
            {
                h = HeightAt(x, z);
                if (h < 0.35f || h > 16f) return false;
                if (Dist2(x, z, CampCenter.x, CampCenter.z) < campClear) return false;
                if (Dist2(x, z, TownCenter.x, TownCenter.z) < townClear) return false;
                if (Dist2(x, z, LakeCenter.x, LakeCenter.y) < lakeClear) return false;
                return !NearRoad(x, z);
            }

            // Grass tufts in natural drifts (noise), taller where the drift is dense.
            int tufts = 0, attempts = 0;
            while (tufts < 600 && attempts++ < 6000)
            {
                float x = (float)(rng.NextDouble() * 196 - 98), z = (float)(rng.NextDouble() * 196 - 98);
                if (!Open(x, z, 9f, 26f, 24f, out float h)) continue;
                float n = Mathf.PerlinNoise(x * 0.045f + 3.1f, z * 0.045f + 5.7f);
                if (n < 0.36f) continue;
                bool tall = n > 0.6f;
                var mesh = MeshFactory.GrassClump(tufts % 10, tall ? 9 : 7, tall ? 0.6f : 0.34f, tall ? 0.05f : 0.045f, tall ? 0.26f : 0.18f);
                float sc = tall ? 0.9f + (float)rng.NextDouble() * 0.55f : 0.6f + (float)rng.NextDouble() * 0.5f;
                var tuft = VisualFactory.MeshObject(cover.transform, "Tuft_" + tufts, mesh, new Vector3(x, h - 0.02f, z), Vector3.one * sc,
                    grassMats[tufts % grassMats.Length], new Vector3(0f, (float)rng.NextDouble() * 360f, 0f), false);
                var tuftSway = tuft.gameObject.AddComponent<WindSway>(); tuftSway.Amp = tall ? 4.6f : 3.2f; tuftSway.Freq = 1.25f + (float)rng.NextDouble() * 0.65f;
                tufts++;
            }

            // Wildflowers in small patches.
            int flowers = 0; attempts = 0;
            while (flowers < 70 && attempts++ < 2500)
            {
                float x = (float)(rng.NextDouble() * 180 - 90), z = (float)(rng.NextDouble() * 180 - 90);
                if (!Open(x, z, 10f, 27f, 25f, out float h)) continue;
                float patch = Mathf.PerlinNoise(x * 0.06f + 21f, z * 0.06f + 7f);
                if (patch < 0.52f) continue;
                Material fm = flowerMats[(int)(patch * 9f) % flowerMats.Length];
                var root = new GameObject("Flower_" + flowers); root.transform.SetParent(cover.transform, false);
                root.transform.position = new Vector3(x, h - 0.01f, z); root.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                var flowerSway = root.AddComponent<WindSway>(); flowerSway.Amp = 3.6f; flowerSway.Freq = 1.5f;
                for (int f = 0; f < 3; f++)
                {
                    float ox = ((float)rng.NextDouble() - 0.5f) * 0.22f, oz = ((float)rng.NextDouble() - 0.5f) * 0.22f;
                    float sh = 0.2f + (float)rng.NextDouble() * 0.18f;
                    VisualFactory.MeshObject(root.transform, "Stem", MeshFactory.TaperedCylinder(0.009f, 0.006f, sh, 5), new Vector3(ox, sh * 0.5f, oz), Vector3.one, AssetLibrary.GrassBladeC, default, false);
                    VisualFactory.Prim(root.transform, PrimitiveType.Sphere, "Bloom", new Vector3(ox, sh + 0.015f, oz), new Vector3(0.075f, 0.045f, 0.075f), fm, default, false, -1, false);
                }
                flowers++;
            }

            // Reeds along the lake shore.
            int reeds = 0; attempts = 0;
            while (reeds < 46 && attempts++ < 2000)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2f);
                float rad = 18.5f + (float)rng.NextDouble() * 5.5f;
                float x = LakeCenter.x + Mathf.Cos(ang) * rad, z = LakeCenter.y + Mathf.Sin(ang) * rad;
                float h = HeightAt(x, z);
                if (h < WaterLevel - 0.28f || h > WaterLevel + 0.42f) continue;
                var mesh = MeshFactory.GrassClump(30 + reeds % 5, 8, 1.25f, 0.034f, 0.2f);
                var reed = VisualFactory.MeshObject(cover.transform, "Reeds_" + reeds, mesh, new Vector3(x, h - 0.05f, z), Vector3.one * (0.8f + (float)rng.NextDouble() * 0.5f),
                    AssetLibrary.ReedBlade, new Vector3(0f, (float)rng.NextDouble() * 360f, 0f), false);
                var reedSway = reed.gameObject.AddComponent<WindSway>(); reedSway.Amp = 5.2f; reedSway.Freq = 1.05f;
                reeds++;
            }

            // Pebbles and small stones.
            int stones = 0; attempts = 0;
            while (stones < 90 && attempts++ < 1500)
            {
                float x = (float)(rng.NextDouble() * 190 - 95), z = (float)(rng.NextDouble() * 190 - 95);
                if (!Open(x, z, 8f, 26f, 22f, out float h)) continue;
                float s = 0.14f + (float)rng.NextDouble() * 0.3f;
                VisualFactory.MeshObject(cover.transform, "Pebble_" + stones, MeshFactory.NoisySphere(40 + stones % 7, 0.32f, 8, 5), new Vector3(x, h + s * 0.25f, z),
                    new Vector3(s * 1.3f, s * 0.7f, s), AssetLibrary.Rock, new Vector3(stones * 23f, stones * 41f, stones * 17f));
                stones++;
            }

            // Fallen mossy logs.
            for (int l = 0; l < 6; l++)
            {
                float x = 0, z = 0, h = 0; bool found = false;
                for (int tries = 0; tries < 200 && !found; tries++)
                {
                    x = (float)(rng.NextDouble() * 176 - 88); z = (float)(rng.NextDouble() * 176 - 88);
                    if (Open(x, z, 14f, 30f, 28f, out h) && Mathf.Abs(HeightAt(x + 1.3f, z) - h) < 0.35f && Mathf.Abs(HeightAt(x, z + 1.3f) - h) < 0.35f) found = true;
                }
                if (!found) continue;
                var root = new GameObject("FallenLog_" + l); root.transform.SetParent(cover.transform, false);
                root.transform.position = new Vector3(x, h + 0.2f, z); root.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                root.layer = Layers.Interact;
                VisualFactory.MeshObject(root.transform, "Log", MeshFactory.TaperedCylinder(0.23f, 0.19f, 2.7f, 12), Vector3.zero, Vector3.one, AssetLibrary.Bark, new Vector3(0f, 0f, 90f));
                VisualFactory.MeshObject(root.transform, "Moss", MeshFactory.NoisySphere(60 + l, 0.3f, 9, 5), new Vector3(0.1f, 0.16f, 0f), new Vector3(0.5f, 0.16f, 1.15f), AssetLibrary.Moss, new Vector3(l * 17f, l * 31f, 0f));
                // Fallen logs are solid and break apart into wood when rammed or hit.
                var logCol = root.AddComponent<BoxCollider>(); logCol.center = new Vector3(0f, 0f, 0f); logCol.size = new Vector3(2.75f, 0.46f, 0.46f);
                var logBreak = root.AddComponent<Destructible>(); logBreak.Id = "log_" + l; logBreak.DisplayName = "Fallen log"; logBreak.Health = logBreak.MaxHealth = 24f; logBreak.WoodReward = 2;
                Destructibles.Add(logBreak);
            }
        }

        void BuildRocks()
        {
            var rng = new System.Random(911);
            var rockKeys = new[] { "rock_07", "rock_09" };
            Vector3[] fixedPos = { new Vector3(9, 0, -20), new Vector3(-11, 0, -21), new Vector3(20, 0, -28), new Vector3(-22, 0, -41), new Vector3(14, 0, 20), new Vector3(58, 0, 8), new Vector3(-34, 0, 52), new Vector3(15, 0, 59), new Vector3(60, 0, 58), new Vector3(-72, 0, -4), new Vector3(-5, 0, 74), new Vector3(81, 0, 22) };
            for (int i = 0; i < fixedPos.Length; i++)
            {
                float x = fixedPos[i].x, z = fixedPos[i].z; float h = HeightAt(x, z);
                if (h < 0.2f) { x += 8f; z += 4f; h = HeightAt(x, z); }
                var root = new GameObject("Rock_" + i); root.transform.SetParent(resourcesRoot, false);
                root.transform.position = new Vector3(x, h, z); root.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0); root.layer = Layers.Interact;
                string key = rockKeys[i % 2]; float fit = 1.7f + (i % 3) * 0.55f;
                VisualFactory.PH(root.transform, key, fit, new Vector3(0, (float)rng.NextDouble() * 12f, 0));
                var bc = root.AddComponent<BoxCollider>(); bc.center = new Vector3(0, fit * 0.32f, 0); bc.size = new Vector3(fit * 0.85f, fit * 0.64f, fit * 0.75f);
                var node = root.AddComponent<ResourceNode>(); node.DepletedScale = 0.62f;
                node.Initialize("rock_" + i, ResourceKind.Stone, 10f + rng.Next(0, 4), "Rock formation");
                Nodes.Add(node);
            }
        }

        void BuildShrubs()
        {
            var rng = new System.Random(4421);
            int fiber = 0, attempts = 0;
            while (fiber < 32 && attempts++ < 800)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rad = 13f + (float)rng.NextDouble() * 28f;
                float x = CampCenter.x + Mathf.Cos(ang) * rad, z = CampCenter.z + Mathf.Sin(ang) * rad;
                if (Mathf.Abs(x) > 100 || Mathf.Abs(z) > 100) continue;
                float h = HeightAt(x, z); if (h < 0.2f) continue;
                if (Dist2(x, z, TownCenter.x, TownCenter.z) < 28f) continue;
                if (Dist2(x, z, LakeCenter.x, LakeCenter.y) < 26f) continue;
                if (Dist2(x, z, -14f, -34f) < 8f) continue;   // keep the lookout cabin clear
                if (NearRoad(x, z)) continue;
                bool berry = fiber % 3 == 2;
                CreateShrub(new Vector3(x, h, z), fiber, berry, rng);
                fiber++;
            }
        }

        void CreateShrub(Vector3 pos, int index, bool berry, System.Random rng)
        {
            var root = new GameObject((berry ? "BerryBush_" : "FiberPlant_") + index); root.transform.SetParent(resourcesRoot, false);
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0); root.layer = Layers.Interact;
            var vis = new GameObject("Plant"); vis.transform.SetParent(root.transform, false);
            float size = berry ? 0.72f : 0.62f;
            for (int c = 0; c < 5; c++)
            {
                float a = c * 1.257f; float rad = c == 0 ? 0f : 0.3f;
                Vector3 p = new Vector3(Mathf.Cos(a) * rad, 0.34f + (c % 2) * 0.12f, Mathf.Sin(a) * rad);
                VisualFactory.MeshObject(vis.transform, "Leaves", MeshFactory.NoisySphere(50 + index % 7 + c, 0.34f, 8, 5), p, new Vector3(0.56f, 0.48f, 0.56f) * (size / 0.65f), berry ? AssetLibrary.FoliageBerry : AssetLibrary.Foliage[(index + c) % 4], new Vector3(c * 31f, c * 47f, 0));
            }
            if (berry)
            {
                for (int b = 0; b < 12; b++)
                {
                    float a = b * 2.3f; float rr = 0.22f + (b % 3) * 0.075f;
                    Vector3 p = new Vector3(Mathf.Cos(a) * rr, 0.35f + (b % 4) * 0.075f, Mathf.Sin(a) * rr);
                    VisualFactory.Prim(vis.transform, PrimitiveType.Sphere, "Berry", p, Vector3.one * 0.062f, AssetLibrary.Flower, default, false, -1, false);
                }
            }
            else
            {
                for (int c = 0; c < 4; c++)
                {
                    float a = c * 1.67f + 0.4f;
                    VisualFactory.MeshObject(vis.transform, "Stem", MeshFactory.TaperedCylinder(0.018f, 0.008f, 0.52f, 5), new Vector3(Mathf.Cos(a) * 0.12f, 0.48f, Mathf.Sin(a) * 0.12f), Vector3.one, AssetLibrary.Foliage[2], new Vector3(Mathf.Sin(a) * 16f, 0, -Mathf.Cos(a) * 16f));
                }
            }
            var bc = root.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.36f, 0); bc.size = new Vector3(0.9f, 0.72f, 0.9f);
            var node = root.AddComponent<ResourceNode>();
            node.Initialize((berry ? "berry_" : "plant_") + index, berry ? ResourceKind.Berry : ResourceKind.Plant, berry ? 5f : 4f, berry ? "Berry bush" : "Fiber plant");
            node.DepletedScale = 0.46f;
            Nodes.Add(node);
        }

        // --------------------------------------------------------------------------------------
        // Starter camp
        // --------------------------------------------------------------------------------------
        void BuildStarterCamp()
        {
            AssetLibrary.EnsureReady();
            var camperDef = PlaceableCatalog.Get("camper_van");
            // Static vehicles use ids of 1000 or more, so saved furniture stays parented to them.
            var camper = VehicleFactory.Create(camperDef, new Vector3(-3.3f, CampHeight, -31.8f), 0f, transform, 1000, true);
            Vehicles.Add(camper);

            var fireDef = PlaceableCatalog.Get("campfire");
            var fire = VisualFactory.SpawnPlaced(fireDef, new Vector3(5.6f, CampHeight, -38.2f), Quaternion.Euler(0, 25f, 0), transform, true, 0);
            StaticPlaced.Add(fire);

            // A weathered camp sign made from local materials
            var sign = new GameObject("CampSign"); sign.transform.SetParent(transform, false); sign.transform.position = new Vector3(4.2f, CampHeight, -42.5f); sign.transform.rotation = Quaternion.Euler(0, -25f, 0);
            VisualFactory.Box(sign.transform, "Post", new Vector3(0, 0.9f, 0), new Vector3(0.1f, 1.8f, 0.1f), AssetLibrary.WoodTrim);
            VisualFactory.Box(sign.transform, "Board", new Vector3(0, 1.55f, 0.02f), new Vector3(1.2f, 0.42f, 0.05f), AssetLibrary.WoodSiding, new Vector3(0, 0, 2f));
            var lblGo = new GameObject("Label"); lblGo.transform.SetParent(sign.transform, false); lblGo.transform.localPosition = new Vector3(0, 1.56f, 0.06f); lblGo.transform.localRotation = Quaternion.identity;
            var tm = lblGo.AddComponent<TextMesh>(); tm.text = "BASE CAMP"; tm.fontSize = 44; tm.characterSize = 0.052f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = new Color(0.16f, 0.1f, 0.06f);
            lblGo.GetComponent<MeshRenderer>().sharedMaterial = AssetLibrary.WoodTrim; // TextMesh needs a font material; create a dark one below
            var fontMat = new Material(Shader.Find("GUI/Text Shader")); fontMat.color = new Color(0.12f, 0.08f, 0.05f, 1f);
            lblGo.GetComponent<MeshRenderer>().sharedMaterial = fontMat; tm.color = Color.white;

            // Immediate loot near the spawn so scavenging can be tried at once.
            SpawnLoot("Scavenge_Toolbox_Camp", "metal_toolbox", 0.6f, new Vector3(8.6f, CampHeight, -37.6f), 17f, 20, 1, "Toolbox");
            SpawnLoot("Scavenge_Box_Camp", "cardboard_box_01", 0.64f, new Vector3(8.3f, CampHeight, -45.0f), -14f, 20, 2, "Supply box");

            // A lamp post by the camp path: free Poly Haven bulb on a timber post, lit at night.
            BuildLampPost(new Vector3(-1.8f, 0f, -37.4f), 15f, CampHeight);
            // Free Poly Haven camp props: barrels by the fire, an old tyre by the camper, a ladder on the lookout wall.
            BuildDecor("barrel_03", 0.95f, new Vector3(4.3f, 0f, -37.7f), 24f, CampHeight);
            BuildDecor("old_tyre", 0.72f, new Vector3(-5.5f, 0f, -33.4f), 0f, WorldBuilder.HeightAt(-5.5f, -33.4f));
            BuildDecor("wooden_ladder", 2.2f, new Vector3(-9.62f, 0f, -36.0f), 0f, CampHeight, new Vector3(0f, 0f, 8f));

            // A three-story lookout cabin on the west side of the camp. Climb floor by floor or build stairs.
            BuildHouse(3, new List<Vector2Int> { new Vector2Int(-4, -8), new Vector2Int(-3, -8), new Vector2Int(-4, -9), new Vector2Int(-3, -9) },
                new Vector3Int(-3, -8, 0), 0, 3, CampHeight);
        }

        // --------------------------------------------------------------------------------------
        // Abandoned hamlet (renovate it by filling wall/roof gaps)
        // --------------------------------------------------------------------------------------
        void BuildHamlet()
        {
            AssetLibrary.EnsureReady();
            var cellsA = new List<Vector2Int> { new Vector2Int(8, 5), new Vector2Int(9, 5), new Vector2Int(10, 5), new Vector2Int(8, 6), new Vector2Int(9, 6), new Vector2Int(10, 6) };
            var cellsB = new List<Vector2Int> { new Vector2Int(11, 10), new Vector2Int(12, 10), new Vector2Int(11, 11), new Vector2Int(12, 11) };
            var cellsC = new List<Vector2Int> { new Vector2Int(7, 10), new Vector2Int(8, 10), new Vector2Int(7, 11), new Vector2Int(8, 11) };
            // Two-story houses, and one three-story house at the end of the street.
            BuildHouse(0, cellsA, new Vector3Int(9, 5, -1), 2, 2);
            BuildHouse(1, cellsB, new Vector3Int(11, 10, -1), 2, 2);
            BuildHouse(2, cellsC, new Vector3Int(8, 10, -1), 3, 3);
            // Free Poly Haven street lamps along the hamlet street, lit at night.
            BuildStreetLamp(new Vector3(38.0f, 0f, 30.6f), 200f, TownHeight);
            BuildStreetLamp(new Vector3(45.0f, 0f, 32.0f), 20f, TownHeight);
            BuildStreetLamp(new Vector3(51.0f, 0f, 32.2f), 20f, TownHeight);
            // Free Poly Haven village props.
            BuildDecor("barrel_03", 0.95f, new Vector3(30.6f, 0f, 29.4f), 15f, TownHeight);
            BuildDecor("wooden_ladder", 2.2f, new Vector3(52.62f, 0f, 37.6f), -90f, TownHeight);
            BuildDecor("old_tyre", 0.72f, new Vector3(23.8f, 0f, 31.6f), 0f, TownHeight);
            // Free Asset Store packs: a realistic brick house ("Free House 01 - PBR") at the end of the houses,
            // and two fire hydrants (vrbn studios "Free Buildings URP" pack) beside the street.
            BuildAssetHouse(new Vector3(20.5f, 0f, 40.5f), 8.5f, 0f, TownHeight);
            BuildAssetDecor("Hydrant", 0.85f, new Vector3(40.0f, 0f, 30.9f), 0f, TownHeight, 0.62f);
            BuildAssetDecor("Hydrant", 0.85f, new Vector3(48.3f, 0f, 37.0f), 180f, TownHeight, 0.62f);

            float top = 4.052f;
            SpawnStaticPlaced("sofa", new Vector3(32.1f, top, 24.7f), 180f);
            SpawnStaticPlaced("coffee_table", new Vector3(32.1f, top, 23.0f), 0f);
            SpawnStaticPlaced("sideboard", new Vector3(40.45f, top, 24.95f), 180f);
            SpawnStaticPlaced("plant", new Vector3(40.8f, top, 19.2f), 0f);
            SpawnStaticPlaced("bed", new Vector3(39.7f, top, 21.1f), 0f);
            SpawnStaticPlaced("gaming_chair", new Vector3(46.0f, top, 44.3f), 180f);
            SpawnStaticPlaced("pc_desk", new Vector3(45.8f, top, 45.15f), 180f);
            SpawnStaticPlaced("bed", new Vector3(49.05f, top, 44.3f), 0f);
            SpawnStaticPlaced("cabinet", new Vector3(42.75f, top, 41.2f), 90f);
            SpawnStaticPlaced("stove", new Vector3(47.7f, top, 38.8f), 180f);
            SpawnStaticPlaced("bookshelf", new Vector3(33.3f, top, 44.95f), 180f);
            SpawnStaticPlaced("plant", new Vector3(26.9f, top, 38.9f), 0f);
            SpawnStaticPlaced("camper_cabinet", new Vector3(33.35f, top, 39.3f), 90f);

            SpawnLoot("Scavenge_Toolbox_HouseA", "metal_toolbox", 0.58f, new Vector3(33.4f, top, 20.5f), 22f, 20, 3, "Toolbox");
            SpawnLoot("Scavenge_Box_HouseA", "cardboard_box_01", 0.62f, new Vector3(37.2f, top, 24.9f), -12f, 20, 4, "Cardboard box");
            SpawnLoot("Scavenge_Toolbox_HouseB", "metal_toolbox", 0.58f, new Vector3(47.2f, top, 42.1f), -20f, 20, 5, "Toolbox");
            SpawnLoot("Scavenge_Box_HouseB", "cardboard_box_01", 0.62f, new Vector3(43.2f, top, 44.8f), 8f, 20, 6, "Cardboard box");
            SpawnLoot("Scavenge_Box_HouseC", "cardboard_box_01", 0.62f, new Vector3(30.4f, top, 43.7f), 33f, 20, 7, "Cardboard box");

            // Abandoned covered car at the edge of the hamlet
            var car = new GameObject("AbandonedCar"); car.transform.SetParent(townRoot, false);
            car.transform.position = new Vector3(51.7f, TownHeight, 29.8f); car.transform.rotation = Quaternion.Euler(0, 28f, 0); car.layer = Layers.Interact;
            VisualFactory.PH(car.transform, "covered_car", 4.3f);
            var cbc = car.AddComponent<BoxCollider>(); cbc.center = new Vector3(0, 0.72f, 0); cbc.size = new Vector3(1.9f, 1.44f, 4.0f);
            var cnode = car.AddComponent<ResourceNode>(); cnode.FullVisual = null; cnode.DepletedScale = 1f; cnode.LootSeed = 80;
            cnode.Initialize("loot_car", ResourceKind.Loot, 1f, "Abandoned car"); Nodes.Add(cnode);

            SpawnLoot("Scavenge_Box_Hamlet1", "cardboard_box_01", 0.64f, new Vector3(25.2f, TownHeight, 34.0f), 15f, 20, 8, "Supply box");
            SpawnLoot("Scavenge_Toolbox_Hamlet1", "metal_toolbox", 0.58f, new Vector3(24.8f, TownHeight, 35.0f), 40f, 20, 9, "Toolbox");
        }

        // --------------------------------------------------------------------------------------
        // Abandoned vehicles that can be restored and upgraded
        // --------------------------------------------------------------------------------------
        void BuildWrecks()
        {
            // Both wrecks stand on the flat camp and hamlet ground, so the player can walk around them.
            var camper = VehicleFactory.Create(PlaceableCatalog.Get("camper_van"), new Vector3(9.6f, CampHeight, -29.4f), 28f, transform, 1001, true, true);
            Vehicles.Add(camper);
            var rv = VehicleFactory.Create(PlaceableCatalog.Get("rv"), new Vector3(60.2f, TownHeight, 36.6f), 286f, transform, 1002, true, true);
            Vehicles.Add(rv);
        }

        void SpawnStaticPlaced(string defId, Vector3 pos, float yaw)
        {
            var def = PlaceableCatalog.Get(defId); if (def == null) return;
            var obj = VisualFactory.SpawnPlaced(def, pos, Quaternion.Euler(0, yaw, 0), transform, true, 0);
            StaticPlaced.Add(obj);
        }

        struct Edge { public Vector3 pos; public float yaw; public Vector2Int cell; public int side; public long key; }

        /// <summary>Builds a fixed world building with one or more stories. Each story adds 3.2 m (3 m walls + 20 cm floor).</summary>
        void BuildHouse(int houseIndex, List<Vector2Int> cells, Vector3Int doorCellSide, int ruinGaps, int stories = 1, float groundY = TownHeight)
        {
            float floorTop = groundY + 0.25f; float wallBase0 = floorTop + 0.20f; const float storyStep = 3.2f;
            var foundation = PlaceableCatalog.Get("foundation"); var floor = PlaceableCatalog.Get("floor"); var roof = PlaceableCatalog.Get("roof");
            var wall = PlaceableCatalog.Get("wall"); var door = PlaceableCatalog.Get("door"); var window = PlaceableCatalog.Get("window");
            var set = new HashSet<Vector2Int>(cells);

            foreach (var c in cells)
            {
                StaticPieces.Add(VisualFactory.CreateStructureVisual(foundation, new Vector3(c.x * 4f, groundY, c.y * 4f), 0f, townRoot, true));
                StaticPieces.Add(VisualFactory.CreateStructureVisual(floor, new Vector3(c.x * 4f, floorTop, c.y * 4f), 0f, townRoot, true));
            }

            // Determine the perimeter edges (x/z only, the story sets the height), deterministically sorted.
            var edges = new List<Edge>();
            foreach (var c in cells)
            {
                for (int side = 0; side < 4; side++)
                {
                    Vector2Int d = side == 0 ? Vector2Int.down : side == 1 ? Vector2Int.right : side == 2 ? Vector2Int.up : Vector2Int.left;
                    if (set.Contains(c + d)) continue;
                    Vector3 p; float yaw;
                    if (side == 0) { p = new Vector3(c.x * 4f, 0f, c.y * 4f - 2f); yaw = 0f; }
                    else if (side == 2) { p = new Vector3(c.x * 4f, 0f, c.y * 4f + 2f); yaw = 0f; }
                    else if (side == 3) { p = new Vector3(c.x * 4f - 2f, 0f, c.y * 4f); yaw = 90f; }
                    else { p = new Vector3(c.x * 4f + 2f, 0f, c.y * 4f); yaw = 90f; }
                    edges.Add(new Edge { pos = p, yaw = yaw, cell = c, side = side });
                }
            }
            edges.Sort((a, b) =>
            {
                int c = a.pos.x.CompareTo(b.pos.x); if (c != 0) return c;
                c = a.pos.z.CompareTo(b.pos.z); if (c != 0) return c;
                return a.side.CompareTo(b.side);
            });
            int doorIndex = -1;
            for (int i = 0; i < edges.Count; i++)
                if (edges[i].cell.x == doorCellSide.x && edges[i].cell.y == doorCellSide.y && edges[i].side == doorCellSide.z) { doorIndex = i; break; }
            if (doorIndex < 0) doorIndex = 0;

            int n = edges.Count;
            var skip = new HashSet<int>();
            int[] offsets = { n / 3, (2 * n) / 3, 1, (3 * n) / 4 };
            for (int g = 0; g < ruinGaps; g++)
            {
                int idx = (doorIndex + offsets[g % offsets.Length]) % n;
                int guard = 0;
                while ((idx == doorIndex || skip.Contains(idx)) && guard++ < n) idx = (idx + 1) % n;
                if (idx != doorIndex) skip.Add(idx);
            }

            stories = Mathf.Max(1, stories);
            for (int s = 0; s < stories; s++)
            {
                float wb = wallBase0 + s * storyStep;
                // Walls around this story; the door is on the ground story only.
                for (int i = 0; i < edges.Count; i++)
                {
                    Vector3 wp = new Vector3(edges[i].pos.x, wb, edges[i].pos.z);
                    if (i == doorIndex && s == 0) { StaticPieces.Add(VisualFactory.CreateStructureVisual(door, wp, edges[i].yaw, townRoot, true)); continue; }
                    if (skip.Contains(i)) continue;
                    var def = (i % 4 == 2) ? window : wall;
                    StaticPieces.Add(VisualFactory.CreateStructureVisual(def, wp, edges[i].yaw, townRoot, true));
                }
                // Slab on top of this story: a floor for the next story, or the roof on the top story.
                float slabBase = wb + 3f;
                bool topStory = s == stories - 1;
                for (int ci = 0; ci < cells.Count; ci++)
                {
                    var c = cells[ci];
                    if (!topStory)
                    {
                        StaticPieces.Add(VisualFactory.CreateStructureVisual(floor, new Vector3(c.x * 4f, slabBase, c.y * 4f), 0f, townRoot, true));
                        continue;
                    }
                    bool missing;
                    if (ruinGaps == 0) missing = false;
                    else if (houseIndex == 0) missing = (ci == 4);
                    else if (houseIndex == 1) missing = (ci == 1);
                    else missing = (ci % 2 == 1);
                    if (missing) continue;
                    StaticPieces.Add(VisualFactory.CreateStructureVisual(roof, new Vector3(c.x * 4f, slabBase, c.y * 4f), 0f, townRoot, true));
                }
            }
        }

        /// <summary>A timber lamp post with an arm, a free Poly Haven LED bulb and a warm light that comes on at night.</summary>
        void BuildLampPost(Vector3 pos, float yaw, float groundY)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("LampPost"); root.transform.SetParent(townRoot, false);
            root.transform.position = new Vector3(pos.x, groundY, pos.z); root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = root.transform;
            VisualFactory.Box(t, "Plinth", new Vector3(0f, 0.12f, 0f), new Vector3(0.32f, 0.24f, 0.32f), AssetLibrary.StoneTop);
            VisualFactory.Round(t, "Pole", new Vector3(0f, 1.5f, 0f), new Vector3(0.1f, 2.7f, 0.1f), 0.03f, AssetLibrary.WoodDark);
            VisualFactory.Round(t, "Arm", new Vector3(0.32f, 2.82f, 0f), new Vector3(0.72f, 0.07f, 0.07f), 0.025f, AssetLibrary.WoodDark);
            VisualFactory.Round(t, "Brace", new Vector3(0.14f, 2.61f, 0f), new Vector3(0.4f, 0.045f, 0.05f), 0.02f, AssetLibrary.WoodDark, new Vector3(0f, 0f, -45f));
            VisualFactory.Round(t, "Cap", new Vector3(0.62f, 2.79f, 0f), new Vector3(0.16f, 0.06f, 0.16f), 0.02f, AssetLibrary.MetalDark);
            var holder = new GameObject("Bulb"); holder.transform.SetParent(t, false); holder.transform.localPosition = new Vector3(0.62f, 2.47f, 0f);
            VisualFactory.PH(holder.transform, "lightbulb_led", 0.24f);
            VisualFactory.Prim(holder.transform, PrimitiveType.Sphere, "Glow", new Vector3(0f, 0.1f, 0f), Vector3.one * 0.13f, AssetLibrary.LampOn, default, false, -1, false);
            var l = VisualFactory.AddPointLight(t, "Lamp", new Vector3(0.62f, 2.33f, 0f), new Color(1f, 0.8f, 0.55f), 10f, 2.6f);
            var nl = l.gameObject.AddComponent<NightLight>(); nl.Lamp = l;
            l.enabled = false;
        }

        /// <summary>A free Poly Haven street lamp with a warm light that comes on at night.</summary>
        void BuildStreetLamp(Vector3 pos, float yaw, float groundY)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("StreetLamp"); root.transform.SetParent(townRoot, false);
            root.transform.position = new Vector3(pos.x, groundY, pos.z); root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = root.transform;
            VisualFactory.PH(t, "street_lamp_01", 4.6f);
            var l = VisualFactory.AddPointLight(t, "Lamp", new Vector3(0f, 3.9f, 0f), new Color(1f, 0.82f, 0.58f), 14f, 3.0f);
            var nl = l.gameObject.AddComponent<NightLight>(); nl.Lamp = l;
            l.enabled = false;
        }

        /// <summary>A decorative free Poly Haven model (no collider), placed with its base on the ground.</summary>
        void BuildDecor(string key, float fitMax, Vector3 pos, float yaw, float groundY, Vector3 modelEuler = default)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("Decor_" + key); root.transform.SetParent(townRoot, false);
            root.transform.position = new Vector3(pos.x, groundY, pos.z); root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            VisualFactory.PH(root.transform, key, fitMax, modelEuler);
        }

        /// <summary>A realistic house from the free Asset Store pack "Free House 01 - PBR", with a concrete plinth and a solid collider.</summary>
        void BuildAssetHouse(Vector3 pos, float size, float yaw, float groundY)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("AssetStore_House01"); root.transform.SetParent(townRoot, false);
            root.transform.position = new Vector3(pos.x, groundY, pos.z); root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            VisualFactory.AS(root.transform, "House01", size);
            var bc = VisualFactory.AddBoundsCollider(root.transform);
            // Concrete plinth hides any gap where the flat ground dips below the building base.
            VisualFactory.Box(root.transform, "Plinth", new Vector3(bc.center.x, -0.95f, bc.center.z), new Vector3(bc.size.x + 0.7f, 2.0f, bc.size.z + 0.7f), AssetLibrary.Concrete);
        }

        /// <summary>A prop from a free Asset Store pack (vrbn studios), placed with its base on the ground.</summary>
        void BuildAssetDecor(string key, float fitMax, Vector3 pos, float yaw, float groundY, float colliderShrink, Vector3 modelEuler = default)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("Decor_" + key); root.transform.SetParent(townRoot, false);
            root.transform.position = new Vector3(pos.x, groundY, pos.z); root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            VisualFactory.AS(root.transform, key, fitMax, modelEuler);
            if (colliderShrink > 0f) VisualFactory.AddBoundsCollider(root.transform, colliderShrink);
        }

        // --------------------------------------------------------------------------------------
        // Loot and animals
        // --------------------------------------------------------------------------------------
        ResourceNode SpawnLoot(string id, string modelKey, float fit, Vector3 pos, float yaw, int unused, int seed, string display)
        {
            var root = new GameObject(id); root.transform.SetParent(resourcesRoot, false);
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0, yaw, 0); root.layer = Layers.Interact;
            float h = 0.6f;
            if (!string.IsNullOrEmpty(modelKey)) { VisualFactory.PH(root.transform, modelKey, fit); h = fit * 0.75f; }
            else { VisualFactory.Round(root.transform, "Box", new Vector3(0, 0.25f, 0), new Vector3(0.7f, 0.5f, 0.6f), 0.04f, AssetLibrary.WoodFurniture); h = 0.55f; }
            var bc = root.AddComponent<BoxCollider>(); bc.center = new Vector3(0, h * 0.5f, 0); bc.size = new Vector3(fit * 0.95f, h, fit * 0.85f);
            var node = root.AddComponent<ResourceNode>(); node.LootSeed = seed; node.FullVisual = null; node.DepletedScale = 1f;
            node.Initialize(id, ResourceKind.Loot, 1f, display);
            Nodes.Add(node);
            return node;
        }

        // --------------------------------------------------------------------------------------
        // Destructible environment: timber fences, crates, barrels and steel drums
        // --------------------------------------------------------------------------------------
        void BuildDestructibles()
        {
            AssetLibrary.EnsureReady();
            var root = Child("Breakables");
            // A rustic timber fence runs beside the camp-to-hamlet road. Every section can be smashed.
            Vector3[] road = { new Vector3(2, 0, -45), new Vector3(2, 0, -28), new Vector3(11, 0, -16), new Vector3(23, 0, -4), new Vector3(31, 0, 9), new Vector3(36, 0, 21) };
            int fenceIndex = 0;
            for (int s = 0; s < road.Length - 1; s++)
                for (float t = 0.2f; t < 0.8f; t += 0.3f)
                {
                    Vector3 a = road[s], b = road[s + 1];
                    Vector3 p = Vector3.Lerp(a, b, t);
                    Vector3 dir = (b - a).normalized;
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);   // right-hand side of the road
                    p += side * 4.3f;
                    p.y = HeightAt(p.x, p.z);
                    if (p.y < WaterLevel + 0.5f) continue;
                    if (Dist2(p.x, p.z, CampCenter.x, CampCenter.z) < 13f) continue;
                    if (Dist2(p.x, p.z, TownCenter.x, TownCenter.z) < 21f) continue;
                    if (Physics.CheckSphere(p + Vector3.up * 0.8f, 1.3f, Layers.StructureBit | Layers.PlacedBit | Layers.InteractBit, QueryTriggerInteraction.Ignore)) continue;
                    float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + 90f;   // the rails run along the road
                    CreateFence(root, p, yaw, fenceIndex++);
                }

            // Crates and barrels at the camp and in the hamlet.
            Vector3[] crates = { new Vector3(-6.6f, 0f, -42.6f), new Vector3(-7.6f, 0f, -45.0f), new Vector3(36.4f, 0f, 37.4f) };
            for (int i = 0; i < crates.Length; i++)
            {
                Vector3 p = crates[i]; p.y = HeightAt(p.x, p.z);
                CreateBreakableCrate(root, p, -18f + i * 22f, i);
            }
            Vector3[] barrels = { new Vector3(9.4f, 0f, -41.4f), new Vector3(37.2f, 0f, 29.0f) };
            for (int i = 0; i < barrels.Length; i++)
            {
                Vector3 p = barrels[i]; p.y = HeightAt(p.x, p.z);
                CreateBreakableBarrel(root, p, 20f + i * 35f, i);
            }
        }

        void CreateFence(Transform parent, Vector3 pos, float yaw, int index)
        {
            var root = new GameObject("Fence_" + index); root.transform.SetParent(parent, false);
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0f, yaw, 0f); root.layer = Layers.Interact;
            Transform t = root.transform;
            VisualFactory.Round(t, "PostL", new Vector3(-1.1f, 0.55f, 0f), new Vector3(0.11f, 1.15f, 0.11f), 0.02f, AssetLibrary.WoodDark);
            VisualFactory.Round(t, "PostR", new Vector3(1.1f, 0.55f, 0f), new Vector3(0.11f, 1.15f, 0.11f), 0.02f, AssetLibrary.WoodDark);
            VisualFactory.Round(t, "RailTop", new Vector3(0f, 0.86f, 0f), new Vector3(2.3f, 0.1f, 0.05f), 0.018f, AssetLibrary.WoodTrim, new Vector3(0f, 0f, 2f));
            VisualFactory.Round(t, "RailMid", new Vector3(0f, 0.52f, 0f), new Vector3(2.3f, 0.1f, 0.05f), 0.018f, AssetLibrary.WoodTrim, new Vector3(0f, 0f, -1.5f));
            VisualFactory.Round(t, "RailLow", new Vector3(0f, 0.22f, 0f), new Vector3(2.3f, 0.085f, 0.05f), 0.016f, AssetLibrary.DirtWood, new Vector3(0f, 0f, 1f));
            var bc = root.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 0.55f, 0f); bc.size = new Vector3(2.35f, 1.1f, 0.22f);
            var d = root.AddComponent<Destructible>(); d.Id = "fence_" + index; d.DisplayName = "Wooden fence"; d.Health = d.MaxHealth = 16f; d.WoodReward = 1;
            Destructibles.Add(d);
        }

        void CreateBreakableCrate(Transform parent, Vector3 pos, float yaw, int index)
        {
            var root = new GameObject("BreakCrate_" + index); root.transform.SetParent(parent, false);
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0f, yaw, 0f); root.layer = Layers.Interact;
            Transform t = root.transform;
            VisualFactory.Box(t, "CrateBase", new Vector3(0f, 0.34f, 0f), new Vector3(0.68f, 0.68f, 0.68f), AssetLibrary.WoodTrim);
            VisualFactory.Box(t, "CrateLid", new Vector3(0f, 0.7f, 0f), new Vector3(0.75f, 0.08f, 0.75f), AssetLibrary.WoodDark);
            for (int s = -1; s <= 1; s += 2)
            {
                VisualFactory.Box(t, "SlatFront", new Vector3(0f, 0.32f, s * 0.35f), new Vector3(0.72f, 0.1f, 0.035f), AssetLibrary.WoodDark);
                VisualFactory.Box(t, "SlatSide", new Vector3(s * 0.35f, 0.32f, 0f), new Vector3(0.035f, 0.1f, 0.72f), AssetLibrary.WoodDark);
            }
            VisualFactory.Box(t, "Brace", new Vector3(0f, 0.36f, 0.352f), new Vector3(0.09f, 0.84f, 0.03f), AssetLibrary.WoodDark, new Vector3(0f, 0f, 34f));
            var bc = root.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 0.38f, 0f); bc.size = new Vector3(0.75f, 0.78f, 0.75f);
            var d = root.AddComponent<Destructible>(); d.Id = "crate_" + index; d.DisplayName = "Wooden crate"; d.Health = d.MaxHealth = 14f; d.WoodReward = 2; d.ScrapReward = 1;
            Destructibles.Add(d);
        }

        void CreateBreakableBarrel(Transform parent, Vector3 pos, float yaw, int index)
        {
            var root = new GameObject("BreakBarrel_" + index); root.transform.SetParent(parent, false);
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0f, yaw, 0f); root.layer = Layers.Interact;
            Transform t = root.transform;
            // Primitive cylinders are 2 units tall, so the 0.48 scale gives a 0.96 m drum.
            VisualFactory.Prim(t, PrimitiveType.Cylinder, "Drum", new Vector3(0f, 0.48f, 0f), new Vector3(0.62f, 0.48f, 0.62f), AssetLibrary.RustMetal);
            VisualFactory.Prim(t, PrimitiveType.Cylinder, "BandTop", new Vector3(0f, 0.84f, 0f), new Vector3(0.66f, 0.035f, 0.66f), AssetLibrary.MetalDark);
            VisualFactory.Prim(t, PrimitiveType.Cylinder, "BandMid", new Vector3(0f, 0.48f, 0f), new Vector3(0.67f, 0.03f, 0.67f), AssetLibrary.MetalDark);
            VisualFactory.Prim(t, PrimitiveType.Cylinder, "BandLow", new Vector3(0f, 0.14f, 0f), new Vector3(0.66f, 0.035f, 0.66f), AssetLibrary.MetalDark);
            VisualFactory.Box(t, "Label", new Vector3(0f, 0.56f, 0.305f), new Vector3(0.2f, 0.14f, 0.02f), AssetLibrary.YellowFlower);
            var bc = root.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 0.48f, 0f); bc.size = new Vector3(0.67f, 0.96f, 0.67f);
            var d = root.AddComponent<Destructible>(); d.Id = "barrel_" + index; d.DisplayName = "Steel barrel"; d.Health = d.MaxHealth = 30f; d.ScrapReward = 3; d.MetalDebris = true;
            Destructibles.Add(d);
        }

        // --------------------------------------------------------------------------------------
        // Small living things: butterflies over the grass and birds circling high above
        // --------------------------------------------------------------------------------------
        void BuildWildlifeAmbience()
        {
            AssetLibrary.EnsureReady();
            var root = Child("Critters");
            var rng = new System.Random(5150);
            Material[] wingMats = { AssetLibrary.YellowFlower, AssetLibrary.WhiteFlower, AssetLibrary.Flower };
            for (int b = 0; b < 12; b++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                bool campSide = b < 7;
                float rad = campSide ? 14f + (float)rng.NextDouble() * 12f : 24f + (float)rng.NextDouble() * 10f;
                float cx = (campSide ? CampCenter.x : TownCenter.x) + Mathf.Cos(ang) * rad;
                float cz = (campSide ? CampCenter.z : TownCenter.z) + Mathf.Sin(ang) * rad;
                float h = HeightAt(cx, cz);
                if (h < WaterLevel + 0.4f) continue;
                var go = new GameObject("Butterfly_" + b); go.transform.SetParent(root, false);
                go.transform.position = new Vector3(cx, h + 0.5f, cz);
                Material wm = wingMats[b % wingMats.Length];
                var wl = VisualFactory.Prim(go.transform, PrimitiveType.Sphere, "WingL", new Vector3(-0.04f, 0f, 0f), new Vector3(0.085f, 0.008f, 0.06f), wm, default, false, -1, false);
                var wr = VisualFactory.Prim(go.transform, PrimitiveType.Sphere, "WingR", new Vector3(0.04f, 0f, 0f), new Vector3(0.085f, 0.008f, 0.06f), wm, default, false, -1, false);
                VisualFactory.Prim(go.transform, PrimitiveType.Sphere, "Body", Vector3.zero, new Vector3(0.014f, 0.014f, 0.065f), AssetLibrary.Pupil, default, false, -1, false);
                var bf = go.AddComponent<Butterfly>();
                bf.WingL = wl; bf.WingR = wr; bf.WingLScale = wl.localScale; bf.WingRScale = wr.localScale;
                bf.Anchor = new Vector3(cx, h, cz); bf.FlyHeight = 0.35f + (float)rng.NextDouble() * 0.55f;
                bf.Radius = 1.1f + (float)rng.NextDouble() * 1.4f; bf.Speed = 0.4f + (float)rng.NextDouble() * 0.5f;
                bf.Phase = (float)rng.NextDouble() * 9f; bf.Seed = b;
            }
            // Fireflies drift and blink over the grass at night: at the camp, the hamlet and a meadow between them.
            Vector3[] ffSites = { CampCenter, TownCenter, CampCenter + new Vector3(11f, 0f, -7f), TownCenter + new Vector3(-10f, 0f, 7f), new Vector3(16f, 0f, -24f) };
            for (int i = 0; i < ffSites.Length; i++)
            {
                float fh = HeightAt(ffSites[i].x, ffSites[i].z); if (fh < WaterLevel + 0.5f) continue;
                var fgo = new GameObject("Fireflies_" + i); fgo.transform.SetParent(root, false);
                fgo.transform.position = new Vector3(ffSites[i].x, fh + 0.4f, ffSites[i].z);
                fgo.AddComponent<FireflySwarm>();
            }
            // Two small flocks circle high above the valley.
            Vector3[] centers = { new Vector3(-6f, 30f, 2f), new Vector3(40f, 34f, 26f) };
            for (int f = 0; f < centers.Length; f++)
            {
                var flockGo = new GameObject("BirdFlock_" + f); flockGo.transform.SetParent(root, false);
                flockGo.transform.position = centers[f];
                var flock = flockGo.AddComponent<BirdFlock>(); flock.Center = centers[f]; flock.OrbitSpeed = f == 0 ? 9f : 7f;
                var wings = new List<Transform>();
                for (int k = 0; k < 5; k++)
                {
                    float ang = k * 72f + f * 20f;
                    float rad = 18f + (k % 3) * 6f, hgt = (k % 2) * 3.5f - 1.5f;
                    var bird = new GameObject("Bird_" + k); bird.transform.SetParent(flockGo.transform, false);
                    bird.transform.localPosition = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * rad, hgt, Mathf.Sin(ang * Mathf.Deg2Rad) * rad);
                    bird.transform.localRotation = Quaternion.Euler(0f, Mathf.Atan2(-Mathf.Sin(ang * Mathf.Deg2Rad), Mathf.Cos(ang * Mathf.Deg2Rad)) * Mathf.Rad2Deg, 0f);
                    VisualFactory.Prim(bird.transform, PrimitiveType.Sphere, "Body", Vector3.zero, new Vector3(0.13f, 0.1f, 0.48f), AssetLibrary.MetalDark, default, false, -1, false);
                    var bwL = VisualFactory.Prim(bird.transform, PrimitiveType.Sphere, "WingL", new Vector3(-0.32f, 0.02f, 0f), new Vector3(0.62f, 0.02f, 0.2f), AssetLibrary.MetalDark, default, false, -1, false);
                    var bwR = VisualFactory.Prim(bird.transform, PrimitiveType.Sphere, "WingR", new Vector3(0.32f, 0.02f, 0f), new Vector3(0.62f, 0.02f, 0.2f), AssetLibrary.MetalDark, default, false, -1, false);
                    wings.Add(bwL); wings.Add(bwR);
                }
                flock.Wings = wings.ToArray();
            }
        }

        void SpawnAnimals()
        {
            var rng = new System.Random(808);
            SpawnAnimal("Deer", -26, -6); SpawnAnimal("Deer", 15, 5); SpawnAnimal("Deer", 24, -19); SpawnAnimal("Deer", 63, -8); SpawnAnimal("Deer", -16, 57);
            SpawnAnimal("Rabbit", -10, -39.5f); SpawnAnimal("Rabbit", 12, -34); SpawnAnimal("Rabbit", -19, -46); SpawnAnimal("Rabbit", 18, -9); SpawnAnimal("Rabbit", 7, 39); SpawnAnimal("Rabbit", 68, 22);
            SpawnAnimal("Wolf", 30, -10); SpawnAnimal("Wolf", -31, 2);
            SpawnAnimal("Bear", 72, -27); SpawnAnimal("Bear", -65, -15);
            SpawnAnimal("Fox", -46, -22); SpawnAnimal("Fox", 52, 58);
            SpawnAnimal("Boar", -22, 14); SpawnAnimal("Boar", 66, 6);
        }

        void SpawnAnimal(string species, float x, float z)
        {
            float h = HeightAt(x, z); if (h < 0.2f) { h = 0.2f; }
            var go = new GameObject(species + "_Wild"); go.transform.SetParent(animalsRoot, false); go.transform.position = new Vector3(x, h + 0.08f, z);
            var ai = go.AddComponent<AnimalAI>(); ai.Initialize(species, go.transform.position); Animals.Add(ai);
        }
    }

    /// <summary>A butterfly that flutters in a small loop over the grass and flaps its wings.</summary>
    public class Butterfly : MonoBehaviour
    {
        public Transform WingL = null!, WingR = null!;
        public Vector3 WingLScale, WingRScale;
        public Vector3 Anchor; public float FlyHeight, Radius, Speed, Phase; public int Seed;

        void Update()
        {
            float t = Time.time * Speed + Phase;
            Vector3 p = Anchor + new Vector3(
                Mathf.Cos(t * 1.3f + Seed) * Radius + Mathf.Sin(t * 2.1f) * 0.35f,
                FlyHeight + Mathf.Sin(t * 2.7f + Seed * 0.7f) * 0.28f,
                Mathf.Sin(t * 1.1f + Seed * 0.5f) * Radius + Mathf.Cos(t * 1.9f) * 0.3f);
            transform.position = p;
            transform.rotation = Quaternion.Euler(Mathf.Sin(t * 2.2f) * 12f, t * 40f, 0f);
            // Flap by squashing the wings sideways while tipping them up and down.
            float flap = Mathf.Sin(Time.time * 23f + Phase * 3f) * 0.7f;
            if (WingL != null) { WingL.localScale = new Vector3(WingLScale.x * (0.55f + 0.45f * Mathf.Abs(flap)), WingLScale.y, WingLScale.z); WingL.localRotation = Quaternion.Euler(0f, 0f, flap * 40f); }
            if (WingR != null) { WingR.localScale = new Vector3(WingRScale.x * (0.55f + 0.45f * Mathf.Abs(flap)), WingRScale.y, WingRScale.z); WingR.localRotation = Quaternion.Euler(0f, 0f, -flap * 40f); }
        }
    }

    /// <summary>A flock of birds that slowly circles above the valley with flapping wings.</summary>
    public class BirdFlock : MonoBehaviour
    {
        public Vector3 Center = Vector3.zero; public float OrbitSpeed = 8f;
        public Transform[] Wings = System.Array.Empty<Transform>();

        void Update()
        {
            transform.RotateAround(Center, Vector3.up, OrbitSpeed * Time.deltaTime);
            for (int i = 0; i < Wings.Length; i++)
                if (Wings[i] != null) Wings[i].localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * Mathf.Sin(Time.time * 7f + i * 1.7f) * 34f);
        }
    }

    /// <summary>Switches a lamp light on between dusk and dawn (around 18:48 to 06:30).</summary>
    public class NightLight : MonoBehaviour
    {
        public Light Lamp = null!;

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || Lamp == null) return;
            bool on = gm.TimeOfDay >= 18.8f || gm.TimeOfDay < 6.5f;
            if (Lamp.enabled != on) Lamp.enabled = on;
        }
    }
}
