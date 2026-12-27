using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    public enum NpcRole { Trader, Mechanic, Settler }

    /// <summary>
    /// A friendly villager. Traders swap materials for other items; the mechanic and the settler ask for one
    /// delivery and pay a reward once. Bodies are built from rounded parts, and the stalls and goods use the
    /// project's free Poly Haven models.
    /// </summary>
    public class NpcController : MonoBehaviour
    {
        public string NpcId = "", DisplayName = "Villager", Style = "trader";
        public NpcRole Role = NpcRole.Settler;
        public string Greeting = "";
        public string[] OfferText = new string[0];
        public Cost[][] OfferCosts = new Cost[0][], OfferRewards = new Cost[0][];
        public string QuestTitle = "", QuestDesc = "";
        public Cost[] QuestCosts = new Cost[0], QuestRewards = new Cost[0];
        public bool QuestDone;
        public int TradesDone;
        public float WanderRadius = 1.8f;
        // Combat and theft: villagers can be attacked, knocked out and robbed.
        public Cost[] Stock = new Cost[0], StartStock = new Cost[0];
        public float Health = 60f, MaxHealth = 60f;
        public bool KnockedOut, Angry;
        /// <summary>True after a fatal hit on a knocked-out villager. A dead villager stays down for good and can be searched.</summary>
        public bool Dead;
        public const float KnockedTime = 25f;

        CharacterController cc;
        Vector3 home, wanderTarget;
        float wanderTimer, verticalVel, seed, yaw;
        float downTimer, shoveTimer;
        Transform visual;
        NpcRig rig;
        HumanRig human;
        float walkPhase, walkBlend, headYaw;
        Vector3 visualHome;
        Quaternion visualRot = Quaternion.identity;

        public string RoleName => Role == NpcRole.Trader ? "Trader" : Role == NpcRole.Mechanic ? "Mechanic" : "Settler";
        public bool HasOffers => OfferCosts != null && OfferCosts.Length > 0;
        public bool HasQuest => QuestCosts != null && QuestCosts.Length > 0;
        public string Prompt => $"[E] Talk to {DisplayName} ({RoleName})";
        public string Hint => HasOffers ? DisplayName + " — trade materials for other goods."
            : HasQuest ? DisplayName + " — has a request for you." : "Press [E] to talk.";

        public void Initialize(Transform parent, Vector3 pos, float startYaw)
        {
            transform.SetParent(parent, false); transform.position = pos; home = pos;
            yaw = startYaw; transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            gameObject.layer = Layers.Interact; seed = Random.value * 10f;
            cc = gameObject.AddComponent<CharacterController>();
            cc.height = 1.78f; cc.radius = 0.3f; cc.center = new Vector3(0f, 0.89f, 0f); cc.stepOffset = 0.35f; cc.slopeLimit = 40f;
            visual = BuildVisual(transform, Style).transform;
            rig = visual.GetComponent<NpcRig>();
            human = visual.GetComponent<HumanRig>();
            visualHome = visual.localPosition; visualRot = visual.localRotation;
            wanderTarget = pos; wanderTimer = Random.Range(3f, 7f);
        }

        /// <summary>Returns the villager to the state of a new game (awake, calm, full stock, no trades done).</summary>
        public void ResetState()
        {
            QuestDone = false; TradesDone = 0; Angry = false; KnockedOut = false; Dead = false; downTimer = 0f; shoveTimer = 0f; Health = MaxHealth;
            if (Stock != null && StartStock != null)
                for (int i = 0; i < Stock.Length && i < StartStock.Length; i++) Stock[i] = StartStock[i];
            ApplyDownVisual(false);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Player == null || cc == null || !gm.Started || Dead) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            var player = gm.Player;
            if (KnockedOut)
            {
                // Lying on the ground until the timer ends.
                downTimer -= dt;
                if (downTimer <= 0f) WakeUp();
                return;
            }
            Vector3 pos = transform.position;
            Vector3 to = player.transform.position - pos; to.y = 0f; float dist = to.magnitude;
            if (Angry && !player.IsDead && dist < 1.9f)
            {
                // An attacked villager shoves the player back.
                shoveTimer -= dt;
                if (shoveTimer <= 0f)
                {
                    shoveTimer = 1.7f;
                    player.TakeDamage(5f, DisplayName);
                    gm.Notify(DisplayName + " shoves you back!", 2f);
                }
            }
            Vector3 move = Vector3.zero; float speed = 0f;

            if (dist < 4.2f && !player.IsDead)
            {
                // Stop and face the player while talking or when the player is close.
                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 240f * dt);
            }
            else
            {
                wanderTimer -= dt;
                Vector3 flat = new Vector3(wanderTarget.x - pos.x, 0f, wanderTarget.z - pos.z);
                if (flat.magnitude < 0.35f || wanderTimer <= 0f) PickWanderTarget();
                flat = new Vector3(wanderTarget.x - pos.x, 0f, wanderTarget.z - pos.z);
                if (wanderTimer > 0f && flat.magnitude > 0.05f)
                {
                    move = flat.normalized; speed = 0.8f;
                    yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg, 160f * dt);
                }
            }

            if (cc.isGrounded && verticalVel < 0f) verticalVel = -2f;
            verticalVel -= 20f * dt;
            Vector3 step = move * speed * dt + Vector3.up * (verticalVel * dt);
            Vector3 next = pos + new Vector3(step.x, 0f, step.z);
            if (WorldBuilder.HeightAt(next.x, next.z) < WorldBuilder.WaterLevel + 0.2f || Vector3.Distance(next, new Vector3(home.x, next.y, home.z)) > WanderRadius + 1.0f)
            {
                PickWanderTarget(); step = new Vector3(0f, verticalVel * dt, 0f);
            }
            cc.Move(step);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Animate(dt, move.sqrMagnitude > 0.01f && speed > 0.05f, to, dist);
        }

        /// <summary>Walk cycle, idle breathing and head turn toward the player.</summary>
        void Animate(float dt, bool walking, Vector3 toPlayer, float dist)
        {
            if (human != null) { AnimateHuman(dt, walking, toPlayer, dist); return; }
            if (rig == null || dt <= 0f) return;
            walkBlend = Mathf.MoveTowards(walkBlend, walking ? 1f : 0f, dt * 5f);
            if (walking || walkBlend > 0.01f) walkPhase += dt * 7.6f;
            float t = Time.time + seed;
            float swing = Mathf.Sin(walkPhase) * 0.45f * walkBlend;
            if (rig.LegL != null) rig.LegL.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (rig.LegR != null) rig.LegR.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (rig.ShinL != null) rig.ShinL.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(walkPhase + 0.7f)) * 0.6f * walkBlend + 0.03f * walkBlend, 0f, 0f);
            if (rig.ShinR != null) rig.ShinR.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(walkPhase + Mathf.PI + 0.7f)) * 0.6f * walkBlend + 0.03f * walkBlend, 0f, 0f);
            if (rig.Body != null)
            {
                float bob = Mathf.Abs(Mathf.Sin(walkPhase)) * 0.035f * walkBlend;
                float breathe = Mathf.Sin(t * 1.7f) * 0.006f * (1f - walkBlend);
                float shift = Mathf.Sin(t * 0.55f) * 0.012f * (1f - walkBlend);
                rig.Body.localPosition = new Vector3(shift, bob + breathe, 0f);
                rig.Body.localRotation = Quaternion.Euler(4f * walkBlend, 0f, Mathf.Sin(t * 0.55f) * 1.2f * (1f - walkBlend));
            }
            float armAmp = 0.38f * walkBlend;
            float idleSway = Mathf.Sin(t * 1.2f) * 0.035f * (1f - walkBlend);
            // An angry villager lifts both arms when the player is close.
            float raise = Angry && dist < 2f ? 0.55f + Mathf.Sin(t * 9f) * 0.2f : 0f;
            if (rig.ArmL != null) rig.ArmL.localRotation = Quaternion.Euler(swing * armAmp + idleSway - raise, 0f, -7f - raise * 35f);
            if (rig.ArmR != null) rig.ArmR.localRotation = Quaternion.Euler(-swing * armAmp - idleSway - raise, 0f, 7f + raise * 35f);
            float elbow = 0.14f + 0.22f * walkBlend + Mathf.Sin(walkPhase * 2f) * 0.05f * walkBlend;
            if (rig.ForeL != null) rig.ForeL.localRotation = Quaternion.Euler(-elbow, 0f, 0f);
            if (rig.ForeR != null) rig.ForeR.localRotation = Quaternion.Euler(-elbow - Mathf.Max(0f, -swing) * 0.3f, 0f, 0f);
            if (rig.Head != null)
            {
                float targetYaw = 0f;
                if (dist < 5.5f && dist > 0.01f)
                {
                    float a = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
                    targetYaw = Mathf.Clamp(Mathf.DeltaAngle(yaw, a), -52f, 52f);
                }
                float idleYaw = Mathf.Sin(t * 0.33f) * 9f * (dist >= 5.5f ? 1f : 0.25f);
                headYaw = Mathf.LerpAngle(headYaw, targetYaw + idleYaw, dt * 5f);
                float nod = Mathf.Sin(t * 0.8f) * 2.2f;
                rig.Head.localRotation = Quaternion.Euler(nod, headYaw, 0f);
            }
        }

        void PickWanderTarget()
        {
            Vector2 p = Random.insideUnitCircle * WanderRadius;
            wanderTarget = home + new Vector3(p.x, 0f, p.y);
            wanderTimer = Random.Range(3.5f, 8f);
        }

        // ------------------------------------------------------------------------------------
        // Combat and theft
        // ------------------------------------------------------------------------------------
        /// <summary>A weapon hit. Two hits knock a villager out; they stay angry after they wake. A hit on a
        /// knocked-out villager is fatal: they stay down and the body can be searched.</summary>
        public void TakeHit(float dmg, PlayerController p)
        {
            var gm = GameManager.I;
            if (Dead) return;
            if (KnockedOut) { Kill(gm); return; }
            Health -= dmg; Angry = true; shoveTimer = 0.5f;
            Vector3 to = p.transform.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f) yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            if (Health <= 0f)
            {
                Health = 0f; KnockedOut = true; downTimer = KnockedTime;
                ApplyDownVisual(true);
                gm?.Notify(DisplayName + " is knocked out! Press [R] to steal from them, or hit them again to finish it off.", 4f);
            }
            else
            {
                gm?.Notify(DisplayName + " is hurt (" + Mathf.CeilToInt(Health) + " of " + Mathf.CeilToInt(MaxHealth) + " hp left). They will remember that.", 3f);
            }
        }

        public void WakeUp()
        {
            if (Dead) return;
            KnockedOut = false; downTimer = 0f; Health = MaxHealth;
            ApplyDownVisual(false);
        }

        /// <summary>Kills a knocked-out villager. The body stays where it fell and can be searched.</summary>
        void Kill(GameManager? gm)
        {
            if (Dead) return;
            Dead = true; KnockedOut = false; downTimer = 0f; Health = 0f;
            ApplyDownVisual(true);
            gm?.Notify(DisplayName + " is dead.", 4f);
        }

        /// <summary>Puts a saved dead villager back on the ground, without a message.</summary>
        public void SetDeadState()
        {
            Dead = true; KnockedOut = false; downTimer = 0f; Health = 0f;
            ApplyDownVisual(true);
        }

        void ApplyDownVisual(bool down)
        {
            if (visual == null) return;
            visual.localRotation = down ? visualRot * Quaternion.Euler(-82f, 0f, 0f) : visualRot;
            visual.localPosition = down ? visualHome + new Vector3(0f, 0.14f, -0.1f) : visualHome;
            // Put a downed human's limbs back to the rest pose so the arms do not stay raised while lying down.
            if (down && human != null)
            {
                human.Pose(HumanRig.ThighL, 0f); human.Pose(HumanRig.ThighR, 0f);
                human.Pose(HumanRig.CalfL, 0f); human.Pose(HumanRig.CalfR, 0f);
                human.Pose(HumanRig.FootL, 0f); human.Pose(HumanRig.FootR, 0f);
                human.Pose(HumanRig.ArmL, 0f, 0f, 38f); human.Pose(HumanRig.ArmR, 0f, 0f, -38f);
                human.Pose(HumanRig.ForeL, -10f); human.Pose(HumanRig.ForeR, -10f);
            }
        }

        /// <summary>Takes one item from a knocked-out villager's stock. Returns false and says why when it fails.</summary>
        public bool TrySteal(InventorySystem inv, out string msg)
        {
            msg = "";
            if (!KnockedOut && !Dead) { msg = DisplayName + " is awake. Knock them out first."; return false; }
            if (Stock != null)
            {
                for (int i = 0; i < Stock.Length; i++)
                {
                    if (Stock[i].amount <= 0) continue;
                    if (!CanReceive(inv, new[] { new Cost(Stock[i].item, 1) })) { msg = "Your backpack is full."; return false; }
                    inv.Add(Stock[i].item, 1);
                    Stock[i].amount--;
                    msg = (Dead ? "Took 1 " : "Stole 1 ") + ItemCatalog.Get(Stock[i].item).Name + " from " + DisplayName + ".";
                    return true;
                }
            }
            msg = "There is nothing left to take from " + DisplayName + ".";
            return false;
        }

        public int StockTotal()
        {
            int n = 0;
            if (Stock != null) for (int i = 0; i < Stock.Length; i++) n += Mathf.Max(0, Stock[i].amount);
            return n;
        }

        // ------------------------------------------------------------------------------------
        // Trading and requests
        // ------------------------------------------------------------------------------------
        public bool CanAffordOffer(int index, InventorySystem inv)
            => index >= 0 && index < OfferCosts.Length && inv.CanAfford(OfferCosts[index]);

        public bool TryOffer(int index, InventorySystem inv, out string msg)
        {
            msg = "";
            if (Angry) { msg = DisplayName + " refuses to trade with you."; return false; }
            if (index < 0 || index >= OfferCosts.Length || index >= OfferRewards.Length) return false;
            if (!inv.CanAfford(OfferCosts[index])) { msg = "Missing materials for: " + OfferText[index]; return false; }
            if (!CanReceive(inv, OfferRewards[index])) { msg = "Your backpack is full."; return false; }
            inv.Spend(OfferCosts[index]);
            Grant(inv, OfferRewards[index]);
            TradesDone++;
            msg = $"{DisplayName}: \"Pleasure doing business.\"";
            return true;
        }

        public bool TryCompleteQuest(InventorySystem inv, out string msg)
        {
            msg = "";
            if (!HasQuest) return false;
            if (Angry) { msg = DisplayName + " does not want your help now."; return false; }
            if (QuestDone) { msg = $"{DisplayName}: \"Thank you again for your help.\""; return false; }
            if (!inv.CanAfford(QuestCosts)) { msg = "You still need: " + CostText(QuestCosts); return false; }
            if (!CanReceive(inv, QuestRewards)) { msg = "Your backpack is full. Free some space first."; return false; }
            inv.Spend(QuestCosts);
            Grant(inv, QuestRewards);
            QuestDone = true;
            msg = $"{DisplayName}: \"Thank you! Take this.\"";
            return true;
        }

        static void Grant(InventorySystem inv, Cost[] items)
        {
            for (int i = 0; i < items.Length; i++) inv.Add(items[i].item, items[i].amount);
        }

        /// <summary>True when all items fit in the backpack (used stacks plus free slots).</summary>
        public static bool CanReceive(InventorySystem inv, Cost[] items)
        {
            if (items == null || items.Length == 0) return true;
            int empty = 0; var room = new Dictionary<ItemId, int>();
            for (int i = 0; i < InventorySystem.SlotCount; i++)
            {
                var s = inv.Slots[i];
                if (s.count <= 0) { empty++; continue; }
                int r = ItemCatalog.MaxStack - s.count; if (r <= 0) continue;
                room[s.item] = room.TryGetValue(s.item, out int cur) ? cur + r : r;
            }
            var need = new Dictionary<ItemId, int>();
            for (int i = 0; i < items.Length; i++) need[items[i].item] = need.TryGetValue(items[i].item, out int cur) ? cur + items[i].amount : items[i].amount;
            int newSlots = 0;
            foreach (var kv in need)
            {
                int left = kv.Value - (room.TryGetValue(kv.Key, out int have) ? have : 0);
                if (left > 0) newSlots += (left + ItemCatalog.MaxStack - 1) / ItemCatalog.MaxStack;
            }
            return newSlots <= empty;
        }

        public static string CostText(Cost[] costs)
        {
            if (costs == null || costs.Length == 0) return "nothing";
            var s = "";
            for (int i = 0; i < costs.Length; i++)
            {
                if (i > 0) s += "  ";
                s += $"{ItemCatalog.Get(costs[i].item).Name} x{costs[i].amount}";
            }
            return s;
        }

        /// <summary>Drives the skeleton of a realistic human model: walk cycle, breathing, arm lift and head turn.</summary>
        void AnimateHuman(float dt, bool walking, Vector3 toPlayer, float dist)
        {
            if (dt <= 0f) return;
            walkBlend = Mathf.MoveTowards(walkBlend, walking ? 1f : 0f, dt * 5f);
            if (walking || walkBlend > 0.01f) walkPhase += dt * 7.8f;
            float t = Time.time + seed;
            float th = Mathf.Sin(walkPhase);
            // Legs: thighs swing, calves bend on the lift, feet roll.
            human.Pose(HumanRig.ThighL, -th * 34f * walkBlend);
            human.Pose(HumanRig.ThighR, th * 34f * walkBlend);
            human.Pose(HumanRig.CalfL, Mathf.Max(0f, Mathf.Sin(walkPhase + 1.0f)) * 48f * walkBlend + 3f * walkBlend);
            human.Pose(HumanRig.CalfR, Mathf.Max(0f, Mathf.Sin(walkPhase + Mathf.PI + 1.0f)) * 48f * walkBlend + 3f * walkBlend);
            human.Pose(HumanRig.FootL, Mathf.Sin(walkPhase + 1.5f) * 10f * walkBlend);
            human.Pose(HumanRig.FootR, Mathf.Sin(walkPhase + Mathf.PI + 1.5f) * 10f * walkBlend);
            // Torso: breathing when idle, hip sway and a small forward lean when walking.
            float breathe = Mathf.Sin(t * 1.7f) * 1.8f * (1f - walkBlend);
            human.Pose(HumanRig.Pelvis, 0f, Mathf.Sin(walkPhase) * 5f * walkBlend, Mathf.Sin(t * 0.55f) * 1.2f * (1f - walkBlend));
            human.Pose(HumanRig.Spine1, 2.5f * walkBlend + breathe * 0.4f, -Mathf.Sin(walkPhase) * 4f * walkBlend);
            human.Pose(HumanRig.Spine2, 2.5f * walkBlend + breathe);
            // Arms: rest down along the body, swing opposite the legs, lift when angry.
            float armSwing = th * 26f * walkBlend;
            float idleArm = Mathf.Sin(t * 1.25f) * 2.5f * (1f - walkBlend);
            float raise = Angry && dist < 2.2f ? 0.6f + Mathf.Sin(t * 9f) * 0.15f : 0f;
            human.Pose(HumanRig.ArmL, armSwing + idleArm - raise * 85f, 0f, 38f);
            human.Pose(HumanRig.ArmR, -armSwing - idleArm - raise * 85f, 0f, -38f);
            human.Pose(HumanRig.ForeL, -(12f + 18f * walkBlend + Mathf.Max(0f, -th) * 14f * walkBlend + raise * 35f));
            human.Pose(HumanRig.ForeR, -(12f + 18f * walkBlend + Mathf.Max(0f, th) * 14f * walkBlend + raise * 35f));
            // Head: look toward the player when close, small idle nod otherwise.
            float targetYaw = 0f;
            if (dist < 5.5f && dist > 0.01f)
            {
                float a = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
                targetYaw = Mathf.Clamp(Mathf.DeltaAngle(yaw, a), -48f, 48f);
            }
            float idleYaw = Mathf.Sin(t * 0.33f) * 8f * (dist >= 5.5f ? 1f : 0.25f);
            headYaw = Mathf.LerpAngle(headYaw, targetYaw + idleYaw, dt * 5f);
            float headPitch = Mathf.Sin(t * 0.8f) * 2.5f + (dist < 4.2f ? 4f : 0f);
            human.Pose(HumanRig.Head, headPitch, headYaw);
        }

        // ------------------------------------------------------------------------------------
        // Visual: a realistic human from the free Survivalist Asset Store pack (see TryBuildHuman).
        // The old rounded figure stays as a fallback when the model is missing.
        // ------------------------------------------------------------------------------------
        static GameObject BuildVisual(Transform parent, string style)
        {
            var human = TryBuildHuman(parent, style);
            if (human != null) return human;
            return BuildBlockVisual(parent, style);
        }

        static GameObject TryBuildHuman(Transform parent, string style)
        {
            int variant = style == "trader" ? 2 : style == "mechanic" ? 3 : 1;
            var src = Resources.Load<GameObject>("Survivalist/Prefab/Survivalist (" + variant + ")");
            if (src == null) return null;
            var model = Object.Instantiate(src);   // detached at the origin, so the bind-pose renderer bounds are in world space
            model.name = "HumanModel";
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.name.Contains("FPS")) { smr.gameObject.SetActive(false); continue; }   // first-person arms are not used by villagers
                smr.updateWhenOffscreen = true;
            }
            foreach (var a in model.GetComponentsInChildren<Animator>(true)) a.enabled = false;

            var root = new GameObject("Visual_" + style); root.transform.SetParent(parent, false);
            root.layer = Layers.Interact;

            // Normalise the height and put the feet on the visual root origin.
            Bounds b = new Bounds(); bool first = true;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (r is SkinnedMeshRenderer s && !s.gameObject.activeInHierarchy) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            float targetH = style == "settler" ? 1.7f : style == "mechanic" ? 1.8f : 1.76f;
            float scale = (!first && b.size.y > 0.05f) ? targetH / b.size.y : 1f;
            model.transform.SetParent(root.transform, false);
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = first ? Vector3.zero : new Vector3(-b.center.x, -b.min.y, -b.center.z) * scale;

            // Safety net: if a material is still on the built-in Standard shader, rebuild it as URP Lit at runtime.
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) EnsureUrpMaterial(smr);

            // Find the skeleton and store the rest pose plus the character axes in each bone's local space.
            var rig = root.AddComponent<HumanRig>();
            rig.Bones = new Transform[HumanRig.Count]; rig.Rest = new Quaternion[HumanRig.Count];
            rig.Right = new Vector3[HumanRig.Count]; rig.Up = new Vector3[HumanRig.Count]; rig.Fwd = new Vector3[HumanRig.Count];
            Vector3 rightW = model.transform.right, upW = model.transform.up, fwdW = model.transform.forward;
            for (int i = 0; i < HumanRig.Count; i++)
            {
                Transform bone = FindBone(model.transform, HumanRig.BoneNames[i]);
                rig.Bones[i] = bone;
                if (bone == null) continue;
                rig.Rest[i] = bone.localRotation;
                rig.Right[i] = bone.InverseTransformDirection(rightW);
                rig.Up[i] = bone.InverseTransformDirection(upW);
                rig.Fwd[i] = bone.InverseTransformDirection(fwdW);
            }
            rig.Height = targetH;
            LogHumanRig(style, rig);
            return root;
        }

        static void LogHumanRig(string style, HumanRig rig)
        {
            int found = 0; var missing = new System.Text.StringBuilder();
            for (int i = 0; i < rig.Bones.Length; i++)
            {
                if (rig.Bones[i] != null) found++;
                else { if (missing.Length > 0) missing.Append(','); missing.Append(HumanRig.BoneNames[i]); }
            }
            Debug.Log("[Vanlife] Human villager '" + style + "' bones " + found + "/" + rig.Bones.Length + (missing.Length > 0 ? " missing: " + missing : ""));
        }

        static Transform FindBone(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var r = FindBone(t.GetChild(i), name); if (r != null) return r; }
            return null;
        }

        static void EnsureUrpMaterial(SkinnedMeshRenderer smr)
        {
            var mats = smr.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || (m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline/"))) continue;
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit == null) continue;
                var nm = new Material(lit) { name = m.name };
                Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                Texture metal = m.HasProperty("_MetallicGlossMap") ? m.GetTexture("_MetallicGlossMap") : null;
                Texture occ = m.HasProperty("_OcclusionMap") ? m.GetTexture("_OcclusionMap") : null;
                nm.SetColor("_BaseColor", m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white);
                if (main != null) nm.SetTexture("_BaseMap", main);
                if (bump != null) { nm.SetTexture("_BumpMap", bump); nm.SetFloat("_BumpScale", 1f); nm.EnableKeyword("_NORMALMAP"); }
                if (metal != null) { nm.SetTexture("_MetallicGlossMap", metal); nm.SetFloat("_Metallic", 1f); nm.SetFloat("_Smoothness", 1f); nm.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                else { nm.SetFloat("_Metallic", m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f); nm.SetFloat("_Smoothness", m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") * 0.85f : 0.35f); }
                if (occ != null) { nm.SetTexture("_OcclusionMap", occ); nm.EnableKeyword("_OCCLUSIONMAP"); }
                mats[i] = nm; changed = true;
            }
            if (changed) smr.sharedMaterials = mats;
        }

        // ------------------------------------------------------------------------------------
        // Fallback visual: a rounded humanoid, about 1.78 m tall, with a face, hair and clothing details
        // ------------------------------------------------------------------------------------
        static GameObject BuildBlockVisual(Transform parent, string style)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("Visual_" + style); root.transform.SetParent(parent, false);
            var rig = root.AddComponent<NpcRig>();
            Material skin = AssetLibrary.Skin;
            Material pants, shirt, jacket, hair, boots = AssetLibrary.Leather;
            Material shirtAccent = AssetLibrary.FabricLight;
            bool cap = false, beanie = false, scarf = false, apron = false, overalls = false, coat = false, rolledSleeves = false;
            switch (style)
            {
                case "trader": pants = AssetLibrary.FabricDark; shirt = AssetLibrary.FabricLight; jacket = AssetLibrary.AccentTeal; hair = AssetLibrary.WoodDark; scarf = true; apron = true; rolledSleeves = true; break;
                case "mechanic": pants = AssetLibrary.BluePlastic; shirt = AssetLibrary.FabricLight; jacket = AssetLibrary.BluePlastic; hair = AssetLibrary.MetalDark; cap = true; overalls = true; break;
                default: pants = AssetLibrary.FabricDark; shirt = AssetLibrary.AccentRed; jacket = AssetLibrary.Cream; hair = AssetLibrary.WoodTrim; apron = true; beanie = true; coat = true; rolledSleeves = true; break;
            }
            float vs = style == "settler" ? 0.94f : 1f;
            float hipY = 0.94f;
            var t = root.transform;

            // ---- Legs: hip pivot, thigh, knee pivot, shin, boot and sole ----
            for (int side = -1; side <= 1; side += 2)
            {
                var hip = new GameObject(side < 0 ? "LegL" : "LegR"); hip.transform.SetParent(t, false);
                hip.transform.localPosition = new Vector3(side * 0.105f * vs, hipY, 0f);
                VisualFactory.Round(hip.transform, "Thigh", new Vector3(0f, -0.22f, 0f), new Vector3(0.165f * vs, 0.47f, 0.185f), 0.075f, pants);
                if (overalls) VisualFactory.Round(hip.transform, "ThighPatch", new Vector3(0f, -0.3f, 0.07f), new Vector3(0.13f, 0.16f, 0.08f), 0.03f, jacket);
                var knee = new GameObject("Knee"); knee.transform.SetParent(hip.transform, false);
                knee.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                VisualFactory.Round(knee.transform, "Shin", new Vector3(0f, -0.2f, 0f), new Vector3(0.14f * vs, 0.43f, 0.16f), 0.062f, pants);
                VisualFactory.Round(knee.transform, "Boot", new Vector3(0f, -0.4f, 0.035f), new Vector3(0.145f, 0.14f, 0.28f), 0.05f, boots);
                VisualFactory.Round(knee.transform, "BootSole", new Vector3(0f, -0.465f, 0.035f), new Vector3(0.15f, 0.04f, 0.29f), 0.015f, AssetLibrary.Rubber);
                VisualFactory.Round(knee.transform, "BootToe", new Vector3(0f, -0.43f, 0.12f), new Vector3(0.14f, 0.075f, 0.12f), 0.03f, boots);
                if (side < 0) { rig.LegL = hip.transform; rig.ShinL = knee.transform; } else { rig.LegR = hip.transform; rig.ShinR = knee.transform; }
            }

            // ---- Body group: hips, belt, torso, clothes ----
            var body = new GameObject("Body"); body.transform.SetParent(t, false);
            body.transform.localPosition = new Vector3(0f, hipY, 0f);
            rig.Body = body.transform;
            var b = body.transform;
            VisualFactory.Round(b, "Hips", new Vector3(0f, 0.02f, 0f), new Vector3(0.37f * vs, 0.24f, 0.24f), 0.085f, pants);
            VisualFactory.Round(b, "Belt", new Vector3(0f, 0.11f, 0f), new Vector3(0.39f * vs, 0.065f, 0.255f), 0.03f, AssetLibrary.Leather);
            VisualFactory.Round(b, "Buckle", new Vector3(0f, 0.11f, 0.13f), new Vector3(0.06f, 0.055f, 0.025f), 0.012f, AssetLibrary.Chrome);
            if (apron) VisualFactory.Round(b, "ApronSkirt", new Vector3(0f, -0.06f, 0.115f), new Vector3(0.3f * vs, 0.4f, 0.045f), 0.025f, jacket, new Vector3(4f, 0f, 0f));
            if (coat) VisualFactory.Round(b, "CoatSkirt", new Vector3(0f, -0.08f, -0.005f), new Vector3(0.39f * vs, 0.36f, 0.27f), 0.085f, jacket);
            VisualFactory.Round(b, "Torso", new Vector3(0f, 0.32f, 0f), new Vector3(0.4f * vs, 0.44f, 0.245f), 0.09f, shirt);
            if (overalls)
            {
                VisualFactory.Round(b, "Bib", new Vector3(0f, 0.34f, 0.105f), new Vector3(0.27f * vs, 0.3f, 0.07f), 0.035f, jacket);
                for (int side = -1; side <= 1; side += 2)
                    VisualFactory.Round(b, "Strap", new Vector3(side * 0.105f * vs, 0.46f, 0.06f), new Vector3(0.06f, 0.28f, 0.17f), 0.022f, jacket, new Vector3(0f, 0f, side * 6f));
                VisualFactory.Round(b, "BibPocket", new Vector3(0f, 0.33f, 0.142f), new Vector3(0.16f, 0.11f, 0.02f), 0.01f, AssetLibrary.BluePlastic);
                VisualFactory.Box(b, "PocketPen", new Vector3(0.04f, 0.36f, 0.154f), new Vector3(0.018f, 0.07f, 0.012f), AssetLibrary.AccentRed);
            }
            if (apron)
            {
                VisualFactory.Round(b, "ApronBib", new Vector3(0f, 0.34f, 0.118f), new Vector3(0.27f * vs, 0.36f, 0.055f), 0.03f, jacket);
                VisualFactory.Round(b, "ApronPocket", new Vector3(0f, 0.2f, 0.142f), new Vector3(0.17f, 0.11f, 0.022f), 0.01f, AssetLibrary.AccentTeal);
                VisualFactory.Box(b, "ApronTag", new Vector3(0f, 0.34f, 0.15f), new Vector3(0.075f, 0.03f, 0.012f), AssetLibrary.Cream);
                for (int side = -1; side <= 1; side += 2)
                    VisualFactory.Round(b, "ApronTie", new Vector3(side * 0.14f * vs, 0.1f, 0.09f), new Vector3(0.045f, 0.035f, 0.09f), 0.015f, jacket, new Vector3(0f, side * -30f, 0f));
            }
            if (coat)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    VisualFactory.Round(b, "CoatFront", new Vector3(side * 0.155f * vs, 0.33f, 0.1f), new Vector3(0.13f, 0.46f, 0.075f), 0.03f, jacket);
                    VisualFactory.Round(b, "Lapel", new Vector3(side * 0.08f * vs, 0.45f, 0.125f), new Vector3(0.075f, 0.2f, 0.035f), 0.018f, AssetLibrary.Cream, new Vector3(0f, 0f, side * -14f));
                }
                for (int i = 0; i < 3; i++) VisualFactory.Prim(b, PrimitiveType.Sphere, "Button", new Vector3(0f, 0.24f + i * 0.085f, 0.14f), Vector3.one * 0.028f, AssetLibrary.WoodDark);
            }
            else
            {
                for (int side = -1; side <= 1; side += 2)
                    VisualFactory.Round(b, "Collar", new Vector3(side * 0.055f * vs, 0.52f, 0.075f), new Vector3(0.09f, 0.06f, 0.085f), 0.025f, shirtAccent, new Vector3(18f, 0f, side * -18f));
                VisualFactory.Box(b, "Zip", new Vector3(0f, 0.33f, 0.124f), new Vector3(0.016f, 0.36f, 0.012f), AssetLibrary.MetalDark);
            }
            VisualFactory.Round(b, "Shoulders", new Vector3(0f, 0.49f, 0f), new Vector3(0.46f * vs, 0.15f, 0.235f), 0.07f, coat ? jacket : shirt);

            // ---- Arms: shoulder pivot, upper arm, elbow pivot, forearm, cuff, hand ----
            for (int side = -1; side <= 1; side += 2)
            {
                Material sleeve = style == "mechanic" ? jacket : (coat ? jacket : shirt);
                var arm = new GameObject(side < 0 ? "ArmL" : "ArmR"); arm.transform.SetParent(b, false);
                arm.transform.localPosition = new Vector3(side * 0.255f * vs, 0.47f, 0f);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, side * 7f);   // arms hang a little away from the body
                VisualFactory.Round(arm.transform, "UpperArm", new Vector3(0f, -0.14f, 0f), new Vector3(0.12f * vs, 0.3f, 0.14f), 0.05f, sleeve);
                var fore = new GameObject("Fore"); fore.transform.SetParent(arm.transform, false);
                fore.transform.localPosition = new Vector3(0f, -0.27f, 0f);
                VisualFactory.Round(fore.transform, "ForeArm", new Vector3(0f, -0.12f, 0f), new Vector3(0.098f * vs, 0.27f, 0.112f), 0.045f, rolledSleeves ? skin : sleeve);
                VisualFactory.Round(fore.transform, "Cuff", new Vector3(0f, -0.01f, 0f), new Vector3(0.128f * vs, 0.055f, 0.145f), 0.022f, sleeve);
                VisualFactory.Round(fore.transform, "Hand", new Vector3(0f, -0.28f, 0.01f), new Vector3(0.085f, 0.115f, 0.095f), 0.04f, skin);
                VisualFactory.Round(fore.transform, "Thumb", new Vector3(side * -0.035f, -0.265f, 0.045f), new Vector3(0.032f, 0.07f, 0.035f), 0.014f, skin, new Vector3(20f, 0f, side * 20f));
                if (side < 0) { rig.ArmL = arm.transform; rig.ForeL = fore.transform; } else { rig.ArmR = arm.transform; rig.ForeR = fore.transform; }
            }

            // ---- Neck and head ----
            VisualFactory.Round(b, "Neck", new Vector3(0f, 0.55f, 0f), new Vector3(0.115f, 0.12f, 0.115f), 0.04f, skin);
            var head = new GameObject("Head"); head.transform.SetParent(b, false);
            head.transform.localPosition = new Vector3(0f, 0.58f, 0.005f);
            rig.Head = head.transform;
            var h = head.transform;
            VisualFactory.Round(h, "Head", new Vector3(0f, 0.13f, 0f), new Vector3(0.235f, 0.28f, 0.25f), 0.1f, skin);
            VisualFactory.Round(h, "Jaw", new Vector3(0f, 0.035f, 0.035f), new Vector3(0.18f, 0.11f, 0.19f), 0.05f, skin);
            VisualFactory.Round(h, "Nose", new Vector3(0f, 0.115f, 0.128f), new Vector3(0.05f, 0.078f, 0.06f), 0.022f, skin);
            VisualFactory.Round(h, "NoseTip", new Vector3(0f, 0.095f, 0.152f), new Vector3(0.042f, 0.03f, 0.03f), 0.014f, skin);
            for (int side = -1; side <= 1; side += 2)
            {
                VisualFactory.Round(h, "Ear", new Vector3(side * 0.122f, 0.13f, 0f), new Vector3(0.03f, 0.078f, 0.052f), 0.014f, skin);
                // Eye: white, iris, pupil, upper lid and brow
                VisualFactory.Prim(h, PrimitiveType.Sphere, "EyeWhite", new Vector3(side * 0.05f, 0.16f, 0.108f), new Vector3(0.036f, 0.028f, 0.022f), AssetLibrary.EyeWhite, default, false, -1, false);
                VisualFactory.Prim(h, PrimitiveType.Sphere, "Iris", new Vector3(side * 0.05f, 0.159f, 0.118f), Vector3.one * 0.02f, AssetLibrary.IrisAmber, default, false, -1, false);
                VisualFactory.Prim(h, PrimitiveType.Sphere, "Pupil", new Vector3(side * 0.05f, 0.159f, 0.127f), Vector3.one * 0.011f, AssetLibrary.Pupil, default, false, -1, false);
                VisualFactory.Round(h, "Lid", new Vector3(side * 0.05f, 0.176f, 0.11f), new Vector3(0.045f, 0.012f, 0.03f), 0.006f, hair, new Vector3(0f, 0f, side * -5f));
                VisualFactory.Round(h, "Brow", new Vector3(side * 0.052f, 0.202f, 0.112f), new Vector3(0.066f, 0.017f, 0.026f), 0.007f, hair, new Vector3(0f, 0f, side * -8f));
                VisualFactory.Round(h, "Cheek", new Vector3(side * 0.062f, 0.09f, 0.1f), new Vector3(0.065f, 0.05f, 0.035f), 0.02f, skin);
            }
            VisualFactory.Round(h, "Mouth", new Vector3(0f, 0.062f, 0.113f), new Vector3(0.078f, 0.02f, 0.03f), 0.009f, AssetLibrary.Lips);
            VisualFactory.Round(h, "LowerLip", new Vector3(0f, 0.048f, 0.11f), new Vector3(0.06f, 0.018f, 0.028f), 0.008f, skin);

            // ---- Hair or headwear ----
            if (cap)
            {
                VisualFactory.Round(h, "Cap", new Vector3(0f, 0.262f, 0f), new Vector3(0.268f, 0.12f, 0.285f), 0.055f, AssetLibrary.MetalDark);
                VisualFactory.Round(h, "CapBand", new Vector3(0f, 0.222f, 0f), new Vector3(0.27f, 0.04f, 0.287f), 0.018f, AssetLibrary.BlackPlastic);
                VisualFactory.Round(h, "CapBrim", new Vector3(0f, 0.222f, 0.165f), new Vector3(0.22f, 0.026f, 0.14f), 0.012f, AssetLibrary.MetalDark, new Vector3(9f, 0f, 0f));
                VisualFactory.Prim(h, PrimitiveType.Sphere, "CapButton", new Vector3(0f, 0.322f, 0f), Vector3.one * 0.03f, AssetLibrary.MetalDark);
                for (int side = -1; side <= 1; side += 2)
                    VisualFactory.Round(h, "Sideburn", new Vector3(side * 0.108f, 0.17f, 0.01f), new Vector3(0.04f, 0.11f, 0.1f), 0.02f, hair);
            }
            else if (beanie)
            {
                VisualFactory.Round(h, "Beanie", new Vector3(0f, 0.278f, 0f), new Vector3(0.272f, 0.15f, 0.288f), 0.065f, AssetLibrary.AccentRed);
                VisualFactory.Round(h, "BeanieCuff", new Vector3(0f, 0.228f, 0f), new Vector3(0.278f, 0.06f, 0.294f), 0.028f, AssetLibrary.FabricDark);
                VisualFactory.Prim(h, PrimitiveType.Sphere, "BeanieBobble", new Vector3(0f, 0.37f, 0f), Vector3.one * 0.075f, AssetLibrary.FabricLight);
                VisualFactory.Round(h, "HairBack", new Vector3(0f, 0.14f, -0.095f), new Vector3(0.25f, 0.28f, 0.1f), 0.045f, hair);
                for (int side = -1; side <= 1; side += 2)
                    VisualFactory.Round(h, "HairLock", new Vector3(side * 0.105f, 0.14f, 0.015f), new Vector3(0.06f, 0.3f, 0.11f), 0.028f, hair);
            }
            else
            {
                VisualFactory.Round(h, "Hair", new Vector3(0f, 0.252f, -0.005f), new Vector3(0.26f, 0.12f, 0.275f), 0.055f, hair);
                VisualFactory.Round(h, "HairBack", new Vector3(0f, 0.14f, -0.1f), new Vector3(0.248f, 0.28f, 0.1f), 0.04f, hair);
                VisualFactory.Round(h, "Fringe", new Vector3(0f, 0.222f, 0.1f), new Vector3(0.215f, 0.055f, 0.055f), 0.022f, hair, new Vector3(12f, 0f, 0f));
                VisualFactory.Prim(h, PrimitiveType.Sphere, "HairBun", new Vector3(0f, 0.2f, -0.155f), new Vector3(0.12f, 0.12f, 0.1f), hair);
                for (int side = -1; side <= 1; side += 2)
                    VisualFactory.Round(h, "HairStrand", new Vector3(side * 0.115f, 0.14f, 0.02f), new Vector3(0.04f, 0.22f, 0.09f), 0.02f, hair);
            }
            if (scarf)
            {
                VisualFactory.Round(b, "Scarf", new Vector3(0f, 0.53f, 0.005f), new Vector3(0.3f, 0.11f, 0.275f), 0.05f, AssetLibrary.AccentRed);
                VisualFactory.Round(b, "ScarfEnd", new Vector3(0.09f, 0.4f, 0.125f), new Vector3(0.085f, 0.28f, 0.055f), 0.025f, AssetLibrary.AccentRed, new Vector3(6f, 0f, -8f));
                VisualFactory.Round(b, "ScarfStripe", new Vector3(0.09f, 0.36f, 0.152f), new Vector3(0.088f, 0.035f, 0.02f), 0.008f, AssetLibrary.Cream, new Vector3(6f, 0f, -8f));
            }
            return root;
        }
    }

    /// <summary>Moving parts of the fallback villager model.</summary>
    public class NpcRig : MonoBehaviour
    {
        public Transform Body, Head, ArmL, ArmR, ForeL, ForeR, LegL, LegR, ShinL, ShinR;
    }

    /// <summary>
    /// Skeleton of a realistic human villager model. Stores the rest pose and the character's right, up
    /// and forward axes in each bone's local space, so bones can be turned from the rest pose.
    /// </summary>
    public class HumanRig : MonoBehaviour
    {
        public const int Pelvis = 0, Spine1 = 1, Spine2 = 2, Neck = 3, Head = 4, ClavL = 5, ClavR = 6, ArmL = 7, ArmR = 8, ForeL = 9, ForeR = 10, ThighL = 11, ThighR = 12, CalfL = 13, CalfR = 14, FootL = 15, FootR = 16, Count = 17;
        public static readonly string[] BoneNames = { "pelvis", "spine_01", "spine_02", "neck_01", "head", "clavicle_l", "clavicle_r", "upperarm_l", "upperarm_r", "lowerarm_l", "lowerarm_r", "thigh_l", "thigh_r", "calf_l", "calf_r", "foot_l", "foot_r" };
        public Transform[] Bones = new Transform[0];
        public Quaternion[] Rest = new Quaternion[0];
        public Vector3[] Right = new Vector3[0], Up = new Vector3[0], Fwd = new Vector3[0];
        public float Height = 1.78f;

        /// <summary>Turns one bone from its rest pose around the character's right, up and forward axes (degrees).</summary>
        public void Pose(int i, float rightDeg, float upDeg = 0f, float fwdDeg = 0f)
        {
            if (i < 0 || i >= Bones.Length || Bones[i] == null) return;
            Quaternion q = Rest[i];
            if (Mathf.Abs(rightDeg) > 0.001f) q = q * Quaternion.AngleAxis(rightDeg, Right[i]);
            if (Mathf.Abs(upDeg) > 0.001f) q = q * Quaternion.AngleAxis(upDeg, Up[i]);
            if (Mathf.Abs(fwdDeg) > 0.001f) q = q * Quaternion.AngleAxis(fwdDeg, Fwd[i]);
            Bones[i].localRotation = q;
        }
    }

    /// <summary>The villagers that live in the valley, with their stalls and goods.</summary>
    public static class NpcRoster
    {
        public static void SpawnAll(Transform parent, List<NpcController> list)
        {
            // --- Mara, the trader at the base camp, beside her stall ---
            float campY = WorldBuilder.HeightAt(3.6f, -36.4f);
            var mara = Spawn(parent, list, "mara", "Mara", "trader", NpcRole.Trader, new Vector3(3.6f, campY, -36.4f), 212f);
            mara.Greeting = "Welcome to the valley! Bring me what the land gives and I will swap it for what you need, or pay you cash for hides and meat. I also sell ammo, shells, fuel and bandages for cash.";
            mara.OfferText = new[]
            {
                "Wood for scrap", "Stone for cloth", "Fiber for electronics", "Scrap for a bandage",
                "Sell hide for cash", "Sell cooked meat for cash", "Sell 2 raw meat for cash",
                "Buy a bandage", "Buy 6 ammo", "Buy 4 shotgun shells", "Buy 2 fuel"
            };
            mara.OfferCosts = new[]
            {
                new[] { new Cost(ItemId.Wood, 8) }, new[] { new Cost(ItemId.Stone, 6) }, new[] { new Cost(ItemId.Fiber, 5) }, new[] { new Cost(ItemId.Scrap, 5) },
                new[] { new Cost(ItemId.Hide, 1) }, new[] { new Cost(ItemId.CookedMeat, 1) }, new[] { new Cost(ItemId.RawMeat, 2) },
                new[] { new Cost(ItemId.Cash, 18) }, new[] { new Cost(ItemId.Cash, 24) }, new[] { new Cost(ItemId.Cash, 18) }, new[] { new Cost(ItemId.Cash, 16) }
            };
            mara.OfferRewards = new[]
            {
                new[] { new Cost(ItemId.Scrap, 3) }, new[] { new Cost(ItemId.Cloth, 2) }, new[] { new Cost(ItemId.Electronics, 1) }, new[] { new Cost(ItemId.Bandage, 1) },
                new[] { new Cost(ItemId.Cash, 14) }, new[] { new Cost(ItemId.Cash, 12) }, new[] { new Cost(ItemId.Cash, 9) },
                new[] { new Cost(ItemId.Bandage, 1) }, new[] { new Cost(ItemId.Ammo, 6) }, new[] { new Cost(ItemId.Shells, 4) }, new[] { new Cost(ItemId.Fuel, 2) }
            };
            mara.Stock = new[] { new Cost(ItemId.Scrap, 2), new Cost(ItemId.Cloth, 1), new Cost(ItemId.Bandage, 1) }; mara.StartStock = (Cost[])mara.Stock.Clone();
            BuildStall(parent, new Vector3(5.5f, WorldBuilder.HeightAt(5.5f, -35.1f), -35.1f), 235f);

            // --- Ben, the mechanic at the hamlet, beside the abandoned RV ---
            float benY = WorldBuilder.HeightAt(55.4f, 32.8f);
            var ben = Spawn(parent, list, "ben", "Ben", "mechanic", NpcRole.Mechanic, new Vector3(55.4f, benY, 32.8f), 48f);
            ben.Greeting = "That RV was mine before the hard winter. Clear the junk, patch the body, fit wheels and she will run again. Then come back for upgrades: a rack, a solar panel, an off-road kit. All they need is scrap and a few electronics.";
            ben.QuestTitle = "Scrap for the workshop";
            ben.QuestDesc = "Ben is short on scrap to finish his tools. Bring him 8 scrap.";
            ben.QuestCosts = new[] { new Cost(ItemId.Scrap, 8) };
            ben.QuestRewards = new[] { new Cost(ItemId.Electronics, 2), new Cost(ItemId.Fuel, 1) };
            ben.Stock = new[] { new Cost(ItemId.Scrap, 3), new Cost(ItemId.Electronics, 1), new Cost(ItemId.Fuel, 1) }; ben.StartStock = (Cost[])ben.Stock.Clone();
            BuildWorkbench(parent, new Vector3(56.4f, WorldBuilder.HeightAt(56.4f, 32.4f), 32.4f), 40f);

            // --- Lena, a settler at the hamlet houses ---
            float lenaY = WorldBuilder.HeightAt(43.3f, 36.7f);
            var lena = Spawn(parent, list, "lena", "Lena", "settler", NpcRole.Settler, new Vector3(43.3f, lenaY, 36.7f), 180f);
            lena.Greeting = "I am fixing up this old house, one board at a time. I could really use a hot meal after a day like this.";
            lena.QuestTitle = "A hot meal";
            lena.QuestDesc = "Lena has not eaten a warm meal in days. Bring her 3 hot meals.";
            lena.QuestCosts = new[] { new Cost(ItemId.Meal, 3) };
            lena.QuestRewards = new[] { new Cost(ItemId.Bandage, 2), new Cost(ItemId.CleanWater, 2) };
            lena.Stock = new[] { new Cost(ItemId.CleanWater, 1), new Cost(ItemId.Bandage, 1), new Cost(ItemId.Food, 2) }; lena.StartStock = (Cost[])lena.Stock.Clone();
            BuildCrates(parent, new Vector3(44.3f, WorldBuilder.HeightAt(44.3f, 36.9f), 36.9f), -20f);
        }

        static NpcController Spawn(Transform parent, List<NpcController> list, string id, string name, string style, NpcRole role, Vector3 pos, float yaw)
        {
            var go = new GameObject("NPC_" + id);
            var npc = go.AddComponent<NpcController>();
            npc.NpcId = id; npc.DisplayName = name; npc.Style = style; npc.Role = role;
            npc.Initialize(parent, pos, yaw);
            list.Add(npc);
            return npc;
        }

        /// <summary>Places a free Poly Haven model on a small holder so it sits at a local spot on a stall or bench.</summary>
        static Transform PHAt(Transform parent, string key, float fitMax, Vector3 localPos, float yaw)
        {
            var holder = new GameObject(key + "_holder"); holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos; holder.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            VisualFactory.PH(holder.transform, key, fitMax);
            return holder.transform;
        }

        /// <summary>A market stall for the trader: timber table, cloth awning and Poly Haven goods.</summary>
        static void BuildStall(Transform parent, Vector3 pos, float yaw)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("MarketStall"); root.transform.SetParent(parent, false);
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = root.transform;
            VisualFactory.Round(t, "TableTop", new Vector3(0f, 0.92f, 0f), new Vector3(1.75f, 0.07f, 0.78f), 0.02f, AssetLibrary.WoodFurniture);
            VisualFactory.Round(t, "TableCloth", new Vector3(0f, 0.955f, 0f), new Vector3(1.62f, 0.012f, 0.72f), 0.004f, AssetLibrary.AccentTeal);
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
                VisualFactory.Round(t, "TableLeg", new Vector3(sx * 0.78f, 0.45f, sz * 0.32f), new Vector3(0.075f, 0.9f, 0.075f), 0.02f, AssetLibrary.WoodTrim);
            VisualFactory.Round(t, "PoleL", new Vector3(-0.88f, 1.12f, -0.36f), new Vector3(0.06f, 2.24f, 0.06f), 0.02f, AssetLibrary.WoodTrim);
            VisualFactory.Round(t, "PoleR", new Vector3(0.88f, 1.12f, -0.36f), new Vector3(0.06f, 2.24f, 0.06f), 0.02f, AssetLibrary.WoodTrim);
            VisualFactory.Round(t, "Awning", new Vector3(0f, 2.2f, 0.14f), new Vector3(2.05f, 0.045f, 1.35f), 0.02f, AssetLibrary.TarpCloth, new Vector3(-9f, 0f, 0f));
            VisualFactory.Round(t, "AwningTrim", new Vector3(0f, 2.08f, 0.79f), new Vector3(2.05f, 0.09f, 0.03f), 0.01f, AssetLibrary.AccentRed, new Vector3(-9f, 0f, 0f));
            // Free Poly Haven models as goods, plus a few simple wares.
            PHAt(t, "metal_toolbox", 0.4f, new Vector3(0f, 0.96f, -0.02f), 24f);
            PHAt(t, "cardboard_box_01", 0.36f, new Vector3(0.52f, 0.96f, 0.06f), -18f);
            PHAt(t, "classic_laptop", 0.36f, new Vector3(-0.62f, 0.965f, -0.14f), 28f);
            VisualFactory.Round(t, "BandageRoll", new Vector3(-0.5f, 0.99f, 0.1f), new Vector3(0.16f, 0.07f, 0.12f), 0.025f, AssetLibrary.Cream, new Vector3(0f, 18f, 0f));
            VisualFactory.Round(t, "BandageRoll2", new Vector3(-0.34f, 1.0f, -0.14f), new Vector3(0.15f, 0.07f, 0.12f), 0.025f, AssetLibrary.Cream, new Vector3(0f, -22f, 0f));
            VisualFactory.Round(t, "WaterCan", new Vector3(-0.16f, 1.04f, 0.16f), new Vector3(0.13f, 0.17f, 0.13f), 0.03f, AssetLibrary.BluePlastic);
            VisualFactory.Round(t, "ScrapPile", new Vector3(0.24f, 0.99f, 0.18f), new Vector3(0.2f, 0.07f, 0.14f), 0.02f, AssetLibrary.RustMetal, new Vector3(0f, 30f, 6f));
            // Solid table so the player cannot walk through the stall (and cannot click it as an item).
            VisualFactory.Box(t, "StallCollider", new Vector3(0f, 0.48f, 0f), new Vector3(1.75f, 0.96f, 0.78f), AssetLibrary.WoodFurniture, default, true, Layers.Structure, false).GetComponent<Renderer>().enabled = false;
        }

        /// <summary>Ben's workbench: a crate with a Poly Haven toolbox and loose parts.</summary>
        static void BuildWorkbench(Transform parent, Vector3 pos, float yaw)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("Workbench"); root.transform.SetParent(parent, false);
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = root.transform;
            VisualFactory.Round(t, "Crate", new Vector3(0f, 0.26f, 0f), new Vector3(0.85f, 0.52f, 0.6f), 0.04f, AssetLibrary.WoodSiding);
            PHAt(t, "metal_toolbox", 0.42f, new Vector3(0.05f, 0.52f, 0f), 20f);
            VisualFactory.Round(t, "PartA", new Vector3(-0.28f, 0.56f, 0.12f), new Vector3(0.2f, 0.07f, 0.12f), 0.02f, AssetLibrary.RustMetal, new Vector3(0f, 30f, 0f));
            VisualFactory.Round(t, "Tyre", new Vector3(-0.7f, 0.18f, 0.35f), new Vector3(0.3f, 0.62f, 0.62f), 0.1f, AssetLibrary.Rubber, new Vector3(0f, 0f, 0f));
        }

        /// <summary>Lena's crates and a potted plant, using free Poly Haven models.</summary>
        static void BuildCrates(Transform parent, Vector3 pos, float yaw)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("SettlerCrates"); root.transform.SetParent(parent, false);
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = root.transform;
            VisualFactory.PH(t, "cardboard_box_01", 0.55f);
            PHAt(t, "potted_plant_01", 0.62f, new Vector3(0.62f, 0f, 0.1f), 30f);
            VisualFactory.Box(t, "CrateBlock", new Vector3(0f, 0.28f, 0f), new Vector3(0.5f, 0.56f, 0.5f), AssetLibrary.WoodSiding, default, true, Layers.Structure, false).GetComponent<Renderer>().enabled = false;
        }
    }
}
