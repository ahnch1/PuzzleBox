using System.Text.Json.Nodes;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Maze;

/// <summary>
/// 미로찾기 설정 (기획서 3.10): 칸 수 20~60, 실루엣 모양 안에만(Mask: 에디터가 그림에서 만든 칸 마스크),
/// 지나간 길 주변 답안 공개(RevealTrail, 반경 TrailRadius 칸)
/// </summary>
public sealed record MazeOptions(
    int Columns = 20, int Rows = 20, bool SilhouetteShape = false, string? Mask = null,
    bool RevealTrail = false, int TrailRadius = 1)
{
    public const int MinSize = 20, MaxSize = 60;

    /// <summary>미로를 만들 칸 (null이면 전체). 길이가 맞지 않거나 너무 작으면 전체</summary>
    public bool[]? ActiveCells()
    {
        if (!SilhouetteShape || Mask == null) return null;
        var cells = MazeMask.Decode(Mask, Columns * Rows);
        return cells != null && cells.Count(c => c) >= 16 ? cells : null;
    }

    public JsonObject ToJson() => ModeData.Write(this);

    public static MazeOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new MazeOptions());
        return o with
        {
            Columns = Math.Clamp(o.Columns, MinSize, MaxSize),
            Rows = Math.Clamp(o.Rows, MinSize, MaxSize),
            TrailRadius = Math.Clamp(o.TrailRadius, 0, 5),
        };
    }
}

/// <summary>칸 마스크 ↔ base64 비트열</summary>
public static class MazeMask
{
    public static string Encode(bool[] cells)
    {
        var bytes = new byte[(cells.Length + 7) / 8];
        for (int i = 0; i < cells.Length; i++) if (cells[i]) bytes[i >> 3] |= (byte)(1 << (i & 7));
        return Convert.ToBase64String(bytes);
    }

    public static bool[]? Decode(string text, int count)
    {
        try
        {
            var bytes = Convert.FromBase64String(text);
            if (bytes.Length != (count + 7) / 8) return null;
            var cells = new bool[count];
            for (int i = 0; i < count; i++) cells[i] = (bytes[i >> 3] & (1 << (i & 7))) != 0;
            return cells;
        }
        catch (FormatException) { return null; }
    }
}
