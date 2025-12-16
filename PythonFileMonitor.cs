using Python.Runtime;
using System;
using System.Collections.Generic;
using System.IO;

namespace PyCharmConnector
{
    public static class PythonFileMonitor
    {
        private static readonly HashSet<string> _paths = new();
        private static readonly HashSet<FileSystemWatcher> _watchers = new();

        public static bool IsFolderTracked(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath))
                return false;

            try
            {
                var full = Path.GetFullPath(folderPath);
                return _paths.Contains(full);
            }
            catch
            {
                return false;
            }
        }

        public static void MonitorFolderAndSubFolders(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath))
                return;

            string fullRoot;
            try
            {
                fullRoot = Path.GetFullPath(folderPath);
            }
            catch
            {
                return;
            }

            if (!Directory.Exists(fullRoot))
                return;

            // collect root and all subdirectories
            var dirs = new List<string> { fullRoot };
            try
            {
                foreach (var d in Directory.EnumerateDirectories(fullRoot, "*", SearchOption.AllDirectories))
                    dirs.Add(d);
            }
            catch
            {
                // ignore directories we can't access
            }

            foreach (var dir in dirs)
            {
                if (string.IsNullOrWhiteSpace(dir) || _paths.Contains(dir))
                    continue;

                var watcher = new FileSystemWatcher(dir, "*.py")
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
                _paths.Add(dir);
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

            _watchers.Clear();
            _paths.Clear();
        }
    }
}