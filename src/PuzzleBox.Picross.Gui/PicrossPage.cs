using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Picross.Gui;

/// <summary>
/// 피크로스 화면 (기획서 3.4): 숫자 힌트로 칸을 칠해 픽셀 그림 완성 → 답안 이미지로 전환 (기획서 4).
/// 정답 칸은 판을 만들 때 설정(크기 · 기준 밝기 · 반전)대로 그림(답안, 없으면 원본)을 픽셀화해 만듦.
/// 맨 위 설정 줄: 크기 · 기준 밝기 · 반전 → '새 퍼즐'로 반영
/// </summary>
public sealed class PicrossPage : PlayPageBase
{
    protected override string ModeId => PicrossMode.ModeId;
    readonly PicrossView _view;
    readonly System.Windows.Forms.Timer _fade = new() { Interval = 30 };
    readonly ComboBox _sizeChoice, _thresholdChoice;
    readonly CheckBox _invert;
    PicrossGame? _game;
    Bitmap? _final;
    // 픽셀화 캐시: 같은 그림 · 설정이면 다시 만들지 않음 ('처음부터')
    PicrossOptions? _solvedFor;
    GridSize _grid;
    bool[]? _solution;

    public PicrossPage() : this(new PicrossView { Dock = DockStyle.Fill }) { }

    PicrossPage(PicrossView view) : base("피크로스\n왼쪽 끌기: 칠하기 (칠한 칸에서 시작하면 지우기)\n오른쪽 끌기: X 표시", view)
    {
        Text = "피크로스";
        _view = view;
        _view.StrokeEnded += AfterMove;
        _fade.Tick += (_, _) => { _view.Done = Math.Min(1, _view.Done + 0.03f); if (_view.Done >= 1) _fade.Stop(); };
        var bar = new PlaySettingsBar();
        _sizeChoice = bar.AddChoice("크기", 0, PicrossOptions.Sizes.Length - 1, 0, i => $"가로 {PicrossOptions.Sizes[i]}칸");   // 값 = 단계 번호
        _sizeChoice.Width = 96;
        _thresholdChoice = bar.AddChoice("기준 밝기", PicrossOptions.MinThresholdPercent / PicrossOptions.ThresholdStep,
            PicrossOptions.MaxThresholdPercent / PicrossOptions.ThresholdStep, 10, i => $"{i * PicrossOptions.ThresholdStep}%");   // 값 = 5% 단위
        _invert = bar.AddCheck("반전 (밝은 곳을 칠함)", false);
        bar.AddButton("새 퍼즐", NewShuffle);
        Controls.Add(bar);
    }

    protected override bool CanReshuffle => false;   // 섞을 것이 없음 (설정 줄의 '새 퍼즐'로 설정 반영)

    PicrossOptions Opts => PicrossOptions.FromJson(Settings);

    protected override JsonObject NormalizeSettings(JsonObject raw) => PicrossOptions.FromJson(raw).ToJson();

    protected override void ShowSettings(JsonObject settings)
    {
        var o = PicrossOptions.FromJson(settings);
        PlaySettingsBar.Select(_sizeChoice, Array.IndexOf(PicrossOptions.Sizes, o.Size));
        PlaySettingsBar.Select(_thresholdChoice, o.ThresholdPercent / PicrossOptions.ThresholdStep);
        _invert.Checked = o.Invert;
    }

    protected override JsonObject? ReadSettings(JsonObject current) =>
        (PicrossOptions.FromJson(current) with
        {
            Size = PicrossOptions.Sizes[PlaySettingsBar.Value(_sizeChoice)],
            Threshold = PicrossOptions.PercentToThreshold(PlaySettingsBar.Value(_thresholdChoice) * PicrossOptions.ThresholdStep),
            Invert = _invert.Checked,
        }).ToJson();

    protected override void OnImagesReady(Bitmap display, Bitmap? answer)
    {
        _final?.Dispose();
        _final = new Bitmap(answer ?? OriginalImage!);   // 완성 후 드러날 그림
        _solvedFor = null;
        _solution = null;
    }

    /// <summary>지금 설정대로 정답 칸 (그림이나 설정이 바뀌었을 때만 다시 픽셀화)</summary>
    void Solve()
    {
        var o = Opts;
        if (_solution != null && o == _solvedFor) return;
        var image = AnswerImage ?? OriginalImage!;
        _grid = o.Grid(image.Width, image.Height);
        _solution = PicrossPreview.Solution(image, o, _grid);
        _solvedFor = o;
    }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed)
    {
        Solve();
        Use(new PicrossGame(_grid, _solution!));
    }

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        Solve();
        var g = PicrossGame.FromJson(state, _grid, _solution!);
        if (g == null) return false;
        Use(g);
        return true;
    }

    void Use(PicrossGame game)
    {
        _game = game;
        _view.Locked = false;
        _view.SetGame(game, _final!);
    }

    protected override void OnCompletedChanged(bool completed)
    {
        _view.Locked = completed;
        if (completed) _fade.Start();
        else { _fade.Stop(); _view.Done = 0; }
    }

    protected override JsonObject SaveState() => _game?.ToJson() ?? new JsonObject();
    protected override int Moves => _game?.Moves ?? 0;
    protected override bool Solved => _game?.IsSolved ?? false;
    protected override bool CanUndo => _game?.CanUndo ?? false;
    protected override bool UndoMove() { bool ok = _game?.Undo() ?? false; _view.Invalidate(); return ok; }
    protected override string ProgressText => _game == null ? "" : $"{_game.Grid.Columns}×{_game.Grid.Rows}";

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _fade.Dispose(); _final?.Dispose(); }
        base.Dispose(disposing);
    }
}
