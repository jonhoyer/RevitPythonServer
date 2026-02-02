using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text;
using System.Threading;

namespace PyCharmConnector;

public class DebugEventHandler : IExternalEventHandler
{
    private const int PollIntervalMs = 100;
    private const string ProcessName = "pycharm64";

    private static Thread _backgroundThread;
    private static volatile bool _stopRequested;
    private static readonly Dictionary<int, Process> _connectedProcesses = new Dictionary<int, Process>();
    internal static int PortNumber;
    public static ExternalEvent DebugExternalEvent;

    public static bool IsConnected => _connectedProcesses.Count > 0;

    public string GetName() => "DebugEventHandler";

    public void Execute(UIApplication app)
    {
        // Delegate actual work into the Python instance so we keep handler tiny.
        try
        {
            using (Py.GIL())
            {
                try
                {
                    Python.SetupVariables(app);

                    dynamic db = Py.Import("pydevd_pycharm");
                    db.settrace(host: "localhost", port: 9001, stdoutToServer: true, stderrToServer: true, suspend: false);
                }
                catch (Exception e)
                {
                    if (e.Message == "settrace() got an unexpected keyword argument 'stdoutToServer'. Did you mean 'stdout_to_server'?")
                    {
                        try
                        {
                            dynamic db = Py.Import("pydevd_pycharm");
                            db.settrace(host: "localhost", port: 9001, stdout_to_server: true, stderr_to_server: true, suspend: false);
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
            // swallow - keep handler robust
        }
    }

    public static void StopTrace()
    {
        // Delegate actual work into the Python instance so we keep handler tiny.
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
            // swallow - keep handler robust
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
            while (!_stopRequested)
            {
                try
                {
                    var listenerPid = GetTcpListenerPid(PortNumber);
                    var processes = Process.GetProcessesByName(ProcessName);
                    var currentPids = new HashSet<int>(processes.Select(p => p.Id));

                    // check each process with the desired name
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

                                    // first time we detect this process listening on the port -> execute task
                                    try
                                    {
                                        DebugExternalEvent.Raise();
                                        SuspendEventHandler.StartPollThread();
                                        _connectedProcesses[process.Id] = process;
                                    }
                                    catch
                                    {
                                        // swallow exceptions from user-provided handler to keep monitor running
                                    }
                                    // store the Process instance so we can provide it to the teardown callback later
                                }
                            }
                            else if (_connectedProcesses.TryGetValue(process.Id, out var stored))
                            {
                                // process does not listen on the port anymore -> call teardown if it was previously connected
                                try
                                {
                                    StopTrace();
                                    SuspendEventHandler.StopPollThread();
                                    _connectedProcesses.Remove(process.Id);
                                }
                                catch
                                {
                                    // ignore
                                }
                            }
                        }
                        catch
                        {
                            // process might exit between enumeration and inspection; if tracked, attempt to teardown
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
                                    // ignore
                                }
                            }
                        }
                    }

                    // clean up entries for PIDs that no longer exist (process exited)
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
                    // resilient: ignore any transient failure and continue polling
                }

                Thread.Sleep(PollIntervalMs); // poll interval (1s). Adjust if needed.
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

    /// <summary>
    /// Query netstat to find the PID that is listening on the specified TCP port.
    /// Returns the PID or null when no listening process is found.
    /// </summary>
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
            // ignore and return null
        }

        return null;
    }
}
