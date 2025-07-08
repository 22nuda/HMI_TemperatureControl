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

        public float ReadTemperatureFloat(ushort startAddress)
        {
            // Čítaj 2 WORDy (32 bitov = float)
            ushort[] registers = modbusMaster.ReadHoldingRegisters(1, startAddress, 2);

            // Word swap (Siemens: register[0] = high word, register[1] = low word)
            byte[] bytes = new byte[4];

            // najprv LOW word (nižšie 16 bitov)
            bytes[0] = (byte)(registers[1] & 0xFF);        // Low byte
            bytes[1] = (byte)((registers[1] >> 8) & 0xFF); // High byte

            // potom HIGH word (vyššie 16 bitov)
            bytes[2] = (byte)(registers[0] & 0xFF);        // Low byte
            bytes[3] = (byte)((registers[0] >> 8) & 0xFF); // High byte

            return BitConverter.ToSingle(bytes, 0);
        }


        public void Disconnect()
        {
            tcpClient?.Close();
        }
    }
}
