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
        public const float KnockedTime = 25f;

        CharacterController cc;
        Vector3 home, wanderTarget;
        float wanderTimer, verticalVel, seed, yaw;
        float downTimer, shoveTimer;
        Transform visual;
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
            visualHome = visual.localPosition; visualRot = visual.localRotation;
            wanderTarget = pos; wanderTimer = Random.Range(3f, 7f);
        }

        /// <summary>Returns the villager to the state of a new game (awake, calm, full stock, no trades done).</summary>
        public void ResetState()
        {
            QuestDone = false; TradesDone = 0; Angry = false; KnockedOut = false; downTimer = 0f; shoveTimer = 0f; Health = MaxHealth;
            if (Stock != null && StartStock != null)
                for (int i = 0; i < Stock.Length && i < StartStock.Length; i++) Stock[i] = StartStock[i];
            ApplyDownVisual(false);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Player == null || cc == null || !gm.Started) return;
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
            if (visual != null) visual.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * 1.5f + seed)) * 0.012f, 0f);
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
        /// <summary>A weapon hit. Two hits knock a villager out; they stay angry after they wake.</summary>
        public void TakeHit(float dmg, PlayerController p)
        {
            var gm = GameManager.I;
            if (KnockedOut) return;
            Health -= dmg; Angry = true; shoveTimer = 0.5f;
            Vector3 to = p.transform.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f) yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            if (Health <= 0f)
            {
                Health = 0f; KnockedOut = true; downTimer = KnockedTime;
                ApplyDownVisual(true);
                gm?.Notify(DisplayName + " is knocked out! Press [R] to steal from them.", 4f);
            }
            else
            {
                gm?.Notify(DisplayName + " is hurt (" + Mathf.CeilToInt(Health) + " of " + Mathf.CeilToInt(MaxHealth) + " hp left). They will remember that.", 3f);
            }
        }

        public void WakeUp()
        {
            KnockedOut = false; downTimer = 0f; Health = MaxHealth;
            ApplyDownVisual(false);
        }

        void ApplyDownVisual(bool down)
        {
            if (visual == null) return;
            visual.localRotation = down ? visualRot * Quaternion.Euler(-82f, 0f, 0f) : visualRot;
            visual.localPosition = down ? visualHome + new Vector3(0f, 0.14f, -0.1f) : visualHome;
        }

        /// <summary>Takes one item from a knocked-out villager's stock. Returns false and says why when it fails.</summary>
        public bool TrySteal(InventorySystem inv, out string msg)
        {
            msg = "";
            if (!KnockedOut) { msg = DisplayName + " is awake. Knock them out first."; return false; }
            if (Stock != null)
            {
                for (int i = 0; i < Stock.Length; i++)
                {
                    if (Stock[i].amount <= 0) continue;
                    if (!CanReceive(inv, new[] { new Cost(Stock[i].item, 1) })) { msg = "Your backpack is full."; return false; }
                    inv.Add(Stock[i].item, 1);
                    Stock[i].amount--;
                    msg = "Stole 1 " + ItemCatalog.Get(Stock[i].item).Name + " from " + DisplayName + ".";
                    return true;
                }
            }
            msg = "There is nothing left to steal from " + DisplayName + ".";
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

        // ------------------------------------------------------------------------------------
        // Visual: a rounded humanoid, about 1.78 m tall
        // ------------------------------------------------------------------------------------
        static GameObject BuildVisual(Transform parent, string style)
        {
            AssetLibrary.EnsureReady();
            var root = new GameObject("Visual_" + style); root.transform.SetParent(parent, false);
            Material skin = AssetLibrary.Skin;
            Material pants, shirt, jacket, hair, hat = null!, boots = AssetLibrary.Leather;
            bool cap = false, scarf = false, apron = false;
            switch (style)
            {
                case "trader": pants = AssetLibrary.FabricDark; shirt = AssetLibrary.FabricLight; jacket = AssetLibrary.AccentTeal; hair = AssetLibrary.WoodDark; scarf = true; apron = true; break;
                case "mechanic": pants = AssetLibrary.BluePlastic; shirt = AssetLibrary.FabricLight; jacket = AssetLibrary.BluePlastic; hair = AssetLibrary.MetalDark; hat = AssetLibrary.MetalDark; cap = true; break;
                default: pants = AssetLibrary.FabricDark; shirt = AssetLibrary.AccentRed; jacket = AssetLibrary.Cream; hair = AssetLibrary.WoodTrim; apron = true; break;
            }
            float vs = style == "settler" ? 0.94f : 1f;

            VisualFactory.Round(root.transform, "BootsL", new Vector3(-0.115f * vs, 0.06f, 0.03f), new Vector3(0.135f, 0.12f, 0.27f), 0.045f, boots);
            VisualFactory.Round(root.transform, "BootsR", new Vector3(0.115f * vs, 0.06f, 0.03f), new Vector3(0.135f, 0.12f, 0.27f), 0.045f, boots);
            VisualFactory.Round(root.transform, "LegL", new Vector3(-0.115f * vs, 0.46f, 0f), new Vector3(0.155f, 0.78f, 0.175f), 0.065f, pants);
            VisualFactory.Round(root.transform, "LegR", new Vector3(0.115f * vs, 0.46f, 0f), new Vector3(0.155f, 0.78f, 0.175f), 0.065f, pants);
            VisualFactory.Round(root.transform, "Hips", new Vector3(0f, 0.89f, 0f), new Vector3(0.37f * vs, 0.22f, 0.23f), 0.08f, pants);
            VisualFactory.Round(root.transform, "Belt", new Vector3(0f, 0.99f, 0f), new Vector3(0.385f * vs, 0.065f, 0.245f), 0.03f, AssetLibrary.WoodDark);
            VisualFactory.Round(root.transform, "Torso", new Vector3(0f, 1.2f, 0f), new Vector3(0.4f * vs, 0.46f, 0.24f), 0.09f, shirt);
            if (apron) VisualFactory.Round(root.transform, "Apron", new Vector3(0f, 1.08f, 0.1f), new Vector3(0.3f * vs, 0.56f, 0.07f), 0.03f, jacket);
            else VisualFactory.Round(root.transform, "Coat", new Vector3(0f, 1.17f, -0.01f), new Vector3(0.43f * vs, 0.5f, 0.27f), 0.09f, jacket);
            // Shoulders and arms
            VisualFactory.Round(root.transform, "Shoulders", new Vector3(0f, 1.39f, 0f), new Vector3(0.47f * vs, 0.14f, 0.24f), 0.06f, style == "mechanic" ? jacket : shirt);
            for (int side = -1; side <= 1; side += 2)
            {
                float ax = side * 0.275f * vs;
                VisualFactory.Round(root.transform, "Arm", new Vector3(ax, 1.17f, 0f), new Vector3(0.115f, 0.52f, 0.135f), 0.05f, style == "mechanic" ? shirt : (apron ? shirt : jacket), new Vector3(0f, 0f, side * -5f));
                VisualFactory.Round(root.transform, "Hand", new Vector3(ax + side * 0.02f, 0.87f, 0.02f), new Vector3(0.09f, 0.12f, 0.1f), 0.04f, skin);
            }
            VisualFactory.Round(root.transform, "Neck", new Vector3(0f, 1.47f, 0f), new Vector3(0.115f, 0.1f, 0.115f), 0.04f, skin);
            // Head, face, hair or cap
            VisualFactory.Round(root.transform, "Head", new Vector3(0f, 1.63f, 0f), new Vector3(0.235f, 0.28f, 0.25f), 0.1f, skin);
            VisualFactory.Round(root.transform, "Nose", new Vector3(0f, 1.6f, 0.125f), new Vector3(0.05f, 0.065f, 0.055f), 0.02f, skin);
            for (int side = -1; side <= 1; side += 2)
            {
                VisualFactory.Prim(root.transform, PrimitiveType.Sphere, "Eye", new Vector3(side * 0.052f, 1.66f, 0.108f), Vector3.one * 0.03f, AssetLibrary.FabricDark, default, false, -1, false);
                if (style == "settler") VisualFactory.Round(root.transform, "HairLock", new Vector3(side * 0.1f, 1.48f, 0.02f), new Vector3(0.07f, 0.36f, 0.16f), 0.035f, hair);
            }
            if (cap)
            {
                VisualFactory.Round(root.transform, "Cap", new Vector3(0f, 1.76f, 0.01f), new Vector3(0.265f, 0.1f, 0.28f), 0.05f, hat);
                VisualFactory.Round(root.transform, "CapBrim", new Vector3(0f, 1.72f, 0.16f), new Vector3(0.22f, 0.03f, 0.13f), 0.02f, hat, new Vector3(8f, 0f, 0f));
            }
            else
            {
                VisualFactory.Round(root.transform, "Hair", new Vector3(0f, 1.735f, -0.005f), new Vector3(0.255f, 0.11f, 0.27f), 0.05f, hair);
                VisualFactory.Round(root.transform, "HairBack", new Vector3(0f, 1.6f, -0.1f), new Vector3(0.245f, 0.27f, 0.09f), 0.04f, hair);
            }
            if (scarf)
            {
                VisualFactory.Round(root.transform, "Scarf", new Vector3(0f, 1.5f, 0f), new Vector3(0.3f, 0.1f, 0.27f), 0.045f, AssetLibrary.AccentRed);
                VisualFactory.Round(root.transform, "ScarfEnd", new Vector3(0.09f, 1.38f, 0.11f), new Vector3(0.09f, 0.26f, 0.06f), 0.03f, AssetLibrary.AccentRed, new Vector3(8f, 0f, -8f));
            }
            return root;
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
            mara.Greeting = "Welcome to the valley! I trade with anyone who works for it. Bring me what the land gives and I will swap it for what you need.";
            mara.OfferText = new[] { "Wood for scrap", "Stone for cloth", "Fiber for electronics", "Scrap for a bandage" };
            mara.OfferCosts = new[] { new[] { new Cost(ItemId.Wood, 8) }, new[] { new Cost(ItemId.Stone, 6) }, new[] { new Cost(ItemId.Fiber, 5) }, new[] { new Cost(ItemId.Scrap, 5) } };
            mara.OfferRewards = new[] { new[] { new Cost(ItemId.Scrap, 3) }, new[] { new Cost(ItemId.Cloth, 2) }, new[] { new Cost(ItemId.Electronics, 1) }, new[] { new Cost(ItemId.Bandage, 1) } };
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
