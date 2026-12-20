using System.Drawing.Drawing2D;

namespace PuzzleBox.Gui.Imaging;

/// <summary>
/// 조각 테두리를 살짝 돋아 보이게 (3D 엠보싱): 빛은 왼쪽 위에서.
/// 테두리 안쪽 가장자리를 위 · 왼쪽은 밝게, 아래 · 오른쪽은 어둡게, 가장자리에서 멀어질수록 옅게.
/// </summary>
public static class Emboss
{
    const int Light = 120, Shade = 130;   // 가장 바깥 줄의 진하기 (0~255)

    /// <summary>사각형 조각 (회전 · 슬라이딩 타일). 화면 좌표에 그리므로 타일이 돌아도 빛은 그대로</summary>
    public static void DrawRect(Graphics g, Rectangle r)
    {
        int depth = Math.Clamp(Math.Min(r.Width, r.Height) / 16, 2, 8);
        if (r.Width <= depth * 2 || r.Height <= depth * 2) return;
        var smooth = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        for (int i = 0; i < depth; i++)
        {
            float t = 1 - i / (float)depth;   // 바깥 1 → 안쪽 0
            using var hi = new Pen(Color.FromArgb((int)(Light * t * t), Color.White));
            using var lo = new Pen(Color.FromArgb((int)(Shade * t * t), Color.Black));
            int l = r.Left + i, top = r.Top + i, right = r.Right - 1 - i, bottom = r.Bottom - 1 - i;
            g.DrawLine(hi, l, top, right - 1, top);       // 위
            g.DrawLine(hi, l, top + 1, l, bottom - 1);    // 왼쪽
            g.DrawLine(lo, l + 1, bottom, right, bottom); // 아래
            g.DrawLine(lo, right, top, right, bottom - 1); // 오른쪽
        }
        g.SmoothingMode = smooth;
    }

    /// <summary>
    /// 모양이 있는 조각 (직소). path 안쪽 가장자리를 depth 두께로: 조각을 (d, d)만큼 옮긴 모양 밖 = 위 · 왼쪽 테두리,
    /// (-d, -d)만큼 옮긴 모양 밖 = 아래 · 오른쪽 테두리. 조각 그림을 만들 때 한 번만 그림 (매번 그리기엔 느림)
    /// </summary>
    public static void DrawPath(Graphics g, GraphicsPath path, float depth, int steps = 6)
    {
        for (int k = 1; k <= steps; k++)
        {
            float d = depth * k / steps;
            int light = Light / steps + 4, shade = Shade / steps + 4;   // 여러 겹이 쌓여 바깥일수록 진함
            Rim(g, path, d, Color.FromArgb(light, Color.White));
            Rim(g, path, -d, Color.FromArgb(shade, Color.Black));
        }
    }

    static void Rim(Graphics g, GraphicsPath path, float d, Color color)
    {
        using var shifted = (GraphicsPath)path.Clone();
        using (var m = new Matrix()) { m.Translate(d, d); shifted.Transform(m); }
        using var rim = new Region(path);
        rim.Exclude(shifted);
        using var brush = new SolidBrush(color);
        g.FillRegion(brush, rim);
    }
}
