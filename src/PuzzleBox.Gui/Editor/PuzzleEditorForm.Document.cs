using PuzzleBox.Core;
using PuzzleBox.Core.Model;
using PuzzleBox.Core.Storage;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Gui.Editor;

/// <summary>에디터: 이미지 불러오기, 퍼즐 문서 만들기, 저장 · 시험 플레이, 기존 퍼즐 열기</summary>
public sealed partial class PuzzleEditorForm
{
    Bitmap? _original, _answer;
    PuzzleDocument? _editing;   // 다시 열어 수정 중인 퍼즐 (Id · 시드 유지)
    string? _path;

    const string ImageFilter = "이미지 (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif";

    void LoadImage(bool answer)
    {
        using var dlg = new OpenFileDialog { Filter = ImageFilter, Title = answer ? "답안 이미지" : "원본 이미지" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        Bitmap bmp;
        try { bmp = ImageTools.Load(File.ReadAllBytes(dlg.FileName)); }
        catch (Exception e) when (e is IOException or ArgumentException or OutOfMemoryException)
        {
            MessageBox.Show(this, $"이미지를 열 수 없습니다: {e.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (answer) { SetAnswer(bmp, Path.GetFileName(dlg.FileName)); return; }
        _original?.Dispose();
        _original = bmp;
        _originalName.Text = $"{Path.GetFileName(dlg.FileName)}  ({bmp.Width}×{bmp.Height})";
        if (string.IsNullOrWhiteSpace(_title.Text)) _title.Text = Path.GetFileNameWithoutExtension(dlg.FileName);
        _preset.SelectedItem = ImagePreset.Nearest(bmp.Width, bmp.Height);
        _preview.View = StartView;
        ApplySource();
        UpdateFitInfo();
    }

    void SetAnswer(Bitmap? bmp, string? name)
    {
        _answer?.Dispose();
        _answer = bmp;
        _answerName.Text = bmp == null ? "없음 (일반 퍼즐)" : $"{name}  ({bmp.Width}×{bmp.Height})";
        if (bmp != null && _original != null && (bmp.Width * _original.Height != bmp.Height * _original.Width))
            _answerName.Text += "\n⚠ 원본과 비율이 달라 같은 자르기로 맞추면 어긋날 수 있음";
        _clearAnswer.Enabled = bmp != null;
        _answerOffset = (0, 0, 1);
        if (bmp == null) _previewMode.SelectedIndex = 0;
        UpdateAnswerControls();
        ApplySource();
    }

    /// <summary>지금 설정으로 퍼즐 문서 (이미지는 고정 크기로 잘라 PNG)</summary>
    PuzzleDocument? BuildDocument()
    {
        if (_original == null) { MessageBox.Show(this, "원본 이미지를 먼저 불러오세요.", Text); return null; }
        if (Module == null || _options == null) return null;
        var preset = Preset;
        var doc = _editing ?? new PuzzleDocument { ModeId = Module.Mode.Id, Seed = SeededRandom.NewSeed() };
        StashOptions();
        doc.ModeId = Module.Mode.Id;   // 기본 플레이 방식
        doc.Title = _title.Text.Trim();
        doc.ImageWidth = preset.Width;
        doc.ImageHeight = preset.Height;
        doc.Modes = new Dictionary<string, System.Text.Json.Nodes.JsonObject>(_modeData.Where(m => m.Value.Count > 0), StringComparer.Ordinal);
        doc.Silhouette = _answer == null ? new SilhouetteStyle(SilhouetteKind.None) : CurrentSilhouette;
        doc.Modified = DateTimeOffset.Now;

        Cursor = Cursors.WaitCursor;
        try
        {
            using var original = ImageTools.Crop(_original, preset, _preview.View);
            doc.Assets[AssetNames.Original] = ImageTools.ToPng(original);
            using (var thumb = ImageTools.Thumbnail(original)) doc.Assets[AssetNames.Thumbnail] = ImageTools.ToPng(thumb);
            if (_answer != null)
                using (var answer = ImageTools.Crop(_answer, preset, AnswerView)) doc.Assets[AssetNames.Answer] = ImageTools.ToPng(answer);
            else doc.Assets.Remove(AssetNames.Answer);
            // 종류별 자산 ("모드Id/…"): 지난 것을 지우고 지금 것으로
            foreach (var key in doc.Assets.Keys.Where(k => k.Contains('/')).ToList()) doc.Assets.Remove(key);
            foreach (var (key, bytes) in _modeAssets) doc.Assets[key] = bytes;
        }
        finally { Cursor = Cursors.Default; }
        _editing = doc;
        return doc;
    }

    void TestPlay()
    {
        if (BuildDocument() is { } doc && Module != null) _play(doc, Module.Mode.Id);
    }

    void Save(bool saveAs)
    {
        if (BuildDocument() is not { } doc) return;
        if (saveAs || _path == null)
        {
            Directory.CreateDirectory(_puzzleDir);
            using var dlg = new SaveFileDialog
            {
                Filter = $"퍼즐 파일 (*{PuzzleFile.Extension})|*{PuzzleFile.Extension}",
                InitialDirectory = _path != null ? Path.GetDirectoryName(_path) : _puzzleDir,
                FileName = SafeName(doc.Title) + PuzzleFile.Extension,
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            if (saveAs && _path != null) doc.Id = Guid.NewGuid();   // 다른 이름 = 다른 퍼즐 (진행 따로)
            _path = dlg.FileName;
        }
        try { PuzzleFile.SaveFile(_path, doc); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"저장하지 못했습니다: {e.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        UpdateFileLabel();
        Saved?.Invoke(_path, doc);
    }

    /// <summary>저장한 뒤 (경로, 퍼즐)</summary>
    public event Action<string, PuzzleDocument>? Saved;

    static string SafeName(string title)
    {
        var name = string.Concat((string.IsNullOrWhiteSpace(title) ? "퍼즐" : title).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        return name.Length > 60 ? name[..60] : name;
    }

    void UpdateFileLabel() => _fileLabel.Text = _path == null ? "아직 저장하지 않음" : Path.GetFileName(_path);

    /// <summary>
    /// 저장한 퍼즐 다시 열어 수정: 고정 크기 이미지를 그대로 원본으로 (자르기는 확대 1, 가운데).
    /// modeId: 처음 보일 종류별 설정 (없으면 퍼즐의 기본 플레이 방식)
    /// </summary>
    public void LoadPuzzle(PuzzleDocument doc, string? path, string? modeId = null)
    {
        _editing = doc;
        _path = path;
        _title.Text = doc.Title;
        _original?.Dispose();
        _original = doc.Assets.TryGetValue(AssetNames.Original, out var o) ? ImageTools.Load(o) : null;
        _originalName.Text = _original == null ? "" : $"퍼즐 이미지 ({_original.Width}×{_original.Height})";
        _preset.SelectedItem = ImagePreset.Find(doc.ImageWidth, doc.ImageHeight) ?? ImagePreset.Square;
        _preview.View = StartView;
        UpdateFitInfo();
        SetAnswer(doc.Assets.TryGetValue(AssetNames.Answer, out var a) ? ImageTools.Load(a) : null, "답안");
        if (doc.Silhouette.Kind != SilhouetteKind.None) LoadSilhouette(doc.Silhouette);
        _modeData = new(doc.Modes, StringComparer.Ordinal);
        _modeAssets = doc.Assets.Where(a => a.Key.Contains('/')).ToDictionary(a => a.Key, a => a.Value, StringComparer.Ordinal);
        // 새 퍼즐용으로 열려 있던 설정 화면은 모으지 않고 닫음
        _optionsHost.Controls.Clear();
        _options?.Dispose();
        _options = null;
        _optionsMode = null;
        SelectMode(modeId ?? doc.ModeId);
        UpdateFileLabel();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _original?.Dispose(); _answer?.Dispose(); }
        base.Dispose(disposing);
    }
}
