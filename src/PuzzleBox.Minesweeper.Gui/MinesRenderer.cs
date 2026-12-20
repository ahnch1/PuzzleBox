using System.Drawing.Drawing2D;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Minesweeper.Gui;

/// <summary>
/// 지뢰찾기 그리기: 덮개(실루엣/원본) 위에 닫힌 칸 음영 · 격자, 연 칸에는 답안 이미지, 숫자 · 깃발 · 터진 지뢰 (네온 아이콘 MinesIcons).
/// 연 칸 영역은 칸 상태가 바뀔 때만 다시 만듦
/// </summary>
public sealed class MinesRenderer : IDisposable
{
    static readonly Color[] NumberColors =
    [
        Color.Empty, Color.FromArgb(52, 152, 219), Color.FromArgb(39, 174, 96), Color.FromArgb(231, 76, 60), Color.FromArgb(142, 68, 173),
        Color.FromArgb(192, 57, 43), Color.FromArgb(22, 160, 133), Color.FromArgb(44, 62, 80), Color.FromArgb(127, 140, 141),
    ];

    readonly ScaledImageCache _answerCache = new();
    readonly float _cw, _ch;
    readonly int _cols, _rows;
    Region? _open, _hidden;
    int _version = -1;

    public MinesRenderer(int columns, int rows, int imageWidth, int imageHeight)
    {
        _cols = columns; _rows = rows;
        _cw = (float)imageWidth / columns;
        _ch = (float)imageHeight / rows;
    }

    public int CellAt(PointF p)
    {
        int c = (int)Math.Floor(p.X / _cw), r = (int)Math.Floor(p.Y / _ch);
        return c < 0 || r < 0 || c >= _cols || r >= _rows ? -1 : r * _cols + c;
    }

    RectangleF CellRect(int cell) => new(cell % _cols * _cw, cell / _cols * _ch, _cw, _ch);

