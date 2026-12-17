namespace Battleship.Model;

/// <summary>Человек за этим компьютером: выстрел приходит из окна через Game.Shoot.</summary>
public class LocalPlayer : Player
{
    private TaskCompletionSource<Coord>? _shot;

    public LocalPlayer(string name) : base(name) { }

    public Board Fleet { get; } = new();

    public override Task<Coord> ChooseShotAsync(CancellationToken token)
    {
        _shot = new TaskCompletionSource<Coord>();
        return _shot.Task.WaitAsync(token);
    }

    internal void Aim(Coord at)
    {
        if (_shot is null || !_shot.TrySetResult(at))
            throw new RuleException("Дождитесь результата предыдущего выстрела.");
    }

    public override Task<ShotReport> ReceiveShotAsync(Coord at, CancellationToken token) =>
        Task.FromResult(Fleet.ReceiveShot(at));

    public override void NewGame()
    {
        _shot = null;
        Fleet.Clear();
    }
}
