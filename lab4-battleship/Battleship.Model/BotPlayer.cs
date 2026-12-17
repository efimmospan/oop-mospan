namespace Battleship.Model;

/// <summary>Компьютер. После попадания добивает корабль.</summary>
public class BotPlayer : Player
{
    private readonly Random _random;
    private readonly TimeSpan _delay;
    private readonly Board _fleet = new();
    private Board _enemy = new(); // что бот знает о поле соперника

    public BotPlayer(TimeSpan delay, Random? random = null) : base("Компьютер")
    {
        _delay = delay;
        _random = random ?? new Random();
        NewGame();
    }

    public override void NewGame()
    {
        _fleet.PlaceRandom(_random);
        _enemy = new Board();
    }

    public override async Task<Coord> ChooseShotAsync(CancellationToken token)
    {
        await Task.Delay(_delay, token); // пауза, чтобы человек видел ходы
        return PickTarget();
    }

    public override Task<ShotReport> ReceiveShotAsync(Coord at, CancellationToken token) =>
        Task.FromResult(_fleet.ReceiveShot(at));

    public override void ShotResolved(ShotReport report) => _enemy.ApplyReport(report);

    private Coord PickTarget()
    {
        var all = new List<Coord>();
        for (int x = 0; x < Board.Size; x++)
            for (int y = 0; y < Board.Size; y++)
                all.Add(new Coord(x, y));

        var unknown = all.Where(c => _enemy[c.X, c.Y] == Cell.Empty).ToList();

        // Раненые, но ещё не потопленные клетки.
        var wounded = all.Where(c => _enemy[c.X, c.Y] == Cell.Hit && !_enemy.IsSunkAt(c)).ToList();

        List<Coord> targets = unknown;
        if (wounded.Count > 0)
        {
            // Два попадания и больше задают направление корабля.
            bool horizontal = wounded.Count > 1 && wounded.All(c => c.Y == wounded[0].Y);
            bool vertical = wounded.Count > 1 && wounded.All(c => c.X == wounded[0].X);

            targets = unknown.Where(c => wounded.Any(w =>
                (!vertical && c.Y == w.Y && Math.Abs(c.X - w.X) == 1) ||
                (!horizontal && c.X == w.X && Math.Abs(c.Y - w.Y) == 1))).ToList();
        }

        return targets[_random.Next(targets.Count)];
    }
}
