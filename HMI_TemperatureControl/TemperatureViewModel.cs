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

        public string Title { get; private set; } = string.Empty;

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
                    UpdateChartSeries();
                }
            }
        }

        public List<int> AvailableItemCounts { get; } = new() { 30, 50, 100, 200 };

        public ObservableCollection<WritableVariableWrapper> WritableVariableWrappers { get; } = new();
        public ObservableCollection<string> TextValueItems { get; } = new();

        public Dictionary<string, ObservableCollection<ObservableValue>> SeriesMap { get; } = new();
        public Dictionary<string, List<float>> FullDataMap { get; } = new();
        private Dictionary<string, string> LatestTextValues { get; } = new();

        public ISeries[] TemperatureSeries =>
            SeriesMap.Select((kvp, index) =>
            {
                var color = SeriesColors[index % SeriesColors.Length];
                return new LineSeries<ObservableValue>
                {
                    Values = kvp.Value,
                    Fill = null,
                    GeometrySize = 6,
                    Name = kvp.Key,
                    LineSmoothness = 0,
                    Stroke = new SolidColorPaint(color, 2),
                    GeometryFill = new SolidColorPaint(color),
                    GeometryStroke = new SolidColorPaint(color)
                };
            }).ToArray();

        private static readonly SKColor[] SeriesColors = new[]
        {
            SKColors.Yellow, SKColors.Red, SKColors.Green,
            SKColors.Cyan, SKColors.Magenta, SKColors.Orange,
            SKColors.Blue, SKColors.Violet
        };

        public Axis[] XAxes => new Axis[] { new Axis { LabelsRotation = 0, IsVisible = false } };
        public Axis[] YAxes => new Axis[]
        {
            new Axis
            {
                Name = "°C",
                LabelsPaint = new SolidColorPaint(SKColors.White),
                NamePaint = new SolidColorPaint(SKColors.White)
            }
        };

        public event PropertyChangedEventHandler? PropertyChanged;

        private List<PLCVariable> allVariables = new();

        public TemperatureViewModel(PLCConfig config, int index)
        {
            _modbusClient = new ModbusClient();
            _ipAddress = config.IP;
            _port = config.Port;
            _unitId = config.ID;
            allVariables = config.Variables.ToList();

            Title = !string.IsNullOrEmpty(config.Name)
                ? $"{config.Name} ({config.IP})"
                : $"PLC {index + 1} ({config.IP})";

            foreach (var variable in config.Variables)
            {
                if (variable.ShowInGraph)
                {
                    SeriesMap[variable.Name] = new ObservableCollection<ObservableValue>();
                    FullDataMap[variable.Name] = new List<float>();
                }

                if (variable.IsWritable)
                {
                    var wrapper = new WritableVariableWrapper
                    {
                        Variable = variable,
                        Value = string.Empty
                    };

                    wrapper.WriteCommand = new Command(async () =>
                    {
                        await WriteVariableAsync(wrapper);
                    });

                    WritableVariableWrappers.Add(wrapper);
                }

                if (variable.ShowAsText)
                {
                    LatestTextValues[variable.Name] = "--";
                }
            }

            Task.Run(async () => await TemperatureLoopAsync(config.Variables.ToList(), _readCancellationTokenSource.Token));
        }

        private async Task TemperatureLoopAsync(List<PLCVariable> variables, CancellationToken token)
        {
            try { await _modbusClient.ConnectAsync(_ipAddress, _port, _unitId); } catch { }

            while (!token.IsCancellationRequested)
            {
                if (!_modbusClient.IsConnected)
                {
                    try { await _modbusClient.ConnectAsync(_ipAddress, _port, _unitId); } catch { }
                }

                bool success = false;
                Dictionary<string, float> newValues = new();

                try
                {
                    var tasks = variables.Select(async v =>
                    {
                        if (v.Registers.Count >= 2)
                        {
                            float val = await _modbusClient.ReadTemperatureFloatAsync(v.Registers[0]);
                            return (v.Name, val);
                        }
                        return (v.Name, float.NaN);
                    }).ToArray();

                    var allTask = Task.WhenAll(tasks);
                    if (await Task.WhenAny(allTask, Task.Delay(1000)) == allTask)
                    {
                        foreach (var (name, val) in allTask.Result)
                            newValues[name] = val;

                        success = true;
                        IsConnectionDown = false;
                    }
                    else
                    {
                        Debug.WriteLine("[TIMEOUT] Čítanie údajov z PLC");
                        _modbusClient.Disconnect();
                        IsConnectionDown = true;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[Modbus ERROR] {ex.Message}");
                    _modbusClient.Disconnect();
                    IsConnectionDown = true;
                }

                if (!success)
                {
                    try { await Task.Delay(1000, token); } catch { break; }
                    continue;
                }

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    foreach (var (key, value) in newValues)
                    {
                        if (SeriesMap.ContainsKey(key))
                        {
                            FullDataMap[key].Add(value);
                            if (FullDataMap[key].Count > 1000)
                                FullDataMap[key].RemoveAt(0);
                        }

                        if (LatestTextValues.ContainsKey(key))
                        {
                            LatestTextValues[key] = $"{key}: {value:0.00}";
                        }
                    }

                    UpdateChartSeries();
                    UpdateTextValues();
                    LastTimestamp = DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy");
                });

                try { await Task.Delay(1000, token); } catch { break; }
            }
        }

        private void UpdateTextValues()
        {
            TextValueItems.Clear();
            foreach (var pair in LatestTextValues)
                TextValueItems.Add(pair.Value);
        }

        private void UpdateChartSeries()
        {
            foreach (var key in SeriesMap.Keys)
            {
                SeriesMap[key].Clear();
                foreach (var val in FullDataMap[key].TakeLast(DisplayedItemCount))
                    SeriesMap[key].Add(new ObservableValue(val));
            }
        }

        private async Task WriteVariableAsync(WritableVariableWrapper wrapper)
        {
            Debug.WriteLine($"[TEST] Klik na zápis pre ID: {wrapper.Variable.ID}");

            if (wrapper.Variable.Registers.Count < 2 || !_modbusClient.IsConnected)
            {
                Debug.WriteLine($"[ERROR] Premenná {wrapper.Variable.Name} má neplatné registre alebo PLC nie je pripojené.");
                return;
            }

            if (float.TryParse(wrapper.Value, out float value))
            {
                try
                {
                    Debug.WriteLine($"[WRITE] Pokus o zápis {value} do registrov: {string.Join(",", wrapper.Variable.Registers)}");
                    await _modbusClient.WriteReferenceTemperatureAsync(value, wrapper.Variable.Registers[0]);
                    await Toast.Make($"Zápis premennej {wrapper.Variable.Name}: {value:0.0} {wrapper.Variable.Unit}").Show();
                }
                catch
                {
                    await Toast.Make($"Zápis premennej {wrapper.Variable.Name} zlyhal").Show();
                }
            }
            else
            {
                Debug.WriteLine($"[ERROR] Neplatná hodnota pre zápis: {wrapper.Value}");
            }
        }

        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public void Dispose()
        {
            _readCancellationTokenSource.Cancel();
            _modbusClient.Disconnect();
        }
    }
}
