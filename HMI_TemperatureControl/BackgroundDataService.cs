using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HMI_TemperatureControl
{
    // Background service ktorý periodicky aktualizuje cache
    public class BackgroundDataService : BackgroundService
    {
        private readonly ILogger<BackgroundDataService>? _logger;
        private PeriodicTimer? _timer;
        private readonly TimeSpan _updateInterval = TimeSpan.FromSeconds(1);

        public BackgroundDataService(ILogger<BackgroundDataService>? logger = null)
        {
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _timer = new PeriodicTimer(_updateInterval);

            try
            {
                while (!stoppingToken.IsCancellationRequested && 
                       await _timer.WaitForNextTickAsync(stoppingToken))
                {
                    await UpdateCacheFromActiveProfile(stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                // Service je zastavovaný, to je v poriadku
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Chyba v BackgroundDataService");
            }
        }

        private async Task UpdateCacheFromActiveProfile(CancellationToken cancellationToken)
        {
            try
            {
                // Získame aktívny profil
                string? profileName = Microsoft.Maui.Storage.Preferences.Default.Get("LastProfileName", string.Empty);
                if (string.IsNullOrEmpty(profileName))
                    return;

                var profile = ProfileManager.GetProfile(profileName);
                if (profile == null || profile.PLCs == null)
                    return;

                // Pre každý PLC v profile
                foreach (var plcConfig in profile.PLCs)
                {
                    if (cancellationToken.IsCancellationRequested)
                        break;

                    await UpdatePLCData(plcConfig, cancellationToken);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Chyba pri aktualizácii cache z profilu");
            }
        }

        private async Task UpdatePLCData(PLCConfig plcConfig, CancellationToken cancellationToken)
        {
            ModbusClient? modbusClient = null;
            
            try
            {
                modbusClient = new ModbusClient();
                
                // Pripojenie s timeoutom
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));
                
                await modbusClient.ConnectAsync(plcConfig.IP, plcConfig.Port, plcConfig.ID);
                
                _logger?.LogDebug("PLC {PlcName} connection state: {State}", plcConfig.Name, true);
                
                // Èítanie premenných
                foreach (var variable in plcConfig.Variables)
                {
                    if (timeoutCts.Token.IsCancellationRequested)
                        break;

                    try
                    {
                        if (variable.Registers.Count >= 2)
                        {
                            float value = await modbusClient.ReadTemperatureFloatAsync(variable.Registers[0]);
                            DataCacheService.UpdateValue(variable.ID, value);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogDebug(ex, "Chyba pri èítaní premennej {VariableId}", variable.ID);
                    }
                }
            }
            catch (Exception ex)
            {
                // Update connection state to disconnected
                _logger?.LogDebug("PLC {PlcName} connection state: {State}", plcConfig.Name, false);
                _logger?.LogDebug(ex, "Chyba pripojenia k PLC {PlcName}", plcConfig.Name);
            }
            finally
            {
                modbusClient?.Dispose();
            }
        }

        public override void Dispose()
        {
            _timer?.Dispose();
            base.Dispose();
        }
    }
}