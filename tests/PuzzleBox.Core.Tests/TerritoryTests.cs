using PuzzleBox.Core.Grid;
using PuzzleBox.Territory;

namespace PuzzleBox.Core.Tests;

public class TerritoryTests
{
    static readonly GridSize G = new(10, 10);

    static TerritoryGame Game(params TerritoryEnemy[] enemies) =>
        new(G, new TerritoryOptions(10, 0.8f, 5), 1, enemies);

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
        var o = new TerritoryOptions(10, 0.95f, 1);
        var g = new TerritoryGame(G, o, 3, [new TerritoryEnemy(8, 2, EnemyKind.PatrolV, 1, 1)]);
        Run(g, "UUUUULLLLL");
        Assert.True(g.IsLost);
        Assert.Equal(StepResult.Blocked, g.Step(0, -1));
        var back = TerritoryGame.FromJson(g.ToJson(), G, o, 3)!;
        Assert.Equal(g.ClaimedArea, back.ClaimedArea);
        Assert.True(back.IsLost);
        Assert.Null(TerritoryGame.FromJson(g.ToJson(), new GridSize(10, 11), o, 3));   // 판 크기가 다르면 거부
    }

    [Fact]
    public void RandomEnemies_AreDeterministic()
    {
        var o = new TerritoryOptions(30, BounceCount: 3, PatrolCount: 2);
        var a = new TerritoryGame(new GridSize(30, 20), o, 42);
        var b = new TerritoryGame(new GridSize(30, 20), o, 42);
        Assert.Equal(5, a.Enemies.Count);
        Assert.Equal(a.Enemies, b.Enemies);
    }

    [Fact]
    public void Obstacles_FromSeed_Deterministic_AndSafe()
    {
        var grid = new GridSize(30, 20);
        var o = new TerritoryOptions(30, BounceCount: 3, PatrolCount: 2, ObstacleCount: 10);
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var a = new TerritoryGame(grid, o, seed);
            var b = new TerritoryGame(grid, o, seed);
            Assert.Equal(a.Enemies, b.Enemies);
            var walls = Enumerable.Range(0, grid.Count).Where(i => a[i] == TerritoryGame.Wall).ToList();
            Assert.Equal(walls, Enumerable.Range(0, grid.Count).Where(i => b[i] == TerritoryGame.Wall));
            Assert.NotEmpty(walls);
            foreach (int w in walls)
            {
                var (c, r) = grid.CellOf(w);
                Assert.InRange(c, 2, grid.Columns - 3);           // 테두리와 바로 안쪽 줄은 비움
                Assert.InRange(r, 2, grid.Rows - 3);
            }
            Assert.All(a.Enemies, e => Assert.Equal(TerritoryGame.Free, a[grid.IndexOf(e.X, e.Y)]));
            Assert.Equal(5, a.Enemies.Count);
            Assert.Equal(FreeCount(a, grid), Reachable(a, grid));   // 빈 땅이 갈라지지 않음
        }
        Assert.DoesNotContain(Enumerable.Range(0, grid.Count), i => new TerritoryGame(grid, o with { ObstacleCount = 0 }, 7)[i] == TerritoryGame.Wall);
    }

    [Fact]
    public void Obstacles_SmallGrid_SkipsWhatDoesNotFit()
    {
        var tiny = new GridSize(5, 5);   // 안쪽 칸 (2,2) 하나뿐
        var g = new TerritoryGame(tiny, new TerritoryOptions(30, ObstacleCount: 10, BounceCount: 0, PatrolCount: 0), 9);
        Assert.True(Enumerable.Range(0, tiny.Count).Count(i => g[i] == TerritoryGame.Wall) <= 1);
    }

    [Fact]
    public void Options_IgnoreOldFields_AndNormalize()
    {
        var old = new System.Text.Json.Nodes.JsonObject
        {
            ["columns"] = 44, ["rows"] = 33, ["targetArea"] = 0.999f, ["maxLines"] = 500, ["obstacleCount"] = 50,
            ["enemies"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject { ["x"] = 3, ["y"] = 3, ["kind"] = "bounce" }),
            ["obstacles"] = "AAAA",
        };
        var o = TerritoryOptions.FromJson(old);
        Assert.Equal((40, 0.98f, 99, 10), (o.Columns, o.TargetArea, o.MaxLines, o.ObstacleCount));
        var json = o.ToJson();
        Assert.False(json.ContainsKey("enemies") || json.ContainsKey("obstacles") || json.ContainsKey("rows"));
        Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(json, TerritoryOptions.FromJson(json).ToJson()));
        Assert.Equal(new GridSize(40, 23), o.Grid(2520, 1440));   // 세로는 그림 비율
    }

    static int FreeCount(TerritoryGame g, GridSize grid) => Enumerable.Range(0, grid.Count).Count(i => g[i] == TerritoryGame.Free);

    static int Reachable(TerritoryGame g, GridSize grid)
    {
        int start = Enumerable.Range(0, grid.Count).First(i => g[i] == TerritoryGame.Free);
        var seen = new HashSet<int> { start };
        var q = new Queue<int>([start]);
        while (q.Count > 0)
        {
            var (c, r) = grid.CellOf(q.Dequeue());
            foreach (var (nc, nr) in new[] { (c - 1, r), (c + 1, r), (c, r - 1), (c, r + 1) })
            {
                if (nc < 0 || nr < 0 || nc >= grid.Columns || nr >= grid.Rows) continue;
                int n = grid.IndexOf(nc, nr);
                if (g[n] == TerritoryGame.Free && seen.Add(n)) q.Enqueue(n);
            }
        }
        return seen.Count;
    }
}
