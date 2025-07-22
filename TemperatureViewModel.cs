
using CommunityToolkit.Maui.Alerts;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Maui.Graphics;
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
    public class TemperatureViewModel : INotifyPropertyChanged
    {
        private readonly ModbusClient _modbusClient;
        private readonly PLCConfig _config;
        private readonly CancellationTokenSource _cancellationTokenSource = new();

        public ObservableCollection<ISeries> Series { get; set; } = new();
        public ObservableCollection<Axis> XAxes { get; set; }
        public ObservableCollection<Axis> YAxes { get; set; }

        public ObservableCollection<PLCVariable> Variables => _config.Variables;
        public string PLCName => _config.Name;
        public bool HasGraph => _config.Variables.Any(v => v.ShowInGraph);
        public bool HasWritable => _config.Variables.Any(v => v.IsWritable);

        private int _displayedItemCount = 60;
        public int DisplayedItemCount
        {
            get => _displayedItemCount;
            set
            {
                _displayedItemCount = value;
                UpdateChartSeries();
                OnPropertyChanged(nameof(DisplayedItemCount));
            }
        }

        private List<List<float>> fullSeriesData = new();
        public ICommand WriteVariableCommand { get; }

        public TemperatureViewModel(ModbusClient modbusClient, PLCConfig config)
        {
            _modbusClient = modbusClient;
            _config = config;

            XAxes = new ObservableCollection<Axis> { new Axis { Name = "Vzorky" } };
            YAxes = new ObservableCollection<Axis> { new Axis { Name = "Hodnota", MinLimit = 0, MaxLimit = 100 } };

            WriteVariableCommand = new Command<PLCVariable>(async (variable) => await WriteVariableAsync(variable));

            InitSeries();
            _ = TemperatureLoopAsync();
        }

        private void InitSeries()
        {
            Series.Clear();
            fullSeriesData.Clear();

            var colors = new[] { SKColors.Yellow, SKColors.Red, SKColors.Green, SKColors.Orange, SKColors.Cyan, SKColors.Magenta, SKColors.BlueViolet };

            int colorIndex = 0;
            foreach (var variable in _config.Variables.Where(v => v.ShowInGraph))
            {
                var values = new ObservableCollection<ObservableValue>();
                fullSeriesData.Add(new List<float>());

                var lineSeries = new LineSeries<ObservableValue>
                {
                    Name = variable.Name,
                    Values = values,
                    Stroke = new SolidColorPaint(colors[colorIndex % colors.Length], 2),
                    GeometrySize = colorIndex == 0 ? 6 : 0
                };
                Series.Add(lineSeries);
                colorIndex++;
            }
        }

        private async Task TemperatureLoopAsync()
        {
            while (!_cancellationTokenSource.Token.IsCancellationRequested)
            {
                try
                {
                    var validVariables = _config.Variables
                        .Where(v => v?.Registers != null && v.Registers.Count > 0)
                        .ToList();

                    if (validVariables.Count == 0)
                    {
                        Debug.WriteLine($">> Žiadna platná premenná pre PLC {PLCName}.");
                        await Task.Delay(1000);
                        continue;
                    }

                    var values = await Task.WhenAll(validVariables.Select(v =>
                        _modbusClient.ReadTemperatureFloatAsync((ushort)v.Registers[0])));

                    for (int i = 0; i < values.Length; i++)
                    {
                        validVariables[i].Value = values[i];
                    }

                    int graphIndex = 0;
                    foreach (var variable in validVariables)
                    {
                        if (variable.ShowInGraph)
                        {
                            fullSeriesData[graphIndex].Add(variable.Value);
                            if (fullSeriesData[graphIndex].Count > DisplayedItemCount)
                                fullSeriesData[graphIndex].RemoveAt(0);
                            graphIndex++;
                        }
                    }

                    UpdateChartSeries();
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($">> CHYBA pri čítaní z PLC {PLCName}: {ex.Message}");

                    foreach (var v in _config.Variables)
                    {
                        if (v?.Registers == null)
                            Debug.WriteLine($">> VAR '{v?.Name}' má Registers = NULL");
                        else if (v.Registers.Count == 0)
                            Debug.WriteLine($">> VAR '{v.Name}' má Registers prázdne");
                    }
                }

                await Task.Delay(1000);
            }
        }

        private void UpdateChartSeries()
        {
            for (int i = 0; i < Series.Count; i++)
            {
                if (Series[i] is LineSeries<ObservableValue> lineSeries)
                {
                    lineSeries.Values = new ObservableCollection<ObservableValue>(
                        fullSeriesData[i].Select(v => new ObservableValue(v)));
                }
            }
        }

        private async Task WriteVariableAsync(PLCVariable variable)
        {
            if (float.TryParse(variable.NewValue, out float value))
            {
                try
                {
                    await _modbusClient.WriteReferenceTemperatureAsync(value, (ushort)variable.Registers[0]);
                    variable.Value = value;
                    await Toast.Make($"Hodnota {variable.Name} bola úspešne zapísaná.").Show();
                }
                catch
                {
                    await Toast.Make($"Nepodarilo sa zapísať hodnotu {variable.Name}.").Show();
                }
            }
            else
            {
                await Toast.Make("Zadaná hodnota nie je platné číslo.").Show();
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
