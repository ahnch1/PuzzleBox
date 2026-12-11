using System.Text.Json.Nodes;

namespace PuzzleBox.Core.Model;

/// <summary>
/// 퍼즐 파일 하나의 내용 (기획서 6.2). 이미지 · 픽셀 데이터 등 바이너리는 Assets에, 종류별 설정은 ModeData(JSON)에.
/// 디스크에는 PuzzleFile이 통째로 암호화해 저장한다. 복호화한 내용은 메모리에서만 쓴다.
/// </summary>
public sealed class PuzzleDocument
{
    /// <summary>파일 형식 버전 (ModeData 구조가 바뀌면 올리고 불러올 때 변환)</summary>
    public const int CurrentFormat = 1;

    public int Format { get; set; } = CurrentFormat;
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string ModeId { get; set; }
    public string Title { get; set; } = "";
    public int ImageWidth { get; set; }
    public int ImageHeight { get; set; }
    /// <summary>섞기 · 자동 생성 시드 (같은 시드 → 같은 초기 배치)</summary>
    public ulong Seed { get; set; }
    public SilhouetteStyle Silhouette { get; set; } = new();
    public DateTimeOffset Created { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset Modified { get; set; } = DateTimeOffset.Now;
    /// <summary>종류별 설정 (크기, 조각 수, 지뢰 배치, 정답 영역 …): 각 *.Core가 자기 형식으로 읽고 씀</summary>
    public JsonObject ModeData { get; set; } = new();

    /// <summary>바이너리 자산: 이름 → 바이트 (AssetNames 참고). JSON에는 들어가지 않고 zip 항목으로 저장</summary>
    [System.Text.Json.Serialization.JsonIgnore]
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
