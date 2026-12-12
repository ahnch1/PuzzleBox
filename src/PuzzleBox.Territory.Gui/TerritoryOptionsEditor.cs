using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Territory.Gui;

/// <summary>
/// 에디터 안의 땅따먹기 설정 (기획서 3.9): 크기, 목표 면적, 선 횟수, 턴제/실시간, 종류별 적 수, 장애물 수.
/// 설정 값만 저장: 적 · 장애물 배치는 플레이할 때 판 시드로 만듦 (세로 칸 수는 그림 비율로)
/// </summary>
public sealed class TerritoryOptionsEditor : ModeOptionsEditor
{
    readonly ComboBox _size = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    readonly NumericUpDown _target = Num(TerritoryOptions.MinTarget, TerritoryOptions.MaxTarget, 80);
    readonly NumericUpDown _lines = Num(1, TerritoryOptions.MaxLinesLimit, 20);
    readonly NumericUpDown _bounce = Num(0, TerritoryOptions.MaxEnemies, 2);
    readonly NumericUpDown _patrol = Num(0, TerritoryOptions.MaxEnemies, 1);
    readonly NumericUpDown _obstacles = Num(0, TerritoryOptions.MaxObstacles, 0);
    readonly CheckBox _realTime = new() { Text = "실시간 (적이 계속 움직임)", AutoSize = true };
    ImagePreset _preset = ImagePreset.Square;
    bool _loading;

    static NumericUpDown Num(int min, int max, int value) => new() { Minimum = min, Maximum = max, Value = value, Width = 60 };

    public TerritoryOptionsEditor()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        foreach (int n in TerritoryOptions.Sizes) _size.Items.Add($"가로 {n}칸");
        _size.SelectedIndex = 1;
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        Control Row(string text, Control c)
        {
            var f = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            f.Controls.Add(new Label { Text = text, Width = 110, Margin = new Padding(3, 6, 3, 3) });
            f.Controls.Add(c);
            return f;
        }
        flow.Controls.AddRange([Row("크기", _size), Row("목표 면적 (%)", _target), Row("선 횟수", _lines),
            Row("튕기는 적", _bounce), Row("왕복하는 적", _patrol), Row("장애물", _obstacles), _realTime,
            new Label { Text = "적 · 장애물 위치는 시드로 정해짐\n(플레이 화면 '새 퍼즐': 다른 배치)", AutoSize = true, ForeColor = Color.Gray }]);
        Controls.Add(flow);
        _size.SelectedIndexChanged += (_, _) => Touched();
        foreach (var n in new[] { _target, _lines, _bounce, _patrol, _obstacles }) n.ValueChanged += (_, _) => Touched();
        _realTime.CheckedChanged += (_, _) => Touched();
    }

    void Touched() { if (!_loading) OnChanged(); }

    int Columns => TerritoryOptions.Sizes[Math.Max(0, _size.SelectedIndex)];

    public override void SetImageSize(ImagePreset preset) => _preset = preset;

    public override void LoadOptions(JsonObject data)
    {
        _loading = true;
        var o = TerritoryOptions.FromJson(data);
        int i = Array.IndexOf(TerritoryOptions.Sizes, o.Columns);
        _size.SelectedIndex = i < 0 ? 1 : i;
        _target.Value = (decimal)Math.Round(o.TargetArea * 100);
        _lines.Value = o.MaxLines;
        _bounce.Value = o.BounceCount;
        _patrol.Value = o.PatrolCount;
        _obstacles.Value = o.ObstacleCount;
        _realTime.Checked = o.RealTime;
        _loading = false;
    }

    public override JsonObject SaveOptions() => new TerritoryOptions(Columns, (float)_target.Value / 100f, (int)_lines.Value, _realTime.Checked,
        (int)_bounce.Value, (int)_patrol.Value, (int)_obstacles.Value).ToJson();

    public override GridSize? PreviewGrid => new(Columns, TerritoryOptions.RowsFor(Columns, _preset.Width, _preset.Height));
}
