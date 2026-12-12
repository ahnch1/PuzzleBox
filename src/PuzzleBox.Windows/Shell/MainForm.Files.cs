using System.Diagnostics;
using PuzzleBox.Core.Storage;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Windows.Shell;

/// <summary>메인 창: 퍼즐 파일 열기 · 에디터 · 끌어 놓기</summary>
public sealed partial class MainForm
{
    /// <summary>화면에 열린 퍼즐의 파일 경로 (퍼즐 Id → 경로, 수정할 때 같은 파일에 저장)</summary>
    readonly Dictionary<Guid, string> _paths = new();

    void OpenPuzzleDialog()
    {
        Directory.CreateDirectory(AppPaths.PuzzleDir);
        using var dlg = new OpenFileDialog { Filter = $"퍼즐 파일 (*{PuzzleFile.Extension})|*{PuzzleFile.Extension}", InitialDirectory = AppPaths.PuzzleDir };
        if (dlg.ShowDialog(this) == DialogResult.OK) OpenPuzzleFile(dlg.FileName);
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
            MessageBox.Show(this, "아직 파일로 저장하지 않은 퍼즐입니다. 에디터에서 저장하세요 (Ctrl+E).", AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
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
        editor.Saved += (path, saved) => _paths[saved.Id] = path;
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

    static string[] DroppedFiles(DragEventArgs e) =>
        e.Data?.GetData(DataFormats.FileDrop) is string[] files
            ? files.Where(f => f.EndsWith(PuzzleFile.Extension, StringComparison.OrdinalIgnoreCase)).ToArray()
            : [];

    static void OpenFolder(string dir)
    {
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
    }
}
