using PuzzleBox.Gui;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.HiddenObject.Gui;

/// <summary>
/// 숨은그림 제작 창 (기획서 6.1): 1 아이템 등록(투명 PNG, 이름, 보관함 setting\items 재사용) ·
/// 2 배치(위치 · 크기 · 회전 · 좌우 반전 · 순서) · 3 숨기기 보정(색감 · 가장자리 흐림 · 투명도) ·
/// 4 판정 영역 확인 · 외곽선 등록(이미 그림 속에 있는 물체). 속성 칸은 HiddenLayoutForm.Props.cs
/// </summary>
public sealed partial class HiddenLayoutForm : Form
{
    readonly HiddenLayoutCanvas _canvas = new() { Dock = DockStyle.Fill };
    readonly ListBox _list = new() { Width = 260, Height = 180, IntegralHeight = false };
    readonly Dictionary<string, Bitmap> _sources = new();
    readonly Dictionary<string, (string Key, Bitmap Bmp)> _processed = new();
    readonly PixelBuffer _bgPixels;
    readonly Func<HiddenObjectOptions> _options;
    bool _syncing;

    public List<HiddenItem> Items { get; }
    public Dictionary<string, byte[]> Assets { get; }

    public static string LibraryDir => Path.Combine(AppContext.BaseDirectory, "setting", "items");

    public HiddenLayoutForm(Bitmap background, IEnumerable<HiddenItem> items, IReadOnlyDictionary<string, byte[]> assets, Func<HiddenObjectOptions> options)
    {
        Items = items.ToList();
        Assets = new Dictionary<string, byte[]>(assets);
        _options = options;
        _bgPixels = PixelBuffer.From(background);
        foreach (var item in Items)
            if (item.Asset != null && Assets.TryGetValue(item.Asset, out var png)) _sources[item.Id] = ImageTools.Load(png);

        AppBranding.Apply(this, "숨은그림 배치", editor: true);
        Font = Theme.UiFont;
        Size = new Size(1300, 860);
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;

        _canvas.Background = background;
        _canvas.Items = () => Items;
        _canvas.Processed = GetProcessed;
        _canvas.Options = _options;
        _canvas.SelectionChanged += i => { SyncList(i); };
        _canvas.ItemChanged += (i, item, final) => { Items[i] = item; if (final) LoadProps(); };
        _canvas.OutlineFinished += AddOutline;
        _list.SelectedIndexChanged += (_, _) => { if (_syncing) return; _canvas.Selected = _list.SelectedIndex; _canvas.Invalidate(); LoadProps(); };

        Controls.Add(_canvas);
        Controls.Add(BuildSide());
        RefreshList();
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete && !(ActiveControl is TextBox or NumericUpDown)) { DeleteSelected(); e.Handled = true; } };
    }

    int Sel => _canvas.Selected;

    Bitmap? GetProcessed(HiddenItem item, bool exact)
    {
        if (!_sources.TryGetValue(item.Id, out var src)) return null;
        // 색감 맞춤은 위치에 따라 달라짐
        string key = $"{item.Opacity:0.##}|{item.Feather:0.#}|{item.ColorMatch:0.##}|{item.Scale:0.###}|" +
                     (item.ColorMatch > 0 ? $"{item.X:0}|{item.Y:0}" : "");
        if (_processed.TryGetValue(item.Id, out var c) && (c.Key == key || !exact)) return c.Bmp;
        c.Bmp?.Dispose();
        var bmp = HiddenRenderer.Process(src, item, _bgPixels);
        _processed[item.Id] = (key, bmp);
        return bmp;
    }

    void AddItemFromFile()
    {
        Directory.CreateDirectory(LibraryDir);
        using var dlg = new OpenFileDialog { Filter = "투명 배경 PNG (*.png)|*.png", InitialDirectory = LibraryDir, Multiselect = true, Title = "아이템 (보관함: setting\\items)" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        foreach (var file in dlg.FileNames)
        {
            Bitmap src;
            try { src = ImageTools.Load(File.ReadAllBytes(file)); }
            catch (Exception e) when (e is IOException or ArgumentException) { MessageBox.Show(this, $"{Path.GetFileName(file)}: {e.Message}", Text); continue; }
            // 보관함에 없으면 복사해 다음에도 쓰게
            var lib = Path.Combine(LibraryDir, Path.GetFileName(file));
            if (!File.Exists(lib)) try { File.Copy(file, lib); } catch (IOException) { }
            string id = Guid.NewGuid().ToString("N")[..8];
            double scale = Math.Min(1, Math.Min(_bgPixels.Width, _bgPixels.Height) * 0.1 / Math.Max(src.Width, src.Height));
            var item = new HiddenItem
            {
                Id = id, Name = Path.GetFileNameWithoutExtension(file), Asset = HiddenItem.AssetName(id),
                X = _bgPixels.Width / 2.0, Y = _bgPixels.Height / 2.0, Width = src.Width, Height = src.Height,
                Scale = scale, Z = Items.Count == 0 ? 0 : Items.Max(i => i.Z) + 1,
                MaskSize = HiddenRenderer.MaskSize, Mask = HiddenRenderer.BuildMask(src),
            };
            Assets[item.Asset!] = ImageTools.ToPng(src);
            _sources[id] = src;
            Items.Add(item);
        }
        Select(Items.Count - 1);
    }

    void AddOutline(List<double[]> points)
    {
        string id = Guid.NewGuid().ToString("N")[..8];
        Items.Add(new HiddenItem { Id = id, Name = $"항목 {Items.Count + 1}", Outline = points, Z = -1 });
        Select(Items.Count - 1);
        _name.Focus();
        _name.SelectAll();
    }

    void DeleteSelected()
    {
        if (Sel < 0) return;
        var item = Items[Sel];
        Items.RemoveAt(Sel);
        if (item.Asset != null) Assets.Remove(item.Asset);
        if (_processed.Remove(item.Id, out var c)) c.Bmp.Dispose();
        if (_sources.Remove(item.Id, out var s)) s.Dispose();
        Select(Math.Min(Sel, Items.Count - 1));
    }

    /// <summary>순서: delta = +1 앞으로, -1 뒤로</summary>
    void MoveZ(int delta)
    {
        if (Sel < 0) return;
        var order = Items.Select((it, i) => (it, i)).OrderBy(t => t.it.Z).Select(t => t.i).ToList();
        int k = order.IndexOf(Sel), j = Math.Clamp(k + delta, 0, order.Count - 1);
        (order[k], order[j]) = (order[j], order[k]);
        for (int z = 0; z < order.Count; z++) Items[order[z]] = Items[order[z]] with { Z = z };
        _canvas.Invalidate();
    }

    void Select(int index)
    {
        _canvas.Selected = index;
        RefreshList();
        _canvas.Invalidate();
    }

    void RefreshList()
    {
        _syncing = true;
        _list.Items.Clear();
        foreach (var it in Items) _list.Items.Add((it.IsOutline ? "◇ " : "● ") + (string.IsNullOrWhiteSpace(it.Name) ? "(이름 없음)" : it.Name));
        _list.SelectedIndex = Sel < _list.Items.Count ? Sel : -1;
        _syncing = false;
        LoadProps();
    }

    void SyncList(int i)
    {
        _syncing = true;
        _list.SelectedIndex = i;
        _syncing = false;
        LoadProps();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var s in _sources.Values) s.Dispose();
            foreach (var c in _processed.Values) c.Bmp.Dispose();
        }
        base.Dispose(disposing);
    }
}
