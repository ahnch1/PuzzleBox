using System.Text.Json.Nodes;
using PuzzleBox.Core.Play;

namespace PuzzleBox.HiddenObject;

/// <summary>숨은그림 플레이 상태: 탭 판정 (진행 기록은 공용 FindProgress)</summary>
public sealed class HiddenObjectGame
{
    readonly FindProgress _p;

    public HiddenObjectOptions Options { get; }
    public int Wrong => _p.Wrong;
    public int Hints => _p.Hints;
    public int Moves => _p.Moves;

    HiddenObjectGame(HiddenObjectOptions options, FindProgress progress) { Options = options; _p = progress; }
    public HiddenObjectGame(HiddenObjectOptions options) : this(options, new FindProgress()) { }

    public IReadOnlyList<HiddenItem> Items => Options.ItemList;
    public bool IsFound(string id) => _p.IsFound(id);
    public int FoundCount => _p.CountFound(Items.Select(i => i.Id));
    public bool IsSolved => Items.Count > 0 && FoundCount == Items.Count;
    public bool CanUndo => _p.CanUndo;

    public enum Result { Found, AlreadyFound, Wrong }

    /// <summary>이미지 좌표를 눌렀을 때. 위에 있는(Z가 큰) 항목부터 판정</summary>
    public (Result Result, HiddenItem? Item) Tap(double x, double y)
    {
        foreach (var item in Items.OrderByDescending(i => i.Z))
        {
            if (_p.IsFound(item.Id) || !HitTester.Hit(item, x, y, Options.HitPadding, Options.MinHitRadius)) continue;
            _p.MarkFound(item.Id);
            return (Result.Found, item);
        }
        var already = Items.FirstOrDefault(i => _p.IsFound(i.Id) && HitTester.Hit(i, x, y, Options.HitPadding, Options.MinHitRadius));
        if (already != null) { _p.MarkTap(); return (Result.AlreadyFound, already); }
        _p.MarkWrong();
        return (Result.Wrong, null);
    }

    /// <summary>힌트: 아직 못 찾은 항목 하나 (목록 순서대로)</summary>
    public HiddenItem? Hint()
    {
        var item = Items.FirstOrDefault(i => !_p.IsFound(i.Id));
        if (item != null) _p.MarkHint();
        return item;
    }

    public bool Undo() => _p.Undo();

    public JsonObject ToJson() => _p.ToJson();

    public static HiddenObjectGame FromJson(JsonObject? data, HiddenObjectOptions options) =>
        new(options, FindProgress.FromJson(data, options.ItemList.Select(i => i.Id)));
}
