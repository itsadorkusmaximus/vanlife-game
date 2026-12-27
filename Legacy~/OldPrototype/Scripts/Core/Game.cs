using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Vanlife
{
    [Serializable]
    public class Recipe
    {
        public string name;
        public ItemId[] inputs;
        public int[] counts;
        public ItemId output;
        public int outCount;
    }

    [Serializable]
    public class SavedPiece { public Vector3 pos; public float yaw; public int type; }

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public Vector3 playerPos; public float playerYaw;
        public float health, hunger, thirst, warmth, stamina;
        public List<Stack> inv = new List<Stack>();
        public Vector3 vanPos; public float vanYaw;
        public bool[] installed; public float[] condition;
        public float fuel, coolant, heat;
        public List<Stack> vanStorage = new List<Stack>();
        public bool hasBed, hasKitchen;
        public int day; public float hour; public int weather;
        public List<string> looted = new List<string>();
        public List<SavedPiece> pieces = new List<SavedPiece>();
    }

    public class Game : MonoBehaviour
    {
        public static Game I;
        public PlayerController player;
        public VanController van;
        public DayNightWeather clock;
        public GameUI ui;
        public BuildSystem build;
        public SurvivalSystem survival;
        public Inventory inventory;
        public List<LootContainer> containers = new List<LootContainer>();
        public List<Campfire> campfires = new List<Campfire>();
        public List<BuiltPiece> builtPieces = new List<BuiltPiece>();
        public List<Recipe> recipes = new List<Recipe>();
        public bool dead;
        bool autotest;
        string savePath;
        Transform worldRoot;

        void Awake()
        {
            I = this;
            savePath = Path.Combine(Application.persistentDataPath, "vanlife_save.json");
            BuildRecipes();
        }

        void BuildRecipes()
        {
            recipes.Clear();
            AddRecipe("Fuel Can", new[] { ItemId.Scrap, ItemId.DuctTape }, new[] { 2, 1 }, ItemId.FuelCan, 1);
            AddRecipe("Duct Tape", new[] { ItemId.Cloth }, new[] { 2 }, ItemId.DuctTape, 1);
            AddRecipe("Battery", new[] { ItemId.Scrap, ItemId.DuctTape }, new[] { 3, 1 }, ItemId.Battery, 1);
            AddRecipe("Tire", new[] { ItemId.Scrap, ItemId.DuctTape }, new[] { 2, 1 }, ItemId.Tire, 1);
            AddRecipe("Radiator", new[] { ItemId.Scrap, ItemId.DuctTape }, new[] { 3, 1 }, ItemId.Radiator, 1);
            AddRecipe("Engine Part", new[] { ItemId.Scrap, ItemId.DuctTape }, new[] { 5, 2 }, ItemId.EnginePart, 1);
            AddRecipe("Wall Kit", new[] { ItemId.Wood }, new[] { 3 }, ItemId.WallKit, 1);
            AddRecipe("Floor Kit", new[] { ItemId.Wood }, new[] { 3 }, ItemId.FloorKit, 1);
            AddRecipe("Roof Kit", new[] { ItemId.Wood }, new[] { 4 }, ItemId.RoofKit, 1);
            AddRecipe("Cooked Meat", new[] { ItemId.RawMeat, ItemId.Wood }, new[] { 1, 1 }, ItemId.CookedMeat, 1);
            AddRecipe("Clean Water", new[] { ItemId.DirtyWater, ItemId.Wood }, new[] { 1, 1 }, ItemId.WaterBottle, 1);
            AddRecipe("Medicine", new[] { ItemId.Berry, ItemId.Cloth }, new[] { 2, 1 }, ItemId.Medicine, 1);
        }

        void AddRecipe(string name, ItemId[] inputs, int[] counts, ItemId output, int outCount)
        {
            recipes.Add(new Recipe { name = name, inputs = inputs, counts = counts, output = output, outCount = outCount });
        }

        void Start()
        {
            autotest = Array.IndexOf(Environment.GetCommandLineArgs(), "-autotest") >= 0;
            inventory = new Inventory(20);
            worldRoot = new GameObject("World").transform;
            ui = gameObject.AddComponent<GameUI>();
            WorldBuilder.Build(this, worldRoot);

            float py = WorldData.Height(0f, 6f) + 0.2f;
            player = PlayerFactory.Create(new Vector3(0f, py, 6f), 180f);
            survival = player.GetComponent<SurvivalSystem>();

            float vy = WorldData.Height(7f, -2f) + 0.3f;
            van = VanController.Create(new Vector3(7f, vy, -2f), -100f);

            clock = new GameObject("Clock").AddComponent<DayNightWeather>();
            clock.Init(player.cam);

            build = new GameObject("Build").AddComponent<BuildSystem>();

            ui.SetGame(this);
            ui.ShowHelpOnStart();

            if (autotest) StartCoroutine(RunAutotest());
        }

        // ---------- Item logic ----------
        public void UseItem(ItemId id)
        {
            var def = Items.Get(id);
            if (!def.usable) return;
            if (!inventory.Remove(id, 1)) return;
            survival.Consume(def);
            ui.Message("Used " + def.name);
            ui.RefreshInventoryIfOpen();
        }

        public void MoveItem(ItemId id, bool toVan)
        {
            if (van == null) return;
            if (toVan)
            {
                if (van.storage.Total() >= van.storage.capacity) { ui.Message("Van storage is full."); return; }
                if (inventory.Remove(id, 1)) van.storage.Add(id, 1);
            }
            else
            {
                if (inventory.Total() >= inventory.capacity) { ui.Message("Backpack is full."); return; }
                if (van.storage.Remove(id, 1)) inventory.Add(id, 1);
            }
            ui.RefreshInventoryIfOpen();
        }

        public bool Craft(int idx)
        {
            if (idx < 0 || idx >= recipes.Count) return false;
            Recipe r = recipes[idx];
            int used = 0;
            for (int i = 0; i < r.inputs.Length; i++)
            {
                if (inventory.Count(r.inputs[i]) < r.counts[i]) { ui.Message("Missing: " + Items.Name(r.inputs[i])); return false; }
                used += r.counts[i];
            }
            if (inventory.Total() - used + r.outCount > inventory.capacity) { ui.Message("Backpack is full."); return false; }
            for (int i = 0; i < r.inputs.Length; i++) inventory.Remove(r.inputs[i], r.counts[i]);
            inventory.Add(r.output, r.outCount);
            ui.Message("Crafted " + Items.Name(r.output));
            ui.RefreshAll();
            return true;
        }

        // ---------- Sleep / death ----------
        public void SleepInVan()
        {
            if (van == null || !van.hasBed) { ui.Message("Build a bed in the van first (V key near the van)."); return; }
            if (clock == null || !clock.IsNight) { ui.Message("You can only sleep at night."); return; }
            clock.SkipToMorning();
            survival.SleepRestore();
            ui.Message("You slept in your van. It is Day " + clock.day + ".");
            ui.RefreshAll();
        }

        public void OnPlayerDied()
        {
            if (dead) return;
            dead = true;
            if (player.driving) player.ExitVan();
            ui.ShowDead(true);
        }

        public void Respawn()
        {
            dead = false;
            ui.ShowDead(false);
            survival.ResetStats();
            player.Teleport(new Vector3(0f, WorldData.Height(0f, 6f) + 0.4f, 6f), 180f);
            ui.Message("You wake up at the camp.");
        }

        // ---------- Save / Load ----------
        public void Save()
        {
            try
            {
                var d = new SaveData();
                d.playerPos = player.transform.position;
                d.playerYaw = player.driving ? player.van.transform.eulerAngles.y : player.transform.eulerAngles.y;
                d.health = survival.health; d.hunger = survival.hunger; d.thirst = survival.thirst; d.warmth = survival.warmth; d.stamina = survival.stamina;
                d.inv = new List<Stack>();
                foreach (var s in inventory.stacks) d.inv.Add(new Stack { id = s.id, count = s.count });
                if (van != null)
                {
                    d.vanPos = van.transform.position;
                    d.vanYaw = van.transform.eulerAngles.y;
                    d.installed = (bool[])van.installed.Clone();
                    d.condition = (float[])van.condition.Clone();
                    d.fuel = van.fuel; d.coolant = van.coolant; d.heat = van.heat;
                    d.hasBed = van.hasBed; d.hasKitchen = van.hasKitchen;
                    d.vanStorage = new List<Stack>();
                    foreach (var s in van.storage.stacks) d.vanStorage.Add(new Stack { id = s.id, count = s.count });
                }
                if (clock != null) { d.day = clock.day; d.hour = clock.hour; d.weather = (int)clock.weather; }
                foreach (var c in containers) if (c != null && c.looted) d.looted.Add(c.id);
                foreach (var bp in builtPieces) if (bp != null) d.pieces.Add(new SavedPiece { pos = bp.transform.position, yaw = bp.transform.eulerAngles.y, type = bp.type });
                File.WriteAllText(savePath, JsonUtility.ToJson(d, true));
                ui.Message("Game saved.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("Save failed: " + e.Message);
                ui.Message("Save failed.");
            }
        }

        public void Load()
        {
            if (!File.Exists(savePath)) { ui.Message("No save file yet. Press F5 to save."); return; }
            SaveData d;
            try { d = JsonUtility.FromJson<SaveData>(File.ReadAllText(savePath)); }
            catch (Exception e) { Debug.LogWarning("Load failed: " + e.Message); d = null; }
            if (d == null) { ui.Message("Save file is damaged."); return; }

            dead = false;
            ui.ShowDead(false);
            if (player.driving) player.ExitVan();
            survival.Set(d.health, d.hunger, d.thirst, d.warmth, d.stamina);
            player.Teleport(d.playerPos, d.playerYaw);

            inventory.Clear();
            if (d.inv != null) foreach (var s in d.inv) inventory.stacks.Add(new Stack { id = s.id, count = s.count });

            if (van != null)
            {
                van.rb.velocity = Vector3.zero;
                van.rb.angularVelocity = Vector3.zero;
                van.transform.position = d.vanPos;
                van.transform.rotation = Quaternion.Euler(0f, d.vanYaw, 0f);
                if (d.installed != null && d.installed.Length == 4) van.installed = (bool[])d.installed.Clone();
                if (d.condition != null && d.condition.Length == 4) van.condition = (float[])d.condition.Clone();
                van.fuel = d.fuel; van.coolant = d.coolant; van.heat = d.heat;
                van.stalled = false;
                van.hasBed = d.hasBed; van.hasKitchen = d.hasKitchen;
                van.storage.Clear();
                if (d.vanStorage != null) foreach (var s in d.vanStorage) van.storage.stacks.Add(new Stack { id = s.id, count = s.count });
            }

            if (clock != null && d.day > 0)
            {
                clock.day = d.day; clock.hour = d.hour; clock.weather = (WeatherType)d.weather;
                clock.RefreshNow();
            }

            foreach (var c in containers)
            {
                if (c == null) continue;
                c.looted = d.looted != null && d.looted.Contains(c.id);
            }

            for (int i = builtPieces.Count - 1; i >= 0; i--) if (builtPieces[i] != null) Destroy(builtPieces[i].gameObject);
            builtPieces.Clear();
            if (d.pieces != null && build != null) foreach (var p in d.pieces) build.CreatePiece(p.type, p.pos, p.yaw);

            ui.Message("Game loaded.");
            ui.RefreshAll();
        }

        // ---------- Autotest ----------
        IEnumerator RunAutotest()
        {
            int errors = 0;
            Action<bool, string> check = (ok, name) =>
            {
                if (!ok) { errors++; Debug.LogError("AUTOTEST_FAIL " + name); }
                else Debug.Log("AUTOTEST_PASS " + name);
            };
            yield return null;
            check(WorldData.Height(0f, 0f) > 2f, "camp height");
            check(Mathf.Abs(WorldData.Height(0f, 0f) - WorldData.CampY) < 0.01f, "camp pad flat");
            check(player != null && van != null && clock != null && ui != null && build != null && survival != null, "systems exist");
            check(!van.CanDrive, "van starts broken");
            check(containers.Count >= 5 && campfires.Count >= 1, "containers/campfires");
            check(clock.skyOk(), "weather applied");

            var crate = containers.Find(c => c.id == "starter");
            check(crate != null, "starter crate exists");
            if (crate != null)
            {
                int before = inventory.Total();
                crate.Interact(player);
                check(crate.looted && inventory.Total() > before, "loot starter crate");
            }

            inventory.Add(ItemId.EnginePart, 1);
            inventory.Add(ItemId.Battery, 1);
            inventory.Add(ItemId.Tire, 1);
            inventory.Add(ItemId.Radiator, 1);
            van.Install((int)VanPart.Engine);
            van.Install((int)VanPart.Battery);
            van.Install((int)VanPart.Tires);
            van.Install((int)VanPart.Radiator);
            check(van.CanDrive, "van ready after install");
            van.fuel = 30f;

            inventory.Add(ItemId.Scrap, 5);
            inventory.Add(ItemId.DuctTape, 3);
            int scrapBefore = inventory.Count(ItemId.Scrap);
            bool crafted = Craft(0);
            check(crafted && inventory.Count(ItemId.FuelCan) == 1, "craft fuel can");
            float fBefore = van.fuel;
            van.AddFuel();
            check(van.fuel > fBefore + 10f, "refuel");

            float hBefore = survival.hunger;
            survival.Consume(Items.Get(ItemId.CannedBeans));
            check(survival.hunger > hBefore, "eat beans");

            Save();
            check(File.Exists(savePath), "save file exists");
            inventory.Clear();
            Load();
            check(inventory.Count(ItemId.Scrap) == scrapBefore - 2, "load restores inventory");

            var bp = build.CreatePiece(0, new Vector3(40f, WorldData.Height(40f, 40f) + 1.3f, 40f), 0f);
            check(bp != null && builtPieces.Count == 1, "build piece");

            var node = worldRoot.GetComponentInChildren<ResourceNode>();
            check(node != null, "resource node exists");

            for (int i = 0; i < 150; i++) yield return new WaitForFixedUpdate();
            check(van.transform.position.y > WorldData.Height(van.transform.position.x, van.transform.position.z) - 1.5f, "van on ground");
            check(van.transform.position.y < WorldData.Height(van.transform.position.x, van.transform.position.z) + 3f, "van not flying");

            Debug.Log("AUTOTEST_DONE errors=" + errors);
            if (errors == 0) Debug.Log("AUTOTEST_OK");
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit(errors == 0 ? 0 : 1);
        }
    }

    public static class PlayerFactory
    {
        public static PlayerController Create(Vector3 pos, float startYaw)
        {
            var go = new GameObject("Player");
            go.transform.position = pos;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.32f; cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f; cc.stepOffset = 0.45f; cc.skinWidth = 0.04f;
            var pc = go.AddComponent<PlayerController>();

            var camGo = new GameObject("PlayerCamera");
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 900f;
            cam.fieldOfView = 70f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.45f, 0.65f, 0.9f);
            camGo.AddComponent<AudioListener>();
            pc.Setup(cam, startYaw);
            go.AddComponent<SurvivalSystem>();
            return pc;
        }
    }

    public class GameBootstrap : MonoBehaviour
    {
        void Awake()
        {
            if (Game.I != null) return;
            var go = new GameObject("Game");
            go.AddComponent<Game>();
        }
    }
}
