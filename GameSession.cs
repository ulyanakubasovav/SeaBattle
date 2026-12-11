using System.Diagnostics;
using System.Drawing;

namespace SeaBattle;

public enum GamePhase { Placement, WaitingOpponent, PlayerTurn, OpponentTurn, Over }

/// <summary>Логика партии. Не знает, кто играет против: компьютер или человек по сети.</summary>
public sealed class GameSession : IDisposable
{
    private readonly Random _rnd = new();
    private readonly Stopwatch _clock = new();
    private int _placed;

    public Board Player { get; } = new();
    public IOpponent Opponent { get; }
    public Board OpponentView => Opponent.View;
    public GamePhase Phase { get; private set; } = GamePhase.Placement;
    public bool PlayerWon { get; private set; }
    public int PlayerShots { get; private set; }
    public TimeSpan Elapsed => _clock.Elapsed;

    public bool IsNetwork => Opponent is NetworkOpponent;
    public string OpponentName => IsNetwork ? "Соперник" : "Компьютер";

    public GameSession(Func<Board, IOpponent> createOpponent) => Opponent = createOpponent(Player);

    public int? NextShipSize => _placed < Board.Fleet.Length ? Board.Fleet[_placed] : null;
    public bool AllPlaced => _placed == Board.Fleet.Length;

    public bool TryPlacePlayerShip(int x, int y, bool horizontal)
    {
        if (Phase != GamePhase.Placement || NextShipSize is not int size) return false;
        if (!Player.PlaceShip(x, y, size, horizontal)) return false;
        _placed++;
        return true;
    }

    public void RandomizePlayer()
    {
        if (Phase != GamePhase.Placement) return;
        Player.RandomFill(_rnd);
        _placed = Board.Fleet.Length;
    }

    public void ClearPlayer()
    {
        if (Phase != GamePhase.Placement) return;
        Player.Clear();
        _placed = 0;
    }

    /// <summary>Игрок готов: ждём готовности противника и определяем, кто ходит первым.</summary>
    public async Task StartAsync()
    {
        if (Phase != GamePhase.Placement || !AllPlaced) return;
        Phase = GamePhase.WaitingOpponent;
        bool playerFirst = await Opponent.BeginAsync();
        Phase = playerFirst ? GamePhase.PlayerTurn : GamePhase.OpponentTurn;
        _clock.Start();
    }

    public async Task<ShotReply?> PlayerShootAsync(Point p)
    {
        if (Phase != GamePhase.PlayerTurn || OpponentView.IsShot(p.X, p.Y)) return null;

        Phase = GamePhase.WaitingOpponent;
        var reply = await Opponent.ShootAsync(p);
        PlayerShots++;

        if (reply.GameOver) Finish(true);
        else Phase = reply.Result == ShotResult.Miss ? GamePhase.OpponentTurn : GamePhase.PlayerTurn;
        return reply;
    }

    public async Task<(Point point, ShotReply reply)> OpponentShootAsync()
    {
        if (Phase != GamePhase.OpponentTurn) throw new InvalidOperationException("Сейчас не ход противника.");

        var p = await Opponent.WaitShotAsync();
        var r = Player.Shoot(p.X, p.Y);
        if (r == ShotResult.AlreadyShot)
            throw new InvalidDataException("Соперник стреляет в клетку повторно.");

        var reply = ShotReply.Create(Player, p, r);
        await Opponent.ReplyAsync(p, reply);

        if (reply.GameOver) Finish(false);
        else if (r == ShotResult.Miss) Phase = GamePhase.PlayerTurn;
        return (p, reply);
    }

    private void Finish(bool playerWon)
    {
        PlayerWon = playerWon;
        Phase = GamePhase.Over;
        _clock.Stop();
    }

    public void Dispose() => Opponent.Dispose();
}
