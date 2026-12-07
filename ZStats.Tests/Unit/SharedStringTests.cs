using System.Text.Json;

namespace ZStats.Tests.Unit;

public class SharedStringTests : InProcessTest
{
    const string SharedAlbum = "[{\"Key\":1,\"Album\":\"shared value\"},{\"Key\":2,\"Album\":\"shared value\"}]";

    static MCFile[] Read(string json, JsonSerializerOptions options) => JsonSerializer.Deserialize<MCFile[]>(json, options)!;

    [Fact]
    public void Shares_one_instance_for_equal_string_values_within_a_read()
    {
        var files = Read(SharedAlbum, MCFileConverter.CreateOptions());
        Assert.Equal("shared value", files[0].getProperty("Album"));
        Assert.Same(files[0].ExtensionData!["Album"], files[1].ExtensionData!["Album"]);
    }

    [Fact]
    public void Shares_one_instance_for_equal_number_texts_within_a_read()
    {
        var files = Read("[{\"Key\":1,\"n\":12.50},{\"Key\":2,\"n\":12.50}]", MCFileConverter.CreateOptions());
        Assert.Equal("12.50", files[0].getProperty("n"));
        Assert.Equal("12.50", files[1].getProperty("n"));
        Assert.Same(files[0].ExtensionData!["n"], files[1].ExtensionData!["n"]);
    }

    [Fact]
    public void Shares_one_key_instance_for_an_equal_field_name_within_a_read()
    {
        var files = Read("[{\"Key\":1,\"Album\":\"x\"},{\"Key\":2,\"Album\":\"y\"}]", MCFileConverter.CreateOptions());
        Assert.Same(files[0].ExtensionData!.Keys.Single(), files[1].ExtensionData!.Keys.Single());
    }

    [Fact]
    public void Keeps_each_files_own_spelling_of_a_field_name()
    {
        var files = Read("[{\"Key\":1,\"Album\":\"x\"},{\"Key\":2,\"album\":\"y\"}]", MCFileConverter.CreateOptions());
        Assert.Equal("Album", files[0].ExtensionData!.Keys.Single());
        Assert.Equal("album", files[1].ExtensionData!.Keys.Single());
    }

    [Fact]
    public void Keeps_the_first_spelling_and_the_last_value_after_another_file_used_the_other_spelling()
    {
        var files = Read("[{\"Key\":1,\"Album\":\"x\"},{\"Key\":2,\"album\":\"a\",\"Album\":\"b\"}]", MCFileConverter.CreateOptions());
        Assert.Equal("album", files[1].ExtensionData!.Keys.Single());
        Assert.Equal("b", files[1].getProperty("Album"));
    }

    [Fact]
    public void Keeps_a_null_value_as_a_null_reference_with_shared_strings()
    {
        var files = Read("[{\"Key\":1,\"z\":null},{\"Key\":2,\"z\":null}]", MCFileConverter.CreateOptions());
        Assert.Null(files[0].ExtensionData!["z"]);
        Assert.Null(files[1].ExtensionData!["z"]);
        Assert.Equal("", files[0].getProperty("z"));
        Assert.Equal("", files[1].getProperty("z"));
    }

    [Fact]
    public void Keeps_an_unpaired_surrogate_value_unread_until_used_with_shared_strings()
    {
        var files = Read("[{\"Key\":1,\"Album\":\"a\\uD800b\"},{\"Key\":2,\"Album\":\"a\\uD800b\"}]", MCFileConverter.CreateOptions());
        Assert.Throws<InvalidOperationException>(() => files[0].getProperty("Album"));
        Assert.Throws<InvalidOperationException>(() => files[1].getProperty("Album"));
    }

    [Fact]
    public void Does_not_share_values_between_two_reads()
    {
        var first = Read(SharedAlbum, MCFileConverter.CreateOptions());
        var second = Read(SharedAlbum, MCFileConverter.CreateOptions());
        Assert.Equal("shared value", first[0].getProperty("Album"));
        Assert.Equal("shared value", second[0].getProperty("Album"));
        Assert.NotSame(first[0].ExtensionData!["Album"], second[0].ExtensionData!["Album"]);
    }

    [Fact]
    public void Does_not_share_values_through_the_static_options()
    {
        var files = Read(SharedAlbum, MCFileConverter.Options);
        Assert.Equal("shared value", files[0].getProperty("Album"));
        Assert.NotSame(files[0].ExtensionData!["Album"], files[1].ExtensionData!["Album"]);
    }
}
