namespace Battleship.Model;

/// <summary>
/// Поле 10×10: расстановка, проверка правил, приём выстрела.
/// Используется и для своего поля (с кораблями), и для поля соперника
/// (там только отметки выстрелов и уже потопленные корабли).
/// </summary>
public class Board
{
    public const int Size = 10;

    /// <summary>Классический флот: длины всех кораблей.</summary>
    public static readonly IReadOnlyList<int> FleetSizes = [4, 3, 3, 2, 2, 2, 1, 1, 1, 1];

    private readonly Cell[,] _cells = new Cell[Size, Size];
    private readonly List<Ship> _ships = new();

    public Cell this[int x, int y] => _cells[x, y];
    public IReadOnlyList<Ship> Ships => _ships;

    public bool IsFleetComplete => _ships.Count == FleetSizes.Count;
    public bool AllSunk => IsFleetComplete && _ships.All(s => s.IsSunk);
    public int SunkCount => _ships.Count(s => s.IsSunk);

    public static bool Contains(Coord at) =>
        at.X >= 0 && at.X < Size && at.Y >= 0 && at.Y < Size;

    public Ship? ShipAt(Coord at) => _ships.FirstOrDefault(s => s.Contains(at));

    public bool IsSunkAt(Coord at) => ShipAt(at)?.IsSunk == true;

    /// <summary>Длины кораблей, которые ещё не расставлены (от больших к малым).</summary>
    public List<int> RemainingSizes()
    {
        var rest = FleetSizes.ToList();
        foreach (Ship ship in _ships)
            rest.Remove(ship.Size);
        return rest;
    }

    /// <summary>Помещается ли корабль: внутри поля и не касается других даже углом.</summary>
    public bool CanPlace(Ship ship)
    {
        foreach (Coord cell in ship.Cells)
        {
            if (!Contains(cell))
                return false;

            if (Around(cell).Any(n => _cells[n.X, n.Y] == Cell.Ship || ShipAt(n) is not null))
                return false;
        }

        return true;
    }

    public void Place(Ship ship)
    {
        if (!RemainingSizes().Contains(ship.Size))
            throw new RuleException($"Все корабли длиной {ship.Size} уже расставлены.");

        if (!CanPlace(ship))
            throw new RuleException("Сюда ставить нельзя: корабль выходит за поле или касается другого.");

        _ships.Add(ship);
        foreach (Coord c in ship.Cells)
            _cells[c.X, c.Y] = Cell.Ship;
    }

    public void Remove(Ship ship)
    {
        if (!_ships.Remove(ship))
            return;

        foreach (Coord c in ship.Cells)
            _cells[c.X, c.Y] = Cell.Empty;
    }

    public void Clear()
    {
        _ships.Clear();
        Array.Clear(_cells);
    }

    /// <summary>Расставляет весь флот случайно по правилам.</summary>
    public void PlaceRandom(Random random)
    {
        // Если для очередного корабля не нашлось места, начинаем заново.
        while (true)
        {
            Clear();
            if (FleetSizes.All(size => TryPlaceRandom(size, random)))
                return;
        }
    }

    private bool TryPlaceRandom(int size, Random random)
    {
        for (int attempt = 0; attempt < 200; attempt++)
        {
            var start = new Coord(random.Next(Size), random.Next(Size));
            var ship = new Ship(start, size, random.Next(2) == 0);
            if (CanPlace(ship))
            {
                Place(ship);
                return true;
            }
        }

        return false;
    }

    /// <summary>Выстрел по этому полю. Здесь решается, попал ли выстрел.</summary>
    public ShotReport ReceiveShot(Coord at)
    {
        if (!Contains(at))
            throw new RuleException("Выстрел за пределы поля.");

        if (_cells[at.X, at.Y] is Cell.Miss or Cell.Hit)
            throw new RuleException($"В клетку {at} уже стреляли.");

        Ship? ship = ShipAt(at);
        if (ship is null)
        {
            _cells[at.X, at.Y] = Cell.Miss;
            return new ShotReport(at, ShotResult.Miss, [], false);
        }

        ship.Hit(at);
        _cells[at.X, at.Y] = Cell.Hit;

        if (!ship.IsSunk)
            return new ShotReport(at, ShotResult.Hit, [], false);

        MarkAround(ship);
        return new ShotReport(at, ShotResult.Sunk, ship.Cells, AllSunk);
    }

    /// <summary>Отмечает на поле соперника результат нашего выстрела.</summary>
    public void ApplyReport(ShotReport report)
    {
        if (!Contains(report.At) || !report.SunkCells.All(Contains))
            throw new RuleException("Получен результат для клетки за пределами поля.");

        _cells[report.At.X, report.At.Y] = report.Result == ShotResult.Miss ? Cell.Miss : Cell.Hit;

        if (report.Result != ShotResult.Sunk)
            return;

        var ship = new Ship(report.SunkCells);
        foreach (Coord c in ship.Cells)
        {
            ship.Hit(c);
            _cells[c.X, c.Y] = Cell.Hit;
        }

        _ships.Add(ship);
        MarkAround(ship);
    }

    /// <summary>Клетки вокруг потопленного корабля отмечаются как промахи.</summary>
    private void MarkAround(Ship ship)
    {
        foreach (Coord n in ship.Cells.SelectMany(Around))
        {
            if (_cells[n.X, n.Y] == Cell.Empty)
                _cells[n.X, n.Y] = Cell.Miss;
        }
    }

    /// <summary>Клетка и все её соседи в пределах поля.</summary>
    private static IEnumerable<Coord> Around(Coord at)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                var n = new Coord(at.X + dx, at.Y + dy);
                if (Contains(n))
                    yield return n;
            }
        }
    }
}
