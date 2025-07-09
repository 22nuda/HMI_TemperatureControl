using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace HMI_TemperatureControl
{
    public class TemperatureViewModel : INotifyPropertyChanged
    {
        private readonly ModbusClient _modbusClient;
        private readonly Timer _timer;
        private readonly int _maxItems = 60;

        public ObservableCollection<double> TemperatureData { get; } = new();
        public ObservableCollection<double> ReferenceSeriesData { get; } = new();

        private double _currentTemperature;
        public double CurrentTemperature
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

        private double _referenceTemperature;
        public double ReferenceTemperature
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

        private string _newReferenceValue = "25";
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

        public ISeries[] TemperatureSeries => new ISeries[]
        {
            new LineSeries<double>
            {
                Values = TemperatureData,
                Fill = null,
                GeometrySize = 4,
                Name = "Teplota"
            },
            new LineSeries<double>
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

        public Command WriteReferenceCommand { get; }

        public TemperatureViewModel(ModbusClient modbusClient)
        {
            _modbusClient = modbusClient;
            _modbusClient.Connect("192.168.0.10");

            _timer = new Timer(UpdateTemperature, null, 0, 1000); // 1000 ms = 1s
            WriteReferenceCommand = new Command(WriteReference);
        }

        private void UpdateTemperature(object? state)
        {
            if (!_modbusClient.IsConnected) return;

            try
            {
                float temperature = _modbusClient.ReadTemperatureFloat(0);     // z registrov 0 a 1
                float reference = _modbusClient.ReadTemperatureFloat(100);    // z registrov 100 a 101

                App.Current.Dispatcher.Dispatch(() =>
                {
                    CurrentTemperature = temperature;
                    ReferenceTemperature = reference;

                    if (TemperatureData.Count >= _maxItems)
                        TemperatureData.RemoveAt(0);
                    TemperatureData.Add(temperature);

                    if (ReferenceSeriesData.Count >= _maxItems)
                        ReferenceSeriesData.RemoveAt(0);
                    ReferenceSeriesData.Add(reference);
                });
            }
            catch (Exception)
            {
                // voliteľný logging
            }
        }

        private void WriteReference()
        {
            if (!_modbusClient.IsConnected) return;

            if (float.TryParse(NewReferenceValue, out float value))
            {
                _modbusClient.WriteReferenceTemperature(value);
                ReferenceTemperature = value;
            }
            else
            {
                // nesprávny vstup – voliteľne loguj
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
