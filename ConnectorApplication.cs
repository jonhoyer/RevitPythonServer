using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using PyCharmConnector.ExternalEventHandler;
using System;
using System.IO;
using System.Threading;

namespace PyCharmConnector;

public class ConnectorApplication : IExternalApplication
{
    private static readonly PortMonitor Monitor = new(9001);

    internal static Python Python;

    // Add monitor for temp .py file
    private TempPyFileMonitor _tempPyFileMonitor;

    public Result OnStartup(UIControlledApplication app)
    {
        if (app.IsLateAddinLoading)
        {
            Monitor.StartThread();
        }

        app.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;

        Python = new(app.ControlledApplication.VersionNumber);
        Python.PortNumber = 9001;

        // Create and monitor the temp .py file
        _tempPyFileMonitor = new TempPyFileMonitor();
        Python.SuspendFilePath = _tempPyFileMonitor.CurrentFilePath;

        Python.ConnectExternalEvent = ExternalEvent.Create(new ConnectEventHandler());
        Python.TerminateExternalEvent = ExternalEvent.Create(new TerminateEventHandler());
        Python.SuspendExternalEvent = ExternalEvent.Create(new SuspendEventHandler());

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
        
        Monitor.Dispose();

        // Clean up temp file
        _tempPyFileMonitor?.Dispose();

        return Result.Succeeded;
    }

    private static void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
    {
        Monitor.StartThread();
    }

    private class TempPyFileMonitor : IDisposable
    {
        private const string FileContent = "pass # Temporary proxy file for process suspension. Editing will have no affect";
        private FileSystemWatcher _watcher;
        private string _currentFilePath;
        private bool _disposed;
        private readonly object _lock = new();

        public string CurrentFilePath => _currentFilePath;

        public TempPyFileMonitor()
        {
            CreateAndWatchNewFile();
        }

        private void CreateAndWatchNewFile()
        {
            lock (_lock)
            {
                // Always use the same file name in the temp directory
                string tempPath = Path.GetTempPath();
                string tempFile = Path.Combine(tempPath, "suspend.py");
                File.WriteAllText(tempFile, FileContent);
                File.SetAttributes(tempFile, FileAttributes.ReadOnly);
                _currentFilePath = tempFile;
                Python.SuspendFilePath = tempFile;
                Python.SuspendFileFolder = tempPath;

                // Setup watcher
                _watcher?.Dispose();
                _watcher = new FileSystemWatcher(Path.GetDirectoryName(tempFile), Path.GetFileName(tempFile))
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
                    // Remove read-only to allow deletion
                    File.SetAttributes(_currentFilePath, FileAttributes.Normal);
                    string oldFile = _currentFilePath;
                    CreateAndWatchNewFile();
                    try { File.Delete(oldFile); } catch { /* ignore */ }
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
            try
            {
                File.SetAttributes(_currentFilePath, FileAttributes.Normal);
                File.Delete(_currentFilePath);
            }
            catch { /* ignore */ }
        }
    }
}
