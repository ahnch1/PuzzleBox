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
/// 틀린그림 찾기 설정 (기획서 3.7): 자동 추출 기준(채널 차이, 최소 크기 px), 판정 여유(px), 오답 · 힌트 감점(초).
/// 다른 곳 목록은 파일에 두지 않고 플레이할 때 원본 · 답안 차이로 추출 (Extract).
/// 예전 파일의 "regions"는 읽을 때 무시됨.
/// </summary>
public sealed record SpotDiffOptions(
    int DiffThreshold = 40, int MinRegionPixels = 200,
    double HitPadding = 24, int WrongPenaltySeconds = 10, int HintPenaltySeconds = 30)
{
    public const int MinThreshold = 5, MaxThreshold = 200, MinPixels = 10, MaxPixels = 20000,
        MaxPadding = 200, MaxWrongPenalty = 120, MaxHintPenalty = 300;

    /// <summary>범위 안으로 (정규 형태: 파일 설정과 비교 · 저장할 때)</summary>
    public SpotDiffOptions Normalized() => new(
        Math.Clamp(DiffThreshold, MinThreshold, MaxThreshold),
        Math.Clamp(MinRegionPixels, MinPixels, MaxPixels),
        Math.Clamp(Math.Round(HitPadding), 0, MaxPadding),
        Math.Clamp(WrongPenaltySeconds, 0, MaxWrongPenalty),
        Math.Clamp(HintPenaltySeconds, 0, MaxHintPenalty));

    /// <summary>원본 a · 답안 b (BGRA, 같은 크기)에서 이 설정으로 다른 곳 추출</summary>
    public List<DiffRegion> Extract(byte[] a, byte[] b, int width, int height)
    {
        var o = Normalized();
        return DiffExtractor.Extract(a, b, width, height, o.DiffThreshold, o.MinRegionPixels);
    }

    public JsonObject ToJson() => ModeData.Write(this);
    public static SpotDiffOptions FromJson(JsonObject? data) => ModeData.Read(data, () => new SpotDiffOptions());
}
