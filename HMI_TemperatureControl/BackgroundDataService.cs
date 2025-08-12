using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HMI_TemperatureControl
{
    public class BackgroundDataService : IDisposable
    {
        private readonly CancellationTokenSource _cts = new();
        private readonly ModbusClient _modbusClient = new();
        private readonly List<PLCConfig> _plcConfigs;
        private Task? _backgroundTask;

        public BackgroundDataService(List<PLCConfig> plcConfigs)
        {
            _plcConfigs = plcConfigs;
        }

        public void Start()
        {
            _backgroundTask = Task.Run(async () =>
            {
                while (!_cts.Token.IsCancellationRequested)
                {
                    foreach (var plc in _plcConfigs)
                    {
                        if (!_modbusClient.IsConnected)
                        {
                            try
                            {
                                await _modbusClient.ConnectAsync(plc.IP, plc.Port, plc.ID);
                            }
                            catch (Exception ex)
                            {
                                System.Diagnostics.Debug.WriteLine($"[Modbus Connect Error]: {ex.Message}");
                                continue;
                            }
                        }

                        foreach (var variable in plc.Variables)
                        {
                            if (variable.Registers.Count >= 2)
                            {
                                try
                                {
                                    float val = await _modbusClient.ReadTemperatureFloatAsync(variable.Registers[0]);
                                    DataCacheService.UpdateValue(variable.ID, val);
                                }
                                catch (Exception ex)
                                {
                                    System.Diagnostics.Debug.WriteLine($"[Modbus Read Error]: {ex.Message}");
                                }
                            }
                        }
                    }

                    await Task.Delay(1000, _cts.Token); // Načítavanie každú sekundu
                }
            }, _cts.Token);
        }

        public void Dispose()
        {
            _cts.Cancel();
            try
            {
                _backgroundTask?.Wait();
            }
            catch (AggregateException) { }

            _modbusClient.Dispose();
            _cts.Dispose();
        }
    }
}
