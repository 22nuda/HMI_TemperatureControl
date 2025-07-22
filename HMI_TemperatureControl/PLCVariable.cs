using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace HMI_TemperatureControl
{
    public class PLCVariable
    {
        public string Name { get; set; } = string.Empty;           // Napr. Teplota 1
        public string ID { get; set; } = string.Empty;             // Unikátny identifikátor alebo kód veličiny
        public string RegisterList { get; set; } = string.Empty;   // Zadané ako text, napr. "0,1"
        public string Unit { get; set; } = "°C";                   // Jednotka (nepovinné)
        public bool ShowAsText { get; set; } = false;

        public bool IsWritable { get; set; } = false;              // Či je hodnota zapisovateľná do PLC
        public bool ShowInGraph { get; set; } = false;             // Či sa má zobrazovať v grafe

        [JsonIgnore]
        public List<ushort> Registers { get; set; } = new();       // Vygenerované zo stringu RegisterList

        public override string ToString()
        {
            return $"{Name} ({string.Join(",", Registers)})";
        }
    }
}
