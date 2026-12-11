using System.Drawing;
using System.Drawing.Drawing2D;

namespace SeaBattle;

/// <summary>Элемент управления для отрисовки поля.</summary>
public sealed class BoardPanel : Control
{
    public const string Letters = "АБВГДЕЖЗИК";
    private const int Cell = 32, FieldOffset = 26;

    public Board? Board { get; set; }
    public bool ShowShips { get; set; }
    public List<Point> Preview { get; } = new();
    public bool PreviewValid { get; set; }

    public event Action<Point, MouseButtons>? CellClicked;
    public event Action<Point>? CellHovered;
    public event Action? HoverLeft;

    public BoardPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Size = new Size(FieldOffset + Cell * Board.Size + 1, FieldOffset + Cell * Board.Size + 1);
    }

    private static Point? HitTest(Point p)
    {
        int x = (p.X - FieldOffset) / Cell, y = (p.Y - FieldOffset) / Cell;
        if (p.X < FieldOffset || p.Y < FieldOffset || !Board.InBounds(x, y)) return null;
        return new Point(x, y);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (HitTest(e.Location) is Point c) CellClicked?.Invoke(c, e.Button);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (HitTest(e.Location) is Point c) CellHovered?.Invoke(c); else HoverLeft?.Invoke();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        HoverLeft?.Invoke();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using var font = new Font("Segoe UI", 9f);
        using var textBrush = new SolidBrush(Color.Black);
        using var water = new SolidBrush(Color.FromArgb(225, 240, 252));
        using var shipBrush = new SolidBrush(Color.SteelBlue);
        using var sunkBrush = new SolidBrush(Color.FromArgb(70, 70, 90));
        using var missBrush = new SolidBrush(Color.Gray);
        using var hitPen = new Pen(Color.Red, 3f);
        using var gridPen = new Pen(Color.SteelBlue);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        g.FillRectangle(water, FieldOffset, FieldOffset, Cell * Board.Size, Cell * Board.Size);

        for (int i = 0; i < Board.Size; i++)
        {
            g.DrawString(Letters[i].ToString(), font, textBrush,
                new RectangleF(FieldOffset + i * Cell, 0, Cell, FieldOffset), center);
            g.DrawString((i + 1).ToString(), font, textBrush,
                new RectangleF(0, FieldOffset + i * Cell, FieldOffset, Cell), center);
        }

        if (Board != null)
        {
            for (int y = 0; y < Board.Size; y++)
                for (int x = 0; x < Board.Size; x++)
                {
                    var rect = new Rectangle(FieldOffset + x * Cell, FieldOffset + y * Cell, Cell, Cell);
                    var ship = Board.ShipAt(x, y);
                    bool shot = Board.IsShot(x, y);

                    if (ship != null && (ShowShips || ship.IsSunk))
                    {
                        var r = Rectangle.Inflate(rect, -2, -2);
                        g.FillRectangle(ship.IsSunk ? sunkBrush : shipBrush, r);
                    }
                    if (!shot) continue;

                    if (ship != null)
                    {
                        var r = Rectangle.Inflate(rect, -7, -7);
                        g.DrawLine(hitPen, r.Left, r.Top, r.Right, r.Bottom);
                        g.DrawLine(hitPen, r.Left, r.Bottom, r.Right, r.Top);
                    }
                    else
                    {
                        g.FillEllipse(missBrush, rect.X + Cell / 2 - 3, rect.Y + Cell / 2 - 3, 6, 6);
                    }
                }
        }

        if (Preview.Count > 0)
        {
            using var pv = new SolidBrush(Color.FromArgb(120, PreviewValid ? Color.LimeGreen : Color.OrangeRed));
            foreach (var p in Preview)
                if (Board.InBounds(p.X, p.Y))
                    g.FillRectangle(pv, FieldOffset + p.X * Cell + 1, FieldOffset + p.Y * Cell + 1, Cell - 1, Cell - 1);
        }

        for (int i = 0; i <= Board.Size; i++)
        {
            g.DrawLine(gridPen, FieldOffset + i * Cell, FieldOffset, FieldOffset + i * Cell, FieldOffset + Board.Size * Cell);
            g.DrawLine(gridPen, FieldOffset, FieldOffset + i * Cell, FieldOffset + Board.Size * Cell, FieldOffset + i * Cell);
        }
    }
}
