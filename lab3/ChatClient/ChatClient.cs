using System.Net.Sockets;
using System.Text;
using ChatCommon;

namespace ChatClient;

public class ChatClient
{
    private TcpClient? _tcp;
    private StreamWriter? _writer;
    private Thread? _readThread;

    public event Action<ChatMessage>? MessageReceived;
    public event Action? Disconnected;

    public bool Connect(string host, int port, string nick)
    {
        try
        {
            _tcp = new TcpClient();
            _tcp.Connect(host, port);
            var stream = _tcp.GetStream();
            _writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
            var reader = new StreamReader(stream, Encoding.UTF8);

            _writer.WriteLine(new ChatMessage("login", nick, "", DateTime.Now).ToJson());

            string? first = reader.ReadLine();
            if (first == null) return false;
            var reply = ChatMessage.FromJson(first);
            if (reply.Type == "login_fail") return false;

            _readThread = new Thread(() => ReadLoop(reader)) { IsBackground = true };
            _readThread.Start();
            return true;
        }
        catch { return false; }
    }

    private void ReadLoop(StreamReader reader)
    {
        try
        {
            string? line;
            while ((line = reader.ReadLine()) != null)
                MessageReceived?.Invoke(ChatMessage.FromJson(line));
        }
        catch { }
        finally { Disconnected?.Invoke(); }
    }

    public void Send(ChatMessage msg) => _writer?.WriteLine(msg.ToJson());

    public void Close()
    {
        try { _tcp?.Close(); } catch { }
    }
}