    /// <summary>g.Transform: 이미지 → 화면. done(0~1): 완성 후 전체 답안이 드러나는 정도</summary>
    public void Paint(Graphics g, Size screen, MinesweeperGame game, int version, Bitmap answer, float done, bool showMines)
    {
        if (_version != version) Rebuild(game, version);
        var state = g.Save();
        using var m = g.Transform;
        var screenAnswer = _answerCache.Get(answer, m, screen);

        g.SmoothingMode = SmoothingMode.None;
        using (var shade = new SolidBrush(Color.FromArgb((int)(70 * (1 - done)), 20, 20, 40))) g.FillRegion(shade, _hidden!);
        g.SetClip(_open!, CombineMode.Replace);
        ScaledImageCache.DrawScreen(g, screenAnswer);
        g.ResetClip();
        if (done > 0)
        {
            using var attr = new System.Drawing.Imaging.ImageAttributes();
            attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = done });
            var st = g.Save();
            g.ResetTransform();
            g.DrawImage(screenAnswer, new Rectangle(Point.Empty, screenAnswer.Size), 0, 0, screenAnswer.Width, screenAnswer.Height, GraphicsUnit.Pixel, attr);
            g.Restore(st);
        }

        int alpha = (int)(255 * (1 - done));
        if (alpha > 0)
        {
            float px = _cw * m.Elements[0];   // 화면에서 칸 크기
            using (var grid = new Pen(Color.FromArgb(alpha * 90 / 255, 255, 255, 255), 1 / m.Elements[0]))
            {
                for (int c = 1; c < _cols; c++) g.DrawLine(grid, c * _cw, 0, c * _cw, _rows * _ch);
                for (int r = 1; r < _rows; r++) g.DrawLine(grid, 0, r * _ch, _cols * _cw, r * _ch);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawMarks(g, game, alpha, px, showMines);
        }
        g.Restore(state);
    }

    void DrawMarks(Graphics g, MinesweeperGame game, int alpha, float px, bool showMines)
    {
        using var m = g.Transform;
        float sx = m.Elements[0], sy = m.Elements[3], tx = m.Elements[4], ty = m.Elements[5];
        int icon = (int)(Math.Min(_cw * sx, _ch * sy) * 0.94f);   // 화면에서 아이콘 크기 (칸보다 살짝 작게)
        var view = g.VisibleClipBounds;
        for (int i = 0; i < _cols * _rows; i++)
        {
            var r = CellRect(i);
            if (!r.IntersectsWith(view)) continue;   // 확대해서 화면 밖인 칸
            var state = game[i];
            int kind = state switch
            {
                CellState.Open when game.Count(i) > 0 => game.Count(i),
                CellState.Flag => MinesIcons.Flag,
                CellState.Exploded => MinesIcons.Bomb,
                CellState.Hidden when showMines && game.Field?.Mines[i] == true => MinesIcons.Bomb,
                _ => 0,
            };
            if (kind == 0) continue;
            int a = state == CellState.Hidden ? alpha * 170 / 255 : alpha;   // 진 뒤 보여 주는 지뢰는 옅게
            if (state == CellState.Exploded)
                using (var red = new SolidBrush(Color.FromArgb(alpha * 150 / 255, 231, 76, 60))) g.FillRectangle(red, r);
            var bmp = MinesIcons.Get(kind, icon);
            if (bmp == null) { DrawFallback(g, game, i, r, kind, a, px); continue; }
            var st = g.Save();
            g.ResetTransform();
            var dest = new Rectangle((int)Math.Round(r.X * sx + tx + (r.Width * sx - icon) / 2), (int)Math.Round(r.Y * sy + ty + (r.Height * sy - icon) / 2), icon, icon);
            if (a >= 255) g.DrawImage(bmp, dest);
            else
            {
                using var attr = new System.Drawing.Imaging.ImageAttributes();
                attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = a / 255f });
                g.DrawImage(bmp, dest, 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, attr);
            }
            g.Restore(st);
        }
    }

    /// <summary>아이콘이 너무 작거나 없을 때: 숫자 · 깃발 · 지뢰를 직접 그림</summary>
    void DrawFallback(Graphics g, MinesweeperGame game, int i, RectangleF r, int kind, int alpha, float px)
    {
        float unit = Math.Min(_cw, _ch);
        if (kind == MinesIcons.Flag) { DrawFlag(g, r, unit, alpha); return; }
        if (kind == MinesIcons.Bomb) { DrawMine(g, r, unit, Color.FromArgb(alpha, game[i] == CellState.Exploded ? Color.FromArgb(231, 76, 60) : Color.FromArgb(60, 60, 60))); return; }
        if (px < 9) return;
        using var font = new Font("Segoe UI", Math.Max(6, unit * 0.55f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var plate = new SolidBrush(Color.FromArgb(alpha * 150 / 255, 255, 255, 255));
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.FillEllipse(plate, RectangleF.Inflate(r, -unit * 0.18f, -unit * 0.18f));
        using var b = new SolidBrush(Color.FromArgb(alpha, NumberColors[kind]));
        g.DrawString(kind.ToString(), font, b, r, center);
    }

    static void DrawFlag(Graphics g, RectangleF r, float unit, int alpha)
    {
        float x = r.X + r.Width * 0.38f, top = r.Y + r.Height * 0.2f, bottom = r.Y + r.Height * 0.8f;
        using var pole = new Pen(Color.FromArgb(alpha, 40, 40, 40), unit * 0.07f);
        g.DrawLine(pole, x, top, x, bottom);
        using var cloth = new SolidBrush(Color.FromArgb(alpha, 231, 76, 60));
        g.FillPolygon(cloth, [new PointF(x, top), new PointF(r.X + r.Width * 0.78f, top + r.Height * 0.15f), new PointF(x, top + r.Height * 0.32f)]);
    }

    static void DrawMine(Graphics g, RectangleF r, float unit, Color color)
    {
        var body = RectangleF.Inflate(r, -unit * 0.25f, -unit * 0.25f);
        using var b = new SolidBrush(color);
        g.FillEllipse(b, body);
        using var spike = new Pen(color, unit * 0.06f);
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, len = unit * 0.36f;
        g.DrawLine(spike, cx - len, cy, cx + len, cy);
        g.DrawLine(spike, cx, cy - len, cx, cy + len);
    }

    void Rebuild(MinesweeperGame game, int version)
    {
        _open?.Dispose(); _hidden?.Dispose();
        _open = new Region(); _open.MakeEmpty();
        _hidden = new Region(); _hidden.MakeEmpty();
        for (int i = 0; i < _cols * _rows; i++)
            (game[i] == CellState.Open ? _open : _hidden).Union(CellRect(i));
        _version = version;
    }

    public void Dispose() { _answerCache.Dispose(); _open?.Dispose(); _hidden?.Dispose(); }
}
