using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Editor;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Picross.Gui;

/// <summary>
/// 에디터 안의 피크로스 설정 (기획서 3.4): 크기, 픽셀화 기준(밝기) · 반전, 칸 단위 수동 수정,
/// 해가 하나뿐인지 검사 (아니면 수정할 칸을 빨갛게). 픽셀화는 답안 그림(없으면 원본)에서
/// </summary>
public sealed class PicrossOptionsEditor : ModeOptionsEditor
{
    readonly ComboBox _size = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    readonly TrackBar _threshold = new() { Minimum = 5, Maximum = 95, Value = 50, TickFrequency = 10, Width = 160, AutoSize = false, Height = 30 };
    readonly CheckBox _invert = new() { Text = "반전 (밝은 곳을 칠함)", AutoSize = true };
    readonly PicrossEditGrid _edit = new();
    readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(260, 0) };
    ImagePreset _preset = ImagePreset.Square;
    GridSize _grid = new(10, 10);
    bool[]? _cells;
    bool _loading;

    public PicrossOptionsEditor()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        foreach (int n in PicrossOptions.Sizes) _size.Items.Add($"가로 {n}칸");
        _size.SelectedIndex = 0;
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        Control Row(string text, Control c)
        {
            var f = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            f.Controls.Add(new Label { Text = text, Width = 80, Margin = new Padding(3, 6, 3, 3) });
            f.Controls.Add(c);
            return f;
        }
        var again = new Button { Text = "다시 픽셀화", AutoSize = true };
        again.Click += (_, _) => Repixelate();
        flow.Controls.AddRange([Row("크기", _size), Row("기준 밝기", _threshold), _invert, again,
            new Label { Text = "칸을 눌러 직접 고칠 수 있습니다", AutoSize = true, ForeColor = Color.Gray }, _edit, _status]);
        Controls.Add(flow);
        _size.SelectedIndexChanged += (_, _) => { if (!_loading) Repixelate(); };
        _threshold.ValueChanged += (_, _) => { if (!_loading) Repixelate(); };
        _invert.CheckedChanged += (_, _) => { if (!_loading) Repixelate(); };
        _edit.CellsEdited += () => { Check(); OnChanged(); };
        VisibleChanged += (_, _) => { if (Visible && _cells == null) Repixelate(); };
    }

    int Columns => PicrossOptions.Sizes[Math.Max(0, _size.SelectedIndex)];

    void Repixelate()
    {
        _grid = new GridSize(Columns, PicrossOptions.RowsFor(Columns, _preset.Width, _preset.Height));
        using var image = AnswerProvider?.Invoke() ?? ImageProvider?.Invoke();
        if (image == null) { _cells = null; _status.Text = "이미지를 불러오면 픽셀화합니다"; _edit.Set(_grid, new bool[_grid.Count], []); return; }
        float t = _threshold.Value / 100f;
        _cells = Pixelate.Average(image, _grid).Select(c => Pixelate.Luminance(c) < t != _invert.Checked).ToArray();
        Check();
        OnChanged();
    }

    void Check()
    {
        if (_cells == null) return;
        var result = PicrossSolver.Solve(new PicrossClues(_grid, _cells));
        _edit.Set(_grid, _cells, result.Undetermined);
        int filled = _cells.Count(c => c);
        _status.Text = $"{_grid.Columns}×{_grid.Rows}, 칠한 칸 {filled}개 ({filled * 100 / _grid.Count}%)\n" +
            (result.Unique ? "✓ 해가 하나 (추측 없이 풀림)" : $"✗ 정할 수 없는 칸 {result.Undetermined.Length}개 (빨강): 칸을 고치거나 기준을 바꾸세요");
        _status.ForeColor = result.Unique ? Color.FromArgb(39, 174, 96) : Color.FromArgb(192, 57, 43);
    }

    public override void SetImageSize(ImagePreset preset)
    {
        _preset = preset;
        if (!_loading && _cells != null && PicrossOptions.RowsFor(Columns, preset.Width, preset.Height) != _grid.Rows) Repixelate();   // 칸 수가 바뀔 때만
    }

    public override void LoadOptions(JsonObject data)
    {
        _loading = true;
        var o = PicrossOptions.FromJson(data);
        int i = Array.IndexOf(PicrossOptions.Sizes, o.Size);
        _size.SelectedIndex = i < 0 ? 0 : i;
        _threshold.Value = (int)Math.Round(o.Threshold * 100);
        _invert.Checked = o.Invert;
        _grid = o.Grid(_preset.Width, _preset.Height);
        _cells = o.Solution(_grid);
        _loading = false;
        if (_cells != null) Check();
    }

    public override JsonObject SaveOptions()
    {
        if (_cells == null) Repixelate();
        return new PicrossOptions(Columns, _grid.Rows, _threshold.Value / 100f, _invert.Checked,
            _cells == null ? null : CellMask.Encode(_cells)).ToJson();
    }

    public override GridSize? PreviewGrid => _grid;
}
