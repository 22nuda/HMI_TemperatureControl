using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace HMI_TemperatureControl
{
    public class HMIComponentType
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
    }

    public class HMIValueData : INotifyPropertyChanged
    {
        private string _name = string.Empty;
        private float _value = 0;
        private string _unit = string.Empty;

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        public float Value
        {
            get => _value;
            set 
            { 
                _value = value; 
                OnPropertyChanged(nameof(Value));
                OnPropertyChanged(nameof(FormattedValue));
            }
        }

        public string Unit
        {
            get => _unit;
            set { _unit = value; OnPropertyChanged(nameof(Unit)); OnPropertyChanged(nameof(FormattedValue)); }
        }

        public string FormattedValue => $"{Value:F1} {Unit}";
        public Color ValueColor => Value > 100 ? Colors.Red : Value > 50 ? Colors.Orange : Colors.LightGreen;

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class HMIControlData : INotifyPropertyChanged
    {
        private string _name = string.Empty;
        private string _inputValue = string.Empty;

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        public string InputValue
        {
            get => _inputValue;
            set { _inputValue = value; OnPropertyChanged(nameof(InputValue)); }
        }

        public ICommand WriteCommand { get; set; } = new Command(() => { });

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class HMIComponent : INotifyPropertyChanged
    {
        private bool _isSelected = false;
        private Thickness _position = new Thickness(0);

        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Type { get; set; } = string.Empty;
        
        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(nameof(IsSelected)); }
        }

        public Thickness Position
        {
            get => _position;
            set { _position = value; OnPropertyChanged(nameof(Position)); }
        }

        public bool IsGraphComponent => Type == "Graph";
        public bool IsValueComponent => Type == "Value";
        public bool IsControlComponent => Type == "Control";

        public GraphViewModel? GraphData { get; set; }
        public HMIValueData? ValueData { get; set; }
        public HMIControlData? ControlData { get; set; }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class FinalHMIViewModel : INotifyPropertyChanged
    {
        private string _connectionStatus = "Odpojené";
        private Color _connectionStatusColor = Colors.Red;

        public ObservableCollection<HMIComponentType> AvailableComponents { get; } = new();
        public ObservableCollection<HMIComponent> CanvasComponents { get; } = new();

        public string ConnectionStatus
        {
            get => _connectionStatus;
            set { _connectionStatus = value; OnPropertyChanged(nameof(ConnectionStatus)); }
        }

        public Color ConnectionStatusColor
        {
            get => _connectionStatusColor;
            set { _connectionStatusColor = value; OnPropertyChanged(nameof(ConnectionStatusColor)); }
        }

        public ICommand AddComponentCommand { get; private set; }
        public ICommand AddComponentToCanvasCommand { get; private set; }
        public ICommand SelectComponentCommand { get; private set; }
        public ICommand DeleteComponentCommand { get; private set; }

        public FinalHMIViewModel()
        {
            InitializeCommands();
            InitializeAvailableComponents();
            
            // Simulujeme pripojenie
            UpdateConnectionStatus();
        }

        private void InitializeCommands()
        {
            AddComponentCommand = new Command(OnAddComponent);
            AddComponentToCanvasCommand = new Command<HMIComponentType>(OnAddComponentToCanvas);
            SelectComponentCommand = new Command<HMIComponent>(OnSelectComponent);
            DeleteComponentCommand = new Command<HMIComponent>(OnDeleteComponent);
        }

        private void InitializeAvailableComponents()
        {
            AvailableComponents.Add(new HMIComponentType { Name = "Graf teploty", Type = "Graph" });
            AvailableComponents.Add(new HMIComponentType { Name = "Hodnota", Type = "Value" });
            AvailableComponents.Add(new HMIComponentType { Name = "Ovládanie", Type = "Control" });
        }

        private void OnAddComponent()
        {
            // Môžete prida dialóg pre výber komponentu
        }

        private void OnAddComponentToCanvas(HMIComponentType componentType)
        {
            if (componentType == null) return;

            var component = new HMIComponent
            {
                Type = componentType.Type,
                Position = new Thickness(50 + CanvasComponents.Count * 20, 50 + CanvasComponents.Count * 20, 0, 0)
            };

            switch (componentType.Type)
            {
                case "Graph":
                    component.GraphData = CreateSampleGraphData();
                    break;
                case "Value":
                    component.ValueData = new HMIValueData 
                    { 
                        Name = "Teplota 1", 
                        Value = 75.5f, 
                        Unit = "°C" 
                    };
                    break;
                case "Control":
                    component.ControlData = new HMIControlData 
                    { 
                        Name = "Referenèná teplota",
                        WriteCommand = new Command(() => WriteValue(component.ControlData))
                    };
                    break;
            }

            CanvasComponents.Add(component);
        }

        private void OnSelectComponent(HMIComponent component)
        {
            // Odznaèíme všetky ostatné
            foreach (var comp in CanvasComponents)
                comp.IsSelected = false;

            // Oznaèíme vybraný
            component.IsSelected = true;
        }

        private void OnDeleteComponent(HMIComponent component)
        {
            CanvasComponents.Remove(component);
        }

        public void UpdateComponentPosition(HMIComponent component, double totalX, double totalY, GestureStatus status)
        {
            if (status == GestureStatus.Running)
            {
                var currentMargin = component.Position;
                component.Position = new Thickness(
                    Math.Max(0, currentMargin.Left + totalX),
                    Math.Max(0, currentMargin.Top + totalY),
                    0, 0);
            }
        }

        private GraphViewModel CreateSampleGraphData()
        {
            var graph = new GraphViewModel
            {
                Title = "Ukážkový graf",
                YAxisUnit = "°C"
            };

            // Pridáme ukážkové dáta
            var seriesData = new System.Collections.ObjectModel.ObservableCollection<LiveChartsCore.Defaults.ObservableValue>();
            for (int i = 0; i < 20; i++)
            {
                seriesData.Add(new LiveChartsCore.Defaults.ObservableValue(50 + Math.Sin(i * 0.3) * 20));
            }
            
            graph.SeriesMap["sample"] = seriesData;
            return graph;
        }

        private void WriteValue(HMIControlData controlData)
        {
            // Tu by ste implementovali zápis do PLC
            if (float.TryParse(controlData.InputValue, out float value))
            {
                // Simulácia zápisu
                Microsoft.Maui.Controls.Application.Current?.MainPage?.DisplayAlert("Zápis", 
                    $"Zapísaná hodnota: {value:F1}", "OK");
            }
        }

        private void UpdateConnectionStatus()
        {
            // Tu môžete pripoji skutoèný stav pripojenia z vašich ModbusClient inštancií
            ConnectionStatus = "Pripojené";
            ConnectionStatusColor = Colors.LightGreen;
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}