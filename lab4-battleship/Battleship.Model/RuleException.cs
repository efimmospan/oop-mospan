namespace Battleship.Model;

/// <summary>Нарушение правил игры. Модель бросает, окно ловит и показывает текст.</summary>
public class RuleException : Exception
{
    public RuleException(string message) : base(message) { }
}
