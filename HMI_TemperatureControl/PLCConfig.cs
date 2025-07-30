using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using SkiaSharp;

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

        // Statická paleta 50 farieb optimalizovaných pre tmavé pozadie
        public static readonly SKColor[] PresetColors = new SKColor[]
        {
            // Žiarivé základné farby
            SKColor.Parse("#FF0040"), // Jasná červená
            SKColor.Parse("#00FF40"), // Jasná zelená  
            SKColor.Parse("#4080FF"), // Jasná modrá
            SKColor.Parse("#FFFF00"), // Žltá
            SKColor.Parse("#FF8000"), // Oranžová
            SKColor.Parse("#FF00FF"), // Magenta
            SKColor.Parse("#00FFFF"), // Cyan
            SKColor.Parse("#8040FF"), // Fialová
            SKColor.Parse("#FF4080"), // Ružová
            SKColor.Parse("#80FF00"), // Limetková

            // Svetlé tóny
            SKColor.Parse("#FFE040"), // Svetložltá
            SKColor.Parse("#40FFE0"), // Svetlotyrkysová
            SKColor.Parse("#E040FF"), // Svetlofialová
            SKColor.Parse("#FF6040"), // Svetlooranžová
            SKColor.Parse("#60FF40"), // Svetlozelená
            SKColor.Parse("#4060FF"), // Svetlomodrá
            SKColor.Parse("#FF4060"), // Svetloružová
            SKColor.Parse("#C0FF40"), // Žltozelená
            SKColor.Parse("#FF40C0"), // Purpurová
            SKColor.Parse("#40C0FF"), // Nebeská

            // Pastelové ale jasné farby
            SKColor.Parse("#FFB366"), // Broskyňová
            SKColor.Parse("#66FFB3"), // Mätová
            SKColor.Parse("#B366FF"), // Levanduľová
            SKColor.Parse("#FF66B3"), // Korálová
            SKColor.Parse("#66B3FF"), // Svetlomodrá
            SKColor.Parse("#B3FF66"), // Svetlozelená
            SKColor.Parse("#FFD966"), // Zlatožltá
            SKColor.Parse("#66FFD9"), // Akvamarínová
            SKColor.Parse("#D966FF"), // Orchideová
            SKColor.Parse("#FF9966"), // Mandarínková

            // Neonové farby
            SKColor.Parse("#FF3366"), // Neonružová
            SKColor.Parse("#33FF66"), // Neonzelená
            SKColor.Parse("#6633FF"), // Neonmodrá
            SKColor.Parse("#FF6633"), // Neonoranžová
            SKColor.Parse("#33FF99"), // Neontyrkysová
            SKColor.Parse("#9933FF"), // Neonfialová
            SKColor.Parse("#FF9933"), // Neongoldová
            SKColor.Parse("#33FFCC"), // Neonaquá
            SKColor.Parse("#CC33FF"), // Neonpurpurová
            SKColor.Parse("#FFCC33"), // Neoncitrónová

            // Metalické/žiarivé
            SKColor.Parse("#FFE66F"), // Zlatá
            SKColor.Parse("#C0C0C0"), // Strieborná
            SKColor.Parse("#FF6B35"), // Medená
            SKColor.Parse("#87CEEB"), // Nebeská
            SKColor.Parse("#DDA0DD"), // Slivková
            SKColor.Parse("#98FB98"), // Svetlozelená
            SKColor.Parse("#F0E68C"), // Khaki
            SKColor.Parse("#FFB6C1"), // Svetloružová
            SKColor.Parse("#20B2AA"), // Svetlomořská
            SKColor.Parse("#FF69B4")  // Ružová
        };

        // Metóda na získanie farby pre premennú
        public static SKColor GetVariableColor(PLCVariable variable)
        {
            return PresetColors[variable.ColorIndex % PresetColors.Length];
        }

        // Metóda na automatické priradenie unikátnych farieb všetkým premenným
        public static void AssignUniqueColors(IEnumerable<PLCVariable> variables)
        {
            var variableList = variables.ToList();
            var colorAssignments = new Dictionary<int, int>(); // ColorIndex -> Count
            
            // Spočítame koľko premenných má každú farbu
            foreach (var variable in variableList)
            {
                if (variable.ColorIndex >= 0 && variable.ColorIndex < PresetColors.Length)
                {
                    colorAssignments[variable.ColorIndex] = colorAssignments.GetValueOrDefault(variable.ColorIndex) + 1;
                }
            }

            // Priraďme farby premenným, ktoré majú duplicitné alebo neplatné farby
            int nextColorIndex = 0;
            foreach (var variable in variableList)
            {
                bool needsNewColor = variable.ColorIndex < 0 || 
                                   variable.ColorIndex >= PresetColors.Length || 
                                   colorAssignments.GetValueOrDefault(variable.ColorIndex) > 1;
                
                if (needsNewColor)
                {
                    // Ak má túto farbu viac premenných, ponecháme ju len prvej
                    if (colorAssignments.GetValueOrDefault(variable.ColorIndex) > 1)
                    {
                        colorAssignments[variable.ColorIndex]--;
                    }
                    
                    // Nájdeme prvú voľnú farbu
                    while (colorAssignments.ContainsKey(nextColorIndex) && nextColorIndex < PresetColors.Length)
                    {
                        nextColorIndex++;
                    }
                    
                    if (nextColorIndex < PresetColors.Length)
                    {
                        variable.ColorIndex = nextColorIndex;
                        colorAssignments[nextColorIndex] = 1;
                        nextColorIndex++;
                    }
                    else
                    {
                        // Ak sa nám minuli farby, použijeme hash
                        variable.ColorIndex = Math.Abs(variable.GetHashCode()) % PresetColors.Length;
                        colorAssignments[variable.ColorIndex] = colorAssignments.GetValueOrDefault(variable.ColorIndex) + 1;
                    }
                }
            }
        }
    }
}
