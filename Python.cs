using System;
using System.Collections.Generic;
using System.IO;
using Python.Runtime;

namespace PyCharmConnector;

public static class Python
{ 
    public static void Main(string[] args)
    {
        // Setup all paths before initializing Python engine
        string pathToPython = @"C:\Users\jonho\AppData\Local\Programs\Python\Python311";
        string path = pathToPython + ";" +
                      Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine);
        Environment.SetEnvironmentVariable("PATH", path, EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable("PYTHONHOME", pathToPython, EnvironmentVariableTarget.Process);

        var lib = new[]
        {
            @"C:\Users\user\source\path\repos\SamplePy\SamplePy2",
            Path.Combine(pathToPython, "Lib"),
            Path.Combine(pathToPython, "DLLs")
        };

        string paths = string.Join(";", lib);
        Environment.SetEnvironmentVariable("PYTHONPATH", paths, EnvironmentVariableTarget.Process);
        
        Runtime.PythonDLL = "python311.dll";
        
        PythonEngine.Initialize();
        using (Py.GIL())
        {
            dynamic np = Py.Import("numpy");
            Console.WriteLine(np.cos(np.pi * 2));

            dynamic sin = np.sin;
            Console.WriteLine(sin(5));

            double c = (double)(np.cos(5) + sin(5));
            Console.WriteLine(c);

            dynamic a = np.array(new List<float> { 1, 2, 3 });
            Console.WriteLine(a.dtype);

            dynamic b = np.array(new List<float> { 6, 5, 4 }, dtype: np.int32);
            Console.WriteLine(b.dtype);

            Console.WriteLine(a * b);
        }
    }
}
