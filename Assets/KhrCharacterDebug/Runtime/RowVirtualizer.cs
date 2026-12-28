using System;
using System.Collections.Generic;
using System.Linq;

namespace KhrCharacterDebug
{
    /// <summary>
    /// Which rows of a long fixed-height list are on screen and which pooled row object shows each. Rows leaving the
    /// window give their object back; rows entering take a free one, so the object count stays at the window size.
    /// </summary>
    public sealed class RowVirtualizer
    {
        public readonly float RowHeight;
        public readonly int Capacity;
        public readonly int Buffer;

        private readonly Dictionary<int, int> _slotOf = new Dictionary<int, int>();
        private readonly Stack<int> _free = new Stack<int>();

        public RowVirtualizer(float rowHeight, int capacity = 40, int buffer = 2)
        {
            RowHeight = rowHeight;
            Capacity = capacity;
            Buffer = buffer;
        }

        public int ItemCount { get; private set; }
        /// <summary>Row objects ever needed; the view creates exactly this many.</summary>
        public int SlotsCreated { get; private set; }
        /// <summary>Position in the (filtered) list → row object index.</summary>
        public IReadOnlyDictionary<int, int> Assigned => _slotOf;
        public IEnumerable<int> FreeSlots => _free;
        public float ContentHeight => ItemCount * RowHeight;

        /// <summary>The positions to show, first inclusive and end exclusive.</summary>
        public (int First, int End) Window(float scrollOffset, float viewportHeight)
        {
            if (ItemCount == 0 || RowHeight <= 0f) return (0, 0);
            scrollOffset = Math.Max(0f, scrollOffset);
            int first = Math.Max(0, (int)Math.Floor(scrollOffset / RowHeight) - Buffer);
            first = Math.Min(first, ItemCount - 1);
            int end = Math.Min(ItemCount, (int)Math.Ceiling((scrollOffset + viewportHeight) / RowHeight) + Buffer);
            end = Math.Min(end, first + Capacity);
            return (first, Math.Max(first, end));
        }

        /// <summary>A new list (for example after a filter change): every row object is free and will be rebound.</summary>
        public void Reset(int itemCount)
        {
            foreach (int slot in _slotOf.Values) _free.Push(slot);
            _slotOf.Clear();
            ItemCount = Math.Max(0, itemCount);
        }

        /// <summary>Moves the window and returns the rows that need (re)binding, with their row object.</summary>
        public List<(int Position, int Slot)> Scroll(float scrollOffset, float viewportHeight)
        {
            var (first, end) = Window(scrollOffset, viewportHeight);
            foreach (int position in _slotOf.Keys.Where(p => p < first || p >= end).ToList())
            {
                _free.Push(_slotOf[position]);
                _slotOf.Remove(position);
            }
            var bind = new List<(int, int)>();
            for (int position = first; position < end; position++)
            {
                if (_slotOf.ContainsKey(position)) continue;
                int slot = _free.Count > 0 ? _free.Pop() : SlotsCreated++;
                _slotOf[position] = slot;
                bind.Add((position, slot));
            }
            return bind;
        }
    }
}
