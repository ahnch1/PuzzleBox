using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Minesweeper;

public enum CellState : byte { Hidden, Open, Flag, Exploded }

/// <summary>
/// 지뢰찾기 플레이: 첫 칸을 열 때 배치 생성(첫 칸 안전), 0이면 둘레 자동 열기, 연 숫자를 누르면 깃발 수가 맞을 때 둘레 열기.
/// 지뢰를 밟으면 목숨 1 차감, 연 칸은 유지. 지뢰 아닌 칸을 모두 열면 완성
/// </summary>
public sealed class MinesweeperGame
{
    readonly CellState[] _cells;
    readonly bool[]? _shape;
    MineField? _field;

    public MinesweeperOptions Options { get; }
    public ulong Seed { get; }
    public int FirstCell { get; private set; } = -1;
    public int LivesLeft { get; private set; }
    public int Moves { get; private set; }
    public GridSize Grid => Options.Grid;
    public MineField? Field => _field;

    /// <param name="shape">그림 모양 칸 마스크 (모양 안 · 밖 배치일 때. 저장하지 않고 그림에서 다시 만듦)</param>
    public MinesweeperGame(MinesweeperOptions options, ulong seed, bool[]? shape = null)
    {
        Options = options;
        Seed = seed;
        _shape = shape;
        LivesLeft = options.Lives;
        _cells = new CellState[options.Grid.Count];
    }

    public CellState this[int cell] => _cells[cell];
    public int Count(int cell) => _field?.Counts[cell] ?? 0;
    public bool IsLost => LivesLeft <= 0;
    public int SafeLeft => _field == null ? Grid.Count - Options.Mines : Enumerable.Range(0, Grid.Count).Count(i => !_field.Mines[i] && _cells[i] != CellState.Open);
    public bool IsSolved => _field != null && SafeLeft == 0;
    public int Flags => _cells.Count(c => c == CellState.Flag);
    public int MineCount => _field?.Mines.Count(m => m) ?? Options.Mines;

    public enum Result { None, Opened, Exploded }

    /// <summary>칸 열기 (깃발 칸은 안 열림). 연 숫자 칸이면 둘레 열기</summary>
    public Result Open(int cell)
    {
        if (IsLost || IsSolved || cell < 0 || cell >= _cells.Length) return Result.None;
        if (_field == null) { FirstCell = cell; _field = MineField.Generate(Options, Seed, cell, _shape); }
        Result result;
        if (_cells[cell] == CellState.Open) result = Chord(cell);
        else if (_cells[cell] != CellState.Hidden) return Result.None;
        else result = Reveal(cell);
        if (result != Result.None) Moves++;
        return result;
    }

    Result Reveal(int cell)
    {
        if (_field!.Mines[cell]) { _cells[cell] = CellState.Exploded; LivesLeft--; return Result.Exploded; }
        var stack = new Stack<int>();
        stack.Push(cell);
        while (stack.Count > 0)
        {
            int c = stack.Pop();
            if (_cells[c] != CellState.Hidden) continue;
            _cells[c] = CellState.Open;
            if (_field.Counts[c] == 0)
                foreach (int n in MineField.Neighbors(Grid, c)) if (_cells[n] == CellState.Hidden) stack.Push(n);
        }
        return Result.Opened;
    }

    Result Chord(int cell)
    {
        var around = MineField.Neighbors(Grid, cell).ToList();
        int marked = around.Count(n => _cells[n] is CellState.Flag or CellState.Exploded);
        if (marked != _field!.Counts[cell]) return Result.None;
        var result = Result.None;
        foreach (int n in around.Where(n => _cells[n] == CellState.Hidden))
        {
            var r = Reveal(n);
            if (r == Result.Exploded || result == Result.None) result = r;
            if (IsLost) break;
        }
        return result;
    }

    /// <summary>깃발 꽂기/뽑기</summary>
    public bool ToggleFlag(int cell)
    {
        if (IsLost || IsSolved || cell < 0 || cell >= _cells.Length) return false;
        if (_cells[cell] == CellState.Hidden) _cells[cell] = CellState.Flag;
        else if (_cells[cell] == CellState.Flag) _cells[cell] = CellState.Hidden;
        else return false;
        Moves++;
        return true;
    }

    sealed record State(ulong Seed, int First, string Cells, int Lives, int Moves, int Columns = 0, int Mines = 0);

    public JsonObject ToJson() => ModeData.Write(new State(Seed, FirstCell, string.Concat(_cells.Select(c => (char)('0' + (int)c))), LivesLeft, Moves, Options.Columns, Options.Mines));

    /// <summary>복원 (가로 · 칸 수 · 지뢰 수가 설정과 다르면 null). shape: 새로 시작할 때와 같은 모양 마스크</summary>
    public static MinesweeperGame? FromJson(JsonObject? data, MinesweeperOptions options, bool[]? shape = null)
    {
        var s = ModeData.Read<State?>(data, () => null);
        if (s?.Cells == null || s.Cells.Length != options.Grid.Count || s.Cells.Any(ch => ch < '0' || ch > '3')) return null;
        if (s.Columns != 0 && (s.Columns != options.Columns || s.Mines != options.Mines)) return null;   // 예전 상태에는 없음
        var g = new MinesweeperGame(options, s.Seed, shape) { LivesLeft = Math.Clamp(s.Lives, 0, options.Lives), Moves = s.Moves };
        if (s.First >= 0 && s.First < options.Grid.Count)
        {
            g.FirstCell = s.First;
            g._field = MineField.Generate(options, s.Seed, s.First, shape);
        }
        for (int i = 0; i < g._cells.Length; i++) g._cells[i] = (CellState)(s.Cells[i] - '0');
        return g;
    }
}
