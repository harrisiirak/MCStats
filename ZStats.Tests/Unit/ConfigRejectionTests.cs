namespace ZStats.Tests.Unit;

public class ConfigRejectionTests : InProcessTest
{
    [Fact]
    public void Rejects_text_before_any_section()
    {
        var config = Config.Load(WriteTemp("MCuser=u\n"), false);
        Assert.False(config.valid);
        Assert.Contains("  Line 1: missing section header", Printed);
    }

    [Fact]
    public void Rejects_a_line_without_an_equals_sign()
    {
        var config = Config.Load(WriteTemp("[JRiver]\nnonsense\n"), false);
        Assert.False(config.valid);
        Assert.Contains("  Line 2: syntax error", Printed);
    }

    [Fact]
    public void Reports_an_empty_value_as_a_syntax_error()
    {
        var config = Config.Load(WriteTemp("[JRiver]\nMCFilter=\n"), false);
        Assert.False(config.valid);
        Assert.Contains("  Line 2: syntax error", Printed);
    }

    [Fact]
    public void Rejects_an_unknown_JRiver_key()
    {
        var config = Config.Load(WriteTemp("[JRiver]\nBogus=1\n"), false);
        Assert.False(config.valid);
        Assert.Contains("  Line 2: invalid option 'Bogus'", Printed);
    }

    [Fact]
    public void Rejects_an_unknown_Stats_key()
    {
        var config = Config.Load(WriteTemp("[Stats]\nBogus=1\n"), false);
        Assert.False(config.valid);
        Assert.Contains("  Line 2: invalid option 'Bogus'", Printed);
    }

    [Fact]
    public void Rejects_a_playlist_line_without_a_bracketed_token()
    {
        var config = Config.Load(WriteTemp("[Playlists]\nTop = total,10\n"), false);
        Assert.False(config.valid);
        Assert.Contains("  Line 2: invalid playlist definition", Printed);
    }

    [Fact]
    public void Rejects_a_playlist_line_with_an_invalid_token()
    {
        var config = Config.Load(WriteTemp("[Playlists]\nTop = [bogus],10\n"), false);
        Assert.False(config.valid);
        Assert.Contains("  Line 2: invalid playlist definition", Printed);
    }

    [Fact]
    public void Rejects_an_invalid_token_in_an_enabled_template()
    {
        var config = Config.Load(WriteTemp("[JRiver]\nUpdateStats=1\n[Stats]\nenabled=1\nTemplate=[bogus]\n"), false);
        Assert.False(config.valid);
        Assert.Contains("  Invalid template token: [bogus]", Printed);
    }

    [Fact]
    public void Rejects_Verbose_as_an_unknown_key()
    {
        var config = Config.Load(WriteTemp("[JRiver]\nVerbose=1\n"), false);
        Assert.False(config.valid);
        Assert.Contains("  Line 2: invalid option 'Verbose'", Printed);
    }
}
