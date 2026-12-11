using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Picross;

public enum PicrossMark : byte { None, Filled, Cross }

/// <summary>
/// 피크로스 플레이: 칸 칠하기 · X 표시. 끌기 한 번 = 이동 1회 (실행 취소 단위). 칠한 칸이 정답과 같으면 완성 (X는 무관)
/// </summary>
public sealed class PicrossGame
{
    readonly PicrossMark[] _marks;
    readonly bool[] _solution;
    readonly Stack<(int Cell, PicrossMark Before)[]> _undo = new();
    List<(int Cell, PicrossMark Before)>? _stroke;

    public GridSize Grid { get; }
    public PicrossClues Clues { get; }
    public int Moves { get; private set; }

    public PicrossGame(GridSize grid, bool[] solution)
    {
        Grid = grid;
        _solution = solution;
        _marks = new PicrossMark[grid.Count];
        Clues = new PicrossClues(grid, solution);
    }

    public PicrossMark this[int cell] => _marks[cell];
    public bool IsSolved => Enumerable.Range(0, Grid.Count).All(i => (_marks[i] == PicrossMark.Filled) == _solution[i]);
    public bool CanUndo => _undo.Count > 0;

    public void BeginStroke() => _stroke = new();

    /// <summary>끌기 중 칸 표시 바꾸기</summary>
    public bool Set(int cell, PicrossMark mark)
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
    public bool RowDone(int r) => PicrossClues.Runs(Enumerable.Range(0, Grid.Columns).Select(c => _marks[Grid.IndexOf(c, r)] == PicrossMark.Filled)).SequenceEqual(Clues.RowClues[r]);
    public bool ColumnDone(int c) => PicrossClues.Runs(Enumerable.Range(0, Grid.Rows).Select(r => _marks[Grid.IndexOf(c, r)] == PicrossMark.Filled)).SequenceEqual(Clues.ColumnClues[c]);

    sealed record State(string Marks, int Moves);

    public JsonObject ToJson() => ModeData.Write(new State(string.Concat(_marks.Select(m => (char)('0' + (int)m))), Moves));

    public static PicrossGame? FromJson(JsonObject? data, GridSize grid, bool[] solution)
    {
        var s = ModeData.Read<State?>(data, () => null);
        if (s == null || s.Marks.Length != grid.Count || s.Marks.Any(ch => ch < '0' || ch > '2')) return null;
        var g = new PicrossGame(grid, solution) { Moves = s.Moves };
        for (int i = 0; i < grid.Count; i++) g._marks[i] = (PicrossMark)(s.Marks[i] - '0');
        return g;
    }
}
