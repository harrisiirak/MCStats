namespace ZStats.Tests.Unit;

public class ConfigLoadTests : InProcessTest
{
    [Fact]
    public void Returns_null_and_says_so_for_a_missing_file()
    {
        var path = MissingPath();
        Assert.Null(Config.Load(path, false));
        Assert.Contains($"Config file not found: {path}", Printed);
    }

    [Fact]
    public void Writes_the_sample_config_for_a_missing_file_when_asked()
    {
        var path = MissingPath();
        try
        {
            var config = Config.Load(path, true);
            Assert.True(File.Exists(path));
            Assert.False(config.valid);
            Assert.Contains($"Creating default config file: {path}", Printed);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Announces_the_file_it_reads()
    {
        var path = WriteTemp("[JRiver]\nMCuser=u\n");
        Config.Load(path, false);
        Assert.Contains($"Reading config file: {path}", Printed);
    }

    [Fact]
    public void Uses_defaults_for_absent_keys()
    {
        var config = Config.Load(WriteTemp("[JRiver]\nMCuser=u\n"), false);
        Assert.True(config.valid);
        Assert.Equal("http://localhost:52199", config.MCserver);
        Assert.Equal("Play History", config.historyField);
        Assert.Equal(";", config.listSeparator);
        Assert.Equal(",", config.seriesSeparator);
        Assert.True(config.updateStats);
        Assert.True(config.updatePlaylists);
        Assert.True(config.runExpressions);
        Assert.True(config.createFields);
        Assert.True(config.inferPreHistory);
        Assert.False(config.verbose);
        Assert.Equal("", config.MCfilter);
        Assert.Equal("", config.preHistoryField);
        Assert.Equal("", config.historyFormat);
        Assert.Equal(0, config.midnightOffset);
        Assert.Equal(1, config.weekStart);
    }

    [Fact]
    public void Matches_keys_and_section_headers_without_regard_to_case()
    {
        var config = Config.Load(WriteTemp("[jriver]\nMCSERVER=Host1\nhistoryfield=Hist\n"), false);
        Assert.True(config.valid);
        Assert.Equal("Host1", config.MCserver);
        Assert.Equal("Hist", config.historyField);
    }

    [Fact]
    public void Skips_comment_lines_and_drops_trailing_comments()
    {
        var config = Config.Load(WriteTemp("# c\n[JRiver]  # c\nMCuser=u # trailing\n"), false);
        Assert.True(config.valid);
        Assert.Equal("u", config.MCuser);
    }

    [Fact]
    public void Keeps_an_escaped_hash_as_a_literal_hash()
    {
        var config = Config.Load(WriteTemp("[JRiver]\nMCFilter=a /# b # c\n"), false);
        Assert.True(config.valid);
        Assert.Equal("a # b", config.MCfilter);
    }

    [Fact]
    public void Starts_a_disabled_group_with_defaults_for_each_stats_header()
    {
        var config = Config.Load(WriteTemp("[Stats]\n[Stats]\n"), false);
        Assert.Equal(2, config.statGroups.Count);
        var group = config.statGroups[1];
        Assert.Equal(1, group.order);
        Assert.False(group.enabled);
        Assert.False(group.append);
        Assert.Equal("Play Stats", group.UpdateField);
        Assert.Equal("key", group.GroupByField);
        Assert.Equal("[total];[year];[month];[week];[today];[today-1];[year-1];[month-1];[week-1]", group.Template);
    }

    [Fact]
    public void Reads_the_settings_of_a_stats_group()
    {
        var config = Config.Load(WriteTemp("[Stats]\nenabled=1\nappend=1\nUpdateField=F1\nGroupByField=Album\nTemplate=[total];[year=2020]\n"), false);
        var group = config.statGroups[0];
        Assert.True(group.enabled);
        Assert.True(group.append);
        Assert.Equal("F1", group.UpdateField);
        Assert.Equal("Album", group.GroupByField);
        Assert.Equal("[total];[year=2020]", group.Template);
    }

    [Fact]
    public void Reads_a_playlist_name_token_and_size()
    {
        var config = Config.Load(WriteTemp("[Playlists]\nTop\\Today = [today],25\n"), false);
        var playlist = config.playlists[0];
        Assert.Equal("Top\\Today", playlist.name);
        Assert.Equal("today", playlist.sortToken.text);
        Assert.Equal(25, playlist.max);
    }

    [Fact]
    public void Gives_a_playlist_without_a_size_100_entries()
    {
        var config = Config.Load(WriteTemp("[Playlists]\nAll = [total]\n"), false);
        Assert.Equal(100, config.playlists[0].max);
    }

    [Fact]
    public void Keeps_expression_lines_joined_with_CRLF_and_trimmed()
    {
        var config = Config.Load(WriteTemp("[RunBefore]\n line one \n\nline two\n[RunAfter]\nx\n"), false);
        Assert.Equal("line one \r\n\r\nline two", config.runBefore);
        Assert.Equal("x", config.runAfter);
    }

    [Fact]
    public void Skips_comment_lines_inside_an_expression()
    {
        var config = Config.Load(WriteTemp("[RunBefore]\na\n# c\nb\n"), false);
        Assert.Equal("a\r\nb", config.runBefore);
    }

    [Fact]
    public void Collects_unique_tokens_from_enabled_groups_and_playlists()
    {
        var config = Config.Load(WriteTemp("[JRiver]\nUpdateStats=1\n[Stats]\nenabled=1\nTemplate=[total];[TODAY]\n[Stats]\nTemplate=[year]\n[Playlists]\nA = [total]\nB = [week]\n"), false);
        Assert.Equal(new List<string> { "total", "today", "week" }, config.uniqueTokens.Select(t => t.text).ToList());
    }

    [Fact]
    public void Does_not_parse_group_templates_when_stats_are_off()
    {
        var config = Config.Load(WriteTemp("[JRiver]\nUpdateStats=0\n[Stats]\nenabled=1\nTemplate=[bogus]\n[Playlists]\nA = [total]\n"), false);
        Assert.True(config.valid);
        Assert.Equal(new List<string> { "total" }, config.uniqueTokens.Select(t => t.text).ToList());
    }

    [Fact]
    public void Accepts_WeekStart_and_still_reports_monday()
    {
        var config = Config.Load(WriteTemp("[JRiver]\nWeekStart=sunday\n"), false);
        Assert.True(config.valid);
        Assert.Equal(1, config.weekStart);
    }

    [Fact]
    public void Reports_the_midnight_offset_it_was_given()
    {
        var config = Config.Load(WriteTemp("[JRiver]\nMidnightOffset=120\n"), false);
        Assert.Equal(120, config.midnightOffset);
    }
}
