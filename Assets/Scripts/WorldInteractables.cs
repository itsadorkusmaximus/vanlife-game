using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    public static class Layers
    {
        public const int Ground = 6;
        public const int Interact = 7;
        public const int Surface = 8;
        public const int Structure = 9;
        public const int Placed = 11;
        public const int GroundBit = 1 << Ground;
        public const int InteractBit = 1 << Interact;
        public const int SurfaceBit = 1 << Surface;
        public const int StructureBit = 1 << Structure;
        public const int PlacedBit = 1 << Placed;
        public const int SurfaceMask = GroundBit | SurfaceBit | StructureBit;
        public const int InteractMask = InteractBit | PlacedBit | StructureBit;
        public const int BuildBlockMask = StructureBit | PlacedBit;
    }

    public abstract class InteractableBase : MonoBehaviour
    {
        public virtual string Prompt(PlayerController p) => "[E] Use";
        public virtual void Interact(PlayerController p) { }
    }

    /// <summary>Hinged door on a modular Door piece.</summary>
    public class DoorInteractable : InteractableBase
    {
        public Transform hinge;
        public Quaternion closedRot, openRot;
        public bool IsOpen;
        public bool IsLocked;
        public string Label = "door";
        float targetT;

        public void Initialize(Transform hingeTransform, float openAngle)
        {
            hinge = hingeTransform;
            closedRot = hinge.localRotation;
            openRot = closedRot * Quaternion.Euler(0f, openAngle, 0f);
        }

        public override string Prompt(PlayerController p)
        {
            if (IsLocked) return $"[L] Unlock {Label}     ·     locked";
            return (IsOpen ? $"[E] Close {Label}" : $"[E] Open {Label}") + "     [L] Lock";
        }

        public override void Interact(PlayerController p)
        {
            if (IsLocked)
            {
                if (GameManager.I != null) GameManager.I.Notify($"The {Label} is locked. Press [L] to unlock.");
                return;
            }
            IsOpen = !IsOpen;
        }

        /// <summary>Locks the door (closing it first) or unlocks it. Used by the [L] key on every door.</summary>
        public void ToggleLock()
        {
            IsLocked = !IsLocked;
            if (IsLocked) IsOpen = false;
            if (GameManager.I != null) GameManager.I.Notify(IsLocked ? $"Locked the {Label}." : $"Unlocked the {Label}.");
        }

        void Update()
        {
            if (hinge == null) return;
            targetT = Mathf.MoveTowards(targetT, IsOpen ? 1f : 0f, Time.deltaTime * 3.5f);
            hinge.localRotation = Quaternion.Slerp(closedRot, openRot, Mathf.SmoothStep(0f, 1f, targetT));
        }
    }

    public class DeviceVisual : MonoBehaviour
    {
        public Renderer glow;
        public Material onMat;
        public Material offMat;
        public Light lamp;

        public void Apply(bool powered)
        {
            if (glow != null) glow.sharedMaterial = powered ? onMat : offMat;
            if (lamp != null) lamp.enabled = powered;
        }
    }

    public class FireFlicker : MonoBehaviour
    {
        public Light fireLight = null!;
        public float baseIntensity = 2.6f;
        float seed = 3.3f;

        void Update()
        {
            if (fireLight == null) return;
            fireLight.intensity = baseIntensity * (0.72f + 0.38f * Mathf.PerlinNoise(Time.time * 3.4f, seed));
            fireLight.transform.localPosition = new Vector3(Mathf.Sin(Time.time * 5.1f + seed) * 0.05f, fireLight.transform.localPosition.y, Mathf.Cos(Time.time * 4.3f) * 0.05f);
        }
    }

    public class VehicleHome : MonoBehaviour
    {
        public int Id;
        public PlaceableDef Def = null!;
        public bool StaticWorld;
        public float FloorTop;

        // Restoration state for abandoned vehicles (see VehicleRestore.cs).
        public bool Restorable;
        public int RestoreStage;      // 0 wreck, 1 cleared, 2 body repaired, 3 wheels fitted (drivable)
        public int Upgrades;          // flags from VehicleRestoreCatalog
        VehicleWreckVisuals? wreckVisuals;
        public bool Restored => !Restorable || RestoreStage >= 3;
        public bool HasAllUpgrades => (Upgrades & VehicleRestoreCatalog.AllUpgrades) == VehicleRestoreCatalog.AllUpgrades;
        public bool HasUpgrade(int flag) => (Upgrades & flag) != 0;
        /// <summary>Top speed. The off-road kit adds 18 percent.</summary>
        public float MaxSpeed => MaxForwardSpeed * (HasUpgrade(VehicleRestoreCatalog.UpgradeOffroad) ? 1.18f : 1f);

        // Driving state
        public bool IsDriving;
        public bool HasBeenDriven;
        public float Speed;
        public float DriveYaw;
        public Vector3 HomePosition;
        public float HomeYaw;
        public float HalfWidth = 1.1f, HalfLength = 2.8f, WheelBase = 3f, WheelRadius = 0.37f;
        public Transform[] Wheels = System.Array.Empty<Transform>();
        public bool[] FrontWheels = System.Array.Empty<bool>();
        float steerAngle, wheelSpin;
        // Test hook: the self-test drives through Update without keyboard input.
        [System.NonSerialized] public bool TestDriveInput;
        [System.NonSerialized] public float TestFwd, TestSteer;
        [System.NonSerialized] public bool TestBrake;
        public int BlockedFrames;
        public string LastBlocker = "";
        // Rescue gear: a winch strap and boards stored on the vehicle. [H] while driving pulls the vehicle to open ground.
        public int RescueKits = 3;
        public const int RescueKitMax = 3;
        public int RunOverHits;                // animals and villagers hit by the vehicle so far
        public Light[] Headlights = System.Array.Empty<Light>();
        // Realism details: brake lamps that glow when stopping, body lean on the throttle and in turns, tyre dust and exhaust smoke.
        public bool BrakeLightsOn { get; private set; }
        Renderer[] brakeRenderers = System.Array.Empty<Renderer>();
        float leanRoll, leanPitch, prevSpeed, dustTimer, exhaustTimer, skidDist = 0.34f;
        float bob, bobVel, prevRise, baseY, dmgSmokeTimer;
        public float BodyLeanRoll => leanRoll;
        public float BodyLeanPitch => leanPitch;
        /// <summary>Height of the body on its suspension springs, in metres. It bounces over bumps and after a knock, then settles.</summary>
        public float BodyBob => bob;
        /// <summary>Dark engine smoke puffs emitted from the bonnet while the hull is badly damaged (used by the self test).</summary>
        public int DamagePuffs;
        /// <summary>A vertical knock on the body (a crash, a pothole): a positive value pushes the body up.</summary>
        public void AddBump(float strength) { bobVel += strength; }
        public Material? BrakeLightMaterial => brakeRenderers.Length > 0 && brakeRenderers[0] != null ? brakeRenderers[0].sharedMaterial : null;
        float runOverCooldown;
        const float MaxForwardSpeed = 11f, MaxReverseSpeed = 4.5f;

        // Crash system: hitting a hard obstacle at speed hurts the vehicle and the driver.
        public float Condition = 100f;         // hull health 0..100
        public int Crashes;                    // crashes and smash-throughs so far
        public float LastCrashImpact;          // speed (m/s) of the last crash
        public float CrashShake;               // camera shake left after a crash, 0..1
        float crashCooldown;
        public bool Wrecked => Condition <= 0.01f;
        public const float CrashSpeed = 3.6f;  // m/s: slower bumps do no damage
        public const float RamSpeed = 4.4f;    // m/s: a tree, rock or breakable prop can be smashed at this speed

        public void Configure(PlaceableDef def, int id, bool staticWorld, float floorTop)
        {
            Def = def; Id = id; StaticWorld = staticWorld; FloorTop = floorTop;
            HomePosition = transform.position; HomeYaw = transform.eulerAngles.y; DriveYaw = HomeYaw;
            RescueKits = RescueKitMax; RunOverHits = 0;
        }

        public void ConfigureWheels(Transform[] wheels, bool[] front, float radius, float halfWidth, float halfLength, float wheelBase)
        {
            Wheels = wheels; FrontWheels = front; WheelRadius = radius; HalfWidth = halfWidth; HalfLength = halfLength; WheelBase = wheelBase;
            ApplyWheelPose();
        }

        // ------------------------------------------------------------------------------------
        // Restoration and upgrades
        // ------------------------------------------------------------------------------------
        public void PoseWheels() => ApplyWheelPose();

        /// <summary>Applies the repair stage and upgrades to the visual parts of the vehicle.</summary>
        public void ApplyRestoreVisuals()
        {
            if (wreckVisuals == null) wreckVisuals = GetComponent<VehicleWreckVisuals>();
            if (wreckVisuals != null) wreckVisuals.Apply(this, RestoreStage, Upgrades);
            PoseWheels();
        }

        /// <summary>Puts an abandoned vehicle back into the wrecker state (new game).</summary>
        public void ResetRestore()
        {
            if (!Restorable) return;
            RestoreStage = 0; Upgrades = 0; ApplyRestoreVisuals();
        }

        /// <summary>Restores a saved repair stage and upgrade set on an abandoned vehicle.</summary>
        public void SetRestoreState(int stage, int upgrades)
        {
            if (!Restorable) return;
            RestoreStage = Mathf.Clamp(stage, 0, 3); Upgrades = upgrades; ApplyRestoreVisuals();
        }

        /// <summary>Does the next repair step on an abandoned vehicle. Returns false when materials are missing.</summary>
        public bool TryRepair(InventorySystem inv, out string msg)
        {
            if (!Restorable) { msg = "This vehicle is not abandoned."; return false; }
            if (RestoreStage >= 3) { msg = "This vehicle is already restored."; return false; }
            var job = VehicleRestoreCatalog.Repairs[RestoreStage];
            if (!inv.CanAfford(job.Costs)) { msg = "Missing materials for \"" + job.Name + "\": " + job.CostText(); return false; }
            inv.Spend(job.Costs);
            RestoreStage++;
            ApplyRestoreVisuals();
            msg = Restored ? job.Name + " done. The " + Def.Name + " is restored and ready to drive."
                : job.Name + " done. Next: " + VehicleRestoreCatalog.Repairs[RestoreStage].Name + ".";
            return true;
        }

        /// <summary>Installs one upgrade (flag from VehicleRestoreCatalog) on a restored vehicle.</summary>
        public bool TryUpgrade(int flag, InventorySystem inv, out string msg)
        {
            if (!Restorable) { msg = "Only abandoned vehicles can be restored and upgraded."; return false; }
            if (!Restored) { msg = "Restore the " + Def.Name + " first."; return false; }
            var job = VehicleRestoreCatalog.Upgrade(flag);
            if (HasUpgrade(job.Flag)) { msg = job.Name + " is already installed."; return false; }
            if (!inv.CanAfford(job.Costs)) { msg = "Missing materials for \"" + job.Name + "\": " + job.CostText(); return false; }
            inv.Spend(job.Costs);
            Upgrades |= job.Flag;
            ApplyRestoreVisuals();
            msg = job.Name + " installed on the " + Def.Name + ".";
            return true;
        }

        // ------------------------------------------------------------------------------------
        // Driving
        // ------------------------------------------------------------------------------------
        public void BeginDriving()
        {
            IsDriving = true; DriveYaw = transform.eulerAngles.y; Speed = 0f; steerAngle = 0f;
            prevSpeed = 0f; leanRoll = 0f; leanPitch = 0f; SetBrakeLights(false);
            bob = 0f; bobVel = 0f; prevRise = 0f; baseY = transform.position.y; dmgSmokeTimer = 0f;
        }

        public void EndDriving()
        {
            IsDriving = false; Speed = 0f; steerAngle = 0f; TestDriveInput = false;
            SetBrakeLights(false);
            ApplyWheelPose();
        }

        /// <summary>Switches the rear lamps between tail light and bright brake light.</summary>
        public void SetBrakeLights(bool on)
        {
            if (BrakeLightsOn == on && brakeRenderers.Length > 0) return;
            if (brakeRenderers.Length == 0)
            {
                AssetLibrary.EnsureReady();
                var list = new List<Renderer>();
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    if (r != null && (r.gameObject.name == "TailLight" || r.gameObject.name == "ThirdBrakeLight")) list.Add(r);
                brakeRenderers = list.ToArray();
            }
            BrakeLightsOn = on;
            var mat = on ? AssetLibrary.BrakeLightOn : AssetLibrary.TailLightOn;
            for (int i = 0; i < brakeRenderers.Length; i++) if (brakeRenderers[i] != null) brakeRenderers[i].sharedMaterial = mat;
        }

        /// <summary>Ground point beside the driver's side where the player gets out.</summary>
        public Vector3 ExitPoint()
        {
            Vector3 right = Quaternion.Euler(0f, DriveYaw, 0f) * Vector3.right;
            Vector3 p = transform.position - right * (HalfWidth + 0.9f);
            return new Vector3(p.x, WorldBuilder.HeightAt(p.x, p.z) + 0.12f, p.z);
        }

        /// <summary>Places the vehicle at a saved pose and fits it to the ground.</summary>
        public void SetPose(Vector3 pos, float yaw)
        {
            DriveYaw = yaw; Speed = 0f; steerAngle = 0f; wheelSpin = 0f; runOverCooldown = 0f;
            bob = 0f; bobVel = 0f; prevRise = 0f;
            FitToGround(pos, yaw, true);
            ApplyWheelPose();
        }

        public void ResetToHome() => SetPose(HomePosition, HomeYaw);

        /// <summary>Sets the hull condition (repair, load). 0 is wrecked.</summary>
        public void SetCondition(float condition)
        {
            Condition = Mathf.Clamp(condition, 0f, 100f);
        }

        /// <summary>Repairs the hull with Scrap. Each Scrap repairs 25 points of the missing condition.</summary>
        public bool Repair(InventorySystem inv, out string msg)
        {
            if (Condition >= 99.5f) { msg = "The " + Def.Name + " needs no repair."; return false; }
            int scrap = ScrapForRepair(Condition);
            int have = inv != null ? inv.Count(ItemId.Scrap) : 0;
            if (have < scrap) { msg = "Repairing the " + Def.Name + " needs Scrap x" + scrap + " (you have " + have + "). Smash crates, barrels and fences for scrap."; return false; }
            inv!.Remove(ItemId.Scrap, scrap);
            Condition = Mathf.Min(100f, Condition + 25f * scrap);
            if (Condition >= 99.5f) Condition = 100f;
            msg = "Repaired the " + Def.Name + ": condition " + Mathf.RoundToInt(Condition) + "% (Scrap x" + scrap + ").";
            return true;
        }

        /// <summary>Scrap needed to repair from the given condition back to a higher one.</summary>
        public static int ScrapForRepair(float condition)
            => Mathf.Clamp(Mathf.CeilToInt((100f - condition) / 25f), 1, 4);

        /// <summary>Applies crash damage: hull condition, driver injury, camera shake, debris and a message.</summary>
        public void Crash(float impact, string what, bool hard, Vector3 at)
        {
            impact = Mathf.Max(0f, impact);
            Crashes++; LastCrashImpact = impact;
            Condition = Mathf.Max(0f, Condition - impact * (hard ? 3.2f : 1.4f));
            CrashShake = Mathf.Clamp01(impact / 9f);
            AddBump(-Mathf.Clamp(impact * 0.16f, 0.1f, 1.6f));        // the body jolts down on its springs
            var gm = GameManager.I;
            if (gm == null) return;
            if (gm.Player != null)
            {
                float dmg = Mathf.Clamp((impact - 3f) * (hard ? 2.2f : 1.2f), 0f, 32f);
                if (dmg > 0.4f) gm.Player.TakeDamage(dmg, hard ? "a crash" : "a smash");
            }
            AssetLibrary.EnsureReady();
            DebrisFx.Burst(at, hard ? AssetLibrary.Chrome : AssetLibrary.WoodTrim, hard ? 14 : 9, hard ? 0.1f : 0.13f, hard ? 3.4f : 2.4f);
            string tail = Wrecked ? " The " + Def.Name + " is wrecked. Repair it with [Q] before driving." : " Condition " + Mathf.RoundToInt(Condition) + "%.";
            gm.Notify((hard ? "Crash! " : "Smash! ") + "The " + Def.Name + " hit the " + what + " at " + impact.ToString("0") + " m/s." + tail, 4.5f);
        }

        /// <summary>True when the vehicle fits here: on dry ground and clear of buildings, furniture and other vehicles.</summary>
        public bool VehicleSpotFree(Vector3 center, float yaw)
        {
            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            float hw = Mathf.Max(0.3f, HalfWidth - 0.12f), hl = Mathf.Max(0.6f, HalfLength - 0.12f);
            Vector3 fl = center + yawRot * new Vector3(-hw, 0f, hl), fr = center + yawRot * new Vector3(hw, 0f, hl);
            Vector3 rl = center + yawRot * new Vector3(-hw, 0f, -hl), rr = center + yawRot * new Vector3(hw, 0f, -hl);
            float lowest = Mathf.Min(Mathf.Min(WorldBuilder.HeightAt(fl.x, fl.z), WorldBuilder.HeightAt(fr.x, fr.z)), Mathf.Min(WorldBuilder.HeightAt(rl.x, rl.z), WorldBuilder.HeightAt(rr.x, rr.z)));
            if (lowest < WorldBuilder.WaterLevel - 0.25f) return false;
            var hits = Physics.OverlapBox(center + Vector3.up * 1.4f, new Vector3(hw, 0.95f, hl), yawRot, Layers.StructureBit | Layers.PlacedBit, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i];
                if (c == null || c.transform.IsChildOf(transform)) continue;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Uses the rescue gear: winches the vehicle back along its tracks (or turns it) to the nearest open,
        /// dry ground, so a stuck or blocked vehicle can get moving again. Uses one kit per rescue.
        /// </summary>
        public bool UseRescueGear(out string msg)
        {
            if (RescueKits <= 0) { msg = "No rescue gear left on this " + Def.Name + "."; return false; }
            Vector3 pos = transform.position;
            float yaw = transform.eulerAngles.y;
            float[] turns = { 0f, 25f, -25f, 50f, -50f, 90f, -90f, 140f, -140f, 180f };
            for (int t = 0; t < turns.Length; t++)
            {
                float y = yaw + turns[t];
                Vector3 fwd = Quaternion.Euler(0f, y, 0f) * Vector3.forward;
                for (float back = 0f; back <= 30f; back += 1.5f)
                {
                    Vector3 c = new Vector3(pos.x - fwd.x * back, pos.y, pos.z - fwd.z * back);
                    if (Mathf.Abs(c.x) > 104f || Mathf.Abs(c.z) > 104f) continue;
                    if (Mathf.Abs(c.x - pos.x) + Mathf.Abs(c.z - pos.z) < 0.6f && turns[t] != 0f) continue;
                    if (!VehicleSpotFree(c, y)) continue;
                    SetPose(c, y); BlockedFrames = 0; LastBlocker = ""; runOverCooldown = 0f;
                    RescueKits--;
                    msg = "Rescue gear: winched the " + Def.Name + " to open ground. " + RescueKits + " use" + (RescueKits == 1 ? "" : "s") + " left.";
                    return true;
                }
            }
            msg = "No open ground near the " + Def.Name + " to winch to.";
            return false;
        }

        /// <summary>Hits animals and villagers in the path of the moving vehicle. Returns true when something was hit.</summary>
        bool TryRunOver(PlayerController? p, Vector3 next, float yaw, float speed)
        {
            if (runOverCooldown > 0f || Mathf.Abs(speed) < 1.2f) return false;
            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 dir = yawRot * Vector3.forward * Mathf.Sign(speed);
            Vector3 center = next + dir * (HalfLength * 0.55f) + Vector3.up * 1.0f;
            Vector3 half = new Vector3(Mathf.Max(0.6f, HalfWidth - 0.05f), 0.95f, Mathf.Max(0.8f, HalfLength * 0.45f));
            var hits = Physics.OverlapBox(center, half, yawRot, Layers.InteractBit, QueryTriggerInteraction.Collide);
            float impact = 45f + Mathf.Abs(speed) * 24f;
            bool any = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i];
                if (c == null || c.transform.IsChildOf(transform)) continue;
                var animal = c.GetComponentInParent<AnimalAI>();
                if (animal != null) { animal.DamageFrom(impact, transform.position); any = true; continue; }
                var npc = c.GetComponentInParent<NpcController>();
                if (npc != null && !npc.KnockedOut && !npc.Dead && p != null) { npc.TakeHit(impact, p); any = true; }
            }
            if (any) { runOverCooldown = 0.9f; RunOverHits++; }
            return any;
        }

        void Update()
        {
            // Headlights come on at night while the vehicle is driven.
            if (Headlights.Length > 0)
            {
                var gm0 = GameManager.I;
                bool lightsOn = IsDriving && gm0 != null && gm0.IsNight;
                for (int i = 0; i < Headlights.Length; i++)
                    if (Headlights[i] != null && Headlights[i].enabled != lightsOn) Headlights[i].enabled = lightsOn;
            }
            if (!IsDriving) return;
            float dt = Time.deltaTime;
            if (TestDriveInput) { DriveStep(dt, TestFwd, TestSteer, TestBrake); return; }
            var gm = GameManager.I;
            if (gm == null || gm.InputBlocked)
            {
                Speed = Mathf.MoveTowards(Speed, 0f, 12f * dt);
                return;
            }
            float fwd = 0f, steerIn = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) fwd += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) fwd -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) steerIn += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) steerIn -= 1f;
            bool brake = Input.GetKey(KeyCode.Space);
            DriveStep(dt, fwd, steerIn, brake);
        }

        /// <summary>A badly damaged engine smokes: the lower the hull condition, the thicker and darker the smoke from the bonnet.</summary>
        void DamageSmokeStep(float dt, Vector3 forward)
        {
            if (Condition >= 50f || Speed < -0.2f) return;
            dmgSmokeTimer -= dt;
            if (dmgSmokeTimer > 0f) return;
            dmgSmokeTimer = Mathf.Lerp(0.3f, 0.09f, Mathf.InverseLerp(50f, 0f, Condition));
            if (Condition < 20f || Random.value < 0.6f)
            {
                Vector3 b = transform.TransformPoint(new Vector3(Random.Range(-0.45f, 0.45f), FloorTop - 0.22f, HalfLength - 1.05f));
                PuffFx.Dust(b, 0.2f + Random.value * 0.12f, new Color(0.15f, 0.15f, 0.16f, 0.55f), 1.5f, Vector3.up * 0.8f - forward * 0.2f);
                DamagePuffs++;
            }
        }

        /// <summary>One physics step. fwd: +1 forward, -1 reverse; steerIn: +1 right, -1 left.</summary>
        public void DriveStep(float dt, float fwd, float steerIn, bool brake)
        {
            if (dt <= 0f) return;
            runOverCooldown = Mathf.Max(0f, runOverCooldown - dt);
            crashCooldown = Mathf.Max(0f, crashCooldown - dt);
            CrashShake = Mathf.MoveTowards(CrashShake, 0f, dt * 1.6f);
            if (Wrecked) { Speed = 0f; return; }   // a wrecked vehicle does not drive until it is repaired

            // A damaged hull is slower: full speed at 100%, about half speed at 0%.
            float hull = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(Condition / 100f));
            float topSpeed = MaxSpeed * hull;
            float reverseSpeed = MaxReverseSpeed * hull;

            // Throttle, brake and reverse
            float targetSpeed, rate;
            if (brake) { targetSpeed = 0f; rate = 16f; }
            else if (fwd > 0.1f) { targetSpeed = topSpeed; rate = Speed < -0.1f ? 10f : 4.6f; }
            else if (fwd < -0.1f)
            {
                if (Speed > 0.4f) { targetSpeed = 0f; rate = 9f; }
                else { targetSpeed = -reverseSpeed; rate = 4.2f; }
            }
            else { targetSpeed = 0f; rate = 3.2f; }
            Speed = Mathf.MoveTowards(Speed, targetSpeed, rate * dt);
            // Body lean: the nose lifts on the throttle and dips under braking; the body rolls out of a turn.
            float accel = (Speed - prevSpeed) / dt; prevSpeed = Speed;
            leanPitch = Mathf.Lerp(leanPitch, Mathf.Clamp(-accel * 0.45f, -3.5f, 4.5f), 1f - Mathf.Exp(-6f * dt));
            leanRoll = Mathf.Lerp(leanRoll, Mathf.Clamp(steerAngle * Speed * 0.075f, -5f, 5f), 1f - Mathf.Exp(-6f * dt));
            SetBrakeLights(brake || Speed < -0.05f || (fwd < -0.1f && Speed < 0.4f));

            // Steering: less lock at high speed
            float maxSteer = Mathf.Lerp(27f, 11f, Mathf.InverseLerp(2f, MaxSpeed, Mathf.Abs(Speed)));
            steerAngle = Mathf.MoveTowards(steerAngle, Mathf.Clamp(steerIn, -1f, 1f) * maxSteer, 95f * dt);
            if (Mathf.Abs(Speed) < 0.05f)
            {
                // Parked: the body still settles on its springs after a knock and a damaged engine smokes at idle.
                float groundY = transform.position.y - bob;
                if (Mathf.Abs(bob) > 0.0005f || Mathf.Abs(bobVel) > 0.0005f)
                {
                    bobVel += (-bob * 150f - bobVel * 11f) * dt;
                    bob = Mathf.Clamp(bob + bobVel * dt, -0.2f, 0.2f);
                    baseY = groundY; prevRise = 0f;
                    transform.position = new Vector3(transform.position.x, groundY + bob, transform.position.z);
                }
                DamageSmokeStep(dt, Quaternion.Euler(0f, DriveYaw, 0f) * Vector3.forward);
                return;
            }

            float yawDelta = Mathf.Rad2Deg * Speed * Mathf.Tan(steerAngle * Mathf.Deg2Rad) / Mathf.Max(1f, WheelBase) * dt;
            float newYaw = DriveYaw + yawDelta;
            Vector3 forward = Quaternion.Euler(0f, newYaw, 0f) * Vector3.forward;
            Vector3 pos = transform.position;
            Vector3 next = new Vector3(pos.x + forward.x * Speed * dt, pos.y, pos.z + forward.z * Speed * dt);

            // The valley ridge keeps the vehicle inside the map.
            if (Mathf.Abs(next.x) > 106f || Mathf.Abs(next.z) > 106f) { Speed = 0f; DriveYaw = newYaw; ApplyWheelPose(); return; }

            Quaternion yawRot = Quaternion.Euler(0f, newYaw, 0f);
            // Animals and villagers in the path get hit; the vehicle slows a little for each hit.
            if (TryRunOver(GameManager.I != null ? GameManager.I.Player : null, next, newYaw, Speed)) Speed *= 0.93f;
            float hw = Mathf.Max(0.3f, HalfWidth - 0.12f), hl = Mathf.Max(0.6f, HalfLength - 0.12f);
            Vector3 fl = next + yawRot * new Vector3(-hw, 0f, hl), fr = next + yawRot * new Vector3(hw, 0f, hl);
            Vector3 rl = next + yawRot * new Vector3(-hw, 0f, -hl), rr = next + yawRot * new Vector3(hw, 0f, -hl);
            float hFL = WorldBuilder.HeightAt(fl.x, fl.z), hFR = WorldBuilder.HeightAt(fr.x, fr.z);
            float hRL = WorldBuilder.HeightAt(rl.x, rl.z), hRR = WorldBuilder.HeightAt(rr.x, rr.z);
            float lowest = Mathf.Min(Mathf.Min(hFL, hFR), Mathf.Min(hRL, hRR));

            // Deep water, buildings, furniture, trees and big rocks stop the vehicle. A fast vehicle smashes
            // trees, rocks, fences, crates and barrels to pieces and drives on, slower and damaged.
            float speedAbs = Mathf.Abs(Speed);
            Vector3 impactPoint = next + forward * (Mathf.Sign(Speed) * HalfLength) + Vector3.up * 0.8f;
            bool blocked = lowest < WorldBuilder.WaterLevel - 0.3f;
            string blockerName = "deep water";
            bool smashed = false; string smashedName = "";
            if (blocked) LastBlocker = "deep water";
            if (!blocked)
            {
                Vector3 boxCenter = next + Vector3.up * 1.4f;
                var hits = Physics.OverlapBox(boxCenter, new Vector3(hw, 0.95f, hl), yawRot, Layers.StructureBit | Layers.PlacedBit | Layers.InteractBit, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    var c = hits[i];
                    if (c == null || c.transform.IsChildOf(transform)) continue;
                    var node = c.GetComponentInParent<ResourceNode>();
                    var breakable = c.GetComponentInParent<Destructible>();
                    if (node != null && (node.Kind == ResourceKind.Plant || node.Kind == ResourceKind.Berry)) continue;   // soft plants never stop a vehicle
                    if (c.gameObject.layer == Layers.Interact)
                    {
                        // Loot boxes and water do not stop a vehicle; trees, rock formations and breakable props do.
                        if (breakable == null && (node == null || (node.Kind != ResourceKind.Wood && node.Kind != ResourceKind.Stone))) continue;
                        // A tree, a rock or a breakable prop is smashed by a fast vehicle.
                        if (speedAbs >= RamSpeed)
                        {
                            string targetName = node != null ? node.DisplayName : breakable!.DisplayName;
                            if (node != null) node.TakeDamage(speedAbs * 2.2f, transform.position, true);
                            else breakable!.TakeDamage(speedAbs * 26f, transform.position, true);
                            bool gone = (node != null && node.Remaining <= 0.001f) || (breakable != null && breakable.Broken);
                            if (gone) { smashed = true; smashedName = targetName; continue; }
                        }
                    }
                    var bp = c.GetComponentInParent<BuildingPiece>();
                    if (bp != null)
                    {
                        // A fast vehicle breaks a building piece: the ram counts as about speed x 0.4 hits.
                        if (speedAbs >= CrashSpeed && !bp.Broken && GameManager.I != null && GameManager.I.Build != null)
                        {
                            GameManager.I.Build.DamagePiece(bp, speedAbs * 0.4f, transform.position);
                            if (bp.Broken) { smashed = true; smashedName = bp.Def.Name; continue; }
                        }
                    }
                    blocked = true;
                    var po = c.GetComponentInParent<PlacedObject>();
                    var vh = c.GetComponentInParent<VehicleHome>();
                    blockerName = node != null ? node.DisplayName : breakable != null ? breakable.DisplayName
                        : bp != null ? bp.Def.Name : po != null ? po.Def.Name : vh != null ? vh.Def.Name : "obstacle";
                    LastBlocker = c.name + " (layer " + c.gameObject.layer + ") at " + c.transform.position.ToString("0.0");
                    break;
                }
            }
            if (blocked)
            {
                BlockedFrames++;
                if (speedAbs >= CrashSpeed)
                {
                    // The vehicle slams into the obstacle: the hull and the driver take the hit.
                    Crash(speedAbs, blockerName, true, impactPoint);
                    crashCooldown = 0.5f;
                }
                Speed = 0f; DriveYaw = newYaw; ApplyWheelPose(); return;
            }
            if (smashed)
            {
                // Smashed through a tree, rock or breakable prop: the vehicle slows and takes light damage.
                Speed *= 0.55f;
                Crash(speedAbs * 0.6f, smashedName, false, impactPoint);
            }

            DriveYaw = Mathf.Repeat(newYaw, 360f);
            float targetY = (hFL + hFR + hRL + hRR) * 0.25f;
            float pitch = Mathf.Clamp(Mathf.Atan2((hRL + hRR - hFL - hFR) * 0.5f, Mathf.Max(1f, WheelBase)) * Mathf.Rad2Deg, -22f, 22f);
            float roll = Mathf.Clamp(Mathf.Atan2((hFR + hRR - hFL - hRL) * 0.5f, hw * 2f) * Mathf.Rad2Deg, -14f, 14f);
            Quaternion targetRot = Quaternion.Euler(pitch + leanPitch, DriveYaw, roll + leanRoll);
            // Horizontal position is applied directly (a smoothed lerp would slow the vehicle down).
            // Height and tilt are smoothed so the body settles on bumps and slopes.
            float k = 1f - Mathf.Exp(-12f * dt);
            // Suspension: the body sits on springs. A bump (a fast change in the ground height) or a knock makes
            // it bounce up and down a little before it settles.
            float rise = (targetY - baseY) / Mathf.Max(dt, 0.0001f);
            float riseAccel = (rise - prevRise) / Mathf.Max(dt, 0.0001f); prevRise = rise;
            bobVel += (-bob * 150f - bobVel * 11f + Mathf.Clamp(riseAccel, -30f, 30f) * 0.2f) * dt;
            bob = Mathf.Clamp(bob + bobVel * dt, -0.2f, 0.2f);
            baseY = Mathf.Lerp(baseY, targetY, k);
            Vector3 targetPos = new Vector3(next.x, baseY + bob, next.z);
            transform.SetPositionAndRotation(targetPos, Quaternion.Slerp(transform.rotation, targetRot, k));

            wheelSpin = Mathf.Repeat(wheelSpin + Speed / Mathf.Max(0.1f, WheelRadius) * Mathf.Rad2Deg * dt, 360f);
            HasBeenDriven = true;
            // Tyre dust behind the rear wheels at speed, and exhaust smoke while the throttle is open.
            if (Mathf.Abs(Speed) > 1.4f)
            {
                dustTimer -= dt;
                if (dustTimer <= 0f)
                {
                    dustTimer = Mathf.Clamp(0.22f - Mathf.Abs(Speed) * 0.012f, 0.06f, 0.22f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 w = next - forward * (HalfLength - 0.25f) + yawRot * new Vector3(s * HalfWidth * 0.8f, 0f, 0f);
                        float wy = WorldBuilder.HeightAt(w.x, w.z);
                        PuffFx.Dust(new Vector3(w.x, wy + 0.12f, w.z), 0.4f + Mathf.Abs(Speed) * 0.035f, new Color(0.74f, 0.66f, 0.52f, 0.42f), 1.2f, -forward * Mathf.Sign(Speed) * 0.6f + Vector3.up * 0.35f);
                    }
                }
            }
            if (fwd > 0.1f && Mathf.Abs(Speed) > 0.4f)
            {
                exhaustTimer -= dt;
                if (exhaustTimer <= 0f)
                {
                    exhaustTimer = 0.07f;
                    Vector3 e = transform.TransformPoint(new Vector3(0.58f, FloorTop - 0.36f, -HalfLength - 0.26f));
                    PuffFx.Dust(e, 0.2f + Random.value * 0.08f, new Color(0.32f, 0.32f, 0.34f, 0.5f), 0.8f, -forward * 0.8f + Vector3.up * 0.5f);
                }
            }
            // A badly damaged engine smokes: the lower the hull condition, the thicker and darker the smoke from the bonnet.
            DamageSmokeStep(dt, forward);
            // Hard braking or a fast turn leaves dark tyre marks on the ground behind the rear wheels.
            bool skidding = (brake && Mathf.Abs(Speed) > 3f) || (Mathf.Abs(steerIn) > 0.55f && Mathf.Abs(Speed) > 6.5f);
            if (skidding)
            {
                skidDist += Mathf.Abs(Speed) * dt;
                if (skidDist >= 0.34f)
                {
                    skidDist = 0f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 w = next - forward * (HalfLength - 0.25f) + yawRot * new Vector3(s * HalfWidth * 0.82f, 0f, 0f);
                        float wy = WorldBuilder.HeightAt(w.x, w.z);
                        FootprintFx.LaySkid(new Vector3(w.x, wy + 0.025f, w.z), DriveYaw, 0.24f, 1.2f, new Color(0.045f, 0.045f, 0.05f, 0.82f));
                    }
                }
            }
            else skidDist = 0.34f;
            // A moving vehicle scares nearby wildlife into running clear of its path.
            AnimalAI.ScareFromTraffic(new Vector3(next.x, pos.y, next.z), 13f, Mathf.Abs(Speed));
            ApplyWheelPose();
        }

        void ApplyWheelPose()
        {
            // The wheel meshes already have their axle along the pivot's X axis, so the pivot only steers (Y)
            // and spins (X). An extra 90 degree roll here would stand the tyres on edge.
            for (int i = 0; i < Wheels.Length; i++)
            {
                if (Wheels[i] == null) continue;
                float steer = (FrontWheels.Length > i && FrontWheels[i]) ? steerAngle : 0f;
                Wheels[i].localRotation = Quaternion.Euler(0f, steer, 0f) * Quaternion.Euler(wheelSpin, 0f, 0f);
            }
        }

        void FitToGround(Vector3 pos, float yaw, bool snap)
        {
            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            float hw = Mathf.Max(0.3f, HalfWidth - 0.12f), hl = Mathf.Max(0.6f, HalfLength - 0.12f);
            Vector3 fl = pos + yawRot * new Vector3(-hw, 0f, hl), fr = pos + yawRot * new Vector3(hw, 0f, hl);
            Vector3 rl = pos + yawRot * new Vector3(-hw, 0f, -hl), rr = pos + yawRot * new Vector3(hw, 0f, -hl);
            float hFL = WorldBuilder.HeightAt(fl.x, fl.z), hFR = WorldBuilder.HeightAt(fr.x, fr.z);
            float hRL = WorldBuilder.HeightAt(rl.x, rl.z), hRR = WorldBuilder.HeightAt(rr.x, rr.z);
            float targetY = (hFL + hFR + hRL + hRR) * 0.25f;
            float pitch = Mathf.Clamp(Mathf.Atan2((hRL + hRR - hFL - hFR) * 0.5f, Mathf.Max(1f, WheelBase)) * Mathf.Rad2Deg, -22f, 22f);
            float roll = Mathf.Clamp(Mathf.Atan2((hFR + hRR - hFL - hRL) * 0.5f, hw * 2f) * Mathf.Rad2Deg, -14f, 14f);
            Vector3 p = new Vector3(pos.x, targetY, pos.z);
            Quaternion r = Quaternion.Euler(pitch, yaw, roll);
            if (snap) transform.SetPositionAndRotation(p, r);
            else transform.position = p;
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Resource nodes: trees, rocks, plants, berry bushes, water and loot containers
    // ---------------------------------------------------------------------------------------------
    public class ResourceNode : InteractableBase
    {
        public string NodeId = "";
        public ResourceKind Kind;
        public float Remaining = 1f;
        public float MaxRemaining = 1f;
        public bool Saveable = true;
        public string DisplayName = "Resource";
        public GameObject? FullVisual;
        public GameObject? StumpVisual;
        public int LootSeed;
        public float DepletedScale = 0.62f;
        Vector3 initialScale = Vector3.one;

        public void Initialize(string id, ResourceKind kind, float amount, string displayName, bool saveable = true)
        {
            NodeId = id; Kind = kind; Remaining = amount; MaxRemaining = amount; DisplayName = displayName; Saveable = saveable;
            initialScale = transform.localScale;
        }

        public void ApplyRemaining(float remaining)
        {
            Remaining = Mathf.Clamp(remaining, 0f, MaxRemaining);
            bool depleted = Remaining <= 0.001f;
            if (FullVisual != null) FullVisual.SetActive(!depleted);
            if (StumpVisual != null) StumpVisual.SetActive(depleted);
            if (FullVisual == null && Kind != ResourceKind.Water && Kind != ResourceKind.Loot)
                transform.localScale = depleted ? initialScale * DepletedScale : initialScale;
        }

        public override string Prompt(PlayerController p)
        {
            if (Kind == ResourceKind.Water) return "[E] Collect water";
            if (Remaining <= 0.001f) return Kind == ResourceKind.Loot ? $"{DisplayName} (empty)" : "";
            string verb = Kind == ResourceKind.Loot ? "Search" : "Gather";
            return $"[E] {verb} {DisplayName} ({Mathf.CeilToInt(Remaining)} left)";
        }

        public override void Interact(PlayerController p)
        {
            if (Remaining <= 0.001f && Kind == ResourceKind.Loot)
            {
                GameManager.I?.Notify($"There is nothing left to take from the {DisplayName}.", 2.5f);
                return;
            }
            Gather(p, p.Inventory.SelectedIs(ItemId.Axe));
        }

        public void Gather(PlayerController p, bool withAxe)
        {
            if (Kind != ResourceKind.Water && Remaining <= 0.001f) return;
            var inv = GameManager.I.Inventory;
            if (inv == null) return;

            if (Kind == ResourceKind.Water)
            {
                if (inv.Add(ItemId.Water, 1) > 0) GameManager.I.Notify("Collected 1 Water.");
                else GameManager.I.Notify("Your backpack is full.");
                return;
            }

            if (Kind == ResourceKind.Loot)
            {
                var rng = new System.Random(7919 + LootSeed * 131);
                var parts = new List<string>();
                AddLoot(inv, parts, ItemId.Scrap, rng.Next(2, 6));
                AddLoot(inv, parts, ItemId.Electronics, rng.Next(1, 4));
                if (rng.NextDouble() < 0.7) AddLoot(inv, parts, ItemId.Cloth, rng.Next(1, 3));
                if (rng.NextDouble() < 0.55) AddLoot(inv, parts, ItemId.Fuel, rng.Next(1, 3));
                if (rng.NextDouble() < 0.5) AddLoot(inv, parts, ItemId.Food, rng.Next(1, 3));
                if (rng.NextDouble() < 0.5) AddLoot(inv, parts, ItemId.Water, rng.Next(1, 3));
                if (rng.NextDouble() < 0.35) AddLoot(inv, parts, ItemId.Herb, 1);
                if (rng.NextDouble() < 0.25) AddLoot(inv, parts, ItemId.Bandage, 1);
                if (rng.NextDouble() < 0.3) AddLoot(inv, parts, ItemId.Ammo, rng.Next(2, 6));
                if (rng.NextDouble() < 0.15) AddLoot(inv, parts, ItemId.Shells, rng.Next(1, 4));
                if (rng.NextDouble() < 0.6) AddLoot(inv, parts, ItemId.Cash, rng.Next(4, 15));
                Remaining = 0f;
                GameManager.I.Notify(parts.Count > 0 ? $"Scavenged {DisplayName}: {string.Join(", ", parts)}." : $"There is nothing left to take from the {DisplayName}.", parts.Count > 0 ? 4.2f : 2.5f);
                return;
            }

            int before = Remaining > 0 ? Mathf.CeilToInt(Remaining) : 0;
            Remaining -= 1f;
            switch (Kind)
            {
                case ResourceKind.Wood:
                    inv.Add(ItemId.Wood, withAxe ? 4 : 2);
                    GameManager.I.Notify($"+{ (withAxe ? 4 : 2) } Wood");
                    break;
                case ResourceKind.Stone:
                    inv.Add(ItemId.Stone, withAxe ? 3 : 2);
                    GameManager.I.Notify($"+{ (withAxe ? 3 : 2) } Stone");
                    break;
                case ResourceKind.Plant:
                    inv.Add(ItemId.Fiber, withAxe ? 3 : 2); inv.Add(ItemId.Herb, 1);
                    GameManager.I.Notify("+2 Fiber  +1 Herb");
                    break;
                case ResourceKind.Berry:
                    inv.Add(ItemId.Food, 2); inv.Add(ItemId.Fiber, 1);
                    GameManager.I.Notify("+2 Food  +1 Fiber");
                    break;
            }
            ApplyRemaining(Remaining);
        }

        /// <summary>
        /// Hurts the node with a vehicle, a bullet or a melee hit. Wood, stone, plants and berries break
        /// apart at zero: the collider goes away, debris flies out and the node stays empty.
        /// </summary>
        public bool TakeDamage(float amount, Vector3 from, bool byVehicle = false)
        {
            if (Remaining <= 0.001f) return false;
            if (Kind != ResourceKind.Wood && Kind != ResourceKind.Stone && Kind != ResourceKind.Plant && Kind != ResourceKind.Berry) return false;
            Remaining = Mathf.Max(0f, Remaining - Mathf.Max(0.1f, amount));
            bool broke = Remaining <= 0.001f;
            ApplyRemaining(Remaining);
            if (broke)
            {
                foreach (var c in GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
                AssetLibrary.EnsureReady();
                Vector3 at = transform.position + Vector3.up * (Kind == ResourceKind.Wood ? 1.4f : Kind == ResourceKind.Stone ? 0.5f : 0.3f);
                Material mat = Kind == ResourceKind.Wood ? AssetLibrary.WoodTrim : Kind == ResourceKind.Stone ? AssetLibrary.Rock : Kind == ResourceKind.Berry ? AssetLibrary.FoliageBerry : AssetLibrary.Foliage[0];
                DebrisFx.Burst(at, mat, Kind == ResourceKind.Wood ? 16 : 10, Kind == ResourceKind.Wood ? 0.14f : 0.2f, 2.6f);
                GameManager.I?.Notify($"{DisplayName} broke apart.", 3f);
            }
            return broke;
        }

        void AddLoot(InventorySystem inv, List<string> parts, ItemId item, int amount)
        {
            int added = inv.Add(item, amount);
            if (added > 0) parts.Add($"{ItemCatalog.Get(item).Name} x{added}");
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Placed furniture, devices and workstations
    // ---------------------------------------------------------------------------------------------
    public class PlacedObject : InteractableBase
    {
        public PlaceableDef Def = null!;
        public bool IsStaticWorld;
        public int VehicleId;
        public bool Powered;
        public PlacedObject? LinkedPc;
        public List<InvSlot> Storage = new List<InvSlot>();
        public const int StorageSlots = 12;
        public readonly List<DeviceVisual> Visuals = new List<DeviceVisual>();
        Coroutine? cookRoutine;

        public void Initialize(PlaceableDef def, bool staticWorld, int vehicleId)
        {
            Def = def; IsStaticWorld = staticWorld; VehicleId = vehicleId;
            CacheVisuals();
            if (def.Device == DeviceType.PcTower) ApplyPower(false);
            else if (def.Device == DeviceType.Stove) ApplyPower(false);
        }

        public void CacheVisuals()
        {
            Visuals.Clear();
            foreach (var v in GetComponentsInChildren<DeviceVisual>(true)) Visuals.Add(v);
        }

        public void ApplyPower(bool on)
        {
            Powered = on;
            foreach (var v in Visuals) if (v != null) v.Apply(on);
        }

        public override string Prompt(PlayerController p)
        {
            switch (Def.Device)
            {
                case DeviceType.Bed: return "[E] Sleep until morning";
                case DeviceType.Campfire:
                case DeviceType.Stove: return "[E] Cook a meal (Food x2, Fuel x1)";
                case DeviceType.Storage:
                case DeviceType.Sideboard:
                case DeviceType.Cabinet: return "[E] Open storage";
                case DeviceType.WaterSource: return "[E] Fill water bottle";
                case DeviceType.PcTower: return Powered ? "[E] Shut down workstation" : "[E] Boot workstation";
                case DeviceType.Monitor: return "[E] Toggle display";
                case DeviceType.Laptop: return Powered ? "[E] Screen off" : "[E] Screen on";
                case DeviceType.DeskLamp:
                case DeviceType.Lantern: return Powered ? "[E] Turn light off" : "[E] Turn light on";
                case DeviceType.WallTv: return Powered ? "[E] Turn TV off" : "[E] Turn TV on";
                default: return "";
            }
        }

        public override void Interact(PlayerController p)
        {
            var gm = GameManager.I;
            switch (Def.Device)
            {
                case DeviceType.Bed:
                    gm.SleepAtBed(p, transform.position);
                    break;
                case DeviceType.Campfire:
                case DeviceType.Stove:
                    if (gm.CookMeal(p) && gameObject.activeInHierarchy && Def.Device == DeviceType.Stove)
                    {
                        if (cookRoutine != null) StopCoroutine(cookRoutine);
                        cookRoutine = StartCoroutine(CookPulse());
                    }
                    break;
                case DeviceType.Storage:
                case DeviceType.Sideboard:
                case DeviceType.Cabinet:
                    gm.OpenStorage(this);
                    break;
                case DeviceType.WaterSource:
                    if (gm.Inventory.Add(ItemId.Water, 1) > 0) gm.Notify("Filled 1 Water.");
                    else gm.Notify("Your backpack is full.");
                    break;
                case DeviceType.PcTower:
                    TogglePc(p, !Powered);
                    break;
                case DeviceType.Monitor:
                    if (LinkedPc != null) LinkedPc.TogglePc(p, !LinkedPc.Powered);
                    else
                    {
                        ApplyPower(!Powered);
                        gm.Notify(Powered ? "Display on. No PC tower is linked." : "Display off.");
                    }
                    break;
                case DeviceType.Laptop:
                    ApplyPower(!Powered);
                    gm.Notify(Powered ? "Laptop screen on." : "Laptop screen off.");
                    break;
                case DeviceType.DeskLamp:
                case DeviceType.Lantern:
                    ApplyPower(!Powered);
                    gm.Notify(Powered ? "Light on." : "Light off.");
                    break;
                case DeviceType.WallTv:
                    ApplyPower(!Powered);
                    gm.Notify(Powered ? "TV on." : "TV off.");
                    break;
            }
        }

        public void TogglePc(PlayerController? p, bool on)
        {
            var gm = GameManager.I;
            ApplyPower(on);
            int displays = 0;
            foreach (var obj in gm.PlacedObjects)
            {
                if (obj == null || obj == this || obj.Def.Device != DeviceType.Monitor) continue;
                if (Vector3.Distance(obj.transform.position, transform.position) > 6.5f) continue;
                obj.LinkedPc = this;
                obj.ApplyPower(on);
                displays++;
            }
            gm.Notify(on ? $"Workstation online. {displays} display{(displays == 1 ? "" : "s")} active." : "Workstation shut down.");
        }

        IEnumerator CookPulse()
        {
            ApplyPower(true);
            yield return new WaitForSeconds(3f);
            if (this != null) ApplyPower(false);
            cookRoutine = null;
        }

        public void StoreMaterials(InventorySystem inv)
        {
            ItemId[] raw = { ItemId.Wood, ItemId.Stone, ItemId.Scrap, ItemId.Electronics, ItemId.Fiber, ItemId.Cloth, ItemId.Fuel, ItemId.Herb };
            int moved = 0;
            foreach (var id in raw)
            {
                int have = inv.Count(id);
                while (have > 0)
                {
                    int added = StorageAdd(id, Mathf.Min(have, 99));
                    if (added <= 0) break;
                    inv.Remove(id, added); moved += added; have -= added;
                }
            }
            GameManager.I.Notify(moved > 0 ? $"Stored {moved} materials." : "No room, or no raw materials to store.");
        }

        /// <summary>Takes one item from storage slot <paramref name="index"/> into the backpack.</summary>
        public bool TakeOne(InventorySystem inv, int index)
        {
            if (index < 0 || index >= Storage.Count) return false;
            var s = Storage[index]; if (s.count <= 0) return false;
            int added = inv.Add(s.item, 1);
            if (added <= 0) { GameManager.I.Notify("Your backpack is full."); return false; }
            s.count -= added; Storage[index] = s;
            return true;
        }

        /// <summary>Stores up to <paramref name="amount"/> of an item from the backpack.</summary>
        public bool StoreOne(InventorySystem inv, ItemId item, int amount = 1)
        {
            int have = inv.Count(item); if (have <= 0) return false;
            int added = StorageAdd(item, Mathf.Min(amount, have));
            if (added <= 0) { GameManager.I.Notify("Storage is full."); return false; }
            inv.Remove(item, added);
            return true;
        }

        public void TakeAll(InventorySystem inv)
        {
            int moved = 0;
            for (int i = 0; i < Storage.Count; i++)
            {
                var s = Storage[i];
                if (s.count <= 0) continue;
                int added = inv.Add(s.item, s.count);
                Storage[i] = new InvSlot(s.item, s.count - added); moved += added;
            }
            GameManager.I.Notify(moved > 0 ? $"Took {moved} items from storage." : "Storage is empty or your backpack is full.");
        }

        int StorageAdd(ItemId item, int amount)
        {
            // A new chest starts with an empty list. Prepare all slots first, so the first stack also fits.
            while (Storage.Count < StorageSlots) Storage.Add(new InvSlot(ItemId.Wood, 0));
            int left = amount;
            for (int i = 0; i < Storage.Count && left > 0; i++)
            {
                if (Storage[i].count <= 0 || Storage[i].item != item) continue;
                int take = Mathf.Min(ItemCatalog.MaxStack - Storage[i].count, left);
                if (take > 0) { var s = Storage[i]; s.count += take; Storage[i] = s; left -= take; }
            }
            for (int i = 0; i < Storage.Count && left > 0; i++)
            {
                if (Storage[i].count > 0) continue;
                int put = Mathf.Min(ItemCatalog.MaxStack, left);
                Storage[i] = new InvSlot(item, put); left -= put;
            }
            return amount - left;
        }

        public List<InvSlot> CopyStorage()
        {
            var list = new List<InvSlot>();
            foreach (var s in Storage) if (s.count > 0) list.Add(s);
            return list;
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Destructible environment: debris effects, breakable props and wind sway
    // ---------------------------------------------------------------------------------------------
    /// <summary>Small physics debris: splinters, stone chips, glass shards and leaves that fly out and fade away.</summary>
    public static class DebrisFx
    {
        /// <summary>Total number of debris pieces thrown out so far (used by the self test).</summary>
        public static int Spawned;
        static Transform? root;

        public static void Burst(Vector3 pos, Material mat, int count, float size, float force = 2.5f)
        {
            if (mat == null) return;
            if (root == null) { var go = new GameObject("Debris"); root = go.transform; }
            for (int i = 0; i < count; i++)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var col = cube.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
                cube.name = "DebrisPiece";
                cube.transform.SetParent(root, false);
                cube.transform.position = pos + Random.insideUnitSphere * 0.18f;
                cube.transform.rotation = Random.rotation;
                cube.transform.localScale = new Vector3(size * Random.Range(0.5f, 1.4f), size * Random.Range(0.25f, 0.8f), size * Random.Range(0.5f, 1.6f));
                var r = cube.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var rb = cube.AddComponent<Rigidbody>();
                rb.mass = 0.15f;
                Vector3 dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.9f + 0.35f;
                rb.linearVelocity = dir.normalized * force * Random.Range(0.6f, 1.3f);
                rb.angularVelocity = Random.insideUnitSphere * 9f;
                Object.Destroy(cube, Random.Range(3.5f, 5.5f));
                Spawned++;
            }
        }
    }

    /// <summary>Breakable world prop: fences, crates, barrels and logs. A vehicle smash, a bullet or a melee hit breaks it.</summary>
    public class Destructible : MonoBehaviour
    {
        public string Id = "";
        public string DisplayName = "Crate";
        public float Health = 20f, MaxHealth = 20f;
        public bool Broken;
        public bool Saveable = true;
        public bool StoneDebris;
        public bool MetalDebris;
        public int WoodReward, ScrapReward;
        float shake;
        Quaternion restRot = Quaternion.identity;

        void Start() { restRot = transform.localRotation; }

        /// <summary>Hurts the prop. Returns true when this hit breaks it.</summary>
        public bool TakeDamage(float amount, Vector3 from, bool byVehicle = false)
        {
            if (Broken) return false;
            Health -= Mathf.Max(0.1f, amount);
            shake = 1f;
            if (Health > 0f) return false;
            Break();
            return true;
        }

        void Break()
        {
            Broken = true; Health = 0f; shake = 0f;
            Vector3 at = transform.position + Vector3.up * 0.5f;
            SetActiveVisuals(false);
            AssetLibrary.EnsureReady();
            DebrisFx.Burst(at, StoneDebris ? AssetLibrary.Rock : MetalDebris ? AssetLibrary.MetalDark : AssetLibrary.WoodTrim, 12, 0.13f, 2.8f);
            if (ScrapReward > 0 && !MetalDebris) DebrisFx.Burst(at, AssetLibrary.MetalDark, 3, 0.09f, 2.2f);
            var gm = GameManager.I;
            if (gm == null || gm.Inventory == null) return;
            var parts = new List<string>();
            if (WoodReward > 0) { int a = gm.Inventory.Add(ItemId.Wood, WoodReward); if (a > 0) parts.Add("Wood x" + a); }
            if (ScrapReward > 0) { int a = gm.Inventory.Add(ItemId.Scrap, ScrapReward); if (a > 0) parts.Add("Scrap x" + a); }
            gm.Notify("Broke the " + DisplayName + " apart." + (parts.Count > 0 ? " +" + string.Join(" +", parts) : ""), 3f);
        }

        void SetActiveVisuals(bool on)
        {
            foreach (var c in GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = on;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = on;
        }

        /// <summary>Restores the broken state on load: broken props stay gone, intact ones come back.</summary>
        public void SetBrokenState(bool broken)
        {
            if (broken == Broken)
            {
                if (broken) { Health = 0f; SetActiveVisuals(false); }
                return;
            }
            Broken = broken;
            Health = broken ? 0f : MaxHealth;
            SetActiveVisuals(!broken);
        }

        void Update()
        {
            // A small wobble shows a prop has been hit but is still standing.
            if (Broken || shake <= 0f) return;
            shake = Mathf.Max(0f, shake - Time.deltaTime * 4f);
            transform.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 46f) * 3.5f * shake, 0f, Mathf.Cos(Time.time * 39f) * 2.5f * shake) * restRot;
        }
    }

    /// <summary>Gently rocks grass, reeds, flowers and tree tops in the wind, with slow gusts.</summary>
    public class WindSway : MonoBehaviour
    {
        public float Amp = 3f;
        public float Freq = 1.4f;
        Quaternion rest;
        float phase;

        void Start() { rest = transform.localRotation; phase = transform.position.x * 0.37f + transform.position.z * 0.61f; }

        void Update()
        {
            float t = Time.time * Freq + phase;
            float wind = 0.65f + 0.35f * Mathf.Sin(Time.time * 0.23f + phase * 0.1f);
            transform.localRotation = rest * Quaternion.Euler(Mathf.Sin(t) * Amp * wind, 0f, Mathf.Sin(t * 0.83f + 1.3f) * Amp * 0.7f * wind);
        }
    }

    /// <summary>Soft puffs for hoof dust, tyre dust and exhaust smoke. All of them share one particle system.</summary>
    public static class PuffFx
    {
        /// <summary>Total number of puffs emitted so far (used by the self test).</summary>
        public static int Emitted;
        static ParticleSystem? ps;

        public static void Ensure()
        {
            if (ps != null) return;
            AssetLibrary.EnsureReady();
            var go = new GameObject("PuffFx");
            var p = go.AddComponent<ParticleSystem>();
            var main = p.main;
            main.loop = true; main.duration = 5f; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f; main.startLifetime = 1.1f; main.maxParticles = 500; main.startSize = 0.4f;
            main.startColor = Color.white; main.gravityModifier = -0.02f;
            var em = p.emission; em.enabled = false;
            var sh = p.shape; sh.enabled = false;
            var col = p.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.5f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
            var sol = p.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.75f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetLibrary.Puff; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            p.Play();
            ps = p;
        }

        /// <summary>Emits one puff. The color alpha sets how thick it is.</summary>
        public static void Dust(Vector3 pos, float size, Color tint, float life = 1.0f, Vector3 drift = default)
        {
            Ensure();
            var ep = new ParticleSystem.EmitParams
            {
                position = pos, velocity = drift + UnityEngine.Random.insideUnitSphere * 0.22f,
                startSize = size, startLifetime = life, startColor = tint
            };
            ps!.Emit(ep, 1);
            Emitted++;
        }
    }

    /// <summary>Fading ground decals: hoof and paw prints that animals leave, and dark tyre marks from hard braking. A pool of 128 flat quads.</summary>
    public static class FootprintFx
    {
        /// <summary>Total number of prints laid so far (used by the self test).</summary>
        public static int Laid;
        /// <summary>Total number of tyre skid marks laid so far (used by the self test).</summary>
        public static int Skids;
        public static int Live { get; private set; }
        const int Max = 128;
        const float Life = 35f;
        static Transform[] pool = System.Array.Empty<Transform>();
        static Renderer[] rends = System.Array.Empty<Renderer>();
        static float[] born = System.Array.Empty<float>(), lives = System.Array.Empty<float>();
        static Color[] cols = System.Array.Empty<Color>();
        static int next;
        static MaterialPropertyBlock? block;

        /// <summary>A hoof or paw print. It fades out over its life (about 35 s).</summary>
        public static void Lay(Vector3 pos, float yaw, float size, Color tint, float life = Life)
        {
            if (pool.Length == 0) Build();
            int i = next; next = (next + 1) % Max;
            var t = pool[i];
            t.position = pos; t.rotation = Quaternion.Euler(0f, yaw, 0f);
            t.localScale = new Vector3(size * 0.8f, 1f, size * 1.25f);
            born[i] = Time.time; lives[i] = life; cols[i] = tint;
            Laid++;
        }

        /// <summary>A stretched dark tyre mark. It fades out over its life (about 22 s).</summary>
        public static void LaySkid(Vector3 pos, float yaw, float width, float length, Color tint, float life = 22f)
        {
            if (pool.Length == 0) Build();
            int i = next; next = (next + 1) % Max;
            var t = pool[i];
            t.position = pos; t.rotation = Quaternion.Euler(0f, yaw, 0f);
            t.localScale = new Vector3(width, 1f, length);
            born[i] = Time.time; lives[i] = life; cols[i] = tint;
            Skids++;
        }

        static void Build()
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("Footprints").transform;
            pool = new Transform[Max]; rends = new Renderer[Max]; born = new float[Max]; lives = new float[Max]; cols = new Color[Max];
            block = new MaterialPropertyBlock();
            for (int i = 0; i < Max; i++)
            {
                var go = new GameObject("Print");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = QuadMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = AssetLibrary.Footprint;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                go.SetActive(false);
                pool[i] = go.transform; rends[i] = r; born[i] = -Life; lives[i] = Life; cols[i] = new Color(0.13f, 0.09f, 0.06f, 0.62f);
            }
        }

        static Mesh? quad;
        static Mesh QuadMesh
        {
            get
            {
                if (quad != null) return quad;
                quad = new Mesh { name = "PrintQuad" };
                quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
                quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                quad.RecalculateNormals(); quad.RecalculateBounds();
                return quad;
            }
        }

        /// <summary>Fades prints out with age. Called once per frame by the game.</summary>
        public static void Tick()
        {
            if (pool.Length == 0) return;
            int live = 0; float now = Time.time;
            for (int i = 0; i < pool.Length; i++)
            {
                float life = lives[i] > 0.01f ? lives[i] : Life;
                float age = now - born[i];
                if (age < 0f || age > life) { if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false); continue; }
                live++;
                if (!pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(true);
                float k = Mathf.Clamp01(1f - age / life);
                Color c = cols[i];
                block!.SetColor("_BaseColor", new Color(c.r, c.g, c.b, c.a * k));
                rends[i].SetPropertyBlock(block);
            }
            Live = live;
        }

        public static void Clear()
        {
            if (pool.Length == 0) return;
            float now = Time.time;
            for (int i = 0; i < pool.Length; i++) { born[i] = -Life; lives[i] = Life; if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false); }
            Live = 0;
        }
    }

    /// <summary>Smoke from a campfire or a fireplace: grey puffs that rise and thin out. Put it on the visual root of a fire.</summary>
    public class SmokeEmitter : MonoBehaviour
    {
        public Vector3 LocalOffset = new Vector3(0f, 0.55f, 0f);
        public float Interval = 0.22f, Size = 0.34f, Life = 3.0f, Spread = 0.07f;
        public Vector3 Drift = new Vector3(0.1f, 0.72f, 0.04f);
        public Color Tint = new Color(0.62f, 0.62f, 0.64f, 0.34f);
        float timer;

        void OnEnable() { timer = Random.Range(0f, Interval); }

        void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = Interval * Random.Range(0.8f, 1.3f);
            Vector3 p = transform.TransformPoint(LocalOffset) + new Vector3(Random.Range(-Spread, Spread), 0f, Random.Range(-Spread, Spread));
            PuffFx.Dust(p, Size * Random.Range(0.8f, 1.25f), Tint, Life,
                Drift + new Vector3(Random.Range(-0.08f, 0.08f), Random.Range(0f, 0.16f), Random.Range(-0.08f, 0.08f)));
        }
    }

    /// <summary>Fireflies: small yellow-green lights that drift and blink over the grass at night. They show only when it is dark.</summary>
    public class FireflySwarm : MonoBehaviour
    {
        public static readonly List<FireflySwarm> All = new List<FireflySwarm>();
        ParticleSystem? ps;
        bool night;
        /// <summary>Set by the self test so the grass keeps the forced day or night state while the test checks it.</summary>
        [System.NonSerialized] public bool TestOverride;
        public bool NightMode => night;
        /// <summary>Particles alive right now (used by the self test).</summary>
        public int Alive => ps != null ? ps.particleCount : 0;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Awake()
        {
            AssetLibrary.EnsureReady();
            ps = gameObject.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0.1f; main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.13f); main.maxParticles = 40;
            main.startColor = new Color(0.86f, 1f, 0.42f, 1f); main.gravityModifier = 0f;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 6f;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(14f, 1.2f, 14f); sh.position = new Vector3(0f, 0.9f, 0f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.6f; noise.scrollSpeed = 0.25f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            // Blink: fade in, dim, bright again, fade out.
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.2f, 0.55f), new GradientAlphaKey(1f, 0.78f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
            var r = GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetLibrary.Puff;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        /// <summary>Switches the swarm on for night and clears it for day. Called by Update and by the self test.</summary>
        public void Apply(bool isNight)
        {
            night = isNight;
            if (ps == null) return;
            if (isNight) { if (!ps.isPlaying) ps.Play(); }
            else if (ps.isPlaying || ps.particleCount > 0) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void Update()
        {
            if (TestOverride) return;
            var gm = GameManager.I;
            if (gm != null && gm.IsNight != night) Apply(gm.IsNight);
        }
    }
}
