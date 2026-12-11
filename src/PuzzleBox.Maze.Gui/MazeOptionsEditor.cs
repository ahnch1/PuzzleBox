using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Editor;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Maze.Gui;

/// <summary>
/// 에디터 안의 미로 설정: 칸 수(20~60, 정사각 칸이면 세로는 그림 비율로), 실루엣 모양 안에만,
/// 지나간 길 주변 답안 공개(반경). 모양 마스크는 저장할 때 지금 그림(답안, 없으면 원본)에서 만듦
/// </summary>
public sealed class MazeOptionsEditor : ModeOptionsEditor
{
    readonly NumericUpDown _cols = Num(MazeOptions.MinSize, MazeOptions.MaxSize, 20), _rows = Num(MazeOptions.MinSize, MazeOptions.MaxSize, 20),
        _radius = Num(0, 5, 1);
    readonly CheckBox _square = new() { Text = "칸을 정사각형으로 (세로 자동)", AutoSize = true, Checked = true },
        _shape = new() { Text = "실루엣 모양 안에만 미로", AutoSize = true },
        _trail = new() { Text = "지나간 길 주변 답안 공개", AutoSize = true };
    readonly Label _info = new() { AutoSize = true, ForeColor = Color.Gray, MaximumSize = new Size(260, 0) };
    ImagePreset _preset = ImagePreset.Square;
    bool _loading;

    static NumericUpDown Num(int min, int max, int v) => new() { Minimum = min, Maximum = max, Value = v, Width = 70 };

    public MazeOptionsEditor()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        Control Row(string text, Control c)
        {
            var f = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            f.Controls.Add(new Label { Text = text, Width = 170, Margin = new Padding(3, 6, 3, 3) });
            f.Controls.Add(c);
            return f;
        }
        var check = new Button { Text = "모양 확인", AutoSize = true };
        check.Click += (_, _) => ShowShapeInfo();
        flow.Controls.AddRange([Row("가로 칸", _cols), Row("세로 칸", _rows), _square, _shape, check, _trail, Row("공개 반경 (칸)", _radius), _info]);
        Controls.Add(flow);

        _cols.ValueChanged += (_, _) => { if (_square.Checked) FitRows(); Notify(); };
        _rows.ValueChanged += (_, _) => Notify();
        _square.CheckedChanged += (_, _) => { _rows.Enabled = !_square.Checked; if (_square.Checked) FitRows(); Notify(); };
        _shape.CheckedChanged += (_, _) => Notify();
        _trail.CheckedChanged += (_, _) => { _radius.Enabled = _trail.Checked; Notify(); };
        _radius.ValueChanged += (_, _) => Notify();
        _rows.Enabled = false;
        _radius.Enabled = false;
        UpdateInfo();
    }

    void Notify() { if (_loading) return; UpdateInfo(); OnChanged(); }

    void FitRows()
    {
        int rows = (int)Math.Round((double)_cols.Value * _preset.Height / _preset.Width);
        _rows.Value = Math.Clamp(rows, MazeOptions.MinSize, MazeOptions.MaxSize);
    }

    public override void SetImageSize(ImagePreset preset) { _preset = preset; if (_square.Checked) FitRows(); }

    void UpdateInfo() => _info.Text = $"{_cols.Value}×{_rows.Value} 칸, 시드로 매번 같은 미로 (게임 › 새로 섞기: 다른 미로)"
        + (_shape.Checked ? "\n모양은 답안 그림(없으면 원본)의 배경과 다른 부분" : "");

    bool[]? BuildMask()
    {
        using var image = AnswerProvider?.Invoke() ?? ImageProvider?.Invoke();
        return image == null ? null : ShapeMask.Build(image, (int)_cols.Value, (int)_rows.Value);
    }

    void ShowShapeInfo()
    {
        var mask = BuildMask();
        if (mask == null) { MessageBox.Show(this, "이미지를 먼저 불러오세요.", "미로"); return; }
        int n = mask.Count(c => c);
        MessageBox.Show(this, n < 16 ? "그림 모양을 찾지 못했습니다. 배경이 단색이거나 투명한 그림을 쓰세요. (전체 사각형 미로로 만듭니다)"
            : $"미로 칸 {n} / {mask.Length} ({n * 100 / mask.Length}%)", "미로 모양");
    }

    public override void LoadOptions(JsonObject data)
    {
        _loading = true;
        var o = MazeOptions.FromJson(data);
        _cols.Value = o.Columns;
        _rows.Value = o.Rows;
        _square.Checked = data.Count == 0 || o.Rows == (int)Math.Clamp(Math.Round((double)o.Columns * _preset.Height / _preset.Width), MazeOptions.MinSize, MazeOptions.MaxSize);
        _rows.Enabled = !_square.Checked;
        _shape.Checked = o.SilhouetteShape;
        _trail.Checked = o.RevealTrail;
        _radius.Value = o.TrailRadius;
        _radius.Enabled = o.RevealTrail;
        _loading = false;
        if (_square.Checked) FitRows();
        UpdateInfo();
    }

    public override JsonObject SaveOptions()
    {
        string? mask = null;
        if (_shape.Checked && BuildMask() is { } cells) mask = CellMask.Encode(cells);
        return new MazeOptions((int)_cols.Value, (int)_rows.Value, _shape.Checked, mask, _trail.Checked, (int)_radius.Value).ToJson();
    }

    public override GridSize? PreviewGrid => new((int)_cols.Value, (int)_rows.Value);
}
