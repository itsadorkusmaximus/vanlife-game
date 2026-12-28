using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vanlife
{
    /// <summary>
    /// Automated in-game check, started with the command line argument "-selftest".
    /// It builds a sample house and workstation through the real game APIs, checks core systems,
    /// does a save/load round trip and writes screenshots to "-captureDir &lt;folder&gt;".
    /// </summary>
    public class GameSelfTest : MonoBehaviour
    {
        GameManager gm = null!;
        string captureDir = "";
        string logPath = "";
        int passed, failed;
        readonly List<string> failures = new List<string>();
        readonly List<string> placeFailures = new List<string>();
        GameObject houseRoot = null!;
        string brokenFenceForSave = "";
        StructureRecord brokenStaticForSave = null;

        public void Begin(GameManager manager, string[] args)
        {
            gm = manager;
            captureDir = GameBootstrap.ArgValue(args, "-captureDir", Path.Combine(Application.persistentDataPath, "selftest"));
            Directory.CreateDirectory(captureDir);
            foreach (var old in Directory.GetFiles(captureDir, "*.png")) { try { File.Delete(old); } catch { } }
            logPath = Path.Combine(captureDir, "selftest.log");
            try { File.WriteAllText(logPath, ""); } catch { }
            StartCoroutine(Run());
        }

        // ------------------------------------------------------------------------------------
        // Logging and screenshots
        // ------------------------------------------------------------------------------------
        void Log(string line)
        {
            Debug.Log("[SELFTEST] " + line);
            try { File.AppendAllText(logPath, line + "\n"); } catch { }
        }

        void Check(bool ok, string name)
        {
            if (ok) { passed++; Log("PASS " + name); }
            else { failed++; failures.Add(name); Log("FAIL " + name); }
        }

        void Safe(Action action, string name)
        {
            try { action(); Log("STEP " + name); }
            catch (Exception ex)
            {
                Check(false, name + " exception: " + ex.GetType().Name + ": " + ex.Message);
                Debug.LogException(ex);
            }
        }

        IEnumerator Shot(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(captureDir, fileName);
            ScreenCapture.CaptureScreenshot(path, 1);
            float waited = 0f;
            while (waited < 3f)
            {
                waited += Time.unscaledDeltaTime;
                if (File.Exists(path) && new FileInfo(path).Length > 1000) break;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.15f);
            bool ok = File.Exists(path) && new FileInfo(path).Length > 1000;
            Log("SHOT " + fileName + " " + (ok ? new FileInfo(path).Length + " bytes" : "MISSING"));
            Check(ok, "screenshot " + fileName);
        }

        static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

        void Stand(Vector3 feet, Vector3 lookAt)
        {
            Vector3 eye = feet + Vector3.up * gm.Player.CamPivot.localPosition.y;
            float dx = lookAt.x - eye.x, dz = lookAt.z - eye.z;
            // Positive pitch tilts the camera down in PlayerController, so negate the elevation angle.
            float pitch = -Mathf.Atan2(lookAt.y - eye.y, Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
            gm.Player.Teleport(feet, YawTo(feet, lookAt), pitch);
        }

        // ------------------------------------------------------------------------------------
        // Reflection helpers for the private UI actions that a button press would call
        // ------------------------------------------------------------------------------------
        static FieldInfo Field(object target, string name)
        {
            var f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null) throw new MissingFieldException(target.GetType().Name, name);
            return f;
        }

        static void SetField(object target, string name, object value) => Field(target, name).SetValue(target, value);
        static T GetField<T>(object target, string name) => (T)Field(target, name).GetValue(target);

        static object CallPrivate(object target, string method, params object[] args)
        {
            Type[] types = new Type[args.Length];
            for (int i = 0; i < args.Length; i++) types[i] = args[i].GetType();
            var mi = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, types, null);
            if (mi == null) throw new MissingMethodException(target.GetType().Name, method);
            return mi.Invoke(target, args);
        }

        // ------------------------------------------------------------------------------------
        // Main run
        // ------------------------------------------------------------------------------------
        IEnumerator Run()
        {
            Log("START unity=" + Application.unityVersion + " screen=" + Screen.width + "x" + Screen.height + " captureDir=" + captureDir);
            yield return new WaitForSecondsRealtime(1.8f);

            // 00: main menu before the game starts
            yield return Shot("00_title.png");
            Check(!gm.Started, "game waits on the title screen before start");
            // Title menu pages: Settings and Controls use the same panels as the pause menu.
            Safe(() => gm.Ui.SetPage(true, 1), "title settings page");
            Check(gm.Ui.CurrentPage(true) == 1 && !gm.Started, "title screen opens the settings page");
            Safe(() => gm.Ui.SetPage(true, 2), "title controls page");
            Check(gm.Ui.CurrentPage(true) == 2, "title screen opens the controls page");
            Safe(() => SetField(gm.Ui, "titlePage", 0), "title main page");
            yield return new WaitForSecondsRealtime(0.2f);

            Safe(() =>
            {
                gm.StartNewGame();
                gm.TimeOfDay = 10.5f;
                gm.SetWeather(WeatherKind.Clear);
                gm.WeatherSystemComp.UpdateSky();
            }, "start new game");
            yield return new WaitForSecondsRealtime(1.0f);

            Check(gm.Started, "game started");
            Check(gm.Player != null && gm.Player.Cam != null, "player and camera exist");
            Check(gm.World.Nodes.FindAll(n => n != null && n.Kind == ResourceKind.Wood).Count >= 50, "world has 50+ trees");
            Check(gm.World.Nodes.FindAll(n => n != null && n.Kind == ResourceKind.Stone).Count >= 8, "world has rock resource nodes");
            Check(gm.World.Nodes.FindAll(n => n != null && n.Kind == ResourceKind.Loot).Count >= 5, "world has loot containers");
            Check(gm.World.Vehicles.Count == 3, "starter camper and two abandoned wrecks exist: " + gm.World.Vehicles.Count);
            Check(gm.World.Vehicles.FindAll(v => v != null && v.Restorable && !v.Restored).Count == 2, "both wrecks start abandoned");
            Check(gm.World.Animals.Count >= 6, "wildlife spawned: " + gm.World.Animals.Count);
            Check(gm.World.Npcs.Count == 3, "villagers spawned: " + gm.World.Npcs.Count);
            Check(gm.World.StaticPieces.Count >= 40, "abandoned hamlet structures exist: " + gm.World.StaticPieces.Count);
            Check(gm.Inventory.Count(ItemId.Axe) == 1 && gm.Inventory.Count(ItemId.Wood) >= 30, "starter inventory");
            Safe(LogDiagnostics, "lighting diagnostics");

            // 01: base camp at spawn
            Safe(() =>
            {
                gm.TimeOfDay = 10.5f;
                gm.Player.Teleport(gm.SpawnPos(), 18f, 2f);
            }, "view base camp");
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("01_base_camp.png");

            // 02: camper exterior
            Safe(() =>
            {
                Vector3 feet = new Vector3(1.2f, WorldBuilder.HeightAt(1.2f, -35.4f) + 0.15f, -35.4f);
                Stand(feet, new Vector3(-3.1f, 3.85f, -32.6f));
            }, "view camper exterior");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("02_camper_exterior.png");

            // 02b: camper rear with the open doorway
            Safe(() =>
            {
                Vector3 feet = new Vector3(-3.0f, WorldBuilder.HeightAt(-3.0f, -38.0f) + 0.2f, -38.0f);
                Stand(feet, new Vector3(-3.0f, 3.45f, -34.4f));
            }, "view camper rear door");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("02b_camper_rear_door.png");

            // 03: camper interior, with compact furniture and running laptop + lantern
            Safe(() =>
            {
                VehicleHome camper = gm.World.Vehicles[0];
                Check(camper != null && camper.StaticWorld, "camper is static starter vehicle");
                if (camper == null) return;
                float f = camper.FloorTop;
                int vid = camper.Id;
                Place("camper_bed", camper.transform.TransformPoint(new Vector3(0f, f, -1.05f)), camper.transform.eulerAngles.y + 90f, -1, vid);
                Place("camper_kitchenette", camper.transform.TransformPoint(new Vector3(0.62f, f, -1.92f)), camper.transform.eulerAngles.y + 270f, -1, vid);
                Place("camper_desk", camper.transform.TransformPoint(new Vector3(-0.72f, f, -1.8f)), camper.transform.eulerAngles.y, -1, vid);
                var laptop = Place("laptop", camper.transform.TransformPoint(new Vector3(-0.72f, f + 0.735f, -1.8f)), camper.transform.eulerAngles.y + 90f, -1, vid);
                var lantern = Place("lantern", camper.transform.TransformPoint(new Vector3(0.55f, f + 0.46f, -1.07f)), camper.transform.eulerAngles.y, -1, vid);
                if (laptop != null) { laptop.Interact(gm.Player); Check(laptop.Powered, "laptop switches on"); }
                if (lantern != null) { lantern.Interact(gm.Player); Check(lantern.Powered, "lantern switches on"); }
                Check(gm.PlacedObjects.FindAll(o => o != null && o.VehicleId == vid).Count == 5, "five camper interior pieces registered");

                // The camper floor must be clear: no shell part may rise above the floor surface inside the living space.
                var under = camper.transform.Find("Underbody");
                float underTop = under != null ? under.localPosition.y + 0.1f : 99f;   // local to the camper, top of the 0.2 m underbody box
                float floorTopY = camper.FloorTop;
                Check(under != null && underTop < floorTopY - 0.005f, "camper underbody stays below the interior floor: top " + underTop.ToString("0.000") + " vs floor " + floorTopY.ToString("0.000"));
                WheelChecks(camper);

                // Rear door: starts open, toggles with the shared door interaction, and offers the right prompt.
                var rearDoor = camper.GetComponentInChildren<DoorInteractable>();
                Check(rearDoor != null && rearDoor.IsOpen && !rearDoor.IsLocked && rearDoor.Prompt(gm.Player).Contains("Close rear door"), "camper rear door starts open and offers [E] Close");
                if (rearDoor != null)
                {
                    rearDoor.Interact(gm.Player);
                    bool closedFlag = !rearDoor.IsOpen;
                    string promptClosed = rearDoor.Prompt(gm.Player);
                    rearDoor.ToggleLock();
                    bool lockedClosed = rearDoor.IsLocked && !rearDoor.IsOpen;
                    string promptLocked = rearDoor.Prompt(gm.Player);
                    rearDoor.Interact(gm.Player);
                    bool staysClosed = !rearDoor.IsOpen;
                    rearDoor.ToggleLock();
                    rearDoor.Interact(gm.Player);
                    Check(closedFlag && rearDoor.IsOpen && promptClosed.Contains("Open rear door") && promptClosed.Contains("Lock"), "camper rear door closes and reopens with [E]");
                    Check(lockedClosed && staysClosed && promptLocked.Contains("Unlock") && !rearDoor.IsLocked && rearDoor.IsOpen, "camper rear door locks (stays shut on [E]) and unlocks: " + promptLocked);
                }

                // Stand at the front of the living space and look down the aisle toward the rear door,
                // so the bed, desk with laptop and kitchenette are all in frame.
                gm.Player.CamPivot.localPosition = new Vector3(0f, 1.22f, 0f);
                Vector3 feet = camper.transform.TransformPoint(new Vector3(0.03f, f + 0.04f, -0.34f));
                Vector3 look = camper.transform.TransformPoint(new Vector3(0f, f + 0.80f, -2.35f));
                Stand(feet, look);
            }, "build camper interior");
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("03_camper_interior.png");

            // Rear doorway clearance: the closed door blocks a player-sized capsule; the open door lets it through.
            Safe(() =>
            {
                VehicleHome camper = gm.FindVehicle(1000)!;
                var d = camper.GetComponentInChildren<DoorInteractable>();
                if (d != null && d.IsOpen) d.Interact(gm.Player);
            }, "close rear door for clearance check");
            yield return new WaitForSecondsRealtime(0.7f);
            int walkMask = Layers.SurfaceBit | Layers.StructureBit | Layers.PlacedBit;
            bool doorClosedBlocks = false, doorOpenAllows = false, rearStepClear = false;
            Safe(() =>
            {
                VehicleHome camper = gm.FindVehicle(1000)!;
                Physics.SyncTransforms();
                doorClosedBlocks = !DoorwayCapsuleFree(camper, walkMask, 0f);
                camper.GetComponentInChildren<DoorInteractable>().Interact(gm.Player);
            }, "check closed rear door blocks the doorway");
            yield return new WaitForSecondsRealtime(0.7f);
            Safe(() =>
            {
                VehicleHome camper = gm.FindVehicle(1000)!;
                Physics.SyncTransforms();
                doorOpenAllows = DoorwayCapsuleFree(camper, walkMask, 0f);
                rearStepClear = DoorwayCapsuleFree(camper, walkMask, -0.3f);
            }, "check open rear doorway clearance");
            Check(doorClosedBlocks, "closed rear door blocks the doorway");
            Check(doorOpenAllows && rearStepClear, "open rear doorway fits a player-sized capsule: in door plane=" + doorOpenAllows + " behind=" + rearStepClear);

            Safe(() => gm.Player.CamPivot.localPosition = new Vector3(0f, 1.62f, 0f), "restore eye height");

            // 11: placement preview: foundation ghost on open ground, aimed through the crosshair with the real ghost code.
            Safe(() =>
            {
                gm.Inventory.Add(ItemId.Stone, 10);
                Vector3 feet = new Vector3(-12f, WorldBuilder.HeightAt(-12f, -44f) + 0.2f, -44f);
                Stand(feet, new Vector3(-12f, WorldBuilder.HeightAt(-12f, -52f), -52f));
                gm.Build.BeginPlacement(PlaceableCatalog.Get("foundation"));
            }, "preview foundation placement");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("11_building_ghost.png");
            Safe(() => gm.Build.CancelPlacement(true), "cancel placement preview");

            // 04: modular two-story cabin, built with the real support rules
            Safe(BuildHouse, "build modular house");
            Check(placeFailures.Count == 0, "all house pieces placed with support rules" + (placeFailures.Count > 0 ? " (" + string.Join("; ", placeFailures) + ")" : ""));
            Safe(() =>
            {
                Vector3 feet = new Vector3(5f, WorldBuilder.HeightAt(5f, -65f) + 0.2f, -65f);
                Stand(feet, new Vector3(5f, 4.5f, -50f));
            }, "view house exterior");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("04_house_exterior.png");

            // 22: free Asset Store models in the hamlet: brick house and fire hydrants
            Safe(() =>
            {
                Vector3 feet = new Vector3(30.5f, WorldBuilder.HeightAt(30.5f, 33.8f) + 0.2f, 33.8f);
                Stand(feet, new Vector3(20.5f, 6.2f, 40.5f));
            }, "view Asset Store house");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("22_asset_store_hamlet.png");
            Safe(() =>
            {
                Vector3 feet = new Vector3(38.4f, WorldBuilder.HeightAt(38.4f, 33.8f) + 0.2f, 33.8f);
                Stand(feet, new Vector3(40.0f, 4.25f, 30.9f));
            }, "view Asset Store hydrant");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("22b_hydrant.png");

            // 05/06: furnish the cabin, start the workstation, view the interior
            int failuresBeforeFurnishing = placeFailures.Count;
            Safe(FurnishHouse, "furnish house");
            Check(placeFailures.Count == failuresBeforeFurnishing, "all furniture and workstation pieces placed" + (placeFailures.Count > failuresBeforeFurnishing ? " (" + string.Join("; ", placeFailures.GetRange(failuresBeforeFurnishing, placeFailures.Count - failuresBeforeFurnishing)) + ")" : ""));

            Safe(() =>
            {
                var pc = Find("pc_tower", 0);
                var triple = Find("triple_monitor", 0);
                var single = Find("monitor", 0);
                if (pc != null) pc.Interact(gm.Player);
                if (single != null) single.Interact(gm.Player);
                Check(pc != null && pc.Powered, "PC tower powers on");
                Check(triple != null && triple.Powered, "triple monitors power on with the PC");
                Check(single != null && single.Powered, "single monitor powers on");
                var lamp = FindDyn("desk_lamp", 0);
                if (lamp != null) lamp.Interact(gm.Player);
                Check(lamp != null && lamp.Powered, "desk lamp switches on");
                var tableLantern = gm.PlacedObjects.Find(o => o != null && !o.IsStaticWorld && o.Def.Id == "lantern" && o.VehicleId == 0);
                if (tableLantern != null) tableLantern.Interact(gm.Player);
                Check(tableLantern != null && tableLantern.Powered, "living room lantern switches on");
            }, "power workstation");

            Safe(() =>
            {
                Vector3 feet = new Vector3(5.2f, 3.5f, -51.3f);
                Stand(feet, new Vector3(8.9f, 4.0f, -52.0f));
            }, "view workstation");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("05_house_workstation.png");

            Safe(() =>
            {
                Vector3 feet = new Vector3(8.75f, 3.5f, -53.05f);
                Stand(feet, new Vector3(4.2f, 3.9f, -48.2f));
            }, "view living room");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("06_house_living.png");

            // 07/08: UI panels
            Safe(() => SetField(gm.Ui, "invOpen", true), "open backpack UI");
            yield return new WaitForSecondsRealtime(0.35f);
            yield return Shot("07_backpack_crafting.png");
            Safe(() =>
            {
                gm.Ui.CloseAnyOpenPanel();
                SetField(gm.Ui, "buildCatalogOpen", true);
                SetField(gm.Ui, "catalogCategory", PlaceCategory.Workstation);
            }, "open build catalog UI");
            yield return new WaitForSecondsRealtime(0.35f);
            yield return Shot("08_build_catalog.png");
            Safe(() => gm.Ui.CloseAnyOpenPanel(), "close UI panels");
            yield return new WaitForSecondsRealtime(0.25f);

            // 08b-d: pause menu pages (Settings and Controls are shared with the title screen)
            Safe(() => SetField(gm.Ui, "paused", true), "open pause menu");
            yield return new WaitForSecondsRealtime(0.3f);
            Check(gm.Ui.PauseMenuOpen, "pause menu opens");
            yield return Shot("08b_pause_menu.png");
            Safe(() =>
            {
                gm.Ui.SetPage(false, 1);
                GameSettings.MouseSensitivity = 3.5f; GameSettings.InvertY = true; GameSettings.Volume = 0.5f; GameSettings.FieldOfView = 80f;
            }, "open settings page");
            yield return new WaitForSecondsRealtime(0.3f);
            Check(gm.Ui.CurrentPage(false) == 1, "pause menu has a settings page");
            yield return Shot("08c_settings.png");
            Safe(() => gm.Ui.SetPage(false, 2), "open controls page");
            yield return new WaitForSecondsRealtime(0.3f);
            Check(gm.Ui.CurrentPage(false) == 2, "pause menu has a controls page");
            yield return Shot("08d_controls.png");
            Safe(() => { gm.Ui.SetPage(false, 0); SetField(gm.Ui, "paused", false); }, "close pause menu");
            yield return new WaitForSecondsRealtime(0.2f);
            Check(gm.Ui.CurrentPage(false) == 0 && Mathf.Abs(gm.Player.Cam.fieldOfView - 80f) < 0.5f && Mathf.Abs(AudioListener.volume - 0.5f) < 0.01f, "settings reach the camera and audio: fov=" + gm.Player.Cam.fieldOfView.ToString("0.0") + " vol=" + AudioListener.volume.ToString("0.00"));
            // Restore in memory only, so the player's saved options are not changed by the self-test.
            Safe(() => { GameSettings.ResetToDefaults(); AudioListener.volume = GameSettings.Volume; }, "restore default settings");
            yield return new WaitForSecondsRealtime(0.1f);

            // Inventory slot clicks: hotbar slots select, backpack slots swap with the selected slot.
            Safe(() =>
            {
                var inv = gm.Inventory;
                int bag = -1;
                for (int i = InventorySystem.HotbarCount; i < InventorySystem.SlotCount; i++) if (inv.Slots[i].count > 0) { bag = i; break; }
                if (bag < 0) { inv.Add(ItemId.Stone, 2); for (int i = InventorySystem.HotbarCount; i < InventorySystem.SlotCount; i++) if (inv.Slots[i].count > 0) { bag = i; break; } }
                inv.SelectedIndex = 0;
                gm.Ui.SlotClicked(1);
                bool hot = inv.SelectedIndex == 1;
                gm.Ui.SlotClicked(0);
                if (bag >= 0)
                {
                    var a = inv.Slots[0]; var c = inv.Slots[bag];
                    gm.Ui.SlotClicked(bag);
                    bool swapped = inv.Slots[0].item == c.item && inv.Slots[0].count == c.count && inv.Slots[bag].item == a.item && inv.Slots[bag].count == a.count && inv.SelectedIndex == 0;
                    Check(swapped, "clicking a backpack slot swaps it with the selected hotbar slot: slot" + bag);
                    // swap back so later checks see the same hotbar
                    gm.Ui.SlotClicked(bag);
                }
                else Check(false, "backpack slot found for swap check");
                Check(hot, "clicking a hotbar slot selects it");
            }, "inventory slot clicks");
            yield return new WaitForSecondsRealtime(0.1f);

            // Hotbar wheel cycling wraps both ways and skips empty slots; the tablet switches apps.
            Safe(() =>
            {
                var inv = gm.Inventory;
                var backup = new InvSlot[InventorySystem.HotbarCount]; int sel0 = inv.SelectedIndex;
                for (int i = 0; i < backup.Length; i++) backup[i] = inv.Slots[i];
                for (int i = 0; i < backup.Length; i++) inv.Slots[i] = new InvSlot(ItemId.Axe, 0);
                inv.Slots[0] = new InvSlot(ItemId.Axe, 1); inv.Slots[2] = new InvSlot(ItemId.Spear, 1); inv.Slots[5] = new InvSlot(ItemId.Pistol, 1);
                inv.SelectedIndex = 0;
                gm.Player.CycleHotbar(-1); bool wrappedDown = inv.SelectedIndex == 5;   // skips the empty slots and wraps
                gm.Player.CycleHotbar(1); bool wrappedUp = inv.SelectedIndex == 0;
                gm.Player.CycleHotbar(1); bool skipsEmpty = inv.SelectedIndex == 2;
                gm.Player.CycleHotbar(0); bool zeroKeeps = inv.SelectedIndex == 2;
                for (int i = 0; i < backup.Length; i++) inv.Slots[i] = backup[i];
                inv.SelectedIndex = sel0;
                Check(wrappedDown && wrappedUp && skipsEmpty && zeroKeeps, "hotbar wheel cycling wraps both ways and skips empty slots: " + wrappedDown + "/" + wrappedUp + "/" + skipsEmpty + "/" + zeroKeeps);
            }, "hotbar cycle");
            Safe(() =>
            {
                gm.Ui.OpenTabletApp("backpack");
                bool a = gm.Ui.TabletApp == "backpack";
                gm.Ui.OpenTabletApp("build");
                bool b = gm.Ui.TabletApp == "build" && gm.Ui.ModalOpen;
                gm.Ui.OpenTabletApp("backpack");
                bool c = gm.Ui.TabletApp == "backpack";
                gm.Ui.CloseAnyOpenPanel();
                bool d = gm.Ui.TabletApp == "" && !gm.Ui.AnyModalOpen;
                Check(a && b && c && d, "tablet apps switch between backpack and build: " + a + "/" + b + "/" + c + "/" + d);
            }, "tablet app switch");
            yield return new WaitForSecondsRealtime(0.1f);

            // 09: night lighting at base camp
            Safe(() =>
            {
                gm.TimeOfDay = 21.3f;
                gm.SetWeather(WeatherKind.Clear);
                gm.WeatherSystemComp.UpdateSky();
                Vector3 feet = new Vector3(8f, WorldBuilder.HeightAt(8f, -42f) + 0.2f, -42f);
                Stand(feet, new Vector3(-1.5f, 4.2f, -34.5f));
            }, "night view of camp");
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("09_night_camp.png");
            Safe(() =>
            {
                gm.TimeOfDay = 10.5f;
                gm.WeatherSystemComp.UpdateSky();
            }, "return to morning");

            // Driving: enter the starter camper, drive forward with a small turn, brake, exit, and take a chase-camera shot.
            VehicleHome? driveCamper = gm.FindVehicle(1000);
            Vector3 driveStart = Vector3.zero; float driveStartYaw = 0f; bool drove = false;
            Safe(() =>
            {
                if (driveCamper == null) return;
                driveStart = driveCamper.transform.position; driveStartYaw = driveCamper.transform.eulerAngles.y;
                drove = gm.Player.StartDriving(driveCamper);
            }, "enter starter camper");
            Check(drove && driveCamper != null && driveCamper.IsDriving && gm.Player.Driving == driveCamper && !gm.Player.CC.enabled, "player enters the camper and starts driving");
            if (drove && driveCamper != null)
            {
                // Drive through the normal Update path with simulated key input (W + a little D), then brake.
                Safe(() => { driveCamper.TestDriveInput = true; driveCamper.TestFwd = 1f; driveCamper.TestSteer = 0.18f; driveCamper.TestBrake = false; }, "hold W and D");
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Shot("12_driving.png");
                // Wheels must roll around their axle and the front pair must steer while driving.
                // Sample the wheel angle every frame for a quarter second and add up the turns, because the
                // spin angle wraps at 360 degrees.
                float spinTotal = 0f, steerNow = 0f; bool rolling = true;
                {
                    Transform? w0 = driveCamper.Wheels.Length > 0 ? driveCamper.Wheels[0] : null;
                    if (w0 != null)
                    {
                        float prev = w0.localEulerAngles.x, t = 0f;
                        while (t < 0.25f)
                        {
                            yield return null;
                            t += Time.deltaTime;
                            float cur = w0.localEulerAngles.x;
                            spinTotal += Mathf.Abs(Mathf.DeltaAngle(prev, cur)); prev = cur;
                        }
                    }
                    Transform? wf = driveCamper.Wheels.Length > 2 ? driveCamper.Wheels[2] : null;
                    steerNow = wf != null ? Mathf.DeltaAngle(0f, wf.localEulerAngles.y) : 0f;
                    foreach (var w in driveCamper.Wheels)
                    {
                        var tyre = w != null ? w.Find("Tyre") : null;
                        if (tyre == null) { rolling = false; continue; }
                        Vector3 axleLocal = driveCamper.transform.InverseTransformDirection(tyre.up);
                        if (Mathf.Abs(axleLocal.y) > 0.05f || Mathf.Abs(axleLocal.x) < 0.95f) rolling = false;
                    }
                }
                Log("WHEELDRIVE spinIn025s=" + spinTotal.ToString("0") + " frontSteer=" + steerNow.ToString("0.0") + " rolling=" + rolling);
                Check(spinTotal > 30f, "wheels roll while driving: rear wheel turned " + spinTotal.ToString("0") + " deg in 0.25 s");
                Check(Mathf.Abs(steerNow) > 1f, "front wheels steer while driving: " + steerNow.ToString("0.0") + " deg");
                Check(rolling, "wheels keep their axle along the vehicle axle while driving");
                float moved = Vector3.Distance(driveStart, driveCamper.transform.position);
                float turned = Mathf.Abs(Mathf.DeltaAngle(driveStartYaw, driveCamper.transform.eulerAngles.y));
                Log("DRIVE moved=" + moved.ToString("0.00") + " turned=" + turned.ToString("0.0") + " speed=" + driveCamper.Speed.ToString("0.00") + " blockedFrames=" + driveCamper.BlockedFrames + " blocker=" + driveCamper.LastBlocker + " wheelBase=" + driveCamper.WheelBase.ToString("0.00") + " start=" + driveStart.ToString("0.0") + " now=" + driveCamper.transform.position.ToString("0.0"));
                Check(moved > 2f && turned > 3f, "camper moves and steers: moved " + moved.ToString("0.0") + " m, turned " + turned.ToString("0.0") + " deg");
                Check(driveCamper.HasBeenDriven && Mathf.Abs(driveCamper.transform.position.y - WorldBuilder.HeightAt(driveCamper.transform.position.x, driveCamper.transform.position.z)) < 0.8f, "camper follows the ground while driving");
                Safe(() => { driveCamper.TestFwd = 0f; driveCamper.TestSteer = 0f; driveCamper.TestBrake = true; }, "press Space brake");
                yield return new WaitForSecondsRealtime(1.8f);
                float stopped = Mathf.Abs(driveCamper.Speed);
                Safe(() => driveCamper.TestDriveInput = false, "release test input");
                Safe(() => gm.Player.StopDriving(true), "exit camper");
                yield return new WaitForSecondsRealtime(0.35f);
                Check(!driveCamper.IsDriving && gm.Player.Driving == null && gm.Player.CC.enabled && stopped < 0.1f, "brake stops the camper and player exits: speed " + stopped.ToString("0.00"));
                float side = Vector3.Distance(new Vector3(gm.Player.transform.position.x, 0f, gm.Player.transform.position.z), new Vector3(driveCamper.transform.position.x, 0f, driveCamper.transform.position.z));
                Check(side > 1.2f && gm.Player.transform.position.y > WorldBuilder.WaterLevel, "player exits beside the camper on the ground: " + side.ToString("0.0") + " m");
            }

            // Core gameplay systems
            Safe(FunctionalChecks, "gameplay checks");
            Safe(PlacementChecks, "placement checks");
            Safe(CatalogSweepChecks, "catalog placement sweep");

            // New systems: cash, gun magazines, weather field, night sky, run-over and rescue gear, new furniture and lights.
            IEnumerator featureChecks = FeatureChecks();
            while (true)
            {
                bool more;
                try { more = featureChecks.MoveNext(); }
                catch (Exception ex) { Check(false, "feature checks exception: " + ex.GetType().Name + ": " + ex.Message); break; }
                if (!more) break;
                yield return featureChecks.Current;
            }

            // Abandoned vehicle restoration and upgrades (leaves wreck 1001 restored and upgraded for the save test)
            IEnumerator restoreChecks = VehicleRestoreChecks();
            while (true)
            {
                bool more;
                try { more = restoreChecks.MoveNext(); }
                catch (Exception ex) { Check(false, "vehicle restoration checks exception: " + ex.GetType().Name + ": " + ex.Message); break; }
                if (!more) break;
                yield return restoreChecks.Current;
            }

            // Vehicle interior rotation, climbing onto roofs, and the villagers (their state is kept for the save test)
            IEnumerator climbNpcChecks = ClimbNpcChecks();
            while (true)
            {
                bool more;
                try { more = climbNpcChecks.MoveNext(); }
                catch (Exception ex) { Check(false, "climb and villager checks exception: " + ex.GetType().Name + ": " + ex.Message + " @ " + ex.StackTrace); break; }
                if (!more) break;
                yield return climbNpcChecks.Current;
            }

            // Save and load round trip
            Vector3 camperPosBefore = driveCamper != null ? driveCamper.transform.position : Vector3.zero; float camperYawBefore = driveCamper != null ? driveCamper.transform.eulerAngles.y : 0f;
            int structuresBefore = 0, placedBefore = 0, camperItemsBefore = 0, dynamicVehiclesBefore = 0, woodBefore = 0, chestScrapBefore = 0;
            bool pcOnBefore = false, tripleOnBefore = false, singleOnBefore = false, laptopOnBefore = false, lanternOnBefore = false, lampOnBefore = false, saved = false;
            float timeBefore = 0f;
            Safe(() =>
            {
                timeBefore = gm.TimeOfDay;
                structuresBefore = gm.Build.DynamicPieces.Count;
                placedBefore = gm.PlacedObjects.FindAll(o => o != null && !o.IsStaticWorld).Count;
                camperItemsBefore = gm.PlacedObjects.FindAll(o => o != null && o.VehicleId == 1000).Count;
                dynamicVehiclesBefore = gm.Vehicles.FindAll(v => v != null && !v.StaticWorld).Count;
                woodBefore = gm.Inventory.Count(ItemId.Wood);
                var chest = FindDyn("chest", 0);
                chestScrapBefore = chest != null ? StorageCount(chest, ItemId.Scrap) : 0;
                var pc = FindDyn("pc_tower", 0); pcOnBefore = pc != null && pc.Powered;
                var triple = FindDyn("triple_monitor", 0); tripleOnBefore = triple != null && triple.Powered;
                var single = FindDyn("monitor", 0); singleOnBefore = single != null && single.Powered;
                var laptop = FindDyn("laptop", 1000); laptopOnBefore = laptop != null && laptop.Powered;
                var lantern = FindDyn("lantern", 1000); lanternOnBefore = lantern != null && lantern.Powered;
                var lamp = FindDyn("desk_lamp", 0); lampOnBefore = lamp != null && lamp.Powered;
                saved = gm.SaveGame();
            }, "save game");
            Check(saved && File.Exists(GameManager.SavePath), "save file written: " + GameManager.SavePath);

            Safe(() =>
            {
                // Damage the live state, then load and make sure everything comes back.
                gm.Inventory.Clear();
                gm.Inventory.Add(ItemId.Wood, 1);
                gm.TimeOfDay = 3f;
            }, "change state before load");
            bool loaded = false;
            Safe(() => loaded = gm.LoadGame(), "load game");
            Check(loaded, "LoadGame returns true");
            yield return new WaitForSecondsRealtime(0.6f);

            Check(gm.Build.DynamicPieces.Count == structuresBefore, "load restores structures: " + gm.Build.DynamicPieces.Count + "/" + structuresBefore);
            Check(gm.PlacedObjects.FindAll(o => o != null && !o.IsStaticWorld).Count == placedBefore, "load restores placed objects: " + gm.PlacedObjects.FindAll(o => o != null && !o.IsStaticWorld).Count + "/" + placedBefore);
            Check(gm.Vehicles.FindAll(v => v != null && !v.StaticWorld).Count == dynamicVehiclesBefore, "load restores vehicles");
            Check(gm.Inventory.Count(ItemId.Wood) == woodBefore, "load restores inventory: wood " + gm.Inventory.Count(ItemId.Wood) + "/" + woodBefore);
            Check(Mathf.Abs(gm.TimeOfDay - timeBefore) < 0.05f, "load restores time of day: " + gm.TimeOfDay.ToString("0.00") + "/" + timeBefore.ToString("0.00"));
            var chestAfter = FindDyn("chest", 0);
            Check(chestAfter != null && StorageCount(chestAfter, ItemId.Scrap) == chestScrapBefore, "load restores chest storage: " + (chestAfter != null ? StorageCount(chestAfter, ItemId.Scrap) : -1) + "/" + chestScrapBefore);
            Check(gm.PlacedObjects.FindAll(o => o != null && o.VehicleId == 1000).Count == camperItemsBefore && camperItemsBefore >= 6, "camper furniture stays parented after load: " + gm.PlacedObjects.FindAll(o => o != null && o.VehicleId == 1000).Count + "/" + camperItemsBefore);
            var pcAfter = FindDyn("pc_tower", 0);
            var tripleAfter = FindDyn("triple_monitor", 0);
            var singleAfter = FindDyn("monitor", 0);
            var laptopAfter = FindDyn("laptop", 1000);
            var lanternAfter = FindDyn("lantern", 1000);
            var lampAfter = FindDyn("desk_lamp", 0);
            Check(pcAfter != null && pcAfter.Powered == pcOnBefore, "load restores PC power");
            Check(tripleAfter != null && tripleAfter.Powered == tripleOnBefore, "load restores monitor power");
            Check(singleAfter != null && singleAfter.Powered == singleOnBefore, "load restores single monitor power");
            Check(laptopAfter != null && laptopAfter.Powered == laptopOnBefore, "load restores laptop power");
            Check(lanternAfter != null && lanternAfter.Powered == lanternOnBefore, "load restores lantern power");
            Check(lampAfter != null && lampAfter.Powered == lampOnBefore, "load restores desk lamp power");
            var camperAfter = gm.FindVehicle(1000);
            Check(camperAfter != null && Vector3.Distance(camperAfter.transform.position, camperPosBefore) < 0.5f && Mathf.Abs(Mathf.DeltaAngle(camperAfter.transform.eulerAngles.y, camperYawBefore)) < 3f,
                "load restores the driven camper pose: " + (camperAfter != null ? Vector3.Distance(camperAfter.transform.position, camperPosBefore).ToString("0.00") + " m" : "missing"));
            var wreckAfter = gm.FindVehicle(1001); var rvAfter = gm.FindVehicle(1002);
            bool wreckPartsBack = wreckAfter != null && wreckAfter.transform.Find("UpgradeRack") != null && wreckAfter.transform.Find("UpgradeRack")!.gameObject.activeInHierarchy
                && wreckAfter.transform.Find("UpgradeSolar")!.gameObject.activeInHierarchy && wreckAfter.transform.Find("UpgradeOffroad")!.gameObject.activeInHierarchy
                && wreckAfter.transform.Find("WreckDebris")!.gameObject.activeSelf == false && wreckAfter.transform.Find("WreckDamage")!.gameObject.activeSelf == false;
            Check(wreckAfter != null && wreckAfter.RestoreStage == 3 && wreckAfter.Upgrades == 7 && wreckPartsBack,
                "load restores the restored camper and its upgrades: stage " + (wreckAfter != null ? wreckAfter.RestoreStage.ToString() : "-") + " upgrades " + (wreckAfter != null ? wreckAfter.Upgrades : -1));
            Check(rvAfter != null && rvAfter.RestoreStage == 0 && rvAfter.Upgrades == 0 && !rvAfter.Restored && rvAfter.transform.Find("WreckDebris")!.gameObject.activeSelf,
                "load keeps the untouched RV wreck abandoned");
            var maraAfter = gm.World.Npcs.Find(n => n != null && n.NpcId == "mara");
            var benAfter = gm.World.Npcs.Find(n => n != null && n.NpcId == "ben");
            var lenaAfter = gm.World.Npcs.Find(n => n != null && n.NpcId == "lena");
            Check(benAfter != null && benAfter.StockTotal() == 0 && !benAfter.Angry && !benAfter.KnockedOut, "load keeps the stolen stock empty and wakes the villager calm: stock " + (benAfter != null ? benAfter.StockTotal() : -1));
            Check(camperAfter != null && Mathf.Abs(camperAfter.Condition - 77f) < 0.6f, "load restores the camper crash damage: condition " + (camperAfter != null ? camperAfter.Condition.ToString("0") : "-") + "%");
            var fenceAfter = gm.World.Destructibles.Find(d => d != null && d.Id == brokenFenceForSave);
            Check(fenceAfter != null && fenceAfter.Broken && fenceAfter.Health <= 0f, "load keeps a broken fence broken: " + (fenceAfter != null && fenceAfter.Broken));
            int cellarsAfter = 0;
            bool pitsBack = gm.World.ExcavationCount == 2;
            foreach (var pc in gm.Build.DynamicPieces)
            {
                if (pc == null || pc.Def.Excavation <= 0f) continue;
                cellarsAfter++;
                if (Physics.Raycast(new Vector3(pc.transform.position.x, pc.transform.position.y + 3f, pc.transform.position.z), Vector3.down, out _, 30f, Layers.GroundBit, QueryTriggerInteraction.Ignore)) pitsBack = false;
            }
            if (cellarsAfter != 2) pitsBack = false;
            Check(pitsBack, "load restores the basement and bunker and re-digs their pits: rooms " + cellarsAfter + " pits " + gm.World.ExcavationCount);
            var spAfter = brokenStaticForSave != null ? gm.World.StaticPieces.Find(pc => pc != null && pc.Def != null && pc.Def.Id == brokenStaticForSave.def && Vector3.Distance(pc.transform.position, brokenStaticForSave.pos) < 0.2f) : null;
            Check(spAfter != null && spAfter.Broken && !spAfter.gameObject.activeSelf, "load keeps a broken village wall broken: " + (spAfter != null && spAfter.Broken) + " hidden " + (spAfter != null && !spAfter.gameObject.activeSelf));
            Check(maraAfter != null && maraAfter.TradesDone == 1 && lenaAfter != null && lenaAfter.QuestDone && benAfter != null && benAfter.QuestDone,
                "load restores villager trades and finished requests: trades " + (maraAfter != null ? maraAfter.TradesDone : -1) + " lena " + (lenaAfter != null && lenaAfter.QuestDone) + " ben " + (benAfter != null && benAfter.QuestDone));
            Check(gm.Started && !gm.Player.IsDead, "game is playable after load");

            // Final view after load: outside the house, to show the restored building
            Safe(() =>
            {
                Vector3 feet = new Vector3(5f, WorldBuilder.HeightAt(5f, -65f) + 0.2f, -65f);
                Stand(feet, new Vector3(5f, 4.5f, -50f));
            }, "view after load");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("10_after_load.png");

            // Visual showcase: close views of the wildlife rigs and the camper details.
            Safe(() =>
            {
                gm.TimeOfDay = 10.5f; gm.SetWeather(WeatherKind.Clear); gm.Player.CamPivot.localPosition = new Vector3(0f, 1.62f, 0f);
            }, "set daylight for visual shots");
            yield return new WaitForSecondsRealtime(0.3f);

            // 23: wildlife close-ups. Each animal is paused in a mid-stride pose on the open grass near camp.
            string[] speciesList = { "Deer", "Wolf", "Bear", "Rabbit", "Fox", "Boar" };
            float[] gapList = { 3.1f, 2.6f, 3.4f, 1.6f, 2.0f, 2.5f };
            var usedSpots = new List<Vector3>();
            for (int si = 0; si < speciesList.Length; si++)
            {
                string sp = speciesList[si];
                Safe(() =>
                {
                    var ai = gm.World.Animals.Find(a => a != null && a.Species == sp);
                    if (ai == null) return;
                    ai.enabled = false;
                    var cc = ai.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    // Find an open grass spot with no vehicle or building near it.
                    Vector3 spot = new Vector3(8f, 0f, 12f);
                    for (int cz = -70; cz <= 40; cz += 6)
                        for (int cx = -70; cx <= 70; cx += 6)
                        {
                            float gy = WorldBuilder.HeightAt(cx, cz);
                            if (gy < 0.6f) { continue; }
                            Vector3 c = new Vector3(cx, gy + 0.6f, cz);
                            if (Physics.CheckSphere(c, 6f, Layers.StructureBit | Layers.PlacedBit, QueryTriggerInteraction.Ignore)) continue;
                            if (Mathf.Abs(gy - WorldBuilder.HeightAt(cx + 3f, cz)) > 0.9f || Mathf.Abs(gy - WorldBuilder.HeightAt(cx, cz + 3f)) > 0.9f) continue;
                            bool taken = false;
                            for (int u = 0; u < usedSpots.Count; u++) if (Vector3.Distance(usedSpots[u], c) < 8f) { taken = true; break; }
                            if (taken) continue;
                            spot = new Vector3(cx, gy + 0.05f, cz);
                            usedSpots.Add(c);
                            cz = 999; break;
                        }
                    ai.transform.position = spot;
                    float faceYaw = 150f;   // three-quarter view toward the camera
                    ai.transform.rotation = Quaternion.Euler(0f, faceYaw, 0f);
                    for (int k = 0; k < 14; k++) CallPrivate(ai, "Animate", 0.02f, 1.5f);
                    Vector3 front = Quaternion.Euler(0f, faceYaw, 0f) * Vector3.forward;
                    Vector3 side = Quaternion.Euler(0f, faceYaw, 0f) * Vector3.right;
                    Vector3 feetPos = spot + front * gapList[si] + side * (gapList[si] * 0.45f);
                    feetPos.y = WorldBuilder.HeightAt(feetPos.x, feetPos.z) + 0.12f;
                    Log("WILDLIFE " + sp + " at " + spot.ToString("0.0"));
                    Stand(feetPos, spot + Vector3.up * (sp == "Rabbit" ? 0.34f : sp == "Deer" ? 0.95f : sp == "Wolf" ? 0.7f : sp == "Fox" ? 0.48f : sp == "Boar" ? 0.72f : 1.0f));
                }, "pose " + sp + " for a visual shot");
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("23" + (si == 0 ? "" : ((char)('a' + si - 1)).ToString()) + "_wild_" + sp.ToLower() + ".png");
            }

            // 23f: a calm deer bedded down to rest, with the legs folded under the body.
            {
                Safe(() =>
                {
                    AnimalAI deer = null;
                    foreach (var a in gm.World.Animals) if (a != null && a.Species == "Deer" && a.gameObject.activeInHierarchy) { deer = a; break; }
                    if (deer == null) return;
                    float yaw = 150f; Vector3 spot = deer.transform.position; spot.y = WorldBuilder.HeightAt(spot.x, spot.z) + 0.05f;
                    deer.transform.position = spot; deer.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    deer.TestRest(true);
                    for (int k = 0; k < 70; k++) CallPrivate(deer, "Animate", 0.03f, 0f);
                    Vector3 front = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                    Vector3 fp = spot + front * 2.5f + side * 1.1f; fp.y = WorldBuilder.HeightAt(fp.x, fp.z) + 0.12f;
                    Log("WILDLIFE DeerRest at " + spot.ToString("0.0"));
                    Stand(fp, spot + Vector3.up * 0.45f);
                }, "pose resting deer for a visual shot");
                yield return new WaitForSecondsRealtime(0.35f);
                yield return Shot("23f_wild_deer_rest.png");
                foreach (var a in gm.World.Animals) if (a != null && a.Species == "Deer") a.TestRest(false);
            }

            // 24: camper front and wheel details.
            Safe(() =>
            {
                var camper = gm.FindVehicle(1000); if (camper == null) return;
                Transform ct = camper.transform;
                Vector3 feetPos = ct.TransformPoint(new Vector3(2.7f, 0f, 4.3f));
                feetPos.y = WorldBuilder.HeightAt(feetPos.x, feetPos.z) + 0.12f;
                Stand(feetPos, ct.TransformPoint(new Vector3(0f, camper.FloorTop + 0.75f, 1.4f)));
            }, "view camper front details");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("24_camper_front.png");
            Safe(() =>
            {
                var camper = gm.FindVehicle(1000); if (camper == null) return;
                Transform ct = camper.transform;
                Vector3 feetPos = ct.TransformPoint(new Vector3(3.9f, 0f, 3.9f));
                feetPos.y = WorldBuilder.HeightAt(feetPos.x, feetPos.z) + 0.12f;
                Stand(feetPos, ct.TransformPoint(new Vector3(0.95f, 0.5f, 1.78f)));
            }, "view camper wheel details");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("24b_camper_wheel.png");

            // 25: the settler villager (third human look) in the hamlet.
            Safe(() =>
            {
                var lena = gm.World.Npcs.Find(n => n != null && n.NpcId == "lena");
                if (lena == null) return;
                Vector3 lp = lena.transform.position;
                Vector3 feetPos = lp + lena.transform.forward * 2.3f;
                feetPos.y = WorldBuilder.HeightAt(feetPos.x, feetPos.z) + 0.12f;
                Stand(feetPos, lp + Vector3.up * 1.35f);
            }, "view settler Lena");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("25_villager_settler.png");

            // 26: a dead deer carcass with the butcher prompt. 27: the hunting rifle in first person.
            Safe(() =>
            {
                var deerShot = gm.World.Animals.Find(a => a != null && a.Species == "Deer");
                if (deerShot == null) return;
                if (deerShot.GetComponent<CharacterController>() == null) return;
                Vector3 c = new Vector3(-24f, 0f, -14f); c.y = WorldBuilder.HeightAt(c.x, c.z) + 0.06f;
                deerShot.enabled = false;
                var cc0 = deerShot.GetComponent<CharacterController>(); if (cc0 != null) cc0.enabled = false;
                deerShot.transform.position = c; deerShot.transform.rotation = Quaternion.Euler(0f, 60f, 0f);
                for (int k = 0; k < 6; k++) CallPrivate(deerShot, "Animate", 0.02f, 0f);
                deerShot.DamageFrom(999f, c + Vector3.right * 2f);
            }, "pose a deer carcass");
            yield return new WaitForSecondsRealtime(0.5f);
            Safe(() =>
            {
                // Find the carcass that was just placed (or the nearest one) and stand in front of its real position.
                Vector3 look = new Vector3(-24f, 0f, -14f);
                AnimalCorpse? near = null; float best = 999f;
                foreach (var k in UnityEngine.Object.FindObjectsByType<AnimalCorpse>(FindObjectsSortMode.None))
                {
                    float d = Vector3.Distance(k.transform.position, look);
                    if (d < best) { best = d; near = k; }
                }
                Log("CARCASS nearest=" + (near != null ? near.DisplayName + " at " + near.transform.position.ToString("0.00") + " dist " + best.ToString("0.0") : "none"));
                if (near == null) return;
                Vector3 origin = near.transform.position;
                Vector3 feetPos = origin + new Vector3(1.4f, 0f, -2.0f);
                feetPos.y = WorldBuilder.HeightAt(feetPos.x, feetPos.z) + 0.12f;
                Stand(feetPos, origin + Vector3.up * 0.3f);
                Physics.SyncTransforms();
            }, "aim at the deer carcass");
            yield return new WaitForSecondsRealtime(0.5f);
            Log("CARCASS prompt=\"" + gm.Player.PromptText + "\"");
            yield return Shot("26_deer_carcass.png");
            Safe(() =>
            {
                gm.Inventory.Slots[5] = new InvSlot(ItemId.Rifle, 1);
                gm.Inventory.SelectedIndex = 5;
                Vector3 feetPos = new Vector3(-24f, 0f, -11f);
                feetPos.y = WorldBuilder.HeightAt(feetPos.x, feetPos.z) + 0.12f;
                Stand(feetPos, new Vector3(-30f, feetPos.y + 1.3f, -24f));
            }, "equip the hunting rifle");
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("27_rifle_view.png");

            // Run over a villager: drive the camper through Lena on open ground. This is the last check, so the
            // knocked-out villager cannot affect any other test.
            Safe(() =>
            {
                var camperNpc = gm.FindVehicle(1000);
                var lena = gm.World.Npcs.Find(n => n != null && n.NpcId == "lena");
                if (camperNpc == null || lena == null) { Check(false, "camper and Lena found for the villager run-over check"); return; }
                if (!FindOpenLane(12f, out Vector3 laneSpot, out float laneYaw)) { Check(false, "open lane found for the villager run-over check"); return; }
                camperNpc.SetPose(laneSpot, laneYaw);
                Vector3 fwd = Quaternion.Euler(0f, laneYaw, 0f) * Vector3.forward;
                Vector3 vp = laneSpot + fwd * 6f; vp.y = WorldBuilder.HeightAt(vp.x, vp.z);
                lena.enabled = false;   // hold her still in the lane but keep her collider active
                lena.transform.position = vp; Physics.SyncTransforms();
                int hits0 = camperNpc.RunOverHits;
                for (int i = 0; i < 150 && camperNpc.RunOverHits == hits0; i++) camperNpc.DriveStep(1f / 60f, 1f, 0f, false);
                Check(camperNpc.RunOverHits > hits0 && lena.KnockedOut, "the camper runs over a villager and knocks her out: hits=" + (camperNpc.RunOverHits - hits0) + " knockedOut=" + lena.KnockedOut);
                lena.enabled = true;
                camperNpc.ResetToHome(); Physics.SyncTransforms();
            }, "villager run-over");

            // One more hit on the knocked-out Lena is fatal. The body stays down and can be searched until empty.
            Safe(() =>
            {
                var lena = gm.World.Npcs.Find(n => n != null && n.NpcId == "lena");
                if (lena == null) { Check(false, "Lena found for the villager death check"); return; }
                bool wasDown = lena.KnockedOut;
                lena.enabled = false;
                lena.TakeHit(30f, gm.Player);
                bool dead = wasDown && lena.Dead && !lena.KnockedOut && lena.Health <= 0f;
                gm.Inventory.Slots[0] = default;   // make room for one item
                lena.Stock = new[] { new Cost(ItemId.Scrap, 2) };
                bool took = lena.TrySteal(gm.Inventory, out string mTake) && mTake.StartsWith("Took 1 Scrap");
                lena.TrySteal(gm.Inventory, out _);   // the second scrap
                bool empty = !lena.TrySteal(gm.Inventory, out string mNone) && mNone == "There is nothing left to take from Lena.";
                lena.enabled = true;
                Check(dead && took && empty, "a hit on a knocked-out villager kills them and the body is searched until empty: dead=" + lena.Dead + " take=\"" + mTake + "\" empty=\"" + mNone + "\"");
            }, "villager death check");

            // The self-test uses its own save file; remove it so the next run starts clean and the title screen shows New Game.
            Safe(() => { if (File.Exists(GameManager.SavePath)) File.Delete(GameManager.SavePath); }, "remove self-test save");

            Log("SUMMARY passed=" + passed + " failed=" + failed + " placeFailures=" + placeFailures.Count);
            if (failures.Count > 0) Log("FAILED_CHECKS " + string.Join(" | ", failures));
            Log(failed == 0 ? "SELFTEST_OK" : "SELFTEST_FAILED");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        // ------------------------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------------------------
        PlacedObject? Place(string id, Vector3 pos, float yaw, int vehicleId = 0, int unusedTag = 0)
        {
            // Camper calls pass -1 as vehicleId and the real vehicle id in the last parameter.
            if (vehicleId < 0) vehicleId = unusedTag;
            var go = gm.Build.PlaceDirect(id, pos, yaw, false, vehicleId, true);
            if (go == null) { placeFailures.Add(id + "@" + pos.ToString("0.0")); return null; }
            return go.GetComponent<PlacedObject>();
        }

        PlacedObject? FindDyn(string id, int vehicleId)
        {
            return gm.PlacedObjects.Find(o => o != null && !o.IsStaticWorld && o.Def.Id == id && o.VehicleId == vehicleId);
        }

        PlacedObject? Find(string id, int vehicleId) => FindDyn(id, vehicleId);

        static int StorageCount(PlacedObject obj, ItemId item)
        {
            int n = 0;
            foreach (var s in obj.Storage) if (s.count > 0 && s.item == item) n += s.count;
            return n;
        }

        int SlotOf(ItemId item)
        {
            for (int i = 0; i < InventorySystem.HotbarCount; i++)
                if (gm.Inventory.Slots[i].count > 0 && gm.Inventory.Slots[i].item == item) return i;
            return 0;
        }

        // ------------------------------------------------------------------------------------
        // House: 2 x 2 cells at x = 4, 8 and z = -52, -48, with a second story on cell (4, -48)
        // ------------------------------------------------------------------------------------
        void BuildHouse()
        {
            placeFailures.Clear();
            const float fBase = 3.0f;        // foundation base
            const float flBase = 3.25f;      // floor base = foundation top
            const float wBase = 3.45f;       // wall base = floor top
            const float rBase = 6.45f;       // first roof base = wall top
            const float w2Base = 6.65f;      // second-story wall base = second floor top
            const float r2Base = 9.65f;      // top roof base

            int[] xs = { 4, 8 };
            int[] zs = { -52, -48 };
            foreach (int x in xs) foreach (int z in zs)
            {
                Place("foundation", new Vector3(x, fBase, z), 0f, 0, 0);
                Place("floor", new Vector3(x, flBase, z), 0f, 0, 1);
            }

            // Perimeter walls of the 8 x 8 m cabin.
            // South side (z = -54): door in the left cell, window in the right cell.
            Place("door", new Vector3(4, wBase, -54), 0f, 0, 2);
            Place("window", new Vector3(8, wBase, -54), 0f, 0, 2);
            // North side (z = -46): solid wall and one window.
            Place("wall", new Vector3(4, wBase, -46), 0f, 0, 2);
            Place("window", new Vector3(8, wBase, -46), 0f, 0, 2);
            // West (x = 2) and east (x = 10) sides.
            Place("wall", new Vector3(2, wBase, -52), 90f, 0, 2);
            Place("wall", new Vector3(2, wBase, -48), 90f, 0, 2);
            Place("wall", new Vector3(10, wBase, -52), 90f, 0, 2);
            Place("wall", new Vector3(10, wBase, -48), 90f, 0, 2);

            // Roof over three cells; the fourth cell (4, -48) becomes the upper story.
            Place("roof", new Vector3(4, rBase, -52), 0f, 0, 3);
            Place("roof", new Vector3(8, rBase, -52), 0f, 0, 3);
            Place("roof", new Vector3(8, rBase, -48), 0f, 0, 3);
            Place("floor", new Vector3(4, rBase, -48), 0f, 0, 3);

            // Second story walls on cell (4, -48), then its roof.
            Place("wall", new Vector3(4, w2Base, -50), 0f, 0, 4);
            Place("wall", new Vector3(4, w2Base, -46), 0f, 0, 4);
            Place("wall", new Vector3(2, w2Base, -48), 90f, 0, 4);
            Place("wall", new Vector3(6, w2Base, -48), 90f, 0, 4);
            Place("roof", new Vector3(4, r2Base, -48), 0f, 0, 4);

            Log("HOUSE pieces attempted=25 dynamic=" + gm.Build.DynamicPieces.Count);
        }

        void FurnishHouse()
        {
            const float y = 3.45f;      // floor top
            const float deskTop = 4.24f;

            // East desk: triple-monitor gaming workstation facing into the room.
            Place("pc_desk", new Vector3(9.0f, y, -52.0f), 270f, 0, 10);
            Place("triple_monitor", new Vector3(8.93f, deskTop, -52.0f), 270f, 0, 10);
            Place("keyboard_mouse", new Vector3(8.95f, deskTop, -52.0f), 270f, 0, 10);
            Place("gaming_chair", new Vector3(7.78f, y, -52.0f), 90f, 0, 10);
            Place("pc_tower", new Vector3(9.55f, y, -50.55f), 270f, 0, 10);
            Place("speakers", new Vector3(9.5f, y, -49.75f), 270f, 0, 10);

            // West desk: single-monitor writing / work corner.
            Place("pc_desk", new Vector3(3.0f, y, -52.0f), 90f, 0, 11);
            Place("monitor", new Vector3(3.13f, deskTop, -52.0f), 90f, 0, 11);
            Place("keyboard_mouse", new Vector3(3.05f, deskTop, -52.0f), 90f, 0, 11);
            Place("desk_lamp", new Vector3(2.98f, deskTop, -51.25f), 90f, 0, 11);

            // North wall: sideboard with accessories, headphones and a lantern.
            Place("sideboard", new Vector3(4.3f, y, -46.70f), 0f, 0, 12);
            Place("accessories", new Vector3(4.3f, 4.17f, -46.70f), 0f, 0, 12);
            Place("headphones", new Vector3(3.65f, 4.17f, -46.70f), 0f, 0, 12);
            Place("lantern", new Vector3(5.0f, 4.17f, -46.70f), 0f, 0, 12);
            Place("lantern", new Vector3(4.25f, y + 0.5f, -48.9f), 0f, 0, 13);

            // Bedroom corner, living area, storage and extras.
            Place("bed", new Vector3(9.2f, y, -47.55f), 90f, 0, 13);
            Place("sofa", new Vector3(2.74f, y, -48.9f), 90f, 0, 13);
            Place("coffee_table", new Vector3(4.25f, y, -48.9f), 0f, 0, 13);
            Place("dining_chair", new Vector3(4.25f, y, -47.75f), 180f, 0, 13);
            Place("plant", new Vector3(7.0f, y, -48.0f), 0f, 0, 13);
            Place("chest", new Vector3(6.9f, y, -53.0f), 0f, 0, 13);
            Place("camper_cabinet", new Vector3(5.6f, y, -53.45f), 0f, 0, 13);
            Place("bookshelf", new Vector3(2.95f, y, -53.46f), 0f, 0, 13);
            Place("water_barrel", new Vector3(6.4f, WorldBuilder.HeightAt(6.4f, -55.4f), -55.4f), 0f, 0, 14);

            Log("FURNISH dynamicPlaced=" + gm.PlacedObjects.FindAll(o => o != null && !o.IsStaticWorld).Count + " failures=" + string.Join("; ", placeFailures));
        }

        void LogDiagnostics()
        {
            var sun = gm.World.Sun; var moon = gm.World.Moon; var cam = gm.Player.Cam;
            var data = cam.GetUniversalAdditionalCameraData();
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            var f = sun.transform.forward;
            Log("DIAG sunI=" + sun.intensity.ToString("F2") + " sunOn=" + sun.isActiveAndEnabled + " sunFwd=(" + f.x.ToString("F2") + "," + f.y.ToString("F2") + "," + f.z.ToString("F2") + ")"
                + " sunCol=" + sun.color + " rsSunIsSun=" + (RenderSettings.sun == sun) + " moonI=" + moon.intensity.ToString("F2")
                + " ambI=" + RenderSettings.ambientIntensity.ToString("F2") + " ambMode=" + RenderSettings.ambientMode + " ambSky=" + RenderSettings.ambientSkyColor + " ambEq=" + RenderSettings.ambientEquatorColor
                + " fog=" + RenderSettings.fog + " fogDensity=" + RenderSettings.fogDensity.ToString("F4") + " fogCol=" + RenderSettings.fogColor
                + " skybox=" + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "null") + " skyTemplate=" + (Resources.Load<Material>("SkyTemplate") != null)
                + " skyShader=" + (Shader.Find("Skybox/Procedural") != null) + " litShader=" + (Shader.Find("Universal Render Pipeline/Lit") != null)
                + " camClear=" + cam.clearFlags + " camBg=" + cam.backgroundColor + " pp=" + data.renderPostProcessing + " rp=" + (rp != null ? rp.name : "null")
                + " quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()] + " time=" + gm.TimeOfDay.ToString("F2") + " weather=" + gm.Weather);
        }

        // ------------------------------------------------------------------------------------
        // Gameplay systems without mouse/keyboard input
        // ------------------------------------------------------------------------------------
        void FunctionalChecks()
        {
            var inv = gm.Inventory;
            var p = gm.Player;

            // Gathering with the axe (selected hotbar slot 0)
            inv.SelectedIndex = SlotOf(ItemId.Axe);
            var tree = gm.World.Nodes.Find(n => n != null && n.Kind == ResourceKind.Wood && n.Remaining > 2f && n.FullVisual != null);
            if (tree != null)
            {
                int wood0 = inv.Count(ItemId.Wood); float rem0 = tree.Remaining;
                tree.Gather(p, true);
                Check(inv.Count(ItemId.Wood) - wood0 == 4 && Mathf.Abs(tree.Remaining - (rem0 - 1f)) < 0.001f, "gather tree with axe: +4 Wood and node depletes");
            }
            else Check(false, "tree resource node found");

            var rock = gm.World.Nodes.Find(n => n != null && n.Kind == ResourceKind.Stone && n.Remaining > 2f);
            if (rock != null)
            {
                int stone0 = inv.Count(ItemId.Stone);
                rock.Gather(p, true);
                Check(inv.Count(ItemId.Stone) - stone0 == 3, "gather rock with axe: +3 Stone");
            }
            else Check(false, "stone resource node found");

            var water = gm.World.Nodes.Find(n => n != null && n.Kind == ResourceKind.Water);
            if (water != null)
            {
                int water0 = inv.Count(ItemId.Water);
                water.Gather(p, false);
                Check(inv.Count(ItemId.Water) - water0 == 1, "collect lake water: +1 Water");
            }
            else Check(false, "lake water node found");

            var loot = gm.World.Nodes.Find(n => n != null && n.Kind == ResourceKind.Loot && n.Remaining > 0.5f);
            if (loot != null)
            {
                int total0 = TotalItems(inv);
                loot.Gather(p, false);
                Check(loot.Remaining <= 0.001f && TotalItems(inv) > total0, "scavenge loot container");
            }
            else Check(false, "unlooted container found");

            // Craft through the same method the craft button uses
            inv.Add(ItemId.Cloth, 2); inv.Add(ItemId.Herb, 2);
            int band0 = inv.Count(ItemId.Bandage), cloth0 = inv.Count(ItemId.Cloth), herb0 = inv.Count(ItemId.Herb);
            var bandageRecipe = RecipeCatalog.All.Find(r => r.Id == "bandage");
            CallPrivate(gm.Ui, "Craft", bandageRecipe!);
            Check(inv.Count(ItemId.Bandage) == band0 + 1 && inv.Count(ItemId.Cloth) == cloth0 - 1 && inv.Count(ItemId.Herb) == herb0 - 1, "craft Bandage through UI action");

            // Eat food with the same method the F key uses
            inv.SelectedIndex = SlotOf(ItemId.Food);
            p.Hunger = 40f;
            int food0 = inv.Count(ItemId.Food), slot0 = inv.SelectedIndex;
            CallPrivate(p, "UseSelected");
            Check(p.Hunger > 60f && inv.Count(ItemId.Food) == food0 - 1, "use food: hunger rises and item is consumed");

            // Cook a meal (campfire / stove / UI recipe all call this)
            inv.Add(ItemId.Food, 4); inv.Add(ItemId.Fuel, 3);
            int food1 = inv.Count(ItemId.Food), fuel1 = inv.Count(ItemId.Fuel), meal1 = inv.Count(ItemId.Meal);
            bool cooked = gm.CookMeal(p);
            Check(cooked && inv.Count(ItemId.Meal) == meal1 + 1 && inv.Count(ItemId.Food) == food1 - 2 && inv.Count(ItemId.Fuel) == fuel1 - 1, "cook meal: Food x2 + Fuel x1 -> Cooked Meal");

            // Campfire interaction also cooks
            var fire = gm.World.StaticPlaced.Find(o => o != null && o.Def.Id == "campfire");
            if (fire != null)
            {
                inv.Add(ItemId.Food, 2); inv.Add(ItemId.Fuel, 1);
                int meal2 = inv.Count(ItemId.Meal);
                fire.Interact(p);
                Check(inv.Count(ItemId.Meal) == meal2 + 1, "campfire interaction cooks a meal");
            }
            else Check(false, "campfire object found");

            // Top up building materials, then test building placement validation.
            inv.Add(ItemId.Wood, 12); inv.Add(ItemId.Stone, 8);
            int woodA = inv.Count(ItemId.Wood);
            var badSupport = gm.Build.PlaceDirect("floor", new Vector3(20f, 3.2f, -52f), 0f, false, 0, true);
            Check(badSupport == null, "unsupported floor is refused");
            var duplicate = gm.Build.PlaceDirect("foundation", new Vector3(4f, 3.0f, -52f), 0f, false, 0, false);
            Check(duplicate == null, "occupied cell is refused");
            var paid = gm.Build.PlaceDirect("foundation", new Vector3(14f, 3.0f, -52f), 0f, true, 0, false);
            Check(paid != null && inv.Count(ItemId.Wood) == woodA - 6, "placement spends materials");
            gm.Build.RemovePiece(paid!.GetComponent<BuildingPiece>(), 1f);
            Check(inv.Count(ItemId.Wood) == woodA, "demolition refunds materials");

            // Storage chest: store, take, store again (left full for the save test)
            var chest = FindDyn("chest", 0);
            if (chest != null)
            {
                inv.Add(ItemId.Scrap, 12); inv.Add(ItemId.Wood, 8);
                chest.StoreMaterials(inv);
                bool stored = StorageCount(chest, ItemId.Scrap) >= 12 && StorageCount(chest, ItemId.Wood) >= 8;
                chest.TakeAll(inv);
                bool taken = chest.CopyStorage().Count == 0 && inv.Count(ItemId.Scrap) >= 12;
                chest.StoreMaterials(inv);
                Check(stored, "chest stores raw materials");
                Check(taken, "chest Take All returns materials");
                // One-at-a-time moves used by the [Take 1] and [Store 1] buttons in the storage panel.
                chest.TakeAll(inv); chest.StoreMaterials(inv);
                int sHave = StorageCount(chest, ItemId.Scrap), bHave = inv.Count(ItemId.Scrap);
                int sIdx = chest.Storage.FindIndex(s => s.count > 0 && s.item == ItemId.Scrap);
                bool tookOne = sIdx >= 0 && chest.TakeOne(inv, sIdx) && StorageCount(chest, ItemId.Scrap) == sHave - 1 && inv.Count(ItemId.Scrap) == bHave + 1;
                bool storedOne = chest.StoreOne(inv, ItemId.Scrap, 1) && StorageCount(chest, ItemId.Scrap) == sHave && inv.Count(ItemId.Scrap) == bHave;
                Check(tookOne, "storage Take 1 moves one item to the backpack");
                Check(storedOne, "storage Store 1 moves one item into the container");
                Check(StorageCount(chest, ItemId.Scrap) >= 12, "chest keeps stored materials for the save test");
            }
            else Check(false, "chest found");

            // PC + monitors + lights
            var pc = FindDyn("pc_tower", 0);
            var triple = FindDyn("triple_monitor", 0);
            if (pc != null && triple != null)
            {
                if (!pc.Powered) pc.Interact(p);
                Check(pc.Powered && triple.Powered, "PC tower powers on nearby monitors");
            }
            else Check(false, "PC tower and triple monitors found");

            // A bed can be slept in at any hour through the shared interaction path
            var bed = FindDyn("bed", 0);
            if (bed != null)
            {
                float day0 = gm.Day; float t0 = gm.TimeOfDay; p.Energy = 20f;
                bed.Interact(p);
                Check(p.Energy > 90f && Mathf.Abs(gm.TimeOfDay - t0) > 0.01f, "sleep in bed restores energy and advances time (day " + day0 + " -> " + gm.Day + ")");
                gm.TimeOfDay = 10.5f; gm.WeatherSystemComp.UpdateSky();
            }
            else Check(false, "bed found");

            // Weather switching
            gm.SetWeather(WeatherKind.Rain); bool rain = gm.Weather == WeatherKind.Rain;
            gm.SetWeather(WeatherKind.Fog); bool fog = gm.Weather == WeatherKind.Fog;
            gm.SetWeather(WeatherKind.Storm); bool storm = gm.Weather == WeatherKind.Storm;
            gm.SetWeather(WeatherKind.Clear);
            Check(rain && fog && storm && gm.Weather == WeatherKind.Clear, "weather switches between Rain, Fog, Storm and Clear");

            // House doors use the same DoorInteractable: lock, stay shut, unlock and open.
            BuildingPiece? doorPiece = null;
            foreach (var piece in gm.Build.DynamicPieces) if (piece != null && piece.Def.Id == "door") { doorPiece = piece; break; }
            var houseDoor = doorPiece != null ? doorPiece.GetComponentInChildren<DoorInteractable>() : null;
            if (houseDoor != null)
            {
                houseDoor.ToggleLock(); bool locked = houseDoor.IsLocked;
                houseDoor.Interact(p); bool staysShut = !houseDoor.IsOpen;
                houseDoor.ToggleLock(); houseDoor.Interact(p);
                Check(locked && staysShut && !houseDoor.IsLocked && houseDoor.IsOpen, "house door locks, stays shut on [E], then unlocks and opens");
                houseDoor.Interact(p);
            }
            else Check(false, "house door found for the lock check");

            // World to UI directions
            Check(gm.IsNearFire(new Vector3(5.6f, 3f, -38.2f)), "campfire warmth radius works");
            Check(!gm.IsNearFire(new Vector3(0f, 3f, -44f)), "warmth radius is limited");

            Log("FUNCTIONAL inventory Total=" + TotalItems(inv) + " placed=" + gm.PlacedObjects.Count + " objects");
        }

        // ------------------------------------------------------------------------------------
        // Abandoned vehicle restoration and upgrades (wreck 1001 = camper at camp, 1002 = RV at hamlet)
        // ------------------------------------------------------------------------------------
        // ------------------------------------------------------------------------------------
        // Vehicle-interior rotation, climbing onto roofs, and the villagers
        // ------------------------------------------------------------------------------------
        IEnumerator ClimbNpcChecks()
        {
            var p = gm.Player; var b = gm.Build; var inv = gm.Inventory;

            // 1) Furniture inside a rotated vehicle: the ghost and the placed item follow the vehicle's own angle.
            var camper = gm.FindVehicle(1001);
            if (camper != null)
            {
                Transform ct = camper.transform; float f = camper.FloorTop; float vyaw = ct.eulerAngles.y;
                Vector3 feet = ct.TransformPoint(new Vector3(0.35f, f + 0.08f, 0.6f));
                Vector3 aim = ct.TransformPoint(new Vector3(0.35f, f, -0.3f));
                Stand(feet, aim);
                yield return null;
                b.BeginPlacement(PlaceableCatalog.Get("dining_chair"));
                CallPrivate(b, "UpdateGhostPose");
                float rel0 = Mathf.DeltaAngle(vyaw, b.GhostYaw);
                bool valid0 = b.GhostHasSurface && b.GhostValid;
                Log("VEHROT vehYaw=" + vyaw.ToString("0.0") + " ghostYaw=" + b.GhostYaw.ToString("0.0") + " rel=" + rel0.ToString("0.0") + " valid=" + valid0 + " reason=" + b.GhostReason + " pos=" + b.GhostPosition.ToString("0.00") + " p=" + p.transform.position.ToString("0.00"));
                Check(valid0, "chair ghost is valid on the restored camper floor: " + (b.GhostHasSurface ? b.GhostReason : "no surface"));
                Check(Mathf.Abs(Mathf.DeltaAngle(rel0, Mathf.Round(rel0 / 45f) * 45f)) < 0.6f, "camper interior ghost yaw follows the vehicle: veh " + vyaw.ToString("0.0") + " ghost " + b.GhostYaw.ToString("0.0"));
                if (valid0)
                {
                    CallPrivate(b, "TryPlaceGhost");
                    PlacedObject? chair = gm.PlacedObjects.Find(o => o != null && o.Def.Id == "dining_chair" && o.VehicleId == camper.Id && o.transform.parent == ct);
                    float ly = chair != null ? Mathf.DeltaAngle(0f, chair.transform.localEulerAngles.y) : 999f;
                    Log("VEHROT placed=" + (chair != null) + " localYaw=" + ly.ToString("0.0"));
                    Check(chair != null, "chair is placed on the camper floor and parented to the vehicle");
                    Check(chair != null && Mathf.Abs(Mathf.DeltaAngle(ly, Mathf.Round(ly / 45f) * 45f)) < 0.6f, "placed chair is straight in the camper's own space: local yaw " + ly.ToString("0.0"));
                    if (chair != null)
                    {
                        SetField(b, "ghostYaw", b.GhostYaw + 45f);
                        CallPrivate(b, "UpdateGhostPose");
                        float rel1 = Mathf.DeltaAngle(vyaw, b.GhostYaw);
                        Check(b.GhostHasSurface && Mathf.Abs(Mathf.DeltaAngle(rel1, Mathf.Round(rel1 / 45f) * 45f)) < 0.6f && Mathf.Abs(Mathf.DeltaAngle(rel1, rel0 + 45f)) < 0.6f,
                            "rotating inside the camper turns 45 degrees in vehicle space: rel " + rel0.ToString("0.0") + " -> " + rel1.ToString("0.0"));
                    }
                }
                b.CancelPlacement(true);

                // A wall cabinet inside the camper: hangs on the vehicle's interior wall at the set height and stays aligned.
                Vector3 wFeet = ct.TransformPoint(new Vector3(0.0f, f + 0.08f, 0.5f));
                Vector3 wAim = ct.TransformPoint(new Vector3(1.3f, f + 0.95f, 0.4f));
                Stand(wFeet, wAim);
                yield return null;
                b.BeginPlacement(PlaceableCatalog.Get("wall_cabinet"));
                CallPrivate(b, "UpdateGhostPose");
                float wrel = Mathf.DeltaAngle(vyaw, b.GhostYaw);
                bool wvalid = b.GhostHasSurface && b.GhostValid;
                Log("WALLCAB ghost=" + b.GhostHasSurface + " valid=" + wvalid + " reason=" + b.GhostReason + " pos=" + b.GhostPosition.ToString("0.00") + " yaw=" + b.GhostYaw.ToString("0.0") + " rel=" + wrel.ToString("0.0") + " veh=" + vyaw.ToString("0.0") + " p=" + p.transform.position.ToString("0.00"));
                Check(wvalid, "wall cabinet ghost hangs on the camper interior wall: " + (b.GhostHasSurface ? b.GhostReason : "no wall hit"));
                Check(Mathf.Abs(Mathf.DeltaAngle(wrel, -90f)) < 0.6f, "wall cabinet faces out of the camper wall, aligned with the vehicle: rel yaw " + wrel.ToString("0.0"));
                if (wvalid)
                {
                    CallPrivate(b, "TryPlaceGhost");
                    PlacedObject? cab = gm.PlacedObjects.Find(o => o != null && o.Def.Id == "wall_cabinet" && o.VehicleId == camper.Id && o.transform.parent == ct);
                    float ey = ct.position.y + f + PlaceableCatalog.Get("wall_cabinet").MountY;
                    Log("WALLCAB placed=" + (cab != null) + " y=" + (cab != null ? cab.transform.position.y.ToString("0.00") : "-") + " expected=" + ey.ToString("0.00"));
                    Check(cab != null && Mathf.Abs(cab.transform.position.y - ey) < 0.03f && Mathf.Abs(Mathf.DeltaAngle(cab.transform.localEulerAngles.y, -90f)) < 0.6f,
                        "wall cabinet is mounted inside the camper at the set height and stays aligned: y " + (cab != null ? cab.transform.position.y.ToString("0.00") + "/" + ey.ToString("0.00") : "-"));
                }
                b.CancelPlacement(true);

                // Furnish the restored camper with the new camper-fit pieces and wall items, then take a look inside.
                Place("camper_dinette", ct.TransformPoint(new Vector3(-0.5f, f, -1.75f)), vyaw, camper.Id);
                Place("camper_sofa", ct.TransformPoint(new Vector3(-0.6f, f, -0.05f)), vyaw + 90f, camper.Id);
                Place("camper_fridge", ct.TransformPoint(new Vector3(0.68f, f, -2.45f)), vyaw, camper.Id);
                Place("camper_table", ct.TransformPoint(new Vector3(0.35f, f, 0.55f)), vyaw, camper.Id);
                Place("wall_tv", ct.TransformPoint(new Vector3(-0.925f, f + 1.22f, -1.6f)), vyaw + 90f, camper.Id);
                Place("wall_shelf", ct.TransformPoint(new Vector3(-0.845f, f + 1.3f, -0.05f)), vyaw + 90f, camper.Id);
                Place("wall_light", ct.TransformPoint(new Vector3(0.915f, f + 0.78f, 0.375f)), vyaw - 90f, camper.Id);
                Place("wall_curtain", ct.TransformPoint(new Vector3(0.915f, f + 1.08f, -1.625f)), vyaw - 90f, camper.Id);
                Place("wall_hooks", ct.TransformPoint(new Vector3(0.895f, f + 1.3f, -2.45f)), vyaw - 90f, camper.Id);
                Place("wall_tool_rack", ct.TransformPoint(new Vector3(-0.905f, f + 1.18f, -2.4f)), vyaw + 90f, camper.Id);
                int camperPieces = gm.PlacedObjects.FindAll(o => o != null && o.VehicleId == camper.Id).Count;
                Check(camperPieces == 12, "restored camper furnished with camper-fit and wall items: " + camperPieces + " pieces");
                Stand(ct.TransformPoint(new Vector3(0.1f, f + 0.1f, 0.92f)), ct.TransformPoint(new Vector3(-0.2f, f + 0.9f, -2.0f)));
            }
            else Check(false, "restored camper found for the interior rotation check");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("19_camper_furnished.png");

            // 2) Climb onto the camper roof.
            if (camper != null && p.Driving == null)
            {
                Transform ct = camper.transform;
                float roofTop = ct.position.y + 2.66f;
                Vector3 side = ct.TransformPoint(new Vector3(1.45f, 0f, 0.4f)); side.y = WorldBuilder.HeightAt(side.x, side.z) + 0.12f;
                Vector3 look = ct.TransformPoint(new Vector3(0f, 1.5f, 0.4f));
                Stand(side, look);
                yield return null;
                Vector3 fwd = ct.position - side; fwd.y = 0f; fwd.Normalize();
                bool started = p.TryClimbUp(fwd);
                Log("CLIMB camper started=" + started + " feet=" + p.transform.position.ToString("0.00") + " roofTop=" + roofTop.ToString("0.00") + " side=" + side.ToString("0.00"));
                yield return new WaitForSecondsRealtime(1.0f);
                float fy = p.transform.position.y;
                Check(started && p.CC.enabled && !p.IsClimbing && Mathf.Abs(fy - (roofTop + 0.06f)) < 0.2f, "player climbs onto the camper roof: feet y " + fy.ToString("0.00") + " roof " + roofTop.ToString("0.00"));
                yield return new WaitForSecondsRealtime(0.4f);
                Check(p.CC.enabled && p.CC.isGrounded && p.transform.position.y > roofTop - 0.05f, "player stands on the camper roof: grounded=" + p.CC.isGrounded + " y=" + p.transform.position.y.ToString("0.00"));
                Stand(p.transform.position, ct.TransformPoint(new Vector3(-6f, 2.2f, -5f)));
                yield return new WaitForSecondsRealtime(0.25f);
                yield return Shot("17_on_camper_roof.png");
            }

            // 3) Climb the three-story lookout cabin at the camp, floor by floor, up to its roof.
            float gy = WorldBuilder.HeightAt(-10f, -32f);
            // Slab tops, measured from the ground: wall base +0.45; story 1 floor top +3.65; story 2 floor top +6.85; roof top +10.07.
            Stand(new Vector3(-4.5f, WorldBuilder.HeightAt(-4.5f, -42.5f) + 0.12f, -42.5f), new Vector3(-14f, gy + 5.2f, -34f));
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("18_lookout_cabin.png");

            Stand(new Vector3(-9.4f, WorldBuilder.HeightAt(-9.4f, -32f) + 0.12f, -32f), new Vector3(-14f, gy + 1.3f, -32f));
            yield return null;
            bool c1 = p.TryClimbUp(new Vector3(-1f, 0f, 0f));
            yield return new WaitForSecondsRealtime(1.0f);
            float y1 = p.transform.position.y;
            Log("CLIMB cabin1 started=" + c1 + " feet=" + p.transform.position.ToString("0.00"));
            Check(c1 && p.CC.enabled && !p.IsClimbing && Mathf.Abs(y1 - (gy + 3.71f)) < 0.25f, "player climbs onto the second-story floor from the ground: y " + y1.ToString("0.00") + " expected " + (gy + 3.71f).ToString("0.00"));

            Stand(new Vector3(-17.5f, gy + 3.71f, -32f), new Vector3(-18f, gy + 4.95f, -32f));
            yield return null;
            bool c2 = p.TryClimbUp(new Vector3(-1f, 0f, 0f));
            yield return new WaitForSecondsRealtime(1.0f);
            float y2 = p.transform.position.y;
            Log("CLIMB cabin2 started=" + c2 + " feet=" + p.transform.position.ToString("0.00"));
            Check(c2 && p.CC.enabled && !p.IsClimbing && Mathf.Abs(y2 - (gy + 6.91f)) < 0.25f, "player climbs onto the third-story floor from the second: y " + y2.ToString("0.00") + " expected " + (gy + 6.91f).ToString("0.00"));

            Stand(new Vector3(-17.5f, gy + 6.91f, -32f), new Vector3(-18f, gy + 8.15f, -32f));
            yield return null;
            bool c3 = p.TryClimbUp(new Vector3(-1f, 0f, 0f));
            yield return new WaitForSecondsRealtime(1.0f);
            float y3 = p.transform.position.y;
            Log("CLIMB cabin3 started=" + c3 + " feet=" + p.transform.position.ToString("0.00"));
            Check(c3 && p.CC.enabled && !p.IsClimbing && Mathf.Abs(y3 - (gy + 10.13f)) < 0.25f, "player climbs onto the lookout cabin roof: y " + y3.ToString("0.00") + " expected " + (gy + 10.13f).ToString("0.00"));
            yield return new WaitForSecondsRealtime(0.4f);
            Check(p.CC.isGrounded && p.transform.position.y > gy + 9.9f, "player stands on the lookout cabin roof: grounded=" + p.CC.isGrounded + " y=" + p.transform.position.y.ToString("0.00"));
            Stand(p.transform.position, new Vector3(0f, gy + 1f, -38f));
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Shot("18b_on_cabin_roof.png");

            // 3b) Timber stairs: place one at the camp and walk up it with the real controller.
            {
                float campY0 = WorldBuilder.HeightAt(-8.0f, -34.5f);
                Vector3 sp = new Vector3(-8.0f, campY0, -34.5f);
                var stairs = gm.Build.PlaceDirect("stairs", sp, 0f, false, 0, true);
                int cols = 0; float topStep = 0f, topLanding = 0f;
                if (stairs != null)
                {
                    foreach (var col in stairs.GetComponentsInChildren<BoxCollider>())
                    {
                        if (col.gameObject.layer != Layers.Placed) continue;   // other boxes still hold a collider waiting to be destroyed this frame
                        cols++;
                        // Collider bounds are not computed yet in the frame the stairs are built; use the box transform instead.
                        float rel = col.transform.position.y + Mathf.Abs(col.transform.lossyScale.y) * 0.5f * col.size.y - stairs.transform.position.y;
                        topStep = Mathf.Max(topStep, rel);
                        if (rel > 3.2f) topLanding = Mathf.Max(topLanding, rel);
                    }
                }
                Log("STAIRS placed=" + (stairs != null) + " colliders=" + cols + " topStep=" + topStep.ToString("0.00") + " landing=" + topLanding.ToString("0.00") + " at=" + (stairs != null ? stairs.transform.position.ToString("0.00") : "-"));
                Check(stairs != null && cols == 10 && Mathf.Abs(topStep - 3.24f) < 0.02f && Mathf.Abs(topLanding - 3.24f) < 0.02f && PlaceableCatalog.Get("stairs").StepCollider,
                    "timber stairs place with 10 step colliders and a top at 3.24 m: colliders " + cols + " top " + topStep.ToString("0.00"));
                if (stairs != null)
                {
                    float by = stairs.transform.position.y, sx = stairs.transform.position.x, sz = stairs.transform.position.z;
                    p.Teleport(new Vector3(sx, by + 0.12f, sz - 1.85f), 0f, 0f);
                    yield return null;
                    float startY = p.transform.position.y;
                    for (int i = 0; i < 50; i++) p.CC.Move(new Vector3(0f, -0.03f, 0.06f));
                    float endY = p.transform.position.y;
                    Log("STAIRSWALK startY=" + startY.ToString("0.00") + " end=" + p.transform.position.ToString("0.00") + " top=" + (by + 3.24f).ToString("0.00"));
                    Check(endY > by + 3.05f, "player walks up the timber stairs to the top landing: feet y " + endY.ToString("0.00") + " expected " + (by + 3.24f).ToString("0.00"));
                    yield return new WaitForSecondsRealtime(0.3f);
                    Check(p.CC.isGrounded && p.transform.position.y > by + 3.05f, "player stands on the stairs landing: grounded=" + p.CC.isGrounded + " y=" + p.transform.position.y.ToString("0.00"));

                    // A floor snaps to the stairs top landing: flat with the landing, on the next 4 m cell, and the stairs hold it up.
                    var floorDef = PlaceableCatalog.Get("floor");
                    b.CancelPlacement(true);
                    b.BeginPlacement(floorDef);
                    Stand(new Vector3(sx, by + 0.12f, sz - 3.2f), new Vector3(sx, by + 3.3f, sz + 1.0f));
                    yield return null;
                    CallPrivate(b, "UpdateGhostPose");
                    Vector3 expectFloor = new Vector3(Mathf.Round(sx / 4f) * 4f, by + WorldBuilder.StairsTop - floorDef.Height + 0.002f, Mathf.Round((sz + 3.08f) / 4f) * 4f);
                    Log("FLOORSNAP ghost=" + b.GhostHasSurface + " valid=" + b.GhostValid + " reason=\"" + b.GhostReason + "\" pos=" + b.GhostPosition.ToString("0.000") + " expect=" + expectFloor.ToString("0.000") + " stab=" + b.GhostStability.ToString("0"));
                    Check(b.GhostHasSurface && b.GhostValid && Vector3.Distance(b.GhostPosition, expectFloor) < 0.02f,
                        "floor ghost snaps to the stairs top landing: pos " + b.GhostPosition.ToString("0.00") + " expected " + expectFloor.ToString("0.00") + " (" + b.GhostReason + ")");
                    int dynBefore = gm.Build.DynamicPieces.Count;
                    if (b.GhostValid) CallPrivate(b, "TryPlaceGhost");
                    yield return null;
                    var floorPiece = gm.Build.DynamicPieces.Count > dynBefore ? gm.Build.DynamicPieces[gm.Build.DynamicPieces.Count - 1] : null;
                    Log("FLOORPLACE piece=" + (floorPiece != null ? floorPiece.Def.Id : "-") + " top=" + (floorPiece != null ? floorPiece.TopY.ToString("0.000") : "-") + " landing=" + (by + WorldBuilder.StairsTop).ToString("0.000") + " stab=" + (floorPiece != null ? floorPiece.Stability.ToString("0") : "-"));
                    Check(floorPiece != null && floorPiece.Def.Id == "floor" && Mathf.Abs(floorPiece.TopY - (by + WorldBuilder.StairsTop)) < 0.02f && floorPiece.Stability > 50f,
                        "floor placed on the stairs is level with the landing and held up by the stairs: top " + (floorPiece != null ? floorPiece.TopY.ToString("0.00") : "-") + " landing " + (by + WorldBuilder.StairsTop).ToString("0.00") + " stability " + (floorPiece != null ? floorPiece.Stability.ToString("0") : "-"));
                    b.CancelPlacement(true);

                    // A wall and a window snap onto the floor over the stairs too.
                    if (floorPiece != null)
                    {
                        float fy = floorPiece.TopY + 0.002f;
                        var wallObj = gm.Build.PlaceDirect("wall", new Vector3(floorPiece.transform.position.x, fy, floorPiece.transform.position.z - 2f), 0f, false, 0, true);
                        var winObj = gm.Build.PlaceDirect("window", new Vector3(floorPiece.transform.position.x, fy, floorPiece.transform.position.z + 2f), 0f, false, 0, true);
                        Check(wallObj != null && winObj != null, "a wall and a window can be built on the floor that rests on the stairs");
                    }

                    Stand(new Vector3(sx + 2.4f, WorldBuilder.HeightAt(sx + 2.4f, sz - 2.6f) + 0.12f, sz - 2.6f), new Vector3(sx - 0.4f, by + 3.0f, sz + 0.3f));
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Shot("20_timber_stairs.png");

                    // X removes an aimed item (the stairs) and refunds half. Then X removes an aimed wall piece.
                    Stand(new Vector3(sx, WorldBuilder.HeightAt(sx, sz - 4.2f) + 0.12f, sz - 4.2f), new Vector3(sx, by + 1.0f, sz - 0.8f));
                    yield return new WaitForSecondsRealtime(0.5f);
                    int woodR = inv.Count(ItemId.Wood);
                    int stairN1 = gm.PlacedObjects.FindAll(o => o != null && o.Def.Id == "stairs" && Vector3.Distance(o.transform.position, sp) < 2f).Count;
                    string removeHint = p.TargetHint;
                    gm.Build.TryRemoveAimedPiece();
                    yield return null;
                    int stairN2 = gm.PlacedObjects.FindAll(o => o != null && o.Def.Id == "stairs" && Vector3.Distance(o.transform.position, sp) < 2f).Count;
                    Log("REMOVE stairs before=" + stairN1 + " after=" + stairN2 + " wood " + woodR + "->" + inv.Count(ItemId.Wood) + " hint=\"" + removeHint + "\" prompt=\"" + p.PromptText + "\"");
                    Check(stairN1 == 1 && stairN2 == 0 && inv.Count(ItemId.Wood) == woodR + 4,
                        "X removes the aimed timber stairs and refunds half (4 wood): before " + stairN1 + " after " + stairN2 + " wood " + woodR + "->" + inv.Count(ItemId.Wood));
                    if (floorPiece != null)
                    {
                        BuildingPiece? wallP = null;
                        foreach (var pc in gm.Build.DynamicPieces)
                            if (pc != null && pc.Def.Id == "wall" && Mathf.Abs(pc.transform.position.y - (floorPiece.TopY + 0.002f)) < 0.05f) { wallP = pc; break; }
                        if (wallP != null)
                        {
                            Vector3 wp = wallP.transform.position;
                            Stand(new Vector3(wp.x, WorldBuilder.HeightAt(wp.x, sz - 3.6f) + 0.12f, sz - 3.6f), wp + Vector3.up * 1.5f);
                            yield return new WaitForSecondsRealtime(0.5f);
                            int woodW = inv.Count(ItemId.Wood);
                            gm.Build.TryRemoveAimedPiece();
                            yield return null;
                            bool gone = true;
                            foreach (var pc2 in gm.Build.DynamicPieces) if (pc2 == wallP) gone = false;
                            Log("REMOVE wall gone=" + gone + " wood " + woodW + "->" + inv.Count(ItemId.Wood) + " hint=\"" + p.TargetHint + "\" cam=" + p.Cam.transform.position.ToString("0.00") + " fwd=" + p.Cam.transform.forward.ToString("0.00") + " pivot=" + p.CamPivot.localPosition.ToString("0.00") + " pitch=" + p.Pitch.ToString("0.0") + " wp=" + wp.ToString("0.00") + " busy=" + (gm.Build != null && gm.Build.IsBusy) + " modal=" + gm.Ui.AnyModalOpen + " driving=" + (p.Driving != null) + " dead=" + p.IsDead);
                            Check(gone && inv.Count(ItemId.Wood) == woodW + 2, "X removes the aimed wall and refunds half (2 wood): gone=" + gone + " wood " + woodW + "->" + inv.Count(ItemId.Wood));
                        }
                        gm.Build.RemovePiece(floorPiece, 0.5f);
                    }
                }
            }

            // 3c) Indoor stairs: the interior staircase and the spiral staircase snap to a cell centre, reach 3.24 m,
            //     carry the floor of the next cell and the player walks up both with the real controller.
            {
                var isDef = PlaceableCatalog.Get("interior_stairs"); var spDef = PlaceableCatalog.Get("spiral_stairs");
                Check(isDef != null && isDef.CellSnap && spDef != null && spDef.CellSnap, "indoor stairs catalog: interior stairs and spiral stairs exist and snap to a cell centre");
                if (FindFlatCell(out Vector3 ic, out float ig))
                {
                    var isObj = gm.Build.PlaceDirect("interior_stairs", ic, 0f, false, 0, false);
                    int iCols = 0; float iTop = 0f;
                    if (isObj != null) foreach (var col in isObj.GetComponentsInChildren<BoxCollider>()) { if (col.gameObject.layer != Layers.Placed) continue; iCols++; float rel = col.transform.position.y + Mathf.Abs(col.transform.lossyScale.y) * 0.5f * col.size.y - isObj.transform.position.y; iTop = Mathf.Max(iTop, rel); }
                    Log("INTERIOR placed=" + (isObj != null) + " colliders=" + iCols + " top=" + iTop.ToString("0.00") + " cell=" + ic.ToString("0.0"));
                    Check(isObj != null && iCols >= 13 && Mathf.Abs(iTop - 3.24f) < 0.03f, "interior stairs place on a cell centre with 12 steps and a landing at 3.24 m: colliders " + iCols + " top " + iTop.ToString("0.00"));
                    if (isObj != null)
                    {
                        p.Teleport(new Vector3(ic.x, ic.y + 0.12f, ic.z - 1.85f), 0f, 0f);
                        yield return null;
                        for (int i = 0; i < 55; i++) p.CC.Move(new Vector3(0f, -0.03f, 0.06f));
                        float endY = p.transform.position.y;
                        Log("INTERIORWALK startY=" + (ic.y + 0.12f).ToString("0.00") + " end=" + p.transform.position.ToString("0.00"));
                        Check(endY > ic.y + 3.05f, "player walks up the interior stairs to the top landing: feet y " + endY.ToString("0.00") + " expected " + (ic.y + 3.24f).ToString("0.00"));
                        var fdef = PlaceableCatalog.Get("floor");
                        b.CancelPlacement(true); b.BeginPlacement(fdef);
                        Stand(new Vector3(ic.x, ic.y + 0.12f, ic.z - 3.0f), new Vector3(ic.x, ic.y + 3.0f, ic.z + 1.0f));
                        yield return null;
                        CallPrivate(b, "UpdateGhostPose");
                        Vector3 expect = new Vector3(ic.x, ic.y + WorldBuilder.StairsTop - fdef.Height + 0.002f, ic.z + 4f);
                        Log("INTERIORFLOOR surf=" + b.GhostHasSurface + " valid=" + b.GhostValid + " pos=" + b.GhostPosition.ToString("0.000") + " expect=" + expect.ToString("0.000") + " reason=\"" + b.GhostReason + "\"");
                        Check(b.GhostHasSurface && b.GhostValid && Vector3.Distance(b.GhostPosition, expect) < 0.03f,
                            "floor ghost on the interior stairs snaps to the next cell, level with the landing: pos " + b.GhostPosition.ToString("0.00") + " expected " + expect.ToString("0.00") + " (" + b.GhostReason + ")");
                        int before = gm.Build.DynamicPieces.Count;
                        if (b.GhostValid) CallPrivate(b, "TryPlaceGhost");
                        yield return null;
                        var ifloor = gm.Build.DynamicPieces.Count > before ? gm.Build.DynamicPieces[gm.Build.DynamicPieces.Count - 1] : null;
                        Log("INTERIORFLOORPLACE piece=" + (ifloor != null ? ifloor.Def.Id : "-") + " top=" + (ifloor != null ? ifloor.TopY.ToString("0.000") : "-") + " stab=" + (ifloor != null ? ifloor.Stability.ToString("0") : "-"));
                        Check(ifloor != null && ifloor.Def.Id == "floor" && Mathf.Abs(ifloor.TopY - (ic.y + WorldBuilder.StairsTop)) < 0.03f && ifloor.Stability > 50f,
                            "the interior stairs hold up the upper floor placed on them: top " + (ifloor != null ? ifloor.TopY.ToString("0.00") : "-") + " stability " + (ifloor != null ? ifloor.Stability.ToString("0") : "-"));
                        b.CancelPlacement(true);
                        // Look at the stairs from the foot, with the upper floor they carry on top.
                        float ix0 = ic.x + 1.2f, iz0 = ic.z - 4.6f;
                        Stand(new Vector3(ix0, WorldBuilder.HeightAt(ix0, iz0) + 0.15f, iz0), new Vector3(ic.x - 0.3f, ic.y + 1.7f, ic.z + 0.4f));
                        yield return new WaitForSecondsRealtime(2.2f);
                        yield return Shot("31_interior_stairs.png");
                        if (ifloor != null) gm.Build.RemovePiece(ifloor, 0.5f);
                        var ispo = gm.PlacedObjects.Find(o => o != null && o.Def.Id == "interior_stairs" && Vector3.Distance(o.transform.position, ic) < 0.5f);
                        if (ispo != null) gm.RemovePlacedObject(ispo, 0.5f);
                        yield return null;
                    }
                }
                else Check(false, "flat cell found for the interior stairs check");

                // Spiral stairs on a second free cell.
                if (FindFlatCell(out Vector3 sc, out float sg))
                {
                    var spObj = gm.Build.PlaceDirect("spiral_stairs", sc, 0f, false, 0, false);
                    int sCols = 0; float sTop = 0f;
                    if (spObj != null) foreach (var col in spObj.GetComponentsInChildren<BoxCollider>()) { if (col.gameObject.layer != Layers.Placed) continue; sCols++; float rel = col.transform.position.y + Mathf.Abs(col.transform.lossyScale.y) * 0.5f * col.size.y - spObj.transform.position.y; sTop = Mathf.Max(sTop, rel); }
                    Log("SPIRAL placed=" + (spObj != null) + " colliders=" + sCols + " top=" + sTop.ToString("0.00") + " cell=" + sc.ToString("0.0"));
                    Check(spObj != null && sCols >= 13 && Mathf.Abs(sTop - 3.24f) < 0.03f, "spiral stairs place on a cell centre with 12 wedge steps and a top bridge at 3.24 m: colliders " + sCols + " top " + sTop.ToString("0.00"));
                    if (spObj != null)
                    {
                        Vector3 axis = spObj.transform.position;
                        Vector3 start = axis + Quaternion.Euler(0f, 52f, 0f) * new Vector3(0f, 0.12f, 0.64f);
                        p.Teleport(start, 60f, 0f);
                        yield return null;
                        float reached = 0f;
                        for (int i = 0; i < 190; i++)
                        {
                            Vector3 rel = p.transform.position - axis; rel.y = 0f;
                            float r = rel.magnitude; if (r < 0.05f) break;
                            float yaw = Mathf.Atan2(rel.x, rel.z) * Mathf.Rad2Deg;
                            Vector3 tangent = Quaternion.Euler(0f, yaw + 90f, 0f) * Vector3.forward;
                            Vector3 dir = (tangent + rel.normalized * (0.47f - r) * 1.5f).normalized;
                            p.CC.Move(dir * 0.055f + Vector3.down * 0.03f);
                            reached = Mathf.Max(reached, p.transform.position.y - axis.y);
                        }
                        Log("SPIRALWALK reached=" + reached.ToString("0.00") + " end=" + p.transform.position.ToString("0.00"));
                        Check(reached > 3.05f, "player walks up the spiral stairs to the top bridge: feet y +" + reached.ToString("0.00") + " expected +3.24");
                        // The floor above the bridge snaps to the next cell and rests on the spiral.
                        var fdef = PlaceableCatalog.Get("floor");
                        b.CancelPlacement(true); b.BeginPlacement(fdef);
                        Stand(new Vector3(sc.x, sc.y + 0.12f, sc.z - 3.0f), new Vector3(sc.x, sc.y + 2.6f, sc.z));
                        yield return null;
                        CallPrivate(b, "UpdateGhostPose");
                        Vector3 expect = new Vector3(sc.x, sc.y + WorldBuilder.StairsTop - fdef.Height + 0.002f, sc.z + 4f);
                        Log("SPIRALFLOOR surf=" + b.GhostHasSurface + " valid=" + b.GhostValid + " pos=" + b.GhostPosition.ToString("0.000") + " expect=" + expect.ToString("0.000") + " reason=\"" + b.GhostReason + "\"");
                        Check(b.GhostHasSurface && b.GhostValid && Vector3.Distance(b.GhostPosition, expect) < 0.03f,
                            "floor ghost on the spiral stairs snaps to the next cell, level with the bridge: pos " + b.GhostPosition.ToString("0.00") + " expected " + expect.ToString("0.00") + " (" + b.GhostReason + ")");
                        int before = gm.Build.DynamicPieces.Count;
                        if (b.GhostValid) CallPrivate(b, "TryPlaceGhost");
                        yield return null;
                        var sfloor = gm.Build.DynamicPieces.Count > before ? gm.Build.DynamicPieces[gm.Build.DynamicPieces.Count - 1] : null;
                        Check(sfloor != null && sfloor.Def.Id == "floor" && Mathf.Abs(sfloor.TopY - (sc.y + WorldBuilder.StairsTop)) < 0.03f && sfloor.Stability > 50f,
                            "the spiral stairs hold up the upper floor placed on them: top " + (sfloor != null ? sfloor.TopY.ToString("0.00") : "-") + " stability " + (sfloor != null ? sfloor.Stability.ToString("0") : "-"));
                        b.CancelPlacement(true);
                        float sx0 = sc.x + 1.6f, sz0 = sc.z - 4.8f;
                        Stand(new Vector3(sx0, WorldBuilder.HeightAt(sx0, sz0) + 0.15f, sz0), new Vector3(sc.x, sc.y + 1.6f, sc.z + 0.2f));
                        yield return new WaitForSecondsRealtime(2.2f);
                        yield return Shot("31b_spiral_stairs.png");
                        if (sfloor != null) gm.Build.RemovePiece(sfloor, 0.5f);
                        var sspo = gm.PlacedObjects.Find(o => o != null && o.Def.Id == "spiral_stairs" && Vector3.Distance(o.transform.position, sc) < 0.5f);
                        if (sspo != null) gm.RemovePlacedObject(sspo, 0.5f);
                        yield return null;
                    }
                }
                else Check(false, "flat cell found for the spiral stairs check");
            }

            // 4) Villagers: aiming prompt, talk window, a trade and the two requests.
            var mara = gm.World.Npcs.Find(n => n != null && n.NpcId == "mara");
            var ben = gm.World.Npcs.Find(n => n != null && n.NpcId == "ben");
            var lena = gm.World.Npcs.Find(n => n != null && n.NpcId == "lena");
            Check(mara != null && ben != null && lena != null, "villagers mara, ben and lena exist");
            if (mara != null)
            {
                Vector3 mp = mara.transform.position;
                Vector3 feet = new Vector3(mp.x - 0.9f, WorldBuilder.HeightAt(mp.x - 0.9f, mp.z - 1.9f) + 0.12f, mp.z - 1.9f);
                Stand(feet, mp + Vector3.up * 1.3f);
                yield return new WaitForSecondsRealtime(0.7f);
                Log("NPCVIEW mara=" + mp.ToString("0.00") + " player=" + p.transform.position.ToString("0.00") + " prompt=\"" + p.PromptText + "\" hint=\"" + p.TargetHint + "\" cam=" + p.Cam.transform.position.ToString("0.00") + " fwd=" + p.Cam.transform.forward.ToString("0.00") + " pivot=" + p.CamPivot.localPosition.ToString("0.00") + " pitch=" + p.Pitch.ToString("0.0") + " busy=" + (gm.Build != null && gm.Build.IsBusy) + " modal=" + gm.Ui.AnyModalOpen + " driving=" + (p.Driving != null) + " dead=" + p.IsDead);
                Check(p.PromptText.Contains("Talk to Mara"), "aiming at Mara shows the talk prompt: \"" + p.PromptText + "\"");
                yield return Shot("16_villager_trader.png");
                gm.OpenNpc(mara);
                yield return new WaitForSecondsRealtime(0.25f);
                Check(gm.Ui.NpcPanelOpen && gm.Ui.ModalOpen, "talking to Mara opens the villager window");
                yield return Shot("16b_villager_talk.png");
                gm.Ui.CloseAnyOpenPanel();
                yield return null;
                Check(!gm.Ui.NpcPanelOpen && !gm.Ui.ModalOpen, "the villager window closes");
            }

            // Make room in the backpack so the trade reward and the quest rewards fit.
            inv.Remove(ItemId.Stone, inv.Count(ItemId.Stone));
            inv.Remove(ItemId.Fiber, inv.Count(ItemId.Fiber));
            inv.Remove(ItemId.Herb, inv.Count(ItemId.Herb));
            inv.Remove(ItemId.Food, inv.Count(ItemId.Food));
            inv.Remove(ItemId.Water, inv.Count(ItemId.Water));
            if (mara != null)
            {
                inv.Add(ItemId.Wood, 8);
                int wood0 = inv.Count(ItemId.Wood), scrap0 = inv.Count(ItemId.Scrap);
                bool ok = mara.TryOffer(0, inv, out string m1);
                Check(ok && inv.Count(ItemId.Wood) == wood0 - 8 && inv.Count(ItemId.Scrap) == scrap0 + 3 && mara.TradesDone == 1, "Mara trades 8 wood for 3 scrap: \"" + m1 + "\"");
                bool ok2 = mara.TryOffer(1, inv, out string m2);
                Check(!ok2 && m2.Contains("Missing") && mara.TradesDone == 1, "Mara refuses a trade when the materials are missing: \"" + m2 + "\"");
            }
            if (lena != null)
            {
                inv.Add(ItemId.Meal, 3);
                int meal0 = inv.Count(ItemId.Meal), band0 = inv.Count(ItemId.Bandage), water0 = inv.Count(ItemId.CleanWater);
                bool ok = lena.TryCompleteQuest(inv, out string m1);
                Check(ok && inv.Count(ItemId.Meal) == meal0 - 3 && inv.Count(ItemId.Bandage) == band0 + 2 && inv.Count(ItemId.CleanWater) == water0 + 2 && lena.QuestDone, "Lena's request takes 3 hot meals and pays 2 bandages and 2 clean water: \"" + m1 + "\"");
                bool again = lena.TryCompleteQuest(inv, out string m2);
                Check(!again && lena.QuestDone, "Lena's request can only be done once: \"" + m2 + "\"");
            }
            if (ben != null)
            {
                inv.Add(ItemId.Scrap, 8);
                int scrap0 = inv.Count(ItemId.Scrap), el0 = inv.Count(ItemId.Electronics), fuel0 = inv.Count(ItemId.Fuel);
                bool ok = ben.TryCompleteQuest(inv, out string m1);
                Check(ok && inv.Count(ItemId.Scrap) == scrap0 - 8 && inv.Count(ItemId.Electronics) == el0 + 2 && inv.Count(ItemId.Fuel) == fuel0 + 1 && ben.QuestDone, "Ben's request takes 8 scrap and pays 2 electronics and 1 fuel: \"" + m1 + "\"");
            }
            // Graphics: lamp posts with free Poly Haven bulbs at the camp and along the hamlet street.
            int lamps = UnityEngine.Object.FindObjectsByType<NightLight>(FindObjectsSortMode.None).Length;
            Check(lamps >= 4, "lamp posts with free Poly Haven bulbs stand at the camp and the hamlet: " + lamps);

            // Graphics: free Asset Store models (Realistic house, vrbn studios buildings).
            var asHouse = GameObject.Find("AssetStore_House01");
            var asHouseCol = asHouse != null ? asHouse.GetComponent<BoxCollider>() : null;
            Renderer asHouseRend = asHouse != null ? asHouse.GetComponentInChildren<Renderer>() : null;
            Material asHouseMat = asHouseRend != null ? asHouseRend.sharedMaterial : null;
            bool houseOk = asHouse != null && asHouseCol != null && asHouseRend != null && asHouseMat != null
                && asHouseMat.shader != null && asHouseMat.shader.name == "Universal Render Pipeline/Lit"
                && asHouseMat.HasProperty("_BaseMap") && asHouseMat.GetTexture("_BaseMap") != null
                && asHouseMat.HasProperty("_BumpMap") && asHouseMat.GetTexture("_BumpMap") != null;
            Check(houseOk, "Asset Store house stands in the hamlet with URP Lit brick material, normal map and a collider");
            int hydrants = 0, hydrantCols = 0;
            foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (go.name != "Decor_Hydrant") continue;
                hydrants++;
                if (go.GetComponent<BoxCollider>() != null) hydrantCols++;
            }
            var hydrantT = GameObject.Find("Decor_Hydrant");
            Renderer hydrantRend = hydrantT != null ? hydrantT.GetComponentInChildren<Renderer>() : null;
            Material hydrantMat = hydrantRend != null ? hydrantRend.sharedMaterial : null;
            bool hydrantOk = hydrants >= 2 && hydrantCols == hydrants && hydrantMat != null
                && hydrantMat.HasProperty("_BaseMap") && hydrantMat.GetTexture("_BaseMap") != null;
            Check(hydrantOk, "Asset Store fire hydrants stand beside the hamlet street with colliders and textures: " + hydrants);

            // Weapons: four melee weapons and four guns exist and every one has a crafting recipe.
            int meleeCount = 0, gunCount = 0;
            foreach (var wd0 in WeaponCatalog.All) { if (wd0.Gun) gunCount++; else meleeCount++; }
            Check(WeaponCatalog.All.Length == 8 && meleeCount == 4 && gunCount == 4, "four melee weapons and four guns are available: " + WeaponCatalog.Names());
            bool allRecipes = true;
            foreach (var wd0 in WeaponCatalog.All)
            {
                bool found = false;
                foreach (var rc in RecipeCatalog.All) if (rc.Output == wd0.Id) found = true;
                if (!found) allRecipes = false;
            }
            Check(allRecipes && RecipeCatalog.All.Exists(r => r.Output == ItemId.Ammo) && RecipeCatalog.All.Exists(r => r.Output == ItemId.Shells) && RecipeCatalog.All.Exists(r => r.Output == ItemId.CookedMeat),
                "every weapon, ammo type and cooked meat has a crafting recipe: " + RecipeCatalog.All.Count + " recipes");

            // Guns: a gun loads rounds into its magazine and fires one round per shot. A dead deer leaves a carcass.
            WeaponCatalog.TryGet(ItemId.Rifle, out WeaponDef rifle);
            p.ResetGuns();
            int ammo0 = inv.Count(ItemId.Ammo);
            inv.Add(ItemId.Ammo, 6);
            int reserve = inv.Count(ItemId.Ammo) - ammo0;
            bool loaded = p.Reload(rifle);
            int expectLoaded = Mathf.Min(rifle.MagSize, reserve);
            int loadedN = p.LoadedRounds(rifle);
            bool fired = reserve > 0 && p.FireGun(rifle);
            Check(loaded && reserve >= 3 && loadedN == expectLoaded && fired && p.LoadedRounds(rifle) == expectLoaded - 1 && inv.Count(ItemId.Ammo) == ammo0 + reserve - expectLoaded,
                "the hunting rifle reloads its magazine and fires one round per shot: loaded " + loadedN + " of " + rifle.MagSize + ", reserve " + inv.Count(ItemId.Ammo));
            var deer = gm.World.Animals.Find(a => a != null && a.Species == "Deer");
            if (deer != null)
            {
                GameObject deerGo = deer.gameObject;
                int meat0 = inv.Count(ItemId.RawMeat), hide0 = inv.Count(ItemId.Hide), bone0 = inv.Count(ItemId.Bone);
                deer.DamageFrom(999f, deer.transform.position + Vector3.right);
                yield return new WaitForSecondsRealtime(0.2f);
                var corpse = deerGo.GetComponent<AnimalCorpse>();
                Check(corpse != null && corpse.Remaining() >= 4, "a dead deer leaves a carcass that can be butchered: " + (corpse != null ? corpse.Remaining() : 0) + " parts");
                if (corpse != null)
                {
                    int guard = 0;
                    while (corpse.Remaining() > 0 && guard++ < 12) corpse.Interact(p);
                    Check(inv.Count(ItemId.RawMeat) == meat0 + 3 && inv.Count(ItemId.Hide) == hide0 + 1 && inv.Count(ItemId.Bone) == bone0 + 1,
                        "butchering a deer gives 3 raw meat, 1 hide and 1 bone: meat +" + (inv.Count(ItemId.RawMeat) - meat0) + " hide +" + (inv.Count(ItemId.Hide) - hide0) + " bone +" + (inv.Count(ItemId.Bone) - bone0));
                }
            }
            else Check(false, "a deer is available for the hunting check");

            // Attack and steal: knock Ben out with the spear, then take from his stock.
            if (ben != null)
            {
                WeaponCatalog.TryGet(ItemId.Spear, out WeaponDef spear);
                Vector3 bp = ben.transform.position;
                Vector3 feet = new Vector3(bp.x - 0.2f, WorldBuilder.HeightAt(bp.x - 0.2f, bp.z - 2.0f) + 0.12f, bp.z - 2.0f);
                Stand(feet, bp + Vector3.up * 1.25f);
                yield return new WaitForSecondsRealtime(0.6f);
                int stock0 = ben.StockTotal();
                int scrapB0 = inv.Count(ItemId.Scrap);
                p.SwingWeapon(spear);
                yield return new WaitForSecondsRealtime(0.2f);
                Log("ATTACK1 ben hp=" + ben.Health.ToString("0.0") + " knocked=" + ben.KnockedOut + " angry=" + ben.Angry + " dist=" + Vector3.Distance(p.transform.position, ben.transform.position).ToString("0.00"));
                Check(ben.Angry && !ben.KnockedOut && ben.Health < ben.MaxHealth, "a spear hit hurts Ben and makes him angry: hp " + ben.Health.ToString("0.0") + " angry=" + ben.Angry);
                bool refused = !ben.TryOffer(0, inv, out string mRef) && mRef.Contains("refuses");
                bool qRefused = !ben.TryCompleteQuest(inv, out string mQRef) && mQRef.Contains("does not want");
                Check(refused && qRefused, "an angry villager refuses to trade or help: \"" + mRef + "\" / \"" + mQRef + "\"");
                yield return new WaitForSecondsRealtime(0.4f);
                p.SwingWeapon(spear);
                yield return new WaitForSecondsRealtime(0.3f);
                Check(ben.KnockedOut && ben.Health <= 0f, "two spear hits knock Ben out: knocked=" + ben.KnockedOut + " hp=" + ben.Health.ToString("0.0"));
                yield return new WaitForSecondsRealtime(0.4f);
                Log("ATTACKVIEW ben=" + bp.ToString("0.00") + " prompt=\"" + p.PromptText + "\" hint=\"" + p.TargetHint + "\"");
                Check(p.PromptText.Contains("Steal from Ben"), "aiming at knocked-out Ben shows the steal prompt: \"" + p.PromptText + "\"");
                yield return Shot("21_villager_knocked_out.png");
                bool stole = ben.TrySteal(inv, out string mSteal);
                Check(stole && inv.Count(ItemId.Scrap) == scrapB0 + 1 && ben.StockTotal() == stock0 - 1, "stealing from knocked-out Ben gives 1 scrap: \"" + mSteal + "\"");
                int taken = 1;
                while (ben.StockTotal() > 0 && ben.TrySteal(inv, out string mMore) && taken < 30) taken++;
                bool empty = !ben.TrySteal(inv, out string mNone) && ben.StockTotal() == 0 && mNone.Contains("nothing left");
                Check(empty && taken == stock0, "Ben's stock runs out after " + taken + " steals: \"" + mNone + "\"");
            }
            Log("CLIMBNPC done trades=" + (mara != null ? mara.TradesDone : -1) + " lena=" + (lena != null && lena.QuestDone) + " ben=" + (ben != null && ben.QuestDone));
        }

        IEnumerator VehicleRestoreChecks()
        {
            var inv = gm.Inventory; var p = gm.Player; var b = gm.Build;
            var wreck = gm.FindVehicle(1001);
            var rvWreck = gm.FindVehicle(1002);
            Check(wreck != null && rvWreck != null, "abandoned camper and abandoned RV found in the world");
            Check(rvWreck != null && rvWreck.Restorable && rvWreck.RestoreStage == 0 && !rvWreck.Restored && rvWreck.Def.PieceType == BuildPieceType.VehicleRV,
                "the abandoned RV is a derelict that cannot be driven yet");
            if (wreck == null) yield break;
            b.CancelPlacement(true);
            Check(wreck.Restorable && wreck.RestoreStage == 0 && !wreck.Restored, "abandoned camper starts unrestored");
            bool wheelHidden = true;
            foreach (var w in wreck.Wheels) if (w != null && w.gameObject.activeInHierarchy) wheelHidden = false;
            Check(wheelHidden, "abandoned camper has no wheels fitted");
            var debris = wreck.transform.Find("WreckDebris"); var damage = wreck.transform.Find("WreckDamage");
            Check(debris != null && debris.gameObject.activeInHierarchy, "abandoned camper shows the tarp, junk and boarded rear door");
            Check(damage != null && damage.gameObject.activeInHierarchy, "abandoned camper shows rust and damage");
            Check(!gm.Player.StartDriving(wreck) && gm.Player.Driving == null, "abandoned camper refuses to drive before it is restored");

            // Aim at the side of the wreck from the ground: the prompt offers the repair action.
            Vector3 wpos = wreck.transform.position;
            Transform wt = wreck.transform;
            Vector3 feet = wt.TransformPoint(new Vector3(3.3f, 0.0f, 0.3f)); feet.y = WorldBuilder.HeightAt(feet.x, feet.z) + 0.12f;
            Vector3 look = wt.TransformPoint(new Vector3(0f, 1.3f, 0.3f));
            Stand(feet, look);
            yield return new WaitForSecondsRealtime(0.7f);
            Log("RESTOREVIEW wreck=" + wpos.ToString("0.00") + " wt=" + wt.position.ToString("0.00") + " feet=" + feet.ToString("0.00") + " look=" + look.ToString("0.00")
                + " player=" + p.transform.position.ToString("0.00") + " cc=" + p.CC.enabled + " cam=" + p.Cam.transform.position.ToString("0.00")
                + " fwd=" + p.Cam.transform.forward.ToString("0.00") + " pivotY=" + p.CamPivot.localPosition.y.ToString("0.00") + " yaw=" + p.Yaw.ToString("0.0") + " pitch=" + p.Pitch.ToString("0.0")
                + " dead=" + p.IsDead + " prompt=\"" + p.PromptText + "\"");
            Check(p.PromptText.Contains("Restore") && p.TargetHint.Contains("Abandoned"), "aiming at the wreck shows the restore prompt: \"" + p.PromptText + "\" hint \"" + p.TargetHint + "\"");
            // Step back a little for the screenshot so the whole wreck is in frame.
            Vector3 wideFeet = wt.TransformPoint(new Vector3(5.0f, 0.0f, 2.2f)); wideFeet.y = WorldBuilder.HeightAt(wideFeet.x, wideFeet.z) + 0.12f;
            Stand(wideFeet, wt.TransformPoint(new Vector3(0f, 1.1f, 0.4f)));
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("13_abandoned_wreck.png");

            // The repair list opens as a panel (same code path as pressing E at the wreck).
            gm.OpenRestore(wreck);
            yield return new WaitForSecondsRealtime(0.35f);
            Check(gm.Ui.RestorePanelOpen && gm.Ui.ModalOpen, "the restore panel opens and blocks game input");
            yield return Shot("13b_restore_panel.png");
            gm.Ui.CloseAnyOpenPanel();
            yield return new WaitForSecondsRealtime(0.2f);
            Check(!gm.Ui.RestorePanelOpen && !gm.Ui.ModalOpen, "the restore panel closes again");

            // Repair without materials is refused.
            inv.Clear();
            string msg = "";
            bool refused = !wreck.TryRepair(inv, out msg) && wreck.RestoreStage == 0 && debris!.gameObject.activeInHierarchy;
            Check(refused && msg.Contains("Missing"), "repair is refused without materials: " + msg);

            // Repair all three steps with enough materials.
            inv.Add(ItemId.Wood, 80); inv.Add(ItemId.Scrap, 120); inv.Add(ItemId.Cloth, 30); inv.Add(ItemId.Electronics, 20);
            int woodBefore = inv.Count(ItemId.Wood), scrapBefore = inv.Count(ItemId.Scrap);
            bool r1 = wreck.TryRepair(inv, out msg);
            bool debrisGone = debris == null || !debris.gameObject.activeInHierarchy;
            bool damageStays = damage != null && damage.gameObject.activeInHierarchy;
            bool noWheels1 = true; foreach (var w in wreck.Wheels) if (w != null && w.gameObject.activeInHierarchy) noWheels1 = false;
            Check(r1 && wreck.RestoreStage == 1 && debrisGone && damageStays && noWheels1, "step 1 clears the debris and removes the boarded door: " + msg);

            // The rear doorway is open again and a player-sized capsule fits (the boards used to block it).
            Physics.SyncTransforms();
            float rearZ = -2.8f;
            Vector3 rearFeet = wt.TransformPoint(new Vector3(0.275f, wreck.FloorTop + 0.03f, rearZ + 0.5f));
            var doorHits = Physics.OverlapCapsule(rearFeet + Vector3.up * 1.0f, rearFeet + Vector3.up * 1.5f, 0.26f, Layers.StructureBit, QueryTriggerInteraction.Ignore);
            int blockers = 0; foreach (var c in doorHits) if (c != null && !c.transform.IsChildOf(wt)) blockers++;
            Check(blockers == 0, "after step 1 nothing blocks the rear doorway of the wreck: " + blockers + " blockers");

            bool r2 = wreck.TryRepair(inv, out msg);
            bool damageGone = damage == null || !damage.gameObject.activeInHierarchy;
            var wallRend = wt.Find("WallLower")?.GetComponent<MeshRenderer>();
            var glassRend = wt.Find("Windshield")?.GetComponent<MeshRenderer>();
            bool cleanPaint = wallRend != null && wallRend.sharedMaterial == AssetLibrary.BodyTeal;
            bool cleanGlass = glassRend != null && glassRend.sharedMaterial == AssetLibrary.ScreenOff;
            bool noWheels2 = true; foreach (var w in wreck.Wheels) if (w != null && w.gameObject.activeInHierarchy) noWheels2 = false;
            bool staysLocked = !wreck.Restored && !gm.Player.StartDriving(wreck);
            Check(r2 && wreck.RestoreStage == 2 && damageGone && cleanPaint && cleanGlass && noWheels2 && staysLocked,
                "step 2 patches the body (clean paint and glass) but the camper still cannot be driven:");
            Check(inv.Count(ItemId.Wood) == woodBefore - 10 && inv.Count(ItemId.Scrap) == scrapBefore - 14,
                "repair steps spend the listed materials: wood " + inv.Count(ItemId.Wood) + "/" + (woodBefore - 10) + " scrap " + inv.Count(ItemId.Scrap) + "/" + (scrapBefore - 14));

            bool r3 = wreck.TryRepair(inv, out msg);
            bool wheelsOn = wreck.Wheels.Length == 4; foreach (var w in wreck.Wheels) if (w == null || !w.gameObject.activeInHierarchy) wheelsOn = false;
            Check(r3 && wreck.Restored && wreck.RestoreStage == 3 && wheelsOn, "step 3 fits the wheels and the camper is restored: " + msg);
            Check(!wreck.TryRepair(inv, out msg) && msg.Contains("already restored"), "a restored vehicle has no more repair steps: " + msg);

            // Upgrades: refused while abandoned, then all three install and show up.
            string umsg = "";
            bool upRefused = rvWreck != null && !rvWreck.TryUpgrade(VehicleRestoreCatalog.UpgradeSolar, inv, out umsg) && umsg.Contains("Restore");
            Check(upRefused, "an upgrade is refused while the vehicle is still abandoned: " + umsg);
            var rack = wt.Find("UpgradeRack"); var solar = wt.Find("UpgradeSolar"); var offroad = wt.Find("UpgradeOffroad");
            bool hiddenBefore = (rack == null || !rack.gameObject.activeInHierarchy) && (solar == null || !solar.gameObject.activeInHierarchy) && (offroad == null || !offroad.gameObject.activeInHierarchy);
            Check(hiddenBefore, "upgrade parts stay hidden before they are bought");
            float speedBefore = wreck.MaxSpeed;
            int woodU = inv.Count(ItemId.Wood), scrapU = inv.Count(ItemId.Scrap);
            bool u1 = wreck.TryUpgrade(VehicleRestoreCatalog.UpgradeRack, inv, out umsg);
            bool u2 = wreck.TryUpgrade(VehicleRestoreCatalog.UpgradeSolar, inv, out umsg);
            bool u3 = wreck.TryUpgrade(VehicleRestoreCatalog.UpgradeOffroad, inv, out umsg);
            bool shown = rack != null && rack.gameObject.activeInHierarchy && solar != null && solar.gameObject.activeInHierarchy && offroad != null && offroad.gameObject.activeInHierarchy;
            Check(u1 && u2 && u3 && wreck.Upgrades == 7 && shown, "all three upgrades install and show on the camper: " + umsg);
            Check(inv.Count(ItemId.Wood) == woodU - 7 && inv.Count(ItemId.Scrap) == scrapU - 24,
                "upgrades spend the listed materials: wood " + inv.Count(ItemId.Wood) + "/" + (woodU - 7) + " scrap " + inv.Count(ItemId.Scrap) + "/" + (scrapU - 24));
            var cabinLight = solar != null ? solar.GetComponentInChildren<Light>(true) : null;
            Check(cabinLight != null && cabinLight.enabled && cabinLight.gameObject.activeInHierarchy, "the solar upgrade switches on the cabin light");
            bool dup = !wreck.TryUpgrade(VehicleRestoreCatalog.UpgradeRack, inv, out umsg) && umsg.Contains("already");
            Check(dup, "the same upgrade cannot be bought twice: " + umsg);
            Check(wreck.MaxSpeed > speedBefore + 0.5f, "the off-road kit raises the top speed: " + speedBefore.ToString("0.0") + " -> " + wreck.MaxSpeed.ToString("0.0"));
            var spare = offroad != null ? offroad.Find("SpareWheel") : null;
            var toolbox = rack != null ? rack.Find("CargoToolbox/PH_metal_toolbox") : null;
            Check(spare != null && spare.gameObject.activeInHierarchy && toolbox != null, "the upgrades use the project models: rear spare wheel and the Poly Haven toolbox");

            // View of the restored camper from the side (paint, wheels, bull bar).
            Vector3 viewFeet = wt.TransformPoint(new Vector3(6.4f, 0.0f, 3.0f)); viewFeet.y = WorldBuilder.HeightAt(viewFeet.x, viewFeet.z) + 0.12f;
            Stand(viewFeet, wt.TransformPoint(new Vector3(0f, 1.3f, 0.6f)));
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("14_restored_camper.png");

            // Drive the restored camper: enter, drive the real step function, then leave.
            bool entered = gm.Player.StartDriving(wreck);
            Check(entered && wreck.IsDriving, "the restored camper can be driven");
            if (entered)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("15_restored_camper_driving.png");
                Vector3 driveFrom = wreck.transform.position;
                float maxSpeedSeen = 0f;
                for (int i = 0; i < 50; i++) { wreck.DriveStep(1f / 60f, 1f, 0f, false); if (wreck.Speed > maxSpeedSeen) maxSpeedSeen = wreck.Speed; }
                float moved = Vector3.Distance(wreck.transform.position, driveFrom);
                gm.Player.StopDriving(false);
                Check(maxSpeedSeen > 1.5f && moved > 0.6f && !wreck.IsDriving && gm.Player.Driving == null,
                    "restored camper drives forward and stops: speed " + maxSpeedSeen.ToString("0.00") + " moved " + moved.ToString("0.00") + " m");
            }
            Log("RESTORE wreck stage=" + wreck.RestoreStage + " upgrades=" + wreck.Upgrades + " pos=" + wreck.transform.position.ToString("0.0") + " spare=" + (spare != null) + " toolbox=" + (toolbox != null) + " rvStage=" + (rvWreck != null ? rvWreck.RestoreStage : -1));
            yield return null;
        }

        // ------------------------------------------------------------------------------------
        // Placement through the real ghost code: aim with the crosshair, validate, click.
        // ------------------------------------------------------------------------------------
        void PlacementChecks()
        {
            var p = gm.Player; var inv = gm.Inventory; var b = gm.Build;
            inv.Add(ItemId.Wood, 60); inv.Add(ItemId.Stone, 30); inv.Add(ItemId.Scrap, 36); inv.Add(ItemId.Cloth, 16); inv.Add(ItemId.Electronics, 14); inv.Add(ItemId.Fiber, 8);

            // 1) Foundation on open ground.
            const float fx = -12f, fz = -52f;
            float gy = WorldBuilder.HeightAt(fx, fz);
            Stand(new Vector3(fx, WorldBuilder.HeightAt(fx, fz + 8f) + 0.2f, fz + 8f), new Vector3(fx, gy, fz));
            b.BeginPlacement(PlaceableCatalog.Get("foundation"));
            CallPrivate(b, "UpdateGhostPose");
            Check(b.GhostHasSurface && b.GhostValid, "foundation ghost is valid on open ground: " + b.GhostReason + (b.GhostHasSurface ? " pos=" + b.CurrentDef!.Name : ""));
            Check(!gm.InputBlocked, "player can look around and walk while placing");
            // Placement grid: visible while the ghost has a surface, and the highlighted cell is the snap cell.
            Check(b.GridVisible && Mathf.Abs(b.GridCellCenter.x - fx) < 0.05f && Mathf.Abs(b.GridCellCenter.z - fz) < 0.05f, "placement grid highlights the 4 m snap cell: " + b.GridCellCenter.ToString("0.00"));
            var gridGo = GameObject.Find("PlacementGridLines");
            Check(gridGo != null && gridGo.activeInHierarchy && gridGo.GetComponent<MeshRenderer>()?.sharedMaterial == AssetLibrary.GridLine, "placement grid lines are drawn with the grid material");
            int dyn0 = b.DynamicPieces.Count, wood0 = inv.Count(ItemId.Wood), stone0 = inv.Count(ItemId.Stone);
            CallPrivate(b, "TryPlaceGhost");
            Check(b.DynamicPieces.Count == dyn0 + 1 && inv.Count(ItemId.Wood) == wood0 - 6 && inv.Count(ItemId.Stone) == stone0 - 4, "clicking places the foundation and spends materials");
            BuildingPiece? foundation = b.DynamicPieces.Count > dyn0 ? b.DynamicPieces[b.DynamicPieces.Count - 1] : null;
            Vector3 fp = foundation != null ? foundation.transform.position : Vector3.zero;
            float ftopY = fp.y + 0.25f;
            Check(foundation != null && Mathf.Abs(fp.x - fx) < 0.05f && Mathf.Abs(fp.z - fz) < 0.05f, "foundation lands on the aimed 4 m grid cell: " + fp.ToString("0.00"));

            // 2) Timber wall on top of that foundation: snaps to the cell edge, then places.
            Stand(new Vector3(fx, WorldBuilder.HeightAt(fx, fz + 4.2f) + 0.2f, fz + 4.2f), new Vector3(fx, ftopY, fz));
            b.BeginPlacement(PlaceableCatalog.Get("wall"));
            CallPrivate(b, "UpdateGhostPose");
            Check(b.GhostHasSurface && b.GhostValid, "wall ghost snaps to the foundation edge and is valid: " + b.GhostReason);
            Log("WALLGHOST pos=" + b.GhostPosition.ToString("0.00") + " yaw=" + b.GhostYaw.ToString("0") + " found=" + fp.ToString("0.00") + " feet=" + p.transform.position.ToString("0.00") + " eye=" + p.Cam.transform.position.ToString("0.00") + " fwd=" + p.Cam.transform.forward.ToString("0.00"));
            {
                var dbg = Physics.RaycastAll(new Ray(p.Cam.transform.position, p.Cam.transform.forward), 13f, Layers.SurfaceMask, QueryTriggerInteraction.Ignore);
                Array.Sort(dbg, (x, y) => x.distance.CompareTo(y.distance));
                var sb = new System.Text.StringBuilder();
                foreach (var h in dbg) sb.Append(h.collider.name + "@" + h.point.ToString("0.00") + " n=" + h.normal.ToString("0.00") + " L" + h.collider.gameObject.layer + " d=" + h.distance.ToString("0.00") + " | ");
                Log("RAYS " + sb);
            }
            int dyn1 = b.DynamicPieces.Count, wood1 = inv.Count(ItemId.Wood);
            CallPrivate(b, "TryPlaceGhost");
            BuildingPiece? wall = b.DynamicPieces.Count > dyn1 ? b.DynamicPieces[b.DynamicPieces.Count - 1] : null;
            Vector3 wp = wall != null ? wall.transform.position : Vector3.zero;
            Check(wall != null && wall.Def.Id == "wall" && inv.Count(ItemId.Wood) == wood1 - 4
                && Mathf.Abs(wp.x - fx) < 0.05f && Mathf.Abs(Mathf.Abs(wp.z - fz) - 2f) < 0.05f && Mathf.Abs(wp.y - ftopY) < 0.05f,
                "wall is placed on the foundation edge, not in its centre: " + wp.ToString("0.00") + " top=" + ftopY.ToString("0.00"));

            // 3) A second wall on the neighbouring edge, then a roof on top of the walls.
            b.CancelPlacement(true);
            Stand(new Vector3(fx + 5f, WorldBuilder.HeightAt(fx + 5f, fz) + 0.2f, fz), new Vector3(fx, ftopY, fz));
            b.BeginPlacement(PlaceableCatalog.Get("wall"));
            CallPrivate(b, "UpdateGhostPose");
            Check(b.GhostHasSurface && b.GhostValid, "side wall ghost is valid: " + b.GhostReason);
            CallPrivate(b, "TryPlaceGhost");
            BuildingPiece? wall2 = b.DynamicPieces.Count > dyn1 + 1 ? b.DynamicPieces[b.DynamicPieces.Count - 1] : null;
            Vector3 w2p = wall2 != null ? wall2.transform.position : Vector3.zero;
            Check(wall2 != null && Mathf.Abs(Mathf.Abs(w2p.x - fx) - 2f) < 0.05f && Mathf.Abs(w2p.z - fz) < 0.05f && Mathf.Abs(wall2.transform.eulerAngles.y - 90f) < 1f,
                "side wall snaps to the perpendicular cell edge: " + w2p.ToString("0.00") + " yaw=" + (wall2 != null ? wall2.transform.eulerAngles.y.ToString("0") : "-"));

            // 4) Furniture on the ground.
            b.CancelPlacement(true);
            Vector3 chairAim = new Vector3(-18f, WorldBuilder.HeightAt(-18f, -43.5f), -43.5f);
            Stand(new Vector3(-16f, WorldBuilder.HeightAt(-16f, -46f) + 0.2f, -46f), chairAim);
            b.BeginPlacement(PlaceableCatalog.Get("dining_chair"));
            CallPrivate(b, "UpdateGhostPose");
            Check(b.GhostHasSurface && b.GhostValid, "chair ghost is valid on the ground: " + b.GhostReason);
            Check(b.GridVisible && Vector3.Distance(b.GridCellCenter, b.GhostPosition) < 0.05f, "placement grid is shown for furniture too: " + b.GridCellCenter.ToString("0.00"));
            int placed0 = gm.PlacedObjects.Count, woodC = inv.Count(ItemId.Wood);
            CallPrivate(b, "TryPlaceGhost");
            PlacedObject? chair = gm.PlacedObjects.Find(o => o != null && !o.IsStaticWorld && o.Def.Id == "dining_chair" && Vector3.Distance(o.transform.position, chairAim) < 3f);
            Log("CHAIR aim=" + chairAim.ToString("0.00") + " placed=" + (chair != null ? chair.transform.position.ToString("0.00") : "none") + " count=" + gm.PlacedObjects.Count + "/" + (placed0 + 1) + " wood=" + inv.Count(ItemId.Wood) + "/" + (woodC - 3) + " ghost=" + b.GhostPosition.ToString("0.00"));
            Check(chair != null && gm.PlacedObjects.Count == placed0 + 1 && inv.Count(ItemId.Wood) == woodC - 3
                && Mathf.Abs(chair.transform.position.y - chairAim.y) < 0.25f, "clicking places the chair on the ground and spends materials");
            b.CancelPlacement(true);
            Check(!b.GridVisible && (gridGo == null || !gridGo.activeInHierarchy), "placement grid hides when placement ends");

            // 4b) Free-form build ([T]): the same pieces stay where the player aims, at any angle, without the grid.
            {
                Vector3 open = Vector3.zero; bool haveOpen = false;
                for (int gz = -16; gz <= 60 && !haveOpen; gz += 4) for (int gx = -64; gx <= 64 && !haveOpen; gx += 4)
                {
                    if (gx > -34 && gx < 4 && gz > -64 && gz < -30) continue;    // keep clear of the other placement checks
                    float h = WorldBuilder.HeightAt(gx, gz); if (h < WorldBuilder.WaterLevel + 1f) continue;
                    bool flat = true;
                    for (int sx = -1; sx <= 1 && flat; sx++) for (int sz = -1; sz <= 1 && flat; sz++) if (Mathf.Abs(WorldBuilder.HeightAt(gx + sx * 3f, gz + sz * 3f) - h) > 0.6f) flat = false;
                    if (!flat) continue;
                    if (gm.World.HasExcavationNear(new Vector3(gx, 0f, gz), 8f)) continue;
                    if (Physics.OverlapBox(new Vector3(gx, h + 1.5f, gz), new Vector3(3.5f, 2f, 3.5f), Quaternion.identity, Layers.StructureBit | Layers.PlacedBit | Layers.InteractBit, QueryTriggerInteraction.Ignore).Length > 0) continue;
                    open = new Vector3(gx, h, gz); haveOpen = true;
                }
                if (haveOpen)
                {
                    Vector3 aimPt = open + new Vector3(1.3f, 0f, -0.9f); aimPt.y = WorldBuilder.HeightAt(aimPt.x, aimPt.z);
                    Vector3 feet0 = new Vector3(open.x + 6.3f, 0f, open.z + 7.1f); feet0.y = WorldBuilder.HeightAt(feet0.x, feet0.z) + 0.2f;
                    Stand(feet0, aimPt);
                    b.SetFreeForm(true);
                    b.BeginPlacement(PlaceableCatalog.Get("foundation"));
                    SetField(b, "ghostYaw", 30f);
                    CallPrivate(b, "UpdateGhostPose");
                    Physics.Raycast(p.Cam.transform.position, p.Cam.transform.forward, out RaycastHit fh, 13f, Layers.SurfaceMask, QueryTriggerInteraction.Ignore);
                    Vector3 gp = b.GhostPosition;
                    float offX = Mathf.Abs(gp.x - Mathf.Round(gp.x / 4f) * 4f), offZ = Mathf.Abs(gp.z - Mathf.Round(gp.z / 4f) * 4f);
                    bool atAim = Vector3.Distance(new Vector3(gp.x, gp.y + 0.01f, gp.z), fh.point) < 0.06f;
                    bool offGrid = offX > 0.05f || offZ > 0.05f;
                    Check(b.FreeForm && b.GhostHasSurface && b.GhostValid && atAim && offGrid && Mathf.Abs(Mathf.DeltaAngle(b.GhostYaw, 30f)) < 0.5f,
                        "free-form foundation ghost stays at the aim point (off the 4 m grid: " + offX.ToString("0.00") + "/" + offZ.ToString("0.00") + " m) and keeps the 30 degree angle: " + gp.ToString("0.00") + " yaw " + b.GhostYaw.ToString("0") + " " + b.GhostReason);
                    int dynF = b.DynamicPieces.Count, woodF = inv.Count(ItemId.Wood);
                    CallPrivate(b, "TryPlaceGhost");
                    BuildingPiece? freeFound = b.DynamicPieces.Count > dynF ? b.DynamicPieces[b.DynamicPieces.Count - 1] : null;
                    Vector3 ffp = freeFound != null ? freeFound.transform.position : Vector3.zero;
                    Check(freeFound != null && freeFound.Def.Id == "foundation" && Mathf.Abs(Mathf.DeltaAngle(freeFound.transform.eulerAngles.y, 30f)) < 0.5f
                        && Vector3.Distance(ffp, new Vector3(gp.x, gp.y, gp.z)) < 0.05f && inv.Count(ItemId.Wood) == woodF - 6,
                        "free-form foundation is placed off-grid at 30 degrees and spends materials: " + ffp.ToString("0.00") + " yaw " + (freeFound != null ? freeFound.transform.eulerAngles.y.ToString("0") : "-"));
                    // A wall on the free foundation: starts at its edge hit point and takes any angle (60 degrees).
                    if (freeFound != null)
                    {
                        Vector3 top = freeFound.transform.position + Vector3.up * 0.25f;
                        Vector3 wallAim = top + new Vector3(0.5f, 0f, 0.4f);
                        Vector3 sFeet = new Vector3(wallAim.x + 3.6f, 0f, wallAim.z + 4.1f); sFeet.y = WorldBuilder.HeightAt(sFeet.x, sFeet.z) + 0.2f;
                        Stand(sFeet, wallAim);
                        b.BeginPlacement(PlaceableCatalog.Get("wall"));
                        SetField(b, "ghostYaw", 60f);
                        CallPrivate(b, "UpdateGhostPose");
                        bool wallFree = b.GhostHasSurface && b.GhostValid && Mathf.Abs(Mathf.DeltaAngle(b.GhostYaw, 60f)) < 0.5f && Mathf.Abs(b.GhostPosition.y - (top.y + 0.002f)) < 0.05f;
                        Log("FREEFORM foundation=" + ffp.ToString("0.00") + " yaw=" + freeFound.transform.eulerAngles.y.ToString("0") + " wallGhost=" + b.GhostPosition.ToString("0.00") + " yaw=" + b.GhostYaw.ToString("0") + " valid=" + b.GhostValid + " " + b.GhostReason);
                        Check(wallFree, "free-form wall ghost stands on the free-form foundation at any angle: " + b.GhostPosition.ToString("0.00") + " yaw " + b.GhostYaw.ToString("0") + " " + b.GhostReason);
                        if (wallFree)
                        {
                            int dynW = b.DynamicPieces.Count;
                            CallPrivate(b, "TryPlaceGhost");
                            BuildingPiece? freeWall = b.DynamicPieces.Count > dynW ? b.DynamicPieces[b.DynamicPieces.Count - 1] : null;
                            Check(freeWall != null && freeWall.Def.Id == "wall" && Mathf.Abs(Mathf.DeltaAngle(freeWall.transform.eulerAngles.y, 60f)) < 0.5f && freeWall.Stability > 10f,
                                "free-form wall is placed at 60 degrees on the foundation: " + (freeWall != null ? freeWall.transform.position.ToString("0.00") + " yaw " + freeWall.transform.eulerAngles.y.ToString("0") + " stability " + freeWall.Stability.ToString("0") + "%" : "none"));
                            if (freeWall != null) b.RemovePiece(freeWall, 0.5f);
                        }
                    }
                    if (freeFound != null) b.RemovePiece(freeFound, 0.5f);
                    // Back to grid snap: the same foundation ghost locks to the nearest 4 m cell and 0 degrees.
                    b.CancelPlacement(true); b.SetFreeForm(false);
                    Stand(feet0, aimPt);
                    b.BeginPlacement(PlaceableCatalog.Get("foundation"));
                    SetField(b, "ghostYaw", 30f);
                    CallPrivate(b, "UpdateGhostPose");
                    Vector3 gp2 = b.GhostPosition;
                    bool onGrid = Mathf.Abs(gp2.x - Mathf.Round(gp2.x / 4f) * 4f) < 0.02f && Mathf.Abs(gp2.z - Mathf.Round(gp2.z / 4f) * 4f) < 0.02f && Mathf.Abs(Mathf.DeltaAngle(b.GhostYaw, 0f)) < 0.5f;
                    Check(!b.FreeForm && b.GhostHasSurface && onGrid, "grid snap is back after free-form: foundation ghost snaps to a 4 m cell corner: " + gp2.ToString("0.00") + " yaw " + b.GhostYaw.ToString("0"));
                    b.CancelPlacement(true);
                }
                else Check(false, "open flat spot found for the free-form build check");
            }

            // 5) Compact item placed on the camper floor through the same ghost code.
            VehicleHome? camper = gm.FindVehicle(1000);
            if (camper != null)
            {
                float f = camper.FloorTop;
                Vector3 feetIn = camper.transform.TransformPoint(new Vector3(0.25f, f + 0.06f, 0.72f));
                Vector3 aimIn = camper.transform.TransformPoint(new Vector3(-0.5f, f, 0.22f));
                Stand(feetIn, aimIn);
                b.BeginPlacement(PlaceableCatalog.Get("water_system"));
                CallPrivate(b, "UpdateGhostPose");
                Check(b.GhostHasSurface && b.GhostValid, "camper interior ghost is valid on the camper floor: " + b.GhostReason);
                if (b.GhostHasSurface && b.GhostValid)
                {
                    int n0 = gm.PlacedObjects.Count;
                    CallPrivate(b, "TryPlaceGhost");
                    PlacedObject? ws = gm.PlacedObjects.Find(o => o != null && o.Def.Id == "water_system" && o.VehicleId == camper.Id);
                    Check(ws != null && gm.PlacedObjects.Count == n0 + 1 && ws.transform.IsChildOf(camper.transform), "water system is placed on the camper floor and moves with the camper");
                }
                b.CancelPlacement(true);
            }
            else Check(false, "starter camper found for placement");

            Log("PLACEMENT dynamicPieces=" + b.DynamicPieces.Count + " placed=" + gm.PlacedObjects.Count);
        }

        /// <summary>Checks the four wheels of a vehicle: flat axle, flush with the body side, below the floor, on the ground.</summary>
        void WheelChecks(VehicleHome camper)
        {
            bool rv = camper.Def.PieceType == BuildPieceType.VehicleRV;
            float outerHalf = rv ? 1.2f : 1.1f;
            float floorTop = camper.FloorTop;
            Transform tr = camper.transform;
            int n = camper.Wheels.Length, upright = 0, flush = 0, below = 0, grounded = 0;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < n; i++)
            {
                var w = camper.Wheels[i];
                var tyre = w != null ? w.Find("Tyre") : null;
                if (w == null || tyre == null) { sb.Append("[" + i + " missing] "); continue; }
                Vector3 axleLocal = tr.InverseTransformDirection(tyre.up);
                float axleX = Mathf.Abs(axleLocal.x);
                if (Mathf.Abs(axleLocal.y) < 0.02f && axleX > 0.999f) upright++;
                float halfW = tyre.localScale.y;   // cylinder height 2 * scale.y = tyre width, so half width = scale.y
                float outer = Mathf.Abs(w.localPosition.x) + halfW;
                if (outer >= outerHalf - 0.005f) flush++;
                if (w.localPosition.y + camper.WheelRadius <= floorTop + 0.002f) below++;
                Vector3 wc = tr.TransformPoint(w.localPosition);
                if (Mathf.Abs((wc.y - camper.WheelRadius) - WorldBuilder.HeightAt(wc.x, wc.z)) < 0.09f) grounded++;
                sb.Append("[" + i + " x=" + w.localPosition.x.ToString("0.00") + " y=" + w.localPosition.y.ToString("0.00") + " axleX=" + axleX.ToString("0.000") + " outer=" + outer.ToString("0.000") + " rot=" + w.localRotation.eulerAngles.ToString("0") + "] ");
            }
            Log("WHEELS upright=" + upright + "/" + n + " flush=" + flush + "/" + n + " belowFloor=" + below + "/" + n + " grounded=" + grounded + "/" + n + " " + sb);
            Check(n == 4 && upright == 4, "all four wheels lie flat with their axle along the vehicle: " + upright + "/" + n);
            Check(flush == 4, "outer tyre faces are flush with the body sides: " + flush + "/" + n);
            Check(below == 4, "wheel tops stay below the interior floor: " + below + "/" + n);
            Check(grounded == 4, "all four wheels touch the ground: " + grounded + "/" + n);
        }

        /// <summary>
        /// Places every non-structural catalog item through the real ghost code on open ground.
        /// Each item must show a valid ghost and, after the click, a visible model of the right height.
        /// </summary>
        /// <summary>Finds a straight strip of dry, clear ground for a vehicle run-over check.</summary>
        bool FindOpenLane(float length, out Vector3 spot, out float yaw)
        {
            for (int gx = -84; gx <= 84; gx += 12) for (int gz = -84; gz <= 84; gz += 12)
                for (int yi = 0; yi < 4; yi++)
                {
                    float y = yi * 90f;
                    Vector3 c = new Vector3(gx, 0f, gz); c.y = WorldBuilder.HeightAt(c.x, c.z);
                    bool clear = true;
                    for (float d = 0f; d <= length && clear; d += 2f)
                    {
                        Vector3 p2 = c + Quaternion.Euler(0f, y, 0f) * Vector3.forward * d;
                        if (WorldBuilder.HeightAt(p2.x, p2.z) < WorldBuilder.WaterLevel + 0.5f) { clear = false; break; }
                        int mask = Layers.StructureBit | Layers.PlacedBit | Layers.InteractBit;
                        if (Physics.OverlapBox(new Vector3(p2.x, WorldBuilder.HeightAt(p2.x, p2.z) + 1.4f, p2.z), new Vector3(1.2f, 1.2f, 1.2f), Quaternion.Euler(0f, y, 0f), mask, QueryTriggerInteraction.Collide).Length > 0) clear = false;
                    }
                    if (clear) { spot = c; yaw = y; return true; }
                }
            spot = Vector3.zero; yaw = 0f; return false;
        }

        IEnumerator FeatureChecks()
        {
            var inv = gm.Inventory; var p = gm.Player; var bld = gm.Build;

            // Cash: Mara pays cash for hides, and sells a bandage for cash.
            Safe(() =>
            {
                var mara = gm.World.Npcs.Find(n => n != null && n.NpcId == "mara");
                if (mara == null) { Check(false, "Mara found for the cash checks"); return; }
                int sellIdx = -1, buyIdx = -1;
                for (int i = 0; i < mara.OfferCosts.Length; i++)
                {
                    bool costsCash = false, givesCash = false;
                    foreach (var c in mara.OfferCosts[i]) if (c.item == ItemId.Cash) costsCash = true;
                    foreach (var rc in mara.OfferRewards[i]) if (rc.item == ItemId.Cash) givesCash = true;
                    if (givesCash && sellIdx < 0) sellIdx = i;
                    if (costsCash && buyIdx < 0) buyIdx = i;
                }
                // These two trades must not change the trade count that the villager checks expect, so put it back.
                int tradesBefore = mara.TradesDone;
                inv.Add(ItemId.Hide, 1);
                int cash0 = inv.Count(ItemId.Cash), hide0 = inv.Count(ItemId.Hide);
                bool sold = sellIdx >= 0 && mara.TryOffer(sellIdx, inv, out _);
                bool sellOk = sold && inv.Count(ItemId.Cash) == cash0 + 14 && inv.Count(ItemId.Hide) == hide0 - 1;
                inv.Add(ItemId.Cash, 40);
                int cash1 = inv.Count(ItemId.Cash), band0 = inv.Count(ItemId.Bandage);
                bool bought = buyIdx >= 0 && mara.TryOffer(buyIdx, inv, out _);
                bool buyOk = bought && inv.Count(ItemId.Cash) == cash1 - 18 && inv.Count(ItemId.Bandage) == band0 + 1;
                mara.TradesDone = tradesBefore;
                Check(ItemCatalog.Get(ItemId.Cash).Name == "Cash" && sellOk && buyOk,
                    "cash: Mara pays $14 for a hide (idx " + sellIdx + ") and sells a bandage for $18 (idx " + buyIdx + "): cash $" + inv.Count(ItemId.Cash));
            }, "cash checks");

            // Notifications: the same text never stacks, on/off pairs replace each other, and only 4 lines show.
            Safe(() =>
            {
                var ui = gm.Ui;
                ui.ClearNotes();
                ui.AddNote("Light on."); ui.AddNote("Light on."); ui.AddNote("Light off.");
                bool dedupe = ui.NoteCount == 1 && ui.NoteText(0) == "Light off.";
                for (int i = 0; i < 8; i++) ui.AddNote("Note " + i + ".");
                bool capped = ui.NoteCount == 4 && ui.NoteText(0) == "Note 4." && ui.NoteText(3) == "Note 7.";
                ui.ClearNotes();
                Check(dedupe && capped, "notifications stay clean: a repeat refreshes its line, on/off pairs replace each other, newest 4 stay (count " + ui.NoteCount + ")");
            }, "notification checks");

            // Notifications show in a small feed panel in the tablet HUD column, not as big pop-ups across the screen.
            gm.Ui.ClearNotes();
            gm.Ui.AddNote("Wolf attacked you! It bit your arm and you lost health. Run, fight back or climb to high ground.", 6f);
            gm.Ui.AddNote("Crash! The camper hit a rock and took damage.", 6f);
            gm.Ui.AddNote("Broke the Wall down.", 6f);
            yield return null; yield return null;
            Rect nr = gm.Ui.NotePanelRect;
            bool panelOk = nr.width > 0f && nr.width <= 360f && nr.height > 0f && nr.height <= 300f && nr.xMax <= 420f && nr.yMin >= 300f && nr.yMax <= 900f;
            Log("NOTEPANEL rect=" + nr + " screen=" + Screen.width + "x" + Screen.height);
            Check(panelOk, "pop-up notes sit in a small tablet feed panel, not across the screen: " + nr);
            gm.Ui.ClearNotes();
            yield return null;

            // Gun magazines: reload fills the gun from the backpack, shots empty it, an empty gun reloads first.
            Safe(() =>
            {
                WeaponCatalog.TryGet(ItemId.Pistol, out WeaponDef pistol);
                p.ResetGuns(); attackCooldownReset(p);
                inv.Remove(ItemId.Ammo, inv.Count(ItemId.Ammo));
                bool noReload = !p.Reload(pistol);            // nothing to load
                int added = inv.Add(ItemId.Ammo, 9);
                bool lp1 = p.Reload(pistol);
                int l1 = p.LoadedRounds(pistol);              // all spare rounds go into the magazine
                bool secondReload = !p.Reload(pistol);        // backpack is empty now
                bool shot1 = p.FireGun(pistol) && p.LoadedRounds(pistol) == l1 - 1;
                for (int i = 0; i < l1; i++) p.FireGun(pistol);
                bool empty = p.LoadedRounds(pistol) == 0;
                bool dryFire = !p.FireGun(pistol);            // empty gun, no spare rounds
                int got = inv.Add(ItemId.Ammo, 3);
                bool autoLoad = got > 0 && !p.FireGun(pistol) && p.LoadedRounds(pistol) == got;   // empty magazine + spare rounds reloads first
                bool shot2 = p.FireGun(pistol) && p.LoadedRounds(pistol) == got - 1;
                Check(noReload && lp1 && added >= 5 && l1 == added && secondReload && shot1 && empty && dryFire && autoLoad && shot2,
                    "gun magazine: reload loads the spare rounds, fires one per shot, dry-fires when empty and reloads first when spare rounds exist: loaded " + l1 + " now " + p.LoadedRounds(pistol));
                p.ResetGuns(); attackCooldownReset(p);
                inv.Remove(ItemId.Ammo, inv.Count(ItemId.Ammo));
            }, "gun magazine checks");

            // Night sky: stars and the moon at 22:00, neither at noon.
            Safe(() =>
            {
                float t0 = gm.TimeOfDay;
                gm.TimeOfDay = 22f; gm.WeatherSystemComp.UpdateSky();
                bool nightOk = gm.WeatherSystemComp.StarsVisible && gm.WeatherSystemComp.MoonVisible && gm.WeatherSystemComp.StarMaterialReady;
                gm.TimeOfDay = 12f; gm.WeatherSystemComp.UpdateSky();
                bool dayOk = !gm.WeatherSystemComp.StarsVisible && !gm.WeatherSystemComp.MoonVisible;
                gm.TimeOfDay = t0; gm.WeatherSystemComp.UpdateSky();
                Check(nightOk && dayOk, "night sky: stars and the moon show at 22:00 and hide at noon: " + nightOk + "/" + dayOk + " material=" + gm.WeatherSystemComp.StarMaterialReady);
            }, "night sky check");

            // Rain: the rain field stays in one world spot while the player moves, and rain is hidden under a roof.
            Vector3 rainBefore = Vector3.zero;
            Safe(() => { gm.SetWeather(WeatherKind.Rain); rainBefore = gm.WeatherSystemComp.RainFieldCenter; }, "set rain");
            yield return new WaitForSecondsRealtime(1.3f);
            Safe(() => gm.Player.Teleport(new Vector3(34f, WorldBuilder.HeightAt(34f, -44f) + 0.2f, -44f), 0f), "move for the rain check");
            yield return new WaitForSecondsRealtime(0.3f);
            Safe(() =>
            {
                Vector3 rainAfter = gm.WeatherSystemComp.RainFieldCenter;
                bool fixedField = Vector3.Distance(rainBefore, rainAfter) < 0.01f && gm.WeatherSystemComp.Rainness > 0.4f && !gm.WeatherSystemComp.RainHiddenIndoors && !gm.Player.IsSheltered;
                Check(fixedField, "rain field stays in one world spot and does not follow the player: centre " + rainAfter.ToString("0") + " rain " + gm.WeatherSystemComp.Rainness.ToString("0.00"));
            }, "rain field fixed");
            Safe(() =>
            {
                gm.TimeOfDay = 10.5f; gm.WeatherSystemComp.UpdateSky();
                gm.Player.Teleport(new Vector3(6.5f, WorldBuilder.HeightAt(6.5f, -49f) + 0.4f, -49f), 0f);
            }, "stand inside the house");
            yield return new WaitForSecondsRealtime(0.4f);
            Safe(() =>
            {
                bool sheltered = gm.Player.IsSheltered && gm.WeatherSystemComp.RainHiddenIndoors;
                Check(sheltered, "under a roof the player is sheltered and the rain is hidden: sheltered=" + gm.Player.IsSheltered + " rainHidden=" + gm.WeatherSystemComp.RainHiddenIndoors);
                gm.SetWeather(WeatherKind.Clear);
                gm.Player.Teleport(gm.SpawnPos(), 18f, 2f);
            }, "indoor rain check");
            yield return new WaitForSecondsRealtime(0.3f);
            Safe(() => Check(!gm.Player.IsSheltered && !gm.WeatherSystemComp.RainHiddenIndoors, "outside again the rain shows and the player is not sheltered"), "outside rain check");

            // Rescue gear: stuck against the house, H winches the vehicle to open ground; 3 uses, then empty.
            Safe(() =>
            {
                var camper = gm.FindVehicle(1000);
                if (camper == null) { Check(false, "camper found for rescue gear"); return; }
                Transform? kit = camper.transform.Find("RescueKit");
                bool gearOnVehicle = kit != null && kit.Find("RescueBox") != null && kit.Find("TowStrap") != null && camper.Headlights.Length == 2;
                camper.RescueKits = VehicleHome.RescueKitMax;
                float hy = WorldBuilder.HeightAt(6f, -44f);
                camper.SetPose(new Vector3(6f, hy, -44f), 0f);
                bool stuck = !camper.VehicleSpotFree(camper.transform.position, 0f);
                bool u1 = camper.UseRescueGear(out string m1);
                bool freed = camper.VehicleSpotFree(camper.transform.position, camper.transform.eulerAngles.y);
                bool u2 = camper.UseRescueGear(out string m2), u3 = camper.UseRescueGear(out string m3);
                bool u4 = camper.UseRescueGear(out string m4);
                bool kitOk = u1 && u2 && u3 && !u4 && camper.RescueKits == 0 && m4.Contains("No rescue gear");
                Check(gearOnVehicle && stuck && freed && kitOk, "vehicles carry rescue gear: winches a stuck vehicle free, 3 uses then empty (gear=" + gearOnVehicle + " stuck=" + stuck + " freed=" + freed + ")");
                camper.RescueKits = VehicleHome.RescueKitMax; camper.ResetToHome();
            }, "rescue gear check");

            // Run over: an animal in the path of the moving vehicle is hit.
            Safe(() =>
            {
                var rover = gm.FindVehicle(1000);
                var victim = gm.World.Animals.Find(a => a != null && a.Species == "Deer");
                if (rover == null || victim == null) { Check(false, "camper and deer found for the run-over check"); return; }
                if (!FindOpenLane(14f, out Vector3 laneSpot, out float laneYaw)) { Check(false, "open lane found for the run-over check"); return; }
                rover.ResetToHome(); rover.RescueKits = VehicleHome.RescueKitMax;
                rover.SetPose(laneSpot, laneYaw);
                Vector3 fwd = Quaternion.Euler(0f, laneYaw, 0f) * Vector3.forward;
                Vector3 vp = laneSpot + fwd * 6f; vp.y = WorldBuilder.HeightAt(vp.x, vp.z);
                victim.enabled = false;   // hold the deer still but keep its collider active
                victim.transform.position = vp; Physics.SyncTransforms();
                float hp0 = victim.Health; int hits0 = rover.RunOverHits;
                for (int i = 0; i < 160 && rover.RunOverHits == hits0; i++) rover.DriveStep(1f / 60f, 1f, 0f, false);
                bool hurt = victim == null || victim.Health < hp0;
                Check(rover.RunOverHits > hits0 && hurt, "the camper runs over a deer: hits=" + (rover.RunOverHits - hits0) + " deer hp " + hp0.ToString("0") + " -> " + (victim != null ? victim.Health.ToString("0") : "dead"));
                if (victim != null) victim.enabled = true;
                rover.ResetToHome(); Physics.SyncTransforms();
            }, "run-over check");

            // New furniture and lighting: the floor lamp switches on with E, the fireplace gives fire light and warmth.
            Safe(() =>
            {
                string[] newIds = { "dining_table", "nightstand", "stool", "floor_lamp", "table_lamp", "fireplace", "porch_lantern", "string_lights" };
                bool allNew = true; foreach (var id in newIds) if (PlaceableCatalog.Get(id) == null) allNew = false;
                var lamp = gm.PlacedObjects.Find(o => o != null && o.Def.Id == "floor_lamp" && !o.IsStaticWorld);
                bool lampOk = false;
                if (lamp != null)
                {
                    lamp.Interact(p);
                    bool lit = false; foreach (var l in lamp.GetComponentsInChildren<Light>(true)) if (l != null && l.enabled) lit = true;
                    lampOk = lamp.Powered && lit;
                }
                var fire = gm.PlacedObjects.Find(o => o != null && o.Def.Id == "fireplace" && !o.IsStaticWorld);
                bool fireOk = false;
                if (fire != null)
                {
                    bool lit = false; foreach (var l in fire.GetComponentsInChildren<Light>(true)) if (l != null && l.enabled) lit = true;
                    fireOk = lit && gm.IsNearFire(fire.transform.position) && fire.Def.Device == DeviceType.Campfire;
                }
                Check(allNew && lampOk && fireOk, "new furniture and lights work: catalog " + PlaceableCatalog.All.Count + " items, floor lamp lights up=" + lampOk + ", fireplace gives fire light and warmth=" + fireOk);
            }, "new furniture and light checks");

            // Night screenshot of the new furniture and lights. The catalog sweep placed the six ground pieces
            // in one row, so switch the lamps on, set the hour to 21:36 and look along the row.
            var rowIds = new[] { "fireplace", "dining_table", "nightstand", "stool", "floor_lamp", "table_lamp" };
            int rowFound = 0; float rowZ = 0f, rowY = 0f, rowMinX = 999f, rowMaxX = -999f;
            Safe(() =>
            {
                foreach (var id in rowIds)
                {
                    var o = gm.PlacedObjects.Find(q => q != null && q.Def.Id == id && !q.IsStaticWorld);
                    if (o == null) continue;
                    rowFound++; rowZ += o.transform.position.z; rowY += o.transform.position.y;
                    rowMinX = Mathf.Min(rowMinX, o.transform.position.x); rowMaxX = Mathf.Max(rowMaxX, o.transform.position.x);
                    if ((id == "table_lamp" || id == "floor_lamp") && !o.Powered) o.Interact(p);
                }
            }, "new furniture night scene setup");
            if (rowFound >= 4)
            {
                rowZ /= rowFound; rowY /= rowFound;
                float oldTime = gm.TimeOfDay; WeatherKind oldWeather = gm.Weather;
                gm.SetWeather(WeatherKind.Clear);
                gm.TimeOfDay = 21.6f;
                float cx = rowMaxX + 3.6f;
                Vector3 spot = new Vector3(rowMinX + 3.5f, rowY + 0.9f, rowZ);
                Stand(new Vector3(cx, WorldBuilder.HeightAt(cx, rowZ) + 0.2f, rowZ), spot);
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Shot("28_furniture_lights_night.png");
                gm.TimeOfDay = oldTime; gm.SetWeather(oldWeather);
            }

            // Destructible environment: a timber fence breaks apart under a heavy hit, leaves debris and gives wood.
            Safe(() =>
            {
                var fence = gm.World.Destructibles.Find(d => d != null && !d.Broken && d.Id.StartsWith("fence"));
                if (fence == null) { Check(false, "fence found for the destructible check"); return; }
                brokenFenceForSave = fence.Id;
                int wood0 = inv.Count(ItemId.Wood), debris0 = DebrisFx.Spawned;
                bool broke = fence.TakeDamage(999f, fence.transform.position + Vector3.right);
                bool hidden = true;
                foreach (var c in fence.GetComponentsInChildren<Collider>(true)) if (c != null && c.enabled) hidden = false;
                bool woodOk = inv.Count(ItemId.Wood) == wood0 + 1;
                bool debrisOk = DebrisFx.Spawned > debris0;
                Check(broke && fence.Broken && hidden && woodOk && debrisOk,
                    "destructible fence breaks apart: broken=" + fence.Broken + " colliders off=" + hidden + " wood +" + (inv.Count(ItemId.Wood) - wood0) + " debris " + (DebrisFx.Spawned - debris0));
            }, "destructible prop check");

            // Crash system: driving fast into a rock smashes the rock, hurts the camper and the driver, throws debris.
            Safe(() =>
            {
                var rover = gm.FindVehicle(1000);
                if (rover == null) { Check(false, "camper found for the crash check"); return; }
                if (!FindOpenLane(26f, out Vector3 lane, out float laneYaw)) { Check(false, "open lane found for the crash check"); return; }
                var rock = gm.World.Nodes.Find(n => n != null && n.Kind == ResourceKind.Stone && n.Remaining > 0 && n.GetComponent<Collider>() != null);
                if (rock == null) { Check(false, "rock found for the crash check"); return; }
                rover.ResetToHome(); rover.SetCondition(100f); rover.Crashes = 0; rover.BlockedFrames = 0;
                rover.SetPose(lane, laneYaw);
                Vector3 fwd = Quaternion.Euler(0f, laneYaw, 0f) * Vector3.forward;
                Vector3 rockHome = rock.transform.position;
                Vector3 rp = lane + fwd * 11f; rp.y = WorldBuilder.HeightAt(rp.x, rp.z);
                rock.transform.position = rp; Physics.SyncTransforms();
                gm.Player.Health = 100f;
                int debris0 = DebrisFx.Spawned;
                float hp0 = gm.Player.Health;
                for (int i = 0; i < 300 && rover.Crashes == 0; i++) rover.DriveStep(1f / 60f, 1f, 0f, false);
                bool rammed = rock.Remaining <= 0.001f;
                bool crash = rover.Crashes > 0 && rover.LastCrashImpact >= VehicleHome.RamSpeed && rover.Condition < 100f && rover.CrashShake > 0f;
                bool hurt = gm.Player.Health < hp0;
                bool debrisOk = DebrisFx.Spawned > debris0;
                Log("CRASH crashes=" + rover.Crashes + " impact=" + rover.LastCrashImpact.ToString("0.0") + " condition=" + rover.Condition.ToString("0") + " rockLeft=" + rock.Remaining.ToString("0.0") + " playerHp=" + gm.Player.Health.ToString("0.0") + " debris=" + (DebrisFx.Spawned - debris0));
                Check(rammed && crash && hurt && debrisOk,
                    "crash system: the camper smashes a rock at speed, the hull and the driver take damage and debris flies: rock broken=" + rammed + " crashes=" + rover.Crashes + " impact=" + rover.LastCrashImpact.ToString("0.0") + " m/s condition=" + rover.Condition.ToString("0") + "% hp " + hp0.ToString("0") + "->" + gm.Player.Health.ToString("0.0") + " debris " + (DebrisFx.Spawned - debris0));
                gm.Player.Health = 100f;
                // Scrap repairs the hull.
                inv.Add(ItemId.Scrap, 2);
                int scrap0 = inv.Count(ItemId.Scrap);
                bool repaired = rover.Repair(inv, out string repMsg);
                Check(repaired && rover.Condition > 93f && inv.Count(ItemId.Scrap) < scrap0, "crash repair: Scrap repairs the camper: \"" + repMsg + "\"");
                // Put the rock back and leave the camper at a known 77% condition for the save test.
                rock.transform.position = rockHome; rock.ApplyRemaining(rock.MaxRemaining);
                foreach (var c in rock.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = true;
                rover.ResetToHome(); rover.SetCondition(77f); Physics.SyncTransforms();
            }, "crash check");

            // Vehicle realism: throttle lifts the nose, braking dips it and lights the brake lamps, turns lean the body, and
            // tyre dust and exhaust smoke trail behind while driving.
            Safe(() =>
            {
                var rover = gm.FindVehicle(1000);
                if (rover == null) { Check(false, "camper found for the drive realism check"); return; }
                if (!FindOpenLane(26f, out Vector3 lane, out float lyaw)) { Check(false, "open lane found for the drive realism check"); return; }
                rover.ResetToHome(); rover.SetCondition(100f); rover.Crashes = 0; rover.BlockedFrames = 0;
                rover.SetPose(lane, lyaw);
                int puffs0 = PuffFx.Emitted;
                float maxPitch = 0f, maxRoll = 0f;
                for (int i = 0; i < 70; i++)
                {
                    rover.DriveStep(1f / 60f, 1f, i < 30 ? 0f : 1f, false);
                    maxPitch = Mathf.Min(maxPitch, rover.BodyLeanPitch); maxRoll = Mathf.Max(maxRoll, rover.BodyLeanRoll);
                }
                int puffsDrive = PuffFx.Emitted - puffs0;
                bool lampsOff = !rover.BrakeLightsOn && rover.BrakeLightMaterial == AssetLibrary.TailLightOn;
                int skids0 = FootprintFx.Skids;
                for (int i = 0; i < 8; i++) rover.DriveStep(1f / 60f, 0f, 0f, true);
                bool lampsOn = rover.BrakeLightsOn && rover.BrakeLightMaterial == AssetLibrary.BrakeLightOn;
                int skids = FootprintFx.Skids - skids0;
                for (int i = 0; i < 8; i++) rover.DriveStep(1f / 60f, 0f, 0f, false);
                bool lampsBack = !rover.BrakeLightsOn && rover.BrakeLightMaterial == AssetLibrary.TailLightOn;
                Log("VEHREAL puffs=" + puffsDrive + " pitch=" + maxPitch.ToString("0.00") + " roll=" + maxRoll.ToString("0.00") + " lamps=" + lampsOff + "/" + lampsOn + "/" + lampsBack + " skids=" + skids);
                Check(puffsDrive >= 4 && maxPitch < -0.1f && maxRoll > 0.1f,
                    "driving camper kicks up tyre dust and exhaust smoke and its body leans: puffs +" + puffsDrive + " nose-up pitch " + maxPitch.ToString("0.00") + " turn roll " + maxRoll.ToString("0.00"));
                Check(lampsOff && lampsOn && lampsBack, "brake lamps: tail light while driving, bright brake light on [Space], tail light again after: " + lampsOff + "/" + lampsOn + "/" + lampsBack);
                Check(skids >= 2, "hard braking leaves dark tyre skid marks on the ground: " + skids + " marks");
                // Suspension: a knock (a pothole or a crash) makes the body bounce on its springs, then settle.
                rover.AddBump(1.6f);
                float bobPeak = 0f;
                for (int i = 0; i < 100; i++) { rover.DriveStep(1f / 60f, 0f, 0f, false); bobPeak = Mathf.Max(bobPeak, Mathf.Abs(rover.BodyBob)); }
                float bobEnd = Mathf.Abs(rover.BodyBob);
                // Engine damage smoke: a badly damaged hull (12%) smokes dark from the bonnet.
                rover.SetCondition(12f); int dp0 = rover.DamagePuffs;
                for (int i = 0; i < 60; i++) rover.DriveStep(1f / 60f, 0f, 0f, false);
                int dp = rover.DamagePuffs - dp0;
                rover.SetCondition(100f);
                Log("VEHFEEL bobPeak=" + bobPeak.ToString("0.000") + " bobEnd=" + bobEnd.ToString("0.000") + " dmgPuffs=" + dp);
                Check(bobPeak > 0.04f && bobEnd < bobPeak * 0.4f, "the camper body bounces on its suspension after a knock and settles: peak " + bobPeak.ToString("0.000") + " m, end " + bobEnd.ToString("0.000") + " m");
                Check(dp >= 3, "a badly damaged camper (hull 12%) smokes dark from the bonnet: " + dp + " puffs in 1 s");
                rover.ResetToHome(); rover.SetCondition(77f); Physics.SyncTransforms();
            }, "vehicle realism check");

            // Animal realism: a scared deer bolts, kicks up dust and leaves hoof prints on the ground.
            {
                var deer = gm.World.Animals.Find(a => a != null && a.Species == "Deer" && a.gameObject.activeInHierarchy);
                int laid0 = FootprintFx.Laid, apuffs0 = PuffFx.Emitted;
                if (deer != null) AnimalAI.ScareFromTraffic(deer.transform.position, 12f, 7f);
                float until = Time.time + 1.7f;
                while (deer != null && Time.time < until) yield return null;
                int prints = FootprintFx.Laid - laid0, apuffs = PuffFx.Emitted - apuffs0;
                Log("ANIMALREAL prints=" + prints + " puffs=" + apuffs + " live=" + FootprintFx.Live + " deer=" + (deer != null ? deer.transform.position.ToString("0.0") : "-"));
                Check(deer != null && prints >= 2 && apuffs >= 2, "a running deer leaves hoof prints (" + prints + ") and kicks up dust puffs (" + apuffs + ")");
                // Realistic body: one smooth lofted torso with a jointed neck, head, jaw, tail, ears and four legs.
                var vroot = deer != null ? deer.VisualRoot : null;
                bool loft = false, joints = false;
                if (vroot != null)
                {
                    var body = vroot.Find("Body");
                    var mf = body != null ? body.GetComponent<MeshFilter>() : null;
                    loft = mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "AnimalBody";
                    int legs = 0, knees = 0; bool neck = false, head = false, jaw = false, tail = false, ears = false;
                    foreach (Transform c in vroot.GetComponentsInChildren<Transform>(true))
                    {
                        if (c.name.StartsWith("Leg")) legs++;
                        if (c.name == "Knee") knees++;
                        if (c.name == "Neck") neck = true;
                        if (c.name == "Head") head = true;
                        if (c.name == "Jaw") jaw = true;
                        if (c.name == "Tail") tail = true;
                        if (c.name == "EarL") ears = true;
                    }
                    joints = legs == 4 && knees == 4 && neck && head && jaw && tail && ears;
                }
                Log("ANIMALSHAPE loft=" + loft + " joints=" + joints);
                Check(loft && joints, "realistic animal body: one smooth lofted torso mesh with a jointed neck, head, jaw, tail, ears and four legs: loft=" + loft + " joints=" + joints);
                // Animal voices: every species has its own call clip (made in code) and a call can play in the world.
                bool voices = true; string missing = "";
                foreach (var sp in new[] { "Deer", "Rabbit", "Fox", "Boar", "Wolf", "Bear" }) if (!AnimalVoice.HasVoice(sp)) { voices = false; missing += sp + " "; }
                int played0 = AnimalVoice.Played;
                AnimalVoice.Call("Wolf", p.transform.position + new Vector3(0f, 1.4f, 3f), 0.4f);
                bool sounding = AnimalVoice.AnyPlaying;
                Log("ANIMALVOICE voices=" + voices + " missing=\"" + missing + "\" played=" + (AnimalVoice.Played - played0) + " playing=" + sounding);
                Check(voices && AnimalVoice.Played > played0 && sounding, "every animal species has its own voice call and can play it: voices=" + voices + " missing=\"" + missing + "\" playing=" + sounding);
            }

            // Campfires and fireplaces send up smoke puffs.
            {
                PlacedObject? fire = null; int emitters = 0;
                foreach (var o in gm.PlacedObjects)
                {
                    if (o == null) continue;
                    if (o.GetComponentInChildren<SmokeEmitter>() != null) emitters++;
                    if (fire == null && o.Def != null && o.Def.Device == DeviceType.Campfire) fire = o;
                }
                int smoke0 = PuffFx.Emitted;
                float until = Time.time + 1.3f;
                while (Time.time < until) yield return null;
                int smoke = PuffFx.Emitted - smoke0;
                Log("SMOKE fire=" + (fire != null) + " emitted+" + smoke + " emitters=" + emitters);
                Check(fire != null && fire.GetComponentInChildren<SmokeEmitter>() != null && emitters >= 1 && smoke >= 2,
                    "campfires and fireplaces send up smoke puffs: emitters " + emitters + ", new puffs " + smoke);
            }

            // Fireflies: small blinking lights hover over the grass at night and vanish by day.
            {
                var swarms = FireflySwarm.All;
                foreach (var s in swarms) { s.TestOverride = true; s.Apply(true); }
                float until = Time.time + 1.6f; while (Time.time < until) yield return null;
                int alive = 0, lit = 0;
                foreach (var s in swarms) { alive += s.Alive; if (s.NightMode && s.Alive > 0) lit++; }
                foreach (var s in swarms) s.Apply(false);
                yield return null;
                int dayAlive = 0; foreach (var s in swarms) dayAlive += s.Alive;
                foreach (var s in swarms) s.TestOverride = false;
                Log("FIREFLY swarms=" + swarms.Count + " nightAlive=" + alive + " litSwarms=" + lit + " dayAlive=" + dayAlive);
                Check(swarms.Count > 0 && alive >= 6 && lit >= 3 && dayAlive == 0,
                    "fireflies blink over the grass at night and vanish by day: swarms " + swarms.Count + ", night particles " + alive + " in " + lit + " swarms, day particles " + dayAlive);
            }

            // Predator and prey: with no player in sight a wolf hunts a deer, the deer bolts from the wolf,
            // and a hurt deer warns the rest of the herd.
            {
                Vector3 huntSpot = Vector3.zero; bool haveHunt = false;
                for (int gx = -40; gx <= 40 && !haveHunt; gx += 4) for (int gz = -64; gz <= -44 && !haveHunt; gz += 4)
                {
                    if (gx >= -12 && gx <= 0) continue;
                    float h = WorldBuilder.HeightAt(gx, gz); if (h < WorldBuilder.WaterLevel + 1f) continue;
                    bool flat = true;
                    for (int sx = -1; sx <= 1 && flat; sx++) for (int sz = -1; sz <= 1 && flat; sz++) if (Mathf.Abs(WorldBuilder.HeightAt(gx + sx * 3f, gz + sz * 3f) - h) > 0.6f) flat = false;
                    if (!flat) continue;
                    if (gm.World.HasExcavationNear(new Vector3(gx, 0f, gz), 8f)) continue;
                    if (Physics.OverlapBox(new Vector3(gx, h + 1.5f, gz), new Vector3(3f, 2f, 3f), Quaternion.identity, Layers.StructureBit | Layers.PlacedBit | Layers.InteractBit, QueryTriggerInteraction.Ignore).Length > 0) continue;
                    // No wild animal within the wolf's 22 m hunt range, so the test deer is the nearest prey.
                    bool nearAnimal = false;
                    foreach (var a0 in gm.World.Animals) if (a0 != null && (a0.transform.position - new Vector3(gx, h, gz)).sqrMagnitude < 27f * 27f) { nearAnimal = true; break; }
                    if (nearAnimal) continue;
                    huntSpot = new Vector3(gx, h, gz); haveHunt = true;
                }
                if (haveHunt)
                {
                    // Keep the player far away, so the wolf picks the deer and not the player.
                    Vector3 playerBack = p.transform.position; float yawBack = p.Yaw, pitchBack = p.Pitch;
                    float awayX = huntSpot.x + 40f, awayZ = huntSpot.z - 26f;
                    Stand(new Vector3(awayX, WorldBuilder.HeightAt(awayX, awayZ) + 0.15f, awayZ), new Vector3(huntSpot.x, huntSpot.y + 0.5f, huntSpot.z));
                    AnimalAI Make(string species, Vector3 at)
                    {
                        float gy = WorldBuilder.HeightAt(at.x, at.z) + 0.08f;
                        var go = new GameObject(species + "_Test"); go.transform.position = new Vector3(at.x, gy, at.z);
                        var ai = go.AddComponent<AnimalAI>(); ai.Initialize(species, go.transform.position); gm.World.Animals.Add(ai); return ai;
                    }
                    var wolf = Make("Wolf", huntSpot + new Vector3(0f, 0f, -8f));
                    var target = Make("Deer", huntSpot + new Vector3(0f, 0f, 1.5f));
                    var herd = Make("Deer", huntSpot + new Vector3(18f, 0f, 10f));
                    wolf.BeginHuntNow(); herd.BeginHuntNow();
                    float dist0 = Vector3.Distance(wolf.transform.position, target.transform.position);
                    float until = Time.time + 1.8f;
                    while (Time.time < until) yield return null;
                    float dist1 = Vector3.Distance(wolf.transform.position, target.transform.position);
                    bool herdBefore = herd.IsFleeing;
                    Log("HUNT wolfPrey=" + (wolf.Prey != null ? wolf.Prey.Species : "-") + " dist " + dist0.ToString("0.0") + "->" + dist1.ToString("0.0") + " deerFlee=" + target.IsFleeing + " herdBefore=" + herdBefore + " spot=" + huntSpot.ToString("0.0"));
                    Check(wolf.Prey == target && dist1 < dist0 - 0.4f, "a wolf hunts the nearest deer when the player is far: chase distance " + dist0.ToString("0.0") + " -> " + dist1.ToString("0.0") + " m, prey " + (wolf.Prey != null ? wolf.Prey.Species : "none"));
                    Check(target.IsFleeing, "a deer bolts away from a wolf that comes close");
                    target.DamageFrom(1f, target.transform.position + Vector3.forward * 3f);
                    Check(!herdBefore && herd.IsFleeing, "a hurt deer warns the herd: the second deer bolts at once (before " + herdBefore + ", after " + herd.IsFleeing + ")");
                    // Scent: a deer smells a player who is upwind of it from farther away than one downwind.
                    foreach (var a in new[] { wolf, target }) { gm.World.Animals.Remove(a); UnityEngine.Object.Destroy(a.gameObject); }
                    yield return null;
                    herd.CalmDown();
                    Vector3 hp = herd.transform.position; Vector3 wd = AnimalAI.WindDir;
                    Vector3 up = hp - wd * 15f;
                    Stand(new Vector3(up.x, WorldBuilder.HeightAt(up.x, up.z) + 0.15f, up.z), hp + Vector3.up * 0.6f);
                    float us = Time.time + 0.6f; while (Time.time < us) yield return null;
                    bool fleeUp = herd.IsFleeing;
                    herd.CalmDown();
                    Vector3 dn = hp + wd * 15f;
                    Stand(new Vector3(dn.x, WorldBuilder.HeightAt(dn.x, dn.z) + 0.15f, dn.z), hp + Vector3.up * 0.6f);
                    float ds = Time.time + 0.6f; while (Time.time < ds) yield return null;
                    bool fleeDown = herd.IsFleeing;
                    Log("SCENT upwindFlee=" + fleeUp + " downwindFlee=" + fleeDown + " wind=" + wd.ToString("0.00"));
                    Check(fleeUp && !fleeDown, "a deer smells a player upwind from farther away: at 15 m upwind it bolts=" + fleeUp + ", at 15 m downwind it bolts=" + fleeDown);
                    // Rest: a calm deer beds down, folding its legs and sinking its body toward the ground.
                    herd.CalmDown();
                    Vector3 away = hp - wd * 26f;
                    Stand(new Vector3(away.x, WorldBuilder.HeightAt(away.x, away.z) + 0.15f, away.z), hp + Vector3.up * 0.6f);
                    yield return null;
                    float y0 = herd.VisualOffsetY;
                    herd.TestRest(true);
                    float rs = Time.time + 1.4f; while (Time.time < rs) yield return null;
                    float restB = herd.RestBlend, y1 = herd.VisualOffsetY;
                    Log("REST resting=" + herd.Resting + " restBlend=" + restB.ToString("0.00") + " visualY " + y0.ToString("0.00") + "->" + y1.ToString("0.000"));
                    Check(herd.Resting && restB > 0.85f && y1 < y0 - 0.25f, "a calm deer beds down to rest: the legs fold and the body sinks (rest " + restB.ToString("0.00") + ", body y " + y0.ToString("0.00") + " -> " + y1.ToString("0.00") + ")");
                    herd.TestRest(false);
                    // Stalk: a wolf far from its prey creeps up in a low crouch and the deer does not bolt yet.
                    Vector3 sSpot = Vector3.zero; bool haveS = false;
                    for (int gx = -90; gx <= 90 && !haveS; gx += 4) for (int gz = -90; gz <= 90 && !haveS; gz += 4)
                    {
                        float h = WorldBuilder.HeightAt(gx, gz); if (h < WorldBuilder.WaterLevel + 1f) continue;
                        if (gm.World.HasExcavationNear(new Vector3(gx, 0f, gz), 8f)) continue;
                        if (Physics.OverlapBox(new Vector3(gx, h + 1.5f, gz), new Vector3(3f, 2f, 3f), Quaternion.identity, Layers.StructureBit | Layers.PlacedBit | Layers.InteractBit, QueryTriggerInteraction.Ignore).Length > 0) continue;
                        bool flat = true;
                        for (int sx = -1; sx <= 1 && flat; sx++) for (int sz = -1; sz <= 1 && flat; sz++) if (Mathf.Abs(WorldBuilder.HeightAt(gx + sx * 3f, gz + sz * 3f) - h) > 0.6f) flat = false;
                        if (!flat) continue;
                        bool nearOther = false;
                        foreach (var a0 in gm.World.Animals) if (a0 != null && (a0.transform.position - new Vector3(gx, h, gz)).sqrMagnitude < 38f * 38f) { nearOther = true; break; }
                        if (nearOther) continue;
                        sSpot = new Vector3(gx, h, gz); haveS = true;
                    }
                    if (haveS)
                    {
                        Stand(new Vector3(sSpot.x + 46f, WorldBuilder.HeightAt(sSpot.x + 46f, sSpot.z - 30f) + 0.15f, sSpot.z - 30f), new Vector3(sSpot.x, sSpot.y + 0.5f, sSpot.z));
                        var wolf2 = Make("Wolf", sSpot + new Vector3(12f, 0f, -7f));
                        var deer2 = Make("Deer", sSpot + new Vector3(-4f, 0f, 5f));
                        wolf2.BeginHuntNow();
                        float st0 = Vector3.Distance(wolf2.transform.position, deer2.transform.position);
                        float stUntil = Time.time + 1.3f; while (Time.time < stUntil) yield return null;
                        float st1 = Vector3.Distance(wolf2.transform.position, deer2.transform.position);
                        Log("STALK prey=" + (wolf2.Prey == deer2) + " stalk=" + wolf2.Stalk.ToString("0.00") + " dist " + st0.ToString("0.0") + "->" + st1.ToString("0.0") + " deerFlee=" + deer2.IsFleeing + " spot=" + sSpot.ToString("0.0"));
                        Check(wolf2.Prey == deer2 && wolf2.Stalk > 0.6f && !deer2.IsFleeing && st1 < st0 - 0.3f,
                            "a wolf far from its prey stalks it in a low crouch without spooking the deer: stalk " + wolf2.Stalk.ToString("0.00") + ", distance " + st0.ToString("0.0") + " -> " + st1.ToString("0.0") + " m, deer flees " + deer2.IsFleeing + ", prey " + (wolf2.Prey != null ? wolf2.Prey.Species : "none"));
                        foreach (var a in new[] { wolf2, deer2 }) { if (a != null) { gm.World.Animals.Remove(a); UnityEngine.Object.Destroy(a.gameObject); } }
                        yield return null;
                    }
                    else Check(false, "open spot found for the wolf stalk check");
                    foreach (var a in new[] { herd }) { if (a != null) { gm.World.Animals.Remove(a); UnityEngine.Object.Destroy(a.gameObject); } }
                    p.Teleport(playerBack, yawBack, pitchBack);
                    yield return null;
                }
                else Check(false, "open flat spot found for the wolf hunt check");
            }

            // Basements and bunkers: both dig a 4 x 4 m room 3 m under the ground, with a real hole in the terrain mesh.
            Vector3 spotA = Vector3.zero, spotB = Vector3.zero, spotC = Vector3.zero, spotP = Vector3.zero, spotQ = Vector3.zero;
            bool haveA = false, haveB = false, haveC = false, havePQ = false;
            var digCells = new List<Vector3>();
            for (int gx = -32; gx <= 32; gx += 4) for (int gz = -64; gz <= -44; gz += 4)
            {
                if (gx >= -12 && gx <= 0) continue;               // keep the base camp area clear (cell centres are multiples of 4)
                float g = WorldBuilder.HeightAt(gx, gz); if (g < WorldBuilder.WaterLevel + 1f) continue;
                var c = new Vector3(gx, g + 0.02f, gz);
                if (!gm.Build.CanExcavate(c, out _)) continue;
                digCells.Add(c);
                if (!haveA) { spotA = c; haveA = true; }
                else if (!haveB && Mathf.Abs(gx - spotA.x) + Mathf.Abs(gz - spotA.z) >= 12f) { spotB = c; haveB = true; }
                else if (!haveC && haveB && Mathf.Abs(gx - spotA.x) + Mathf.Abs(gz - spotA.z) >= 8f && Mathf.Abs(gx - spotB.x) + Mathf.Abs(gz - spotB.z) >= 8f) { spotC = c; haveC = true; }
            }
            // A pair of free cells next to each other (4 m apart), clear of A, B and C, for the connected dig layout check.
            for (int i = 0; i < digCells.Count && !havePQ; i++)
            {
                Vector3 c = digCells[i];
                if (haveA && Mathf.Abs(c.x - spotA.x) + Mathf.Abs(c.z - spotA.z) < 12f) continue;
                if (haveB && Mathf.Abs(c.x - spotB.x) + Mathf.Abs(c.z - spotB.z) < 12f) continue;
                if (haveC && Mathf.Abs(c.x - spotC.x) + Mathf.Abs(c.z - spotC.z) < 12f) continue;
                for (int j = 0; j < digCells.Count; j++)
                    if (Mathf.Abs(digCells[j].x - (c.x + 4f)) < 0.1f && Mathf.Abs(digCells[j].z - c.z) < 0.1f) { spotP = c; spotQ = digCells[j]; havePQ = true; break; }
            }
            Log("CELLARS spots=" + haveA + "/" + haveB + "/" + haveC + "/" + havePQ + " A=" + spotA.ToString("0.0") + " B=" + spotB.ToString("0.0") + " C=" + spotC.ToString("0.0") + " P=" + spotP.ToString("0.0") + " Q=" + spotQ.ToString("0.0"));
            BuildingPiece? cellar = null, bunker = null;
            if (haveA)
            {
                var floorDef0 = PlaceableCatalog.Get("basement");
                bld.CancelPlacement(true);
                bld.BeginPlacement(floorDef0);
                bool aimed = false;
                for (int a = 0; a < 4 && !aimed; a++)
                {
                    Vector3 off = Quaternion.Euler(0f, 45f + a * 90f, 0f) * new Vector3(0f, 0f, 4.6f);
                    Vector3 st = spotA + off; st.y = WorldBuilder.HeightAt(st.x, st.z) + 0.2f;
                    Stand(st, new Vector3(spotA.x, WorldBuilder.HeightAt(spotA.x, spotA.z), spotA.z));
                    yield return null;
                    CallPrivate(bld, "UpdateGhostPose");
                    aimed = bld.GhostHasSurface && Mathf.Abs(bld.GhostPosition.x - spotA.x) < 0.01f && Mathf.Abs(bld.GhostPosition.z - spotA.z) < 0.01f;
                }
                Vector3 gp = bld.GhostPosition;
                Log("CELLARGHOST surf=" + bld.GhostHasSurface + " valid=" + bld.GhostValid + " pos=" + gp.ToString("0.000") + " reason=\"" + bld.GhostReason + "\"");
                Check(bld.GhostHasSurface && bld.GhostValid && Mathf.Abs(gp.x - spotA.x) < 0.01f && Mathf.Abs(gp.z - spotA.z) < 0.01f,
                    "basement ghost snaps to the 4 m cell centre on open flat ground: pos " + gp.ToString("0.00") + " expected " + spotA.ToString("0.00") + " (" + bld.GhostReason + ")");
                int dyn0 = gm.Build.DynamicPieces.Count;
                if (bld.GhostValid) CallPrivate(bld, "TryPlaceGhost");
                yield return null;
                cellar = gm.Build.DynamicPieces.Count > dyn0 ? gm.Build.DynamicPieces[gm.Build.DynamicPieces.Count - 1] : null;
                bld.CancelPlacement(true);
                bool fellIn = cellar != null && Physics.Raycast(new Vector3(spotA.x, spotA.y + 3f, spotA.z), Vector3.down, out _, 30f, Layers.GroundBit, QueryTriggerInteraction.Ignore);
                bool groundNear = Physics.Raycast(new Vector3(spotA.x + 4f, spotA.y + 6f, spotA.z), Vector3.down, out RaycastHit nearHit, 20f, Layers.GroundBit, QueryTriggerInteraction.Ignore);
                Log("CELLAR placed=" + (cellar != null) + " pits=" + gm.World.ExcavationCount + " floorTop=" + (cellar != null ? cellar.FloorTopY.ToString("0.00") : "-") + " groundFell=" + fellIn + " near=" + (groundNear ? nearHit.collider.name : "-"));
                Check(cellar != null && cellar.Def.Id == "basement" && gm.World.ExcavationCount == 1 && Mathf.Abs(cellar.FloorTopY - (cellar.transform.position.y - 2.95f)) < 0.02f,
                    "basement is placed with a floor 2.95 m under the rim: pits " + gm.World.ExcavationCount + " floor " + (cellar != null ? cellar.FloorTopY.ToString("0.00") : "-"));
                Check(cellar != null && !fellIn && groundNear && nearHit.collider.gameObject.name == "GroundMesh", "the terrain has a real 4 x 4 m hole under the basement, and ground remains beside it");
                if (cellar != null)
                {
                    Vector3 cp = cellar.transform.position;
                    // The room floor is solid, and the player climbs the inside stairs from the floor back up to ground level.
                    p.Teleport(new Vector3(cp.x + 0.45f, cellar.FloorTopY + 0.08f, cp.z + 0.3f), 0f, 0f);
                    yield return null;
                    for (int i = 0; i < 6; i++) p.CC.Move(new Vector3(0f, -0.05f, 0f));
                    float standY = p.transform.position.y;
                    Check(Mathf.Abs(standY - cellar.FloorTopY) < 0.06f, "player stands on the basement floor 2.95 m under the rim: feet y " + standY.ToString("0.00") + " expected " + cellar.FloorTopY.ToString("0.00"));
                    p.Teleport(new Vector3(cp.x - 1.17f, cellar.FloorTopY + 0.05f, cp.z - 1.36f), 0f, 0f);
                    yield return null;
                    for (int i = 0; i < 46; i++) p.CC.Move(new Vector3(0f, -0.03f, 0.06f));
                    float feetY = p.transform.position.y;
                    Log("CELLARWALK feet=" + p.transform.position.ToString("0.00") + " landing=" + (cp.y - 0.06f).ToString("0.00"));
                    Check(Mathf.Abs(feetY - (cp.y - 0.06f)) < 0.2f, "player climbs the inside stairs from the basement floor back up to the ground-level landing: feet y " + feetY.ToString("0.00") + " expected " + (cp.y - 0.06f).ToString("0.00"));
                    // Furniture ghost works on the basement floor.
                    var stoolDef = PlaceableCatalog.Get("stool");
                    bld.CancelPlacement(true);
                    bld.BeginPlacement(stoolDef);
                    Stand(new Vector3(cp.x - 1.0f, cp.y - 0.06f + 0.12f, cp.z + 1.25f), new Vector3(cp.x + 0.5f, cellar.FloorTopY, cp.z + 0.2f));
                    yield return null;
                    CallPrivate(bld, "UpdateGhostPose");
                    Log("CELLARFURN surf=" + bld.GhostHasSurface + " valid=" + bld.GhostValid + " pos=" + bld.GhostPosition.ToString("0.00") + " reason=\"" + bld.GhostReason + "\"");
                    Check(bld.GhostHasSurface && bld.GhostValid && Mathf.Abs(bld.GhostPosition.y - (cellar.FloorTopY + 0.004f)) < 0.05f,
                        "furniture can be placed on the basement floor: ghost y " + bld.GhostPosition.y.ToString("0.00") + " expected " + (cellar.FloorTopY + 0.004f).ToString("0.00") + " (" + bld.GhostReason + ")");
                    bld.CancelPlacement(true);
                }
            }
            // Views of the open basement and its inside.
            if (cellar != null)
            {
                Vector3 cp = cellar.transform.position;
                Stand(new Vector3(cp.x + 2.7f, WorldBuilder.HeightAt(cp.x + 2.7f, cp.z + 2.7f) + 0.25f, cp.z + 2.7f), new Vector3(cp.x - 0.7f, cp.y - 1.5f, cp.z - 0.4f));
                yield return new WaitForSecondsRealtime(0.7f);
                yield return Shot("30_basement.png");
                p.Teleport(new Vector3(cp.x + 0.45f, cellar.FloorTopY + 0.06f, cp.z + 1.15f), 200f, 4f);
                yield return new WaitForSecondsRealtime(0.7f);
                yield return Shot("30b_basement_interior.png");
            }
            // Bunker at spot B: concrete roof flush with the ground, opening over the stairs, sandbags, vents and periscope.
            if (haveB)
            {
                float g = -999f;
                for (int sx = -1; sx <= 1; sx++) for (int sz = -1; sz <= 1; sz++) g = Mathf.Max(g, WorldBuilder.HeightAt(spotB.x + sx * 2f, spotB.z + sz * 2f));
                var bGo = gm.Build.PlaceDirect("bunker", new Vector3(spotB.x, g + 0.02f, spotB.z), 0f, false, 0, false);
                yield return null;
                bunker = bGo != null ? bGo.GetComponent<BuildingPiece>() : null;
                bool roofOk = false; float roofY = 0f, ceilY = 0f, roofX0 = 0f, roofX1 = 0f;
                if (bunker != null)
                {
                    Vector3 bp = bunker.transform.position;
                    Physics.SyncTransforms();
                    BoxCollider? roofCol = null; string colNames = "";
                    foreach (var bc in bunker.GetComponentsInChildren<BoxCollider>())
                    {
                        colNames += bc.name + ":" + bc.gameObject.layer + " ";
                        if (bc.name == "RoofMain") roofCol = bc;
                    }
                    if (roofCol != null)
                    {
                        Bounds rb = roofCol.bounds;
                        roofY = rb.max.y - bp.y; ceilY = rb.min.y - bp.y; roofX0 = rb.min.x - bp.x; roofX1 = rb.max.x - bp.x;
                        roofOk = Mathf.Abs(roofY - 0.02f) < 0.05f && Mathf.Abs(ceilY + 0.26f) < 0.05f && roofX0 <= 0.1f && roofX1 >= 1.9f && rb.min.z <= bp.z + 0.1f && rb.max.z >= bp.z - 0.6f;
                    }
                    bool holeB = !Physics.Raycast(new Vector3(spotB.x, bp.y + 3f, spotB.z), Vector3.down, out _, 30f, Layers.GroundBit, QueryTriggerInteraction.Ignore);
                    Log("BUNKER placed=True pits=" + gm.World.ExcavationCount + " roofY=" + roofY.ToString("0.00") + " ceilY=" + ceilY.ToString("0.00") + " roofX=" + roofX0.ToString("0.0") + ".." + roofX1.ToString("0.0") + " hole=" + holeB + " cols=" + colNames);
                    Check(gm.World.ExcavationCount == 2 && roofOk && holeB,
                        "bunker has a concrete roof flush with the ground and a ceiling inside over the floor, dug into a real hole: pits " + gm.World.ExcavationCount + " roof +" + roofY.ToString("0.00") + " ceiling " + ceilY.ToString("0.00") + " hole=" + holeB);
                    // The bunker floor is solid, and its inside stairs run from the floor up to the landing at ground level.
                    p.Teleport(new Vector3(bp.x + 0.45f, bunker.FloorTopY + 0.08f, bp.z + 0.3f), 0f, 0f);
                    yield return null;
                    for (int i = 0; i < 6; i++) p.CC.Move(new Vector3(0f, -0.05f, 0f));
                    float bFeet = p.transform.position.y;
                    Check(Mathf.Abs(bFeet - bunker.FloorTopY) < 0.06f, "player stands on the bunker floor 2.95 m under the roof: feet y " + bFeet.ToString("0.00") + " expected " + bunker.FloorTopY.ToString("0.00"));
                    int nSteps = 0; float lowTop = 999f, highTop = -999f, landTop = -999f;
                    foreach (var bc in bunker.GetComponentsInChildren<BoxCollider>())
                    {
                        if (bc.name == "Landing") { landTop = bc.bounds.max.y - bp.y; continue; }
                        if (bc.gameObject.layer != Layers.Placed || bc.name != "Step") continue;
                        nSteps++; float tp = bc.bounds.max.y - bp.y; lowTop = Mathf.Min(lowTop, tp); highTop = Mathf.Max(highTop, tp);
                    }
                    Log("BUNKERSTEPS n=" + nSteps + " low=" + lowTop.ToString("0.00") + " high=" + highTop.ToString("0.00") + " land=" + landTop.ToString("0.00") + " floor=" + (bunker.FloorTopY - bp.y).ToString("0.00"));
                    Check(nSteps == 10 && Mathf.Abs(lowTop - (bunker.FloorTopY - bp.y)) < 0.05f && Mathf.Abs(highTop - (landTop - 0.29f)) < 0.05f && Mathf.Abs(landTop + 0.06f) < 0.05f,
                        "bunker stairs: 10 step colliders from its floor (top " + lowTop.ToString("0.00") + ") up to the landing at ground level (" + landTop.ToString("0.00") + ")");
                }
                else Check(false, "bunker placed at the second cell");
            }
            if (bunker != null)
            {
                Vector3 bp = bunker.transform.position;
                Stand(new Vector3(bp.x + 3.4f, WorldBuilder.HeightAt(bp.x + 3.4f, bp.z + 3.4f) + 0.25f, bp.z + 3.4f), new Vector3(bp.x, bp.y + 0.25f, bp.z));
                yield return new WaitForSecondsRealtime(0.7f);
                yield return Shot("30c_bunker.png");
                p.Teleport(new Vector3(bp.x + 0.55f, bunker.FloorTopY + 0.06f, bp.z + 0.95f), 205f, 6f);
                yield return new WaitForSecondsRealtime(0.7f);
                yield return Shot("30d_bunker_interior.png");
            }
            // Removing a dug-out room fills the hole again: a throwaway basement on cell C is dug, then removed with [X]'s code path.
            if (haveC)
            {
                float g = -999f;
                for (int sx = -1; sx <= 1; sx++) for (int sz = -1; sz <= 1; sz++) g = Mathf.Max(g, WorldBuilder.HeightAt(spotC.x + sx * 2f, spotC.z + sz * 2f));
                int pits0 = gm.World.ExcavationCount;
                var cGo = gm.Build.PlaceDirect("basement", new Vector3(spotC.x, g + 0.02f, spotC.z), 0f, false, 0, false);
                yield return null;
                bool dugC = cGo != null && gm.World.ExcavationCount == pits0 + 1 && !Physics.Raycast(new Vector3(spotC.x, g + 6f, spotC.z), Vector3.down, out _, 30f, Layers.GroundBit, QueryTriggerInteraction.Ignore);
                int pitsDug = gm.World.ExcavationCount;
                if (cGo != null) gm.Build.RemovePiece(cGo.GetComponent<BuildingPiece>(), 1f);
                yield return null;
                bool refilled = gm.World.ExcavationCount == pits0 && Physics.Raycast(new Vector3(spotC.x, g + 6f, spotC.z), Vector3.down, out RaycastHit fh, 30f, Layers.GroundBit, QueryTriggerInteraction.Ignore) && fh.collider.gameObject.name == "GroundMesh";
                Log("CELLARFILL pitsDug=" + pitsDug + " now=" + gm.World.ExcavationCount + " refilled=" + refilled);
                Check(dugC && refilled, "removing a basement fills its pit back in with ground: dug " + pitsDug + " pits, now " + gm.World.ExcavationCount + ", ground back=" + refilled);
            }

            // Free dig layouts: a second room dug next to the basement opens the shared wall and has no stairs of its own.
            // A room aimed at the floor of a finished room goes one level deeper: the floor above gets a stairwell hole
            // over the lower stairs, and the upper room moves its own stairs to the other strip.
            if (havePQ)
            {
                float gP = -999f, gQ = -999f;
                for (int sx = -1; sx <= 1; sx++) for (int sz = -1; sz <= 1; sz++) { gP = Mathf.Max(gP, WorldBuilder.HeightAt(spotP.x + sx * 2f, spotP.z + sz * 2f)); gQ = Mathf.Max(gQ, WorldBuilder.HeightAt(spotQ.x + sx * 2f, spotQ.z + sz * 2f)); }
                int pitsMulti0 = gm.World.ExcavationCount;
                var pGo = gm.Build.PlaceDirect("basement", new Vector3(spotP.x, gP + 0.02f, spotP.z), 0f, false, 0, false);
                yield return null;
                var qGo = gm.Build.PlaceDirect("basement", new Vector3(spotQ.x, gQ + 0.02f, spotQ.z), 0f, false, 0, false);
                yield return null;
                var roomP = pGo != null ? pGo.GetComponent<BuildingPiece>() : null;
                var roomQ = qGo != null ? qGo.GetComponent<BuildingPiece>() : null;
                bool aligned = roomP != null && roomQ != null && Mathf.Abs(roomP.BaseY - roomQ.BaseY) < 0.05f;
                BuildingPiece? roomP2 = null; bool p2GhostOk = false; Vector3 p2Pos = Vector3.zero; string p2Reason = "-";
                if (roomP != null)
                {
                    // Aim at the floor of room P with a basement ghost: the ghost snaps to the room below, 2.95 m deeper.
                    var digDef = PlaceableCatalog.Get("basement");
                    bld.CancelPlacement(true);
                    bld.BeginPlacement(digDef);
                    Vector3 pp0 = roomP.transform.position;
                    Stand(new Vector3(pp0.x + 0.6f, roomP.FloorTopY + 0.06f, pp0.z + 0.9f), new Vector3(pp0.x - 0.2f, roomP.FloorTopY, pp0.z + 0.3f));
                    yield return null;
                    CallPrivate(bld, "UpdateGhostPose");
                    p2Pos = bld.GhostPosition; p2Reason = bld.GhostReason;
                    p2GhostOk = bld.GhostHasSurface && bld.GhostValid && Mathf.Abs(p2Pos.x - pp0.x) < 0.01f && Mathf.Abs(p2Pos.z - pp0.z) < 0.01f && Mathf.Abs(p2Pos.y - (roomP.FloorTopY + 0.002f)) < 0.02f;
                    if (bld.GhostValid) CallPrivate(bld, "TryPlaceGhost");
                    yield return null;
                    for (int i = 0; i < gm.Build.DynamicPieces.Count; i++)
                    {
                        var pc = gm.Build.DynamicPieces[i];
                        if (pc != null && pc.Def.Excavation > 0f && Mathf.Abs(pc.transform.position.x - pp0.x) < 0.5f && Mathf.Abs(pc.transform.position.z - pp0.z) < 0.5f && Mathf.Abs(pc.transform.position.y - roomP.FloorTopY) < 0.5f) roomP2 = pc;
                    }
                    bld.CancelPlacement(true);
                    yield return null;
                }
                int wallXP = 0, wallXQ = 0, stepsP = 0, stepsQ = 0, stepsP2 = 0; bool holeInP = false, westWallP = false, eastWallQ = false, eastStepsP = false;
                if (roomP != null)
                {
                    Vector3 pp0 = roomP.transform.position;
                    foreach (var bc in roomP.GetComponentsInChildren<BoxCollider>())
                    {
                        if (bc.name == "WallX" && bc.gameObject.layer == Layers.Structure) { wallXP++; if (bc.bounds.center.x < pp0.x - 1f) westWallP = true; }
                        if (bc.name == "Step" && bc.gameObject.layer == Layers.Placed) stepsP++;
                        if (bc.name == "Step" && bc.gameObject.layer == Layers.Placed && bc.bounds.center.x > pp0.x + 0.3f) eastStepsP = true;   // P's own stairs now on the east strip
                    }
                    bool floorOverWest = false, floorOverEast = false;
                    foreach (var bc in roomP.GetComponentsInChildren<BoxCollider>())
                    {
                        if (bc.name != "Floor" || bc.gameObject.layer != Layers.Structure) continue;
                        if (bc.bounds.Contains(new Vector3(pp0.x - 1.17f, roomP.FloorTopY - 0.05f, pp0.z + 0.4f))) floorOverWest = true;
                        if (bc.bounds.Contains(new Vector3(pp0.x + 0.5f, roomP.FloorTopY - 0.05f, pp0.z + 0.4f))) floorOverEast = true;
                    }
                    holeInP = !floorOverWest && floorOverEast;
                }
                if (roomQ != null)
                {
                    Vector3 qp0 = roomQ.transform.position;
                    foreach (var bc in roomQ.GetComponentsInChildren<BoxCollider>())
                    {
                        if (bc.name == "WallX" && bc.gameObject.layer == Layers.Structure) { wallXQ++; if (bc.bounds.center.x > qp0.x + 1f) eastWallQ = true; }
                        if (bc.name == "Step" && bc.gameObject.layer == Layers.Placed) stepsQ++;
                    }
                }
                if (roomP2 != null) foreach (var bc in roomP2.GetComponentsInChildren<BoxCollider>()) if (bc.name == "Step" && bc.gameObject.layer == Layers.Placed) stepsP2++;
                Log("DIGLAYOUT placed=" + (roomP != null) + "/" + (roomQ != null) + "/" + (roomP2 != null) + " aligned=" + aligned + " pits=" + gm.World.ExcavationCount
                    + " openPE=" + (roomP != null && roomP.UnderOpenE) + " openQW=" + (roomQ != null && roomQ.UnderOpenW) + " stairsP=" + (roomP != null && roomP.UnderStairs) + " stairsQ=" + (roomQ != null && roomQ.UnderStairs)
                    + " wallsP=" + wallXP + " wallsQ=" + wallXQ + " westP=" + westWallP + " eastQ=" + eastWallQ + " eastStepsP=" + eastStepsP + " steps=" + stepsP + "/" + stepsQ + "/" + stepsP2
                    + " holeP=" + (roomP != null ? roomP.UnderHole : 9) + " eastP=" + (roomP != null && roomP.UnderStairsEast) + " floorHole=" + holeInP
                    + " ghostP2=" + p2GhostOk + " p2pos=" + p2Pos.ToString("0.00") + " reason=\"" + p2Reason + "\"");
                Check(aligned && roomP != null && roomQ != null && roomP.UnderOpenE && roomQ.UnderOpenW && roomP.UnderStairs && !roomQ.UnderStairs
                    && stepsP == 10 && stepsQ == 0 && wallXP == 1 && wallXQ == 1 && westWallP && eastWallQ && eastStepsP,
                    "two rooms dug side by side open the shared wall and share one staircase: open P->E " + (roomP != null && roomP.UnderOpenE) + " Q->W " + (roomQ != null && roomQ.UnderOpenW)
                    + ", stairs " + (roomP != null && roomP.UnderStairs) + "/" + (roomQ != null && roomQ.UnderStairs) + ", wall colliders " + wallXP + "/" + wallXQ + " (west " + westWallP + ", east " + eastWallQ + ")"
                    + ", own stairs east " + eastStepsP + ", steps " + stepsP + "/" + stepsQ + ", aligned " + aligned);
                Check(p2GhostOk && roomP2 != null && roomP != null && roomQ != null && Mathf.Abs(roomP2.BaseY - (roomP.FloorTopY + 0.002f)) < 0.02f
                    && Mathf.Abs(roomP2.FloorTopY - (roomP.FloorTopY - 2.95f)) < 0.05f && roomP.UnderHole == -1 && roomP.UnderStairsEast && roomP.UnderTop && !roomP2.UnderTop
                    && roomP.transform.Find("RimZ") != null && roomP2.transform.Find("RimZ") == null
                    && stepsP2 == 10 && holeInP && gm.World.ExcavationCount == pitsMulti0 + 3,
                    "a room dug under a room adds a lower level: ghost " + p2GhostOk + " base " + (roomP2 != null && roomP != null ? (roomP2.BaseY - roomP.FloorTopY).ToString("0.00") : "-")
                    + ", floor hole in the room above " + holeInP + " (" + (roomP != null ? roomP.UnderHole : 9) + "), stairs of the room above moved east " + (roomP != null && roomP.UnderStairsEast)
                    + ", top " + (roomP != null && roomP.UnderTop) + "/" + (roomP2 != null && roomP2.UnderTop) + ", lower steps " + stepsP2 + ", pits " + gm.World.ExcavationCount + " reason=\"" + p2Reason + "\"");
                // The player stands on the lower floor and climbs the lower stairs up to the floor level of the room above.
                if (roomP2 != null)
                {
                    Vector3 p2 = roomP2.transform.position;
                    p.Teleport(new Vector3(p2.x - 1.17f, roomP2.FloorTopY + 0.05f, p2.z - 1.36f), 0f, 0f);
                    yield return null;
                    for (int i = 0; i < 46; i++) p.CC.Move(new Vector3(0f, -0.03f, 0.06f));
                    float lowFeet = p.transform.position.y;
                    Log("DIGWALK feet=" + p.transform.position.ToString("0.00") + " landing=" + (p2.y - 0.06f).ToString("0.00"));
                    Check(Mathf.Abs(lowFeet - (p2.y - 0.06f)) < 0.2f, "player climbs the lower stairs from the deeper floor up to the level of the room above: feet y " + lowFeet.ToString("0.00") + " expected " + (p2.y - 0.06f).ToString("0.00"));
                }
                yield return new WaitForSecondsRealtime(0.5f);
                if (roomP != null && roomQ != null)
                {
                    Vector3 cp = roomP.transform.position, mid = new Vector3(cp.x + 2f, cp.y, cp.z);
                    Stand(new Vector3(mid.x - 0.8f, WorldBuilder.HeightAt(mid.x - 0.8f, mid.z + 5.2f) + 0.25f, mid.z + 5.2f), new Vector3(mid.x + 0.6f, cp.y - 2.0f, mid.z + 0.4f));
                    yield return new WaitForSecondsRealtime(0.7f);
                    yield return Shot("30e_dig_layout.png");
                }
                if (roomP2 != null)
                {
                    Vector3 p2 = roomP2.transform.position;
                    p.Teleport(new Vector3(p2.x + 0.45f, roomP2.FloorTopY + 0.06f, p2.z - 1.25f), 330f, -6f);
                    yield return new WaitForSecondsRealtime(0.7f);
                    yield return Shot("30f_dig_lower_level.png");
                }
                // Take the test rooms out again, so the save check later still sees only the basement and the bunker.
                bool hadRooms = roomP != null && roomQ != null && roomP2 != null;
                if (roomP2 != null) gm.Build.RemovePiece(roomP2, 1f);
                yield return null;
                if (roomQ != null) gm.Build.RemovePiece(roomQ, 1f);
                yield return null;
                if (roomP != null) gm.Build.RemovePiece(roomP, 1f);
                yield return null;
                bool refilledPQ = true;
                if (roomP != null && roomQ != null)
                {
                    foreach (var c in new[] { spotP, spotQ })
                    {
                        if (Physics.Raycast(new Vector3(c.x, c.y + 6f, c.z), Vector3.down, out RaycastHit rh, 30f, Layers.GroundBit, QueryTriggerInteraction.Ignore) && rh.collider.gameObject.name == "GroundMesh") { }
                        else refilledPQ = false;
                    }
                }
                Log("DIGLAYOUTCLEAN pits=" + gm.World.ExcavationCount + " expected=" + pitsMulti0 + " refilled=" + refilledPQ);
                Check(hadRooms && gm.World.ExcavationCount == pitsMulti0 && refilledPQ, "removing the joined rooms fills their pits back in: pits " + gm.World.ExcavationCount + " expected " + pitsMulti0 + " ground back=" + refilledPQ);
            }

            // Wall styles: every painted, plaster, brick, log, stone and wallpaper wall builds, shows on the 4 x 3 m grid and breaks in three hits.
            Safe(() =>
            {
                var ids = new[] { "wall_plaster", "wall_blue", "wall_sage", "wall_terracotta", "wall_log", "wall_brick", "wall_stone", "wall_wallpaper" };
                int okStyles = 0; var fails = new List<string>();
                for (int i = 0; i < ids.Length; i++)
                {
                    float x = 40f + i * 6f, z = -49f, gy = WorldBuilder.HeightAt(x, z);
                    var fGo = gm.Build.PlaceDirect("foundation", new Vector3(x, gy + 0.05f, z), 0f, false, 0, false);
                    var wGo = gm.Build.PlaceDirect(ids[i], new Vector3(x, gy + 0.05f, z - 2f), 0f, false, 0, true);
                    var bp = wGo != null ? wGo.GetComponent<BuildingPiece>() : null;
                    if (bp == null) { fails.Add(ids[i] + ": no wall placed (foundation " + (fGo != null) + ")"); }
                    else
                    {
                        int rends = 0; bool any = false, colOk = false;
                        Bounds bb = new Bounds(wGo.transform.position, Vector3.zero);
                        foreach (var r in wGo.GetComponentsInChildren<Renderer>(true)) { if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue; rends++; if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds); }
                        foreach (var c in wGo.GetComponentsInChildren<Collider>(true)) if (c != null && c.enabled && c.gameObject.layer == Layers.Structure) colOk = true;
                        float top = any ? bb.max.y - wGo.transform.position.y : 0f, bottom = any ? bb.min.y - wGo.transform.position.y : 0f;
                        if (rends >= 4 && colOk && top > 2.6f && top < 3.3f && bottom > -0.35f && bottom < 0.35f) okStyles++;
                        else fails.Add(ids[i] + ": rends=" + rends + " col=" + colOk + " top=" + top.ToString("0.00") + " bottom=" + bottom.ToString("0.00"));
                        if (i == 5)
                        {
                            // Break test: three hits break a building piece apart and leave debris.
                            int debris0 = DebrisFx.Spawned;
                            bool h1 = gm.Build.DamagePiece(bp, 1f, bp.transform.position + Vector3.right);
                            bool h2 = gm.Build.DamagePiece(bp, 1f, bp.transform.position + Vector3.right);
                            int left = Mathf.RoundToInt(bp.Health);
                            bool h3 = gm.Build.DamagePiece(bp, 1f, bp.transform.position + Vector3.right);
                            bool listed = false;
                            for (int k = 0; k < gm.Build.DynamicPieces.Count; k++) if (gm.Build.DynamicPieces[k] == bp) listed = true;
                            Check(left == 1 && !h1 && !h2 && h3 && bp.Broken && !listed && DebrisFx.Spawned > debris0,
                                "a building piece breaks in 3 hits: health after 2 hits " + left + ", breaks on hit 3=" + h3 + ", broken=" + bp.Broken + ", debris " + (DebrisFx.Spawned - debris0));
                        }
                    }
                    if (fGo != null) gm.Build.RemovePiece(fGo.GetComponent<BuildingPiece>(), 1f);
                }
                Check(okStyles == ids.Length && fails.Count == 0, "wall styles build and show on the 4 x 3 m wall grid (" + okStyles + "/" + ids.Length + ")" + (fails.Count > 0 ? ": " + string.Join("; ", fails) : ""));
            }, "wall style checks");
            yield return new WaitForSecondsRealtime(0.4f);
            Stand(new Vector3(55f, WorldBuilder.HeightAt(55f, -57.5f) + 0.15f, -57.5f), new Vector3(55f, WorldBuilder.HeightAt(55f, -49f) + 1.9f, -51f));
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("29_wall_styles.png");

            // Interior designs in a small room setting, for screenshot 29b_interior_designs.png.
            Safe(() =>
            {
                float ix = 47.4f, iz = -64f;
                float G(float x, float z) => WorldBuilder.HeightAt(x, z) + 0.02f;
                bool all = gm.Build.PlaceDirect("rug", new Vector3(ix, G(ix, iz), iz), 0f, false, 0, true) != null
                    && gm.Build.PlaceDirect("runner_rug", new Vector3(ix + 2.0f, G(ix + 2f, iz), iz), 0f, false, 0, true) != null
                    && gm.Build.PlaceDirect("vase", new Vector3(ix + 2.85f, G(ix + 2.85f, iz - 0.2f), iz - 0.2f), 0f, false, 0, true) != null
                    && gm.Build.PlaceDirect("potted_palm", new Vector3(ix + 3.7f, G(ix + 3.7f, iz - 0.5f), iz - 0.5f), 0f, false, 0, true) != null
                    && gm.Build.PlaceDirect("firewood_rack", new Vector3(ix + 4.9f, G(ix + 4.9f, iz - 0.6f), iz - 0.6f), 0f, false, 0, true) != null
                    && gm.Build.PlaceDirect("screen_divider", new Vector3(ix + 6.3f, G(ix + 6.3f, iz - 0.6f), iz - 0.6f), 0f, false, 0, true) != null
                    && gm.Build.PlaceDirect("standing_mirror", new Vector3(ix + 7.6f, G(ix + 7.6f, iz - 0.6f), iz - 0.6f), 0f, false, 0, true) != null;
                Check(all, "interior designs place on the ground: rug, runner rug, vase, potted palm, firewood stack, folding screen and standing mirror");
            }, "interior design check");
            yield return new WaitForSecondsRealtime(0.4f);
            Stand(new Vector3(51.5f, WorldBuilder.HeightAt(51.5f, -59.5f) + 0.15f, -59.5f), new Vector3(51.5f, WorldBuilder.HeightAt(51.5f, -64f) + 1.0f, -64.5f));
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("29b_interior_designs.png");

            // Village and camp buildings break too: hit a hamlet wall three times and it goes down, leaves debris and stays broken in the save.
            Safe(() =>
            {
                BuildingPiece pick = null;
                foreach (var pc in gm.World.StaticPieces)
                {
                    if (pc == null || pc.Broken || pc.PieceType != BuildPieceType.Wall) continue;
                    Vector3 q = pc.transform.position;
                    if (q.x < 24f || q.z < 18f) continue;                            // the hamlet only
                    if (q.y - WorldBuilder.HeightAt(q.x, q.z) > 3.4f) continue;      // ground story only
                    if (pick == null || q.y < pick.transform.position.y) pick = pc;
                }
                if (pick == null) { Check(false, "a village wall found for the break test"); return; }
                brokenStaticForSave = new StructureRecord { def = pick.Def.Id, pos = pick.transform.position };
                int debris0 = DebrisFx.Spawned;
                bool h1 = gm.Build.DamagePiece(pick, 1f, pick.transform.position + Vector3.right);
                bool h2 = gm.Build.DamagePiece(pick, 1f, pick.transform.position + Vector3.right);
                float left = pick.Health;
                bool h3 = gm.Build.DamagePiece(pick, 1f, pick.transform.position + Vector3.right);
                Check(!h1 && !h2 && h3 && Mathf.Abs(left - 1f) < 0.01f && pick.Broken && !pick.gameObject.activeSelf && DebrisFx.Spawned > debris0,
                    "a village wall breaks in 3 hits and goes down: " + pick.Def.Name + ", health after 2 hits " + left.ToString("0") + ", breaks on hit 3=" + h3 + ", hidden=" + !pick.gameObject.activeSelf + ", debris " + (DebrisFx.Spawned - debris0));
            }, "village wall break check");
        }

        static void attackCooldownReset(PlayerController p)
        {
            var f = typeof(PlayerController).GetField("attackCooldown", BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null) f.SetValue(p, 0f);
        }

        void CatalogSweepChecks()
        {
            var inv = gm.Inventory; var b = gm.Build;
            inv.Add(ItemId.Wood, 400); inv.Add(ItemId.Stone, 200); inv.Add(ItemId.Scrap, 300); inv.Add(ItemId.Cloth, 200); inv.Add(ItemId.Electronics, 200); inv.Add(ItemId.Fiber, 100);
            var fails = new List<string>();
            int tried = 0, ok = 0, idx = 0;
            foreach (var def in PlaceableCatalog.All)
            {
                if (def.IsStructural || def.IsVehicle || def.WallMount) continue;   // wall items are checked on a wall below
                tried++;
                float x = -70f + (idx % 8) * 4f, z = -70f - (idx / 8) * 4.5f;
                idx++;
                float gy = WorldBuilder.HeightAt(x, z);
                Stand(new Vector3(x, WorldBuilder.HeightAt(x, z + 3.4f) + 0.2f, z + 3.4f), new Vector3(x, gy, z));
                b.CancelPlacement(true);
                b.BeginPlacement(def);
                CallPrivate(b, "UpdateGhostPose");
                if (!b.GhostHasSurface || !b.GhostValid) { fails.Add(def.Id + ": ghost " + (b.GhostHasSurface ? b.GhostReason : "no surface")); b.CancelPlacement(true); continue; }
                int n0 = gm.PlacedObjects.Count;
                CallPrivate(b, "TryPlaceGhost");
                var obj = gm.PlacedObjects.Count > n0 ? gm.PlacedObjects[gm.PlacedObjects.Count - 1] : null;
                if (obj == null || obj.Def.Id != def.Id) { fails.Add(def.Id + ": click placed nothing"); b.CancelPlacement(true); continue; }
                bool any = false; Bounds bb = new Bounds(obj.transform.position, Vector3.zero);
                foreach (var r in obj.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || !r.gameObject.activeSelf) continue;
                    if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds);
                }
                float top = any ? bb.max.y - obj.transform.position.y : -99f;
                float bottom = any ? bb.min.y - obj.transform.position.y : 99f;
                float size = any ? Mathf.Max(bb.size.x, Mathf.Max(bb.size.y, bb.size.z)) : 0f;
                if (!any || size < 0.03f)
                {
                    int totalR = 0, activeR = 0;
                    foreach (var r in obj.GetComponentsInChildren<Renderer>(true)) { totalR++; if (r != null && r.enabled && r.gameObject.activeInHierarchy) activeR++; }
                    Transform? model = obj.transform.childCount > 0 ? obj.transform.GetChild(0) : null;
                    fails.Add(def.Id + ": no visible mesh (rends=" + activeR + "/" + totalR + " children=" + obj.transform.childCount
                        + " model=" + (model != null ? model.name + " scale=" + model.localScale.ToString("0.0000") + " pos=" + model.localPosition.ToString("0.00") : "-")
                        + " size=" + size.ToString("0.000") + " at " + obj.transform.position.ToString("0.0") + ")");
                }
                else if (top < def.Height * 0.55f || bottom < -0.06f) fails.Add(def.Id + ": model buried or too low: bottom=" + bottom.ToString("0.000") + " top=" + top.ToString("0.000") + " height=" + def.Height + " at " + obj.transform.position.ToString("0.00"));
                else ok++;
                b.CancelPlacement(true);
            }
            Log("CATALOG sweep tried=" + tried + " shown=" + ok + " failures=" + fails.Count + (fails.Count > 0 ? " -> " + string.Join(" | ", fails) : ""));
            Check(tried >= 25 && fails.Count == 0, "every catalog item shows a valid ghost and appears when placed (" + ok + "/" + tried + ")" + (fails.Count > 0 ? ": " + string.Join("; ", fails) : ""));

            // Wall-mounted items: every one hangs on a wall through the real ghost code.
            var wfails = new List<string>();
            float wy = WorldBuilder.HeightAt(-10f, -32f);
            float wallBaseY = wy + 0.45f;   // base of the ground-story walls of the camp lookout cabin
            int wtried = 0, wok = 0, wi = 0, wallTotal = 0;
            foreach (var def0 in PlaceableCatalog.All) if (def0.WallMount) wallTotal++;
            foreach (var def in PlaceableCatalog.All)
            {
                if (!def.WallMount) continue;
                wtried++;
                bool east = wi < 5;
                Vector3 aimPoint, standAt;
                if (east)
                {
                    float z = -34.5f + wi * 0.85f;
                    aimPoint = new Vector3(-10f, wy + 1.45f, z);
                    standAt = new Vector3(-8.9f, WorldBuilder.HeightAt(-8.9f, z) + 0.12f, z);
                }
                else
                {
                    // Spread the rest along the north wall of the cabin, inside its two corner posts.
                    int n = Mathf.Max(1, wallTotal - 5);
                    float x = n > 1 ? -16.8f + (wi - 5) * (5.6f / (n - 1)) : -13.5f;
                    aimPoint = new Vector3(x, wy + 1.45f, -30f);
                    standAt = new Vector3(x, WorldBuilder.HeightAt(x, -28.9f) + 0.12f, -28.9f);
                }
                wi++;
                Stand(standAt, aimPoint);
                b.CancelPlacement(true);
                b.BeginPlacement(def);
                CallPrivate(b, "UpdateGhostPose");
                float expectY = wallBaseY + def.MountY;
                float expectYaw = east ? 90f : 0f;
                Vector3 gpos = b.GhostPosition; float gyaw = b.GhostYaw;
                if (!b.GhostHasSurface || !b.GhostValid) { wfails.Add(def.Id + ": wall ghost " + (b.GhostHasSurface ? b.GhostReason : "no wall hit") + " pos=" + gpos.ToString("0.00") + " yaw=" + gyaw.ToString("0")); b.CancelPlacement(true); continue; }
                if (Mathf.Abs(gpos.y - expectY) > 0.03f) { wfails.Add(def.Id + ": ghost at y " + gpos.y.ToString("0.00") + " expected " + expectY.ToString("0.00")); b.CancelPlacement(true); continue; }
                if (Mathf.Abs(Mathf.DeltaAngle(gyaw, expectYaw)) > 0.6f) { wfails.Add(def.Id + ": ghost yaw " + gyaw.ToString("0.0") + " expected " + expectYaw); b.CancelPlacement(true); continue; }
                int n0 = gm.PlacedObjects.Count;
                CallPrivate(b, "TryPlaceGhost");
                var obj = gm.PlacedObjects.Count > n0 ? gm.PlacedObjects[gm.PlacedObjects.Count - 1] : null;
                if (obj == null || obj.Def.Id != def.Id) { wfails.Add(def.Id + ": wall click placed nothing"); b.CancelPlacement(true); continue; }
                bool any = false; Bounds bb = new Bounds(obj.transform.position, Vector3.zero);
                foreach (var r in obj.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || !r.gameObject.activeSelf) continue;
                    if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds);
                }
                float top = any ? bb.max.y - obj.transform.position.y : -99f;
                float bottom = any ? bb.min.y - obj.transform.position.y : 99f;
                if (!any || top < 0.04f) wfails.Add(def.Id + ": no visible wall model");
                else if (bottom < -0.06f) wfails.Add(def.Id + ": model hangs below its mount point: bottom=" + bottom.ToString("0.000"));
                else if (top > def.Height + 0.25f) wfails.Add(def.Id + ": model is too tall: top=" + top.ToString("0.000") + " height=" + def.Height);
                else wok++;
                b.CancelPlacement(true);
            }
            Log("WALLS tried=" + wtried + " hung=" + wok + " failures=" + wfails.Count + (wfails.Count > 0 ? " -> " + string.Join(" | ", wfails) : ""));
            Check(wtried >= 6 && wok == wtried, "every wall item hangs on a wall with the real ghost code (" + wok + "/" + wtried + ")" + (wfails.Count > 0 ? ": " + string.Join("; ", wfails) : ""));
        }

        /// <summary>Finds an open, flat, empty 4 m cell away from the dug-out rooms and the base camp (for the indoor stairs checks).</summary>
        bool FindFlatCell(out Vector3 centre, out float groundY)
        {
            for (int gx = -32; gx <= 46; gx += 4) for (int gz = -64; gz <= -44; gz += 4)
            {
                if (gx >= -16 && gx <= 8) continue;                        // base camp
                float h0 = WorldBuilder.HeightAt(gx, gz);
                if (h0 < WorldBuilder.WaterLevel + 1f) continue;
                if (GameManager.I != null && GameManager.I.World != null && (GameManager.I.World.HasExcavationNear(new Vector3(gx, 0f, gz), 6f) || GameManager.I.World.HasExcavationNear(new Vector3(gx, 0f, gz + 4f), 3f))) continue;
                bool flat = true;
                for (int sx = -1; sx <= 1 && flat; sx++) for (int sz = -1; sz <= 1 && flat; sz++)
                    if (Mathf.Abs(WorldBuilder.HeightAt(gx + sx * 2f, gz + sz * 2f) - h0) > 0.3f) flat = false;
                if (!flat) continue;
                var cols = Physics.OverlapBox(new Vector3(gx, h0 + 1.5f, gz), new Vector3(2.2f, 1.6f, 2.2f), Quaternion.identity, Layers.StructureBit | Layers.PlacedBit | Layers.InteractBit, QueryTriggerInteraction.Collide);
                if (cols.Length > 0) continue;
                centre = new Vector3(gx, h0, gz); groundY = h0; return true;
            }
            centre = Vector3.zero; groundY = 0f; return false;
        }

        /// <summary>Checks a player-sized capsule (r 0.28, standing at floor height) in the rear doorway of a camper or RV.</summary>
        static bool DoorwayCapsuleFree(VehicleHome camper, int mask, float zOffset)
        {
            float rearZ = camper.Def.PieceType == BuildPieceType.VehicleRV ? -3.5f : -2.8f;
            Vector3 feet = camper.transform.TransformPoint(new Vector3(0.275f, camper.FloorTop + 0.03f, rearZ + zOffset));
            Vector3 bottom = feet + Vector3.up * 0.29f, top = feet + Vector3.up * 1.51f;
            return !Physics.CheckCapsule(bottom, top, 0.28f, mask, QueryTriggerInteraction.Ignore);
        }

        static int TotalItems(InventorySystem inv)
        {
            int n = 0;
            for (int i = 0; i < inv.Slots.Length; i++) n += inv.Slots[i].count;
            return n;
        }
    }
}
