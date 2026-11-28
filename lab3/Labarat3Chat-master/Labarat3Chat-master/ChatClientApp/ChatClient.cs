using System.IO;
using System.Net.Sockets;
using System.Text;
using ChatProtocol;

namespace ChatClientApp;

public sealed class ChatClient : IDisposable
{
    private readonly object _writeLock = new();
    private TcpClient? _client;
    private StreamWriter? _writer;
    private Thread? _readThread;
    private volatile bool _isConnected;

    public event Action<ChatMessage>? MessageReceived;
    public event Action<string>? Disconnected;

    public string Nick { get; private set; } = string.Empty;
    public bool IsConnected => _isConnected;
    public List<string> LastUsers { get; private set; } = new();
    public List<ChatMessage> InitialHistory { get; private set; } = new();

    public async Task<(bool Ok, string Error)> ConnectAndLoginAsync(string host, int port, string nick)
    {
        DisconnectInternal(raiseEvent: false);

        try
        {
            var client = new TcpClient();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await client.ConnectAsync(host, port, cts.Token);

            NetworkStream stream = client.GetStream();
            var reader = new StreamReader(stream, Encoding.UTF8);
            var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

            var joinMsg = new ChatMessage("join", Nick: nick, Time: ChatMessage.NowTime());
            await writer.WriteLineAsync(joinMsg.ToJson());

            string? responseLine = await reader.ReadLineAsync(cts.Token);
            if (responseLine is null)
            {
                client.Close();
                return (false, "Сервер закрыл соединение при входе.");
            }

            ChatMessage? response = ChatMessage.FromJson(responseLine);
            if (response is null)
            {
                client.Close();
                return (false, "Получен некорректный ответ от сервера.");
            }

            if (response.Type == "join_fail")
            {
                client.Close();
                return (false, string.IsNullOrWhiteSpace(response.Text) ? "Вход отклонён сервером." : response.Text);
            }

            if (response.Type != "join_ok")
            {
                client.Close();
                return (false, $"Неожиданный ответ сервера: {response.Type}");
            }

            _client = client;
            _writer = writer;
            Nick = nick;
            _isConnected = true;

            InitialHistory = response.History ?? new List<ChatMessage>();
            LastUsers = response.Users ?? new List<string>();

            _readThread = new Thread(() => ReadLoop(reader))
            {
                IsBackground = true,
                Name = "ChatClientReadThread"
            };
            _readThread.Start();

            return (true, string.Empty);
        }
        catch (OperationCanceledException)
        {
            return (false, $"Превышено время ожидания подключения к {host}:{port}.");
        }
        catch (SocketException ex)
        {
            return (false, $"Сервер недоступен ({host}:{port}): {ex.Message}");
        }
        catch (Exception ex)
        {
            return (false, $"Ошибка подключения: {ex.Message}");
        }
    }

    public void SendPublicMessage(string text)
    {
        if (!_isConnected || string.IsNullOrWhiteSpace(text))
            return;

        var msg = new ChatMessage(
            Type: "text",
            Nick: Nick,
            Text: text.Trim(),
            Time: ChatMessage.NowTime()
        );
        SendRaw(msg);
    }

    public void SendPrivateMessage(string toNick, string text)
    {
        if (!_isConnected || string.IsNullOrWhiteSpace(toNick) || string.IsNullOrWhiteSpace(text))
            return;

        var msg = new ChatMessage(
            Type: "private",
            Nick: Nick,
            To: toNick.Trim(),
            Text: text.Trim(),
            Time: ChatMessage.NowTime()
        );
        SendRaw(msg);
    }

    private void SendRaw(ChatMessage msg)
    {
        try
        {
            lock (_writeLock)
            {
                _writer?.WriteLine(msg.ToJson());
            }
        }
        catch
        {
            DisconnectInternal(raiseEvent: true);
        }
    }

    private void ReadLoop(StreamReader reader)
    {
        try
        {
            while (_isConnected && reader.ReadLine() is { } line)
            {
                ChatMessage? msg = ChatMessage.FromJson(line);
                if (msg is not null)
                {
                    if (msg.Type == "users" && msg.Users is not null)
                    {
                        LastUsers = msg.Users;
                    }

                    MessageReceived?.Invoke(msg);
                }
            }
        }
        catch
        {
            // Соединение разорвано
        }
        finally
        {
            DisconnectInternal(raiseEvent: true);
        }
    }

    private void DisconnectInternal(bool raiseEvent)
    {
        bool wasConnected = _isConnected;
        _isConnected = false;

        try { _writer?.Dispose(); } catch { }
        try { _client?.Close(); } catch { }

        _writer = null;
        _client = null;

        if (wasConnected && raiseEvent)
        {
            Disconnected?.Invoke("Соединение с сервером потеряно.");
        }
    }

    public void Dispose()
    {
        DisconnectInternal(raiseEvent: false);
    }
}