using System.Net.NetworkInformation;
using System;
using System.Linq;
using System.Threading;

namespace PyCharmConnector;

public class PortMonitor
{
    public event EventHandler PortConnected;
    public event EventHandler PortDisconnected;

    public PortMonitor(int portNum)
    {
        PortNumber = portNum;
    }

    public int PortNumber { get; set; }
    public bool IsConnected { get; set; }
    public Thread BackgroundThread { get; set; }

    public bool StartMonitoring()
    {
        if (BackgroundThread == null || !BackgroundThread.IsAlive)
        {
            StartThread();      
            return true;
        }
        return false;
    }

    public void StopMonitoring()
    {
        BackgroundThread.Abort();
    }

    public void StartThread()
    {
        BackgroundThread = new Thread(() =>
        {
            while (BackgroundThread.IsAlive)
            {
                var infArray = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
                if (infArray.Any(x => x.Port == PortNumber))
                {
                    if (!IsConnected)
                    {
                        IsConnected = true;
                        PortConnected.Invoke(this, new EventArgs());
                    }
                }
                else
                {
                    if (IsConnected)
                    {
                        IsConnected = false;
                        PortDisconnected.Invoke(this, new EventArgs());
                    }
                }
            }
            StartThread();
        });
        BackgroundThread.Start();
    }
}
