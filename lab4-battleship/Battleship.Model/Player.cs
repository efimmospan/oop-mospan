namespace Battleship.Model;

/// <summary>
/// Игрок. Игра работает только с этим классом и не знает,
/// кто за ним стоит: человек, компьютер или соперник по сети.
/// </summary>
public abstract class Player
{
    protected Player(string name)
    {
        Name = name;
    }

    public string Name { get; protected set; }

    /// <summary>Начало новой партии.</summary>
    public virtual void NewGame() { }

    /// <summary>Этому игроку сообщают, что соперник расставил корабли.</summary>
    public virtual void OpponentIsReady() { }

    /// <summary>Ждём, пока игрок расставит корабли.</summary>
    public virtual Task WaitReadyAsync(CancellationToken token) => Task.CompletedTask;

    /// <summary>Куда игрок стреляет.</summary>
    public abstract Task<Coord> ChooseShotAsync(CancellationToken token);

    /// <summary>По игроку стреляют; результат считает он сам.</summary>
    public abstract Task<ShotReport> ReceiveShotAsync(Coord at, CancellationToken token);

    /// <summary>Игрок узнаёт результат своего выстрела.</summary>
    public virtual void ShotResolved(ShotReport report) { }
}
