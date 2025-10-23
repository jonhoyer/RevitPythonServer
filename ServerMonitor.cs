using System.Net.NetworkInformation;
using System;
using System.Linq;
using System.Threading;
using System.Net;

namespace PyCharmConnector;

public class ServerMonitor
{  
    public bool IsConnected;

    private readonly int _portNumber;
    private Thread _backgroundThread;

    public ServerMonitor(int portNum)
    {
        _portNumber = portNum;
    }

    public void Dispose()
    {
        _backgroundThread.Abort();
    }

    public void Start()
    {
        _backgroundThread = new Thread(() =>
        {
            while (_backgroundThread.IsAlive)
            {
                IPEndPoint[] infArray;

                try
                {
                    infArray = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
                }
                catch (Exception)
                {
                    continue;
                }

                if (infArray.Any(x => x.Port == _portNumber))
                {
                    if (!IsConnected)
                    {
                        try
                        {
                            ConnectorApplication.Python.ConnectExternalEvent.Raise();
                            IsConnected = true;
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
                else
                {

                    if (IsConnected)
                    {
                        try
                        {
                            ConnectorApplication.Python.TerminateExternalEvent.Raise();
                            IsConnected = false;
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
            }
            Start();
        });
        _backgroundThread.IsBackground = true;  // so it won’t block shutdown
        _backgroundThread.Start();
    }
}
