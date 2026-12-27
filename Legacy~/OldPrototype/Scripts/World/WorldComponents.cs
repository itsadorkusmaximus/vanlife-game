using System;
using UnityEngine;

namespace Vanlife
{
    public class ResourceNode : MonoBehaviour, IInteractable
    {
        public ItemId item;
        public int amount = 1;
        public float respawn = 150f;
        public GameObject[] hideOnDeplete;
        float timer;

        public string Prompt { get { return timer > 0f ? "" : "Gather " + Items.Name(item); } }

        public void Interact(PlayerController player)
        {
            if (timer > 0f) return;
            int left = Game.I.inventory.Add(item, amount);
            int got = amount - left;
            if (got <= 0) { Game.I.ui.Message("Your backpack is full."); return; }
            Game.I.ui.Message("Got " + Items.Name(item) + " x" + got);
            timer = respawn;
            if (hideOnDeplete != null) foreach (var g in hideOnDeplete) if (g != null) g.SetActive(false);
            Game.I.ui.RefreshInventoryIfOpen();
        }

        void Update()
        {
            if (timer > 0f)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f && hideOnDeplete != null) foreach (var g in hideOnDeplete) if (g != null) g.SetActive(true);
            }
        }
    }

    public class WaterSource : MonoBehaviour, IInteractable
    {
        public ItemId gives = ItemId.DirtyWater;
        public int amount = 1;
        public string label = "Water";
        float next;

        public string Prompt { get { return "Fill " + Items.Name(gives) + " (" + label + ")"; } }

        public void Interact(PlayerController player)
        {
            if (Time.time < next) return;
            next = Time.time + 1.2f;
            int left = Game.I.inventory.Add(gives, amount);
            int got = amount - left;
            if (got <= 0) { Game.I.ui.Message("Your backpack is full."); return; }
            Game.I.ui.Message("Got " + Items.Name(gives) + " x" + got);
            Game.I.ui.RefreshInventoryIfOpen();
        }
    }

    [Serializable]
    public class LootEntry { public ItemId id; public int min; public int max; public float chance = 1f; }

    public class LootContainer : MonoBehaviour, IInteractable
    {
        public string id;
        public string label = "Crate";
        public bool looted;
        public LootEntry[] table;

        public string Prompt { get { return looted ? label + " (empty)" : "Search " + label; } }

        public void Interact(PlayerController player)
        {
            if (looted) { Game.I.ui.Message("Already searched."); return; }
            looted = true;
            var inv = Game.I.inventory;
            var rng = new System.Random(string.IsNullOrEmpty(id) ? GetInstanceID() : id.GetHashCode());
            string got = "";
            if (table != null)
            {
                foreach (var e in table)
                {
                    if (e.chance < 1f && (float)rng.NextDouble() > e.chance) continue;
                    int n = rng.Next(e.min, e.max + 1);
                    if (n <= 0) continue;
                    int left = inv.Add(e.id, n);
                    int k = n - left;
                    if (k > 0) got += (got.Length > 0 ? ", " : "") + Items.Name(e.id) + " x" + k;
                }
            }
            Game.I.ui.Message(got.Length > 0 ? "Found: " + got : "Nothing useful.");
            Game.I.ui.RefreshInventoryIfOpen();
        }
    }

    public class Campfire : MonoBehaviour, IInteractable
    {
        public float fuel = 60f;
        public Light fireLight;
        public float baseIntensity = 7f;
        public float Radius = 8f;

        public string Prompt { get { return fuel > 0f ? "Add wood to the fire" : "Light the fire with wood"; } }

        public void Interact(PlayerController player)
        {
            if (!Game.I.inventory.Remove(ItemId.Wood, 1)) { Game.I.ui.Message("You need 1 Wood."); return; }
            fuel += 240f;
            SetLit(true);
            Game.I.ui.Message("You added wood to the fire.");
            Game.I.ui.RefreshInventoryIfOpen();
        }

        public void SetLit(bool on) { if (fireLight != null) fireLight.enabled = on; }

        void Update()
        {
            if (fuel > 0f)
            {
                fuel -= Time.deltaTime;
                SetLit(true);
                if (fireLight != null)
                {
                    float f = 0.85f + Mathf.PerlinNoise(Time.time * 6f, 0.3f) * 0.35f;
                    fireLight.intensity = baseIntensity * f;
                }
                if (fuel <= 0f) { fuel = 0f; SetLit(false); }
            }
        }

        public bool IsWarm(Vector3 p) { return fuel > 0f && (p - transform.position).sqrMagnitude < Radius * Radius; }
    }

    public class SleepSpot : MonoBehaviour, IInteractable
    {
        public VanController van;
        public string Prompt { get { return van != null && van.HasBed ? "Sleep in the van (night only)" : "Van bed (not built yet)"; } }
        public void Interact(PlayerController player) { Game.I.SleepInVan(); }
    }

    public class VanDoor : MonoBehaviour, IInteractable
    {
        public VanController van;
        public string Prompt { get { return van != null && van.CanDrive ? "Drive the van" : "Van needs engine, battery, tires and radiator"; } }
        public void Interact(PlayerController player)
        {
            if (van != null && van.CanDrive) player.EnterVan(van);
            else Game.I.ui.Message("The van is not ready. Install all 4 parts (V key near the van).");
        }
    }
}
