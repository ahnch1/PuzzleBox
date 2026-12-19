using PuzzleBox.Coloring.Brushes;

namespace PuzzleBox.Coloring.Gui;

public enum ColoringTool { Fill, Brush }

/// <summary>
/// 오른쪽 도구 막대: 도구(채우기 · 브러시), 브러시 종류 · 굵기 · 선 위에 칠하기,
/// 팔레트(PaletteBox: 팔레트 고르기 · 사용자 팔레트, 색 추가 · 바꾸기 · 삭제), zip 도안 목록 (썸네일, 누르면 그 도안으로)
/// </summary>
sealed class ColoringToolPanel : Panel
{
    readonly RadioButton _fill = ToolButton("채우기 (F)"), _brushTool = ToolButton("브러시 (B)");
    readonly ComboBox _brush = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, MaxDropDownItems = 16 };
    readonly TrackBar _width = new() { Minimum = (int)BrushInfo.MinWidth, Maximum = (int)BrushInfo.MaxWidth, TickStyle = TickStyle.None, Width = 138, AutoSize = false, Height = 28 };
    readonly Label _widthText = new() { AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
    readonly CheckBox _over = new() { Text = "선 위에 칠하기", AutoSize = true };
    readonly PaletteBox _palette = new();
    readonly Label _bookTitle = new() { AutoSize = true, Font = Theme.UiBold, Margin = new Padding(0, 10, 0, 2), Visible = false };
    readonly ListView _book = new() { View = View.LargeIcon, MultiSelect = false, HideSelection = false, Dock = DockStyle.Fill, Visible = false };
    readonly ImageList _thumbs = new() { ImageSize = new Size(80, 80), ColorDepth = ColorDepth.Depth32Bit };
    readonly Dictionary<BrushKind, float> _widths = new();   // 브러시마다 마지막 굵기
    bool _quiet;

    public event Action? ToolChanged;
    public event Action<int>? ColorPicked;
    public event Action? PaletteEdited;
    public event Action<int>? BookPageSelected;

    public ColoringToolPanel()
    {
        Width = 236;
        BackColor = Color.White;
        Padding = new Padding(10, 6, 8, 6);
        Font = Theme.UiFont;
        _book.LargeImageList = _thumbs;

        foreach (var b in BrushCatalog.All) _brush.Items.Add(new BrushItem(b));
        _brush.SelectedIndex = 0;
        foreach (var b in BrushCatalog.All) _widths[b.Kind] = b.DefaultWidth;
        _width.Value = (int)BrushCatalog.All[0].DefaultWidth;
        _fill.Checked = true;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var tools = Row(_fill, _brushTool);
        var widthRow = Row(new Label { Text = "굵기", AutoSize = true, Margin = new Padding(0, 6, 4, 0) }, _width, _widthText);
        top.Controls.AddRange([Title("도구"), tools, Title("브러시"), _brush, widthRow, _over, Title("팔레트"), _palette, _bookTitle]);
        Controls.Add(_book);
        Controls.Add(top);

        _fill.CheckedChanged += (_, _) => { if (!_quiet) ToolChanged?.Invoke(); };
        _brush.SelectedIndexChanged += (_, _) =>
        {
            _quiet = true;
            _width.Value = (int)Math.Clamp(_widths[Brush], BrushInfo.MinWidth, BrushInfo.MaxWidth);
            _quiet = false;
            UpdateWidthText();
            Tool = ColoringTool.Brush;
            ToolChanged?.Invoke();
        };
        _width.ValueChanged += (_, _) => { if (!_quiet) _widths[Brush] = _width.Value; UpdateWidthText(); };
        _palette.ColorPicked += i => ColorPicked?.Invoke(i);
        _palette.Edited += () => PaletteEdited?.Invoke();
        _book.SelectedIndexChanged += (_, _) =>
        {
            if (!_quiet && _book.SelectedIndices.Count == 1) BookPageSelected?.Invoke(_book.SelectedIndices[0]);
        };
        UpdateWidthText();
    }

    static RadioButton ToolButton(string text) => new()
    {
        Text = text, Appearance = Appearance.Button, Width = 100, Height = 30, TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 0, 6, 0),
    };

    static Label Title(string text) => new() { Text = text, AutoSize = true, Font = Theme.UiBold, Margin = new Padding(0, 10, 0, 2) };

    static FlowLayoutPanel Row(params Control[] controls)
    {
        var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
        f.Controls.AddRange(controls);
        return f;
    }

    public ColoringTool Tool
    {
        get => _brushTool.Checked ? ColoringTool.Brush : ColoringTool.Fill;
        set
        {
            _quiet = true;
            (_brushTool.Checked, _fill.Checked) = (value == ColoringTool.Brush, value == ColoringTool.Fill);
            _quiet = false;
        }
    }

    public BrushKind Brush => ((BrushItem)_brush.SelectedItem!).Info.Kind;
    public float BrushWidth => _width.Value;
    public bool OverLines => _over.Checked;

    /// <summary>굵기 바꾸기 ([ ] 키)</summary>
    public void StepWidth(int sign) =>
        _width.Value = Math.Clamp(_width.Value + sign * Math.Max(1, _width.Value / 8), _width.Minimum, _width.Maximum);

    void UpdateWidthText() => _widthText.Text = $"{_width.Value}px";

    // ── 팔레트 (PaletteBox) ──
    /// <summary>새 그림에 쓸 색 (마지막으로 고른 팔레트)</summary>
    public static IReadOnlyList<uint> StartColors => PaletteBox.StartColors;

    public void Bind(ColorPalette palette, int selected) => _palette.Bind(palette, selected);

    public int SelectedColor { get => _palette.Selected; set => _palette.Selected = value; }

    /// <summary>스포이트</summary>
    public void PickOrAdd(uint color) => _palette.PickOrAdd(color);

    // ── 도안 목록 (zip) ──
    /// <summary>도안 목록 보이기 (title이 null이면 숨김). 썸네일은 ImageList가 복사하므로 넘긴 쪽이 Dispose</summary>
    public void SetBook(string? title, IReadOnlyList<(string Name, Image Thumb)> pages)
    {
        _quiet = true;
        _book.BeginUpdate();
        _book.Items.Clear();
        _thumbs.Images.Clear();
        for (int i = 0; i < pages.Count; i++)
        {
            _thumbs.Images.Add(pages[i].Thumb);
            _book.Items.Add(new ListViewItem(pages[i].Name, i));
        }
        _book.EndUpdate();
        _quiet = false;
        _bookTitle.Text = title == null ? "" : $"도안 · {title} ({pages.Count})";
        _bookTitle.Visible = _book.Visible = title != null;
    }

    public void SelectBookPage(int index)
    {
        _quiet = true;
        _book.SelectedIndices.Clear();
        if (index >= 0 && index < _book.Items.Count)
        {
            _book.SelectedIndices.Add(index);
            _book.EnsureVisible(index);
        }
        _quiet = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _thumbs.Dispose();
        base.Dispose(disposing);
    }

    sealed record BrushItem(BrushInfo Info)
    {
        public override string ToString() => $"{BrushCatalog.CategoryName(Info.Category)} · {Info.Name}";
    }
}
