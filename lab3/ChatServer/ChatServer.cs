using System.Net;
using System.Net.Sockets;
using ChatCommon;

namespace ChatServer;

public class ChatServer
{
    private readonly TcpListener _listener;
    private readonly List<ClientHandler> _clients = new();
    private readonly object _lock = new();
    private readonly List<ChatMessage> _history = new();
    private const string HistoryFile = "history.jsonl";

    public ChatServer(int port)
    {
        _listener = new TcpListener(IPAddress.Any, port);
        LoadHistory();
    }

    private void LoadHistory()
    {
        if (!File.Exists(HistoryFile)) return;
        try
        {
            var lines = File.ReadAllLines(HistoryFile);
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try { _history.Add(ChatMessage.FromJson(line)); } catch { }
            }
        }
        catch { }
    }

    public void Start()
    {
        _listener.Start();
        new Thread(AcceptLoop) { IsBackground = true }.Start();
    }

    public void Stop() => _listener.Stop();

    private void AcceptLoop()
    {
        while (true)
        {
            try
            {
                var tcp = _listener.AcceptTcpClient();
                var handler = new ClientHandler(this, tcp);
                new Thread(handler.Run) { IsBackground = true }.Start();
            }
            catch { break; }
        }
    }

    public bool TryLogin(ClientHandler handler, string nick)
    {
        lock (_lock)
        {
            if (_clients.Any(c => c.Nick == nick)) return false;
            handler.Nick = nick;
            _clients.Add(handler);
        }

        // Отправляем последние 20 сообщений
        var last20 = _history.TakeLast(20).ToList();
        foreach (var h in last20)
        {
            handler.Send(h.ToJson());
        }

        Broadcast(new ChatMessage("system", "server", $"{nick} вошёл в чат", DateTime.Now));
        BroadcastUsers();
        return true;
    }

    public void Remove(ClientHandler handler)
    {
        lock (_lock) { if (!_clients.Remove(handler)) return; }
        Broadcast(new ChatMessage("system", "server", $"{handler.Nick} вышел из чата", DateTime.Now));
        BroadcastUsers();
    }

    public void Broadcast(ChatMessage msg)
    {
        string line = msg.ToJson();

        if (msg.Type == "text")
        {
            lock (_lock)
            {
                _history.Add(msg);
                if (_history.Count > 100) _history.RemoveAt(0);
                try
                {
                    File.AppendAllText(HistoryFile, msg.ToJson() + "\n");
                }
                catch { }
            }
        }

        ClientHandler[] snapshot;
        lock (_lock) snapshot = _clients.ToArray();
        foreach (var c in snapshot) c.Send(line);
    }

    public void BroadcastUsers()
    {
        string[] nicks;
        lock (_lock) nicks = _clients.Select(c => c.Nick!).ToArray();
        var msg = new ChatMessage("users", "server", "", DateTime.Now) { Users = nicks };
        Broadcast(msg);
    }

    public void SendTo(string nick, ChatMessage msg)
    {
        ClientHandler? target;
        lock (_lock) target = _clients.FirstOrDefault(c => c.Nick == nick);
        target?.Send(msg.ToJson());
    }
}