using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Picross.Gui;

/// <summary>
/// 에디터 안의 피크로스 설정 (기획서 3.4): 크기, 픽셀화 기준(밝기) · 반전.
/// 파일에는 설정만 저장하고, 정답 칸은 플레이할 때 같은 방법으로 픽셀화 → 여기서는 미리보기와
/// 해가 하나뿐인지 검사 결과만 보여 줌 (정할 수 없는 칸은 빨갛게). 픽셀화는 답안 그림(없으면 원본)에서
/// </summary>
public sealed class PicrossOptionsEditor : ModeOptionsEditor
{
    readonly ComboBox _size = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    readonly TrackBar _threshold = new()
    {
        Minimum = PicrossOptions.MinThresholdPercent / PicrossOptions.ThresholdStep,
        Maximum = PicrossOptions.MaxThresholdPercent / PicrossOptions.ThresholdStep,
        Value = 10, TickFrequency = 2, Width = 160, AutoSize = false, Height = 30,
    };
    readonly Label _thresholdText = new() { AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
    readonly CheckBox _invert = new() { Text = "반전 (밝은 곳을 칠함)", AutoSize = true };
    readonly PicrossPreview _preview = new();
    readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(260, 0) };
    ImagePreset _preset = ImagePreset.Square;
    bool _previewed, _loading;

    public PicrossOptionsEditor()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        foreach (int n in PicrossOptions.Sizes) _size.Items.Add($"가로 {n}칸");
        _size.SelectedIndex = 0;
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        Control Row(string text, params Control[] c)
        {
            var f = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            f.Controls.Add(new Label { Text = text, Width = 80, Margin = new Padding(3, 6, 3, 3) });
            f.Controls.AddRange(c);
            return f;
        }
        var again = new Button { Text = "미리보기 새로 고침", AutoSize = true };
        again.Click += (_, _) => UpdatePreview();
        flow.Controls.AddRange([Row("크기", _size), Row("기준 밝기", _threshold, _thresholdText), _invert, again,
            new Label { Text = "미리보기 (플레이할 때 그림에서 이대로 만듦)", AutoSize = true, ForeColor = Color.Gray }, _preview, _status]);
        Controls.Add(flow);
        _size.SelectedIndexChanged += (_, _) => SettingChanged();
        _threshold.ValueChanged += (_, _) => SettingChanged();
        _invert.CheckedChanged += (_, _) => SettingChanged();
        VisibleChanged += (_, _) => { if (Visible && !_previewed) UpdatePreview(); };
        UpdateThresholdText();
    }

    PicrossOptions Current => new(PicrossOptions.Sizes[Math.Max(0, _size.SelectedIndex)],
        PicrossOptions.PercentToThreshold(_threshold.Value * PicrossOptions.ThresholdStep), _invert.Checked);

    GridSize Grid => Current.Grid(_preset.Width, _preset.Height);

    void UpdateThresholdText() => _thresholdText.Text = $"{Current.ThresholdPercent}%";

    void SettingChanged()
    {
        UpdateThresholdText();
        if (_loading) return;
        UpdatePreview();
        OnChanged();
    }

    /// <summary>지금 설정으로 픽셀화한 미리보기 + 해가 하나뿐인지 검사 (정보만, 저장하지 않음)</summary>
    void UpdatePreview()
    {
        var grid = Grid;
        using var image = AnswerProvider?.Invoke() ?? ImageProvider?.Invoke();
        if (image == null)
        {
            _previewed = false;
            _status.Text = "이미지를 불러오면 미리보기를 보여 줍니다";
            _status.ForeColor = Color.Gray;
            _preview.Set(grid, new bool[grid.Count], []);
            return;
        }
        _previewed = true;
        var cells = PicrossPreview.Solution(image, Current, grid);
        var result = PicrossSolver.Solve(new PicrossClues(grid, cells));
        _preview.Set(grid, cells, result.Undetermined);
        int filled = cells.Count(c => c);
        _status.Text = $"{grid.Columns}×{grid.Rows}, 칠한 칸 {filled}개 ({filled * 100 / grid.Count}%)\n" +
            (result.Unique ? "✓ 해가 하나 (추측 없이 풀림)" : $"✗ 정할 수 없는 칸 {result.Undetermined.Length}개 (빨강): 기준 밝기 · 크기를 바꿔 보세요");
        _status.ForeColor = result.Unique ? Color.FromArgb(39, 174, 96) : Color.FromArgb(192, 57, 43);
    }

    public override void SetImageSize(ImagePreset preset)
    {
        _preset = preset;
        if (!_loading && Visible) UpdatePreview();
        else _previewed = false;
    }

    public override void LoadOptions(JsonObject data)
    {
        _loading = true;
        var o = PicrossOptions.FromJson(data);
        _size.SelectedIndex = Math.Max(0, Array.IndexOf(PicrossOptions.Sizes, o.Size));
        _threshold.Value = Math.Clamp(o.ThresholdPercent / PicrossOptions.ThresholdStep, _threshold.Minimum, _threshold.Maximum);
        _invert.Checked = o.Invert;
        _loading = false;
        UpdateThresholdText();
        if (Visible) UpdatePreview(); else _previewed = false;
    }

    public override JsonObject SaveOptions() => Current.ToJson();

    public override GridSize? PreviewGrid => Grid;
}
