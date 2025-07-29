using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;

namespace HMI_TemperatureControl
{
    // Definuje skupinu veličín, ktoré sa zobrazujú v jednom grafe
    public class PLCGraphGroup
    {
        public string Name { get; set; } = "Graf 1"; // Napr. "Teploty", "Tlak", atď.
        public List<string> VariableIDs { get; set; } = new(); // ID veličín patriacich do tohto grafu
        public string YAxisUnit { get; set; } = "°C"; // Add this property with default unit
    }



    // Konfigurácia jedného PLC zariadenia
    public class PLCConfig
    {
        public string Name { get; set; } = "PLC_Meno";
        public string IP { get; set; } = "192.168.0.10";
        public int Port { get; set; } = 502;
        public byte ID { get; set; } = 1;

        // Zoznam všetkých veličín priradených k tomuto PLC
        public ObservableCollection<PLCVariable> Variables { get; set; } = new();

        // Novinka: skupiny veličín, ktoré patria do jednotlivých grafov
        public ObservableCollection<PLCGraphGroup> GraphGroups { get; set; } = new();
    }
}
