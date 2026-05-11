using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;

namespace PyCharmConnector;

public class DebugEventHandler : IExternalEventHandler
{
    private const int PollIntervalMs = 100;
    private const string ProcessName = "pycharm64";

    public static Thread _backgroundThread;

    private static volatile bool _stopRequested;
    private static readonly Dictionary<int, Process> _connectedProcesses = new Dictionary<int, Process>();
    internal static int PortNumber;
    public static ExternalEvent DebugExternalEvent;

    public static bool IsConnected => _connectedProcesses.Count > 0;

    public string GetName() => "DebugEventHandler";

    public void Execute(UIApplication app)
    {
        try
        {
            using (Py.GIL())
            {
                try
                {
                    // Python.SetupVariables(app);
                    // 
                    // dynamic db = Py.Import("pydevd_pycharm");
                    // db.settrace(host: "localhost", port: PortNumber, stdoutToServer: true, stderrToServer: true, suspend: false);
                    // 
                    // Python.sys.path.append("C:\\Users\\hoyer\\source\\repos\\fireschnupfen\\PythonBridgeProject");
                    
                    dynamic remote_execution_bridge = Py.Import("remote_execution_bridge");

                    remote_execution_bridge.initialize_bridge_event();
                    remote_execution_bridge.start_background_server();
                }
                catch (Exception e)
                {
                    if (e.Message == "settrace() got an unexpected keyword argument 'stdoutToServer'. Did you mean 'stdout_to_server'?")
                    {
                        try
                        {
                            dynamic db = Py.Import("pydevd_pycharm");
                            db.settrace(host: "localhost", port: PortNumber, stdout_to_server: true, stderr_to_server: true, suspend: false);
                        }
                        catch
                        {
                        }
                    }
                }
            }
        }
        catch
        {
        }
    }

    public static void StopTrace()
    {
        try
        {
            using (Py.GIL())
            {
                try
                {
                    dynamic stoptrace = Py.Import("pydevd_stoptrace");
                    stoptrace.stoptrace();
                }
                catch (Exception)
                {
                }
            }
        }
        catch
        {
        }
    }

    public static void Start()
    {
        if (_backgroundThread != null && _backgroundThread.IsAlive)
            return;

        _stopRequested = false;
        _backgroundThread = new Thread(() =>
        {
            while (!_stopRequested)
            {
                try
                {
                    var listenerPid = GetTcpListenerPid(PortNumber);
                    var processes = Process.GetProcessesByName(ProcessName);
                    var currentPids = new HashSet<int>(processes.Select(p => p.Id));

                    foreach (var process in processes)
                    {
                        try
                        {
                            if (listenerPid.HasValue && listenerPid.Value == process.Id)
                            {
                                if (!_connectedProcesses.ContainsKey(process.Id))
                                {
                                    while (!_stopRequested
                                           && IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections().Any(x => x.LocalEndPoint.Port == PortNumber))
                                    {
                                        continue;
                                    }

                                    try
                                    {
                                        DebugExternalEvent.Raise();
                                        SuspendEventHandler.StartPollThread();
                                        _connectedProcesses[process.Id] = process;
                                    }
                                    catch
                                    {
                                    }
                                }
                            }
                            else if (_connectedProcesses.TryGetValue(process.Id, out var stored))
                            {
                                try
                                {
                                    StopTrace();
                                    SuspendEventHandler.StopPollThread();
                                    _connectedProcesses.Remove(process.Id);
                                }
                                catch
                                {
                                }
                            }
                        }
                        catch
                        {
                            if (_connectedProcesses.TryGetValue(process.Id, out var stored))
                            {
                                try
                                {
                                    StopTrace();
                                    SuspendEventHandler.StopPollThread();
                                    _connectedProcesses.Remove(process.Id);
                                }
                                catch
                                {
                                }
                            }
                        }
                    }

                    var removed = _connectedProcesses.Keys.Where(pid => !currentPids.Contains(pid)).ToList();
                    foreach (var pid in removed)
                    {
                        if (_connectedProcesses.TryGetValue(pid, out var stored))
                        {
                            try
                            {
                                StopTrace();
                                SuspendEventHandler.StopPollThread();
                                _connectedProcesses.Remove(pid);
                            }
                            catch
                            {
                                continue;
                            }
                        }
                    }
                }
                catch
                {
                }

                Thread.Sleep(PollIntervalMs);
            }
        })
        {
            IsBackground = true,
            Name = "PyCharmConnector.DebugThread"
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

    private static int? GetTcpListenerPid(int portToFind)
    {
        try
        {
            var psi = new ProcessStartInfo("netstat", "-ano -p tcp")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using (var proc = Process.Start(psi))
            {
                if (proc == null)
                    return null;

                var output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(1500);

                var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var rawLine in lines)
                {
                    if (rawLine.Trim() is { } line
                        && line.StartsWith("TCP", StringComparison.OrdinalIgnoreCase)
                        && line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries) is { Length: >= 5 } parts
                        && parts[1] is { } localEndpoint
                        && localEndpoint.LastIndexOf(':') is { } colonIdx && colonIdx > 0 && colonIdx != localEndpoint.Length - 1
                        && localEndpoint.Substring(colonIdx + 1) is { } portText
                        && int.TryParse(portText, out var port)
                        && port == portToFind
                        && IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x => x.Port == portToFind)
                        && int.TryParse(parts[4], out var pid))
                        return pid;
                }
            }
        }
        catch
        {
        }

        return null;
    }
}
