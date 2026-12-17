namespace Battleship.Model;

/// <summary>Корабль знает свои клетки, попадания и потоплен ли он.</summary>
public class Ship
{
    private readonly List<Coord> _cells;
    private readonly HashSet<Coord> _hits = new();

    /// <summary>Корабль длиной size от клетки start вправо или вниз.</summary>
    public Ship(Coord start, int size, bool horizontal)
    {
        _cells = Enumerable.Range(0, size)
            .Select(i => horizontal
                ? new Coord(start.X + i, start.Y)
                : new Coord(start.X, start.Y + i))
            .ToList();
    }

    /// <summary>Корабль по готовому списку клеток (для потопленного корабля соперника).</summary>
    public Ship(IEnumerable<Coord> cells)
    {
        _cells = cells.ToList();
    }

    public IReadOnlyList<Coord> Cells => _cells;
    public int Size => _cells.Count;
    public bool IsSunk => _hits.Count == _cells.Count;
    public bool IsHorizontal => _cells.Count < 2 || _cells[0].Y == _cells[1].Y;

    public bool Contains(Coord at) => _cells.Contains(at);

    public void Hit(Coord at)
    {
        if (!Contains(at))
            throw new RuleException($"В клетке {at} нет этого корабля.");

        _hits.Add(at);
    }
}
