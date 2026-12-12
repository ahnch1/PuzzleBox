using System.Text.Json.Nodes;
using PuzzleBox.Core.Play;

namespace PuzzleBox.SpotDiff;

/// <summary>
/// 틀린그림 플레이 상태: 탭 판정 (진행 기록은 공용 FindProgress).
/// 다른 곳(Regions)은 플레이할 때 설정으로 추출한 것. 저장 상태에 영역 개수를 남겨 복원할 때 맞는지 확인.
/// </summary>
public sealed class SpotDiffGame
{
    const string CountKey = "regionCount";
    readonly FindProgress _p;

    public SpotDiffOptions Options { get; }
    public IReadOnlyList<DiffRegion> Regions { get; }
    public int Wrong => _p.Wrong;
    public int Hints => _p.Hints;
    public int Moves => _p.Moves;

    SpotDiffGame(SpotDiffOptions options, IReadOnlyList<DiffRegion> regions, FindProgress progress)
    {
        Options = options; Regions = regions; _p = progress;
    }
    public SpotDiffGame(SpotDiffOptions options, IReadOnlyList<DiffRegion> regions) : this(options, regions, new FindProgress()) { }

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

    public JsonObject ToJson()
    {
        var json = _p.ToJson();
        json[CountKey] = Regions.Count;
        return json;
    }

    /// <summary>
    /// 저장 상태 복원. 저장할 때의 영역 개수가 다르거나 찾은 곳 Id가 지금 영역에 없으면 null
    /// (설정 · 이미지가 바뀌어 다른 곳이 달라진 경우)
    /// </summary>
    public static SpotDiffGame? FromJson(JsonObject? data, SpotDiffOptions options, IReadOnlyList<DiffRegion> regions)
    {
        if (data == null) return null;
        int? count = data[CountKey] is JsonValue v && v.TryGetValue<int>(out var n) ? n : null;
        if (count != regions.Count) return null;
        var ids = regions.Select(r => r.Id).ToHashSet();
        if (data["found"] is JsonArray found && found.Any(f => f is not JsonValue fv || !fv.TryGetValue<string>(out var id) || !ids.Contains(id)))
            return null;
        return new(options, regions, FindProgress.FromJson(data, ids));
    }
}
