using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;
using MarvaGames.Games;

namespace MarvaGames;

/// <summary>Игрок в комнате. Out - очередь сообщений, которые уйдут в его браузер.</summary>
public class Player(string id, string nick)
{
    public string Id { get; } = id;
    public string Nick { get; set; } = nick;
    public ChannelWriter<string>? Out { get; set; }
}

/// <summary>Комната: два игрока (или игрок и компьютер), игра, счёт и чат.</summary>
public class Room
{
    private const int Bot = 1;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Lock _lock = new();
    private readonly Player?[] _players = new Player?[2];
    private readonly int[] _score = [0, 0];
    private readonly bool _withBot;
    private Game _game;
    private int _starter;
    private int _round;
    private bool _botThinking;
    private bool _ticking;

    public string Code { get; }
    public string GameName { get; }
    public DateTime LastActive { get; private set; } = DateTime.UtcNow;

    public Room(string code, string gameName, bool withBot)
    {
        Code = code;
        GameName = gameName;
        _withBot = withBot;
        _game = Game.Create(gameName)!;
    }

    public bool IsEmpty { get { lock (_lock) return _players.All(p => p?.Out is null); } }

    private bool Started => _players[0] is not null && (_withBot || _players[1] is not null);
    private bool AllOnline => _players[0]?.Out is not null && (_withBot || _players[1]?.Out is not null);

    /// <summary>Сажает игрока в комнату. Возвращает его номер или -1, если мест нет.</summary>
    public int Join(string id, string nick, ChannelWriter<string> output)
    {
        lock (_lock)
        {
            int seat = Array.FindIndex(_players, p => p?.Id == id); // вернулся после обрыва связи
            if (seat < 0) seat = _players[0] is null ? 0 : _players[1] is null && !_withBot ? 1 : -1;
            if (seat < 0) return -1;

            var player = _players[seat] ??= new Player(id, nick);
            player.Nick = nick;
            player.Out?.TryComplete();
            player.Out = output;
            LastActive = DateTime.UtcNow;
            Update();
            return seat;
        }
    }

    public void Leave(int seat, ChannelWriter<string> output)
    {
        lock (_lock)
        {
            if (_players[seat]?.Out != output) return; // игрок уже переподключился
            _players[seat]!.Out = null;
            LastActive = DateTime.UtcNow;
            SendState();
        }
    }

    public void Receive(int seat, JsonElement message)
    {
        if (message.ValueKind != JsonValueKind.Object ||
            !message.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String) return;
        lock (_lock)
        {
            LastActive = DateTime.UtcNow;
            switch (type.GetString())
            {
                case "move": Move(seat, message); break;
                case "chat": Chat(seat, message); break;
                case "again": Again(); break;
            }
        }
    }

    private void Move(int seat, JsonElement message)
    {
        if (!Started || _game.Winner is not null) return;
        if (!_game.NeedsMove(seat)) { SendError(seat, "Сейчас не твой ход"); return; }

        string? error = _game.Move(seat, message);
        if (error is not null) SendError(seat, error);
        else if (_game.TickMs == 0) AfterMove();
    }

    private void AfterMove()
    {
        if (_game.Winner is 0 or 1) _score[_game.Winner.Value]++;
        Update();
    }

    private void Again()
    {
        if (_game.Winner is null) return;
        _round++;
        _starter = 1 - _starter; // начинают по очереди
        _game = Game.Create(GameName)!;
        _game.Turn = _starter;
        Update();
    }

    private void Chat(int seat, JsonElement message)
    {
        if (!message.TryGetProperty("text", out var t) || t.ValueKind != JsonValueKind.String) return;
        string text = t.GetString()!.Trim();
        if (text == "") return;
        if (text.Length > 200) text = text[..200];
        string json = JsonSerializer.Serialize(new { type = "chat", from = seat, nick = _players[seat]!.Nick, text }, Json);
        foreach (var p in _players) p?.Out?.TryWrite(json);
    }

    /// <summary>Рассылает состояние и запускает компьютер или таймер, если они нужны.</summary>
    private void Update()
    {
        SendState();
        if (!Started || _game.Winner is not null) return;

        if (_game.TickMs > 0)
        {
            if (!_ticking) { _ticking = true; _ = TickLoop(); }
        }
        else if (_withBot && !_botThinking && _game.NeedsMove(Bot))
        {
            _botThinking = true;
            _ = BotTurn();
        }
    }

    private async Task BotTurn()
    {
        await Task.Delay(600);
        lock (_lock)
        {
            _botThinking = false;
            if (!_game.NeedsMove(Bot)) return;
            _game.BotMove(Bot);
            AfterMove();
        }
    }

    private async Task TickLoop()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(_game.TickMs));
        while (await timer.WaitForNextTickAsync())
        {
            lock (_lock)
            {
                if (_game.Winner is not null || IsEmpty) { _ticking = false; return; }
                if (!AllOnline) continue; // у кого-то пропала связь - пауза
                _game.Tick(_withBot ? Bot : null);
                if (_game.Winner is 0 or 1) _score[_game.Winner.Value]++;
                SendState();
            }
        }
    }

    private void SendState()
    {
        for (int seat = 0; seat < 2; seat++)
        {
            if (_players[seat]?.Out is not { } output) continue;
            output.TryWrite(JsonSerializer.Serialize(new
            {
                type = "state",
                game = GameName,
                code = Code,
                bot = _withBot,
                you = seat,
                names = new[] { _players[0]?.Nick, _withBot ? "Компьютер" : _players[1]?.Nick },
                online = new[] { _players[0]?.Out is not null, _withBot || _players[1]?.Out is not null },
                score = _score,
                started = Started,
                round = _round,
                turn = _game.Turn,
                myMove = Started && _game.NeedsMove(seat),
                winner = _game.Winner,
                view = _game.View(seat)
            }, Json));
        }
    }

    private void SendError(int seat, string text) =>
        _players[seat]?.Out?.TryWrite(JsonSerializer.Serialize(new { type = "error", text }, Json));
}

/// <summary>Все открытые комнаты. Они живут в памяти и пропадают при перезапуске сервера.</summary>
public class Rooms
{
    private const int MaxRooms = 2000;
    private const string Letters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789"; // без похожих символов
    private readonly ConcurrentDictionary<string, Room> _rooms = new();

    public Room? Find(string code) =>
        _rooms.TryGetValue(code.ToUpperInvariant(), out var room) ? room : null;

    public Room? Create(string game, bool withBot)
    {
        Clean();
        if (_rooms.Count >= MaxRooms) return null;
        while (true)
        {
            var room = new Room(RandomNumberGenerator.GetString(Letters, 6), game, withBot);
            if (_rooms.TryAdd(room.Code, room)) return room;
        }
    }

    /// <summary>Удаляет комнаты, в которых 15 минут никого нет.</summary>
    private void Clean()
    {
        foreach (var (code, room) in _rooms)
            if (room.IsEmpty && DateTime.UtcNow - room.LastActive > TimeSpan.FromMinutes(15))
                _rooms.TryRemove(code, out _);
    }
}
