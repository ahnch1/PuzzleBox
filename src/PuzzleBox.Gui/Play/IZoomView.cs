namespace PuzzleBox.Gui.Play;

/// <summary>
/// 스스로 확대 · 축소하는 판 보기 (ZoomPanView, 직소 탁자 …).
/// ZoomFrame은 판 안에서 이것을 찾으면 판을 키우는 대신 이 보기의 확대를 쓴다.
/// </summary>
public interface IZoomView
{
    /// <summary>1 = 화면 맞춤</summary>
    double Zoom { get; }
    double MaxZoom { get; }
    /// <summary>비율 고정: 휠 · 버튼으로 확대가 바뀌지 않음 (이동은 됨)</summary>
    bool ZoomLocked { get; set; }
    /// <summary>확대 바꾸기. anchor: 그 자리(이 보기 좌표)가 그대로 있도록, null이면 가운데 기준</summary>
    void ZoomAt(double zoom, Point? anchor);
    event Action? ZoomChanged;
}
