using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace HMI_TemperatureControl
{
    // Configuration for a single PLC device
    public class PLCConfig
    {
        public string Name { get; set; } = string.Empty;
        public string IP { get; set; } = string.Empty;
        public int Port { get; set; } = 502;
        public byte ID { get; set; } = 1;
        public List<ushort> Addresses { get; set; } = new();  // List of register start addresses (each float uses 2 registers)

        // Comma-separated addresses for UI editing (not serialized)
        [JsonIgnore]
        public string AddressList { get; set; } = string.Empty;
    }
}
