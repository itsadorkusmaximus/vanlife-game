using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    public enum ItemId
    {
        Axe, Food, Water, Meal, CleanWater, Bandage,
        Wood, Stone, Scrap, Electronics, Fiber, Cloth, Fuel, Herb,
        Spear, Machete, Club,         // added at the end so older saves keep their item numbers
        Hide, Bone, RawMeat, CookedMeat, Ammo, Shells, Pistol, Revolver, Rifle, Shotgun,
        Cash                          // money: from scavenging and from selling goods to the trader
    }

    public enum PlaceCategory
    {
        Structure, Survival, Furniture, Workstation, Camper, Vehicles, Wall, WallStyle, Interior, Basement
    }

    public enum BuildPieceType
    {
        None, Foundation, Floor, Wall, Door, Window, Roof, VehicleCamper, VehicleRV
    }

    public enum ResourceKind { Wood, Stone, Plant, Berry, Loot, Water }

    public enum DeviceType
    {
        None, Bed, Campfire, Storage, Stove, WaterSource, PcTower, Monitor, Laptop,
        DeskLamp, Lantern, Sideboard, Bookshelf, Cabinet, WallTv
    }

    public enum WeatherKind { Clear, Cloudy, Rain, Fog, Storm }

    [Serializable]
    public struct InvSlot
    {
        public ItemId item;
        public int count;
        public InvSlot(ItemId item, int count) { this.item = item; this.count = count; }
    }

    public struct Cost
    {
        public ItemId item;
        public int amount;
        public Cost(ItemId item, int amount) { this.item = item; this.amount = amount; }
    }

    public class ItemDef
    {
        public ItemId Id;
        public string Name;
        public string Description;
        public Color UiColor;
        public bool Tool;
        public bool Consumable;

        public ItemDef(ItemId id, string name, string description, Color color, bool tool = false, bool consumable = false)
        {
            Id = id; Name = name; Description = description; UiColor = color; Tool = tool; Consumable = consumable;
        }
    }

    public class PlaceableDef
    {
        public string Id;
        public string Name;
        public string Description;
        public PlaceCategory Category;
        public BuildPieceType PieceType;
        public DeviceType Device;
        public string ModelKey;
        public float FitMax;
        public Vector3 ModelEuler;
        public Vector2 Footprint;
        public float Height;
        public Cost[] Costs;
        public bool WallMount;      // hangs on a vertical wall instead of standing on a floor
        public float MountY;        // height of the bottom edge above the floor when hanging on a wall
        public bool StepCollider;   // the visual builds its own colliders (stairs) instead of one box
        public bool CellSnap;       // indoor stairs: snaps to the centre of a 4 m cell and turns in 90 degree steps
        public float Excavation;    // basements and bunkers: depth of the pit dug under the cell (0 = none)

        public bool IsVehicle => PieceType == BuildPieceType.VehicleCamper || PieceType == BuildPieceType.VehicleRV;
        public bool IsStructural => PieceType != BuildPieceType.None && !IsVehicle;
        public bool IsHorizontal => PieceType == BuildPieceType.Foundation || PieceType == BuildPieceType.Floor || PieceType == BuildPieceType.Roof;
        public bool IsWallLike => PieceType == BuildPieceType.Wall || PieceType == BuildPieceType.Door || PieceType == BuildPieceType.Window;

        public string CostText()
        {
            var s = "";
            for (int i = 0; i < Costs.Length; i++)
            {
                if (i > 0) s += "  ";
                s += $"{ItemCatalog.Get(Costs[i].item).Name} x{Costs[i].amount}";
            }
            return s;
        }
    }

    public class RecipeDef
    {
        public string Id;
        public string Name;
        public string Description;
        public Cost[] Costs;
        public ItemId Output;
        public int OutputCount;

        public string CostText()
        {
            var s = "";
            for (int i = 0; i < Costs.Length; i++)
            {
                if (i > 0) s += "  ";
                s += $"{ItemCatalog.Get(Costs[i].item).Name} x{Costs[i].amount}";
            }
            return s;
        }
    }

    public static class ItemCatalog
    {
        public const int MaxStack = 99;
        public static readonly List<ItemDef> All = new List<ItemDef>();
        static readonly Dictionary<ItemId, ItemDef> byId = new Dictionary<ItemId, ItemDef>();

        static ItemCatalog()
        {
            Add(ItemId.Axe, "Stone Axe", "Faster gathering and a close-range weapon (36 damage). Select it and click to swing.", new Color(0.72f, 0.55f, 0.32f), true);
            Add(ItemId.Spear, "Stone Spear", "A long wooden spear with a stone point. Long reach (4.6 m) and 34 damage. Good for wolves and bears.", new Color(0.78f, 0.62f, 0.4f), true);
            Add(ItemId.Machete, "Scrap Machete", "A sharp blade ground from scrap. Fast swing (0.48 s) and 46 damage.", new Color(0.68f, 0.72f, 0.76f), true);
            Add(ItemId.Club, "Stone Club", "A heavy wooden club with a stone head. 28 damage.", new Color(0.6f, 0.46f, 0.3f), true);
            Add(ItemId.Pistol, "9mm Pistol", "A semi-auto pistol. 36 damage, 45 m range. Select it and click to fire. Uses Ammo.", new Color(0.45f, 0.48f, 0.52f), true);
            Add(ItemId.Revolver, "Revolver", ".44 revolver. 62 damage, 55 m range. Slow, hard hitting. Uses Ammo.", new Color(0.62f, 0.6f, 0.56f), true);
            Add(ItemId.Rifle, "Hunting Rifle", "Bolt-action rifle with a scope. 115 damage, 110 m range. Uses Ammo.", new Color(0.5f, 0.38f, 0.24f), true);
            Add(ItemId.Shotgun, "Pump Shotgun", "9 pellets of buckshot. Deadly up close. Uses Shotgun Shells.", new Color(0.7f, 0.45f, 0.22f), true);
            Add(ItemId.Ammo, "Ammo", "Cartridges for the pistol, revolver and hunting rifle. Craft them from scrap and fuel.", new Color(0.85f, 0.72f, 0.3f));
            Add(ItemId.Shells, "Shotgun Shells", "Red shells for the pump shotgun. Craft them from scrap, fuel and cloth.", new Color(0.78f, 0.2f, 0.16f));
            Add(ItemId.Hide, "Animal Hide", "Tough leather cut from hunted animals. Used for crafting and trade.", new Color(0.58f, 0.4f, 0.26f));
            Add(ItemId.Bone, "Bone", "A clean bone from a dead animal. Used for tools and trade.", new Color(0.88f, 0.85f, 0.76f));
            Add(ItemId.RawMeat, "Raw Meat", "Fresh meat cut from a carcass. Cook it on a campfire or stove for a real meal.", new Color(0.72f, 0.26f, 0.26f), false, true);
            Add(ItemId.CookedMeat, "Cooked Meat", "Roasted meat. Restores a lot of hunger and some health.", new Color(0.6f, 0.36f, 0.2f), false, true);
            Add(ItemId.Food, "Food", "A can or a ration. Eat to restore hunger.", new Color(0.86f, 0.55f, 0.24f), false, true);
            Add(ItemId.Water, "Water", "A bottle of water. Drink to restore thirst.", new Color(0.25f, 0.62f, 0.9f), false, true);
            Add(ItemId.Meal, "Cooked Meal", "A hot meal. Restores a lot of hunger and some health.", new Color(0.95f, 0.72f, 0.36f), false, true);
            Add(ItemId.CleanWater, "Purified Water", "Clean drinking water. Restores a lot of thirst.", new Color(0.45f, 0.84f, 0.95f), false, true);
            Add(ItemId.Bandage, "Bandage", "Stops bleeding and restores health.", new Color(0.95f, 0.92f, 0.86f), false, true);
            Add(ItemId.Wood, "Wood", "Basic building material. Gather it from trees.", new Color(0.62f, 0.43f, 0.25f));
            Add(ItemId.Stone, "Stone", "Strong building material. Gather it from rocks.", new Color(0.56f, 0.58f, 0.6f));
            Add(ItemId.Scrap, "Scrap", "Metal parts for tools, vehicles and electronics.", new Color(0.72f, 0.35f, 0.24f));
            Add(ItemId.Electronics, "Electronics", "Circuit boards, screens and computer parts.", new Color(0.25f, 0.75f, 0.68f));
            Add(ItemId.Fiber, "Fiber", "Plant fibers for cloth, beds and insulation.", new Color(0.47f, 0.7f, 0.28f));
            Add(ItemId.Cloth, "Cloth", "Soft fabric for beds, chairs and bandages.", new Color(0.78f, 0.7f, 0.58f));
            Add(ItemId.Fuel, "Fuel", "Fuel for cooking and purifying water.", new Color(0.88f, 0.66f, 0.2f));
            Add(ItemId.Herb, "Herb", "A medicinal herb for bandages.", new Color(0.36f, 0.66f, 0.4f));
            Add(ItemId.Cash, "Cash", "Money. Find it while scavenging, or sell hides, meat and spare goods to Mara at the base camp. She also sells supplies for cash.", new Color(0.45f, 0.78f, 0.42f));
        }

        static void Add(ItemId id, string name, string desc, Color color, bool tool = false, bool consumable = false)
        {
            var d = new ItemDef(id, name, desc, color, tool, consumable);
            All.Add(d); byId[id] = d;
        }

        public static ItemDef Get(ItemId id) => byId[id];
    }

    /// <summary>Stats for the weapons a player can swing with a left click.</summary>
    public struct WeaponDef
    {
        public ItemId Id;
        public string Name;
        public float Damage, Reach, Cooldown;
        public int Style;      // 0 axe, 1 spear, 2 machete, 3 club, 4 pistol, 5 revolver, 6 rifle, 7 shotgun (view model and pose)
        public bool Gun;       // guns fire a ray instead of a swing and use ammunition
        public ItemId Ammo;    // ammunition item for guns
        public int Pellets;    // 1 for a single round, 9 for buckshot
        public float Spread;   // random aim cone in degrees
        public int MagSize;    // rounds the gun holds when loaded; reserve ammo stays in the backpack
    }

    public static class WeaponCatalog
    {
        public static readonly WeaponDef[] All =
        {
            new WeaponDef { Id = ItemId.Axe, Name = "Stone Axe", Damage = 36f, Reach = 3.5f, Cooldown = 0.58f, Style = 0 },
            new WeaponDef { Id = ItemId.Spear, Name = "Stone Spear", Damage = 34f, Reach = 4.6f, Cooldown = 0.72f, Style = 1 },
            new WeaponDef { Id = ItemId.Machete, Name = "Scrap Machete", Damage = 46f, Reach = 3.2f, Cooldown = 0.48f, Style = 2 },
            new WeaponDef { Id = ItemId.Club, Name = "Stone Club", Damage = 28f, Reach = 3.0f, Cooldown = 0.62f, Style = 3 },
            new WeaponDef { Id = ItemId.Pistol, Name = "9mm Pistol", Damage = 36f, Reach = 45f, Cooldown = 0.32f, Style = 4, Gun = true, Ammo = ItemId.Ammo, Pellets = 1, Spread = 0.7f, MagSize = 12 },
            new WeaponDef { Id = ItemId.Revolver, Name = "Revolver", Damage = 62f, Reach = 55f, Cooldown = 0.62f, Style = 5, Gun = true, Ammo = ItemId.Ammo, Pellets = 1, Spread = 0.5f, MagSize = 6 },
            new WeaponDef { Id = ItemId.Rifle, Name = "Hunting Rifle", Damage = 115f, Reach = 110f, Cooldown = 1.15f, Style = 6, Gun = true, Ammo = ItemId.Ammo, Pellets = 1, Spread = 0.2f, MagSize = 5 },
            new WeaponDef { Id = ItemId.Shotgun, Name = "Pump Shotgun", Damage = 15f, Reach = 26f, Cooldown = 0.9f, Style = 7, Gun = true, Ammo = ItemId.Shells, Pellets = 9, Spread = 4.5f, MagSize = 6 },
        };

        public static bool TryGet(ItemId id, out WeaponDef def)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].Id == id) { def = All[i]; return true; }
            def = default; return false;
        }

        public static string Names()
        {
            var s = "";
            for (int i = 0; i < All.Length; i++) { if (i > 0) s += ", "; s += All[i].Name; }
            return s;
        }
    }

    public static class PlaceableCatalog
    {
        public static readonly List<PlaceableDef> All = new List<PlaceableDef>();
        static readonly Dictionary<string, PlaceableDef> byId = new Dictionary<string, PlaceableDef>();

        public static readonly string[] CategoryNames = { "Structure", "Survival", "Furniture", "Workstation", "Camper Fit", "Vehicles", "Wall Items", "Wall Styles", "Interior", "Basements" };

        static PlaceableCatalog()
        {
            // --- Modular structure ---
            Add("foundation", "Foundation", "A 4 x 4 m concrete platform. It supports walls, floors and roofs.",
                PlaceCategory.Structure, BuildPieceType.Foundation, Vector2.one * 4f, 0.25f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 6), C(ItemId.Stone, 4));
            Add("floor", "Floor", "A 4 x 4 m timber floor. Aim at walls to snap a second story.",
                PlaceCategory.Structure, BuildPieceType.Floor, Vector2.one * 4f, 0.20f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 5));
            Add("wall", "Timber Wall", "A 4 x 3 m wall. Snaps to foundations and to neighboring walls.",
                PlaceCategory.Structure, BuildPieceType.Wall, new Vector2(4f, 0.22f), 3.0f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 4));
            Add("door", "Door", "A wooden door in a 4 m wall frame. Press E to open or close it.",
                PlaceCategory.Structure, BuildPieceType.Door, new Vector2(4f, 0.24f), 3.0f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 4), C(ItemId.Scrap, 1));
            Add("window", "Window", "A framed window in a 4 m wall section.",
                PlaceCategory.Structure, BuildPieceType.Window, new Vector2(4f, 0.24f), 3.0f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 3), C(ItemId.Scrap, 1));
            Add("roof", "Roof", "A 4 x 4 m roof panel. Snaps to the top of walls.",
                PlaceCategory.Structure, BuildPieceType.Roof, new Vector2(4.1f, 4.1f), 0.22f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 5), C(ItemId.Scrap, 1));

            // --- Wall styles: painted, plastered, brick, log, stone and wallpaper walls on the same 4 x 3 m wall grid ---
            Add("wall_plaster", "White Plaster Wall", "A smooth cream plaster wall with a timber baseboard, chair rail and picture rail.",
                PlaceCategory.WallStyle, BuildPieceType.Wall, new Vector2(4f, 0.22f), 3.0f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 3), C(ItemId.Stone, 2));
            Add("wall_blue", "Blue Painted Wall", "A pale blue painted timber wall with white trim and battens.",
                PlaceCategory.WallStyle, BuildPieceType.Wall, new Vector2(4f, 0.22f), 3.0f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 3), C(ItemId.Scrap, 1));
            Add("wall_sage", "Sage Painted Wall", "A soft green painted timber wall with cream trim and battens.",
                PlaceCategory.WallStyle, BuildPieceType.Wall, new Vector2(4f, 0.22f), 3.0f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 3), C(ItemId.Scrap, 1));
            Add("wall_terracotta", "Terracotta Painted Wall", "A warm red-orange painted wall with dark timber trim.",
                PlaceCategory.WallStyle, BuildPieceType.Wall, new Vector2(4f, 0.22f), 3.0f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 3), C(ItemId.Scrap, 1));
            Add("wall_log", "Log Cabin Wall", "Stacked round logs with pale chinking between them and timber corner posts.",
                PlaceCategory.WallStyle, BuildPieceType.Wall, new Vector2(4f, 0.32f), 3.0f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 5));
            Add("wall_brick", "Red Brick Wall", "A red brick wall with pale mortar joints, a timber base and a top beam.",
                PlaceCategory.WallStyle, BuildPieceType.Wall, new Vector2(4f, 0.24f), 3.0f, null, 0f,
                DeviceType.None, C(ItemId.Stone, 4), C(ItemId.Wood, 2));
            Add("wall_stone", "Stone Cottage Wall", "Rough grey stone blocks with dark mortar and timber corner posts.",
                PlaceCategory.WallStyle, BuildPieceType.Wall, new Vector2(4f, 0.28f), 3.0f, null, 0f,
                DeviceType.None, C(ItemId.Stone, 5), C(ItemId.Wood, 2));
            Add("wall_wallpaper", "Floral Wallpaper Wall", "Cream wallpaper with rose stripes and a gold diamond pattern, with timber baseboard and crown.",
                PlaceCategory.WallStyle, BuildPieceType.Wall, new Vector2(4f, 0.22f), 3.0f, null, 0f,
                DeviceType.None, C(ItemId.Wood, 3), C(ItemId.Cloth, 2));

            // --- Survival and home furniture ---
            Add("campfire", "Campfire", "Warmth, light and a place to cook a meal.",
                PlaceCategory.Survival, BuildPieceType.None, new Vector2(1.0f, 1.0f), 0.50f, "stone_fire_pit", 0.95f,
                DeviceType.Campfire, C(ItemId.Stone, 6), C(ItemId.Wood, 3));
            Add("chest", "Storage Chest", "A sturdy chest. Store raw materials and take them back later.",
                PlaceCategory.Survival, BuildPieceType.None, new Vector2(0.9f, 0.55f), 0.55f, null, 0f,
                DeviceType.Storage, C(ItemId.Wood, 5), C(ItemId.Scrap, 2));
            Add("water_barrel", "Water Barrel", "Collects rain. Press E to fill a water bottle.",
                PlaceCategory.Survival, BuildPieceType.None, new Vector2(0.6f, 0.6f), 0.9f, null, 0f,
                DeviceType.WaterSource, C(ItemId.Wood, 4), C(ItemId.Scrap, 2));
            Add("fireplace", "Stone Fireplace", "A stone hearth with a real fire: warmth, light and a place to cook. Press E to cook a meal.",
                PlaceCategory.Survival, BuildPieceType.None, new Vector2(1.6f, 0.62f), 1.42f, null, 0f,
                DeviceType.Campfire, C(ItemId.Stone, 10), C(ItemId.Wood, 3), C(ItemId.Scrap, 2));

            Add("sofa", "Sofa", "A comfortable two-seat sofa.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(1.95f, 0.88f), 0.84f, "sofa_02", 1.85f, DeviceType.None, C(ItemId.Wood, 4), C(ItemId.Cloth, 5), C(ItemId.Scrap, 2));
            Add("coffee_table", "Coffee Table", "A round coffee table with a stone top.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(1.15f, 1.15f), 0.5f, "coffee_table_round_01", 1.1f, DeviceType.None, C(ItemId.Wood, 3), C(ItemId.Scrap, 1));
            Add("sideboard", "Sideboard", "A low cabinet with room for camp supplies.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(2.15f, 0.6f), 0.72f, "modern_wooden_cabinet", 2.1f, DeviceType.Sideboard, C(ItemId.Wood, 6), C(ItemId.Scrap, 2));
            Add("bookshelf", "Bookshelf", "A tall timber bookshelf.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(1.3f, 0.55f), 1.85f, "wooden_bookshelf_worn", 1.85f, DeviceType.Bookshelf, C(ItemId.Wood, 6), C(ItemId.Scrap, 2));
            Add("cabinet", "Drawer Cabinet", "A tall storage cabinet.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(1.0f, 0.55f), 1.6f, "drawer_cabinet", 1.6f, DeviceType.Cabinet, C(ItemId.Wood, 5), C(ItemId.Scrap, 2));
            Add("stove", "Electric Stove", "A real stove model. Press E to cook Food and Fuel into a hot meal.",
                PlaceCategory.Furniture, BuildPieceType.None, new Vector2(0.55f, 0.68f), 0.9f, "electric_stove", 0.9f,
                DeviceType.Stove, C(ItemId.Scrap, 6), C(ItemId.Electronics, 2));
            Add("bed", "Bed", "A full bed. Press E to sleep until morning and restore energy.",
                PlaceCategory.Furniture, BuildPieceType.None, new Vector2(1.05f, 2.05f), 1.1f, "old_bed_frame", 2.0f,
                DeviceType.Bed, C(ItemId.Wood, 6), C(ItemId.Cloth, 6), C(ItemId.Fiber, 2));
            Add("dining_chair", "Dining Chair", "A simple dining chair.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(0.55f, 0.58f), 0.95f, "dining_chair_02", 0.95f, DeviceType.None, C(ItemId.Wood, 3), C(ItemId.Cloth, 1));
            Add("plant", "Potted Plant", "A leafy indoor plant in a ceramic pot.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(0.55f, 0.55f), 1.25f, null, 0f, DeviceType.None, C(ItemId.Fiber, 3), C(ItemId.Stone, 1));
            Add("armchair", "Armchair", "A soft modern armchair. A free Poly Haven model.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(0.86f, 0.86f), 0.84f, "modern_arm_chair_01", 0.9f, DeviceType.None, C(ItemId.Wood, 3), C(ItemId.Cloth, 4), C(ItemId.Scrap, 1));
            Add("wooden_crate", "Wooden Crate", "A timber storage crate that holds 12 stacks. Press E to open it. Free Poly Haven model.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(0.62f, 0.46f), 0.3f, "wooden_crate_01", 0.64f, DeviceType.Storage, C(ItemId.Wood, 3), C(ItemId.Scrap, 1));
            Add("tool_chest", "Tool Chest", "A metal tool chest for tools and spare parts. Press E to open it (12 stacks). Free Poly Haven model.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(0.66f, 0.4f), 0.64f, "metal_tool_chest", 0.72f, DeviceType.Storage, C(ItemId.Scrap, 4), C(ItemId.Wood, 1));
            Add("garden_bench", "Garden Bench", "A painted timber bench for a camp, a yard or a porch. Free Poly Haven model.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(1.5f, 0.6f), 0.86f, "painted_wooden_bench", 1.6f, DeviceType.None, C(ItemId.Wood, 5), C(ItemId.Scrap, 1));
            Add("oil_lamp", "Oil Lamp", "A vintage oil lamp for a shelf, a table or the camper. Free Poly Haven model.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(0.22f, 0.22f), 0.38f, "vintage_oil_lamp", 0.42f, DeviceType.None, C(ItemId.Scrap, 1), C(ItemId.Cloth, 1));
            Add("dining_table", "Dining Table", "A big timber table for four: meals, plans or a laptop.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(1.9f, 0.95f), 0.78f, null, 0f, DeviceType.None, C(ItemId.Wood, 7), C(ItemId.Scrap, 1));
            Add("nightstand", "Nightstand", "A bedside table with a drawer. Press E to open its storage.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(0.52f, 0.46f), 0.62f, null, 0f, DeviceType.Storage, C(ItemId.Wood, 3), C(ItemId.Scrap, 1));
            Add("stool", "Wooden Stool", "A small round stool for a table, a workbench or the camper.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(0.42f, 0.42f), 0.48f, null, 0f, DeviceType.None, C(ItemId.Wood, 2));
            Add("floor_lamp", "Floor Lamp", "A tall standing lamp with a warm fabric shade. Press E to switch it on or off.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(0.46f, 0.46f), 1.68f, null, 0f, DeviceType.DeskLamp, C(ItemId.Scrap, 2), C(ItemId.Electronics, 1), C(ItemId.Cloth, 1));
            Add("table_lamp", "Table Lamp", "A small shaded lamp for a nightstand, a desk or a sideboard. Press E to switch it on or off.", PlaceCategory.Furniture, BuildPieceType.None,
                new Vector2(0.32f, 0.32f), 0.52f, null, 0f, DeviceType.DeskLamp, C(ItemId.Scrap, 1), C(ItemId.Electronics, 1), C(ItemId.Cloth, 1));

            // --- Interior designs: rugs, plants, dividers, mirrors and little accents ---
            Add("rug", "Woven Rug", "A striped woven rug with fringed ends for a living room or a camper floor.", PlaceCategory.Interior, BuildPieceType.None,
                new Vector2(1.9f, 1.25f), 0.05f, null, 0f, DeviceType.None, C(ItemId.Cloth, 3), C(ItemId.Fiber, 2));
            Add("runner_rug", "Runner Rug", "A long narrow runner rug with a diamond pattern, for a hallway or beside a bed.", PlaceCategory.Interior, BuildPieceType.None,
                new Vector2(0.8f, 1.9f), 0.05f, null, 0f, DeviceType.None, C(ItemId.Cloth, 2), C(ItemId.Fiber, 1));
            Add("potted_palm", "Potted Palm", "A tall indoor palm with arching fronds in a woven basket planter.", PlaceCategory.Interior, BuildPieceType.None,
                new Vector2(0.62f, 0.62f), 1.85f, null, 0f, DeviceType.None, C(ItemId.Fiber, 4), C(ItemId.Stone, 1), C(ItemId.Wood, 1));
            Add("vase", "Ceramic Vase", "A hand-thrown vase with dried wildflowers for a table, a sideboard or a hearth.", PlaceCategory.Interior, BuildPieceType.None,
                new Vector2(0.36f, 0.36f), 0.64f, null, 0f, DeviceType.None, C(ItemId.Stone, 2), C(ItemId.Fiber, 2));
            Add("firewood_rack", "Firewood Stack", "Split logs stacked on a timber rack, ready for the fireplace.", PlaceCategory.Interior, BuildPieceType.None,
                new Vector2(0.95f, 0.42f), 0.64f, null, 0f, DeviceType.None, C(ItemId.Wood, 4));
            Add("screen_divider", "Folding Screen", "A three-panel folding room divider with fabric panels and timber frames.", PlaceCategory.Interior, BuildPieceType.None,
                new Vector2(1.7f, 0.42f), 1.78f, null, 0f, DeviceType.None, C(ItemId.Wood, 5), C(ItemId.Cloth, 4));
            Add("standing_mirror", "Standing Mirror", "A tall leaning mirror in a timber frame.", PlaceCategory.Interior, BuildPieceType.None,
                new Vector2(0.72f, 0.38f), 1.72f, null, 0f, DeviceType.None, C(ItemId.Wood, 3), C(ItemId.Scrap, 2));

            // --- Modern computer workstation ---
            Add("pc_desk", "Computer Desk", "A metal office desk. Put the PC and monitors on top.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(1.95f, 0.92f), 0.79f, "metal_office_desk", 1.9f, DeviceType.None, C(ItemId.Wood, 5), C(ItemId.Scrap, 5));
            Add("pc_tower", "Desktop PC Tower", "A tempered-glass gaming PC. Press E to boot the monitors nearby.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(0.26f, 0.48f), 0.52f, null, 0f, DeviceType.PcTower, C(ItemId.Scrap, 5), C(ItemId.Electronics, 4));
            Add("laptop", "Laptop", "A portable computer. Press E to switch the screen on or off.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(0.42f, 0.34f), 0.28f, null, 0f, DeviceType.Laptop, C(ItemId.Scrap, 2), C(ItemId.Electronics, 2));
            Add("monitor", "Single Monitor", "One 24-inch monitor. Connect it to a PC tower.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(0.64f, 0.26f), 0.5f, null, 0f, DeviceType.Monitor, C(ItemId.Scrap, 3), C(ItemId.Electronics, 2));
            Add("dual_monitor", "Dual Monitors", "Two angled monitors on one stand.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(1.3f, 0.28f), 0.52f, null, 0f, DeviceType.Monitor, C(ItemId.Scrap, 5), C(ItemId.Electronics, 4));
            Add("triple_monitor", "Triple Monitors", "Three monitors for a full workstation or gaming room.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(2.0f, 0.32f), 0.54f, null, 0f, DeviceType.Monitor, C(ItemId.Scrap, 8), C(ItemId.Electronics, 6));
            Add("keyboard_mouse", "Keyboard & Mouse", "A mechanical keyboard, mouse and desk mat.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(0.86f, 0.38f), 0.05f, null, 0f, DeviceType.None, C(ItemId.Scrap, 2), C(ItemId.Electronics, 1));
            Add("speakers", "Speaker Pair", "Two powered studio speakers.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(0.58f, 0.28f), 0.32f, null, 0f, DeviceType.None, C(ItemId.Scrap, 2), C(ItemId.Electronics, 2));
            Add("headphones", "Headphones", "Over-ear headphones on a stand.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(0.28f, 0.28f), 0.37f, null, 0f, DeviceType.None, C(ItemId.Scrap, 1), C(ItemId.Electronics, 1), C(ItemId.Cloth, 1));
            Add("desk_lamp", "Desk Lamp", "An articulated arm lamp. Press E to switch it on or off.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(0.32f, 0.42f), 0.56f, "desk_lamp_arm_01", 0.56f, DeviceType.DeskLamp, C(ItemId.Scrap, 2), C(ItemId.Electronics, 1));
            Add("gaming_chair", "Gaming Chair", "A high-back racing chair on casters.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(0.78f, 0.72f), 1.56f, null, 0f, DeviceType.None, C(ItemId.Scrap, 4), C(ItemId.Cloth, 4), C(ItemId.Electronics, 1));
            Add("accessories", "Desk Accessories", "Notepads, a mug and a pen cup.", PlaceCategory.Workstation, BuildPieceType.None,
                new Vector2(0.55f, 0.4f), 0.1f, "office_notepads", 0.55f, DeviceType.None, C(ItemId.Scrap, 2), C(ItemId.Cloth, 1));

            // --- Compact camper interior pieces ---
            Add("camper_bed", "Camper Bed", "A compact bed that fits across a van or RV.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(0.7f, 1.86f), 0.55f, null, 0f, DeviceType.Bed, C(ItemId.Wood, 3), C(ItemId.Cloth, 4), C(ItemId.Fiber, 1));
            Add("camper_desk", "Camper Desk", "A narrow desk for a laptop or a small computer setup.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(0.44f, 1.0f), 0.73f, null, 0f, DeviceType.None, C(ItemId.Wood, 3), C(ItemId.Scrap, 2));
            Add("camper_kitchenette", "Camper Kitchenette", "A small kitchen unit with a stove and sink. Press E to cook.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(0.56f, 0.74f), 0.96f, null, 0f, DeviceType.Stove, C(ItemId.Wood, 3), C(ItemId.Scrap, 3), C(ItemId.Electronics, 1));
            Add("camper_cabinet", "Camper Cabinet", "A slim wardrobe and storage cabinet for a van or RV.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(0.5f, 0.55f), 1.72f, null, 0f, DeviceType.Storage, C(ItemId.Wood, 3), C(ItemId.Scrap, 1));
            Add("water_system", "Water System", "A pressure tank and pump. Press E to fill a water bottle.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(0.36f, 0.34f), 0.58f, null, 0f, DeviceType.WaterSource, C(ItemId.Scrap, 3), C(ItemId.Electronics, 1), C(ItemId.Cloth, 1));
            Add("lantern", "LED Lantern", "A rechargeable camp lantern. Press E to switch it on or off.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(0.22f, 0.22f), 0.34f, null, 0f, DeviceType.Lantern, C(ItemId.Scrap, 1), C(ItemId.Electronics, 1));
            Add("camper_dinette", "Camper Dinette", "A small booth: two facing bench seats with a table between them.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(0.86f, 1.0f), 0.82f, null, 0f, DeviceType.None, C(ItemId.Wood, 4), C(ItemId.Cloth, 3));
            Add("camper_sofa", "Camper Bench Sofa", "A narrow bench sofa with a storage drawer under the seat. Press E to open the drawer.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(1.28f, 0.62f), 0.82f, null, 0f, DeviceType.Sideboard, C(ItemId.Wood, 3), C(ItemId.Cloth, 4), C(ItemId.Scrap, 1));
            Add("camper_fridge", "12V Camper Fridge", "A compact compressor fridge that runs on 12 volts.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(0.48f, 0.52f), 0.86f, null, 0f, DeviceType.None, C(ItemId.Scrap, 4), C(ItemId.Electronics, 2));
            Add("camper_table", "Camper Table", "A small single-leg table for meals or a laptop.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(0.45f, 0.75f), 0.73f, null, 0f, DeviceType.None, C(ItemId.Wood, 2), C(ItemId.Scrap, 1));
            Add("camper_toilet", "Camper Compost Toilet", "A compact waterless toilet with a wooden lid and a vent pipe.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(0.42f, 0.48f), 0.46f, null, 0f, DeviceType.None, C(ItemId.Wood, 2), C(ItemId.Scrap, 1), C(ItemId.Cloth, 1));

            // --- Stairs: a placeable flight of steps that reaches a second floor or a roof ---
            Add("stairs", "Timber Stairs", "A 1 m wide flight of timber steps with a landing and handrails. It is 3.24 m high and 2.9 m deep: put it on a floor or the ground, then walk up to a roof or a second floor. Fits the camp and hamlet floors.",
                PlaceCategory.Structure, BuildPieceType.None, new Vector2(1.0f, 2.9f), 3.24f, null, 0f, DeviceType.None, C(ItemId.Wood, 8), C(ItemId.Scrap, 2));
            byId["stairs"].StepCollider = true;

            // --- Indoor stairs: a steep staircase that fits inside one 4 m room and a spiral staircase with a top bridge ---
            Add("interior_stairs", "Interior Stairs", "A steep 0.95 m wide timber staircase that fits inside one room. It fills a 4 x 4 m cell, is 3.24 m high and runs from the back of the cell up to a top landing at the front edge, so a floor snaps onto the next cell as the upper floor. Put it in a corner or along a wall on a floor or the ground.",
                PlaceCategory.Structure, BuildPieceType.None, new Vector2(0.95f, 4.0f), 3.24f, null, 0f, DeviceType.None, C(ItemId.Wood, 8), C(ItemId.Scrap, 2));
            byId["interior_stairs"].StepCollider = true; byId["interior_stairs"].CellSnap = true;
            Add("spiral_stairs", "Spiral Stairs", "A spiral staircase around a central post with 12 wedge steps and a railed top bridge that reaches the edge of the cell. It is 3.24 m high and takes a 1.7 m column, so it fits a corner of a room. Put a floor on the next cell as the upper floor.",
                PlaceCategory.Structure, BuildPieceType.None, new Vector2(1.7f, 4.0f), 3.24f, null, 0f, DeviceType.None, C(ItemId.Wood, 10), C(ItemId.Scrap, 4));
            byId["spiral_stairs"].StepCollider = true; byId["spiral_stairs"].CellSnap = true;

            // --- Basements and bunkers: a 4 x 4 m room dug 3 m under the ground, with its own stairs down ---
            Add("basement", "Basement", "Digs a 4 x 4 m room 3 m under the ground, with concrete retaining walls, a concrete floor, a timber staircase down along one side and a stone rim at ground level. Aim at flat, open ground. Put furniture and wall items inside. 15 hits break it and fill the pit again.",
                PlaceCategory.Basement, BuildPieceType.Foundation, new Vector2(4f, 4f), 3.0f, null, 0f, DeviceType.None, C(ItemId.Stone, 10), C(ItemId.Wood, 8), C(ItemId.Scrap, 4));
            byId["basement"].Excavation = 3f;
            Add("bunker", "Bunker", "Digs a 4 x 4 m reinforced concrete room 3 m under the ground. The concrete roof is flush with the ground, with an open steel hatch over the stairs, sandbags, two vents and a periscope. Aim at flat, open ground. 15 hits break it and fill the pit again.",
                PlaceCategory.Basement, BuildPieceType.Foundation, new Vector2(4f, 4f), 3.0f, null, 0f, DeviceType.None, C(ItemId.Stone, 16), C(ItemId.Scrap, 10), C(ItemId.Wood, 6));
            byId["bunker"].Excavation = 3f;

            Add("jerrycan", "Jerrycan", "A metal fuel jerrycan to carry or store by the camper. Free Poly Haven model.", PlaceCategory.Camper, BuildPieceType.None,
                new Vector2(0.2f, 0.38f), 0.48f, "metal_jerrycan", 0.52f, DeviceType.None, C(ItemId.Scrap, 2));

            // --- Wall-mounted items: cabinets, shelves, lights and camper wall gear ---
            AddWall("wall_cabinet", "Wall Cabinet", "A two-door cupboard that hangs on a wall. Press E to open storage. Fits a van or RV wall.",
                new Vector2(0.7f, 0.3f), 0.5f, 1.3f, DeviceType.Cabinet, C(ItemId.Wood, 3), C(ItemId.Scrap, 1));
            AddWall("wall_shelf", "Wall Shelf", "A timber shelf on two brackets with books, a jar and a mug.",
                new Vector2(0.85f, 0.24f), 0.4f, 1.3f, DeviceType.None, C(ItemId.Wood, 2));
            AddWall("wall_light", "LED Wall Light", "A slim warm LED light bar. Press E to switch it on or off.",
                new Vector2(0.7f, 0.1f), 0.09f, 1.24f, DeviceType.DeskLamp, C(ItemId.Scrap, 1), C(ItemId.Electronics, 1));
            AddWall("wall_tv", "Wall TV", "A thin flat-screen TV for a camper or a house. Press E to switch it on or off.",
                new Vector2(0.66f, 0.07f), 0.4f, 1.22f, DeviceType.WallTv, C(ItemId.Scrap, 3), C(ItemId.Electronics, 3));
            AddWall("wall_tool_rack", "Wall Tool Rack", "A wall board with pegs, a free Poly Haven wooden axe and a tool pouch.",
                new Vector2(0.7f, 0.12f), 0.6f, 1.18f, DeviceType.None, C(ItemId.Wood, 2), C(ItemId.Scrap, 1));
            AddWall("wall_curtain", "Camper Curtain", "A fabric curtain on a rod, to cover a camper window.",
                new Vector2(0.9f, 0.1f), 0.72f, 1.08f, DeviceType.None, C(ItemId.Cloth, 2), C(ItemId.Fiber, 1));
            AddWall("wall_hooks", "Coat & Bag Rack", "A wall board with pegs, a hanging jacket and a shoulder bag.",
                new Vector2(0.6f, 0.14f), 0.5f, 1.3f, DeviceType.None, C(ItemId.Wood, 2), C(ItemId.Cloth, 1));
            AddWall("porch_lantern", "Porch Lantern", "A metal lantern on a wall bracket with warm light. Press E to switch it on or off.",
                new Vector2(0.24f, 0.24f), 0.46f, 1.35f, DeviceType.DeskLamp, C(ItemId.Scrap, 2), C(ItemId.Electronics, 1));
            AddWall("string_lights", "String Lights", "A sagging string of warm bulbs on a wall or over a porch. Press E to switch it on or off.",
                new Vector2(1.1f, 0.16f), 0.34f, 1.9f, DeviceType.DeskLamp, C(ItemId.Scrap, 1), C(ItemId.Electronics, 1), C(ItemId.Cloth, 1));
            AddWall("wall_painting", "Framed Painting", "A framed landscape painting: green hills, a lake and a warm evening sky.",
                new Vector2(0.9f, 0.08f), 0.68f, 1.3f, DeviceType.None, C(ItemId.Wood, 2), C(ItemId.Cloth, 2));
            AddWall("wall_mirror", "Wall Mirror", "A round wall mirror in a timber frame.",
                new Vector2(0.62f, 0.08f), 0.62f, 1.3f, DeviceType.None, C(ItemId.Wood, 1), C(ItemId.Scrap, 2));

            // --- Vehicles ---
            Add("camper_van", "Camper Van", "A driveable-size camper shell with a walk-in living space. Enter from the rear, then place compact furniture inside.",
                PlaceCategory.Vehicles, BuildPieceType.VehicleCamper, new Vector2(2.25f, 5.75f), 2.85f, null, 0f, DeviceType.None,
                C(ItemId.Wood, 10), C(ItemId.Scrap, 18), C(ItemId.Electronics, 4), C(ItemId.Cloth, 4));
            Add("rv", "RV Motorhome", "A large Class C motorhome with a tall, long living space for a full mobile home and workstation.",
                PlaceCategory.Vehicles, BuildPieceType.VehicleRV, new Vector2(2.5f, 7.2f), 3.15f, null, 0f, DeviceType.None,
                C(ItemId.Wood, 16), C(ItemId.Scrap, 28), C(ItemId.Electronics, 7), C(ItemId.Cloth, 6));
        }

        static Cost C(ItemId id, int amount) => new Cost(id, amount);

        /// <summary>Adds an item that hangs on a wall. mountY is the height of its bottom edge above the floor.</summary>
        static void AddWall(string id, string name, string desc, Vector2 footprint, float height, float mountY, DeviceType device, params Cost[] costs)
        {
            Add(id, name, desc, PlaceCategory.Wall, BuildPieceType.None, footprint, height, null, 0f, device, costs);
            var d = byId[id]; d.WallMount = true; d.MountY = mountY;
        }

        static void Add(string id, string name, string desc, PlaceCategory cat, BuildPieceType piece, Vector2 footprint, float height,
            string modelKey, float fitMax, DeviceType device, params Cost[] costs)
        {
            var d = new PlaceableDef
            {
                Id = id, Name = name, Description = desc, Category = cat, PieceType = piece, Footprint = footprint,
                Height = height, ModelKey = modelKey, FitMax = fitMax, Device = device, Costs = costs, ModelEuler = Vector3.zero
            };
            All.Add(d); byId[id] = d;
        }

        public static PlaceableDef Get(string id) => id != null && byId.TryGetValue(id, out var d) ? d : null;

        public static List<PlaceableDef> InCategory(PlaceCategory category)
        {
            var list = new List<PlaceableDef>();
            foreach (var d in All) if (d.Category == category) list.Add(d);
            return list;
        }
    }

    public static class RecipeCatalog
    {
        public static readonly List<RecipeDef> All = new List<RecipeDef>
        {
            new RecipeDef { Id = "axe", Name = "Stone Axe", Description = "A sharp axe for fast gathering and defense.", Output = ItemId.Axe, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.Wood, 2), new Cost(ItemId.Stone, 2) } },
            new RecipeDef { Id = "spear", Name = "Stone Spear", Description = "Long reach (4.6 m), 34 damage. Good for keeping wolves and bears away.", Output = ItemId.Spear, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.Wood, 3), new Cost(ItemId.Scrap, 1) } },
            new RecipeDef { Id = "machete", Name = "Scrap Machete", Description = "Fast swing (0.48 s), 46 damage. The strongest close weapon.", Output = ItemId.Machete, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.Scrap, 4), new Cost(ItemId.Cloth, 1) } },
            new RecipeDef { Id = "club", Name = "Stone Club", Description = "28 damage. Cheap and sturdy.", Output = ItemId.Club, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.Wood, 4), new Cost(ItemId.Stone, 2) } },
            new RecipeDef { Id = "pistol", Name = "9mm Pistol", Description = "Semi-auto gun. 36 damage, 45 m range. Uses Ammo.", Output = ItemId.Pistol, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.Scrap, 6), new Cost(ItemId.Wood, 1), new Cost(ItemId.Electronics, 1) } },
            new RecipeDef { Id = "revolver", Name = "Revolver", Description = "62 damage, 55 m range. Slow and hard hitting.", Output = ItemId.Revolver, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.Scrap, 8), new Cost(ItemId.Wood, 1) } },
            new RecipeDef { Id = "rifle", Name = "Hunting Rifle", Description = "Scoped rifle. 115 damage, 110 m range. One shot drops a deer.", Output = ItemId.Rifle, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.Scrap, 10), new Cost(ItemId.Wood, 4), new Cost(ItemId.Electronics, 1) } },
            new RecipeDef { Id = "shotgun", Name = "Pump Shotgun", Description = "9 pellets of buckshot. Deadly up close. Uses Shells.", Output = ItemId.Shotgun, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.Scrap, 10), new Cost(ItemId.Wood, 4), new Cost(ItemId.Cloth, 1) } },
            new RecipeDef { Id = "ammo", Name = "Ammo x8", Description = "Cartridges for the pistol, revolver and rifle.", Output = ItemId.Ammo, OutputCount = 8,
                Costs = new[] { new Cost(ItemId.Scrap, 2), new Cost(ItemId.Fuel, 1) } },
            new RecipeDef { Id = "shells", Name = "Shotgun Shells x4", Description = "Buckshot shells for the pump shotgun.", Output = ItemId.Shells, OutputCount = 4,
                Costs = new[] { new Cost(ItemId.Scrap, 2), new Cost(ItemId.Fuel, 1), new Cost(ItemId.Cloth, 1) } },
            new RecipeDef { Id = "cooked_meat", Name = "Cooked Meat", Description = "Roast raw meat from a carcass. Restores 50 hunger and 10 health.", Output = ItemId.CookedMeat, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.RawMeat, 1), new Cost(ItemId.Fuel, 1) } },
            new RecipeDef { Id = "bandage", Name = "Bandage", Description = "Heals 35 health. Needs Cloth and a Herb.", Output = ItemId.Bandage, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.Cloth, 1), new Cost(ItemId.Herb, 1) } },
            new RecipeDef { Id = "meal", Name = "Cooked Meal", Description = "Restores 65 hunger and 15 health.", Output = ItemId.Meal, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.Food, 2), new Cost(ItemId.Fuel, 1) } },
            new RecipeDef { Id = "clean_water", Name = "Purified Water", Description = "Restores 70 thirst and 5 health.", Output = ItemId.CleanWater, OutputCount = 1,
                Costs = new[] { new Cost(ItemId.Water, 1), new Cost(ItemId.Fuel, 1) } }
        };
    }
}
