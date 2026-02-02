using Python.Runtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace PyCharmConnector
{
    public static class PythonFileMonitor
    {
        private static readonly HashSet<string> _paths = new();
        private static readonly HashSet<FileSystemWatcher> _watchers = new();

        // Task chain used to serialize file-change handling.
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

            // Create a worker task that will wait for previously scheduled tasks to finish
            // before executing. This serializes the actual work while starting a new task
            // immediately on each event.
            lock (_taskLock)
            {
                var previous = _lastTask;

                // Schedule the new work on the threadpool (background).
                var current = Task.Run(() =>
                {
                    try
                    {
                        // Wait for any previously scheduled handler to finish.
                        try
                        {
                            previous.Wait();
                        }
                        catch
                        {
                            // Swallow exceptions from previous task to ensure chain continues.
                        }

                        // Perform the Python module unload while holding the GIL.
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
                    catch
                    {
                        // Intentionally swallow to avoid unobserved task exceptions
                        // breaking the serial chain. If you have logging, log here.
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

            // Optionally wait for outstanding handlers to complete when stopping.
            try
            {
                lock (_taskLock)
                {
                    _lastTask.Wait();
                }
            }
            catch
            {
                // ignore
            }
        }
    }
}