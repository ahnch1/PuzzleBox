namespace PuzzleBox.Core.Modes;

/// <summary>
/// 퍼즐 종류 하나 (회전 · 슬라이딩 · 직소 …). 종류별 *.Core 프로젝트가 하나씩 구현한다.
/// Id는 퍼즐 파일 헤더 · 진행 파일에 저장되므로 한 번 정하면 바꾸지 않는다.
/// </summary>
public interface IPuzzleMode
{
    /// <summary>파일에 저장되는 고유 이름 (소문자 영문, 예: "rotation")</summary>
    string Id { get; }
    /// <summary>화면에 보이는 이름 (예: "회전 퍼즐")</summary>
    string DisplayName { get; }
    /// <summary>한 줄 설명</summary>
    string Description { get; }
    /// <summary>표시 순서 (기획서 3장 순서)</summary>
    int Order { get; }
    /// <summary>개발 단계 (기획서 8.1: 1~4)</summary>
    int Stage { get; }
}
