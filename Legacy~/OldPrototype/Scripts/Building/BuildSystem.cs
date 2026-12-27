using UnityEngine;

namespace Vanlife
{
    public class BuiltPiece : MonoBehaviour
    {
        public int type;
    }

    public class BuildSystem : MonoBehaviour
    {
        public bool active;
        public int pieceType = 0;
        public static readonly string[] PieceNames = { "Wall", "Floor", "Roof" };
        public static readonly ItemId[] PieceKits = { ItemId.WallKit, ItemId.FloorKit, ItemId.RoofKit };
        public static readonly Vector3[] PieceSizes = { new Vector3(2f, 2.5f, 0.2f), new Vector3(2f, 0.15f, 2f), new Vector3(2.2f, 0.15f, 2.2f) };
        public static readonly Color[] PieceColors = { new Color(0.62f, 0.5f, 0.36f), new Color(0.45f, 0.35f, 0.25f), new Color(0.38f, 0.28f, 0.2f) };
        public float grid = 2f;
        GameObject ghost;
        int ghostType = -1;
        bool canPlace;
        float yaw;

        public void Toggle()
        {
            active = !active;
            if (!active && ghost != null) ghost.SetActive(false);
            if (Game.I != null && Game.I.ui != null)
                Game.I.ui.Message(active ? "Build mode: LMB place, R rotate, mouse wheel change piece, B exit." : "Build mode off.");
        }

        void UpdateGhost()
        {
            if (ghostType != pieceType)
            {
                if (ghost != null) Destroy(ghost);
                ghost = null;
                ghostType = pieceType;
            }
            if (ghost == null)
            {
                ghost = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ghost.name = "BuildGhost";
                Destroy(ghost.GetComponent<Collider>());
                ghost.layer = 2;
                var r = ghost.GetComponent<Renderer>();
                r.sharedMaterial = Mats.Transparent(new Color(0.35f, 0.9f, 0.45f, 0.45f));
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ghost.transform.localScale = PieceSizes[pieceType];
            }
        }

        void Update()
        {
            if (!active) return;
            var g = Game.I;
            if (g == null || g.player == null || g.player.cam == null) return;
            if (g.ui.AnyOpen || g.dead)
            {
                if (ghost != null) ghost.SetActive(false);
                return;
            }
            if (Input.GetKeyDown(KeyCode.R)) yaw = (yaw + 90f) % 360f;
            float sc = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(sc) > 0.01f)
            {
                pieceType = (pieceType + (sc > 0f ? 1 : 2)) % 3;
                g.ui.Message("Piece: " + PieceNames[pieceType] + " (" + Items.Name(PieceKits[pieceType]) + ")");
            }
            UpdateGhost();

            Camera cam = g.player.cam;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit hit;
            bool hitOk = Physics.Raycast(ray, out hit, 14f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            Vector3 pos = Vector3.zero;
            if (hitOk)
            {
                Vector3 size = PieceSizes[pieceType];
                float x = Mathf.Round(hit.point.x / grid) * grid;
                float z = Mathf.Round(hit.point.z / grid) * grid;
                if (pieceType == 0)
                {
                    float baseY = hit.normal.y > 0.6f ? hit.point.y : Mathf.Floor(hit.point.y / 1.25f) * 1.25f;
                    pos = new Vector3(x, baseY + size.y * 0.5f, z);
                }
                else
                {
                    pos = new Vector3(x, Mathf.Round(hit.point.y / 0.25f) * 0.25f + size.y * 0.5f, z);
                }
                canPlace = g.inventory.Has(PieceKits[pieceType], 1);
                ghost.SetActive(true);
                ghost.transform.position = pos;
                ghost.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                var r = ghost.GetComponent<Renderer>();
                r.sharedMaterial = Mats.Transparent(canPlace ? new Color(0.35f, 0.9f, 0.45f, 0.45f) : new Color(0.9f, 0.3f, 0.3f, 0.45f));
            }
            else
            {
                ghost.SetActive(false);
            }

            if (hitOk && Input.GetMouseButtonDown(0)) Place(pos, yaw);
        }

        void Place(Vector3 pos, float yawDeg)
        {
            var inv = Game.I.inventory;
            ItemId kit = PieceKits[pieceType];
            if (!inv.Remove(kit, 1))
            {
                Game.I.ui.Message("You need a " + Items.Name(kit) + ". Craft kits at C (Wood).");
                return;
            }
            int type = pieceType;
            CreatePiece(type, pos, yawDeg);
            Game.I.ui.Message("Built " + PieceNames[type] + ".");
            Game.I.ui.RefreshAll();
        }

        public BuiltPiece CreatePiece(int type, Vector3 pos, float yawDeg)
        {
            GameObject go = Make.Box("Built" + PieceNames[type], null, pos, PieceSizes[type], PieceColors[type], 0f, 0.15f);
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            var bp = go.AddComponent<BuiltPiece>();
            bp.type = type;
            if (Game.I != null) Game.I.builtPieces.Add(bp);
            return bp;
        }
    }
}
