using System.IO;
using System.Net.Sockets;
using System.Text;
using ChatProtocol;

namespace ChatServerApp;

public sealed class ClientHandler
{
    private readonly ChatServer _server;
    private readonly TcpClient _client;
    private readonly object _writeLock = new();
    private StreamWriter? _writer;
    private bool _registered;

    public string Nick { get; private set; } = string.Empty;

    public ClientHandler(ChatServer server, TcpClient client)
    {
        _server = server;
        _client = client;
    }

    public void Run()
    {
        try
        {
            using (_client)
            using (NetworkStream stream = _client.GetStream())
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            using (var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true })
            {
                _writer = writer;

                string? firstLine = reader.ReadLine();
                if (firstLine is null)
                    return;

                ChatMessage? joinMsg = ChatMessage.FromJson(firstLine);
                if (joinMsg is null || joinMsg.Type != "join" || string.IsNullOrWhiteSpace(joinMsg.Nick))
                {
                    Send(new ChatMessage("join_fail", Text: "Некорректный запрос входа", Time: ChatMessage.NowTime()));
                    return;
                }

                string desiredNick = joinMsg.Nick.Trim();
                if (!_server.TryRegisterClient(this, desiredNick, out string? errorReason))
                {
                    Send(new ChatMessage("join_fail", Text: errorReason ?? "Ник занят", Time: ChatMessage.NowTime()));
                    return;
                }

                Nick = desiredNick;
                _registered = true;

                List<string> onlineUsers = _server.GetOnlineUsers();
                List<ChatMessage> recentHistory = _server.GetRecentHistory(20);

                Send(new ChatMessage(
                    Type: "join_ok",
                    Nick: Nick,
                    Text: "Успешный вход",
                    Time: ChatMessage.NowTime(),
                    Users: onlineUsers,
                    History: recentHistory
                ));

                _server.BroadcastSystem($"{Nick} вошёл в чат");
                _server.BroadcastUserList();

                while (reader.ReadLine() is { } line)
                {
                    ChatMessage? msg = ChatMessage.FromJson(line);
                    if (msg is null)
                        continue;

                    switch (msg.Type)
                    {
                        case "text":
                            if (!string.IsNullOrWhiteSpace(msg.Text))
                            {
                                var outgoing = new ChatMessage(
                                    Type: "text",
                                    Nick: Nick,
                                    Text: msg.Text.Trim(),
                                    Time: ChatMessage.NowTime()
                                );
                                _server.BroadcastText(outgoing);
                            }
                            break;

                        case "private":
                            if (!string.IsNullOrWhiteSpace(msg.To) && !string.IsNullOrWhiteSpace(msg.Text))
                            {
                                var pm = new ChatMessage(
                                    Type: "private",
                                    Nick: Nick,
                                    To: msg.To.Trim(),
                                    Text: msg.Text.Trim(),
                                    Time: ChatMessage.NowTime()
                                );
                                _server.SendPrivate(pm);
                            }
                            break;
                    }
                }
            }
        }
        catch (IOException)
        {
            // Клиент закрыл соединение
        }
        catch (ObjectDisposedException)
        {
            // Сокет закрыт
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WARN] Ошибка клиента '{Nick}': {ex.Message}");
        }
        finally
        {
            if (_registered)
            {
                _server.RemoveClient(this);
                _server.BroadcastSystem($"{Nick} вышел из чата");
                _server.BroadcastUserList();
            }
        }
    }

    public void Send(ChatMessage message)
    {
        try
        {
            lock (_writeLock)
            {
                _writer?.WriteLine(message.ToJson());
            }
        }
        catch
        {
            // Обрабатывается при закрытии потока
        }
    }

    public void CloseConnection()
    {
        try
        {
            _client.Close();
        }
        catch
        {
            // Игнорируем ошибки закрытия
        }
    }
}