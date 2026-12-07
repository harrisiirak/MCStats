using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class UsageTests : IDisposable
{
    private readonly List<string> folders = new();

    public void Dispose()
    {
        foreach (var folder in folders)
            try { Directory.Delete(folder, true); } catch (IOException) { }
    }

    private const string Banner = "ZStats v1.3.1 for JRiver MediaCenter, by Zybex and Harri Siirak <harri@siirak.ee>";
    private const string Usage = "Usage: ZStats [zstats.ini]";

    private string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "zstats-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        folders.Add(folder);
        return folder;
    }

    [Fact]
    public void Prints_the_banner_first()
    {
        var run = ZStatsRun.Start(NewFolder(), "en_US.UTF-8", "-h");
        Assert.Equal(Banner, run.Lines[0]);
    }

    [Fact]
    public void Prints_the_usage_text_for_an_argument_starting_with_a_dash()
    {
        var run = ZStatsRun.Start(NewFolder(), "en_US.UTF-8", "-h");
        Assert.Equal(new[]
        {
            Banner,
            Usage,
            "If no config file is given and no 'zstats.ini' exists in the current folder, a new sample one is created.",
        }, run.Lines);
    }

    [Fact]
    public void Prints_no_completion_line_after_the_usage_text()
    {
        var run = ZStatsRun.Start(NewFolder(), "en_US.UTF-8", "-h");
        Assert.DoesNotContain(run.Lines, l => l.StartsWith("Finished in"));
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Prints_the_usage_text_for_an_absolute_unix_path()
    {
        var folder = NewFolder();
        var ini = Path.Combine(folder, "zstats.ini");
        File.WriteAllText(ini, "anything");
        var run = ZStatsRun.Start(folder, "en_US.UTF-8", ini);
        Assert.Equal(Usage, run.Lines[1]);
    }

    [Fact]
    public void Writes_the_sample_config_when_run_without_arguments_in_an_empty_folder()
    {
        var folder = NewFolder();
        ZStatsRun.Start(folder, "en_US.UTF-8");

        var path = Path.Combine(folder, "zstats.ini");
        Assert.True(File.Exists(path));
        using var stream = typeof(ZStats.Token).Assembly.GetManifestResourceStream("ZStats.SampleConfig.ini")!;
        using var reader = new StreamReader(stream);
        Assert.Equal(reader.ReadToEnd(), File.ReadAllText(path));
    }

    [Fact]
    public void Announces_the_new_sample_config_and_stops_without_a_completion_line()
    {
        var run = ZStatsRun.Start(NewFolder(), "en_US.UTF-8");
        Assert.Contains("Creating default config file: zstats.ini", run.Lines);
        Assert.Contains("Please edit it to adjust your settings.", run.Lines);
        Assert.DoesNotContain(run.Lines, l => l.StartsWith("Finished in"));
        Assert.Equal(0, run.ExitCode);
    }
}
