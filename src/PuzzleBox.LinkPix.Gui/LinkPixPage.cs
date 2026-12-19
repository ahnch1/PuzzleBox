using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.LinkPix.Gui;

/// <summary>
/// Link-a-Pix 화면 (기획서 3.5): 경로를 모두 이으면 픽셀 그림 완성 → 답안 이미지로 전환.
/// 퍼즐(색 · 경로)은 그림(답안, 없으면 원본) + 설정 + 판 시드로 플레이할 때 만듦.
/// 정답 경로와 같은 연결은 원래 그림으로 보임. '1 모두 잇기'(Ctrl+1): 안 이은 1 칸을 한 번에.
/// 맨 위 설정 줄: 크기 · 색 수 · 최대 길이 · 방식 · 기준 밝기 · 반전 → '새 퍼즐'로 반영 (퍼즐 파일 설정과 다르면 저장할지 물어봄)
/// </summary>
public sealed class LinkPixPage : PlayPageBase
{
    protected override string ModeId => LinkPixMode.ModeId;
    readonly LinkPixView _view;
    readonly System.Windows.Forms.Timer _fade = new() { Interval = 30 };
    readonly ComboBox _size, _colors, _maxLen, _method, _threshold;
    readonly CheckBox _invert;
    readonly Button _ones;
    LinkPixBuilder.Result? _built;
    (string Settings, ulong Seed, Bitmap? Image) _builtKey;
    LinkPixGame? _game;
    Bitmap? _final;

    public LinkPixPage() : this(new LinkPixView { Dock = DockStyle.Fill }) { }

    LinkPixPage(LinkPixView view) : base("Link-a-Pix\n같은 숫자 · 같은 색 두 칸을 그 숫자만큼의 칸으로 이으세요 (1은 누르기)\n이은 칸을 누르면 지움", view)
    {
        Text = "Link-a-Pix";
        _view = view;
        _view.Changed += AfterMove;
        _fade.Tick += (_, _) => { _view.Done = Math.Min(1, _view.Done + 0.03f); if (_view.Done >= 1) _fade.Stop(); };
        var bar = new PlaySettingsBar();
        // 크기는 Sizes의 번호로 고름 (10 ~ 64칸)
        _size = bar.AddChoice("크기", 0, LinkPixOptions.Sizes.Length - 1, 1, i => $"가로 {LinkPixOptions.Sizes[i]}");
        _size.Width = 84;
        _colors = bar.AddChoice("색 수", LinkPixOptions.MinColors, LinkPixOptions.MaxColors, 3);
        _maxLen = bar.AddChoice("최대 길이", LinkPixOptions.MinLength, LinkPixOptions.MaxLengthLimit, 8);
        _method = bar.AddChoice("방식", 0, 1, 0, i => MethodText((LinkPixMethod)i));
        _method.Width = 72;
        // 기준 밝기는 5% 단위 번호로 고름 (100% = 모든 칸이 블럭)
        _threshold = bar.AddChoice("기준 밝기", 0, Steps, Steps, i => ThresholdText(i * LinkPixOptions.ThresholdStep));
        _invert = bar.AddCheck("반전", false);
        _invert.Enabled = false;   // '모두'면 반전은 의미 없음
        _threshold.SelectedIndexChanged += (_, _) => _invert.Enabled = PlaySettingsBar.Value(_threshold) < Steps;
        bar.AddButton("새 퍼즐", NewShuffle);
        _ones = bar.AddButton("1 모두 잇기", LinkOnes);
        _ones.Enabled = false;
        Controls.Add(bar);
    }

    protected override IEnumerable<ToolStripItem> GameMenuItems()
    {
        yield return new ToolStripMenuItem("1 모두 잇기(&1)", null, (_, _) => LinkOnes(), Keys.Control | Keys.D1);
    }

    /// <summary>안 이은 1 칸을 한 번에 (실행 취소 한 번에 되돌림)</summary>
    void LinkOnes()
    {
        if (_game == null || IsCompleted || _game.LinkAllOnes() == 0) return;
        AfterMove();
        Activate();
    }

    LinkPixOptions Opts => LinkPixOptions.FromJson(Settings);
    const int Steps = LinkPixOptions.AllBlocks / LinkPixOptions.ThresholdStep;

