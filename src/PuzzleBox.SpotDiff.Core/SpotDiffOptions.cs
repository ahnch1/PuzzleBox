using System.Text.Json.Nodes;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.SpotDiff;

/// <summary>다른 곳 하나: 이미지 좌표 사각형 (화면에는 사각형을 감싸는 타원으로 표시)</summary>
public sealed record DiffRegion(string Id, double X, double Y, double Width, double Height)
{
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;

    /// <summary>사각형 + 여유 pad px (모서리는 둥글게)</summary>
    public bool Contains(double x, double y, double pad)
    {
        double dx = Math.Max(0, Math.Abs(x - CenterX) - Width / 2), dy = Math.Max(0, Math.Abs(y - CenterY) - Height / 2);
        return dx * dx + dy * dy <= pad * pad;
    }
}

/// <summary>
/// 틀린그림 찾기 설정 (기획서 3.7): 다른 곳 목록, 자동 추출 기준(채널 차이 0~255, 최소 크기 px),
/// 판정 여유(px), 오답 · 힌트 감점(초)
/// </summary>
public sealed record SpotDiffOptions(
    List<DiffRegion>? Regions = null, int DiffThreshold = 40, int MinRegionPixels = 200,
    double HitPadding = 24, int WrongPenaltySeconds = 10, int HintPenaltySeconds = 30)
{
    public IReadOnlyList<DiffRegion> RegionList => Regions ?? [];

    public JsonObject ToJson() => ModeData.Write(this);
    public static SpotDiffOptions FromJson(JsonObject? data) => ModeData.Read(data, () => new SpotDiffOptions());
}
