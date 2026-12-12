using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Territory;

public sealed partial class TerritoryGame
{
    sealed record State(int Columns, int Rows, string Claimed, List<TerritoryEnemy> Enemies, int Player, int TrailStart, int[] Trail, int Lines, int Moves);

    public JsonObject ToJson() => ModeData.Write(new State(Grid.Columns, Grid.Rows,
        CellMask.Encode(_cells.Select(c => c == Claimed).ToArray()), Enemies, Player, TrailStart, _trail.ToArray(), LinesUsed, Moves));

    /// <summary>저장된 진행. 판 크기 · 장애물(설정 · 시드로 만든 판)이 맞지 않으면 null</summary>
    public static TerritoryGame? FromJson(JsonObject? data, GridSize grid, TerritoryOptions options, ulong seed)
    {
        var s = ModeData.Read<State?>(data, () => null);
        if (s == null || s.Columns != grid.Columns || s.Rows != grid.Rows || s.Enemies == null || s.Trail == null) return null;
        var claimed = CellMask.Decode(s.Claimed, grid.Count);
        var g = new TerritoryGame(grid, options, seed);
        if (claimed == null || s.Player < 0 || s.Player >= grid.Count) return null;
        int area = 0;
        for (int i = 0; i < grid.Count; i++)
        {
            if (!claimed[i] || g._cells[i] == Claimed) continue;
            if (g._cells[i] == Wall) return null;
            g._cells[i] = Claimed;
            area++;
        }
        if (s.Trail.Any(c => c < 0 || c >= grid.Count || g._cells[c] != Free)) return null;
        g.ClaimedArea = area;
        g.Enemies = s.Enemies.Where(e => g.Open(e.X, e.Y)).ToList();
        g.Player = s.Player; g.TrailStart = s.TrailStart;
        g._trail.AddRange(s.Trail);
        g.LinesUsed = s.Lines; g.Moves = s.Moves;
        return g;
    }
}
