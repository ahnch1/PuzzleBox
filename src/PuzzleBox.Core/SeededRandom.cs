namespace PuzzleBox.Core;

/// <summary>
/// SplitMix64 기반 난수: System.Random과 달리 .NET 버전 · 플랫폼이 바뀌어도 같은 시드 → 같은 수열.
/// 퍼즐 파일에는 시드만 저장하므로 PC와 태블릿에서 같은 배치가 나와야 한다.
/// </summary>
public sealed class SeededRandom
{
    ulong _state;

    public SeededRandom(ulong seed) => _state = seed;

    public static ulong NewSeed() => (ulong)Random.Shared.NextInt64() ^ ((ulong)Random.Shared.NextInt64() << 1);

    public ulong NextUInt64()
    {
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>0 이상 max 미만 (편향 없음)</summary>
    public int Next(int max)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(max);
        ulong limit = ulong.MaxValue - ulong.MaxValue % (ulong)max;
        ulong v;
        do v = NextUInt64(); while (v >= limit);
        return (int)(v % (ulong)max);
    }

    /// <summary>Fisher–Yates 섞기</summary>
    public void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
