using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Gui.Editor;

/// <summary>
/// 에디터: 답안 이미지 · 실루엣 (기획서 4.2)
///   미리보기: 원본 / 실루엣(플레이 화면) / 답안 / 답안 위치 맞춤(겹쳐 보며 끌기 · 휠로 보정)
///   실루엣 방식 · 기준 · 명암 (답안이 있을 때만)
/// 답안은 원본과 같은 자르기에 위치 보정(_answerOffset)을 더해 자른다.
/// </summary>
public sealed partial class PuzzleEditorForm
{
    enum PreviewMode { Original, Silhouette, Answer, Align }

    readonly ComboBox _previewMode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    readonly ComboBox _silKind = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    readonly TrackBar _silThreshold = new() { Minimum = 5, Maximum = 95, Value = 50, TickStyle = TickStyle.None, Width = 260, Height = 30 };
    readonly TrackBar _silShade = new() { Minimum = 0, Maximum = 100, Value = 30, TickStyle = TickStyle.None, Width = 260, Height = 30 };
    readonly List<Control> _answerOnly = new();
    /// <summary>답안 위치 보정: 원본 자르기 중심에 더할 이동(0~1 비율)과 확대 배율</summary>
    (double Dx, double Dy, double Zoom) _answerOffset = (0, 0, 1);

    static readonly (SilhouetteKind Kind, string Name)[] SilhouetteKinds =
    [
        (SilhouetteKind.OutlineShade, "윤곽선 + 옅은 명암 (기본)"),
        (SilhouetteKind.Outline, "윤곽선"),
        (SilhouetteKind.Shade, "짙은 명암"),
        (SilhouetteKind.Solid, "단색"),
    ];

    void BuildAnswerControls(FlowLayoutPanel side, Func<string, Label> head)
    {
        side.Controls.Add(head("미리보기"));
        _previewMode.Items.AddRange(["원본", "실루엣 (플레이 화면)", "답안", "답안 위치 맞춤 (겹쳐 보기)"]);
        _previewMode.SelectedIndex = 0;
        side.Controls.Add(_previewMode);

        var silHead = head("실루엣 (답안이 있을 때)");
        side.Controls.Add(silHead);
        foreach (var (_, name) in SilhouetteKinds) _silKind.Items.Add(name);
        _silKind.SelectedIndex = 0;
        var thLabel = new Label { Text = "기준 (단색: 밝기 · 윤곽선: 선 세기)", AutoSize = true, ForeColor = Theme.Muted };
        var shLabel = new Label { Text = "명암 진하기", AutoSize = true, ForeColor = Theme.Muted };
        side.Controls.AddRange([_silKind, thLabel, _silThreshold, shLabel, _silShade]);
        _answerOnly.AddRange([_previewMode, _silKind, _silThreshold, _silShade]);

        _previewMode.SelectedIndexChanged += (_, _) => ApplySource();
        _silKind.SelectedIndexChanged += (_, _) => { if (Mode == PreviewMode.Silhouette) ApplySource(); };
        _silThreshold.ValueChanged += (_, _) => { if (Mode == PreviewMode.Silhouette) ApplySource(); };
        _silShade.ValueChanged += (_, _) => { if (Mode == PreviewMode.Silhouette) ApplySource(); };
        _preview.ViewChanged += OnPreviewViewChanged;
        UpdateAnswerControls();
    }

    PreviewMode Mode => _answer == null ? PreviewMode.Original : (PreviewMode)_previewMode.SelectedIndex;

    SilhouetteStyle CurrentSilhouette =>
        new(SilhouetteKinds[Math.Max(0, _silKind.SelectedIndex)].Kind, _silThreshold.Value / 100f, _silShade.Value / 100f);

    void LoadSilhouette(SilhouetteStyle s)
    {
        int i = Array.FindIndex(SilhouetteKinds, k => k.Kind == s.Kind);
        _silKind.SelectedIndex = Math.Max(0, i);
        _silThreshold.Value = Math.Clamp((int)Math.Round(s.Threshold * 100), _silThreshold.Minimum, _silThreshold.Maximum);
        _silShade.Value = Math.Clamp((int)Math.Round(s.ShadeAmount * 100), _silShade.Minimum, _silShade.Maximum);
    }

    /// <summary>답안 자르기 = 원본 자르기 + 위치 보정</summary>
    CropView AnswerView
    {
        get
        {
            var v = _preview.View;
            return v with { Zoom = v.Zoom * _answerOffset.Zoom, CenterX = v.CenterX + _answerOffset.Dx, CenterY = v.CenterY + _answerOffset.Dy };
        }
    }

    void UpdateAnswerControls()
    {
        foreach (var c in _answerOnly) c.Enabled = _answer != null;
    }

    /// <summary>미리보기 원본 · 필터 · 겹쳐 보기를 지금 모드로</summary>
    void ApplySource()
    {
        var mode = Mode;
        _preview.EditOverlay = mode == PreviewMode.Align;
        _preview.Filter = mode == PreviewMode.Silhouette ? CreateSilhouetteFilter(CurrentSilhouette) : null;
        _preview.SetOverlay(mode == PreviewMode.Align ? _answer : null, AnswerView);
        _preview.SetSource(mode == PreviewMode.Answer ? _answer : _original, Preset.Aspect);
    }

    static Func<Bitmap, Bitmap> CreateSilhouetteFilter(SilhouetteStyle style) => bmp => Silhouette.Render(bmp, style);

    void OnPreviewViewChanged()
    {
        if (Mode != PreviewMode.Align) return;
        var v = _preview.View;
        var o = _preview.OverlayView;
        _answerOffset = (o.CenterX - v.CenterX, o.CenterY - v.CenterY, o.Zoom / v.Zoom);
    }
}
