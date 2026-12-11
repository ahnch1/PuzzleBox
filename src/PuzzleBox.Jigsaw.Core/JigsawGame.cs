using PuzzleBox.Core;
using PuzzleBox.Core.Grid;

namespace PuzzleBox.Jigsaw;

/// <summary>
/// 직소 플레이 (기획서 3.3): 판(그림 크기) 둘레 탁자에 조각을 흩어 놓음. 묶음째 끌기,
/// 놓을 때 이웃 조각과 맞으면 붙고(묶음 합침), 제자리 가까우면 고정. 모두 고정되면 완성.
/// 좌표는 탁자 기준, 조각 위치 = 셀 왼쪽 위
/// </summary>
public sealed partial class JigsawGame
{
    public const double TableMargin = 0.3;   // 판 크기 대비 탁자 여백 (한쪽)
    const int UndoLimit = 50;

    readonly double[] _x, _y;
    readonly int[] _group;
    readonly bool[] _locked;
    readonly List<int> _z;                    // 아래 → 위
    readonly Stack<Snapshot> _undo = new();

    public JigsawCut Cut { get; }
    public ulong Seed { get; }
    public GridSize Grid => Cut.Grid;
    public int Count => Grid.Count;
    public double BoardX { get; }
    public double BoardY { get; }
    public double TableWidth { get; }
    public double TableHeight { get; }
    public int Moves { get; private set; }
    public double SnapDistance => Math.Min(Cut.CellWidth, Cut.CellHeight) * 0.22;

    JigsawGame(GridSize grid, int imageWidth, int imageHeight, ulong seed)
    {
        Seed = seed;
        Cut = new JigsawCut(grid, imageWidth, imageHeight, seed);
        BoardX = imageWidth * TableMargin;
        BoardY = imageHeight * TableMargin;
        TableWidth = imageWidth * (1 + 2 * TableMargin);
        TableHeight = imageHeight * (1 + 2 * TableMargin);
        _x = new double[Count]; _y = new double[Count];
        _group = Enumerable.Range(0, Count).ToArray();
        _locked = new bool[Count];
        _z = Enumerable.Range(0, Count).ToList();
    }

    /// <summary>새 게임: 조각을 탁자 위에 흩어 놓음 (판 바깥 띠 우선)</summary>
    public static JigsawGame New(GridSize grid, int imageWidth, int imageHeight, ulong seed)
    {
        var g = new JigsawGame(grid, imageWidth, imageHeight, seed);
        var rng = new SeededRandom(seed ^ 0x5EED5EEDUL);
        double maxX = g.TableWidth - g.Cut.CellWidth, maxY = g.TableHeight - g.Cut.CellHeight;
        for (int i = 0; i < g.Count; i++)
        {
            g._x[i] = rng.Next(10000) / 10000.0 * maxX;
            g._y[i] = rng.Next(10000) / 10000.0 * maxY;
        }
        rng.Shuffle(g._z);
        return g;
    }

    public (double X, double Y) Position(int piece) => (_x[piece], _y[piece]);
    public (double X, double Y) Target(int piece) { var h = Cut.Home(piece); return (BoardX + h.X, BoardY + h.Y); }
    public bool IsLocked(int piece) => _locked[piece];
    public IReadOnlyList<int> ZOrder => _z;
    public IEnumerable<int> GroupOf(int piece) { int g = _group[piece]; return Enumerable.Range(0, Count).Where(i => _group[i] == g); }
    public int LockedCount => _locked.Count(l => l);
    public bool IsSolved => _locked.All(l => l);
    public bool CanUndo => _undo.Count > 0;

    /// <summary>끌기 시작: 고정된 조각은 못 움직임. 묶음을 맨 위로</summary>
    public bool BeginMove(int piece)
    {
        if (piece < 0 || _locked[piece]) return false;
        _undo.Push(Take());
        while (_undo.Count > UndoLimit) TrimUndo();
        var group = GroupOf(piece).ToHashSet();
        _z.RemoveAll(group.Contains);
        _z.AddRange(group);
        return true;
    }

    /// <summary>묶음 이동 (탁자 밖으로 다 나가지 않게)</summary>
    public void MoveGroup(int piece, double dx, double dy)
    {
        var group = GroupOf(piece).ToList();
        double minX = group.Min(i => _x[i]) + dx, maxX = group.Max(i => _x[i]) + Cut.CellWidth + dx;
        double minY = group.Min(i => _y[i]) + dy, maxY = group.Max(i => _y[i]) + Cut.CellHeight + dy;
        double keep = Math.Min(Cut.CellWidth, Cut.CellHeight) * 0.5;
        if (maxX < keep) dx += keep - maxX; if (minX > TableWidth - keep) dx -= minX - (TableWidth - keep);
        if (maxY < keep) dy += keep - maxY; if (minY > TableHeight - keep) dy -= minY - (TableHeight - keep);
        foreach (int i in group) { _x[i] += dx; _y[i] += dy; }
    }

    /// <summary>놓기: 이웃과 붙이고 제자리면 고정. 움직였으면 이동 1회. 붙거나 고정되면 true</summary>
    public bool Drop(int piece)
    {
        bool moved = _undo.TryPeek(out var before) && !before.SamePositions(_x, _y);
        if (!moved) { if (_undo.Count > 0) _undo.Pop(); return false; }
        Moves++;
        bool joined = false;
        while (TryJoin(piece)) joined = true;
        if (!_locked[piece])
        {
            var (tx, ty) = Target(piece);
            if (Math.Abs(_x[piece] - tx) < SnapDistance && Math.Abs(_y[piece] - ty) < SnapDistance)
            {
                MoveGroup(piece, tx - _x[piece], ty - _y[piece]);
                LockGroup(piece);
                joined = true;
            }
        }
        if (_locked[piece])   // 고정된 묶음은 맨 아래로
        {
            var group = GroupOf(piece).ToHashSet();
            _z.RemoveAll(group.Contains);
            _z.InsertRange(0, group);
        }
        return joined;
    }

    /// <summary>묶음의 어느 조각이 이웃 조각과 맞는 자리면 그 이웃 쪽으로 맞춰 합침</summary>
    bool TryJoin(int piece)
    {
        int g = _group[piece];
        foreach (int p in GroupOf(piece).ToList())
        {
            var (pc, pr) = Grid.CellOf(p);
            foreach (var (dc, dr) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int qc = pc + dc, qr = pr + dr;
                if (qc < 0 || qr < 0 || qc >= Grid.Columns || qr >= Grid.Rows) continue;
                int q = Grid.IndexOf(qc, qr);
                if (_group[q] == g) continue;
                double ex = _x[q] - dc * Cut.CellWidth, ey = _y[q] - dr * Cut.CellHeight;   // p가 있어야 할 자리
                if (Math.Abs(_x[p] - ex) >= SnapDistance || Math.Abs(_y[p] - ey) >= SnapDistance) continue;
                MoveGroup(piece, ex - _x[p], ey - _y[p]);
                bool locked = _locked[q];
                int other = _group[q];
                for (int i = 0; i < Count; i++) if (_group[i] == other) _group[i] = g;
                if (locked) LockGroup(piece);
                return true;
            }
        }
        return false;
    }

    void LockGroup(int piece)
    {
        foreach (int i in GroupOf(piece)) { _locked[i] = true; (_x[i], _y[i]) = Target(i); }
    }

    public bool Undo()
    {
        if (!_undo.TryPop(out var s)) return false;
        Restore(s);
        Moves++;
        return true;
    }
}
