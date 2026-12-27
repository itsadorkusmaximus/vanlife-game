using System.Collections.Generic;

namespace Vanlife
{
    public enum ItemId { Scrap, DuctTape, Wood, Cloth, Berry, RawMeat, CookedMeat, CannedBeans, DirtyWater, WaterBottle, FuelCan, Battery, Tire, Radiator, EnginePart, WallKit, FloorKit, RoofKit, Medicine }

    public class ItemDef
    {
        public ItemId id;
        public string name;
        public string desc;
        public bool usable;
        public float hunger, thirst, health;
    }

    public static class Items
    {
        static Dictionary<ItemId, ItemDef> defs;

        static void Def(ItemId id, string name, string desc, bool usable = false, float hunger = 0, float thirst = 0, float health = 0)
        {
            defs[id] = new ItemDef { id = id, name = name, desc = desc, usable = usable, hunger = hunger, thirst = thirst, health = health };
        }

        static Items()
        {
            defs = new Dictionary<ItemId, ItemDef>();
            Def(ItemId.Scrap, "Scrap", "Metal scrap for repairs and crafting.");
            Def(ItemId.DuctTape, "Duct Tape", "Fixes almost anything.");
            Def(ItemId.Wood, "Wood", "Fuel and building material.");
            Def(ItemId.Cloth, "Cloth", "Rags and fabric.");
            Def(ItemId.Berry, "Berry", "Small snack.", true, 6, 3, 0);
            Def(ItemId.RawMeat, "Raw Meat", "Cook it before eating.");
            Def(ItemId.CookedMeat, "Cooked Meat", "A hot meal.", true, 38, 0, 6);
            Def(ItemId.CannedBeans, "Canned Beans", "A filling meal.", true, 28, 4, 0);
            Def(ItemId.DirtyWater, "Dirty Water", "Boil it first.", true, 0, 18, -6);
            Def(ItemId.WaterBottle, "Water Bottle", "Clean water.", true, 0, 32, 0);
            Def(ItemId.FuelCan, "Fuel Can", "20 liters of fuel.");
            Def(ItemId.Battery, "Battery", "Van battery.");
            Def(ItemId.Tire, "Tire", "Van tire.");
            Def(ItemId.Radiator, "Radiator", "Van radiator.");
            Def(ItemId.EnginePart, "Engine Part", "Van engine part.");
            Def(ItemId.WallKit, "Wall Kit", "One wall for your cabin.");
            Def(ItemId.FloorKit, "Floor Kit", "One floor piece.");
            Def(ItemId.RoofKit, "Roof Kit", "One roof piece.");
            Def(ItemId.Medicine, "Medicine", "Restores health.", true, 0, 0, 30);
        }

        public static ItemDef Get(ItemId id) { return defs[id]; }
        public static string Name(ItemId id) { return defs[id].name; }
    }
}
