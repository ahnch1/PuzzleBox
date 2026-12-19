using PuzzleBox.Core.Model;

namespace PuzzleBox.Gui;

/// <summary>메인 창 가운데에 들어가는 퍼즐 종류별 화면</summary>
public interface IPuzzlePage
{
    /// <summary>화면 컨트롤 (보통 this)</summary>
    Control View { get; }
    /// <summary>이 화면이 활성일 때 메인 메뉴에 추가할 항목</summary>
    ToolStripItem[] Menus { get; }
    /// <summary>화면에 보일 때마다</summary>
    void Activate();
    /// <summary>지금 열린 퍼즐 (없으면 null) — 에디터에서 수정할 때</summary>
    PuzzleDocument? Current { get; }
    /// <summary>퍼즐 열기 (progress가 있으면 이어 하기)</summary>
    void OpenPuzzle(PuzzleDocument puzzle, ProgressDocument? progress);
    /// <summary>자동 저장용 현재 진행 상태 (열린 퍼즐이 없으면 null)</summary>
    ProgressDocument? CaptureProgress();
    /// <summary>플레이 화면에서 바꾼 설정을 퍼즐 파일에 저장해 달라는 요청 (PuzzleDocument.Modes가 이미 바뀌어 있음)</summary>
    event Action<PuzzleDocument>? SaveRequested;
    /// <summary>화면이 직접 만든 퍼즐(예: 컬러링 도안 파일)을 셸에서 이 종류로 열어 달라는 요청 (저장된 진행 찾기 · 자동 저장)</summary>
    event Action<PuzzleDocument>? PlayRequested;
    /// <summary>창을 닫아도 되는지</summary>
    bool ConfirmClose();
    void Shutdown();
}
