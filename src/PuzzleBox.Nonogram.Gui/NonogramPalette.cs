using PuzzleBox.Core.Imaging;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Nonogram.Gui;

/// <summary>
/// 에디터용 양자화 팔레트 (보기 전용): 밝은 색부터 색 견본, 아래에 색 밝기(%).
/// 칠하는 색(블럭)은 굵은 테두리 + ■ 표시, 아닌 색은 흐린 테두리 → 기준 밝기가 어떤 색을 고르는지 보여 줌
/// </summary>
public sealed class NonogramPalette : Control
{
    const int Swatch = 24, Gap = 6;
    int[] _palette = [];
    bool[] _blocks = [];

    public NonogramPalette()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Size = new Size(260, Swatch + 22);
    }

    public void Set(int[] palette, bool[] blocks)
    {
        _palette = palette; _blocks = blocks;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_palette.Length == 0) return;
        // 16색이면 한 줄에 안 들어가므로 견본 크기를 줄임
        int size = Math.Max(10, Math.Min(Swatch, (Width - 2) / _palette.Length - Gap));
        using var font = new Font(Font.FontFamily, 7f);
        using var on = new Pen(Color.FromArgb(44, 62, 80), 3);
        using var off = new Pen(Color.FromArgb(200, 205, 210));
        for (int i = 0; i < _palette.Length; i++)
        {
            var color = BlockImaging.ColorOf(_palette[i]);
            var rect = new Rectangle(1 + i * (size + Gap), 2, size, size);
            using (var fill = new SolidBrush(color)) g.FillRectangle(fill, rect);
            bool block = i < _blocks.Length && _blocks[i];
            if (block)
            {
                g.DrawRectangle(on, rect.X, rect.Y, rect.Width, rect.Height);
                using var mark = new SolidBrush(BlockImage.Luminance(_palette[i]) < 0.5f ? Color.White : Color.Black);
                float m = size * 0.3f;
                g.FillRectangle(mark, rect.X + (size - m) / 2, rect.Y + (size - m) / 2, m, m);
            }
            else g.DrawRectangle(off, rect);
            string text = $"{(int)Math.Round(BlockImage.Luminance(_palette[i]) * 100)}";
            var ts = g.MeasureString(text, font);
            using var brush = new SolidBrush(block ? Color.FromArgb(44, 62, 80) : Color.Gray);
            g.DrawString(text, font, brush, rect.X + (size - ts.Width) / 2, rect.Bottom + 3);
        }
    }
}
