using System.Diagnostics;

namespace ZStats.Tests.Support;

public sealed class ZStatsRun
{
    public static string DefaultDll { get; } = Path.Combine(AppContext.BaseDirectory, "ZStats.dll");

    public string Output { get; private init; } = "";
    public IReadOnlyList<string> Lines { get; private init; } = Array.Empty<string>();
    public int ExitCode { get; private init; }
    public string WorkDir { get; private init; } = "";
    public DateTime StartedUtc { get; private init; }
    public DateTime ExitedUtc { get; private init; }

    public static ZStatsRun Start(string workDir, string culture, params string[] args)
        => Start(DefaultDll, workDir, culture, args);

    public static ZStatsRun Start(string dllPath, string workDir, string culture, string[] args, TimeSpan? timeout = null)
    {
        var info = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workDir,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        info.ArgumentList.Add(dllPath);
        foreach (var arg in args)
            info.ArgumentList.Add(arg);

        foreach (var name in info.Environment.Keys.Where(k => k.StartsWith("LC_") || k == "LANGUAGE"
            || k == "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT" || k == "DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY").ToList())
            info.Environment.Remove(name);
        info.Environment["LC_ALL"] = culture;
        info.Environment["LANG"] = culture;
        info.Environment["TZ"] = "UTC";

        var startedUtc = DateTime.UtcNow;
        using var process = Process.Start(info)!;
        var read = process.StandardOutput.ReadToEndAsync();

        if (!process.WaitForExit(timeout ?? TimeSpan.FromSeconds(120)))
        {
            process.Kill(true);
            process.WaitForExit();
            var partial = read.Wait(TimeSpan.FromSeconds(5)) ? read.Result : "";
            throw new TimeoutException($"ZStats did not exit in time. Output so far:\n{partial}");
        }

        var output = read.GetAwaiter().GetResult();
        var exitedUtc = DateTime.UtcNow;

        return new ZStatsRun
        {
            Output = output,
            Lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries),
            ExitCode = process.ExitCode,
            WorkDir = workDir,
            StartedUtc = startedUtc,
            ExitedUtc = exitedUtc,
        };
    }
}
