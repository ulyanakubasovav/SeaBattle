using System.Drawing;

namespace SeaBattle;

/// <summary>Ответ на выстрел: результат, клетки потопленного корабля, признак конца игры.</summary>
public sealed record ShotReply(ShotResult Result, IReadOnlyList<Point> SunkCells, bool GameOver)
{
    public static ShotReply Create(Board board, Point p, ShotResult result)
    {
        var cells = result == ShotResult.Sunk
            ? board.ShipAt(p.X, p.Y)!.Cells.ToList()
            : new List<Point>();
        return new ShotReply(result, cells, board.AllSunk);
    }
}

/// <summary>Противник игрока: компьютер или удалённый человек.</summary>
public interface IOpponent : IDisposable
{
    /// <summary>Поле противника так, как его видит игрок.</summary>
    Board View { get; }

    /// <summary>Обмен готовностью. Возвращает true, если первым ходит игрок.</summary>
    Task<bool> BeginAsync();

    /// <summary>Выстрел игрока по противнику.</summary>
    Task<ShotReply> ShootAsync(Point p);

    /// <summary>Ожидание выстрела противника.</summary>
    Task<Point> WaitShotAsync();

    /// <summary>Сообщить противнику результат его выстрела.</summary>
    Task ReplyAsync(Point p, ShotReply reply);
}

public sealed class ComputerOpponent : IOpponent
{
    private readonly Random _rnd = new();
    private readonly ComputerPlayer _ai;

    public Board View { get; } = new();

    public ComputerOpponent(Board playerBoard) => _ai = new ComputerPlayer(playerBoard);

    public Task<bool> BeginAsync()
    {
        View.RandomFill(_rnd);
        return Task.FromResult(true);
    }

    public Task<ShotReply> ShootAsync(Point p)
    {
        var r = View.Shoot(p.X, p.Y);
        return Task.FromResult(ShotReply.Create(View, p, r));
    }

    public async Task<Point> WaitShotAsync()
    {
        await Task.Delay(700); // «думает»
        return _ai.NextShot();
    }

    public Task ReplyAsync(Point p, ShotReply reply)
    {
        _ai.Report(p, reply.Result);
        return Task.CompletedTask;
    }

    public void Dispose() { }
}
