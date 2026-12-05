using System.Globalization;

namespace ZStats.Tests.Unit;

[Collection("In-process")]
public abstract class InProcessTest : IDisposable
{
    readonly CultureInfo savedCulture = CultureInfo.CurrentCulture;
    readonly TextWriter savedOut = Console.Out;
    readonly StringWriter output = new();
    readonly List<string> tempFiles = new();

    protected InProcessTest()
    {
        CultureInfo.CurrentCulture = new CultureInfo("en-US");
        Console.SetOut(output);
    }

    protected string Printed => output.ToString();

    protected string WriteTemp(string text)
    {
        var path = Path.GetTempFileName();
        tempFiles.Add(path);
        File.WriteAllText(path, text);
        return path;
    }

    protected string MissingPath() => Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        Console.SetOut(savedOut);
        CultureInfo.CurrentCulture = savedCulture;
        foreach (var path in tempFiles)
            File.Delete(path);
    }
}
