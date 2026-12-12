using System.Text.Json.Nodes;
using PuzzleBox.Core;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.LinkPix.Gui;

/// <summary>
/// 에디터 안의 Link-a-Pix 설정 (기획서 3.5): 크기, 색 수, 경로 최대 길이, 칸 색 방식, 기준 밝기 · 반전(블럭 칸 고르기).
/// 퍼즐 파일에는 설정만 저장. 미리보기는 예시 시드로 만든 퍼즐 (실제 경로는 플레이할 때 판 시드로 만듦).
/// 그림은 답안(없으면 원본). 팔레트 견본으로 어느 색이 블럭인지, 블럭 칸 비율을 보여 줌
/// </summary>
public sealed class LinkPixOptionsEditor : ModeOptionsEditor
{
    const int Steps = LinkPixOptions.AllBlocks / LinkPixOptions.ThresholdStep;
    readonly ComboBox _size = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    readonly NumericUpDown _colors = new() { Minimum = LinkPixOptions.MinColors, Maximum = LinkPixOptions.MaxColors, Value = 3, Width = 60 };
    readonly NumericUpDown _maxLen = new() { Minimum = LinkPixOptions.MinLength, Maximum = LinkPixOptions.MaxLengthLimit, Value = 8, Width = 60 };
    readonly ComboBox _method = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    readonly TrackBar _threshold = new() { Minimum = 0, Maximum = Steps, Value = Steps, TickFrequency = 2, SmallChange = 1, LargeChange = 2, Width = 150, AutoSize = false, Height = 30 };
    readonly Label _thresholdText = new() { AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
    readonly CheckBox _invert = new() { Text = "반전 (밝은 색을 블럭으로)", AutoSize = true };
    readonly PictureBox _swatches = new() { SizeMode = PictureBoxSizeMode.AutoSize, Margin = new Padding(3, 4, 3, 0) };
    readonly Label _density = new() { AutoSize = true };
    readonly PictureBox _preview = new() { Size = new Size(250, 250), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
    readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(260, 0) };
    readonly System.Windows.Forms.Timer _settle = new() { Interval = 250 };   // 기준 밝기를 끄는 동안은 다시 만들지 않음
    ImagePreset _preset = ImagePreset.Square;
    LinkPixBuilder.Result? _built;
    bool _loading;
    ulong _seed = 1;   // 미리보기용 예시 시드 (저장하지 않음)

    public LinkPixOptionsEditor()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        foreach (int n in LinkPixOptions.Sizes) _size.Items.Add($"가로 {n}칸");
        _size.SelectedIndex = 1;
        _method.Items.AddRange([LinkPixPage.MethodText(LinkPixMethod.Average), LinkPixPage.MethodText(LinkPixMethod.Quantize)]);
        _method.SelectedIndex = 0;
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        Control Row(string text, params Control[] c)
        {
            var f = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty, WrapContents = false };
            f.Controls.Add(new Label { Text = text, Width = 110, Margin = new Padding(3, 6, 3, 3) });
            f.Controls.AddRange(c);
            return f;
        }
        var again = new Button { Text = "다른 예시 보기", AutoSize = true };
        again.Click += (_, _) => { _seed = SeededRandom.NewSeed(); Build(); };
        var hint = new Label
        {
            Text = "기준 밝기보다 어두운 색(반전: 밝은 색)의 칸만 블럭, 나머지는 빈 배경. '모두'면 모든 칸이 블럭",
            AutoSize = true, MaximumSize = new Size(260, 0), ForeColor = Color.DimGray,
        };
        flow.Controls.AddRange([Row("크기", _size), Row("색 수", _colors), Row("경로 최대 길이", _maxLen), Row("칸 색 방식", _method),
            Row("기준 밝기", _threshold, _thresholdText), _invert, hint, Row("팔레트", _swatches), _density, again, _preview, _status]);
        Controls.Add(flow);
        _size.SelectedIndexChanged += (_, _) => OptionChanged();
        _colors.ValueChanged += (_, _) => OptionChanged();
        _maxLen.ValueChanged += (_, _) => OptionChanged();
        _method.SelectedIndexChanged += (_, _) => OptionChanged();
        _invert.CheckedChanged += (_, _) => OptionChanged();
        _threshold.ValueChanged += (_, _) => { ShowThreshold(); if (!_loading) { _settle.Stop(); _settle.Start(); } };
        _settle.Tick += (_, _) => { _settle.Stop(); OptionChanged(); };
        VisibleChanged += (_, _) => { if (Visible && _built == null) Build(); };
        ShowThreshold();
    }

    void ShowThreshold()
    {
        _thresholdText.Text = LinkPixPage.ThresholdText(_threshold.Value * LinkPixOptions.ThresholdStep);
        _invert.Enabled = _threshold.Value < Steps;   // '모두'면 반전은 의미 없음
    }

    void OptionChanged()
    {
        if (_loading) return;
        Build();
        OnChanged();
    }

    int Columns => LinkPixOptions.Sizes[Math.Max(0, _size.SelectedIndex)];
    LinkPixOptions Current => new(Columns, (int)_colors.Value, (int)_maxLen.Value, (LinkPixMethod)Math.Max(0, _method.SelectedIndex),
        _threshold.Value * LinkPixOptions.ThresholdStep, _invert.Checked);
    GridSize Grid => new(Columns, LinkPixOptions.RowsFor(Columns, _preset.Width, _preset.Height));

    void Build()
    {
        using var image = AnswerProvider?.Invoke() ?? ImageProvider?.Invoke();
        if (image == null) { _built = null; _status.Text = "이미지를 불러오면 만듭니다"; return; }
        Cursor = Cursors.WaitCursor;
        try { _built = LinkPixBuilder.Build(image, Current, _seed); }
        finally { Cursor = Cursors.Default; }
        ShowResult();
    }

    void ShowResult()
    {
        if (_built == null) return;
        var p = _built.Puzzle;
        _preview.Image?.Dispose();
        _preview.Image = LinkPixPreview.Render(p, _built.Palette);
        _swatches.Image?.Dispose();
        _swatches.Image = LinkPixPreview.Swatches(_built.Palette, _built.BlockColors);
        _density.Text = $"블럭 칸 {_built.Density:P0} ({p.BlockCount}/{p.Grid.Count}칸), 블럭 색 {_built.BlockColors.Count(b => b)}/{_built.Palette.Length}가지";
        int ones = p.Paths.Count(x => x.Length == 1);
        _status.Text = $"미리보기 (예시): {p.Grid.Columns}×{p.Grid.Rows}, 경로 {p.Paths.Count}개 (1칸 {ones}개), 색 {_built.Palette.Length}가지\n" +
            (_built.Unique ? "✓ 해가 하나" : "✗ 해가 하나인지 확인하지 못함: 크기나 길이를 바꾸세요") +
            "\n경로는 플레이할 때마다 새로 만들어집니다";
        _status.ForeColor = _built.Unique ? Color.FromArgb(39, 174, 96) : Color.FromArgb(192, 57, 43);
    }

    public override void SetImageSize(ImagePreset preset)
    {
        _preset = preset;
        if (!_loading && _built != null && _built.Puzzle.Grid != Grid) Build();   // 칸 수가 바뀔 때만 미리보기 다시 만듦
    }

    public override void LoadOptions(JsonObject data)
    {
        _loading = true;
        _settle.Stop();
        var o = LinkPixOptions.FromJson(data);
        _size.SelectedIndex = Math.Max(0, Array.IndexOf(LinkPixOptions.Sizes, o.Columns));
        _colors.Value = o.Colors;
        _maxLen.Value = o.MaxLength;
        _method.SelectedIndex = (int)o.Method;
        _threshold.Value = o.Threshold / LinkPixOptions.ThresholdStep;
        _invert.Checked = o.Invert;
        ShowThreshold();
        _loading = false;
        _built = null;
        if (Visible) Build();   // 보이지 않으면 처음 보일 때 미리보기
    }

    public override JsonObject SaveOptions() => Current.ToJson();

    public override GridSize? PreviewGrid => Grid;

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _settle.Dispose(); _preview.Image?.Dispose(); _swatches.Image?.Dispose(); }
        base.Dispose(disposing);
    }
}
