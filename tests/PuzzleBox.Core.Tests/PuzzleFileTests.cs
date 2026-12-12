using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Core.Tests;

public class PuzzleFileTests
{
    static PuzzleDocument Sample()
    {
        var doc = new PuzzleDocument { ModeId = "rotation", Title = "테스트", ImageWidth = 2520, ImageHeight = 2520, Seed = 42 };
        doc.Modes["rotation"] = new JsonObject { ["columns"] = 4 };
        doc.Assets[AssetNames.Original] = [1, 2, 3, 4];
        doc.Assets[AssetNames.Answer] = [5, 6, 7];
        return doc;
    }

    [Fact]
    public void BuiltInKey_RoundTrip()
    {
        var src = Sample();
        var back = PuzzleFile.Load(PuzzleFile.Save(src));
        Assert.Equal(src.Id, back.Id);
        Assert.Equal("rotation", back.ModeId);
        Assert.Equal(42UL, back.Seed);
        Assert.Equal(4, (int)back.OptionsFor("rotation")["columns"]!);
        Assert.Empty(back.OptionsFor("maze"));   // 설정 없는 종류 → 빈 값 (기본값으로 플레이)
        Assert.Equal(src.Assets[AssetNames.Original], back.Assets[AssetNames.Original]);
        Assert.True(back.HasAnswer);
    }

    [Fact]
    public void Password_WrongOrMissing_Fails()
    {
        var bytes = PuzzleFile.Save(Sample(), PuzzleKeyKind.Password, "abc");
        Assert.Equal("rotation", PuzzleFile.Load(bytes, "abc").ModeId);
        Assert.Throws<PuzzleFileException>(() => PuzzleFile.Load(bytes, "xyz"));
        Assert.True(Assert.Throws<PuzzleFileException>(() => PuzzleFile.Load(bytes)).NeedsPassword);
    }

    [Fact]
    public void Tampered_HeaderOrBody_Detected()
    {
        var bytes = PuzzleFile.Save(Sample());
        var body = (byte[])bytes.Clone(); body[^1] ^= 1;
        Assert.Throws<PuzzleFileException>(() => PuzzleFile.Load(body));
        var header = (byte[])bytes.Clone(); header[8 + "rotation".Length] ^= 1;   // 너비 바이트
        Assert.Throws<PuzzleFileException>(() => PuzzleFile.Load(header));
    }

    [Fact]
    public void Format1_ModeData_MovesToModes()
    {
        var old = new PuzzleDocument { ModeId = "sliding", Format = 1, LegacyModeData = new JsonObject { ["columns"] = 5 } };
        old.Assets[AssetNames.Original] = [1];
        var back = PuzzleFile.Load(PuzzleFile.Save(old));
        Assert.Equal(PuzzleDocument.CurrentFormat, back.Format);
        Assert.Null(back.LegacyModeData);
        Assert.Equal(5, (int)back.OptionsFor("sliding")["columns"]!);
        Assert.True(back.HasOptionsFor("sliding"));
        Assert.False(back.HasOptionsFor("rotation"));
    }

    [Fact]
    public void Format2_RenamedModeId_Upgraded()
    {
        var old = new PuzzleDocument { ModeId = "picross", Format = 2 };
        old.Modes["picross"] = new JsonObject { ["size"] = 15 };
        old.Assets[AssetNames.Original] = [1];
        var back = PuzzleFile.Load(PuzzleFile.Save(old));
        Assert.Equal("nonogram", back.ModeId);
        Assert.False(back.Modes.ContainsKey("picross"));
        Assert.Equal(15, (int)back.OptionsFor("nonogram")["size"]!);
    }

    [Fact]
    public void NotAPuzzle_Rejected() =>
        Assert.Throws<PuzzleFileException>(() => PuzzleFile.Load(new byte[100]));
}
