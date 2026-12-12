using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Imaging;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Gui.Editor;

/// <summary>격자 에디터 값: 크기 · 체크 하나 · 그림 방식(원본 / 양자화 블럭 수 · 색 수)</summary>
public sealed record GridEditorValues(GridSize Grid, bool Check = false, ImageStyle Style = ImageStyle.Original, int QuantSize = 32, int QuantColors = 8);

/// <summary>격자 크기 설정 (가로 × 세로, square면 한 값) + 선택 체크 하나 + 선택 그림 방식. 회전 · 슬라이딩 등 격자 퍼즐 공용</summary>
public sealed class GridOptionsEditor : ModeOptionsEditor
{
    readonly NumericUpDown _cols, _rows;
    readonly Label _info = new() { AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(3, 6, 3, 3) };
    readonly bool _square;
    readonly Func<JsonObject, GridEditorValues> _read;
    readonly Func<GridEditorValues, JsonObject> _write;
    readonly CheckBox? _check;
    readonly ImageStyleControls? _style;
    ImagePreset? _preset;

    /// <param name="check">체크 상자 글 (null이면 없음, 값은 GridEditorValues.Check)</param>
    /// <param name="imageStyle">그림 방식(원본 / 양자화) 고르기를 보일지</param>
    public GridOptionsEditor(int min, int max, bool square, Func<JsonObject, GridEditorValues> read, Func<GridEditorValues, JsonObject> write,
        string? check = null, bool imageStyle = false)
    {
        _square = square; _read = read; _write = write;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _cols = new NumericUpDown { Minimum = min, Maximum = max, Width = 56 };
        _rows = new NumericUpDown { Minimum = min, Maximum = max, Width = 56, Enabled = !square };
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Dock = DockStyle.Fill, MaximumSize = new Size(280, 0) };
        flow.Controls.Add(new Label { Text = square ? "크기" : "가로 × 세로", AutoSize = true, Margin = new Padding(3, 6, 3, 3) });
        flow.Controls.Add(_cols);
        flow.Controls.Add(new Label { Text = "×", AutoSize = true, Margin = new Padding(0, 6, 0, 3) });
        flow.Controls.Add(_rows);
        flow.SetFlowBreak(_rows, true);
        flow.Controls.Add(_info);
        if (check != null)
        {
            flow.SetFlowBreak(_info, true);
            _check = new CheckBox { Text = check, AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
            _check.CheckedChanged += (_, _) => OnChanged();
            flow.Controls.Add(_check);
        }
        if (imageStyle)
        {
            flow.SetFlowBreak(flow.Controls[^1], true);
            _style = new ImageStyleControls(flow.Controls);
            _style.Changed += OnChanged;
        }
        Controls.Add(flow);
        _cols.ValueChanged += (_, _) => { if (_square) _rows.Value = _cols.Value; Update2(); };
        _rows.ValueChanged += (_, _) => Update2();
    }

    void Update2()
    {
        if (_preset != null)
        {
            var g = PreviewGrid!.Value;
            _info.Text = $"타일 {g.Count}개 · 약 {_preset.Width / g.Columns}×{_preset.Height / g.Rows}px";
        }
        OnChanged();
    }

    public override void LoadOptions(JsonObject data)
    {
        var v = _read(data);
        _cols.Value = Math.Clamp(v.Grid.Columns, (int)_cols.Minimum, (int)_cols.Maximum);
        _rows.Value = Math.Clamp(v.Grid.Rows, (int)_rows.Minimum, (int)_rows.Maximum);
        if (_check != null) _check.Checked = v.Check;
        _style?.Show(v.Style, v.QuantSize, v.QuantColors);
    }

    public override JsonObject SaveOptions() => _write(new GridEditorValues(PreviewGrid!.Value, _check?.Checked ?? false,
        _style?.Style ?? ImageStyle.Original, _style?.Size ?? 32, _style?.Colors ?? 8));
    public override GridSize? PreviewGrid => new GridSize((int)_cols.Value, (int)_rows.Value);
    public override void SetImageSize(ImagePreset preset) { _preset = preset; Update2(); }
}
