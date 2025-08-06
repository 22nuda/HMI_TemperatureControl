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
            AddComponentCommand = new Command(OnAddComponent);
            AddComponentToCanvasCommand = new Command<HMIComponentType>(OnAddComponentToCanvas);
            SelectComponentCommand = new Command<HMIComponent>(OnSelectComponent);
            DeleteComponentCommand = new Command<HMIComponent>(OnDeleteComponent);

            InitializeAvailableComponents();
            UpdateConnectionStatus();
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
                    var controlData = new HMIControlData
                    {
                        Name = "Referenèná teplota"
                    };
                    controlData.WriteCommand = new Command(() => WriteValue(controlData));
                    component.ControlData = controlData;
                    break;
            }

            CanvasComponents.Add(component);
        }

        private void OnSelectComponent(HMIComponent component)
        {
            foreach (var comp in CanvasComponents)
                comp.IsSelected = false;
            component.IsSelected = true;
        }

        private void OnDeleteComponent(HMIComponent component)
        {
            CanvasComponents.Remove(component);
        }

        public void UpdateComponentPosition(HMIComponent component, double totalX, double totalY, GestureStatus status)
        {
            if (component == null) return;
            
            if (status == GestureStatus.Running)
            {
                var currentMargin = component.Position;
                // Add boundary limits to prevent components from being positioned off-screen
                double maxX = 1000; // Adjust based on your canvas size
                double maxY = 1000; // Adjust based on your canvas size
                
                component.Position = new Thickness(
                    Math.Clamp(currentMargin.Left + totalX, 0, maxX),
                    Math.Clamp(currentMargin.Top + totalY, 0, maxY),
                    0, 0);
            }
        }

        private GraphViewModel CreateSampleGraphData()
        {
            var dummyConfig = new PLCConfig
            {
                Name = "Sample PLC",
                IP = "127.0.0.1",
                Port = 502,
                ID = 1
            };
            dummyConfig.Variables.Add(new PLCVariable
            {
                Name = "Sample Variable",
                ID = "sample",
                Unit = "°C",
                RegisterList = "1",
                ColorIndex = 0
            });

            // Create a mock connection manager instead of passing null
            int dummyIndex = 0;
            var mockConnectionManager = new MockConnectionManager();
            
            var parent = new TemperatureViewModel(dummyConfig, dummyIndex, mockConnectionManager);

            var graph = new GraphViewModel
            {
                Parent = parent, // Required property set in initializer
                Title = "Ukážkový graf",
                YAxisUnit = "°C"
            };

            var seriesData = new System.Collections.ObjectModel.ObservableCollection<LiveChartsCore.Defaults.ObservableValue>();
            for (int i = 0; i < 20; i++)
            {
                seriesData.Add(new LiveChartsCore.Defaults.ObservableValue(50 + Math.Sin(i * 0.3) * 20));
            }

            try
            {
                // Ensure SeriesMap is initialized before using
                if (graph.SeriesMap == null)
                    graph.SeriesMap = new Dictionary<string, ObservableCollection<LiveChartsCore.Defaults.ObservableValue>>();
                
                graph.SeriesMap["sample"] = seriesData;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error initializing graph data: {ex.Message}");
                // Fallback to empty data if needed
                graph.SeriesMap = new Dictionary<string, ObservableCollection<LiveChartsCore.Defaults.ObservableValue>>
                {
                    ["sample"] = new ObservableCollection<LiveChartsCore.Defaults.ObservableValue>()
                };
            }
            
            return graph;
        }

        private void WriteValue(HMIControlData controlData)
        {
            if (controlData == null) return;
            
            if (string.IsNullOrWhiteSpace(controlData.InputValue))
            {
                var currentPage = GetCurrentPage();
                currentPage?.DisplayAlert("Chyba", "Zadajte platnú hodnotu", "OK");
                return;
            }
            
            if (float.TryParse(controlData.InputValue, out float value))
            {
                // Add range validation if needed
                if (value < 0 || value > 150) // Example range limits
                {
                    var currentPage = GetCurrentPage();
                    currentPage?.DisplayAlert("Chyba", "Hodnota musí by medzi 0 a 150", "OK");
                    return;
                }
                
                var currentPage = GetCurrentPage();
                currentPage?.DisplayAlert("Zápis", $"Zapísaná hodnota: {value:F1}", "OK");
                
                // Here you would typically send the value to your device
            }
            else
            {
                var currentPage = GetCurrentPage();
                currentPage?.DisplayAlert("Chyba", "Neplatný formát hodnoty", "OK");
            }
        }

        private Page? GetCurrentPage()
        {
            var application = Microsoft.Maui.Controls.Application.Current;
            if (application?.Windows?.Count > 0)
            {
                var window = application.Windows[0];
                return window?.Page;
            }
            return null;
        }

        private async void UpdateConnectionStatus()
        {
            try
            {
                // Simulate a connection check in a real app
                // In production, you would check your actual connection
                await Task.Delay(100); // Simulate network operation
                
                bool isConnected = true; // Replace with actual connection check
                
                ConnectionStatus = isConnected ? "Pripojené" : "Odpojené";
                ConnectionStatusColor = isConnected ? Colors.LightGreen : Colors.Red;
            }
            catch (Exception ex)
            {
                ConnectionStatus = "Chyba pripojenia";
                ConnectionStatusColor = Colors.Orange;
                System.Diagnostics.Debug.WriteLine($"Connection error: {ex.Message}");
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    // Add this class to your project
    public class MockConnectionManager : IConnectionManager
    {
        public Task<ModbusClient> GetOrCreateConnectionAsync(string connectionKey, PLCConfig config)
            => Task.FromResult(new ModbusClient());
            
        public void ReleaseConnection(string connectionKey) { }
        
        public bool IsConnected(string connectionKey) => false;
        
        public IEnumerable<(string Key, bool Connected, string Info)> GetAllConnectionStates()
            => Enumerable.Empty<(string, bool, string)>();
    }
}