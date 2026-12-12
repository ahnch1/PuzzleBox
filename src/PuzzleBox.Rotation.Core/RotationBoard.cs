using System.Text.Json.Nodes;
using PuzzleBox.Core;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Rotation;

/// <summary>
/// 회전 퍼즐 판: 자리마다 (타일 번호, 회전). 두 자리 교환 · 한 자리 회전, 실행 취소.
/// 타일이 정사각형이면 90°, 아니면 180° 단위로 돈다 (Step).
/// 구분되지 않는 타일(같은 Class)은 서로 바뀌어도 정답 (기획서 4.3).
/// 회전 없이(AllowRotate=false) 섞으면 위치만 섞이고 돌릴 수 없음.
/// </summary>
public sealed class RotationBoard
{
    readonly int[] _tile;   // 자리 → 타일 번호
    readonly int[] _turn;   // 자리 → 시계 방향 90° 횟수 (0~3)
    readonly Stack<(bool Swap, int A, int B)> _undo = new();
    int[] _class;
    int[] _sym;             // 타일 → 똑같아 보이는 회전 비트 (bit k: 90°×k 돌려도 같음)

    public GridSize Grid { get; }
    /// <summary>한 번 회전할 때 90° 횟수: 정사각형 타일 1, 직사각형 2</summary>
    public int Step { get; }
    /// <summary>회전 포함: false면 타일이 모두 바로 서 있고 교환만 함</summary>
    public bool AllowRotate { get; }
    public int Moves { get; private set; }
    public bool CanUndo => _undo.Count > 0;

    RotationBoard(GridSize grid, int step, bool allowRotate, int[] tile, int[] turn)
    {
        Grid = grid; Step = step; AllowRotate = allowRotate; _tile = tile; _turn = turn;
        _class = Enumerable.Range(0, grid.Count).ToArray();
        _sym = new int[grid.Count];
    }

    /// <summary>타일이 정사각형인지 (이미지 크기 기준)</summary>
    public static int StepFor(GridSize grid, int imageWidth, int imageHeight) =>
        imageWidth * grid.Rows == imageHeight * grid.Columns ? 1 : 2;

    /// <summary>시드로 섞기: 위치 순열 + 회전(allowRotate일 때). 처음부터 맞은 자리가 너무 많지 않게</summary>
    public static RotationBoard Shuffled(GridSize grid, int step, ulong seed, bool allowRotate = true)
    {
        var rng = new SeededRandom(seed);
        var tile = Enumerable.Range(0, grid.Count).ToArray();
        rng.Shuffle(tile);
        var turn = new int[grid.Count];
        if (allowRotate)
            for (int i = 0; i < turn.Length; i++) turn[i] = rng.Next(4 / step) * step;
        var b = new RotationBoard(grid, step, allowRotate, tile, turn);
        if (allowRotate)
        {   // 섞은 뒤에도 맞은 자리는 회전만 틀어 둠 (완성 상태로 시작하지 않게)
            for (int i = 0; i < grid.Count; i++) if (b.IsCorrect(i)) b._turn[i] = step;
        }
        else
        {   // 회전이 없으면 제자리 타일끼리 차례로 바꿔 둠 (완성 상태로 시작하지 않게)
            var fixedPos = Enumerable.Range(0, grid.Count).Where(b.IsCorrect).ToList();
            if (fixedPos.Count == 1)
            {   // 하나만 제자리: 그 타일이 들어와도 틀린 자리와 바꿈
                int p = fixedPos[0];
                b.DoSwap(p, Enumerable.Range(0, grid.Count).First(q => q != p && b._tile[q] != p));
            }
            else
            {
                for (int i = 0; i + 1 < fixedPos.Count; i += 2) b.DoSwap(fixedPos[i], fixedPos[i + 1]);
                if (fixedPos.Count % 2 == 1) b.DoSwap(fixedPos[^1], fixedPos[0]);
            }
        }
        return b;
    }

    public int TileAt(int pos) => _tile[pos];
    /// <summary>시계 방향 90° 횟수</summary>
    public int TurnAt(int pos) => _turn[pos];

