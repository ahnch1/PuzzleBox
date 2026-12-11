namespace PuzzleBox.Core.Grid;

/// <summary>칸 마스크 (그림 모양 칸 등) ↔ base64 비트열. 미로 · 지뢰찾기 공용, 파일에 저장됨</summary>
public static class CellMask
{
    public static string Encode(bool[] cells)
    {
        var bytes = new byte[(cells.Length + 7) / 8];
        for (int i = 0; i < cells.Length; i++) if (cells[i]) bytes[i >> 3] |= (byte)(1 << (i & 7));
        return Convert.ToBase64String(bytes);
    }

    /// <summary>칸 수가 맞지 않거나 잘못된 문자열이면 null</summary>
    public static bool[]? Decode(string? text, int count)
    {
        if (string.IsNullOrEmpty(text)) return null;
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
