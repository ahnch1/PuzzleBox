using System.Text.Json.Nodes;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Maze;

/// <summary>
/// 미로찾기 설정 (기획서 3.10): 칸 수 20~60, 실루엣 모양 안에만(모양은 플레이할 때 그림에서 만듦),
/// 지나간 길 주변 답안 공개(RevealTrail, 반경 TrailRadius 칸). 미로 자체는 판 시드로 만든다 (파일에 저장하지 않음)
/// </summary>
public sealed record MazeOptions(
    int Columns = 20, int Rows = 20, bool SilhouetteShape = false,
    bool RevealTrail = false, int TrailRadius = 1)
{
    public const int MinSize = 20, MaxSize = 60, MaxRadius = 5;
    /// <summary>모양 마스크 칸이 이보다 적으면 전체 사각형 미로</summary>
    public const int MinShapeCells = 16;

    /// <summary>미로를 만들 칸: 모양 안에만이면 shape(그림에서 만든 칸 마스크), 아니거나 쓸 수 없으면 null(전체)</summary>
    public bool[]? ActiveCells(bool[]? shape)
    {
        if (!SilhouetteShape || shape == null || shape.Length != Columns * Rows) return null;
        return shape.Count(c => c) >= MinShapeCells ? shape : null;
    }

    public JsonObject ToJson() => ModeData.Write(this);

    /// <summary>읽기 + 범위 맞추기 (예전 파일의 Mask 등 없어진 값은 무시)</summary>
    public static MazeOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new MazeOptions());
        return o with
        {
            Columns = Math.Clamp(o.Columns, MinSize, MaxSize),
            Rows = Math.Clamp(o.Rows, MinSize, MaxSize),
            TrailRadius = Math.Clamp(o.TrailRadius, 0, MaxRadius),
        };
    }
}
