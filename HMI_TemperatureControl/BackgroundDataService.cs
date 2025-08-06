using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace HMI_TemperatureControl
{
    public class BackgroundDataService : BackgroundService
    {
        private readonly ILogger<BackgroundDataService>? _logger;
        private readonly IServiceProvider _serviceProvider;
        private PeriodicTimer? _timer;
        private readonly TimeSpan _updateInterval = TimeSpan.FromSeconds(2); // Slightly increased for stability
        private IConnectionManager? _connectionManager;

        public BackgroundDataService(ILogger<BackgroundDataService>? logger = null, IServiceProvider? serviceProvider = null)
        {
            _logger = logger;
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _timer = new PeriodicTimer(_updateInterval);
            _connectionManager = _serviceProvider.GetService<IConnectionManager>();

            if (_connectionManager == null)
            {
                _logger?.LogError("ConnectionManager not available in DI container");
                return;
            }

            _logger?.LogInformation("BackgroundDataService started with {Interval}s interval", _updateInterval.TotalSeconds);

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
                _logger?.LogInformation("BackgroundDataService stopping due to cancellation");
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error in BackgroundDataService");
            }
            finally
            {
                _logger?.LogInformation("BackgroundDataService stopped");
            }
        }

        private async Task UpdateCacheFromActiveProfile(CancellationToken cancellationToken)
        {
            try
            {
                // Get active profile
                string? profileName = Microsoft.Maui.Storage.Preferences.Default.Get("LastProfileName", string.Empty);
                if (string.IsNullOrEmpty(profileName))
                    return;

                var profile = ProfileManager.GetProfile(profileName);
                if (profile?.PLCs == null || !profile.PLCs.Any())
                    return;

                // Process each PLC using connection manager
                var tasks = profile.PLCs.Select(async plcConfig =>
                {
                    if (cancellationToken.IsCancellationRequested) return;

                    var connectionKey = $"{plcConfig.IP}:{plcConfig.Port}:{plcConfig.ID}";
                    
                    try
                    {
                        var client = await _connectionManager!.GetOrCreateConnectionAsync(connectionKey, plcConfig);
                        await UpdatePLCData(plcConfig, client, cancellationToken);
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogDebug(ex, "Error updating data for PLC {PLCName} ({ConnectionKey})", 
                                         plcConfig.Name, connectionKey);
                    }
                });

                await Task.WhenAll(tasks);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Error updating cache from active profile");
            }
        }

        private async Task UpdatePLCData(PLCConfig plcConfig, ModbusClient client, CancellationToken cancellationToken)
        {
            if (!client.IsConnected || client.IsReconnecting)
            {
                _logger?.LogDebug("Skipping data update for {PLCName} - not connected", plcConfig.Name);
                return;
            }

            try
            {
                var readTasks = plcConfig.Variables
                    .Where(v => v.Registers.Count >= 2)
                    .Select(async variable =>
                    {
                        try
                        {
                            if (cancellationToken.IsCancellationRequested) return;

                            var value = await client.ReadTemperatureFloatAsync(variable.Registers[0]);
                            DataCacheService.UpdateValue(variable.ID, value);
                            
                            _logger?.LogTrace("Updated {VariableID} = {Value:F2}", variable.ID, value);
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogTrace(ex, "Failed to read variable {VariableID}", variable.ID);
                        }
                    });

                // Execute with timeout
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));
                
                await Task.WhenAll(readTasks);
                
                _logger?.LogTrace("Successfully updated {Count} variables for {PLCName}", 
                                 plcConfig.Variables.Count, plcConfig.Name);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger?.LogDebug("PLC data update cancelled for {PLCName}", plcConfig.Name);
            }
            catch (Exception ex)
            {
                _logger?.LogDebug(ex, "Error reading from PLC {PLCName}", plcConfig.Name);
            }
        }

        public override void Dispose()
        {
            _timer?.Dispose();
            base.Dispose();
        }
    }
}