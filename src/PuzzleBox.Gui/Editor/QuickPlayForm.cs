using System.Text.Json.Nodes;
using PuzzleBox.Core;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Gui.Editor;

/// <summary>이미지로 바로 플레이할 퍼즐: 문서 · 플레이할 종류 · 퍼즐 파일로도 저장할지</summary>
public sealed record QuickPlayResult(PuzzleDocument Document, string ModeId, bool SaveToFile);

/// <summary>
/// 이미지로 바로 플레이: 이미지를 고른 뒤 이 창에서 퍼즐을 설정하고 곧바로 플레이 (퍼즐 파일을 먼저 만들 필요 없음).
/// 자르기(끌기 · 휠) · 이미지 크기 · 맞춤 방식 · 퍼즐 종류와 그 종류의 설정 (에디터와 같은 설정 화면).
/// 답안 이미지 · 실루엣 등 자세한 설정은 퍼즐 만들기(에디터)에서
/// </summary>
public sealed class QuickPlayForm : Form
{
    static readonly (ImageFit Fit, string Name)[] Fits =
    [
        (ImageFit.Fill, "채우기 (넘치는 부분 잘라냄)"),
        (ImageFit.Fit, "전체 보이기 (남는 곳은 흐린 배경)"),
        (ImageFit.Stretch, "늘이기 (비율 무시)"),
    ];

