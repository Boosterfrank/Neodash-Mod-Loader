// Adapted from Molly, Copyright (c) 2026 ShadowNineX, MIT license.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Neodash_Mod_Loader.Core.Updates;

public static class PortableUpdateWorker
{
    public const string PackageFileName = "Neodash Mod Loader.exe";
    private const string StagePrefix = ".neodash-update-";
    private const string WorkerFileName = "Neodash.UpdateWorker.exe";
    private const string BackupFileName = "Neodash.Previous.exe";
    private const string ApplyArgument = "--neodash-apply-update";
    private const string ReadyArgument = "--neodash-update-ready";
    private const string RecoveredArgument = "--neodash-update-recovered";
    private static readonly TimeSpan RestartTimeout = TimeSpan.FromSeconds(90);

    public static bool Recovered => Environment.GetCommandLineArgs().ElementAtOrDefault(1) == RecoveredArgument;

    public static string CreateStagingDirectory(string installedExecutable)
    {
        string executable = Path.GetFullPath(installedExecutable);
        RejectReparsePoint(executable);
        var directory = Directory.CreateDirectory(GetStagingDirectory(executable, Guid.NewGuid()));
        RejectReparsePoint(directory.FullName);
        return directory.FullName;
    }

    public static void DiscardStagingDirectory(string stagingDirectory)
    {
        try
        {
            if (Environment.ProcessPath is not { } executable || !TryReadStageId(stagingDirectory, out var id) ||
                !PathsEqual(stagingDirectory, GetStagingDirectory(executable, id)) || !Directory.Exists(stagingDirectory)) return;

            RejectReparsePoint(stagingDirectory);
            File.Delete(Path.Combine(stagingDirectory, PackageFileName));
            File.Delete(Path.Combine(stagingDirectory, WorkerFileName));
            if (!Directory.EnumerateFileSystemEntries(stagingDirectory).Any()) Directory.Delete(stagingDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine(exception);
        }
    }

    public static async Task StartAsync(string stagingDirectory, string expectedSha256, CancellationToken cancellationToken)
    {
        string executable = Environment.ProcessPath ?? throw new InvalidOperationException("Neodash Mod Loader cannot locate its executable.");
        var id = ValidateStagingDirectory(stagingDirectory, executable);
        RejectReparsePoint(Path.Combine(stagingDirectory, PackageFileName));

        using var parent = Process.GetCurrentProcess();
        using var pinned = new EventWaitHandle(false, EventResetMode.ManualReset, EventName(id, "pinned"));
        using var proceed = new EventWaitHandle(false, EventResetMode.ManualReset, EventName(id, "proceed"));
        string worker = Path.Combine(stagingDirectory, WorkerFileName);
        File.Copy(executable, worker);

        using var process = Process.Start(StartInfo(worker, ApplyArgument,
            Format(parent.Id), Format(StartTicks(parent)), expectedSha256))!;
        if (!await WaitForSignalAsync(pinned, process, cancellationToken))
        {
            throw new InvalidOperationException("Neodash Mod Loader's update helper did not start.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        proceed.Set();
    }

    public static async Task<bool> TryHandleLaunchAsync()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.ElementAtOrDefault(1) != ApplyArgument) return false;

        try
        {
            if (args is [_, ApplyArgument, var pid, var ticks, var digest] &&
                TryReadProcess(pid, ticks, out int parentId, out long parentStart) &&
                digest.Length == 64 && digest.All(char.IsAsciiHexDigit))
            {
                await ApplyAsync(parentId, parentStart, digest);
            }
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
        }

        return true;
    }

    public static void ReportReady()
    {
        var args = Environment.GetCommandLineArgs();
        if (args is not [_, ReadyArgument or RecoveredArgument, var id, var pid, var ticks] ||
            !Guid.TryParseExact(id, "N", out var stagingId) ||
            !TryReadProcess(pid, ticks, out int workerId, out long workerStart) ||
            Environment.ProcessPath is not { } executable) return;

        try
        {
            if (args[1] == ReadyArgument)
            {
                using var ready = EventWaitHandle.OpenExisting(EventName(stagingId, "ready"));
                ready.Set();
            }

            _ = CleanUpWorkerAsync(GetStagingDirectory(executable, stagingId), workerId, workerStart);
        }
        catch (WaitHandleCannotBeOpenedException exception)
        {
            Debug.WriteLine(exception);
        }
    }

    private static async Task ApplyAsync(int parentId, long parentStart, string expectedSha256)
    {
        if (Environment.ProcessPath is not { } worker || Path.GetFileName(worker) != WorkerFileName ||
            Path.GetDirectoryName(worker) is not { } directory) return;

        using var parent = Process.GetProcessById(parentId);
        if (StartTicks(parent) != parentStart || parent.MainModule?.FileName is not { } executable) return;

        var id = ValidateStagingDirectory(directory, executable);
        if (!IsOriginalExecutable(executable)) return;

        _ = parent.SafeHandle;
        using var proceed = EventWaitHandle.OpenExisting(EventName(id, "proceed"));
        using var pinned = EventWaitHandle.OpenExisting(EventName(id, "pinned"));
        pinned.Set();

        if (!await WaitForSignalAsync(proceed, parent, CancellationToken.None)) return;
        using var exitTimeout = new CancellationTokenSource(RestartTimeout);
        await parent.WaitForExitStatusAsync(exitTimeout.Token);
        await ReplaceAndRestartAsync(directory, executable, id, expectedSha256);
    }

    private static async Task ReplaceAndRestartAsync(string directory, string executable, Guid id, string expectedSha256)
    {
        string package = Path.Combine(directory, PackageFileName);
        string backup = Path.Combine(directory, BackupFileName);
        bool replacementAttempted = false;
        using var worker = Process.GetCurrentProcess();
        try
        {
            ValidateStagingDirectory(directory, executable);
            if (!IsOriginalExecutable(executable)) throw new InvalidDataException("Neodash Mod Loader changed before the update.");

            RejectReparsePoint(package);
            if (File.Exists(backup)) throw new IOException("An update backup already exists.");

            await using (var stream = File.OpenRead(package))
            {
                var digest = await SHA256.HashDataAsync(stream);
                if (!Convert.ToHexString(digest).Equals(expectedSha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("The update executable changed before installation.");
                }
            }

            replacementAttempted = true;
            File.Replace(package, executable, backup);
            using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, EventName(id, "ready"));
            using var updated = Process.Start(StartInfo(executable, ReadyArgument, id.ToString("N"),
                Format(worker.Id), Format(StartTicks(worker))))!;
            if (!await WaitForSignalAsync(ready, updated, CancellationToken.None))
            {
                await StopUnreadyAppAsync(updated);
                throw new InvalidOperationException("The updated Neodash Mod Loader did not finish starting.");
            }
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            await RecoverAsync(executable, backup, replacementAttempted, id, worker);
            return;
        }

        // The replacement is active. A cleanup error must not roll it back.
        try { File.Delete(backup); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { Debug.WriteLine(exception); }
    }

    private static async Task RecoverAsync(string executable, string backup, bool replacementAttempted, Guid id, Process worker)
    {
        try
        {
            if (replacementAttempted && File.Exists(backup))
            {
                await RestorePreviousExecutableAsync(backup, executable);
            }

            Process.StartAndForget(StartInfo(executable, RecoveredArgument, id.ToString("N"),
                Format(worker.Id), Format(StartTicks(worker))));
        }
        catch (Exception recoveryError)
        {
            Debug.WriteLine(recoveryError);
            string message = replacementAttempted && File.Exists(backup)
                ? $"Neodash Mod Loader could not restart. Your previous executable is available at:\n{backup}"
                : "Neodash Mod Loader could not finish the update or restart. Open Neodash Mod Loader again from its original folder.";
            _ = MessageBoxW(0, message, "Neodash Mod Loader update", 0x10);
        }
    }

    private static async Task RestorePreviousExecutableAsync(string backup, string executable)
    {
        const int maxRetries = 5;
        for (int attempt = 0; attempt <= maxRetries; attempt++)
        {
            try
            {
                RejectReparsePoint(backup);
                // The backup and destination are on the same volume. Moving avoids another
                // ReplaceFile metadata merge against the failed executable.
                File.Move(backup, executable, overwrite: true);
                return;
            }
            catch (Exception exception) when (attempt < maxRetries && exception is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(200));
            }
        }
    }

    private static async Task CleanUpWorkerAsync(string directory, int workerId, long workerStart)
    {
        try
        {
            using var worker = Process.GetProcessById(workerId);
            string expectedWorker = Path.Combine(directory, WorkerFileName);
            if (StartTicks(worker) != workerStart || worker.MainModule?.FileName is not { } workerPath ||
                !PathsEqual(workerPath, expectedWorker)) return;

            using var timeout = new CancellationTokenSource(RestartTimeout);
            await worker.WaitForExitStatusAsync(timeout.Token);
            DiscardStagingDirectory(directory);
        }
        catch (ArgumentException)
        {
            // The helper may have exited after receiving the ready signal.
            DiscardStagingDirectory(directory);
        }
        catch (Exception exception) when (exception is InvalidOperationException or
            IOException or UnauthorizedAccessException or OperationCanceledException or System.ComponentModel.Win32Exception)
        {
            Debug.WriteLine(exception);
        }
    }

    private static async Task StopUnreadyAppAsync(Process process)
    {
        if (process.HasExited) return;

        if (process.CloseMainWindow())
        {
            using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await process.WaitForExitStatusAsync(closeTimeout.Token); }
            catch (OperationCanceledException)
            {
                // Force the failed update process to close below when it ignores the window close.
            }
        }

        if (!process.HasExited)
        {
            process.Kill();
            using var killTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await process.WaitForExitStatusAsync(killTimeout.Token);
        }
    }

