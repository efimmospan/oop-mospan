namespace Battleship.Model;

/// <summary>
/// Игра со стороны одного участника: два поля, этап и очередь хода.
/// Все правила проверяются здесь и в Board.
/// </summary>
public class Game
{
    private readonly LocalPlayer _me;
    private readonly Player _opponent;
    private readonly Random _random = new();

    public Game(LocalPlayer me, Player opponent)
    {
        _me = me;
        _opponent = opponent;
        _me.NewGame();
        _opponent.NewGame();
        _me.Fleet.PlaceRandom(_random);
    }

    public Board MyBoard => _me.Fleet;
    public Board EnemyBoard { get; } = new();
    public GameState State { get; private set; } = GameState.Placing;

    /// <summary>Корабли расставлены и подтверждены, менять их уже нельзя.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Победили ли мы (имеет смысл, когда State == Over).</summary>
    public bool IsWin { get; private set; }

    /// <summary>Изменилось состояние игры.</summary>
    public event Action? Changed;

    /// <summary>Сделан выстрел; первый аргумент — true, если стреляли мы.</summary>
    public event Action<bool, ShotReport>? ShotMade;

    // ---------- расстановка ----------

    public void PlaceRandom()
    {
        EnsurePlacing();
        MyBoard.PlaceRandom(_random);
        Changed?.Invoke();
    }

    public void ClearFleet()
    {
        EnsurePlacing();
        MyBoard.Clear();
        Changed?.Invoke();
    }

    public void PlaceShip(Coord start, int size, bool horizontal)
    {
        EnsurePlacing();
        MyBoard.Place(new Ship(start, size, horizontal));
        Changed?.Invoke();
    }

    /// <summary>Снимает корабль с поля, чтобы переставить. Возвращает null, если клетка пуста.</summary>
    public Ship? PickUpShip(Coord at)
    {
        EnsurePlacing();
        Ship? ship = MyBoard.ShipAt(at);
        if (ship is not null)
        {
            MyBoard.Remove(ship);
            Changed?.Invoke();
        }

        return ship;
    }

    private void EnsurePlacing()
    {
        if (State != GameState.Placing || IsReady)
            throw new RuleException("Расстановку уже нельзя менять.");
    }

    // ---------- бой ----------

    /// <summary>Наш выстрел. Недопустимый выстрел отклоняется исключением.</summary>
    public void Shoot(int x, int y)
    {
        switch (State)
        {
            case GameState.Placing:
                throw new RuleException("Игра ещё не началась.");
            case GameState.EnemyTurn:
                throw new RuleException("Сейчас ход соперника.");
            case GameState.Over:
                throw new RuleException("Игра уже окончена.");
        }

        var at = new Coord(x, y);
        if (!Board.Contains(at))
            throw new RuleException("Выстрел за пределы поля.");

        if (EnemyBoard[x, y] != Cell.Empty)
            throw new RuleException($"В клетку {at} стрелять незачем: она уже открыта.");

        _me.Aim(at);
    }

    /// <summary>Ждёт готовности соперника и ведёт партию до конца.</summary>
    public async Task RunAsync(bool iShootFirst, CancellationToken token)
    {
        EnsurePlacing();
        if (!MyBoard.IsFleetComplete)
            throw new RuleException("Расставьте все корабли.");

        IsReady = true;
        Changed?.Invoke();

        _opponent.OpponentIsReady();
        await _opponent.WaitReadyAsync(token);

        State = iShootFirst ? GameState.MyTurn : GameState.EnemyTurn;

        while (State != GameState.Over)
        {
            // Сначала ждём ход, потом сообщаем окну: так Shoot уже готов принять щелчок.
            bool mine = State == GameState.MyTurn;
            Player shooter = mine ? _me : _opponent;
            Player target = mine ? _opponent : _me;

            Task<Coord> choosing = shooter.ChooseShotAsync(token);
            Changed?.Invoke();

            Coord at = await choosing;
            ShotReport report = await target.ReceiveShotAsync(at, token);

            if (mine)
                EnemyBoard.ApplyReport(report);

            shooter.ShotResolved(report);

            if (report.FleetDestroyed)
            {
                State = GameState.Over;
                IsWin = mine;
            }
            else if (report.Result == ShotResult.Miss)
            {
                State = mine ? GameState.EnemyTurn : GameState.MyTurn;
            }
            // после попадания ход остаётся у стрелявшего

            ShotMade?.Invoke(mine, report);
        }

        Changed?.Invoke();
    }
}
