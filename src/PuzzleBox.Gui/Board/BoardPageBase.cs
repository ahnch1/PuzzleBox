using System.Text.Json.Nodes;
using PuzzleBox.Core;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Gui.Board;

/// <summary>
/// 타일 판 퍼즐 화면 공용 (회전 · 슬라이딩 …): 이미지 읽기, 이동 횟수 · 시간, 실행 취소, 다시 섞기,
/// 보기(제자리 표시 · 반투명 가이드 · 원본 보기), 완성 처리, 진행 저장. 종류별 규칙은 하위 클래스가.
/// </summary>
public abstract class BoardPageBase : UserControl, IPuzzlePage
{
    protected readonly TileBoardView Board = new();
    readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 30, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0), Font = Theme.UiBold, BackColor = Color.White };
    readonly Label _empty = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = Theme.TitleFont, ForeColor = Theme.Muted };
    readonly System.Windows.Forms.Timer _clock = new() { Interval = 1000 };
    readonly ToolStripMenuItem _miUndo, _miCorrect, _miGuide, _miOriginal;
    Bitmap? _display, _answer;
    TimeSpan _elapsed;
    bool _completed;

    protected PuzzleDocument? Puzzle { get; private set; }
    /// <summary>플레이어가 보는 그림 (답안이 있으면 실루엣, 없으면 원본)</summary>
    protected Bitmap? DisplayImage => _display;
    public bool IsCompleted => _completed;

    protected BoardPageBase(string emptyText)
    {
        Dock = DockStyle.Fill;
        BackColor = Theme.Surface;
        _empty.Text = emptyText + "\n\n파일 › 새 퍼즐 만들기 (Ctrl+N) 또는 퍼즐 열기 (Ctrl+O)";
        Board.Visible = false;
        Controls.Add(Board);
        Controls.Add(_empty);
        Controls.Add(_status);
        _clock.Tick += (_, _) => Tick();

        _miUndo = new ToolStripMenuItem("실행 취소(&U)", null, (_, _) => { if (Puzzle != null && !_completed && UndoMove()) AfterMove(); }, Keys.Control | Keys.Z);
        _miCorrect = new ToolStripMenuItem("제자리 표시(&C)", null, (_, _) => Board.ShowCorrect = _miCorrect!.Checked = !_miCorrect.Checked, Keys.F2) { Checked = false };
        _miGuide = new ToolStripMenuItem("반투명 가이드(&G)", null, (_, _) => Board.ShowGuide = _miGuide!.Checked = !_miGuide.Checked, Keys.F3);
        _miOriginal = new ToolStripMenuItem("원본 보기(&V)", null, (_, _) => Board.ShowOriginal = _miOriginal!.Checked = !_miOriginal.Checked, Keys.F4);
        var game = new ToolStripMenuItem("게임(&G)");
        game.DropDownItems.AddRange(new ToolStripItem[]
        {
            _miUndo,
            new ToolStripMenuItem("처음부터(&R)", null, (_, _) => Restart(newShuffle: false), Keys.Control | Keys.R),
            new ToolStripMenuItem("새로 섞기(&S)", null, (_, _) => Restart(newShuffle: true), Keys.Control | Keys.Shift | Keys.R),
        });
        var view = new ToolStripMenuItem("보기(&V)");
        view.DropDownItems.AddRange(new ToolStripItem[] { _miCorrect, _miGuide, _miOriginal });
        Menus = [game, view];
        UpdateStatus();
    }

    // ── 종류별 규칙 ──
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

    public Control View => this;
    public ToolStripItem[] Menus { get; }
    public PuzzleDocument? Current => Puzzle;

    public virtual void Activate() => Board.Focus();

    public void OpenPuzzle(PuzzleDocument puzzle, ProgressDocument? progress)
    {
        _display?.Dispose(); _answer?.Dispose();
        _display = _answer = null;
        if (!puzzle.Assets.TryGetValue(AssetNames.Original, out var png))
        {
            MessageBox.Show("퍼즐에 원본 이미지가 없습니다.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Cursor = Cursors.WaitCursor;
        try
        {
            using var original = ImageTools.Load(png);
            if (puzzle.Assets.TryGetValue(AssetNames.Answer, out var ans)) _answer = ImageTools.Load(ans);
            // 답안이 있으면 원본은 실루엣으로 (기획서 4)
            _display = _answer != null && puzzle.Silhouette.Kind != SilhouetteKind.None
                ? Silhouette.Render(original, puzzle.Silhouette)
                : new Bitmap(original);
        }
        finally { Cursor = Cursors.Default; }
        Puzzle = puzzle;
        Board.SetImages(_display, _answer);

        bool resumed = progress is { Completed: false } && progress.PuzzleId == puzzle.Id && Restore(puzzle, progress.State);
        if (!resumed) StartNew(puzzle, puzzle.Seed);
        _elapsed = resumed ? progress!.Elapsed : TimeSpan.Zero;
        _completed = false;
        _empty.Visible = false;
        Board.Visible = true;
        _clock.Start();
        AfterMove();
        Board.Focus();
    }

    void Restart(bool newShuffle)
    {
        if (Puzzle == null) return;
        StartNew(Puzzle, newShuffle ? SeededRandom.NewSeed() : Puzzle.Seed);
        _elapsed = TimeSpan.Zero;
        _completed = false;
        Board.Completed = false;
        _clock.Start();
        AfterMove();
    }

    /// <summary>한 번 움직인 뒤: 다시 그리고 상태 · 완성 확인</summary>
    protected void AfterMove()
    {
        Board.Invalidate();
        if (Puzzle != null && !_completed && Solved)
        {
            _completed = true;
            _clock.Stop();
            Board.Completed = true;
        }
        UpdateStatus();
    }

    void Tick()
    {
        if (!Visible || _completed || Puzzle == null || ParentForm?.WindowState == FormWindowState.Minimized) return;
        _elapsed += TimeSpan.FromSeconds(1);
        UpdateStatus();
    }

    void UpdateStatus()
    {
        _miUndo.Enabled = Puzzle != null && !_completed && CanUndo;
        if (Puzzle == null) { _status.Text = ""; return; }
        string time = _elapsed.ToString(_elapsed.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss");
        string title = string.IsNullOrWhiteSpace(Puzzle.Title) ? "" : $"{Puzzle.Title}   ·   ";
        _status.Text = _completed
            ? $"{title}완성!   이동 {Moves}회   ·   시간 {time}"
            : $"{title}이동 {Moves}회   ·   시간 {time}   ·   {ProgressText}";
        _status.ForeColor = _completed ? Color.FromArgb(39, 174, 96) : Color.Black;
    }

    public ProgressDocument? CaptureProgress() => Puzzle == null ? null : new ProgressDocument
    {
        PuzzleId = Puzzle.Id,
        ModeId = Puzzle.ModeId,
        Moves = Moves,
        Elapsed = _elapsed,
        Completed = _completed,
        State = SaveState(),
    };

    public virtual bool ConfirmClose() => true;
    public virtual void Shutdown() => _clock.Stop();

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _clock.Dispose(); _display?.Dispose(); _answer?.Dispose(); }
        base.Dispose(disposing);
    }
}
