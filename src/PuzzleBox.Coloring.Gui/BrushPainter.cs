using System.Drawing.Drawing2D;
using PuzzleBox.Coloring.Brushes;
using PuzzleBox.Core;

namespace PuzzleBox.Coloring.Gui;

/// <summary>
/// 붓질 그리기 (MyNote StrokePainter를 System.Drawing으로). 좌표는 이미지 픽셀.
/// 연속선: 표본점마다 원 + 이웃 원을 잇는 접선 사다리꼴을 한 경로에 모아(같은 방향 · Winding) 한 번에 칠함 → 겹친 곳이 진해지지 않음.
/// 연필 · 수채화는 모양을 가림막으로 그린 뒤 질감을 입힘 (BrushTexture), 에어브러시는 입자 뿌리기
/// </summary>
static class BrushPainter
{
    /// <summary>끝난 붓질을 층에 그림 (g: 이미지 좌표). 바뀐 영역을 돌려줌</summary>
    public static Rectangle Draw(Graphics g, ColoringOp op, Size imageSize)
    {
        var info = BrushCatalog.Get(op.Brush);
        var samples = StrokeSampler.Build(op.Points!, info, op.Width);
        var bounds = Affected(info, samples, op.Width, imageSize);
        if (bounds.IsEmpty) return Rectangle.Empty;
        var color = Color.FromArgb((int)op.Color);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        switch (info.Style)
        {
            case BrushStyle.Spray:
                DrawSpray(g, samples, info, color, op.Seed);
                break;
            case BrushStyle.Grain:
            case BrushStyle.Watercolor:
                using (var path = BuildPath(samples))
                    BrushTexture.Draw(g, path, bounds, info, color, op.Width, op.Seed);
                break;
            default:
                using (var path = BuildPath(samples))
                using (var brush = new SolidBrush(Color.FromArgb((int)(255 * info.Opacity), color)))
                    g.FillPath(brush, path);
                break;
        }
        return bounds;
    }

    /// <summary>그리는 중인 붓질 미리보기 (질감 없이 빠르게). g의 변환은 이미지 → 화면</summary>
    public static void DrawPreview(Graphics g, BrushKind kind, uint color, float width, IReadOnlyList<int> points, ulong seed)
    {
        var info = BrushCatalog.Get(kind);
        var samples = StrokeSampler.Build(points, info, width, finished: false);
        if (samples.Count == 0) return;
        var c = Color.FromArgb((int)(color | 0xFF000000));
        if (info.Style == BrushStyle.Spray) { DrawSpray(g, samples, info, c, seed); return; }
        float alpha = info.Style == BrushStyle.Solid ? info.Opacity : info.Opacity * 0.7f;
        using var path = BuildPath(samples);
        using var brush = new SolidBrush(Color.FromArgb((int)(255 * alpha), c));
        g.FillPath(brush, path);
    }

    /// <summary>붓질이 바꿀 영역 (이미지 안)</summary>
    public static Rectangle Affected(ColoringOp op, Size imageSize)
    {
        var info = BrushCatalog.Get(op.Brush);
        return Affected(info, StrokeSampler.Build(op.Points!, info, op.Width), op.Width, imageSize);
    }

    static Rectangle Affected(BrushInfo info, List<StrokeSample> samples, float width, Size imageSize)
    {
        if (samples.Count == 0) return Rectangle.Empty;
        int pad = info.Style == BrushStyle.Watercolor ? BrushTexture.BlurRadius(width) * 3 : 2;
        var r = Rectangle.Intersect(Bounds(samples, pad), new Rectangle(Point.Empty, imageSize));
        return r.Width <= 0 || r.Height <= 0 ? Rectangle.Empty : r;
    }

