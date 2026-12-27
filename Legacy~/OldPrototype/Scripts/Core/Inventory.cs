using System;
using System.Collections.Generic;

namespace Vanlife
{
    [Serializable]
    public class Stack
    {
        public ItemId id;
        public int count;
    }

    public class Inventory
    {
        public List<Stack> stacks = new List<Stack>();
        public int capacity;

        public Inventory(int capacity) { this.capacity = capacity; }

        public int Total() { int n = 0; foreach (var s in stacks) n += s.count; return n; }

        public int Count(ItemId id) { foreach (var s in stacks) if (s.id == id) return s.count; return 0; }
        public bool Has(ItemId id, int n) { return Count(id) >= n; }

        public int Add(ItemId id, int n)
        {
            int left = n;
            int room = capacity - Total();
            int put = Math.Min(left, room);
            if (put > 0)
            {
                Stack s = stacks.Find(x => x.id == id);
                if (s != null) s.count += put; else stacks.Add(new Stack { id = id, count = put });
                left -= put;
            }
            return left;
        }

        public bool Remove(ItemId id, int n)
        {
            if (Count(id) < n) return false;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i].id == id)
                {
                    stacks[i].count -= n;
                    if (stacks[i].count <= 0) stacks.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public void Clear() { stacks.Clear(); }
    }
}
