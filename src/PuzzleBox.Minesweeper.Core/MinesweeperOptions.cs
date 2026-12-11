using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Minesweeper;

/// <summary>지뢰 배치: 무작위 / 그림 모양 안에만 / 그림 모양 밖에만 (모양은 에디터가 만든 칸 마스크)</summary>
public enum MinePlacement { Random, InShape, OutsideShape }

/// <summary>
/// 지뢰찾기 설정 (기획서 3.8): 10×10 ~ 30×30, 지뢰 수, 목숨(기본 3), 추측 없는 배치 검사, 지뢰 배치 방식
/// </summary>
public sealed record MinesweeperOptions(
    int Columns = 10, int Rows = 10, int Mines = 15, int Lives = 3, bool NoGuess = true,
    MinePlacement Placement = MinePlacement.Random, string? Mask = null)
{
    public const int MinSize = 10, MaxSize = 30, MaxLives = 9;

    public GridSize Grid => new(Columns, Rows);

    /// <summary>지뢰를 둘 수 있는 칸 (null이면 전체)</summary>
    public bool[]? AllowedCells()
    {
        if (Placement == MinePlacement.Random) return null;
        var shape = CellMask.Decode(Mask, Columns * Rows);
        if (shape == null) return null;
        return Placement == MinePlacement.InShape ? shape : shape.Select(c => !c).ToArray();
    }

    public JsonObject ToJson() => ModeData.Write(this);

    public static MinesweeperOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new MinesweeperOptions());
        int cols = Math.Clamp(o.Columns, MinSize, MaxSize), rows = Math.Clamp(o.Rows, MinSize, MaxSize);
        return o with
        {
            Columns = cols, Rows = rows,
            Mines = Math.Clamp(o.Mines, 1, cols * rows - 9),
            Lives = Math.Clamp(o.Lives, 1, MaxLives),
        };
    }
}
