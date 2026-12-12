using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

internal static class Program
{
    private const string ResourceName = "Neodash.Portable.exe";

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            using Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
                ?? throw new InvalidDataException("The portable application is missing from this migration tool.");
            // Read-only verification used by the isolated bridge test; the old loader passes no arguments.
            if (args is ["--verify-payload", var source])
            {
                using Stream expected = File.OpenRead(source);
                return CryptographicOperations.FixedTimeEquals(SHA256.HashData(payload), SHA256.HashData(expected)) ? 0 : 1;
            }
            if (args.Length != 0) throw new ArgumentException("Unexpected migration arguments.");
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(local)) throw new IOException("Windows did not provide a local application data folder.");
            string installed = Migration.Install(payload, local);
            string folder = Path.GetDirectoryName(installed)!;
            Process.Start(new ProcessStartInfo(installed) { UseShellExecute = true, WorkingDirectory = folder })?.Dispose();
            try
            {
                Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Explorer is optional. The app has already started.
            }
            return 0;
        }
        catch (Exception ex)
        {
            if (args is ["--verify-payload", _]) return 1;
            MessageBoxW(0, "Could not finish migrating to the portable app. No existing application was overwritten.\n\n" + ex.Message,
                "Neodash Mod Loader migration", 0x10);
            return 1;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(nint window, string text, string caption, uint type);
}
