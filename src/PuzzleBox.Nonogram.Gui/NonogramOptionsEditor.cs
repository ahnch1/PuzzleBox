using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Imaging;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Nonogram.Gui;

/// <summary>
/// 에디터 안의 노노그램 설정 (기획서 3.4): 크기, 방식(평균 · 양자화), 양자화 색 수, 기준 밝기 · 반전.
/// 파일에는 설정만 저장하고, 정답 칸은 플레이할 때 같은 방법으로 만듦 → 여기서는 미리보기, 블럭 밀도,
/// (양자화면) 팔레트와 칠하는 색, 해가 하나뿐인지 검사 결과만 보여 줌 (정할 수 없는 칸은 빨갛게).
/// 그림은 답안(없으면 원본)
/// </summary>
public sealed class NonogramOptionsEditor : ModeOptionsEditor
{
    readonly ComboBox _size = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    readonly ComboBox _method = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    readonly NumericUpDown _colors = new() { Minimum = NonogramOptions.MinColors, Maximum = NonogramOptions.MaxColors, Value = 4, Width = 60 };
    readonly TrackBar _threshold = new()
    {
        Minimum = NonogramOptions.MinThresholdPercent / NonogramOptions.ThresholdStep,
        Maximum = NonogramOptions.MaxThresholdPercent / NonogramOptions.ThresholdStep,
        Value = 10, TickFrequency = 2, Width = 160, AutoSize = false, Height = 30,
    };
    readonly Label _thresholdText = new() { AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
    readonly CheckBox _invert = new() { Text = "반전 (밝은 곳을 칠함)", AutoSize = true };
    readonly NonogramPreview _preview = new();
    readonly Label _paletteCaption = new() { Text = "양자화 색 (밝은 색부터, 숫자 = 밝기 %, ■ = 칠하는 색)", AutoSize = true, ForeColor = Color.Gray };
    readonly NonogramPalette _palette = new();
    readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(260, 0) };
    ImagePreset _preset = ImagePreset.Square;
    bool _previewed, _loading;
    // 양자화 캐시: 같은 그림 · 격자 · 색 수면 기준 밝기 · 반전만 바꿔 다시 씀
    (long Sign, GridSize Grid, int Colors)? _quantizedFor;
    BlockImage? _quantized;

