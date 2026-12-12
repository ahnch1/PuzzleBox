using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Imaging;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Minesweeper.Gui;

/// <summary>
/// 지뢰찾기 화면 (기획서 3.8): 덮개(실루엣/원본)에서 칸을 열 때마다 그 자리 답안이 보임.
/// 클릭: 열기 (연 숫자: 둘레 열기), 오른쪽 클릭: 깃발, 휠: 확대, 끌기: 이동. 지뢰를 밟으면 목숨 1 차감.
/// 맨 위 설정 줄: 크기 · 지뢰 수 · 목숨 · 추측 없음 · 배치 → '새 퍼즐'로 반영 (퍼즐 파일 설정과 다르면 저장할지 물어봄).
/// 모양 마스크는 그림(답안, 없으면 원본)에서, 지뢰 배치는 판 시드 + 첫 칸으로 만듦
/// </summary>
public sealed class MinesweeperPage : PlayPageBase
{
    protected override string ModeId => MinesweeperMode.ModeId;
    readonly ZoomPanView _view;
    readonly System.Windows.Forms.Timer _fx = new() { Interval = 30 };
    readonly ComboBox _cols, _rows, _lives, _placement;
    readonly NumericUpDown _mines;
    readonly CheckBox _noGuess;
    MinesweeperGame? _game;
    MinesRenderer? _renderer;
    Bitmap? _answer;
    (Bitmap Image, int Columns, int Rows, bool[] Cells)? _shape;
    int _version;
    float _done;
    DateTime _flashUntil;

    public MinesweeperPage() : this(new ZoomPanView { Dock = DockStyle.Fill }) { }

