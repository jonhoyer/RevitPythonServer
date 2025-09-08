using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Newtonsoft.Json.Linq;
using PyCharmConnector.ExternalEventHandler;
using Python.Runtime;

namespace PyCharmConnector;

public class ServerLoop
{
    public static void Start(int port)
    {
        var listener = new TcpListener(IPAddress.Loopback, 5000);
        listener.Start();
        Console.WriteLine("Remote runner listening on port 5000...");

        while (true)
        {
            ExecPythonEventHandler.client = listener.AcceptTcpClient();

            ConnectorApplication.Python.RunScriptExternalEvent.Raise();
        }
    }
}
