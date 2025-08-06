using System;
using System.Net.Sockets;
using NModbus;
using System.Threading.Tasks;
using System.Threading;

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


        // Reconnection settings
        private string? _lastIpAddress;
        private int _lastPort = 502;
        private byte _lastUnitId = 1;
        private bool _autoReconnectEnabled = true;
        private int _maxReconnectAttempts = 5;
        private int _reconnectDelayMs = 2000;
        private volatile bool _isReconnecting = false;
        private readonly SemaphoreSlim _reconnectSemaphore = new(1, 1);
        private readonly SemaphoreSlim _operationSemaphore = new(1, 1); // Added to prevent concurrent operations

        // Event for connection status changes
        public event Action<bool>? ConnectionStatusChanged;
        public event Action<string>? ReconnectionStatusChanged;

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

        public bool IsConnected 
        { 
            get 
            { 
                lock (_lockObject)
                {
                    if (_disposed || tcpClient == null) return false;
                    try 
                    { 
                        bool connected = tcpClient.Connected;
                        
                        // Detect disconnection and raise event
                        if (_wasConnected && !connected)
                        {
                            _wasConnected = false;
                            ConnectionStatusChanged?.Invoke(false);
                            
                            // Trigger auto-reconnection if enabled
                            if (_autoReconnectEnabled && !_isReconnecting)
                            {
                                _ = Task.Run(async () => await TryAutoReconnectAsync());
                            }
                        }
                        else if (!_wasConnected && connected)
                        {
                            _wasConnected = true;
                            ConnectionStatusChanged?.Invoke(true);
                        }
                        
                        return connected;
                    }
                    catch (ObjectDisposedException)
                    {
                        if (_wasConnected)
                        {
                            _wasConnected = false;
                            ConnectionStatusChanged?.Invoke(false);
                            
                            // Trigger auto-reconnection if enabled
                            if (_autoReconnectEnabled && !_isReconnecting)
                            {
                                _ = Task.Run(async () => await TryAutoReconnectAsync());
                            }
                        }
                        return false;
                    }
                }
            } 
        }

        private Task<bool> ValidateConnectionAsync()
        {
            lock (_lockObject)
            {
                if (_disposed || tcpClient == null || modbusMaster == null)
                    return Task.FromResult(false);
            }

            try
            {
                if (tcpClient?.Connected != true)       
                    return Task.FromResult(false);

                var stream = tcpClient.GetStream();
                if (stream == null || !stream.CanRead || !stream.CanWrite)
                    return Task.FromResult(false);

                // Additional socket-level check
                if (tcpClient.Client?.Poll(0, SelectMode.SelectError) == true)
                    return Task.FromResult(false);

                return Task.FromResult(true);
            }
            catch
            {
                return Task.FromResult(false);
            }
        }

        private async Task TryAutoReconnectAsync()
        {
            if (!await _reconnectSemaphore.WaitAsync(100))
                return; // Another reconnection is already in progress

            try
            {
                if (_disposed || _isReconnecting || string.IsNullOrEmpty(_lastIpAddress))
                    return;

                _isReconnecting = true;
                ReconnectionStatusChanged?.Invoke("Starting automatic reconnection...");

                for (int attempt = 1; attempt <= _maxReconnectAttempts; attempt++)
                {
                    if (_disposed)
                        break;

                    try
                    {
                        ReconnectionStatusChanged?.Invoke($"Reconnection attempt {attempt}/{_maxReconnectAttempts}");
                        
                        await ConnectInternalAsync(_lastIpAddress, _lastPort, _lastUnitId);
                        
                        ReconnectionStatusChanged?.Invoke("Reconnection successful");
                        return; // Success
                    }
                    catch (Exception ex)
                    {
                        ReconnectionStatusChanged?.Invoke($"Reconnection attempt {attempt} failed: {ex.Message}");
                        
                        if (attempt < _maxReconnectAttempts)
                        {
                            await Task.Delay(_reconnectDelayMs * attempt); // Exponential backoff
                        }
                    }
                }

                ReconnectionStatusChanged?.Invoke($"Automatic reconnection failed after {_maxReconnectAttempts} attempts");
            }
            finally
            {
                _isReconnecting = false;
                _reconnectSemaphore.Release();
            }
        }

        public async Task ConnectAsync(string ipAddress, int port = 502, byte unitId = 1)
        {
            // Store connection parameters for auto-reconnection
            _lastIpAddress = ipAddress;
            _lastPort = port;
            _lastUnitId = unitId;

            await ConnectInternalAsync(ipAddress, port, unitId);
        }

        private async Task ConnectInternalAsync(string ipAddress, int port, byte unitId)
        {
            lock (_lockObject)
            {
                if (_disposed)
                    throw new ObjectDisposedException(nameof(ModbusClient));

                // Properly dispose existing connection first
                DisposeInternal();
            }

            var newTcpClient = new TcpClient();
            try
            {
                // Set socket options for better connection detection
                newTcpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                
                await newTcpClient.ConnectAsync(ipAddress, port).ConfigureAwait(false);
            }
            catch
            {
                newTcpClient?.Dispose();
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
                
                // Notify connection established
                ConnectionStatusChanged?.Invoke(true);
            }
        }

        public async Task<float> ReadTemperatureFloatAsync(ushort startAddress)
        {
            // Use semaphore to prevent concurrent operations that could cause race conditions
            await _operationSemaphore.WaitAsync();
            try
            {
                // Check if we need to wait for reconnection to complete
                if (_isReconnecting)
                {
                    await _reconnectSemaphore.WaitAsync();
                    _reconnectSemaphore.Release();
                }

                IModbusMaster? currentMaster;
                TcpClient? currentTcpClient;
                byte currentUnitId;

                // Capture references under lock to prevent race conditions
                lock (_lockObject)
                {
                    if (_disposed)
                        throw new ObjectDisposedException(nameof(ModbusClient));

                    if (modbusMaster == null || tcpClient == null)
                        throw new InvalidOperationException("Modbus master nie je inicializovaný.");

                    currentMaster = modbusMaster;
                    currentTcpClient = tcpClient;
                    currentUnitId = _unitId;
                }

                // Enhanced connection validation with multiple checks
                if (!await ValidateConnectionAsync())
                {
                    if (_autoReconnectEnabled && !_isReconnecting)
                    {
                        _ = Task.Run(async () => await TryAutoReconnectAsync());
                    }
                    throw new InvalidOperationException("Modbus pripojenie nie je dostupné.");
                }

                try
                {
                    // Final connection check right before operation
                    if (currentTcpClient?.Connected != true)
                    {
                        throw new InvalidOperationException("TCP spojenie sa stratilo pred Modbus operáciou.");
                    }

                    // Additional safety check for stream validity
                    var stream = currentTcpClient.GetStream();
                    if (stream == null || !stream.CanRead || !stream.CanWrite)
                    {
                        throw new InvalidOperationException("TCP stream nie je platný pre Modbus operáciu.");
                    }

                    // Perform the Modbus operation with enhanced error handling
                    ushort[]? registers = await currentMaster.ReadHoldingRegistersAsync(currentUnitId, startAddress, 2)
                                               .ConfigureAwait(false);

                    if (registers == null)
                        throw new InvalidOperationException($"Modbus operácia vrátila null pre adresu {startAddress}. Možno je zariadenie nedostupné.");

                    if (registers.Length < 2)
                        throw new InvalidOperationException($"Nepodarilo sa preèíta 2 registre z adresy {startAddress}. Preèítané len {registers.Length} registrov.");

                    byte[] bytes = new byte[4];
                    bytes[0] = (byte)(registers[1] & 0xFF);
                    bytes[1] = (byte)((registers[1] >> 8) & 0xFF);
                    bytes[2] = (byte)(registers[0] & 0xFF);
                    bytes[3] = (byte)((registers[0] >> 8) & 0xFF);

                    return BitConverter.ToSingle(bytes, 0);
                }
                catch (NullReferenceException ex)
                {
                    HandleConnectionError();
                    throw new InvalidOperationException($"Vnútorná chyba Modbus knižnice pri èítaní z adresy {startAddress}. Spojenie môže by neplatné.", ex);
                }
                catch (ObjectDisposedException ex) // Added explicit handling for ObjectDisposedException
                {
                    HandleConnectionError();
                    throw new InvalidOperationException($"TCP spojenie bolo ukonèené poèas Modbus operácie na adrese {startAddress}.", ex);
                }
                catch (InvalidOperationException ex) when (ex.Message.Contains("disposed") || ex.Message.Contains("closed"))
                {
                    HandleConnectionError();
                    throw new InvalidOperationException($"Spojenie bolo ukonèené poèas operácie na adrese {startAddress}.", ex);
                }
                catch (SocketException ex)
                {
                    HandleConnectionError();
                    throw new InvalidOperationException($"Sieová chyba pri èítaní z adresy {startAddress}: {ex.Message}", ex);
                }
                catch (TimeoutException ex)
                {
                    throw new InvalidOperationException($"Timeout pri èítaní z adresy {startAddress}: {ex.Message}", ex);
                }
                catch (Exception ex)
                {
                    if (_wasConnected && !IsConnected)
                    {
                        HandleConnectionError();
                    }
                    
                    throw new InvalidOperationException($"Chyba pri èítaní teploty z adresy {startAddress}: {ex.Message}", ex);
                }
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        private void HandleConnectionError()
        {
            if (_wasConnected)
            {
                _wasConnected = false;
                ConnectionStatusChanged?.Invoke(false);
                
                if (_autoReconnectEnabled && !_isReconnecting)
                {
                    _ = Task.Run(async () => await TryAutoReconnectAsync());
                }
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
                    
                    if (attempt == maxRetries)
                        break;
                        
                    await Task.Delay(100 * attempt);
                }
            }
            
            throw new InvalidOperationException($"Nepodarilo sa preèíta teplotu po {maxRetries} pokusoch.", lastException);
        }

        public Task<float> ReadReferenceTemperatureAsync()
        {
            return ReadTemperatureFloatAsync(100);
        }

        public async Task WriteReferenceTemperatureAsync(float value, ushort startAddress = 100)
        {
            // Use semaphore to prevent concurrent operations
            await _operationSemaphore.WaitAsync();
            try
            {
                // Check if we need to wait for reconnection to complete
                if (_isReconnecting)
                {
                    await _reconnectSemaphore.WaitAsync();
                    _reconnectSemaphore.Release();
                }

                IModbusMaster? currentMaster;
                byte currentUnitId;

                lock (_lockObject)
                {
                    if (_disposed)
                        throw new ObjectDisposedException(nameof(ModbusClient));

                    if (modbusMaster == null)
                        throw new InvalidOperationException("Modbus master nie je inicializovaný.");

                    currentMaster = modbusMaster;
                    currentUnitId = _unitId;
                }

                if (!await ValidateConnectionAsync())
                {
                    if (_autoReconnectEnabled && !_isReconnecting)
                    {
                        _ = Task.Run(async () => await TryAutoReconnectAsync());
                    }
                    throw new InvalidOperationException("Modbus pripojenie nie je dostupné.");
                }

                try
                {
                    byte[] bytes = BitConverter.GetBytes(value);
                    ushort[] registers = new ushort[2];
                    registers[0] = (ushort)((bytes[3] << 8) | bytes[2]);
                    registers[1] = (ushort)((bytes[1] << 8) | bytes[0]);

                    await currentMaster.WriteMultipleRegistersAsync(currentUnitId, startAddress, registers).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    if (_wasConnected && !IsConnected)
                    {
                        HandleConnectionError();
                    }
                    
                    throw new InvalidOperationException($"Chyba pri zápise teploty na adresu {startAddress}: {ex.Message}", ex);
                }
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        public void Disconnect()
        {
            _autoReconnectEnabled = false; // Disable auto-reconnect on manual disconnect
            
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
        }

        private void DisposeInternal()
        {
            modbusMaster?.Dispose();
            modbusMaster = null;

            if (tcpClient != null)
            {
                try
                {
                    if (tcpClient.Connected)
                        tcpClient.Close();
                }
                catch { /* Ignore exceptions during cleanup */ }
                finally
                {
                    tcpClient.Dispose();
                    tcpClient = null;
                }
            }
        }

        public void Dispose()
        {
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
            _operationSemaphore?.Dispose(); // Dispose the new semaphore
            GC.SuppressFinalize(this);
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
