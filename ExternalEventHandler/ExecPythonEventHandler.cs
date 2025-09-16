using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;
using Python.Runtime;
using System;
using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;

namespace PyCharmConnector.ExternalEventHandler;

public class ExecPythonEventHandler : IExternalEventHandler
{
    public static TcpClient client;

    public void Execute(UIApplication app)
    {

        using var client = ExecPythonEventHandler.client;
        using var stream = client.GetStream();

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
                
                // TODO check if variables are present, if doc is opened
                dynamic main = Py.Import("main");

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
                        pytest.args.append("-v");
                        exitCode = pytest.main(pytest.args);

                        // sys.path.append(new PyString("C:\\Users\\hoyer\\source\\repos\\fireschnupfen\\PythonProject1\\test\\"));
                        // dynamic module = Py.Import("py_test");
                        // using (PyObject pyMethod = module.GetAttr(methodname))
                        // {
                        //     dynamic result = pyMethod.Invoke();
                        //     // Do something with result
                        // }
                    }
                }
                catch (Exception ex)
                {
                    var errorMsg = $"[.NET Host Exception] {ex}\n";
                    var errBytes = Encoding.UTF8.GetBytes(errorMsg);
                    stream.Write(errBytes, 0, errBytes.Length);
                    exitCode = 1;
                }

                // Send exit marker
                // var marker = $"[EXIT_CODE:{exitCode}]\n";
                // var markerBytes = Encoding.UTF8.GetBytes(marker);
                // stream.Write(markerBytes, 0, markerBytes.Length);

                var responseObj = new { exitCode = exitCode, message = "Processed successfully" };
                string responseJson = JsonConvert.SerializeObject(responseObj);
                byte[] responseBytes = Encoding.UTF8.GetBytes(responseJson);
                stream.Write(responseBytes, 0, responseBytes.Length);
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
