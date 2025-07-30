using System;
using System.Net.Sockets;
using NModbus;
using System.Threading.Tasks;

namespace HMI_TemperatureControl
{
    public class ModbusClient : IDisposable
    {
        private TcpClient? tcpClient;
        private IModbusMaster? modbusMaster;
        private byte _unitId = 1;
        private readonly object _lockObject = new object();
        private bool _disposed = false;

        public bool IsConnected 
        { 
            get 
            { 
                lock (_lockObject)
                {
                    if (_disposed || tcpClient == null) return false;
                    try 
                    { 
                        return tcpClient.Connected; 
                    }
                    catch (ObjectDisposedException)
                    {
                        return false;
                    }
                }
            } 
        }

        public async Task ConnectAsync(string ipAddress, int port = 502, byte unitId = 1)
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
            }
        }

        public async Task<float> ReadTemperatureFloatAsync(ushort startAddress)
        {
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

            // Read 2 registers starting at startAddress and convert to float
            ushort[] registers = await currentMaster.ReadHoldingRegistersAsync(currentUnitId, startAddress, 2)
                                               .ConfigureAwait(false);

            byte[] bytes = new byte[4];
            // Combine registers into 32-bit IEEE 754 float
            bytes[0] = (byte)(registers[1] & 0xFF);
            bytes[1] = (byte)((registers[1] >> 8) & 0xFF);
            bytes[2] = (byte)(registers[0] & 0xFF);
            bytes[3] = (byte)((registers[0] >> 8) & 0xFF);

            return BitConverter.ToSingle(bytes, 0);
        }

        public Task<float> ReadReferenceTemperatureAsync()
        {
            return ReadTemperatureFloatAsync(100);
        }

        public async Task WriteReferenceTemperatureAsync(float value, ushort startAddress = 100)
        {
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

            byte[] bytes = BitConverter.GetBytes(value);
            // Split float bytes into two 16-bit registers
            ushort[] registers = new ushort[2];
            registers[0] = (ushort)((bytes[3] << 8) | bytes[2]);
            registers[1] = (ushort)((bytes[1] << 8) | bytes[0]);

            await currentMaster.WriteMultipleRegistersAsync(currentUnitId, startAddress, registers).ConfigureAwait(false);
        }

        public void Disconnect()
        {
            lock (_lockObject)
            {
                if (!_disposed)
                {
                    DisposeInternal();
                }
            }
        }

        private void DisposeInternal()
        {
            // Dispose in reverse order of creation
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
            lock (_lockObject)
            {
                if (!_disposed)
                {
                    DisposeInternal();
                    _disposed = true;
                }
            }
            GC.SuppressFinalize(this);
        }

        ~ModbusClient()
        {
            Dispose();
        }
    }
}
