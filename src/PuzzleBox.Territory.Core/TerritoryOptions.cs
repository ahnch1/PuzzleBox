using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Territory;

/// <summary>적 종류: 대각선으로 튕김 / 가로로 왕복 / 세로로 왕복</summary>
public enum EnemyKind { Bounce, PatrolH, PatrolV }

/// <summary>적 하나 (칸 좌표, 이동 방향 ±1)</summary>
public sealed record TerritoryEnemy(int X, int Y, EnemyKind Kind, int Dx = 1, int Dy = 1);

/// <summary>
/// 땅따먹기 설정 (기획서 3.9): 가로 칸 수(세로는 그림 비율), 목표 면적, 선 긋기 횟수 제한, 턴제/실시간,
/// 종류별 적 수, 장애물 덩어리 수. 적 · 장애물 배치는 판 시드로 만든다 (파일에 저장하지 않음)
/// </summary>
public sealed record TerritoryOptions(
    int Columns = 40, float TargetArea = 0.8f, int MaxLines = 20, bool RealTime = false,
    int BounceCount = 2, int PatrolCount = 1, int ObstacleCount = 0)
{
    public static readonly int[] Sizes = [30, 40, 50];
    public const int MinRows = 15, MaxRows = 60;
    public const int MinTarget = 30, MaxTarget = 98, MaxLinesLimit = 99, MaxEnemies = 10, MaxObstacles = 10;

    public static int RowsFor(int columns, int imageWidth, int imageHeight) =>
        Math.Clamp((int)Math.Round((double)columns * imageHeight / imageWidth), MinRows, MaxRows);

    /// <summary>판 크기: 세로는 그림 비율로</summary>
    public GridSize Grid(int imageWidth, int imageHeight) => new(Columns, RowsFor(Columns, imageWidth, imageHeight));

    public JsonObject ToJson() => ModeData.Write(this);

    /// <summary>읽기 + 범위 맞추기 (예전 파일의 Rows · Enemies · Obstacles는 무시)</summary>
    public static TerritoryOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new TerritoryOptions());
        return o with
        {
            Columns = Sizes.MinBy(s => Math.Abs(s - o.Columns)),
            TargetArea = MathF.Round(Math.Clamp(o.TargetArea, MinTarget / 100f, MaxTarget / 100f) * 100) / 100,
            MaxLines = Math.Clamp(o.MaxLines, 1, MaxLinesLimit),
            BounceCount = Math.Clamp(o.BounceCount, 0, MaxEnemies), PatrolCount = Math.Clamp(o.PatrolCount, 0, MaxEnemies),
            ObstacleCount = Math.Clamp(o.ObstacleCount, 0, MaxObstacles),
        };
    }
}
