using PuzzleBox.Core.Storage;

namespace PuzzleBox.Windows.Shell;

/// <summary>
/// 메인 창
///   위    : 메뉴 (파일 + 활성 화면의 메뉴)
///   왼쪽  : 탐색 막대 — 퍼즐 종류 (ModuleCatalog가 찾은 순서)
///   가운데: 활성 화면 (종류별 IPuzzlePage, 한 번 만들어 계속 유지)
/// </summary>
public sealed class MainForm : Form
{
    readonly IReadOnlyList<IPuzzleModule> _modules;
    readonly List<IPuzzlePage> _pages = new();
    readonly MenuStrip _menu = new() { Font = Theme.UiFont };
    readonly NavBar _nav = new();
    readonly Panel _host = new() { Dock = DockStyle.Fill };
    readonly Label _header = new() { Dock = DockStyle.Top, Height = 40, Font = new Font("맑은 고딕", 12f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(14, 0, 0, 0), BackColor = Color.White };
    readonly Panel _accent = new() { Dock = DockStyle.Top, Height = 3 };
    readonly ToolStripMenuItem _fileMenu = new("파일(&F)");
    int _current = -1;

    public MainForm(IReadOnlyList<IPuzzleModule> modules)
    {
        _modules = modules;
        Text = AppInfo.Title;
        Font = Theme.UiFont;
        MinimumSize = new Size(1000, 700);
        Size = new Size(1280, 860);
        StartPosition = FormStartPosition.CenterScreen;

        foreach (var m in modules)
        {
            var page = m.CreatePage();
            page.View.Visible = false;
            page.View.Dock = DockStyle.Fill;
            _host.Controls.Add(page.View);
            _pages.Add(page);
            _nav.Add(new NavBar.Entry(m.Mode.DisplayName, m.Mode.Description, m.Glyph, m.Accent));
        }

        _fileMenu.DropDownItems.Add(new ToolStripMenuItem("퍼즐 열기(&O)…", null, (_, _) => OpenPuzzleDialog(), Keys.Control | Keys.O));
        _fileMenu.DropDownItems.Add(new ToolStripSeparator());
        _fileMenu.DropDownItems.Add(new ToolStripMenuItem("끝내기(&X)", null, (_, _) => Close()));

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

    void OpenPuzzleDialog()
    {
        using var dlg = new OpenFileDialog { Filter = $"퍼즐 파일 (*{PuzzleFile.Extension})|*{PuzzleFile.Extension}" };
        if (dlg.ShowDialog(this) == DialogResult.OK) OpenPuzzleFile(dlg.FileName);
    }

    /// <summary>퍼즐 파일 열기: 헤더의 모드 Id로 화면을 고르고, 저장된 진행이 있으면 이어 하기</summary>
    public void OpenPuzzleFile(string path)
    {
        try
        {
            var header = PuzzleFile.ReadHeader(path);
            int index = _modules.ToList().FindIndex(m => m.Mode.Id == header.ModeId);
            if (index < 0) throw new PuzzleFileException($"이 버전에 없는 퍼즐 종류입니다: {header.ModeId}");
            // TODO: 비밀번호 퍼즐 (PuzzleFileException.NeedsPassword) → 비밀번호 입력 창
            var doc = PuzzleFile.LoadFile(path);
            _nav.Selected = index;
            _pages[index].OpenPuzzle(doc, ProgressFile.TryLoad(AppPaths.ProgressPath(doc.Id)));
        }
        catch (Exception e) when (e is PuzzleFileException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, e.Message, "퍼즐 열기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void SaveAllProgress()
    {
        foreach (var page in _pages)
            if (page.CaptureProgress() is { } p) ProgressFile.Save(AppPaths.ProgressPath(p.PuzzleId), p);
    }

    void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (_pages.Any(p => !p.ConfirmClose())) { e.Cancel = true; return; }
        SaveAllProgress();
        foreach (var p in _pages) p.Shutdown();
    }
}
