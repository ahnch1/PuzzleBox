using PuzzleBox.Core.Grid;
using PuzzleBox.Rotation;

namespace PuzzleBox.Core.Tests;

public class RotationBoardTests
{
    static readonly GridSize G4 = new(4, 4);

    [Fact]
    public void Shuffled_IsDeterministic_AndNotSolved()
    {
        var a = RotationBoard.Shuffled(G4, 1, 99);
        var b = RotationBoard.Shuffled(G4, 1, 99);
        Assert.Equal(Enumerable.Range(0, 16).Select(a.TileAt), Enumerable.Range(0, 16).Select(b.TileAt));
        Assert.Equal(Enumerable.Range(0, 16).Select(a.TurnAt), Enumerable.Range(0, 16).Select(b.TurnAt));
        Assert.Equal(0, a.CorrectCount);
    }

    [Fact]
    public void Step_DependsOnTileShape()
    {
        Assert.Equal(1, RotationBoard.StepFor(G4, 2520, 2520));
        Assert.Equal(2, RotationBoard.StepFor(G4, 2520, 1440));
        Assert.Equal(1, RotationBoard.StepFor(new GridSize(7, 4), 2520, 1440));   // 360×360
        var b = RotationBoard.Shuffled(G4, 2, 5);
        Assert.All(Enumerable.Range(0, 16), p => Assert.Equal(0, b.TurnAt(p) % 2));
    }

    [Fact]
    public void Solve_ByMoves_ThenUndo()
    {
        var b = RotationBoard.Shuffled(G4, 1, 7);
        for (int pos = 0; pos < 16; pos++)
        {
            int at = Enumerable.Range(0, 16).First(p => b.TileAt(p) == pos);
            if (at != pos) b.Swap(pos, at);
            while (b.TurnAt(pos) != 0) b.Rotate(pos);
        }
        Assert.True(b.IsSolved);
        Assert.True(b.Undo());
        Assert.False(b.IsSolved);
    }

    [Fact]
    public void EquivalentTiles_CountAsCorrect()
    {
        var b = RotationBoard.Shuffled(new GridSize(3, 3), 1, 3);
        b.SetEquivalence(new int[9]);   // 모두 똑같아 보이는 타일 (완전 단색)
        for (int p = 0; p < 9; p++) while (b.TurnAt(p) != 0) b.Rotate(p);
        Assert.True(b.IsSolved);
    }

    [Fact]
    public void SymmetricTiles_AnyTurnIsCorrect()
    {
        var b = RotationBoard.Shuffled(new GridSize(3, 3), 1, 3);
        b.SetEquivalence(new int[9], Enumerable.Repeat(0b1111, 9).ToArray());   // 단색: 어느 방향이든 같음
        Assert.True(b.IsSolved);
    }

    [Fact]
    public void Json_RoundTrip_AndRejectsOtherGrid()
    {
        var b = RotationBoard.Shuffled(G4, 1, 11);
        b.Swap(0, 1); b.Rotate(2);
        var back = RotationBoard.FromJson(b.ToJson(), G4, 1)!;
        Assert.Equal(b.Moves, back.Moves);
        Assert.Equal(Enumerable.Range(0, 16).Select(b.TileAt), Enumerable.Range(0, 16).Select(back.TileAt));
        Assert.Null(RotationBoard.FromJson(b.ToJson(), new GridSize(5, 5), 1));
        Assert.Null(RotationBoard.FromJson(b.ToJson(), G4, 2));
    }
}