    /// <summary>
    /// 구분되지 않는 타일 (기획서 4.3): classes = 타일 번호 → 묶음 번호 (같은 묶음은 서로 바뀌어도 정답),
    /// symmetry = 타일 번호 → 돌려도 똑같아 보이는 회전 비트 (bit k: 90°×k). null이면 모두 구분됨
    /// </summary>
    public void SetEquivalence(int[]? classes, int[]? symmetry = null)
    {
        if (classes != null && classes.Length != Grid.Count) throw new ArgumentException("타일 수와 다릅니다.", nameof(classes));
        if (symmetry != null && symmetry.Length != Grid.Count) throw new ArgumentException("타일 수와 다릅니다.", nameof(symmetry));
        _class = classes ?? Enumerable.Range(0, Grid.Count).ToArray();
        _sym = symmetry ?? new int[Grid.Count];
    }

    public bool IsCorrect(int pos)
    {
        int t = _tile[pos], turn = _turn[pos];
        return _class[t] == _class[pos] && (turn == 0 || ((_sym[t] >> turn) & 1) != 0);
    }
    public int CorrectCount => Enumerable.Range(0, Grid.Count).Count(IsCorrect);
    public bool IsSolved => CorrectCount == Grid.Count;

    public bool Swap(int a, int b)
    {
        if (a == b || (uint)a >= Grid.Count || (uint)b >= Grid.Count) return false;
        DoSwap(a, b);
        _undo.Push((true, a, b));
        Moves++;
        return true;
    }

    /// <summary>회전: clockwise면 시계 방향으로 Step만큼</summary>
    public bool Rotate(int pos, bool clockwise = true)
    {
        if (!AllowRotate || (uint)pos >= Grid.Count) return false;
        int d = clockwise ? Step : -Step;
        DoRotate(pos, d);
        _undo.Push((false, pos, d));
        Moves++;
        return true;
    }

    public bool Undo()
    {
        if (!_undo.TryPop(out var m)) return false;
        if (m.Swap) DoSwap(m.A, m.B); else DoRotate(m.A, -m.B);
        Moves++;   // 실행 취소도 이동 횟수에 포함
        return true;
    }

    void DoSwap(int a, int b)
    {
        (_tile[a], _tile[b]) = (_tile[b], _tile[a]);
        (_turn[a], _turn[b]) = (_turn[b], _turn[a]);
    }

    void DoRotate(int pos, int d) => _turn[pos] = ((_turn[pos] + d) % 4 + 4) % 4;

    sealed record State(int Columns, int Rows, int Step, int[] Tiles, int[] Turns, int Moves, bool Rotate = true);

    public JsonObject ToJson() => ModeData.Write(new State(Grid.Columns, Grid.Rows, Step, _tile, _turn, Moves, AllowRotate));

    /// <summary>
    /// 진행 상태 복원. 격자 크기 · 회전 포함은 상태에 저장된 값 (퍼즐 파일에는 없음).
    /// stepFor: 격자 → 회전 단위 (이미지 크기로 계산). 값이 잘못되면 null
    /// </summary>
    public static RotationBoard? FromJson(JsonObject? data, Func<GridSize, int> stepFor)
    {
        var s = ModeData.Read<State?>(data, () => null);
        if (s == null || s.Columns < 1 || s.Rows < 1 || s.Tiles == null || s.Turns == null) return null;
        var grid = new GridSize(s.Columns, s.Rows);
        int step = stepFor(grid);
        if (s.Step != step) return null;
        if (s.Tiles.Length != grid.Count || s.Turns.Length != grid.Count) return null;
        if (!s.Tiles.Order().SequenceEqual(Enumerable.Range(0, grid.Count))) return null;
        if (s.Turns.Any(t => t is < 0 or > 3 || t % step != 0 || (!s.Rotate && t != 0))) return null;
        return new RotationBoard(grid, step, s.Rotate, s.Tiles, s.Turns) { Moves = s.Moves };
    }
}
