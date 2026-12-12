using System.Text.Json.Serialization;
using System.Text.Json.Nodes;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.HiddenObject;

/// <summary>
/// 숨은그림 찾기 설정 (기획서 3.6): 찾을 항목, 판정 확대(아이템 크기 대비), 최소 판정 반지름(px),
/// 오답 · 힌트 시간 감점(초).
/// 항목(배치 · 아이템 이미지)은 만든 사람이 정한 내용이라 파일에 그대로 저장, 나머지는 플레이 화면에서도 바꾸는 설정.
/// </summary>
public sealed record HiddenObjectOptions(
    List<HiddenItem>? Items = null, double HitPadding = 0.15, double MinHitRadius = 60,
    int WrongPenaltySeconds = 10, int HintPenaltySeconds = 30)
{
    [JsonIgnore]   // 계산 값: 파일에 저장하지 않음
    public IReadOnlyList<HiddenItem> ItemList => Items ?? [];

    public const double MaxHitPadding = 1, MaxMinHitRadius = 300;
    public const int MaxWrongPenalty = 120, MaxHintPenalty = 300;

    /// <summary>범위 안으로 (정규 형태: 파일 설정과 비교 · 저장할 때). 판정 확대는 % 단위, 반지름은 px 단위로 반올림</summary>
    public HiddenObjectOptions Normalized() => new(
        Items,
        Math.Clamp(Math.Round(HitPadding, 2), 0, MaxHitPadding),
        Math.Clamp(Math.Round(MinHitRadius), 0, MaxMinHitRadius),
        Math.Clamp(WrongPenaltySeconds, 0, MaxWrongPenalty),
        Math.Clamp(HintPenaltySeconds, 0, MaxHintPenalty));

    public JsonObject ToJson() => ModeData.Write(this);
    public static HiddenObjectOptions FromJson(JsonObject? data) => ModeData.Read(data, () => new HiddenObjectOptions());
}
