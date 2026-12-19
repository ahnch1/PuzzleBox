using System.Text.Json.Nodes;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.LinkPix;

/// <summary>
/// Link-a-Pix 플레이: 같은 숫자 · 같은 색 두 칸을 그 숫자만큼의 칸으로 이음 (1은 한 칸).
/// 경로는 가로 · 세로, 다른 경로나 숫자 칸 · 빈 배경 칸을 지나지 않음. 숫자 칸이 모두 이어지면 완성
/// (경로 길이 합 = 블럭 칸 수이므로 그때 블럭 칸이 모두 덮임)
/// </summary>
public sealed class LinkPixGame
{
    readonly List<int[]> _links = new();
    readonly int[] _owner;
    readonly int[] _answer;   // 칸 → 정답 경로 번호 (빈 칸 -1)
    readonly Stack<(bool Added, int[][] Paths)> _undo = new();   // 한 번에 여러 연결 (1 모두 잇기)

    public LinkPixPuzzle Puzzle { get; }
    public int Moves { get; private set; }
    public IReadOnlyList<int[]> Links => _links;

    public LinkPixGame(LinkPixPuzzle puzzle)
    {
        Puzzle = puzzle;
        _owner = Enumerable.Repeat(-1, puzzle.Grid.Count).ToArray();
        _answer = Enumerable.Repeat(-1, puzzle.Grid.Count).ToArray();
        for (int i = 0; i < puzzle.Paths.Count; i++) foreach (int c in puzzle.Paths[i]) _answer[c] = i;
    }

    /// <summary>연결이 정답 경로와 같은 칸들인지 (방향 무관)</summary>
    public bool IsCorrect(IReadOnlyList<int> link)
    {
        if (link.Count == 0) return false;
        int p = _answer[link[0]];
        return p >= 0 && Puzzle.Paths[p].Length == link.Count && link.All(c => _answer[c] == p);
    }

    /// <summary>아직 안 이은 1 칸이 있는지</summary>
    public bool HasOpenOnes => Puzzle.Clues.Any(kv => kv.Value.Number == 1 && _owner[kv.Key] < 0);

    /// <summary>안 이은 1 칸을 모두 이음 (실행 취소 한 번에 되돌림). 이은 수</summary>
    public int LinkAllOnes()
    {
        var ones = Puzzle.Clues.Where(kv => kv.Value.Number == 1 && _owner[kv.Key] < 0).Select(kv => new[] { kv.Key }).ToArray();
        if (ones.Length == 0) return 0;
        foreach (var path in ones) _links.Add(path);
        Reindex();
        _undo.Push((true, ones));
        Moves++;
        return ones.Length;
    }

    /// <summary>칸을 차지한 연결 번호 (없으면 -1)</summary>
    public int OwnerOf(int cell) => _owner[cell];
    public bool IsClue(int cell) => Puzzle.Clues.ContainsKey(cell);
    public int LinkedClues => Puzzle.Clues.Keys.Count(c => _owner[c] >= 0);
    public bool IsSolved => Puzzle.Clues.Keys.All(c => _owner[c] >= 0);
    public bool CanUndo => _undo.Count > 0;

    /// <summary>그리는 중인 경로가 다음 칸으로 갈 수 있는지 (아직 안 이은 블럭 칸, 또는 같은 숫자 · 색의 끝 칸)</summary>
    public bool CanStep(IReadOnlyList<int> path, int next)
    {
        if (path.Count == 0 || path.Contains(next) || _owner[next] >= 0 || Puzzle.IsEmpty(next) || !Puzzle.Adjacent(path[^1], next)) return false;
        var start = Puzzle.Clues[path[0]];
        if (path.Count >= start.Number) return false;
        if (Puzzle.Clues.TryGetValue(next, out var end)) return end == start && path.Count + 1 == start.Number;
        return true;
    }

    /// <summary>완성된 경로인지 (양 끝이 같은 숫자 · 색, 길이 = 숫자)</summary>
    public bool IsComplete(IReadOnlyList<int> path)
    {
        if (path.Count == 0 || !Puzzle.Clues.TryGetValue(path[0], out var a)) return false;
        if (a.Number == 1) return path.Count == 1;
        return path.Count == a.Number && path[^1] != path[0] && Puzzle.Clues.TryGetValue(path[^1], out var b) && a == b;
    }

    public bool AddLink(IReadOnlyList<int> path)
    {
        if (!IsComplete(path) || path.Any(c => _owner[c] >= 0 || Puzzle.IsEmpty(c))) return false;
        Add(path.ToArray());
        _undo.Push((true, [path.ToArray()]));
        Moves++;
        return true;
    }

    /// <summary>칸이 속한 연결 지우기</summary>
    public bool RemoveAt(int cell)
    {
        int i = _owner[cell];
        if (i < 0) return false;
        var path = _links[i];
        Remove(i);
        _undo.Push((false, [path]));
        Moves++;
        return true;
    }

    void Add(int[] path) { _links.Add(path); Reindex(); }
    void Remove(int i) { _links.RemoveAt(i); Reindex(); }

    void Reindex()
    {
        Array.Fill(_owner, -1);
        for (int i = 0; i < _links.Count; i++) foreach (int c in _links[i]) _owner[c] = i;
    }

    public bool Undo()
    {
        if (!_undo.TryPop(out var op)) return false;
        foreach (var path in op.Paths)
            if (op.Added) _links.RemoveAt(_links.FindIndex(l => l.SequenceEqual(path)));
            else _links.Add(path);
        Reindex();
        Moves++;
        return true;
    }

    /// <summary>진행 상태. Blocks: 블럭 칸 수 (0 = 예전 파일, 검사 안 함)</summary>
    sealed record State(List<int[]> Links, int Moves, int Columns = 0, int Rows = 0, int Blocks = 0);

    public JsonObject ToJson() => ModeData.Write(new State(_links.ToList(), Moves, Puzzle.Grid.Columns, Puzzle.Grid.Rows, Puzzle.BlockCount));

    /// <summary>
    /// 복원. 격자 크기 · 블럭 칸 수가 다르거나, 이 퍼즐에 맞지 않는 연결(빈 칸을 지나는 연결 포함)이 있으면 null
    /// (다른 설정 · 시드로 만든 판)
    /// </summary>
    public static LinkPixGame? FromJson(JsonObject? data, LinkPixPuzzle puzzle)
    {
        var s = ModeData.Read<State?>(data, () => null);
        if (s?.Links == null) return null;
        if (s.Columns != 0 && (s.Columns != puzzle.Grid.Columns || s.Rows != puzzle.Grid.Rows)) return null;
        if (s.Blocks != 0 && s.Blocks != puzzle.BlockCount) return null;
        var g = new LinkPixGame(puzzle);
        foreach (var l in s.Links)
        {
            if (l == null || !l.All(c => c >= 0 && c < puzzle.Grid.Count) || !g.IsComplete(l) || l.Any(c => g._owner[c] >= 0 || puzzle.IsEmpty(c))
                || !l.Zip(l.Skip(1)).All(p => puzzle.Adjacent(p.First, p.Second)))
                return null;
            g.Add(l);
        }
        g.Moves = s.Moves;
        return g;
    }
}
