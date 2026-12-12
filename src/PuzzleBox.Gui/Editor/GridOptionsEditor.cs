using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;

namespace PuzzleBox.Gui.Editor;

/// <summary>격자 크기 설정 (가로 × 세로, square면 한 값) + 선택 체크 하나. 회전 · 슬라이딩 등 격자 퍼즐 공용</summary>
public sealed class GridOptionsEditor : ModeOptionsEditor
{
    readonly NumericUpDown _cols, _rows;
    readonly Label _info = new() { AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(3, 6, 3, 3) };
    readonly bool _square;
    readonly Func<JsonObject, GridSize> _read;
    readonly Func<GridSize, bool, JsonObject> _write;
    readonly Func<JsonObject, bool>? _readCheck;
    readonly CheckBox? _check;
    ImagePreset? _preset;

    /// <param name="check">체크 상자 글 (null이면 없음). readCheck로 읽고 write의 두 번째 값으로 씀</param>
    public GridOptionsEditor(int min, int max, bool square, Func<JsonObject, GridSize> read, Func<GridSize, bool, JsonObject> write,
        string? check = null, Func<JsonObject, bool>? readCheck = null)
    {
        _square = square; _read = read; _write = write; _readCheck = readCheck;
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
        var g = _read(data);
        _cols.Value = Math.Clamp(g.Columns, (int)_cols.Minimum, (int)_cols.Maximum);
        _rows.Value = Math.Clamp(g.Rows, (int)_rows.Minimum, (int)_rows.Maximum);
        if (_check != null) _check.Checked = _readCheck?.Invoke(data) ?? false;
    }

    public override JsonObject SaveOptions() => _write(PreviewGrid!.Value, _check?.Checked ?? false);
    public override GridSize? PreviewGrid => new GridSize((int)_cols.Value, (int)_rows.Value);
    public override void SetImageSize(ImagePreset preset) { _preset = preset; Update2(); }
}
