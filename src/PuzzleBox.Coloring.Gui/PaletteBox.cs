namespace PuzzleBox.Coloring.Gui;

/// <summary>
/// 팔레트 영역: 팔레트 고르기(기본 제공 · 사용자), 새 팔레트(지금 색으로) · 사용자 팔레트 삭제,
/// 색 칸(클릭: 고르기, 두 번 클릭: 바꾸기), 색 추가 · 바꾸기 · 삭제.
/// 지금 그림의 색(Bind)은 그림 진행에 저장되고, 사용자 팔레트를 골라 쓰는 중이면 색을 고칠 때 그 팔레트에도 저장
/// </summary>
sealed class PaletteBox : FlowLayoutPanel
{
    readonly ComboBox _list = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 212, MaxDropDownItems = 20, Margin = new Padding(0, 2, 0, 0) };
    readonly Label _hint = new() { AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(0, 2, 0, 2) };
    readonly Button _delete;
    readonly PaletteView _view = new() { Width = 212, Margin = new Padding(0, 2, 0, 2) };
    ColorPalette _colors = new();
    string? _linked;   // 지금 색이 이 사용자 팔레트와 같음 → 고치면 함께 저장
    bool _quiet;

    public event Action<int>? ColorPicked;
    /// <summary>지금 그림의 팔레트 색이 바뀜</summary>
    public event Action? Edited;

    static PaletteLibrary Library => PaletteStore.Library;

    public PaletteBox()
    {
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;
        AutoSize = true;
        Margin = Padding.Empty;
        _delete = Small("삭제", DeletePalette, 50);
        Controls.AddRange([_list, Row(Small("새 팔레트…", NewPalette, 90), _delete), _hint, _view,
            Row(Small("+ 색", AddColor), Small("바꾸기", () => ReplaceColor(_view.Selected)), Small("- 색", RemoveColor))]);
        FillList();
        _list.SelectedIndexChanged += (_, _) => { if (!_quiet) UsePalette(); };
        _view.Picked += i => ColorPicked?.Invoke(i);
        _view.ReplaceRequested += ReplaceColor;
    }

    static FlowLayoutPanel Row(params Control[] controls)
    {
        var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
        f.Controls.AddRange(controls);
        return f;
    }

    static Button Small(string text, Action click, int width = 64)
    {
        var b = new Button { Text = text, Width = width, Height = 26, Margin = new Padding(0, 0, 4, 0) };
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>새 그림에 쓸 색 (마지막으로 고른 팔레트)</summary>
    public static IReadOnlyList<uint> StartColors => Library.Current.Colors;

    NamedPalette? Chosen => (_list.SelectedItem as PaletteItem)?.Palette;

    void FillList()
    {
        _quiet = true;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var p in Library.All) _list.Items.Add(new PaletteItem(p));
        _list.SelectedIndex = Math.Max(0, Library.All.ToList().FindIndex(p => p.Name == Library.Selected));
        _list.EndUpdate();
        _quiet = false;
    }

    /// <summary>지금 그림의 팔레트 (그림을 열 때)</summary>
    public void Bind(ColorPalette colors, int selected)
    {
        _colors = colors;
        _view.Bind(colors, selected);
        var chosen = Chosen;
        _linked = chosen is { BuiltIn: false } && chosen.Colors.SequenceEqual(colors.Colors) ? chosen.Name : null;
        UpdateHint();
    }

    public int Selected { get => _view.Selected; set => _view.Selected = value; }

    void UpdateHint()
    {
        var chosen = Chosen;
        _delete.Enabled = chosen is { BuiltIn: false };
        _hint.Text = _linked != null ? "색을 고치면 이 팔레트에 저장됨"
            : chosen != null && chosen.Colors.SequenceEqual(_colors.Colors) ? "기본 팔레트 · 고친 색은 이 그림에만"
            : "이 그림의 색 (고른 팔레트와 다름)";
    }

    /// <summary>목록에서 고른 팔레트를 지금 그림에 씀</summary>
    void UsePalette()
    {
        if (Chosen is not { } p) return;
        Library.Selected = p.Name;
        SaveLibrary();
        _colors.Set(p.Colors);
        _linked = p.BuiltIn ? null : p.Name;
        Changed(0);
    }

    void NewPalette()
    {
        if (Library.User.Count >= PaletteLibrary.MaxUserPalettes) { Warn($"사용자 팔레트는 {PaletteLibrary.MaxUserPalettes}개까지 만들 수 있습니다."); return; }
        var name = NameDialog.Ask(FindForm(), "새 팔레트", "지금 색으로 사용자 팔레트를 만듭니다. 이름:", Library.NewName(), PaletteLibrary.MaxNameLength);
        if (name == null) return;
        var clean = PaletteLibrary.CleanName(name);
        if (clean == null) { Warn("이름을 입력하세요."); return; }
        if (!Library.Add(clean, _colors.Colors)) { Warn($"'{clean}' 팔레트가 이미 있습니다."); return; }
        Library.Selected = clean;
        SaveLibrary();
        FillList();
        _linked = clean;
        UpdateHint();
    }

    void DeletePalette()
    {
        if (Chosen is not { BuiltIn: false } p) return;
        if (MessageBox.Show(FindForm(), $"사용자 팔레트 '{p.Name}'을(를) 삭제할까요?\n(지금 그림의 색은 그대로)", "팔레트",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        Library.Remove(p.Name);
        SaveLibrary();
        FillList();
        _linked = null;
        UpdateHint();
    }

    // ── 색 ──
    /// <summary>스포이트: 팔레트에 있으면 고르고, 없으면 추가해서 고름</summary>
    public void PickOrAdd(uint color)
    {
        int i = _colors.Colors.ToList().IndexOf(color | 0xFF000000);
        if (i < 0 && _colors.Add(color)) { Changed(_colors.Count - 1); return; }
        if (i < 0) return;
        _view.Selected = i;
        ColorPicked?.Invoke(i);
    }

    uint? AskColor(uint start)
    {
        using var dlg = new ColorDialog { FullOpen = true, AnyColor = true, Color = Color.FromArgb((int)start) };
        dlg.CustomColors = _colors.Colors.Take(16).Select(c => (int)((c >> 16 & 0xFF) | (c & 0xFF00) | (c & 0xFF) << 16)).ToArray();
        return dlg.ShowDialog(FindForm()) == DialogResult.OK ? (uint)dlg.Color.ToArgb() : null;
    }

    void AddColor()
    {
        if (_colors.Count >= ColorPalette.MaxColors) { Warn($"팔레트에는 {ColorPalette.MaxColors}색까지 넣을 수 있습니다."); return; }
        if (AskColor(_colors[_view.Selected]) is { } c && _colors.Add(c)) Changed(_colors.Count - 1);
    }

    void ReplaceColor(int index)
    {
        if (AskColor(_colors[index]) is { } c && _colors.Replace(index, c)) Changed(index);
    }

    void RemoveColor()
    {
        if (_colors.RemoveAt(_view.Selected)) Changed(Math.Min(_view.Selected, _colors.Count - 1));
    }

    /// <summary>지금 그림의 색이 바뀜: 칸 다시 그리고, 쓰는 중인 사용자 팔레트에도 저장</summary>
    void Changed(int select)
    {
        _view.Bind(_colors, select);
        if (_linked != null && Library.Update(_linked, _colors.Colors)) { SaveLibrary(); RefreshItems(); }
        UpdateHint();
        Edited?.Invoke();
        ColorPicked?.Invoke(select);
    }

    /// <summary>목록 글자(색 수) 다시</summary>
    void RefreshItems()
    {
        _quiet = true;
        var all = Library.All;
        for (int i = 0; i < _list.Items.Count && i < all.Count; i++) _list.Items[i] = new PaletteItem(all[i]);
        _quiet = false;
    }

    void SaveLibrary()
    {
        if (PaletteStore.Save() is { } error) Warn($"팔레트를 저장하지 못했습니다.\n{error}");
    }

    void Warn(string text) => MessageBox.Show(FindForm(), text, "팔레트", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    sealed record PaletteItem(NamedPalette Palette)
    {
        public override string ToString() => (Palette.BuiltIn ? "" : "★ ") + $"{Palette.Name} ({Palette.Colors.Count}색)";
    }
}
