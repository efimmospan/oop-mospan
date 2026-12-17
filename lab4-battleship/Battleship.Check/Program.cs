// Проверка модели и сети без окна: dotnet run --project Battleship.Check
using Battleship.Model;
using Battleship.Network;

int failed = 0;
void Check(bool ok, string name)
{
    Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {name}");
    if (!ok) failed++;
}

bool Rejected(Action action)
{
    try { action(); return false; }
    catch (RuleException) { return true; }
}

// Расстановка
var random = new Random(1);
bool fleetOk = true;
for (int i = 0; i < 2000; i++)
{
    var board = new Board();
    board.PlaceRandom(random);
    var sizes = board.Ships.Select(s => s.Size).OrderDescending();
    bool apart = board.Ships.All(a => board.Ships.Where(b => b != a).All(b =>
        a.Cells.All(p => b.Cells.All(q => Math.Abs(p.X - q.X) > 1 || Math.Abs(p.Y - q.Y) > 1))));
    fleetOk &= sizes.SequenceEqual(Board.FleetSizes) && apart;
}
Check(fleetOk, "2000 случайных расстановок: классический флот, корабли не касаются");

var manual = new Board();
manual.Place(new Ship(new Coord(0, 0), 4, true));
Check(Rejected(() => manual.Place(new Ship(new Coord(4, 1), 1, true))), "касание углом отклоняется");
Check(Rejected(() => manual.Place(new Ship(new Coord(8, 5), 3, true))), "выход за поле отклоняется");
Check(Rejected(() => manual.Place(new Ship(new Coord(0, 5), 4, true))), "второй четырёхпалубный отклоняется");

// Выстрелы
var target = new Board();
target.Place(new Ship(new Coord(2, 2), 2, true));
Check(target.ReceiveShot(new Coord(9, 9)).Result == ShotResult.Miss, "мимо");
Check(target.ReceiveShot(new Coord(2, 2)).Result == ShotResult.Hit, "ранил");
Check(target.ReceiveShot(new Coord(3, 2)).Result == ShotResult.Sunk, "убил");
Check(target[1, 1] == Cell.Miss && target[4, 3] == Cell.Miss, "клетки вокруг потопленного отмечены");
Check(Rejected(() => target.ReceiveShot(new Coord(9, 9))), "повторный выстрел отклоняется");

var me = new LocalPlayer("a");
var waiting = new Game(me, new BotPlayer(TimeSpan.Zero));
Check(Rejected(() => waiting.Shoot(0, 0)), "выстрел до начала игры отклоняется");

// Бот против бота: каждая партия должна закончиться
bool botsOk = true;
for (int i = 0; i < 200; i++)
{
    var bot = new BotPlayer(TimeSpan.Zero, random);
    var human = new LocalPlayer("auto");
    var game = new Game(human, bot);
    var shooter = new BotPlayer(TimeSpan.Zero, random); // стреляет за человека
    game.ShotMade += (mine, report) => { if (mine) shooter.ShotResolved(report); };
    Task run = game.RunAsync(i % 2 == 0, default);
    for (int step = 0; step < 500 && game.State != GameState.Over; step++)
    {
        if (game.State == GameState.MyTurn)
        {
            Coord at = await shooter.ChooseShotAsync(default);
            game.Shoot(at.X, at.Y);
        }
        await Task.Yield();
    }
    await run.WaitAsync(TimeSpan.FromSeconds(10));
    botsOk &= game.State == GameState.Over && Rejected(() => game.Shoot(0, 0));
}
Check(botsOk, "200 партий с ботом доиграны, после конца стрелять нельзя");

// Две партии по сети через localhost
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
Task<Connection> hosting = Connection.HostAsync(5055, cts.Token);
using Connection guest = await Connection.JoinAsync("127.0.0.1", 5055, cts.Token);
using Connection host = await hosting;

var toGuest = new NetworkPlayer(host);
var toHost = new NetworkPlayer(guest);
await Task.WhenAll(toGuest.HandshakeAsync("vasya", cts.Token), toHost.HandshakeAsync("petya", cts.Token));
Check(toGuest.Name == "petya" && toHost.Name == "vasya", "обмен именами по сети");

async Task<Game> Play(Player opponent, string name, bool first)
{
    var game = new Game(new LocalPlayer(name), opponent);
    var brain = new BotPlayer(TimeSpan.Zero);
    game.ShotMade += (mine, report) => { if (mine) brain.ShotResolved(report); };
    Task run = game.RunAsync(first, cts.Token);
    while (!run.IsCompleted)
    {
        if (game.State == GameState.MyTurn)
        {
            Coord at = await brain.ChooseShotAsync(cts.Token);
            try { game.Shoot(at.X, at.Y); }
            catch (RuleException) { } // результат прошлого выстрела ещё не пришёл
        }
        await Task.Delay(1, cts.Token);
    }
    await run;
    return game;
}

for (int round = 1; round <= 2; round++)
{
    Game[] games = await Task.WhenAll(
        Play(toGuest, "vasya", round == 1),
        Play(toHost, "petya", round != 1));
    Check(games.All(g => g.State == GameState.Over) && games[0].IsWin != games[1].IsWin,
        $"партия {round} по сети: у одного победа, у другого поражение");
}

Task<Coord> pending = toGuest.ChooseShotAsync(cts.Token);
guest.Dispose();
try { await pending; Check(false, "разрыв соединения"); }
catch (IOException) { Check(true, "разрыв соединения превращается в понятную ошибку"); }

Console.WriteLine(failed == 0 ? "Все проверки пройдены." : $"Провалено: {failed}");
return failed;
