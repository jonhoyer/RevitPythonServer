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
                        ConnectorApplication.Python.ConnectExternalEvent.Raise();
                    }
                }
                else
                {
                    if (_isConnected)
                    {
                        _isConnected = false;
                        ConnectorApplication.Python.TerminateExternalEvent.Raise();
                    }
                }
            }
            StartThread();
        });
        _backgroundThread.Start();
    }
}
