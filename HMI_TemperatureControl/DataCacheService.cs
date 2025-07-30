using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace HMI_TemperatureControl
{
    // Thread-safe singleton pre cacheovanie poslednıch hodnôt velièín pod¾a ID
    public static class DataCacheService
    {
        // Pouijeme ConcurrentDictionary pre thread safety
        private static readonly ConcurrentDictionary<string, float> _values = new();
        private static readonly ConcurrentDictionary<string, DateTime> _timestamps = new();
        private static readonly object _eventLock = new object();

        // Event pre observer pattern (UI vie refreshnú pri zmene)
        public static event Action<string, float, DateTime>? ValueChanged;

        // Uloí hodnotu + timestamp
        public static void UpdateValue(string variableId, float value)
        {
            if (string.IsNullOrWhiteSpace(variableId)) return;
            
            var timestamp = DateTime.Now;
            _values[variableId] = value;
            _timestamps[variableId] = timestamp;

            // Thread-safe event invocation
            lock (_eventLock)
            {
                ValueChanged?.Invoke(variableId, value, timestamp);
            }
        }

        // Získa poslednú hodnotu, ak existuje
        public static bool TryGetValue(string variableId, out float value)
        {
            value = 0f;
            return !string.IsNullOrWhiteSpace(variableId) && _values.TryGetValue(variableId, out value);
        }

        // Získa poslednı timestamp pre danú velièinu
        public static DateTime? GetTimestamp(string variableId)
        {
            if (string.IsNullOrWhiteSpace(variableId)) return null;
            return _timestamps.TryGetValue(variableId, out var ts) ? ts : null;
        }

        // Vyèistí všetky hodnoty
        public static void Clear()
        {
            _values.Clear();
            _timestamps.Clear();
        }

        // Odstráni konkrétnu premennú z cache
        public static void RemoveVariable(string variableId)
        {
            if (string.IsNullOrWhiteSpace(variableId)) return;
            _values.TryRemove(variableId, out _);
            _timestamps.TryRemove(variableId, out _);
        }

        // Debug info
        public static int CachedVariablesCount => _values.Count;
        public static IEnumerable<string> GetCachedVariableIds() => _values.Keys;
    }
}