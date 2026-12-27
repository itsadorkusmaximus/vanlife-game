using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    /// <summary>Repair steps and upgrades for abandoned vehicles. All parts use the project's free assets.</summary>
    public static class VehicleRestoreCatalog
    {
        public const int UpgradeRack = 1, UpgradeSolar = 2, UpgradeOffroad = 4, AllUpgrades = 7;

        public struct Job
        {
            public string Id, Name, Desc;
            public Cost[] Costs;
            public int Flag;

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

        /// <summary>Three repair steps, in order. The vehicle can be driven after the last one.</summary>
        public static readonly Job[] Repairs =
        {
            new Job { Id = "clear", Name = "Clear the wreck", Desc = "Pull off the tarp, remove the junk and take the boards off the rear door.",
                Costs = new[] { new Cost(ItemId.Wood, 4), new Cost(ItemId.Scrap, 4) } },
            new Job { Id = "body", Name = "Patch the body", Desc = "Knock out the dents, fit new glass and paint the shell.",
                Costs = new[] { new Cost(ItemId.Scrap, 10), new Cost(ItemId.Wood, 6), new Cost(ItemId.Cloth, 2) } },
            new Job { Id = "wheels", Name = "Fit wheels and battery", Desc = "Mount four new wheels and wire the 12 V battery. The vehicle drives again.",
                Costs = new[] { new Cost(ItemId.Scrap, 12), new Cost(ItemId.Electronics, 3), new Cost(ItemId.Cloth, 2) } },
        };

        /// <summary>Optional upgrades. Each one can be bought once, after the repair steps are done.</summary>
        public static readonly Job[] Upgrades =
        {
            new Job { Id = "rack", Flag = UpgradeRack, Name = "Roof rack and cargo box", Desc = "A steel roof rack with a toolbox and a cargo case strapped on top.",
                Costs = new[] { new Cost(ItemId.Scrap, 8), new Cost(ItemId.Wood, 4) } },
            new Job { Id = "solar", Flag = UpgradeSolar, Name = "Solar panel and cabin light", Desc = "A roof solar panel that feeds a warm ceiling light inside.",
                Costs = new[] { new Cost(ItemId.Electronics, 6), new Cost(ItemId.Scrap, 6), new Cost(ItemId.Cloth, 1) } },
            new Job { Id = "offroad", Flag = UpgradeOffroad, Name = "Off-road kit", Desc = "A front bull bar, a snorkel, a spare wheel on the rear door and a tuned engine (+18% top speed).",
                Costs = new[] { new Cost(ItemId.Scrap, 10), new Cost(ItemId.Wood, 3), new Cost(ItemId.Cloth, 2) } },
        };

        public static Job Upgrade(int flag)
        {
            for (int i = 0; i < Upgrades.Length; i++) if (Upgrades[i].Flag == flag) return Upgrades[i];
            return Upgrades[0];
        }
    }

    /// <summary>
    /// Visual parts of an abandoned vehicle and its upgrades. The derelict shell swaps its paint, glass and
    /// trim for rusted versions and keeps both sets, so repair step 2 can restore the clean materials and a
    /// new game can put the wreck back.
    /// </summary>
    public class VehicleWreckVisuals : MonoBehaviour
    {
        public GameObject? Debris, Damage, Rack, Solar, Offroad;

        readonly List<Renderer> shellRends = new List<Renderer>();
        readonly List<int> shellIndex = new List<int>();
        readonly List<Material> cleanMats = new List<Material>();
        readonly List<Material> wreckMats = new List<Material>();
        bool shellClean;

        public int SwappedParts => cleanMats.Count;
        public bool ShellIsClean => shellClean;

        public void RegisterSwap(Renderer r, int index, Material clean, Material wreck)
        {
            shellRends.Add(r); shellIndex.Add(index); cleanMats.Add(clean); wreckMats.Add(wreck);
        }

        public void SetShellClean(bool clean)
        {
            if (shellClean == clean) return;
            shellClean = clean;
            for (int i = 0; i < shellRends.Count; i++)
            {
                var r = shellRends[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (shellIndex[i] < mats.Length) { mats[shellIndex[i]] = clean ? cleanMats[i] : wreckMats[i]; r.sharedMaterials = mats; }
            }
        }

        /// <summary>Applies the repair stage (0..3) and the upgrade flags to the parts of the vehicle.</summary>
        public void Apply(VehicleHome vh, int stage, int upgrades)
        {
            if (Debris != null) Debris.SetActive(stage < 1);
            if (Damage != null) Damage.SetActive(stage < 2);
            SetShellClean(stage >= 2);
            if (Rack != null) Rack.SetActive((upgrades & VehicleRestoreCatalog.UpgradeRack) != 0);
            if (Solar != null) Solar.SetActive((upgrades & VehicleRestoreCatalog.UpgradeSolar) != 0);
            if (Offroad != null) Offroad.SetActive((upgrades & VehicleRestoreCatalog.UpgradeOffroad) != 0);
            // The wheels are fitted at the last repair step.
            for (int i = 0; i < vh.Wheels.Length; i++)
            {
                var w = vh.Wheels[i];
                if (w == null) continue;
                if (w.gameObject.activeSelf != (stage >= 3)) w.gameObject.SetActive(stage >= 3);
            }
            vh.PoseWheels();
        }
    }
}
