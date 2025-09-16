using System.Net.NetworkInformation;
using System;
using System.Linq;
using System.Threading;
using System.Net;

namespace PyCharmConnector;

public class ServerMonitor
{
    private readonly int _portNumber;
    private Thread _backgroundThread;
    private bool _isConnected;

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
                    if (!_isConnected)
                    {
                        try
                        {
                            ConnectorApplication.Python.ConnectExternalEvent.Raise();
                            _isConnected = true;
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
                else
                {

                    if (_isConnected)
                    {
                        try
                        {
                            ConnectorApplication.Python.TerminateExternalEvent.Raise();
                            _isConnected = false;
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
