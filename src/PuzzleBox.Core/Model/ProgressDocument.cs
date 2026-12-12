using System.Text.Json.Nodes;

namespace PuzzleBox.Core.Model;

/// <summary>진행 파일 (기획서 6.2): 퍼즐 하나를 한 종류로 플레이한 상태 (퍼즐 Id + 모드 Id마다 하나). 종류별 상태는 State(JSON)에.</summary>
public sealed class ProgressDocument
{
    public int Format { get; set; } = 1;
    public required Guid PuzzleId { get; set; }
    public required string ModeId { get; set; }
    public int Moves { get; set; }
    public TimeSpan Elapsed { get; set; }
    public bool Completed { get; set; }
    public DateTimeOffset Saved { get; set; } = DateTimeOffset.Now;
    /// <summary>이 판의 설정 (플레이 화면에서 바꿨을 수 있음). null이면 퍼즐 파일의 설정</summary>
    public JsonObject? Settings { get; set; }
    /// <summary>이 판을 만든 시드 (새로 섞었으면 퍼즐 시드와 다름). null이면 퍼즐 시드</summary>
    public ulong? Seed { get; set; }
    /// <summary>종류별 상태 (배치 · 회전, 칠한 칸, 연 칸, 경로 …)</summary>
    public JsonObject State { get; set; } = new();
}
