using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vanlife
{
    [Serializable]
    public class StructureRecord
    {
        public string def; public Vector3 pos; public float yaw;
    }

    [Serializable]
    public class PlacedRecord
    {
        public string def; public Vector3 pos; public Quaternion rot; public int vehicleId; public bool powered; public List<InvSlot> storage = new List<InvSlot>();
    }

    [Serializable]
    public class VehicleRecord
    {
        public int id; public string def; public Vector3 pos; public float yaw;
        public int restoreStage; public int upgrades;   // abandoned vehicles: repair progress and installed upgrades
        public float condition; public bool hasCondition;   // crash damage to the hull (0..100)
    }

    [Serializable]
    public class NodeRecord
    {
        public string id; public float remaining;
    }

    [Serializable]
    public class NpcRecord
    {
        public string id; public int trades; public bool questDone; public bool dead;
        public List<InvSlot> stock = new List<InvSlot>();
    }

    [Serializable]
    public class SaveData
    {
        public int version = 2;
        public Vector3 playerPos; public float yaw; public float pitch;
        public float health, hunger, thirst, stamina, energy, warmth;
        public float timeOfDay; public int day; public int weather; public float weatherTimer;
        public List<InvSlot> inventory = new List<InvSlot>();
        public List<StructureRecord> structures = new List<StructureRecord>();
        public List<PlacedRecord> placed = new List<PlacedRecord>();
        public List<VehicleRecord> vehicles = new List<VehicleRecord>();
        public List<StructureRecord> brokenStatic = new List<StructureRecord>();   // broken village and camp building pieces
        public List<NodeRecord> nodes = new List<NodeRecord>();
        public List<NpcRecord> npcs = new List<NpcRecord>();
        public int nextVehicleId = 1;
    }

    /// <summary>Owns the world, time, weather, survival state, save/load and all dynamic objects.</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I = null!;

        public bool Started;
        public WeatherKind Weather = WeatherKind.Clear;
        public float TimeOfDay = 9f;
        public int Day = 1;
        public float DayLengthSeconds = 720f;
        public float WeatherTimer = 170f;
        public int NextVehicleId = 1;

        public InventorySystem Inventory = new InventorySystem();
        public PlayerController Player = null!;
        public GameUI Ui = null!;
        public BuildSystem Build = null!;
        public WeatherSystem WeatherSystemComp = null!;
        public WorldBuilder World = null!;

        public Transform DynamicStructureRoot = null!, DynamicPlacedRoot = null!, DynamicVehicleRoot = null!;
        public readonly List<PlacedObject> PlacedObjects = new List<PlacedObject>();
        public readonly List<VehicleHome> Vehicles = new List<VehicleHome>();

        public bool IsNight => TimeOfDay < 6f || TimeOfDay >= 19.5f;
        // Placement mode is not a modal: the player can still look and walk to aim the ghost.
        public bool InputBlocked => !Started || (Ui != null && (Ui.ModalOpen || Ui.PauseMenuOpen)) || (Player != null && Player.IsDead);

        // The automated self-test writes its own file, so it never overwrites a real player's save.
        static bool IsSelfTestRun
        {
            get
            {
                try { return System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-selftest") >= 0; }
                catch { return false; }
            }
        }
        public static string SavePath => Path.Combine(Application.persistentDataPath, IsSelfTestRun ? "savegame_selftest.json" : "savegame.json");
        public static bool HasSave => File.Exists(SavePath);

        // ------------------------------------------------------------------------------------
        // Setup
        // ------------------------------------------------------------------------------------
        public void SetupAll()
        {
            I = this;
            GameSettings.Load();
            AudioListener.volume = GameSettings.Volume;
            AssetLibrary.EnsureReady();
            Application.targetFrameRate = 120;
            QualitySettings.vSyncCount = 1;
            // Graphics: sharper shadows over a longer view, more lights per object and better texture filtering.
            QualitySettings.shadows = UnityEngine.ShadowQuality.All;
            QualitySettings.shadowResolution = UnityEngine.ShadowResolution.High;
            QualitySettings.shadowDistance = 95f;
            QualitySettings.shadowCascades = 4;
            QualitySettings.pixelLightCount = 8;
            QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.lodBias = 2f;

            // World
            var worldGo = new GameObject("World"); worldGo.transform.SetParent(transform, false);
            World = worldGo.AddComponent<WorldBuilder>();

            // Dynamic roots
            DynamicStructureRoot = MakeRoot("DynamicStructures");
            DynamicPlacedRoot = MakeRoot("DynamicPlaced");
            DynamicVehicleRoot = MakeRoot("DynamicVehicles");

            World.Build();
            foreach (var v in World.Vehicles) Vehicles.Add(v);
            foreach (var p in World.StaticPlaced) PlacedObjects.Add(p);

            // Player
            var playerGo = new GameObject("Player");
            Player = playerGo.AddComponent<PlayerController>();
            Player.Setup(this);
            Player.Teleport(SpawnPos(), 18f, 2f);

            // Building system (seeds occupancy from the abandoned hamlet)
            Build = gameObject.AddComponent<BuildSystem>();
            Build.Initialize(this, Player, World.StaticPieces);

            // Weather and sky
            WeatherSystemComp = gameObject.AddComponent<WeatherSystem>();
            WeatherSystemComp.Initialize(this, World.Sun, World.Moon);
            WeatherSystemComp.SetWeather(Weather);

            // Global post processing
            SetupPostProcessing();

            // UI last so every system exists
            Ui = gameObject.AddComponent<GameUI>();
            Ui.Initialize(this);
            WeatherSystemComp.UpdateSky();
        }

        Transform MakeRoot(string name)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); return go.transform;
        }

        void SetupPostProcessing()
        {
            var go = new GameObject("PostFX"); go.transform.SetParent(transform, false);
            var vol = go.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(0.38f); bloom.threshold.Override(0.95f); bloom.scatter.Override(0.62f);
            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true); color.postExposure.Override(0.12f); color.contrast.Override(9f); color.saturation.Override(6f);
            var vignette = profile.Add<Vignette>(true); vignette.intensity.Override(0.2f); vignette.smoothness.Override(0.42f);
            vol.sharedProfile = profile;
        }

        public Vector3 SpawnPos() => new Vector3(0f, WorldBuilder.HeightAt(0f, -39.5f) + 0.15f, -39.5f);

        // ------------------------------------------------------------------------------------
        // Registration helpers
        // ------------------------------------------------------------------------------------
        public void RegisterPlaced(PlacedObject obj) { if (obj != null && !PlacedObjects.Contains(obj)) PlacedObjects.Add(obj); }

        /// <summary>Removes a furniture or item the player placed (not the fixed world furniture) and refunds part of its cost.</summary>
        public bool RemovePlacedObject(PlacedObject obj, float refundFactor)
        {
            if (obj == null || obj.IsStaticWorld) return false;
            string name = obj.Def.Name;
            PlacedObjects.Remove(obj);
            Inventory.Refund(obj.Def.Costs, refundFactor);
            Destroy(obj.gameObject);
            Notify("Removed " + name + ". Refunded " + Mathf.RoundToInt(refundFactor * 100f) + "%.");
            return true;
        }
        public void RegisterVehicle(VehicleHome vh, bool dynamic)
        {
            if (vh == null) return;
            if (!Vehicles.Contains(vh)) Vehicles.Add(vh);
            if (dynamic) NextVehicleId = Mathf.Max(NextVehicleId, vh.Id + 1);
        }
        public VehicleHome? FindVehicle(int id) { foreach (var v in Vehicles) if (v != null && v.Id == id) return v; return null; }
        public void Notify(string message, float seconds = 4.2f) { if (Ui != null) Ui.AddNote(message, seconds); else Debug.Log(message); }

        // ------------------------------------------------------------------------------------
        // Update: time, weather, quick save
        // ------------------------------------------------------------------------------------
        void Update()
        {
            if (!Started) return;
            if (Ui != null && Ui.PauseMenuOpen) return;
            float dt = Time.deltaTime;
            AdvanceTime(dt / DayLengthSeconds * 24f);
            WeatherTimer -= dt;
            if (WeatherTimer <= 0f) { WeatherTimer = UnityEngine.Random.Range(115f, 215f); ChooseWeather(); }
            if (Input.GetKeyDown(KeyCode.F5)) SaveGame();
            if (Input.GetKeyDown(KeyCode.F9)) LoadGame();
            FootprintFx.Tick();          // fade the animal tracks out with age
        }

        public void AdvanceTime(float hours)
        {
            TimeOfDay += hours;
            while (TimeOfDay >= 24f) { TimeOfDay -= 24f; Day++; }
            while (TimeOfDay < 0f) { TimeOfDay += 24f; Day = Mathf.Max(1, Day - 1); }
        }

        public void ChooseWeather()
        {
            float r = UnityEngine.Random.value;
            WeatherKind kind;
            if (r < 0.36f) kind = WeatherKind.Clear;
            else if (r < 0.60f) kind = WeatherKind.Cloudy;
            else if (r < 0.80f) kind = WeatherKind.Rain;
            else if (r < 0.92f) kind = WeatherKind.Fog;
            else kind = WeatherKind.Storm;
            SetWeather(kind);
            string line;
            switch (kind)
            {
                case WeatherKind.Clear: line = "The sky clears."; break;
                case WeatherKind.Cloudy: line = "Clouds roll in."; break;
                case WeatherKind.Rain: line = "It starts to rain. Stay warm and dry."; break;
                case WeatherKind.Fog: line = "Thick fog settles over the valley."; break;
                default: line = "A storm is coming. Find shelter."; break;
            }
            Notify(line);
        }

        public void SetWeather(WeatherKind kind)
        {
            Weather = kind;
            if (WeatherSystemComp != null) WeatherSystemComp.SetWeather(kind);
        }

        // ------------------------------------------------------------------------------------
        // Survival helpers
        // ------------------------------------------------------------------------------------
        public bool IsNearFire(Vector3 pos)
        {
            for (int i = 0; i < PlacedObjects.Count; i++)
            {
                var o = PlacedObjects[i];
                if (o == null || !o.gameObject.activeInHierarchy || o.Def.Device != DeviceType.Campfire) continue;
                if (Vector3.Distance(o.transform.position, pos) < 4.8f) return true;
            }
            return false;
        }

        public bool CookMeal(PlayerController p)
        {
            if (Inventory.Count(ItemId.Food) >= 2 && Inventory.Count(ItemId.Fuel) >= 1)
            {
                Inventory.Remove(ItemId.Food, 2); Inventory.Remove(ItemId.Fuel, 1);
                int added = Inventory.Add(ItemId.Meal, 1);
                if (added > 0) { Notify("Cooked a hot meal: +1 Cooked Meal."); return true; }
                Inventory.Add(ItemId.Food, 2); Inventory.Add(ItemId.Fuel, 1); Notify("Backpack full. Cannot store the meal.");
                return false;
            }
            Notify("Cooking needs Food x2 and Fuel x1.");
            return false;
        }

        public void OpenStorage(PlacedObject storage)
        {
            if (Ui != null) Ui.OpenStorage(storage);
        }

        /// <summary>Opens the restore-and-upgrade list of an abandoned camper or RV.</summary>
        public void OpenRestore(VehicleHome vehicle)
        {
            if (Ui != null && vehicle != null) Ui.OpenRestore(vehicle);
        }

        /// <summary>Opens the talk window of a villager.</summary>
        public void OpenNpc(NpcController npc)
        {
            if (Ui != null && npc != null) Ui.OpenNpc(npc);
        }

        public void SleepAtBed(PlayerController p, Vector3 bedPos)
        {
            const float wake = 6.5f;
            float add = TimeOfDay < wake ? wake - TimeOfDay : (24f - TimeOfDay) + wake;
            AdvanceTime(add);
            WeatherTimer = 150f; SetWeather(WeatherKind.Clear);
            p.RestoreAfterSleep();
            Notify($"You slept until morning. Day {Day}, {FormatTime()}.");
        }

        public void OnPlayerDied()
        {
            StartCoroutine(RespawnRoutine());
        }

        IEnumerator RespawnRoutine()
        {
            Notify("You collapsed from exhaustion. Waking at base camp...", 5f);
            yield return new WaitForSecondsRealtime(1.9f);
            if (Build != null && Build.IsBusy) Build.CancelPlacement(true);
            if (Ui != null) Ui.CloseAllModals();
            Player.Teleport(SpawnPos(), 18f, 2f);
            Player.ResetStats();
            Notify("You wake at base camp, sore but alive.");
        }

        // ------------------------------------------------------------------------------------
        // Starting, clearing, loading
        // ------------------------------------------------------------------------------------
        void ClearRoot(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var c = root.GetChild(i).gameObject; c.SetActive(false); Destroy(c);
            }
        }

        void ClearDynamicWorld()
        {
            if (Build != null) Build.CancelPlacement(true);
            if (World != null) World.ClearExcavations();      // fill in basement and bunker pits
            FootprintFx.Clear();
            ClearRoot(DynamicStructureRoot); ClearRoot(DynamicPlacedRoot); ClearRoot(DynamicVehicleRoot);
            for (int i = PlacedObjects.Count - 1; i >= 0; i--) if (PlacedObjects[i] == null || !PlacedObjects[i].IsStaticWorld) PlacedObjects.RemoveAt(i);
            PlacedObjects.RemoveAll(o => o == null);
            for (int i = Vehicles.Count - 1; i >= 0; i--) if (Vehicles[i] == null || !Vehicles[i].StaticWorld) Vehicles.RemoveAt(i);
            Vehicles.RemoveAll(v => v == null);
            if (Build != null) Build.ResetForReload();
            NextVehicleId = 1;
        }

        void ResetWorldNodes()
        {
            foreach (var n in World.Nodes) if (n != null && n.Kind != ResourceKind.Water) n.ApplyRemaining(n.MaxRemaining);
            if (World != null) foreach (var d in World.Destructibles) if (d != null) d.SetBrokenState(false);
        }

        public void StartFromMenu(bool loadExisting)
        {
            if (loadExisting && HasSave) { LoadGame(); return; }
            StartNewGame();
        }

        public void StartNewGame()
        {
            Started = false;
            if (Ui != null) Ui.CloseAllModals();
            ClearDynamicWorld();
            ResetWorldNodes();
            if (Build != null) Build.RestoreStaticPieces();
            InventorySystem.GiveStarterItems(Inventory);
            Day = 1; TimeOfDay = 9f; WeatherTimer = 165f; SetWeather(WeatherKind.Clear);
            Player.ResetStats();
            Player.ResetGuns();
            Player.Teleport(SpawnPos(), 18f, 2f);
            foreach (var v in Vehicles) if (v != null && v.StaticWorld) { v.ResetToHome(); v.ResetRestore(); v.SetCondition(100f); v.Crashes = 0; }
            if (World != null) foreach (var n in World.Npcs) if (n != null) n.ResetState();
            NextVehicleId = 1;
            Started = true;
            if (Ui != null) Ui.OnGameStarted();
            Notify("Welcome to the valley. Scavenge, build, and survive. Press [B] to build, [Tab] for backpack and crafting. An abandoned camper stands near the camp: aim at it and press [E] to restore it.", 9f);
        }

        public bool SaveGame()
        {
            if (!Started) return false;
            if (Build != null && Build.IsBusy) Build.CancelPlacement(true);
            if (Ui != null && Ui.AnyModalOpen) Ui.CloseAllModals();
            try
            {
                var data = new SaveData();
                data.playerPos = Player.transform.position; data.yaw = Player.Yaw; data.pitch = Player.Pitch;
                data.health = Player.Health; data.hunger = Player.Hunger; data.thirst = Player.Thirst; data.stamina = Player.Stamina; data.energy = Player.Energy; data.warmth = Player.Warmth;
                data.timeOfDay = TimeOfDay; data.day = Day; data.weather = (int)Weather; data.weatherTimer = WeatherTimer;
                data.inventory = Inventory.CopySlots();
                foreach (var p in Build.DynamicPieces)
                {
                    if (p == null) continue;
                    data.structures.Add(new StructureRecord { def = p.Def.Id, pos = p.transform.position, yaw = p.transform.eulerAngles.y });
                }
                foreach (var o in PlacedObjects)
                {
                    if (o == null || o.IsStaticWorld || !o.gameObject.activeInHierarchy) continue;
                    data.placed.Add(new PlacedRecord { def = o.Def.Id, pos = o.transform.position, rot = o.transform.rotation, vehicleId = o.VehicleId, powered = o.Powered, storage = o.CopyStorage() });
                }
                foreach (var v in Vehicles)
                {
                    if (v == null) continue;
                    data.vehicles.Add(new VehicleRecord { id = v.Id, def = v.Def.Id, pos = v.transform.position, yaw = v.transform.eulerAngles.y, restoreStage = v.RestoreStage, upgrades = v.Upgrades, condition = v.Condition, hasCondition = true });
                }
                foreach (var n in World.Nodes)
                {
                    if (n == null || !n.Saveable) continue;
                    data.nodes.Add(new NodeRecord { id = n.NodeId, remaining = n.Remaining });
                }
                // Broken fences, crates, barrels and logs are stored as node records (remaining 0 = broken).
                foreach (var d in World.Destructibles)
                {
                    if (d == null || !d.Saveable) continue;
                    data.nodes.Add(new NodeRecord { id = d.Id, remaining = d.Broken ? 0f : 1f });
                }
                // Broken village and camp building pieces: the piece objects stay in the world list, marked broken.
                if (World != null)
                    foreach (var p in World.StaticPieces)
                    {
                        if (p == null || !p.Broken) continue;
                        data.brokenStatic.Add(new StructureRecord { def = p.Def.Id, pos = p.transform.position });
                    }
                foreach (var n in World.Npcs)
                {
                    if (n == null) continue;
                    var rec = new NpcRecord { id = n.NpcId, trades = n.TradesDone, questDone = n.QuestDone, dead = n.Dead };
                    if (n.Stock != null) for (int si = 0; si < n.Stock.Length; si++) rec.stock.Add(new InvSlot(n.Stock[si].item, n.Stock[si].amount));
                    data.npcs.Add(rec);
                }
                data.nextVehicleId = NextVehicleId;
                string json = JsonUtility.ToJson(data, true);
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(tmp, SavePath);
                Notify($"Game saved. Day {Day}, {FormatTime()}.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[Vanlife] Save failed: " + ex);
                Notify("Save failed: " + ex.Message, 6f);
                return false;
            }
        }

        public bool LoadGame()
        {
            if (!File.Exists(SavePath)) { Notify("No saved game found."); return false; }
            SaveData? data;
            try { data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)); }
            catch (Exception ex) { Debug.LogError("[Vanlife] Load failed: " + ex); Notify("Load failed: " + ex.Message, 6f); return false; }
            if (data == null) { Notify("Save file is empty or invalid."); return false; }

            Started = false;
            if (Ui != null) Ui.CloseAllModals();
            ClearDynamicWorld();
            if (Build != null) Build.RestoreStaticPieces();
            // Put back the village and camp building pieces that were broken when the game was saved.
            if (data.brokenStatic != null && World != null)
                foreach (var br in data.brokenStatic)
                    foreach (var p in World.StaticPieces)
                    {
                        if (p == null || p.Def == null || p.Def.Id != br.def) continue;
                        if (Vector3.Distance(p.transform.position, br.pos) > 0.1f) continue;
                        Build.SetStaticBroken(p, true);
                        break;
                    }

            // Villagers: trades done, finished requests and what is left of their stock. Missing records mean a fresh start.
            foreach (var n in World.Npcs) if (n != null) n.ResetState();
            foreach (var n in World.Npcs)
            {
                if (n == null) continue;
                foreach (var nr in data.npcs)
                {
                    if (n.NpcId != nr.id) continue;
                    n.QuestDone = nr.questDone; n.TradesDone = nr.trades;
                    if (nr.stock != null && n.Stock != null)
                        for (int si = 0; si < nr.stock.Count && si < n.Stock.Length; si++) n.Stock[si] = new Cost(nr.stock[si].item, nr.stock[si].count);
                    if (nr.dead) n.SetDeadState();
                    break;
                }
            }
            // Vehicles first so interior furniture can be parented to them.
            foreach (var vr in data.vehicles)
            {
                var def = PlaceableCatalog.Get(vr.def); if (def == null || !def.IsVehicle) continue;
                // World vehicles (id 1000 and up) already exist: move the starter ones to their saved pose.
                if (vr.id >= 1000) { var existing = FindVehicle(vr.id); if (existing != null) { existing.SetPose(vr.pos, vr.yaw); existing.SetRestoreState(vr.restoreStage, vr.upgrades); if (vr.hasCondition) existing.SetCondition(vr.condition); existing.CrashShake = 0f; } continue; }
                int id = vr.id > 0 ? vr.id : NextVehicleId;
                var vh = VehicleFactory.Create(def, vr.pos, vr.yaw, DynamicVehicleRoot, id, false);
                if (vr.hasCondition) vh.SetCondition(vr.condition);
                RegisterVehicle(vh, true);
            }
            // Structures
            foreach (var sr in data.structures)
            {
                var def = PlaceableCatalog.Get(sr.def); if (def == null || !def.IsStructural) continue;
                Build.PlaceLoadedStructure(def, sr.pos, sr.yaw);
            }
            Build.FinishLoadingStructures();
            // Placed furniture and devices
            var loaded = new List<PlacedObject>();
            foreach (var pr in data.placed)
            {
                var def = PlaceableCatalog.Get(pr.def); if (def == null || def.IsStructural || def.IsVehicle) continue;
                Transform parent = DynamicPlacedRoot; int vid = 0;
                if (pr.vehicleId > 0)
                {
                    var vh = FindVehicle(pr.vehicleId);
                    if (vh != null) { parent = vh.transform; vid = pr.vehicleId; }
                }
                var obj = VisualFactory.SpawnPlaced(def, pr.pos, pr.rot, parent, false, vid);
                obj.Storage = pr.storage ?? new List<InvSlot>();
                RegisterPlaced(obj); loaded.Add(obj);
            }
            // Link monitors to their nearest PC and apply the saved power state.
            foreach (var obj in loaded)
            {
                if (obj.Def.Device != DeviceType.Monitor) continue;
                PlacedObject? best = null; float bestD = 7f;
                foreach (var pc in loaded)
                {
                    if (pc.Def.Device != DeviceType.PcTower) continue;
                    float d = Vector3.Distance(pc.transform.position, obj.transform.position);
                    if (d < bestD) { bestD = d; best = pc; }
                }
                obj.LinkedPc = best;
            }
            foreach (var obj in loaded)
            {
                DeviceType dev = obj.Def.Device;
                bool switchable = dev == DeviceType.PcTower || dev == DeviceType.Monitor || dev == DeviceType.Laptop || dev == DeviceType.DeskLamp || dev == DeviceType.Lantern;
                if (switchable) obj.ApplyPower(FindPower(data, obj));
            }

            // Resource nodes
            var nodeMap = new Dictionary<string, float>();
            foreach (var nr in data.nodes) nodeMap[nr.id] = nr.remaining;
            foreach (var n in World.Nodes)
            {
                if (n == null) continue;
                if (nodeMap.TryGetValue(n.NodeId, out float rem)) n.ApplyRemaining(rem);
                else if (n.Saveable) n.ApplyRemaining(n.MaxRemaining);
            }
            // Destructible props: broken ones stay broken, intact ones come back.
            foreach (var d in World.Destructibles)
            {
                if (d == null) continue;
                if (nodeMap.TryGetValue(d.Id, out float rem)) d.SetBrokenState(rem <= 0.5f);
                else if (d.Saveable) d.SetBrokenState(false);
            }

            Inventory.LoadSlots(data.inventory);
            Day = Mathf.Max(1, data.day); TimeOfDay = Mathf.Repeat(data.timeOfDay, 24f); WeatherTimer = data.weatherTimer;
            NextVehicleId = Mathf.Max(NextVehicleId, data.nextVehicleId);
            SetWeather((WeatherKind)Mathf.Clamp(data.weather, 0, 4));
            Player.Teleport(data.playerPos, data.yaw, data.pitch);
            Player.Health = data.health; Player.Hunger = data.hunger; Player.Thirst = data.thirst; Player.Stamina = data.stamina; Player.Energy = data.energy; Player.Warmth = data.warmth; Player.IsDead = false; Player.ResetGuns();
            if (Player.Health <= 1f) Player.ResetStats();
            Started = true;
            if (Ui != null) Ui.OnGameStarted();
            Notify($"Game loaded. Day {Day}, {FormatTime()}. Structures: {Build.DynamicPieces.Count}, objects: {PlacedObjects.Count - 1}.");
            return true;
        }

        static bool FindPower(SaveData data, PlacedObject obj)
        {
            // Find the matching record by position. The data list is small, so a linear scan is fine.
            PlacedRecord? best = null; float bestD = 0.05f;
            foreach (var pr in data.placed)
            {
                float d = Vector3.Distance(pr.pos, obj.transform.position);
                if (d < bestD) { bestD = d; best = pr; }
            }
            return best != null && best.powered;
        }

        void OnApplicationQuit()
        {
            // Save is explicit (F5 or pause menu), so no silent writes on exit.
        }

        public string FormatTime()
        {
            int h = Mathf.FloorToInt(TimeOfDay) % 24; int m = Mathf.FloorToInt((TimeOfDay - Mathf.Floor(TimeOfDay)) * 60f);
            return $"{h:00}:{m:00}";
        }

        public string WeatherName()
        {
            switch (Weather)
            {
                case WeatherKind.Clear: return "Clear";
                case WeatherKind.Cloudy: return "Cloudy";
                case WeatherKind.Rain: return "Rain";
                case WeatherKind.Fog: return "Fog";
                default: return "Storm";
            }
        }
    }
}