    static Rectangle Bounds(List<StrokeSample> s, int pad)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (var p in s)
        {
            float r = p.Width / 2 + 1;
            x0 = Math.Min(x0, p.X - r); y0 = Math.Min(y0, p.Y - r);
            x1 = Math.Max(x1, p.X + r); y1 = Math.Max(y1, p.Y + r);
        }
        return Rectangle.FromLTRB((int)Math.Floor(x0) - pad, (int)Math.Floor(y0) - pad, (int)Math.Ceiling(x1) + pad, (int)Math.Ceiling(y1) + pad);
    }

    /// <summary>원 + 접선 사다리꼴 (모두 같은 방향 → Winding 채우기에서 구멍 없음)</summary>
    internal static GraphicsPath BuildPath(List<StrokeSample> s)
    {
        var path = new GraphicsPath(FillMode.Winding);
        AddDisc(path, s[0]);
        for (int i = 1; i < s.Count; i++)
        {
            AddDisc(path, s[i]);
            AddHull(path, s[i - 1], s[i]);
        }
        return path;
    }

    static void AddDisc(GraphicsPath path, StrokeSample p)
    {
        float r = Math.Max(0.5f, p.Width / 2);
        int n = Math.Clamp(8 + (int)(r * 1.5f), 8, 48);
        var pts = new PointF[n];
        for (int i = 0; i < n; i++)
        {
            float a = i * MathF.Tau / n;
            pts[i] = new PointF(p.X + r * MathF.Cos(a), p.Y + r * MathF.Sin(a));
        }
        AddPositive(path, pts);
    }

    /// <summary>두 원의 바깥 접선으로 만든 사다리꼴</summary>
    static void AddHull(GraphicsPath path, StrokeSample s1, StrokeSample s2)
    {
        float r1 = Math.Max(0.5f, s1.Width / 2), r2 = Math.Max(0.5f, s2.Width / 2);
        float dx = s2.X - s1.X, dy = s2.Y - s1.Y;
        float d = MathF.Sqrt(dx * dx + dy * dy);
        if (d < 1e-3f || d <= Math.Abs(r1 - r2)) return;   // 한 원이 다른 원 안에
        float ux = dx / d, uy = dy / d, nx = -uy, ny = ux;
        float a = (r1 - r2) / d, b = MathF.Sqrt(Math.Max(0, 1 - a * a));
        float v1x = ux * a + nx * b, v1y = uy * a + ny * b;
        float v2x = ux * a - nx * b, v2y = uy * a - ny * b;
        AddPositive(path,
        [
            new(s1.X + r1 * v1x, s1.Y + r1 * v1y), new(s2.X + r2 * v1x, s2.Y + r2 * v1y),
            new(s2.X + r2 * v2x, s2.Y + r2 * v2y), new(s1.X + r1 * v2x, s1.Y + r1 * v2y),
        ]);
    }

    /// <summary>다각형을 양의 방향(화면에서 시계 방향)으로</summary>
    static void AddPositive(GraphicsPath path, PointF[] q)
    {
        float area = 0;
        for (int i = 0; i < q.Length; i++)
        {
            var p = q[i]; var n = q[(i + 1) % q.Length];
            area += p.X * n.Y - n.X * p.Y;
        }
        if (area < 0) Array.Reverse(q);
        path.AddPolygon(q);
    }

    /// <summary>에어브러시: 표본점을 따라 가운데가 촘촘한 입자. 같은 시드 → 같은 입자</summary>
    static void DrawSpray(Graphics g, List<StrokeSample> s, BrushInfo info, Color color, ulong seed)
    {
        var rnd = new SeededRandom(seed);
        float Next() => (rnd.NextUInt64() >> 40) / 16777216f;
        using var brush = new SolidBrush(Color.FromArgb((int)(255 * info.Opacity), color));
        float carry = 0;
        for (int i = 0; i < s.Count; i++)
        {
            var p = s[i];
            float seg = i == 0 ? p.Width * 0.6f : s[i].Dist - s[i - 1].Dist;
            carry += seg * p.Width * 0.3f;
            float dot = Math.Max(0.6f, p.Width / 40f);
            for (; carry >= 1; carry -= 1)
            {
                float angle = Next() * MathF.Tau;
                float dist = p.Width / 2 * MathF.Abs(Next() - Next());   // 가운데가 촘촘하게
                float r = dot * (0.5f + Next());
                g.FillEllipse(brush, p.X + dist * MathF.Cos(angle) - r, p.Y + dist * MathF.Sin(angle) - r, 2 * r, 2 * r);
            }
        }
    }
}
