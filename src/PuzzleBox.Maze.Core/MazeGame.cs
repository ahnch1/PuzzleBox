using System.Text.Json.Nodes;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Maze;

/// <summary>
/// 미로 플레이: 출발점부터 이어진 경로. 끌기 한 번 = 이동 1회 (실행 취소 단위).
/// 경로 위 칸으로 되돌아가면 그 뒤는 지워짐. 끝 칸이 도착점이면 완성.
/// </summary>
public sealed class MazeGame
{
    readonly List<int> _path;
    readonly Stack<int[]> _undo = new();
    int[]? _strokeStart;
    int _anchor = -1;   // 끌기를 시작한 경로 칸 (움직이기 전에는 자르지 않음: 누르기만 해서는 안 지워짐)

    public MazeGrid Grid { get; }
    public ulong Seed { get; }
    public int Moves { get; private set; }
    public IReadOnlyList<int> Path => _path;
    public int End => _path[^1];
    public bool IsSolved => End == Grid.Goal;
    public bool CanUndo => _undo.Count > 0;

    /// <param name="shape">그림 모양 칸 마스크 (실루엣 모양 안에만일 때, 플레이할 때 그림에서 만듦). null이면 전체</param>
    public MazeGame(MazeOptions options, ulong seed, bool[]? shape = null)
    {
        Seed = seed;
        Grid = MazeGrid.Generate(options.Columns, options.Rows, options.ActiveCells(shape), seed);
        _path = [Grid.Start];
    }

    public bool Contains(int cell) => _path.Contains(cell);

    /// <summary>끌기 시작: 경로 위 칸에서만. 다른 칸으로 움직이면 그 칸 뒤는 지우고 이어 그림</summary>
    public bool BeginStroke(int cell)
    {
        if (!_path.Contains(cell)) return false;
        _strokeStart = _path.ToArray();
        _anchor = cell;
        return true;
    }

    /// <summary>끌기 중 칸에 닿음. 바뀌었으면 true</summary>
    public bool DragTo(int cell)
    {
        if (cell < 0 || cell == _anchor) return false;
        bool cut = false;
        if (_anchor >= 0)
        {
            int a = _path.IndexOf(_anchor);
            cut = a < _path.Count - 1;
            if (cut) _path.RemoveRange(a + 1, _path.Count - a - 1);
            _anchor = -1;
        }
        if (cell == End) return cut;
        int i = _path.IndexOf(cell);
        if (i >= 0) { _path.RemoveRange(i + 1, _path.Count - i - 1); return true; }   // 되돌아가면 지움
        if (Grid.Connected(End, cell)) { _path.Add(cell); return true; }
        // 같은 줄이면 막히기 전까지 곧장 이동 (빠르게 끌었을 때)
        int ec = End % Grid.Columns, er = End / Grid.Columns, tc = cell % Grid.Columns, tr = cell / Grid.Columns;
        if (ec != tc && er != tr) return false;
        int step = ec != tc ? Math.Sign(tc - ec) : Math.Sign(tr - er) * Grid.Columns;
        bool changed = false;
        while (End != cell && Grid.Connected(End, End + step) && !_path.Contains(End + step)) { _path.Add(End + step); changed = true; }
        return changed || cut;
    }

    /// <summary>끌기 끝: 바뀌었으면 이동 1회, 실행 취소에 기록</summary>
    public void EndStroke()
    {
        _anchor = -1;
        if (_strokeStart == null) return;
        if (!_strokeStart.SequenceEqual(_path)) { _undo.Push(_strokeStart); Moves++; }
        _strokeStart = null;
    }

    public bool Undo()
    {
        if (!_undo.TryPop(out var prev)) return false;
        _path.Clear(); _path.AddRange(prev);
        Moves++;
        return true;
    }

    sealed record State(ulong Seed, List<int> Path, int Moves);

    public JsonObject ToJson() => ModeData.Write(new State(Seed, _path.ToList(), Moves));

    /// <summary>복원. 시드가 다르거나 경로가 이어지지 않으면 null (설정 · 그림이 바뀐 경우)</summary>
    public static MazeGame? FromJson(JsonObject? data, MazeOptions options, ulong seed, bool[]? shape = null)
    {
        var s = ModeData.Read<State?>(data, () => null);
        if (s == null || s.Path == null || s.Path.Count == 0 || s.Seed != seed) return null;
        var g = new MazeGame(options, seed, shape);
        if (s.Path.Any(c => !g.Grid.IsActive(c))) return null;
        if (s.Path[0] != g.Grid.Start) return null;
        for (int i = 1; i < s.Path.Count; i++) if (!g.Grid.Connected(s.Path[i - 1], s.Path[i])) return null;
        g._path.Clear(); g._path.AddRange(s.Path);
        g.Moves = s.Moves;
        return g;
    }

    /// <summary>정답 경로 (출발 → 도착)</summary>
    public List<int> Solution()
    {
        var dist = Grid.Distances(Grid.Goal);
        var path = new List<int> { Grid.Start };
        while (path[^1] != Grid.Goal)
        {
            int c = path[^1];
            foreach (var d in new[] { MazeGrid.N, MazeGrid.E, MazeGrid.S, MazeGrid.W })
                if (Grid.IsOpen(c, d) && dist[Grid.Neighbor(c, d)] == dist[c] - 1) { path.Add(Grid.Neighbor(c, d)); break; }
        }
        return path;
    }
}
