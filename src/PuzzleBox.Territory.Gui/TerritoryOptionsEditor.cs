using System.Text.Json.Nodes;
using PuzzleBox.Core;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Editor;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Territory.Gui;

/// <summary>에디터 안의 땅따먹기 설정 (기획서 3.9): 크기, 목표 면적, 선 횟수, 턴제/실시간, 적 위치 · 종류, 장애물</summary>
public sealed class TerritoryOptionsEditor : ModeOptionsEditor
{
    readonly ComboBox _size = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    readonly NumericUpDown _target = new() { Minimum = 30, Maximum = 98, Value = 80, Width = 60 };
    readonly NumericUpDown _lines = new() { Minimum = 1, Maximum = 99, Value = 20, Width = 60 };
    readonly NumericUpDown _bounce = new() { Minimum = 0, Maximum = 10, Value = 2, Width = 60 };
    readonly NumericUpDown _patrol = new() { Minimum = 0, Maximum = 10, Value = 1, Width = 60 };
    readonly CheckBox _realTime = new() { Text = "실시간 (적이 계속 움직임)", AutoSize = true };
    readonly TerritoryEditCanvas _canvas = new();
    ImagePreset _preset = ImagePreset.Square;
    bool _loading, _placed;
    JsonObject? _loaded;   // 불러온 뒤 아직 고치지 않음: 이미지 크기가 정해지면 다시 읽음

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
        var shuffle = new Button { Text = "적 무작위 배치", AutoSize = true };
        shuffle.Click += (_, _) => { PlaceRandom(SeededRandom.NewSeed()); Touched(); };
        var clear = new Button { Text = "장애물 지우기", AutoSize = true };
        clear.Click += (_, _) => { Array.Clear(_canvas.Walls); _canvas.Invalidate(); Touched(); };
        var buttons = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
        buttons.Controls.AddRange([shuffle, clear]);
        flow.Controls.AddRange([Row("크기", _size), Row("목표 면적 (%)", _target), Row("선 횟수", _lines),
            Row("튕기는 적", _bounce), Row("왕복하는 적", _patrol), _realTime, buttons,
            new Label { Text = "왼쪽 끌기: 장애물 · 오른쪽 클릭: 적 바꾸기", AutoSize = true, ForeColor = Color.Gray }, _canvas]);
        Controls.Add(flow);
        _size.SelectedIndexChanged += (_, _) => { if (!_loading) { Regrid(); Touched(); } };
        _bounce.ValueChanged += (_, _) => { if (!_loading) { PlaceRandom(SeededRandom.NewSeed()); Touched(); } };
        _patrol.ValueChanged += (_, _) => { if (!_loading) { PlaceRandom(SeededRandom.NewSeed()); Touched(); } };
        _target.ValueChanged += (_, _) => { if (!_loading) Touched(); };
        _lines.ValueChanged += (_, _) => { if (!_loading) Touched(); };
        _realTime.CheckedChanged += (_, _) => { if (!_loading) Touched(); };
        _canvas.Edited += Touched;
        VisibleChanged += (_, _) =>
        {
            if (!Visible) return;
            _canvas.SetImage(ImageProvider?.Invoke());
            if (!_placed) { Regrid(); }
        };
    }

    void Touched() { _loaded = null; OnChanged(); }

    int Columns => TerritoryOptions.Sizes[Math.Max(0, _size.SelectedIndex)];
    GridSize Grid => new(Columns, TerritoryOptions.RowsFor(Columns, _preset.Width, _preset.Height));

    /// <summary>칸 수가 바뀜: 장애물은 비우고 적은 다시 배치</summary>
    void Regrid() => PlaceRandom(1, new bool[Grid.Count]);

    void PlaceRandom(ulong seed, bool[]? walls = null)
    {
        walls ??= _canvas.Walls.Length == Grid.Count ? _canvas.Walls : new bool[Grid.Count];
        var o = Current() with { Enemies = null, Obstacles = CellMask.Encode(walls) };
        var game = new TerritoryGame(Grid, o, seed);
        _canvas.Set(Grid, walls, game.Enemies.ToList());
        _placed = true;
    }

    TerritoryOptions Current() => new(Columns, Grid.Rows, (float)_target.Value / 100f, (int)_lines.Value, _realTime.Checked,
        (int)_bounce.Value, (int)_patrol.Value, _canvas.Enemies.ToList(), CellMask.Encode(_canvas.Walls.Length == Grid.Count ? _canvas.Walls : new bool[Grid.Count]));

    public override void SetImageSize(ImagePreset preset)
    {
        bool changed = TerritoryOptions.RowsFor(Columns, preset.Width, preset.Height) != TerritoryOptions.RowsFor(Columns, _preset.Width, _preset.Height);
        _preset = preset;
        if (_loading || !changed) return;
        if (_loaded != null) LoadOptions(_loaded);
        else if (_placed) Regrid();
    }

    public override void LoadOptions(JsonObject data)
    {
        _loading = true;
        _loaded = data;
        var o = TerritoryOptions.FromJson(data);
        int i = Array.IndexOf(TerritoryOptions.Sizes, o.Columns);
        _size.SelectedIndex = i < 0 ? 1 : i;
        _target.Value = (decimal)Math.Clamp(Math.Round(o.TargetArea * 100), 30, 98);
        _lines.Value = o.MaxLines;
        _bounce.Value = o.BounceCount;
        _patrol.Value = o.PatrolCount;
        _realTime.Checked = o.RealTime;
        var grid = o.Grid(_preset.Width, _preset.Height);
        var walls = o.ObstacleCells(grid);
        var enemies = o.Enemies ?? new TerritoryGame(grid, o, 1).Enemies;
        _canvas.Set(grid, walls, enemies.ToList());
        _placed = true;
        _loading = false;
    }

    public override JsonObject SaveOptions()
    {
        if (!_placed) Regrid();
        return Current().ToJson();
    }

    public override GridSize? PreviewGrid => Grid;
}
