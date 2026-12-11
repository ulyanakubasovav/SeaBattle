using System.Drawing;
using System.Net.Sockets;

namespace SeaBattle;

public sealed class MainForm : Form
{
    private GameSession _game = null!;
    private readonly ScoreTable _scores = new();

    private readonly BoardPanel _myPanel = new();
    private readonly BoardPanel _enemyPanel = new();
    private readonly Label _myTitle = new();
    private readonly Label _enemyTitle = new();
    private readonly Label _status = new();
    private readonly Button _btnRandom = new();
    private readonly Button _btnClear = new();
    private readonly Button _btnRotate = new();
    private readonly Button _btnStart = new();

    private bool _horizontal = true;
    private Point? _hover;
    private string _lastMessage = "";

    public MainForm()
    {
        BuildUi();
        _scores.Load();
        StartNewGame();
    }

    // построение интерфейса
    private void BuildUi()
    {
        Text = "Морской бой";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(790, 520);
        KeyPreview = true;

        var menu = new MenuStrip();
        var game = new ToolStripMenuItem("Игра");
        game.DropDownItems.Add(new ToolStripMenuItem("Новая игра против компьютера", null, (_, _) => StartNewGame(), Keys.Control | Keys.N));
        game.DropDownItems.Add(new ToolStripMenuItem("Сетевая игра...", null, (_, _) => StartNetworkGame(), Keys.Control | Keys.G));
        game.DropDownItems.Add(new ToolStripMenuItem("Таблица рекордов", null, (_, _) => ShowRecords()));
        game.DropDownItems.Add(new ToolStripSeparator());
        game.DropDownItems.Add(new ToolStripMenuItem("Выход", null, (_, _) => Close()));
        var help = new ToolStripMenuItem("Справка");
        help.DropDownItems.Add(new ToolStripMenuItem("Правила", null, (_, _) => ShowRules()));
        menu.Items.Add(game);
        menu.Items.Add(help);
        MainMenuStrip = menu;
        Controls.Add(menu);

        _myTitle.SetBounds(20, 40, 300, 22);
        _enemyTitle.SetBounds(420, 40, 300, 22);
        _myTitle.Font = _enemyTitle.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        Controls.Add(_myTitle);
        Controls.Add(_enemyTitle);

        _myPanel.Location = new Point(20, 65);
        _enemyPanel.Location = new Point(420, 65);
        Controls.Add(_myPanel);
        Controls.Add(_enemyPanel);

        SetupButton(_btnRandom, "Расставить случайно", 20, 430, 150, (_, _) => { _game.RandomizePlayer(); UpdatePreview(); RefreshUi(); });
        SetupButton(_btnClear, "Очистить", 180, 430, 90, (_, _) => { _game.ClearPlayer(); UpdatePreview(); RefreshUi(); });
        SetupButton(_btnRotate, "Повернуть (R)", 280, 430, 110, (_, _) => Rotate());
        SetupButton(_btnStart, "Начать игру", 420, 430, 130, OnStartClick);

        _status.SetBounds(20, 470, 750, 40);
        _status.Font = new Font("Segoe UI", 10f);
        Controls.Add(_status);

        _myPanel.CellClicked += OnMyClick;
        _myPanel.CellHovered += p => { _hover = p; UpdatePreview(); };
        _myPanel.HoverLeft += () => { _hover = null; UpdatePreview(); };
        _enemyPanel.CellClicked += OnEnemyClick;

        KeyDown += (_, e) => { if (e.KeyCode == Keys.R) Rotate(); };
        FormClosed += (_, _) => _game.Dispose();
    }

    private void SetupButton(Button b, string text, int x, int y, int w, EventHandler onClick)
    {
        b.Text = text;
        b.SetBounds(x, y, w, 30);
        b.Click += onClick;
        b.TabStop = false;
        Controls.Add(b);
    }

    // новая игра 
    private void StartNewGame(Func<Board, IOpponent>? factory = null)
    {
        _game?.Dispose();
        _game = new GameSession(factory ?? (b => new ComputerOpponent(b)));
        _lastMessage = "";
        _horizontal = true;

        _myPanel.Board = _game.Player;
        _myPanel.ShowShips = true;
        _enemyPanel.Board = _game.OpponentView;
        _enemyPanel.ShowShips = false;
        _myTitle.Text = "Ваше поле";
        _enemyTitle.Text = _game.IsNetwork ? "Поле соперника" : "Поле компьютера";
        Text = _game.IsNetwork ? "Морской бой — сетевая игра" : "Морской бой";

        UpdatePreview();
        RefreshUi();
    }

