
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json.Serialization;

namespace HMI_TemperatureControl
{
    public class PLCVariable : INotifyPropertyChanged
    {
        public string ID { get; set; }
        public string Name { get; set; }
        public List<int> Registers { get; set; } = new(); // Inicializácia na prázdny zoznam
        public string Unit { get; set; }
        public bool IsWritable { get; set; }
        public bool ShowInGraph { get; set; }

        [JsonIgnore]
        public string RegisterList
        {
            get => string.Join(",", Registers ?? new List<int>());
            set => Registers = value?.Split(',').Select(s => int.Parse(s.Trim())).ToList() ?? new List<int>();
        }

        [JsonIgnore]
        private float _value;
        [JsonIgnore]
        public float Value
        {
            get => _value;
            set
            {
                if (_value != value)
                {
                    _value = value;
                    OnPropertyChanged(nameof(Value));
                }
            }
        }

        [JsonIgnore]
        private string _newValue;
        [JsonIgnore]
        public string NewValue
        {
            get => _newValue;
            set
            {
                if (_newValue != value)
                {
                    _newValue = value;
                    OnPropertyChanged(nameof(NewValue));
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
