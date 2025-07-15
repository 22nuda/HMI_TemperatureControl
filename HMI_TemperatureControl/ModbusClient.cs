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

        public bool IsConnected => tcpClient?.Connected ?? false;

        public async Task ConnectAsync(string ipAddress, int port = 502)
        {
            tcpClient = new TcpClient();
            await tcpClient.ConnectAsync(ipAddress, port).ConfigureAwait(false);
            var factory = new ModbusFactory();
            modbusMaster = factory.CreateMaster(tcpClient);
        }

        public async Task<float> ReadTemperatureFloatAsync(ushort startAddress)
        {
            if (modbusMaster == null)
                throw new InvalidOperationException("Modbus master is not initialized.");

            ushort[] registers = await modbusMaster.ReadHoldingRegistersAsync(1, startAddress, 2)
                                                  .ConfigureAwait(false);

            byte[] bytes = new byte[4];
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

        public async Task WriteReferenceTemperatureAsync(float value)
        {
            if (modbusMaster == null)
                throw new InvalidOperationException("Modbus master is not initialized.");

            byte[] bytes = BitConverter.GetBytes(value);

            ushort[] registers = new ushort[2];
            registers[0] = (ushort)((bytes[3] << 8) | bytes[2]);
            registers[1] = (ushort)((bytes[1] << 8) | bytes[0]);

            await modbusMaster.WriteMultipleRegistersAsync(1, 100, registers).ConfigureAwait(false);
        }


        public void Disconnect()
        {
            tcpClient?.Close();
            tcpClient = null;
            modbusMaster = null;
        }
    }
}
