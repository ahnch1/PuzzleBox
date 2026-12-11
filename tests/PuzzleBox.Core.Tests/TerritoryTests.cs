using PuzzleBox.Core.Grid;
using PuzzleBox.Territory;

namespace PuzzleBox.Core.Tests;

public class TerritoryTests
{
    static readonly GridSize G = new(10, 10);

    static TerritoryGame Game(params TerritoryEnemy[] enemies) =>
        new(G, new TerritoryOptions(10, 10, 0.8f, 5, Enemies: enemies.ToList()), 1);

    // 시작 (5,9) 아래 테두리. U/D/L/R 한 칸씩
    static void Run(TerritoryGame g, string moves)
    {
        foreach (char ch in moves)
        {
            var (dx, dy) = ch switch { 'U' => (0, -1), 'D' => (0, 1), 'L' => (-1, 0), _ => (1, 0) };
            g.Step(dx, dy);
        }
    }

    [Fact]
    public void Closing_ClaimsSideWithoutEnemy()
    {
        var g = Game(new TerritoryEnemy(7, 3, EnemyKind.PatrolH, 1, 1));   // 오른쪽 위에서 가로로 왕복 (7~8)
        Run(g, "UUUUU");                 // (5,8)~(5,4) 선
        Assert.Equal(5, g.Trail.Count);
        Run(g, "LLLL");                  // (1,4)
        Run(g, "L");                     // (0,4) 테두리 → 닫기
        Assert.Empty(g.Trail);
        Assert.Equal(1, g.LinesUsed);
        // 왼쪽 아래 (1..4, 5..8) 영역은 적이 없으니 차지
        Assert.Equal(TerritoryGame.Claimed, g[G.IndexOf(2, 7)]);
        Assert.Equal(TerritoryGame.Free, g[G.IndexOf(7, 2)]);
        Assert.True(g.ClaimedArea >= 16);
    }

    [Fact]
    public void EnemyTouchingTrail_FailsLine()
    {
        var g = Game(new TerritoryEnemy(5, 5, EnemyKind.PatrolV, 1, 1));   // 세로 왕복, 아래로 내려옴
        var r = g.Step(0, -1);   // (5,8): 적은 (5,6)
        Assert.Equal(StepResult.Moved, r);
        r = g.Step(0, -1);       // (5,7)로 가면 적이 (5,7)로 → 닿음
        Assert.Equal(StepResult.Hit, r);
        Assert.Empty(g.Trail);
        Assert.Equal(G.IndexOf(5, 9), g.Player);
        Assert.Equal(1, g.LinesUsed);
        Assert.True(g.Undo());
        Assert.Equal(0, g.LinesUsed);
        Assert.Single(g.Trail);
    }

    [Fact]
    public void BounceEnemy_StaysInFreeCells()
    {
        var g = Game(new TerritoryEnemy(2, 2, EnemyKind.Bounce, 1, 1), new TerritoryEnemy(8, 1, EnemyKind.Bounce, 1, -1));
        for (int i = 0; i < 200; i++)
        {
            g.Tick();
            Assert.All(g.Enemies, e => Assert.Equal(TerritoryGame.Free, g[G.IndexOf(e.X, e.Y)]));
        }
    }

    [Fact]
    public void LinesLimit_Loses_AndStateRestores()
    {
        var o = new TerritoryOptions(10, 10, 0.95f, 1, Enemies: [new TerritoryEnemy(8, 2, EnemyKind.PatrolV, 1, 1)]);
        var g = new TerritoryGame(G, o, 3);
        Run(g, "UUUUULLLLL");
        Assert.True(g.IsLost);
        Assert.Equal(StepResult.Blocked, g.Step(0, -1));
        var back = TerritoryGame.FromJson(g.ToJson(), G, o, 3)!;
        Assert.Equal(g.ClaimedArea, back.ClaimedArea);
        Assert.True(back.IsLost);
    }

    [Fact]
    public void RandomEnemies_AreDeterministic()
    {
        var o = new TerritoryOptions(30, 20, BounceCount: 3, PatrolCount: 2);
        var a = new TerritoryGame(new GridSize(30, 20), o, 42);
        var b = new TerritoryGame(new GridSize(30, 20), o, 42);
        Assert.Equal(5, a.Enemies.Count);
        Assert.Equal(a.Enemies, b.Enemies);
    }
}
