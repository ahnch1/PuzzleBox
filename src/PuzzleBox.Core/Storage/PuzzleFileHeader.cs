using System.Buffers.Binary;
using System.Text;

namespace PuzzleBox.Core.Storage;

/// <summary>
/// 퍼즐 파일 헤더 (암호화하지 않음, 목록 표시용):
///   "PZBX" | 버전 u16 | 키 방식 u8 | 기본 플레이 방식(모드 Id) 길이 u8 + UTF-8 | 너비 i32 | 높이 i32 | salt 16 | nonce 12
/// 뒤이어 태그 16 + 암호문. 헤더 바이트 전체가 AAD.
/// </summary>
public sealed record PuzzleFileHeader(ushort Version, PuzzleKeyKind KeyKind, string ModeId, int Width, int Height, byte[] Salt, byte[] Nonce)
{
    public static readonly byte[] Magic = "PZBX"u8.ToArray();
    public const ushort CurrentVersion = 1;

    public byte[] ToBytes()
    {
        var id = Encoding.UTF8.GetBytes(ModeId);
        if (id.Length > byte.MaxValue) throw new ArgumentException("모드 Id가 너무 깁니다.", nameof(ModeId));
        using var ms = new MemoryStream();
        ms.Write(Magic);
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteUInt16LittleEndian(b, Version); ms.Write(b[..2]);
        ms.WriteByte((byte)KeyKind);
        ms.WriteByte((byte)id.Length); ms.Write(id);
        BinaryPrimitives.WriteInt32LittleEndian(b, Width); ms.Write(b);
        BinaryPrimitives.WriteInt32LittleEndian(b, Height); ms.Write(b);
        ms.Write(Salt); ms.Write(Nonce);
        return ms.ToArray();
    }

    /// <summary>헤더 읽기. 읽은 바이트 수(AAD 길이)도 돌려줌</summary>
    public static (PuzzleFileHeader Header, int Length) Parse(ReadOnlySpan<byte> data)
    {
        try
        {
            if (!data[..4].SequenceEqual(Magic)) throw new PuzzleFileException("퍼즐 파일이 아닙니다.");
            int p = 4;
            ushort ver = BinaryPrimitives.ReadUInt16LittleEndian(data[p..]); p += 2;
            if (ver > CurrentVersion) throw new PuzzleFileException($"더 새 버전의 퍼즐 파일입니다 (v{ver}). 앱을 업데이트하세요.");
            var kind = (PuzzleKeyKind)data[p++];
            int idLen = data[p++];
            string id = Encoding.UTF8.GetString(data.Slice(p, idLen)); p += idLen;
            int w = BinaryPrimitives.ReadInt32LittleEndian(data[p..]); p += 4;
            int h = BinaryPrimitives.ReadInt32LittleEndian(data[p..]); p += 4;
            var salt = data.Slice(p, PuzzleCrypto.SaltSize).ToArray(); p += PuzzleCrypto.SaltSize;
            var nonce = data.Slice(p, PuzzleCrypto.NonceSize).ToArray(); p += PuzzleCrypto.NonceSize;
            return (new PuzzleFileHeader(ver, kind, id, w, h, salt, nonce), p);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new PuzzleFileException("퍼즐 파일 헤더가 잘렸습니다.");
        }
    }
}
