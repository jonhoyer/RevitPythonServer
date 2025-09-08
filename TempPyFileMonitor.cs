using System;
using System.IO;

namespace PyCharmConnector;

public class TempPyFileMonitor : IDisposable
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
