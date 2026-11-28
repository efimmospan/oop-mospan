using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ChatProtocol;

namespace ChatServerApp;

public sealed class ChatServer
{
    private readonly int _port;
    private readonly string _historyFilePath;
    private readonly object _lock = new();
    private readonly object _historyLock = new();

    private readonly Dictionary<string, ClientHandler> _clientsByNick = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ChatMessage> _history = new();

    private TcpListener? _listener;
    private volatile bool _isRunning;

    public ChatServer(int port, string historyFilePath = "chat_history.jsonl")
    {
        _port = port;
        _historyFilePath = historyFilePath;
        LoadHistoryFromFile();
    }

    public void Start()
    {
        _listener = new TcpListener(IPAddress.Any, _port);
        _listener.Start();
        _isRunning = true;

        Console.WriteLine($"[LABARAT 3 CHAT] Сервер запущен на порту {_port}. Ожидание подключений...");

        while (_isRunning)
        {
            try
            {
                TcpClient client = _listener.AcceptTcpClient();
                var handler = new ClientHandler(this, client);
                var thread = new Thread(handler.Run)
                {
                    IsBackground = true,
                    Name = "ClientHandlerThread"
                };
                thread.Start();
            }
            catch (SocketException) when (!_isRunning)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Ошибка приёма подключения: {ex.Message}");
            }
        }
    }

    public void Stop()
    {
        _isRunning = false;
        _listener?.Stop();

        List<ClientHandler> snapshot;
        lock (_lock)
        {
            snapshot = _clientsByNick.Values.ToList();
            _clientsByNick.Clear();
        }

        foreach (var client in snapshot)
        {
            client.CloseConnection();
        }
    }

    public bool TryRegisterClient(ClientHandler handler, string nick, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(nick) || nick.Length > 24)
        {
            error = "Ник должен быть длиной от 1 до 24 символов.";
            return false;
        }

        lock (_lock)
        {
            if (_clientsByNick.ContainsKey(nick))
            {
                error = $"Ник '{nick}' уже занят.";
                return false;
            }

            _clientsByNick[nick] = handler;
            Console.WriteLine($"[+] Подключился '{nick}'. Онлайн: {_clientsByNick.Count}");
            return true;
        }
    }

    public void RemoveClient(ClientHandler handler)
    {
        if (string.IsNullOrEmpty(handler.Nick))
            return;

        lock (_lock)
        {
            if (_clientsByNick.TryGetValue(handler.Nick, out var current) && ReferenceEquals(current, handler))
            {
                _clientsByNick.Remove(handler.Nick);
                Console.WriteLine($"[-] Отключился '{handler.Nick}'. Онлайн: {_clientsByNick.Count}");
            }
        }
    }

    public List<string> GetOnlineUsers()
    {
        lock (_lock)
        {
            return _clientsByNick.Values
                .Select(c => c.Nick)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    public void BroadcastText(ChatMessage message)
    {
        AppendHistory(message);
        Broadcast(message);
    }

    public void BroadcastSystem(string text)
    {
        var sysMsg = new ChatMessage(
            Type: "system",
            Nick: "system",
            Text: text,
            Time: ChatMessage.NowTime()
        );
        AppendHistory(sysMsg);
        Broadcast(sysMsg);
    }

    public void BroadcastUserList()
    {
        var usersMsg = new ChatMessage(
            Type: "users",
            Time: ChatMessage.NowTime(),
            Users: GetOnlineUsers()
        );
        Broadcast(usersMsg);
    }

    public void SendPrivate(ChatMessage privateMessage)
    {
        ClientHandler? sender;
        ClientHandler? recipient;

        lock (_lock)
        {
            _clientsByNick.TryGetValue(privateMessage.Nick, out sender);
            _clientsByNick.TryGetValue(privateMessage.To ?? string.Empty, out recipient);
        }

        if (recipient is null)
        {
            sender?.Send(new ChatMessage(
                Type: "system",
                Text: $"Пользователь '{privateMessage.To}' не в сети.",
                Time: ChatMessage.NowTime()
            ));
            return;
        }

        recipient.Send(privateMessage);

        if (!ReferenceEquals(sender, recipient))
        {
            sender?.Send(privateMessage);
        }
    }

    public List<ChatMessage> GetRecentHistory(int count)
    {
        lock (_historyLock)
        {
            return _history.TakeLast(count).ToList();
        }
    }

    private void Broadcast(ChatMessage message)
    {
        List<ClientHandler> targets;
        lock (_lock)
        {
            targets = _clientsByNick.Values.ToList();
        }

        foreach (var client in targets)
        {
            client.Send(message);
        }
    }

    private void LoadHistoryFromFile()
    {
        lock (_historyLock)
        {
            _history.Clear();
            if (!File.Exists(_historyFilePath))
                return;

            try
            {
                foreach (string line in File.ReadLines(_historyFilePath, Encoding.UTF8))
                {
                    var msg = ChatMessage.FromJson(line);
                    if (msg is not null)
                    {
                        _history.Add(msg);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WARN] Не удалось прочитать историю: {ex.Message}");
            }
        }
    }

    private void AppendHistory(ChatMessage message)
    {
        if (message.Type == "private")
            return;

        lock (_historyLock)
        {
            _history.Add(message);
            try
            {
                File.AppendAllText(_historyFilePath, message.ToJson() + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WARN] Не удалось сохранить историю: {ex.Message}");
            }
        }
    }
}