namespace PuzzleBox.Windows.Shell;

/// <summary>왼쪽 세로 탐색 막대: 퍼즐 종류 버튼 (색 띠 + 아이콘 + 이름 + 설명)</summary>
public sealed class NavBar : Panel
{
    public sealed record Entry(string Title, string Subtitle, string Glyph, Color Accent);

    const int Top0 = 56, ItemH = 58;
    readonly List<Entry> _entries = new();
    int _hover = -1, _selected = -1;

    public event Action<int>? SelectedChanged;

    public NavBar()
    {
        Dock = DockStyle.Left;
        Width = 220;
        BackColor = Theme.Ink;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        AutoScroll = false;
    }

    public void Add(Entry e) { _entries.Add(e); Invalidate(); }

    public int Selected
    {
        get => _selected;
        set { if (value == _selected) return; _selected = value; Invalidate(); SelectedChanged?.Invoke(value); }
    }

    Rectangle RectOf(int i) => new(8, Top0 + i * ItemH, Width - 16, ItemH - 4);

    int HitTest(Point p)
    {
        for (int i = 0; i < _entries.Count; i++) if (RectOf(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = HitTest(e.Location);
        if (h != _hover) { _hover = h; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = -1; Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int h = HitTest(e.Location);
        if (h >= 0) Selected = h;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        TextRenderer.DrawText(g, "PuzzleBox", Theme.TitleFont, new Rectangle(16, 12, Width - 32, 32), Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        for (int i = 0; i < _entries.Count; i++)
        {
            var en = _entries[i];
            var r = RectOf(i);
            if (i == _selected || i == _hover)
                using (var b = new SolidBrush(i == _selected ? Theme.InkActive : Theme.InkHover)) g.FillRectangle(b, r);
            if (i == _selected)
                using (var b = new SolidBrush(en.Accent)) g.FillRectangle(b, r.X, r.Y, 4, r.Height);
            TextRenderer.DrawText(g, en.Glyph, Theme.Glyph, new Rectangle(r.X + 8, r.Y, 36, r.Height), en.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, en.Title, Theme.NavTitle, new Rectangle(r.X + 48, r.Y + 8, r.Width - 52, 22), Color.White, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, en.Subtitle, Theme.NavSub, new Rectangle(r.X + 48, r.Y + 30, r.Width - 52, 18), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }
}
