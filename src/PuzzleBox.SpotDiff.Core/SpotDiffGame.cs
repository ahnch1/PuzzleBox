using System.Text.Json.Nodes;
using PuzzleBox.Core.Play;

namespace PuzzleBox.SpotDiff;

/// <summary>틀린그림 플레이 상태: 탭 판정 (진행 기록은 공용 FindProgress)</summary>
public sealed class SpotDiffGame
{
    readonly FindProgress _p;

    public SpotDiffOptions Options { get; }
    public int Wrong => _p.Wrong;
    public int Hints => _p.Hints;
    public int Moves => _p.Moves;

    SpotDiffGame(SpotDiffOptions options, FindProgress progress) { Options = options; _p = progress; }
    public SpotDiffGame(SpotDiffOptions options) : this(options, new FindProgress()) { }

    public IReadOnlyList<DiffRegion> Regions => Options.RegionList;
    public bool IsFound(string id) => _p.IsFound(id);
    public int FoundCount => _p.CountFound(Regions.Select(r => r.Id));
    public bool IsSolved => Regions.Count > 0 && FoundCount == Regions.Count;
    public bool CanUndo => _p.CanUndo;

    public enum Result { Found, AlreadyFound, Wrong }

    /// <summary>두 그림 어느 쪽이든 같은 좌표계 (이미지 좌표)</summary>
    public (Result Result, DiffRegion? Region) Tap(double x, double y)
    {
        // 겹치면 중심이 가까운 것부터
        foreach (var r in Regions.Where(r => r.Contains(x, y, Options.HitPadding))
                                 .OrderBy(r => Math.Pow(r.CenterX - x, 2) + Math.Pow(r.CenterY - y, 2)))
        {
            if (_p.IsFound(r.Id)) { _p.MarkTap(); return (Result.AlreadyFound, r); }
            _p.MarkFound(r.Id);
            return (Result.Found, r);
        }
        _p.MarkWrong();
        return (Result.Wrong, null);
    }

    public DiffRegion? Hint()
    {
        var r = Regions.FirstOrDefault(x => !_p.IsFound(x.Id));
        if (r != null) _p.MarkHint();
        return r;
    }

    public bool Undo() => _p.Undo();
    public JsonObject ToJson() => _p.ToJson();

    public static SpotDiffGame FromJson(JsonObject? data, SpotDiffOptions options) =>
        new(options, FindProgress.FromJson(data, options.RegionList.Select(r => r.Id)));
}
