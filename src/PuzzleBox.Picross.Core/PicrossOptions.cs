using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Picross;

/// <summary>
/// 피크로스 설정 (기획서 3.4): 가로 칸 10 / 15 / 20 / 25 (세로는 그림 비율), 픽셀화 기준 밝기(5% 단위), 반전.
/// 정답 칸은 저장하지 않고 플레이할 때 그림(답안, 없으면 원본)을 픽셀화해 만듦 (예전 파일의 Rows · Cells는 무시)
/// </summary>
public sealed record PicrossOptions(int Size = 10, float Threshold = 0.5f, bool Invert = false)
{
    public static readonly int[] Sizes = [10, 15, 20, 25];
    public const int MinRows = 5, MaxRows = 30;
    /// <summary>기준 밝기 단계 (1 = 5%)</summary>
    public const int ThresholdStep = 5, MinThresholdPercent = 5, MaxThresholdPercent = 95;

    public static int RowsFor(int size, int imageWidth, int imageHeight) =>
        Math.Clamp((int)Math.Round((double)size * imageHeight / imageWidth), MinRows, MaxRows);

    public GridSize Grid(int imageWidth, int imageHeight) => new(Size, RowsFor(Size, imageWidth, imageHeight));

    /// <summary>기준 밝기 (%)</summary>
    public int ThresholdPercent => (int)Math.Round(Threshold * 100);

    /// <summary>칸 밝기(0~1, 칸 순서) → 정답 칸: 기준보다 어두우면 칠함 (반전이면 밝으면)</summary>
    public bool[] Solution(IReadOnlyList<float> luminance) => luminance.Select(l => l < Threshold != Invert).ToArray();

    public JsonObject ToJson() => ModeData.Write(this);

    /// <summary>읽기 + 정규화: 크기는 가장 가까운 단계, 기준 밝기는 5% 단위 (5~95%)</summary>
    public static PicrossOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new PicrossOptions());
        return o with { Size = Sizes.MinBy(s => Math.Abs(s - o.Size)), Threshold = PercentToThreshold(o.ThresholdPercent) };
    }

    /// <summary>% → 기준 밝기 (5% 단위로 맞춤)</summary>
    public static float PercentToThreshold(int percent)
    {
        int p = Math.Clamp((int)Math.Round(percent / (double)ThresholdStep) * ThresholdStep, MinThresholdPercent, MaxThresholdPercent);
        return p / 100f;
    }
}
