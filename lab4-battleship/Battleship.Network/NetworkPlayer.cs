using System.Threading.Channels;
using Battleship.Model;

namespace Battleship.Network;

/// <summary>Соперник на другом компьютере.</summary>
public class NetworkPlayer : Player
{
    private readonly Connection _connection;
    private readonly Channel<NetMessage> _inbox = Channel.CreateUnbounded<NetMessage>();

    public NetworkPlayer(Connection connection) : base("Соперник")
    {
        _connection = connection;
        _connection.MessageReceived += message => _inbox.Writer.TryWrite(message);
        _connection.Disconnected += () => _inbox.Writer.TryComplete();
        _connection.Start();
    }

    /// <summary>Обмен именами сразу после подключения.</summary>
    public async Task HandshakeAsync(string myName, CancellationToken token)
    {
        _connection.Send(new NetMessage(MessageType.Hello, Name: myName));
        NetMessage hello = await ExpectAsync(MessageType.Hello, token);
        if (!string.IsNullOrWhiteSpace(hello.Name))
            Name = hello.Name;
    }

    public override void OpponentIsReady() =>
        _connection.Send(new NetMessage(MessageType.Ready));

    public override async Task WaitReadyAsync(CancellationToken token) =>
        await ExpectAsync(MessageType.Ready, token);

    public override async Task<Coord> ChooseShotAsync(CancellationToken token)
    {
        NetMessage shot = await ExpectAsync(MessageType.Shot, token);
        return shot.At ?? throw new RuleException("Соперник прислал выстрел без координат.");
    }

    public override async Task<ShotReport> ReceiveShotAsync(Coord at, CancellationToken token)
    {
        // Передаются только координаты: корабли стоят на той стороне, она и считает.
        _connection.Send(new NetMessage(MessageType.Shot, At: at));

        NetMessage answer = await ExpectAsync(MessageType.Result, token);
        if (answer.At != at || answer.Result is not { } result)
            throw new RuleException("Соперник прислал неверный ответ на выстрел.");

        return new ShotReport(at, result, answer.SunkCells ?? [], answer.FleetDestroyed);
    }

    public override void ShotResolved(ShotReport report) =>
        _connection.Send(new NetMessage(
            MessageType.Result,
            At: report.At,
            Result: report.Result,
            SunkCells: report.SunkCells,
            FleetDestroyed: report.FleetDestroyed));

    /// <summary>Ждёт сообщение нужного типа. Другой тип — нарушение очерёдности.</summary>
    private async Task<NetMessage> ExpectAsync(MessageType type, CancellationToken token)
    {
        NetMessage message;
        try
        {
            message = await _inbox.Reader.ReadAsync(token);
        }
        catch (ChannelClosedException)
        {
            throw new IOException("Соединение с соперником разорвано.");
        }

        if (message.Type != type)
            throw new RuleException($"Соперник нарушил очерёдность: ждали {type}, пришло {message.Type}.");

        return message;
    }
}
