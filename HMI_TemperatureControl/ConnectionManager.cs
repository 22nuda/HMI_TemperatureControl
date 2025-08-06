using CommunityToolkit.Maui;
using LiveChartsCore.SkiaSharpView.Maui;
using SkiaSharp.Views.Maui.Controls.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace HMI_TemperatureControl
{
    

    public interface IConnectionManager
    {
        Task<ModbusClient> GetOrCreateConnectionAsync(string connectionKey, PLCConfig config);
        void ReleaseConnection(string connectionKey);
        bool IsConnected(string connectionKey);
        IEnumerable<(string Key, bool Connected, string Info)> GetAllConnectionStates();
        event Action<string, bool>? ConnectionStateChanged;
    }

    public class ConnectionManager : IConnectionManager, IDisposable
    {
        private readonly ConcurrentDictionary<string, ModbusClient> _connections = new();
        private readonly ConcurrentDictionary<string, int> _connectionReferences = new();
        private readonly ILogger<ConnectionManager>? _logger;
        private readonly object _lockObject = new();
        
        public event Action<string, bool>? ConnectionStateChanged;

        public ConnectionManager(ILogger<ConnectionManager>? logger = null)
        {
            _logger = logger;
        }

        public async Task<ModbusClient> GetOrCreateConnectionAsync(string connectionKey, PLCConfig config)
        {
            lock (_lockObject)
            {
                if (_connections.TryGetValue(connectionKey, out var existingClient))
                {
                    _connectionReferences[connectionKey] = _connectionReferences.GetValueOrDefault(connectionKey) + 1;
                    _logger?.LogDebug("Reusing existing connection {ConnectionKey} (refs: {RefCount})", 
                                     connectionKey, _connectionReferences[connectionKey]);
                    return existingClient;
                }

                var modbusLogger = _logger as ILogger<ModbusClient>;
                var newClient = new ModbusClient(modbusLogger);
                newClient.ConnectionStatusChanged += (connected) => 
                {
                    _logger?.LogInformation("Connection {ConnectionKey} status changed: {Connected}", connectionKey, connected);
                    ConnectionStateChanged?.Invoke(connectionKey, connected);
                };

                _connections[connectionKey] = newClient;
                _connectionReferences[connectionKey] = 1;
                
                _logger?.LogInformation("Created new connection {ConnectionKey}", connectionKey);
            }

            var client = _connections[connectionKey];
            
            // Connect if not already connected
            if (!client.IsConnected && !client.IsReconnecting)
            {
                try
                {
                    await client.ConnectAsync(config.IP, config.Port, config.ID);
                    _logger?.LogInformation("Connected to {ConnectionKey} at {IP}:{Port}", connectionKey, config.IP, config.Port);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Failed to connect {ConnectionKey}", connectionKey);
                    // Don't remove the connection here - let auto-reconnection handle it
                }
            }

            return client;
        }

        public void ReleaseConnection(string connectionKey)
        {
            lock (_lockObject)
            {
                if (_connectionReferences.TryGetValue(connectionKey, out var refCount))
                {
                    refCount--;
                    if (refCount <= 0)
                    {
                        _connectionReferences.TryRemove(connectionKey, out _);
                        if (_connections.TryRemove(connectionKey, out var client))
                        {
                            client.Dispose();
                            _logger?.LogInformation("Disposed connection {ConnectionKey}", connectionKey);
                        }
                    }
                    else
                    {
                        _connectionReferences[connectionKey] = refCount;
                        _logger?.LogDebug("Released reference for {ConnectionKey} (refs: {RefCount})", connectionKey, refCount);
                    }
                }
            }
        }

        public bool IsConnected(string connectionKey)
        {
            return _connections.TryGetValue(connectionKey, out var client) && client.IsConnected;
        }

        public IEnumerable<(string Key, bool Connected, string Info)> GetAllConnectionStates()
        {
            return _connections.Select(kvp => (
                kvp.Key, 
                kvp.Value.IsConnected, 
                kvp.Value.ConnectionInfo
            )).ToList();
        }

        public void Dispose()
        {
            _logger?.LogInformation("Disposing ConnectionManager with {Count} connections", _connections.Count);
            
            foreach (var kvp in _connections)
            {
                try
                {
                    kvp.Value.Dispose();
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Error disposing connection {ConnectionKey}", kvp.Key);
                }
            }
            
            _connections.Clear();
            _connectionReferences.Clear();
        }
    }
}