namespace PuzzleBox.Coloring.Gui;

/// <summary>팔레트 칸들 (줄 바꿈). 클릭: 고르기, 두 번 클릭: 그 색 바꾸기</summary>
sealed class PaletteView : Control
{
    const int Cell = 26, Gap = 4;
    ColorPalette _palette = new();
    int _selected;

    public event Action<int>? Picked;
    public event Action<int>? ReplaceRequested;

    public PaletteView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    public void Bind(ColorPalette palette, int selected)
    {
        _palette = palette;
        _selected = selected;
        UpdateHeight();
        Invalidate();
    }

    public int Selected
    {
        get => _selected;
        set { _selected = Math.Clamp(value, 0, _palette.Count - 1); Invalidate(); }
    }

    int Columns => Math.Max(1, (Width - Gap) / (Cell + Gap));

    void UpdateHeight() => Height = ((_palette.Count + Columns - 1) / Columns) * (Cell + Gap) + Gap;

    protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateHeight(); }

    Rectangle CellRect(int i) => new(Gap + i % Columns * (Cell + Gap), Gap + i / Columns * (Cell + Gap), Cell, Cell);

    int HitTest(Point p)
    {
        for (int i = 0; i < _palette.Count; i++) if (CellRect(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        for (int i = 0; i < _palette.Count; i++)
        {
            var r = CellRect(i);
            using (var b = new SolidBrush(Color.FromArgb((int)_palette[i]))) g.FillRectangle(b, r);
            g.DrawRectangle(Pens.Silver, r);
            if (i != _selected) continue;
            var ring = Rectangle.Inflate(r, 2, 2);
            using var pen = new Pen(Color.FromArgb(30, 30, 30), 2);
            g.DrawRectangle(pen, ring);
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = HitTest(e.Location);
        if (i < 0) return;
        Selected = i;
        Picked?.Invoke(i);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        int i = HitTest(e.Location);
        if (i >= 0) ReplaceRequested?.Invoke(i);
    }
}
