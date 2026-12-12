using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace PuzzleBox.Core.Model;

/// <summary>
/// 퍼즐 파일 하나의 내용 (기획서 6.2). 이미지 · 픽셀 데이터 등 바이너리는 Assets에, 종류별 설정은 Modes(JSON)에.
/// 한 퍼즐 파일을 모든 퍼즐 종류에서 플레이한다: 이미지만 있으면 되고, 종류별 설정이 없으면 그 종류의 기본값으로 만든다.
/// 디스크에는 PuzzleFile이 통째로 암호화해 저장한다. 복호화한 내용은 메모리에서만 쓴다.
/// </summary>
public sealed class PuzzleDocument
{
    /// <summary>
    /// 파일 형식 버전 (구조가 바뀌면 올리고 불러올 때 변환).
    /// 2: 종류 하나의 ModeData → 종류별 Modes. 3: 모드 Id 이름 바꿈 (picross → nonogram, ModeIds)
    /// </summary>
    public const int CurrentFormat = 3;

    public int Format { get; set; } = CurrentFormat;
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>기본 플레이 방식 (에디터에서 마지막으로 고른 종류). 다른 종류로도 플레이할 수 있음</summary>
    public required string ModeId { get; set; }
    public string Title { get; set; } = "";
    public int ImageWidth { get; set; }
    public int ImageHeight { get; set; }
    /// <summary>섞기 · 자동 생성 시드 (같은 시드 → 같은 초기 배치)</summary>
    public ulong Seed { get; set; }
    public SilhouetteStyle Silhouette { get; set; } = new();
    public DateTimeOffset Created { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset Modified { get; set; } = DateTimeOffset.Now;
    /// <summary>종류별 설정: 모드 Id → 설정 (크기, 조각 수, 지뢰 배치, 정답 영역 …). 각 *.Core가 자기 형식으로 읽고 씀</summary>
    public Dictionary<string, JsonObject> Modes { get; set; } = new(StringComparer.Ordinal);

    /// <summary>형식 1의 종류 하나 설정. 불러올 때 Modes[ModeId]로 옮김 (Upgrade)</summary>
    [JsonPropertyName("modeData"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonObject? LegacyModeData { get; set; }

    /// <summary>그 종류의 설정 (없으면 빈 값 → 종류별 기본값)</summary>
    public JsonObject OptionsFor(string modeId) => Modes.TryGetValue(modeId, out var o) ? o : new JsonObject();

    public bool HasOptionsFor(string modeId) => Modes.TryGetValue(modeId, out var o) && o.Count > 0;

    /// <summary>예전 형식을 지금 형식으로</summary>
    public void Upgrade()
    {
        if (LegacyModeData != null)
        {
            if (!Modes.ContainsKey(ModeId)) Modes[ModeId] = LegacyModeData;
            LegacyModeData = null;
        }
        // 이름이 바뀐 모드 Id
        ModeId = Core.Modes.ModeIds.Current(ModeId);
        foreach (var (old, now) in Core.Modes.ModeIds.Renamed)
            if (Modes.Remove(old, out var data) && !Modes.ContainsKey(now)) Modes[now] = data;
        Format = CurrentFormat;
    }

    /// <summary>바이너리 자산: 이름 → 바이트 (AssetNames 참고). JSON에는 들어가지 않고 zip 항목으로 저장</summary>
    [JsonIgnore]
    public Dictionary<string, byte[]> Assets { get; } = new(StringComparer.Ordinal);

    public bool HasAnswer => Assets.ContainsKey(AssetNames.Answer);
}

/// <summary>공용 자산 이름. 종류별 자산은 "모드Id/이름" 형태로 (예: "hidden/items/cup.png")</summary>
public static class AssetNames
{
    public const string Original = "original.png";
    public const string Answer = "answer.png";
    public const string Thumbnail = "thumb.png";
}
