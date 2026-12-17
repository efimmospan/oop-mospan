using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Battleship.Model;

namespace Battleship.App;

/// <summary>Рисует поле из модели и сообщает о щелчках по клеткам. Правил не знает.</summary>
public class BoardControl : Control
{
    private Coord? _hover;

    public BoardControl()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    /// <summary>Поле, которое нужно показать.</summary>
    public Board? Board { get; set; }

    /// <summary>Корабль под курсором при ручной расстановке.</summary>
    public Ship? Preview { get; private set; }
    private bool _previewAllowed;

    public event Action<Coord, MouseButtons>? CellClicked;
    public event Action<Coord?>? CellHovered;

    public void SetPreview(Ship? ship, bool allowed)
    {
        Preview = ship;
        _previewAllowed = allowed;
        Invalidate();
    }

    // Сетка 11×11: верхний ряд — буквы, левый столбец — числа.
    private float CellSize => (Math.Min(Width, Height) - 1) / 11f;

    private RectangleF CellRect(Coord c) =>
        new((c.X + 1) * CellSize, (c.Y + 1) * CellSize, CellSize, CellSize);

    private Coord? CellAt(Point p)
    {
        if (p.X < CellSize || p.Y < CellSize)
            return null;

        var at = new Coord((int)(p.X / CellSize) - 1, (int)(p.Y / CellSize) - 1);
        return Model.Board.Contains(at) ? at : null;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (CellAt(e.Location) is { } at)
            CellClicked?.Invoke(at, e.Button);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Coord? at = CellAt(e.Location);
        if (at != _hover)
        {
            _hover = at;
            CellHovered?.Invoke(at);
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = null;
        CellHovered?.Invoke(null);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        float size = CellSize;
        using var font = new Font(Font.FontFamily, size * 0.45f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var big = new Font(Font.FontFamily, size * 0.7f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var center = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        using var text = new SolidBrush(Color.FromArgb(70, 80, 95));
        using var grid = new Pen(Color.FromArgb(200, 212, 226));

        for (int i = 0; i < Model.Board.Size; i++)
        {
            g.DrawString(Coord.Letters[i].ToString(), font, text, new RectangleF((i + 1) * size, 0, size, size), center);
            g.DrawString((i + 1).ToString(), font, text, new RectangleF(0, (i + 1) * size, size, size), center);
        }

        for (int x = 0; x < Model.Board.Size; x++)
        {
            for (int y = 0; y < Model.Board.Size; y++)
            {
                var at = new Coord(x, y);
                Cell cell = Board?[x, y] ?? Cell.Empty;
                RectangleF r = CellRect(at);

                Color color = cell switch
                {
                    Cell.Ship => Color.FromArgb(91, 125, 177),
                    Cell.Hit => Board!.IsSunkAt(at) ? Color.FromArgb(125, 42, 42) : Color.FromArgb(224, 82, 82),
                    _ => Color.White
                };

                using (var fill = new SolidBrush(color))
                    g.FillRectangle(fill, r);
                g.DrawRectangle(grid, r.X, r.Y, r.Width, r.Height);

                if (cell == Cell.Hit)
                {
                    g.DrawString("×", big, Brushes.White, r, center);
                }
                else if (cell == Cell.Miss)
                {
                    float d = size * 0.14f;
                    g.FillEllipse(Brushes.Gray, r.X + (size - d) / 2, r.Y + (size - d) / 2, d, d);
                }
            }
        }

        if (Preview is not null)
        {
            Color color = _previewAllowed ? Color.FromArgb(130, 60, 170, 90) : Color.FromArgb(130, 220, 50, 50);
            using var fill = new SolidBrush(color);
            foreach (Coord c in Preview.Cells.Where(Model.Board.Contains))
                g.FillRectangle(fill, CellRect(c));
        }
    }
}
