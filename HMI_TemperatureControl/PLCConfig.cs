using System;
using System.Collections.ObjectModel;

namespace HMI_TemperatureControl
{
    // Konfigurácia jedného PLC zariadenia
    public class PLCConfig
    {
        public string Name { get; set; } = string.Empty;
        public string IP { get; set; } = string.Empty;
        public int Port { get; set; } = 502;
        public byte ID { get; set; } = 1;

        // Nový systém: zoznam veličín (napr. Teplota, Tlak, Stav)
        public ObservableCollection<PLCVariable> Variables { get; set; } = new();
    }
}
