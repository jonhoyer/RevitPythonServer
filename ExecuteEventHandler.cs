using Autodesk.Revit.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Python.Runtime;
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace PyCharmConnector;

public class ExecuteEventHandler : IExternalEventHandler
{
    private static Thread _backgroundThread;
    internal static TcpClient Client;
    internal static int PortNumber;
    public static ExternalEvent ExecuteExternalEvent;

    public void Execute(UIApplication app)
    {
        using var stream = Client.GetStream();

        var buffer = new byte[8192];
        int bytesRead = stream.Read(buffer, 0, buffer.Length);
        var request = Encoding.UTF8.GetString(buffer, 0, bytesRead);

        using (Py.GIL())
        {
            try
            {
                Python.SetupVariables(app);

                dynamic sys = Py.Import("sys");
                dynamic main = Py.Import("main");
                main.stream = stream;

                try
                {
                    if (JObject.Parse(request) is { } msg
                        && msg["command"]!.ToString() is { } command)
                    {
                        if (command == "exec")
                        {
                            string filename = msg["filename"]!.ToString();
                            string[] args = msg["args"]!.ToObject<string[]>();

                            sys.argv = new PyList();
                            sys.argv.append(new PyString(filename));
                            foreach (var arg in args)
                                sys.argv.append(new PyString(arg));

                            string code = File.ReadAllText(filename);

                            if (DebugEventHandler.IsConnected)
                            {
                                sys.stdout = new SilentSocketWriter(stream, 1);
                                sys.stderr = new SilentSocketWriter(stream, 2);

                                var keys = sys.modules.keys();
                                if (sys.modules.__contains__("pydevd_trace"))
                                    sys.modules.pop("pydevd_trace");
                                if (!code.Contains("import pydevd_trace; "))
                                    File.WriteAllText(filename, "import pydevd_trace; " + code);
                            }
                            else
                            {
                                sys.stdout = new SocketWriter(stream, 1);
                                sys.stderr = new SocketWriter(stream, 2);
                            }

                            try
                            {
                                dynamic runpy = Py.Import("runpy");
                                runpy.run_path(filename, run_name: "__main__");
                            }
                            catch (Exception ex)
                            {
                                byte[] msgBytes = Encoding.UTF8.GetBytes(ex.Message);
                                stream.Write(msgBytes, 0, msgBytes.Length);
                            }
                            finally
                            {
                                if (DebugEventHandler.IsConnected
                                    && !code.Contains("import pydevd_trace; "))
                                    File.WriteAllText(filename, code);
                            }
                        }
                        else if (command == "pytest")
                        {
                            sys.stdout = new SilentSocketWriter(stream, 1);
                            sys.stderr = new SilentSocketWriter(stream, 2);

                            string filename = msg["filename"]!.ToObject<string>();
                            string methodname = msg["methodname"]!.ToObject<string>();
                            string folderName = Path.GetDirectoryName(filename);

                            dynamic pytest = Py.Import("pytest");
                            pytest.logreport = null;
                            pytest.args = new PyList();
                            pytest.args.append($"--rootdir={folderName}");
                            pytest.args.append($"{filename}::{methodname}");
                            pytest.args.append("-vv");
                            pytest.args.append("--tb=long");
                            pytest.args.append("-p");
                            pytest.args.append("logreport");

                            dynamic decorator = Py.Import("test_decorator");
                            decorator.IS_INSIDE_REVIT = true;

                            pytest.main(pytest.args);

                            var logreport = (string)pytest.logreport;
                            if (!string.IsNullOrEmpty(logreport))
                            {
                                byte[] msgBytes = Encoding.UTF8.GetBytes(logreport);
                                stream.Write(msgBytes, 0, msgBytes.Length);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    var responseObj = new { exitCode = 1, message = ex };
                    string responseJson = JsonConvert.SerializeObject(responseObj);
                    byte[] msgBytes = Encoding.UTF8.GetBytes(responseJson);
                    stream.Write(msgBytes, 0, msgBytes.Length);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
    }

    public string GetName()
    {
        return "ConnectEventHandler";
    }

    public static void Stop()
    {
        _backgroundThread.Abort();
    }

    public static void Start()
    {
        _backgroundThread = new Thread(() =>
        {
            var listener = new TcpListener(IPAddress.Loopback, PortNumber);
            listener.Start();
            Console.WriteLine($"Remote runner listening on port {PortNumber}...");

            while (true)
            {
                Client = listener.AcceptTcpClient();
                ExecuteExternalEvent.Raise();
            }
        });
        _backgroundThread.IsBackground = true;  // so it won’t block shutdown
        _backgroundThread.Start();
    }
}
