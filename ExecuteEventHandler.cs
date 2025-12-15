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

                            PythonFileMonitor.AddFileAndPath(filename);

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
                                dynamic runpy = Py.Import("execute_path");
                                runpy.run_path(filename, run_name: "__main__");
                                
                                if (main.traceback != null)
                                {
                                    // Convert traceback to string and split into lines (normalize CRLF)
                                    string tb = main.traceback.ToString();
                                    string normalized = tb.Replace("\r\n", "\n").Replace("\r", "\n");
                                    string[] lines = normalized.Split('\n');

                                    // Find first line that contains the filename
                                    int startIndex = -1;
                                    for (int i = 0; i < lines.Length; i++)
                                    {
                                        if (!string.IsNullOrEmpty(lines[i]) && lines[i].Contains(filename))
                                        {
                                            startIndex = i;
                                            break;
                                        }
                                    }

                                    // If found, build a trimmed traceback starting from that line; otherwise use original
                                    string trimmed;
                                    if (startIndex >= 0)
                                    {
                                        var sb = new StringBuilder();
                                        for (int i = startIndex; i < lines.Length; i++)
                                        {
                                            if (i > startIndex)
                                                sb.Append(Environment.NewLine);
                                            sb.Append(lines[i]);
                                        }
                                        trimmed = sb.ToString();
                                    }
                                    else
                                    {
                                        trimmed = tb;
                                    }

                                    byte[] msgBytes = Encoding.UTF8.GetBytes($"@stderr{trimmed}");
                                    stream.Write(msgBytes, 0, msgBytes.Length);
                                }
                            }
                            catch (Exception ex)
                            {
                                if (DebugEventHandler.IsConnected
                                    && ex.Message == $"invalid syntax ({new FileInfo(filename).Name}, line 1)")
                                {
                                    File.WriteAllText(filename, "import pydevd_trace\n" + code);

                                    dynamic runpy = Py.Import("execute_path");
                                    runpy.run_path(filename, run_name: "__main__");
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
                        else if (command == "pytest")
                        {
                            sys.stdout = new SilentSocketWriter(stream, 1);
                            sys.stderr = new SilentSocketWriter(stream, 2);

                            string filename = msg["filename"]!.ToObject<string>();
                            string methodname = msg["methodname"]!.ToObject<string>();
                            string folderName = Path.GetDirectoryName(filename);

                            PythonFileMonitor.AddFileAndPath(filename);

                            dynamic pytest = Py.Import("pytest");
                            pytest.args = new PyList();
                            pytest.args.append(@$"--rootdir={folderName}");
                            pytest.args.append($"{filename}::{methodname}");

                            string tempReportPath = Path.Combine(Path.GetTempPath(), $"pytest-report-{Guid.NewGuid():N}.json");
                            pytest.args.append("--json-report");
                            pytest.args.append($"--json-report-file={tempReportPath}");

                            pytest.main(pytest.args);

                            byte[] msgBytes = Encoding.UTF8.GetBytes(tempReportPath);
                            stream.Write(msgBytes, 0, msgBytes.Length);
                        }
                    }
                }
                catch (Exception ex)
                {
                    byte[] msgBytes = Encoding.UTF8.GetBytes($"$$$Exception$$$ {ex.Message}");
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
