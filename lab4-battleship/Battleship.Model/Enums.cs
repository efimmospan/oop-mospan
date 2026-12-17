namespace Battleship.Model;

/// <summary>Состояние клетки поля.</summary>
public enum Cell { Empty, Ship, Miss, Hit }

/// <summary>Результат выстрела: мимо, ранил, убил.</summary>
public enum ShotResult { Miss, Hit, Sunk }

/// <summary>Этап игры.</summary>
public enum GameState { Placing, MyTurn, EnemyTurn, Over }
