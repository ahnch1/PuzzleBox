using PuzzleBox.Core.Model;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Core.Tests;

public class PuzzleFileTests
{
    static PuzzleDocument Sample()
    {
        var doc = new PuzzleDocument { ModeId = "rotation", Title = "테스트", ImageWidth = 2520, ImageHeight = 2520, Seed = 42 };
        doc.ModeData["columns"] = 4;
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
        Assert.Equal(4, (int)back.ModeData["columns"]!);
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
    public void NotAPuzzle_Rejected() =>
        Assert.Throws<PuzzleFileException>(() => PuzzleFile.Load(new byte[100]));
}
