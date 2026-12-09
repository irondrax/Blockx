using System;
using System.Collections.Generic;
using System.Linq;

namespace Blockx.Services
{
    /// <summary>
    /// Kleiner Cache mit fester Obergrenze. Ist er voll, wird die länger nicht benutzte Hälfte verworfen –
    /// die gerade angezeigten Einträge bleiben erhalten. Nur vom UI-Thread benutzen.
    /// </summary>
    internal sealed class BoundedCache<TValue>
    {
        private readonly Dictionary<string, (TValue Value, long Used)> _items = new(StringComparer.OrdinalIgnoreCase);
        private long _clock;

        public BoundedCache(int capacity) => Capacity = Math.Max(2, capacity);

        public int Capacity { get; }
        public int Count => _items.Count;

        public bool TryGet(string key, out TValue value)
        {
            if (_items.TryGetValue(key, out var entry))
            {
                _items[key] = (entry.Value, ++_clock);
                value = entry.Value;
                return true;
            }
            value = default!;
            return false;
        }

        public void Set(string key, TValue value)
        {
            _items[key] = (value, ++_clock);
            if (_items.Count > Capacity)
                Trim();
        }

        public void Remove(string key) => _items.Remove(key);

        private void Trim()
        {
            var keep = _items.OrderByDescending(p => p.Value.Used).Take(Capacity / 2).ToList();
            _items.Clear();
            foreach (var pair in keep)
                _items[pair.Key] = pair.Value;
        }
    }
}
