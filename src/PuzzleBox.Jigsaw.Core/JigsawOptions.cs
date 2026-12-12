using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Jigsaw;

/// <summary>
/// 직소 퍼즐 설정 (기획서 3.3): 조각 수 단계 48 / 108 / 192. 실제 격자는 플레이할 때 그림 비율에 맞춰
/// 조각이 정사각형에 가깝도록 고름 (파일에는 조각 수만 저장. 예전 파일의 Columns/Rows는 무시)
/// </summary>
public sealed record JigsawOptions(int Pieces = 48)
{
    public static readonly int[] PieceSteps = [48, 108, 192];
    public const int MinSide = 2, MaxSide = 30;

    public GridSize GridFor(int imageWidth, int imageHeight) => Choose(Pieces, imageWidth, imageHeight);

    /// <summary>조각 수가 target에 가깝고 조각 모양이 정사각형에 가까운 격자</summary>
    public static GridSize Choose(int target, int imageWidth, int imageHeight)
    {
        var best = new GridSize(2, 2);
        double bestScore = double.MaxValue;
        for (int c = MinSide; c <= MaxSide; c++)
            for (int r = MinSide; r <= MaxSide; r++)
            {
                double aspect = (double)imageWidth / c / ((double)imageHeight / r);
                double score = Math.Abs(c * r - target) / (double)target + Math.Abs(Math.Log(aspect)) * 0.8;
                if (score < bestScore) { bestScore = score; best = new GridSize(c, r); }
            }
        return best;
    }

    /// <summary>가장 가까운 조각 수 단계</summary>
    public static int NearestStep(int pieces) => PieceSteps.MinBy(s => Math.Abs(s - pieces));

    public JsonObject ToJson() => ModeData.Write(this);

    /// <summary>읽기 + 정규화 (조각 수는 단계 중 가장 가까운 값)</summary>
    public static JigsawOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new JigsawOptions());
        return o with { Pieces = NearestStep(o.Pieces) };
    }
}
