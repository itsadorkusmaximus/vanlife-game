using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    public enum VanPart { Engine = 0, Battery = 1, Tires = 2, Radiator = 3 }

    public class VanController : MonoBehaviour
    {
        public bool[] installed = new bool[4];
        public float[] condition = new float[4];
        public float fuel = 10f;
        public float coolant = 30f;
        public float heat = 70f;
        public const float Tank = 46f;
        public bool stalled;
        public bool hasBed, hasKitchen;
        public Inventory storage;
        public PlayerController driver;
        public Rigidbody rb;
        WheelCollider[] wheels = new WheelCollider[4];
        Transform[] wheelVis = new Transform[4];
        readonly List<Light> headLights = new List<Light>();
        readonly Vector3 cameraMountLocal = new Vector3(0f, 2.62f, 0.35f);

        public static readonly string[] PartNames = { "Engine", "Battery", "Tires", "Radiator" };

        public Vector3 CameraMount { get { return transform.TransformPoint(cameraMountLocal); } }
        public float SpeedKmh { get { return rb != null ? rb.velocity.magnitude * 3.6f : 0f; } }

        public bool Ready
        {
            get
            {
                for (int i = 0; i < 4; i++) if (!installed[i] || condition[i] <= 0f) return false;
                return true;
            }
        }
        public bool CanDrive { get { return Ready; } }

        public static ItemId PartItem(int p)
        {
            switch (p)
            {
                case 0: return ItemId.EnginePart;
                case 1: return ItemId.Battery;
                case 2: return ItemId.Tire;
                default: return ItemId.Radiator;
            }
        }

        public static VanController Create(Vector3 pos, float yaw)
        {
            var go = new GameObject("Van");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 2100f;
            rb.drag = 0.02f;
            rb.angularDrag = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.3f, 0f);
            bc.size = new Vector3(2.05f, 2.3f, 4.95f);
            var van = go.AddComponent<VanController>();
            van.Setup();
            return van;
        }

        void Setup()
        {
            rb = GetComponent<Rigidbody>();
            rb.centerOfMass = new Vector3(0f, 0.75f, 0.05f);
            storage = new Inventory(24);
            BuildVisual();
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float sx = (i % 2 == 0) ? -0.93f : 0.93f;
                float sz = front ? 1.5f : -1.5f;
                var wg = new GameObject("Wheel" + i);
                wg.transform.SetParent(transform, false);
                wg.transform.localPosition = new Vector3(sx, 0.5f, sz);
                var wc = wg.AddComponent<WheelCollider>();
                wc.radius = 0.42f;
                wc.suspensionDistance = 0.2f;
                wc.mass = 40f;
                wc.wheelDampingRate = 1.0f;
                var sus = wc.suspension;
                sus.spring = 42000f;
                sus.damper = 4200f;
                sus.targetPosition = 0.5f;
                sus.distance = 0.2f;
                wc.ConfigureVehicleSubsteps(5f, 12, 15);
                var f = wc.forwardFriction;
                f.stiffness = 1.5f; f.extremumSlip = 0.4f; f.extremumValue = 1f; f.asymptoteSlip = 0.8f; f.asymptoteValue = 0.75f;
                wc.forwardFriction = f;
                var s = wc.sidewaysFriction;
                s.stiffness = 1.6f; s.extremumSlip = 0.25f; s.extremumValue = 1f; s.asymptoteSlip = 0.5f; s.asymptoteValue = 0.8f;
                wc.sidewaysFriction = s;
                wheels[i] = wc;

                var vis = Make.Cyl("WheelVis" + i, null, Vector3.zero, 0.42f, 0.3f, new Color(0.07f, 0.07f, 0.08f), 0f, 0.05f);
                vis.transform.SetParent(transform, false);
                var hub = Make.Cyl("Hub", vis.transform, Vector3.zero, 1f, 1f, new Color(0.6f, 0.62f, 0.65f), 0.6f, 0.5f);
                hub.transform.localScale = new Vector3(0.5238f, 1.07f, 0.5238f);
                Make.NoCollider(vis);
                Make.NoRay(vis);
                wheelVis[i] = vis.transform;
            }

            // Door on the left side
            GameObject door = Make.Root("VanDoor", transform, new Vector3(-1.22f, 1.0f, 1.1f), new Vector3(0.5f, 1.7f, 1.6f), Vector3.zero);
            var vd = door.AddComponent<VanDoor>();
            vd.van = this;

            // Sleep spot at the back
            GameObject sleep = Make.Root("SleepSpot", transform, new Vector3(0f, 1.0f, -2.62f), new Vector3(1.4f, 1.5f, 0.4f), Vector3.zero);
            var ss = sleep.AddComponent<SleepSpot>();
            ss.van = this;
        }

        void BuildVisual()
        {
            var vis = new GameObject("Visual");
            vis.transform.SetParent(transform, false);
            Transform v = vis.transform;
            Color body = new Color(0.82f, 0.78f, 0.66f);
            Color body2 = new Color(0.74f, 0.7f, 0.58f);
            Color stripe = new Color(0.2f, 0.42f, 0.45f);
            Color dark = new Color(0.18f, 0.18f, 0.2f);
            Color glass = new Color(0.08f, 0.12f, 0.16f);

            Make.Box("Body", v, new Vector3(0f, 1.38f, 0f), new Vector3(1.95f, 1.75f, 4.85f), body, 0.25f, 0.4f);
            Make.Box("Roof", v, new Vector3(0f, 2.32f, -0.35f), new Vector3(1.86f, 0.22f, 3.7f), body2, 0.25f, 0.35f);
            Make.Box("Stripe", v, new Vector3(0f, 1.05f, 0f), new Vector3(1.97f, 0.22f, 4.86f), stripe, 0.2f, 0.4f);
            GameObject ws = Make.Box("Windshield", v, new Vector3(0f, 1.86f, 2.33f), new Vector3(1.66f, 0.6f, 0.06f), glass, 0f, 0.9f);
            ws.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            Make.Box("SideWinL", v, new Vector3(-0.985f, 1.9f, 0.9f), new Vector3(0.05f, 0.5f, 1.9f), glass, 0f, 0.9f);
            Make.Box("SideWinR", v, new Vector3(0.985f, 1.9f, 0.9f), new Vector3(0.05f, 0.5f, 1.9f), glass, 0f, 0.9f);
            Make.Box("RearWin", v, new Vector3(0f, 1.92f, -2.435f), new Vector3(1.4f, 0.45f, 0.05f), glass, 0f, 0.9f);
            Make.Box("BumperF", v, new Vector3(0f, 0.62f, 2.46f), new Vector3(2.0f, 0.22f, 0.18f), dark, 0.5f, 0.3f);
            Make.Box("BumperR", v, new Vector3(0f, 0.62f, -2.46f), new Vector3(2.0f, 0.22f, 0.18f), dark, 0.5f, 0.3f);
            Make.Box("MirrorL", v, new Vector3(-1.08f, 1.7f, 1.9f), new Vector3(0.22f, 0.16f, 0.08f), dark, 0.3f, 0.4f);
            Make.Box("MirrorR", v, new Vector3(1.08f, 1.7f, 1.9f), new Vector3(0.22f, 0.16f, 0.08f), dark, 0.3f, 0.4f);
            Make.Box("RoofRack", v, new Vector3(0f, 2.5f, -0.6f), new Vector3(1.5f, 0.08f, 2.2f), dark, 0.5f, 0.3f);

            Material head = Mats.Emissive(new Color(1f, 0.95f, 0.8f), new Color(1f, 0.9f, 0.6f), 2.5f);
            Material tail = Mats.Emissive(new Color(0.6f, 0.05f, 0.05f), new Color(1f, 0.1f, 0.05f), 2f);
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -0.65f : 0.65f;
                var hl = Make.Box("Headlight" + i, v, new Vector3(sx, 1.15f, 2.443f), new Vector3(0.32f, 0.18f, 0.05f), Color.white);
                if (head != null) hl.GetComponent<Renderer>().sharedMaterial = head;
                var tl = Make.Box("Taillight" + i, v, new Vector3(sx, 1.15f, -2.443f), new Vector3(0.28f, 0.2f, 0.05f), Color.red);
                if (tail != null) tl.GetComponent<Renderer>().sharedMaterial = tail;

                var lg = new GameObject("HeadSpot" + i);
                lg.transform.SetParent(v, false);
                lg.transform.localPosition = new Vector3(sx, 1.15f, 2.5f);
                lg.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                var sl = lg.AddComponent<Light>();
                sl.type = LightType.Spot;
                sl.color = new Color(1f, 0.93f, 0.75f);
                sl.intensity = 60f;
                sl.range = 40f;
                sl.spotAngle = 58f;
                sl.innerSpotAngle = 30f;
                sl.shadows = LightShadows.None;
                sl.enabled = false;
                headLights.Add(sl);
            }

            // interior furniture visuals (shown when built)
            Make.NoCollider(vis);
            Make.NoRay(vis);
        }

        public void SetDriver(PlayerController d)
        {
            driver = d;
            if (d == null && wheels[0] != null)
            {
                for (int i = 0; i < 4; i++) { wheels[i].motorTorque = 0f; wheels[i].steerAngle = 0f; }
            }
        }

        // ---------- Parts / workshop ----------
        public void Install(int p)
        {
            if (installed[p]) return;
            ItemId part = PartItem(p);
            if (!Game.I.inventory.Remove(part, 1)) { Game.I.ui.Message("You need a " + Items.Name(part) + "."); return; }
            installed[p] = true;
            condition[p] = 100f;
            Game.I.ui.Message(PartNames[p] + " installed.");
            Game.I.ui.RefreshAll();
        }

        public string RepairCostText(int p)
        {
            switch (p)
            {
                case 0: return "2 Scrap + 1 Duct Tape";
                case 1: return "1 Scrap + 1 Duct Tape";
                case 2: return "2 Scrap";
                default: return "2 Scrap + 1 Duct Tape";
            }
        }

        public void Repair(int p)
        {
            if (!installed[p]) { Game.I.ui.Message("Install the " + PartNames[p] + " first."); return; }
            if (condition[p] >= 99.5f) { Game.I.ui.Message(PartNames[p] + " is in good shape."); return; }
            var inv = Game.I.inventory;
            int scrap = p == 1 ? 1 : 2;
            int tape = p == 2 ? 0 : 1;
            if (inv.Count(ItemId.Scrap) < scrap || inv.Count(ItemId.DuctTape) < tape) { Game.I.ui.Message("Need " + RepairCostText(p) + "."); return; }
            inv.Remove(ItemId.Scrap, scrap);
            if (tape > 0) inv.Remove(ItemId.DuctTape, tape);
            condition[p] = 100f;
            if (p == 0) stalled = false;
            Game.I.ui.Message(PartNames[p] + " repaired.");
            Game.I.ui.RefreshAll();
        }

        public bool AddFuel()
        {
            if (fuel >= Tank - 0.5f) { Game.I.ui.Message("The tank is full."); return false; }
            if (!Game.I.inventory.Remove(ItemId.FuelCan, 1)) { Game.I.ui.Message("You need a Fuel Can."); return false; }
            fuel = Mathf.Min(Tank, fuel + 20f);
            Game.I.ui.Message("Fuel: " + Mathf.RoundToInt(fuel) + " L.");
            Game.I.ui.RefreshAll();
            return true;
        }

        public bool AddCoolant()
        {
            if (coolant >= 99f) { Game.I.ui.Message("Coolant is full."); return false; }
            if (!Game.I.inventory.Remove(ItemId.WaterBottle, 1)) { Game.I.ui.Message("You need a Water Bottle."); return false; }
            coolant = Mathf.Min(100f, coolant + 25f);
            Game.I.ui.Message("Coolant: " + Mathf.RoundToInt(coolant) + "%.");
            Game.I.ui.RefreshAll();
            return true;
        }

        public void InstallInterior(int which)
        {
            var inv = Game.I.inventory;
            if (which == 0)
            {
                if (hasBed) return;
                if (!inv.Has(ItemId.Wood, 5) || !inv.Has(ItemId.Cloth, 3)) { Game.I.ui.Message("Bed needs 5 Wood + 3 Cloth."); return; }
                inv.Remove(ItemId.Wood, 5); inv.Remove(ItemId.Cloth, 3);
                hasBed = true;
                Game.I.ui.Message("Bed built. You can sleep in the van at night (go to the back of the van).");
            }
            else
            {
                if (hasKitchen) return;
                if (!inv.Has(ItemId.Wood, 5) || !inv.Has(ItemId.Scrap, 4)) { Game.I.ui.Message("Kitchen needs 5 Wood + 4 Scrap."); return; }
                inv.Remove(ItemId.Wood, 5); inv.Remove(ItemId.Scrap, 4);
                hasKitchen = true;
                Game.I.ui.Message("Small kitchen built in the van.");
            }
            Game.I.ui.RefreshAll();
        }

        // ---------- Physics ----------
        void FixedUpdate()
        {
            if (rb == null) return;
            float dt = Time.fixedDeltaTime;
            bool controls = driver != null && Game.I != null && !Game.I.dead && (Game.I.ui == null || !Game.I.ui.AnyOpen);
            float throttle = 0f, steer = 0f;
            bool hand = driver == null;
            if (controls)
            {
                throttle = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
                steer = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
                hand = Input.GetKey(KeyCode.Space);
            }
            Vector3 vel = rb.velocity;
            float fwdSpeed = Vector3.Dot(vel, transform.forward);
            float speed = vel.magnitude;
            bool ready = Ready;
            bool hasFuel = fuel > 0f;
            bool engineOn = ready && hasFuel && !stalled;

            // Heat
            if (controls && engineOn && Mathf.Abs(throttle) > 0.01f)
            {
                float load = Mathf.Abs(throttle);
                heat += load * 2.4f * (coolant > 0f ? 1f : 1.9f) * dt;
                fuel = Mathf.Max(0f, fuel - load * 0.035f * dt);
            }
            float cool = 1.2f + (installed[(int)VanPart.Radiator] && condition[(int)VanPart.Radiator] > 0f ? 2.2f : 0f) + Mathf.Clamp01(Mathf.Abs(fwdSpeed) / 20f) * 0.8f;
            heat = Mathf.Clamp(heat - cool * dt, 20f, 120f);
            if (heat >= 118f && !stalled)
            {
                stalled = true;
                condition[(int)VanPart.Engine] = Mathf.Max(0f, condition[(int)VanPart.Engine] - 15f);
                coolant = Mathf.Max(0f, coolant - 8f);
                if (driver != null && Game.I != null && Game.I.ui != null) Game.I.ui.Message("Engine overheated! Stop and let it cool down.");
            }
            if (stalled && heat < 95f) stalled = false;

            // Motor
            float torque = 0f;
            if (engineOn && Mathf.Abs(throttle) > 0.01f)
            {
                float speedFactor = Mathf.Clamp01((24f - Mathf.Abs(fwdSpeed)) / 12f);
                torque = throttle * 720f * speedFactor;
                if (fwdSpeed < -0.5f && throttle > 0f) torque *= 1.6f;
                if (fwdSpeed > 0.5f && throttle < 0f) torque *= 1.6f;
            }
            wheels[0].motorTorque = torque * 0.5f;
            wheels[1].motorTorque = torque * 0.5f;
            wheels[2].motorTorque = torque;
            wheels[3].motorTorque = torque;

            float steerAngle = steer * Mathf.Lerp(30f, 9f, Mathf.Clamp01(speed / 22f));
            wheels[0].steerAngle = steerAngle;
            wheels[1].steerAngle = steerAngle;

            for (int i = 0; i < 4; i++) wheels[i].brakeTorque = 0f;
            if (!engineOn || hand)
            {
                float rear = hand ? 4500f : 900f;
                wheels[2].brakeTorque = rear;
                wheels[3].brakeTorque = rear;
                if (Mathf.Abs(throttle) < 0.1f || hand && driver == null)
                {
                    wheels[0].brakeTorque = hand ? 2500f : 900f;
                    wheels[1].brakeTorque = hand ? 2500f : 900f;
                }
            }
            else if (Mathf.Abs(throttle) < 0.05f)
            {
                for (int i = 0; i < 4; i++) wheels[i].brakeTorque = 220f;
            }
        }

        void Update()
        {
            for (int i = 0; i < 4; i++)
            {
                if (wheels[i] == null || wheelVis[i] == null) continue;
                Vector3 p;
                Quaternion q;
                wheels[i].GetWorldPose(out p, out q);
                wheelVis[i].SetPositionAndRotation(p, q * Quaternion.Euler(0f, 0f, 90f));
            }
            bool lights = driver != null && Ready && Game.I != null && Game.I.clock != null && (Game.I.clock.IsNight || Game.I.clock.weather != WeatherType.Clear && Game.I.clock.weather != WeatherType.Cloudy);
            for (int i = 0; i < headLights.Count; i++) if (headLights[i].enabled != lights) headLights[i].enabled = lights;
        }

        void OnCollisionEnter(Collision c)
        {
            if (rb == null || c.rigidbody == rb) return;
            float imp = c.impulse.magnitude / rb.mass;
            if (imp < 4f) return;
            int idx = Random.Range(0, 4);
            float dmg = Mathf.Min(40f, imp * 2f);
            for (int i = 0; i < 4; i++)
            {
                if (installed[i] && condition[i] > 0f)
                {
                    condition[idx] = Mathf.Max(0f, condition[idx] - dmg);
                    break;
                }
            }
            if (installed[(int)VanPart.Radiator] && Random.value < 0.5f) coolant = Mathf.Max(0f, coolant - 8f);
            heat = Mathf.Min(120f, heat + 4f);
            if (imp > 8f && Game.I != null && Game.I.ui != null) Game.I.ui.Message("The van took a hard hit!");
        }
    }
}
