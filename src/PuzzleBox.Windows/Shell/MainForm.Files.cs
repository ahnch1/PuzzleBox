using System.Diagnostics;
using PuzzleBox.Core.Storage;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Windows.Shell;

/// <summary>
/// 메인 창: 퍼즐 열기 두 가지 — 퍼즐 파일(.pzbx) 열기, 이미지로 바로 플레이(설정 창 → 플레이, 파일 저장은 선택) · 에디터 · 끌어 놓기
/// </summary>
public sealed partial class MainForm
{
    /// <summary>화면에 열린 퍼즐의 파일 경로 (퍼즐 Id → 경로, 수정할 때 같은 파일에 저장)</summary>
    readonly Dictionary<Guid, string> _paths = new();
    /// <summary>이미지로 바로 플레이했고 파일로 저장하지 않은 퍼즐: 다시 열 수 없으므로 진행 파일도 남기지 않음</summary>
    readonly HashSet<Guid> _unsaved = new();

    void OpenPuzzleDialog()
    {
        Directory.CreateDirectory(AppPaths.PuzzleDir);
        string puzzles = $"*{PuzzleFile.Extension}", images = string.Join(";", QuickPlayForm.ImageExtensions.Select(e => "*" + e));
        using var dlg = new OpenFileDialog
        {
            Filter = $"퍼즐 파일 · 이미지|{puzzles};{images}|퍼즐 파일 ({puzzles})|{puzzles}|{QuickPlayForm.ImageFilter}",
            InitialDirectory = AppPaths.PuzzleDir,
        };
        if (dlg.ShowDialog(this) == DialogResult.OK) OpenAnyFile(dlg.FileName);
    }

    /// <summary>퍼즐 파일이면 열고, 이미지면 이미지로 플레이</summary>
    void OpenAnyFile(string path)
    {
        if (QuickPlayForm.IsImageFile(path)) PlayImage(path);
        else OpenPuzzleFile(path);
    }

    void PlayImageDialog()
    {
        using var dlg = new OpenFileDialog { Filter = QuickPlayForm.ImageFilter, Title = "이미지로 플레이" };
        if (dlg.ShowDialog(this) == DialogResult.OK) PlayImage(dlg.FileName);
    }

    /// <summary>이미지로 바로 플레이: 설정 창에서 크기 · 종류 · 설정을 고르고 플레이 (원하면 퍼즐 파일로도 저장)</summary>
    void PlayImage(string imagePath)
    {
        string? modeId = _current >= 0 ? _modules[_current].Mode.Id : null;
        if (QuickPlayForm.Ask(this, _modules, imagePath, modeId) is not { } r) return;
        _unsaved.Add(r.Document.Id);
        if (r.SaveToFile) SaveAsFile(r.Document);
        Play(r.Document, r.ModeId);
    }

    /// <summary>퍼즐 파일로 저장 (저장 창). 저장했으면 true</summary>
    bool SaveAsFile(Core.Model.PuzzleDocument doc)
    {
        Directory.CreateDirectory(AppPaths.PuzzleDir);
        var name = string.Concat((string.IsNullOrWhiteSpace(doc.Title) ? "퍼즐" : doc.Title).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        using var dlg = new SaveFileDialog
        {
            Filter = $"퍼즐 파일 (*{PuzzleFile.Extension})|*{PuzzleFile.Extension}", InitialDirectory = AppPaths.PuzzleDir,
            FileName = (name.Length > 60 ? name[..60] : name) + PuzzleFile.Extension,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return false;
        try { PuzzleFile.SaveFile(dlg.FileName, doc); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or PuzzleFileException)
        {
            MessageBox.Show(this, e.Message, "퍼즐 저장", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        _paths[doc.Id] = dlg.FileName;
        _unsaved.Remove(doc.Id);
        return true;
    }

    /// <summary>퍼즐 파일 열기: 지금 화면의 종류로 플레이 (종류를 바꾸면 같은 퍼즐을 그 종류로). 저장된 진행이 있으면 이어 하기</summary>
    public void OpenPuzzleFile(string path)
    {
        try
        {
            // TODO: 비밀번호 퍼즐 (PuzzleFileException.NeedsPassword) → 비밀번호 입력 창
            var doc = PuzzleFile.LoadFile(path);
            _paths[doc.Id] = path;
            Play(doc);
        }
        catch (Exception e) when (e is PuzzleFileException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, e.Message, "퍼즐 열기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>플레이 화면에서 바꾼 설정을 퍼즐 파일에 저장 (연 파일에 덮어씀. 저장한 적 없는 퍼즐이면 안내)</summary>
    void SavePuzzleSettings(Core.Model.PuzzleDocument doc)
    {
        if (!_paths.TryGetValue(doc.Id, out var path))
        {
            if (MessageBox.Show(this, "아직 파일로 저장하지 않은 퍼즐입니다. 퍼즐 파일로 저장할까요?", AppInfo.Title,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) SaveAsFile(doc);
            return;
        }
        try { PuzzleFile.SaveFile(path, doc); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or PuzzleFileException)
        {
            MessageBox.Show(this, e.Message, "퍼즐 저장", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>에디터 (doc이 있으면 그 퍼즐 수정). 창을 닫지 않고 시험 플레이할 수 있게 모달 아님</summary>
    void OpenEditor(Core.Model.PuzzleDocument? doc, string? modeId = null)
    {
        var editor = new PuzzleEditorForm(_modules, AppPaths.PuzzleDir, (d, mode) => Play(d, mode));
        editor.Saved += (path, saved) => { _paths[saved.Id] = path; _unsaved.Remove(saved.Id); };
        if (doc != null) editor.LoadPuzzle(doc, _paths.GetValueOrDefault(doc.Id), modeId);
        else if (_current >= 0) editor.SelectMode(_modules[_current].Mode.Id);
        editor.FormClosed += (_, _) => editor.Dispose();
        editor.Show(this);
    }

    void EditCurrent()
    {
        var doc = _current >= 0 ? _pages[_current].Current : null;
        if (doc == null) { MessageBox.Show(this, "지금 화면에 열린 퍼즐이 없습니다.", AppInfo.Title); return; }
        OpenEditor(doc, _modules[_current].Mode.Id);   // 지금 플레이 방식의 설정부터 보이게
    }

    /// <summary>끌어 놓은 퍼즐 파일 · 이미지</summary>
    static string[] DroppedFiles(DragEventArgs e) =>
        e.Data?.GetData(DataFormats.FileDrop) is string[] files
            ? files.Where(f => f.EndsWith(PuzzleFile.Extension, StringComparison.OrdinalIgnoreCase) || QuickPlayForm.IsImageFile(f)).ToArray()
            : [];

    static void OpenFolder(string dir)
    {
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
    }
}
