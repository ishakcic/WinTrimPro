using System.Diagnostics;
using System.Security.Cryptography;

namespace WinTrim.Infrastructure.Dism;

public sealed class DismService
{
    private const string DismExe = "dism.exe";

    public async Task<int> RunAsync(IEnumerable<string> arguments, IProgress<string>? outputProgress, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = DismExe,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        foreach (var arg in arguments)
            psi.ArgumentList.Add(arg);

        using var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        process.Start();

        var outTask = StreamAsync(process.StandardOutput, outputProgress, ct);
        var errTask = StreamAsync(process.StandardError, outputProgress, ct);

        try
        {
            await process.WaitForExitAsync(ct);
            await Task.WhenAll(outTask, errTask);
            return process.ExitCode;
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            throw;
        }
    }

    // #4 SHA-256 doğrulama
    public static async Task<string> ComputeSha256Async(string filePath, CancellationToken ct = default)
    {
        await using var stream = File.OpenRead(filePath);
        var hash = await SHA256.HashDataAsync(stream, ct);
        return Convert.ToHexString(hash);
    }

    // #2 / #51 WIM sürüm/build bilgisi okuma
    public Task<int> GetWimInfoAsync(string wimPath, IProgress<string>? log, CancellationToken ct)
        => RunAsync(["/Get-WimInfo", $"/WimFile:{wimPath}"], log, ct);

    // #11 Gerçek envanter okuma
    public Task<int> GetProvisionedAppxAsync(string mountDir, IProgress<string>? log, CancellationToken ct)
        => RunAsync([$"/Image:{mountDir}", "/Get-ProvisionedAppxPackages"], log, ct);

    public Task<int> GetFeaturesAsync(string mountDir, IProgress<string>? log, CancellationToken ct)
        => RunAsync([$"/Image:{mountDir}", "/Get-Features"], log, ct);

    public Task<int> MountWimAsync(string wimPath, int index, string mountDir, IProgress<string>? log, CancellationToken ct)
        => RunAsync(["/Mount-Wim", $"/WimFile:{wimPath}", $"/Index:{index}", $"/MountDir:{mountDir}"], log, ct);

    public Task<int> UnmountWimAsync(string mountDir, bool commit, IProgress<string>? log, CancellationToken ct)
        => RunAsync(["/Unmount-Wim", $"/MountDir:{mountDir}", commit ? "/Commit" : "/Discard"], log, ct);

    public Task<int> RemoveProvisionedAppxAsync(string mountDir, string packageName, IProgress<string>? log, CancellationToken ct)
        => RunAsync([$"/Image:{mountDir}", "/Remove-ProvisionedAppxPackage", $"/PackageName:{packageName}"], log, ct);

    // #12 WinSxS /ResetBase
    public Task<int> CleanupResetBaseAsync(string mountDir, IProgress<string>? log, CancellationToken ct)
        => RunAsync([$"/Image:{mountDir}", "/Cleanup-Image", "/StartComponentCleanup", "/ResetBase"], log, ct);

    // #15 Sürücü enjeksiyonu
    public Task<int> AddDriversAsync(string mountDir, string driverFolder, IProgress<string>? log, CancellationToken ct)
        => RunAsync([$"/Image:{mountDir}", "/Add-Driver", $"/Driver:{driverFolder}", "/Recurse"], log, ct);

    // #54 Offline güncelleme (.msu / .cab)
    public Task<int> AddPackageAsync(string mountDir, string packagePath, IProgress<string>? log, CancellationToken ct)
        => RunAsync([$"/Image:{mountDir}", "/Add-Package", $"/PackagePath:{packagePath}"], log, ct);

    // #55 .NET Framework 3.5 offline ekleme
    public Task<int> EnableNetFx3Async(string mountDir, string sxsSourceDir, IProgress<string>? log, CancellationToken ct)
        => RunAsync([$"/Image:{mountDir}", "/Enable-Feature", "/FeatureName:NetFx3", "/All", "/LimitAccess", $"/Source:{sxsSourceDir}"], log, ct);

    private static async Task StreamAsync(StreamReader reader, IProgress<string>? progress, CancellationToken ct)
    {
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (!string.IsNullOrWhiteSpace(line))
                progress?.Report(line);
        }
    }
}
