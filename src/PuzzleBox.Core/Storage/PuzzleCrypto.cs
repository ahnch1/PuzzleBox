using System.Security.Cryptography;
using System.Text;

namespace PuzzleBox.Core.Storage;

/// <summary>암호화 키 방식 (기획서 6.3)</summary>
public enum PuzzleKeyKind : byte
{
    /// <summary>앱 내장 키: 일반 뷰어로 답을 보는 것을 막는 수준 (앱을 분석하면 풀 수 있음)</summary>
    BuiltIn = 0,
    /// <summary>퍼즐별 비밀번호 (PBKDF2)</summary>
    Password = 1,
}

/// <summary>AES-256-GCM 암호화. 헤더 전체를 AAD로 넣어 헤더 · 내용 변조를 모두 감지</summary>
internal static class PuzzleCrypto
{
    public const int SaltSize = 16, NonceSize = 12, TagSize = 16, KeySize = 32;
    const int Pbkdf2Iterations = 200_000;

    // 앱 내장 키 재료. 바꾸면 기존 퍼즐 파일을 못 연다 (바꿀 때는 파일 버전을 올리고 옛 값도 유지).
    static readonly byte[] BuiltInSecret = SHA256.HashData(Encoding.UTF8.GetBytes("PuzzleBox/builtin-key/v1/7f3c9a2e"));
    static readonly byte[] KdfInfo = Encoding.UTF8.GetBytes("PuzzleBox puzzle file v1");

    public static byte[] DeriveKey(PuzzleKeyKind kind, ReadOnlySpan<byte> salt, string? password) => kind switch
    {
        PuzzleKeyKind.BuiltIn => HKDF.DeriveKey(HashAlgorithmName.SHA256, BuiltInSecret, KeySize, salt.ToArray(), KdfInfo),
        PuzzleKeyKind.Password when !string.IsNullOrEmpty(password) =>
            Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, KeySize),
        PuzzleKeyKind.Password => throw new PuzzleFileException("이 퍼즐은 비밀번호가 필요합니다.", needsPassword: true),
        _ => throw new PuzzleFileException($"알 수 없는 키 방식: {kind}"),
    };

    public static (byte[] Cipher, byte[] Tag) Encrypt(byte[] key, byte[] nonce, byte[] plain, byte[] aad)
    {
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];
        using var gcm = new AesGcm(key, TagSize);
        gcm.Encrypt(nonce, plain, cipher, tag, aad);
        return (cipher, tag);
    }

    public static byte[] Decrypt(byte[] key, byte[] nonce, byte[] cipher, byte[] tag, byte[] aad)
    {
        var plain = new byte[cipher.Length];
        using var gcm = new AesGcm(key, TagSize);
        try { gcm.Decrypt(nonce, cipher, tag, plain, aad); }
        catch (AuthenticationTagMismatchException)
        {
            throw new PuzzleFileException("비밀번호가 틀렸거나 파일이 손상되었습니다.");
        }
        return plain;
    }
}

public sealed class PuzzleFileException(string message, bool needsPassword = false) : Exception(message)
{
    /// <summary>비밀번호를 물어보고 다시 열면 되는 경우</summary>
    public bool NeedsPassword { get; } = needsPassword;
}
