using ZStats.Tests.Support;

namespace ZStats.Tests.Unit;

public class McwsClientTests : InProcessTest
{
    static MCWS Client(FakeMcws server) => new(server.Server, "user", "pass");

    [Fact]
    public void Sends_the_filter_and_field_list_escaped_in_a_search()
    {
        using var server = new FakeMcws();
        var mc = Client(server);
        mc.SearchFiles("[Media Type]=Audio", new List<string> { "key", "name" });
        var request = Assert.Single(server.Requests);
        Assert.Equal("Files/Search", request.Path);
        Assert.Equal("Action=JSON&Fields=key%2Cname&Query=%5BMedia%20Type%5D%3DAudio", request.RawQuery);
    }

    [Fact]
    public void Sends_basic_credentials_with_every_request()
    {
        using var server = new FakeMcws();
        Client(server).GetVersion(out _, out _, out _, out _);
        Assert.Equal("Basic dXNlcjpwYXNz", server.Requests[0].Authorization);
    }

    [Fact]
    public void Reads_program_name_version_platform_and_friendly_name()
    {
        using var server = new FakeMcws();
        var ok = Client(server).GetVersion(out var version, out var name, out var platform, out var friendly);
        Assert.True(ok);
        Assert.Equal(new Version(33, 0, 20), version);
        Assert.Equal("JRiver Media Center", name);
        Assert.Equal("Linux", platform);
        Assert.Equal("TestServer", friendly);
        Assert.Equal("Alive", Assert.Single(server.Requests).Path);
    }

    [Fact]
    public void Fails_the_version_check_when_the_version_item_is_missing()
    {
        using var server = new FakeMcws { OmitProgramVersion = true };
        var mc = Client(server);
        Assert.False(mc.GetVersion(out _, out _, out _, out _));
        Assert.Equal(200, mc.status);
    }

    [Fact]
    public void Reports_status_zero_when_nothing_listens()
    {
        var server = new FakeMcws();
        var mc = Client(server);
        server.Dispose();
        Assert.False(mc.GetVersion(out _, out _, out _, out _));
        Assert.Equal(0, mc.status);
    }

    [Fact]
    public void Authenticates_on_a_normal_login()
    {
        using var server = new FakeMcws();
        Assert.True(Client(server).Authenticate());
        Assert.Equal("Authenticate", Assert.Single(server.Requests).Path);
    }

    [Fact]
    public void Reports_status_300_for_a_read_only_login()
    {
        using var server = new FakeMcws { ReadOnly = true };
        var mc = Client(server);
        Assert.False(mc.Authenticate());
        Assert.Equal(300, mc.status);
    }

    [Fact]
    public void Fails_authentication_on_401()
    {
        using var server = new FakeMcws { AuthStatus = 401 };
        var mc = Client(server);
        Assert.False(mc.Authenticate());
        Assert.Equal(401, mc.status);
    }

    [Fact]
    public void Returns_the_response_body_from_a_search()
    {
        using var server = new FakeMcws();
        server.Files.Add(new FakeFile { Key = 7, Name = "n" });
        var body = Client(server).SearchFiles("", new List<string> { "key", "name" });
        Assert.Equal("[{\"Key\":7,\"Name\":\"n\",\"Date Imported\":1600000000}]", body);
    }

    [Fact]
    public void Leaves_out_the_query_for_an_empty_filter()
    {
        using var server = new FakeMcws();
        Client(server).SearchFiles("", new List<string> { "key", "name" });
        Assert.Equal("Action=JSON&Fields=key%2Cname", Assert.Single(server.Requests).RawQuery);
    }

    [Fact]
    public void Returns_null_from_a_failed_search()
    {
        using var server = new FakeMcws { SearchStatus = 500 };
        Assert.Null(Client(server).SearchFiles("", new List<string> { "key" }));
    }

    [Fact]
    public void Lists_field_names()
    {
        using var server = new FakeMcws();
        Assert.Equal(new[] { "Name", "Date Imported", "Number Plays", "Play History", "Play Stats" }, Client(server).GetFields());
    }

