using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.HiddenObject.Gui;

/// <summary>에디터 안의 숨은그림 설정: 항목 요약, [배치 편집…], 판정 확대 · 감점</summary>
public sealed class HiddenOptionsEditor : ModeOptionsEditor
{
    readonly Label _summary = new() { AutoSize = true, MaximumSize = new Size(260, 0) };
    readonly NumericUpDown _pad = Num(0, 100, 15), _minR = Num(0, 300, 60), _wrong = Num(0, 120, 10), _hint = Num(0, 300, 30);
    List<HiddenItem> _items = new();
    Dictionary<string, byte[]> _assets = new();

    static NumericUpDown Num(int min, int max, int v) => new() { Minimum = min, Maximum = max, Value = v, Width = 70 };

    public HiddenOptionsEditor()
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
        var edit = new Button { Text = "배치 편집…", AutoSize = true };
        edit.Click += (_, _) => EditLayout();
        flow.Controls.Add(_summary);
        flow.Controls.Add(edit);
        flow.Controls.Add(Row("판정 확대 (크기 대비 %)", _pad));
        flow.Controls.Add(Row("최소 판정 반지름 (px)", _minR));
        flow.Controls.Add(Row("오답 감점 (초)", _wrong));
        flow.Controls.Add(Row("힌트 감점 (초)", _hint));
        Controls.Add(flow);
        UpdateSummary();
    }

    HiddenObjectOptions Current => new(_items, (double)_pad.Value / 100, (double)_minR.Value, (int)_wrong.Value, (int)_hint.Value);

    void EditLayout()
    {
        using var bg = ImageProvider?.Invoke();
        if (bg == null) { MessageBox.Show(this, "원본 이미지를 먼저 불러오세요.", "숨은그림"); return; }
        using var form = new HiddenLayoutForm(bg, _items, _assets, () => Current);
        if (form.ShowDialog(FindForm()) != DialogResult.OK) return;
        _items = form.Items;
        _assets = form.Assets;
        UpdateSummary();
        OnChanged();
    }

    void UpdateSummary()
    {
        int outline = _items.Count(i => i.IsOutline);
        _summary.Text = _items.Count == 0
            ? "찾을 항목이 없습니다. [배치 편집…]에서 아이템을 추가하거나 외곽선으로 등록하세요."
            : $"찾을 항목 {_items.Count}개 (합성 {_items.Count - outline} · 외곽선 {outline})\n" + string.Join(", ", _items.Select(i => i.Name));
    }

    public override void LoadOptions(JsonObject data)
    {
        var o = HiddenObjectOptions.FromJson(data);
        _items = o.ItemList.ToList();
        _pad.Value = Math.Clamp((decimal)Math.Round(o.HitPadding * 100), _pad.Minimum, _pad.Maximum);
        _minR.Value = Math.Clamp((decimal)o.MinHitRadius, _minR.Minimum, _minR.Maximum);
        _wrong.Value = Math.Clamp(o.WrongPenaltySeconds, (int)_wrong.Minimum, (int)_wrong.Maximum);
        _hint.Value = Math.Clamp(o.HintPenaltySeconds, (int)_hint.Minimum, (int)_hint.Maximum);
        UpdateSummary();
    }

    public override JsonObject SaveOptions() => Current.Normalized().ToJson();
    public override GridSize? PreviewGrid => null;

    public override IReadOnlyDictionary<string, byte[]> SaveAssets() =>
        _items.Where(i => i.Asset != null && _assets.ContainsKey(i.Asset)).ToDictionary(i => i.Asset!, i => _assets[i.Asset!]);

    public override void LoadAssets(IReadOnlyDictionary<string, byte[]> assets) =>
        _assets = assets.Where(a => a.Key.StartsWith(HiddenObjectMode.ModeId + "/", StringComparison.Ordinal)).ToDictionary(a => a.Key, a => a.Value);
}
