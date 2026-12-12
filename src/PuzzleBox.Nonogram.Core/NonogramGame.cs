using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Nonogram;

public enum NonogramMark : byte { None, Filled, Cross }

/// <summary>
/// 노노그램 플레이: 칸 칠하기 · X 표시. 끌기 한 번 = 이동 1회 (실행 취소 단위). 칠한 칸이 정답과 같으면 완성 (X는 무관)
/// </summary>
public sealed class NonogramGame
{
    readonly NonogramMark[] _marks;
    readonly bool[] _solution;
    readonly Stack<(int Cell, NonogramMark Before)[]> _undo = new();
    List<(int Cell, NonogramMark Before)>? _stroke;

    public GridSize Grid { get; }
    public NonogramClues Clues { get; }
    public int Moves { get; private set; }

    public NonogramGame(GridSize grid, bool[] solution)
    {
        Grid = grid;
        _solution = solution;
        _marks = new NonogramMark[grid.Count];
        Clues = new NonogramClues(grid, solution);
    }

    public NonogramMark this[int cell] => _marks[cell];
    public bool IsSolved => Enumerable.Range(0, Grid.Count).All(i => (_marks[i] == NonogramMark.Filled) == _solution[i]);
    public bool CanUndo => _undo.Count > 0;

    public void BeginStroke() => _stroke = new();

    /// <summary>끌기 중 칸 표시 바꾸기</summary>
    public bool Set(int cell, NonogramMark mark)
    {
        if (cell < 0 || cell >= _marks.Length || _marks[cell] == mark) return false;
        _stroke?.Add((cell, _marks[cell]));
        _marks[cell] = mark;
        return true;
    }

    public void EndStroke()
    {
        if (_stroke is { Count: > 0 }) { _undo.Push(_stroke.ToArray()); Moves++; }
        _stroke = null;
    }

    public bool Undo()
    {
        if (!_undo.TryPop(out var changes)) return false;
        foreach (var (cell, before) in Enumerable.Reverse(changes)) _marks[cell] = before;
        Moves++;
        return true;
    }

    /// <summary>줄의 칠한 칸 묶음이 힌트와 같은지 (힌트 숫자를 흐리게 표시)</summary>
    public bool RowDone(int r) => NonogramClues.Runs(Enumerable.Range(0, Grid.Columns).Select(c => _marks[Grid.IndexOf(c, r)] == NonogramMark.Filled)).SequenceEqual(Clues.RowClues[r]);
    public bool ColumnDone(int c) => NonogramClues.Runs(Enumerable.Range(0, Grid.Rows).Select(r => _marks[Grid.IndexOf(c, r)] == NonogramMark.Filled)).SequenceEqual(Clues.ColumnClues[c]);

    /// <summary>Check: 정답 칸 지문 (그림 · 설정이 바뀌어 정답이 달라지면 복원하지 않음)</summary>
    sealed record State(string Marks, int Moves, int Columns = 0, int Rows = 0, int Check = 0);

    public JsonObject ToJson() => ModeData.Write(new State(string.Concat(_marks.Select(m => (char)('0' + (int)m))), Moves, Grid.Columns, Grid.Rows, Fingerprint(_solution)));

    /// <summary>정답 칸 지문 (FNV-1a, 0이 아님)</summary>
    public static int Fingerprint(IReadOnlyList<bool> solution)
    {
        uint h = 2166136261;
        foreach (bool b in solution) h = (h ^ (b ? 1u : 0u)) * 16777619;
        return (int)(h | 1);
    }

    /// <summary>복원. 격자 · 정답 칸이 다르거나 값이 맞지 않으면 null (예전 상태는 지문 · 격자 없이도 복원)</summary>
    public static NonogramGame? FromJson(JsonObject? data, GridSize grid, bool[] solution)
    {
        var s = ModeData.Read<State?>(data, () => null);
        if (s == null || s.Marks == null || s.Marks.Length != grid.Count || s.Marks.Any(ch => ch < '0' || ch > '2')) return null;
        if (s.Columns != 0 && (s.Columns != grid.Columns || s.Rows != grid.Rows)) return null;
        if (s.Check != 0 && s.Check != Fingerprint(solution)) return null;
        var g = new NonogramGame(grid, solution) { Moves = s.Moves };
        for (int i = 0; i < grid.Count; i++) g._marks[i] = (NonogramMark)(s.Marks[i] - '0');
        return g;
    }
}
