namespace ZStats.Tests.Unit;

public class McwsHostUrlTests : InProcessTest
{
    static string UrlFor(string server) => new MCWS(server, "u", "p").hostURL;

    [Fact]
    public void Replaces_localhost_with_the_loopback_address_and_adds_the_default_port()
        => Assert.Equal("http://127.0.0.1:52199/MCWS/v1/", UrlFor("LocalHost"));

    [Fact]
    public void Adds_the_default_port_to_a_bare_host()
        => Assert.Equal("http://myhost:52199/MCWS/v1/", UrlFor("myhost"));

    [Fact]
    public void Keeps_a_given_port()
        => Assert.Equal("http://myhost:1234/MCWS/v1/", UrlFor("myhost:1234"));

    [Fact]
    public void Adds_no_default_port_when_a_scheme_is_given()
        => Assert.Equal("http://myhost/MCWS/v1/", UrlFor("http://MyHost"));

    [Fact]
    public void Drops_a_trailing_slash_before_appending_the_path()
        => Assert.Equal("https://myhost:1/MCWS/v1/", UrlFor("https://myhost:1/"));

    [Fact]
    public void Adds_no_default_port_to_a_bare_host_with_a_trailing_slash()
        => Assert.Equal("http://myhost/MCWS/v1/", UrlFor("myhost/"));
}
