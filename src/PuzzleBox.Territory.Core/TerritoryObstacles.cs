using PuzzleBox.Core;
using PuzzleBox.Core.Grid;

namespace PuzzleBox.Territory;

/// <summary>
/// 장애물 배치 (시드로 늘 같게): 작은 직사각형 덩어리(1~3 × 1~3칸)를 테두리에서 두 칸 이상 떨어진 곳에,
/// 서로 (대각선까지) 닿지 않게 놓는다 → 빈 땅이 둘로 갈라지지 않고 테두리 바로 안쪽 줄은 늘 비어 있음.
/// 놓을 곳이 없으면 그 덩어리는 건너뜀 (작은 판)
/// </summary>
public static class TerritoryObstacles
{
    /// <summary>덩어리 하나를 놓아 볼 횟수</summary>
    const int Tries = 40;

    public static bool[] Place(GridSize grid, int count, ulong seed)
    {
        var walls = new bool[grid.Count];
        if (count <= 0) return walls;
        var rng = new SeededRandom(seed ^ 0x5DEECE66DUL);   // 적 배치와 다른 흐름
        int lo = 2, hiC = grid.Columns - 3, hiR = grid.Rows - 3;   // 덩어리가 들어갈 수 있는 칸 (양끝 포함)
        for (int k = 0; k < count; k++)
        {
            int w = 1 + rng.Next(3), h = 1 + rng.Next(3);
            for (int t = 0; t < Tries; t++)
            {
                int spanC = hiC - lo - w + 2, spanR = hiR - lo - h + 2;
                if (spanC <= 0 || spanR <= 0) break;
                int c0 = lo + rng.Next(spanC), r0 = lo + rng.Next(spanR);
                if (!Fits(grid, walls, c0, r0, w, h)) continue;
                for (int r = r0; r < r0 + h; r++)
                    for (int c = c0; c < c0 + w; c++) walls[grid.IndexOf(c, r)] = true;
                break;
            }
        }
        return walls;
    }

    /// <summary>덩어리와 그 둘레 한 칸에 다른 장애물이 없음</summary>
    static bool Fits(GridSize grid, bool[] walls, int c0, int r0, int w, int h)
    {
        for (int r = r0 - 1; r <= r0 + h; r++)
            for (int c = c0 - 1; c <= c0 + w; c++)
                if (walls[grid.IndexOf(c, r)]) return false;
        return true;
    }
}
