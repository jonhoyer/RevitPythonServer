using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;
using Python.Runtime;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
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

        using (Py.GIL())
        {
            Python.SetupVariables(app);

            var buffer = new byte[8192];
            var stream = Client.GetStream();
            var bytesRead = stream.Read(buffer, 0, buffer.Length);
            var request = Encoding.UTF8.GetString(buffer, 0, bytesRead);
            var message = JObject.Parse(request);

            try
            {
                Python.main.traceback = null;
                Python.sys.stdout = new SocketWriter(stream, 1);
                Python.sys.stderr = new SocketWriter(stream, 2);

                string filename = message["filename"].ToString();
                string[] args = message["args"].ToObject<string[]>();

                Python.sys.argv = new PyList();
                Python.sys.argv.append(new PyString(filename));
                foreach (var arg in args)
                    Python.sys.argv.append(new PyString(arg));

                string code = File.ReadAllText(filename);

                if (DebugEventHandler.IsConnected)
                {
                    var keys = Python.sys.modules.keys();
                    if (Python.sys.modules.__contains__("pydevd_trace"))
                        Python.sys.modules.pop("pydevd_trace");
                    if (!code.Contains("import pydevd_trace"))
                        File.WriteAllText(filename, "import pydevd_trace; " + code);
                }

                try
                {
                    ExecuteCommand(stream, filename);
                }
                catch (Exception ex)
                {
                    if (DebugEventHandler.IsConnected
                        && ex.Message == $"invalid syntax ({new FileInfo(filename).Name}, line 1)")
                    {
                        File.WriteAllText(filename, "import pydevd_trace\n" + code);
                        ExecuteCommand(stream, filename);
                    }
                    else
                    {
                        throw;
                    }
                }
                finally
                {
                    if (DebugEventHandler.IsConnected
                        && !code.Contains("import pydevd_trace"))
                        File.WriteAllText(filename, code);
                }
            }
            catch (Exception ex)
            {
                stream.WriteString($"@stderr{ex.Message}");
            }
            finally
            {
                stream.Close();
                stream.Dispose();
            }
        }

    }

    private void ExecuteCommand(NetworkStream stream, string filename)
    {
        var moduleName = Python.GetModuleName(filename, out string projRoot);
        if (!PythonFileMonitor.IsFolderTracked(projRoot))
            PythonFileMonitor.MonitorFolderAndSubFolders(projRoot);

        dynamic runpy = DebugEventHandler.IsConnected
            ? Py.Import("runpy")
            : Py.Import("execute_path");

        try
        {
            if (!string.IsNullOrEmpty(moduleName))
            {
                Python.sys.path.append(projRoot);
                runpy.run_module(moduleName, run_name: "__main__");
            }
            else
            {
                runpy.run_path(filename, run_name: "__main__");
            }
        }
        catch (Exception ex)
        {
            SocketWriter._stderr = false;

            if (ex.Source != "Python.Runtime" || !DebugEventHandler.IsConnected)
            {
                throw;
            }
        }

        if (!DebugEventHandler.IsConnected && Python.main.traceback != null)
        {
            stream.WriteString($"@stderr{Python.main.traceback.ToString()}");
        }

        if (Python.builtins.hasattr(Python.main, "traceback"))
            Python.builtins.delattr(Python.main, "traceback");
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
                    ExecuteExternalEvent.Raise();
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