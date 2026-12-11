using PuzzleBox.Core.Model;
using PuzzleBox.Core.Storage;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Windows.Shell;

/// <summary>
/// 메인 창
///   위    : 메뉴 (파일 + 활성 화면의 메뉴)
///   왼쪽  : 탐색 막대 — 퍼즐 종류 (ModuleCatalog가 찾은 순서)
///   가운데: 활성 화면 (종류별 IPuzzlePage, 한 번 만들어 계속 유지)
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
    readonly System.Windows.Forms.Timer _autosave = new() { Interval = 30_000 };
    int _current = -1;

    public MainForm(IReadOnlyList<IPuzzleModule> modules)
    {
        _modules = modules;
        Text = AppInfo.Title;
        Font = Theme.UiFont;
        MinimumSize = new Size(1000, 700);
        Size = new Size(1280, 860);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;

        foreach (var m in modules)
        {
            var page = m.CreatePage();
            page.View.Visible = false;
            page.View.Dock = DockStyle.Fill;
            _host.Controls.Add(page.View);
            _pages.Add(page);
            _nav.Add(new NavBar.Entry(m.Mode.DisplayName, m.Mode.Description, m.Glyph, m.Accent));
        }

        _fileMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            new ToolStripMenuItem("새 퍼즐 만들기(&N)…", null, (_, _) => OpenEditor(null), Keys.Control | Keys.N),
            new ToolStripMenuItem("퍼즐 열기(&O)…", null, (_, _) => OpenPuzzleDialog(), Keys.Control | Keys.O),
            new ToolStripMenuItem("지금 퍼즐 수정(&E)…", null, (_, _) => EditCurrent(), Keys.Control | Keys.E),
            new ToolStripSeparator(),
            new ToolStripMenuItem("퍼즐 폴더 열기", null, (_, _) => OpenFolder(AppPaths.PuzzleDir)),
            new ToolStripSeparator(),
            new ToolStripMenuItem("끝내기(&X)", null, (_, _) => Close()),
        });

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
        DragDrop += (_, e) => { if (DroppedFiles(e).FirstOrDefault() is { } f) OpenPuzzleFile(f); };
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
        page.Activate();
        RebuildMenu();
    }

    void RebuildMenu()
    {
        _menu.Items.Clear();
        _menu.Items.Add(_fileMenu);
        if (_current >= 0) _menu.Items.AddRange(_pages[_current].Menus);
    }

    int IndexOf(string modeId) => _modules.ToList().FindIndex(m => m.Mode.Id == modeId);

    /// <summary>퍼즐 문서를 해당 종류 화면에서 시작 (저장된 진행이 있으면 이어 하기)</summary>
    public void Play(PuzzleDocument doc)
    {
        int index = IndexOf(doc.ModeId);
        if (index < 0)
        {
            MessageBox.Show(this, $"이 버전에 없는 퍼즐 종류입니다: {doc.ModeId}", AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        SaveProgress(_pages[index]);   // 같은 화면에서 하던 퍼즐 먼저 저장
        _nav.Selected = index;
        _pages[index].OpenPuzzle(doc, ProgressFile.TryLoad(AppPaths.ProgressPath(doc.Id)));
        Activate();
    }

    static void SaveProgress(IPuzzlePage page)
    {
        if (page.CaptureProgress() is not { } p) return;
        try { ProgressFile.Save(AppPaths.ProgressPath(p.PuzzleId), p); }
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
