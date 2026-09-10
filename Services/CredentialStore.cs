using System.Security.Cryptography;
using System.Text;

namespace Legasys.PrintBridge.Services;

public sealed class CredentialStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Legasys.PrintBridge/v1");
    private readonly string _path;

    public CredentialStore()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Legasys", "PrintBridge");
        Directory.CreateDirectory(directory);
        _path = Path.Combine(directory, "credential.bin");
    }

    public string? LoadToken()
    {
        if (!File.Exists(_path)) return null;
        try
        {
            var protectedBytes = File.ReadAllBytes(_path);
            var clearBytes = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(clearBytes);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public void SaveToken(string token)
    {
        var clearBytes = Encoding.UTF8.GetBytes(token);
        var protectedBytes = ProtectedData.Protect(clearBytes, Entropy, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(_path, protectedBytes);
    }

    public void DeleteToken()
    {
        if (File.Exists(_path)) File.Delete(_path);
    }
}
