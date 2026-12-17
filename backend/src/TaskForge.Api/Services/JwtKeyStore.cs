using System.Security.Cryptography;

namespace TaskForge.Api.Services;

/// <summary>
/// Üretim ortamında JWT imza anahtarını yönetir. appsettings.json içindeki geliştirme anahtarı
/// herkese açık olduğundan, üretimde ilk açılışta rastgele bir anahtar üretilip dosyaya yazılır.
/// </summary>
public static class JwtKeyStore
{
    public const string ShippedDevKey = "TaskForge-Dev-Signing-Key-Change-Me-in-Production-0123456789abcdef";

    /// <summary>Reads the key from keyFilePath; creates it with a random 64-byte key if missing or too short.</summary>
    public static string LoadOrCreate(string keyFilePath)
    {
        if (File.Exists(keyFilePath))
        {
            var existing = File.ReadAllText(keyFilePath).Trim();
            if (existing.Length >= 32) return existing;
        }

        var dir = Path.GetDirectoryName(Path.GetFullPath(keyFilePath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        File.WriteAllText(keyFilePath, key);
        return key;
    }
}
