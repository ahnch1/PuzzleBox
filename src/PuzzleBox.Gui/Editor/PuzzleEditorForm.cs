using PuzzleBox.Core.Model;

namespace PuzzleBox.Gui.Editor;

/// <summary>
/// 기본 퍼즐 에디터 (기획서 6.1): 원본 · 답안 이미지 불러오기, 자르기 · 위치 맞춤, 이미지 크기,
/// 퍼즐 종류 · 크기 선택, 시험 플레이, 암호화 저장, 저장한 퍼즐 다시 열어 수정.
/// 화면 배치는 이 파일, 이미지 · 저장 처리는 PuzzleEditorForm.Document.cs
/// </summary>
public sealed partial class PuzzleEditorForm : Form
{
    readonly IReadOnlyList<IPuzzleModule> _modules;
    readonly string _puzzleDir;
    readonly Action<PuzzleDocument> _play;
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

    public PuzzleEditorForm(IReadOnlyList<IPuzzleModule> modules, string puzzleDir, Action<PuzzleDocument> play)
    {
        _modules = modules.Where(m => m.CreateOptionsEditor() != null).ToList();
        _puzzleDir = puzzleDir;
        _play = play;
        Text = "퍼즐 만들기";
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
        side.Controls.Add(Head("퍼즐 종류"));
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
        _preset.SelectedIndexChanged += (_, _) => { ApplySource(); _options?.SetImageSize(Preset); };
        _mode.SelectedIndexChanged += (_, _) => SwitchMode();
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

    void SwitchMode(System.Text.Json.Nodes.JsonObject? data = null)
    {
        _optionsHost.Controls.Clear();
        _options?.Dispose();
        _options = Module?.CreateOptionsEditor();
        if (_options == null) return;
        _options.LoadOptions(data ?? new System.Text.Json.Nodes.JsonObject());   // 빈 값 → 종류별 기본값
        _options.Changed += () => _preview.Grid = _options.PreviewGrid;
        _options.SetImageSize(Preset);
        _options.ImageProvider = () => _original == null ? null : Imaging.ImageTools.Crop(_original, Preset, _preview.View);
        _options.AnswerProvider = () => _answer == null ? null : Imaging.ImageTools.Crop(_answer, Preset, AnswerView);
        _optionsHost.Controls.Add(_options);
        _preview.Grid = _options.PreviewGrid;
    }
}
