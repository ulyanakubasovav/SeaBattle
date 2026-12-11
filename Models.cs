using System.Drawing;

namespace SeaBattle;

/// <summary>Результат выстрела.</summary>
public enum ShotResult { AlreadyShot, Miss, Hit, Sunk }

/// <summary>Корабль: размер, клетки, число попаданий.</summary>
public sealed class Ship
{
    public int Size { get; }
    public List<Point> Cells { get; } = new();
    public int Hits { get; set; }
    public bool IsSunk => Hits >= Size;

    public Ship(int size) => Size = size;
}

/// <summary>Игровое поле 10x10 (модель, без привязки к интерфейсу).</summary>
public sealed class Board
{
    public const int Size = 10;
    /// <summary>Классический флот: 1x4, 2x3, 3x2, 4x1 (по убыванию размера).</summary>
    public static readonly int[] Fleet = { 4, 3, 3, 2, 2, 2, 1, 1, 1, 1 };

    private readonly Ship?[,] _ships = new Ship?[Size, Size];
    private readonly bool[,] _shot = new bool[Size, Size];

    public List<Ship> Ships { get; } = new();
    public bool AllSunk => Ships.Count > 0 && Ships.All(s => s.IsSunk);

    public static bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size;
    public bool IsShot(int x, int y) => _shot[x, y];
    public Ship? ShipAt(int x, int y) => _ships[x, y];

    public void Clear()
    {
        Array.Clear(_ships);
        Array.Clear(_shot);
        Ships.Clear();
    }

    /// <summary>Корабли не должны касаться друг друга, в том числе по диагонали.</summary>
    public bool CanPlace(int x, int y, int size, bool horizontal)
    {
        for (int i = 0; i < size; i++)
        {
            int cx = x + (horizontal ? i : 0);
            int cy = y + (horizontal ? 0 : i);
            if (!InBounds(cx, cy)) return false;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (InBounds(cx + dx, cy + dy) && _ships[cx + dx, cy + dy] != null)
                        return false;
        }
        return true;
    }

    public bool PlaceShip(int x, int y, int size, bool horizontal)
    {
        if (!CanPlace(x, y, size, horizontal)) return false;
        var ship = new Ship(size);
        for (int i = 0; i < size; i++)
        {
            int cx = x + (horizontal ? i : 0);
            int cy = y + (horizontal ? 0 : i);
            ship.Cells.Add(new Point(cx, cy));
            _ships[cx, cy] = ship;
        }
        Ships.Add(ship);
        return true;
    }

    public void RandomFill(Random rnd)
    {
        while (true)
        {
            Clear();
            bool ok = true;
            foreach (int size in Fleet)
            {
                bool placed = false;
                for (int t = 0; t < 200 && !placed; t++)
                    placed = PlaceShip(rnd.Next(Size), rnd.Next(Size), size, rnd.Next(2) == 0);
                if (!placed) { ok = false; break; }
            }
            if (ok) return;
        }
    }

    /// <summary>
    /// Для сетевой игры: отмечает на «карте противника» результат своего выстрела.
    /// Расположение чужих кораблей неизвестно, поэтому хранятся только известные клетки.
    /// </summary>
    public void ApplyRemoteResult(Point p, ShotResult result, IReadOnlyList<Point> sunkCells)
    {
        _shot[p.X, p.Y] = true;
        if (result == ShotResult.Hit)
        {
            _ships[p.X, p.Y] = new Ship(2) { Hits = 1 }; // «ранен», но не потоплен
        }
        else if (result == ShotResult.Sunk)
        {
            var ship = new Ship(Math.Max(1, sunkCells.Count));
            ship.Hits = ship.Size;
            foreach (var c in sunkCells.Append(p).Distinct())
            {
                ship.Cells.Add(c);
                _ships[c.X, c.Y] = ship;
            }
            foreach (var c in ship.Cells)
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (InBounds(c.X + dx, c.Y + dy))
                            _shot[c.X + dx, c.Y + dy] = true;
        }
    }

    /// <summary>Выстрел. При потоплении клетки вокруг корабля помечаются обстрелянными.</summary>
    public ShotResult Shoot(int x, int y)
    {
        if (_shot[x, y]) return ShotResult.AlreadyShot;
        _shot[x, y] = true;

        var ship = _ships[x, y];
        if (ship == null) return ShotResult.Miss;

        ship.Hits++;
        if (!ship.IsSunk) return ShotResult.Hit;

        foreach (var c in ship.Cells)
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (InBounds(c.X + dx, c.Y + dy))
                        _shot[c.X + dx, c.Y + dy] = true;
        return ShotResult.Sunk;
    }
}
