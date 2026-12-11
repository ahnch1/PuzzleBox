using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Gui.Editor;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.SpotDiff.Gui;

/// <summary>
/// 에디터 안의 틀린그림 설정 (기획서 6.1 틀린그림 제작): 차이 영역 자동 추출(기준 · 최소 크기),
/// [영역 편집…] 추가 · 삭제 · 병합, 틀린 곳 개수, 판정 여유 · 감점
/// </summary>
public sealed class SpotDiffOptionsEditor : ModeOptionsEditor
{
    readonly Label _summary = new() { AutoSize = true, MaximumSize = new Size(260, 0) };
    readonly NumericUpDown _threshold = Num(5, 200, 40), _minSize = Num(10, 20000, 200), _pad = Num(0, 200, 24),
        _wrong = Num(0, 120, 10), _hint = Num(0, 300, 30);
    List<DiffRegion> _regions = new();

    static NumericUpDown Num(int min, int max, int v) => new() { Minimum = min, Maximum = max, Value = v, Width = 70 };

    public SpotDiffOptionsEditor()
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
        Button Btn(string t, Action a) { var b = new Button { Text = t, AutoSize = true }; b.Click += (_, _) => a(); return b; }
        var buttons = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
        buttons.Controls.AddRange([Btn("자동 추출", AutoExtract), Btn("영역 편집…", EditRegions)]);
        flow.Controls.Add(_summary);
        flow.Controls.Add(Row("차이 기준 (0~255)", _threshold));
        flow.Controls.Add(Row("최소 크기 (px)", _minSize));
        flow.Controls.Add(buttons);
        flow.Controls.Add(Row("판정 여유 (px)", _pad));
        flow.Controls.Add(Row("오답 감점 (초)", _wrong));
        flow.Controls.Add(Row("힌트 감점 (초)", _hint));
        Controls.Add(flow);
        UpdateSummary();
    }

    SpotDiffOptions Current => new(_regions, (int)_threshold.Value, (int)_minSize.Value, (double)_pad.Value, (int)_wrong.Value, (int)_hint.Value);

    (Bitmap A, Bitmap B)? Images()
    {
        var a = ImageProvider?.Invoke();
        var b = AnswerProvider?.Invoke();
        if (a != null && b != null) return (a, b);
        a?.Dispose(); b?.Dispose();
        MessageBox.Show(this, "원본과 답안 이미지를 모두 불러오세요. (답안 = 다른 곳이 있는 그림)", "틀린그림");
        return null;
    }

    void AutoExtract()
    {
        if (Images() is not var (a, b)) return;
        using (a) using (b)
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                var pa = PixelBuffer.From(a); var pb = PixelBuffer.From(b);
                _regions = DiffExtractor.Extract(pa.Data, pb.Data, a.Width, a.Height, (int)_threshold.Value, (int)_minSize.Value);
            }
            finally { Cursor = Cursors.Default; }
        }
        UpdateSummary();
        OnChanged();
    }

    void EditRegions()
    {
        if (Images() is not var (a, b)) return;
        using (a) using (b)
        using (var form = new SpotDiffRegionForm(a, b, _regions))
        {
            if (form.ShowDialog(FindForm()) != DialogResult.OK) return;
            _regions = form.Regions;
        }
        UpdateSummary();
        OnChanged();
    }

    void UpdateSummary() => _summary.Text = _regions.Count == 0
        ? "다른 곳이 없습니다. 답안 이미지를 넣고 [자동 추출]하세요."
        : $"틀린 곳 {_regions.Count}개";

    public override void LoadOptions(JsonObject data)
    {
        var o = SpotDiffOptions.FromJson(data);
        _regions = o.RegionList.ToList();
        _threshold.Value = Math.Clamp(o.DiffThreshold, (int)_threshold.Minimum, (int)_threshold.Maximum);
        _minSize.Value = Math.Clamp(o.MinRegionPixels, (int)_minSize.Minimum, (int)_minSize.Maximum);
        _pad.Value = Math.Clamp((decimal)o.HitPadding, _pad.Minimum, _pad.Maximum);
        _wrong.Value = Math.Clamp(o.WrongPenaltySeconds, (int)_wrong.Minimum, (int)_wrong.Maximum);
        _hint.Value = Math.Clamp(o.HintPenaltySeconds, (int)_hint.Minimum, (int)_hint.Maximum);
        UpdateSummary();
    }

    public override JsonObject SaveOptions() => Current.ToJson();
    public override GridSize? PreviewGrid => null;
}

/// <summary>다른 곳 편집 창 (영역 추가 · 삭제 · 병합, 개수 확인)</summary>
public sealed class SpotDiffRegionForm : Form
{
    readonly SpotDiffRegionCanvas _canvas = new() { Dock = DockStyle.Fill };
    readonly Label _count = new() { AutoSize = true, Font = Theme.UiBold };

    public List<DiffRegion> Regions => _canvas.Regions;

    public SpotDiffRegionForm(Bitmap original, Bitmap answer, IEnumerable<DiffRegion> regions)
    {
        Text = "틀린 곳 편집";
        Font = Theme.UiFont;
        Size = new Size(1300, 860);
        StartPosition = FormStartPosition.CenterParent;
        _canvas.Regions = regions.ToList();
        _canvas.SetImages(original, answer);
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(8, 6, 8, 0), BackColor = Color.White };
        Button Btn(string t, Action a) { var b = new Button { Text = t, AutoSize = true }; b.Click += (_, _) => a(); return b; }
        var show = new CheckBox { Text = "답안 그림 보기", AutoSize = true, Margin = new Padding(12, 6, 3, 3) };
        show.CheckedChanged += (_, _) => _canvas.ShowAnswer = show.Checked;
        var ok = new Button { Text = "확인", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, AutoSize = true };
        bar.Controls.AddRange([_count, Btn("병합 (선택한 것)", _canvas.MergeSelected), Btn("삭제", _canvas.DeleteSelected),
            Btn("모두 지우기", () => { _canvas.Regions.Clear(); _canvas.Selected.Clear(); _canvas.Invalidate(); UpdateCount(); }), show, ok, cancel]);
        _count.Margin = new Padding(3, 8, 12, 3);
        CancelButton = cancel;
        Controls.Add(_canvas);
        Controls.Add(bar);
        _canvas.Changed += UpdateCount;
        UpdateCount();
    }

    void UpdateCount() => _count.Text = $"틀린 곳 {_canvas.Regions.Count}개" + (_canvas.Selected.Count > 0 ? $" (선택 {_canvas.Selected.Count})" : "");
}
