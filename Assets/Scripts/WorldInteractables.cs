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
        float runOverCooldown;
        const float MaxForwardSpeed = 11f, MaxReverseSpeed = 4.5f;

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
        }

        public void EndDriving()
        {
            IsDriving = false; Speed = 0f; steerAngle = 0f; TestDriveInput = false;
            ApplyWheelPose();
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
            FitToGround(pos, yaw, true);
            ApplyWheelPose();
        }

        public void ResetToHome() => SetPose(HomePosition, HomeYaw);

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

        /// <summary>One physics step. fwd: +1 forward, -1 reverse; steerIn: +1 right, -1 left.</summary>
        public void DriveStep(float dt, float fwd, float steerIn, bool brake)
        {
            if (dt <= 0f) return;
            runOverCooldown = Mathf.Max(0f, runOverCooldown - dt);

            // Throttle, brake and reverse
            float targetSpeed, rate;
            if (brake) { targetSpeed = 0f; rate = 16f; }
            else if (fwd > 0.1f) { targetSpeed = MaxSpeed; rate = Speed < -0.1f ? 10f : 4.6f; }
            else if (fwd < -0.1f)
            {
                if (Speed > 0.4f) { targetSpeed = 0f; rate = 9f; }
                else { targetSpeed = -MaxReverseSpeed; rate = 4.2f; }
            }
            else { targetSpeed = 0f; rate = 3.2f; }
            Speed = Mathf.MoveTowards(Speed, targetSpeed, rate * dt);

            // Steering: less lock at high speed
            float maxSteer = Mathf.Lerp(27f, 11f, Mathf.InverseLerp(2f, MaxSpeed, Mathf.Abs(Speed)));
            steerAngle = Mathf.MoveTowards(steerAngle, Mathf.Clamp(steerIn, -1f, 1f) * maxSteer, 95f * dt);
            if (Mathf.Abs(Speed) < 0.05f) return;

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

            // Deep water, buildings, furniture, trees and big rocks stop the vehicle.
            bool blocked = lowest < WorldBuilder.WaterLevel - 0.3f;
            if (blocked) LastBlocker = "deep water";
            if (!blocked)
            {
                Vector3 boxCenter = next + Vector3.up * 1.4f;
                var hits = Physics.OverlapBox(boxCenter, new Vector3(hw, 0.95f, hl), yawRot, Layers.StructureBit | Layers.PlacedBit | Layers.InteractBit, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    var c = hits[i];
                    if (c == null || c.transform.IsChildOf(transform)) continue;
                    if (c.gameObject.layer == Layers.Interact)
                    {
                        // Fiber plants, berry bushes and loot boxes do not stop a vehicle; trees and rock formations do.
                        var node = c.GetComponentInParent<ResourceNode>();
                        if (node == null || (node.Kind != ResourceKind.Wood && node.Kind != ResourceKind.Stone)) continue;
                    }
                    blocked = true; LastBlocker = c.name + " (layer " + c.gameObject.layer + ") at " + c.transform.position.ToString("0.0"); break;
                }
            }
            if (blocked) { BlockedFrames++; Speed = 0f; DriveYaw = newYaw; ApplyWheelPose(); return; }

            DriveYaw = Mathf.Repeat(newYaw, 360f);
            float targetY = (hFL + hFR + hRL + hRR) * 0.25f;
            float pitch = Mathf.Clamp(Mathf.Atan2((hRL + hRR - hFL - hFR) * 0.5f, Mathf.Max(1f, WheelBase)) * Mathf.Rad2Deg, -22f, 22f);
            float roll = Mathf.Clamp(Mathf.Atan2((hFR + hRR - hFL - hRL) * 0.5f, hw * 2f) * Mathf.Rad2Deg, -14f, 14f);
            Quaternion targetRot = Quaternion.Euler(pitch, DriveYaw, roll);
            // Horizontal position is applied directly (a smoothed lerp would slow the vehicle down).
            // Height and tilt are smoothed so the body settles on bumps and slopes.
            float k = 1f - Mathf.Exp(-12f * dt);
            Vector3 targetPos = new Vector3(next.x, Mathf.Lerp(pos.y, targetY, k), next.z);
            transform.SetPositionAndRotation(targetPos, Quaternion.Slerp(transform.rotation, targetRot, k));

            wheelSpin = Mathf.Repeat(wheelSpin + Speed / Mathf.Max(0.1f, WheelRadius) * Mathf.Rad2Deg * dt, 360f);
            HasBeenDriven = true;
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
}
