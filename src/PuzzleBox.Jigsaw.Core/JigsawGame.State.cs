using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Jigsaw;

/// <summary>직소 상태 저장 · 실행 취소 스냅숏</summary>
public sealed partial class JigsawGame
{
    sealed record Snapshot(double[] X, double[] Y, int[] Group, bool[] Locked, int[] Z)
    {
        public bool SamePositions(double[] x, double[] y) => X.SequenceEqual(x) && Y.SequenceEqual(y);
    }

    Snapshot Take() => new((double[])_x.Clone(), (double[])_y.Clone(), (int[])_group.Clone(), (bool[])_locked.Clone(), _z.ToArray());

    void Restore(Snapshot s)
    {
        s.X.CopyTo(_x, 0); s.Y.CopyTo(_y, 0); s.Group.CopyTo(_group, 0); s.Locked.CopyTo(_locked, 0);
        _z.Clear(); _z.AddRange(s.Z);
    }

    void TrimUndo()
    {
        var keep = _undo.Take(UndoLimit).Reverse().ToList();
        _undo.Clear();
        foreach (var s in keep) _undo.Push(s);
    }

    sealed record State(ulong Seed, int Columns, int Rows, List<double> X, List<double> Y, List<int> Group, string Locked, List<int> Z, int Moves);

    public JsonObject ToJson() => ModeData.Write(new State(Seed, Grid.Columns, Grid.Rows,
        _x.Select(v => Math.Round(v, 1)).ToList(), _y.Select(v => Math.Round(v, 1)).ToList(), _group.ToList(),
        string.Concat(_locked.Select(l => l ? '1' : '0')), _z.ToList(), Moves));

    /// <summary>복원. 격자가 다르거나 값이 맞지 않으면 null</summary>
    public static JigsawGame? FromJson(JsonObject? data, GridSize grid, int imageWidth, int imageHeight)
    {
        var s = ModeData.Read<State?>(data, () => null);
        if (s == null || s.Columns != grid.Columns || s.Rows != grid.Rows) return null;
        int n = grid.Count;
        if (s.X.Count != n || s.Y.Count != n || s.Group.Count != n || s.Locked.Length != n || s.Z.Count != n) return null;
        if (s.Group.Any(g => g < 0 || g >= n) || s.Z.Distinct().Count() != n || s.Z.Any(z => z < 0 || z >= n)) return null;
        var g = new JigsawGame(grid, imageWidth, imageHeight, s.Seed) { Moves = s.Moves };
        for (int i = 0; i < n; i++) { g._x[i] = s.X[i]; g._y[i] = s.Y[i]; g._group[i] = s.Group[i]; g._locked[i] = s.Locked[i] == '1'; }
        g._z.Clear(); g._z.AddRange(s.Z);
        return g;
    }
}
