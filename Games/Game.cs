using System.Text.Json;

namespace MarvaGames.Games;

/// <summary>
/// Общая основа всех игр на двоих. Игроки имеют номера 0 и 1.
/// Чтобы добавить новую игру: создай класс-наследник и впиши его в Create().
/// </summary>
public abstract class Game
{
    public const int Draw = 2;

    /// <summary>Чей сейчас ход (0 или 1).</summary>
    public int Turn { get; set; }

    /// <summary>null - игра идёт, 0 или 1 - номер победителя, 2 - ничья.</summary>
    public int? Winner { get; protected set; }

    /// <summary>Как часто обновлять игру в миллисекундах. 0 - игра пошаговая.</summary>
    public virtual int TickMs => 0;

    /// <summary>Ход игрока. Возвращает текст ошибки или null, если всё хорошо.</summary>
    public abstract string? Move(int player, JsonElement move);

    /// <summary>Что видит игрок. Чужие секреты сюда класть нельзя.</summary>
    public abstract object View(int player);

    /// <summary>Нужен ли сейчас ход от этого игрока.</summary>
    public virtual bool NeedsMove(int player) => Winner is null && Turn == player;

    /// <summary>Ход компьютера.</summary>
    public virtual void BotMove(int bot) { }

    /// <summary>Один шаг игры в реальном времени.</summary>
    public virtual void Tick(int? bot) { }

    public static Game? Create(string? name) => name switch
    {
        "xo" => new TicTacToe(),
        "rps" => new RockPaperScissors(),
        "connect4" => new ConnectFour(),
        "battleship" => new Battleship(),
        "checkers" => new Checkers(),
        "memory" => new Memory(),
        "hangman" => new Hangman(),
        "typing" => new TypingRace(),
        "snake" => new SnakeDuel(),
        "pong" => new Pong(),
        _ => null
    };

    /// <summary>В эти игры умеет играть компьютер.</summary>
    public static bool HasBot(string? name) =>
        name is "xo" or "rps" or "connect4" or "battleship" or "checkers" or "pong";

    protected static int Int(JsonElement move, string name) =>
        move.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : -1;

    protected static string Str(JsonElement move, string name) =>
        move.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