    private static async Task<bool> WaitForSignalAsync(EventWaitHandle signal, Process process, CancellationToken cancellationToken)
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < RestartTimeout)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (signal.WaitOne(0)) return true;
            if (process.HasExited) return false;
            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
        }

        return false;
    }

    private static ProcessStartInfo StartInfo(string executable, params string[] arguments) =>
        new(executable, arguments)
        {
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            InheritedHandles = [],
        };

    private static Guid ValidateStagingDirectory(string directory, string executable)
    {
        if (!TryReadStageId(directory, out var id) || !PathsEqual(directory, GetStagingDirectory(executable, id)))
        {
            throw new InvalidDataException("The update staging folder is not next to Neodash Mod Loader.");
        }

        RejectReparsePoint(directory);
        RejectReparsePoint(executable);
        return id;
    }

    private static string GetStagingDirectory(string executable, Guid id) =>
        Path.Combine(Path.GetDirectoryName(executable)!, $"{StagePrefix}{id:N}");

    private static bool TryReadStageId(string directory, out Guid id)
    {
        var name = Path.GetFileName(directory);
        id = Guid.Empty;
        return name.StartsWith(StagePrefix, StringComparison.Ordinal) &&
            Guid.TryParseExact(name.AsSpan(StagePrefix.Length), "N", out id);
    }

    private static bool PathsEqual(string left, string right) =>
        Path.GetFullPath(left).Equals(Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);

    private static bool IsOriginalExecutable(string executable)
    {
        var metadata = FileVersionInfo.GetVersionInfo(executable);
        return metadata.ProductName == "Neodash Mod Loader" && Version.TryParse(metadata.FileVersion, out var version) &&
            version == typeof(PortableUpdateWorker).Assembly.GetName().Version;
    }

    private static void RejectReparsePoint(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException("Neodash Mod Loader cannot update through a redirected executable or staging folder.");
        }
    }

    private static string EventName(Guid id, string name) => $@"Local\Neodash.Update.{id:N}.{name}";

    private static long StartTicks(Process process) => process.StartTime.ToUniversalTime().Ticks;

    private static string Format<T>(T value) where T : IFormattable => value.ToString(null, CultureInfo.InvariantCulture);

    private static bool TryReadProcess(string pid, string ticks, out int id, out long start)
    {
        start = 0;
        return int.TryParse(pid, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0 &&
            long.TryParse(ticks, NumberStyles.None, CultureInfo.InvariantCulture, out start) && start > 0;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(nint hwnd, string message, string title, uint type);
}
