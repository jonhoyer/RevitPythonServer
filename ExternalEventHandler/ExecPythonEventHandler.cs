using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Python.Runtime;
using System;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace PyCharmConnector.ExternalEventHandler;

public class ExecPythonEventHandler : IExternalEventHandler
{
    public static TcpClient client;
    public static NetworkStream _stream;

    public void Execute(UIApplication app)
    {
        using var client = ExecPythonEventHandler.client;
        using var stream = _stream = client.GetStream();

        var buffer = new byte[8192];
        int bytesRead = stream.Read(buffer, 0, buffer.Length);
        var request = Encoding.UTF8.GetString(buffer, 0, bytesRead);

        using (Py.GIL())
        {
            try
            {
                var msg = JObject.Parse(request);
                string command = msg["command"]!.ToString();

                // Python print redirection
                dynamic sys = Py.Import("sys");
                sys.stdout = new SocketWriter(stream);
                sys.stderr = new SocketWriter(stream);

                sys.path.append("C:/Program Files/JetBrains/PyCharm 2024.3.6/plugins/python-ce/helpers/pycharm/");
                sys.path.append(Python.PathToProject);

                // TODO check if variables are present, if doc is opened
                dynamic main = Py.Import("main");
                main.stream = stream;

                if (app.ActiveUIDocument is { } uidoc)
                {
                    main.uidoc = uidoc;
                    if (uidoc.Document is { } doc)
                    {
                        main.doc = doc;
                        main.sel = new PyList();
                        foreach (var id in uidoc.Selection.GetElementIds())
                        {
                            main.sel.append(doc.GetElement(id));
                        }
                    }
                }

                int exitCode = 0;
                try
                {
                    if (command == "exec")
                    {
                        string filename = msg["filename"]!.ToString();
                        string[] args = msg["args"]!.ToObject<string[]>();

                        // Set sys.argv
                        sys.argv = new PyList();
                        sys.argv.append(new PyString(filename));
                        foreach (var arg in args)
                        {
                            sys.argv.append(new PyString(arg));
                        }

                        // Run the file properly
                        dynamic runpy = Py.Import("runpy");
                        runpy.run_path(filename, run_name: "__main__");
                    }
                    else if (command == "pytest")
                    {
                        string filename = msg["filename"]!.ToObject<string>();
                        string methodname = msg["methodname"]!.ToObject<string>();
                        dynamic pytest = Py.Import("pytest");
                        pytest.args = new PyList();
                        pytest.args.append($"{filename}::{methodname}");
                        pytest.args.append("-vv");
                        pytest.args.append("--tb=long");
                        pytest.args.append("-p");
                        pytest.args.append("logreport");
                        pytest.main(pytest.args);
                    }
                }
                catch (Exception ex)
                {
                    var errorMsg = $"[.NET Host Exception] {ex}\n";
                    var errBytes = Encoding.UTF8.GetBytes(errorMsg);
                    stream.Write(errBytes, 0, errBytes.Length);
                    exitCode = 1;
                }

                var _msg = Comm.Message;
                if (!string.IsNullOrEmpty(_msg))
                {
                    string responseJson = JsonConvert.SerializeObject(_msg);
                    byte[] msgBytes = Encoding.UTF8.GetBytes(_msg);
                    stream.Write(msgBytes, 0, msgBytes.Length);
                }
                else
                {
                    var responseObj = new { exitCode = 0, message = "Processed successfully" };
                    string responseJson = JsonConvert.SerializeObject(responseObj);
                    byte[] msgBytes = Encoding.UTF8.GetBytes(responseJson);
                    stream.Write(msgBytes, 0, msgBytes.Length);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
    }

    public string GetName()
    {
        return "ConnectEventHandler";
    }
}
