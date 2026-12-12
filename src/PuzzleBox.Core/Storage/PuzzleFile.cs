using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using PuzzleBox.Core.Model;

namespace PuzzleBox.Core.Storage;

/// <summary>
/// 퍼즐 파일 (.pzbx) 저장/불러오기: 헤더 + AES-256-GCM( zip{ puzzle.json, assets/… } ).
/// 단일 파일이라 PC와 태블릿에서 똑같이 열 수 있음 (기획서 7.2). 복호화한 이미지는 파일로 남기지 않는다.
/// </summary>
public static class PuzzleFile
{
    public const string Extension = ".pzbx";
    const string ManifestEntry = "puzzle.json", AssetPrefix = "assets/";

    public static byte[] Save(PuzzleDocument doc, PuzzleKeyKind keyKind = PuzzleKeyKind.BuiltIn, string? password = null)
    {
        var header = new PuzzleFileHeader(PuzzleFileHeader.CurrentVersion, keyKind, doc.ModeId, doc.ImageWidth, doc.ImageHeight,
            RandomNumberGenerator.GetBytes(PuzzleCrypto.SaltSize), RandomNumberGenerator.GetBytes(PuzzleCrypto.NonceSize));
        var aad = header.ToBytes();
        var key = PuzzleCrypto.DeriveKey(keyKind, header.Salt, password);
        var (cipher, tag) = PuzzleCrypto.Encrypt(key, header.Nonce, Pack(doc), aad);
        var result = new byte[aad.Length + tag.Length + cipher.Length];
        aad.CopyTo(result, 0);
        tag.CopyTo(result, aad.Length);
        cipher.CopyTo(result, aad.Length + tag.Length);
        return result;
    }

    public static PuzzleDocument Load(byte[] data, string? password = null)
    {
        var (header, len) = PuzzleFileHeader.Parse(data);
        if (data.Length < len + PuzzleCrypto.TagSize) throw new PuzzleFileException("퍼즐 파일이 잘렸습니다.");
        var aad = data[..len];
        var tag = data[len..(len + PuzzleCrypto.TagSize)];
        var cipher = data[(len + PuzzleCrypto.TagSize)..];
        var key = PuzzleCrypto.DeriveKey(header.KeyKind, header.Salt, password);
        return Unpack(PuzzleCrypto.Decrypt(key, header.Nonce, cipher, tag, aad));
    }

    /// <summary>복호화 없이 헤더만 (목록 · 기본 플레이 방식)</summary>
    public static PuzzleFileHeader ReadHeader(string path)
    {
        using var fs = File.OpenRead(path);
        var buf = new byte[Math.Min(fs.Length, 512)];
        fs.ReadExactly(buf);
        return PuzzleFileHeader.Parse(buf).Header;
    }

    public static void SaveFile(string path, PuzzleDocument doc, PuzzleKeyKind keyKind = PuzzleKeyKind.BuiltIn, string? password = null) =>
        SafeFile.WriteAllBytes(path, Save(doc, keyKind, password));

    public static PuzzleDocument LoadFile(string path, string? password = null) => Load(File.ReadAllBytes(path), password);

    static byte[] Pack(PuzzleDocument doc)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var s = zip.CreateEntry(ManifestEntry, CompressionLevel.Optimal).Open())
                JsonSerializer.Serialize(s, doc, PuzzleJson.Options);
            foreach (var (name, bytes) in doc.Assets)
            {
                // PNG · JPG는 이미 압축되어 있음
                var level = name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                    ? CompressionLevel.NoCompression : CompressionLevel.Optimal;
                using var s = zip.CreateEntry(AssetPrefix + name, level).Open();
                s.Write(bytes);
            }
        }
        return ms.ToArray();
    }

    static PuzzleDocument Unpack(byte[] plain)
    {
        using var zip = new ZipArchive(new MemoryStream(plain), ZipArchiveMode.Read);
        var manifest = zip.GetEntry(ManifestEntry) ?? throw new PuzzleFileException("퍼즐 정보(puzzle.json)가 없습니다.");
        PuzzleDocument doc;
        using (var s = manifest.Open())
            doc = JsonSerializer.Deserialize<PuzzleDocument>(s, PuzzleJson.Options) ?? throw new PuzzleFileException("퍼즐 정보를 읽을 수 없습니다.");
        if (doc.Format > PuzzleDocument.CurrentFormat)
            throw new PuzzleFileException($"더 새 형식의 퍼즐입니다 (형식 {doc.Format}). 앱을 업데이트하세요.");
        doc.Upgrade();
        foreach (var e in zip.Entries.Where(e => e.FullName.StartsWith(AssetPrefix, StringComparison.Ordinal) && !e.FullName.EndsWith('/')))
        {
            using var s = e.Open();
            using var buf = new MemoryStream((int)e.Length);
            s.CopyTo(buf);
            doc.Assets[e.FullName[AssetPrefix.Length..]] = buf.ToArray();
        }
        return doc;
    }
}
