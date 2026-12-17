namespace Battleship.Model;

/// <summary>
/// Ответ на выстрел. Считает его та сторона, у которой стоят корабли.
/// Клетки корабля (SunkCells) сообщаются только после того, как он потоплен.
/// </summary>
public sealed record ShotReport(
    Coord At,
    ShotResult Result,
    IReadOnlyList<Coord> SunkCells,
    bool FleetDestroyed
);
