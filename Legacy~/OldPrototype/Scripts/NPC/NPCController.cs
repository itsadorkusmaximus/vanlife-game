using UnityEngine;

namespace Vanlife
{
    public class NPCController : MonoBehaviour, IInteractable
    {
        public string npcName = "Traveler";
        public string[] lines;
        public Vector3 home;
        public float wanderRadius = 10f;
        int lineIndex;
        CharacterController cc;
        Vector3 target;
        float waitTimer;
        float speed = 1.45f;

        public string Prompt { get { return "Talk to " + npcName; } }

        public void Interact(PlayerController player)
        {
            if (lines == null || lines.Length == 0) return;
            Game.I.ui.ShowDialog(npcName, lines[lineIndex % lines.Length]);
            lineIndex++;
        }

        void Start()
        {
            cc = GetComponent<CharacterController>();
            if (home == Vector3.zero) home = transform.position;
            PickTarget();
        }

        void PickTarget()
        {
            for (int i = 0; i < 14; i++)
            {
                Vector2 r = Random.insideUnitCircle * wanderRadius;
                float x = home.x + r.x, z = home.y + r.y;
                if (Mathf.Abs(x) < 265f && Mathf.Abs(z) < 265f && WorldData.DistToLake(x, z) > 42f && WorldData.DistToRoad(x, z) > 2.5f)
                {
                    target = new Vector3(x, 0f, z);
                    return;
                }
            }
            target = home;
        }

        void Update()
        {
            if (cc == null || !cc.enabled || Game.I == null) return;
            var player = Game.I.player;
            Vector3 pos = transform.position;
            if (player != null)
            {
                Vector3 toPlayer = player.transform.position - pos;
                toPlayer.y = 0f;
                if (toPlayer.magnitude < 3.4f)
                {
                    if (toPlayer.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer.normalized), Time.deltaTime * 4f);
                    waitTimer = 1.5f;
                    return;
                }
            }
            if (waitTimer > 0f) { waitTimer -= Time.deltaTime; return; }
            Vector3 dir = target - pos;
            dir.y = 0f;
            if (dir.magnitude < 0.6f) { PickTarget(); waitTimer = Random.Range(1f, 4f); return; }
            dir.Normalize();
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 3f);
            cc.Move((dir * speed + Vector3.down * 3f) * Time.deltaTime);
        }

        public static NPCController Create(Transform parent, string name, Vector3 pos, string[] lines, float wander = 10f)
        {
            var go = new GameObject("NPC_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0f, 0.9f, 0f); cc.slopeLimit = 45f; cc.stepOffset = 0.35f;
            var npc = go.AddComponent<NPCController>();
            npc.npcName = name; npc.lines = lines; npc.home = pos; npc.wanderRadius = wander;

            Color skin = new Color(0.8f, 0.62f, 0.5f);
            Color shirt = Color.HSVToRGB(Random.value, 0.45f, 0.6f);
            Color pants = new Color(0.22f, 0.24f, 0.3f);
            Color hairC = new Color(0.15f, 0.11f, 0.08f);
            Make.Prim(PrimitiveType.Capsule, "Torso", go.transform, new Vector3(0f, 1.0f, 0f), new Vector3(0.52f, 0.62f, 0.42f), shirt, 0f, 0.1f);
            Make.Ball("Head", go.transform, new Vector3(0f, 1.68f, 0f), new Vector3(0.36f, 0.4f, 0.36f), skin, 0f, 0.2f);
            Make.Ball("Hair", go.transform, new Vector3(0f, 1.8f, -0.03f), new Vector3(0.38f, 0.24f, 0.38f), hairC, 0f, 0.1f);
            Make.Box("LegL", go.transform, new Vector3(-0.13f, 0.38f, 0f), new Vector3(0.18f, 0.76f, 0.2f), pants, 0f, 0.1f);
            Make.Box("LegR", go.transform, new Vector3(0.13f, 0.38f, 0f), new Vector3(0.18f, 0.76f, 0.2f), pants, 0f, 0.1f);
            Make.Box("ArmL", go.transform, new Vector3(-0.35f, 1.08f, 0f), new Vector3(0.12f, 0.6f, 0.14f), shirt, 0f, 0.1f);
            Make.Box("ArmR", go.transform, new Vector3(0.35f, 1.08f, 0f), new Vector3(0.12f, 0.6f, 0.14f), shirt, 0f, 0.1f);

            foreach (Transform c in go.transform) Make.NoRay(c.gameObject);
            Make.StripChildColliders(go);
            return npc;
        }
    }
}
