using System.Text.Json;

namespace MarvaGames;

public record Score(string Nick, int Value);
public record NewScore(string? Game, string? Nick, int Value);

/// <summary>Таблицы рекордов, по 10 лучших в каждой игре. Хранятся в файле data/scores.json.</summary>
public class Scores
{
    /// <summary>true - чем меньше, тем лучше (время или число ходов).</summary>
    private static readonly Dictionary<string, bool> LessIsBetter = new()
    {
        ["snake"] = false,
        ["2048"] = false,
        ["tetris"] = false,
        ["typing"] = false,
        ["mines"] = true,
        ["memory"] = true
    };

    private readonly Lock _lock = new();
    private readonly string _file;
    private readonly Dictionary<string, List<Score>> _tables = [];

    public Scores(IWebHostEnvironment env)
    {
        string folder = Path.Combine(env.ContentRootPath, "data");
        Directory.CreateDirectory(folder);
        _file = Path.Combine(folder, "scores.json");
        if (File.Exists(_file))
            _tables = JsonSerializer.Deserialize<Dictionary<string, List<Score>>>(File.ReadAllText(_file)) ?? [];
    }

    public Score[]? Top(string game)
    {
        if (!LessIsBetter.ContainsKey(game)) return null;
        lock (_lock) return _tables.TryGetValue(game, out var list) ? list.ToArray() : [];
    }

    public Score[]? Add(string game, string nick, int value)
    {
        if (!LessIsBetter.TryGetValue(game, out bool less) || value is <= 0 or > 10_000_000) return null;
        lock (_lock)
        {
            var old = _tables.GetValueOrDefault(game) ?? [];
            // У каждого ника остаётся только лучший результат.
            var all = old.Append(new Score(nick, value));
            var best = (less ? all.OrderBy(s => s.Value) : all.OrderByDescending(s => s.Value))
                .DistinctBy(s => s.Nick).Take(10).ToList();
            if (!best.SequenceEqual(old))
            {
                _tables[game] = best;
                // Сначала пишем во временный файл, чтобы не испортить рекорды при сбое.
                File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(_tables));
                File.Move(_file + ".tmp", _file, true);
            }
            return best.ToArray();
        }
    }
}
