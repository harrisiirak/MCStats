using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace ZStats.Tests.Support;

public sealed record RecordedRequest(string Path, string RawQuery, IReadOnlyDictionary<string, string> Query, string Authorization);

public sealed class FakeFile
{
    public int Key;
    public string Name = "";
    public long Imported = 1600000000;
    public int NumberPlays;
    public List<KeyValuePair<string, string>> Fields = new();

    public string? Get(string field)
    {
        foreach (var pair in Fields)
            if (string.Equals(pair.Key, field, StringComparison.OrdinalIgnoreCase))
                return pair.Value;
        return null;
    }

    public void Set(string field, string value)
    {
        for (var i = 0; i < Fields.Count; i++)
        {
            if (string.Equals(Fields[i].Key, field, StringComparison.OrdinalIgnoreCase))
            {
                Fields[i] = new KeyValuePair<string, string>(Fields[i].Key, value);
                return;
            }
        }
        Fields.Add(new KeyValuePair<string, string>(field, value));
    }
}

public sealed class FakePlaylist
{
    public int Id;
    public string Path = "";
}

public sealed class FakeMcws : IDisposable
{
    const string Prefix = "/MCWS/v1/";
    const string Failure = "<Response Status=\"Failure\"/>";

    const int BindAttempts = 10;

    readonly HttpListener listener;
    readonly object gate = new();
    readonly List<RecordedRequest> requests = new();
    readonly Dictionary<int, byte[]> searchBodies = new();
    int searchCalls;

    public FakeMcws()
    {
        // The port is chosen first and bound afterwards, so another process can take it in between: retry with a new port.
        for (var attempt = 1; ; attempt++)
        {
            var port = FreePort();
            try
            {
                listener = Bind(port);
                Port = port;
                break;
            }
            catch (HttpListenerException) when (attempt < BindAttempts) { }
        }
        new Thread(Serve) { IsBackground = true }.Start();
    }

    public FakeMcws(int port)
    {
        listener = Bind(port);
        Port = port;
        new Thread(Serve) { IsBackground = true }.Start();
    }

    static HttpListener Bind(int port)
    {
        var attempt = new HttpListener();
        try
        {
            attempt.Prefixes.Add($"http://127.0.0.1:{port}/");
            attempt.Start();
            return attempt;
        }
        catch
        {
            attempt.Close();
            throw;
        }
    }

    public int Port { get; }
    public string Server => $"127.0.0.1:{Port}";

    public string ProgramName = "JRiver Media Center", ProgramVersion = "33.0.20", Platform = "Linux", FriendlyName = "TestServer";
    public bool OmitProgramVersion;
    public int AliveStatus = 200, AuthStatus = 200, SearchStatus = 200, FieldsStatus = 200, PlaylistsListStatus = 200;
    public bool ReadOnly, FailCreateField, FailCreatePlaylist;
    public string ExpressionValue = "ok";
    public List<string> Fields = new() { "Name", "Date Imported", "Number Plays", "Play History", "Play Stats" };
    public List<FakeFile> Files = new();
    public List<FakePlaylist> Playlists = new();
    public int NextPlaylistId = 1000;
    public HashSet<int> FailSetInfoFor = new(), NoChangesFor = new(), FailExpressionFor = new(), FailAddFilesFor = new();

    public void SetSearchBody(int call, string text) => SetSearchBody(call, Encoding.UTF8.GetBytes(text));

    public void SetSearchBody(int call, byte[] bytes)
    {
        lock (gate) searchBodies[call] = bytes;
    }

    public IReadOnlyList<RecordedRequest> Requests
    {
        get { lock (gate) return requests.ToList(); }
    }

    public IReadOnlyList<RecordedRequest> Sent(string path) => Requests.Where(r => r.Path == path).ToList();

    public string? Written(int key, string field)
    {
        var last = Sent("File/SetInfo").LastOrDefault(r =>
            r.Query.GetValueOrDefault("File") == key.ToString()
            && string.Equals(r.Query.GetValueOrDefault("Field"), field, StringComparison.OrdinalIgnoreCase));
        return last?.Query.GetValueOrDefault("Value");
    }

    public void Dispose()
    {
        try { listener.Close(); } catch (ObjectDisposedException) { }
    }

    static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    void Serve()
    {
        while (true)
        {
            HttpListenerContext context;
            try { context = listener.GetContext(); }
            catch (Exception)
            {
                if (!listener.IsListening) return;
                continue;
            }

            try { Handle(context); }
            catch (Exception)
            {
                try { context.Response.Abort(); }
                catch (Exception) { }
            }
        }
    }

