namespace PuzzleBox.HiddenObject.Gui;

/// <summary>
/// 찾을 목록 (기획서 3.6): 썸네일 + 이름. 못 찾은 아이템은 실루엣, 찾으면 색 + 줄 긋기.
/// 외곽선으로 등록한 항목은 썸네일 대신 이름만 (위치가 드러나지 않게).
/// </summary>
public sealed class FindListView : Control
{
    public sealed record Entry(string Id, string Name, Bitmap? Color, Bitmap? Shadow);

    const int RowH = 64, Thumb = 52;
    List<Entry> _entries = new();
    Func<string, bool> _isFound = _ => false;
    int _scroll;

    public event Action<string>? EntryClicked;

    public FindListView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        Width = 230;
        Dock = DockStyle.Right;
    }

    public void SetEntries(List<Entry> entries, Func<string, bool> isFound)
    {
        foreach (var e in _entries) { e.Color?.Dispose(); e.Shadow?.Dispose(); }
        _entries = entries; _isFound = isFound; _scroll = 0;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        TextRenderer.DrawText(g, "찾을 목록", Theme.UiBold, new Rectangle(12, 8, Width - 24, 22), Color.Black, TextFormatFlags.Left);
        for (int i = 0; i < _entries.Count; i++)
        {
            var en = _entries[i];
            int y = 36 + i * RowH - _scroll;
            if (y + RowH < 0 || y > Height) continue;
            bool found = _isFound(en.Id);
            var box = new Rectangle(12, y + (RowH - Thumb) / 2, Thumb, Thumb);
            using (var bb = new SolidBrush(Theme.Surface)) g.FillRectangle(bb, box);
            var img = found ? en.Color : en.Shadow;
            if (img != null)
            {
                float s = Math.Min((float)Thumb / img.Width, (float)Thumb / img.Height);
                float w = img.Width * s, h = img.Height * s;
                g.DrawImage(img, box.X + (Thumb - w) / 2, box.Y + (Thumb - h) / 2, w, h);
            }
            else TextRenderer.DrawText(g, "?", Theme.TitleFont, box, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            var font = found ? new Font(Theme.UiFont, FontStyle.Strikeout) : Theme.UiBold;
            TextRenderer.DrawText(g, en.Name, font, new Rectangle(74, y, Width - 84, RowH), found ? Theme.Muted : Color.Black,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (found)
            {
                font.Dispose();
                using var ok = new Pen(Color.FromArgb(39, 174, 96), 3);
                g.DrawLines(ok, new[] { new Point(box.Right - 16, box.Bottom - 10), new Point(box.Right - 10, box.Bottom - 4), new Point(box.Right + 2, box.Bottom - 18) });
            }
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        int max = Math.Max(0, 36 + _entries.Count * RowH - Height);
        _scroll = Math.Clamp(_scroll - e.Delta / 2, 0, max);
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = (e.Y - 36 + _scroll) / RowH;
        if (e.Y >= 36 && i >= 0 && i < _entries.Count) EntryClicked?.Invoke(_entries[i].Id);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (var e in _entries) { e.Color?.Dispose(); e.Shadow?.Dispose(); }
        base.Dispose(disposing);
    }
}
