using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Gui.Editor;

/// <summary>
/// 에디터: 맞춤 방식 — 원본 비율이 퍼즐 이미지 크기(고정)와 달라도 쓸 수 있게
/// 채우기(넘치는 부분 잘라냄) / 전체 보이기(남는 곳은 흐린 배경) / 늘이기(비율 무시).
/// 답안은 원본과 같은 맞춤 방식을 쓴다 (AnswerView).
/// </summary>
public sealed partial class PuzzleEditorForm
{
    static readonly (ImageFit Fit, string Name)[] Fits =
    [
        (ImageFit.Fill, "채우기 (넘치는 부분 잘라냄)"),
        (ImageFit.Fit, "전체 보이기 (남는 곳은 흐린 배경)"),
        (ImageFit.Stretch, "늘이기 (비율 무시)"),
    ];

    readonly ComboBox _fit = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    readonly Label _fitInfo = new() { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(260, 0) };

    ImageFit CurrentFit => Fits[Math.Max(0, _fit.SelectedIndex)].Fit;

    void BuildFitControls(FlowLayoutPanel side, Func<string, Label> head)
    {
        side.Controls.Add(head("맞춤 방식 (원본 비율이 다를 때)"));
        foreach (var f in Fits) _fit.Items.Add(f.Name);
        _fit.SelectedIndex = 0;
        _fit.SelectedIndexChanged += (_, _) =>
        {
            _preview.View = _preview.View with { Fit = CurrentFit };
            ApplySource();
            UpdateFitInfo();
        };
        side.Controls.Add(_fit);
        side.Controls.Add(_fitInfo);
    }

    /// <summary>새 이미지: 확대 없이 가운데, 지금 맞춤 방식으로</summary>
    CropView StartView => CropView.Center with { Fit = CurrentFit };

    /// <summary>원본 비율과 퍼즐 크기가 얼마나 다른지 안내</summary>
    void UpdateFitInfo()
    {
        if (_original == null) { _fitInfo.Text = ""; return; }
        double loss = ImageTools.FillLoss(_original.Size, Preset.Aspect);
        if (loss < 0.005) { _fitInfo.Text = "원본 비율이 퍼즐 크기와 같습니다."; return; }
        _fitInfo.Text = CurrentFit switch
        {
            ImageFit.Fill => $"원본의 {loss:P0}가 잘립니다. 끌어서 보일 곳을 고르세요.",
            ImageFit.Fit => $"퍼즐의 {loss:P0}가 흐린 배경입니다.",
            _ => $"그림이 {1 / (1 - loss):0.##}배 늘어납니다.",
        };
    }
}