    MinesweeperPage(ZoomPanView view) : base("지뢰찾기\n클릭: 열기 · 오른쪽 클릭: 깃발 · 연 숫자 클릭: 둘레 열기\n휠: 확대 · 끌기: 이동", view)
    {
        Text = "지뢰찾기";
        _view = view;
        _view.ImageClicked += p => Act(c => _game!.Open(c) != MinesweeperGame.Result.None, p);
        _view.ImageRightClicked += p => Act(c => _game!.ToggleFlag(c), p);
        _view.PaintOverlay += PaintBoard;
        var bar = new PlaySettingsBar();
        _cols = bar.AddChoice("가로", MinesweeperOptions.MinSize, MinesweeperOptions.MaxSize, 10);
        _rows = bar.AddChoice("× 세로", MinesweeperOptions.MinSize, MinesweeperOptions.MaxSize, 10);
        bar.Controls.Add(Caption("지뢰 수"));
        _mines = new NumericUpDown { Minimum = 1, Maximum = MinesweeperOptions.MaxMines(10, 10), Value = 15, Width = 64, Margin = new Padding(2, 3, 4, 0) };
        bar.Controls.Add(_mines);
        _lives = bar.AddChoice("목숨", 1, MinesweeperOptions.MaxLives, 3);
        _noGuess = bar.AddCheck("추측 없음", true);
        bar.Controls.Add(Caption("배치"));
        _placement = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 96, Margin = new Padding(2, 3, 4, 0) };
        _placement.Items.AddRange(["무작위", "모양 안", "모양 밖"]);   // MinePlacement 순서
        _placement.SelectedIndex = 0;
        bar.Controls.Add(_placement);
        bar.AddButton("새 퍼즐", NewShuffle);
        Controls.Add(bar);
        // 크기를 바꾸면 지뢰 수 최대값도 (넘치면 NumericUpDown이 줄임)
        _cols.SelectedIndexChanged += (_, _) => ClampMines();
        _rows.SelectedIndexChanged += (_, _) => ClampMines();
        _fx.Tick += (_, _) =>
        {
            if (IsCompleted) _done = Math.Min(1, _done + 0.04f);
            if ((!IsCompleted || _done >= 1) && DateTime.Now > _flashUntil) _fx.Stop();
            _view.Invalidate();
        };
    }

    protected override IEnumerable<ToolStripItem> GameMenuItems()
    {
        yield return new ToolStripMenuItem("전체 보기(&F)", null, (_, _) => _view.ResetView(), Keys.Control | Keys.D0);
    }

    static Label Caption(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(6, 7, 2, 0) };

    void ClampMines() => _mines.Maximum = MinesweeperOptions.MaxMines(PlaySettingsBar.Value(_cols), PlaySettingsBar.Value(_rows));

    MinesweeperOptions Opts => MinesweeperOptions.FromJson(Settings);

    protected override JsonObject NormalizeSettings(JsonObject raw) => MinesweeperOptions.FromJson(raw).ToJson();

    protected override void ShowSettings(JsonObject settings)
    {
        var o = MinesweeperOptions.FromJson(settings);
        PlaySettingsBar.Select(_cols, o.Columns);
        PlaySettingsBar.Select(_rows, o.Rows);
        ClampMines();
        _mines.Value = Math.Clamp(o.Mines, _mines.Minimum, _mines.Maximum);
        PlaySettingsBar.Select(_lives, o.Lives);
        _noGuess.Checked = o.NoGuess;
        _placement.SelectedIndex = (int)o.Placement;
    }

    protected override JsonObject? ReadSettings(JsonObject current) =>
        new MinesweeperOptions(PlaySettingsBar.Value(_cols), PlaySettingsBar.Value(_rows), (int)_mines.Value,
            PlaySettingsBar.Value(_lives), _noGuess.Checked, (MinePlacement)Math.Max(0, _placement.SelectedIndex)).ToJson();

    /// <summary>그림 모양 칸 마스크 (모양 안 · 밖 배치일 때만, 같은 그림 · 크기면 다시 만들지 않음)</summary>
    bool[]? Shape(MinesweeperOptions o)
    {
        if (o.Placement == MinePlacement.Random) return null;
        var image = AnswerImage ?? OriginalImage;
        if (image == null) return null;
        if (_shape is { } s && s.Image == image && s.Columns == o.Columns && s.Rows == o.Rows) return s.Cells;
        var cells = ShapeMask.Build(image, o.Columns, o.Rows);
        _shape = (image, o.Columns, o.Rows, cells);
        return cells;
    }

    protected override void OnImagesReady(Bitmap display, Bitmap? answer)
    {
        _answer = answer ?? display;
        _view.Image = display;
    }

    // 실패하면 처음부터 · 새로 섞기로 다시
    protected override void StartNew(PuzzleDocument puzzle, ulong seed)
    {
        var o = Opts;
        Use(new MinesweeperGame(o, seed, Shape(o)));
    }

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var o = Opts;
        var g = MinesweeperGame.FromJson(state, o, Shape(o));
        if (g == null) return false;
        Use(g);
        return true;
    }

    void Use(MinesweeperGame game)
    {
        _game = game;
        _renderer?.Dispose();
        var size = OriginalImage?.Size ?? Size.Empty;
        _renderer = new MinesRenderer(game.Options.Columns, game.Options.Rows, size.Width, size.Height);
        _done = 0;
        _version++;
        _view.Invalidate();
    }

    void Act(Func<int, bool> action, PointF p)
    {
        if (_game == null || _renderer == null || IsCompleted || _game.IsLost) return;
        int lives = _game.LivesLeft;
        if (!action(_renderer.CellAt(p))) return;
        if (_game.LivesLeft < lives) { _flashUntil = DateTime.Now.AddMilliseconds(500); _fx.Start(); }
        _version++;
        AfterMove();
    }

    void PaintBoard(Graphics g)
    {
        if (_game == null || _renderer == null || _answer == null) return;
        var state = g.Save();
        using (var m = _view.ImageTransform) g.Transform = m;
        _renderer.Paint(g, _view.ClientSize, _game, _version, _answer, _done, _game.IsLost);
        g.Restore(state);
        if (DateTime.Now < _flashUntil)
            using (var red = new SolidBrush(Color.FromArgb(70, 231, 76, 60))) g.FillRectangle(red, _view.ClientRectangle);
        string? banner = IsCompleted && _done >= 1 ? "완성!" : _game.IsLost ? "목숨을 모두 잃었습니다 · 게임 › 처음부터 (Ctrl+R)" : null;
        if (banner != null)
            TextRenderer.DrawText(g, banner, Theme.TitleFont, new Rectangle(0, 12, _view.Width, 40),
                IsCompleted ? Color.FromArgb(46, 204, 113) : Color.FromArgb(231, 76, 60), TextFormatFlags.HorizontalCenter);
    }

    protected override void OnCompletedChanged(bool completed)
    {
        if (completed) _fx.Start();
        else _done = 0;
        _view.Invalidate();
    }

    protected override JsonObject SaveState() => _game?.ToJson() ?? new JsonObject();
    protected override int Moves => _game?.Moves ?? 0;
    protected override bool Solved => _game?.IsSolved ?? false;
    protected override bool CanUndo => false;
    protected override bool UndoMove() => false;
    protected override string ProgressText => _game == null ? "" :
        $"목숨 {new string('♥', Math.Max(0, _game.LivesLeft))}{new string('♡', Math.Max(0, _game.Options.Lives - _game.LivesLeft))}   ·   " +
        $"지뢰 {_game.MineCount - _game.Flags}   ·   남은 칸 {_game.SafeLeft}" + (_game.Field is { Solvable: false } && _game.Options.NoGuess ? "   ·   (추측이 필요할 수 있음)" : "");

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _fx.Dispose(); _renderer?.Dispose(); }
        base.Dispose(disposing);
    }
}
