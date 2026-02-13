using Python.Runtime;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace PyCharmConnector
{
    public static class PythonFileMonitor
    {
        private static readonly HashSet<string> _paths = new();
        private static readonly HashSet<FileSystemWatcher> _watchers = new();

        private static Task _lastTask = Task.CompletedTask;
        private static readonly object _taskLock = new();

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

            var dirs = new List<string> { fullRoot };
            try
            {
                foreach (var d in Directory.EnumerateDirectories(fullRoot, "*", SearchOption.AllDirectories))
                    dirs.Add(d);
            }
            catch
            {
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

            lock (_taskLock)
            {
                var previous = _lastTask;

                var current = Task.Run(() =>
                {
                    try
                    {
                        try
                        {
                            previous.Wait();
                        }
                        catch
                        {
                        }

                        using (Py.GIL())
                        {
                            foreach (PyObject key in Python.sys.modules.keys())
                            {
                                if (Python.sys.modules.get(key) is { } mod)
                                    if (mod.__dict__.__contains__("__file__"))
                                        if (mod.__file__ == changedFile)
                                        {
                                            Python.sys.modules.pop(key);
                                            break;
                                        }
                            }
                        }
                    }
                    catch
                    {
                    }
                });

                _lastTask = current;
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

            try
            {
                lock (_taskLock)
                {
                    _lastTask.Wait();
                }
            }
            catch
            {
            }
        }
    }
}