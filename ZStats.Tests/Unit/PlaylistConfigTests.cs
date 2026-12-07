namespace ZStats.Tests.Unit;

public class PlaylistConfigTests : InProcessTest
{
    Config Load(string text) => Config.Load(WriteTemp(text), false);

    [Fact]
    public void Reads_the_group_field_from_a_third_value()
    {
        var c = Load("[Playlists]\nA = [year],10,Album\n");
        Assert.True(c.valid);
        Assert.Equal("Album", c.playlists[0].groupField);
        Assert.Equal(10, c.playlists[0].max);
    }

    [Fact]
    public void An_empty_size_with_a_group_field_means_100()
    {
        var c = Load("[Playlists]\nA = [year],,Album\n");
        Assert.True(c.valid);
        Assert.Equal(100, c.playlists[0].max);
        Assert.Equal("Album", c.playlists[0].groupField);
    }

    [Fact]
    public void A_line_without_a_third_value_has_no_group_field()
    {
        var c = Load("[Playlists]\nA = [now-1d,1d],100\n");
        Assert.True(c.valid);
        Assert.Null(c.playlists[0].groupField);
        Assert.Equal(100, c.playlists[0].max);
    }

    [Fact]
    public void A_token_with_a_comma_can_be_grouped()
    {
        var c = Load("[Playlists]\nA = [now-1d,1d],5,Filename (path)\n");
        Assert.True(c.valid);
        Assert.Equal("now-1d,1d", c.playlists[0].sortToken.text);
        Assert.Equal(5, c.playlists[0].max);
        Assert.Equal("Filename (path)", c.playlists[0].groupField);
    }

    [Fact]
    public void An_empty_size_without_a_group_field_is_still_rejected()
    {
        var c = Load("[Playlists]\nA = [year],\n");
        Assert.False(c.valid);
        Assert.Contains("  Line 2: invalid playlist definition", Printed);
    }

    [Fact]
    public void Recent_cannot_be_grouped()
    {
        var c = Load("[Playlists]\nA = [recent],10,Album\n");
        Assert.False(c.valid);
        Assert.Contains("  Line 2: invalid playlist definition", Printed);
    }

    [Fact]
    public void Unpopular_cannot_be_grouped()
    {
        var c = Load("[Playlists]\nA = [unpopular],10,Album\n");
        Assert.False(c.valid);
        Assert.Contains("  Line 2: invalid playlist definition", Printed);
    }

    [Fact]
    public void Unplayed_cannot_be_grouped()
    {
        var c = Load("[Playlists]\nA = [unplayed],10,Album\n");
        Assert.False(c.valid);
        Assert.Contains("  Line 2: invalid playlist definition", Printed);
    }

    [Fact]
    public void Rejects_a_group_field_that_is_not_kept_as_a_field_value()
    {
        var c = Load("[Playlists]\nA = [year],10,Name\n");
        Assert.False(c.valid);
        Assert.Contains("  Invalid playlist group field: [Name]", Printed);
    }

    [Fact]
    public void Rejects_number_plays_as_a_group_field_in_any_letter_case()
    {
        var c = Load("[Playlists]\nA = [year],10,number plays\n");
        Assert.False(c.valid);
        Assert.Contains("  Invalid playlist group field: [number plays]", Printed);
    }

    [Fact]
    public void Rejects_the_history_field_as_a_group_field_even_when_it_is_named_later()
    {
        var c = Load("[Playlists]\nA = [year],10,My History\n[JRiver]\nHistoryField=My History\n");
        Assert.False(c.valid);
        Assert.Contains("  Invalid playlist group field: [My History]", Printed);
    }

    [Fact]
    public void Rejects_the_pre_history_field_as_a_group_field()
    {
        var c = Load("[JRiver]\nPreHistoryField=Pre History\n[Playlists]\nA = [year],10,Pre History\n");
        Assert.False(c.valid);
        Assert.Contains("  Invalid playlist group field: [Pre History]", Printed);
    }

    [Fact]
    public void Rejects_a_playlist_only_token_in_an_enabled_template()
    {
        var c = Load("[JRiver]\nUpdateStats=1\n[Stats]\nenabled=1\nTemplate=[total];[forgotten]\n");
        Assert.False(c.valid);
        Assert.Contains("  Invalid template token: [forgotten]", Printed);
    }

    [Fact]
    public void Rejects_it_in_a_template_even_when_a_playlist_uses_the_same_token()
    {
        var c = Load("[JRiver]\nUpdateStats=1\n[Stats]\nenabled=1\nTemplate=[peakday]\n[Playlists]\nA = [peakday],10\n");
        Assert.False(c.valid);
        Assert.Contains("  Invalid template token: [peakday]", Printed);
    }

    [Fact]
    public void Accepts_it_in_a_disabled_section()
    {
        var c = Load("[JRiver]\nUpdateStats=1\n[Stats]\nenabled=0\nTemplate=[forgotten]\n");
        Assert.True(c.valid);
    }

    [Fact]
    public void Accepts_it_in_a_template_when_stats_are_off()
    {
        var c = Load("[JRiver]\nUpdateStats=0\n[Stats]\nenabled=1\nTemplate=[forgotten]\n");
        Assert.True(c.valid);
    }

    [Fact]
    public void Lists_each_group_field_once_whatever_its_letter_case()
    {
        var c = Load("[Playlists]\nA = [year],10,Album\nB = [total],10,album\nC = [total],10,Artist\nD = [total],10\n");
        Assert.Equal(new List<string> { "Album", "Artist" }, c.playlistGroupFields);
    }

    [Fact]
    public void Knows_when_a_playlist_uses_playtime()
    {
        Assert.True(Load("[Playlists]\nA = [playtime],10\n").usesPlayTime);
        Assert.False(Load("[Playlists]\nA = [total],10\n").usesPlayTime);
    }

    [Fact]
    public void A_grouped_per_year_line_keeps_its_group_field_in_every_year()
    {
        var c = Load("[Playlists]\nY = [perYear],5,Album\n");
        c.expandPlaylistYears(2022);
        Assert.True(c.playlists.Count >= 3);
        Assert.All(c.playlists, p => Assert.Equal("Album", p.groupField));
        Assert.All(c.playlists, p => Assert.Equal(5, p.max));
    }

    [Fact]
    public void Names_the_first_bad_template_token_in_template_order()
    {
        var c = Load("[JRiver]\nUpdateStats=1\n[Stats]\nenabled=1\nTemplate=[bogus];[forgotten]\n");
        Assert.False(c.valid);
        Assert.Contains("  Invalid template token: [bogus]", Printed);
    }

    [Fact]
    public void The_sample_config_loads_with_its_new_playlists()
    {
        using var stream = typeof(ZStats.Token).Assembly.GetManifestResourceStream("ZStats.SampleConfig.ini")!;
        using var reader = new StreamReader(stream);
        var c = Config.Load(WriteTemp(reader.ReadToEnd()), false);
        Assert.True(c.valid);
        Assert.Contains(c.playlists, p => p.name == @"Top Plays\Favourites" && p.sortToken.type == TokenType.Favourites);
        Assert.Contains(c.playlists, p => p.name == @"Top Plays\Night Music" && p.sortToken.type == TokenType.Hours);
        Assert.DoesNotContain(c.playlists, p => p.groupField != null);
    }
}
