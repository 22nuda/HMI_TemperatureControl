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
            set { if (_currentTemperature != value) { _currentTemperature = value; OnPropertyChanged(nameof(CurrentTemperature)); } }
        }

        public float ReferenceTemperature
        {
            get => _referenceTemperature;
            set { if (_referenceTemperature != value) { _referenceTemperature = value; OnPropertyChanged(nameof(ReferenceTemperature)); } }
        }

        private string _newReferenceValue = string.Empty;
        public string NewReferenceValue
        {
            get => _newReferenceValue;
            set { if (_newReferenceValue != value) { _newReferenceValue = value; OnPropertyChanged(nameof(NewReferenceValue)); } }
        }

        private string _lastTimestamp = string.Empty;
        public string LastTimestamp
        {
            get => _lastTimestamp;
            set { if (_lastTimestamp != value) { _lastTimestamp = value; OnPropertyChanged(nameof(LastTimestamp)); } }
        }

        public ICommand WriteReferenceCommand { get; }

        public ObservableCollection<ObservableValue> TemperatureData { get; } = new();
        public ObservableCollection<ObservableValue> ReferenceSeriesData { get; } = new();
        public List<float> FullTemperatureData { get; } = new();
        public List<float> FullReferenceData { get; } = new();
        public List<int> AvailableItemCounts { get; } = new() { 30, 50, 100, 200 };

        public int DisplayedItemCount
        {
            get => _displayedItemCount;
            set { if (_displayedItemCount != value) { _displayedItemCount = value; OnPropertyChanged(nameof(DisplayedItemCount)); UpdateChartSeries(); } }
        }

        public ISeries[] TemperatureSeries => new ISeries[]
        {
            new LineSeries<ObservableValue> { Values = TemperatureData, Fill = null, GeometrySize = 6, Name = "Teplota", LineSmoothness = 0, Stroke = new SolidColorPaint(SKColors.Yellow, 2) },
            new LineSeries<ObservableValue> { Values = ReferenceSeriesData, Fill = null, GeometrySize = 0, Stroke = new SolidColorPaint(SKColors.Red, 2), Name = "Referenčná" }
        };

        public Axis[] XAxes => new Axis[] { new Axis { LabelsRotation = 0, IsVisible = false } };
        public Axis[] YAxes => new Axis[] { new Axis { Name = "°C", LabelsPaint = new SolidColorPaint(SKColors.White), NamePaint = new SolidColorPaint(SKColors.White), MinLimit = 0, MaxLimit = 40 } };

        public event EventHandler<ReferenceWrittenEventArgs>? ReferenceWritten;
        public event PropertyChangedEventHandler? PropertyChanged;

        public TemperatureViewModel(ModbusClient modbusClient)
        {
            _modbusClient = modbusClient;
            WriteReferenceCommand = new Command(async () => await WriteReferenceAsync());
            Task.Run(async () => await TemperatureLoopAsync(_readCancellationTokenSource.Token));
        }

        private async Task TemperatureLoopAsync(CancellationToken token)
        {
            try { await _modbusClient.ConnectAsync("192.168.0.10"); } catch { }

            while (!token.IsCancellationRequested)
            {
                if (!_modbusClient.IsConnected)
                {
                    try { await _modbusClient.ConnectAsync("192.168.0.10"); } catch { }
                }

                bool success = false;
                float temp = 0f;
                float reference = 0f;

                try
                {
                    var tempTask = _modbusClient.ReadTemperatureFloatAsync(0);
                    var refTask = _modbusClient.ReadReferenceTemperatureAsync();

                    if (await Task.WhenAny(tempTask, Task.Delay(1000)) == tempTask &&
                        await Task.WhenAny(refTask, Task.Delay(1000)) == refTask)
                    {
                        temp = tempTask.Result;
                        reference = refTask.Result;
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
                    await Task.Delay(1000, token);
                    continue;
                }

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    CurrentTemperature = temp;
                    ReferenceTemperature = reference;

                    FullTemperatureData.Add(temp);
                    FullReferenceData.Add(reference);

                    if (FullTemperatureData.Count > 1000) FullTemperatureData.RemoveAt(0);
                    if (FullReferenceData.Count > 1000) FullReferenceData.RemoveAt(0);

                    TemperatureData.Add(new ObservableValue(temp));
                    ReferenceSeriesData.Add(new ObservableValue(reference));

                    if (TemperatureData.Count > DisplayedItemCount)
                        TemperatureData.RemoveAt(0);
                    if (ReferenceSeriesData.Count > DisplayedItemCount)
                        ReferenceSeriesData.RemoveAt(0);

                    LastTimestamp = DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy");
                });

                try { await Task.Delay(1000, token); } catch { break; }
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

        private async Task WriteReferenceAsync()
        {
            if (!_modbusClient.IsConnected) return;
            if (float.TryParse(NewReferenceValue, out float value))
            {
                try
                {
                    await _modbusClient.WriteReferenceTemperatureAsync(value);
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        ReferenceTemperature = value;
                        ReferenceWritten?.Invoke(this, new ReferenceWrittenEventArgs(value));
                    });
                }
                catch { await Toast.Make("Nepodarilo sa zapísať referenciu.").Show(); }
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
