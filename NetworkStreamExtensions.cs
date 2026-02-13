using System.Net.Sockets;
using System.Text;

namespace PyCharmConnector;

public static class NetworkStreamExtensions
{
    public static void WriteString(this NetworkStream stream, string data)
    {
        var bytes = Encoding.UTF8.GetBytes(data);
        stream.Write(bytes, 0, bytes.Length);
    }
}
