using System;
using System.Collections.Concurrent;

namespace HMI_TemperatureControl
{
    public static class DataCacheService
    {
        private static readonly ConcurrentDictionary<string, (float Value, DateTime Timestamp)> _cache = new();
        
        public static event Action<string, float, DateTime>? ValueChanged;

        public static void UpdateValue(string variableId, float value)
        {
            var timestamp = DateTime.Now;
            _cache.AddOrUpdate(variableId, (value, timestamp), (key, old) => (value, timestamp));
            
            System.Diagnostics.Debug.WriteLine($"[DataCache] Updated {variableId} = {value:F2} at {timestamp:HH:mm:ss}");
            
            ValueChanged?.Invoke(variableId, value, timestamp);
        }

        public static bool TryGetValue(string variableId, out float value)
        {
            if (_cache.TryGetValue(variableId, out var cached))
            {
                value = cached.Value;
                return true;
            }
            value = 0;
            return false;
        }

        public static bool TryGetValue(string variableId, out float value, out DateTime timestamp)
        {
            if (_cache.TryGetValue(variableId, out var cached))
            {
                value = cached.Value;
                timestamp = cached.Timestamp;
                return true;
            }
            value = 0;
            timestamp = default;
            return false;
        }
    }
}