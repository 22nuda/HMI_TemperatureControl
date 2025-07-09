using System;
using System.Net.Sockets;
using NModbus;

namespace HMI_TemperatureControl
{
    public class ModbusClient
    {
        private TcpClient tcpClient;
        private IModbusMaster modbusMaster;

        public bool IsConnected => tcpClient?.Connected ?? false;

        public void Connect(string ipAddress, int port = 502)
        {
            tcpClient = new TcpClient();
            tcpClient.Connect(ipAddress, port);

            var factory = new ModbusFactory();
            modbusMaster = factory.CreateMaster(tcpClient);
        }

        /// <summary>
        /// Číta float hodnotu (32-bit IEEE 754) z Modbus holding registrov (2 WORDy)
        /// </summary>
        public float ReadTemperatureFloat(ushort startAddress)
        {
            ushort[] registers = modbusMaster.ReadHoldingRegisters(1, startAddress, 2);
            byte[] bytes = new byte[4];

            // Siemens – word swap: LOW word v reg[1], HIGH word v reg[0]
            bytes[0] = (byte)(registers[1] & 0xFF);         // low byte LOW word
            bytes[1] = (byte)((registers[1] >> 8) & 0xFF);  // high byte LOW word
            bytes[2] = (byte)(registers[0] & 0xFF);         // low byte HIGH word
            bytes[3] = (byte)((registers[0] >> 8) & 0xFF);  // high byte HIGH word

            return BitConverter.ToSingle(bytes, 0);
        }

        /// <summary>
        /// Zápis float hodnoty (32-bit IEEE 754) do 2 holding registrov
        /// </summary>
        public void WriteReferenceTemperature(float value)
        {
            byte[] bytes = BitConverter.GetBytes(value);

            // Word swap späť (LOW word do reg[1], HIGH word do reg[0])
            ushort lowWord = (ushort)((bytes[1] << 8) | bytes[0]);
            ushort highWord = (ushort)((bytes[3] << 8) | bytes[2]);

            ushort[] registers = new ushort[] { highWord, lowWord };
            modbusMaster.WriteMultipleRegisters(1, 100, registers); // zapis do reg. 100 a 101
        }

        /// <summary>
        /// Shortcut na čítanie referenčnej teploty z registrov 100 a 101
        /// </summary>
        public float ReadReferenceTemperature()
        {
            return ReadTemperatureFloat(100);
        }

        public void Disconnect()
        {
            tcpClient?.Close();
        }
    }
}
