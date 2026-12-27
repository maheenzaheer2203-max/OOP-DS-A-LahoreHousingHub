using System.Security.Cryptography;
using System.Text.Json;

namespace HousingHub;

// Windows encrypts the credentials for the current Windows user, outside the project directory.
internal static class EmailSenderSettings
{
    private static string FilePath => Path.Combine(
        AppMode.TestDataDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LahoreHousingHub"),
        "email-sender.protected");

    internal static void Save(Dictionary<string, string> settings)
    {
        byte[] plain = JsonSerializer.SerializeToUtf8Bytes(settings);
        try
        {
            byte[] encrypted = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllBytes(FilePath + ".tmp", encrypted);
            File.Move(FilePath + ".tmp", FilePath, true);
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    internal static Dictionary<string, string>? Read()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), null, DataProtectionScope.CurrentUser);
            try { return JsonSerializer.Deserialize<Dictionary<string, string>>(plain); }
            finally { CryptographicOperations.ZeroMemory(plain); }
        }
        catch (Exception e) when(e is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
        { return null; }
    }
}
