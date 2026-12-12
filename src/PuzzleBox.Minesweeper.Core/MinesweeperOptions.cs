using System.Text.Json.Serialization;
using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Minesweeper;

/// <summary>지뢰 배치: 무작위 / 그림 모양 안에만 / 그림 모양 밖에만 (모양은 플레이할 때 그림에서 만든 칸 마스크)</summary>
public enum MinePlacement { Random, InShape, OutsideShape }

/// <summary>
/// 지뢰찾기 설정 (기획서 3.8): 10×10 ~ 30×30, 지뢰 수, 목숨(기본 3), 추측 없는 배치 검사, 지뢰 배치 방식.
/// 퍼즐 파일에는 이 설정만 저장. 모양 마스크는 플레이할 때 그림에서, 지뢰 배치는 판 시드 + 첫 칸으로 만듦
/// (예전 파일의 Mask는 읽을 때 무시)
/// </summary>
public sealed record MinesweeperOptions(
    int Columns = 10, int Rows = 10, int Mines = 15, int Lives = 3, bool NoGuess = true,
    MinePlacement Placement = MinePlacement.Random)
{
    public const int MinSize = 10, MaxSize = 30, MaxLives = 9;

    [JsonIgnore]   // 계산 값: 파일에 저장하지 않음
    public GridSize Grid => new(Columns, Rows);

    /// <summary>이 크기에서 둘 수 있는 최대 지뢰 수 (첫 칸과 둘레 9칸은 비움)</summary>
    public static int MaxMines(int columns, int rows) => columns * rows - 9;

    /// <summary>지뢰를 둘 수 있는 칸 (null이면 전체). shape: 그림 모양 칸 마스크 (없거나 칸 수가 다르면 전체)</summary>
    public bool[]? AllowedCells(bool[]? shape)
    {
        if (Placement == MinePlacement.Random || shape == null || shape.Length != Columns * Rows) return null;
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
            Mines = Math.Clamp(o.Mines, 1, MaxMines(cols, rows)),
            Placement = Enum.IsDefined(o.Placement) ? o.Placement : MinePlacement.Random,
            Lives = Math.Clamp(o.Lives, 1, MaxLives),
        };
    }
}
