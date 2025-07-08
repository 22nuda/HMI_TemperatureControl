using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.Measure;
using SkiaSharp;

namespace HMI_TemperatureControl
{
    public class TemperatureViewModel : INotifyPropertyChanged
    {
        private readonly ModbusClient _modbusClient;
        private readonly Timer _timer;
        private readonly int _maxItems = 10;

        public ObservableCollection<double> TemperatureData { get; } = new();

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

        public ISeries[] TemperatureSeries => new ISeries[]
        {
            new LineSeries<double>
            {
                Values = TemperatureData,
                Fill = null,
                GeometrySize = 4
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

        public TemperatureViewModel(ModbusClient modbusClient)
        {
            _modbusClient = modbusClient;
            _modbusClient.Connect("192.168.0.10"); // ← Uprav IP ak treba
            _timer = new Timer(UpdateTemperature, null, 0, 500); // každých 0.1 s
        }

        private void UpdateTemperature(object? state)
        {
            if (!_modbusClient.IsConnected) return;

            try
            {
                // Čítame poslednú teplotu zo spodku FIFO (register 98 a 99)
                float temperature = _modbusClient.ReadTemperatureFloat(0);

                App.Current.Dispatcher.Dispatch(() =>
                {
                    CurrentTemperature = temperature;

                    if (TemperatureData.Count >= _maxItems)
                        TemperatureData.RemoveAt(0);

                    TemperatureData.Add(temperature);
                });
            }
            catch (Exception)
            {
                // Môžeš logovať chybu, ak chceš
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
