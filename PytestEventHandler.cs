using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;
using Python.Runtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace PyCharmConnector;

public class PytestEventHandler : IExternalEventHandler
{
    private const int PollIntervalMs = 100;

    private static Thread _backgroundThread;
    private static volatile bool _stopRequested;
    internal static TcpClient Client;
    internal static int PortNumber;
    public static ExternalEvent PytestExternalEvent;
    private bool _isLoaded;

    public string GetName() => "ExecuteEventHandler";

    public void Execute(UIApplication app)
    {
        if (AssemblyFileMonitor.NewFiles is { Count: > 0 })
        {
            AssemblyFileMonitor.UpdateAssemblies();
        
            PythonEngine.ShutdownLight();
            PythonEngine.InitializeLight();
        }

        var reloadMods = new HashSet<string>();

        using (Py.GIL())
        {
            try
            {
                // Python.SetupVariables(app);

                Python.sys.path.append("C:\\Users\\hoyer\\source\\repos\\fireschnupfen\\PythonBridgeProject");
                dynamic runpy = Py.Import("revittest2");
                runpy.execute_remote_method();

                // while (true)
                // {
                //     try
                //     {
                //         ExecuteRemoteRequest(ref reloadMods);
                //     }
                //     catch
                //     {
                //         break;
                //     }
                // }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }

    }

    private void ExecuteRemoteRequest(ref HashSet<string> reloadedModules)
    {
        var buffer = new byte[8192];
        var stream = Client.GetStream();
        var bytesRead = stream.Read(buffer, 0, buffer.Length);
        if (bytesRead == 0)
            throw new Exception();
        var request = Encoding.UTF8.GetString(buffer, 0, bytesRead);
        var message = JObject.Parse(request);

        Python.main.traceback = null;
        Python.sys.stdout = new SilentSocketWriter(stream, 1);
        Python.sys.stderr = new SilentSocketWriter(stream, 2);

        string filename = message["file"].ToObject<string>();
        string methodname = message["method"].ToObject<string>();
        dynamic args = message["args"].ToObject<dynamic>();
        dynamic kwargs = message["kwargs"].ToObject<dynamic>();

        string folderName = Path.GetDirectoryName(filename);

        var moduleName = Python.GetModuleName(filename, out var projRoot);
        if (!PythonFileMonitor.IsFolderTracked(projRoot))
            PythonFileMonitor.MonitorFolderAndSubFolders(projRoot);

        Python.sys.path.append(projRoot);
        Python.sys.path.append(Path.GetDirectoryName(filename));

        if (!reloadedModules.Contains(filename))
        {
            foreach (PyObject key in Python.sys.modules.keys())
            {
                if (Python.sys.modules.get(key) is { } mod)
                    if (mod.__dict__.__contains__("__file__"))
                        if (mod.__file__ == filename)
                        {
                            Python.sys.modules.pop(key);
                            reloadedModules.Add(filename);
                            break;
                        }
            }
        }

        dynamic module = Py.Import(moduleName);
        dynamic targetMethod = module.GetAttr(methodname);
        dynamic runpy = Py.Import("revittest");
        dynamic result = runpy.run_test_method(targetMethod, args, kwargs);

        dynamic json = Py.Import("json");
        JObject envelope;

        // Simple strategy: let Python produce a JSON-safe representation with type tags
        try
        {
            dynamic built = PythonEngine.Eval("lambda o: (lambda __to__: __to__(o))(globals().get('to_serializable'))", new PyDict()); // placeholder if helper is registered
                                                                                                                                  // Fallback: ask Python to json.dumps with default=str for unknowns
            string payload = json.dumps(result, new PyDict())?.ToString() ?? result.ToString();
            envelope = new JObject
            {
                ["status"] = "ok",
                ["type"] = "json",               // indicate this payload is JSON produced by Python
                ["payload"] = JToken.Parse(payload)
            };
        }
        catch
        {
            // safest fallback: string repr
            envelope = new JObject
            {
                ["status"] = "ok",
                ["type"] = result == null ? "null" : result.__class__.__name__,
                ["value"] = result != null ? JToken.FromObject(result.ToString()) : JValue.CreateNull()
            };
        }

        var respStr = envelope.ToString(Newtonsoft.Json.Formatting.None);
        var respBytes = Encoding.UTF8.GetBytes(respStr);
        stream.Write(respBytes, 0, respBytes.Length);
        stream.Flush();

        stream.Close();
        stream.Dispose();
        Thread.Sleep(PollIntervalMs);
    }

    public static void Start()
    {
        if (_backgroundThread != null && _backgroundThread.IsAlive)
            return;

        _stopRequested = false;
        _backgroundThread = new Thread(() =>
        {
            while (!_stopRequested
                   && IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x => x.Port == PortNumber))
            {
                continue;
            }

            while (!_stopRequested
                   && !DebugEventHandler.IsConnected)
            {
                continue;
            }

            // var listener = new TcpListener(IPAddress.Loopback, PortNumber);
            // listener.Start();

            while (!_stopRequested)
            {
                try
                {
                    // Client = listener.AcceptTcpClient();
                    PytestExternalEvent.Raise();
                }
                catch
                {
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
            if (!_backgroundThread.Join(1000))
            {
                try
                {
                    _backgroundThread.Abort();
                }
                catch
                {
                }
            }
        }
    }
}