    internal static string MethodText(LinkPixMethod m) => m == LinkPixMethod.Quantize ? "양자화" : "평균";
    internal static string ThresholdText(int percent) => percent >= LinkPixOptions.AllBlocks ? "모두" : $"{percent}%";

    protected override JsonObject NormalizeSettings(JsonObject raw) => LinkPixOptions.FromJson(raw).ToJson();

    protected override void ShowSettings(JsonObject settings)
    {
        var o = LinkPixOptions.FromJson(settings);
        PlaySettingsBar.Select(_size, Array.IndexOf(LinkPixOptions.Sizes, o.Columns));
        PlaySettingsBar.Select(_colors, o.Colors);
        PlaySettingsBar.Select(_maxLen, o.MaxLength);
        PlaySettingsBar.Select(_method, (int)o.Method);
        PlaySettingsBar.Select(_threshold, o.Threshold / LinkPixOptions.ThresholdStep);
        _invert.Checked = o.Invert;
    }

    protected override JsonObject? ReadSettings(JsonObject current) =>
        new LinkPixOptions(LinkPixOptions.Sizes[PlaySettingsBar.Value(_size)], PlaySettingsBar.Value(_colors), PlaySettingsBar.Value(_maxLen),
            (LinkPixMethod)PlaySettingsBar.Value(_method), PlaySettingsBar.Value(_threshold) * LinkPixOptions.ThresholdStep, _invert.Checked).ToJson();

    protected override Bitmap CreateDisplay(PuzzleDocument puzzle, Bitmap original, Bitmap? answer)
    {
        _final?.Dispose();
        _final = new Bitmap(answer ?? original);
        return base.CreateDisplay(puzzle, original, answer);
    }

    protected override void OnImagesReady(Bitmap display, Bitmap? answer) { }

    /// <summary>지금 설정 · 시드의 퍼즐 (같은 설정 · 시드 · 그림이면 다시 만들지 않음)</summary>
    LinkPixBuilder.Result Build(ulong seed)
    {
        var image = AnswerImage ?? OriginalImage!;
        var key = (Settings.ToJsonString(), seed, (Bitmap?)image);
        if (_built != null && _builtKey == key) return _built;
        var old = Cursor;
        Cursor = Cursors.WaitCursor;
        try { _built = LinkPixBuilder.Build(image, Opts, seed); }
        finally { Cursor = old; }
        _builtKey = key;
        return _built;
    }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed) => Use(new LinkPixGame(Build(seed).Puzzle));

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var game = LinkPixGame.FromJson(state, Build(Seed).Puzzle);
        if (game == null) return false;
        Use(game);
        return true;
    }

    void Use(LinkPixGame game)
    {
        _game = game;
        _view.Locked = false;
        _view.SetGame(game, _built!.Palette, _final!);
    }

    protected override void OnCompletedChanged(bool completed)
    {
        _view.Locked = completed;
        _ones.Enabled = !completed && _game is { HasOpenOnes: true };
        if (completed) _fade.Start();
        else { _fade.Stop(); _view.Done = 0; }
    }

    protected override JsonObject SaveState() => _game?.ToJson() ?? new JsonObject();
    protected override int Moves => _game?.Moves ?? 0;
    protected override bool Solved => _game?.IsSolved ?? false;
    protected override bool CanUndo => _game?.CanUndo ?? false;
    protected override bool UndoMove() { bool ok = _game?.Undo() ?? false; _view.Invalidate(); return ok; }
    protected override string ProgressText => ProgressLine();

    string ProgressLine()
    {
        _ones.Enabled = _game != null && !IsCompleted && _game.HasOpenOnes;   // 상태가 바뀔 때마다 불림
        return _game == null ? "" :
            $"{_game.Puzzle.Grid.Columns}×{_game.Puzzle.Grid.Rows}   ·   블럭 {_game.Puzzle.BlockCount}칸   ·   이은 숫자 {_game.LinkedClues}/{_game.Puzzle.Clues.Count}";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _fade.Dispose(); _final?.Dispose(); }
        base.Dispose(disposing);
    }
}
