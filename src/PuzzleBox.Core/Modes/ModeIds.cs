namespace PuzzleBox.Core.Modes;

/// <summary>
/// 이름이 바뀐 모드 Id (예전 Id → 지금 Id). 예전 퍼즐 파일 · 진행 파일을 불러올 때 바꿔 읽음.
/// 모드 Id는 파일에 저장되므로, 바꿀 때는 반드시 여기에 추가 (CLAUDE.md 규칙)
/// </summary>
public static class ModeIds
{
    public static IReadOnlyDictionary<string, string> Renamed { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["picross"] = "nonogram",   // 피크로스 → 노노그램 (형식 3)
    };

    /// <summary>지금 Id (바뀐 적 없으면 그대로)</summary>
    public static string Current(string id) => Renamed.TryGetValue(id, out var now) ? now : id;

    /// <summary>지금 Id의 예전 Id들</summary>
    public static IEnumerable<string> OldIdsOf(string id) => Renamed.Where(kv => kv.Value == id).Select(kv => kv.Key);
}
