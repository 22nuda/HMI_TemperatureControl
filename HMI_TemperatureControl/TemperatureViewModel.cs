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

        public ReferenceWrittenEventArgs(float value)
        {
            Value = value;
        }
    }

    public class TemperatureViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly ModbusClient _modbusClient;
        private CancellationTokenSource _readCancellationTokenSource;
        private int _displayedItemCount = 60;

        private float _currentTemperature = 0;
        private float _referenceTemperature = 0;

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

        private string _newReferenceValue = string.Empty;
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

        public ICommand WriteReferenceCommand { get; }

        public ObservableCollection<ObservableValue> TemperatureData { get; } = new();
        public ObservableCollection<ObservableValue> ReferenceSeriesData { get; } = new();

        public List<float> FullTemperatureData { get; } = new();
        public List<float> FullReferenceData { get; } = new();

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
            new LineSeries<ObservableValue>
            {
                Values = TemperatureData,
                Fill = null,
                GeometrySize = 4,
                Name = "Teplota"
            },
            new LineSeries<ObservableValue>
            {
                Values = ReferenceSeriesData,
                Fill = null,
                GeometrySize = 0,
                Stroke = new SolidColorPaint(SKColors.Red, 2),
                Name = "Referenčná"
            }
        };

        public Axis[] XAxes => new Axis[]
        {
            new Axis { LabelsRotation = 0, IsVisible = false }
        };

        public Axis[] YAxes => new Axis[]
        {
            new Axis
            {
                Name = "°C",
                LabelsPaint = new SolidColorPaint(SKColors.Black),
                NamePaint = new SolidColorPaint(SKColors.Black),
                MinLimit = 0,
                MaxLimit = 40
            }
        };

        public event EventHandler<ReferenceWrittenEventArgs>? ReferenceWritten;
        public event PropertyChangedEventHandler? PropertyChanged;

        public TemperatureViewModel(ModbusClient modbusClient)
        {
            _modbusClient = modbusClient;
            _readCancellationTokenSource = new CancellationTokenSource();
            Task.Run(async () => await TemperatureLoopAsync(_readCancellationTokenSource.Token));
            WriteReferenceCommand = new Command(async () => await WriteReferenceAsync());
        }

        private async Task TemperatureLoopAsync(CancellationToken token)
        {
            try { await _modbusClient.ConnectAsync("192.168.0.10"); } catch {}

            while (!token.IsCancellationRequested)
            {
                bool added = false;

                if (!_modbusClient.IsConnected)
                {
                    try { await _modbusClient.ConnectAsync("192.168.0.10"); } catch {}
                }

                if (_modbusClient.IsConnected)
                {
                    try
                    {
                        float temp = await _modbusClient.ReadTemperatureFloatAsync(0);
                        float reference = await _modbusClient.ReadReferenceTemperatureAsync();

                        try
                        {
                            MainThread.BeginInvokeOnMainThread(() =>
                            {
                                CurrentTemperature = temp;
                                ReferenceTemperature = reference;

                                FullTemperatureData.Add(temp);
                                FullReferenceData.Add(reference);
                                TrimData();
                                UpdateChartSeries();
                            });
                            added = true;
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"[UI ERROR] {ex.Message}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"[Modbus ERROR] {ex.Message}");
                        _modbusClient.Disconnect();
                    }
                }

                if (!added)
                {
                    try
                    {
                        if (FullTemperatureData.Count > 0)
                        {
                            float lastTemp = FullTemperatureData.Last();
                            float lastRef = FullReferenceData.Last();

                            MainThread.BeginInvokeOnMainThread(() =>
                            {
                                Debug.WriteLine("[Fallback] Pridávam poslednú známu hodnotu.");
                                FullTemperatureData.Add(lastTemp);
                                FullReferenceData.Add(lastRef);
                                TrimData();
                                UpdateChartSeries();
                            });
                        }
                        else
                        {
                            Debug.WriteLine("[Fallback] Žiadna predchádzajúca hodnota k dispozícii.");
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"[Fallback ERROR] {ex.Message}");
                    }
                }

                try { await Task.Delay(1000, token); } catch { break; }
            }
        }

        private void TrimData()
        {
            if (FullTemperatureData.Count > 1000) FullTemperatureData.RemoveAt(0);
            if (FullReferenceData.Count > 1000) FullReferenceData.RemoveAt(0);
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