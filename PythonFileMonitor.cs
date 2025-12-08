using Python.Runtime;
using System.Collections.Generic;
using System.IO;

namespace PyCharmConnector
{
    public static class PythonFileMonitor
    {
        private static readonly HashSet<string> _paths = new();
        private static readonly HashSet<FileSystemWatcher> _watchers = new();

        public static void AddFileAndPath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)
                && Path.GetDirectoryName(Path.GetFullPath(filePath)) is { } fullPath
                && Directory.Exists(fullPath)
                && !_paths.Contains(fullPath))
            {
                var watcher = new FileSystemWatcher(fullPath, "*.py")
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName
                };
                watcher.Changed += OnFileChanged;
                watcher.Created += OnFileChanged;
                watcher.Renamed += OnFileChanged;
                watcher.Deleted += OnFileChanged;

                watcher.EnableRaisingEvents = true;

                _watchers.Add(watcher);
            }
        }

        private static void OnFileChanged(object sender, FileSystemEventArgs e)
        {
            string changedFile = Path.GetFullPath(e.FullPath);

            using (Py.GIL())
            {
                dynamic sys = Py.Import("sys");
                var keys = sys.modules.keys();
                foreach (PyObject key in keys)
                {
                    dynamic module = sys.modules.get(key);

                    if (module == null)
                        continue;

                    if (module.__dict__.__contains__("__file__")
                        && module.__file__ == changedFile)
                    {
                        sys.modules.pop(key);
                        break;
                    }
                }
            }
        }

        public static void Stop()
        {
            foreach (var _watcher in _watchers)
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Changed -= OnFileChanged;
                _watcher.Created -= OnFileChanged;
                _watcher.Renamed -= OnFileChanged;
                _watcher.Deleted -= OnFileChanged;
                _watcher.Dispose();
            }
        }
    }
}