    readonly IReadOnlyList<IPuzzleModule> _modules;
    readonly CropPreview _preview = new() { Dock = DockStyle.Fill };
    readonly TextBox _title = new() { Width = 260 };
    readonly Label _imageName = new() { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(260, 0) };
    readonly ComboBox _preset = Combo(), _fit = Combo(), _mode = Combo();
    readonly Label _fitInfo = new() { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(260, 0) };
    readonly Panel _optionsHost = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(260, 10) };
    readonly CheckBox _save = new() { Text = "퍼즐 파일로도 저장 (다음에 이어 하기)", AutoSize = true, Margin = new Padding(3, 14, 3, 4) };
    readonly Label _answerName = new() { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(260, 0), Text = "없음 (틀린그림 · 실루엣에 씀)" };
    readonly Button _clearAnswer = new() { Text = "빼기", AutoSize = true, Enabled = false };
    Bitmap _image;
    Bitmap? _answer;   // 답안 (선택): 원본과 같은 자르기로
    ModeOptionsEditor? _options;

    public QuickPlayResult? Result { get; private set; }

    static ComboBox Combo() => new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };

    QuickPlayForm(IReadOnlyList<IPuzzleModule> modules, Bitmap image, string fileName, string? modeId)
    {
        _modules = modules;
        _image = image;
        AppBranding.Apply(this, "이미지로 플레이", editor: true);
        Font = Theme.UiFont;
        Size = new Size(1100, 780);
        MinimumSize = new Size(860, 600);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        var side = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, Width = 300, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoScroll = true, Padding = new Padding(12), BackColor = Color.White,
        };
        Label Head(string text) => new() { Text = text, AutoSize = true, Font = Theme.UiBold, Margin = new Padding(3, 14, 3, 4) };
        Button Btn(string text, Action click, bool bold = false)
        {
            var b = new Button { Text = text, AutoSize = true, Font = bold ? Theme.UiBold : Theme.UiFont, Padding = new Padding(6, 2, 6, 2) };
            b.Click += (_, _) => click();
            return b;
        }
        var play = Btn("플레이 (Enter)", Play, bold: true);
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 8, 0, 0) };
        buttons.Controls.AddRange([play, Btn("취소", Close)]);

        var answerRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        answerRow.Controls.AddRange([Btn("불러오기…", LoadAnswer), _clearAnswer]);
        _clearAnswer.Click += (_, _) => SetAnswer(null, null);
        side.Controls.AddRange([Head("이미지"), _imageName, Btn("다른 이미지…", ChangeImage),
            Head("답안 이미지 (선택)"), answerRow, _answerName, Head("제목"), _title,
            Head("이미지 크기 (고정)"), _preset, Head("맞춤 방식 (원본 비율이 다를 때)"), _fit, _fitInfo,
            Head("퍼즐 종류"), _mode, _optionsHost, _save, buttons,
            new Label { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(260, 0), Margin = new Padding(3, 10, 3, 0),
                Text = "미리보기를 끌거나 휠로 보일 곳을 고르세요.\n답안 위치 맞춤 · 실루엣 같은 자세한 설정은 파일 › 새 퍼즐 만들기에서." }]);
        Controls.Add(_preview);
        Controls.Add(side);
        AcceptButton = play;

        foreach (var p in ImagePreset.All) _preset.Items.Add(p);
        foreach (var f in Fits) _fit.Items.Add(f.Name);
        foreach (var m in modules) _mode.Items.Add(m.Mode.DisplayName);
        _fit.SelectedIndex = 0;
        SetImage(image, fileName);
        _preset.SelectedIndexChanged += (_, _) => { ApplySource(); _options?.SetImageSize(Preset); };
        _fit.SelectedIndexChanged += (_, _) => { _preview.View = _preview.View with { Fit = CurrentFit }; ApplySource(); };
        _mode.SelectedIndexChanged += (_, _) => SwitchMode();
        int idx = modules.ToList().FindIndex(m => m.Mode.Id == modeId);
        _mode.SelectedIndex = Math.Max(0, idx);
    }

    /// <summary>이미지 파일로 설정 창 열기. 플레이를 누르면 결과, 취소하거나 이미지를 못 읽으면 null</summary>
    public static QuickPlayResult? Ask(IWin32Window owner, IReadOnlyList<IPuzzleModule> modules, string imagePath, string? modeId)
    {
        var image = LoadImage(owner, imagePath);
        if (image == null || modules.Count == 0) { image?.Dispose(); return null; }
        using var form = new QuickPlayForm(modules, image, imagePath, modeId);
        form.ShowDialog(owner);
        return form.Result;
    }

    public const string ImageFilter = "이미지 (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif";
    public static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif"];
    public static bool IsImageFile(string path) => ImageExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    static Bitmap? LoadImage(IWin32Window? owner, string path)
    {
        try { return ImageTools.Load(File.ReadAllBytes(path)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException)
        {
            MessageBox.Show(owner, $"이미지를 열 수 없습니다: {e.Message}", "이미지로 플레이", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }
    }

    ImagePreset Preset => (ImagePreset)_preset.SelectedItem!;
    ImageFit CurrentFit => Fits[Math.Max(0, _fit.SelectedIndex)].Fit;
    IPuzzleModule? Module => _mode.SelectedIndex < 0 ? null : _modules[_mode.SelectedIndex];

    void SetImage(Bitmap image, string path)
    {
        _image = image;
        _imageName.Text = $"{Path.GetFileName(path)}  ({image.Width}×{image.Height})";
        _title.Text = Path.GetFileNameWithoutExtension(path);
        _preset.SelectedItem = ImagePreset.Nearest(image.Width, image.Height);
        _preview.View = CropView.Center with { Fit = CurrentFit };
        ApplySource();
        _options?.SetImageSize(Preset);
    }

    void ChangeImage()
    {
        using var dlg = new OpenFileDialog { Filter = ImageFilter, Title = "이미지" };
        if (dlg.ShowDialog(this) != DialogResult.OK || LoadImage(this, dlg.FileName) is not { } image) return;
        var old = _image;
        SetImage(image, dlg.FileName);
        old.Dispose();
    }

    void LoadAnswer()
    {
        using var dlg = new OpenFileDialog { Filter = ImageFilter, Title = "답안 이미지" };
        if (dlg.ShowDialog(this) == DialogResult.OK && LoadImage(this, dlg.FileName) is { } image) SetAnswer(image, dlg.FileName);
    }

    void SetAnswer(Bitmap? answer, string? path)
    {
        _answer?.Dispose();
        _answer = answer;
        _clearAnswer.Enabled = answer != null;
        _answerName.Text = answer == null ? "없음 (틀린그림 · 실루엣에 씀)" : $"{Path.GetFileName(path)}  ({answer.Width}×{answer.Height})";
        if (answer != null && answer.Width * _image.Height != answer.Height * _image.Width)
            _answerName.Text += "\n⚠ 원본과 비율이 달라 어긋날 수 있음";
    }

    void ApplySource()
    {
        _preview.SetSource(_image, Preset.Aspect);
        double loss = ImageTools.FillLoss(_image.Size, Preset.Aspect);
        _fitInfo.Text = loss < 0.005 ? "원본 비율이 퍼즐 크기와 같습니다." : CurrentFit switch
        {
            ImageFit.Fill => $"원본의 {loss:P0}가 잘립니다. 끌어서 보일 곳을 고르세요.",
            ImageFit.Fit => $"퍼즐의 {loss:P0}가 흐린 배경입니다.",
            _ => $"그림이 {1 / (1 - loss):0.##}배 늘어납니다.",
        };
    }

    /// <summary>고른 종류의 설정 화면 (설정 화면이 없는 종류는 기본값으로 플레이)</summary>
    void SwitchMode()
    {
        _optionsHost.Controls.Clear();
        _options?.Dispose();
        _options = Module?.CreateOptionsEditor();
        _preview.Grid = null;
        if (_options == null) return;
        _options.LoadOptions(new JsonObject());
        _options.Changed += () => _preview.Grid = _options.PreviewGrid;
        _options.SetImageSize(Preset);
        _options.ImageProvider = () => ImageTools.Crop(_image, Preset, _preview.View);
        _options.AnswerProvider = () => _answer == null ? null : ImageTools.Crop(_answer, Preset, _preview.View);
        _optionsHost.Controls.Add(_options);
        _preview.Grid = _options.PreviewGrid;
    }

    void Play()
    {
        if (Module is not { } module) return;
        var preset = Preset;
        var doc = new PuzzleDocument
        {
            ModeId = module.Mode.Id, Seed = SeededRandom.NewSeed(), Title = _title.Text.Trim(),
            ImageWidth = preset.Width, ImageHeight = preset.Height,
            Silhouette = _answer == null ? new SilhouetteStyle(SilhouetteKind.None) : new SilhouetteStyle(),
        };
        Cursor = Cursors.WaitCursor;
        try
        {
            if (_options != null)
            {
                var data = _options.SaveOptions();
                if (data.Count > 0) doc.Modes[module.Mode.Id] = data;
                foreach (var (key, bytes) in _options.SaveAssets()) doc.Assets[key] = bytes;
            }
            using var cropped = ImageTools.Crop(_image, preset, _preview.View);
            doc.Assets[AssetNames.Original] = ImageTools.ToPng(cropped);
            using (var thumb = ImageTools.Thumbnail(cropped)) doc.Assets[AssetNames.Thumbnail] = ImageTools.ToPng(thumb);
            if (_answer != null)
                using (var answer = ImageTools.Crop(_answer, preset, _preview.View)) doc.Assets[AssetNames.Answer] = ImageTools.ToPng(answer);
        }
        finally { Cursor = Cursors.Default; }
        Result = new QuickPlayResult(doc, module.Mode.Id, _save.Checked);
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _image.Dispose(); _answer?.Dispose(); _options?.Dispose(); }
        base.Dispose(disposing);
    }
}
