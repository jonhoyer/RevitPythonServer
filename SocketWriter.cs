using System.Net.Sockets;
using System.Text;

public class SocketWriter
{
    private readonly NetworkStream _stream;

    public SocketWriter(NetworkStream stream)
    {
        _stream = stream;
    }

    public void write(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        var data = Encoding.UTF8.GetBytes(text);
        // _stream.Write(data, 0, data.Length);
        _stream.Flush();
    }

    public void flush() { }

    public string encoding => "utf-8";

    public string errors => "strict";

    public bool isatty() => false;

    public int fileno() => 1; // stdout (2 for stderr)
}
