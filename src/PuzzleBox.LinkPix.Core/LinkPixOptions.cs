using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Imaging;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.LinkPix;

/// <summary>칸 색 만들기: 평균(픽셀화 + 간단한 색 줄이기) / 양자화(BlockQuantizer: 필터 · 대비 · K-평균)</summary>
public enum LinkPixMethod { Average, Quantize }

/// <summary>
/// Link-a-Pix 설정 (기획서 3.5): 가로 칸(세로는 그림 비율), 색 수, 경로 최대 길이, 칸 색 방식,
/// 기준 밝기(Threshold %, 이보다 어두운 색의 칸만 블럭. 반전이면 밝은 색. 100%면 모든 칸) · 반전.
/// 블럭이 아닌 칸은 빈 배경 (경로 · 숫자 없음).
/// 퍼즐 파일에는 이 설정만 저장. 픽셀화 · 색 줄이기 · 경로 생성은 플레이할 때 그림 + 설정 + 판 시드로 만듦
/// (예전 파일의 Rows · Palette · Cells · Paths · Unique는 읽을 때 무시, 없는 값은 기본값 = 예전과 같은 퍼즐)
/// </summary>
public sealed record LinkPixOptions(int Columns = 15, int Colors = 3, int MaxLength = 8,
    LinkPixMethod Method = LinkPixMethod.Average, int Threshold = 100, bool Invert = false)
{
    public static readonly int[] Sizes = [10, 15, 20, 25, 32, 40, 48, 64];
    public const int MinColors = 2, MaxColors = 16, MinRows = 5, MaxRows = 112, MinLength = 3, MaxLengthLimit = 12;
    public const int ThresholdStep = 5, AllBlocks = 100;

    public static int RowsFor(int columns, int imageWidth, int imageHeight) =>
        Math.Clamp((int)Math.Round((double)columns * imageHeight / imageWidth), MinRows, MaxRows);

    /// <summary>그림 크기에 맞춘 격자 (세로 칸 수는 그림 비율)</summary>
    public GridSize Grid(int imageWidth, int imageHeight) => new(Columns, RowsFor(Columns, imageWidth, imageHeight));

    /// <summary>가장 가까운 크기 (Sizes 중 하나)</summary>
    public static int NearestSize(int columns) => Sizes.OrderBy(s => Math.Abs(s - columns)).First();

    /// <summary>기준 밝기를 0~100, 5 단위로</summary>
    public static int NormalizeThreshold(int threshold) =>
        Math.Clamp((int)Math.Round(threshold / (double)ThresholdStep) * ThresholdStep, 0, AllBlocks);

    /// <summary>
    /// 팔레트(0xRRGGBB) 색마다 블럭인지: 밝기 &lt; 기준 (반전이면 밝기 ≥ 기준). 100%면 모두 블럭.
    /// 하나도 없으면 가장 어두운 색(반전이면 가장 밝은 색) 하나를 블럭으로 (빈 퍼즐이 되지 않게)
    /// </summary>
    public bool[] BlockColors(int[] palette)
    {
        if (Threshold >= AllBlocks) return palette.Select(_ => true).ToArray();
        float t = Threshold / 100f;
        var blocks = palette.Select(c => BlockImage.Luminance(c) < t != Invert).ToArray();
        if (palette.Length > 0 && !blocks.Any(b => b))
        {
            int pick = 0;
            for (int i = 1; i < palette.Length; i++)
                if (Invert ? BlockImage.Luminance(palette[i]) > BlockImage.Luminance(palette[pick]) : BlockImage.Luminance(palette[i]) < BlockImage.Luminance(palette[pick])) pick = i;
            blocks[pick] = true;
        }
        return blocks;
    }

    /// <summary>칸 색 번호 → 퍼즐 칸 색 (블럭이 아닌 색의 칸은 LinkPixPuzzle.Empty)</summary>
    public int[] ApplyBlocks(int[] index, int[] palette)
    {
        var blocks = BlockColors(palette);
        return index.Select(i => blocks[i] ? i : LinkPixPuzzle.Empty).ToArray();
    }

    public JsonObject ToJson() => ModeData.Write(this);

    /// <summary>읽고 정규 형태로 (크기는 Sizes 중 하나, 색 수 · 길이 · 기준 밝기는 범위 안, 모르는 방식은 평균)</summary>
    public static LinkPixOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new LinkPixOptions());
        return new LinkPixOptions(NearestSize(o.Columns), Math.Clamp(o.Colors, MinColors, MaxColors), Math.Clamp(o.MaxLength, MinLength, MaxLengthLimit),
            Enum.IsDefined(o.Method) ? o.Method : LinkPixMethod.Average, NormalizeThreshold(o.Threshold), o.Invert);
    }
}
