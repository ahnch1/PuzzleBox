using PuzzleBox.Core.Model;
using PuzzleBox.Core.Storage;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Windows.Shell;

/// <summary>
/// 메인 창
///   위    : 메뉴 (파일 + 활성 화면의 메뉴)
///   왼쪽  : 탐색 막대 — 퍼즐 종류 (ModuleCatalog가 찾은 순서)
///   가운데: 활성 화면 (종류별 IPuzzlePage, 한 번 만들어 계속 유지)
/// 퍼즐 파일은 모든 종류에서 플레이: 마지막으로 연 퍼즐(_last)을 다른 종류로 바꾸면 그 종류로 바로 열림 (진행은 종류마다 따로)
/// 진행 저장: 30초마다, 다른 퍼즐을 열 때, 창이 비활성화될 때(백그라운드), 닫을 때 (파일 기능은 MainForm.Files.cs)
/// </summary>
public sealed partial class MainForm : Form
{
    readonly IReadOnlyList<IPuzzleModule> _modules;
    readonly List<IPuzzlePage> _pages = new();
    readonly MenuStrip _menu = new() { Font = Theme.UiFont };
    readonly NavBar _nav = new();
    readonly Panel _host = new() { Dock = DockStyle.Fill };
    readonly Label _header = new() { Dock = DockStyle.Top, Height = 40, Font = new Font("맑은 고딕", 12f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(14, 0, 0, 0), BackColor = Color.White };
    readonly Panel _accent = new() { Dock = DockStyle.Top, Height = 3 };
    readonly ToolStripMenuItem _fileMenu = new("파일(&F)");
    readonly ToolStripMenuItem _helpMenu = new("도움말(&H)");
    readonly System.Windows.Forms.Timer _autosave = new() { Interval = 30_000 };
    int _current = -1;
    PuzzleDocument? _last;   // 마지막으로 연 퍼즐 (종류를 바꾸면 이 퍼즐을 그 종류로)

    public MainForm(IReadOnlyList<IPuzzleModule> modules)
    {
        _modules = modules;
        AppBranding.Apply(this);   // 아이콘 · "PuzzleBox v버전"
        Font = Theme.UiFont;
        MinimumSize = new Size(1000, 700);
        Size = new Size(1280, 860);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;

        foreach (var m in modules)
        {
            var page = m.CreatePage();
            page.SaveRequested += SavePuzzleSettings;
            string modeId = m.Mode.Id;
            page.PlayRequested += doc => Play(doc, modeId);
            page.View.Visible = false;
            page.View.Dock = DockStyle.Fill;
            _host.Controls.Add(page.View);
            _pages.Add(page);
            _nav.Add(new NavBar.Entry(m.Mode.DisplayName, m.Mode.Description, m.Glyph, m.Accent));
        }

        _fileMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            new ToolStripMenuItem("이미지로 플레이(&I)…", null, (_, _) => PlayImageDialog(), Keys.Control | Keys.I),
            new ToolStripMenuItem("퍼즐 열기(&O)…", null, (_, _) => OpenPuzzleDialog(), Keys.Control | Keys.O),
            new ToolStripMenuItem("새 퍼즐 만들기(&N)…", null, (_, _) => OpenEditor(null), Keys.Control | Keys.N),
            new ToolStripMenuItem("지금 퍼즐 수정(&E)…", null, (_, _) => EditCurrent(), Keys.Control | Keys.E),
            new ToolStripSeparator(),
            new ToolStripMenuItem("퍼즐 폴더 열기", null, (_, _) => OpenFolder(AppPaths.PuzzleDir)),
            new ToolStripSeparator(),
            new ToolStripMenuItem("끝내기(&X)", null, (_, _) => Close()),
        });

        _helpMenu.DropDownItems.Add(new ToolStripMenuItem("PuzzleBox 정보(&A)…", null, (_, _) =>
        {
            using var about = new AboutForm(_modules);
            about.ShowDialog(this);
        }));

        var content = new Panel { Dock = DockStyle.Fill };
        content.Controls.Add(_host);
        content.Controls.Add(_accent);
        content.Controls.Add(_header);
        Controls.Add(content);
        Controls.Add(_nav);
        Controls.Add(_menu);
        MainMenuStrip = _menu;

        _nav.SelectedChanged += ShowPage;
        FormClosing += OnClosing;
        Deactivate += (_, _) => SaveAllProgress();
        _autosave.Tick += (_, _) => SaveAllProgress();
        _autosave.Start();
        DragEnter += (_, e) => e.Effect = DroppedFiles(e).Length > 0 ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (_, e) => { if (DroppedFiles(e).FirstOrDefault() is { } f) BeginInvoke(() => OpenAnyFile(f)); };   // 끌기가 끝난 뒤 설정 창
        if (_pages.Count > 0) _nav.Selected = 0;
        else RebuildMenu();
    }

    void ShowPage(int index)
    {
        if (index == _current) return;
        if (_current >= 0) _pages[_current].View.Visible = false;
        _current = index;
        var page = _pages[index];
        var module = _modules[index];
        _header.Text = module.Mode.DisplayName;
        _accent.BackColor = module.Accent;
        page.View.Visible = true;
        if (_last != null && !ReferenceEquals(page.Current, _last)) OpenIn(index, _last);
        page.Activate();
        RebuildMenu();
    }

    void RebuildMenu()
    {
        _menu.Items.Clear();
        _menu.Items.Add(_fileMenu);
        if (_current >= 0) _menu.Items.AddRange(_pages[_current].Menus);
        _menu.Items.Add(_helpMenu);   // 도움말은 늘 맨 끝
    }

    int IndexOf(string modeId) => _modules.ToList().FindIndex(m => m.Mode.Id == modeId);

    /// <summary>
    /// 퍼즐 시작 (저장된 진행이 있으면 이어 하기). 종류: modeId → 지금 화면 → 퍼즐의 기본 플레이 방식 순.
    /// 어느 퍼즐이든 모든 종류로 플레이할 수 있다.
    /// </summary>
    public void Play(PuzzleDocument doc, string? modeId = null)
    {
        int index = modeId != null ? IndexOf(modeId) : -1;
        if (index < 0) index = _current >= 0 ? _current : IndexOf(doc.ModeId);
        if (index < 0) index = 0;
        if (index >= _pages.Count) return;
        OpenIn(index, doc);
        _nav.Selected = index;
        Activate();
    }

    /// <summary>퍼즐을 그 종류 화면에서 열기 (그 화면에서 하던 퍼즐은 먼저 저장)</summary>
    void OpenIn(int index, PuzzleDocument doc)
    {
        _last = doc;
        SaveProgress(_pages[index]);
        _pages[index].OpenPuzzle(doc, AppPaths.LoadProgress(doc.Id, _modules[index].Mode.Id));
    }

    void SaveProgress(IPuzzlePage page)
    {
        if (page.CaptureProgress() is not { } p || _unsaved.Contains(p.PuzzleId)) return;
        try { ProgressFile.Save(AppPaths.ProgressPath(p.PuzzleId, p.ModeId), p); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }   // 다음 자동 저장 때 다시 시도
    }

    void SaveAllProgress()
    {
        foreach (var page in _pages) SaveProgress(page);
    }

    void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (_pages.Any(p => !p.ConfirmClose())) { e.Cancel = true; return; }
        _autosave.Stop();
        SaveAllProgress();
        foreach (var p in _pages) p.Shutdown();
    }
}
