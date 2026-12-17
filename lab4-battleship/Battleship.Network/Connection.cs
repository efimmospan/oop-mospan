using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Battleship.Network;

/// <summary>Передача сообщений по TCP: одна строка — одно сообщение.</summary>
public sealed class Connection : IDisposable
{
    private readonly object _writeLock = new();
    private readonly TcpClient _client;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private int _closed;

    public event Action<NetMessage>? MessageReceived;
    public event Action? Disconnected;

    public bool IsConnected => _closed == 0;

    private Connection(TcpClient client)
    {
        _client = client;
        NetworkStream stream = client.GetStream();
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        _reader = new StreamReader(stream, utf8);
        _writer = new StreamWriter(stream, utf8) { AutoFlush = true };
    }

    /// <summary>Создать игру: ждём подключения одного соперника.</summary>
    public static async Task<Connection> HostAsync(int port, CancellationToken token)
    {
        var listener = new TcpListener(IPAddress.Any, port);
        listener.Start();
        try
        {
            return new Connection(await listener.AcceptTcpClientAsync(token));
        }
        finally
        {
            listener.Stop();
        }
    }

    /// <summary>Подключиться к созданной игре по адресу.</summary>
    public static async Task<Connection> JoinAsync(string host, int port, CancellationToken token)
    {
        var client = new TcpClient();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            await client.ConnectAsync(host, port, timeout.Token);
            return new Connection(client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>Запускает поток чтения (после подписки на события).</summary>
    public void Start()
    {
        var thread = new Thread(ReadLoop) { IsBackground = true, Name = "BattleshipReadThread" };
        thread.Start();
    }

    public void Send(NetMessage message)
    {
        try
        {
            lock (_writeLock)
            {
                _writer.WriteLine(message.ToJson());
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            Close();
        }
    }

    private void ReadLoop()
    {
        try
        {
            while (_reader.ReadLine() is { } line)
            {
                NetMessage? message = NetMessage.FromJson(line);
                if (message is not null)
                    MessageReceived?.Invoke(message);
            }
        }
        catch
        {
            // Обрыв связи или испорченные данные — в обоих случаях закрываем соединение.
        }
        finally
        {
            Close();
        }
    }

    private void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0)
            return;

        _client.Close();
        Disconnected?.Invoke();
    }

    public void Dispose() => Close();
}