    private void StartNetworkGame()
    {
        using var dlg = new NetworkDialog();
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.Opponent == null) return;
        var opponent = dlg.Opponent;
        StartNewGame(_ => opponent);
    }

    // обработчики 
    private bool Stale(GameSession game) => IsDisposed || game != _game;

    private static bool IsNetError(Exception ex) =>
        ex is IOException or SocketException or ObjectDisposedException or InvalidDataException;

    private void Rotate()
    {
        _horizontal = !_horizontal;
        UpdatePreview();
    }

    private void OnMyClick(Point p, MouseButtons b)
    {
        if (_game.Phase != GamePhase.Placement) return;
        if (b == MouseButtons.Right) { Rotate(); return; }
        if (b != MouseButtons.Left) return;

        _lastMessage = _game.TryPlacePlayerShip(p.X, p.Y, _horizontal)
            ? ""
            : "Здесь нельзя разместить корабль: корабли не должны касаться друг друга.";
        UpdatePreview();
        RefreshUi();
    }

    private async void OnStartClick(object? sender, EventArgs e)
    {
        var game = _game;
        try
        {
            _lastMessage = game.IsNetwork ? "Ожидание готовности соперника..." : "";
            var task = game.StartAsync(); // фаза меняется синхронно
            UpdatePreview();
            RefreshUi();
            await task;
            if (Stale(game)) return;

            _lastMessage = "";
            RefreshUi();
            await RunOpponentTurnsAsync(game);
        }
        catch (Exception ex) when (IsNetError(ex))
        {
            OnConnectionLost(game, ex);
        }
    }

    private async void OnEnemyClick(Point p, MouseButtons b)
    {
        var game = _game;
        if (b != MouseButtons.Left || game.Phase != GamePhase.PlayerTurn || game.OpponentView.IsShot(p.X, p.Y))
            return;
        try
        {
            var task = game.PlayerShootAsync(p);
            RefreshUi();
            var reply = await task;
            if (Stale(game) || reply == null) return;

            _lastMessage = $"Вы: {Coord(p)} — {Describe(reply.Result)}";
            RefreshUi();
            await RunOpponentTurnsAsync(game);
        }
        catch (Exception ex) when (IsNetError(ex))
        {
            OnConnectionLost(game, ex);
        }
    }

    /// Пока ходит противник — ждём его выстрелы (компьютер или сеть)
    private async Task RunOpponentTurnsAsync(GameSession game)
    {
        while (game.Phase == GamePhase.OpponentTurn)
        {
            RefreshUi();
            var (p, reply) = await game.OpponentShootAsync();
            if (Stale(game)) return;
            _lastMessage = $"{game.OpponentName}: {Coord(p)} — {Describe(reply.Result)}";
        }
        RefreshUi();
        if (game.Phase == GamePhase.Over) Finish(game);
    }

    private void OnConnectionLost(GameSession game, Exception ex)
    {
        if (Stale(game)) return;
        string msg = ex is InvalidDataException
            ? "Соперник прислал некорректные данные. Игра прервана."
            : "Связь с соперником потеряна (соперник вышел или произошла сетевая ошибка).";
        MessageBox.Show(this, msg, "Сетевая игра", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        StartNewGame();
    }

    private void Finish(GameSession game)
    {
        _enemyPanel.ShowShips = true;
        _enemyPanel.Invalidate();

        if (!game.PlayerWon)
        {
            MessageBox.Show(this, "Вы проиграли. Все ваши корабли потоплены.", "Конец игры",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        double sec = game.Elapsed.TotalSeconds;
        MessageBox.Show(this, $"Победа! Выстрелов: {game.PlayerShots}, время: {sec:F1} с.", "Конец игры",
            MessageBoxButtons.OK, MessageBoxIcon.Information);

        string? name = NamePrompt.Ask(this, "Новый результат", "Введите ваше имя для таблицы рекордов:");
        if (!string.IsNullOrWhiteSpace(name))
        {
            _scores.Add(new RecordEntry(name, game.PlayerShots, Math.Round(sec, 1), DateTime.Now));
            ShowRecords();
        }
    }

    // вспомогательное
    private void UpdatePreview()
    {
        _myPanel.Preview.Clear();
        if (_game.Phase == GamePhase.Placement && _hover is Point h && _game.NextShipSize is int n)
        {
            for (int i = 0; i < n; i++)
                _myPanel.Preview.Add(new Point(h.X + (_horizontal ? i : 0), h.Y + (_horizontal ? 0 : i)));
            _myPanel.PreviewValid = _game.Player.CanPlace(h.X, h.Y, n, _horizontal);
        }
        _myPanel.Invalidate();
    }

    private void RefreshUi()
    {
        bool placing = _game.Phase == GamePhase.Placement;
        _btnRandom.Enabled = placing;
        _btnClear.Enabled = placing;
        _btnRotate.Enabled = placing;
        _btnStart.Enabled = placing && _game.AllPlaced;

        string main = _game.Phase switch
        {
            GamePhase.Placement when _game.NextShipSize is int n =>
                $"Расстановка: установите корабль из {n} кл. (ЛКМ — поставить, ПКМ или R — повернуть).",
            GamePhase.Placement => "Все корабли расставлены. Нажмите «Начать игру».",
            GamePhase.WaitingOpponent => "Ожидание ответа соперника...",
            GamePhase.PlayerTurn => $"Ваш ход. Выстрелов: {_game.PlayerShots}.",
            GamePhase.OpponentTurn => _game.IsNetwork ? "Ход соперника..." : "Ход компьютера...",
            _ => _game.PlayerWon ? "Вы победили!" : "Вы проиграли."
        };
        _status.Text = string.IsNullOrEmpty(_lastMessage) ? main : $"{_lastMessage}\n{main}";

        _myPanel.Invalidate();
        _enemyPanel.Invalidate();
    }

    private static string Coord(Point p) => $"{BoardPanel.Letters[p.X]}{p.Y + 1}";

    private static string Describe(ShotResult r) => r switch
    {
        ShotResult.Miss => "мимо",
        ShotResult.Hit => "ранил!",
        ShotResult.Sunk => "потопил!",
        _ => ""
    };

    private void ShowRecords()
    {
        using var f = new RecordsForm(_scores.Entries);
        f.ShowDialog(this);
    }

    private void ShowRules()
    {
        MessageBox.Show(this,
            "Флот: 1 четырёхпалубный, 2 трёхпалубных, 3 двухпалубных, 4 однопалубных.\n" +
            "Корабли не могут касаться друг друга, даже по диагонали.\n" +
            "Попавший стреляет ещё раз, при промахе ход переходит сопернику.\n" +
            "Побеждает тот, кто первым потопит все корабли противника.\n" +
            "Сетевая игра: один игрок создаёт игру, другой подключается по IP (порт по умолчанию 6767).",
            "Правила", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
