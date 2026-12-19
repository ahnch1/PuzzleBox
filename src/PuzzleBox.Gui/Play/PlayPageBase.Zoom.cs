namespace PuzzleBox.Gui.Play;

/// <summary>
/// 플레이 화면 확대 · 축소 (모든 종류 공용): 판은 ZoomFrame 안에, 판 오른쪽 위 구석에 ZoomBar(－ 배율 ＋ 맞춤 · 비율 고정).
/// 보기 메뉴: 확대 Ctrl++ · 축소 Ctrl+- · 화면 맞춤 Ctrl+0 · 비율 고정
/// </summary>
public abstract partial class PlayPageBase
{
    ZoomFrame _frame = null!;
    ZoomBar _zoomBar = null!;

    /// <summary>생성자에서 _view를 넣기 전에: 판을 담을 틀 (Controls에는 생성자가 넣음)</summary>
    ZoomFrame CreateZoomFrame()
    {
        _frame = new ZoomFrame(_view) { Visible = false };
        _zoomBar = new ZoomBar(_frame, Activate) { Visible = false };
        _frame.VisibleChanged += (_, _) => { _zoomBar.Visible = _frame.Visible; PlaceZoomBar(); };
        _frame.Layout += (_, _) => PlaceZoomBar();
        _view.Layout += (_, _) => PlaceZoomBar();
        _zoomBar.SizeChanged += (_, _) => PlaceZoomBar();
        return _frame;
    }

    /// <summary>생성자 끝에서: 확대 막대를 맨 앞에</summary>
    void AddZoomBar()
    {
        Controls.Add(_zoomBar);
        Controls.SetChildIndex(_zoomBar, 0);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        PlaceZoomBar();
    }

    /// <summary>판(확대 보기가 하나면 그 보기) 오른쪽 위 구석</summary>
    void PlaceZoomBar()
    {
        if (_zoomBar == null || !_frame.Visible || !IsHandleCreated) return;
        var a = _frame.BarAnchor;
        if (!a.IsHandleCreated) return;
        var corner = PointToClient(a.PointToScreen(new Point(a.ClientSize.Width, 0)));
        _zoomBar.Location = new Point(Math.Max(0, corner.X - _zoomBar.Width - 6), corner.Y + 6);
    }

    IEnumerable<ToolStripItem> ZoomMenuItems()
    {
        ToolStripMenuItem Item(string text, Keys key, string keyText, Action click) =>
            new(text, null, (_, _) => { click(); Activate(); }, key) { ShortcutKeyDisplayString = keyText };
        var zoomIn = Item("확대(&I)", Keys.Control | Keys.Oemplus, "Ctrl++", () => _frame.ZoomBy(ZoomFrame.Step));
        var zoomOut = Item("축소(&O)", Keys.Control | Keys.OemMinus, "Ctrl+-", () => _frame.ZoomBy(1 / ZoomFrame.Step));
        var fit = Item("화면 맞춤(&F)", Keys.Control | Keys.D0, "Ctrl+0", _frame.Fit);
        var lockItem = new ToolStripMenuItem("비율 고정(&L)");
        lockItem.Click += (_, _) => _frame.Locked = !_frame.Locked;
        void Sync()
        {
            lockItem.Checked = _frame.Locked;
            zoomIn.Enabled = zoomOut.Enabled = fit.Enabled = !_frame.Locked;
        }
        _frame.ZoomChanged += Sync;
        Sync();
        return [zoomIn, zoomOut, fit, lockItem];
    }
}
