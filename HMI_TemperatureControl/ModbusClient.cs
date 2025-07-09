using System;
using System.Net.Sockets;
using NModbus;

namespace HMI_TemperatureControl
{
    public class ModbusClient
    {
        private TcpClient? tcpClient;
        private IModbusMaster? modbusMaster;

        public bool IsConnected => tcpClient?.Connected ?? false;

        public void Connect(string ipAddress, int port = 502)
        {
            tcpClient = new TcpClient();
            tcpClient.Connect(ipAddress, port);

            var factory = new ModbusFactory();
            modbusMaster = factory.CreateMaster(tcpClient);
        }

        public float ReadTemperatureFloat(ushort startAddress)
        {
            if (modbusMaster == null)
                throw new InvalidOperationException("Modbus master is not initialized.");

            ushort[] registers = modbusMaster.ReadHoldingRegisters(1, startAddress, 2);

            byte[] bytes = new byte[4];

            bytes[0] = (byte)(registers[1] & 0xFF);
            bytes[1] = (byte)((registers[1] >> 8) & 0xFF);
            bytes[2] = (byte)(registers[0] & 0xFF);
            bytes[3] = (byte)((registers[0] >> 8) & 0xFF);

            return BitConverter.ToSingle(bytes, 0);
        }

        public float ReadReferenceTemperature()
        {
            return ReadTemperatureFloat(100); // registre 100 a 101
        }

        public void WriteReferenceTemperature(float value)
        {
            if (modbusMaster == null)
                throw new InvalidOperationException("Modbus master is not initialized.");

            byte[] bytes = BitConverter.GetBytes(value);

            ushort[] registers = new ushort[2];
            registers[0] = (ushort)((bytes[3] << 8) | bytes[2]); // High word
            registers[1] = (ushort)((bytes[1] << 8) | bytes[0]); // Low word

            modbusMaster.WriteMultipleRegisters(1, 100, registers);
        }

        public void Disconnect()
        {
            tcpClient?.Close();
            tcpClient = null;
            modbusMaster = null;
        }
    }
}
