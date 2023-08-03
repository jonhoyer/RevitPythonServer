using System.Net.Sockets;
using System.Net;
using System.Net.NetworkInformation;
using System.Collections.Generic;
using System;

namespace PortUtils
{
    public class NetTool
    {
        public static TcpState CheckNetworkPort(int port)
        {
            IPGlobalProperties ipGlobalProperties = IPGlobalProperties.GetIPGlobalProperties();
            TcpConnectionInformation[] tcpConnInfoArray = ipGlobalProperties.GetActiveTcpConnections();
            foreach (TcpConnectionInformation inf in tcpConnInfoArray)
            {
                if (inf.LocalEndPoint.Port == port)
                {
                    return inf.State;
                }
            }
            return TcpState.Unknown;
        }

        public static bool TestPort(int port)
        {
            TcpListener tcpListener = null;
            try
            {
                var ipAddress = Dns.GetHostEntry("127.0.0.1").AddressList[0];
                tcpListener = new TcpListener(ipAddress, port);
                tcpListener.Start();
                return true;
            }
            catch (SocketException)
            {
            }
            finally
            {
                if (tcpListener != null)
                    tcpListener.Stop();
            }
            return false;
        }
    }
}