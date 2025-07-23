using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace HMI_TemperatureControl
{
    public class PLCVariable
    {
        public string Name { get; set; } = string.Empty;
        public string ID { get; set; } = string.Empty;
        public string RegisterList { get; set; } = string.Empty;
        public string Unit { get; set; } = "°C";
        public bool ShowAsText { get; set; } = false;

        public bool IsWritable { get; set; } = false;
        public bool ShowInGraph { get; set; } = false;

        [JsonIgnore]
        public List<ushort> Registers { get; set; } = new();

        [JsonIgnore]
        public bool IsInGraph { get; set; } = false; // ➕ Nová pomocná property pre zaškrtnutie checkboxu

        public override string ToString()
        {
            return $"{Name} ({string.Join(",", Registers)})";
        }
    }
}
