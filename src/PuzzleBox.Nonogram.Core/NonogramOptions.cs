using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Imaging;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Nonogram;

/// <summary>정답 칸 만드는 방식: 칸 평균 색의 밝기 / 양자화(K색) 결과의 색 밝기</summary>
public enum NonogramMethod { Average, Quantize }

/// <summary>
/// 노노그램 설정 (기획서 3.4): 가로 칸 10 / 15 / 20 / 25 (세로는 그림 비율), 방식(평균 · 양자화), 양자화 색 수(2~16),
/// 기준 밝기(5% 단위), 반전.
/// 정답 칸은 저장하지 않고 플레이할 때 그림(답안, 없으면 원본)에서 만듦 (예전 파일의 Rows · Cells는 무시).
/// 기준 밝기: 평균이면 칸 밝기 &lt; 기준인 칸, 양자화면 밝기 &lt; 기준인 팔레트 색의 칸을 칠함 (반전이면 반대)
/// → 양자화에서는 기준이 어두운 색부터 몇 색을 블럭으로 쓸지 골라 블럭 위치 · 밀도를 정함
/// </summary>
public sealed record NonogramOptions(int Size = 10, float Threshold = 0.5f, bool Invert = false,
    NonogramMethod Method = NonogramMethod.Quantize, int Colors = 4)
{
    public static readonly int[] Sizes = [10, 15, 20, 25];
    public const int MinRows = 5, MaxRows = 30;
    /// <summary>기준 밝기 단계 (1 = 5%)</summary>
    public const int ThresholdStep = 5, MinThresholdPercent = 5, MaxThresholdPercent = 95;
    public const int MinColors = BlockQuantizer.MinColors, MaxColors = BlockQuantizer.MaxColors;

    public static int RowsFor(int size, int imageWidth, int imageHeight) =>
        Math.Clamp((int)Math.Round((double)size * imageHeight / imageWidth), MinRows, MaxRows);

    public GridSize Grid(int imageWidth, int imageHeight) => new(Size, RowsFor(Size, imageWidth, imageHeight));

    /// <summary>기준 밝기 (%)</summary>
    public int ThresholdPercent => (int)Math.Round(Threshold * 100);

    /// <summary>평균 방식: 칸 밝기(0~1, 칸 순서) → 정답 칸: 기준보다 어두우면 칠함 (반전이면 밝으면)</summary>
    public bool[] Solution(IReadOnlyList<float> luminance) => luminance.Select(l => l < Threshold != Invert).ToArray();

    /// <summary>양자화 방식: 블럭 그림 → 정답 칸 (기준보다 어두운 팔레트 색의 칸, 반전이면 밝은 색의 칸)</summary>
    public bool[] Solution(BlockImage blocks) => blocks.Blocks(Threshold, Invert);

    /// <summary>양자화 방식: 팔레트 색마다 칠하는 색인지 (에디터 미리보기)</summary>
    public bool[] BlockColors(BlockImage blocks) => blocks.BlockColors(Threshold, Invert);

    /// <summary>칠한 칸 비율 (%)</summary>
    public static int DensityPercent(IReadOnlyCollection<bool> cells) =>
        cells.Count == 0 ? 0 : (int)Math.Round(cells.Count(c => c) * 100.0 / cells.Count);

    public JsonObject ToJson() => ModeData.Write(this);

    /// <summary>
    /// 읽기 + 정규화: 크기는 가장 가까운 단계, 기준 밝기는 5% 단위 (5~95%), 색 수 2~16.
    /// 방식이 없는 예전 설정은 평균 (예전과 같은 정답 칸 → 예전 진행도 이어서). 설정이 아예 없으면 기본값(양자화)
    /// </summary>
    public static NonogramOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new NonogramOptions());
        var method = data is { Count: > 0 } && !data.ContainsKey("method") ? NonogramMethod.Average
            : Enum.IsDefined(o.Method) ? o.Method : NonogramMethod.Quantize;
        return o with
        {
            Size = Sizes.MinBy(s => Math.Abs(s - o.Size)),
            Threshold = PercentToThreshold(o.ThresholdPercent),
            Method = method,
            Colors = Math.Clamp(o.Colors, MinColors, MaxColors),
        };
    }

    /// <summary>% → 기준 밝기 (5% 단위로 맞춤)</summary>
    public static float PercentToThreshold(int percent)
    {
        int p = Math.Clamp((int)Math.Round(percent / (double)ThresholdStep) * ThresholdStep, MinThresholdPercent, MaxThresholdPercent);
        return p / 100f;
    }
}
