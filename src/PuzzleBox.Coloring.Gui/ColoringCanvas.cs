using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using PuzzleBox.Coloring.Brushes;

namespace PuzzleBox.Coloring.Gui;

/// <summary>실행 취소용: 칠하기 전 그 자리의 색 층 · 선 위 층 (메모리에만)</summary>
sealed class CanvasPatch(Rectangle bounds, Bitmap color, Bitmap over) : IDisposable
{
    public Rectangle Bounds { get; } = bounds;
    public Bitmap Color { get; } = color;
    public Bitmap Over { get; } = over;
    public long Bytes => (long)Bounds.Width * Bounds.Height * 8;
    public void Dispose() { Color.Dispose(); Over.Dispose(); }
}

/// <summary>
/// 컬러링 그림: 색 층(흰 바탕, 채우기 · 보통 붓질) × 도안(곱하기 → 선은 늘 보임) 위에 선 위 층(선 위에 칠한 붓질).
/// Composite가 화면에 보이는 그림 (바뀐 곳만 다시 합침)
/// </summary>
sealed class ColoringCanvas : IDisposable
{
    readonly byte[] _lines;   // 도안 BGRA (흰 바탕에 얹은 것)
    readonly Bitmap _color, _over;

    public int Width { get; }
    public int Height { get; }
    public Size Size => new(Width, Height);
    public Bitmap Composite { get; }
    /// <summary>도안 밝기 0~255 (LineArt용)</summary>
    public byte[] Luminance { get; }

    public ColoringCanvas(Bitmap design)
    {
        Width = design.Width; Height = design.Height;
        using (var flat = new Bitmap(Width, Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(flat)) { g.Clear(Color.White); g.DrawImage(design, 0, 0, Width, Height); }
            _lines = Read(flat, new Rectangle(0, 0, Width, Height));
        }
        Luminance = new byte[Width * Height];
        for (int i = 0, p = 0; i < Luminance.Length; i++, p += 4)
            Luminance[i] = (byte)((_lines[p] * 29 + _lines[p + 1] * 150 + _lines[p + 2] * 77) >> 8);
        _color = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        _over = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        Composite = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        Clear();
    }

    Rectangle All => new(0, 0, Width, Height);

    /// <summary>모두 지우기 (흰 바탕). compose가 false면 층만</summary>
    public void Clear(bool compose = true)
    {
        using (var g = Graphics.FromImage(_color)) g.Clear(Color.White);
        using (var g = Graphics.FromImage(_over)) g.Clear(Color.Transparent);
        if (compose) ComposeAll();
    }

    public void ComposeAll() => Compose(All);

    /// <summary>색 층의 색 (스포이트)</summary>
    public uint ColorAt(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? 0xFFFFFFFF : (uint)_color.GetPixel(x, y).ToArgb();

    /// <summary>
    /// 칠하기. undo면 칠하기 전 자리를 돌려줌 (바뀐 곳이 없으면 null).
    /// compose가 false면 층에만 그림 (기록을 한꺼번에 다시 그린 뒤 ComposeAll 한 번)
    /// </summary>
    public CanvasPatch? Apply(ColoringOp op, LineArt art, int bleed, bool undo, bool compose = true)
    {
        if (op.Kind == ColoringOpKind.Fill)
        {
            int region = art.RegionAt(op.X, op.Y);
            if (region == LineArt.Line) return null;
            var mask = art.Mask(region, bleed);
            var r = new Rectangle(mask.Bounds.X, mask.Bounds.Y, mask.Bounds.Width, mask.Bounds.Height);
            var patch = undo ? Capture(r) : null;
            FillMask(mask, op.Color);
            if (compose) Compose(r);
            return patch;
        }
        else
        {
            var r = BrushPainter.Affected(op, Size);
            if (r.IsEmpty) return null;
            var patch = undo ? Capture(r) : null;
            using (var g = Graphics.FromImage(op.OverLines ? _over : _color)) BrushPainter.Draw(g, op, Size);
            if (compose) Compose(r);
            return patch;
        }
    }

    CanvasPatch Capture(Rectangle r) =>
        new(r, _color.Clone(r, PixelFormat.Format32bppArgb), _over.Clone(r, PixelFormat.Format32bppArgb));

    public void Restore(CanvasPatch p)
    {
        foreach (var (layer, part) in new[] { (_color, p.Color), (_over, p.Over) })
        {
            using var g = Graphics.FromImage(layer);
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(part, p.Bounds.X, p.Bounds.Y, p.Bounds.Width, p.Bounds.Height);
        }
        Compose(p.Bounds);
    }

    void FillMask(RegionMask mask, uint argb)
    {
        var r = new Rectangle(mask.Bounds.X, mask.Bounds.Y, mask.Bounds.Width, mask.Bounds.Height);
        var px = Read(_color, r);
        byte b = (byte)argb, gr = (byte)(argb >> 8), rd = (byte)(argb >> 16);
        for (int i = 0; i < mask.Inside.Length; i++)
        {
            if (!mask.Inside[i]) continue;
            px[i * 4] = b; px[i * 4 + 1] = gr; px[i * 4 + 2] = rd; px[i * 4 + 3] = 255;
        }
        Write(_color, r, px);
    }

    /// <summary>r 안을 다시 합침: 색 × 도안, 그 위에 선 위 층</summary>
    void Compose(Rectangle r)
    {
        r.Intersect(All);
        if (r.Width <= 0 || r.Height <= 0) return;
        var c = Read(_color, r);
        var o = Read(_over, r);
        var outPx = new byte[c.Length];
        for (int y = 0; y < r.Height; y++)
        {
            int src = ((r.Y + y) * Width + r.X) * 4, row = y * r.Width * 4;
            for (int x = 0; x < r.Width * 4; x += 4)
            {
                int i = row + x, l = src + x;
                int a = o[i + 3];
                for (int k = 0; k < 3; k++)
                {
                    int m = c[i + k] * _lines[l + k] / 255;
                    outPx[i + k] = (byte)((m * (255 - a) + o[i + k] * a) / 255);
                }
                outPx[i + 3] = 255;
            }
        }
        Write(Composite, r, outPx);
    }

    static byte[] Read(Bitmap b, Rectangle r)
    {
        var d = b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var px = new byte[r.Width * r.Height * 4];
            for (int y = 0; y < r.Height; y++) Marshal.Copy(d.Scan0 + y * d.Stride, px, y * r.Width * 4, r.Width * 4);
            return px;
        }
        finally { b.UnlockBits(d); }
    }

    static void Write(Bitmap b, Rectangle r, byte[] px)
    {
        var d = b.LockBits(r, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try { for (int y = 0; y < r.Height; y++) Marshal.Copy(px, y * r.Width * 4, d.Scan0 + y * d.Stride, r.Width * 4); }
        finally { b.UnlockBits(d); }
    }

    public void Dispose() { _color.Dispose(); _over.Dispose(); Composite.Dispose(); }
}
