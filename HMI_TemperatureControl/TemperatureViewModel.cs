using CommunityToolkit.Maui.Alerts;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Maui.ApplicationModel;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace HMI_TemperatureControl
{
    public class WritableVariableWrapper
    {
        public required PLCVariable Variable { get; set; }
        public string Value { get; set; } = string.Empty;
        public required ICommand WriteCommand { get; set; }
    }

    public class GraphViewModel
    {
        public required TemperatureViewModel Parent { get; set; }

        public string Title { get; set; } = string.Empty;
        public string YAxisUnit { get; set; } = "°C";
        public Dictionary<string, ObservableCollection<ObservableValue>> SeriesMap { get; set; } = new();
        public Dictionary<string, List<float>> FullDataMap { get; set; } = new();
        public Dictionary<string, string> LatestTextValues { get; set; } = new();
        public ObservableCollection<string> TextValueItems { get; set; } = new();

        public ISeries[] TemperatureSeries =>
            SeriesMap.Select((kvp, index) =>
            {
                var variable = Parent.AllVariables.FirstOrDefault(v => v.ID == kvp.Key);
                var color = variable != null ? PLCConfig.GetVariableColor(variable) : PLCConfig.PresetColors[0];
                var name = variable?.Name ?? kvp.Key;

                return new LineSeries<ObservableValue>
                {
                    Values = kvp.Value,
                    Fill = null,
                    GeometrySize = 6,
                    Name = name,
                    LineSmoothness = 0,
                    Stroke = new SolidColorPaint(color, 2),
                    GeometryFill = new SolidColorPaint(color),
                    GeometryStroke = new SolidColorPaint(color)
                };
            }).ToArray();

        public Axis[] XAxes => new Axis[] { new Axis { LabelsRotation = 0, IsVisible = false } };
        public Axis[] YAxes => new Axis[]
        {
        new Axis
        {
            Name = YAxisUnit,
            LabelsPaint = new SolidColorPaint(SKColors.White),
            NamePaint = new SolidColorPaint(SKColors.White)
        }
        };
    }

    public class TemperatureViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly IConnectionManager? _connectionManager;
        private readonly string _connectionKey;
        private ModbusClient? _modbusClient;
        private CancellationTokenSource _readCancellationTokenSource = new();

        private string _ipAddress = string.Empty;
        private int _port = 502;
        private byte _unitId = 1;
        private bool _isConnectionDown = false;
        private string _lastTimestamp = string.Empty;
        private int _displayedItemCount = 60;

        private bool _lastConnectionState = true;

        public List<PLCVariable> AllVariables { get; private set; } = new();

        public string Title { get; private set; } = string.Empty;
        public ObservableCollection<GraphViewModel> Graphs { get; } = new();
        public ObservableCollection<WritableVariableWrapper> WritableVariableWrappers { get; } = new();

        public bool IsConnectionDown
        {
            get => _isConnectionDown;
            set
            {
                if (_isConnectionDown != value)
                {
                    _isConnectionDown = value;
                    OnPropertyChanged(nameof(IsConnectionDown));
                }
            }
        }

        public string LastTimestamp
        {
            get => _lastTimestamp;
            set
            {
                if (_lastTimestamp != value)
                {
                    _lastTimestamp = value;
                    OnPropertyChanged(nameof(LastTimestamp));
                }
            }
        }

        public int DisplayedItemCount
        {
            get => _displayedItemCount;
            set
            {
                if (_displayedItemCount != value)
                {
                    _displayedItemCount = value;
                    OnPropertyChanged(nameof(DisplayedItemCount));
                    foreach (var graph in Graphs)
                        UpdateChartSeries(graph);
                }
            }
        }

        public List<int> AvailableItemCounts { get; } = new() { 30, 50, 100, 200 };

        public static readonly SKColor[] SeriesColors = new[]
        {
            SKColors.Yellow, SKColors.Red, SKColors.Green,
            SKColors.Cyan, SKColors.Magenta, SKColors.Orange,
            SKColors.Blue, SKColors.Violet
        };

        public event PropertyChangedEventHandler? PropertyChanged;

        public TemperatureViewModel(PLCConfig config, int index, IConnectionManager? connectionManager = null)
        {
            var services = IPlatformApplication.Current?.Services;
            _connectionManager = connectionManager ?? (services != null ? 
                Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetService<IConnectionManager>(services) : null);
            
            _connectionKey = $"{config.IP}:{config.Port}:{config.ID}";
            _ipAddress = config.IP;
            _port = config.Port;
            _unitId = config.ID;
            AllVariables = config.Variables.ToList();

            PLCConfig.AssignUniqueColors(AllVariables);

            Title = !string.IsNullOrEmpty(config.Name)
                ? $"{config.Name} ({config.IP})"
                : $"PLC {index + 1} ({config.IP})";

            // Initialize variables and graphs...
            InitializeVariablesAndGraphs(config);
            
            // Start connection and data loop
            _ = Task.Run(async () => await InitializeConnectionAndStartLoop(config));
        }

        private async Task InitializeConnectionAndStartLoop(PLCConfig config)
        {
            try
            {
                if (_connectionManager != null)
                {
                    _modbusClient = await _connectionManager.GetOrCreateConnectionAsync(_connectionKey, config);
                    _modbusClient.ConnectionStatusChanged += OnConnectionStatusChanged;
                    _modbusClient.ReconnectionStatusChanged += OnReconnectionStatusChanged;
                }
                else
                {
                    // Fallback to direct connection
                    _modbusClient = new ModbusClient();
                    _modbusClient.ConnectionStatusChanged += OnConnectionStatusChanged;
                    await _modbusClient.ConnectAsync(_ipAddress, _port, _unitId);
                }

                // Start the data reading loop - but let BackgroundDataService handle the actual reading
                await MonitoringLoop(_readCancellationTokenSource.Token);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[PLC {_ipAddress}] Failed to initialize: {ex.Message}");
                IsConnectionDown = true;
            }
        }

        private async Task MonitoringLoop(CancellationToken token)
        {
            // This loop now only monitors UI updates, actual data reading is done by BackgroundDataService
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (_modbusClient != null)
                    {
                        IsConnectionDown = !_modbusClient.IsConnected;
                        
                        // Update UI from cached data
                        MainThread.BeginInvokeOnMainThread(() => UpdateUIFromCache());
                    }
                    
                    await Task.Delay(1000, token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[PLC {_ipAddress}] Monitoring error: {ex.Message}");
                    await Task.Delay(2000, token);
                }
            }
        }

        private void UpdateUIFromCache()
        {
            try
            {
                var updatedValues = new Dictionary<string, float>();
                
                foreach (var variable in AllVariables)
                {
                    if (DataCacheService.TryGetValue(variable.ID, out float cachedValue))
                    {
                        updatedValues[variable.ID] = cachedValue;
                        System.Diagnostics.Debug.WriteLine($"[TemperatureVM] Got cached value for {variable.ID}: {cachedValue:F2}");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"[TemperatureVM] No cached value for {variable.ID}");
                    }
                }

                if (updatedValues.Any())
                {
                    System.Diagnostics.Debug.WriteLine($"[TemperatureVM] Updating UI with {updatedValues.Count} values");
                    
                    foreach (var graph in Graphs)
                    {
                        foreach (var key in graph.SeriesMap.Keys)
                        {
                            if (updatedValues.TryGetValue(key, out float value))
                            {
                                if (!graph.FullDataMap.ContainsKey(key))
                                    graph.FullDataMap[key] = new List<float>();

                                graph.FullDataMap[key].Add(value);
                                if (graph.FullDataMap[key].Count > 1000)
                                    graph.FullDataMap[key].RemoveAt(0);

                                var name = AllVariables.FirstOrDefault(v => v.ID == key)?.Name ?? key;
                                if (graph.LatestTextValues.ContainsKey(key))
                                    graph.LatestTextValues[key] = $"{name}: {value:0.00}";
                            }
                        }

                        UpdateChartSeries(graph);
                        UpdateTextValues(graph);
                    }

                    LastTimestamp = DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"[TemperatureVM] No updated values found in cache");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[PLC {_ipAddress}] UI update error: {ex.Message}");
            }
        }

        private void InitializeVariablesAndGraphs(PLCConfig config)
        {
            foreach (var variable in config.Variables)
            {
                if (variable.IsWritable)
                {
                    WritableVariableWrapper? wrapper = null;
                    wrapper = new WritableVariableWrapper
                    {
                        Variable = variable,
                        Value = string.Empty,
                        WriteCommand = new Command(async () => await WriteVariableAsync(wrapper))
                    };
                    WritableVariableWrappers.Add(wrapper);
                }
            }

            foreach (var group in config.GraphGroups)
            {
                var graph = new GraphViewModel
                {
                    Title = group.Name,
                    Parent = this,
                    YAxisUnit = group.YAxisUnit
                };

                foreach (var varId in group.VariableIDs)
                {
                    var variable = config.Variables.FirstOrDefault(v => v.ID == varId);
                    if (variable == null) continue;

                    graph.SeriesMap[varId] = new ObservableCollection<ObservableValue>();
                    graph.FullDataMap[varId] = new List<float>();
                    if (variable.ShowAsText)
                        graph.LatestTextValues[varId] = "--";
                }

                Graphs.Add(graph);
            }
        }

        private void UpdateTextValues(GraphViewModel graph)
        {
            graph.TextValueItems.Clear();
            foreach (var pair in graph.LatestTextValues)
                graph.TextValueItems.Add(pair.Value);
        }

        private void UpdateChartSeries(GraphViewModel graph)
        {
            foreach (var key in graph.SeriesMap.Keys)
            {
                graph.SeriesMap[key].Clear();
                foreach (var val in graph.FullDataMap[key].TakeLast(DisplayedItemCount))
                    graph.SeriesMap[key].Add(new ObservableValue(val));
            }
        }

        private async Task WriteVariableAsync(WritableVariableWrapper wrapper)
        {
            if (wrapper.Variable.Registers.Count < 2 || _modbusClient?.IsConnected != true)
                return;

            if (float.TryParse(wrapper.Value, out float value))
            {
                try
                {
                    await _modbusClient.WriteReferenceTemperatureAsync(value, wrapper.Variable.Registers[0]);
                    await Toast.Make($"Zápis premennej {wrapper.Variable.Name}: {value:0.0} {wrapper.Variable.Unit}").Show();
                }
                catch
                {
                    await Toast.Make($"Zápis premennej {wrapper.Variable.Name} zlyhal").Show();
                }
            }
        }

        private void OnConnectionStatusChanged(bool isConnected)
        {
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                if (!isConnected && _lastConnectionState)
                {
                    // PLC disconnected
                    await NotificationService.ShowPLCDisconnectedAsync(Title);
                    IsConnectionDown = true;
                }
                else if (isConnected && !_lastConnectionState)
                {
                    // PLC reconnected
                    await NotificationService.ShowPLCReconnectedAsync(Title);
                    IsConnectionDown = false;
                }

                _lastConnectionState = isConnected;
            });
        }

        private void OnReconnectionStatusChanged(string status)
        {
            Debug.WriteLine($"[PLC {_ipAddress}] Reconnection: {status}");
            // You can update UI here if needed
        }

        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public void Dispose()
        {
            try
            {
                _readCancellationTokenSource?.Cancel();
            }
            catch { }

            try
            {
                if (_modbusClient != null)
                {
                    _modbusClient.ConnectionStatusChanged -= OnConnectionStatusChanged;
                    _modbusClient.ReconnectionStatusChanged -= OnReconnectionStatusChanged;
                    
                    // Release connection through manager instead of disposing directly
                    _connectionManager?.ReleaseConnection(_connectionKey);
                }
            }
            catch { }

            try
            {
                _readCancellationTokenSource?.Dispose();
            }
            catch { }
        }
    }
}