    void Handle(HttpListenerContext context)
    {
        var raw = context.Request.RawUrl ?? "";
        var split = raw.IndexOf('?');
        var rawPath = split < 0 ? raw : raw[..split];
        var rawQuery = split < 0 ? "" : raw[(split + 1)..];
        var path = rawPath.StartsWith(Prefix) ? rawPath[Prefix.Length..] : rawPath;

        var query = new Dictionary<string, string>();
        foreach (var part in rawQuery.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = part.IndexOf('=');
            var name = Uri.UnescapeDataString(eq < 0 ? part : part[..eq]);
            query[name] = eq < 0 ? "" : Uri.UnescapeDataString(part[(eq + 1)..]);
        }

        var authorization = context.Request.Headers["Authorization"] ?? "";
        int searchCall;
        lock (gate)
        {
            requests.Add(new RecordedRequest(path, rawQuery, query, authorization));
            searchCall = path == "Files/Search" ? searchCalls++ : -1;
        }

        var (status, body) = Respond(path, query, searchCall);
        var bytes = body ?? Array.Empty<byte>();
        context.Response.StatusCode = status;
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes, 0, bytes.Length);
        context.Response.Close();
    }

    (int, byte[]?) Respond(string path, Dictionary<string, string> query, int searchCall)
    {
        switch (path)
        {
            case "Alive":
            {
                var xml = $"<Response Status=\"OK\"><Item Name=\"ProgramName\">{ProgramName}</Item>"
                    + (OmitProgramVersion ? "" : $"<Item Name=\"ProgramVersion\">{ProgramVersion}</Item>")
                    + $"<Item Name=\"FriendlyName\">{FriendlyName}</Item><Item Name=\"Platform\">{Platform}</Item></Response>";
                return (AliveStatus, Bytes(xml));
            }
            case "Authenticate":
                return (AuthStatus, Bytes($"<Response Status=\"OK\"><Item Name=\"Token\">t</Item><Item Name=\"ReadOnly\">{(ReadOnly ? 1 : 0)}</Item></Response>"));
            case "Files/Search":
            {
                lock (gate)
                    if (searchBodies.TryGetValue(searchCall, out var raw)) return (SearchStatus, raw);
                return (SearchStatus, Bytes(SearchJson(query.GetValueOrDefault("Fields") ?? "")));
            }
            case "Library/Fields":
                return (FieldsStatus, Bytes("<Response Status=\"OK\"><Fields>"
                    + string.Concat(Fields.Select(f => $"<Field Name=\"{f}\" DataType=\"String\"/>"))
                    + "</Fields></Response>"));
            case "Library/CreateField":
                if (FailCreateField) return Fail();
                Fields.Add(query.GetValueOrDefault("Name") ?? "");
                return Ok("<Response Status=\"OK\"/>");
            case "File/SetInfo":
            {
                var key = KeyOf(query);
                if (FailSetInfoFor.Contains(key)) return Fail();
                if (NoChangesFor.Contains(key)) return (500, Encoding.UTF8.GetBytes("<Response Status=\"Failure\" Information=\"No changes.\"/>"));
                var file = Files.FirstOrDefault(f => f.Key == key);
                file?.Set(query.GetValueOrDefault("Field") ?? "", query.GetValueOrDefault("Value") ?? "");
                return Ok("<Response Status=\"OK\"/>");
            }
            case "File/GetFilledTemplate":
                if (FailExpressionFor.Contains(KeyOf(query))) return Fail();
                return Ok($"<Response Status=\"OK\"><Item Name=\"Value\">{Uri.EscapeDataString(ExpressionValue)}</Item></Response>");
            case "Playlists/List":
                return (PlaylistsListStatus, Bytes("<Response Status=\"OK\">"
                    + string.Concat(Playlists.Select(p => $"<Item><Field Name=\"ID\">{p.Id}</Field><Field Name=\"Name\">x</Field><Field Name=\"Path\">{p.Path}</Field><Field Name=\"Type\">Playlist</Field></Item>"))
                    + "</Response>"));
            case "Playlists/Add":
            {
                if (FailCreatePlaylist) return Fail();
                var id = NextPlaylistId++;
                Playlists.Add(new FakePlaylist { Id = id, Path = query.GetValueOrDefault("Path") ?? "" });
                return Ok($"<Response Status=\"OK\"><Item Name=\"PlaylistID\">{id}</Item></Response>");
            }
            case "Playlist/Clear":
                return Ok("<Response Status=\"OK\"/>");
            case "Playlist/AddFiles":
            {
                var ok = int.TryParse(query.GetValueOrDefault("Playlist"), out var id);
                if (ok && FailAddFilesFor.Contains(id)) return Fail();
                return Ok("<Response Status=\"OK\"/>");
            }
            default:
                return (404, null);
        }
    }

    string SearchJson(string requestedFields)
    {
        var wanted = requestedFields.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var objects = Files.Select(file =>
        {
            var json = new StringBuilder();
            json.Append($"{{\"Key\":{file.Key},\"Name\":{JsonSerializer.Serialize(file.Name)},\"Date Imported\":{file.Imported}");
            if (file.NumberPlays != 0) json.Append($",\"Number Plays\":{file.NumberPlays}");
            foreach (var (name, value) in file.Fields)
                if (value != null && wanted.Any(w => string.Equals(w, name, StringComparison.OrdinalIgnoreCase)))
                    json.Append($",{JsonSerializer.Serialize(name)}:{JsonSerializer.Serialize(value)}");
            json.Append('}');
            return json.ToString();
        });
        return "[" + string.Join(",", objects) + "]";
    }

    static int KeyOf(Dictionary<string, string> query)
        => int.TryParse(query.GetValueOrDefault("File"), out var key) ? key : -1;

    static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    static (int, byte[]?) Ok(string xml) => (200, Bytes(xml));

    static (int, byte[]?) Fail() => (500, Encoding.UTF8.GetBytes(Failure));
}
