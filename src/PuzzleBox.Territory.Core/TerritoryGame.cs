using PuzzleBox.Core;
using PuzzleBox.Core.Grid;

namespace PuzzleBox.Territory;

/// <summary>한 걸음의 결과</summary>
public enum StepResult { Blocked, Moved, Closed, Hit }

/// <summary>
/// 땅따먹기 (기획서 3.9). 테두리에서 시작, 빈 땅으로 나가면 선이 남고, 다시 차지한 땅에 닿으면 선을 닫아
/// 적이 없는 쪽 영역을 모두 차지. 턴제: 플레이어가 한 칸 움직일 때마다 적이 정해진 규칙으로 한 칸.
/// 적이 선이나 선 위의 플레이어에 닿으면 실패(선 사라짐, 출발점으로). 닫은 선 · 실패한 선 모두 횟수를 씀
/// </summary>
public sealed partial class TerritoryGame
{
    public const byte Free = 0, Claimed = 1, Wall = 2;

    readonly byte[] _cells;
    readonly List<int> _trail = new();
    readonly Stack<Snapshot> _undo = new();
    readonly int _playable;

    public GridSize Grid { get; }
    public TerritoryOptions Options { get; }
    public List<TerritoryEnemy> Enemies { get; private set; }
    public int Player { get; private set; }
    public int TrailStart { get; private set; } = -1;
    public IReadOnlyList<int> Trail => _trail;
    public int LinesUsed { get; private set; }
    public int Moves { get; private set; }
    public int ClaimedArea { get; private set; }
    /// <summary>마지막으로 차지한 칸 (공개 효과)</summary>
    public List<int> LastClaimed { get; } = new();
    /// <summary>판이 바뀔 때마다 증가 (그림 캐시)</summary>
    public int Version { get; private set; }

    public byte this[int cell] => _cells[cell];
    public float Ratio => _playable == 0 ? 1 : (float)ClaimedArea / _playable;
    public bool IsWon => Ratio >= Options.TargetArea;
    public bool IsLost => !IsWon && LinesUsed >= Options.MaxLines;
    public bool IsOver => IsWon || IsLost;
    public bool CanUndo => !Options.RealTime && _undo.Count > 0;

    /// <summary>새 판: 장애물 · 적 배치는 seed로 (같은 설정 · 시드면 늘 같은 판)</summary>
    public TerritoryGame(GridSize grid, TerritoryOptions options, ulong seed) : this(grid, options, seed, null) { }

    /// <summary>적을 정해 둔 판 (시험용). enemies가 null이면 seed로 무작위 배치</summary>
    internal TerritoryGame(GridSize grid, TerritoryOptions options, ulong seed, IEnumerable<TerritoryEnemy>? enemies)
    {
        Grid = grid; Options = options;
        _cells = new byte[grid.Count];
        var walls = TerritoryObstacles.Place(grid, options.ObstacleCount, seed);
        for (int i = 0; i < grid.Count; i++)
            _cells[i] = IsBorder(grid, i) ? Claimed : walls[i] ? Wall : Free;
        _playable = _cells.Count(c => c == Free);
        Player = grid.IndexOf(grid.Columns / 2, grid.Rows - 1);
        Enemies = enemies?.Where(e => Open(e.X, e.Y)).ToList() ?? PlaceEnemies(seed);
    }

    public static bool IsBorder(GridSize g, int i)
    {
        var (c, r) = g.CellOf(i);
        return c == 0 || r == 0 || c == g.Columns - 1 || r == g.Rows - 1;
    }

    /// <summary>적을 빈 칸 중 플레이어 시작점에서 먼 곳에 무작위로 (장애물 위에는 놓지 않음)</summary>
    List<TerritoryEnemy> PlaceEnemies(ulong seed)
    {
        var rng = new SeededRandom(seed);
        var (pc, pr) = Grid.CellOf(Player);
        var spots = Enumerable.Range(0, Grid.Count).Where(i =>
        {
            var (c, r) = Grid.CellOf(i);
            return _cells[i] == Free && Math.Abs(c - pc) + Math.Abs(r - pr) > Math.Min(Grid.Columns, Grid.Rows) / 3;
        }).ToList();
        rng.Shuffle(spots);
        var list = new List<TerritoryEnemy>();
        int Dir() => rng.Next(2) == 0 ? -1 : 1;
        for (int k = 0; k < Options.BounceCount + Options.PatrolCount && k < spots.Count; k++)
        {
            var (c, r) = Grid.CellOf(spots[k]);
            var kind = k < Options.BounceCount ? EnemyKind.Bounce : rng.Next(2) == 0 ? EnemyKind.PatrolH : EnemyKind.PatrolV;
            list.Add(new TerritoryEnemy(c, r, kind, Dir(), Dir()));
        }
        return list;
    }

    bool InGrid(int c, int r) => c >= 0 && r >= 0 && c < Grid.Columns && r < Grid.Rows;
    bool Open(int c, int r) => InGrid(c, r) && _cells[Grid.IndexOf(c, r)] == Free;

