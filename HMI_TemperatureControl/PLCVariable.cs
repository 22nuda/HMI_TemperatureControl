using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;

namespace HMI_TemperatureControl
{
    public class PLCVariable : INotifyPropertyChanged
    {
        public string Name { get; set; } = string.Empty;
        public string ID { get; set; } = string.Empty;
        public string RegisterList { get; set; } = string.Empty;
        public string Unit { get; set; } = "°C";
        public bool ShowAsText { get; set; } = false;
        public bool IsWritable { get; set; } = false;
        public bool ShowInGraph { get; set; } = false;

        // Nová vlastnosť pre index farby (0-49)
        public int ColorIndex { get; set; } = 0;

        [JsonIgnore]
        public List<ushort> Registers { get; set; } = new();

        // Pomocná vlastnosť pre UI binding
        [JsonIgnore]
        private bool _isInGraph;
        
        [JsonIgnore]
        public bool IsInGraph
        {
            get => _isInGraph;
            set
            {
                if (_isInGraph != value)
                {
                    _isInGraph = value;
                    OnPropertyChanged(nameof(IsInGraph));
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public override string ToString()
        {
            return $"{Name} ({string.Join(",", Registers)})";
        }
    }
}
