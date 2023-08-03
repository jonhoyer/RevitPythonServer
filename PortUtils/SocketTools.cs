using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace PortUtils
{
    public class SocketTools
    {
        public SocketTools()
        {
            Socket = new(
                AddressFamily.InterNetwork,
                SocketType.Stream,
                ProtocolType.Tcp);
            Socket.Connect(IPAddress.Parse("127.0.0.1"), 9001);
            Buffer = new byte[65536];
        }

        public Socket Socket { get; set; }
        public byte[] Buffer { get; set; }
        public Thread BackgroundThread { get; set; }
        public List<int> Information { get; set; } = new();

        public void StartReceive()
        {
            if (BackgroundThread == null || !BackgroundThread.IsAlive)
            {
                BackgroundThread = new Thread(() =>
                {
                    while (BackgroundThread.IsAlive)
                    {
                        Information.Add(Socket.Receive(Buffer));
                    }
                });

                BackgroundThread.Start();
            }
        }

        public void StopReceive()
        {
            BackgroundThread.Abort();
        }

        // Process the captured packet
        public byte[] ProcessPacket(int length)
        {
            // Retrieve the transport layer protocol
            if (length >= 20 && (Buffer[9] == (byte)ProtocolType.Tcp || Buffer[9] == (byte)ProtocolType.Udp))
            {
                int headerLength = (Buffer[0] & 0x0F) * 4;

                // Check if the packet is on the desired port
                int sourcePort = (Buffer[headerLength] << 8) + Buffer[headerLength + 1];
                int destinationPort = (Buffer[headerLength + 2] << 8) + Buffer[headerLength + 3];

                if (sourcePort == 9001 || destinationPort == 9001)
                {
                    // Retrieve the packet payload
                    byte[] payload = new byte[length - headerLength];
                    System.Buffer.BlockCopy(Buffer, headerLength, payload, 0, payload.Length);

                    // Process the payload as needed
                    Console.WriteLine($"Payload: {BitConverter.ToString(payload)}");

                    return payload;
                }
            }
            return new byte[65536];
        }

        // Find the network interface for capturing packets
        public static NetworkInterface FindNetworkInterface()
        {
            Debug.WriteLine($"FindNetworkInterface");

            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();

            foreach (NetworkInterface networkInterface in interfaces)
            {
                // Choose the desired network interface based on your criteria
                if (networkInterface.OperationalStatus == OperationalStatus.Up &&
                    networkInterface.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                {
                    return networkInterface;
                }
            }

            return null;
        }
    }
}