    /// <summary>플레이어 한 칸 이동 (턴제면 이어서 적도 한 칸)</summary>
    public StepResult Step(int dx, int dy)
    {
        if (IsOver || Math.Abs(dx) + Math.Abs(dy) != 1) return StepResult.Blocked;
        var (pc, pr) = Grid.CellOf(Player);
        if (!InGrid(pc + dx, pr + dy)) return StepResult.Blocked;
        int next = Grid.IndexOf(pc + dx, pr + dy);
        if (_cells[next] == Wall || _trail.Contains(next)) return StepResult.Blocked;
        Save();
        Moves++;
        Version++;
        var result = StepResult.Moved;
        if (_cells[next] == Free)
        {
            if (_trail.Count == 0) TrailStart = Player;
            _trail.Add(next);
            Player = next;
            if (EnemyAt(next)) { Fail(); return StepResult.Hit; }
        }
        else
        {
            Player = next;
            if (_trail.Count > 0) { Close(); result = StepResult.Closed; }
        }
        if (!Options.RealTime && !IsOver && Tick()) return StepResult.Hit;
        return result;
    }

    /// <summary>적만 한 칸 (턴제의 '기다리기', 실시간의 시간 흐름). 선에 닿으면 true</summary>
    public bool Tick()
    {
        if (IsOver) return false;
        for (int i = 0; i < Enemies.Count; i++) Enemies[i] = Move(Enemies[i]);
        Version++;
        if (_trail.Count > 0 && Enemies.Any(e => { int at = Grid.IndexOf(e.X, e.Y); return at == Player || _trail.Contains(at); }))
        {
            Fail();
            return true;
        }
        return false;
    }

    /// <summary>턴제 기다리기 (실행 취소 가능)</summary>
    public bool Wait()
    {
        if (IsOver) return false;
        Save();
        Moves++;
        return Tick();
    }

    TerritoryEnemy Move(TerritoryEnemy e)
    {
        int dx = e.Kind == EnemyKind.PatrolV ? 0 : e.Dx, dy = e.Kind == EnemyKind.PatrolH ? 0 : e.Dy;
        if (!Open(e.X + dx, e.Y + dy))
        {
            if (e.Kind == EnemyKind.Bounce)
            {
                bool hx = !Open(e.X + dx, e.Y), hy = !Open(e.X, e.Y + dy);
                if (hx || !hy) dx = -dx;
                if (hy || !hx) dy = -dy;
            }
            else { dx = -dx; dy = -dy; }
        }
        var moved = e with { Dx = dx == 0 ? e.Dx : dx, Dy = dy == 0 ? e.Dy : dy };
        return Open(e.X + dx, e.Y + dy) ? moved with { X = e.X + dx, Y = e.Y + dy } : moved;
    }

    bool EnemyAt(int cell) => Enemies.Any(e => Grid.IndexOf(e.X, e.Y) == cell);

    void Fail()
    {
        _trail.Clear();
        if (TrailStart >= 0) Player = TrailStart;
        LinesUsed++;
        Version++;
    }

    /// <summary>선을 닫음: 선 칸 + 적이 없는 빈 영역을 모두 차지</summary>
    void Close()
    {
        LastClaimed.Clear();
        foreach (int c in _trail) { _cells[c] = Claimed; LastClaimed.Add(c); }
        _trail.Clear();
        LinesUsed++;
        var region = new int[Grid.Count];
        Array.Fill(region, -1);
        var enemyCells = Enemies.Select(e => Grid.IndexOf(e.X, e.Y)).ToHashSet();
        int id = 0;
        var stack = new Stack<int>();
        var members = new List<int>();
        for (int s = 0; s < Grid.Count; s++)
        {
            if (_cells[s] != Free || region[s] >= 0) continue;
            members.Clear();
            bool hasEnemy = false;
            region[s] = id; stack.Push(s);
            while (stack.Count > 0)
            {
                int cur = stack.Pop();
                members.Add(cur);
                hasEnemy |= enemyCells.Contains(cur);
                var (c, r) = Grid.CellOf(cur);
                foreach (var (nc, nr) in new[] { (c - 1, r), (c + 1, r), (c, r - 1), (c, r + 1) })
                {
                    if (!Open(nc, nr)) continue;
                    int n = Grid.IndexOf(nc, nr);
                    if (region[n] < 0) { region[n] = id; stack.Push(n); }
                }
            }
            if (!hasEnemy) foreach (int m in members) { _cells[m] = Claimed; LastClaimed.Add(m); }
            id++;
        }
        ClaimedArea += LastClaimed.Count;
    }

    sealed record Snapshot(byte[] Cells, List<TerritoryEnemy> Enemies, int Player, int TrailStart, int[] Trail, int Lines, int Area);

    void Save()
    {
        if (Options.RealTime) return;
        _undo.Push(new Snapshot((byte[])_cells.Clone(), Enemies.ToList(), Player, TrailStart, _trail.ToArray(), LinesUsed, ClaimedArea));
    }

    public bool Undo()
    {
        if (!CanUndo) return false;
        var s = _undo.Pop();
        Load(s);
        Moves++;
        return true;
    }

    void Load(Snapshot s)
    {
        s.Cells.CopyTo(_cells, 0);
        Enemies = s.Enemies.ToList();
        Player = s.Player; TrailStart = s.TrailStart;
        _trail.Clear(); _trail.AddRange(s.Trail);
        LinesUsed = s.Lines; ClaimedArea = s.Area;
        LastClaimed.Clear();
        Version++;
    }
}
