namespace ZStats.Tests.Support;

public sealed class Scenario : IDisposable
{
    public const string Base = "[JRiver]\nMCserver={server}\nMCuser=user\nMCpass=pass\nUpdatePlaylists=0\nRunExpressions=0\nInferPreHistory=0\n";

    Scenario(string culture)
    {
        Culture = culture;
        Now = DateTime.UtcNow;
        Server = new FakeMcws();
        WorkDir = Path.Combine(Path.GetTempPath(), "zstats-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(WorkDir);
    }

    string Culture { get; }

    public DateTime Now { get; }
    public FakeMcws Server { get; }
    public string WorkDir { get; }
    public ZStatsRun Result { get; private set; } = null!;

    public static Scenario Execute(Action<Scenario> arrange) => Execute("en_US.UTF-8", arrange);

    public static Scenario Execute(string culture, Action<Scenario> arrange)
    {
        var scenario = Run(culture, arrange);
        if (scenario.Result.ExitedUtc.Date != scenario.Now.Date)
        {
            scenario.Dispose();
            scenario = Run(culture, arrange);
        }
        return scenario;
    }

    static Scenario Run(string culture, Action<Scenario> arrange)
    {
        var scenario = new Scenario(culture);
        try
        {
            arrange(scenario);
            scenario.Result = ZStatsRun.Start(scenario.WorkDir, culture, "zstats.ini");
            return scenario;
        }
        catch
        {
            scenario.Dispose();
            throw;
        }
    }

    public void Config(string ini)
        => System.IO.File.WriteAllText(Path.Combine(WorkDir, "zstats.ini"), ini.Replace("{server}", Server.Server));

    public FakeFile File(int key, string? name = null, long imported = 1600000000, int? numberPlays = null, string? history = null)
    {
        var file = new FakeFile
        {
            Key = key,
            Name = name ?? $"Track {key}",
            Imported = imported,
            NumberPlays = numberPlays ?? (history == null ? 0 : history.Split(';').Length),
        };
        if (history != null)
            file.Set("Play History", history);
        Server.Files.Add(file);
        return file;
    }

    public void Dispose()
    {
        Server.Dispose();
        try { Directory.Delete(WorkDir, true); } catch (IOException) { }
    }
}
