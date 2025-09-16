using Newtonsoft.Json.Linq;
using PyCharmConnector.ExternalEventHandler;
using Python.Runtime;
using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace PyCharmConnector;

public class ServerLoop
{
    private readonly int _portNumber;
    private Thread _backgroundThread;

    public ServerLoop(int portNum)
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
            var listener = new TcpListener(IPAddress.Loopback, 5000);
            listener.Start();
            Console.WriteLine("Remote runner listening on port 5000...");

            while (true)
            {
                ExecPythonEventHandler.client = listener.AcceptTcpClient();
                ConnectorApplication.Python.RunScriptExternalEvent.Raise();
            }
        });
        _backgroundThread.IsBackground = true;  // so it won’t block shutdown
        _backgroundThread.Start();
    }
}
