using PuzzleBox.Core.Modes;

namespace PuzzleBox.Gui;

/// <summary>
/// 퍼즐 종류 하나를 셸에 붙이는 진입점. 종류별 *.Gui 프로젝트에 하나씩 두면
/// 셸(PuzzleBox.Windows)이 실행 폴더의 PuzzleBox.*.Gui.dll 에서 자동으로 찾아 탐색 막대에 추가한다.
/// 매개변수 없는 public 생성자가 필요.
/// </summary>
public interface IPuzzleModule
{
    IPuzzleMode Mode { get; }
    /// <summary>탐색 막대 아이콘 글자 (Segoe UI Symbol)</summary>
    string Glyph { get; }
    /// <summary>탐색 막대 · 머리글 강조색</summary>
    Color Accent { get; }
    /// <summary>플레이 화면 (셸이 한 번 만들어 계속 유지)</summary>
    IPuzzlePage CreatePage();
    /// <summary>에디터에서 이 종류의 설정 화면. null이면 에디터에서 아직 만들 수 없는 종류</summary>
    Editor.ModeOptionsEditor? CreateOptionsEditor() => null;
}
