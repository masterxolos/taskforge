using TaskForge.Api.Services;

namespace TaskForge.Api.Tests;

public class JwtKeyStoreTests
{
    [Fact]
    public void LoadOrCreate_CreatesRandomKey_AndReusesIt()
    {
        var path = Path.Combine(Path.GetTempPath(), $"taskforge-jwt-{Guid.NewGuid():N}", "jwt.key");
        try
        {
            var first = JwtKeyStore.LoadOrCreate(path);
            Assert.True(File.Exists(path));
            Assert.True(first.Length >= 64);
            Assert.NotEqual(JwtKeyStore.ShippedDevKey, first);

            var second = JwtKeyStore.LoadOrCreate(path);
            Assert.Equal(first, second);
        }
        finally
        {
            var dir = Path.GetDirectoryName(path)!;
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LoadOrCreate_ProducesDifferentKeysForDifferentFiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"taskforge-jwt-{Guid.NewGuid():N}");
        try
        {
            var a = JwtKeyStore.LoadOrCreate(Path.Combine(dir, "a.key"));
            var b = JwtKeyStore.LoadOrCreate(Path.Combine(dir, "b.key"));
            Assert.NotEqual(a, b);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
