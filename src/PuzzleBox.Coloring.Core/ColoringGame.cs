using System.Text.Json.Nodes;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Coloring;

/// <summary>
/// 컬러링 한 판: 팔레트 · 고른 색 · 칠한 기록 (실행 취소 · 다시 실행).
/// 진행 파일에는 기록만 저장하고 열 때 차례로 다시 그린다 (그림 자체는 저장하지 않음).
/// 끝이 없는 놀이라 완성 판정은 없음
/// </summary>
public sealed class ColoringGame
{
    readonly List<ColoringOp> _ops = new();
    readonly Stack<ColoringOp> _redo = new();
    int _selected;

    public ColoringGame(ColorPalette palette, int selected = 0)
    {
        Palette = palette;
        Selected = selected;
    }

    public ColorPalette Palette { get; }
    /// <summary>고른 팔레트 칸</summary>
    public int Selected { get => Math.Clamp(_selected, 0, Palette.Count - 1); set => _selected = Math.Clamp(value, 0, Palette.Count - 1); }
    public uint CurrentColor => Palette[Selected];

    public IReadOnlyList<ColoringOp> Ops => _ops;
    public bool CanUndo => _ops.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public int Fills => _ops.Count(o => o.Kind == ColoringOpKind.Fill);
    public int Strokes => _ops.Count(o => o.Kind == ColoringOpKind.Stroke);

    public void Add(ColoringOp op)
    {
        _ops.Add(op);
        _redo.Clear();
    }

    /// <summary>마지막 기록을 빼서 돌려줌 (없으면 null)</summary>
    public ColoringOp? Undo()
    {
        if (_ops.Count == 0) return null;
        var op = _ops[^1];
        _ops.RemoveAt(_ops.Count - 1);
        _redo.Push(op);
        return op;
    }

    /// <summary>실행 취소한 기록을 다시 넣고 돌려줌 (없으면 null)</summary>
    public ColoringOp? Redo()
    {
        if (_redo.Count == 0) return null;
        var op = _redo.Pop();
        _ops.Add(op);
        return op;
    }

    /// <summary>
    /// 다시 그릴 때 필요한 기록 (false: 건너뛰어도 그림이 같음).
    /// 채우기는 영역 전체를 덮으므로, 같은 영역을 나중에 다시 채웠으면 앞의 채우기는 필요 없음
    /// </summary>
    public bool[] NeededForReplay(LineArt art)
    {
        var needed = new bool[_ops.Count];
        var filled = new HashSet<int>();
        for (int i = _ops.Count - 1; i >= 0; i--)
        {
            var op = _ops[i];
            needed[i] = op.Kind != ColoringOpKind.Fill || filled.Add(art.RegionAt(op.X, op.Y));
        }
        return needed;
    }

    sealed record State(string[] Palette, int Selected, List<ColoringOp> Ops);

    public JsonObject ToJson() => ModeData.Write(new State(Palette.ToHex(), Selected, _ops));

    /// <summary>저장된 진행. 형식이 다르면 null, 이미지 밖 기록은 버림</summary>
    public static ColoringGame? FromJson(JsonObject? data, int width, int height)
    {
        var s = ModeData.Read<State?>(data, () => null);
        if (s?.Ops == null) return null;
        var g = new ColoringGame(ColorPalette.FromHex(s.Palette), s.Selected);
        g._ops.AddRange(s.Ops.Where(o => o != null && o.IsValid(width, height)));
        return g;
    }
}