    [Fact]
    public void Returns_null_when_the_field_list_fails()
    {
        using var server = new FakeMcws { FieldsStatus = 500 };
        Assert.Null(Client(server).GetFields());
    }

    [Fact]
    public void Sends_file_field_value_and_the_formatted_flag_when_setting_a_field()
    {
        using var server = new FakeMcws();
        server.Files.Add(new FakeFile { Key = 12, Name = "n" });
        Assert.True(Client(server).SetField(12, "Play Stats", "1;2 a&b"));
        Assert.Equal("File=12&Field=Play%20Stats&Value=1%3B2%20a%26b&Formatted=1", Assert.Single(server.Requests).RawQuery);
    }

    [Fact]
    public void Reports_a_failed_field_update()
    {
        using var server = new FakeMcws();
        server.FailSetInfoFor.Add(12);
        Assert.False(Client(server).SetField(12, "Play Stats", "x"));
    }

    [Fact]
    public void Treats_a_no_changes_failure_as_success()
    {
        using var server = new FakeMcws();
        server.NoChangesFor.Add(12);
        Assert.True(Client(server).SetField(12, "Play Stats", "x"));
    }

    [Fact]
    public void Sends_the_expression_escaped_and_returns_the_unescaped_value()
    {
        using var server = new FakeMcws { ExpressionValue = "x y" };
        Assert.True(Client(server).EvaluateExpression(12, "a b", out var result));
        Assert.Equal("x y", result);
        Assert.Equal("File=12&Expression=a%20b", Assert.Single(server.Requests).RawQuery);
    }

    [Fact]
    public void Reports_a_failed_expression()
    {
        using var server = new FakeMcws();
        server.FailExpressionFor.Add(12);
        Assert.False(Client(server).EvaluateExpression(12, "a", out _));
    }

    [Fact]
    public void Pairs_playlist_ids_with_paths()
    {
        using var server = new FakeMcws();
        server.Playlists.Add(new FakePlaylist { Id = 12, Path = "Top Plays\\Today" });
        server.Playlists.Add(new FakePlaylist { Id = 13, Path = "Other" });
        var lists = Client(server).GetPlayLists();
        Assert.Equal(2, lists.Count);
        Assert.Equal(12, lists[0].id);
        Assert.Equal("Top Plays\\Today", lists[0].name);
        Assert.Equal(13, lists[1].id);
        Assert.Equal("Other", lists[1].name);
    }

    [Fact]
    public void Returns_null_when_the_playlist_list_fails()
    {
        using var server = new FakeMcws { PlaylistsListStatus = 500 };
        Assert.Null(Client(server).GetPlayLists());
    }

    [Fact]
    public void Creates_a_playlist_in_overwrite_mode_and_returns_its_id()
    {
        using var server = new FakeMcws();
        Assert.True(Client(server).CreatePlaylist("New List", out var id));
        Assert.Equal(1000, id);
        Assert.Equal("Type=Playlist&Path=New%20List&CreateMode=Overwrite", Assert.Single(server.Requests).RawQuery);
    }

    [Fact]
    public void Clears_a_playlist_by_id()
    {
        using var server = new FakeMcws();
        Assert.True(Client(server).ClearPlaylist(12));
        Assert.Equal("PlaylistType=ID&Playlist=12", Assert.Single(server.Requests).RawQuery);
    }

    [Fact]
    public void Adds_files_to_a_playlist_as_comma_joined_keys()
    {
        using var server = new FakeMcws();
        Assert.True(Client(server).AddPlaylistFiles(12, new List<int> { 1, 2, 3 }));
        Assert.Equal("PlaylistType=ID&Playlist=12&Keys=1,2,3", Assert.Single(server.Requests).RawQuery);
    }

    [Fact]
    public void Sends_nothing_when_adding_no_files()
    {
        using var server = new FakeMcws();
        Assert.True(Client(server).AddPlaylistFiles(12, new List<int>()));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public void Creates_a_field_and_announces_it()
    {
        using var server = new FakeMcws();
        Assert.True(Client(server).CreateField("My Field"));
        Assert.Equal("Name=My%20Field", Assert.Single(server.Requests).RawQuery);
        Assert.Contains("  Creating field 'My Field'", Printed);
    }
}
