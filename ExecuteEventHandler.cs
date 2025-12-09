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
    private const int PollIntervalMs = 100;

    private static Thread _backgroundThread;
    private static volatile bool _stopRequested;
    internal static TcpClient Client;
    internal static int PortNumber;
    public static ExternalEvent ExecuteExternalEvent;

    public string GetName() => "ExecuteEventHandler";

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
                                if (!code.Contains("import pydevd_trace"))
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
                                if (DebugEventHandler.IsConnected
                                    && ex.Message == $"invalid syntax ({new FileInfo(filename).Name}, line 1)")
                                {
                                    File.WriteAllText(filename, "import pydevd_trace\n" + code);

                                    try
                                    {
                                        dynamic runpy = Py.Import("runpy");
                                        runpy.run_path(filename, run_name: "__main__");
                                    }
                                    catch
                                    {
                                        byte[] msgBytes = Encoding.UTF8.GetBytes(ex.Message);
                                        stream.Write(msgBytes, 0, msgBytes.Length);
                                    }
                                    finally
                                    {
                                        if (DebugEventHandler.IsConnected
                                            && !code.Contains("import pydevd_trace"))
                                            File.WriteAllText(filename, code);
                                    }
                                }
                                else
                                {
                                    byte[] msgBytes = Encoding.UTF8.GetBytes(ex.Message);
                                    stream.Write(msgBytes, 0, msgBytes.Length);
                                }
                            }
                            finally
                            {
                                if (DebugEventHandler.IsConnected
                                    && !code.Contains("import pydevd_trace"))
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

    public static void Start()
    {
        // avoid creating duplicate background threads
        if (_backgroundThread != null && _backgroundThread.IsAlive)
            return;

        _stopRequested = false;
        _backgroundThread = new Thread(() =>
        {
            var listener = new TcpListener(IPAddress.Loopback, PortNumber);
            listener.Start();

            while (!_stopRequested)
            {
                try
                {
                    Client = listener.AcceptTcpClient();
                    ExecuteExternalEvent.Raise();
                }
                catch
                {
                    // swallow any exceptions thrown when raising the event
                }

                try
                {
                    Thread.Sleep(PollIntervalMs);
                }
                catch (ThreadInterruptedException)
                {
                    break;
                }
            }
        })
        {
            IsBackground = true,
            Name = "PyCharmConnector.ExecuteThread"
        };

        _backgroundThread.Start();
    }

    public static void Stop()
    {
        _stopRequested = true;
        if (_backgroundThread != null && _backgroundThread.IsAlive)
        {
            // give the thread a short time to exit gracefully
            if (!_backgroundThread.Join(1000))
            {
                try
                {
                    _backgroundThread.Abort();
                }
                catch
                {
                    // best effort; swallow exceptions on dispose
                }
            }
        }
    }
}
