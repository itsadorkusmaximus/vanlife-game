using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    /// <summary>Slot based inventory. Slots 0-5 are shown on the hotbar.</summary>
    public class InventorySystem
    {
        public const int SlotCount = 24;
        public const int HotbarCount = 6;
        public readonly InvSlot[] Slots = new InvSlot[SlotCount];
        public int SelectedIndex;

        public InventorySystem()
        {
            for (int i = 0; i < SlotCount; i++) Slots[i] = new InvSlot(ItemId.Axe, 0);
        }

        public static void GiveStarterItems(InventorySystem inv)
        {
            inv.Clear();
            inv.Add(ItemId.Axe, 1);
            inv.Add(ItemId.Food, 3);
            inv.Add(ItemId.Water, 3);
            inv.Add(ItemId.Bandage, 1);
            inv.Add(ItemId.Wood, 32);
            inv.Add(ItemId.Stone, 22);
            inv.Add(ItemId.Scrap, 26);
            inv.Add(ItemId.Electronics, 12);
            inv.Add(ItemId.Fiber, 12);
            inv.Add(ItemId.Cloth, 10);
            inv.Add(ItemId.Fuel, 5);
            inv.Add(ItemId.Herb, 3);
            inv.Add(ItemId.Cash, 20);
            inv.SelectedIndex = 0;
        }

        public void Clear()
        {
            for (int i = 0; i < SlotCount; i++) Slots[i] = new InvSlot(ItemId.Axe, 0);
            SelectedIndex = 0;
        }

        public int Count(ItemId item)
        {
            int n = 0;
            for (int i = 0; i < SlotCount; i++) if (Slots[i].count > 0 && Slots[i].item == item) n += Slots[i].count;
            return n;
        }

        /// <summary>Adds up to amount and returns how many items fit.</summary>
        public int Add(ItemId item, int amount)
        {
            if (amount <= 0) return 0;
            int left = amount;
            for (int i = 0; i < SlotCount && left > 0; i++)
            {
                if (Slots[i].count <= 0 || Slots[i].item != item) continue;
                int room = ItemCatalog.MaxStack - Slots[i].count;
                int take = Mathf.Min(room, left);
                Slots[i].count += take; left -= take;
            }
            for (int i = 0; i < SlotCount && left > 0; i++)
            {
                if (Slots[i].count > 0) continue;
                int take = Mathf.Min(ItemCatalog.MaxStack, left);
                Slots[i] = new InvSlot(item, take); left -= take;
            }
            return amount - left;
        }

        public bool Remove(ItemId item, int amount)
        {
            if (Count(item) < amount) return false;
            int left = amount;
            for (int i = SlotCount - 1; i >= 0 && left > 0; i--)
            {
                if (Slots[i].count <= 0 || Slots[i].item != item) continue;
                int take = Mathf.Min(Slots[i].count, left);
                Slots[i].count -= take; left -= take;
            }
            return true;
        }

        public bool CanAfford(Cost[] costs)
        {
            if (costs == null) return true;
            for (int i = 0; i < costs.Length; i++) if (Count(costs[i].item) < costs[i].amount) return false;
            return true;
        }

        public bool Spend(Cost[] costs)
        {
            if (!CanAfford(costs)) return false;
            for (int i = 0; i < costs.Length; i++) Remove(costs[i].item, costs[i].amount);
            return true;
        }

        public void Refund(Cost[] costs, float factor)
        {
            if (costs == null) return;
            for (int i = 0; i < costs.Length; i++)
            {
                int n = Mathf.FloorToInt(costs[i].amount * factor);
                if (n > 0) Add(costs[i].item, n);
            }
        }

        public bool SelectedIs(ItemId item)
        {
            var s = Slots[Mathf.Clamp(SelectedIndex, 0, HotbarCount - 1)];
            return s.count > 0 && s.item == item;
        }

        public InvSlot Selected => Slots[Mathf.Clamp(SelectedIndex, 0, HotbarCount - 1)];

        /// <summary>Swaps a backpack slot with the selected hotbar slot. Used by clicking a slot in the backpack.</summary>
        public void SwapWithSelected(int index)
        {
            int sel = Mathf.Clamp(SelectedIndex, 0, HotbarCount - 1);
            if (index < 0 || index >= SlotCount || index == sel) return;
            var a = Slots[sel]; Slots[sel] = Slots[index]; Slots[index] = a;
            SelectedIndex = sel; EnsureSelectedValid();
        }

        public void EnsureSelectedValid()
        {
            if (Slots[SelectedIndex].count > 0) return;
            for (int i = 0; i < SlotCount; i++)
                if (Slots[i].count > 0) { SelectedIndex = i; return; }
        }

        public List<InvSlot> CopySlots()
        {
            var list = new List<InvSlot>();
            for (int i = 0; i < SlotCount; i++) if (Slots[i].count > 0) list.Add(Slots[i]);
            return list;
        }

        public void LoadSlots(List<InvSlot> list)
        {
            Clear();
            if (list == null) return;
            foreach (var s in list)
            {
                if (s.count <= 0) continue;
                // Add stack by stack so that oversized saved stacks are split correctly.
                int left = s.count;
                while (left > 0)
                {
                    int add = Add(s.item, Mathf.Min(left, ItemCatalog.MaxStack));
                    if (add <= 0) break;
                    left -= add;
                }
            }
            if (SelectedIndex < 0 || SelectedIndex >= SlotCount) SelectedIndex = 0;
            EnsureSelectedValid();
        }
    }
}
