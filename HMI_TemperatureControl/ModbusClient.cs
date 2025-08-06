using System;
using System.Net.Sockets;
using NModbus;
using System.Threading.Tasks;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace HMI_TemperatureControl
{
    public class ModbusClient : IDisposable
    {
        private TcpClient? tcpClient;
        private IModbusMaster? modbusMaster;
        private byte _unitId = 1;
        private readonly object _lockObject = new object();
        private bool _disposed = false;
        private bool _wasConnected = false;
        private readonly ILogger<ModbusClient>? _logger;

        // Enhanced reconnection settings
        private string? _lastIpAddress;
        private int _lastPort = 502;
        private byte _lastUnitId = 1;
        private bool _autoReconnectEnabled = true;
        private int _maxReconnectAttempts = 10; // Increased for reliability
        private int _reconnectDelayMs = 1000; // Reduced initial delay
        private volatile bool _isReconnecting = false;
        private readonly SemaphoreSlim _reconnectSemaphore = new(1, 1);
        private readonly SemaphoreSlim _operationSemaphore = new(1, 1);
        
        // Enhanced connection monitoring
        private Timer? _connectionMonitorTimer;
        private readonly TimeSpan _connectionCheckInterval = TimeSpan.FromSeconds(5);
        private volatile bool _forceDisconnected = false;

        // Events with better error handling
        public event Action<bool>? ConnectionStatusChanged;
        public event Action<string>? ReconnectionStatusChanged;
        public event Action<Exception>? ConnectionError;

        // Public properties for monitoring
        public bool AutoReconnectEnabled 
        { 
            get => _autoReconnectEnabled; 
            set => _autoReconnectEnabled = value; 
        }

        public int MaxReconnectAttempts 
        { 
            get => _maxReconnectAttempts; 
            set => _maxReconnectAttempts = Math.Max(1, value); 
        }

        public int ReconnectDelayMs 
        { 
            get => _reconnectDelayMs; 
            set => _reconnectDelayMs = Math.Max(100, value); 
        }

        public bool IsReconnecting => _isReconnecting;
        public string? LastIpAddress => _lastIpAddress;
        public int LastPort => _lastPort;
        public DateTime? LastSuccessfulConnection { get; private set; }
        public DateTime? LastAttemptedConnection { get; private set; }
        public string ConnectionInfo => $"{_lastIpAddress}:{_lastPort} (Unit {_lastUnitId})";

        public ModbusClient(ILogger<ModbusClient>? logger = null)
        {
            _logger = logger;
        }

        public bool IsConnected 
        { 
            get 
            { 
                lock (_lockObject)
                {
                    if (_disposed || tcpClient == null || _forceDisconnected) return false;
                    
                    try 
                    { 
                        bool connected = tcpClient.Connected && 
                                       tcpClient.Client?.Connected == true &&
                                       !tcpClient.Client.Poll(0, SelectMode.SelectError);
                        
                        // Detect state changes
                        if (_wasConnected && !connected)
                        {
                            _logger?.LogWarning("Connection lost for {ConnectionInfo}", ConnectionInfo);
                            HandleDisconnection();
                        }
                        else if (!_wasConnected && connected)
                        {
                            _logger?.LogInformation("Connection established for {ConnectionInfo}", ConnectionInfo);
                            _wasConnected = true;
                            LastSuccessfulConnection = DateTime.Now;
                            ConnectionStatusChanged?.Invoke(true);
                        }
                        
                        return connected;
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogWarning(ex, "Error checking connection status for {ConnectionInfo}", ConnectionInfo);
                        if (_wasConnected)
                        {
                            HandleDisconnection();
                        }
                        return false;
                    }
                }
            } 
        }

        private void HandleDisconnection()
        {
            if (_wasConnected && !_forceDisconnected)
            {
                _wasConnected = false;
                ConnectionStatusChanged?.Invoke(false);
                
                // Start auto-reconnection if enabled
                if (_autoReconnectEnabled && !_isReconnecting)
                {
                    _ = Task.Run(async () => await TryAutoReconnectAsync());
                }
            }
        }

        private async Task<bool> ValidateConnectionAsync()
        {
            if (_disposed || _forceDisconnected) return false;
            
            lock (_lockObject)
            {
                if (tcpClient == null || modbusMaster == null)
                    return false;
            }

            try
            {
                if (tcpClient?.Connected != true) return false;

                var stream = tcpClient.GetStream();
                if (stream == null || !stream.CanRead || !stream.CanWrite)
                    return false;

                // Enhanced socket validation
                if (tcpClient.Client?.Poll(0, SelectMode.SelectError) == true ||
                    tcpClient.Client?.Poll(0, SelectMode.SelectRead) == true && tcpClient.Available == 0)
                    return false;

                return true;
            }
            catch (Exception ex)
            {
                _logger?.LogDebug(ex, "Connection validation failed for {ConnectionInfo}", ConnectionInfo);
                return false;
            }
        }

        private async Task TryAutoReconnectAsync()
        {
            if (!await _reconnectSemaphore.WaitAsync(100))
            {
                _logger?.LogDebug("Reconnection already in progress for {ConnectionInfo}", ConnectionInfo);
                return;
            }

            try
            {
                if (_disposed || _isReconnecting || string.IsNullOrEmpty(_lastIpAddress) || _forceDisconnected)
                    return;

                _isReconnecting = true;
                _logger?.LogInformation("Starting automatic reconnection for {ConnectionInfo}", ConnectionInfo);
                ReconnectionStatusChanged?.Invoke("Starting automatic reconnection...");

                // Progressive backoff strategy
                for (int attempt = 1; attempt <= _maxReconnectAttempts; attempt++)
                {
                    if (_disposed || _forceDisconnected)
                    {
                        _logger?.LogInformation("Reconnection cancelled for {ConnectionInfo}", ConnectionInfo);
                        break;
                    }

                    try
                    {
                        LastAttemptedConnection = DateTime.Now;
                        var status = $"Reconnection attempt {attempt}/{_maxReconnectAttempts} for {ConnectionInfo}";
                        _logger?.LogInformation(status);
                        ReconnectionStatusChanged?.Invoke(status);
                        
                        await ConnectInternalAsync(_lastIpAddress, _lastPort, _lastUnitId);
                        
                        _logger?.LogInformation("Reconnection successful for {ConnectionInfo}", ConnectionInfo);
                        ReconnectionStatusChanged?.Invoke("Reconnection successful");
                        return;
                    }
                    catch (Exception ex)
                    {
                        var errorMsg = $"Reconnection attempt {attempt} failed for {ConnectionInfo}: {ex.Message}";
                        _logger?.LogWarning(errorMsg);
                        ReconnectionStatusChanged?.Invoke(errorMsg);
                        ConnectionError?.Invoke(ex);
                        
                        if (attempt < _maxReconnectAttempts)
                        {
                            // Progressive backoff: 1s, 2s, 4s, 8s, max 30s
                            var delay = Math.Min(30000, _reconnectDelayMs * (int)Math.Pow(2, attempt - 1));
                            await Task.Delay(delay);
                        }
                    }
                }

                var finalMsg = $"Automatic reconnection failed after {_maxReconnectAttempts} attempts for {ConnectionInfo}";
                _logger?.LogError(finalMsg);
                ReconnectionStatusChanged?.Invoke(finalMsg);
            }
            finally
            {
                _isReconnecting = false;
                _reconnectSemaphore.Release();
            }
        }

        public async Task ConnectAsync(string ipAddress, int port = 502, byte unitId = 1)
        {
            _forceDisconnected = false;
            
            // Store connection parameters for auto-reconnection
            _lastIpAddress = ipAddress;
            _lastPort = port;
            _lastUnitId = unitId;

            await ConnectInternalAsync(ipAddress, port, unitId);
            
            // Start connection monitoring
            StartConnectionMonitoring();
        }

        private void StartConnectionMonitoring()
        {
            _connectionMonitorTimer?.Dispose();
            _connectionMonitorTimer = new Timer(async _ => await MonitorConnectionAsync(), 
                                              null, 
                                              _connectionCheckInterval, 
                                              _connectionCheckInterval);
        }

        private async Task MonitorConnectionAsync()
        {
            try
            {
                if (_disposed || _forceDisconnected || _isReconnecting) return;
                
                // Trigger connection check through property
                _ = IsConnected;
                
                // Optional: Send keep-alive if connected
                if (IsConnected && !string.IsNullOrEmpty(_lastIpAddress))
                {
                    // You could implement a simple read operation here as keep-alive
                    // This is optional and depends on your PLC requirements
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug(ex, "Connection monitoring error for {ConnectionInfo}", ConnectionInfo);
            }
        }

        private async Task ConnectInternalAsync(string ipAddress, int port, byte unitId)
        {
            // Dispose existing connection first
            lock (_lockObject)
            {
                if (_disposed)
                    throw new ObjectDisposedException(nameof(ModbusClient));
                DisposeInternal();
            }

            var newTcpClient = new TcpClient();
            try
            {
                // Enhanced socket configuration
                newTcpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                newTcpClient.Client.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.NoDelay, true);
                newTcpClient.ReceiveTimeout = 10000; // 10 second timeout
                newTcpClient.SendTimeout = 10000;
                
                // Use cancellation token for timeout
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await newTcpClient.ConnectAsync(ipAddress, port, cts.Token).ConfigureAwait(false);
                
                _logger?.LogInformation("TCP connection established to {IpAddress}:{Port}", ipAddress, port);
            }
            catch (Exception ex)
            {
                newTcpClient?.Dispose();
                _logger?.LogError(ex, "Failed to establish TCP connection to {IpAddress}:{Port}", ipAddress, port);
                throw;
            }

            lock (_lockObject)
            {
                if (_disposed)
                {
                    newTcpClient?.Dispose();
                    throw new ObjectDisposedException(nameof(ModbusClient));
                }

                tcpClient = newTcpClient;
                var factory = new ModbusFactory();
                modbusMaster = factory.CreateMaster(tcpClient);
                _unitId = unitId;
                _wasConnected = true;
                LastSuccessfulConnection = DateTime.Now;
                
                // Notify connection established
                ConnectionStatusChanged?.Invoke(true);
                _logger?.LogInformation("Modbus master created for unit {UnitId}", unitId);
            }
        }

        public async Task<float> ReadTemperatureFloatAsync(ushort startAddress)
        {
            if (_forceDisconnected)
                throw new InvalidOperationException("ModbusClient has been manually disconnected.");

            await _operationSemaphore.WaitAsync();
            try
            {
                // Wait for reconnection if in progress
                if (_isReconnecting)
                {
                    var timeout = TimeSpan.FromSeconds(30);
                    if (!await _reconnectSemaphore.WaitAsync(timeout))
                    {
                        throw new TimeoutException("Timeout waiting for reconnection to complete.");
                    }
                    _reconnectSemaphore.Release();
                }

                // Capture current state under lock
                IModbusMaster? currentMaster;
                TcpClient? currentTcpClient;
                byte currentUnitId;

                lock (_lockObject)
                {
                    if (_disposed)
                        throw new ObjectDisposedException(nameof(ModbusClient));

                    if (modbusMaster == null || tcpClient == null)
                        throw new InvalidOperationException("Modbus master is not initialized.");

                    currentMaster = modbusMaster;
                    currentTcpClient = tcpClient;
                    currentUnitId = _unitId;
                }

                // Validate connection
                if (!await ValidateConnectionAsync())
                {
                    var error = "Modbus connection is not available.";
                    _logger?.LogWarning(error + " Address: {Address}", startAddress);
                    
                    if (_autoReconnectEnabled && !_isReconnecting)
                    {
                        _ = Task.Run(async () => await TryAutoReconnectAsync());
                    }
                    throw new InvalidOperationException(error);
                }

                try
                {
                    // Perform operation with timeout
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    var registers = await currentMaster.ReadHoldingRegistersAsync(currentUnitId, startAddress, 2)
                                                     .WaitAsync(cts.Token)
                                                     .ConfigureAwait(false);

                    if (registers == null)
                        throw new InvalidOperationException($"Modbus operation returned null for address {startAddress}.");

                    if (registers.Length < 2)
                        throw new InvalidOperationException($"Failed to read 2 registers from address {startAddress}. Read only {registers.Length} registers.");

                    // Convert to float (assuming IEEE 754 format)
                    byte[] bytes = new byte[4];
                    bytes[0] = (byte)(registers[1] & 0xFF);
                    bytes[1] = (byte)((registers[1] >> 8) & 0xFF);
                    bytes[2] = (byte)(registers[0] & 0xFF);
                    bytes[3] = (byte)((registers[0] >> 8) & 0xFF);

                    var result = BitConverter.ToSingle(bytes, 0);
                    _logger?.LogDebug("Successfully read {Value} from address {Address}", result, startAddress);
                    return result;
                }
                catch (Exception ex) when (!(ex is OperationCanceledException))
                {
                    _logger?.LogError(ex, "Error reading from address {Address}", startAddress);
                    HandleConnectionError();
                    throw new InvalidOperationException($"Error reading temperature from address {startAddress}: {ex.Message}", ex);
                }
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        public async Task<float> ReadTemperatureFloatWithRetryAsync(ushort startAddress, int maxRetries = 3)
        {
            Exception? lastException = null;
            
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    return await ReadTemperatureFloatAsync(startAddress);
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    _logger?.LogWarning(ex, "Read attempt {Attempt}/{MaxRetries} failed for address {Address}", 
                                       attempt, maxRetries, startAddress);
                    
                    if (attempt == maxRetries) break;
                        
                    await Task.Delay(100 * attempt);
                }
            }
            
            throw new InvalidOperationException($"Failed to read temperature after {maxRetries} attempts.", lastException);
        }

        public async Task WriteReferenceTemperatureAsync(float value, ushort startAddress = 100)
        {
            if (_forceDisconnected)
                throw new InvalidOperationException("ModbusClient has been manually disconnected.");

            await _operationSemaphore.WaitAsync();
            try
            {
                if (_isReconnecting)
                {
                    var timeout = TimeSpan.FromSeconds(30);
                    if (!await _reconnectSemaphore.WaitAsync(timeout))
                    {
                        throw new TimeoutException("Timeout waiting for reconnection to complete.");
                    }
                    _reconnectSemaphore.Release();
                }

                IModbusMaster? currentMaster;
                byte currentUnitId;

                lock (_lockObject)
                {
                    if (_disposed)
                        throw new ObjectDisposedException(nameof(ModbusClient));

                    if (modbusMaster == null)
                        throw new InvalidOperationException("Modbus master is not initialized.");

                    currentMaster = modbusMaster;
                    currentUnitId = _unitId;
                }

                if (!await ValidateConnectionAsync())
                {
                    if (_autoReconnectEnabled && !_isReconnecting)
                    {
                        _ = Task.Run(async () => await TryAutoReconnectAsync());
                    }
                    throw new InvalidOperationException("Modbus connection is not available.");
                }

                try
                {
                    byte[] bytes = BitConverter.GetBytes(value);
                    ushort[] registers = new ushort[2];
                    registers[0] = (ushort)((bytes[3] << 8) | bytes[2]);
                    registers[1] = (ushort)((bytes[1] << 8) | bytes[0]);

                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    await currentMaster.WriteMultipleRegistersAsync(currentUnitId, startAddress, registers)
                                      .WaitAsync(cts.Token)
                                      .ConfigureAwait(false);
                    
                    _logger?.LogInformation("Successfully wrote {Value} to address {Address}", value, startAddress);
                }
                catch (Exception ex) when (!(ex is OperationCanceledException))
                {
                    _logger?.LogError(ex, "Error writing to address {Address}", startAddress);
                    HandleConnectionError();
                    throw new InvalidOperationException($"Error writing temperature to address {startAddress}: {ex.Message}", ex);
                }
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        private void HandleConnectionError()
        {
            if (_wasConnected && !_forceDisconnected)
            {
                _wasConnected = false;
                ConnectionStatusChanged?.Invoke(false);
                
                if (_autoReconnectEnabled && !_isReconnecting)
                {
                    _ = Task.Run(async () => await TryAutoReconnectAsync());
                }
            }
        }

        public Task<float> ReadReferenceTemperatureAsync()
        {
            return ReadTemperatureFloatAsync(100);
        }

        public void Disconnect()
        {
            _forceDisconnected = true;
            _autoReconnectEnabled = false;
            
            lock (_lockObject)
            {
                if (!_disposed)
                {
                    if (_wasConnected)
                    {
                        _wasConnected = false;
                        ConnectionStatusChanged?.Invoke(false);
                    }
                    DisposeInternal();
                }
            }
            
            _logger?.LogInformation("ModbusClient manually disconnected for {ConnectionInfo}", ConnectionInfo);
        }

        private void DisposeInternal()
        {
            _connectionMonitorTimer?.Dispose();
            _connectionMonitorTimer = null;
            
            modbusMaster?.Dispose();
            modbusMaster = null;

            if (tcpClient != null)
            {
                try
                {
                    if (tcpClient.Connected)
                        tcpClient.Close();
                }
                catch (Exception ex)
                {
                    _logger?.LogDebug(ex, "Error closing TCP client");
                }
                finally
                {
                    tcpClient.Dispose();
                    tcpClient = null;
                }
            }
        }

        public void Dispose()
        {
            _forceDisconnected = true;
            _autoReconnectEnabled = false;
            
            lock (_lockObject)
            {
                if (!_disposed)
                {
                    if (_wasConnected)
                    {
                        _wasConnected = false;
                        ConnectionStatusChanged?.Invoke(false);
                    }
                    DisposeInternal();
                    _disposed = true;
                }
            }
            
            _reconnectSemaphore?.Dispose();
            _operationSemaphore?.Dispose();
            GC.SuppressFinalize(this);
            
            _logger?.LogInformation("ModbusClient disposed for {ConnectionInfo}", ConnectionInfo);
        }

        ~ModbusClient()
        {
            Dispose();
        }
    }

    public class DataCache
    {
        public float CurrentTemperature { get; set; }
        // Add other properties as needed
    }

    public class DashboardViewModel
    {
        private readonly DataCache _dataCache;
        
        public DashboardViewModel(DataCache dataCache)
        {
            _dataCache = dataCache;
            LoadDataFromCache();
        }
        
        private void LoadDataFromCache()
        {
            Temperature = _dataCache.CurrentTemperature;
        }

        public float Temperature { get; private set; }
    }

    // Simple legacy PLC class for backward compatibility - remove these if not needed
    public class PLC
    {
        public string Name { get; set; } = string.Empty;
        public List<GraphGroup> GraphGroups { get; set; } = new List<GraphGroup>();
    }

    public class GraphGroup
    {
        public string Name { get; set; } = string.Empty;
        public string YAxisUnit { get; set; } = string.Empty;
        public List<int> VariableIDs { get; set; } = new List<int>();
    }

    public class GraphGroupViewModel
    {
        public string Name { get; set; } = string.Empty;
        public string YAxisUnit { get; set; } = string.Empty;
        public int VariableCount { get; set; }
        public GraphGroup SourceGroup { get; set; } = new GraphGroup();
    }
}
