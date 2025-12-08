using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace PyCharmConnector;

public class ExecuteMonitor
{
    private readonly int _portNumber;
    private Thread _backgroundThread;

    public ExecuteMonitor(int portNum)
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
            var listener = new TcpListener(IPAddress.Loopback, _portNumber);
            listener.Start();
            Console.WriteLine($"Remote runner listening on port {_portNumber}...");

            while (true)
            {
                ExecuteEventHandler.client = listener.AcceptTcpClient();
                ExecuteEventHandler.ExecuteExternalEvent.Raise();
            }
        });
        _backgroundThread.IsBackground = true;  // so it won’t block shutdown
        _backgroundThread.Start();
    }
}
