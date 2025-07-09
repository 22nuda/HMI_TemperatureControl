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
using System.Linq;
using System.Threading;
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

    public class TemperatureViewModel : INotifyPropertyChanged
    {
        private readonly ModbusClient _modbusClient;
        private readonly Timer _timer;
        private int _displayedItemCount = 60;

        private float _currentTemperature;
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

        private float _referenceTemperature;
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
            new Axis
            {
                LabelsRotation = 0,
                IsVisible = false
            }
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

        public TemperatureViewModel(ModbusClient modbusClient)
        {
            _modbusClient = modbusClient;
            _modbusClient.Connect("192.168.0.10");
            WriteReferenceCommand = new Command(WriteReference);
            _timer = new Timer(UpdateTemperature, null, 0, 1000);
        }

        private void UpdateTemperature(object? state)
        {
            if (!_modbusClient.IsConnected) return;

            try
            {
                float temperature = _modbusClient.ReadTemperatureFloat(0);
                float reference = _modbusClient.ReadReferenceTemperature();

                App.Current.Dispatcher.Dispatch(() =>
                {
                    CurrentTemperature = temperature;
                    ReferenceTemperature = reference;

                    FullTemperatureData.Add(temperature);
                    FullReferenceData.Add(reference);

                    if (FullTemperatureData.Count > 1000) FullTemperatureData.RemoveAt(0);
                    if (FullReferenceData.Count > 1000) FullReferenceData.RemoveAt(0);

                    UpdateChartSeries();
                });
            }
            catch (Exception)
            {
                // voliteľné logovanie
            }
        }

        private void UpdateChartSeries()
        {
            TemperatureData.Clear();
            ReferenceSeriesData.Clear();

            var tempSlice = FullTemperatureData.TakeLast(DisplayedItemCount);
            var refSlice = FullReferenceData.TakeLast(DisplayedItemCount);

            foreach (var t in tempSlice) TemperatureData.Add(new ObservableValue(t));
            foreach (var r in refSlice) ReferenceSeriesData.Add(new ObservableValue(r));
        }

        private void WriteReference()
        {
            if (!_modbusClient.IsConnected) return;

            if (float.TryParse(NewReferenceValue, out float value))
            {
                _modbusClient.WriteReferenceTemperature(value);
                ReferenceTemperature = value;

                ReferenceWritten?.Invoke(this, new ReferenceWrittenEventArgs(value));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
