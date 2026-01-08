using System.Net.Sockets;
using System.Text;

public class SocketWriter
{
    private readonly NetworkStream _stream;
    private readonly int _fileno;

    internal static bool _stderr = false;

    public SocketWriter(NetworkStream stream, int fileno) // fileno: 1 for stderr; 2 for stderr
    {
        _stream = stream;
        _fileno = fileno;
    }

    public void write(string text)
    {
        if (text == "Traceback (most recent call last):\n")
        {
            _stderr = true;
        }

        if (!string.IsNullOrEmpty(text))
        {
            try
            {
                var data = Encoding.UTF8.GetBytes(_stderr ? $"@stderr{text}": text);
                _stream.Write(data, 0, data.Length);
                _stream.Flush();
            }
            catch (System.ObjectDisposedException)
            {
            }
        }
    }

    public void flush() { }

    public string encoding => "utf-8";

    public string errors => "strict";

    public bool isatty() => false;

    public int fileno() => _fileno;
}
