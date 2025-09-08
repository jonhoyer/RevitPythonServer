using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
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

    public void Execute(UIApplication app)
    {
        var uidoc = app.ActiveUIDocument;
        var doc = uidoc.Document;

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

                // TODO check if variables are present, if doc is opened
                dynamic main = Py.Import("main");
                main.uidoc = uidoc;
                main.doc = doc;
                main.sel = new PyList();
                foreach (var id in uidoc.Selection.GetElementIds())
                {
                    main.sel.append(doc.GetElement(id));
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
                        exitCode = 0;
                    }
                    else if (command == "pytest")
                    {
                        dynamic pytest = Py.Import("pytest");
                        pytest.args = new PyList();
                        foreach (var arg in msg["args"]!.ToObject<string[]>())
                        {
                            pytest.args.append(arg);
                        }
                        exitCode = pytest.main(pytest.args);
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
                var marker = $"[EXIT_CODE:{exitCode}]\n";
                var markerBytes = Encoding.UTF8.GetBytes(marker);
                stream.Write(markerBytes, 0, markerBytes.Length);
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
