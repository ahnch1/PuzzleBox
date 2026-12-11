using PuzzleBox.Core;
using PuzzleBox.Core.Grid;

namespace PuzzleBox.Jigsaw;

/// <summary>
/// 조각 모양 (UI 무관): 안쪽 경계마다 볼록 방향과 흔들림을 시드로 정하고, 조각 외곽선을 3차 베지어 점열로 만듦.
/// 점열 = 시작점 + (조절점, 조절점, 끝점) × n, 시계 방향, 이미지 좌표
/// </summary>
public sealed class JigsawCut
{
    // 단위 경계 (0,0)→(1,0), +y로 볼록한 탭 (6개 베지어)
    static readonly (double X, double Y)[] Template =
    [
        (0, 0),
        (0.12, 0), (0.30, 0), (0.38, 0),
        (0.42, 0.06), (0.30, 0.10), (0.32, 0.18),
        (0.34, 0.26), (0.42, 0.28), (0.50, 0.28),
        (0.58, 0.28), (0.66, 0.26), (0.68, 0.18),
        (0.70, 0.10), (0.58, 0.06), (0.62, 0),
        (0.70, 0), (0.88, 0), (1, 0),
    ];

    readonly sbyte[] _h, _v;              // 가로 경계(r와 r+1 사이) +1: 아래로 볼록 / 세로 경계(c와 c+1 사이) +1: 오른쪽으로 볼록
    readonly double[] _hShift, _vShift, _hSize, _vSize;

    public GridSize Grid { get; }
    public double CellWidth { get; }
    public double CellHeight { get; }
    /// <summary>탭이 셀 밖으로 나오는 최대 길이</summary>
    public double Margin => Math.Min(CellWidth, CellHeight) * 0.28 * 1.12;

    public JigsawCut(GridSize grid, int imageWidth, int imageHeight, ulong seed)
    {
        Grid = grid;
        CellWidth = (double)imageWidth / grid.Columns;
        CellHeight = (double)imageHeight / grid.Rows;
        var rng = new SeededRandom(seed);
        int hn = grid.Columns * (grid.Rows - 1), vn = (grid.Columns - 1) * grid.Rows;
        _h = new sbyte[hn]; _hShift = new double[hn]; _hSize = new double[hn];
        _v = new sbyte[vn]; _vShift = new double[vn]; _vSize = new double[vn];
        for (int i = 0; i < hn; i++) { _h[i] = (sbyte)(rng.Next(2) == 0 ? 1 : -1); _hShift[i] = (rng.Next(1000) / 1000.0 - 0.5) * 0.12; _hSize[i] = 0.9 + rng.Next(1000) / 1000.0 * 0.22; }
        for (int i = 0; i < vn; i++) { _v[i] = (sbyte)(rng.Next(2) == 0 ? 1 : -1); _vShift[i] = (rng.Next(1000) / 1000.0 - 0.5) * 0.12; _vSize[i] = 0.9 + rng.Next(1000) / 1000.0 * 0.22; }
    }

    /// <summary>조각이 원래 자리에 있을 때의 셀 왼쪽 위 (이미지 좌표)</summary>
    public (double X, double Y) Home(int piece)
    {
        var (c, r) = Grid.CellOf(piece);
        return (c * CellWidth, r * CellHeight);
    }

    /// <summary>조각 외곽선 (셀 왼쪽 위 기준 좌표). 시계 방향: 위 → 오른쪽 → 아래 → 왼쪽</summary>
    public List<(double X, double Y)> Outline(int piece)
    {
        var (c, r) = Grid.CellOf(piece);
        double w = CellWidth, h = CellHeight, unit = Math.Min(w, h);
        var pts = new List<(double X, double Y)>();

        // 위: 왼→오, 가로 경계 r-1 (볼록 +1 = 아래 = 이 조각 안쪽)
        Add(pts, r == 0 ? null : Edge(_h, _hShift, _hSize, (r - 1) * Grid.Columns + c), (0, 0), (w, 0), (0, 1), unit, false);
        // 오른쪽: 위→아래, 세로 경계 c (볼록 +1 = 오른쪽 = 바깥)
        Add(pts, c == Grid.Columns - 1 ? null : Edge(_v, _vShift, _vSize, r * (Grid.Columns - 1) + c), (w, 0), (w, h), (1, 0), unit, false);
        // 아래: 오→왼 (왼→오로 만들고 뒤집음), 가로 경계 r
        Add(pts, r == Grid.Rows - 1 ? null : Edge(_h, _hShift, _hSize, r * Grid.Columns + c), (0, h), (w, h), (0, 1), unit, true);
        // 왼쪽: 아래→위, 세로 경계 c-1
        Add(pts, c == 0 ? null : Edge(_v, _vShift, _vSize, r * (Grid.Columns - 1) + c - 1), (0, 0), (0, h), (1, 0), unit, true);
        return pts;
    }

    static (int Sign, double Shift, double Size)? Edge(sbyte[] sign, double[] shift, double[] size, int i) => (sign[i], shift[i], size[i]);

    /// <summary>from→to 경계 점을 더함. across: 볼록 +1 방향 단위 벡터. reverse면 to→from 순서로</summary>
    static void Add(List<(double X, double Y)> pts, (int Sign, double Shift, double Size)? edge,
        (double X, double Y) from, (double X, double Y) to, (double X, double Y) across, double unit, bool reverse)
    {
        var edgePts = new List<(double X, double Y)>();
        if (edge == null)
        {
            for (int i = 0; i <= 3; i++) edgePts.Add((from.X + (to.X - from.X) * i / 3, from.Y + (to.Y - from.Y) * i / 3));
        }
        else
        {
            var (sign, shift, size) = edge.Value;
            foreach (var (tx, ty) in Template)
            {
                double along = tx is 0 or 1 ? tx : Math.Clamp(tx + shift, 0.02, 0.98);
                double off = ty * unit * size * sign;
                edgePts.Add((from.X + (to.X - from.X) * along + across.X * off, from.Y + (to.Y - from.Y) * along + across.Y * off));
            }
        }
        if (reverse) edgePts.Reverse();
        pts.AddRange(pts.Count == 0 ? edgePts : edgePts.Skip(1));
    }
}
