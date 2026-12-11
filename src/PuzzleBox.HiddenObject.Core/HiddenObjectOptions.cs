using System.Text.Json.Nodes;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.HiddenObject;

/// <summary>
/// 숨은그림 찾기 설정 (기획서 3.6): 찾을 항목, 판정 확대(아이템 크기 대비), 최소 판정 반지름(px),
/// 오답 · 힌트 시간 감점(초)
/// </summary>
public sealed record HiddenObjectOptions(
    List<HiddenItem>? Items = null, double HitPadding = 0.15, double MinHitRadius = 60,
    int WrongPenaltySeconds = 10, int HintPenaltySeconds = 30)
{
    public IReadOnlyList<HiddenItem> ItemList => Items ?? [];

    public JsonObject ToJson() => ModeData.Write(this);
    public static HiddenObjectOptions FromJson(JsonObject? data) => ModeData.Read(data, () => new HiddenObjectOptions());
}
