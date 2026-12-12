using System.Security.Cryptography;

internal static class Migration
{
    private const string FileName = "Neodash-Mod-Loader-win-x64.exe";

    public static string Install(Stream payload, string localAppData)
    {
        if (!payload.CanSeek) throw new InvalidDataException("The embedded app cannot be verified.");
        string root = Path.GetFullPath(localAppData);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException("The local application data folder does not exist.");
        string folder = Path.Combine(root, "Programs", "Neodash Mod Loader");
        RejectRedirectedPath(folder);
        Directory.CreateDirectory(folder);
        RejectRedirectedPath(folder);
        string target = Path.Combine(folder, FileName);
        byte[] expected = SHA256.HashData(payload);
        payload.Position = 0;
        if (File.Exists(target))
        {
            RejectRedirectedPath(target);
            using Stream existing = File.OpenRead(target);
            if (!CryptographicOperations.FixedTimeEquals(expected, SHA256.HashData(existing)))
                throw new IOException("A different application already exists at " + target + ". It was preserved.");
            return target;
        }
        string temporary = Path.Combine(folder, ".neodash-migration-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                payload.CopyTo(file);
            RejectRedirectedPath(folder);
            RejectRedirectedPath(temporary);
            using (Stream written = File.OpenRead(temporary))
                if (!CryptographicOperations.FixedTimeEquals(expected, SHA256.HashData(written)))
                    throw new InvalidDataException("The portable app did not pass its integrity check.");
            File.Move(temporary, target, overwrite: false);
            return target;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static void RejectRedirectedPath(string path)
    {
        for (string? current = Path.GetFullPath(path); current is not null; current = Path.GetDirectoryName(current))
        {
            if ((File.Exists(current) || Directory.Exists(current)) &&
                (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The migration path contains a redirected file or folder: " + current);
        }
    }
}
