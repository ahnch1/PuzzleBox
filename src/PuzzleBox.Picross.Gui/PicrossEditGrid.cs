using PuzzleBox.Core.Grid;

namespace PuzzleBox.Picross.Gui;

/// <summary>에디터용 작은 픽셀 판: 클릭 · 끌기로 칸 수정, 풀이로 정할 수 없는 칸은 빨간 테두리</summary>
public sealed class PicrossEditGrid : Control
{
    GridSize _grid = new(10, 10);
    bool[] _cells = new bool[100];
    HashSet<int> _bad = new();
    bool? _paint;

    public event Action? CellsEdited;

    public PicrossEditGrid()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Size = new Size(250, 250);
        Cursor = Cursors.Hand;
    }

    public void Set(GridSize grid, bool[] cells, IEnumerable<int> undetermined)
    {
        _grid = grid; _cells = cells; _bad = undetermined.ToHashSet();
        Invalidate();
    }

    float Cell => Math.Min((float)Width / _grid.Columns, (float)Height / _grid.Rows);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.FromArgb(242, 242, 247));
        float s = Cell;
        using var ink = new SolidBrush(Color.FromArgb(44, 62, 80));
        using var line = new Pen(Color.FromArgb(200, 205, 210));
        using var bad = new Pen(Color.FromArgb(231, 76, 60), Math.Max(1.5f, s * 0.12f));
        g.FillRectangle(Brushes.White, 0, 0, s * _grid.Columns, s * _grid.Rows);
        for (int i = 0; i < _grid.Count; i++)
        {
            var (c, r) = _grid.CellOf(i);
            var rect = new RectangleF(c * s, r * s, s, s);
            if (_cells[i]) g.FillRectangle(ink, rect);
            g.DrawRectangle(line, rect.X, rect.Y, rect.Width, rect.Height);
        }
        foreach (int i in _bad)
        {
            var (c, r) = _grid.CellOf(i);
            g.DrawRectangle(bad, c * s + 1, r * s + 1, s - 2, s - 2);
        }
    }

    int CellAt(Point p)
    {
        float s = Cell;
        int c = (int)(p.X / s), r = (int)(p.Y / s);
        return c < 0 || r < 0 || c >= _grid.Columns || r >= _grid.Rows ? -1 : _grid.IndexOf(c, r);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int i = CellAt(e.Location);
        if (i < 0) return;
        _paint = !_cells[i];
        PaintCell(i);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_paint != null) PaintCell(CellAt(e.Location));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_paint == null) return;
        _paint = null;
        CellsEdited?.Invoke();
    }

    void PaintCell(int i)
    {
        if (i < 0 || _cells[i] == _paint) return;
        _cells[i] = _paint!.Value;
        Invalidate();
    }
}
