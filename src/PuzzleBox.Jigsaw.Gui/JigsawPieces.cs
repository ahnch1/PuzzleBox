using System.Drawing.Drawing2D;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Jigsaw.Gui;

/// <summary>
/// 조각 그림 미리 만들기: 외곽선으로 잘라 테두리를 살짝 돋게(Emboss) 해서 RenderScale 배율로 저장 (그릴 때는 크기만 바꿔 빠르게).
/// 답안이 있으면 답안 조각도 만들어 고정된 조각에 씀 (기획서 4: 조각이 제자리에 고정될 때 공개)
/// </summary>
public sealed class JigsawPieces : IDisposable
{
    readonly Bitmap[] _face;
    readonly Bitmap?[] _answer;
    readonly GraphicsPath[] _paths;   // 셀 왼쪽 위 기준 이미지 좌표

    public float RenderScale { get; }
    public double Margin { get; }

    public JigsawPieces(JigsawCut cut, Bitmap original, Bitmap? answer, float renderScale)
    {
        RenderScale = renderScale;
        Margin = cut.Margin;
        int n = cut.Grid.Count;
        _face = new Bitmap[n];
        _answer = new Bitmap?[n];
        _paths = new GraphicsPath[n];
        for (int i = 0; i < n; i++)
        {
            _paths[i] = PathOf(cut.Outline(i));
            var (hx, hy) = cut.Home(i);
            _face[i] = Render(original, _paths[i], hx, hy, cut);
            if (answer != null) _answer[i] = Render(answer, _paths[i], hx, hy, cut);
        }
    }

    static GraphicsPath PathOf(List<(double X, double Y)> pts)
    {
        var path = new GraphicsPath();
        path.AddBeziers(pts.Select(p => new PointF((float)p.X, (float)p.Y)).ToArray());
        path.CloseFigure();
        return path;
    }

    Bitmap Render(Bitmap source, GraphicsPath path, double hx, double hy, JigsawCut cut)
    {
        float m = (float)Margin, s = RenderScale;
        int w = (int)Math.Ceiling((cut.CellWidth + 2 * m) * s), h = (int)Math.Ceiling((cut.CellHeight + 2 * m) * s);
        var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.ScaleTransform(s, s);
        g.TranslateTransform(m, m);
        // 조각 안: 원본의 (hx, hy) 위치를 셀 원점에
        using (var brush = new TextureBrush(source, WrapMode.Clamp))
        {
            brush.TranslateTransform(-(float)hx, -(float)hy);
            g.FillPath(brush, path);
        }
        Emboss.DrawPath(g, path, (float)Math.Min(cut.CellWidth, cut.CellHeight) * 0.045f);   // 테두리가 살짝 돋아 보이게
        using (var dark = new Pen(Color.FromArgb(110, 0, 0, 0), 2.2f / s)) g.DrawPath(dark, path);
        using (var light = new Pen(Color.FromArgb(70, 255, 255, 255), 1f / s)) g.DrawPath(light, path);
        return bmp;
    }

    public Bitmap Face(int piece, bool answer) => answer && _answer[piece] != null ? _answer[piece]! : _face[piece];

    /// <summary>조각 안의 점인지 (셀 왼쪽 위 기준 이미지 좌표)</summary>
    public bool Contains(int piece, double x, double y) => _paths[piece].IsVisible((float)x, (float)y);

    public void Dispose()
    {
        foreach (var b in _face) b.Dispose();
        foreach (var b in _answer) b?.Dispose();
        foreach (var p in _paths) p.Dispose();
    }
}
