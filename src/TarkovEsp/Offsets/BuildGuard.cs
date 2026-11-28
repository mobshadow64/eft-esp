using System.Security.Cryptography;

namespace TarkovEsp.Offsets;

/// <summary>
/// Checks the SHA-256 of GameAssembly.dll against an explicitly supplied baseline.
/// Missing or mismatched baselines fail closed; the current binary is never
/// silently promoted to the trusted baseline.
/// </summary>
public static class BuildGuard
{
    public static void Check(string modulePath, string hashFilePath, Action<string> log)
    {
        if (!File.Exists(modulePath))
            throw new FileNotFoundException("GameAssembly.dll was not found; the build guard cannot validate offsets.", modulePath);

        string actual;
        try
        {
            using var fs   = File.OpenRead(modulePath);
            var       hash = SHA256.HashData(fs);
            actual = Convert.ToHexString(hash).ToLowerInvariant();
        }
        catch (Exception ex)
        {
            log($"[BuildGuard] Could not hash '{modulePath}': {ex.Message}");
            return;
        }

        if (!File.Exists(hashFilePath))
            throw new InvalidDataException($"No trusted GameAssembly.dll hash baseline at '{hashFilePath}'. Add the expected SHA-256 before loading.");

        var expected = File.ReadAllText(hashFilePath).Trim().ToLowerInvariant();
        if (expected.Length != 64 || expected.Any(c => !Uri.IsHexDigit(c)))
            throw new InvalidDataException($"Invalid SHA-256 baseline in '{hashFilePath}'. Expected 64 hexadecimal characters.");
        if (actual != expected)
        {
            throw new InvalidDataException($"GameAssembly.dll SHA-256 mismatch. Expected {expected}, got {actual}. Offsets were not loaded.");
        }
        else
        {
            log($"[BuildGuard] Hash OK ({actual[..16]}…)");
        }
    }
}
