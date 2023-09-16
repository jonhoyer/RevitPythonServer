using System.Net.NetworkInformation;
using System;
using System.Linq;
using System.Threading;

namespace PyCharmConnector;

public class PortMonitor
{
    public event EventHandler<PortMonitorEventArgs> PortSuspended;
    public event EventHandler<PortMonitorEventArgs> PortConnected;
    public event EventHandler<PortMonitorEventArgs> PortDisconnected;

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
                        PortConnected?.Invoke(this, new PortMonitorEventArgs());
                    }
                }
                else
                {
                    if (IsConnected)
                    {
                        IsConnected = false;
                        PortDisconnected?.Invoke(this, new PortMonitorEventArgs());
                    }
                }
            }
            StartThread();
        });
        BackgroundThread.Start();
    }

    public void InvokePortSuspended(IntPtr hWnd)
    {
        PortSuspended?.Invoke(this, new PortMonitorEventArgs() { WindowHandle = hWnd});
    }
}

public class PortMonitorEventArgs : EventArgs
{
    public IntPtr WindowHandle { get; set; }
}
