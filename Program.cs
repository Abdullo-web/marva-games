using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using MarvaGames;
using MarvaGames.Games;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 10_000);
builder.Services.AddSingleton<Rooms>();
builder.Services.AddSingleton<Scores>();

var app = builder.Build();
app.UseDefaultFiles();   // адрес "/" открывает wwwroot/index.html
app.UseStaticFiles();
app.UseWebSockets(new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(15),
    KeepAliveTimeout = TimeSpan.FromSeconds(15)
});

// Рекорды
app.MapGet("/api/scores/{game}", (string game, Scores scores) =>
    scores.Top(game) is { } top ? Results.Ok(top) : Results.NotFound());

app.MapPost("/api/scores", (NewScore s, Scores scores) =>
    scores.Add(s.Game ?? "", CleanNick(s.Nick), s.Value) is { } top ? Results.Ok(top) : Results.BadRequest());

// Игра против компьютера или друга
app.Map("/ws", async (HttpContext http, Rooms rooms) =>
{
    if (!http.WebSockets.IsWebSocketRequest) return Results.BadRequest();

    var query = http.Request.Query;
    string id = query["id"].ToString(), code = query["room"].ToString(), game = query["game"].ToString();
    bool withBot = query["mode"] == "bot";
    if (id.Length is < 16 or > 64) return Results.BadRequest();

    using var socket = await http.WebSockets.AcceptWebSocketAsync();

    string? problem = null;
    Room? room = null;
    if (code != "")
    {
        room = rooms.Find(code);
        if (room is null) problem = "Такой комнаты нет или она уже закрылась";
    }
    else if (Game.Create(game) is null || (withBot && !Game.HasBot(game))) problem = "Такой игры нет";
    else
    {
        room = rooms.Create(game, withBot);
        if (room is null) problem = "Сервер переполнен, попробуй позже";
    }

    // Если браузер не успевает читать, старые сообщения отбрасываются.
    var output = Channel.CreateBounded<string>(new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropOldest });
    int seat = room?.Join(id, CleanNick(query["nick"]), output.Writer) ?? -1;
    if (room is not null && seat < 0) problem = "В этой комнате уже два игрока";

    if (problem is not null)
    {
        await Send(socket, JsonSerializer.Serialize(new { type = "fatal", text = problem }));
        await Close(socket);
        return Results.Empty;
    }

    var sending = SendAll(socket, output.Reader);
    try { await ReceiveAll(socket, room!, seat); }
    finally
    {
        room!.Leave(seat, output.Writer);
        output.Writer.TryComplete();
        await sending;
    }
    return Results.Empty;
});

app.Run();

static string CleanNick(string? nick)
{
    string clean = new((nick ?? "").Where(c => !char.IsControl(c)).Take(16).ToArray());
    clean = clean.Trim();
    return clean == "" ? "Игрок" : clean;
}

static Task Send(WebSocket socket, string text) =>
    socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);

static async Task Close(WebSocket socket)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
    try { await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token); }
    catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException) { }
}

static async Task SendAll(WebSocket socket, ChannelReader<string> messages)
{
    try
    {
        await foreach (string text in messages.ReadAllAsync()) await Send(socket, text);
    }
    catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
    {
        return; // связь оборвалась
    }
    await Close(socket);
}

static async Task ReceiveAll(WebSocket socket, Room room, int seat)
{
    var buffer = new byte[4096];
    int length = 0;
    try
    {
        while (true)
        {
            var part = await socket.ReceiveAsync(buffer.AsMemory(length), CancellationToken.None);
            if (part.MessageType == WebSocketMessageType.Close) return;
            length += part.Count;
            if (!part.EndOfMessage)
            {
                if (length == buffer.Length) return; // слишком длинное сообщение
                continue;
            }
            try
            {
                using var json = JsonDocument.Parse(buffer.AsMemory(0, length));
                room.Receive(seat, json.RootElement);
            }
            catch (JsonException) { } // пришёл мусор, пропускаем
            length = 0;
        }
    }
    catch (Exception e) when (e is WebSocketException or OperationCanceledException) { }
}