    public NonogramOptionsEditor()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        foreach (int n in NonogramOptions.Sizes) _size.Items.Add($"가로 {n}칸");
        _size.SelectedIndex = 0;
        _method.Items.AddRange(["평균", "양자화"]);   // NonogramMethod 순서
        _method.SelectedIndex = (int)new NonogramOptions().Method;
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        Control Row(string text, params Control[] c)
        {
            var f = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            f.Controls.Add(new Label { Text = text, Width = 80, Margin = new Padding(3, 6, 3, 3) });
            f.Controls.AddRange(c);
            return f;
        }
        var again = new Button { Text = "미리보기 새로 고침", AutoSize = true };
        again.Click += (_, _) => { _quantizedFor = null; UpdatePreview(); };
        var help = new Label
        {
            AutoSize = true, MaximumSize = new Size(260, 0), ForeColor = Color.Gray,
            Text = "평균: 칸 평균 밝기가 기준보다 어두운 칸을 칠함\n양자화: 그림을 색 수만큼 줄이고, 기준보다 어두운 색의 칸을 칠함 (기준으로 칠할 색 · 밀도 조절)",
        };
        flow.Controls.AddRange([Row("크기", _size), Row("방식", _method), Row("색 수", _colors), Row("기준 밝기", _threshold, _thresholdText),
            _invert, help, again,
            new Label { Text = "미리보기 (플레이할 때 그림에서 이대로 만듦)", AutoSize = true, ForeColor = Color.Gray }, _preview,
            _paletteCaption, _palette, _status]);
        Controls.Add(flow);
        _size.SelectedIndexChanged += (_, _) => SettingChanged();
        _method.SelectedIndexChanged += (_, _) => SettingChanged();
        _colors.ValueChanged += (_, _) => SettingChanged();
        _threshold.ValueChanged += (_, _) => SettingChanged();
        _invert.CheckedChanged += (_, _) => SettingChanged();
        VisibleChanged += (_, _) => { if (Visible && !_previewed) UpdatePreview(); };
        UpdateControls();
    }

    NonogramOptions Current => new(NonogramOptions.Sizes[Math.Max(0, _size.SelectedIndex)],
        NonogramOptions.PercentToThreshold(_threshold.Value * NonogramOptions.ThresholdStep), _invert.Checked,
        (NonogramMethod)Math.Max(0, _method.SelectedIndex), (int)_colors.Value);

    GridSize Grid => Current.Grid(_preset.Width, _preset.Height);

    /// <summary>기준 밝기 글자, 방식에 따라 색 수 · 팔레트 켜고 끄기</summary>
    void UpdateControls()
    {
        _thresholdText.Text = $"{Current.ThresholdPercent}%";
        bool quantize = Current.Method == NonogramMethod.Quantize;
        _colors.Enabled = quantize;
        _paletteCaption.Visible = _palette.Visible = quantize;
    }

    void SettingChanged()
    {
        UpdateControls();
        if (_loading) return;
        UpdatePreview();
        OnChanged();
    }

    /// <summary>지금 설정으로 만든 미리보기 + 밀도 + 해가 하나뿐인지 검사 (정보만, 저장하지 않음)</summary>
    void UpdatePreview()
    {
        var grid = Grid;
        var o = Current;
        using var image = AnswerProvider?.Invoke() ?? ImageProvider?.Invoke();
        if (image == null)
        {
            _previewed = false;
            _status.Text = "이미지를 불러오면 미리보기를 보여 줍니다";
            _status.ForeColor = Color.Gray;
            _preview.Set(grid, new bool[grid.Count], []);
            _palette.Set([], []);
            return;
        }
        _previewed = true;
        bool[] cells;
        string colorInfo = "";
        if (o.Method == NonogramMethod.Quantize)
        {
            var key = (Sign(image), grid, o.Colors);
            if (_quantized == null || _quantizedFor != key) { _quantized = NonogramPreview.Quantize(image, o, grid); _quantizedFor = key; }
            cells = o.Solution(_quantized);
            var blockColors = o.BlockColors(_quantized);
            _palette.Set(_quantized.Palette, blockColors);
            colorInfo = $", 칠하는 색 {blockColors.Count(b => b)}/{blockColors.Length}";
        }
        else cells = NonogramPreview.Solution(image, o, grid);
        var result = NonogramSolver.Solve(new NonogramClues(grid, cells));
        _preview.Set(grid, cells, result.Undetermined);
        int filled = cells.Count(c => c);
        _status.Text = $"{grid.Columns}×{grid.Rows}, 블럭 밀도 {NonogramOptions.DensityPercent(cells)}% (칠한 칸 {filled}개{colorInfo})\n" +
            (result.Unique ? "✓ 해가 하나 (추측 없이 풀림)" : $"✗ 정할 수 없는 칸 {result.Undetermined.Length}개 (빨강): 기준 밝기 · 크기 · 색 수를 바꿔 보세요");
        _status.ForeColor = result.Unique ? Color.FromArgb(39, 174, 96) : Color.FromArgb(192, 57, 43);
    }

    /// <summary>그림이 바뀌었는지 가볍게 알아보는 값 (16×16 점 표본 + 크기)</summary>
    static long Sign(Bitmap image)
    {
        long h = image.Width * 31L + image.Height;
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                h = h * 1_000_003 + image.GetPixel((2 * x + 1) * image.Width / 32, (2 * y + 1) * image.Height / 32).ToArgb();
        return h;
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
        var o = NonogramOptions.FromJson(data);
        _size.SelectedIndex = Math.Max(0, Array.IndexOf(NonogramOptions.Sizes, o.Size));
        _method.SelectedIndex = (int)o.Method;
        _colors.Value = o.Colors;
        _threshold.Value = Math.Clamp(o.ThresholdPercent / NonogramOptions.ThresholdStep, _threshold.Minimum, _threshold.Maximum);
        _invert.Checked = o.Invert;
        _loading = false;
        UpdateControls();
        if (Visible) UpdatePreview(); else _previewed = false;
    }

    public override JsonObject SaveOptions() => Current.ToJson();

    public override GridSize? PreviewGrid => Grid;
}
