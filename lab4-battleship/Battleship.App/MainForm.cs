using Battleship.Model;
using Battleship.Network;

namespace Battleship.App;

/// <summary>Окно игры: показывает модель и передаёт ей щелчки.</summary>
public class MainForm : Form
{
    private readonly LocalPlayer _me;
    private readonly Player _opponent;
    private readonly Connection? _connection; // null при игре с компьютером

    private readonly BoardControl _myView = new() { Location = new Point(20, 38), Size = new Size(331, 331) };
    private readonly BoardControl _enemyView = new() { Location = new Point(389, 38), Size = new Size(331, 331) };
    private readonly Button _btnShuffle = MakeButton("Расставить заново", 20, 140);
    private readonly Button _btnClear = MakeButton("Очистить поле", 168, 120);
    private readonly Button _btnReady = MakeButton("В бой!", 296, 90);
    private readonly Button _btnNew = MakeButton("Новая игра", 394, 105);
    private readonly Button _btnMenu = MakeButton("В меню", 507, 85);
    private readonly Label _lblTurn = new()
    {
        Location = new Point(600, 383), Size = new Size(125, 40),
        TextAlign = ContentAlignment.MiddleRight
    };
    private readonly Label _lblHint = new()
    {
        Location = new Point(20, 424), Size = new Size(700, 20), ForeColor = Color.DimGray
    };
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };

    private Game _game = null!;
    private CancellationTokenSource _cts = null!;
    private bool _iShootFirst;
    private bool _broken;          // соединение потеряно или партия прервана
    private bool _waiting;         // ждём, пока соперник расставит корабли

    // Ручная расстановка: длина снятого корабля, поворот и клетка под курсором.
    private int? _heldSize;
    private bool _horizontal = true;
    private Coord? _hover;

    public MainForm(string myName, Player opponent, bool iShootFirst, Connection? connection)
    {
        _me = new LocalPlayer(myName);
        _opponent = opponent;
        _iShootFirst = iShootFirst;
        _connection = connection;

        BuildUi();

        if (_connection is not null)
            _connection.Disconnected += OnDisconnected;

        FormClosing += (_, _) =>
        {
            if (_connection is not null)
                _connection.Disconnected -= OnDisconnected;
            _cts.Cancel();
        };

        Shown += (_, _) =>
        {
            if (_connection is { IsConnected: false })
                OnDisconnected();
        };

        StartNewGame();
    }

    private static Button MakeButton(string text, int left, int width) =>
        new() { Text = text, Location = new Point(left, 387), Size = new Size(width, 32) };

    private void BuildUi()
    {
        Text = $"Морской бой — {_me.Name} против {_opponent.Name}";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(740, 474);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        var bold = new Font(Font.FontFamily, 10, FontStyle.Bold);
        _lblTurn.Font = bold;

        var strip = new StatusStrip { SizingGrip = false };
        strip.Items.Add(_status);

        Controls.AddRange([
            new Label { Text = "Моё поле", Font = bold, Location = new Point(48, 12), Size = new Size(200, 22) },
            new Label { Text = "Поле соперника", Font = bold, Location = new Point(417, 12), Size = new Size(200, 22) },
            _myView, _enemyView,
            _btnShuffle, _btnClear, _btnReady, _btnNew, _btnMenu, _lblTurn, _lblHint, strip
        ]);

        _btnShuffle.Click += (_, _) => Try(() => { _heldSize = null; _game.PlaceRandom(); });
        _btnClear.Click += (_, _) => Try(() => { _heldSize = null; _game.ClearFleet(); });
        _btnReady.Click += async (_, _) => await PlayAsync();
        _btnNew.Click += (_, _) => StartNewGame();
        _btnMenu.Click += (_, _) => Close();

        _enemyView.CellClicked += (at, button) =>
        {
            if (button == MouseButtons.Left)
                Try(() => _game.Shoot(at.X, at.Y));
        };

        _myView.CellClicked += OnMyBoardClick;
        _myView.CellHovered += at => { _hover = at; UpdatePreview(); };

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.R)
                Rotate();
        };
    }

    private void StartNewGame()
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        _game = new Game(_me, _opponent);
        _game.Changed += UpdateView;
        _game.ShotMade += OnShotMade;
        _heldSize = null;
        _waiting = false;

        _myView.Board = _game.MyBoard;
        _enemyView.Board = _game.EnemyBoard;
        SetStatus("Флот расставлен автоматически. Нажмите «В бой!», когда будете готовы.");
        UpdateView();
    }

    private async Task PlayAsync()
    {
        Game game = _game;
        CancellationToken token = _cts.Token;
        _heldSize = null;

        try
        {
            SetStatus("Ждём, пока соперник расставит корабли...");
            _waiting = true;
            await game.RunAsync(_iShootFirst, token);

            // В следующей партии первым ходит проигравший.
            _iShootFirst = !game.IsWin;
            MessageBox.Show(this, game.IsWin ? "Победа!" : "Поражение!", "Морской бой");
        }
        catch (OperationCanceledException)
        {
            // Окно закрыли или соединение потеряно.
        }
        catch (Exception ex) when (ex is RuleException or IOException)
        {
            if (!IsDisposed)
                Break(ex.Message);
        }
    }

    private void OnShotMade(bool mine, ShotReport report)
    {
        string result = report.Result switch
        {
            ShotResult.Miss => "мимо",
            ShotResult.Hit => "ранил",
            _ => "убил"
        };

        string next = _game.State switch
        {
            GameState.MyTurn when mine => "Стреляйте ещё раз.",
            GameState.MyTurn => "Ваш ход.",
            GameState.EnemyTurn => "Ход соперника.",
            _ => _game.IsWin ? "Победа!" : "Поражение!"
        };

        string who = mine ? "Ваш выстрел" : "Выстрел соперника";
        int left = Board.FleetSizes.Count - _game.EnemyBoard.SunkCount;
        SetStatus($"{who}: {report.At} — {result}. {next} Осталось кораблей у соперника: {left}");
        UpdateView();
    }

    private void UpdateView()
    {
        if (_waiting && _game.State is GameState.MyTurn or GameState.EnemyTurn)
        {
            _waiting = false;
            SetStatus(_game.State == GameState.MyTurn ? "Бой начался. Стреляйте." : "Бой начался. Стреляет соперник.");
        }

        bool placing = !_broken && _game.State == GameState.Placing && !_game.IsReady;

        _btnShuffle.Enabled = _btnClear.Enabled = placing;
        _btnReady.Enabled = placing && _game.MyBoard.IsFleetComplete;
        _btnNew.Enabled = !_broken && _game.State == GameState.Over;

        (_lblTurn.Text, _lblTurn.ForeColor) = _game.State switch
        {
            _ when _broken => ("Игра прервана", Color.Crimson),
            GameState.MyTurn => ("Ваш ход", Color.RoyalBlue),
            GameState.EnemyTurn => ("Ход соперника", Color.DimGray),
            GameState.Over => _game.IsWin ? ("Победа", Color.SeaGreen) : ("Поражение", Color.Firebrick),
            _ => (_game.IsReady ? "Ожидание" : "Расстановка", Color.DimGray)
        };

        _lblHint.Text = placing
            ? "Щелчок по кораблю — взять, по пустой клетке — поставить. Поворот: правая кнопка или R."
            : "";

        UpdatePreview();
        _myView.Invalidate();
        _enemyView.Invalidate();
    }

    // ---------- ручная расстановка ----------

    private void OnMyBoardClick(Coord at, MouseButtons button)
    {
        if (button == MouseButtons.Right)
        {
            Rotate();
            return;
        }

        if (button != MouseButtons.Left || _game.State != GameState.Placing || _game.IsReady)
            return;

        Try(() =>
        {
            // Если в руке ничего нет и щёлкнули по кораблю — берём его.
            if (_heldSize is null && _game.MyBoard.ShipAt(at) is { } existing)
            {
                _horizontal = existing.IsHorizontal;
                _heldSize = existing.Size;
                _game.PickUpShip(at);
                return;
            }

            if (NextSize() is { } size)
            {
                _game.PlaceShip(at, size, _horizontal);
                _heldSize = null;
            }
        });
        UpdatePreview();
    }

    /// <summary>Какой корабль ставим: снятый или самый большой из оставшихся.</summary>
    private int? NextSize()
    {
        if (_heldSize is not null)
            return _heldSize;

        List<int> rest = _game.MyBoard.RemainingSizes();
        return rest.Count > 0 ? rest[0] : null;
    }

    private void Rotate()
    {
        _horizontal = !_horizontal;
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        bool placing = !_broken && _game.State == GameState.Placing && !_game.IsReady;

        if (placing && _hover is { } at && NextSize() is { } size &&
            (_heldSize is not null || _game.MyBoard.ShipAt(at) is null))
        {
            var ship = new Ship(at, size, _horizontal);
            _myView.SetPreview(ship, _game.MyBoard.CanPlace(ship));
        }
        else
        {
            _myView.SetPreview(null, false);
        }
    }

    // ---------- сообщения и ошибки ----------

    /// <summary>Выполняет действие игрока и показывает текст нарушенного правила.</summary>
    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (RuleException ex)
        {
            SetStatus(ex.Message, Color.Crimson);
        }
    }

    private void SetStatus(string text, Color? color = null)
    {
        _status.ForeColor = color ?? SystemColors.ControlText;
        _status.Text = text;
    }

    private void Break(string reason)
    {
        _broken = true;
        _cts.Cancel();
        _connection?.Dispose();
        SetStatus($"{reason} Нажмите «В меню».", Color.Crimson);
        UpdateView();
    }

    private void OnDisconnected()
    {
        // Событие приходит из потока чтения — переходим в поток окна.
        if (!IsHandleCreated || IsDisposed)
            return;

        BeginInvoke(() =>
        {
            if (!_broken)
                Break("Соединение с соперником разорвано.");
        });
    }
}
