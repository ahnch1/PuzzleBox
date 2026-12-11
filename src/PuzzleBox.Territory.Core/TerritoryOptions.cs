using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Territory;

/// <summary>적 종류: 대각선으로 튕김 / 가로로 왕복 / 세로로 왕복</summary>
public enum EnemyKind { Bounce, PatrolH, PatrolV }

/// <summary>적 하나 (칸 좌표, 이동 방향 ±1)</summary>
public sealed record TerritoryEnemy(int X, int Y, EnemyKind Kind, int Dx = 1, int Dy = 1);

/// <summary>
/// 땅따먹기 설정 (기획서 3.9): 칸 수, 목표 면적, 선 긋기 횟수 제한, 턴제/실시간,
/// 적(정해 두지 않으면 시드로 무작위 배치 · 종류별 수), 장애물(칸 마스크)
/// </summary>
public sealed record TerritoryOptions(
    int Columns = 40, int Rows = 0, float TargetArea = 0.8f, int MaxLines = 20, bool RealTime = false,
    int BounceCount = 2, int PatrolCount = 1, List<TerritoryEnemy>? Enemies = null, string? Obstacles = null)
{
    public static readonly int[] Sizes = [30, 40, 50];
    public const int MinRows = 15, MaxRows = 60;

    public static int RowsFor(int columns, int imageWidth, int imageHeight) =>
        Math.Clamp((int)Math.Round((double)columns * imageHeight / imageWidth), MinRows, MaxRows);

    public GridSize Grid(int imageWidth, int imageHeight) => new(Columns, Rows >= MinRows ? Rows : RowsFor(Columns, imageWidth, imageHeight));

    /// <summary>장애물 칸 (테두리는 늘 제외)</summary>
    public bool[] ObstacleCells(GridSize grid)
    {
        var cells = CellMask.Decode(Obstacles, grid.Count) ?? new bool[grid.Count];
        for (int i = 0; i < grid.Count; i++) if (TerritoryGame.IsBorder(grid, i)) cells[i] = false;
        return cells;
    }

    public JsonObject ToJson() => ModeData.Write(this);
    public static TerritoryOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new TerritoryOptions());
        return o with
        {
            Columns = Math.Clamp(o.Columns, 20, 60), TargetArea = Math.Clamp(o.TargetArea, 0.3f, 0.98f),
            MaxLines = Math.Clamp(o.MaxLines, 1, 99), BounceCount = Math.Clamp(o.BounceCount, 0, 10), PatrolCount = Math.Clamp(o.PatrolCount, 0, 10),
        };
    }
}
