using System.Text.Json.Nodes;
using PuzzleBox.Core;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Sliding;

/// <summary>
/// 슬라이딩 퍼즐 판: 자리 → 타일 번호, 마지막 번호(Count-1)가 빈칸 (정답 상태에서 오른쪽 아래).
/// 빈칸과 같은 줄의 타일을 누르면 그 사이 타일이 한꺼번에 밀림 (태블릿 조작).
/// 섞기는 정답 상태에서 합법적인 이동만 하므로 항상 풀 수 있음 (기획서 3.2).
/// </summary>
public sealed class SlidingBoard
{
    readonly int[] _tile;
    readonly Stack<int> _undo = new();   // 이동 전 빈칸 자리

    public GridSize Grid { get; }
    public int Blank { get; private set; }
    public int BlankTile => Grid.Count - 1;
    public int Moves { get; private set; }
    public bool CanUndo => _undo.Count > 0;

    SlidingBoard(GridSize grid, int[] tile)
    {
        Grid = grid; _tile = tile;
        Blank = Array.IndexOf(tile, grid.Count - 1);
    }

    public static SlidingBoard Solved(GridSize grid) => new(grid, Enumerable.Range(0, grid.Count).ToArray());

    /// <summary>시드로 섞기: 빈칸을 무작위로 (바로 되돌아가지 않게) 충분히 움직임</summary>
    public static SlidingBoard Shuffled(GridSize grid, ulong seed)
    {
        var b = Solved(grid);
        var rng = new SeededRandom(seed);
        int steps = grid.Count * 40, prev = -1;
        var options = new List<int>(4);
        for (int i = 0; i < steps || b.IsSolved || b.CorrectCount > grid.Count / 3; i++)
        {
            options.Clear();
            foreach (int n in b.Neighbors(b.Blank)) if (n != prev) options.Add(n);
            int next = options[rng.Next(options.Count)];
            prev = b.Blank;
            b.Slide(next);
            if (i > steps * 4) break;   // 아주 작은 판에서 무한 반복 방지
        }
        return b;
    }

    public int TileAt(int pos) => _tile[pos];
    public bool IsBlank(int pos) => pos == Blank;
    public bool IsCorrect(int pos) => _tile[pos] == pos;
    public int CorrectCount => Enumerable.Range(0, Grid.Count).Count(p => p != Blank && IsCorrect(p));
    public bool IsSolved => Enumerable.Range(0, Grid.Count).All(IsCorrect);

    /// <summary>빈칸과 같은 행 · 열에 있는 타일인지</summary>
    public bool CanMove(int pos)
    {
        if ((uint)pos >= Grid.Count || pos == Blank) return false;
        var (c, r) = Grid.CellOf(pos);
        var (bc, br) = Grid.CellOf(Blank);
        return c == bc || r == br;
    }

    /// <summary>pos 쪽으로 빈칸을 옮김 (사이 타일이 모두 밀림). 이동 1회로 셈</summary>
    public bool Move(int pos)
    {
        if (!CanMove(pos)) return false;
        _undo.Push(Blank);
        Slide(pos);
        Moves++;
        return true;
    }

    public bool Undo()
    {
        if (!_undo.TryPop(out int prevBlank)) return false;
        Slide(prevBlank);
        Moves++;
        return true;
    }

    void Slide(int pos)
    {
        var (c, r) = Grid.CellOf(pos);
        var (bc, br) = Grid.CellOf(Blank);
        int dc = Math.Sign(c - bc), dr = Math.Sign(r - br);
        while (Blank != pos)
        {
            var (x, y) = Grid.CellOf(Blank);
            int next = Grid.IndexOf(x + dc, y + dr);
            _tile[Blank] = _tile[next];
            _tile[next] = BlankTile;
            Blank = next;
        }
    }

    IEnumerable<int> Neighbors(int pos)
    {
        var (c, r) = Grid.CellOf(pos);
        if (c > 0) yield return pos - 1;
        if (c < Grid.Columns - 1) yield return pos + 1;
        if (r > 0) yield return pos - Grid.Columns;
        if (r < Grid.Rows - 1) yield return pos + Grid.Columns;
    }

    /// <summary>
    /// 순열 패리티 검사: 빈칸을 정답 자리로 옮겼을 때 순열이 짝수면 풀 수 있음.
    /// (빈칸 한 칸 이동 = 전치 1회, 빈칸 이동 거리의 짝홀과 순열 짝홀이 같아야 함)
    /// </summary>
    public static bool IsSolvable(IReadOnlyList<int> tiles, GridSize grid)
    {
        int n = grid.Count, blank = -1, inversions = 0;
        for (int i = 0; i < n; i++)
        {
            if (tiles[i] == n - 1) { blank = i; continue; }
            for (int j = i + 1; j < n; j++) if (tiles[j] != n - 1 && tiles[j] < tiles[i]) inversions++;
        }
        var (bc, br) = grid.CellOf(blank);
        int distance = (grid.Columns - 1 - bc) + (grid.Rows - 1 - br);
        // 빈칸을 뺀 순열의 반전 수 + 빈칸이 정답 자리에서 떨어진 거리(빈칸 자리 반전 기여) 짝홀 비교
        int blankInversions = n - 1 - blank;   // 빈칸(최대값)이 자기 뒤의 모든 타일과 이루는 반전
        return (inversions + blankInversions + distance) % 2 == 0;
    }

    sealed record State(int Columns, int Rows, int[] Tiles, int Moves);

    public JsonObject ToJson() => ModeData.Write(new State(Grid.Columns, Grid.Rows, _tile, Moves));

    /// <summary>진행 상태 복원. 격자 크기는 상태에 저장된 값 (퍼즐 파일에는 없음). 값이 잘못되면 null</summary>
    public static SlidingBoard? FromJson(JsonObject? data)
    {
        var s = ModeData.Read<State?>(data, () => null);
        if (s == null || s.Columns < 2 || s.Rows < 2 || s.Tiles == null) return null;
        var grid = new GridSize(s.Columns, s.Rows);
        if (s.Tiles.Length != grid.Count) return null;
        if (!s.Tiles.Order().SequenceEqual(Enumerable.Range(0, grid.Count))) return null;
        if (!IsSolvable(s.Tiles, grid)) return null;
        return new SlidingBoard(grid, (int[])s.Tiles.Clone()) { Moves = s.Moves };
    }
}
