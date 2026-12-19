namespace PuzzleBox.Gui.Play;

/// <summary>
/// 플레이 판 확대 · 축소 틀 (모든 종류 공용, PlayPageBase가 판을 이 안에 넣음).
///   판 안에 스스로 확대하는 보기(IZoomView)가 있으면 그 확대를 쓰고,
///   없으면 판 컨트롤 자체를 화면 × 배율 크기로 키워 스크롤 (휠: 커서 기준 확대 · 축소, 가운데 버튼 끌기 · 스크롤 막대: 이동)
///   비율 고정(Locked): 휠 · 버튼으로 확대가 바뀌지 않음 (잘못 건드려 확대되는 것 막기). 그때 휠은 스크롤
/// </summary>
public sealed class ZoomFrame : Panel
{
    public const double Step = 1.25;
    const double GenericMax = 4;
    readonly Control _content;
    readonly HashSet<IZoomView> _hooked = new();
    double _zoom = 1;
    bool _locked, _panning;
    Point _panStart, _scrollStart;

    /// <summary>확대 배율 · 비율 고정이 바뀜</summary>
    public event Action? ZoomChanged;

    public ZoomFrame(Control content)
    {
        _content = content;
        Dock = DockStyle.Fill;
        AutoScroll = true;
        BackColor = content.BackColor;
        content.Dock = DockStyle.Fill;
        Controls.Add(content);
        content.MouseWheel += OnContentWheel;
        content.MouseDown += (_, e) => { if (e.Button == MouseButtons.Middle && Generic && _zoom > 1) { _panning = true; _panStart = Cursor.Position; _scrollStart = new Point(-AutoScrollPosition.X, -AutoScrollPosition.Y); } };
        content.MouseMove += (_, _) => { if (_panning) { var c = Cursor.Position; AutoScrollPosition = new Point(_scrollStart.X - (c.X - _panStart.X), _scrollStart.Y - (c.Y - _panStart.Y)); } };
        content.MouseUp += (_, e) => { if (e.Button == MouseButtons.Middle) _panning = false; };
    }

    /// <summary>판 안의 IZoomView. 새로 찾은 것은 비율 고정 · 알림을 연결 (판이 나중에 넣은 보기도)</summary>
    IZoomView[] Targets()
    {
        var list = new List<IZoomView>();
        Collect(_content, list);
        foreach (var t in list)
            if (_hooked.Add(t)) { t.ZoomLocked = _locked; t.ZoomChanged += () => ZoomChanged?.Invoke(); }
        return list.ToArray();
    }

    static void Collect(Control c, List<IZoomView> list)
    {
        if (c is IZoomView z) list.Add(z);
        foreach (Control child in c.Controls) Collect(child, list);
    }

    bool Generic => Targets().Length == 0;

    /// <summary>오른쪽 위 확대 막대를 붙일 컨트롤: 확대 보기가 하나면 그 보기, 아니면 이 틀</summary>
    public Control BarAnchor => Targets() is [Control one] ? one : this;

    public double Zoom => Targets() is [var t, ..] ? t.Zoom : _zoom;
    public double MaxZoom => Targets() is [var t, ..] ? t.MaxZoom : GenericMax;

    public bool Locked
    {
        get => _locked;
        set
        {
            _locked = value;
            foreach (var t in Targets()) t.ZoomLocked = value;
            ZoomChanged?.Invoke();
        }
    }

    /// <summary>배율을 factor배로 (가운데 기준). 비율 고정이면 안 함</summary>
    public void ZoomBy(double factor) => ZoomTo(Zoom * factor, null);

    /// <summary>화면 맞춤 (배율 1). 비율 고정이면 안 함</summary>
    public void Fit() => ZoomTo(1, null);

    /// <summary>새 판을 열 때: 판 확대를 맞춤으로 (비율 고정이어도. 확대 보기는 그림을 넣을 때 스스로 맞춤)</summary>
    public void ResetZoom()
    {
        if (!Generic || _zoom <= 1) { ZoomChanged?.Invoke(); return; }
        bool locked = _locked;
        _locked = false;
        ZoomTo(1, null);
        _locked = locked;
    }

    /// <summary>at: 이 틀의 좌표 (null이면 가운데)</summary>
    void ZoomTo(double zoom, Point? at)
    {
        if (_locked || !Visible) return;
        if (Targets() is [var t, ..])
        {
            Point? local = at is { } p && t is Control c ? c.PointToClient(PointToScreen(p)) : null;
            t.ZoomAt(zoom, local);
            return;
        }
        zoom = Math.Clamp(zoom, 1, GenericMax);
        if (Math.Abs(zoom - _zoom) < 1e-6) return;
        var a = at ?? new Point(ClientSize.Width / 2, ClientSize.Height / 2);
        var before = new PointF((a.X - _content.Left) / (float)_zoom, (a.Y - _content.Top) / (float)_zoom);   // 배율 1 기준 판 좌표
        _zoom = zoom;
        SuspendLayout();
        if (_zoom <= 1) { _content.Dock = DockStyle.Fill; AutoScrollPosition = Point.Empty; }
        else
        {
            _content.Dock = DockStyle.None;
            _content.Size = ScaledSize;
            AutoScrollPosition = new Point((int)(before.X * _zoom - a.X), (int)(before.Y * _zoom - a.Y));
        }
        ResumeLayout();
        ZoomChanged?.Invoke();
    }

    Size ScaledSize => new((int)(Width * _zoom), (int)(Height * _zoom));

    void OnContentWheel(object? sender, MouseEventArgs e)
    {
        if (_locked || !Generic) return;   // 고정이면 스크롤 (처리 안 하면 이 틀로 넘어감)
        ZoomTo(_zoom * (e.Delta > 0 ? Step : 1 / Step), PointToClient(_content.PointToScreen(e.Location)));
        if (e is HandledMouseEventArgs h) h.Handled = true;
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        if (_zoom > 1 && _content.Dock == DockStyle.None) _content.Size = ScaledSize;
    }

    // 판을 누를 때 판 왼쪽 위로 스크롤이 튀지 않게
    protected override Point ScrollToControl(Control activeControl) => DisplayRectangle.Location;
}
