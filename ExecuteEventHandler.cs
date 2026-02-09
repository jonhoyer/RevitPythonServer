using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;
using Python.Runtime;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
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
        var assemblyFiles = new HashSet<string>()
        {
            "Helpers",
            "Storage2",
            "Collections2",
            "ParameterManagement2",
            "Utilities2",
            "AutomationTables2",
            "FilterAutomationTables",
            "ParameterAutomationTables",
            "BrowserAutomationTables",
        };

        if (_isLoaded)
        {
            using (Py.GIL())
            {
                dynamic sys = Py.Import("sys");

                foreach (var mod in assemblyFiles)
                {
                    if (sys.modules.__contains__(mod))
                    {
                        sys.modules.pop(mod);
                    }
                }
            }
        }
        else
        {
            _isLoaded = true;
        }

        var path = @"C:\Users\hoyer\AppData\Roaming\Autodesk\Revit\Addins\2024\RevitAutomationTables";

        foreach (var fileName in assemblyFiles)
        {
            var sourceFile = Path.Combine(path, $"{fileName}.dll");
            if (File.Exists(sourceFile))
            {
                var assemblyName = AssemblyName.GetAssemblyName(sourceFile);
                var loadedAssembly = AppDomain.CurrentDomain.GetAssemblies()
                    .Where(a => a.GetName().Name == assemblyName.Name)
                    .OrderByDescending(a => a.GetName().Version)
                    .FirstOrDefault();

                if (loadedAssembly == null || assemblyName.Version > loadedAssembly.GetName().Version)
                {
                    var bytes = File.ReadAllBytes(sourceFile);
                    Assembly.Load(bytes);
                }
            }
        }

        PythonEngine.ShutdownLight();
        PythonEngine.InitializeLight();

        // if (AssemblyFileMonitor.NewFiles is { Count: > 0 })
        // {
        //     AssemblyFileMonitor.UpdateAssemblies();
        // 
        //     PythonEngine.ShutdownLight();
        //     PythonEngine.InitializeLight();
        // }*/

        var reloadMods = new HashSet<string>();

        using (Py.GIL())
        {
            try
            {
                Python.SetupVariables(app);

                // Loop to process multiple requests if they are sent in sequence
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
        {
            throw new Exception();
        }

        var request = Encoding.UTF8.GetString(buffer, 0, bytesRead);

        try
        {
            if (JObject.Parse(request) is { } msg
                && msg["command"]!.ToString() is { } command)
            {
                if (command == "exec")
                {
                    string filename = msg["filename"]!.ToString();
                    string[] args = msg["args"]!.ToObject<string[]>();

                    Python.sys.argv = new PyList();
                    Python.sys.argv.append(new PyString(filename));
                    foreach (var arg in args)
                        Python.sys.argv.append(new PyString(arg));

                    string code = File.ReadAllText(filename);

                    Python.sys.stdout = new SocketWriter(stream, 1);
                    Python.sys.stderr = new SocketWriter(stream, 2);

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
                else if (command == "pytest")
                {
                    Python.sys.stdout = new SilentSocketWriter(stream, 1);
                    Python.sys.stderr = new SilentSocketWriter(stream, 2);

                    string filename = msg["filename"].ToObject<string>();
                    string methodname = msg["methodname"].ToObject<string>();
                    string folderName = Path.GetDirectoryName(filename);

                    var moduleName = GetModuleName(filename, out var projRoot);
                    if (!PythonFileMonitor.IsFolderTracked(projRoot))
                        PythonFileMonitor.MonitorFolderAndSubFolders(projRoot);

                    Python.sys.path.append(projRoot);
                    Python.sys.path.append(Path.GetDirectoryName(filename));

                    if (!reloadedModules.Contains(filename))
                    {
                        var keys = Python.sys.modules.keys();
                        foreach (PyObject key in keys)
                        {
                            dynamic mod = Python.sys.modules.get(key);

                            if (mod == null)
                                continue;

                            if (mod.__dict__.__contains__("__file__")
                                && mod.__file__ == filename)
                            {
                                Python.sys.modules.pop(key);
                                reloadedModules.Add(filename);
                                break;
                            }
                        }
                    }

                    dynamic module = Py.Import(moduleName);
                    dynamic targetMethod = module.GetAttr(methodname);

                    Python.main.traceback = null;

                    // 3. Inspect the target method's signature to see what it needs
                    dynamic args = ResolveFixtureArguments(targetMethod, moduleName, stream);
                    if (args == null) throw new Exception();

                    // 4. Run the final method with injected fixtures

                    try
                    {
                        if (!Python.FixtureValues.ContainsKey(moduleName))
                            Python.FixtureValues[moduleName] = new();

                        dynamic runpy = Py.Import("execute_path");
                        dynamic result = runpy.run_test_method(targetMethod, args, new PyDict());

                        if (Python.main.traceback != null)
                        {
                            byte[] msgBytes = Encoding.UTF8.GetBytes(Python.main.traceback.ToString());
                            stream.Write(msgBytes, 0, msgBytes.Length);
                        }

                        if (targetMethod.ToString().StartsWith("<pytest_fixture"))
                        {
                            foreach (var x in result)
                            {
                                Python.FixtureValues[moduleName][methodname] = x;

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
                    catch (Exception e)
                    {
                        byte[] msgBytes = Encoding.UTF8.GetBytes(e.Message);
                        stream.Write(msgBytes, 0, msgBytes.Length);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            byte[] msgBytes = Encoding.UTF8.GetBytes($"@stderr{ex.Message}");
            stream.Write(msgBytes, 0, msgBytes.Length);
        }

        stream.Close();
        stream.Dispose();
        Thread.Sleep(PollIntervalMs);
    }

    private PyList ResolveFixtureArguments(dynamic targetMethod, string modulename, NetworkStream stream)
    {
        dynamic signature = Python.inspect.signature(targetMethod);
        dynamic parameters = signature.parameters;
        dynamic args = new PyList();

        foreach (var paramEntry in parameters.values())
        {
            string paramName = paramEntry.name.ToString();

            if (Python.FixtureValues.TryGetValue(modulename, out var module)
                && module.TryGetValue(paramName, out var fixtureValue))
            {
                args.append(fixtureValue);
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

    private void ExecuteCommand(NetworkStream stream, string filename)
    {
        var moduleName = GetModuleName(filename, out string projRoot);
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
            byte[] msgBytes = Encoding.UTF8.GetBytes($"@stderr{Python.main.traceback.ToString()}");
            stream.Write(msgBytes, 0, msgBytes.Length);
        }

        if (Python.builtins.hasattr(Python.main, "traceback"))
            Python.builtins.delattr(Python.main, "traceback");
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
                || Directory.Exists(Path.Combine(cur, ".git")))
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

        // Walk upwards from the file's directory, collecting package folder names that contain __init__.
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