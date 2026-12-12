using PuzzleBox.Gui;
using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Gui.Editor;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.SpotDiff.Gui;

/// <summary>
/// 에디터 안의 틀린그림 설정 (기획서 6.1 틀린그림 제작): 차이 추출 기준 · 최소 크기, 판정 여유 · 감점.
/// 다른 곳은 파일에 저장하지 않고 플레이할 때 추출 — [미리 보기…]로 지금 설정의 결과(개수 · 위치)만 확인.
/// </summary>
public sealed class SpotDiffOptionsEditor : ModeOptionsEditor
{
    readonly Label _summary = new() { AutoSize = true, MaximumSize = new Size(260, 0) };
    readonly NumericUpDown _threshold = Num(SpotDiffOptions.MinThreshold, SpotDiffOptions.MaxThreshold, 40),
        _minSize = Num(SpotDiffOptions.MinPixels, SpotDiffOptions.MaxPixels, 200), _pad = Num(0, SpotDiffOptions.MaxPadding, 24),
        _wrong = Num(0, SpotDiffOptions.MaxWrongPenalty, 10), _hint = Num(0, SpotDiffOptions.MaxHintPenalty, 30);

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
        var preview = new Button { Text = "미리 보기…", AutoSize = true };
        preview.Click += (_, _) => Preview();
        flow.Controls.Add(_summary);
        flow.Controls.Add(Row("차이 기준 (5~200)", _threshold));
        flow.Controls.Add(Row("최소 크기 (px)", _minSize));
        flow.Controls.Add(preview);
        flow.Controls.Add(Row("판정 여유 (px)", _pad));
        flow.Controls.Add(Row("오답 감점 (초)", _wrong));
        flow.Controls.Add(Row("힌트 감점 (초)", _hint));
        Controls.Add(flow);
        foreach (var n in new[] { _threshold, _minSize }) n.ValueChanged += (_, _) => ResetSummary();   // 미리 보기 결과는 이전 기준
        ResetSummary();
    }

    SpotDiffOptions Current => new((int)_threshold.Value, (int)_minSize.Value, (double)_pad.Value, (int)_wrong.Value, (int)_hint.Value);

    void ResetSummary() => _summary.Text = "다른 곳은 플레이할 때 원본 · 답안 이미지의 차이로 찾습니다.\n[미리 보기…]로 지금 기준의 결과를 확인하세요.";

    void Preview()
    {
        var a = ImageProvider?.Invoke();
        var b = AnswerProvider?.Invoke();
        using (a) using (b)
        {
            if (a == null || b == null) { MessageBox.Show(this, "원본과 답안 이미지를 모두 불러오세요. (답안 = 다른 곳이 있는 그림)", "틀린그림"); return; }
            if (a.Size != b.Size) { MessageBox.Show(this, "원본과 답안 이미지의 크기가 다릅니다.", "틀린그림"); return; }
            var o = Current;
            List<DiffRegion> regions;
            Cursor = Cursors.WaitCursor;
            try { regions = o.Extract(PixelBuffer.From(a).Data, PixelBuffer.From(b).Data, a.Width, a.Height); }
            finally { Cursor = Cursors.Default; }
            _summary.Text = regions.Count == 0
                ? "지금 기준으로는 다른 곳이 없습니다. 차이 기준 · 최소 크기를 낮춰 보세요."
                : $"지금 기준으로 틀린 곳 {regions.Count}개";
            using var form = new SpotDiffPreviewForm(a, b, regions);
            form.ShowDialog(FindForm());
        }
    }

    public override void LoadOptions(JsonObject data)
    {
        var o = SpotDiffOptions.FromJson(data).Normalized();
        _threshold.Value = o.DiffThreshold;
        _minSize.Value = o.MinRegionPixels;
        _pad.Value = (decimal)o.HitPadding;
        _wrong.Value = o.WrongPenaltySeconds;
        _hint.Value = o.HintPenaltySeconds;
        ResetSummary();
    }

    public override JsonObject SaveOptions() => Current.Normalized().ToJson();
    public override GridSize? PreviewGrid => null;
}

/// <summary>다른 곳 미리 보기 창 (읽기 전용: 개수 · 위치 확인)</summary>
public sealed class SpotDiffPreviewForm : Form
{
    public SpotDiffPreviewForm(Bitmap original, Bitmap answer, IReadOnlyList<DiffRegion> regions)
    {
        AppBranding.Apply(this, "틀린 곳 미리 보기", editor: true);
        Font = Theme.UiFont;
        Size = new Size(1300, 860);
        StartPosition = FormStartPosition.CenterParent;
        var canvas = new SpotDiffRegionCanvas { Dock = DockStyle.Fill, Regions = regions };
        canvas.SetImages(original, answer);
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(8, 6, 8, 0), BackColor = Color.White };
        var count = new Label { AutoSize = true, Font = Theme.UiBold, Margin = new Padding(3, 8, 12, 3), Text = $"틀린 곳 {regions.Count}개" };
        var show = new CheckBox { Text = "답안 그림 보기", AutoSize = true, Margin = new Padding(12, 6, 3, 3) };
        show.CheckedChanged += (_, _) => canvas.ShowAnswer = show.Checked;
        var close = new Button { Text = "닫기", DialogResult = DialogResult.Cancel, AutoSize = true };
        bar.Controls.AddRange([count, show, close]);
        CancelButton = close;
        Controls.Add(canvas);
        Controls.Add(bar);
    }
}
