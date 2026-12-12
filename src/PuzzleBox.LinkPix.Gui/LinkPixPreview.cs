using System.Drawing.Drawing2D;

namespace PuzzleBox.LinkPix.Gui;

/// <summary>에디터 미리보기 그림: 픽셀 그림 + 경로 끝 숫자, 팔레트 견본 (블럭 색 / 빈 배경 색 표시)</summary>
static class LinkPixPreview
{
    static readonly Color EmptyLine = Color.FromArgb(222, 224, 230);

    /// <summary>픽셀 그림 + 경로 끝 숫자. 빈 배경 칸은 옅은 빗금</summary>
    public static Bitmap Render(LinkPixPuzzle p, Color[] palette)
    {
        int s = Math.Max(8, 500 / Math.Max(p.Grid.Columns, p.Grid.Rows));
        var bmp = new Bitmap(p.Grid.Columns * s, p.Grid.Rows * s);
        using var g = Graphics.FromImage(bmp);
        using var font = new Font("Segoe UI", s * 0.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var empty = new HatchBrush(HatchStyle.LightUpwardDiagonal, EmptyLine, Color.White);
        for (int i = 0; i < p.Grid.Count; i++)
        {
            var (c, r) = p.Grid.CellOf(i);
            if (p.IsEmpty(i)) { g.FillRectangle(empty, c * s, r * s, s, s); continue; }
            using var b = new SolidBrush(palette[p.Colors[i]]);
            g.FillRectangle(b, c * s, r * s, s, s);
        }
        foreach (var (cell, clue) in p.Clues)
        {
            var (c, r) = p.Grid.CellOf(cell);
            var bg = palette[clue.Color];
            var ink = 0.299 * bg.R + 0.587 * bg.G + 0.114 * bg.B > 150 ? Brushes.Black : Brushes.White;
            g.DrawString(clue.Number.ToString(), font, ink, new RectangleF(c * s, r * s, s, s), fmt);
        }
        return bmp;
    }

    /// <summary>팔레트 견본 (밝은 색부터): 블럭 색은 꽉 찬 칸, 빈 배경이 되는 색은 옅게 + 빗금</summary>
    public static Bitmap Swatches(Color[] palette, bool[] blocks)
    {
        const int size = 26, gap = 6;
        var bmp = new Bitmap(Math.Max(1, palette.Length * (size + gap)), size + 2);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        using var border = new Pen(Color.FromArgb(120, 120, 130));
        using var cross = new Pen(Color.FromArgb(160, 160, 170), 1.5f);
        for (int i = 0; i < palette.Length; i++)
        {
            var rect = new Rectangle(i * (size + gap), 1, size - 1, size - 1);
            if (blocks[i])
            {
                using var b = new SolidBrush(palette[i]);
                g.FillRectangle(b, rect);
                g.DrawRectangle(border, rect);
            }
            else
            {
                using var b = new SolidBrush(Color.FromArgb(70, palette[i]));
                g.FillRectangle(b, rect);
                g.DrawLine(cross, rect.Left, rect.Bottom, rect.Right, rect.Top);
                using var dash = new Pen(EmptyLine) { DashStyle = DashStyle.Dot };
                g.DrawRectangle(dash, rect);
            }
        }
        return bmp;
    }
}
