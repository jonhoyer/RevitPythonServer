using System.Net.Sockets;
using System.Text;

public class SocketWriter
{
    private readonly NetworkStream _stream;
    private readonly int _fileno;

    public SocketWriter(NetworkStream stream, int fileno) // fileno: 1 for stderr; 2 for stderr
    {
        _stream = stream;
        _fileno = fileno;
    }

    public void write(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        var data = Encoding.UTF8.GetBytes(text);
        _stream.Write(data, 0, data.Length);
        _stream.Flush();
    }

    public void flush() { }

    public string encoding => "utf-8";

    public string errors => "strict";

    public bool isatty() => false;

    public int fileno() => _fileno;
}

public class SilentSocketWriter
{
    private readonly NetworkStream _stream;
    private readonly int _fileno;

    public SilentSocketWriter(NetworkStream stream, int fileno) // fileno: 1 for stderr; 2 for stderr
    {
        _stream = stream;
        _fileno = fileno;
    }

    public void write(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        _stream.Flush();
    }

    public void flush() { }

    public string encoding => "utf-8";

    public string errors => "strict";

    public bool isatty() => false;

    public int fileno() => _fileno;
}
