using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GameCont.Services.Igdb;

public sealed record IgdbCredentials(string ClientId, string ClientSecret);

/// <summary>
/// IGDB（Twitch）のクライアント ID とシークレットを DPAPI で暗号化して保存する。
/// 暗号化はこの Windows ユーザーに紐づくため、ほかのユーザーや PC では復号できない。
/// </summary>
public static class IgdbCredentialStore
{
    static readonly byte[] Entropy = Encoding.UTF8.GetBytes("GameCont.IGDB.v1");

    static string FilePath => Path.Combine(LibraryStore.DataDirectory, "igdb.dat");

    public static bool Exists => File.Exists(FilePath);

    public static IgdbCredentials? Load()
    {
        if (!File.Exists(FilePath)) return null;
        try
        {
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<IgdbCredentials>(plain);
        }
        catch
        {
            return null;
        }
    }

    public static void Save(IgdbCredentials credentials)
    {
        Directory.CreateDirectory(LibraryStore.DataDirectory);
        var plain = JsonSerializer.SerializeToUtf8Bytes(credentials);
        try
        {
            File.WriteAllBytes(FilePath, ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public static void Delete()
    {
        if (File.Exists(FilePath)) File.Delete(FilePath);
    }
}
