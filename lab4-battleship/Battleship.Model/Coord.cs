namespace Battleship.Model;

/// <summary>Координаты клетки: X — столбец (буква), Y — строка (число).</summary>
public readonly record struct Coord(int X, int Y)
{
    public const string Letters = "АБВГДЕЖЗИК";

    public override string ToString() =>
        X >= 0 && X < Letters.Length ? $"{Letters[X]}{Y + 1}" : $"({X};{Y})";
}
