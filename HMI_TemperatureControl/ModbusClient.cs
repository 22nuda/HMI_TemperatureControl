using System;
using System.Net.Sockets;
using NModbus;
using System.Threading.Tasks;

namespace HMI_TemperatureControl
{
    public class ModbusClient
    {
        private TcpClient? tcpClient;
        private IModbusMaster? modbusMaster;
        private byte _unitId = 1;  // Modbus unit ID (slave ID)

        public bool IsConnected => tcpClient?.Connected ?? false;

        public async Task ConnectAsync(string ipAddress, int port = 502, byte unitId = 1)
        {
            tcpClient = new TcpClient();
            await tcpClient.ConnectAsync(ipAddress, port).ConfigureAwait(false);
            var factory = new ModbusFactory();
            modbusMaster = factory.CreateMaster(tcpClient);
            _unitId = unitId;
        }

        public async Task<float> ReadTemperatureFloatAsync(ushort startAddress)
        {
            if (modbusMaster == null)
                throw new InvalidOperationException("Modbus master is not initialized.");

            // Read 2 registers starting at startAddress and convert to float (Modbus uses 16-bit registers)
            ushort[] registers = await modbusMaster.ReadHoldingRegistersAsync(_unitId, startAddress, 2)
                                                   .ConfigureAwait(false);

            byte[] bytes = new byte[4];
            // Combine registers into 32-bit IEEE 754 float (assuming register[0] = low word, [1] = high word)
            bytes[0] = (byte)(registers[1] & 0xFF);
            bytes[1] = (byte)((registers[1] >> 8) & 0xFF);
            bytes[2] = (byte)(registers[0] & 0xFF);
            bytes[3] = (byte)((registers[0] >> 8) & 0xFF);

            return BitConverter.ToSingle(bytes, 0);
        }

        public Task<float> ReadReferenceTemperatureAsync()
        {
            // Reads float at default reference address 100
            return ReadTemperatureFloatAsync(100);
        }

        public async Task WriteReferenceTemperatureAsync(float value, ushort startAddress = 100)
        {
            if (modbusMaster == null)
                throw new InvalidOperationException("Modbus master is not initialized.");

            byte[] bytes = BitConverter.GetBytes(value);
            // Split float bytes into two 16-bit registers
            ushort[] registers = new ushort[2];
            registers[0] = (ushort)((bytes[3] << 8) | bytes[2]);
            registers[1] = (ushort)((bytes[1] << 8) | bytes[0]);

            await modbusMaster.WriteMultipleRegistersAsync(_unitId, startAddress, registers).ConfigureAwait(false);
        }

        public void Disconnect()
        {
            tcpClient?.Close();
            tcpClient = null;
            modbusMaster = null;
        }
    }
}
