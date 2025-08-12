using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace HMI_TemperatureControl
{
    // Thread-safe singleton pre cacheovanie posledn˝ch hodnÙt veliËÌn podæa ID
    public static class DataCacheService
    {
        private static readonly ConcurrentDictionary<string, float> _values = new();
        private static readonly ConcurrentDictionary<string, DateTime> _timestamps = new();
        private static readonly object _eventLock = new();

        // Event pre observer pattern (UI vie refreshn˙ù pri zmene)
        public static event Action<string, float, DateTime>? ValueChanged;

        private static readonly DatabaseService _databaseService = new();

        // UloûÌ hodnotu + timestamp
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

            // Uloûenie do SQLite datab·zy
            var variable = FindVariableById(variableId);
            if (variable != null)
            {
                var record = new PLCDataRecord
                {
                    VariableID = variableId,
                    VariableName = variable.Name,
                    Value = value,
                    Timestamp = timestamp
                };

                _databaseService.InsertRecordAsync(record);
            }
        }

        // ZÌska posledn˙ hodnotu, ak existuje
        public static bool TryGetValue(string variableId, out float value)
        {
            value = 0f;
            return !string.IsNullOrWhiteSpace(variableId) && _values.TryGetValue(variableId, out value);
        }

        // ZÌska posledn˝ timestamp pre dan˙ veliËinu
        public static DateTime? GetTimestamp(string variableId)
        {
            if (string.IsNullOrWhiteSpace(variableId)) return null;
            return _timestamps.TryGetValue(variableId, out var ts) ? ts : null;
        }

        // VyËistÌ vöetky hodnoty
        public static void Clear()
        {
            _values.Clear();
            _timestamps.Clear();
        }

        // Odstr·ni konkrÈtnu premenn˙ z cache
        public static void RemoveVariable(string variableId)
        {
            if (string.IsNullOrWhiteSpace(variableId)) return;
            _values.TryRemove(variableId, out _);
            _timestamps.TryRemove(variableId, out _);
        }

        // Debug info
        public static int CachedVariablesCount => _values.Count;
        public static IEnumerable<string> GetCachedVariableIds() => _values.Keys;

        // Pomocn· metÛda na n·jdenie premennej podæa ID
        private static PLCVariable? FindVariableById(string variableId)
        {
            foreach (var profile in ProfileManager.Profiles)
                foreach (var plc in profile.PLCs)
                    foreach (var variable in plc.Variables)
                        if (variable.ID == variableId)
                            return variable;

            return null;
        }
    }
}
