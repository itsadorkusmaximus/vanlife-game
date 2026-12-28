using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    public class BuildingPiece : MonoBehaviour
    {
        public PlaceableDef Def = null!;
        public BuildPieceType PieceType;
        public bool StaticWorld;
        public float Stability = 100f;
        public string OccKey = "";
        // Destruction: melee hits take 1 point, bullets 0.5, a vehicle ram about speed x 0.4. At zero the piece breaks apart.
        public float Health = 3f, MaxHealth = 3f;
        public bool Broken;
        public float BaseY => transform.position.y;
        public float TopY => transform.position.y + Def.Height;
        /// <summary>Height of the walkable floor top. The same as TopY, except for basements and bunkers: their floor is 2.95 m below the rim.</summary>
        public float FloorTopY => Def.Excavation > 0f ? BaseY - 2.95f : TopY;
        // Dig layout of a basement or bunker, set by BuildSystem.RefreshUndergroundLayout.
        public bool UnderOpenN, UnderOpenE, UnderOpenS, UnderOpenW;   // sides shared with a room next to this one
        public bool UnderStairs;                                       // this room holds the staircase of its connected group
        public bool UnderStairsEast;                                   // the staircase sits on the east strip instead of the west strip
        public bool UnderTop = true;                                   // the highest room of its cell: it keeps the rim and the terrain hole
        public int UnderHole;                                          // stairwell hole in the floor: -1 west strip, +1 east strip, 0 none

        /// <summary>Rebuilds the room model with its current dig layout (open walls, stairs, floor hole, roof).</summary>
        public void RebuildUndergroundVisual()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                c.SetActive(false);
                Destroy(c);
            }
            VisualFactory.BuildUndergroundModule(transform, Def.Id == "bunker", UnderStairs, UnderStairsEast, UnderHole,
                UnderOpenN, UnderOpenE, UnderOpenS, UnderOpenW, UnderTop);
        }

        public void Initialize(PlaceableDef def, bool staticWorld, BuildPieceType type)
        {
            Def = def; StaticWorld = staticWorld; PieceType = type;
            OccKey = BuildSystem.MakeKey(type, transform.position);
            // Basement and bunker shells are thick concrete: they take 15 hits instead of 3.
            if (def.Excavation > 0f) { Health = MaxHealth = 15f; }
        }

        public void RefreshKey() => OccKey = BuildSystem.MakeKey(PieceType, transform.position);
    }

    /// <summary>
    /// Modular construction, grid snapping, ghost previews, support stability, demolition, moving placed furniture
    /// and vehicle parking. Structural pieces and furniture are saved by GameManager.
    /// </summary>
    public class BuildSystem : MonoBehaviour
    {
        public static BuildSystem I = null!;

        public PlaceableDef? CurrentDef { get; private set; }
        public bool IsMoving { get; private set; }
        public bool GhostHasSurface { get; private set; }
        public bool GhostValid { get; private set; }
        public float GhostStability { get; private set; } = 100f;
        public string GhostReason { get; private set; } = "";
        public Vector3 GhostPosition => ghostPos;
        public float GhostYaw => ghostYaw;
        public bool InPlacement => CurrentDef != null && !IsMoving;
        public bool IsBusy => CurrentDef != null;
        /// <summary>Free-form build: pieces go where you aim (position and angle) instead of the grid. False = grid snap.</summary>
        public bool FreeForm { get; private set; }
        /// <summary>Switches between grid snap and free-form building. [T] toggles it while placing.</summary>
        public void SetFreeForm(bool on)
        {
            if (FreeForm == on) return;
            FreeForm = on;
            if (game != null) game.Notify(on ? "Free-form build is on: pieces stay where you aim and turn to any angle. Press [T] for grid snap." : "Grid snap build is on: pieces lock to the grid. Press [T] for free-form.", 2.8f);
        }

        GameManager game = null!;
        PlayerController player = null!;
        GameObject? ghost;
        Renderer[] ghostRenderers = Array.Empty<Renderer>();
        bool lastAppliedGhostValid;
        float ghostYaw;
        Vector3 ghostPos;
        Quaternion ghostRot = Quaternion.identity;
        VehicleHome? ghostSurfaceVehicle;
        PlacedObject? movingObj;

        // Placement grid overlay: a thin ground grid and a highlighted snap cell.
        public bool GridVisible { get; private set; }
        public Vector3 GridCellCenter { get; private set; }
        GameObject? gridLinesGo, gridCellGo;
        Mesh? gridLinesMesh, gridCellMesh;
        MeshRenderer? gridLinesRend, gridCellRend;
        readonly List<Vector3> gridVerts = new List<Vector3>();
        readonly List<int> gridTris = new List<int>();

        readonly Dictionary<string, BuildingPiece> occ = new Dictionary<string, BuildingPiece>();
        readonly List<BuildingPiece> staticPieces = new List<BuildingPiece>();
        readonly List<BuildingPiece> dynamicPieces = new List<BuildingPiece>();
        public IReadOnlyList<BuildingPiece> DynamicPieces => dynamicPieces;

        const float WallHeight = 3f;

        public static string MakeKey(BuildPieceType type, Vector3 pos)
        {
            bool horizontal = type == BuildPieceType.Foundation || type == BuildPieceType.Floor || type == BuildPieceType.Roof;
            return (horizontal ? "H:" : "W:") + Mathf.RoundToInt(pos.x * 4f) + ":" + Mathf.RoundToInt(pos.z * 4f) + ":" + Mathf.RoundToInt(pos.y * 4f);
        }

        public void Initialize(GameManager gm, PlayerController p, IEnumerable<BuildingPiece> worldStatic)
        {
            I = this; game = gm; player = p;
            foreach (var piece in worldStatic) { staticPieces.Add(piece); occ[piece.OccKey] = piece; }
        }

        // ------------------------------------------------------------------------------------
        // Placement mode control
        // ------------------------------------------------------------------------------------
        public void BeginPlacement(PlaceableDef def)
        {
            CancelPlacement(true);
            CurrentDef = def; IsMoving = false; movingObj = null;
            var g = VisualFactory.CreateGhost(def); ghost = g;
            ghostRenderers = CollectGhostRenderers(g);
            float step = def.IsStructural ? 90f : 45f;
            ghostYaw = Mathf.Round((player.Yaw + 180f) / step) * step;
            GhostHasSurface = false; GhostValid = false; GhostReason = "Aim at a surface";
            lastAppliedGhostValid = true;
            ghost.SetActive(false);
        }

        public bool BeginMove(PlacedObject obj)
        {
            if (obj == null || obj.IsStaticWorld) return false;
            CancelPlacement(true);
            movingObj = obj; IsMoving = true; CurrentDef = obj.Def;
            var g = VisualFactory.CreateGhost(obj.Def); ghost = g;
            ghostRenderers = CollectGhostRenderers(g);
            ghostYaw = obj.transform.eulerAngles.y;
            ghostPos = obj.transform.position; ghostRot = obj.transform.rotation;
            obj.gameObject.SetActive(false);
            GhostHasSurface = false; GhostValid = false; GhostReason = "Aim at a surface";
            return true;
        }

        static Renderer[] CollectGhostRenderers(GameObject g)
        {
            var list = new List<Renderer>();
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);
            return list.ToArray();
        }

        public void CancelPlacement(bool silent = false)
        {
            if (ghost != null) { Destroy(ghost); ghost = null; }
            ghostRenderers = Array.Empty<Renderer>();
            if (movingObj != null) { movingObj.gameObject.SetActive(true); movingObj = null; }
            IsMoving = false; CurrentDef = null; GhostHasSurface = false; GhostValid = false;
            GhostReason = ""; ghostSurfaceVehicle = null;
            HideGrid(); GridCellCenter = Vector3.zero;
        }

        public void ResetForReload()
        {
            CancelPlacement(true);
            FreeForm = false;
            dynamicPieces.Clear();
            occ.Clear();
            foreach (var p in staticPieces) occ[p.OccKey] = p;
        }

        // ------------------------------------------------------------------------------------
        // Frame update: rotate, validate, place, demolish
        // ------------------------------------------------------------------------------------
        void Update()
        {
            if (CurrentDef == null || game == null || player == null) return;
            if (game.Ui != null && game.Ui.ModalOpen) { HideGrid(); return; }
            if (!game.Started) return;

            // [T] switches between grid snap and free-form building.
            if (Input.GetKeyDown(KeyCode.T)) SetFreeForm(!FreeForm);
            // Rotate the ghost: R / Right arrow = clockwise, Q / Left arrow = counter-clockwise, mouse wheel = either.
            // Hold Shift for 15 degree steps on furniture; structures always turn in 90 degree steps.
            // Free-form: 15 degree steps (5 with Shift) and the ghost keeps turning while R / Q is held.
            float rotStep = FreeForm ? (Input.GetKey(KeyCode.LeftShift) ? 5f : 15f) : (CurrentDef.IsStructural || CurrentDef.CellSnap ? 90f : (Input.GetKey(KeyCode.LeftShift) ? 15f : 45f));
            float rotDir = 0f;
            if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.RightArrow)) rotDir += 1f;
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.LeftArrow)) rotDir -= 1f;
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(wheel) > 0.01f) rotDir += wheel > 0f ? 1f : -1f;
            if (rotDir != 0f) ghostYaw = Mathf.Repeat(ghostYaw + rotDir * rotStep, 360f);
            if (FreeForm)
            {
                float hold = 0f;
                if (Input.GetKey(KeyCode.R) || Input.GetKey(KeyCode.RightArrow)) hold += 1f;
                if (Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.LeftArrow)) hold -= 1f;
                if (hold != 0f) ghostYaw = Mathf.Repeat(ghostYaw + hold * 75f * Time.deltaTime, 360f);
            }
            if (Input.GetKeyDown(KeyCode.X) && !IsMoving) TryRemoveAimedPiece();

            UpdateGhostPose();
            if (ghost != null)
            {
                ghost.SetActive(GhostHasSurface);
                if (GhostHasSurface) { ghost.transform.SetPositionAndRotation(ghostPos, ghostRot); ApplyGhostColor(); }
            }

            if (Input.GetMouseButtonDown(0)) TryPlaceGhost();
            else if (Input.GetMouseButtonDown(1)) { game.Notify(IsMoving ? "Move cancelled." : "Placement cancelled."); CancelPlacement(true); }
        }

        void ApplyGhostColor()
        {
            if (ghost == null || lastAppliedGhostValid == GhostValid) return;
            lastAppliedGhostValid = GhostValid;
            VisualFactory.ApplyGhostMaterial(ghost, GhostValid);
        }

        static RaycastHit[] SortedHits(Ray ray, float dist, int mask)
        {
            var hits = Physics.RaycastAll(ray, dist, mask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            return hits;
        }

        void UpdateGhostPose()
        {
            ComputeGhostPose();
            UpdateGridOverlay();
        }

        void HideGrid()
        {
            GridVisible = false;
            if (gridLinesGo != null) gridLinesGo.SetActive(false);
            if (gridCellGo != null) gridCellGo.SetActive(false);
        }

        void EnsureGridObjects()
        {
            if (gridLinesGo == null)
            {
                gridLinesGo = new GameObject("PlacementGridLines");
                gridLinesGo.AddComponent<MeshFilter>();
                gridLinesMesh = new Mesh { name = "PlacementGridLines" }; gridLinesMesh.MarkDynamic();
                gridLinesGo.GetComponent<MeshFilter>().sharedMesh = gridLinesMesh;
                gridLinesRend = gridLinesGo.AddComponent<MeshRenderer>();
                gridLinesRend.sharedMaterial = AssetLibrary.GridLine;
                gridLinesRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; gridLinesRend.receiveShadows = false;
            }
            if (gridCellGo == null)
            {
                gridCellGo = new GameObject("PlacementGridCell");
                gridCellGo.AddComponent<MeshFilter>();
                gridCellMesh = new Mesh { name = "PlacementGridCell" }; gridCellMesh.MarkDynamic();
                gridCellGo.GetComponent<MeshFilter>().sharedMesh = gridCellMesh;
                gridCellRend = gridCellGo.AddComponent<MeshRenderer>();
                gridCellRend.sharedMaterial = AssetLibrary.GhostGreen;
                gridCellRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; gridCellRend.receiveShadows = false;
            }
        }

        void AppendGridLine(Vector3 a, Vector3 b, float width)
        {
            Vector3 d = b - a; d.y = 0f; float len = d.magnitude; if (len < 0.001f) return;
            d /= len;
            Vector3 p = new Vector3(-d.z, 0f, d.x) * (width * 0.5f);
            int i = gridVerts.Count;
            gridVerts.Add(a - p); gridVerts.Add(a + p); gridVerts.Add(b + p); gridVerts.Add(b - p);
            gridTris.Add(i); gridTris.Add(i + 1); gridTris.Add(i + 2); gridTris.Add(i); gridTris.Add(i + 2); gridTris.Add(i + 3);
        }

        /// <summary>Shows the snap grid under the ghost and highlights the cell / footprint it will take.</summary>
        void UpdateGridOverlay()
        {
            if (CurrentDef == null || !GhostHasSurface) { HideGrid(); return; }
            EnsureGridObjects();
            var def = CurrentDef;
            if (FreeForm)
            {
                // Free-form: no grid lines, only the outline of the footprint under the ghost.
                if (gridLinesGo != null) gridLinesGo.SetActive(false);
                Quaternion fq = Quaternion.Euler(0f, ghostYaw, 0f);
                Vector3 fc = new Vector3(ghostPos.x, ghostPos.y + 0.03f, ghostPos.z);
                Vector3 fr = fq * Vector3.right * Mathf.Max(0.1f, def.Footprint.x * 0.5f), ff = fq * Vector3.forward * Mathf.Max(0.1f, def.Footprint.y * 0.5f);
                Vector3[] fv = new Vector3[4];
                fv[0] = fc - fr - ff; fv[1] = fc + fr - ff; fv[2] = fc + fr + ff; fv[3] = fc - fr + ff;
                gridCellMesh!.Clear(); gridCellMesh.vertices = fv; gridCellMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                gridCellMesh.RecalculateNormals(); gridCellMesh.RecalculateBounds();
                gridCellRend!.sharedMaterial = GhostValid ? AssetLibrary.GhostGreen : AssetLibrary.GhostRed;
                gridCellGo!.SetActive(true);
                GridCellCenter = new Vector3(ghostPos.x, ghostPos.y, ghostPos.z);
                GridVisible = true;
                return;
            }
            float y = ghostPos.y + 0.03f;
            Quaternion q = Quaternion.Euler(0f, ghostYaw, 0f);
            Vector3 cellCenter; float cellHX, cellHZ;
            float step, half, lineW;
            Vector3 origin; Quaternion gridRot;
            if (def.IsStructural)
            {
                // 4 m build grid. Cell centres sit on multiples of 4, cell edges on 4k + 2 (the wall lines).
                step = 4f; half = 8f; lineW = 0.055f;
                gridRot = Quaternion.identity;
                origin = new Vector3(Mathf.Round((ghostPos.x - 2f) / 4f) * 4f + 2f, y, Mathf.Round((ghostPos.z - 2f) / 4f) * 4f + 2f);
                cellCenter = new Vector3(Mathf.Round(ghostPos.x / 4f) * 4f, y, Mathf.Round(ghostPos.z / 4f) * 4f);
                if (def.IsWallLike) { cellHX = 2f; cellHZ = 0.28f; }
                else { cellHX = 2f; cellHZ = 2f; }
            }
            else
            {
                // Furniture: 0.25 m grid. Vehicles: 1 m grid, both aligned to the ghost yaw.
                step = def.IsVehicle ? 1f : 0.25f; half = def.IsVehicle ? 6f : 1f; lineW = def.IsVehicle ? 0.05f : 0.014f;
                gridRot = q; origin = new Vector3(ghostPos.x, y, ghostPos.z);
                cellCenter = origin; cellHX = Mathf.Max(0.1f, def.Footprint.x * 0.5f); cellHZ = Mathf.Max(0.1f, def.Footprint.y * 0.5f);
            }

            gridVerts.Clear(); gridTris.Clear();
            Vector3 gr = gridRot * Vector3.right, gf = gridRot * Vector3.forward;
            int n = def.IsStructural ? 2 : (def.IsVehicle ? 2 : 4);
            for (int i = -n; i <= n; i++)
            {
                float o = i * step;
                AppendGridLine(origin + gr * o - gf * half, origin + gr * o + gf * half, lineW);
                AppendGridLine(origin + gf * o - gr * half, origin + gf * o + gr * half, lineW);
            }
            gridLinesMesh!.Clear();
            gridLinesMesh.SetVertices(gridVerts); gridLinesMesh.SetTriangles(gridTris, 0);
            gridLinesMesh.RecalculateNormals(); gridLinesMesh.RecalculateBounds();   // normals are needed, or the lit material draws black
            gridLinesGo!.SetActive(true);

            Vector3 cr = q * Vector3.right * cellHX, cf = q * Vector3.forward * cellHZ;
            Vector3[] cv = new Vector3[4];
            cv[0] = cellCenter - cr - cf; cv[1] = cellCenter + cr - cf; cv[2] = cellCenter + cr + cf; cv[3] = cellCenter - cr + cf;
            gridCellMesh!.Clear(); gridCellMesh.vertices = cv; gridCellMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            gridCellMesh.RecalculateNormals(); gridCellMesh.RecalculateBounds();
            gridCellRend!.sharedMaterial = GhostValid ? AssetLibrary.GhostGreen : AssetLibrary.GhostRed;
            gridCellGo!.SetActive(true);

            GridCellCenter = new Vector3(cellCenter.x, ghostPos.y, cellCenter.z);
            GridVisible = true;
        }

        void ComputeGhostPose()
        {
            var def = CurrentDef!;
            GhostHasSurface = false; GhostValid = false; ghostSurfaceVehicle = null; GhostReason = "Aim at a surface";
            Camera cam = player.Cam;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);

            if (def.IsVehicle)
            {
                if (FindVehicleSpot(ray, def, out Vector3 pos, out float yaw, out string reason)) { ghostPos = pos; ghostYaw = yaw; GhostHasSurface = true; GhostValid = true; GhostReason = ""; }
                else if (TryFindTerrainAim(ray, out RaycastHit hit)) { ghostPos = SnapVehicle(hit.point, yaw, out yaw); ghostYaw = yaw; GhostHasSurface = true; GhostValid = false; GhostReason = reason; }
                ghostRot = Quaternion.Euler(0, ghostYaw, 0);
                return;
            }

            if (def.IsStructural)
            {
                // Placed objects are in the hit list too, so a floor can snap to the top of the timber stairs.
                var hits = SortedHits(ray, 13f, Layers.SurfaceMask | Layers.PlacedBit);
                if (FindStructureSurface(hits, def, out Vector3 pos, out float baseY, out float yaw, out string reason))
                {
                    ghostPos = pos; ghostYaw = yaw; GhostHasSurface = true; GhostReason = "";
                    ghostRot = Quaternion.Euler(0, ghostYaw, 0);
                    var key = MakeKey(def.PieceType, ghostPos);
                    // Basements, bunkers and indoor stairs always sit on the grid; other pieces are free in free-form mode.
                    bool gridPiece = !FreeForm || def.CellSnap || def.Excavation > 0f;
                    if (gridPiece && occ.ContainsKey(key)) { GhostValid = false; GhostReason = "That space is already occupied. Press R to rotate."; }
                    else if (!gridPiece && !StructureSpaceFree(def, ghostPos, yaw)) { GhostValid = false; GhostReason = "Space is blocked here. Rotate the piece or aim at open ground."; }
                    else if (IsMoving) { GhostValid = true; }
                    else if (!game.Inventory.CanAfford(def.Costs)) { GhostValid = false; GhostReason = "Not enough materials: " + def.CostText(); }
                    else if (def.PieceType == BuildPieceType.Foundation)
                    {
                        if (def.Excavation > 0f && !CanDigAt(ghostPos, out string digReason)) { GhostValid = false; GhostReason = digReason; }
                        else { GhostValid = true; GhostStability = 100f; }
                    }
                    else if (CanAddStructural(def, ghostPos, yaw, out float stability, out string supportReason)) { GhostValid = true; GhostStability = stability; }
                    else { GhostValid = false; GhostReason = supportReason; }
                }
                else
                {
                    if (TryShowRedTerrain(ray, out Vector3 rp, out float ryaw, false, def, out string rreason))
                    {
                        ghostPos = rp; ghostYaw = ryaw; ghostRot = Quaternion.Euler(0, ryaw, 0); GhostHasSurface = true; GhostValid = false; GhostReason = rreason;
                    }
                }
                return;
            }

            // Wall-mounted items (cabinets, shelves, lights): hang on a wall face, back against the wall.
            if (def.WallMount)
            {
                var whits = SortedHits(ray, 10f, Layers.SurfaceMask | Layers.PlacedBit);
                foreach (var hit in whits)
                {
                    // The face must look back at the player and be vertical.
                    if (Mathf.Abs(hit.normal.y) > 0.35f || Vector3.Dot(hit.normal, ray.direction) > -0.2f) continue;
                    var wbp = hit.collider.GetComponentInParent<BuildingPiece>();
                    var wvh = hit.collider.GetComponentInParent<VehicleHome>();
                    float baseY;
                    if (wbp != null) baseY = wbp.BaseY;
                    else if (wvh != null) baseY = wvh.transform.position.y + wvh.FloorTop;
                    else continue;                                  // ground and rocks cannot hold a wall item
                    Vector3 n0 = hit.normal; n0.y = 0f; if (n0.sqrMagnitude < 0.01f) continue; n0.Normalize();
                    // Face straight out of the wall: walls are already on the world grid, vehicle walls follow the vehicle.
                    ghostYaw = SnapYawToSurface(wvh != null ? wvh.transform.eulerAngles.y : 0f, Mathf.Atan2(n0.x, n0.z) * Mathf.Rad2Deg);
                    Vector3 nrm = Quaternion.Euler(0f, ghostYaw, 0f) * Vector3.forward;
                    Vector3 wp = hit.point;
                    if (!FreeForm)
                    {
                        if (wvh != null)
                        {
                            Vector3 local = wvh.transform.InverseTransformPoint(wp);
                            local.x = Mathf.Round(local.x * 8f) / 8f;
                            local.z = Mathf.Round(local.z * 8f) / 8f;
                            wp = wvh.transform.TransformPoint(local);
                        }
                        else
                        {
                            Vector3 tangent = Vector3.Cross(Vector3.up, nrm);
                            float s = Vector3.Dot(wp, tangent), sSnap = Mathf.Round(s * 4f) / 4f;
                            wp += tangent * (sSnap - s);
                        }
                        // Stay flush against the wall face after sliding along it, then push out by half the depth.
                        wp -= n0 * Vector3.Dot(wp - hit.point, n0);
                    }
                    Vector3 wallWorld = wp + nrm * (Mathf.Max(0.08f, def.Footprint.y) * 0.5f + 0.015f);
                    wallWorld.y = baseY + def.MountY;
                    if (FreeForm && wbp != null)
                    {
                        // Free-form: the item hangs at the height you aim at, kept inside the wall.
                        float span = Mathf.Max(0.02f, (wbp.TopY - baseY) - def.Height - 0.02f);
                        wallWorld.y = baseY + Mathf.Clamp(hit.point.y - baseY - def.Height * 0.5f, 0.02f, span);
                    }
                    ghostPos = wallWorld; ghostRot = Quaternion.Euler(0f, ghostYaw, 0f);
                    ghostSurfaceVehicle = wvh; GhostHasSurface = true;
                    if (!IsMoving && !game.Inventory.CanAfford(def.Costs)) { GhostValid = false; GhostReason = "Not enough materials: " + def.CostText(); return; }
                    if (PlacedFootprintFree(def, ghostPos, ghostRot)) { GhostValid = true; GhostReason = ""; }
                    else { GhostValid = false; GhostReason = "Space is blocked on that wall. Aim at an empty part of the wall."; }
                    return;
                }
                GhostHasSurface = false; GhostValid = false; ghostSurfaceVehicle = null;
                GhostReason = "Aim at a wall to hang the " + def.Name + ". It mounts on walls, not on the floor.";
                return;
            }

            // Indoor stairs (interior and spiral): sit on the centre of a 4 m cell and turn in 90 degree steps.
            if (def.CellSnap)
            {
                ghostYaw = Mathf.Round(ghostYaw / 90f) * 90f;
                var chits = SortedHits(ray, 13f, Layers.SurfaceMask | Layers.PlacedBit);
                bool onFlat = false; Vector3 flatPos = Vector3.zero; string why = "Aim at the ground or a floor";
                foreach (var hit in chits)
                {
                    if (hit.normal.y < 0.5f) continue;
                    if (hit.collider.GetComponentInParent<VehicleHome>() != null) { why = "Stairs cannot go inside a vehicle"; continue; }
                    var cbp = hit.collider.GetComponentInParent<BuildingPiece>();
                    if (cbp != null && !cbp.Def.IsHorizontal) continue;
                    if (cbp == null && hit.collider.gameObject.layer != Layers.Ground && hit.collider.gameObject.layer != Layers.Surface) continue;
                    flatPos = new Vector3(Mathf.Round(hit.point.x / 4f) * 4f, hit.point.y + 0.004f, Mathf.Round(hit.point.z / 4f) * 4f);
                    onFlat = true; break;
                }
                if (onFlat)
                {
                    ghostPos = flatPos; ghostRot = Quaternion.Euler(0f, ghostYaw, 0f); GhostHasSurface = true;
                    if (!IsMoving && !game.Inventory.CanAfford(def.Costs)) { GhostValid = false; GhostReason = "Not enough materials: " + def.CostText(); }
                    else if (IsMoving || PlacedFootprintFree(def, ghostPos, ghostRot)) { GhostValid = true; GhostReason = ""; }
                    else { GhostValid = false; GhostReason = "Space is blocked. Press R to rotate."; }
                }
                else GhostReason = why;
                return;
            }

            // Furniture, workstation parts and camp devices
            var fhits = SortedHits(ray, 10f, Layers.SurfaceMask | Layers.PlacedBit);
            foreach (var hit in fhits)
            {
                if (hit.normal.y < 0.5f) continue;
                var bp = hit.collider.GetComponentInParent<BuildingPiece>();
                if (bp != null && bp.Def.IsWallLike) continue;
                var vh = hit.collider.GetComponentInParent<VehicleHome>();
                Vector3 p = hit.point;
                // On the ground the item is centred on the aimed spot (0.25 m grid). Inside a vehicle it
                // snaps in the vehicle's own space, so it also works when the vehicle is parked at an angle.
                // Free-form: the item sits exactly where the player aims, at any angle.
                Vector3 ghostWorld;
                if (FreeForm)
                {
                    ghostWorld = new Vector3(p.x, p.y + 0.004f, p.z);
                    ghostYaw = Mathf.Repeat(ghostYaw, 360f);
                }
                else if (vh != null)
                {
                    Vector3 local = vh.transform.InverseTransformPoint(p);
                    local.x = Mathf.Round((local.x - 0.005f) * 8f) / 8f;
                    local.z = Mathf.Round((local.z - 0.005f) * 8f) / 8f;
                    ghostWorld = vh.transform.TransformPoint(local);
                    ghostWorld.y = p.y + 0.004f;
                    // Rotate in the vehicle's own space (45 degree steps, 15 with Shift) so furniture
                    // lines up with the walls even when the vehicle is parked at an angle.
                    ghostYaw = SnapYawToSurface(vh.transform.eulerAngles.y, ghostYaw);
                }
                else
                {
                    float snappedX = Mathf.Round((p.x - 0.005f) * 4f) / 4f, snappedZ = Mathf.Round((p.z - 0.005f) * 4f) / 4f;
                    ghostWorld = new Vector3(snappedX, p.y + 0.004f, snappedZ);
                    ghostYaw = Mathf.Round(ghostYaw);
                }
                ghostPos = ghostWorld; ghostRot = Quaternion.Euler(0, ghostYaw, 0);
                ghostSurfaceVehicle = vh; GhostHasSurface = true;
                if (!IsMoving && !game.Inventory.CanAfford(def.Costs)) { GhostValid = false; GhostReason = "Not enough materials: " + def.CostText(); return; }
                if (PlacedFootprintFree(def, ghostPos, ghostRot)) { GhostValid = true; GhostReason = ""; }
                else { GhostValid = false; GhostReason = "Space is blocked. Press R to rotate."; }
                return;
            }
        }

        /// <summary>Free-form placement: true when no building piece or placed item is in the way of this piece.</summary>
        bool StructureSpaceFree(PlaceableDef def, Vector3 pos, float yaw)
        {
            // The box starts a little above the base, so the floor or foundation the piece rests on is not in the way.
            float bottom = 0.35f, top = Mathf.Max(0.45f, def.Height - 0.05f);
            Vector3 center = pos + Vector3.up * ((bottom + top) * 0.5f);
            Vector3 half = new Vector3(Mathf.Max(0.04f, def.Footprint.x * 0.5f * 0.8f), Mathf.Max(0.03f, (top - bottom) * 0.5f), Mathf.Max(0.04f, def.Footprint.y * 0.5f * 0.8f));
            return Physics.OverlapBox(center, half, Quaternion.Euler(0f, yaw, 0f), Layers.BuildBlockMask, QueryTriggerInteraction.Ignore).Length == 0;
        }

        bool PlacedFootprintFree(PlaceableDef def, Vector3 pos, Quaternion rot)
        {
            // 0.8 leaves a small tolerance for walls and neighbours, so furniture can also stand against a
            // wall or fit in the narrow camper interior.
            Vector3 center = pos + Vector3.up * (def.Height * 0.5f + 0.03f);
            Vector3 half = new Vector3(Mathf.Max(0.04f, def.Footprint.x * 0.5f * 0.8f), Mathf.Max(0.005f, def.Height * 0.5f - 0.02f), Mathf.Max(0.04f, def.Footprint.y * 0.5f * 0.8f));
            var cols = Physics.OverlapBox(center, half, rot, Layers.BuildBlockMask, QueryTriggerInteraction.Ignore);
            return cols.Length == 0;
        }

        bool TryFindTerrainAim(Ray ray, out RaycastHit best)
        {
            best = default;
            var hits = SortedHits(ray, 13f, Layers.GroundBit);
            if (hits.Length == 0) return false;
            best = hits[0]; return true;
        }

        Vector3 SnapVehicle(Vector3 hitPoint, float yaw, out float roundedYaw)
        {
            if (FreeForm) { roundedYaw = Mathf.Repeat(ghostYaw, 360f); return hitPoint; }
            roundedYaw = Mathf.Round(ghostYaw / 45f) * 45f;
            return new Vector3(Mathf.Round(hitPoint.x / 2f) * 2f, hitPoint.y, Mathf.Round(hitPoint.z / 2f) * 2f);
        }

        bool FindVehicleSpot(Ray ray, PlaceableDef def, out Vector3 pos, out float yaw, out string reason)
        {
            yaw = FreeForm ? Mathf.Repeat(ghostYaw, 360f) : Mathf.Round(ghostYaw / 45f) * 45f; pos = Vector3.zero; reason = "Aim at flat ground";
            var hits = SortedHits(ray, 13f, Layers.GroundBit);
            if (hits.Length == 0) return false;
            var hit = hits[0];
            pos = SnapVehicle(hit.point, yaw, out yaw);
            if (hit.normal.y < 0.86f) { reason = "A vehicle needs flat ground"; return false; }
            if (pos.y < WorldBuilder.WaterLevel + 0.25f) { reason = "A vehicle cannot be parked in water"; return false; }
            // Check corner heights for a flat parking spot.
            Quaternion rot = Quaternion.Euler(0, yaw, 0); float min = float.MaxValue, max = float.MinValue;
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 c = pos + rot * new Vector3(sx * def.Footprint.x * 0.42f, 0, sz * def.Footprint.y * 0.42f);
                float h = WorldBuilder.HeightAt(c.x, c.z); min = Mathf.Min(min, h); max = Mathf.Max(max, h);
            }
            if (max - min > 0.38f) { reason = "A vehicle needs a flat parking spot"; return false; }
            if (Mathf.Abs(pos.x) > 106f || Mathf.Abs(pos.z) > 106f) { reason = "Too close to the mountain boundary"; return false; }
            Vector3 center = pos + Vector3.up * (def.Height * 0.5f + 0.42f);
            Vector3 half = new Vector3(def.Footprint.x * 0.5f * 0.94f, def.Height * 0.5f, def.Footprint.y * 0.5f * 0.94f);
            var cols = Physics.OverlapBox(center, half, rot, Layers.GroundBit | Layers.StructureBit | Layers.PlacedBit | Layers.InteractBit, QueryTriggerInteraction.Ignore);
            if (cols.Length > 0) { reason = "Space is blocked for this vehicle"; return false; }
            return true;
        }

        bool FindStructureSurface(RaycastHit[] hits, PlaceableDef def, out Vector3 pos, out float baseY, out float yaw, out string reason)
        {
            pos = Vector3.zero; baseY = 0f; yaw = ghostYaw; reason = "Aim at the ground, a foundation, floor or wall";
            foreach (var hit in hits)
            {
                var vh = hit.collider.GetComponentInParent<VehicleHome>();
                if (vh != null) { reason = "Structures cannot be placed on or inside a vehicle"; return false; }
                var bp = hit.collider.GetComponentInParent<BuildingPiece>();
                if (def.PieceType == BuildPieceType.Foundation)
                {
                    if (bp != null)
                    {
                        // A basement or bunker aimed at the floor of a finished room goes one level deeper, right under that room.
                        if (def.Excavation > 0f && !IsMoving && bp.Def.Excavation > 0f && hit.collider.gameObject.layer == Layers.Structure
                            && hit.normal.y > 0.55f && hit.point.y <= bp.FloorTopY + 0.25f)
                        {
                            baseY = bp.FloorTopY + 0.002f;
                            pos = new Vector3(bp.transform.position.x, baseY, bp.transform.position.z);
                            yaw = 0f; return true;
                        }
                        continue;
                    }
                    if (hit.collider.gameObject.layer != Layers.Ground || hit.normal.y < 0.62f) continue;
                    if (def.Excavation > 0f)
                    {
                        // Basements and bunkers: only natural ground (the terrain mesh), centred on the 4 m cell.
                        // A room next to a finished room on the same level takes that room's base height, so floors and stairs line up.
                        if (hit.collider.gameObject.name != "GroundMesh") continue;
                        float gx = Mathf.Round(hit.point.x / 4f) * 4f, gz = Mathf.Round(hit.point.z / 4f) * 4f;
                        float g = -999f;
                        for (int sx = -1; sx <= 1; sx++) for (int sz = -1; sz <= 1; sz++) g = Mathf.Max(g, WorldBuilder.HeightAt(gx + sx * 2f, gz + sz * 2f));
                        baseY = AlignedExcavationBase(new Vector3(gx, g + 0.02f, gz));
                        pos = new Vector3(gx, baseY, gz);
                        yaw = 0f; return true;
                    }
                    baseY = hit.point.y - 0.01f;
                    if (FreeForm) { pos = new Vector3(hit.point.x, baseY, hit.point.z); yaw = Mathf.Repeat(ghostYaw, 360f); return true; }
                    pos = new Vector3(Mathf.Round(hit.point.x / 4f) * 4f, baseY, Mathf.Round(hit.point.z / 4f) * 4f);
                    yaw = 0f; return true;
                }
                if (bp != null)
                {
                    bool horizontalGhost = def.IsHorizontal;
                    if (bp.Def.IsHorizontal)
                    {
                        if (hit.normal.y > 0.55f || horizontalGhost)
                        {
                            baseY = bp.FloorTopY;
                            if (horizontalGhost)
                            {
                                // Free-form: floors, roofs and walls stay where the player aims, at any angle.
                                if (FreeForm) { pos = new Vector3(hit.point.x, baseY + 0.002f, hit.point.z); yaw = Mathf.Repeat(ghostYaw, 360f); return true; }
                                // Floors and roofs go on top of a cell or on top of a wall cell, always over the cell centre.
                                pos = bp.Def.IsWallLike ? SnapHorizontalNearPlayer(hit.point, true) : SnapHorizontal(hit.point);
                                pos.y = baseY + 0.002f; yaw = 0f; return true;
                            }
                            if (FreeForm) { pos = new Vector3(hit.point.x, baseY + 0.002f, hit.point.z); yaw = Mathf.Repeat(ghostYaw, 360f); return true; }
                            // Walls, doors and windows snap to the nearest cell edge on top of a foundation or floor.
                            SnapWall(hit.point, baseY + 0.002f, out pos, out yaw);
                            return true;
                        }
                    }
                    else if (bp.Def.IsWallLike && horizontalGhost)
                    {
                        baseY = bp.FloorTopY;
                        if (FreeForm) { pos = new Vector3(hit.point.x, baseY + 0.002f, hit.point.z); yaw = Mathf.Repeat(ghostYaw, 360f); return true; }
                        pos = SnapHorizontalNearPlayer(hit.point, true);
                        pos.y = baseY + 0.002f; yaw = 0f; return true;
                    }
                    continue;
                }
                // Stairs carry a floor or foundation: the slab sits on the next 4 m cell, flat with the landing.
                // Indoor stairs sit on the cell centre, so their upper floor goes on the cell straight ahead.
                var po = hit.collider.GetComponentInParent<PlacedObject>();
                if (po != null && po.Def != null && IsStairs(po.Def.Id) && def.IsHorizontal && def.PieceType != BuildPieceType.Roof)
                {
                    float landingTop = po.transform.position.y + WorldBuilder.StairsTop;
                    Vector3 fwd = po.transform.forward; fwd.y = 0f; fwd.Normalize();
                    Vector3 t = po.Def.Id == "stairs" ? po.transform.TransformPoint(new Vector3(0f, 0f, 1.08f)) + fwd * 2f : po.transform.position + fwd * 2.15f;
                    baseY = landingTop - def.Height;
                    pos = new Vector3(Mathf.Round(t.x / 4f) * 4f, baseY + 0.002f, Mathf.Round(t.z / 4f) * 4f);
                    yaw = 0f; return true;
                }
                if ((hit.collider.gameObject.layer == Layers.Ground || hit.collider.gameObject.layer == Layers.Surface) && hit.normal.y > 0.58f)
                {
                    baseY = hit.point.y - 0.005f;
                    if (FreeForm) { pos = new Vector3(hit.point.x, baseY, hit.point.z); yaw = Mathf.Repeat(ghostYaw, 360f); return true; }
                    if (def.IsHorizontal) { pos = SnapHorizontal(hit.point); pos.y = baseY; yaw = 0f; return true; }
                    return SnapWall(hit.point, baseY, out pos, out yaw);
                }
            }
            return false;
        }

        static Vector3 SnapHorizontal(Vector3 hit)
            => new Vector3(Mathf.Round(hit.x / 4f) * 4f, hit.y, Mathf.Round(hit.z / 4f) * 4f);

        /// <summary>Rounds a yaw to the nearest step measured from a surface's own facing direction.</summary>
        static float SnapYawToSurface(float surfaceYaw, float yaw)
        {
            float step = Input.GetKey(KeyCode.LeftShift) ? 15f : 45f;
            float rel = Mathf.Round(Mathf.DeltaAngle(surfaceYaw, yaw) / step) * step;
            return Mathf.Repeat(surfaceYaw + rel, 360f);
        }

        Vector3 SnapHorizontalNearPlayer(Vector3 hit, bool biasToPlayer)
        {
            if (!biasToPlayer) return SnapHorizontal(hit);
            float bx = Mathf.Floor((hit.x + 2f) / 4f) * 4f, bz = Mathf.Floor((hit.z + 2f) / 4f) * 4f;
            float px = player.transform.position.x, pz = player.transform.position.z;
            float x = (Mathf.Abs(px - bx) <= Mathf.Abs(px - (bx + 4f))) ? bx : bx + 4f;
            float z = (Mathf.Abs(pz - bz) <= Mathf.Abs(pz - (bz + 4f))) ? bz : bz + 4f;
            return new Vector3(x, hit.y, z);
        }

        bool SnapWall(Vector3 hit, float baseY, out Vector3 pos, out float yaw)
        {
            int step = Mathf.RoundToInt(Mathf.Repeat(ghostYaw, 360f) / 90f) % 4;
            yaw = step * 90f;
            if (step % 2 == 0)
            {
                // Yaw 0 / 180: the wall spans along X, so it sits on a cell edge line in Z and on the cell centre line in X.
                float x = Mathf.Round(hit.x / 4f) * 4f;
                float z = (Mathf.Round(hit.z / 4f - 0.5f) + 0.5f) * 4f;
                pos = new Vector3(x, baseY, z);
            }
            else
            {
                // Yaw 90 / 270: the wall spans along Z, so it sits on a cell edge line in X and on the cell centre line in Z.
                float x = (Mathf.Round(hit.x / 4f - 0.5f) + 0.5f) * 4f;
                float z = Mathf.Round(hit.z / 4f) * 4f;
                pos = new Vector3(x, baseY, z);
            }
            return true;
        }

        bool TryShowRedTerrain(Ray ray, out Vector3 pos, out float yaw, bool dummy, PlaceableDef def, out string reason)
        {
            pos = Vector3.zero; yaw = ghostYaw; reason = "Aim at a surface";
            var hits = SortedHits(ray, 13f, Layers.SurfaceMask);
            foreach (var hit in hits)
            {
                var vh = hit.collider.GetComponentInParent<VehicleHome>();
                if (vh != null) { reason = "Structures cannot be placed on or inside a vehicle"; pos = hit.point; yaw = ghostYaw; return true; }
                var bp = hit.collider.GetComponentInParent<BuildingPiece>();
                bool horizontal = def.IsHorizontal;
                if (bp != null)
                {
                    if (bp.Def.IsHorizontal && (horizontal || hit.normal.y > 0.5f))
                    {
                        float baseY = (def.PieceType == BuildPieceType.Foundation) ? hit.point.y : bp.FloorTopY;
                        if (horizontal) { pos = SnapHorizontal(hit.point); pos.y = baseY; yaw = 0; }
                        else SnapWall(hit.point, baseY, out pos, out yaw);
                        return true;
                    }
                    continue;
                }
                else if ((hit.collider.gameObject.layer == Layers.Ground || hit.collider.gameObject.layer == Layers.Surface) && hit.normal.y > 0.5f)
                {
                    if (def.IsHorizontal) { pos = SnapHorizontal(hit.point); yaw = 0; reason = "A roof or floor needs a foundation, wall, floor or flat ground"; return true; }
                    yaw = ghostYaw; return SnapWall(hit.point, hit.point.y, out pos, out yaw);
                }
            }
            return false;
        }

        // ------------------------------------------------------------------------------------
        // Support / stability graph
        // ------------------------------------------------------------------------------------
        struct SNode
        {
            public Vector3 pos; public float baseY, topY; public bool isStatic, horizontal, foundation, wallLike;
        }

        List<SNode> CollectNodes(PlaceableDef? candidateDef, Vector3 candidatePos)
        {
            var nodes = new List<SNode>();
            foreach (var p in staticPieces) if (p != null) nodes.Add(ToNode(p, true));
            foreach (var p in dynamicPieces) if (p != null) nodes.Add(ToNode(p, false));
            // Placed timber stairs hold up the floor or foundation that rests on their landing. They are added
            // after the dynamic pieces so the depth indices for RecomputeAllStability stay correct.
            if (game != null && game.PlacedObjects != null)
            {
                for (int i = 0; i < game.PlacedObjects.Count; i++)
                {
                    var o = game.PlacedObjects[i];
                    if (o == null || o.Def == null || !IsStairs(o.Def.Id)) continue;
                    // The node sits near the top landing so the floor above connects to it.
                    Vector3 snodePos = o.transform.position;
                    if (o.Def.Id == "interior_stairs") snodePos = o.transform.TransformPoint(new Vector3(0f, 0f, 1.35f));
                    else if (o.Def.Id == "spiral_stairs") snodePos = o.transform.TransformPoint(new Vector3(0f, 0f, 1.9f));
                    nodes.Add(new SNode
                    {
                        pos = snodePos, baseY = o.transform.position.y, topY = o.transform.position.y + WorldBuilder.StairsTop,
                        isStatic = false, horizontal = true, foundation = false, wallLike = false
                    });
                }
            }
            if (candidateDef != null)
            {
                nodes.Add(new SNode
                {
                    pos = candidatePos, baseY = candidatePos.y, topY = candidatePos.y + candidateDef.Height,
                    isStatic = false, horizontal = candidateDef.IsHorizontal, foundation = candidateDef.PieceType == BuildPieceType.Foundation,
                    wallLike = candidateDef.IsWallLike
                });
            }
            return nodes;
        }

        static SNode ToNode(BuildingPiece p, bool isStatic)
        {
            // A basement or bunker supports what is built on its floor, 2.95 m under the rim.
            if (p.Def.Excavation > 0f)
            {
                Vector3 fp = p.transform.position; fp.y = p.FloorTopY;
                return new SNode { pos = fp, baseY = fp.y, topY = fp.y, isStatic = isStatic || p.StaticWorld, horizontal = true, foundation = true, wallLike = false };
            }
            return new SNode
            {
                pos = p.transform.position, baseY = p.BaseY, topY = p.TopY, isStatic = isStatic || p.StaticWorld,
                horizontal = p.Def.IsHorizontal, foundation = p.PieceType == BuildPieceType.Foundation, wallLike = p.Def.IsWallLike
            };
        }

        /// <summary>True for the timber stairs and the two indoor stairs (interior stairs and spiral stairs).</summary>
        public static bool IsStairs(string id) => id == "stairs" || id == "interior_stairs" || id == "spiral_stairs";

        /// <summary>Base height for a room at this cell: the same as a room next door on the same level, so joined rooms line up.</summary>
        float AlignedExcavationBase(Vector3 pos)
        {
            for (int i = 0; i < dynamicPieces.Count; i++)
            {
                var p = dynamicPieces[i];
                if (p == null || p.Def == null || p.Def.Excavation <= 0f) continue;
                Vector3 pp = p.transform.position;
                float dx = Mathf.Abs(pp.x - pos.x), dz = Mathf.Abs(pp.z - pos.z);
                bool nextTo = (dx > 3f && dx < 5f && dz < 1f) || (dz > 3f && dz < 5f && dx < 1f);
                if (!nextTo && (dx >= 1f || dz >= 1f)) continue;
                if (Mathf.Abs(pp.y - pos.y) < 1.6f) return pp.y;
            }
            return pos.y;
        }

        /// <summary>Checks that a basement or bunker can be dug at this ground-level cell centre.</summary>
        public bool CanExcavate(Vector3 pos, out string reason)
        {
            reason = "";
            if (game == null || game.World == null) return false;
            float cx = Mathf.Round(pos.x / 4f) * 4f, cz = Mathf.Round(pos.z / 4f) * 4f, g = pos.y - 0.02f;
            if (Mathf.Abs(cx) > 98f || Mathf.Abs(cz) > 98f) { reason = "Too close to the mountain boundary"; return false; }
            if (game.World.HasExcavation(new Vector3(cx, 0f, cz), pos.y - 3f)) { reason = "That cell is already dug on this level. Dig next to it, or aim at the floor of a room to add a lower level."; return false; }
            float hMin = float.MaxValue, hMax = float.MinValue;
            int mask = Layers.GroundBit | Layers.StructureBit | Layers.PlacedBit | Layers.InteractBit;
            for (int sx = -1; sx <= 1; sx++) for (int sz = -1; sz <= 1; sz++)
            {
                float x = cx + sx * 1.9f, z = cz + sz * 1.9f;
                float h = WorldBuilder.HeightAt(x, z);
                if (h < WorldBuilder.WaterLevel + 0.8f) { reason = "A basement cannot be dug this close to the water"; return false; }
                hMin = Mathf.Min(hMin, h); hMax = Mathf.Max(hMax, h);
                if (!Physics.Raycast(new Vector3(x, g + 6f, z), Vector3.down, out RaycastHit hit, 14f, mask, QueryTriggerInteraction.Ignore) || hit.collider.gameObject.name != "GroundMesh")
                { reason = "A basement needs open, flat ground with no road, floor, furniture or tree on the cell"; return false; }
            }
            if (hMax - hMin > 0.6f) { reason = "A basement needs a flat spot"; return false; }
            return true;
        }

        /// <summary>
        /// Checks that a basement or bunker can be dug at this ghost position. At ground level this is CanExcavate. On a lower
        /// level the position sits on the floor of the room above, and the new room goes one storey (2.95 m) under it.
        /// </summary>
        public bool CanDigAt(Vector3 pos, out string reason)
        {
            reason = "";
            if (game == null || game.World == null) return false;
            float cx = Mathf.Round(pos.x / 4f) * 4f, cz = Mathf.Round(pos.z / 4f) * 4f;
            BuildingPiece? column = null;
            for (int i = 0; i < dynamicPieces.Count; i++)
            {
                var p = dynamicPieces[i];
                if (p == null || p.Def == null || p.Def.Excavation <= 0f) continue;
                if (Mathf.Abs(p.transform.position.x - cx) < 0.5f && Mathf.Abs(p.transform.position.z - cz) < 0.5f) { column = p; break; }
            }
            if (column == null) return CanExcavate(pos, out reason);
            if (Mathf.Abs(pos.y - column.FloorTopY) > 1f) { reason = "A room can only be dug one level at a time: aim at the floor of a finished room"; return false; }
            if (game.World.HasExcavation(new Vector3(cx, 0f, cz), pos.y - 3f)) { reason = "A room is already dug on this level"; return false; }
            return true;
        }

        static int[] ComputeDepths(List<SNode> nodes)
        {
            int n = nodes.Count; var adj = new List<int>[n]; for (int i = 0; i < n; i++) adj[i] = new List<int>();
            for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++)
            {
                if (!Connected(nodes[i], nodes[j])) continue;
                adj[i].Add(j); adj[j].Add(i);
            }
            var depth = new int[n]; for (int i = 0; i < n; i++) depth[i] = int.MaxValue;
            var q = new Queue<int>();
            for (int i = 0; i < n; i++)
            {
                float ground = WorldBuilder.HeightAt(nodes[i].pos.x, nodes[i].pos.z);
                bool root = nodes[i].isStatic || nodes[i].foundation || Mathf.Abs(nodes[i].baseY - ground) <= 0.5f;
                if (root) { depth[i] = 0; q.Enqueue(i); }
            }
            while (q.Count > 0)
            {
                int a = q.Dequeue();
                foreach (int b in adj[a]) if (depth[b] == int.MaxValue) { depth[b] = depth[a] + 1; q.Enqueue(b); }
            }
            return depth;
        }

        static bool Connected(SNode a, SNode b)
        {
            float dx = a.pos.x - b.pos.x, dz = a.pos.z - b.pos.z; float dxz = Mathf.Sqrt(dx * dx + dz * dz);
            if (Mathf.Abs(a.baseY - b.baseY) <= 0.22f && dxz <= 4.15f) return true;
            if (Mathf.Abs(a.topY - b.baseY) <= 0.22f && dxz <= 3.15f) return true;
            if (Mathf.Abs(b.topY - a.baseY) <= 0.22f && dxz <= 3.15f) return true;
            return false;
        }

        public bool CanAddStructural(PlaceableDef def, Vector3 pos, float yaw, out float stability, out string reason)
        {
            stability = 0f; reason = "";
            var nodes = CollectNodes(def, pos);
            var depth = ComputeDepths(nodes);
            int idx = nodes.Count - 1;
            if (depth[idx] == int.MaxValue)
            {
                reason = def.PieceType == BuildPieceType.Floor || def.PieceType == BuildPieceType.Roof
                    ? "This floor or roof is not supported. Build walls underneath or beside it."
                    : "This piece is not connected to a foundation or another stable piece.";
                return false;
            }
            stability = Mathf.Clamp(100f - depth[idx] * 18f, 12f, 100f);
            return true;
        }

        void RecomputeAllStability()
        {
            var nodes = CollectNodes(null, Vector3.zero);
            var depth = ComputeDepths(nodes);
            int offset = staticPieces.Count;
            for (int i = 0; i < dynamicPieces.Count; i++)
            {
                int d = depth[offset + i];
                dynamicPieces[i].Stability = d == int.MaxValue ? 0f : Mathf.Clamp(100f - d * 18f, 12f, 100f);
            }
        }

        // ------------------------------------------------------------------------------------
        // Placing
        // ------------------------------------------------------------------------------------
        void TryPlaceGhost()
        {
            if (!GhostHasSurface) { game.Notify("Aim at a surface to place " + CurrentDef!.Name + "."); return; }
            if (!GhostValid) { game.Notify(string.IsNullOrEmpty(GhostReason) ? "Cannot place here." : GhostReason); return; }
            var def = CurrentDef!;
            bool wasMoving = IsMoving; var target = movingObj;

            if (!wasMoving && !game.Inventory.Spend(def.Costs)) { game.Notify("Not enough materials: " + def.CostText()); return; }

            if (wasMoving && target != null)
            {
                VehicleHome? vh = ghostSurfaceVehicle;
                Transform par = vh != null ? vh.transform : game.DynamicPlacedRoot;
                target.transform.SetParent(par, true);
                target.transform.SetPositionAndRotation(ghostPos, ghostRot);
                target.VehicleId = vh != null ? vh.Id : 0;
                target.gameObject.SetActive(true);
                Physics.SyncTransforms();
                game.Notify("Moved " + def.Name + ".");
                float oldYaw = ghostYaw;
                if (ghost != null) Destroy(ghost);
                ghost = null; ghostRenderers = Array.Empty<Renderer>();
                movingObj = null; IsMoving = false; CurrentDef = null; GhostHasSurface = false; GhostValid = false;
                return;
            }

            if (def.IsStructural)
            {
                bool gridPiece = !FreeForm || def.CellSnap || def.Excavation > 0f;
                if (gridPiece && occ.ContainsKey(MakeKey(def.PieceType, ghostPos))) { game.Inventory.Refund(def.Costs, 1f); game.Notify("That space was just occupied."); return; }
                if (!gridPiece && !StructureSpaceFree(def, ghostPos, ghostYaw)) { game.Inventory.Refund(def.Costs, 1f); game.Notify("Space is blocked here. Rotate the piece or aim at open ground."); return; }
                float stability = 100f;
                if (!CanAddStructural(def, ghostPos, ghostYaw, out stability, out string why)) { game.Inventory.Refund(def.Costs, 1f); game.Notify(why); return; }
                var piece = VisualFactory.CreateStructureVisual(def, ghostPos, ghostYaw, game.DynamicStructureRoot, false);
                piece.Stability = stability;
                occ[piece.OccKey] = piece; dynamicPieces.Add(piece);
                if (def.Excavation > 0f)
                {
                    if (!game.World.AddExcavation(ghostPos, 2f, ghostPos.y - def.Excavation))
                    {
                        dynamicPieces.Remove(piece); occ.Remove(piece.OccKey); Destroy(piece.gameObject);
                        game.Inventory.Refund(def.Costs, 1f); game.Notify("That pit could not be dug here."); return;
                    }
                    RefreshUndergroundLayout();
                }
                RecomputeAllStability();
                game.Notify(def.Excavation > 0f ? $"Placed {def.Name}. Walk down the stairs inside. Stability {Mathf.RoundToInt(stability)}%." : $"Placed {def.Name}. Stability {Mathf.RoundToInt(stability)}%.");
            }
            else if (def.IsVehicle)
            {
                int id = game.NextVehicleId++;
                var vh = VehicleFactory.Create(def, ghostPos, ghostYaw, game.DynamicVehicleRoot, id, false);
                game.RegisterVehicle(vh, true);
                VehicleHome? _ = vh;
                Physics.SyncTransforms();
                game.Notify($"Parked {def.Name}. Aim at it and press [E] to drive. Enter at the rear door.");
                CancelPlacement(true);
                return;
            }
            else
            {
                VehicleHome? vh = ghostSurfaceVehicle;
                Transform par = vh != null ? vh.transform : game.DynamicPlacedRoot;
                int vid = vh != null ? vh.Id : 0;
                var obj = VisualFactory.SpawnPlaced(def, ghostPos, ghostRot, par, false, vid);
                game.RegisterPlaced(obj);
                game.Notify("Placed " + def.Name + ".");
            }

            // Make new colliders visible to physics queries at once (aiming, footprint checks, driving).
            Physics.SyncTransforms();
            if (!game.Inventory.CanAfford(def.Costs) || def.IsVehicle) { game.Notify("Placement finished for " + def.Name + "."); CancelPlacement(true); }
        }

        /// <summary>Removes the aimed piece: your own walls, windows, doors, floors, roofs or foundation, or any furniture you placed.</summary>
        public void TryRemoveAimedPiece()
        {
            Camera cam = player.Cam; Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            var hits = SortedHits(ray, 8f, Layers.InteractMask);
            foreach (var hit in hits)
            {
                var bp = hit.collider.GetComponentInParent<BuildingPiece>();
                if (bp != null)
                {
                    if (bp.StaticWorld) { game.Notify("Abandoned settlement parts cannot be removed with [X]. Hit them with a weapon to break them apart."); return; }
                    RemovePiece(bp, 0.5f);
                    return;
                }
                var po = hit.collider.GetComponentInParent<PlacedObject>();
                if (po != null)
                {
                    if (po.IsStaticWorld) { game.Notify("That furniture is fixed in place."); return; }
                    game.RemovePlacedObject(po, 0.5f);
                    return;
                }
            }
            game.Notify("Aim at one of your own pieces or items to remove it.");
        }

        public bool RemovePiece(BuildingPiece piece, float refundFactor)
        {
            if (piece == null || piece.StaticWorld) return false;
            dynamicPieces.Remove(piece);
            if (occ.TryGetValue(piece.OccKey, out var cur) && cur == piece) occ.Remove(piece.OccKey);
            if (piece.Def.Excavation > 0f && game.World != null) game.World.RemoveExcavation(piece.transform.position, piece.BaseY - piece.Def.Excavation);
            game.Inventory.Refund(piece.Def.Costs, refundFactor);
            string name = piece.Def.Name;
            Destroy(piece.gameObject);
            int collapsed = CollapseUnsupported();
            RefreshUndergroundLayout();
            RecomputeAllStability();
            game.Notify(collapsed > 0 ? $"Removed {name}. {collapsed} unsupported piece(s) collapsed." : $"Removed {name}. Refunded 50%.");
            return true;
        }

        /// <summary>Material of the debris when a building piece breaks.</summary>
        static Material PieceDebris(BuildingPiece piece)
        {
            switch (piece.PieceType)
            {
                case BuildPieceType.Foundation: return AssetLibrary.Concrete;
                case BuildPieceType.Floor: return AssetLibrary.WoodFloor;
                case BuildPieceType.Roof: return AssetLibrary.Roof;
                case BuildPieceType.Window: return AssetLibrary.Glass;
                default: return AssetLibrary.WoodTrim;
            }
        }

        /// <summary>
        /// Hurts any building piece (yours or one in the abandoned hamlet and camp). Three melee hits,
        /// six bullets or one fast vehicle ram break it apart. Returns true when this hit breaks it.
        /// </summary>
        public bool DamagePiece(BuildingPiece piece, float hits, Vector3 from)
        {
            if (piece == null || piece.Broken) return false;
            piece.Health = Mathf.Max(0f, piece.Health - Mathf.Max(0.1f, hits));
            AssetLibrary.EnsureReady();
            DebrisFx.Burst(piece.transform.position + Vector3.up * Mathf.Min(1.2f, piece.Def.Height * 0.45f), PieceDebris(piece), 6, 0.1f, 1.8f);
            if (piece.Health > 0.001f)
            {
                int left = Mathf.CeilToInt(piece.Health - 0.001f);
                if (game != null) game.Notify(piece.Def.Name + " cracked. " + left + " more hit" + (left == 1 ? "" : "s") + " to break it.", 2.6f);
                return false;
            }
            BreakPiece(piece);
            return true;
        }

        void BreakPiece(BuildingPiece piece)
        {
            if (piece == null) return;
            piece.Broken = true; piece.Health = 0f;
            string name = piece.Def.Name;
            Vector3 at = piece.transform.position + Vector3.up * Mathf.Min(1.2f, piece.Def.Height * 0.45f);
            AssetLibrary.EnsureReady();
            DebrisFx.Burst(at, PieceDebris(piece), 18, 0.16f, 3f);
            if (piece.StaticWorld)
            {
                // Village and camp pieces stay in the world list (marked broken) so the save can record them.
                if (staticPieces.Contains(piece)) staticPieces.Remove(piece);
                if (occ.TryGetValue(piece.OccKey, out var curS) && curS == piece) occ.Remove(piece.OccKey);
                piece.gameObject.SetActive(false);
                int fell = CollapseUnsupported();
                RecomputeAllStability();
                if (game != null) game.Notify(fell > 0 ? $"Broke the {name} down. {fell} unsupported piece(s) collapsed." : $"Broke the {name} down.");
                return;
            }
            dynamicPieces.Remove(piece);
            if (occ.TryGetValue(piece.OccKey, out var cur) && cur == piece) occ.Remove(piece.OccKey);
            if (piece.Def.Excavation > 0f && game != null && game.World != null) game.World.RemoveExcavation(piece.transform.position, piece.BaseY - piece.Def.Excavation);
            Destroy(piece.gameObject);
            int collapsed = CollapseUnsupported();
            if (game != null) RefreshUndergroundLayout();
            RecomputeAllStability();
            if (game != null) game.Notify(collapsed > 0 ? $"Broke the {name} down. {collapsed} unsupported piece(s) collapsed." : $"Broke the {name} down.");
        }

        /// <summary>Marks a static world piece broken or whole again (save load, new game).</summary>
        public void SetStaticBroken(BuildingPiece piece, bool broken)
        {
            if (piece == null || !piece.StaticWorld) return;
            piece.Broken = broken;
            piece.Health = broken ? 0f : piece.MaxHealth;
            piece.gameObject.SetActive(!broken);
            if (broken)
            {
                if (staticPieces.Contains(piece)) staticPieces.Remove(piece);
                if (occ.TryGetValue(piece.OccKey, out var cur) && cur == piece) occ.Remove(piece.OccKey);
            }
            else
            {
                if (!staticPieces.Contains(piece)) staticPieces.Add(piece);
                occ[piece.OccKey] = piece;
            }
        }

        /// <summary>Puts every broken village or camp piece back (new game).</summary>
        public void RestoreStaticPieces()
        {
            if (game == null || game.World == null) return;
            foreach (var p in game.World.StaticPieces) if (p != null && p.Broken) SetStaticBroken(p, false);
            RecomputeAllStability();
        }

        int CollapseUnsupported()
        {
            if (dynamicPieces.Count == 0) return 0;
            var nodes = CollectNodes(null, Vector3.zero);
            var depth = ComputeDepths(nodes);
            int offset = staticPieces.Count; var collapse = new List<BuildingPiece>();
            for (int i = 0; i < dynamicPieces.Count; i++) if (depth[offset + i] == int.MaxValue) collapse.Add(dynamicPieces[i]);
            foreach (var p in collapse)
            {
                dynamicPieces.Remove(p);
                if (occ.TryGetValue(p.OccKey, out var cur) && cur == p) occ.Remove(p.OccKey);
                game.Inventory.Refund(p.Def.Costs, 0.25f);
                Destroy(p.gameObject);
            }
            return collapse.Count;
        }

        // ------------------------------------------------------------------------------------
        // Dig layouts: connected rooms, one staircase per group, floor openings for lower levels
        // ------------------------------------------------------------------------------------
        /// <summary>
        /// Works out the free dig layout of all basements and bunkers and rebuilds their models. Rooms next to each other
        /// on a level open the shared wall. Each connected group on a level has one staircase, in the cell with the lowest x
        /// then the lowest z. A room above another room gets a floor hole on the strip where the lower room has its stairs,
        /// and its own stairs move to the other strip. Only the top room of a cell keeps the rim caps, roof and terrain hole.
        /// </summary>
        void RefreshUndergroundLayout()
        {
            if (game == null || game.World == null) return;
            var rooms = new List<BuildingPiece>();
            for (int i = 0; i < dynamicPieces.Count; i++) if (dynamicPieces[i] != null && dynamicPieces[i].Def != null && dynamicPieces[i].Def.Excavation > 0f) rooms.Add(dynamicPieces[i]);
            for (int i = 0; i < staticPieces.Count; i++) if (staticPieces[i] != null && staticPieces[i].Def != null && staticPieces[i].Def.Excavation > 0f) rooms.Add(staticPieces[i]);
            int n = rooms.Count;
            if (n == 0) return;
            const float levelStep = 2.95f;
            var above = new BuildingPiece?[n]; var below = new BuildingPiece?[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 pi = rooms[i].transform.position;
                for (int j = 0; j < n; j++)
                {
                    if (i == j) continue;
                    Vector3 pj = rooms[j].transform.position;
                    if (Mathf.Abs(pj.x - pi.x) > 0.6f || Mathf.Abs(pj.z - pi.z) > 0.6f) continue;
                    float dy = pj.y - pi.y;
                    if (dy > 0f && Mathf.Abs(dy - levelStep) < 0.6f) above[i] = rooms[j];
                    else if (dy < 0f && Mathf.Abs(dy + levelStep) < 0.6f) below[i] = rooms[j];
                }
                rooms[i].UnderOpenN = rooms[i].UnderOpenE = rooms[i].UnderOpenS = rooms[i].UnderOpenW = false;
                rooms[i].UnderStairs = false; rooms[i].UnderStairsEast = false; rooms[i].UnderHole = 0; rooms[i].UnderTop = above[i] == null;
            }
            // Open the shared walls between rooms next to each other on the same level.
            for (int i = 0; i < n; i++)
            {
                Vector3 pi = rooms[i].transform.position;
                for (int j = i + 1; j < n; j++)
                {
                    Vector3 pj = rooms[j].transform.position;
                    if (Mathf.Abs(pj.y - pi.y) > 0.6f) continue;
                    float dx = pj.x - pi.x, dz = pj.z - pi.z;
                    if (Mathf.Abs(dz) < 0.6f && Mathf.Abs(Mathf.Abs(dx) - 4f) < 0.6f)
                    {
                        if (dx > 0f) { rooms[i].UnderOpenE = true; rooms[j].UnderOpenW = true; }
                        else { rooms[i].UnderOpenW = true; rooms[j].UnderOpenE = true; }
                    }
                    else if (Mathf.Abs(dx) < 0.6f && Mathf.Abs(Mathf.Abs(dz) - 4f) < 0.6f)
                    {
                        if (dz > 0f) { rooms[i].UnderOpenN = true; rooms[j].UnderOpenS = true; }
                        else { rooms[i].UnderOpenS = true; rooms[j].UnderOpenN = true; }
                    }
                }
            }
            // One staircase per connected group on a level: the cell with the lowest x, then the lowest z.
            var group = new int[n]; for (int i = 0; i < n; i++) group[i] = -1;
            var members = new List<int>(); var stack = new Stack<int>();
            for (int i = 0; i < n; i++)
            {
                if (group[i] >= 0) continue;
                members.Clear(); stack.Clear(); stack.Push(i); group[i] = i;
                while (stack.Count > 0)
                {
                    int k = stack.Pop(); members.Add(k);
                    Vector3 pk = rooms[k].transform.position;
                    for (int m = 0; m < n; m++)
                    {
                        if (group[m] >= 0) continue;
                        Vector3 pm = rooms[m].transform.position;
                        if (Mathf.Abs(pm.y - pk.y) > 0.6f) continue;
                        float dx = Mathf.Abs(pm.x - pk.x), dz = Mathf.Abs(pm.z - pk.z);
                        bool touch = (Mathf.Abs(dz) < 0.6f && Mathf.Abs(dx - 4f) < 0.6f) || (Mathf.Abs(dx) < 0.6f && Mathf.Abs(dz - 4f) < 0.6f);
                        if (!touch) continue;
                        group[m] = i; stack.Push(m);
                    }
                }
                int entry = members[0];
                for (int m = 1; m < members.Count; m++)
                {
                    Vector3 pe = rooms[entry].transform.position, pm = rooms[members[m]].transform.position;
                    if (pm.x < pe.x - 0.01f || (Mathf.Abs(pm.x - pe.x) <= 0.01f && pm.z < pe.z - 0.01f)) entry = members[m];
                }
                rooms[entry].UnderStairs = true;
            }
            // From the deepest level up: a floor hole where the room below has its stairs, and the room's own stairs on the other strip.
            var order = new List<int>(); for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((a, b) => rooms[a].transform.position.y.CompareTo(rooms[b].transform.position.y));
            for (int k = 0; k < order.Count; k++)
            {
                int i = order[k];
                var lo = below[i];
                rooms[i].UnderHole = lo != null && lo.UnderStairs ? (lo.UnderStairsEast ? 1 : -1) : 0;
                rooms[i].UnderStairsEast = rooms[i].UnderStairs && rooms[i].UnderHole == -1;
            }
            for (int i = 0; i < n; i++) rooms[i].RebuildUndergroundVisual();
        }

        // ------------------------------------------------------------------------------------
        // Direct APIs (save loading and automated checks)
        // ------------------------------------------------------------------------------------
        public BuildingPiece? PlaceLoadedStructure(PlaceableDef def, Vector3 pos, float yaw)
        {
            if (def == null || !def.IsStructural) return null;
            string key = MakeKey(def.PieceType, pos);
            if (occ.ContainsKey(key)) return null;
            var piece = VisualFactory.CreateStructureVisual(def, pos, yaw, game.DynamicStructureRoot, false);
            occ[piece.OccKey] = piece; dynamicPieces.Add(piece);
            if (def.Excavation > 0f && game.World != null) game.World.AddExcavation(pos, 2f, pos.y - def.Excavation);
            return piece;
        }

        public void FinishLoadingStructures()
        {
            RefreshUndergroundLayout();
            RecomputeAllStability();
        }

        /// <summary>Direct placement, used by the automated self-test and save loading.</summary>
        public GameObject? PlaceDirect(string defId, Vector3 pos, float yaw, bool consumeCosts = false, int vehicleId = 0, bool requireSupport = true, float? forcedY = null)
        {
            var def = PlaceableCatalog.Get(defId); if (def == null) return null;
            if (def.IsStructural)
            {
                if (def.Excavation > 0f)
                {
                    // Rooms snap to the 4 m cell, line up with the room next door, and stack on the room above when dug deeper.
                    float gx = Mathf.Round(pos.x / 4f) * 4f, gz = Mathf.Round(pos.z / 4f) * 4f;
                    pos = new Vector3(gx, AlignedExcavationBase(new Vector3(gx, pos.y, gz)), gz);
                }
                if (occ.ContainsKey(MakeKey(def.PieceType, pos))) return null;
                if (requireSupport && def.PieceType != BuildPieceType.Foundation && !CanAddStructural(def, pos, yaw, out _, out _)) return null;
                if (consumeCosts && !game.Inventory.Spend(def.Costs)) return null;
                var piece = VisualFactory.CreateStructureVisual(def, pos, yaw, game.DynamicStructureRoot, false);
                occ[piece.OccKey] = piece; dynamicPieces.Add(piece);
                if (def.Excavation > 0f && game.World != null) game.World.AddExcavation(pos, 2f, pos.y - def.Excavation);
                if (def.Excavation > 0f) RefreshUndergroundLayout();
                RecomputeAllStability();
                return piece.gameObject;
            }
            if (def.IsVehicle)
            {
                if (consumeCosts && !game.Inventory.Spend(def.Costs)) return null;
                int id = game.NextVehicleId++;
                var vh = VehicleFactory.Create(def, pos, yaw, game.DynamicVehicleRoot, id, false);
                game.RegisterVehicle(vh, true);
                return vh.gameObject;
            }
            if (consumeCosts && !game.Inventory.Spend(def.Costs)) return null;
            Transform par = game.DynamicPlacedRoot; int vid = 0;
            if (vehicleId != 0)
            {
                var vh = game.FindVehicle(vehicleId);
                if (vh != null) { par = vh.transform; vid = vehicleId; }
            }
            var obj = VisualFactory.SpawnPlaced(def, pos, Quaternion.Euler(0, yaw, 0), par, false, vid);
            game.RegisterPlaced(obj);
            return obj.gameObject;
        }
    }
}
