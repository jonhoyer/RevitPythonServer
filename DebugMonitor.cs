using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;

namespace PyCharmConnector;

public class DebugMonitor
{  
    private readonly int _portNumber;
    private Thread _backgroundThread;
    public bool IsConnected;

    public DebugMonitor(int portNum)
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
                    if (infArray.Any(x => x.Port == _portNumber)
                        && !IsConnected
                        && Process.GetProcessesByName("pycharm64").FirstOrDefault() is { } process)
                    {
                        Paths.SetupPathToPyCharm(process);
                        SuspendEventHandler.StartPollThread();
                        IsConnected = true;
                    }
                    else if (IsConnected)
                    {
                        Paths.TeardownPathToPycharm();
                        SuspendEventHandler.StopPollThread();
                        IsConnected = false;
                    }
                }
                catch (Exception)
                {
                    continue;
                }
            }
            Start();
        });
        _backgroundThread.IsBackground = true;  // so it won’t block shutdown
        _backgroundThread.Start();
    }
}
