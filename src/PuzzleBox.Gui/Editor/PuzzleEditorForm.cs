using PuzzleBox.Core.Model;

namespace PuzzleBox.Gui.Editor;

/// <summary>
/// 기본 퍼즐 에디터 (기획서 6.1): 원본 · 답안 이미지 불러오기, 자르기 · 위치 맞춤, 이미지 크기,
/// 종류별 설정, 시험 플레이, 암호화 저장, 저장한 퍼즐 다시 열어 수정.
/// 퍼즐 파일은 모든 종류에서 플레이할 수 있다: 이미지가 기본이고, 에디터에서 연 종류의 설정만 더 저장한다 (나머지는 플레이할 때 기본값).
/// 화면 배치는 이 파일, 이미지 · 저장 처리는 PuzzleEditorForm.Document.cs
/// </summary>
public sealed partial class PuzzleEditorForm : Form
{
    readonly IReadOnlyList<IPuzzleModule> _modules;
    readonly string _puzzleDir;
    readonly Action<PuzzleDocument, string> _play;
    readonly CropPreview _preview = new() { Dock = DockStyle.Fill };
    readonly TextBox _title = new() { Width = 260 };
    readonly ComboBox _mode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    readonly Panel _optionsHost = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(260, 10) };
    readonly ComboBox _preset = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    readonly Label _originalName = new() { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(260, 0) };
    readonly Label _answerName = new() { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(260, 0), Text = "없음 (일반 퍼즐)" };
    readonly Button _clearAnswer = new() { Text = "빼기", AutoSize = true, Enabled = false };
    readonly Label _fileLabel = new() { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(260, 0) };
    ModeOptionsEditor? _options;
    string? _optionsMode;   // _options가 편집하는 종류
    // 종류별 설정 · 자산 ("모드Id/…"): 에디터에서 연 종류마다 모아 두었다가 함께 저장
    Dictionary<string, System.Text.Json.Nodes.JsonObject> _modeData = new(StringComparer.Ordinal);
    Dictionary<string, byte[]> _modeAssets = new(StringComparer.Ordinal);

    public PuzzleEditorForm(IReadOnlyList<IPuzzleModule> modules, string puzzleDir, Action<PuzzleDocument, string> play)
    {
        _modules = modules.Where(m => m.CreateOptionsEditor() != null).ToList();
        _puzzleDir = puzzleDir;
        _play = play;
        AppBranding.Apply(this, "퍼즐 만들기", editor: true);
        Font = Theme.UiFont;
        Size = new Size(1180, 860);
        MinimumSize = new Size(900, 640);
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;

        var side = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, Width = 300, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoScroll = true, Padding = new Padding(12), BackColor = Color.White,
        };
        Button Btn(string text, EventHandler click) { var b = new Button { Text = text, AutoSize = true }; b.Click += click; return b; }
        Label Head(string text) => new() { Text = text, AutoSize = true, Font = Theme.UiBold, Margin = new Padding(3, 14, 3, 4) };
        FlowLayoutPanel Row(params Control[] cs) { var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty }; f.Controls.AddRange(cs); return f; }

        side.Controls.Add(Head("제목"));
        side.Controls.Add(_title);
        side.Controls.Add(Head("원본 이미지"));
        side.Controls.Add(Row(Btn("불러오기…", (_, _) => LoadImage(answer: false))));
        side.Controls.Add(_originalName);
        side.Controls.Add(Head("답안 이미지 (선택)"));
        side.Controls.Add(Row(Btn("불러오기…", (_, _) => LoadImage(answer: true)), _clearAnswer));
        side.Controls.Add(_answerName);
        BuildAnswerControls(side, Head);
        side.Controls.Add(Head("이미지 크기 (고정)"));
        side.Controls.Add(_preset);
        BuildFitControls(side, Head);
        side.Controls.Add(Head("종류별 설정 (선택)"));
        side.Controls.Add(new Label
        {
            AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(260, 0),
            Text = "퍼즐은 모든 종류로 플레이할 수 있습니다. 여기서 고른 종류의 설정이 함께 저장되고, 설정하지 않은 종류는 기본값으로 플레이합니다. 시험 플레이는 고른 종류로.",
        });
        side.Controls.Add(_mode);
        side.Controls.Add(_optionsHost);
        side.Controls.Add(Head("파일"));
        side.Controls.Add(_fileLabel);
        side.Controls.Add(Row(Btn("시험 플레이 (F5)", (_, _) => TestPlay()), Btn("저장 (Ctrl+S)", (_, _) => Save(saveAs: false))));
        side.Controls.Add(Row(Btn("다른 이름으로 저장…", (_, _) => Save(saveAs: true))));

        Controls.Add(_preview);
        Controls.Add(side);

        foreach (var p in ImagePreset.All) _preset.Items.Add(p);
        foreach (var m in _modules) _mode.Items.Add(m.Mode.DisplayName);
        _preset.SelectedIndexChanged += (_, _) => { ApplySource(); UpdateFitInfo(); _options?.SetImageSize(Preset); };
        _mode.SelectedIndexChanged += (_, _) => { _playMode = Module?.Mode.Id; SwitchMode(); };
        _clearAnswer.Click += (_, _) => SetAnswer(null, null);
        _preset.SelectedItem = ImagePreset.Square;
        if (_mode.Items.Count > 0) _mode.SelectedIndex = 0;
        UpdateFileLabel();

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F5) { TestPlay(); e.Handled = true; }
            else if (e.KeyData == (Keys.Control | Keys.S)) { Save(saveAs: false); e.Handled = true; }
        };
    }

    ImagePreset Preset => (ImagePreset)_preset.SelectedItem!;
    IPuzzleModule? Module => _mode.SelectedIndex < 0 ? null : _modules[_mode.SelectedIndex];

    /// <summary>시험 플레이 · 기본 플레이 방식. 설정 화면이 없는 종류에서 열었으면 그 종류</summary>
    string? _playMode;
    string? PlayMode => _playMode ?? Module?.Mode.Id;

    /// <summary>그 종류의 설정 화면 보이기 (새 퍼즐을 지금 플레이 화면의 종류로 시작할 때)</summary>
    public void SelectMode(string modeId)
    {
        int idx = _modules.ToList().FindIndex(m => m.Mode.Id == modeId);
        if (idx >= 0)
        {
            if (_mode.SelectedIndex == idx) SwitchMode();
            else _mode.SelectedIndex = idx;
        }
        _playMode = modeId;
    }

    /// <summary>지금 설정 화면의 값을 종류별 모음에 넣기</summary>
    void StashOptions()
    {
        if (_options == null || _optionsMode == null) return;
        _modeData[_optionsMode] = _options.SaveOptions();
        foreach (var key in _modeAssets.Keys.Where(k => k.StartsWith(_optionsMode + "/", StringComparison.Ordinal)).ToList()) _modeAssets.Remove(key);
        foreach (var (key, bytes) in _options.SaveAssets()) _modeAssets[key] = bytes;
    }

    void SwitchMode()
    {
        StashOptions();
        _optionsHost.Controls.Clear();
        _options?.Dispose();
        _options = Module?.CreateOptionsEditor();
        _optionsMode = Module?.Mode.Id;
        if (_options == null || _optionsMode == null) return;
        // 저장해 둔 값이 없으면 빈 값 → 종류별 기본값
        _options.LoadOptions(_modeData.TryGetValue(_optionsMode, out var data) ? data : new System.Text.Json.Nodes.JsonObject());
        _options.LoadAssets(_modeAssets);
        _options.Changed += () => _preview.Grid = _options.PreviewGrid;
        _options.SetImageSize(Preset);
        _options.ImageProvider = () => _original == null ? null : Imaging.ImageTools.Crop(_original, Preset, _preview.View);
        _options.AnswerProvider = () => _answer == null ? null : Imaging.ImageTools.Crop(_answer, Preset, AnswerView);
        _optionsHost.Controls.Add(_options);
        _preview.Grid = _options.PreviewGrid;
    }
}
