using System.Net.NetworkInformation;
using System;
using System.Linq;
using System.Threading;

namespace PyCharmConnector;

public class PortMonitor
{
    private readonly int _portNumber;
    private bool _isConnected;
    private Thread _backgroundThread;
    
    public event EventHandler PortConnected;
    public event EventHandler PortDisconnected;

    public PortMonitor(int portNum)
    {
        _portNumber = portNum;
    }

    public void Dispose()
    {
        _backgroundThread.Abort();
    }

    public void StartThread()
    {
        _backgroundThread = new Thread(() =>
        {
            while (_backgroundThread.IsAlive)
            {
                var infArray = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
                if (infArray.Any(x => x.Port == _portNumber))
                {
                    if (!_isConnected)
                    {
                        _isConnected = true;
                        PortConnected?.Invoke(this, EventArgs.Empty);
                    }
                }
                else
                {
                    if (_isConnected)
                    {
                        _isConnected = false;
                        PortDisconnected?.Invoke(this, EventArgs.Empty);
                    }
                }
            }
            StartThread();
        });
        _backgroundThread.Start();
    }
}
