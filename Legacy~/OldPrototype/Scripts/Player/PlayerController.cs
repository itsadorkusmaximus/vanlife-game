using UnityEngine;

namespace Vanlife
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public Camera cam;
        public float walkSpeed = 4.2f, runSpeed = 7.0f, jumpSpeed = 5.4f, gravity = -20f;
        public bool driving;
        public VanController van;
        public IInteractable focus;
        public bool sprinting;
        float yaw, pitch, lookYaw;
        float vy;
        CharacterController cc;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
        }

        public void Setup(Camera c, float startYaw)
        {
            cam = c;
            yaw = startYaw;
            pitch = 5f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public void SetYaw(float y)
        {
            yaw = y; lookYaw = 0f; pitch = 5f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public void Teleport(Vector3 pos, float newYaw)
        {
            bool was = cc.enabled;
            cc.enabled = false;
            transform.position = pos;
            cc.enabled = was;
            SetYaw(newYaw);
        }

        public void EnterVan(VanController v)
        {
            van = v;
            driving = true;
            v.SetDriver(this);
            cc.enabled = false;
            lookYaw = 0f;
            pitch = 8f;
            Game.I.ui.Message("WASD drive, Space handbrake, E exit.");
        }

        public void ExitVan()
        {
            if (!driving || van == null) return;
            driving = false;
            van.SetDriver(null);
            Vector3 exit = van.transform.position - van.transform.right * 2.3f + Vector3.up * 0.5f;
            exit.y = Mathf.Max(van.transform.position.y + 0.5f, WorldData.Height(exit.x, exit.z) + 0.3f);
            transform.position = exit;
            cc.enabled = true;
            cc.Move(Vector3.zero);
            vy = 0f;
            yaw = van.transform.eulerAngles.y;
            pitch = 5f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cam.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Update()
        {
            if (Game.I == null || cam == null) return;
            if (Game.I.dead) { focus = null; return; }
            bool ui = Game.I.ui.AnyOpen;
            float mx = Input.GetAxisRaw("Mouse X") * 2.2f;
            float my = Input.GetAxisRaw("Mouse Y") * 2.2f;

            if (!ui)
            {
                if (driving) lookYaw += mx; else yaw += mx;
                pitch = Mathf.Clamp(pitch - my, driving ? -35f : -80f, driving ? 30f : 80f);
                HandleKeys();
            }

            if (driving)
            {
                if (van == null) { driving = false; return; }
                transform.position = van.CameraMount;
                transform.rotation = Quaternion.Euler(0f, van.transform.eulerAngles.y + lookYaw, 0f);
                cam.transform.localPosition = Vector3.zero;
                cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                focus = null;
                if (!ui && Input.GetKeyDown(KeyCode.E)) ExitVan();
                return;
            }

            // On foot
            float h = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            float v = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            bool run = Input.GetKey(KeyCode.LeftShift) && !Game.I.survival.Exhausted;
            float speed = run ? runSpeed : walkSpeed;
            Vector3 move = transform.right * h + transform.forward * v;
            if (move.sqrMagnitude > 1f) move.Normalize();
            if (cc.isGrounded)
            {
                if (vy < 0f) vy = -2f;
                if (!ui && Input.GetKeyDown(KeyCode.Space)) vy = jumpSpeed;
            }
            vy += gravity * Time.deltaTime;
            if (!ui) cc.Move((move * speed + Vector3.up * vy) * Time.deltaTime);
            sprinting = run && cc.isGrounded && move.sqrMagnitude > 0.1f && !ui;
            if (ui) sprinting = false;

            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cam.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            Vector3 p = transform.position;
            float flat = Mathf.Sqrt(p.x * p.x + p.z * p.z);
            if (p.y < -30f || flat > 288f)
            {
                if (flat > 288f) { p.x *= 288f / flat; p.z *= 288f / flat; }
                p.y = WorldData.Height(p.x, p.z) + 0.6f;
                cc.enabled = false;
                transform.position = p;
                cc.enabled = true;
                vy = 0f;
            }

            UpdateFocus();
            if (!ui && Input.GetKeyDown(KeyCode.E) && focus != null)
            {
                string prompt = focus.Prompt;
                if (!string.IsNullOrEmpty(prompt)) focus.Interact(this);
            }
        }

        void UpdateFocus()
        {
            focus = null;
            if (Game.I.ui != null && Game.I.ui.AnyOpen) return;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, 4.0f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                var it = hit.collider.GetComponentInParent<IInteractable>();
                if (it != null && !string.IsNullOrEmpty(it.Prompt)) focus = it;
            }
        }

        void HandleKeys()
        {
            var g = Game.I;
            if (Input.GetKeyDown(KeyCode.F1)) g.ui.ToggleHelp();
            if (Input.GetKeyDown(KeyCode.Tab)) g.ui.ToggleInventory();
            if (Input.GetKeyDown(KeyCode.C)) g.ui.ToggleCraft();
            if (Input.GetKeyDown(KeyCode.V))
            {
                if (driving) g.ui.Message("Exit the van first.");
                else if (g.van != null && (transform.position - g.van.transform.position).sqrMagnitude < 64f) g.ui.ToggleVan();
                else g.ui.Message("Go close to your van to open the workshop (V).");
            }
            if (Input.GetKeyDown(KeyCode.B))
            {
                if (driving) g.ui.Message("Exit the van first.");
                else g.build.Toggle();
            }
            if (Input.GetKeyDown(KeyCode.F5)) g.Save();
            if (Input.GetKeyDown(KeyCode.F9)) g.Load();
        }
    }
}
