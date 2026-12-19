using System.Text.Json.Nodes;
using PuzzleBox.Core;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Gui.Play;

/// <summary>
/// 모든 퍼즐 화면 공용: 이미지 읽기(답안이 있으면 실루엣), 이동 횟수 · 시간(감점 포함), 실행 취소, 처음부터 · 새로 섞기,
/// 완성 처리, 진행 저장. 판 표시(PlayView)와 종류별 규칙은 하위 클래스가.
/// 퍼즐 파일은 모든 종류에서 열림: 종류별 설정은 Options(puzzle)로 읽고, 없으면 그 종류의 기본값.
/// 격자 타일 퍼즐은 Board.BoardPageBase를 쓴다.
/// </summary>
public abstract partial class PlayPageBase : UserControl, IPuzzlePage
{
    readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 30, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0), Font = Theme.UiBold, BackColor = Color.White };
    readonly Label _empty = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = Theme.TitleFont, ForeColor = Theme.Muted };
    readonly System.Windows.Forms.Timer _clock = new() { Interval = 1000 };
    readonly ToolStripMenuItem _miUndo;
    readonly Control _view;
    ToolStripItem[]? _menus;
    Bitmap? _display, _answer, _original;
    TimeSpan _elapsed;
    bool _completed;
    string? _unplayable;   // 이 종류로 플레이할 수 없는 이유 (예: 숨은그림 아이템 없음)
    readonly string _emptyText;
    JsonObject _settings = new();
    ulong _seed;

    protected PuzzleDocument? Puzzle { get; private set; }
    /// <summary>플레이어가 보는 그림 (답안이 있으면 실루엣, 없으면 원본)</summary>
    protected Bitmap? DisplayImage => _display;
    /// <summary>퍼즐 원본 이미지 (고정 크기). 설정에 따라 데이터를 만들 때 (픽셀화, 모양 마스크 …)</summary>
    protected Bitmap? OriginalImage => _original;
    /// <summary>답안 이미지 (없으면 null)</summary>
    protected Bitmap? AnswerImage => _answer;
    public bool IsCompleted => _completed;

    protected PlayPageBase(string emptyText, Control playView)
    {
        Dock = DockStyle.Fill;
        BackColor = Theme.Surface;
        _emptyText = emptyText + "\n\n파일 › 이미지로 플레이 (Ctrl+I) · 퍼즐 열기 (Ctrl+O) · 새 퍼즐 만들기 (Ctrl+N)\n이미지나 퍼즐 파일을 창에 끌어 놓아도 됩니다";
        _empty.Text = _emptyText;
        _view = playView;
        Controls.Add(CreateZoomFrame());   // 판은 확대 틀 안에 (PlayPageBase.Zoom)
        Controls.Add(_empty);
        Controls.Add(_status);
        AddZoomBar();
        _clock.Tick += (_, _) => Tick();

        _miUndo = new ToolStripMenuItem("실행 취소(&U)", null, (_, _) => { if (Playing && !_completed && UndoMove()) AfterMove(); }, Keys.Control | Keys.Z);
        UpdateStatus();
    }

    /// <summary>게임 메뉴에 더할 항목 (힌트 등)</summary>
    protected virtual IEnumerable<ToolStripItem> GameMenuItems() => [];
    /// <summary>보기 메뉴 항목 (확대 · 축소 항목 위에)</summary>
    protected virtual IEnumerable<ToolStripItem> ViewMenuItems() => [];
    /// <summary>'새로 섞기'를 쓰는 종류인지 (숨은그림처럼 섞을 것이 없으면 false)</summary>
    protected virtual bool CanReshuffle => true;

    // 하위 클래스 필드가 준비된 뒤 만들도록 처음 쓸 때 만든다
    public ToolStripItem[] Menus => _menus ??= BuildMenus();

    ToolStripItem[] BuildMenus()
    {
        var game = new ToolStripMenuItem("게임(&G)");
        game.DropDownItems.Add(_miUndo);
        game.DropDownItems.Add(new ToolStripMenuItem("처음부터(&R)", null, (_, _) => Restart(newShuffle: false), Keys.Control | Keys.R));
        if (CanReshuffle)
            game.DropDownItems.Add(new ToolStripMenuItem("새로 섞기(&S)", null, (_, _) => Restart(newShuffle: true), Keys.Control | Keys.Shift | Keys.R));
        var extra = GameMenuItems().ToArray();
        if (extra.Length > 0) { game.DropDownItems.Add(new ToolStripSeparator()); game.DropDownItems.AddRange(extra); }
        var view = new ToolStripMenuItem("보기(&V)");
        var viewItems = ViewMenuItems().ToArray();
        if (viewItems.Length > 0) { view.DropDownItems.AddRange(viewItems); view.DropDownItems.Add(new ToolStripSeparator()); }
        view.DropDownItems.AddRange(ZoomMenuItems().ToArray());
        return [game, view];
    }

    // ── 종류별 규칙 ──
    /// <summary>이 화면의 퍼즐 종류 (IPuzzleMode.Id). 설정 · 진행 파일을 이 Id로 구분</summary>
    protected abstract string ModeId { get; }
    /// <summary>이 퍼즐을 이 종류로 플레이할 수 없으면 그 이유 (null이면 플레이 가능)</summary>
    protected virtual string? Unplayable(PuzzleDocument puzzle) => null;
    /// <summary>시드로 새 판</summary>
    protected abstract void StartNew(PuzzleDocument puzzle, ulong seed);

    /// <summary>저장된 상태로 판 복원. 맞지 않으면 false (새 판으로 시작)</summary>
    protected abstract bool Restore(PuzzleDocument puzzle, JsonObject state);
    protected abstract JsonObject SaveState();
    protected abstract int Moves { get; }
    protected abstract bool Solved { get; }
    protected abstract bool CanUndo { get; }
    protected abstract bool UndoMove();
    /// <summary>상태 표시줄의 진행 정도 (예: "맞은 타일 5/16")</summary>
    protected abstract string ProgressText { get; }
    /// <summary>이미지가 준비됨: 판 표시에 넘김 (display = 실루엣 또는 원본)</summary>
    protected abstract void OnImagesReady(Bitmap display, Bitmap? answer);
    /// <summary>완성 · 다시 시작</summary>
    protected abstract void OnCompletedChanged(bool completed);

    /// <summary>플레이어가 볼 그림. 기본: 답안이 있으면 실루엣, 없으면 원본 (숨은그림은 아이템 합성)</summary>
    protected virtual Bitmap CreateDisplay(PuzzleDocument puzzle, Bitmap original, Bitmap? answer) =>
        answer != null && puzzle.Silhouette.Kind != SilhouetteKind.None
            ? Silhouette.Render(original, puzzle.Silhouette)
            : new Bitmap(original);

    /// <summary>이 종류의 설정 (퍼즐에 없으면 빈 값 → 종류별 기본값)</summary>
    protected JsonObject Options(PuzzleDocument puzzle) => puzzle.OptionsFor(ModeId);

    /// <summary>퍼즐이 열려 있고 플레이할 수 있는 상태</summary>
    bool Playing => Puzzle != null && _unplayable == null;

    public Control View => this;
    public PuzzleDocument? Current => Puzzle;

    public virtual void Activate() => _view.Focus();

    public void OpenPuzzle(PuzzleDocument puzzle, ProgressDocument? progress)
    {
        if (!puzzle.Assets.TryGetValue(AssetNames.Original, out var png))
        {
            MessageBox.Show("퍼즐에 원본 이미지가 없습니다.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _clock.Stop();
        _display?.Dispose(); _answer?.Dispose(); _original?.Dispose();
        _display = _answer = _original = null;
        _unplayable = Unplayable(puzzle);
        if (_unplayable != null)
        {   // 퍼즐은 열어 두되 (에디터에서 고칠 수 있게) 판은 보이지 않음
            Puzzle = puzzle;
            _completed = false;
            _frame.Visible = false;
            _empty.Text = $"{puzzle.Title}\n\n{_unplayable}";
            _empty.Visible = true;
            ShowSettings(NormalizeSettings(Options(puzzle)));   // 설정 줄은 파일 값으로
            UpdateStatus();
            return;
        }
        _empty.Text = _emptyText;
        Cursor = Cursors.WaitCursor;
        try
        {
            _original = ImageTools.Load(png);
            if (puzzle.Assets.TryGetValue(AssetNames.Answer, out var ans)) _answer = ImageTools.Load(ans);
            _display = CreateDisplay(puzzle, _original, _answer);
        }
        finally { Cursor = Cursors.Default; }
        Puzzle = puzzle;
        OnImagesReady(_display, _answer);

        var fileSettings = NormalizeSettings(Options(puzzle));
        bool resumed = false;
        if (progress is { Completed: false } && progress.PuzzleId == puzzle.Id && progress.ModeId == ModeId)
        {
            _settings = progress.Settings != null ? NormalizeSettings(progress.Settings) : fileSettings;
            _seed = progress.Seed ?? puzzle.Seed;
            resumed = Restore(puzzle, progress.State);
        }
        if (!resumed)
        {
            _settings = fileSettings;
            _seed = puzzle.Seed;
            StartNew(puzzle, _seed);
        }
        ShowSettings(_settings);
        _elapsed = resumed ? progress!.Elapsed : TimeSpan.Zero;
        _completed = false;
        _empty.Visible = false;
        _frame.Visible = true;
        _frame.ResetZoom();
        _clock.Start();
        AfterMove();
        _view.Focus();
    }

    void Restart(bool newShuffle)
    {
        if (!Playing) return;
        if (newShuffle)
        {
            if (!TakeSettings()) return;
            _seed = SeededRandom.NewSeed();
        }
        StartNew(Puzzle!, _seed);   // 처음부터: 지금 판의 설정 · 시드 그대로
        ShowSettings(_settings);
        _elapsed = TimeSpan.Zero;
        _completed = false;
        OnCompletedChanged(false);
        _clock.Start();
        AfterMove();
    }

    /// <summary>한 번 움직인 뒤: 다시 그리고 상태 · 완성 확인</summary>
    protected void AfterMove()
    {
        _view.Invalidate();
        if (Playing && !_completed && Solved)
        {
            _completed = true;
            _clock.Stop();
            OnCompletedChanged(true);
        }
        UpdateStatus();
    }

    /// <summary>시간 감점 (오답 · 힌트)</summary>
    protected void AddPenalty(TimeSpan penalty)
    {
        _elapsed += penalty;
        UpdateStatus();
    }

    /// <summary>상태 표시줄만 다시 (진행 정도가 바뀌었을 때)</summary>
    protected void RefreshStatus() => UpdateStatus();

    void Tick()
    {
        if (!Visible || _completed || !Playing || ParentForm?.WindowState == FormWindowState.Minimized) return;
        _elapsed += TimeSpan.FromSeconds(1);
        UpdateStatus();
    }

    protected TimeSpan Elapsed => _elapsed;

    void UpdateStatus()
    {
        _miUndo.Enabled = Playing && !_completed && CanUndo;
        if (Puzzle == null) { _status.Text = ""; return; }
        if (_unplayable != null) { _status.Text = $"{Puzzle.Title}   ·   이 방식으로는 플레이할 수 없음"; _status.ForeColor = Theme.Muted; return; }
        string time = _elapsed.ToString(_elapsed.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss");
        string title = string.IsNullOrWhiteSpace(Puzzle.Title) ? "" : $"{Puzzle.Title}   ·   ";
        _status.Text = _completed
            ? $"{title}완성!   이동 {Moves}회   ·   시간 {time}"
            : $"{title}이동 {Moves}회   ·   시간 {time}   ·   {ProgressText}";
        _status.ForeColor = _completed ? Color.FromArgb(39, 174, 96) : Color.Black;
    }

    public ProgressDocument? CaptureProgress() => !Playing ? null : new ProgressDocument
    {
        PuzzleId = Puzzle!.Id,
        ModeId = ModeId,
        Moves = Moves,
        Elapsed = _elapsed,
        Completed = _completed,
        Settings = _settings.DeepClone().AsObject(),
        Seed = _seed,
        State = SaveState(),
    };

    public virtual bool ConfirmClose() => true;
    public virtual void Shutdown() => _clock.Stop();

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _clock.Dispose(); _display?.Dispose(); _answer?.Dispose(); _original?.Dispose(); }
        base.Dispose(disposing);
    }
}
