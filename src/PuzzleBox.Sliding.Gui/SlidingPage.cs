using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Board;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Sliding.Gui;

/// <summary>
/// 슬라이딩 퍼즐 화면: 빈칸과 같은 줄의 타일을 탭하면 그쪽으로 밀림, 방향키로 빈칸 옆 타일 이동.
/// 완성하면 전체 답안 공개 (기획서 4.1).
/// 맨 위 설정 줄: 크기 → '새 퍼즐'로 반영 (퍼즐 파일 설정과 다르면 저장할지 물어봄).
/// </summary>
public sealed class SlidingPage : BoardPageBase
{
    protected override string ModeId => SlidingMode.ModeId;
    SlidingBoard? _b;
    readonly PlaySettingsBar _bar = new();
    readonly ComboBox _size;
    readonly ImageStyleControls _style;

    public SlidingPage() : base("슬라이딩 퍼즐\n탭: 빈칸 쪽으로 밀기 · 방향키")
    {
        Text = "슬라이딩 퍼즐";
        _size = _bar.AddChoice("크기", SlidingOptions.MinSize, SlidingOptions.MaxSize, 4, n => $"{n}×{n}");
        _style = new ImageStyleControls(_bar.Controls);
        _bar.AddButton("새 퍼즐 (섞기)", NewShuffle);
        Controls.Add(_bar);
        Board.AllowDrag = false;
        Board.CellClicked += (pos, _) => { if (_b != null && !IsCompleted && _b.Move(pos)) AfterMove(); };
        Board.TileAt = p => (_b?.TileAt(p) ?? p, 0);
        Board.IsCorrect = p => _b?.IsCorrect(p) ?? false;
        Board.IsHidden = p => _b != null && _b.IsBlank(p);
    }

    SlidingOptions Opts => SlidingOptions.FromJson(Settings);

    protected override JsonObject NormalizeSettings(JsonObject raw)
    {
        var o = SlidingOptions.FromJson(raw);
        return (o with { Size = o.Grid.Columns }).ToJson();
    }

    protected override void ShowSettings(JsonObject settings)
    {
        var o = SlidingOptions.FromJson(settings);
        PlaySettingsBar.Select(_size, o.Grid.Columns);
        _style.Show(o.Style, o.QuantSize, o.QuantColors);
    }

    protected override JsonObject? ReadSettings(JsonObject current) =>
        new SlidingOptions(PlaySettingsBar.Value(_size), _style.Style, _style.Size, _style.Colors).ToJson();

    protected override void StartNew(PuzzleDocument puzzle, ulong seed) => Bind(SlidingBoard.Shuffled(Opts.Grid, seed));

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var b = SlidingBoard.FromJson(state);
        if (b == null || b.Grid != Opts.Grid) return false;
        Bind(b);
        return true;
    }

    void Bind(SlidingBoard b)
    {
        _b = b;
        var o = Opts;
        UseBoardImage(o.Style, o.QuantSize, o.QuantColors);   // 원본 또는 양자화 그림
        Board.Grid = b.Grid;
    }

    /// <summary>방향키: 누른 방향으로 타일이 움직임 (← 는 빈칸 오른쪽 타일이 왼쪽으로)</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_b != null && !IsCompleted && Visible && !_bar.ContainsFocus)
        {
            var (c, r) = _b.Grid.CellOf(_b.Blank);
            (int dc, int dr)? d = keyData switch
            {
                Keys.Left => (1, 0), Keys.Right => (-1, 0), Keys.Up => (0, 1), Keys.Down => (0, -1), _ => null,
            };
            if (d is var (x, y))
            {
                int nc = c + x, nr = r + y;
                if (nc >= 0 && nc < _b.Grid.Columns && nr >= 0 && nr < _b.Grid.Rows && _b.Move(_b.Grid.IndexOf(nc, nr))) AfterMove();
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override JsonObject SaveState() => _b?.ToJson() ?? new JsonObject();
    protected override int Moves => _b?.Moves ?? 0;
    protected override bool Solved => _b?.IsSolved ?? false;
    protected override bool CanUndo => _b?.CanUndo ?? false;
    protected override bool UndoMove() => _b?.Undo() ?? false;
    protected override string ProgressText => _b == null ? "" : $"제자리 {_b.CorrectCount}/{_b.Grid.Count - 1}";
}
