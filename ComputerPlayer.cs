using System.Drawing;

namespace SeaBattle;

/// <summary>
/// Простой ИИ: поиск случайных клеток, после попадания — добивание корабля по линии.
/// Не стреляет в клетки вокруг потопленных кораблей и в диагональные клетки от попаданий.
/// </summary>
public sealed class ComputerPlayer
{
    private static readonly (int dx, int dy)[] Dirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    private readonly Board _enemy;
    private readonly Random _rnd = new();
    private readonly bool[,] _excluded = new bool[Board.Size, Board.Size];
    private readonly List<Point> _hits = new();

    public ComputerPlayer(Board enemy) => _enemy = enemy;

    public Point NextShot()
    {
        var c = new List<Point>();

        if (_hits.Count == 1)
        {
            var h = _hits[0];
            foreach (var (dx, dy) in Dirs) AddCandidate(c, h.X + dx, h.Y + dy, true);
        }
        else if (_hits.Count > 1)
        {
            if (_hits.All(p => p.Y == _hits[0].Y))
            {
                int y = _hits[0].Y, min = _hits.Min(p => p.X), max = _hits.Max(p => p.X);
                AddCandidate(c, min - 1, y, true);
                AddCandidate(c, max + 1, y, true);
            }
            else
            {
                int x = _hits[0].X, min = _hits.Min(p => p.Y), max = _hits.Max(p => p.Y);
                AddCandidate(c, x, min - 1, true);
                AddCandidate(c, x, max + 1, true);
            }
        }

        if (c.Count == 0)
            for (int x = 0; x < Board.Size; x++)
                for (int y = 0; y < Board.Size; y++)
                    AddCandidate(c, x, y, true);

        if (c.Count == 0) // запасной вариант
            for (int x = 0; x < Board.Size; x++)
                for (int y = 0; y < Board.Size; y++)
                    AddCandidate(c, x, y, false);

        return c[_rnd.Next(c.Count)];
    }

    public void Report(Point p, ShotResult result)
    {
        if (result == ShotResult.Hit)
        {
            _hits.Add(p);
            foreach (var (dx, dy) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) })
                if (Board.InBounds(p.X + dx, p.Y + dy))
                    _excluded[p.X + dx, p.Y + dy] = true;
        }
        else if (result == ShotResult.Sunk)
        {
            _hits.Clear();
        }
    }

    private void AddCandidate(List<Point> list, int x, int y, bool useExcluded)
    {
        if (!Board.InBounds(x, y) || _enemy.IsShot(x, y)) return;
        if (useExcluded && _excluded[x, y]) return;
        list.Add(new Point(x, y));
    }
}
