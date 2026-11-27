using System.Net.Sockets;
using System.Text;
using ChatCommon;

namespace ChatServer;

public class ClientHandler
{
    private readonly ChatServer _server;
    private readonly TcpClient _tcp;
    private StreamReader _reader = null!;
    private StreamWriter _writer = null!;
    public string? Nick { get; set; }

    public ClientHandler(ChatServer server, TcpClient tcp)
    {
        _server = server; _tcp = tcp;
    }

    public void Send(string line)
    {
        try { _writer.WriteLine(line); _writer.Flush(); }
        catch { }
    }

    public void Run()
    {
        try
        {
            var stream = _tcp.GetStream();
            _reader = new StreamReader(stream, Encoding.UTF8);
            _writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

            var login = ChatMessage.FromJson(_reader.ReadLine()!);
            if (login.Type != "login" || !_server.TryLogin(this, login.Nick))
            {
                Send(new ChatMessage("login_fail", "server",
                    "Ник занят или неверный запрос", DateTime.Now).ToJson());
                _tcp.Close();
                return;
            }
            Send(new ChatMessage("login_ok", "server", "", DateTime.Now).ToJson());

            string? line;
            while ((line = _reader.ReadLine()) != null)
            {
                var msg = ChatMessage.FromJson(line);
                if (msg.Type == "text")
                {
                    if (msg.To != null)
                    {
                        _server.SendTo(msg.To, msg);
                        Send(msg.ToJson());
                    }
                    else _server.Broadcast(msg);
                }
            }
        }
        catch { }
        finally
        {
            _server.Remove(this);
            _tcp.Close();
        }
    }
}