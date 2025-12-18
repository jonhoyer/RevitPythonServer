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

                try
                {
                    if (JObject.Parse(request) is { } msg
                        && msg["command"]!.ToString() is { } command)
                    {
                        if (command == "exec")
                        {
                            string filename = msg["filename"]!.ToString();
                            string[] args = msg["args"]!.ToObject<string[]>();

                            string moduleName = GetModuleName(filename, out string projRoot);

                            if (!PythonFileMonitor.IsFolderTracked(projRoot))
                                PythonFileMonitor.MonitorFolderAndSubFolders(projRoot);

                            sys.argv = new PyList();
                            sys.argv.append(new PyString(filename));
                            foreach (var arg in args)
                                sys.argv.append(new PyString(arg));

                            string code = File.ReadAllText(filename);

                            sys.stdout = new SocketWriter(stream, 1);
                            sys.stderr = new SocketWriter(stream, 2);

                            if (DebugEventHandler.IsConnected)
                            {
                                var keys = sys.modules.keys();
                                if (sys.modules.__contains__("pydevd_trace"))
                                    sys.modules.pop("pydevd_trace");
                                if (!code.Contains("import pydevd_trace"))
                                    File.WriteAllText(filename, "import pydevd_trace; " + code);
                            }

                            try
                            {
                                ExecuteCommand(stream, sys, main, filename, moduleName, projRoot);
                            }
                            catch (Exception ex)
                            {
                                if (DebugEventHandler.IsConnected
                                    && ex.Message == $"invalid syntax ({new FileInfo(filename).Name}, line 1)")
                                {
                                    File.WriteAllText(filename, "import pydevd_trace\n" + code);

                                    ExecuteCommand(stream, sys, main, filename, moduleName, projRoot);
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

                            var moduleName = GetModuleName(filename, out var projRoot);
                            if (!PythonFileMonitor.IsFolderTracked(projRoot))
                                PythonFileMonitor.MonitorFolderAndSubFolders(projRoot);

                            dynamic inspect = Py.Import("inspect");
                            string directory = Path.GetDirectoryName(filename);
                            sys.path.append(directory);

                            dynamic module = Py.Import(moduleName);
                            dynamic targetMethod = module.GetAttr(methodname);

                            dynamic builtins = Py.Import("builtins");

                            // 2. Scan the module for all functions marked as fixtures
                            var availableFixtures = new Dictionary<string, dynamic>();
                            foreach (var attrName in module.GetAttr("__dict__").keys())
                            {
                                string name = attrName.ToString();
                                dynamic obj = module.GetAttr(name);

                                if (builtins.hasattr(obj, "_is_fixture"))
                                {
                                    availableFixtures[name] = obj;
                                }
                            }

                            main.traceback = null;

                            // 3. Inspect the target method's signature to see what it needs
                            dynamic args = ResolveFixtureArguments(targetMethod, availableFixtures, inspect, main, filename, stream);
                            if (args == null) return;

                            // 4. Run the final method with injected fixtures

                            try
                            {
                                dynamic runpy = Py.Import("execute_path");
                                runpy.run_test_method(targetMethod, args, new PyDict());

                                if (main.traceback != null)
                                {
                                    byte[] msgBytes = Encoding.UTF8.GetBytes(TrimTraceback(main, filename));
                                    stream.Write(msgBytes, 0, msgBytes.Length);
                                }
                            }
                            catch (Exception e)
                            {
                                byte[] msgBytes = Encoding.UTF8.GetBytes(e.Message);
                                stream.Write(msgBytes, 0, args);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    byte[] msgBytes = Encoding.UTF8.GetBytes($"@stderr{ex.Message}");
                    stream.Write(msgBytes, 0, msgBytes.Length);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
    }

    private PyList ResolveFixtureArguments(dynamic targetMethod, Dictionary<string, dynamic> availableFixtures, dynamic inspect, dynamic main, string filename, NetworkStream stream)
    {
        dynamic signature = inspect.signature(targetMethod);
        dynamic parameters = signature.parameters;
        dynamic args = new PyList();

        foreach (var paramEntry in parameters.values())
        {
            string paramName = paramEntry.name.ToString();

            if (availableFixtures.ContainsKey(paramName))
            {
                dynamic fixture = availableFixtures[paramName];

                // Recursively resolve dependencies for the fixture
                dynamic fixtureArgs = ResolveFixtureArguments(fixture, availableFixtures, inspect, main, filename, stream);
                if (fixtureArgs == null)
                    return null;

                dynamic runpy = Py.Import("execute_path");
                dynamic fixtureValue = runpy.run_test_method(fixture, fixtureArgs, new PyDict());

                if (main.traceback != null)
                {
                    byte[] msgBytes = Encoding.UTF8.GetBytes(TrimTraceback(main, filename));
                    stream.Write(msgBytes, 0, msgBytes.Length);
                    return null;
                }
                else
                {
                    foreach (var item in fixtureValue)
                    {
                        args.append(item);
                    }
                }
            }
            else
            {
                byte[] msgBytes = Encoding.UTF8.GetBytes($"E       fixture '{paramName}' not found");
                stream.Write(msgBytes, 0, msgBytes.Length);
                return null;
            }
        }

        return args;
    }

    private void ExecuteCommand(NetworkStream stream, dynamic sys, dynamic main, string filename, string moduleName, string projRoot)
    {
        dynamic runpy = DebugEventHandler.IsConnected
            ? Py.Import("runpy")
            : Py.Import("execute_path");

        try
        {
            if (!string.IsNullOrEmpty(moduleName))
            {
                sys.path.append(projRoot);
                runpy.run_module(moduleName, run_name: "__main__");
            }
            else
            {
                runpy.run_path(filename, run_name: "__main__");
            }
        }
        catch (Exception ex)
        {
            if (ex.Source != "Python.Runtime" || !DebugEventHandler.IsConnected)
            {
                throw;
            }
        }

        if (!DebugEventHandler.IsConnected && main.traceback != null)
        {
            byte[] msgBytes = Encoding.UTF8.GetBytes($"@stderr{TrimTraceback(main, filename)}");
            stream.Write(msgBytes, 0, msgBytes.Length);
        }

        if (main.__builtins__["hasattr"](main, "traceback"))
            main.__builtins__["delattr"](main, "traceback");
    }

    private static string TrimTraceback(dynamic main, string filename)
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

        return trimmed;
    }

    /// <summary>
    /// Search upward from <paramref name="startDirectory"/> for a likely project root.
    /// Project markers: .idea, .git, pyproject.toml, setup.py, setup.cfg.
    /// Returns the full path to the project root if found; otherwise null.
    /// </summary>
    private static string FindProjectRoot(string startDirectory)
    {
        if (string.IsNullOrEmpty(startDirectory))
            return null;

        string cur = startDirectory;
        while (!string.IsNullOrEmpty(cur))
        {
            if (Directory.Exists(Path.Combine(cur, ".idea"))
                || Directory.Exists(Path.Combine(cur, ".git"))
                || File.Exists(Path.Combine(cur, "pyproject.toml"))
                || File.Exists(Path.Combine(cur, "setup.py"))
                || File.Exists(Path.Combine(cur, "setup.cfg")))
            {
                try
                {
                    return Path.GetFullPath(cur);
                }
                catch
                {
                    return cur;
                }
            }

            string parent = Path.GetDirectoryName(cur);
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, cur, StringComparison.OrdinalIgnoreCase))
                break;
            cur = parent;
        }

        return null;
    }

    /// <summary>
    /// Compute the Python importable module name for a given file by searching upward for package directories (contain __init__.py).
    /// Stop searching when reaching explicitProjectRoot (if provided) or when a likely PyCharm project root is found (.idea, .git, pyproject.toml, setup.py, setup.cfg).
    /// Returns a dot-separated module name (e.g. "package.subpackage.module") or the filename without extension if no packages are found.
    /// </summary>
    private static string GetModuleName(string filename, out string projectRoot)
    {
        projectRoot = null;

        if (string.IsNullOrEmpty(filename))
            return string.Empty;

        string fileFullPath;
        try
        {
            fileFullPath = Path.GetFullPath(filename);
        }
        catch
        {
            return string.Empty;
        }

        string fileDir = Path.GetDirectoryName(fileFullPath);
        if (string.IsNullOrEmpty(fileDir))
            return null;

        // Find project root by delegating to helper
        projectRoot = FindProjectRoot(fileDir);

        // Walk upwards from the file's directory, collecting package folder names that contain __init__.py
        var packageParts = new List<string>();
        string current = fileDir;
        while (!string.IsNullOrEmpty(current))
        {
            // If we've found a project root and we've reached it, stop searching (do not include the project root itself)
            if (!string.IsNullOrEmpty(projectRoot))
            {
                try
                {
                    string normalizedCurrent = Path.GetFullPath(current).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    string normalizedRoot = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (string.Equals(normalizedCurrent, normalizedRoot, StringComparison.OrdinalIgnoreCase))
                        break;
                }
                catch
                {
                    // ignore and continue
                }
            }

            if (File.Exists(Path.Combine(current, "__init__.py")))
            {
                packageParts.Add(Path.GetFileName(current));
            }

            string parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                break;
            current = parent;
        }

        packageParts.Reverse();

        var moduleParts = new List<string>(packageParts);
        moduleParts.Add(Path.GetFileNameWithoutExtension(fileFullPath));

        string moduleName = string.Join(".", moduleParts).Trim('.');
        return moduleName;
    }

    public static void Start()
    {
        // avoid creating duplicate background threads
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