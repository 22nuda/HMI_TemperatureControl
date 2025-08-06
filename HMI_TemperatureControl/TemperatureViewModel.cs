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
        public PLCVariable Variable { get; set; }
        public string Value { get; set; } = string.Empty;
        public ICommand WriteCommand { get; set; }
    }

    public class GraphViewModel
    {
        public TemperatureViewModel Parent { get; set; }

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
        private readonly ModbusClient _modbusClient;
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

        public TemperatureViewModel(PLCConfig config, int index)
        {
            _modbusClient = new ModbusClient();
            _ipAddress = config.IP;
            _port = config.Port;
            _unitId = config.ID;
            AllVariables = config.Variables.ToList();

            PLCConfig.AssignUniqueColors(AllVariables);

            Title = !string.IsNullOrEmpty(config.Name)
                ? $"{config.Name} ({config.IP})"
                : $"PLC {index + 1} ({config.IP})";

            // Subscribe to connection status changes
            _modbusClient.ConnectionStatusChanged += OnConnectionStatusChanged;

            foreach (var variable in config.Variables)
            {
                if (variable.IsWritable)
                {
                    var wrapper = new WritableVariableWrapper();
                    wrapper.Variable = variable;
                    wrapper.Value = string.Empty;
                    wrapper.WriteCommand = new Command(async () => await WriteVariableAsync(wrapper));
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

            Task.Run(async () => await TemperatureLoopAsync(config.Variables.ToList(), _readCancellationTokenSource.Token));
        }

        private async Task TemperatureLoopAsync(List<PLCVariable> variables, CancellationToken token)
        {
            Debug.WriteLine($"[PLC {_ipAddress}] Starting temperature loop with {variables.Count} variables");
            
            // Initial connection with proper error handling
            try 
            { 
                await _modbusClient.ConnectAsync(_ipAddress, _port, _unitId);
                Debug.WriteLine($"[PLC {_ipAddress}] Initial connection successful");
            } 
            catch (Exception ex)
            {
                Debug.WriteLine($"[PLC {_ipAddress}] Initial connection failed: {ex.Message}");
            }

            while (!token.IsCancellationRequested)
            {
                Debug.WriteLine($"[PLC {_ipAddress}] Loop iteration - Connected: {_modbusClient.IsConnected}");
                
                // Only proceed if connected
                if (!_modbusClient.IsConnected)
                {
                    Debug.WriteLine($"[PLC {_ipAddress}] Not connected, waiting...");
                    IsConnectionDown = true;
                    try { await Task.Delay(2000, token); } catch { break; }
                    continue;
                }

                bool success = false;
                Dictionary<string, float> newValues = new();

                try
                {
                    Debug.WriteLine($"[PLC {_ipAddress}] Starting read operations for {variables.Count} variables");
                    
                    var tasks = variables.Select(async v =>
                    {
                        if (v.Registers.Count >= 2)
                        {
                            Debug.WriteLine($"[PLC {_ipAddress}] Reading variable {v.Name} from register {v.Registers[0]}");
                            float val = await _modbusClient.ReadTemperatureFloatAsync(v.Registers[0]);
                            Debug.WriteLine($"[PLC {_ipAddress}] Variable {v.Name} = {val:F2}");
                            return (v.ID, val);
                        }
                        Debug.WriteLine($"[PLC {_ipAddress}] Skipping variable {v.Name} - insufficient registers");
                        return (v.ID, float.NaN);
                    }).ToArray();

                    var allTask = Task.WhenAll(tasks);
                    if (await Task.WhenAny(allTask, Task.Delay(3000)) == allTask)
                    {
                        foreach (var (id, val) in allTask.Result)
                        {
                            if (!float.IsNaN(val))
                            {
                                newValues[id] = val;
                                DataCacheService.UpdateValue(id, val);
                                Debug.WriteLine($"[PLC {_ipAddress}] Updated cache: {id} = {val:F2}");
                            }
                        }

                        success = true;
                        IsConnectionDown = false;
                        Debug.WriteLine($"[PLC {_ipAddress}] Read cycle completed successfully - {newValues.Count} values updated");
                    }
                    else
                    {
                        Debug.WriteLine($"[PLC {_ipAddress}] Read timeout - will rely on auto-reconnection");
                        IsConnectionDown = true;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[PLC {_ipAddress}] Read error: {ex.Message}");
                    Debug.WriteLine($"[PLC {_ipAddress}] Stack trace: {ex.StackTrace}");
                    IsConnectionDown = true;
                }

                // Update UI if successful
                if (success && newValues.Count > 0)
                {
                    Debug.WriteLine($"[PLC {_ipAddress}] Updating UI with {newValues.Count} values");
                    
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        foreach (var graph in Graphs)
                        {
                            foreach (var key in graph.SeriesMap.Keys)
                            {
                                if (newValues.TryGetValue(key, out float value))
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
                        Debug.WriteLine($"[PLC {_ipAddress}] UI updated at {LastTimestamp}");
                    });
                }
                else if (success)
                {
                    Debug.WriteLine($"[PLC {_ipAddress}] Read successful but no valid values to update");
                }

                try { await Task.Delay(1000, token); } catch { break; }
            }
            
            Debug.WriteLine($"[PLC {_ipAddress}] Temperature loop ended");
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
            if (wrapper.Variable.Registers.Count < 2 || !_modbusClient.IsConnected)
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

        private async void OnConnectionStatusChanged(bool isConnected)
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

        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public void Dispose()
        {
            try
            {
                _readCancellationTokenSource?.Cancel();
            }
            catch { /* Ignore cancellation exceptions */ }

            try
            {
                // Unsubscribe from events
                if (_modbusClient != null)
                {
                    _modbusClient.ConnectionStatusChanged -= OnConnectionStatusChanged;
                }
                _modbusClient?.Dispose(); // Now properly disposes resources
            }
            catch { /* Ignore disposal exceptions */ }

            try
            {
                _readCancellationTokenSource?.Dispose();
            }
            catch { /* Ignore disposal exceptions */ }
        }
    }
}
