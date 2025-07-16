using CommunityToolkit.Maui.Alerts;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Maui.ApplicationModel;
using SkiaSharp;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace HMI_TemperatureControl
{
    public class ReferenceWrittenEventArgs : EventArgs
    {
        public float Value { get; set; }
        public ReferenceWrittenEventArgs(float value) => Value = value;
    }

    public class TemperatureViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly ModbusClient _modbusClient;
        private CancellationTokenSource _readCancellationTokenSource = new();
        private int _displayedItemCount = 60;

        private string _ipAddress = string.Empty;
        private int _port = 502;
        private byte _unitId = 1;
        private List<PLCVariable> _variables = new();

        private float _currentTemperature = 0;
        private float _referenceTemperature = 0;
        private bool _isConnectionDown = false;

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

        public float CurrentTemperature
        {
            get => _currentTemperature;
            set
            {
                if (_currentTemperature != value)
                {
                    _currentTemperature = value;
                    OnPropertyChanged(nameof(CurrentTemperature));
                }
            }
        }

        public float ReferenceTemperature
        {
            get => _referenceTemperature;
            set
            {
                if (_referenceTemperature != value)
                {
                    _referenceTemperature = value;
                    OnPropertyChanged(nameof(ReferenceTemperature));
                }
            }
        }

        public string NewReferenceValue
        {
            get => _newReferenceValue;
            set
            {
                if (_newReferenceValue != value)
                {
                    _newReferenceValue = value;
                    OnPropertyChanged(nameof(NewReferenceValue));
                }
            }
        }
        private string _newReferenceValue = string.Empty;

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
        private string _lastTimestamp = string.Empty;

        public ICommand WriteReferenceCommand { get; }

        public ObservableCollection<ObservableValue> TemperatureData { get; } = new();
        public ObservableCollection<ObservableValue> ReferenceSeriesData { get; } = new();
        public List<float> FullTemperatureData { get; } = new();
        public List<float> FullReferenceData { get; } = new();
        public List<int> AvailableItemCounts { get; } = new() { 30, 50, 100, 200 };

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

        public ISeries[] TemperatureSeries => new ISeries[]
        {
            new LineSeries<ObservableValue> { Values = TemperatureData, Fill = null, GeometrySize = 6, Name = "Teplota", LineSmoothness = 0,
                                              Stroke = new SolidColorPaint(SKColors.Yellow, 2) },
            new LineSeries<ObservableValue> { Values = ReferenceSeriesData, Fill = null, GeometrySize = 0, Name = "Referenčná",
                                              Stroke = new SolidColorPaint(SKColors.Red, 2) }
        };

        public Axis[] XAxes => new Axis[] { new Axis { LabelsRotation = 0, IsVisible = false } };
        public Axis[] YAxes => new Axis[]
{
    new Axis
    {
        Name = "°C",
        LabelsPaint = new SolidColorPaint(SKColors.White),
        NamePaint = new SolidColorPaint(SKColors.White)
        // MinLimit = 0,
        // MaxLimit = 40
    }
};


        public string Title { get; private set; } = string.Empty;
        public bool HasReference => _variables.Count >= 2;

        public event EventHandler<ReferenceWrittenEventArgs>? ReferenceWritten;
        public event PropertyChangedEventHandler? PropertyChanged;

        public TemperatureViewModel(PLCConfig config, int index)
        {
            _modbusClient = new ModbusClient();
            _ipAddress = config.IP;
            _port = config.Port;
            _unitId = config.ID;
            _variables = config.Variables.ToList();

            Title = !string.IsNullOrEmpty(config.Name)
                        ? $"{config.Name} ({config.IP})"
                        : $"PLC {index + 1} ({config.IP})";

            WriteReferenceCommand = new Command(async () => await WriteReferenceAsync());
            Task.Run(async () => await TemperatureLoopAsync(_readCancellationTokenSource.Token));
        }

        private async Task TemperatureLoopAsync(CancellationToken token)
        {
            try { await _modbusClient.ConnectAsync(_ipAddress, _port, _unitId); } catch { }

            while (!token.IsCancellationRequested)
            {
                if (!_modbusClient.IsConnected)
                {
                    try { await _modbusClient.ConnectAsync(_ipAddress, _port, _unitId); } catch { }
                }

                bool success = false;
                float[] values = new float[_variables.Count];

                try
                {
                    var tasks = _variables.Select(async v =>
                    {
                        if (v.Registers.Count >= 2)
                            return await _modbusClient.ReadTemperatureFloatAsync(v.Registers[0]);
                        return float.NaN;
                    }).ToArray();

                    var allTask = Task.WhenAll(tasks);
                    if (await Task.WhenAny(allTask, Task.Delay(1000)) == allTask)
                    {
                        values = allTask.Result;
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
                    if (values.Length > 0)
                    {
                        CurrentTemperature = values[0];
                        FullTemperatureData.Add(values[0]);
                    }
                    if (values.Length > 1)
                    {
                        ReferenceTemperature = values[1];
                        FullReferenceData.Add(values[1]);
                    }

                    if (FullTemperatureData.Count > 1000) FullTemperatureData.RemoveAt(0);
                    if (FullReferenceData.Count > 1000) FullReferenceData.RemoveAt(0);

                    TemperatureData.Add(new ObservableValue(CurrentTemperature));
                    ReferenceSeriesData.Add(new ObservableValue(ReferenceTemperature));
                    if (TemperatureData.Count > DisplayedItemCount)
                        TemperatureData.RemoveAt(0);
                    if (ReferenceSeriesData.Count > DisplayedItemCount)
                        ReferenceSeriesData.RemoveAt(0);

                    LastTimestamp = DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy");
                });

                try { await Task.Delay(1000, token); } catch { break; }
            }
        }

        private async Task WriteReferenceAsync()
        {
            if (!_modbusClient.IsConnected) return;
            if (_variables.Count < 2 || _variables[1].Registers.Count < 2) return;

            if (float.TryParse(NewReferenceValue, out float value))
            {
                try
                {
                    await _modbusClient.WriteReferenceTemperatureAsync(value, _variables[1].Registers[0]);
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        ReferenceTemperature = value;
                        ReferenceWritten?.Invoke(this, new ReferenceWrittenEventArgs(value));
                    });
                }
                catch
                {
                    await Toast.Make("Nepodarilo sa zapísať referenciu.").Show();
                }
            }
        }

        private void UpdateChartSeries()
        {
            TemperatureData.Clear();
            ReferenceSeriesData.Clear();
            foreach (var t in FullTemperatureData.TakeLast(DisplayedItemCount))
                TemperatureData.Add(new ObservableValue(t));
            foreach (var r in FullReferenceData.TakeLast(DisplayedItemCount))
                ReferenceSeriesData.Add(new ObservableValue(r));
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