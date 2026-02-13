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
                Python.SetupVariables(app);

                while (true)
                {
                    try
                    {
                        ExecuteRemoteRequest(ref reloadMods);
                    }
                    catch
                    {
                        break;
                    }
                }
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

        try
        {
            Python.main.traceback = null;
            Python.sys.stdout = new SilentSocketWriter(stream, 1);
            Python.sys.stderr = new SilentSocketWriter(stream, 2);

            string filename = message["filename"].ToObject<string>();
            string methodname = message["methodname"].ToObject<string>();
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
            dynamic args = ResolveFixtureArguments(targetMethod, moduleName, stream);
            dynamic runpy = Py.Import("revittest");
            dynamic result = runpy.run_test_method(targetMethod, args, new PyDict());

            if (Python.main.traceback != null)
            {
                stream.WriteString((string)Python.main.traceback.ToString());
            }

            if (targetMethod.ToString().StartsWith("<pytest_fixture"))
            {
                foreach (var x in result)
                {
                    Python.FixtureValues[methodname] = x;

                    stream.Close();
                    stream.Dispose();
                    Thread.Sleep(PollIntervalMs);

                    if (targetMethod._fixture_function_marker.scope == "session")
                    {
                        while (true)
                        {
                            try
                            {
                                ExecuteRemoteRequest(ref reloadedModules);
                            }
                            catch
                            {
                                break;
                            }
                        }
                    }
                    else
                    {
                        ExecuteRemoteRequest(ref reloadedModules);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            stream.WriteString($"@stderr{ex.Message}");
        }

        stream.Close();
        stream.Dispose();
        Thread.Sleep(PollIntervalMs);
    }

    private static PyList ResolveFixtureArguments(dynamic targetMethod, string modulename, NetworkStream stream)
    {
        dynamic signature = Python.inspect.signature(targetMethod);
        dynamic parameters = signature.parameters;
        dynamic args = new PyList();

        foreach (var paramEntry in parameters.values())
        {
            string paramName = paramEntry.name.ToString();

            if (Python.FixtureValues.TryGetValue(paramName, out var fixtureValue))
            {
                args.append(fixtureValue);
            }
            else
            {
                stream.WriteString($"E       fixture '{paramName}' not found");
                throw new ArgumentException();
            }
        }

        return args;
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

            var listener = new TcpListener(IPAddress.Loopback, PortNumber);
            listener.Start();

            while (!_stopRequested)
            {
                try
                {
                    Client = listener.AcceptTcpClient();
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