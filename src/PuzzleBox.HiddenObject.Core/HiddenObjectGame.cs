using System.Text.Json.Nodes;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.HiddenObject;

/// <summary>숨은그림 플레이 상태: 찾은 항목, 오답 · 힌트 횟수, 실행 취소(마지막 찾기)</summary>
public sealed class HiddenObjectGame
{
    readonly HashSet<string> _found = new();
    readonly Stack<string> _undo = new();

    public HiddenObjectOptions Options { get; }
    public int Wrong { get; private set; }
    public int Hints { get; private set; }
    public int Moves { get; private set; }

    public HiddenObjectGame(HiddenObjectOptions options) => Options = options;

    public IReadOnlyList<HiddenItem> Items => Options.ItemList;
    public bool IsFound(string id) => _found.Contains(id);
    public int FoundCount => Items.Count(i => _found.Contains(i.Id));
    public bool IsSolved => Items.Count > 0 && FoundCount == Items.Count;
    public bool CanUndo => _undo.Count > 0;

    public enum Result { Found, AlreadyFound, Wrong }

    /// <summary>이미지 좌표를 눌렀을 때. 위에 있는(Z가 큰) 항목부터 판정</summary>
    public (Result Result, HiddenItem? Item) Tap(double x, double y)
    {
        Moves++;
        foreach (var item in Items.OrderByDescending(i => i.Z))
        {
            if (!HitTester.Hit(item, x, y, Options.HitPadding, Options.MinHitRadius)) continue;
            if (_found.Contains(item.Id)) continue;   // 찾은 것 뒤에 겹친 다른 항목도 확인
            _found.Add(item.Id);
            _undo.Push(item.Id);
            return (Result.Found, item);
        }
        var already = Items.FirstOrDefault(i => _found.Contains(i.Id) && HitTester.Hit(i, x, y, Options.HitPadding, Options.MinHitRadius));
        if (already != null) return (Result.AlreadyFound, already);
        Wrong++;
        return (Result.Wrong, null);
    }

    /// <summary>힌트: 아직 못 찾은 항목 하나 (목록 순서대로)</summary>
    public HiddenItem? Hint()
    {
        var item = Items.FirstOrDefault(i => !_found.Contains(i.Id));
        if (item != null) Hints++;
        return item;
    }

    public bool Undo()
    {
        if (!_undo.TryPop(out var id)) return false;
        _found.Remove(id);
        Moves++;
        return true;
    }

    sealed record State(List<string> Found, int Wrong, int Hints, int Moves);

    public JsonObject ToJson() => ModeData.Write(new State(_found.ToList(), Wrong, Hints, Moves));

    public static HiddenObjectGame FromJson(JsonObject? data, HiddenObjectOptions options)
    {
        var g = new HiddenObjectGame(options);
        var s = ModeData.Read<State?>(data, () => null);
        if (s == null) return g;
        var ids = options.ItemList.Select(i => i.Id).ToHashSet();
        foreach (var id in s.Found.Where(ids.Contains)) g._found.Add(id);
        g.Wrong = s.Wrong; g.Hints = s.Hints; g.Moves = s.Moves;
        return g;
    }
}
