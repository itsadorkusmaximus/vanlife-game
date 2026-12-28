using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    /// <summary>Builds the physical objects for every catalog entry. All models are editable in the project.</summary>
    public static class VisualFactory
    {
        static readonly Dictionary<string, Transform> noCache = new Dictionary<string, Transform>();

        // -----------------------------------------------------------------------------------------
        // Basic helpers
        // -----------------------------------------------------------------------------------------
        public static Transform Prim(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat,
            Vector3 euler = default, bool collider = false, int layer = -1, bool shadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            if (r != null) { r.sharedMaterial = mat; r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; }
            if (layer >= 0) go.layer = layer;
            var c = go.GetComponent<Collider>();
            if (c != null) { if (collider) c.enabled = true; else Object.Destroy(c); }
            return go.transform;
        }

        public static Transform Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default,
            bool collider = false, int layer = -1, bool shadows = true)
            => Prim(parent, PrimitiveType.Cube, name, pos, size, mat, euler, collider, layer, shadows);

        public static Transform MeshObject(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 scale, Material mat,
            Vector3 euler = default, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(euler); go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        public static Transform Round(Transform parent, string name, Vector3 pos, Vector3 size, float radius, Material mat, Vector3 euler = default, bool shadows = true)
            => MeshObject(parent, name, MeshFactory.RoundedBox(size, radius, 2), pos, Vector3.one, mat, euler, shadows);

        public static Light AddPointLight(Transform parent, string name, Vector3 localPos, Color color, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = color; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        public static DeviceVisual AddGlow(Renderer glow, Material onMat, Material offMat, Light lamp = null)
        {
            var host = glow != null ? glow.gameObject : lamp.gameObject;
            var dv = host.AddComponent<DeviceVisual>();
            dv.glow = glow; dv.onMat = onMat; dv.offMat = offMat; dv.lamp = lamp;
            dv.Apply(false);
            return dv;
        }

        // -----------------------------------------------------------------------------------------
        // Poly Haven FBX helper: normalises the model to a real-world size and places its base at local y = 0
        // -----------------------------------------------------------------------------------------
        public static Transform PH(Transform parent, string key, float fitMax, Vector3 euler = default)
        {
            var src = Resources.Load<GameObject>("PolyHaven/Models/" + key);
            if (src == null)
            {
                Debug.LogWarning("[Vanlife] Missing Poly Haven model: " + key);
                return Round(parent, "Missing_" + key, new Vector3(0, 0.25f, 0), new Vector3(0.5f, 0.5f, 0.5f), 0.05f, AssetLibrary.BlackPlastic);
            }
            var inst = Object.Instantiate(src, parent);
            inst.name = "PH_" + key;
            inst.transform.localPosition = Vector3.zero;
            // Keep the rotation and scale the FBX root came with. Some Poly Haven FBX files carry a scale of
            // 100 on their root object; overwriting it shrinks those models to about 1 cm.
            inst.transform.localRotation = Quaternion.Euler(euler) * inst.transform.localRotation;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) { c.enabled = false; Object.Destroy(c); }
            foreach (var a in inst.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (var l in inst.GetComponentsInChildren<Light>(true)) l.enabled = false;
            var rs = inst.GetComponentsInChildren<Renderer>(true);
            var mat = AssetLibrary.GetPHMaterial(key);
            foreach (var r in rs) r.sharedMaterial = mat;

            Bounds b = GetLocalBounds(parent, rs);
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxDim < 0.0001f) maxDim = 1f;
            inst.transform.localScale = inst.transform.localScale * (fitMax / maxDim);
            b = GetLocalBounds(parent, rs);
            inst.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            return inst.transform;
        }

        /// <summary>Model from a free Asset Store pack (Resources/AssetStore/&lt;key&gt;/model). Same size normalisation as PH.</summary>
        public static Transform AS(Transform parent, string key, float fitMax, Vector3 euler = default)
        {
            var src = Resources.Load<GameObject>("AssetStore/" + key + "/model");
            if (src == null)
            {
                Debug.LogWarning("[Vanlife] Missing Asset Store model: " + key);
                return Round(parent, "Missing_AS_" + key, new Vector3(0, 0.25f, 0), new Vector3(0.5f, 0.5f, 0.5f), 0.05f, AssetLibrary.BlackPlastic);
            }
            var inst = Object.Instantiate(src, parent);
            inst.name = "AS_" + key;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.Euler(euler) * inst.transform.localRotation;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) { c.enabled = false; Object.Destroy(c); }
            foreach (var a in inst.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (var l in inst.GetComponentsInChildren<Light>(true)) l.enabled = false;
            var rs = inst.GetComponentsInChildren<Renderer>(true);
            var mat = AssetLibrary.GetAssetStoreMaterial(key);
            foreach (var r in rs) r.sharedMaterial = mat;

            Bounds b = GetLocalBounds(parent, rs);
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxDim < 0.0001f) maxDim = 1f;
            inst.transform.localScale = inst.transform.localScale * (fitMax / maxDim);
            b = GetLocalBounds(parent, rs);
            inst.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            return inst.transform;
        }

        /// <summary>Adds one BoxCollider on the root that fits all child renderers (used for Asset Store models).</summary>
        public static BoxCollider AddBoundsCollider(Transform root, float shrink = 1f)
        {
            var rs = root.GetComponentsInChildren<Renderer>(true);
            Bounds b = GetLocalBounds(root, rs);
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.center = b.center; bc.size = b.size * shrink;
            return bc;
        }

        static Bounds GetLocalBounds(Transform space, Renderer[] rends)
        {
            bool has = false; Bounds b = new Bounds();
            foreach (var r in rends)
            {
                if (r == null) continue;
                var wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = space.InverseTransformPoint(corner);
                    if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        // -----------------------------------------------------------------------------------------
        // Modular building pieces
        // -----------------------------------------------------------------------------------------
        public static BuildingPiece CreateStructureVisual(PlaceableDef def, Vector3 pos, float yaw, Transform parent, bool staticWorld)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject(def.Name);
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0, yaw, 0);
            root.layer = Layers.Structure;
            var piece = root.AddComponent<BuildingPiece>();
            piece.Initialize(def, staticWorld, def.PieceType);

            switch (def.PieceType)
            {
                case BuildPieceType.Foundation:
                    // Basements and bunkers are whole dug-out rooms with their own floor, walls, stairs and rim.
                    if (def.Excavation > 0f) { BuildUndergroundModule(root.transform, def.Id == "bunker"); break; }
                    // The collider box top matches the visible finish top and Def.Height (0.25), so furniture
                    // placed on a foundation sits on the surface instead of sinking into it.
                    Box(root.transform, "Slab", new Vector3(0, 0.105f, 0), new Vector3(4f, 0.21f, 4f), AssetLibrary.Concrete);
                    Box(root.transform, "Finish", new Vector3(0, 0.23f, 0), new Vector3(3.86f, 0.04f, 3.86f), AssetLibrary.Concrete);
                    for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
                        Box(root.transform, "Footing", new Vector3(sx * 1.75f, 0.045f, sz * 1.75f), new Vector3(0.45f, 0.09f, 0.45f), AssetLibrary.Concrete);
                    AddBoxCollider(root.transform, new Vector3(0, 0.125f, 0), new Vector3(4f, 0.25f, 4f), Layers.Structure);
                    break;

                case BuildPieceType.Floor:
                    Box(root.transform, "Floor", new Vector3(0, 0.075f, 0), new Vector3(4f, 0.15f, 4f), AssetLibrary.WoodFloor);
                    Box(root.transform, "Finish", new Vector3(0, 0.18f, 0), new Vector3(3.9f, 0.04f, 3.9f), AssetLibrary.WoodFloor);
                    Box(root.transform, "EdgeA", new Vector3(0, 0.1f, 1.97f), new Vector3(4f, 0.2f, 0.06f), AssetLibrary.WoodTrim);
                    Box(root.transform, "EdgeB", new Vector3(0, 0.1f, -1.97f), new Vector3(4f, 0.2f, 0.06f), AssetLibrary.WoodTrim);
                    Box(root.transform, "EdgeC", new Vector3(1.97f, 0.1f, 0), new Vector3(0.06f, 0.2f, 4f), AssetLibrary.WoodTrim);
                    Box(root.transform, "EdgeD", new Vector3(-1.97f, 0.1f, 0), new Vector3(0.06f, 0.2f, 4f), AssetLibrary.WoodTrim);
                    AddBoxCollider(root.transform, new Vector3(0, 0.10f, 0), new Vector3(4f, 0.20f, 4f), Layers.Structure);
                    break;

                case BuildPieceType.Roof:
                    Box(root.transform, "Ceiling", new Vector3(0, 0.04f, 0), new Vector3(4.3f, 0.08f, 4.3f), AssetLibrary.Plaster);
                    Box(root.transform, "RoofSlab", new Vector3(0, 0.13f, 0), new Vector3(4.42f, 0.1f, 4.42f), AssetLibrary.Roof);
                    for (int i = -2; i <= 2; i++)
                        Box(root.transform, "Ridge", new Vector3(0, 0.195f, i * 0.9f), new Vector3(4.44f, 0.04f, 0.09f), AssetLibrary.Roof);
                    Box(root.transform, "FasciaA", new Vector3(0, 0.11f, 2.2f), new Vector3(4.48f, 0.16f, 0.06f), AssetLibrary.WoodTrim);
                    Box(root.transform, "FasciaB", new Vector3(0, 0.11f, -2.2f), new Vector3(4.48f, 0.16f, 0.06f), AssetLibrary.WoodTrim);
                    Box(root.transform, "FasciaC", new Vector3(2.2f, 0.11f, 0), new Vector3(0.06f, 0.16f, 4.48f), AssetLibrary.WoodTrim);
                    Box(root.transform, "FasciaD", new Vector3(-2.2f, 0.11f, 0), new Vector3(0.06f, 0.16f, 4.48f), AssetLibrary.WoodTrim);
                    AddBoxCollider(root.transform, new Vector3(0, 0.11f, 0), new Vector3(4.42f, 0.22f, 4.42f), Layers.Structure);
                    break;

                case BuildPieceType.Wall:
                    // Painted, plaster, brick, log, stone and wallpaper walls use their own surface on the same 4 x 3 m grid.
                    if (def.Id != null && def.Id.StartsWith("wall_")) BuildStyledWall(root.transform, def.Id);
                    else BuildWallBody(root.transform, 4f, 3f, false, false);
                    break;

                case BuildPieceType.Door:
                    BuildDoorBody(root.transform);
                    break;

                case BuildPieceType.Window:
                    BuildWindowBody(root.transform);
                    break;
            }
            return piece;
        }

        static void AddBoxCollider(Transform parent, Vector3 center, Vector3 size, int layer)
        {
            var go = new GameObject("Collider");
            go.transform.SetParent(parent, false);
            go.layer = layer;
            var bc = go.AddComponent<BoxCollider>();
            bc.center = center; bc.size = size;
        }

        static void BuildWallBody(Transform t, float width, float height, bool skipLeft, bool skipRight)
        {
            Box(t, "Core", new Vector3(0, height * 0.48f, 0), new Vector3(width - 0.06f, height - 0.18f, 0.16f), AssetLibrary.WoodSiding, default, true, Layers.Structure);
            Box(t, "Base", new Vector3(0, 0.07f, 0), new Vector3(width, 0.14f, 0.22f), AssetLibrary.WoodTrim);
            Box(t, "TopBeam", new Vector3(0, height - 0.07f, 0), new Vector3(width, 0.14f, 0.22f), AssetLibrary.WoodTrim);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, "Batten", new Vector3(0, 0.63f, s * 0.085f), new Vector3(width - 0.16f, 0.035f, 0.025f), AssetLibrary.WoodTrim, default, false, -1, false);
                Box(t, "Batten", new Vector3(0, 1.35f, s * 0.085f), new Vector3(width - 0.16f, 0.035f, 0.025f), AssetLibrary.WoodTrim, default, false, -1, false);
                Box(t, "Batten", new Vector3(0, 2.07f, s * 0.085f), new Vector3(width - 0.16f, 0.035f, 0.025f), AssetLibrary.WoodTrim, default, false, -1, false);
            }
            if (!skipLeft) Box(t, "PostL", new Vector3(-width * 0.5f + 0.08f, height * 0.5f, 0), new Vector3(0.16f, height, 0.24f), AssetLibrary.WoodTrim);
            if (!skipRight) Box(t, "PostR", new Vector3(width * 0.5f - 0.08f, height * 0.5f, 0), new Vector3(0.16f, height, 0.24f), AssetLibrary.WoodTrim);
        }

        static void BuildDoorBody(Transform t)
        {
            // Solid wall sections on either side of a 1.16 m opening, plus a header.
            Box(t, "SideL", new Vector3(-1.3f, 1.5f, 0), new Vector3(1.4f, 3f, 0.2f), AssetLibrary.WoodSiding, default, true, Layers.Structure);
            Box(t, "SideR", new Vector3(1.3f, 1.5f, 0), new Vector3(1.4f, 3f, 0.2f), AssetLibrary.WoodSiding, default, true, Layers.Structure);
            Box(t, "Header", new Vector3(0, 2.66f, 0), new Vector3(1.24f, 0.68f, 0.2f), AssetLibrary.WoodSiding, default, true, Layers.Structure);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, "Base", new Vector3(s * 1.3f, 0.07f, 0), new Vector3(1.4f, 0.14f, 0.22f), AssetLibrary.WoodTrim);
                Box(t, "PostOuter", new Vector3(s * 1.93f, 1.5f, 0), new Vector3(0.14f, 3f, 0.24f), AssetLibrary.WoodTrim);
                Box(t, "Batten", new Vector3(s * 1.3f, 1.1f, 0.105f), new Vector3(1.25f, 0.035f, 0.025f), AssetLibrary.WoodTrim, default, false, -1, false);
                Box(t, "Batten", new Vector3(s * 1.3f, 1.9f, 0.105f), new Vector3(1.25f, 0.035f, 0.025f), AssetLibrary.WoodTrim, default, false, -1, false);
                Box(t, "Batten", new Vector3(s * 1.3f, 1.1f, -0.105f), new Vector3(1.25f, 0.035f, 0.025f), AssetLibrary.WoodTrim, default, false, -1, false);
                Box(t, "Batten", new Vector3(s * 1.3f, 1.9f, -0.105f), new Vector3(1.25f, 0.035f, 0.025f), AssetLibrary.WoodTrim, default, false, -1, false);
            }
            Box(t, "TopBeam", new Vector3(0, 2.93f, 0), new Vector3(4f, 0.14f, 0.22f), AssetLibrary.WoodTrim);
            Box(t, "JambL", new Vector3(-0.61f, 1.15f, 0), new Vector3(0.09f, 2.3f, 0.26f), AssetLibrary.WoodTrim);
            Box(t, "JambR", new Vector3(0.61f, 1.15f, 0), new Vector3(0.09f, 2.3f, 0.26f), AssetLibrary.WoodTrim);
            Box(t, "Head", new Vector3(0, 2.3f, 0), new Vector3(1.3f, 0.09f, 0.26f), AssetLibrary.WoodTrim);

            var hinge = new GameObject("DoorHinge");
            hinge.transform.SetParent(t, false); hinge.transform.localPosition = new Vector3(-0.56f, 0.02f, 0f);
            var panel = Box(hinge.transform, "DoorPanel", new Vector3(0.56f, 1.13f, 0), new Vector3(1.08f, 2.26f, 0.085f), AssetLibrary.WoodTrim, default, true, Layers.Interact);
            Box(panel, "PanelUpper", new Vector3(0, 0.36f, 0), new Vector3(0.8f, 0.78f, 0.1f), AssetLibrary.WoodSiding, default, false);
            Box(panel, "PanelLower", new Vector3(0, -0.52f, 0), new Vector3(0.8f, 0.72f, 0.1f), AssetLibrary.WoodSiding, default, false);
            Box(panel, "WindowGlass", new Vector3(0, 0.6f, 0), new Vector3(0.48f, 0.3f, 0.11f), AssetLibrary.Glass, default, false);
            for (int s = -1; s <= 1; s += 2)
            {
                Prim(panel, PrimitiveType.Cylinder, "Handle", new Vector3(0.42f, 0f, s * 0.07f), new Vector3(0.035f, 0.06f, 0.035f), AssetLibrary.Chrome, new Vector3(90, 0, 0), false);
                Box(panel, "HandlePlate", new Vector3(0.42f, 0f, s * 0.048f), new Vector3(0.06f, 0.18f, 0.015f), AssetLibrary.MetalDark, default, false);
            }
            var door = panel.GetComponent<DoorInteractable>();
            if (door == null) door = panel.gameObject.AddComponent<DoorInteractable>();
            door.Initialize(hinge.transform, -102f);
        }

        static void BuildWindowBody(Transform t)
        {
            Box(t, "Bottom", new Vector3(0, 0.45f, 0), new Vector3(4f, 0.9f, 0.2f), AssetLibrary.WoodSiding, default, true, Layers.Structure);
            Box(t, "Top", new Vector3(0, 2.625f, 0), new Vector3(4f, 0.75f, 0.2f), AssetLibrary.WoodSiding, default, true, Layers.Structure);
            Box(t, "SideL", new Vector3(-1.725f, 1.575f, 0), new Vector3(0.55f, 1.35f, 0.2f), AssetLibrary.WoodSiding, default, true, Layers.Structure);
            Box(t, "SideR", new Vector3(1.725f, 1.575f, 0), new Vector3(0.55f, 1.35f, 0.2f), AssetLibrary.WoodSiding, default, true, Layers.Structure);
            Box(t, "Glass", new Vector3(0, 1.575f, 0), new Vector3(2.9f, 1.35f, 0.045f), AssetLibrary.Glass, default, true, Layers.Structure, false);
            Box(t, "SillOut", new Vector3(0, 0.94f, 0.15f), new Vector3(3.05f, 0.08f, 0.16f), AssetLibrary.TrimWhite);
            Box(t, "SillIn", new Vector3(0, 0.94f, -0.15f), new Vector3(3.05f, 0.08f, 0.16f), AssetLibrary.WhitePlastic);
            Box(t, "HeadTrim", new Vector3(0, 2.24f, 0), new Vector3(2.95f, 0.08f, 0.14f), AssetLibrary.TrimWhite);
            Box(t, "MullionV", new Vector3(0, 1.59f, 0), new Vector3(0.07f, 1.3f, 0.12f), AssetLibrary.TrimWhite);
            Box(t, "MullionH", new Vector3(0, 1.57f, 0), new Vector3(2.9f, 0.06f, 0.1f), AssetLibrary.TrimWhite);
            Box(t, "Base", new Vector3(0, 0.07f, 0), new Vector3(4f, 0.14f, 0.22f), AssetLibrary.WoodTrim);
            Box(t, "TopBeam", new Vector3(0, 2.93f, 0), new Vector3(4f, 0.14f, 0.22f), AssetLibrary.WoodTrim);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, "Post", new Vector3(s * 1.93f, 1.5f, 0), new Vector3(0.14f, 3f, 0.24f), AssetLibrary.WoodTrim);
                Box(t, "SideBatten", new Vector3(s * 1.72f, 0.45f, 0.105f), new Vector3(0.48f, 0.035f, 0.025f), AssetLibrary.WoodTrim, default, false, -1, false);
                Box(t, "SideBatten", new Vector3(s * 1.72f, 2.6f, 0.105f), new Vector3(0.48f, 0.035f, 0.025f), AssetLibrary.WoodTrim, default, false, -1, false);
            }
            Box(t, "LowBatten", new Vector3(0, 0.35f, 0.105f), new Vector3(3.7f, 0.035f, 0.025f), AssetLibrary.WoodTrim, default, false, -1, false);
        }

        // -----------------------------------------------------------------------------------------
        // Ghost preview
        // -----------------------------------------------------------------------------------------
        public static GameObject CreateGhost(PlaceableDef def)
        {
            AssetLibrary.EnsureReady();
            GameObject root;
            if (def.IsStructural) root = CreateStructureVisual(def, Vector3.zero, 0f, null, false).gameObject;
            else if (def.IsVehicle) root = VehicleFactory.Create(def, Vector3.zero, 0f, null, 0, false).gameObject;
            else root = SpawnPlaced(def, Vector3.zero, Quaternion.identity, null, false, 0).gameObject;
            PrepareGhost(root);
            return root;
        }

        public static void PrepareGhost(GameObject root)
        {
            root.name = "Ghost_" + root.name.Replace("(Clone)", "");
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) mb.enabled = false;
            foreach (var l in root.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var p in root.GetComponentsInChildren<ParticleSystem>(true)) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            SetLayer(root.transform, 2);
            ApplyGhostMaterial(root, true);
        }

        public static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        public static void ApplyGhostMaterial(GameObject root, bool valid)
        {
            var mat = valid ? AssetLibrary.GhostGreen : AssetLibrary.GhostRed;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is MeshRenderer || r is SkinnedMeshRenderer) r.sharedMaterial = mat;
            }
        }

        // -----------------------------------------------------------------------------------------
        // Placed furniture, devices and workstation parts
        // -----------------------------------------------------------------------------------------
        public static PlacedObject SpawnPlaced(PlaceableDef def, Vector3 pos, Quaternion rot, Transform parent, bool staticWorld, int vehicleId = 0)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject(def.Name);
            if (parent != null) root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(pos, rot);
            root.layer = Layers.Placed;
            var obj = root.AddComponent<PlacedObject>();
            obj.Initialize(def, staticWorld, vehicleId);
            BuildPlacedVisual(root.transform, def, obj);
            if (!def.StepCollider)
            {
                var bc = root.AddComponent<BoxCollider>();
                bc.center = new Vector3(0, def.Height * 0.5f, 0);
                bc.size = new Vector3(Mathf.Max(0.12f, def.Footprint.x), Mathf.Max(0.04f, def.Height), Mathf.Max(0.12f, def.Footprint.y));
            }
            obj.CacheVisuals();
            if (def.Device == DeviceType.Stove || def.Device == DeviceType.PcTower) obj.ApplyPower(false);
            return obj;
        }

        static void BuildPlacedVisual(Transform t, PlaceableDef def, PlacedObject obj)
        {
            switch (def.Id)
            {
                case "sofa": PH(t, "sofa_02", 1.85f); break;
                case "coffee_table": PH(t, "coffee_table_round_01", 1.1f); break;
                case "sideboard": PH(t, "modern_wooden_cabinet", 2.1f); break;
                case "bookshelf": PH(t, "wooden_bookshelf_worn", 1.85f); break;
                case "cabinet": PH(t, "drawer_cabinet", 1.6f); break;
                case "stove": PH(t, "electric_stove", 0.9f); break;
                case "bed": PH(t, "old_bed_frame", 2.0f); break;
                case "dining_chair": PH(t, "dining_chair_02", 0.95f); break;
                case "pc_desk": PH(t, "metal_office_desk", 1.9f); break;
                case "accessories": BuildAccessories(t); break;
                case "desk_lamp": BuildDeskLamp(t); break;
                case "plant": BuildPlant(t); break;
                case "campfire": BuildCampfire(t); break;
                case "chest": BuildChest(t); break;
                case "water_barrel": BuildWaterBarrel(t); break;
                case "pc_tower": BuildPcTower(t); break;
                case "laptop": BuildLaptop(t); break;
                case "monitor": BuildMonitorGroup(t, "Monitor", Vector3.zero, 0f, 0); break;
                case "dual_monitor":
                    BuildMonitorGroup(t, "MonitorL", new Vector3(-0.31f, 0, 0), 12f, 0);
                    BuildMonitorGroup(t, "MonitorR", new Vector3(0.31f, 0, 0), -12f, 1);
                    break;
                case "triple_monitor":
                    BuildMonitorGroup(t, "MonitorL", new Vector3(-0.66f, 0, 0.035f), 25f, 1);
                    BuildMonitorGroup(t, "MonitorC", Vector3.zero, 0f, 0);
                    BuildMonitorGroup(t, "MonitorR", new Vector3(0.66f, 0, 0.035f), -25f, 2);
                    break;
                case "keyboard_mouse": BuildKeyboardMouse(t); break;
                case "speakers": BuildSpeakers(t); break;
                case "headphones": BuildHeadphones(t); break;
                case "gaming_chair": BuildGamingChair(t); break;
                case "camper_bed": BuildCamperBed(t); break;
                case "camper_desk": BuildCamperDesk(t); break;
                case "camper_kitchenette": BuildCamperKitchenette(t); break;
                case "camper_cabinet": BuildCamperCabinet(t); break;
                case "water_system": BuildWaterSystem(t); break;
                case "lantern": BuildLantern(t); break;
                case "stairs": BuildStairs(t); break;
                case "interior_stairs": BuildInteriorStairs(t); break;
                case "spiral_stairs": BuildSpiralStairs(t); break;
                case "camper_dinette": BuildCamperDinette(t); break;
                case "camper_sofa": BuildCamperSofa(t); break;
                case "camper_fridge": BuildCamperFridge(t); break;
                case "camper_table": BuildCamperTable(t); break;
                case "camper_toilet": BuildCamperToilet(t); break;
                case "armchair": PH(t, "modern_arm_chair_01", 0.9f); break;
                case "wooden_crate": PH(t, "wooden_crate_01", 0.64f); break;
                case "tool_chest": PH(t, "metal_tool_chest", 0.72f); break;
                case "garden_bench": PH(t, "painted_wooden_bench", 1.6f); break;
                case "oil_lamp": PH(t, "vintage_oil_lamp", 0.42f); break;
                case "jerrycan": PH(t, "metal_jerrycan", 0.52f); break;
                case "dining_table": BuildDiningTable(t); break;
                case "nightstand": BuildNightstand(t); break;
                case "stool": BuildStool(t); break;
                case "floor_lamp": BuildFloorLamp(t); break;
                case "table_lamp": BuildTableLamp(t); break;
                case "fireplace": BuildFireplace(t); break;
                case "porch_lantern": BuildPorchLantern(t); break;
                case "string_lights": BuildStringLights(t); break;
                case "wall_cabinet": BuildWallCabinet(t); break;
                case "wall_shelf": BuildWallShelf(t); break;
                case "wall_light": BuildWallLight(t); break;
                case "wall_tv": BuildWallTv(t); break;
                case "wall_tool_rack": BuildWallToolRack(t); break;
                case "wall_curtain": BuildWallCurtain(t); break;
                case "wall_hooks": BuildWallHooks(t); break;
                case "rug": BuildRug(t, false); break;
                case "runner_rug": BuildRug(t, true); break;
                case "potted_palm": BuildPottedPalm(t); break;
                case "vase": BuildVase(t); break;
                case "firewood_rack": BuildFirewoodRack(t); break;
                case "screen_divider": BuildScreenDivider(t); break;
                case "standing_mirror": BuildStandingMirror(t); break;
                case "wall_painting": BuildWallPainting(t); break;
                case "wall_mirror": BuildWallMirror(t); break;
                default: Round(t, "Fallback", new Vector3(0, def.Height * 0.5f, 0), new Vector3(def.Footprint.x, def.Height, def.Footprint.y), 0.05f, AssetLibrary.WoodFurniture); break;
            }
        }

        static void BuildAccessories(Transform t)
        {
            PH(t, "office_notepads", 0.55f);
            // Pen cup and mug make the desk feel used.
            Prim(t, PrimitiveType.Cylinder, "PenCup", new Vector3(-0.2f, 0.055f, -0.04f), new Vector3(0.075f, 0.055f, 0.075f), AssetLibrary.MetalDark);
            for (int i = 0; i < 4; i++)
                Prim(t, PrimitiveType.Cylinder, "Pen", new Vector3(-0.2f + (i - 1.5f) * 0.012f, 0.125f, -0.04f + (i % 2) * 0.012f), new Vector3(0.014f, 0.085f, 0.014f),
                    i % 2 == 0 ? AssetLibrary.AccentTeal : AssetLibrary.AccentRed, new Vector3(i * 4f - 6f, 0, i * 3f - 4f));
            Prim(t, PrimitiveType.Cylinder, "Mug", new Vector3(0.19f, 0.045f, 0.06f), new Vector3(0.09f, 0.045f, 0.09f), AssetLibrary.Cream);
            Box(t, "MugHandle", new Vector3(0.245f, 0.047f, 0.06f), new Vector3(0.03f, 0.055f, 0.016f), AssetLibrary.Cream);
        }

        static void BuildDeskLamp(Transform t)
        {
            PH(t, "desk_lamp_arm_01", 0.56f);
            var bulb = Round(t, "LampBulb", new Vector3(0f, 0.45f, 0.12f), new Vector3(0.07f, 0.07f, 0.07f), 0.03f, AssetLibrary.LampOff, default, false);
            var br = bulb.GetComponent<Renderer>();
            var light = AddPointLight(t, "LampLight", new Vector3(0f, 0.42f, 0.18f), new Color(1f, 0.78f, 0.52f), 7.5f, 3.2f);
            AddGlow(br, AssetLibrary.LampOn, AssetLibrary.LampOff, light);
        }

        static void BuildPlant(Transform t)
        {
            MeshObject(t, "Pot", MeshFactory.TaperedCylinder(0.16f, 0.23f, 0.32f, 14), new Vector3(0, 0.16f, 0), Vector3.one, AssetLibrary.PotCeramic);
            Prim(t, PrimitiveType.Cylinder, "PotRim", new Vector3(0, 0.315f, 0), new Vector3(0.49f, 0.02f, 0.49f), AssetLibrary.PotCeramic);
            Prim(t, PrimitiveType.Cylinder, "Soil", new Vector3(0, 0.333f, 0), new Vector3(0.43f, 0.006f, 0.43f), AssetLibrary.Soil);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.399f; float tilt = 16f + (i % 3) * 7f; float len = 0.55f + (i % 4) * 0.1f;
                float rad = tilt * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a) * Mathf.Sin(rad), Mathf.Cos(rad), Mathf.Cos(a) * Mathf.Sin(rad));
                Vector3 basePos = new Vector3(Mathf.Sin(a) * 0.03f, 0.34f, Mathf.Cos(a) * 0.03f);
                Vector3 center = basePos + dir * (len * 0.5f);
                Vector3 euler = new Vector3(tilt * Mathf.Cos(a), 0, -tilt * Mathf.Sin(a));
                MeshObject(t, "Stem", MeshFactory.TaperedCylinder(0.013f, 0.006f, len, 6), center, Vector3.one, AssetLibrary.Foliage[2], euler);
                Vector3 leafPos = basePos + dir * len;
                MeshObject(t, "Leaves", MeshFactory.NoisySphere(40 + i, 0.32f, 8, 5), leafPos, Vector3.one * (0.26f + (i % 3) * 0.035f), AssetLibrary.Foliage[i % 4], new Vector3(20 * i, 37 * i, 11 * i));
                MeshObject(t, "LeavesMid", MeshFactory.NoisySphere(70 + i, 0.3f, 8, 5), basePos + dir * (len * 0.58f) + new Vector3(Mathf.Cos(a) * 0.12f, 0.02f, -Mathf.Sin(a) * 0.12f), Vector3.one * 0.19f, AssetLibrary.Foliage[(i + 1) % 4], new Vector3(15 * i, 43 * i, 0));
            }
        }

        static void BuildCampfire(Transform t)
        {
            PH(t, "stone_fire_pit", 0.95f);
            var glowMat = AssetLibrary.LampOn;
            Round(t, "Embers", new Vector3(0, 0.19f, 0), new Vector3(0.34f, 0.06f, 0.34f), 0.03f, glowMat, default, false);
            Round(t, "FlameA", new Vector3(0.02f, 0.32f, 0f), new Vector3(0.16f, 0.3f, 0.16f), 0.07f, glowMat, new Vector3(0, 20, 4), false);
            Round(t, "FlameB", new Vector3(-0.07f, 0.3f, 0.04f), new Vector3(0.12f, 0.22f, 0.12f), 0.055f, glowMat, new Vector3(5, -15, -8), false);
            var light = AddPointLight(t, "FireLight", new Vector3(0f, 0.65f, 0f), new Color(1f, 0.52f, 0.22f), 9f, 3.4f);
            light.enabled = true;
            var flick = light.gameObject.AddComponent<FireFlicker>(); flick.fireLight = light; flick.baseIntensity = 3.4f;
            // Wood smoke rises from the fire and thins out in the air.
            var smoke = t.gameObject.AddComponent<SmokeEmitter>(); smoke.LocalOffset = new Vector3(0f, 0.55f, 0f); smoke.Size = 0.3f; smoke.Interval = 0.24f;
        }

        static void BuildChest(Transform t)
        {
            Round(t, "Body", new Vector3(0, 0.24f, 0), new Vector3(0.88f, 0.4f, 0.5f), 0.035f, AssetLibrary.WoodDark);
            Round(t, "Lid", new Vector3(0, 0.46f, -0.01f), new Vector3(0.9f, 0.15f, 0.54f), 0.05f, AssetLibrary.WoodTrim);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, "Band", new Vector3(s * 0.27f, 0.48f, 0), new Vector3(0.045f, 0.12f, 0.55f), AssetLibrary.MetalDark);
                Box(t, "BandLow", new Vector3(s * 0.27f, 0.12f, 0.252f), new Vector3(0.045f, 0.2f, 0.012f), AssetLibrary.MetalDark);
            }
            Box(t, "Latch", new Vector3(0, 0.4f, 0.265f), new Vector3(0.1f, 0.13f, 0.035f), AssetLibrary.Chrome);
            Box(t, "Lock", new Vector3(0, 0.39f, 0.288f), new Vector3(0.035f, 0.045f, 0.012f), AssetLibrary.MetalDark);
        }

        static void BuildWaterBarrel(Transform t)
        {
            Prim(t, PrimitiveType.Cylinder, "Barrel", new Vector3(0, 0.43f, 0), new Vector3(0.56f, 0.42f, 0.56f), AssetLibrary.WoodTrim);
            for (int i = 0; i < 4; i++)
                Prim(t, PrimitiveType.Cylinder, "Hoof", new Vector3(0, 0.16f + i * 0.19f, 0), new Vector3(0.6f, 0.024f, 0.6f), AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "WaterTop", new Vector3(0, 0.855f, 0), new Vector3(0.51f, 0.004f, 0.51f), AssetLibrary.Water, default, false);
            Prim(t, PrimitiveType.Cylinder, "Spigot", new Vector3(0.3f, 0.38f, 0), new Vector3(0.045f, 0.07f, 0.045f), AssetLibrary.Copper, new Vector3(0, 0, 90));
            Box(t, "SpigotTap", new Vector3(0.38f, 0.42f, 0), new Vector3(0.035f, 0.09f, 0.035f), AssetLibrary.Copper);
        }

        static void BuildPcTower(Transform t)
        {
            Round(t, "Case", new Vector3(0, 0.265f, 0), new Vector3(0.21f, 0.47f, 0.46f), 0.016f, AssetLibrary.MetalDark);
            Round(t, "FrontPanel", new Vector3(0, 0.265f, 0.234f), new Vector3(0.2f, 0.46f, 0.025f), 0.008f, AssetLibrary.BlackPlastic);
            Box(t, "FrontRGB", new Vector3(-0.083f, 0.27f, 0.25f), new Vector3(0.012f, 0.36f, 0.006f), AssetLibrary.RgbDim);
            for (int i = 0; i < 3; i++)
            {
                float fx = i == 2 ? 0f : (i == 0 ? -0.045f : 0.045f);
                float fy = i == 2 ? 0.115f : 0.27f;
                var ring = Prim(t, PrimitiveType.Cylinder, "FanRGB" + i, new Vector3(fx, fy, 0.252f), new Vector3(0.082f, 0.008f, 0.082f), AssetLibrary.RgbDim, new Vector3(90, 0, 0), false);
                var r = ring.GetComponent<Renderer>();
                AddGlow(r, AssetLibrary.RgbOn, AssetLibrary.RgbDim);
                Prim(ring, PrimitiveType.Cylinder, "Hub", new Vector3(0, 1.1f, 0), new Vector3(0.6f, 0.2f, 0.6f), AssetLibrary.BlackPlastic);
                for (int b = 0; b < 4; b++)
                    Box(ring, "Blade", new Vector3(0, 1.1f, 0), new Vector3(0.72f, 0.25f, 0.12f), AssetLibrary.BlackPlastic, new Vector3(0, b * 45f, 0));
            }
            Box(t, "PsuShroud", new Vector3(0, 0.065f, 0.238f), new Vector3(0.185f, 0.07f, 0.02f), AssetLibrary.MetalDark);
            Box(t, "PowerButton", new Vector3(0.07f, 0.485f, 0.24f), new Vector3(0.025f, 0.025f, 0.01f), AssetLibrary.Chrome);
            // side glass with frame
            Box(t, "GlassSide", new Vector3(-0.109f, 0.265f, 0.0f), new Vector3(0.006f, 0.39f, 0.34f), AssetLibrary.Glass, default, false, -1, false);
            for (int i = 0; i < 2; i++)
            {
                Box(t, "FrameV", new Vector3(-0.113f, 0.265f, i == 0 ? -0.195f : 0.195f), new Vector3(0.012f, 0.42f, 0.015f), AssetLibrary.MetalDark);
                Box(t, "FrameH", new Vector3(-0.113f, i == 0 ? 0.055f : 0.475f, 0f), new Vector3(0.012f, 0.015f, 0.4f), AssetLibrary.MetalDark);
            }
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
                Prim(t, PrimitiveType.Cylinder, "Foot", new Vector3(sx * 0.07f, 0.014f, sz * 0.17f), new Vector3(0.05f, 0.012f, 0.05f), AssetLibrary.Rubber);
        }

        static void BuildLaptop(Transform t)
        {
            Round(t, "Base", new Vector3(0, 0.012f, 0.01f), new Vector3(0.39f, 0.018f, 0.27f), 0.008f, AssetLibrary.MetalLight);
            for (int r = 0; r < 4; r++) for (int c = 0; c < 11; c++)
                Box(t, "Key", new Vector3(-0.135f + c * 0.027f, 0.024f, -0.035f + r * 0.023f), new Vector3(0.022f, 0.006f, 0.018f), AssetLibrary.BlackPlastic, default, false, -1, false);
            Round(t, "Trackpad", new Vector3(0, 0.023f, 0.083f), new Vector3(0.115f, 0.004f, 0.066f), 0.001f, AssetLibrary.MetalDark);
            var lid = new GameObject("Lid"); lid.transform.SetParent(t, false); lid.transform.localPosition = new Vector3(0, 0.023f, -0.13f); lid.transform.localRotation = Quaternion.Euler(-18f, 0, 0);
            Round(lid.transform, "LidShell", new Vector3(0, 0.12f, -0.006f), new Vector3(0.39f, 0.245f, 0.014f), 0.007f, AssetLibrary.MetalLight);
            Box(lid.transform, "Screen", new Vector3(0, 0.125f, 0.002f), new Vector3(0.355f, 0.208f, 0.006f), AssetLibrary.ScreenOff, default, false, -1, false);
            Box(lid.transform, "Webcam", new Vector3(0, 0.237f, 0.003f), new Vector3(0.012f, 0.006f, 0.004f), AssetLibrary.BlackPlastic, default, false, -1, false);
            var sr = lid.transform.Find("Screen").GetComponent<Renderer>();
            var light = AddPointLight(t, "ScreenLight", new Vector3(0, 0.18f, 0.15f), new Color(0.35f, 0.65f, 1f), 1.8f, 0.55f);
            AddGlow(sr, AssetLibrary.ScreenOn[0], AssetLibrary.ScreenOff, light);
        }

        static void BuildMonitorGroup(Transform t, string name, Vector3 localPos, float yaw, int style)
        {
            var g = new GameObject(name);
            g.transform.SetParent(t, false); g.transform.localPosition = localPos; g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            Round(g.transform, "Panel", new Vector3(0, 0.335f, 0), new Vector3(0.61f, 0.365f, 0.034f), 0.014f, AssetLibrary.BlackPlastic);
            var screen = Box(g.transform, "Screen", new Vector3(0, 0.337f, 0.019f), new Vector3(0.575f, 0.33f, 0.006f), AssetLibrary.ScreenOff, default, false, -1, false);
            Box(g.transform, "Neck", new Vector3(0, 0.115f, -0.025f), new Vector3(0.065f, 0.19f, 0.04f), AssetLibrary.MetalDark);
            Round(g.transform, "Base", new Vector3(0, 0.008f, -0.015f), new Vector3(0.25f, 0.016f, 0.17f), 0.007f, AssetLibrary.MetalDark);
            Box(g.transform, "Led", new Vector3(0.22f, 0.162f, 0.021f), new Vector3(0.015f, 0.008f, 0.005f), AssetLibrary.RgbDim, default, false, -1, false);
            var light = AddPointLight(g.transform, "ScreenLight", new Vector3(0, 0.34f, 0.22f), new Color(0.36f, 0.62f, 1f), 1.8f, 0.45f);
            AddGlow(screen.GetComponent<Renderer>(), AssetLibrary.ScreenOn[style % 3], AssetLibrary.ScreenOff, light);
        }

        static void BuildKeyboardMouse(Transform t)
        {
            Round(t, "DeskMat", new Vector3(0, 0.004f, 0), new Vector3(0.84f, 0.008f, 0.36f), 0.004f, AssetLibrary.FabricDark);
            Box(t, "MatLine", new Vector3(0, 0.009f, -0.17f), new Vector3(0.8f, 0.003f, 0.008f), AssetLibrary.AccentTeal, default, false, -1, false);
            Round(t, "Keyboard", new Vector3(-0.06f, 0.021f, -0.015f), new Vector3(0.45f, 0.022f, 0.155f), 0.008f, AssetLibrary.BlackPlastic);
            for (int r = 0; r < 4; r++) for (int c = 0; c < 12; c++)
                Box(t, "Key", new Vector3(-0.06f - 0.153f + c * 0.0275f, 0.035f, -0.058f + r * 0.028f), new Vector3(0.022f, 0.008f, 0.021f), r == 0 ? AssetLibrary.MetalDark : AssetLibrary.FabricDark, default, false, -1, false);
            Box(t, "Spacebar", new Vector3(-0.06f, 0.034f, 0.034f), new Vector3(0.15f, 0.008f, 0.021f), AssetLibrary.MetalDark, default, false, -1, false);
            Box(t, "RgbStrip", new Vector3(-0.06f, 0.015f, 0.065f), new Vector3(0.4f, 0.006f, 0.008f), AssetLibrary.RgbOn, default, false, -1, false);
            Prim(t, PrimitiveType.Sphere, "Mouse", new Vector3(0.295f, 0.024f, 0.025f), new Vector3(0.062f, 0.034f, 0.105f), AssetLibrary.BlackPlastic);
            Box(t, "ScrollWheel", new Vector3(0.295f, 0.041f, 0.005f), new Vector3(0.012f, 0.009f, 0.024f), AssetLibrary.RgbOn, default, false, -1, false);
            Box(t, "MouseLine", new Vector3(0.295f, 0.0415f, 0.045f), new Vector3(0.003f, 0.004f, 0.035f), AssetLibrary.MetalDark, default, false, -1, false);
        }

        static void BuildSpeakers(Transform t)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 0.2f;
                Round(t, "Cabinet", new Vector3(x, 0.145f, 0), new Vector3(0.17f, 0.28f, 0.2f), 0.018f, AssetLibrary.WoodDark);
                Round(t, "Baffle", new Vector3(x, 0.145f, 0.1f), new Vector3(0.14f, 0.24f, 0.012f), 0.01f, AssetLibrary.BlackPlastic);
                Prim(t, PrimitiveType.Cylinder, "Woofer", new Vector3(x, 0.09f, 0.108f), new Vector3(0.11f, 0.012f, 0.11f), AssetLibrary.MetalDark, new Vector3(90, 0, 0));
                Prim(t, PrimitiveType.Cylinder, "WooferCone", new Vector3(x, 0.09f, 0.121f), new Vector3(0.055f, 0.006f, 0.055f), AssetLibrary.Rubber, new Vector3(90, 0, 0));
                Prim(t, PrimitiveType.Cylinder, "Tweeter", new Vector3(x, 0.205f, 0.108f), new Vector3(0.05f, 0.01f, 0.05f), AssetLibrary.MetalDark, new Vector3(90, 0, 0));
                var ring = Prim(t, PrimitiveType.Cylinder, "RgbRing", new Vector3(x, 0.022f, 0.108f), new Vector3(0.13f, 0.004f, 0.13f), AssetLibrary.RgbDim, new Vector3(90, 0, 0));
                AddGlow(ring.GetComponent<Renderer>(), AssetLibrary.RgbDim, AssetLibrary.RgbDim);
            }
        }

        static void BuildHeadphones(Transform t)
        {
            Prim(t, PrimitiveType.Cylinder, "StandBase", new Vector3(0, 0.012f, 0), new Vector3(0.22f, 0.012f, 0.22f), AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "StandPole", new Vector3(0, 0.14f, 0), new Vector3(0.024f, 0.125f, 0.024f), AssetLibrary.MetalDark);
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Lerp(-80f, 80f, i / 6f) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(a) * 0.105f, 0.26f + Mathf.Cos(a) * 0.085f, 0);
                Round(t, "Band", p, new Vector3(0.036f, 0.024f, 0.075f), 0.01f, AssetLibrary.Leather, new Vector3(0, 0, -a * Mathf.Rad2Deg));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Prim(t, PrimitiveType.Cylinder, "EarCup", new Vector3(s * 0.09f, 0.2f, 0), new Vector3(0.105f, 0.045f, 0.115f), AssetLibrary.Leather, new Vector3(0, 0, 90));
                Prim(t, PrimitiveType.Cylinder, "EarRing", new Vector3(s * 0.113f, 0.2f, 0), new Vector3(0.09f, 0.009f, 0.1f), AssetLibrary.AccentRed, new Vector3(0, 0, 90));
            }
        }

        static void BuildGamingChair(Transform t)
        {
            // Five-star base and casters
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f;
                Box(t, "Spoke", new Vector3(0, 0.075f, 0), new Vector3(0.055f, 0.035f, 0.31f), AssetLibrary.MetalDark, new Vector3(0, a, 0));
                float rad = a * Mathf.Deg2Rad;
                Prim(t, PrimitiveType.Cylinder, "Caster", new Vector3(Mathf.Sin(rad) * 0.3f, 0.035f, Mathf.Cos(rad) * 0.3f), new Vector3(0.065f, 0.03f, 0.065f), AssetLibrary.Rubber, new Vector3(0, 0, 90));
            }
            Prim(t, PrimitiveType.Cylinder, "Lift", new Vector3(0, 0.27f, 0), new Vector3(0.07f, 0.18f, 0.07f), AssetLibrary.Chrome);
            Prim(t, PrimitiveType.Cylinder, "LiftSleeve", new Vector3(0, 0.22f, 0), new Vector3(0.095f, 0.1f, 0.095f), AssetLibrary.BlackPlastic);
            Round(t, "SeatPlate", new Vector3(0, 0.455f, 0), new Vector3(0.31f, 0.045f, 0.31f), 0.02f, AssetLibrary.MetalDark);
            Round(t, "Seat", new Vector3(0, 0.52f, 0.05f), new Vector3(0.53f, 0.14f, 0.5f), 0.055f, AssetLibrary.Leather);
            Box(t, "SeatAccentL", new Vector3(-0.24f, 0.52f, 0.05f), new Vector3(0.055f, 0.125f, 0.48f), AssetLibrary.AccentRed);
            Box(t, "SeatAccentR", new Vector3(0.24f, 0.52f, 0.05f), new Vector3(0.055f, 0.125f, 0.48f), AssetLibrary.AccentRed);
            var back = new GameObject("BackGroup"); back.transform.SetParent(t, false); back.transform.localPosition = new Vector3(0, 0.62f, -0.18f); back.transform.localRotation = Quaternion.Euler(-9f, 0, 0);
            Round(back.transform, "Backrest", new Vector3(0, 0.38f, 0), new Vector3(0.53f, 0.8f, 0.14f), 0.06f, AssetLibrary.Leather);
            Round(back.transform, "BackAccentL", new Vector3(-0.24f, 0.4f, 0.035f), new Vector3(0.075f, 0.72f, 0.11f), 0.03f, AssetLibrary.AccentRed);
            Round(back.transform, "BackAccentR", new Vector3(0.24f, 0.4f, 0.035f), new Vector3(0.075f, 0.72f, 0.11f), 0.03f, AssetLibrary.AccentRed);
            Round(back.transform, "Lumbar", new Vector3(0, 0.21f, 0.075f), new Vector3(0.34f, 0.19f, 0.06f), 0.025f, AssetLibrary.AccentRed);
            Round(back.transform, "Headrest", new Vector3(0, 0.85f, 0.015f), new Vector3(0.32f, 0.19f, 0.13f), 0.05f, AssetLibrary.Leather);
            Box(back.transform, "HeadAccent", new Vector3(0, 0.85f, 0.085f), new Vector3(0.13f, 0.035f, 0.015f), AssetLibrary.AccentRed);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, "ArmPost", new Vector3(s * 0.31f, 0.63f, -0.03f), new Vector3(0.055f, 0.22f, 0.07f), AssetLibrary.MetalDark);
                Round(t, "ArmPad", new Vector3(s * 0.31f, 0.755f, 0.035f), new Vector3(0.085f, 0.055f, 0.33f), 0.025f, AssetLibrary.Leather);
            }
        }

        static void BuildCamperBed(Transform t)
        {
            Round(t, "Frame", new Vector3(0, 0.2f, 0), new Vector3(0.68f, 0.12f, 1.84f), 0.025f, AssetLibrary.WoodFurniture);
            Round(t, "Mattress", new Vector3(0, 0.355f, 0.01f), new Vector3(0.64f, 0.17f, 1.77f), 0.05f, AssetLibrary.BedSheet);
            Round(t, "Pillow", new Vector3(0, 0.47f, -0.7f), new Vector3(0.42f, 0.1f, 0.28f), 0.045f, AssetLibrary.FabricLight);
            Round(t, "Blanket", new Vector3(0, 0.447f, 0.36f), new Vector3(0.655f, 0.035f, 0.94f), 0.017f, AssetLibrary.BedBlanket);
            Box(t, "BlanketFold", new Vector3(0, 0.471f, -0.1f), new Vector3(0.655f, 0.018f, 0.13f), AssetLibrary.FabricLight);
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
                Box(t, "Leg", new Vector3(sx * 0.29f, 0.07f, sz * 0.82f), new Vector3(0.055f, 0.14f, 0.055f), AssetLibrary.MetalDark);
        }

        static void BuildCamperDesk(Transform t)
        {
            Round(t, "Top", new Vector3(0, 0.715f, 0), new Vector3(0.43f, 0.035f, 0.99f), 0.014f, AssetLibrary.WoodFurniture);
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
                Box(t, "Leg", new Vector3(sx * 0.17f, 0.35f, sz * 0.43f), new Vector3(0.045f, 0.7f, 0.045f), AssetLibrary.MetalDark);
            Round(t, "Drawer", new Vector3(0, 0.62f, -0.12f), new Vector3(0.36f, 0.11f, 0.5f), 0.015f, AssetLibrary.WoodTrim);
            Box(t, "DrawerPull", new Vector3(0.185f, 0.62f, -0.12f), new Vector3(0.018f, 0.025f, 0.14f), AssetLibrary.Chrome);
            Box(t, "Apron", new Vector3(0, 0.675f, 0), new Vector3(0.36f, 0.06f, 0.86f), AssetLibrary.WoodTrim);
        }

        static void BuildCamperKitchenette(Transform t)
        {
            Round(t, "Cabinet", new Vector3(0, 0.36f, 0), new Vector3(0.5f, 0.7f, 0.68f), 0.02f, AssetLibrary.Cream);
            Box(t, "Kick", new Vector3(0, 0.04f, 0), new Vector3(0.44f, 0.08f, 0.6f), AssetLibrary.MetalDark);
            for (int s = -1; s <= 1; s += 2)
            {
                Round(t, "Door", new Vector3(s * 0.125f, 0.39f, 0.345f), new Vector3(0.235f, 0.58f, 0.022f), 0.012f, AssetLibrary.InteriorWood);
                Box(t, "Handle", new Vector3(s * 0.045f, 0.42f, 0.366f), new Vector3(0.018f, 0.16f, 0.022f), AssetLibrary.Chrome);
            }
            Round(t, "Counter", new Vector3(0, 0.755f, 0), new Vector3(0.54f, 0.045f, 0.72f), 0.015f, AssetLibrary.StoneTop);
            Round(t, "Cooktop", new Vector3(0, 0.785f, 0.12f), new Vector3(0.4f, 0.012f, 0.36f), 0.008f, AssetLibrary.BlackPlastic);
            for (int s = -1; s <= 1; s += 2)
                Prim(t, PrimitiveType.Cylinder, "Burner", new Vector3(s * 0.1f, 0.793f, 0.12f + s * 0.07f), new Vector3(0.15f, 0.008f, 0.15f), AssetLibrary.StoveOff);
            Round(t, "Sink", new Vector3(0, 0.779f, -0.2f), new Vector3(0.36f, 0.012f, 0.23f), 0.02f, AssetLibrary.MetalLight);
            Round(t, "SinkBasin", new Vector3(0, 0.787f, -0.2f), new Vector3(0.29f, 0.008f, 0.17f), 0.02f, AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "FaucetBase", new Vector3(0.19f, 0.82f, -0.25f), new Vector3(0.035f, 0.045f, 0.035f), AssetLibrary.Chrome);
            Prim(t, PrimitiveType.Cylinder, "FaucetNeck", new Vector3(0.19f, 0.9f, -0.25f), new Vector3(0.024f, 0.045f, 0.024f), AssetLibrary.Chrome);
            Box(t, "FaucetSpout", new Vector3(0.155f, 0.94f, -0.25f), new Vector3(0.15f, 0.024f, 0.024f), AssetLibrary.Chrome);
        }

        static void BuildCamperCabinet(Transform t)
        {
            Round(t, "Body", new Vector3(0, 0.84f, 0), new Vector3(0.48f, 1.68f, 0.52f), 0.02f, AssetLibrary.InteriorWood);
            Round(t, "Top", new Vector3(0, 1.695f, 0), new Vector3(0.5f, 0.05f, 0.54f), 0.015f, AssetLibrary.WoodTrim);
            Box(t, "Kick", new Vector3(0, 0.035f, 0.01f), new Vector3(0.44f, 0.07f, 0.48f), AssetLibrary.MetalDark);
            for (int s = -1; s <= 1; s += 2)
            {
                Round(t, "Door", new Vector3(s * 0.12f, 0.88f, 0.265f), new Vector3(0.232f, 1.54f, 0.024f), 0.012f, AssetLibrary.Cream);
                Box(t, "Handle", new Vector3(s * 0.04f, 1.0f, 0.286f), new Vector3(0.016f, 0.2f, 0.02f), AssetLibrary.Chrome);
            }
        }

        static void BuildWaterSystem(Transform t)
        {
            Prim(t, PrimitiveType.Cylinder, "Tank", new Vector3(-0.04f, 0.31f, -0.03f), new Vector3(0.3f, 0.21f, 0.3f), AssetLibrary.WhitePlastic);
            for (int i = 0; i < 3; i++)
                Prim(t, PrimitiveType.Cylinder, "Band", new Vector3(-0.04f, 0.19f + i * 0.11f, -0.03f), new Vector3(0.32f, 0.012f, 0.32f), AssetLibrary.BluePlastic);
            Round(t, "Pump", new Vector3(0.03f, 0.11f, 0.09f), new Vector3(0.3f, 0.22f, 0.22f), 0.03f, AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "Motor", new Vector3(0.03f, 0.2f, 0.06f), new Vector3(0.13f, 0.08f, 0.13f), AssetLibrary.MetalLight);
            Prim(t, PrimitiveType.Cylinder, "PipeVertical", new Vector3(0.14f, 0.34f, 0.02f), new Vector3(0.035f, 0.22f, 0.035f), AssetLibrary.Copper);
            Prim(t, PrimitiveType.Cylinder, "PipeElbow", new Vector3(0.08f, 0.54f, 0.02f), new Vector3(0.035f, 0.06f, 0.035f), AssetLibrary.Copper, new Vector3(0, 0, 90));
            Prim(t, PrimitiveType.Cylinder, "Gauge", new Vector3(-0.04f, 0.31f, 0.125f), new Vector3(0.09f, 0.012f, 0.09f), AssetLibrary.Cream, new Vector3(90, 0, 0));
            Box(t, "GaugeNeedle", new Vector3(-0.04f, 0.32f, 0.14f), new Vector3(0.008f, 0.045f, 0.008f), AssetLibrary.AccentRed, new Vector3(0, 0, -35f));
        }

        static void BuildLantern(Transform t)
        {
            Prim(t, PrimitiveType.Cylinder, "Base", new Vector3(0, 0.02f, 0), new Vector3(0.17f, 0.02f, 0.17f), AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "Top", new Vector3(0, 0.245f, 0), new Vector3(0.18f, 0.022f, 0.18f), AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "Glass", new Vector3(0, 0.135f, 0), new Vector3(0.145f, 0.07f, 0.145f), AssetLibrary.Glass, default, false);
            var core = Prim(t, PrimitiveType.Cylinder, "Core", new Vector3(0, 0.135f, 0), new Vector3(0.085f, 0.075f, 0.085f), AssetLibrary.LampOff, default, false);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.78f;
                Box(t, "Cage", new Vector3(Mathf.Cos(a) * 0.075f, 0.135f, Mathf.Sin(a) * 0.075f), new Vector3(0.012f, 0.18f, 0.012f), AssetLibrary.MetalDark);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = Mathf.Lerp(-85f, 85f, i / 4f) * Mathf.Deg2Rad;
                Round(t, "Handle", new Vector3(Mathf.Sin(a) * 0.07f, 0.29f + Mathf.Cos(a) * 0.055f, 0), new Vector3(0.014f, 0.014f, 0.024f), 0.006f, AssetLibrary.MetalDark, default, false);
            }
            var light = AddPointLight(t, "LanternLight", new Vector3(0, 0.16f, 0), new Color(1f, 0.76f, 0.46f), 8.5f, 3.4f);
            AddGlow(core.GetComponent<Renderer>(), AssetLibrary.LampOn, AssetLibrary.LampOff, light);
        }

        // -----------------------------------------------------------------------------------------
        // More camper-fit furniture: dinette, bench sofa, 12 V fridge, table, compost toilet
        // -----------------------------------------------------------------------------------------
        // -----------------------------------------------------------------------------------------
        // Timber stairs: 9 steps of 36 cm rise and 24 cm run, 1 m wide, plus a top landing.
        // Step boxes are real colliders on the Placed layer, so the player walks up them.
        // -----------------------------------------------------------------------------------------
        static void BuildStairs(Transform t)
        {
            Material wood = AssetLibrary.WoodFurniture, trim = AssetLibrary.WoodTrim, rail = AssetLibrary.WoodDark;
            const int steps = 9; const float rise = 0.36f, run = 0.24f;
            float z0 = -1.45f;
            for (int i = 0; i < steps; i++)
            {
                float top = rise * (i + 1);
                float zc = z0 + run * 0.5f + i * run;
                Box(t, "Step", new Vector3(0f, top - rise * 0.5f, zc), new Vector3(0.96f, rise, run), wood, default, true, Layers.Placed);
                Box(t, "Nose", new Vector3(0f, top - 0.02f, zc + run * 0.5f - 0.025f), new Vector3(0.98f, 0.04f, 0.05f), trim, default, false, -1, true);
            }
            float landingZ0 = z0 + run * steps;          // 0.71
            float landingLen = 1.45f - landingZ0;         // 0.74
            float topY = rise * steps;                    // 3.24
            Box(t, "Landing", new Vector3(0f, topY - 0.06f, landingZ0 + landingLen * 0.5f), new Vector3(0.96f, 0.12f, landingLen), wood, default, true, Layers.Placed);
            Box(t, "LandingNose", new Vector3(0f, topY - 0.02f, landingZ0 + 0.025f), new Vector3(0.98f, 0.04f, 0.05f), trim, default, false, -1, true);
            // Sloped side boards (stringers)
            float slope = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            float stairLen = Mathf.Sqrt(run * run + rise * rise) * steps;
            float runMidZ = z0 + run * steps * 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                // Slightly shorter than the slope so the lower end rests on the ground, not below it.
                Box(t, "Stringer", new Vector3(s * 0.5f, topY * 0.5f - 0.04f, runMidZ), new Vector3(0.05f, 0.28f, stairLen - 0.35f), trim, new Vector3(-slope, 0f, 0f), false);
            }
            // Handrails on both sides: 3 stair posts and 1 landing post per side, 0.9 m above the steps
            float[] pz = { -1.40f, -0.37f, 0.66f, 1.40f };
            float[] py = { 0f, rise * 4f, topY, topY };
            float[] ph = { 0.98f, 1.08f, 0.90f, 0.90f };
            float railY = topY * 0.5f + 0.90f;           // 2.52 at the stair mid point, 4.14 at the landing
            for (int s = -1; s <= 1; s += 2)
            {
                float hx = s * 0.47f;
                for (int i = 0; i < pz.Length; i++) Box(t, "Post", new Vector3(hx, py[i] + ph[i] * 0.5f, pz[i]), new Vector3(0.05f, ph[i], 0.05f), rail);
                Box(t, "Handrail", new Vector3(hx, railY, runMidZ), new Vector3(0.055f, 0.06f, stairLen * 0.98f), wood, new Vector3(-slope, 0f, 0f));
                Box(t, "LandingRail", new Vector3(hx, topY + 0.90f, (landingZ0 + 1.40f) * 0.5f), new Vector3(0.055f, 0.06f, 1.40f - landingZ0 + 0.04f), wood);
            }
        }

        // -----------------------------------------------------------------------------------------
        // Indoor stairs: a steep staircase that fills one 4 m cell. Origin at the cell centre,
        // the stairs climb toward +z from the back edge to a landing at the front edge (y 3.24).
        // -----------------------------------------------------------------------------------------
        static void BuildInteriorStairs(Transform t)
        {
            Material wood = AssetLibrary.WoodFurniture, trim = AssetLibrary.WoodTrim, rail = AssetLibrary.WoodDark;
            const int steps = 12; const float rise = 0.27f, run = 0.21f, w = 0.94f, topY = 3.24f;
            const float z0 = -1.95f, landingZ = 0.57f;          // steps run from -1.95 to 0.57, landing to 1.95
            for (int i = 0; i < steps; i++)
            {
                float top = rise * (i + 1);
                float zc = z0 + run * (i + 0.5f);
                Box(t, "Step", new Vector3(0f, top - rise * 0.5f, zc), new Vector3(w, rise, run), wood, default, true, Layers.Placed);
                Box(t, "Nose", new Vector3(0f, top - 0.02f, zc + run * 0.5f - 0.022f), new Vector3(w + 0.02f, 0.04f, 0.045f), trim, default, false, -1, true);
            }
            float landingLen = 1.95f - landingZ;
            Box(t, "Landing", new Vector3(0f, topY - 0.06f, landingZ + landingLen * 0.5f), new Vector3(w, 0.12f, landingLen), wood, default, true, Layers.Placed);
            Box(t, "LandingNose", new Vector3(0f, topY - 0.02f, landingZ + 0.025f), new Vector3(w + 0.02f, 0.04f, 0.05f), trim, default, false, -1, true);
            float slope = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            float runLen = Mathf.Sqrt(run * run + rise * rise) * steps;
            float runMidZ = z0 + run * steps * 0.5f;
            // The sloped boards are cut short so their low ends stay on top of the ground (bottom edge at y >= 0).
            Box(t, "UnderBoard", new Vector3(0f, topY * 0.5f, runMidZ + 0.13f), new Vector3(w - 0.12f, 0.06f, runLen - 0.5f), trim, new Vector3(-slope, 0f, 0f), false);
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s * (w * 0.5f - 0.02f);
                Box(t, "Stringer", new Vector3(sx, topY * 0.5f + 0.06f, runMidZ + 0.10f), new Vector3(0.05f, 0.26f, runLen - 0.35f), trim, new Vector3(-slope, 0f, 0f), false);
                float[] pz = { -1.93f, -1.05f, -0.21f, 0.55f, 1.92f };
                float[] py = { 0f, rise * 4f, rise * 8f, topY, 0f };
                float[] ph = { 0.95f, 1.03f, 1.03f, 0.95f, topY + 0.95f };
                for (int i = 0; i < pz.Length; i++) Box(t, "Post", new Vector3(sx, py[i] + ph[i] * 0.5f, pz[i]), new Vector3(0.055f, ph[i], 0.055f), rail);
                Box(t, "Handrail", new Vector3(sx, topY * 0.5f + 0.93f, runMidZ), new Vector3(0.06f, 0.065f, runLen + 0.05f), wood, new Vector3(-slope, 0f, 0f));
                Box(t, "LandingRail", new Vector3(sx, topY + 0.95f, (landingZ + 1.94f) * 0.5f), new Vector3(0.06f, 0.065f, 1.94f - landingZ + 0.03f), wood);
            }
        }

        // -----------------------------------------------------------------------------------------
        // Spiral stairs: 12 wedge steps around a central steel post, plus a railed bridge to the
        // cell edge in front (+z) at top height 3.24. Origin at the cell centre = the post.
        // -----------------------------------------------------------------------------------------
        static void BuildSpiralStairs(Transform t)
        {
            Material wood = AssetLibrary.WoodFurniture, trim = AssetLibrary.WoodTrim, rail = AssetLibrary.WoodDark, steel = AssetLibrary.MetalDark;
            const int steps = 12; const float rise = 0.27f, topY = 3.24f, rOut = 0.86f, rIn = 0.07f, rMid = 0.45f;
            Prim(t, PrimitiveType.Cylinder, "Post", new Vector3(0f, 1.72f, 0f), new Vector3(0.17f, 1.72f, 0.17f), steel);
            Prim(t, PrimitiveType.Cylinder, "PostFlange", new Vector3(0f, 0.03f, 0f), new Vector3(0.44f, 0.03f, 0.44f), steel);
            Prim(t, PrimitiveType.Sphere, "PostCap", new Vector3(0f, 3.58f, 0f), Vector3.one * 0.22f, steel);
            for (int i = 0; i < steps; i++)
            {
                float ang = 45f + (i + 0.5f) * 30f;                  // yaw of the step centre; the top step ends at the bridge (+z)
                float top = rise * (i + 1);
                float rad = ang * Mathf.Deg2Rad;
                Vector3 c = new Vector3(Mathf.Sin(rad) * rMid, top - rise * 0.5f, Mathf.Cos(rad) * rMid);
                float tang = 2f * rOut * Mathf.Sin(15f * Mathf.Deg2Rad) * 0.95f;
                Box(t, "Wedge", c, new Vector3(rOut - rIn, rise, tang * 0.86f), wood, new Vector3(0f, ang, 0f), true, Layers.Placed);
                Quaternion q = Quaternion.Euler(0f, ang, 0f);
                Box(t, "WedgeNose", c + q * new Vector3(0f, rise * 0.5f - 0.02f, tang * 0.43f - 0.02f), new Vector3(rOut - rIn + 0.02f, 0.04f, 0.05f), trim, new Vector3(0f, ang, 0f), false, -1, true);
            }
            const float bz0 = 0.42f, bz1 = 1.98f; float bl = bz1 - bz0, bcz = (bz0 + bz1) * 0.5f;
            Box(t, "Bridge", new Vector3(0f, topY - 0.06f, bcz), new Vector3(0.96f, 0.12f, bl), wood, default, true, Layers.Placed);
            Box(t, "BridgeNose", new Vector3(0f, topY - 0.02f, bz0 + 0.02f), new Vector3(0.98f, 0.04f, 0.05f), trim, default, false, -1, true);
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s * 0.46f;
                Box(t, "BridgeRail", new Vector3(sx, topY + 0.95f, bcz), new Vector3(0.06f, 0.065f, bl), wood);
                Box(t, "BridgeRailLow", new Vector3(sx, topY + 0.5f, bcz), new Vector3(0.04f, 0.04f, bl), wood, default, false);
                for (int k = 0; k < 5; k++)
                    Box(t, "BridgePost", new Vector3(sx, topY + 0.46f, bz0 + 0.05f + k * (bl - 0.1f) / 4f), new Vector3(0.06f, 0.92f, 0.06f), rail);
            }
            // Outer rim posts beside the bridge entrance and support legs under the bridge.
            for (int s = 1; s <= 2; s++)
            {
                float r = (45f + 150f + s * 22f) * Mathf.Deg2Rad;
                Box(t, "RimPost", new Vector3(Mathf.Sin(r) * 0.84f, topY + 0.42f, Mathf.Cos(r) * 0.84f), new Vector3(0.055f, 0.9f, 0.055f), rail);
            }
            Box(t, "BridgeLegL", new Vector3(-0.42f, topY * 0.5f - 0.02f, 1.86f), new Vector3(0.07f, topY - 0.1f, 0.07f), rail);
            Box(t, "BridgeLegR", new Vector3(0.42f, topY * 0.5f - 0.02f, 1.86f), new Vector3(0.07f, topY - 0.1f, 0.07f), rail);
        }

        // -----------------------------------------------------------------------------------------
        // Basements and bunkers: a 4 x 4 m room dug 3 m under the ground. Local y = 0 is ground level.
        // WorldBuilder cuts a matching hole in the terrain, so the room below is real to walk in.
        // -----------------------------------------------------------------------------------------
        /// <summary>
        /// Builds one dug-out room. Rooms can join into free layouts: openN/E/S/W remove the wall, rim and seams on that
        /// side and run the floor to the cell edge. stairs = false is a room that is reached through the room next to it.
        /// holeStrip (-1 west, +1 east) cuts a stairwell opening in the floor where the room below has its stairs.
        /// top = false is a room under another room: no rim caps and no roof.
        /// </summary>
        public static void BuildUndergroundModule(Transform t, bool bunker, bool stairs = true, bool stairsEast = false, int holeStrip = 0,
            bool openN = false, bool openE = false, bool openS = false, bool openW = false, bool topLevel = true)
        {
            Material conc = AssetLibrary.Concrete, concDark = Paint("CellarConcreteDark", new Color(0.42f, 0.42f, 0.4f), 0.12f);
            Material wood = AssetLibrary.WoodFurniture, trim = AssetLibrary.WoodTrim, rail = AssetLibrary.WoodDark, steel = AssetLibrary.MetalDark;
            Material sandbag = Paint("Sandbag", new Color(0.72f, 0.62f, 0.43f), 0.08f);
            float inner = bunker ? 1.56f : 1.70f;          // inner face of the retaining walls
            float wallT = 2f - inner;                        // wall thickness (outer face at 2.0 = hole edge)
            float wc = inner + wallT * 0.5f;                 // wall centre
            // Floor slab: top at -2.95 (the piece's FloorTopY). Open sides run the slab to the cell edge so joined rooms
            // have one floor. A stairwell hole leaves out the strip where the room below has its stairs.
            float slabX0 = openW ? -2f : -1.95f, slabX1 = openE ? 2f : 1.95f;
            float slabZ0 = openS ? -2f : -1.95f, slabZ1 = openN ? 2f : 1.95f;
            float slabZc = (slabZ0 + slabZ1) * 0.5f, slabZLen = slabZ1 - slabZ0;
            var segs = new List<Vector2>();
            if (holeStrip < 0) { segs.Add(new Vector2(slabX0, -inner)); if (slabX1 + 0.60f > 0.05f) segs.Add(new Vector2(-0.60f, slabX1)); }
            else if (holeStrip > 0) { if (inner - slabX0 > 0.05f) segs.Add(new Vector2(slabX0, inner)); segs.Add(new Vector2(0.60f, slabX1)); }
            else segs.Add(new Vector2(slabX0, slabX1));
            float ftZ0 = Mathf.Max(slabZ0, -1.75f), ftZ1 = Mathf.Min(slabZ1, 1.75f);
            foreach (var sg in segs)
            {
                Box(t, "Floor", new Vector3((sg.x + sg.y) * 0.5f, -3.03f, slabZc), new Vector3(sg.y - sg.x, 0.16f, slabZLen), conc, default, true, Layers.Structure);
                float fa = Mathf.Max(sg.x, -1.75f), fb = Mathf.Min(sg.y, 1.75f);
                if (fb - fa > 0.05f) Box(t, "FloorTop", new Vector3((fa + fb) * 0.5f, -2.952f, (ftZ0 + ftZ1) * 0.5f), new Vector3(fb - fa, 0.012f, ftZ1 - ftZ0), concDark, default, false, -1, false);
            }
            // Retaining walls from the floor up to the rim, with stone rim caps around the hole edge (top level only).
            for (int s = -1; s <= 1; s += 2)
            {
                bool openZ = s > 0 ? openN : openS, openX = s > 0 ? openE : openW;
                if (!openZ)
                {
                    Box(t, "WallZ", new Vector3(0f, -1.49f, s * wc), new Vector3(4f, 3.02f, wallT), conc, default, true, Layers.Structure);
                    if (topLevel) Box(t, "RimZ", new Vector3(0f, 0.055f, s * (wc + 0.05f)), new Vector3(4.12f, 0.07f, wallT + 0.2f), concDark);
                }
                if (!openX)
                {
                    float wl = openN || openS ? 4f : 4f - wallT * 2f;
                    Box(t, "WallX", new Vector3(s * wc, -1.49f, 0f), new Vector3(wallT, 3.02f, wl), conc, default, true, Layers.Structure);
                    if (topLevel) Box(t, "RimX", new Vector3(s * (wc + 0.05f), 0.055f, 0f), new Vector3(wallT + 0.2f, 0.07f, 4.12f - wallT * 2f), concDark);
                }
            }
            // Form-work seams on the walls (visual only).
            float seamXLen = (openN || openS) ? 3.95f : 3.7f, seamZLen = (openE || openW) ? 3.95f : 3.7f;
            for (int k = 0; k < 5; k++)
            {
                float y = -2.55f + k * 0.55f;
                for (int s = -1; s <= 1; s += 2)
                {
                    if (!(s > 0 ? openN : openS)) Box(t, "SeamZ", new Vector3(0f, y, s * (inner - 0.004f)), new Vector3(seamZLen, 0.03f, 0.012f), concDark, default, false, -1, false);
                    if (!(s > 0 ? openE : openW)) Box(t, "SeamX", new Vector3(s * (inner - 0.004f), y, 0f), new Vector3(0.012f, 0.03f, seamXLen), concDark, default, false, -1, false);
                }
            }
            // Interior timber stairs: top landing at the north end, down to the south. They sit on the west strip, or on
            // the east strip when the room below has its stairs on the west strip (so the floor hole and the stairs never overlap).
            const float topLand = -0.06f, landZ0 = 0.92f;
            const int steps = 10; const float rise = 0.29f;
            float stripL = -inner + 0.02f, stripR = -0.66f;
            if (stairsEast) { float nl = -stripR, nr = -stripL; stripL = nl; stripR = nr; }
            float scx = (stripL + stripR) * 0.5f, sw = stripR - stripL;
            float landZ1 = inner - 0.02f;
            float bottomZ = -(inner - 0.02f);
            float run = (landZ0 - bottomZ) / steps;
            if (stairs)
            {
                Box(t, "Landing", new Vector3(scx, topLand - 0.07f, (landZ0 + landZ1) * 0.5f), new Vector3(sw, 0.14f, landZ1 - landZ0), wood, default, true, Layers.Placed);
                Box(t, "LandingNose", new Vector3(scx, topLand - 0.02f, landZ0 + 0.025f), new Vector3(sw + 0.02f, 0.04f, 0.05f), trim, default, false, -1, true);
                for (int i = 0; i < steps; i++)
                {
                    float top = topLand - rise * (i + 1);
                    float zc = landZ0 - run * (i + 0.5f);
                    Box(t, "Step", new Vector3(scx, top - rise * 0.5f, zc), new Vector3(sw, rise, run + 0.03f), wood, default, true, Layers.Placed);
                    Box(t, "StepNose", new Vector3(scx, top - 0.02f, zc + run * 0.5f - 0.012f), new Vector3(sw + 0.02f, 0.04f, 0.045f), trim, default, false, -1, true);
                }
                float runMidZ = (landZ0 + bottomZ) * 0.5f;
                float midY = (topLand + (topLand - rise * steps)) * 0.5f;
                Box(t, "UnderBoard", new Vector3(scx, midY - 0.14f, runMidZ), new Vector3(sw - 0.08f, 0.05f, landZ0 - bottomZ + 0.05f), trim, new Vector3(-Mathf.Atan2(rise * steps, landZ0 - bottomZ) * Mathf.Rad2Deg, 0f, 0f), false);
                // Handrails: the wall side runs the whole way; the room side stops 1.15 m above the floor so you can step out at the bottom.
                // On an open side there is no wall beside the stairs, so the wall-side rail gets a collider.
                void SlopeRail(float hx, float zHi, float zLo, bool collide)
                {
                    float yHi = topLand + 0.93f;
                    float stepLo = topLand - rise * (landZ0 - zLo) / run;
                    float yLo = stepLo + 0.93f;
                    float dz = zHi - zLo, dy = yHi - yLo;
                    float len = Mathf.Sqrt(dz * dz + dy * dy);
                    float ang = -Mathf.Atan2(dy, dz) * Mathf.Rad2Deg;
                    Box(t, "Handrail", new Vector3(hx, (yHi + yLo) * 0.5f, (zHi + zLo) * 0.5f), new Vector3(0.065f, 0.07f, len + 0.04f), rail, new Vector3(ang, 0f, 0f), collide, collide ? Layers.Placed : 0);
                    Box(t, "RailPost", new Vector3(hx, stepLo + 0.465f, zLo), new Vector3(0.055f, 0.93f, 0.055f), rail);
                    Box(t, "RailPostTop", new Vector3(hx, topLand + 0.465f, zHi), new Vector3(0.055f, 0.93f, 0.055f), rail);
                }
                float wallHx = stairsEast ? stripR - 0.03f : stripL + 0.03f, roomHx = stairsEast ? stripL + 0.03f : stripR - 0.03f;
                SlopeRail(wallHx, landZ0, bottomZ + 0.04f, stairsEast ? openE : openW);
                SlopeRail(roomHx, landZ0, bottomZ + 1.15f, true);
                // Landing guard rails on both sides and the open corner post.
                for (int s = -1; s <= 1; s += 2)
                {
                    float hx = s < 0 ? stripL + 0.03f : stripR - 0.03f;
                    Box(t, "LandingRail", new Vector3(hx, topLand + 0.95f, (landZ0 + landZ1) * 0.5f), new Vector3(0.06f, 0.07f, landZ1 - landZ0), rail);
                    Box(t, "LandingPost", new Vector3(hx, topLand + 0.465f, landZ1 - 0.04f), new Vector3(0.055f, 0.93f, 0.055f), rail);
                }
                // A caged bulb over the stairs.
                Prim(t, PrimitiveType.Cylinder, "BulbCap", new Vector3(scx, -0.33f, landZ1 - 0.08f), new Vector3(0.07f, 0.03f, 0.07f), steel, default, false, -1, false);
                Prim(t, PrimitiveType.Sphere, "Bulb", new Vector3(scx, -0.40f, landZ1 - 0.08f), Vector3.one * 0.09f, AssetLibrary.LampOn, default, false, -1, false);
                var l1 = AddPointLight(t, "CellarLight", new Vector3(scx + (stairsEast ? -0.1f : 0.1f), -0.5f, landZ1 - 0.2f), new Color(1f, 0.84f, 0.6f), 7.5f, 1.7f); l1.enabled = true;
            }

            if (bunker && topLevel)
            {
                // Reinforced concrete roof flush with the ground. It leaves an opening over the upper stairs for the hatch.
                float roofZ = -1.10f;                        // south of this line the stair strip is roofed (headroom is fine there)
                float rmX0 = stairsEast ? -2f : stripR, rmX1 = stairsEast ? stripL : 2f;
                Box(t, "RoofMain", new Vector3((rmX0 + rmX1) * 0.5f, -0.12f, 0f), new Vector3(rmX1 - rmX0, 0.28f, 4.0f), conc, default, true, Layers.Structure);
                Box(t, "RoofSouth", new Vector3(scx, -0.12f, (-2.0f + roofZ) * 0.5f), new Vector3(sw, 0.28f, roofZ + 2.0f), conc, default, true, Layers.Structure);
                // Hatch frame around the roof opening (dark steel strips).
                Box(t, "HatchFrameX", new Vector3(stairsEast ? stripL - 0.03f : stripR + 0.03f, 0.04f, 1.46f), new Vector3(0.07f, 0.07f, 1.08f), steel);
                Box(t, "HatchFrameN", new Vector3(scx, 0.04f, 1.99f), new Vector3(1.4f, 0.07f, 0.07f), steel);
                Box(t, "HatchFrameS", new Vector3(scx, 0.04f, roofZ - 0.03f), new Vector3(1.4f, 0.07f, 0.07f), steel);
                // The steel hatch lid stands open at the south end of the opening.
                Box(t, "HatchLid", new Vector3(scx, 0.47f, roofZ + 0.16f), new Vector3(1.06f, 0.055f, 0.95f), steel, new Vector3(-70f, 0f, 0f));
                Box(t, "HatchLidInset", new Vector3(scx, 0.475f, roofZ + 0.17f), new Vector3(0.84f, 0.065f, 0.72f), AssetLibrary.MetalDark, new Vector3(-70f, 0f, 0f), false);
                Box(t, "HatchHandle", new Vector3(scx, 0.75f, roofZ + 0.06f), new Vector3(0.3f, 0.045f, 0.05f), AssetLibrary.Chrome, new Vector3(-70f, 0f, 0f), false);
                // Sandbags along the outer edge (skipped on an open side, where the next room's roof continues).
                float sbx = stairsEast ? -1f : 1f;
                if (!(stairsEast ? openW : openE))
                {
                    for (int k = 0; k < 6; k++) Round(t, "Sandbag", new Vector3(sbx * 1.62f, 0.085f, -1.5f + k * 0.6f), new Vector3(0.5f, 0.17f, 0.34f), 0.08f, sandbag, new Vector3(0f, (k % 2) * 6f - 3f, 0f));
                    for (int k = 0; k < 4; k++) Round(t, "SandbagTop", new Vector3(sbx * 1.64f, 0.23f, -1.2f + k * 1.2f), new Vector3(0.46f, 0.16f, 0.32f), 0.08f, sandbag, new Vector3(0f, (k % 2 == 0) ? 4f : -4f, 0f));
                }
                Round(t, "SandbagCorner", new Vector3(sbx * 0.9f, 0.085f, -1.62f), new Vector3(0.5f, 0.17f, 0.34f), 0.08f, sandbag, new Vector3(0f, 80f, 0f));
                if (!openN) Round(t, "SandbagCorner2", new Vector3(0.1f, 0.085f, 1.62f), new Vector3(0.5f, 0.17f, 0.34f), 0.08f, sandbag, new Vector3(0f, -12f, 0f));
                // Two air vents with mushroom caps.
                Prim(t, PrimitiveType.Cylinder, "Vent", new Vector3(1.15f, 0.28f, -1.5f), new Vector3(0.11f, 0.28f, 0.11f), steel);
                Prim(t, PrimitiveType.Cylinder, "VentCap", new Vector3(1.15f, 0.58f, -1.5f), new Vector3(0.3f, 0.03f, 0.3f), AssetLibrary.MetalLight);
                Prim(t, PrimitiveType.Cylinder, "VentB", new Vector3(0.45f, 0.22f, -1.5f), new Vector3(0.09f, 0.22f, 0.09f), steel);
                Prim(t, PrimitiveType.Sphere, "VentBElbow", new Vector3(0.38f, 0.44f, -1.5f), Vector3.one * 0.13f, steel);
                // Periscope with a small glass head, on the roof side away from the stairs.
                float perX = stairsEast ? -1.0f : 1.0f;
                Box(t, "PeriscopeStem", new Vector3(perX, 0.24f, 1.2f), new Vector3(0.09f, 0.48f, 0.09f), steel);
                Box(t, "PeriscopeHead", new Vector3(perX, 0.5f, 1.2f), new Vector3(0.26f, 0.12f, 0.13f), steel);
                Box(t, "PeriscopeGlass", new Vector3(perX, 0.5f, 1.272f), new Vector3(0.2f, 0.07f, 0.02f), AssetLibrary.Glass, default, false, -1, false);
                // Room bulb under the roof.
                Box(t, "RoomBulbCap", new Vector3(stairsEast ? -0.7f : 0.7f, -0.29f, 0.3f), new Vector3(0.07f, 0.03f, 0.07f), steel, default, false, -1, false);
                Box(t, "RoomBulb", new Vector3(stairsEast ? -0.7f : 0.7f, -0.36f, 0.3f), Vector3.one * 0.09f, AssetLibrary.LampOn, default, false, -1, false);
                var l2 = AddPointLight(t, "BunkerLight", new Vector3(stairsEast ? -0.6f : 0.6f, -0.55f, 0.3f), new Color(1f, 0.86f, 0.62f), 6.5f, 1.6f); l2.enabled = true;
            }
            else if (!stairs || !topLevel)
            {
                // Room bulb and light for rooms without stairs and for rooms on lower levels.
                Box(t, "RoomBulbCap", new Vector3(0f, -0.29f, 0.3f), new Vector3(0.07f, 0.03f, 0.07f), steel, default, false, -1, false);
                Box(t, "RoomBulb", new Vector3(0f, -0.36f, 0.3f), Vector3.one * 0.09f, AssetLibrary.LampOn, default, false, -1, false);
                var l2 = AddPointLight(t, "RoomLight", new Vector3(-0.1f, -0.55f, 0.3f), new Color(1f, 0.86f, 0.62f), 7.0f, 1.7f); l2.enabled = true;
            }
        }

        static void BuildCamperDinette(Transform t)
        {
            // Two facing benches along z with a pedestal table between them.
            for (int s = -1; s <= 1; s += 2)
            {
                float bz = s * 0.33f;
                Round(t, "Bench", new Vector3(0, 0.19f, bz), new Vector3(0.82f, 0.34f, 0.32f), 0.03f, AssetLibrary.WoodFurniture);
                Box(t, "Kick", new Vector3(0, 0.03f, bz), new Vector3(0.76f, 0.06f, 0.26f), AssetLibrary.MetalDark);
                Round(t, "Seat", new Vector3(0, 0.41f, bz - s * 0.015f), new Vector3(0.78f, 0.1f, 0.29f), 0.045f, AssetLibrary.FabricLight);
                Round(t, "Back", new Vector3(0, 0.63f, s * 0.47f), new Vector3(0.82f, 0.4f, 0.07f), 0.03f, AssetLibrary.WoodFurniture, new Vector3(s * -6f, 0, 0));
                Round(t, "BackPad", new Vector3(0, 0.6f, s * 0.43f), new Vector3(0.72f, 0.28f, 0.05f), 0.025f, AssetLibrary.BedBlanket, new Vector3(s * -6f, 0, 0));
            }
            Round(t, "TableTop", new Vector3(0, 0.72f, 0), new Vector3(0.62f, 0.035f, 0.34f), 0.015f, AssetLibrary.WoodTrim);
            Box(t, "TableLeg", new Vector3(0, 0.36f, 0), new Vector3(0.07f, 0.72f, 0.07f), AssetLibrary.MetalDark);
            Round(t, "TableFoot", new Vector3(0, 0.015f, 0), new Vector3(0.4f, 0.03f, 0.22f), 0.012f, AssetLibrary.MetalDark);
            Round(t, "Cup", new Vector3(0.12f, 0.765f, 0.02f), new Vector3(0.08f, 0.06f, 0.08f), 0.025f, AssetLibrary.Cream, default, false);
        }

        static void BuildCamperSofa(Transform t)
        {
            // Narrow bench sofa: back at the wall side (-z), storage drawer under the seat (front +z).
            Round(t, "Base", new Vector3(0, 0.21f, 0.01f), new Vector3(1.2f, 0.34f, 0.56f), 0.03f, AssetLibrary.WoodFurniture);
            Box(t, "Kick", new Vector3(0, 0.035f, 0.02f), new Vector3(1.12f, 0.07f, 0.46f), AssetLibrary.MetalDark);
            Round(t, "DrawerFront", new Vector3(0, 0.2f, 0.295f), new Vector3(1.08f, 0.2f, 0.022f), 0.012f, AssetLibrary.Cream);
            Box(t, "DrawerPull", new Vector3(0, 0.26f, 0.312f), new Vector3(0.26f, 0.022f, 0.02f), AssetLibrary.Chrome);
            Round(t, "Seat", new Vector3(0, 0.445f, 0.04f), new Vector3(1.17f, 0.14f, 0.5f), 0.055f, AssetLibrary.BedBlanket);
            Round(t, "Back", new Vector3(0, 0.57f, -0.265f), new Vector3(1.2f, 0.5f, 0.08f), 0.03f, AssetLibrary.WoodFurniture);
            for (int s = -1; s <= 1; s += 2)
            {
                Round(t, "BackPad", new Vector3(s * 0.3f, 0.66f, -0.2f), new Vector3(0.55f, 0.34f, 0.13f), 0.05f, AssetLibrary.FabricLight, new Vector3(-8f, 0, 0));
                Round(t, "Arm", new Vector3(s * 0.6f, 0.56f, 0f), new Vector3(0.075f, 0.36f, 0.56f), 0.035f, AssetLibrary.WoodFurniture);
                Round(t, "ThrowPillow", new Vector3(s * 0.42f, 0.57f, 0.02f), new Vector3(0.22f, 0.2f, 0.1f), 0.045f, s < 0 ? AssetLibrary.AccentTeal : AssetLibrary.AccentRed, new Vector3(-18f, s * 14f, s * -6f));
            }
        }

        static void BuildCamperFridge(Transform t)
        {
            // Compact 12 V compressor fridge: door toward +z, vent grille at the bottom, small status LED.
            Round(t, "Body", new Vector3(0, 0.43f, 0f), new Vector3(0.46f, 0.84f, 0.49f), 0.035f, AssetLibrary.MetalLight);
            Round(t, "Door", new Vector3(0, 0.53f, 0.25f), new Vector3(0.44f, 0.6f, 0.035f), 0.02f, AssetLibrary.Cream);
            Box(t, "Gasket", new Vector3(0, 0.53f, 0.228f), new Vector3(0.4f, 0.56f, 0.012f), AssetLibrary.MetalDark);
            Round(t, "Handle", new Vector3(0.165f, 0.55f, 0.276f), new Vector3(0.03f, 0.34f, 0.035f), 0.012f, AssetLibrary.Chrome);
            Round(t, "VentBox", new Vector3(0, 0.115f, 0.245f), new Vector3(0.42f, 0.16f, 0.03f), 0.012f, AssetLibrary.BlackPlastic);
            for (int i = 0; i < 4; i++) Box(t, "VentSlat", new Vector3(0, 0.06f + i * 0.037f, 0.262f), new Vector3(0.37f, 0.012f, 0.012f), AssetLibrary.MetalDark);
            Box(t, "Led", new Vector3(-0.16f, 0.83f, 0.248f), new Vector3(0.03f, 0.014f, 0.008f), AssetLibrary.AccentTeal, default, false, -1, false);
            Box(t, "Feet", new Vector3(0, 0.01f, 0f), new Vector3(0.4f, 0.02f, 0.42f), AssetLibrary.Rubber);
        }

        static void BuildCamperTable(Transform t)
        {
            Round(t, "Top", new Vector3(0, 0.712f, 0), new Vector3(0.44f, 0.035f, 0.74f), 0.016f, AssetLibrary.WoodFurniture);
            Round(t, "EdgeTrim", new Vector3(0, 0.693f, 0), new Vector3(0.4f, 0.022f, 0.7f), 0.01f, AssetLibrary.WoodTrim);
            Box(t, "Pedestal", new Vector3(0, 0.36f, 0), new Vector3(0.062f, 0.68f, 0.062f), AssetLibrary.MetalDark);
            Round(t, "Foot", new Vector3(0, 0.015f, 0), new Vector3(0.34f, 0.03f, 0.52f), 0.012f, AssetLibrary.MetalDark);
            Box(t, "Bracket", new Vector3(0, 0.665f, 0), new Vector3(0.3f, 0.03f, 0.05f), AssetLibrary.MetalDark);
        }

        static void BuildCamperToilet(Transform t)
        {
            Round(t, "Base", new Vector3(0, 0.18f, 0), new Vector3(0.38f, 0.36f, 0.44f), 0.035f, AssetLibrary.WhitePlastic);
            Round(t, "Seat", new Vector3(0, 0.375f, 0.01f), new Vector3(0.36f, 0.035f, 0.4f), 0.016f, AssetLibrary.Cream);
            Round(t, "Lid", new Vector3(0, 0.41f, -0.01f), new Vector3(0.37f, 0.035f, 0.42f), 0.016f, AssetLibrary.WoodTrim);
            Box(t, "Hinge", new Vector3(0, 0.4f, -0.225f), new Vector3(0.26f, 0.035f, 0.03f), AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "VentPipe", new Vector3(-0.19f, 0.24f, -0.19f), new Vector3(0.05f, 0.24f, 0.05f), AssetLibrary.MetalLight);
            Prim(t, PrimitiveType.Cylinder, "VentCap", new Vector3(-0.19f, 0.48f, -0.19f), new Vector3(0.07f, 0.02f, 0.07f), AssetLibrary.MetalDark);
            Box(t, "FootSwitch", new Vector3(0.17f, 0.06f, 0.2f), new Vector3(0.07f, 0.02f, 0.06f), AssetLibrary.MetalDark);
        }

        // -----------------------------------------------------------------------------------------
        // Wall-mounted items. Local +z points out of the wall; the back sits at z = -Footprint.y / 2.
        // -----------------------------------------------------------------------------------------
        // -----------------------------------------------------------------------------------------
        // More home furniture and lighting: dining table, nightstand, stool, lamps, fireplace, porch lantern, string lights
        // -----------------------------------------------------------------------------------------
        static void BuildDiningTable(Transform t)
        {
            Material wood = AssetLibrary.WoodFurniture, trim = AssetLibrary.WoodTrim, dark = AssetLibrary.WoodDark;
            Round(t, "Top", new Vector3(0f, 0.745f, 0f), new Vector3(1.86f, 0.07f, 0.92f), 0.018f, wood);
            Round(t, "Runner", new Vector3(0f, 0.783f, 0f), new Vector3(0.5f, 0.008f, 0.9f), 0.004f, AssetLibrary.BedBlanket, default, false);
            Box(t, "ApronF", new Vector3(0f, 0.665f, 0.36f), new Vector3(1.6f, 0.09f, 0.04f), trim);
            Box(t, "ApronB", new Vector3(0f, 0.665f, -0.36f), new Vector3(1.6f, 0.09f, 0.04f), trim);
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
                MeshObject(t, "Leg", MeshFactory.TaperedCylinder(0.036f, 0.05f, 0.71f, 10), new Vector3(sx * 0.82f, 0.355f, sz * 0.36f), Vector3.one, dark);
            // A bowl and two mugs, so the table looks used.
            MeshObject(t, "Bowl", MeshFactory.TaperedCylinder(0.15f, 0.08f, 0.09f, 16), new Vector3(0.1f, 0.82f, 0.03f), Vector3.one, AssetLibrary.PotCeramic);
            Prim(t, PrimitiveType.Cylinder, "MugA", new Vector3(-0.28f, 0.815f, 0.2f), new Vector3(0.085f, 0.042f, 0.085f), AssetLibrary.Cream);
            Prim(t, PrimitiveType.Cylinder, "MugB", new Vector3(0.36f, 0.815f, -0.22f), new Vector3(0.085f, 0.042f, 0.085f), AssetLibrary.AccentTeal);
        }

        static void BuildNightstand(Transform t)
        {
            Material wood = AssetLibrary.WoodFurniture, dark = AssetLibrary.WoodDark, trim = AssetLibrary.WoodTrim;
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
                MeshObject(t, "Leg", MeshFactory.TaperedCylinder(0.022f, 0.028f, 0.09f, 8), new Vector3(sx * 0.2f, 0.045f, sz * 0.17f), Vector3.one, dark);
            Round(t, "Body", new Vector3(0f, 0.33f, 0f), new Vector3(0.5f, 0.48f, 0.44f), 0.03f, wood);
            Round(t, "Top", new Vector3(0f, 0.585f, 0f), new Vector3(0.54f, 0.05f, 0.48f), 0.018f, dark);
            Round(t, "Drawer", new Vector3(0f, 0.4f, 0.222f), new Vector3(0.42f, 0.17f, 0.03f), 0.012f, trim);
            Round(t, "DrawerLow", new Vector3(0f, 0.2f, 0.222f), new Vector3(0.42f, 0.17f, 0.03f), 0.012f, trim);
            Prim(t, PrimitiveType.Cylinder, "KnobA", new Vector3(0f, 0.4f, 0.25f), new Vector3(0.04f, 0.016f, 0.04f), AssetLibrary.Chrome, new Vector3(90f, 0f, 0f));
            Prim(t, PrimitiveType.Cylinder, "KnobB", new Vector3(0f, 0.2f, 0.25f), new Vector3(0.04f, 0.016f, 0.04f), AssetLibrary.Chrome, new Vector3(90f, 0f, 0f));
        }

        static void BuildStool(Transform t)
        {
            Prim(t, PrimitiveType.Cylinder, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(0.4f, 0.024f, 0.4f), AssetLibrary.WoodFurniture);
            Round(t, "Pad", new Vector3(0f, 0.474f, 0f), new Vector3(0.34f, 0.03f, 0.34f), 0.04f, AssetLibrary.FabricLight);
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
                MeshObject(t, "Leg", MeshFactory.TaperedCylinder(0.02f, 0.028f, 0.44f, 8), new Vector3(sx * 0.14f, 0.22f, sz * 0.14f), Vector3.one, AssetLibrary.WoodDark, new Vector3(sz * 4f, 0f, -sx * 4f));
            Box(t, "BraceA", new Vector3(0f, 0.16f, 0.14f), new Vector3(0.27f, 0.025f, 0.025f), AssetLibrary.WoodDark);
            Box(t, "BraceB", new Vector3(0f, 0.16f, -0.14f), new Vector3(0.27f, 0.025f, 0.025f), AssetLibrary.WoodDark);
            Box(t, "BraceC", new Vector3(0.14f, 0.16f, 0f), new Vector3(0.025f, 0.025f, 0.27f), AssetLibrary.WoodDark);
            Box(t, "BraceD", new Vector3(-0.14f, 0.16f, 0f), new Vector3(0.025f, 0.025f, 0.27f), AssetLibrary.WoodDark);
        }

        static void BuildFloorLamp(Transform t)
        {
            Prim(t, PrimitiveType.Cylinder, "Base", new Vector3(0f, 0.02f, 0f), new Vector3(0.36f, 0.02f, 0.36f), AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "BaseCap", new Vector3(0f, 0.05f, 0f), new Vector3(0.12f, 0.03f, 0.12f), AssetLibrary.Chrome);
            Prim(t, PrimitiveType.Cylinder, "Pole", new Vector3(0f, 0.78f, 0f), new Vector3(0.034f, 0.74f, 0.034f), AssetLibrary.MetalLight);
            MeshObject(t, "Shade", MeshFactory.TaperedCylinder(0.15f, 0.25f, 0.3f, 18), new Vector3(0f, 1.53f, 0f), Vector3.one, AssetLibrary.Cream, default, false);
            Prim(t, PrimitiveType.Cylinder, "ShadeRim", new Vector3(0f, 1.38f, 0f), new Vector3(0.5f, 0.008f, 0.5f), AssetLibrary.WoodDark, default, false);
            var core = Prim(t, PrimitiveType.Sphere, "Bulb", new Vector3(0f, 1.4f, 0f), Vector3.one * 0.11f, AssetLibrary.LampOff, default, false, -1, false);
            var light = AddPointLight(t, "FloorLampLight", new Vector3(0f, 1.42f, 0f), new Color(1f, 0.8f, 0.56f), 10f, 3.4f);
            AddGlow(core.GetComponent<Renderer>(), AssetLibrary.LampOn, AssetLibrary.LampOff, light);
        }

        static void BuildTableLamp(Transform t)
        {
            Prim(t, PrimitiveType.Cylinder, "Base", new Vector3(0f, 0.02f, 0f), new Vector3(0.18f, 0.02f, 0.18f), AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "Stem", new Vector3(0f, 0.19f, 0f), new Vector3(0.03f, 0.16f, 0.03f), AssetLibrary.Chrome);
            MeshObject(t, "Shade", MeshFactory.TaperedCylinder(0.11f, 0.17f, 0.22f, 16), new Vector3(0f, 0.42f, 0f), Vector3.one, AssetLibrary.FabricLight, default, false);
            var core = Prim(t, PrimitiveType.Sphere, "Bulb", new Vector3(0f, 0.3f, 0f), Vector3.one * 0.075f, AssetLibrary.LampOff, default, false, -1, false);
            var light = AddPointLight(t, "TableLampLight", new Vector3(0f, 0.33f, 0f), new Color(1f, 0.82f, 0.58f), 6.5f, 2.4f);
            AddGlow(core.GetComponent<Renderer>(), AssetLibrary.LampOn, AssetLibrary.LampOff, light);
        }

        static void BuildFireplace(Transform t)
        {
            Material stone = AssetLibrary.Rock, trim = AssetLibrary.Concrete, glowMat = AssetLibrary.LampOn;
            Box(t, "Hearth", new Vector3(0f, 0.06f, 0f), new Vector3(1.6f, 0.12f, 0.62f), trim);
            for (int sx = -1; sx <= 1; sx += 2)
                Round(t, "Pier", new Vector3(sx * 0.55f, 0.62f, 0f), new Vector3(0.42f, 1.0f, 0.5f), 0.04f, stone);
            Round(t, "Lintel", new Vector3(0f, 1.2f, 0f), new Vector3(1.56f, 0.24f, 0.54f), 0.04f, stone);
            Round(t, "Mantel", new Vector3(0f, 1.345f, 0.02f), new Vector3(1.64f, 0.06f, 0.6f), 0.018f, AssetLibrary.WoodDark);
            Round(t, "FireBack", new Vector3(0f, 0.62f, -0.17f), new Vector3(0.74f, 0.94f, 0.1f), 0.02f, AssetLibrary.BlackPlastic);
            // Grate, logs and glowing flames inside the firebox.
            Box(t, "Grate", new Vector3(0f, 0.15f, 0.02f), new Vector3(0.66f, 0.035f, 0.36f), AssetLibrary.MetalDark);
            for (int i = 0; i < 3; i++)
                Prim(t, PrimitiveType.Cylinder, "Log", new Vector3(-0.09f + i * 0.09f, 0.22f + (i % 2) * 0.02f, 0.04f + (i % 2) * 0.07f), new Vector3(0.1f, 0.27f, 0.1f), AssetLibrary.Bark, new Vector3(0f, 12f + i * 9f, 90f));
            Round(t, "Embers", new Vector3(0f, 0.2f, 0.04f), new Vector3(0.4f, 0.05f, 0.26f), 0.02f, glowMat, default, false);
            Round(t, "FlameA", new Vector3(0.03f, 0.36f, 0.04f), new Vector3(0.2f, 0.34f, 0.16f), 0.07f, glowMat, new Vector3(0f, 20f, 4f), false);
            Round(t, "FlameB", new Vector3(-0.1f, 0.33f, 0.06f), new Vector3(0.15f, 0.26f, 0.13f), 0.06f, glowMat, new Vector3(5f, -15f, -8f), false);
            Round(t, "FlameC", new Vector3(0.14f, 0.31f, 0.03f), new Vector3(0.12f, 0.2f, 0.11f), 0.05f, glowMat, new Vector3(-4f, 30f, 6f), false);
            var light = AddPointLight(t, "FireLight", new Vector3(0f, 0.55f, 0.32f), new Color(1f, 0.52f, 0.22f), 11f, 3.8f);
            light.enabled = true;
            var flick = light.gameObject.AddComponent<FireFlicker>(); flick.fireLight = light; flick.baseIntensity = 3.8f;
            // The smoke rises out of the firebox, past the mantel.
            var smoke = t.gameObject.AddComponent<SmokeEmitter>(); smoke.LocalOffset = new Vector3(0f, 1.45f, 0.03f); smoke.Size = 0.26f; smoke.Interval = 0.3f; smoke.Spread = 0.05f;
        }

        static void BuildPorchLantern(Transform t)
        {
            // All parts stay at or above the mount point (y = 0), so it hangs right on the wall bracket.
            Round(t, "Plate", new Vector3(0f, 0.2f, 0.02f), new Vector3(0.12f, 0.16f, 0.04f), 0.012f, AssetLibrary.MetalDark);
            Box(t, "Arm", new Vector3(0f, 0.33f, 0.11f), new Vector3(0.035f, 0.035f, 0.2f), AssetLibrary.MetalDark);
            Box(t, "Hook", new Vector3(0f, 0.285f, 0.2f), new Vector3(0.03f, 0.09f, 0.03f), AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "Top", new Vector3(0f, 0.245f, 0.2f), new Vector3(0.2f, 0.022f, 0.2f), AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "Bottom", new Vector3(0f, 0.02f, 0.2f), new Vector3(0.16f, 0.02f, 0.16f), AssetLibrary.MetalDark);
            Prim(t, PrimitiveType.Cylinder, "Glass", new Vector3(0f, 0.13f, 0.2f), new Vector3(0.15f, 0.09f, 0.15f), AssetLibrary.Glass, default, false);
            var core = Prim(t, PrimitiveType.Cylinder, "Core", new Vector3(0f, 0.13f, 0.2f), new Vector3(0.09f, 0.095f, 0.09f), AssetLibrary.LampOff, default, false, -1, false);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.78f;
                Box(t, "Cage", new Vector3(Mathf.Cos(a) * 0.078f, 0.13f, 0.2f + Mathf.Sin(a) * 0.078f), new Vector3(0.012f, 0.19f, 0.012f), AssetLibrary.MetalDark);
            }
            var light = AddPointLight(t, "PorchLight", new Vector3(0f, 0.12f, 0.34f), new Color(1f, 0.78f, 0.5f), 9f, 3.2f);
            AddGlow(core.GetComponent<Renderer>(), AssetLibrary.LampOn, AssetLibrary.LampOff, light);
        }

        static void BuildStringLights(Transform t)
        {
            // A sagging cable across the wall with 7 warm bulbs. Lowest bulb bottom stays at the mount point.
            const int bulbs = 7; const float halfW = 0.54f, zc = 0.07f;
            Material cable = AssetLibrary.BlackPlastic;
            for (int s = -1; s <= 1; s += 2)
                Box(t, "Anchor", new Vector3(s * halfW, 0.3f, 0.02f), new Vector3(0.05f, 0.08f, 0.04f), AssetLibrary.MetalDark);
            float CableY(float u) { float x = u * 2f - 1f; return 0.31f - 0.17f * (1f - x * x); }
            Vector3 prev = new Vector3(-halfW, CableY(0f), zc);
            int segs = 20;
            for (int i = 1; i <= segs; i++)
            {
                float u = i / (float)segs;
                Vector3 cur = new Vector3(Mathf.Lerp(-halfW, halfW, u), CableY(u), zc);
                Vector3 mid = (prev + cur) * 0.5f, d = cur - prev;
                var seg = Box(t, "Cable", new Vector3(mid.x, mid.y, zc), new Vector3(0.018f, 0.018f, 0.018f), cable, default, false, -1, false);
                seg.localRotation = Quaternion.LookRotation(d, Vector3.up);
                seg.localScale = new Vector3(0.016f, 0.016f, d.magnitude + 0.01f);
                prev = cur;
            }
            var light = AddPointLight(t, "StringLight", new Vector3(0f, 0.2f, 0.26f), new Color(1f, 0.8f, 0.52f), 8f, 2.8f);
            for (int i = 0; i < bulbs; i++)
            {
                float u = (i + 0.5f) / bulbs;
                float x = Mathf.Lerp(-halfW + 0.06f, halfW - 0.06f, u);
                float cy = CableY(u) - 0.07f;
                Box(t, "Socket", new Vector3(x, cy + 0.055f, zc), new Vector3(0.035f, 0.04f, 0.035f), AssetLibrary.MetalDark, default, false, -1, false);
                var bulb = Prim(t, PrimitiveType.Sphere, "Bulb", new Vector3(x, cy, zc), Vector3.one * 0.062f, AssetLibrary.LampOff, default, false, -1, false);
                AddGlow(bulb.GetComponent<Renderer>(), AssetLibrary.LampOn, AssetLibrary.LampOff, i == bulbs / 2 ? light : null);
            }
        }

        static void BuildWallCabinet(Transform t)
        {
            // Cream two-door wall cupboard, 0.70 wide, 0.30 deep, 0.50 high.
            Round(t, "Body", new Vector3(0, 0.25f, 0f), new Vector3(0.68f, 0.48f, 0.28f), 0.02f, AssetLibrary.InteriorWood);
            Round(t, "Top", new Vector3(0, 0.505f, 0.005f), new Vector3(0.72f, 0.035f, 0.31f), 0.012f, AssetLibrary.WoodTrim);
            Round(t, "Bottom", new Vector3(0, 0.012f, 0f), new Vector3(0.7f, 0.025f, 0.29f), 0.01f, AssetLibrary.WoodTrim);
            for (int s = -1; s <= 1; s += 2)
            {
                Round(t, "Door", new Vector3(s * 0.165f, 0.255f, 0.146f), new Vector3(0.325f, 0.43f, 0.024f), 0.012f, AssetLibrary.Cream);
                Box(t, "Handle", new Vector3(s * 0.035f, 0.25f, 0.164f), new Vector3(0.016f, 0.14f, 0.02f), AssetLibrary.Chrome);
            }
            Box(t, "HingeGap", new Vector3(0, 0.255f, 0.145f), new Vector3(0.006f, 0.44f, 0.015f), AssetLibrary.MetalDark);
            Box(t, "Led", new Vector3(0.29f, 0.51f, 0.15f), new Vector3(0.03f, 0.012f, 0.01f), AssetLibrary.AccentTeal, default, false, -1, false);
        }

        static void BuildWallShelf(Transform t)
        {
            // Timber shelf with two steel brackets and a few things standing on it.
            Round(t, "Board", new Vector3(0, 0.16f, 0f), new Vector3(0.84f, 0.035f, 0.23f), 0.012f, AssetLibrary.WoodFurniture);
            Box(t, "BackLip", new Vector3(0, 0.2f, -0.105f), new Vector3(0.84f, 0.045f, 0.02f), AssetLibrary.WoodTrim);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, "BracketPost", new Vector3(s * 0.33f, 0.09f, -0.085f), new Vector3(0.028f, 0.18f, 0.028f), AssetLibrary.MetalDark);
                Box(t, "BracketArm", new Vector3(s * 0.33f, 0.128f, -0.006f), new Vector3(0.028f, 0.028f, 0.19f), AssetLibrary.MetalDark);
            }
            // Books, a jar and a mug.
            float[] bh = { 0.2f, 0.17f, 0.19f };
            Material[] bc = { AssetLibrary.AccentTeal, AssetLibrary.AccentRed, AssetLibrary.FabricDark };
            for (int i = 0; i < 3; i++)
                Round(t, "Book", new Vector3(-0.26f + i * 0.045f, 0.178f + bh[i] * 0.5f, 0.0f), new Vector3(0.036f, bh[i], 0.15f), 0.008f, bc[i], new Vector3(0f, 0f, i == 1 ? -5f : 0f));
            Prim(t, PrimitiveType.Cylinder, "Jar", new Vector3(0.05f, 0.235f, 0f), new Vector3(0.09f, 0.06f, 0.09f), AssetLibrary.Cream);
            Prim(t, PrimitiveType.Cylinder, "JarLid", new Vector3(0.05f, 0.3f, 0f), new Vector3(0.085f, 0.012f, 0.085f), AssetLibrary.WoodTrim);
            Prim(t, PrimitiveType.Cylinder, "Mug", new Vector3(0.24f, 0.218f, 0.01f), new Vector3(0.082f, 0.042f, 0.082f), AssetLibrary.AccentRed);
            Box(t, "MugHandle", new Vector3(0.285f, 0.22f, 0.01f), new Vector3(0.022f, 0.05f, 0.018f), AssetLibrary.AccentRed);
        }

        static void BuildWallLight(Transform t)
        {
            // Slim light bar: aluminium housing with a glowing strip underneath, warm light, rocker switch.
            Round(t, "Housing", new Vector3(0, 0.055f, 0f), new Vector3(0.68f, 0.055f, 0.085f), 0.02f, AssetLibrary.MetalLight);
            Box(t, "EndL", new Vector3(-0.345f, 0.055f, 0f), new Vector3(0.02f, 0.06f, 0.09f), AssetLibrary.MetalDark);
            Box(t, "EndR", new Vector3(0.345f, 0.055f, 0f), new Vector3(0.02f, 0.06f, 0.09f), AssetLibrary.MetalDark);
            var strip = Box(t, "Strip", new Vector3(0, 0.022f, 0.012f), new Vector3(0.62f, 0.014f, 0.045f), AssetLibrary.LampOff, default, false, -1, false);
            Box(t, "Switch", new Vector3(0.29f, 0.055f, 0.045f), new Vector3(0.03f, 0.03f, 0.012f), AssetLibrary.AccentRed, default, false, -1, false);
            var light = AddPointLight(t, "WallLight", new Vector3(0f, -0.04f, 0.14f), new Color(1f, 0.82f, 0.6f), 6f, 2.4f);
            AddGlow(strip.GetComponent<Renderer>(), AssetLibrary.LampOn, AssetLibrary.LampOff, light);
        }

        static void BuildWallTv(Transform t)
        {
            // Thin flat-screen TV on a wall plate: black bezel, off screen that lights up, small status LED.
            Box(t, "WallPlate", new Vector3(0, 0.2f, -0.022f), new Vector3(0.3f, 0.3f, 0.022f), AssetLibrary.MetalDark);
            Round(t, "Bezel", new Vector3(0, 0.2f, 0.006f), new Vector3(0.64f, 0.37f, 0.042f), 0.014f, AssetLibrary.BlackPlastic);
            var screen = Box(t, "Screen", new Vector3(0, 0.2f, 0.03f), new Vector3(0.6f, 0.33f, 0.006f), AssetLibrary.ScreenOff, default, false, -1, false);
            Box(t, "Bar", new Vector3(0, 0.03f, 0.026f), new Vector3(0.46f, 0.022f, 0.02f), AssetLibrary.MetalDark);
            Box(t, "Led", new Vector3(0.27f, 0.03f, 0.028f), new Vector3(0.014f, 0.008f, 0.006f), AssetLibrary.RgbDim, default, false, -1, false);
            var light = AddPointLight(t, "TvLight", new Vector3(0f, 0.2f, 0.3f), new Color(0.4f, 0.66f, 1f), 3.6f, 0.9f);
            AddGlow(screen.GetComponent<Renderer>(), AssetLibrary.ScreenOn[1], AssetLibrary.ScreenOff, light);
        }

        static void BuildWallToolRack(Transform t)
        {
            // Wall board with pegs, a free Poly Haven wooden axe hanging on it and a canvas tool pouch.
            Round(t, "Board", new Vector3(0, 0.44f, -0.042f), new Vector3(0.68f, 0.15f, 0.034f), 0.012f, AssetLibrary.WoodFurniture);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.25f + i * 0.165f;
                Prim(t, PrimitiveType.Cylinder, "Peg", new Vector3(x, 0.55f, -0.01f), new Vector3(0.026f, 0.035f, 0.026f), AssetLibrary.Chrome, new Vector3(90f, 0, 0));
                Prim(t, PrimitiveType.Cylinder, "PegTip", new Vector3(x, 0.555f, 0.03f), new Vector3(0.036f, 0.012f, 0.036f), AssetLibrary.MetalDark, new Vector3(90f, 0, 0));
            }
            var axeHolder = new GameObject("AxeHolder"); axeHolder.transform.SetParent(t, false);
            axeHolder.transform.localPosition = new Vector3(-0.17f, 0.15f, 0.03f); axeHolder.transform.localRotation = Quaternion.Euler(0f, 0f, 9f);
            PH(axeHolder.transform, "wooden_axe", 0.4f);
            Round(t, "Strap", new Vector3(-0.17f, 0.545f, 0.015f), new Vector3(0.06f, 0.09f, 0.03f), 0.012f, AssetLibrary.Leather);
            Round(t, "Pouch", new Vector3(0.21f, 0.3f, 0.0f), new Vector3(0.2f, 0.24f, 0.085f), 0.03f, AssetLibrary.FabricLight);
            Round(t, "PouchFlap", new Vector3(0.21f, 0.395f, 0.01f), new Vector3(0.21f, 0.07f, 0.095f), 0.02f, AssetLibrary.Leather);
            Box(t, "PouchBuckle", new Vector3(0.21f, 0.37f, 0.06f), new Vector3(0.035f, 0.04f, 0.012f), AssetLibrary.MetalLight);
            Round(t, "Rag", new Vector3(-0.02f, 0.42f, 0.0f), new Vector3(0.12f, 0.3f, 0.05f), 0.025f, AssetLibrary.AccentRed, new Vector3(0, 0, 4f));
        }

        static void BuildWallCurtain(Transform t)
        {
            // Rod with end caps, rings and five fabric pleats in two colours, for a camper window.
            Prim(t, PrimitiveType.Cylinder, "Rod", new Vector3(0, 0.69f, -0.01f), new Vector3(0.024f, 0.46f, 0.024f), AssetLibrary.Chrome, new Vector3(0, 0, 90f));
            for (int s = -1; s <= 1; s += 2) Prim(t, PrimitiveType.Sphere, "RodEnd", new Vector3(s * 0.455f, 0.69f, -0.01f), Vector3.one * 0.05f, AssetLibrary.MetalDark);
            Box(t, "BracketL", new Vector3(-0.36f, 0.68f, -0.045f), new Vector3(0.03f, 0.05f, 0.06f), AssetLibrary.MetalDark);
            Box(t, "BracketR", new Vector3(0.36f, 0.68f, -0.045f), new Vector3(0.03f, 0.05f, 0.06f), AssetLibrary.MetalDark);
            for (int i = 0; i < 6; i++)
            {
                float x = -0.375f + i * 0.15f;
                Box(t, "Ring", new Vector3(x, 0.715f, -0.01f), new Vector3(0.022f, 0.03f, 0.022f), AssetLibrary.Chrome);
            }
            for (int i = 0; i < 5; i++)
            {
                float x = -0.3f + i * 0.15f;
                Round(t, "Pleat", new Vector3(x, 0.35f, 0.004f + (i % 2) * 0.02f), new Vector3(0.155f, 0.66f, 0.04f), 0.02f, i % 2 == 0 ? AssetLibrary.BedBlanket : AssetLibrary.FabricLight, new Vector3(0f, 0f, (i % 2 == 0 ? 2.5f : -2.5f)), false);
                Round(t, "Hem", new Vector3(x, 0.06f, 0.004f + (i % 2) * 0.02f), new Vector3(0.155f, 0.09f, 0.046f), 0.02f, AssetLibrary.AccentRed, new Vector3(0f, 0f, (i % 2 == 0 ? 2.5f : -2.5f)), false);
            }
            Round(t, "Header", new Vector3(0, 0.672f, 0.006f), new Vector3(0.78f, 0.05f, 0.036f), 0.015f, AssetLibrary.BedBlanket, default, false);
        }

        static void BuildWallHooks(Transform t)
        {
            // Rail with round pegs, a hanging jacket and a shoulder bag.
            Round(t, "Board", new Vector3(0, 0.44f, -0.052f), new Vector3(0.58f, 0.1f, 0.03f), 0.012f, AssetLibrary.WoodTrim);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.22f + i * 0.11f;
                Prim(t, PrimitiveType.Cylinder, "Peg", new Vector3(x, 0.43f, -0.02f), new Vector3(0.028f, 0.03f, 0.028f), AssetLibrary.Chrome, new Vector3(90f, 0, 0));
                Prim(t, PrimitiveType.Sphere, "PegKnob", new Vector3(x, 0.43f, 0.015f), Vector3.one * 0.042f, AssetLibrary.WoodDark);
            }
            // Jacket on the second peg from the left.
            Round(t, "Jacket", new Vector3(-0.12f, 0.24f, -0.005f), new Vector3(0.32f, 0.34f, 0.11f), 0.045f, AssetLibrary.FabricDark, new Vector3(0f, 0f, 1.5f));
            Round(t, "JacketYoke", new Vector3(-0.12f, 0.415f, 0.0f), new Vector3(0.26f, 0.07f, 0.115f), 0.03f, AssetLibrary.FabricDark);
            for (int s = -1; s <= 1; s += 2)
                Round(t, "Sleeve", new Vector3(-0.12f + s * 0.19f, 0.27f, -0.005f), new Vector3(0.085f, 0.3f, 0.095f), 0.035f, AssetLibrary.FabricDark, new Vector3(0f, 0f, s * -4f));
            Box(t, "Zip", new Vector3(-0.12f, 0.25f, 0.052f), new Vector3(0.012f, 0.3f, 0.008f), AssetLibrary.MetalDark);
            // Shoulder bag on the fourth peg.
            Box(t, "BagStrap", new Vector3(0.11f, 0.31f, 0.0f), new Vector3(0.018f, 0.28f, 0.02f), AssetLibrary.Leather);
            Round(t, "Bag", new Vector3(0.11f, 0.15f, 0.0f), new Vector3(0.2f, 0.18f, 0.09f), 0.03f, AssetLibrary.AccentTeal);
            Round(t, "BagFlap", new Vector3(0.11f, 0.2f, 0.02f), new Vector3(0.21f, 0.09f, 0.075f), 0.025f, AssetLibrary.Leather);
            Box(t, "BagClasp", new Vector3(0.11f, 0.18f, 0.06f), new Vector3(0.035f, 0.03f, 0.012f), AssetLibrary.MetalLight);
        }

        // -----------------------------------------------------------------------------------------
        // Wall styles: painted, plaster, log, brick, stone and wallpaper wall surfaces
        // -----------------------------------------------------------------------------------------
        static readonly Dictionary<string, Material> paintMats = new Dictionary<string, Material>();

        /// <summary>A flat painted material for wall styles and interior designs. One material per name.</summary>
        static Material Paint(string name, Color c, float smoothness = 0.2f)
        {
            if (paintMats.TryGetValue(name, out var m) && m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", c); m.SetColor("_Color", c);
            m.SetFloat("_Smoothness", smoothness); m.SetFloat("_Metallic", 0f); m.SetFloat("_ReceiveShadows", 1f);
            paintMats[name] = m;
            return m;
        }

        static void BuildStyledWall(Transform t, string style)
        {
            switch (style)
            {
                case "wall_plaster":
                    AddBoxCollider(t, new Vector3(0, 1.5f, 0), new Vector3(4f, 3f, 0.22f), Layers.Structure);
                    Box(t, "Plaster", new Vector3(0, 1.48f, 0), new Vector3(3.94f, 2.86f, 0.16f), Paint("PlasterCream", new Color(0.93f, 0.9f, 0.83f), 0.12f));
                    Box(t, "Baseboard", new Vector3(0, 0.09f, 0), new Vector3(4f, 0.18f, 0.22f), AssetLibrary.WoodTrim);
                    Box(t, "ChairRail", new Vector3(0, 1.02f, 0), new Vector3(3.94f, 0.05f, 0.2f), AssetLibrary.WoodTrim, default, false, -1, false);
                    Box(t, "PictureRail", new Vector3(0, 2.8f, 0), new Vector3(4f, 0.07f, 0.22f), AssetLibrary.WoodTrim);
                    for (int s = -1; s <= 1; s += 2) Box(t, "Post", new Vector3(s * 1.93f, 1.5f, 0), new Vector3(0.14f, 3f, 0.22f), AssetLibrary.WoodTrim);
                    break;
                case "wall_blue": BuildPaintedWall(t, Paint("PaintBlue", new Color(0.5f, 0.68f, 0.86f)), AssetLibrary.TrimWhite); break;
                case "wall_sage": BuildPaintedWall(t, Paint("PaintSage", new Color(0.62f, 0.76f, 0.6f)), AssetLibrary.Cream); break;
                case "wall_terracotta": BuildPaintedWall(t, Paint("PaintTerracotta", new Color(0.86f, 0.45f, 0.33f)), AssetLibrary.WoodDark); break;
                case "wall_log": BuildLogWall(t); break;
                case "wall_brick": BuildBrickWall(t); break;
                case "wall_stone": BuildStoneWall(t); break;
                default: BuildWallpaperWall(t); break;
            }
        }

        static void BuildPaintedWall(Transform t, Material paint, Material trim)
        {
            AddBoxCollider(t, new Vector3(0, 1.5f, 0), new Vector3(4f, 3f, 0.22f), Layers.Structure);
            Box(t, "Planks", new Vector3(0, 1.48f, 0), new Vector3(3.94f, 2.86f, 0.16f), paint);
            Box(t, "Base", new Vector3(0, 0.07f, 0), new Vector3(4f, 0.14f, 0.22f), trim);
            Box(t, "TopBeam", new Vector3(0, 2.93f, 0), new Vector3(4f, 0.14f, 0.22f), trim);
            float[] railY = { 0.62f, 1.3f, 1.98f, 2.6f };
            for (int s = -1; s <= 1; s += 2)
            {
                for (int r = 0; r < railY.Length; r++)
                    Box(t, "Batten", new Vector3(0, railY[r], s * 0.085f), new Vector3(3.84f, 0.035f, 0.025f), trim, default, false, -1, false);
                Box(t, "Post", new Vector3(s * 1.93f, 1.5f, 0), new Vector3(0.14f, 3f, 0.24f), trim);
            }
        }

        static void BuildLogWall(Transform t)
        {
            AddBoxCollider(t, new Vector3(0, 1.5f, 0), new Vector3(4f, 3f, 0.32f), Layers.Structure);
            Material[] logMats = { Paint("LogA", new Color(0.68f, 0.49f, 0.31f), 0.16f), Paint("LogB", new Color(0.58f, 0.4f, 0.24f), 0.16f), AssetLibrary.Bark };
            Material chink = Paint("Chinking", new Color(0.86f, 0.83f, 0.74f), 0.1f);
            const int rows = 10; float step = 2.88f / rows;
            for (int r = 0; r < rows; r++)
            {
                float y = 0.14f + step * (r + 0.5f);
                float len = r % 2 == 0 ? 4.0f : 3.9f;
                Prim(t, PrimitiveType.Cylinder, "Log", new Vector3(r % 2 == 0 ? 0f : 0.04f, y, 0f), new Vector3(0.26f, len * 0.5f, 0.26f), logMats[r % 3], new Vector3(0f, 0f, 90f));
                if (r < rows - 1) Box(t, "Chink", new Vector3(0f, y + step * 0.5f, 0f), new Vector3(3.88f, 0.06f, 0.13f), chink, default, false, -1, false);
            }
            Box(t, "Base", new Vector3(0, 0.07f, 0), new Vector3(4f, 0.14f, 0.34f), AssetLibrary.WoodDark);
            Box(t, "TopBeam", new Vector3(0, 2.93f, 0), new Vector3(4f, 0.14f, 0.34f), AssetLibrary.WoodDark);
            for (int s = -1; s <= 1; s += 2) Box(t, "Post", new Vector3(s * 1.93f, 1.5f, 0), new Vector3(0.15f, 3f, 0.36f), AssetLibrary.WoodDark);
        }

        static void BuildBrickWall(Transform t)
        {
            AddBoxCollider(t, new Vector3(0, 1.5f, 0), new Vector3(4f, 3f, 0.24f), Layers.Structure);
            Material mortar = Paint("Mortar", new Color(0.78f, 0.75f, 0.69f), 0.08f);
            Material[] bricks = { Paint("BrickA", new Color(0.76f, 0.36f, 0.25f), 0.12f), Paint("BrickB", new Color(0.64f, 0.29f, 0.2f), 0.12f), Paint("BrickC", new Color(0.86f, 0.47f, 0.31f), 0.12f) };
            Box(t, "Mortar", new Vector3(0, 1.48f, 0), new Vector3(3.96f, 2.76f, 0.12f), mortar);
            const int rows = 9; float rowH = 2.78f / rows, bw = 0.5f;
            for (int r = 0; r < rows; r++)
            {
                float y = 0.12f + rowH * (r + 0.5f);
                float off = r % 2 == 0 ? 0f : bw * 0.5f;
                for (int b = 0; b < 9; b++)
                {
                    float x0 = Mathf.Max(-2f + b * bw - off + 0.025f, -1.97f), x1 = Mathf.Min(-2f + (b + 1) * bw - off - 0.025f, 1.97f);
                    if (x1 - x0 < 0.1f) continue;
                    Box(t, "Brick", new Vector3((x0 + x1) * 0.5f, y, 0f), new Vector3(x1 - x0, rowH - 0.055f, 0.19f), bricks[(r * 3 + b) % 3], default, false, -1, false);
                }
            }
            Box(t, "Base", new Vector3(0, 0.06f, 0), new Vector3(4f, 0.12f, 0.26f), AssetLibrary.WoodDark);
            Box(t, "TopBeam", new Vector3(0, 2.94f, 0), new Vector3(4f, 0.12f, 0.26f), AssetLibrary.WoodDark);
            for (int s = -1; s <= 1; s += 2) Box(t, "Post", new Vector3(s * 1.94f, 1.5f, 0), new Vector3(0.12f, 3f, 0.28f), AssetLibrary.WoodDark);
        }

        static void BuildStoneWall(Transform t)
        {
            AddBoxCollider(t, new Vector3(0, 1.5f, 0), new Vector3(4f, 3f, 0.3f), Layers.Structure);
            Material core = Paint("StoneMortar", new Color(0.2f, 0.19f, 0.18f), 0.08f);
            Material[] stones = { Paint("StoneA", new Color(0.7f, 0.68f, 0.65f), 0.14f), Paint("StoneB", new Color(0.6f, 0.58f, 0.55f), 0.14f), Paint("StoneC", new Color(0.78f, 0.76f, 0.71f), 0.14f), Paint("StoneD", new Color(0.64f, 0.6f, 0.54f), 0.14f) };
            Box(t, "MortarCore", new Vector3(0, 1.48f, 0f), new Vector3(3.96f, 2.82f, 0.16f), core);
            const int rows = 9; float rowH = 2.8f / rows;
            float[] widths = { 0.62f, 0.5f, 0.72f, 0.58f, 0.66f, 0.54f };
            for (int r = 0; r < rows; r++)
            {
                float y = 0.1f + rowH * (r + 0.5f);
                float x = -2f; int k = r;
                while (x < 2f - 0.05f)
                {
                    float w = widths[(k + r * 2) % widths.Length];
                    float x0 = Mathf.Max(x + 0.025f, -1.96f), x1 = Mathf.Min(x + w - 0.025f, 1.96f);
                    if (x1 - x0 > 0.1f)
                        Box(t, "Stone", new Vector3((x0 + x1) * 0.5f, y + (k % 2 == 0 ? 0f : 0.012f), (k + r) % 2 == 0 ? 0.012f : -0.012f), new Vector3(x1 - x0, rowH - 0.055f - (k % 3) * 0.012f, 0.26f), stones[(k + r * 3) % stones.Length], new Vector3(0f, 0f, ((k % 3) - 1) * 1.6f), false, -1, false);
                    x += w; k++;
                }
            }
            Box(t, "Base", new Vector3(0, 0.06f, 0), new Vector3(4f, 0.12f, 0.32f), AssetLibrary.WoodDark);
            Box(t, "CrossBeam", new Vector3(0, 1.5f, 0), new Vector3(4f, 0.11f, 0.33f), AssetLibrary.WoodDark);
            Box(t, "TopBeam", new Vector3(0, 2.94f, 0), new Vector3(4f, 0.12f, 0.32f), AssetLibrary.WoodDark);
            for (int s = -1; s <= 1; s += 2) Box(t, "Post", new Vector3(s * 1.94f, 1.5f, 0), new Vector3(0.13f, 3f, 0.34f), AssetLibrary.WoodDark);
        }

        static void BuildWallpaperWall(Transform t)
        {
            AddBoxCollider(t, new Vector3(0, 1.5f, 0), new Vector3(4f, 3f, 0.22f), Layers.Structure);
            Material paper = Paint("PaperCream", new Color(0.94f, 0.9f, 0.8f), 0.1f);
            Material rose = Paint("PaperRose", new Color(0.82f, 0.48f, 0.5f), 0.1f);
            Material gold = Paint("PaperGold", new Color(0.85f, 0.68f, 0.32f), 0.2f);
            Material leaf = Paint("PaperLeaf", new Color(0.52f, 0.62f, 0.46f), 0.1f);
            Box(t, "Paper", new Vector3(0, 1.48f, 0), new Vector3(3.94f, 2.84f, 0.16f), paper);
            for (int s = -4; s <= 4; s++)
            {
                float x = s * 0.44f;
                Box(t, "Stripe", new Vector3(x, 1.48f, 0f), new Vector3(0.085f, 2.84f, 0.168f), rose, default, false, -1, false);
                Box(t, "StripeEdge", new Vector3(x + 0.07f, 1.48f, 0f), new Vector3(0.016f, 2.84f, 0.166f), gold, default, false, -1, false);
            }
            for (int row = 0; row < 4; row++)
                for (int c = 0; c < 4; c++)
                {
                    float x = -0.66f + c * 0.44f, y = 0.56f + row * 0.62f + (c % 2) * 0.28f;
                    if (y > 2.72f) continue;
                    Box(t, "Diamond", new Vector3(x, y, 0f), new Vector3(0.085f, 0.085f, 0.169f), c % 2 == 0 ? gold : leaf, new Vector3(0f, 0f, 45f), false, -1, false);
                }
            Box(t, "Baseboard", new Vector3(0, 0.09f, 0), new Vector3(4f, 0.18f, 0.22f), AssetLibrary.WoodTrim);
            Box(t, "Crown", new Vector3(0, 2.88f, 0), new Vector3(4f, 0.1f, 0.24f), AssetLibrary.WoodTrim);
            for (int s = -1; s <= 1; s += 2) Box(t, "Post", new Vector3(s * 1.93f, 1.5f, 0), new Vector3(0.14f, 3f, 0.22f), AssetLibrary.WoodTrim);
        }

        // -----------------------------------------------------------------------------------------
        // Interior designs: rugs, palm, vase, firewood, folding screen, mirrors and wall art
        // -----------------------------------------------------------------------------------------
        static void BuildRug(Transform t, bool runner)
        {
            // Woven rug lying flat; runner = long narrow runner rug with a diamond pattern.
            Material baseMat = Paint("RugBase", new Color(0.2f, 0.32f, 0.36f), 0.08f);
            Material cream = Paint("RugCream", new Color(0.88f, 0.82f, 0.7f), 0.08f);
            Material rose = Paint("RugRose", new Color(0.72f, 0.32f, 0.28f), 0.08f);
            Material gold = Paint("RugGold", new Color(0.82f, 0.63f, 0.3f), 0.1f);
            float L = runner ? 1.82f : 1.2f, Wd = runner ? 0.72f : 1.84f;   // L along Z, Wd along X
            Box(t, "Weave", new Vector3(0f, 0.014f, 0f), new Vector3(Wd, 0.022f, L), baseMat, default, false, -1, false);
            if (!runner)
            {
                for (int i = 0; i < 7; i++)
                    Box(t, "Stripe", new Vector3(-0.69f + i * 0.23f, 0.03f, 0f), new Vector3(0.1f, 0.008f, L - 0.08f), i % 2 == 0 ? cream : rose, default, false, -1, false);
                for (int e = -1; e <= 1; e += 2)
                    Box(t, "Band", new Vector3(e * 0.8f, 0.03f, 0f), new Vector3(0.1f, 0.008f, L - 0.06f), gold, default, false, -1, false);
            }
            else
            {
                for (int i = 0; i < 5; i++)
                    for (int k = 0; k < 7; k++)
                        Box(t, "Diamond", new Vector3(-0.24f + i * 0.12f, 0.03f, -0.66f + k * 0.22f + (i % 2) * 0.11f), new Vector3(0.085f, 0.008f, 0.085f), (i + k) % 2 == 0 ? cream : rose, new Vector3(0f, 45f, 0f), false, -1, false);
                for (int e = -1; e <= 1; e += 2)
                    Box(t, "Band", new Vector3(e * 0.295f, 0.03f, 0f), new Vector3(0.07f, 0.008f, L - 0.08f), gold, default, false, -1, false);
            }
            // Fringe along the two short ends.
            for (int e = -1; e <= 1; e += 2)
                for (int f = 0; f < 12; f++)
                    Box(t, "Fringe", new Vector3(-Wd * 0.44f + f * (Wd * 0.88f / 11f), 0.012f, e * (L * 0.5f + 0.05f)), new Vector3(0.022f, 0.012f, 0.1f), cream, default, false, -1, false);
        }

        static void BuildPottedPalm(Transform t)
        {
            Material basket = Paint("BasketWeave", new Color(0.62f, 0.47f, 0.3f), 0.12f);
            Material basketDark = Paint("BasketWeaveDark", new Color(0.46f, 0.34f, 0.21f), 0.12f);
            Material frond = Paint("PalmGreen", new Color(0.24f, 0.46f, 0.22f), 0.2f);
            Material frondDark = Paint("PalmGreenDark", new Color(0.17f, 0.35f, 0.17f), 0.2f);
            Prim(t, PrimitiveType.Cylinder, "Basket", new Vector3(0f, 0.24f, 0f), new Vector3(0.56f, 0.24f, 0.56f), basket);
            Prim(t, PrimitiveType.Cylinder, "BasketRim", new Vector3(0f, 0.475f, 0f), new Vector3(0.6f, 0.03f, 0.6f), basketDark);
            for (int b = 0; b < 3; b++)
                Prim(t, PrimitiveType.Cylinder, "BasketBand", new Vector3(0f, 0.1f + b * 0.13f, 0f), new Vector3(0.58f, 0.018f, 0.58f), basketDark, default, false, -1, false);
            Prim(t, PrimitiveType.Cylinder, "Soil", new Vector3(0f, 0.485f, 0f), new Vector3(0.5f, 0.012f, 0.5f), AssetLibrary.Soil, default, false, -1, false);
            MeshObject(t, "Trunk", MeshFactory.TaperedCylinder(0.055f, 0.04f, 0.95f, 8), new Vector3(0f, 0.98f, 0f), Vector3.one, basketDark);
            for (int k = 0; k < 11; k++)
            {
                float ang = k * 32.7f + (k % 3) * 11f;
                float tilt = 16f + (k % 4) * 13f;     // how far the frond arcs down
                float reach = 0.42f + (k % 3) * 0.1f;
                float stemH = 1.4f + (k % 3) * 0.1f;
                Vector3 dir = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f, Mathf.Sin(ang * Mathf.Deg2Rad));
                MeshObject(t, "Frond", MeshFactory.NoisySphere(70 + k, 0.32f, 9, 5), new Vector3(dir.x * reach, stemH + 0.12f - (k % 4) * 0.04f, dir.z * reach), new Vector3(0.2f, 0.025f, 0.92f), k % 2 == 0 ? frond : frondDark, new Vector3(tilt, ang, 0f));
            }
            for (int k = 0; k < 3; k++)
                MeshObject(t, "FrondTop", MeshFactory.NoisySphere(90 + k, 0.32f, 9, 5), new Vector3(Mathf.Cos(k * 2.1f) * 0.12f, 1.74f + k * 0.015f, Mathf.Sin(k * 2.1f) * 0.12f), new Vector3(0.18f, 0.025f, 0.8f), frond, new Vector3(58f + k * 6f, k * 120f, 0f));
        }

        static void BuildVase(Transform t)
        {
            Material ceramic = Paint("VaseCeramic", new Color(0.47f, 0.62f, 0.66f), 0.55f);
            Material ceramicDark = Paint("VaseCeramicDark", new Color(0.34f, 0.48f, 0.52f), 0.55f);
            Prim(t, PrimitiveType.Sphere, "Body", new Vector3(0f, 0.2f, 0f), new Vector3(0.32f, 0.4f, 0.32f), ceramic);
            Round(t, "Waist", new Vector3(0f, 0.11f, 0f), new Vector3(0.22f, 0.06f, 0.22f), 0.03f, ceramicDark);
            Prim(t, PrimitiveType.Cylinder, "Neck", new Vector3(0f, 0.42f, 0f), new Vector3(0.14f, 0.07f, 0.14f), ceramicDark);
            Prim(t, PrimitiveType.Cylinder, "Lip", new Vector3(0f, 0.49f, 0f), new Vector3(0.19f, 0.018f, 0.19f), ceramic);
            // Dried wildflowers and grasses.
            Material[] stemCols = { AssetLibrary.Foliage[3], AssetLibrary.GrassBladeB };
            Material[] bloomCols = { AssetLibrary.YellowFlower, AssetLibrary.WhiteFlower, AssetLibrary.Flower };
            for (int k = 0; k < 7; k++)
            {
                float ang = k * 51.4f, lean = 8f + (k % 3) * 9f;
                float len = 0.14f + (k % 3) * 0.025f;
                Vector3 dir = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f, Mathf.Sin(ang * Mathf.Deg2Rad));
                var stem = Prim(t, PrimitiveType.Cylinder, "Stem", new Vector3(dir.x * 0.05f, 0.6f, dir.z * 0.05f), new Vector3(0.012f, len, 0.012f), stemCols[k % 2], new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * lean, 0f, -Mathf.Cos(ang * Mathf.Deg2Rad) * lean), false, -1, false);
                Vector3 tipWorld = stem.TransformPoint(new Vector3(0f, len, 0f));
                Prim(t, PrimitiveType.Sphere, "Bloom", t.InverseTransformPoint(tipWorld), Vector3.one * (0.06f + (k % 2) * 0.02f), bloomCols[k % bloomCols.Length], default, false, -1, false);
            }
        }

        static void BuildFirewoodRack(Transform t)
        {
            Material log = Paint("SplitWood", new Color(0.62f, 0.45f, 0.27f), 0.14f);
            Material logDark = Paint("SplitWoodDark", new Color(0.5f, 0.35f, 0.2f), 0.14f);
            Material cut = Paint("CutEnd", new Color(0.85f, 0.74f, 0.52f), 0.1f);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, "RackPost", new Vector3(s * 0.42f, 0.27f, 0f), new Vector3(0.07f, 0.54f, 0.4f), AssetLibrary.WoodDark);
                Box(t, "RackFoot", new Vector3(s * 0.42f, 0.03f, 0f), new Vector3(0.1f, 0.06f, 0.42f), AssetLibrary.WoodDark);
            }
            Box(t, "RackRail", new Vector3(0f, 0.06f, 0f), new Vector3(0.9f, 0.06f, 0.36f), AssetLibrary.WoodDark);
            int idx = 0;
            for (int row = 0; row < 4; row++)
            {
                int count = 6 - row;     // stacked in a pyramid
                float y = 0.14f + row * 0.125f;
                for (int k = 0; k < count; k++)
                {
                    float x = (k - (count - 1) * 0.5f) * 0.125f;
                    Prim(t, PrimitiveType.Cylinder, "SplitLog", new Vector3(x, y, 0f), new Vector3(0.12f, 0.19f, 0.12f), (idx + row) % 2 == 0 ? log : logDark, new Vector3(90f, 0f, idx % 3 == 0 ? 20f : 0f), false, -1, false);
                    Round(t, "CutFace", new Vector3(x, y, 0.191f), new Vector3(0.108f, 0.108f, 0.015f), 0.045f, cut, default, false);
                    idx++;
                }
            }
        }

        static void BuildScreenDivider(Transform t)
        {
            Material frame = AssetLibrary.WoodTrim;
            Material fabricA = Paint("DividerFabricA", new Color(0.82f, 0.76f, 0.62f), 0.08f);
            Material fabricB = Paint("DividerFabricB", new Color(0.3f, 0.45f, 0.5f), 0.08f);
            for (int p = -1; p <= 1; p++)
            {
                var panel = new GameObject("Panel" + (p + 1)).transform; panel.SetParent(t, false);
                panel.localPosition = new Vector3(p * 0.56f, 0f, p == 0 ? 0.07f : -0.07f);
                panel.localRotation = Quaternion.Euler(0f, p * 22f, 0f);
                const float h = 1.7f;
                Box(panel, "FrameL", new Vector3(-0.25f, h * 0.5f + 0.04f, 0f), new Vector3(0.05f, h, 0.045f), frame);
                Box(panel, "FrameR", new Vector3(0.25f, h * 0.5f + 0.04f, 0f), new Vector3(0.05f, h, 0.045f), frame);
                Box(panel, "FrameTop", new Vector3(0f, h + 0.02f, 0f), new Vector3(0.54f, 0.055f, 0.05f), frame);
                Box(panel, "FrameBottom", new Vector3(0f, 0.06f, 0f), new Vector3(0.54f, 0.055f, 0.05f), frame);
                Box(panel, "Infill", new Vector3(0f, h * 0.5f + 0.04f, 0f), new Vector3(0.46f, h - 0.12f, 0.022f), (p + 1) % 2 == 0 ? fabricA : fabricB, default, false, -1, false);
                for (int k = 0; k < 4; k++)
                    Box(panel, "WeaveBand", new Vector3(0f, 0.4f + k * 0.36f, 0f), new Vector3(0.46f, 0.05f, 0.026f), (p + 1) % 2 == 0 ? fabricB : fabricA, default, false, -1, false);
                Box(panel, "Foot", new Vector3(0f, 0.025f, 0.04f), new Vector3(0.56f, 0.05f, 0.22f), frame);
            }
        }

        static void BuildStandingMirror(Transform t)
        {
            var lean = new GameObject("Lean").transform; lean.SetParent(t, false);
            lean.localPosition = Vector3.zero; lean.localRotation = Quaternion.Euler(-6f, 0f, 0f);
            Round(lean, "Frame", new Vector3(0f, 0.87f, 0f), new Vector3(0.7f, 1.66f, 0.055f), 0.03f, AssetLibrary.WoodTrim);
            Round(lean, "FrameInset", new Vector3(0f, 0.87f, 0.022f), new Vector3(0.6f, 1.56f, 0.02f), 0.02f, AssetLibrary.WoodDark, default, false);
            Round(lean, "Glass", new Vector3(0f, 0.87f, 0.036f), new Vector3(0.52f, 1.48f, 0.012f), 0.02f, AssetLibrary.Glass, default, false);
            Box(lean, "Glint", new Vector3(-0.1f, 1.25f, 0.044f), new Vector3(0.035f, 0.55f, 0.006f), AssetLibrary.Chrome, new Vector3(0f, 0f, 22f), false, -1, false);
            Box(lean, "GlintB", new Vector3(0.12f, 0.85f, 0.044f), new Vector3(0.025f, 0.35f, 0.006f), AssetLibrary.Chrome, new Vector3(0f, 0f, 22f), false, -1, false);
            Box(t, "FootL", new Vector3(-0.34f, 0.03f, 0.04f), new Vector3(0.09f, 0.06f, 0.4f), AssetLibrary.WoodTrim);
            Box(t, "FootR", new Vector3(0.34f, 0.03f, 0.04f), new Vector3(0.09f, 0.06f, 0.4f), AssetLibrary.WoodTrim);
            Box(t, "BackBrace", new Vector3(0f, 0.5f, -0.16f), new Vector3(0.07f, 1.0f, 0.05f), AssetLibrary.WoodTrim, new Vector3(-22f, 0f, 0f));
        }

        static void BuildWallPainting(Transform t)
        {
            // Wall art: golden frame with a simple landscape (sky, sun, hills, lake, meadow). Front faces local +Z.
            Material g = Paint("PaintingGold", new Color(0.72f, 0.55f, 0.24f), 0.5f);
            Round(t, "Frame", new Vector3(0f, 0.34f, 0.025f), new Vector3(0.9f, 0.68f, 0.045f), 0.02f, g);
            Round(t, "FrameInner", new Vector3(0f, 0.34f, 0.045f), new Vector3(0.8f, 0.58f, 0.02f), 0.012f, AssetLibrary.WoodDark, default, false);
            Box(t, "SkyHigh", new Vector3(0f, 0.54f, 0.0565f), new Vector3(0.74f, 0.1f, 0.006f), Paint("PaintSkyHigh", new Color(0.62f, 0.72f, 0.82f), 0.15f), default, false, -1, false);
            Box(t, "Sky", new Vector3(0f, 0.43f, 0.057f), new Vector3(0.74f, 0.16f, 0.006f), Paint("PaintSky", new Color(0.95f, 0.76f, 0.52f), 0.15f), default, false, -1, false);
            Prim(t, PrimitiveType.Sphere, "Sun", new Vector3(0.2f, 0.47f, 0.06f), new Vector3(0.09f, 0.09f, 0.012f), Paint("PaintSun", new Color(0.98f, 0.9f, 0.6f), 0.2f), default, false, -1, false);
            Box(t, "HillBack", new Vector3(-0.1f, 0.36f, 0.06f), new Vector3(0.62f, 0.14f, 0.006f), Paint("PaintHillBack", new Color(0.36f, 0.48f, 0.36f), 0.1f), new Vector3(0f, 0f, 6f), false, -1, false);
            Box(t, "HillFront", new Vector3(0.12f, 0.32f, 0.062f), new Vector3(0.56f, 0.12f, 0.006f), Paint("PaintHillFront", new Color(0.25f, 0.39f, 0.27f), 0.1f), new Vector3(0f, 0f, -5f), false, -1, false);
            Box(t, "Lake", new Vector3(0f, 0.22f, 0.062f), new Vector3(0.6f, 0.09f, 0.006f), Paint("PaintLake", new Color(0.3f, 0.5f, 0.6f), 0.45f), default, false, -1, false);
            Box(t, "LakeGlint", new Vector3(-0.06f, 0.225f, 0.066f), new Vector3(0.3f, 0.012f, 0.004f), Paint("PaintLakeGlint", new Color(0.8f, 0.88f, 0.9f), 0.3f), default, false, -1, false);
            Box(t, "Meadow", new Vector3(0f, 0.11f, 0.06f), new Vector3(0.74f, 0.1f, 0.006f), Paint("PaintMeadow", new Color(0.33f, 0.44f, 0.25f), 0.1f), default, false, -1, false);
            Box(t, "Nail", new Vector3(0f, 0.66f, -0.005f), new Vector3(0.015f, 0.03f, 0.02f), AssetLibrary.MetalDark);
        }

        static void BuildWallMirror(Transform t)
        {
            // Round mirror in a timber frame with a small hanging plate. Front faces local +Z.
            Prim(t, PrimitiveType.Cylinder, "Frame", new Vector3(0f, 0.31f, 0.02f), new Vector3(0.6f, 0.02f, 0.6f), AssetLibrary.WoodTrim, new Vector3(90f, 0f, 0f));
            Prim(t, PrimitiveType.Cylinder, "Rim", new Vector3(0f, 0.31f, 0.035f), new Vector3(0.54f, 0.012f, 0.54f), AssetLibrary.WoodDark, new Vector3(90f, 0f, 0f), false);
            Prim(t, PrimitiveType.Cylinder, "Glass", new Vector3(0f, 0.31f, 0.047f), new Vector3(0.47f, 0.008f, 0.47f), AssetLibrary.Glass, new Vector3(90f, 0f, 0f), false);
            Box(t, "Glint", new Vector3(-0.08f, 0.36f, 0.054f), new Vector3(0.04f, 0.28f, 0.004f), AssetLibrary.Chrome, new Vector3(0f, 0f, 28f), false, -1, false);
            Box(t, "Hanger", new Vector3(0f, 0.585f, 0.01f), new Vector3(0.02f, 0.09f, 0.02f), AssetLibrary.MetalDark);
        }

        // -----------------------------------------------------------------------------------------
        // Animals: jointed, fur-coated bodies with a neck/head, ears, jaw and tail that move
        // -----------------------------------------------------------------------------------------
        public static GameObject CreateAnimalVisual(string species, Transform parent)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("Visual_" + species);
            root.transform.SetParent(parent, false);
            var rig = root.AddComponent<AnimalRig>();
            rig.Species = species; rig.Seed = Random.value * 12f;

            // Realistic proportions. Origin is on the ground under the body; local +Z is forward.
            // bodyY = centre height of the torso, hipY = hip joint height, upper/lower = leg segment lengths.
            float bodyY, bodyW, bodyH, hipY, upper, lower, legR, legX, frontZ, rearZ, neckLen, neckTilt, neckR, hr, muzzleLen, muzzleDroop, tailLen;
            Vector4[] rings;         // torso rings: (z, halfWidth, halfHeight, yCentre relative to bodyY)
            Color backCol, baseCol, lightCol;
            switch (species)
            {
                case "Rabbit":
                    bodyY = 0.2f; bodyW = 0.24f; bodyH = 0.25f; hipY = 0.2f; upper = 0.11f; lower = 0.09f; legR = 0.042f; legX = 0.085f;
                    frontZ = 0.13f; rearZ = -0.14f; neckLen = 0.07f; neckTilt = 20f; neckR = 0.07f; hr = 0.098f; muzzleLen = 0.07f; muzzleDroop = -0.1f; tailLen = 0.08f;
                    rings = new[] { new Vector4(0.21f, 0.045f, 0.05f, 0.05f), new Vector4(0.15f, 0.08f, 0.09f, 0.03f), new Vector4(0.03f, 0.105f, 0.12f, 0.01f), new Vector4(-0.12f, 0.115f, 0.13f, 0f), new Vector4(-0.22f, 0.1f, 0.115f, 0.015f), new Vector4(-0.29f, 0.05f, 0.06f, 0.03f) };
                    backCol = new Color(0.4f, 0.33f, 0.25f); baseCol = new Color(0.5f, 0.43f, 0.34f); lightCol = new Color(0.86f, 0.82f, 0.74f); break;
                case "Wolf":
                    bodyY = 0.6f; bodyW = 0.34f; bodyH = 0.42f; hipY = 0.42f; upper = 0.2f; lower = 0.22f; legR = 0.05f; legX = 0.12f;
                    frontZ = 0.36f; rearZ = -0.4f; neckLen = 0.26f; neckTilt = 40f; neckR = 0.115f; hr = 0.155f; muzzleLen = 0.2f; muzzleDroop = -0.14f; tailLen = 0.46f;
                    rings = new[] { new Vector4(0.55f, 0.06f, 0.07f, 0.06f), new Vector4(0.42f, 0.12f, 0.17f, 0.02f), new Vector4(0.2f, 0.135f, 0.2f, -0.01f), new Vector4(-0.04f, 0.105f, 0.145f, 0.01f), new Vector4(-0.28f, 0.125f, 0.17f, 0.01f), new Vector4(-0.5f, 0.095f, 0.125f, 0.035f) };
                    backCol = new Color(0.3f, 0.28f, 0.26f); baseCol = new Color(0.46f, 0.44f, 0.4f); lightCol = new Color(0.78f, 0.74f, 0.66f); break;
                case "Bear":
                    bodyY = 0.9f; bodyW = 0.66f; bodyH = 0.72f; hipY = 0.56f; upper = 0.28f; lower = 0.28f; legR = 0.098f; legX = 0.24f;
                    frontZ = 0.48f; rearZ = -0.5f; neckLen = 0.14f; neckTilt = 24f; neckR = 0.2f; hr = 0.21f; muzzleLen = 0.22f; muzzleDroop = -0.05f; tailLen = 0.08f;
                    rings = new[] { new Vector4(0.72f, 0.14f, 0.17f, 0.08f), new Vector4(0.52f, 0.3f, 0.35f, 0.07f), new Vector4(0.24f, 0.34f, 0.38f, 0.02f), new Vector4(-0.1f, 0.31f, 0.34f, -0.03f), new Vector4(-0.4f, 0.32f, 0.35f, 0f), new Vector4(-0.68f, 0.22f, 0.24f, 0.03f) };
                    backCol = new Color(0.15f, 0.1f, 0.06f); baseCol = new Color(0.25f, 0.17f, 0.11f); lightCol = new Color(0.42f, 0.3f, 0.19f); break;
                case "Fox":
                    bodyY = 0.34f; bodyW = 0.19f; bodyH = 0.22f; hipY = 0.25f; upper = 0.115f; lower = 0.135f; legR = 0.03f; legX = 0.07f;
                    frontZ = 0.24f; rearZ = -0.26f; neckLen = 0.14f; neckTilt = 38f; neckR = 0.06f; hr = 0.088f; muzzleLen = 0.12f; muzzleDroop = -0.14f; tailLen = 0.62f;
                    rings = new[] { new Vector4(0.36f, 0.035f, 0.04f, 0.035f), new Vector4(0.28f, 0.07f, 0.09f, 0.01f), new Vector4(0.12f, 0.075f, 0.1f, 0f), new Vector4(-0.03f, 0.06f, 0.08f, 0f), new Vector4(-0.18f, 0.068f, 0.088f, 0.01f), new Vector4(-0.33f, 0.05f, 0.065f, 0.025f) };
                    backCol = new Color(0.6f, 0.25f, 0.08f); baseCol = new Color(0.74f, 0.36f, 0.13f); lightCol = new Color(0.94f, 0.9f, 0.82f); break;
                case "Boar":
                    bodyY = 0.62f; bodyW = 0.44f; bodyH = 0.5f; hipY = 0.4f; upper = 0.17f; lower = 0.23f; legR = 0.058f; legX = 0.17f;
                    frontZ = 0.4f; rearZ = -0.42f; neckLen = 0.12f; neckTilt = 30f; neckR = 0.17f; hr = 0.16f; muzzleLen = 0.2f; muzzleDroop = -0.16f; tailLen = 0.2f;
                    rings = new[] { new Vector4(0.58f, 0.08f, 0.1f, 0.06f), new Vector4(0.42f, 0.19f, 0.24f, 0.04f), new Vector4(0.16f, 0.205f, 0.25f, 0.01f), new Vector4(-0.1f, 0.19f, 0.23f, 0f), new Vector4(-0.36f, 0.18f, 0.21f, -0.02f), new Vector4(-0.56f, 0.1f, 0.12f, 0f) };
                    backCol = new Color(0.13f, 0.1f, 0.07f); baseCol = new Color(0.27f, 0.2f, 0.15f); lightCol = new Color(0.4f, 0.32f, 0.24f); break;
                default: // Deer
                    bodyY = 0.8f; bodyW = 0.3f; bodyH = 0.42f; hipY = 0.66f; upper = 0.32f; lower = 0.34f; legR = 0.042f; legX = 0.115f;
                    frontZ = 0.46f; rearZ = -0.46f; neckLen = 0.42f; neckTilt = 52f; neckR = 0.088f; hr = 0.125f; muzzleLen = 0.17f; muzzleDroop = -0.12f; tailLen = 0.14f;
                    rings = new[] { new Vector4(0.66f, 0.075f, 0.09f, 0.05f), new Vector4(0.52f, 0.14f, 0.19f, 0.02f), new Vector4(0.3f, 0.15f, 0.215f, 0f), new Vector4(0.05f, 0.14f, 0.2f, -0.01f), new Vector4(-0.22f, 0.15f, 0.205f, 0f), new Vector4(-0.45f, 0.16f, 0.215f, 0.015f), new Vector4(-0.63f, 0.09f, 0.12f, 0.03f) };
                    backCol = new Color(0.42f, 0.28f, 0.17f); baseCol = new Color(0.54f, 0.38f, 0.24f); lightCol = new Color(0.84f, 0.78f, 0.66f); break;
            }
            // Every animal gets its own coat shade, a little lighter or darker than the species average.
            float shade = Random.Range(0.9f, 1.08f);
            Color Shade(Color c) => new Color(Mathf.Clamp01(c.r * shade), Mathf.Clamp01(c.g * shade), Mathf.Clamp01(c.b * shade), 1f);
            backCol = Shade(backCol); baseCol = Shade(baseCol); lightCol = Shade(lightCol);
            int coatSeed = Random.Range(1, 400);
            bool fawnSpots = species == "Deer" && Random.value < 0.45f;
            float backAmt = species == "Wolf" || species == "Boar" ? 0.8f : species == "Bear" ? 0.45f : species == "Fox" ? 0.5f : species == "Deer" ? 0.32f : 0.45f;
            float bellyAmt = species == "Deer" ? 0.7f : species == "Fox" ? 0.75f : species == "Wolf" ? 0.6f : species == "Rabbit" ? 0.8f : species == "Bear" ? 0.25f : 0.35f;
            // The coat is one painted texture: dark along the spine, lighter toward the belly, with fur streaks.
            Texture2D coat = CoatTexture(species + "_coat", backCol, baseCol, lightCol, backAmt, bellyAmt, false, species == "Fox", coatSeed);
            var furMat = MakeAnimalMat(species + "_fur", Color.white, coat, new Vector2(0.5f, 0.5f));
            // A young deer with fawn spots gets a spotted coat on the torso only.
            var bodyMat = fawnSpots ? MakeAnimalMat(species + "_coatSpots", Color.white, CoatTexture(species + "_coatSpots", backCol, baseCol, lightCol, backAmt, bellyAmt, true, false, coatSeed), new Vector2(0.5f, 0.5f)) : furMat;
            var lightMat = MakeAnimalMat(species + "_light", lightCol, AssetLibrary.FurTex);
            var darkMat = MakeAnimalMat(species + "_dark", new Color(0.07f, 0.06f, 0.055f), AssetLibrary.FurTex);
            var tailMat = MakeAnimalMat(species + "_tail", Shade(baseCol), AssetLibrary.FurTex);
            var hoofMat = AssetLibrary.Pupil;
            var t = root.transform;
            float rumpZ = rings[rings.Length - 1].x, chestZ = rings[0].x;

            Transform Ball(Transform p, string name, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default)
                => Prim(p, PrimitiveType.Sphere, name, pos, scale, m, euler, false, -1, true);
            // A lofted part: a smooth skin through elliptical rings, placed with a local offset and rotation.
            Transform LoftPart(Transform p, string name, Vector4[] rr, Vector3 pos, Vector3 euler, Material m)
                => MeshObject(p, name, Loft(rr, 0f, 12), pos, Vector3.one, m, euler);

            // ---- Torso: one smooth lofted body from the chest to the rump, closed at both ends ----
            {
                var rr = new Vector4[rings.Length + 2];
                rr[0] = new Vector4(rings[0].x + 0.03f, 0.012f, 0.012f, rings[0].w);
                for (int i = 0; i < rings.Length; i++) rr[i + 1] = rings[i];
                var last = rings[rings.Length - 1];
                rr[rr.Length - 1] = new Vector4(last.x - 0.03f, 0.012f, 0.012f, last.w);
                MeshObject(t, "Body", Loft(rr, bodyY, 16), Vector3.zero, Vector3.one, bodyMat);
            }

            // ---- Neck: a smooth lofted column that widens into the chest, painted dark on the nape and pale on the throat ----
            float nl = neckLen + 0.16f;
            var neck = new GameObject("Neck"); neck.transform.SetParent(t, false);
            neck.transform.localPosition = new Vector3(0f, bodyY + bodyH * 0.24f, chestZ - 0.1f);
            neck.transform.localRotation = Quaternion.Euler(neckTilt, 0, 0);
            rig.Neck = neck.transform; rig.NeckRestEuler = new Vector3(neckTilt, 0, 0);
            LoftPart(neck.transform, "NeckShape", new[]
            {
                new Vector4(-0.03f, neckR * 0.3f, neckR * 0.3f, 0f),
                new Vector4(0f, neckR * 1.32f, neckR * 1.22f, 0f),
                new Vector4(nl * 0.28f, neckR * 1.28f, neckR * 1.25f, -0.02f),
                new Vector4(nl * 0.6f, neckR * 1.0f, neckR * 0.98f, -0.03f),
                new Vector4(nl * 0.9f, neckR * 0.86f, neckR * 0.86f, -0.02f),
                new Vector4(nl, neckR * 0.8f, neckR * 0.8f, 0f),
            }, new Vector3(0f, -0.07f, 0f), new Vector3(-90f, 0f, 0f), furMat);

            // ---- Head: one smooth loft from the back of the skull through the cheeks to the nose tip ----
            var head = new GameObject("Head"); head.transform.SetParent(neck.transform, false);
            head.transform.localPosition = new Vector3(0f, neckLen + 0.01f, 0f);
            head.transform.localRotation = Quaternion.Euler(-neckTilt, 0, 0);
            rig.Head = head.transform; rig.HeadRestEuler = new Vector3(-neckTilt, 0, 0);
            float muzzleStart = hr * 0.5f, drop = muzzleDroop, tipZ = muzzleStart + muzzleLen;
            float mw = species == "Boar" ? 0.3f : species == "Bear" ? 0.44f : 0.3f;
            LoftPart(head.transform, "HeadShape", new[]
            {
                new Vector4(-hr * 1.12f, 0.012f, 0.012f, hr * 0.02f),
                new Vector4(-hr * 1.02f, hr * 0.34f, hr * 0.4f, hr * 0.02f),
                new Vector4(-hr * 0.55f, hr * 0.6f, hr * 0.56f, hr * 0.04f),
                new Vector4(hr * 0.05f, hr * 0.64f, hr * 0.56f, 0f),
                new Vector4(hr * 0.5f, hr * 0.48f, hr * 0.44f, -hr * 0.08f),
                new Vector4(muzzleStart + muzzleLen * 0.25f, hr * mw, hr * mw * 0.92f, drop * 0.25f),
                new Vector4(muzzleStart + muzzleLen * 0.62f, hr * mw * 0.8f, hr * mw * 0.76f, drop * 0.68f),
                new Vector4(tipZ - hr * 0.06f, hr * mw * 0.62f, hr * mw * 0.56f, drop * 0.95f),
            }, Vector3.zero, Vector3.zero, furMat);
            // Pale muzzle for the wolf, fox, bear and rabbit: a thin light sleeve that sits over the snout.
            bool paleMuzzle = species == "Wolf" || species == "Fox" || species == "Bear" || species == "Rabbit";
            if (paleMuzzle)
                LoftPart(head.transform, "MuzzlePale", new[]
                {
                    new Vector4(muzzleStart + muzzleLen * (species == "Fox" ? 0.32f : 0.12f), hr * mw * 1.03f, hr * mw * 0.96f, drop * 0.32f),
                    new Vector4(muzzleStart + muzzleLen * 0.62f, hr * mw * 0.84f, hr * mw * 0.8f, drop * 0.68f),
                    new Vector4(tipZ - hr * 0.03f, hr * mw * 0.66f, hr * mw * 0.6f, drop * 0.95f),
                }, Vector3.zero, Vector3.zero, lightMat);
            // Nose pad (and the boar's snout disc, nostrils and tusks).
            Ball(head.transform, "Nose", new Vector3(0f, drop, tipZ + hr * 0.02f), new Vector3(hr * (species == "Boar" ? 0.62f : species == "Bear" ? 0.46f : 0.32f), hr * 0.26f, hr * 0.22f), hoofMat);
            if (species == "Boar")
            {
                Ball(head.transform, "SnoutDisc", new Vector3(0f, drop - hr * 0.02f, tipZ + hr * 0.1f), new Vector3(hr * 0.56f, hr * 0.46f, hr * 0.2f), darkMat);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    Ball(head.transform, "Nostril", new Vector3(sx * hr * 0.13f, drop - hr * 0.02f, tipZ + hr * 0.18f), Vector3.one * hr * 0.085f, hoofMat);
                    var tusk = new GameObject("Tusk"); tusk.transform.SetParent(head.transform, false);
                    tusk.transform.localPosition = new Vector3(sx * hr * 0.33f, drop - hr * 0.06f, tipZ - hr * 0.16f);
                    tusk.transform.localRotation = Quaternion.Euler(-38f, 0f, sx * -26f);
                    MeshObject(tusk.transform, "TuskShape", MeshFactory.TaperedCylinder(0.02f, 0.005f, 0.14f, 7), new Vector3(0, 0.07f, 0), Vector3.one, AssetLibrary.Cream);
                }
            }
            // Whiskers on the muzzle of the furred hunters, the bear and the rabbit.
            if (species == "Fox" || species == "Wolf" || species == "Rabbit" || species == "Bear")
            {
                float wl = hr * (species == "Bear" ? 0.6f : species == "Rabbit" ? 0.4f : 0.55f);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int w = 0; w < 3; w++)
                    {
                        Vector3 wp = new Vector3(sx * hr * 0.2f, drop + hr * 0.04f + w * hr * 0.035f, muzzleStart + muzzleLen * 0.55f);
                        Vector3 wr = new Vector3(-14f + w * 10f, 0f, -sx * (72f + w * 9f));
                        MeshObject(head.transform, "Whisker", MeshFactory.TaperedCylinder(0.0032f, 0.0008f, wl, 4), wp + new Vector3(sx * wl * 0.3f, 0f, 0f), Vector3.one, lightMat, wr, false);
                    }
            }

            // Jaw and a dark mouth line.
            var jaw = new GameObject("Jaw"); jaw.transform.SetParent(head.transform, false);
            jaw.transform.localPosition = new Vector3(0f, -hr * 0.3f, hr * 0.2f);
            rig.Jaw = jaw.transform;
            Ball(jaw.transform, "JawShape", new Vector3(0f, -hr * 0.04f, hr * 0.2f + muzzleLen * 0.42f), new Vector3(hr * (species == "Bear" ? 0.6f : 0.44f), hr * 0.24f, muzzleLen * 0.8f), paleMuzzle ? lightMat : furMat);

            // Eyes: small, dark and glossy, set on the sides of the head (prey) or more to the front (hunters).
            bool hunter = species == "Wolf" || species == "Bear" || species == "Fox";
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Vector3 ep = new Vector3(sx * hr * (hunter ? 0.44f : 0.56f), hr * 0.18f, hr * (hunter ? 0.52f : 0.4f));
                Ball(head.transform, "EyeRim", ep + new Vector3(sx * -hr * 0.03f, 0f, 0f), new Vector3(hr * 0.2f, hr * 0.17f, hr * 0.22f), darkMat);
                Ball(head.transform, "EyeBall", ep, Vector3.one * hr * 0.115f, AssetLibrary.Pupil);
                Ball(head.transform, "Glint", ep + new Vector3(sx * hr * 0.03f, hr * 0.035f, hr * 0.045f), Vector3.one * hr * 0.022f, AssetLibrary.WhitePlastic);
            }

            // Ears: a flattened tapered blade on its own pivot, so it can twitch and turn toward sounds.
            var ears = new Transform[2];
            for (int e = 0; e < 2; e++)
            {
                int sx = e == 0 ? -1 : 1;
                var ear = new GameObject(e == 0 ? "EarL" : "EarR"); ear.transform.SetParent(head.transform, false);
                Vector3 pos, rot; float el, ew, et;
                switch (species)
                {
                    case "Rabbit": pos = new Vector3(sx * hr * 0.3f, hr * 0.45f, -hr * 0.1f); rot = new Vector3(-8f, 0f, sx * -10f); el = hr * 2.2f; ew = hr * 0.3f; et = hr * 0.16f; break;
                    case "Deer": pos = new Vector3(sx * hr * 0.5f, hr * 0.42f, -hr * 0.18f); rot = new Vector3(-10f, sx * 24f, sx * -62f); el = hr * 1.15f; ew = hr * 0.42f; et = hr * 0.2f; break;
                    case "Wolf": pos = new Vector3(sx * hr * 0.42f, hr * 0.46f, -hr * 0.14f); rot = new Vector3(0f, sx * 10f, sx * -20f); el = hr * 0.85f; ew = hr * 0.34f; et = hr * 0.18f; break;
                    case "Fox": pos = new Vector3(sx * hr * 0.44f, hr * 0.44f, -hr * 0.14f); rot = new Vector3(0f, sx * 10f, sx * -16f); el = hr * 0.95f; ew = hr * 0.38f; et = hr * 0.18f; break;
                    case "Boar": pos = new Vector3(sx * hr * 0.5f, hr * 0.48f, -hr * 0.16f); rot = new Vector3(-8f, sx * 8f, sx * -40f); el = hr * 0.62f; ew = hr * 0.42f; et = hr * 0.18f; break;
                    default: pos = new Vector3(sx * hr * 0.52f, hr * 0.48f, -hr * 0.12f); rot = new Vector3(0f, 0f, sx * -26f); el = hr * 0.38f; ew = hr * 0.34f; et = hr * 0.2f; break;
                }
                ear.transform.localPosition = pos; ear.transform.localRotation = Quaternion.Euler(rot);
                bool darkEar = species == "Wolf" || species == "Fox";
                MeshObject(ear.transform, "EarShape", Loft(new[]
                {
                    new Vector4(-0.02f, ew * 0.25f, ew * 0.25f, 0f),
                    new Vector4(0f, ew * 0.9f, et * 0.5f, 0f),
                    new Vector4(el * 0.35f, ew, et * 0.55f, 0f),
                    new Vector4(el * 0.7f, ew * 0.7f, et * 0.4f, 0f),
                    new Vector4(el * 0.95f, ew * 0.25f, et * 0.2f, 0f),
                    new Vector4(el, 0.006f, 0.006f, 0f),
                }, 0f, 10), Vector3.zero, new Vector3(-90f, 0f, 0f), darkEar ? darkMat : tailMat);
                MeshObject(ear.transform, "EarInner", Loft(new[]
                {
                    new Vector4(el * 0.08f, ew * 0.5f, et * 0.2f, 0f),
                    new Vector4(el * 0.4f, ew * 0.62f, et * 0.22f, 0f),
                    new Vector4(el * 0.72f, ew * 0.4f, et * 0.16f, 0f),
                    new Vector4(el * 0.92f, 0.006f, 0.006f, 0f),
                }, 0f, 8), new Vector3(0f, 0f, et * 0.28f), new Vector3(-90f, 0f, 0f), lightMat);
                if (species == "Fox") Ball(ear.transform, "EarTip", new Vector3(0f, el + hr * 0.02f, 0f), new Vector3(ew * 0.4f, hr * 0.2f, et * 0.5f), darkMat);
                ears[e] = ear.transform;
            }
            rig.EarL = ears[0]; rig.EarR = ears[1];
            rig.EarLRestEuler = ears[0].localRotation.eulerAngles; rig.EarRRestEuler = ears[1].localRotation.eulerAngles;

            // Antlers for the deer: slim curved beams with brow and upper tines.
            if (species == "Deer")
            {
                var antlerMat = MakeAnimalMat("antler", new Color(0.42f, 0.33f, 0.22f), AssetLibrary.FurTex);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    var antler = new GameObject("Antler"); antler.transform.SetParent(head.transform, false);
                    antler.transform.localPosition = new Vector3(sx * hr * 0.3f, hr * 0.54f, -hr * 0.14f);
                    antler.transform.localRotation = Quaternion.Euler(-14f, 0, sx * -20f);
                    MeshObject(antler.transform, "Beam1", MeshFactory.TaperedCylinder(0.0105f, 0.0085f, 0.24f, 8), new Vector3(0, 0.12f, 0), Vector3.one, antlerMat);
                    var mid = new GameObject("BeamMid"); mid.transform.SetParent(antler.transform, false);
                    mid.transform.localPosition = new Vector3(0, 0.23f, 0); mid.transform.localRotation = Quaternion.Euler(-20f, 0, sx * -9f);
                    MeshObject(mid.transform, "Beam2", MeshFactory.TaperedCylinder(0.0085f, 0.006f, 0.24f, 8), new Vector3(0, 0.12f, 0), Vector3.one, antlerMat);
                    var tip = new GameObject("BeamTip"); tip.transform.SetParent(mid.transform, false);
                    tip.transform.localPosition = new Vector3(0, 0.23f, 0); tip.transform.localRotation = Quaternion.Euler(-20f, 0, sx * -14f);
                    MeshObject(tip.transform, "Beam3", MeshFactory.TaperedCylinder(0.006f, 0.0026f, 0.18f, 8), new Vector3(0, 0.09f, 0), Vector3.one, antlerMat);
                    Tine(antler.transform, 0.045f, 0.14f, 74f, sx * 8f, 0.0068f, antlerMat);
                    Tine(antler.transform, 0.1f, 0.16f, 48f, sx * -18f, 0.0068f, antlerMat);
                    Tine(mid.transform, 0.08f, 0.16f, 42f, sx * -26f, 0.0056f, antlerMat);
                    Tine(mid.transform, 0.18f, 0.14f, 46f, sx * -16f, 0.005f, antlerMat);
                    Tine(tip.transform, 0.08f, 0.12f, 42f, sx * -24f, 0.0038f, antlerMat);
                }
            }

            // ---- Legs: hip pivot, lofted thigh, knee pivot with a rounded knee, lofted shin and hoof or paw ----
            string[] legNames = { "LegFL", "LegFR", "LegRL", "LegRR" };
            float[] legZ = { frontZ, frontZ, rearZ, rearZ };
            float[] legSide = { -legX, legX, -legX, legX };
            rig.Legs = new Transform[4]; rig.Knees = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                bool rear = i >= 2;
                var hip = new GameObject(legNames[i]); hip.transform.SetParent(t, false);
                hip.transform.localPosition = new Vector3(legSide[i], hipY, legZ[i]); hip.transform.localRotation = Quaternion.identity;
                float th = legR * (rear ? 1.25f : 1.05f);
                // The thigh swells toward the back into a haunch and tapers to the knee.
                LoftPart(hip.transform, "Thigh", new[]
                {
                    new Vector4(-th * 0.9f, th * 0.8f, th * 1.0f, 0f),
                    new Vector4(0f, th * 1.25f, th * 1.45f, -th * (rear ? 0.45f : 0.2f)),
                    new Vector4(upper * 0.4f, th * 1.0f, th * 1.15f, -th * (rear ? 0.3f : 0.1f)),
                    new Vector4(upper * 0.8f, th * 0.72f, th * 0.8f, 0f),
                    new Vector4(upper, th * 0.62f, th * 0.68f, 0f),
                }, Vector3.zero, new Vector3(90f, 0f, 0f), tailMat);
                var knee = new GameObject("Knee"); knee.transform.SetParent(hip.transform, false);
                // The hind legs have a hock: the knee joint sits a little behind the thigh.
                knee.transform.localPosition = new Vector3(0, -upper, rear ? -0.035f : 0f); knee.transform.localRotation = Quaternion.identity;
                Ball(knee.transform, "KneeBall", Vector3.zero, new Vector3(legR * 1.45f, legR * 1.45f, legR * 1.55f), tailMat);
                LoftPart(knee.transform, "Shin", new[]
                {
                    new Vector4(0f, legR * 0.82f, legR * 0.86f, 0f),
                    new Vector4(lower * 0.3f, legR * 0.58f, legR * 0.62f, rear ? -0.025f : 0f),
                    new Vector4(lower * 0.62f, legR * 0.46f, legR * 0.5f, rear ? -0.01f : 0f),
                    new Vector4(lower * 0.9f, legR * 0.5f, legR * 0.54f, 0.005f),
                    new Vector4(lower, legR * 0.46f, legR * 0.5f, 0.01f),
                }, Vector3.zero, new Vector3(90f, 0f, 0f), species == "Fox" ? darkMat : tailMat);
                if (species == "Rabbit")
                {
                    Round(knee.transform, "Paw", new Vector3(0, -lower + 0.025f, 0.05f), new Vector3(legR * 2.3f, 0.055f, rear ? 0.22f : 0.13f), 0.026f, tailMat);
                }
                else if (species == "Deer" || species == "Boar")
                {
                    // Two-toed cloven hoof.
                    for (int c = -1; c <= 1; c += 2)
                        Round(knee.transform, "Hoof", new Vector3(c * legR * 0.42f, -lower + 0.04f, legR * 0.7f), new Vector3(legR * 0.72f, 0.08f, legR * 1.35f), 0.016f, hoofMat, new Vector3(6f, 0f, 0f));
                }
                else
                {
                    var pawMat = species == "Wolf" || species == "Fox" ? darkMat : tailMat;
                    Round(knee.transform, "Paw", new Vector3(0, -lower + 0.035f, 0.03f), new Vector3(legR * 2.0f * (species == "Bear" ? 1.15f : 1f), 0.075f, legR * 2.7f), 0.035f, pawMat);
                    for (int c = -1; c <= 1; c++)
                        Ball(knee.transform, "Claw", new Vector3(c * legR * 0.62f, -lower + 0.028f, legR * 1.6f), Vector3.one * legR * 0.3f, hoofMat);
                }
                rig.Legs[i] = hip.transform; rig.Knees[i] = knee.transform;
            }

            // ---- Tail pivot and tail ----
            var tail = new GameObject("Tail"); tail.transform.SetParent(t, false);
            tail.transform.localPosition = new Vector3(0, bodyY + bodyH * 0.24f, rumpZ + 0.02f);
            rig.Tail = tail.transform;
            if (species == "Rabbit")
            {
                tail.transform.localRotation = Quaternion.Euler(-14f, 0, 0);
                Ball(tail.transform, "CottonTail", new Vector3(0, 0.0f, -0.045f), Vector3.one * 0.14f, lightMat);
            }
            else if (species == "Wolf" || species == "Fox")
            {
                bool fox = species == "Fox";
                tail.transform.localRotation = Quaternion.Euler(fox ? 20f : 26f, 0, 0);
                var tb = new GameObject("TailShape"); tb.transform.SetParent(tail.transform, false); tb.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                float tr = legR * (fox ? 2.9f : 2.3f);
                MeshObject(tb.transform, "TailBrush", Loft(new[]
                {
                    new Vector4(0f, tr * 0.55f, tr * 0.6f, 0f),
                    new Vector4(tailLen * 0.22f, tr * 0.95f, tr * 1.0f, 0f),
                    new Vector4(tailLen * 0.5f, tr * 1.0f, tr * 1.05f, 0f),
                    new Vector4(tailLen * 0.8f, tr * 0.8f, tr * 0.82f, 0f),
                    new Vector4(tailLen * 0.98f, tr * 0.25f, tr * 0.25f, 0f),
                }, 0f, 10), Vector3.zero, Vector3.one, tailMat);
                Ball(tb.transform, "TailTip", new Vector3(0f, 0f, tailLen * 0.86f), new Vector3(tr * 0.82f, tr * 0.82f, tr * 1.25f), fox ? lightMat : darkMat);
            }
            else if (species == "Boar")
            {
                tail.transform.localRotation = Quaternion.Euler(42f, 0, 0);
                Round(tail.transform, "TailThin", new Vector3(0, 0f, -0.09f), new Vector3(0.04f, 0.04f, 0.2f), 0.018f, furMat);
                Ball(tail.transform, "TailTuft", new Vector3(0, 0f, -0.2f), new Vector3(0.05f, 0.05f, 0.09f), darkMat);
            }
            else if (species == "Deer")
            {
                // A white flag tail that the deer flicks up when it is alarmed or runs.
                tail.transform.localRotation = Quaternion.Euler(-24f, 0, 0);
                Round(tail.transform, "TailTuft", new Vector3(0, 0f, -0.03f), new Vector3(0.07f, 0.17f, 0.05f), 0.022f, lightMat, new Vector3(-14f, 0, 0));
                Ball(tail.transform, "TailTop", new Vector3(0, 0.02f, -0.02f), new Vector3(0.065f, 0.07f, 0.07f), tailMat);
            }
            else
            {
                Ball(tail.transform, "TailStub", new Vector3(0, 0f, -0.02f), Vector3.one * 0.09f, tailMat);
            }
            rig.TailRestEuler = tail.transform.localRotation.eulerAngles;
            return root;
        }

        /// <summary>Painted fur coat: dark along the spine (x = 0.25), pale on the belly (x = 0.75), with fur streaks.</summary>
        static Texture2D CoatTexture(string key, Color back, Color flank, Color belly, float backAmt, float bellyAmt, bool spots, bool bib, int seed)
        {
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = key, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float fx = (x + 0.5f) / N, fy = (y + 0.5f) / N;
                float dBack = Mathf.Abs(Mathf.DeltaAngle(fx * 360f, 90f)) / 180f;
                float dBelly = Mathf.Abs(Mathf.DeltaAngle(fx * 360f, 270f)) / 180f;
                float bw = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.02f, 0.17f, dBack)) * backAmt;
                float lw = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.01f, 0.15f, dBelly)) * bellyAmt;
                if (bib && fy < 0.16f) lw = Mathf.Max(lw, Mathf.InverseLerp(0.16f, 0.02f, fy) * 0.95f);
                Color c = Color.Lerp(flank, back, bw);
                c = Color.Lerp(c, belly, lw);
                // Long, thin fur streaks that run from the chest to the rump, plus a little low-frequency mottling.
                float n = Mathf.PerlinNoise(fx * 90f + seed * 1.7f, fy * 7f + seed) * 0.55f + Mathf.PerlinNoise(fx * 37f + 4f, fy * 22f + seed * 0.3f) * 0.3f + Mathf.PerlinNoise(fx * 170f, fy * 14f + 9f) * 0.15f;
                c *= 1f + (n - 0.5f) * 0.26f;
                if (spots && dBack < 0.24f && fy > 0.24f && fy < 0.8f)
                {
                    // Small fawn spots in loose rows along the back.
                    float sx = Mathf.Repeat(fx * 44f, 2f) - 1f, sy = Mathf.Repeat(fy * 24f, 2f) - 1f;
                    float sd = Mathf.Sqrt(sx * sx + sy * sy);
                    if (sd < 0.5f) c = Color.Lerp(c, belly, Mathf.SmoothStep(0.5f, 0.28f, sd) * 0.6f);
                }
                c.a = 1f;
                tex.SetPixel(x, y, c);
            }
            tex.Apply(true);
            return tex;
        }


        /// <summary>Lofted animal body: a smooth skin through elliptical rings (z, halfWidth, halfHeight, yCentre), closed at both ends.</summary>
        static Mesh Loft(Vector4[] rings, float bodyY, int seg)
        {
            int n = rings.Length, cols = seg + 1;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int r = 0; r < n; r++)
            {
                Vector4 c = rings[r];
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * c.y, bodyY + c.w + Mathf.Sin(a) * c.z, c.x));
                    uvs.Add(new Vector2(i / (float)seg * 2f, r / (float)(n - 1) * 2f));
                }
            }
            for (int r = 0; r < n - 1; r++) for (int i = 0; i < seg; i++)
            {
                int a = r * cols + i, b = (r + 1) * cols + i, c = a + 1, d = b + 1;
                tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c);
            }
            var m = new Mesh { name = "AnimalBody" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static void Tine(Transform parent, float y, float length, float pitch, float roll, float radius, Material mat)
        {
            var pivot = new GameObject("Tine"); pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = new Vector3(0, y, 0); pivot.transform.localRotation = Quaternion.Euler(pitch, 0, roll);
            MeshObject(pivot.transform, "TineMesh", MeshFactory.TaperedCylinder(radius, radius * 0.3f, length, 6), new Vector3(0, length * 0.5f, 0), Vector3.one, mat);
        }

        static Material MakeAnimalMat(string name, Color c, Texture2D tex = null, Vector2? tiling = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", tex != null ? 0.16f : 0.5f); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_ReceiveShadows", 1f);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiling ?? new Vector2(3f, 3f)); }
            return m;
        }
    }
}
