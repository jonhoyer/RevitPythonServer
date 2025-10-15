using Autodesk.Revit.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Python.Runtime;
using System;
using System.Net.Sockets;
using System.Text;

namespace PyCharmConnector.ExternalEventHandler;

public class RunEventHandler : IExternalEventHandler
{
    public static TcpClient client;
    public static NetworkStream _stream;

    public void Execute(UIApplication app)
    {
        using var client = RunEventHandler.client;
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
                        sys.stdout = new SocketWriter(stream, 1);
                        sys.stderr = new SocketWriter(stream, 2);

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

                        var responseObj = new { exitCode = 0, message = "Processed successfully" };
                        string responseJson = JsonConvert.SerializeObject(responseObj);
                        byte[] msgBytes = Encoding.UTF8.GetBytes(responseJson);
                        stream.Write(msgBytes, 0, msgBytes.Length);
                    }
                    else if (command == "pytest")
                    {
                        sys.stdout = new SilentSocketWriter(stream, 1);
                        sys.stderr = new SilentSocketWriter(stream, 2);

                        string filename = msg["filename"]!.ToObject<string>();
                        string methodname = msg["methodname"]!.ToObject<string>();
                        dynamic pytest = Py.Import("pytest");
                        pytest.logreport = null;
                        pytest.args = new PyList();
                        pytest.args.append($"{filename}::{methodname}");
                        pytest.args.append("-vv");
                        pytest.args.append("--tb=long");
                        pytest.args.append("-p");
                        pytest.args.append("logreport");
                        pytest.main(pytest.args);

                        var logreport = (string)pytest.logreport;
                        if (!string.IsNullOrEmpty(logreport))
                        {
                            byte[] msgBytes = Encoding.UTF8.GetBytes(logreport);
                            stream.Write(msgBytes, 0, msgBytes.Length);
                        }
                    }
                }
                catch (Exception ex)
                {
                    var errorMsg = $"[.NET Host Exception] {ex}\n";
                    var errBytes = Encoding.UTF8.GetBytes(errorMsg);
                    stream.Write(errBytes, 0, errBytes.Length);
                    exitCode = 1;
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
