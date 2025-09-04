using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using PyCharmConnector.ExternalEventHandler;
using Python.Runtime;
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
{
    private static readonly PortMonitor PortMonitor = new(9001);
    private static readonly TempPyFileMonitor PyFileMonitor = new();

    internal static Python Python;

    public Result OnStartup(UIControlledApplication app)
    {
        if (app.IsLateAddinLoading)
        {
            PortMonitor.StartThread();
        }

        Thread serverThread = new Thread(() => StartServerLoop(5000));
        serverThread.IsBackground = true;  // so it won’t block shutdown
        serverThread.Start();

        app.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;

        Python = new(app.ControlledApplication.VersionNumber);
        Python.PortNumber = 9001;

        Python.ConnectExternalEvent = ExternalEvent.Create(new ConnectEventHandler());
        Python.TerminateExternalEvent = ExternalEvent.Create(new TerminateEventHandler());
        Python.SuspendExternalEvent = ExternalEvent.Create(new SuspendEventHandler());
        Python.RunScriptExternalEvent = ExternalEvent.Create(new RunScriptEventHandler());

        RibbonPanel ribbonPanel = app.CreateRibbonPanel("PyCharm Connector");

        // Register external command for suspending
        var suspendPbd = new PushButtonData(
            "SuspendPython",
            "Suspend Python",
            System.Reflection.Assembly.GetExecutingAssembly().Location,
            "PyCharmConnector.SuspendPythonCommand"
        );

        // Register external command for connecting
        var connectPbd = new PushButtonData(
            "ConnectPython",
            "Connect Python",
            System.Reflection.Assembly.GetExecutingAssembly().Location,
            "PyCharmConnector.ConnectPythonCommand"
        );

        // Register external command for connecting
        var executePbd = new PushButtonData(
            "ExecutePython",
            "Execute Python",
            System.Reflection.Assembly.GetExecutingAssembly().Location,
            "PyCharmConnector.ExecutePythonCommand"
        );

        // Set embedded image for the button
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        using (var stream = assembly.GetManifestResourceStream("PyCharmConnector.Resources.pycharm-32.png"))
        {
            if (stream != null)
            {
                var bitmap = new System.Windows.Media.Imaging.PngBitmapDecoder(
                    stream,
                    System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                    System.Windows.Media.Imaging.BitmapCacheOption.OnLoad
                );
                suspendPbd.LargeImage = bitmap.Frames[0];
                connectPbd.LargeImage = bitmap.Frames[0];
                executePbd.LargeImage = bitmap.Frames[0];
            }
        }

        using (var stream = assembly.GetManifestResourceStream("PyCharmConnector.Resources.pycharm-16.png"))
        {
            if (stream != null)
            {
                var bitmap = new System.Windows.Media.Imaging.PngBitmapDecoder(
                    stream,
                    System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                    System.Windows.Media.Imaging.BitmapCacheOption.OnLoad
                );
                suspendPbd.Image = bitmap.Frames[0];
                connectPbd.Image = bitmap.Frames[0];
                executePbd.Image = bitmap.Frames[0];
            }
        }

        ribbonPanel.AddItem(suspendPbd);
        ribbonPanel.AddItem(connectPbd);
        ribbonPanel.AddItem(executePbd);

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        app.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;
        
        Python.ConnectExternalEvent.Dispose();
        Python.TerminateExternalEvent.Dispose();
        Python.SuspendExternalEvent.Dispose();
        
        PortMonitor.Dispose();

        PyFileMonitor?.Dispose();

        return Result.Succeeded;
    }

    private static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        PortMonitor.StartThread();
    }

    private static void StartServerLoop(int port)
    {
        TcpListener listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        Console.WriteLine($"[.NET] Python server listening on port {port}...");

        while (true)
        {
            using var client = listener.AcceptTcpClient();
            Console.WriteLine("[.NET] Client connected");

            using var reader = new StreamReader(client.GetStream());
            string code = reader.ReadToEnd();

            Console.WriteLine("[.NET] Received Python code:");
            Console.WriteLine(code);

            try
            {
                Python.RunScriptPath = code;
                Python.RunScriptExternalEvent.Raise();
            }
            catch (Exception ex)
            {
                Console.WriteLine("[.NET] Error while executing Python code:");
                Console.WriteLine(ex);
            }

            Console.WriteLine("[.NET] Execution finished.\n");
        }
    }

    private class TempPyFileMonitor : IDisposable
    {
        private const string FileContent = "pass # Temporary proxy file for process suspension. Editing will have no affect";
        private FileSystemWatcher _watcher;
        private bool _disposed;
        private readonly object _lock = new();

        public TempPyFileMonitor()
        {
            lock (_lock)
            {
                File.SetAttributes(Python.SuspendFilePath, FileAttributes.Normal);
                File.WriteAllText(Python.SuspendFilePath, FileContent);
                File.SetAttributes(Python.SuspendFilePath, FileAttributes.ReadOnly);

                _watcher?.Dispose();
                _watcher = new FileSystemWatcher(Path.GetDirectoryName(Python.SuspendFilePath), Path.GetFileName(Python.SuspendFilePath))
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size
                };
                _watcher.Changed += OnFileChanged;
                _watcher.EnableRaisingEvents = true;
            }
        }

        private void OnFileChanged(object sender, FileSystemEventArgs e)
        {
            lock (_lock)
            {
                _watcher.EnableRaisingEvents = false;
                try
                {
                    File.SetAttributes(Python.SuspendFilePath, FileAttributes.Normal);
                    File.WriteAllText(Python.SuspendFilePath, FileContent);
                    File.SetAttributes(Python.SuspendFilePath, FileAttributes.ReadOnly);
                }
                finally
                {
                    _watcher.EnableRaisingEvents = true;
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _watcher?.Dispose();
        }
    }
}
