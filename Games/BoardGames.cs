using System.Text.Json;

namespace MarvaGames.Games;

/// <summary>Морской бой на поле 10 на 10. Корабли расставляются сами.</summary>
public class Battleship : Game
{
    private const int N = 10;
    private static readonly int[] Sizes = [4, 3, 3, 2, 2, 2, 1, 1, 1, 1];

    private readonly List<int[]>[] _ships = [PlaceShips(), PlaceShips()];
    private readonly HashSet<int>[] _shots = [[], []]; // _shots[p] - куда стрелял игрок p

    private static List<int[]> PlaceShips()
    {
        while (true)
        {
            var ships = new List<int[]>();
            var busy = new HashSet<int>();
            foreach (int size in Sizes)
            {
                for (int attempt = 0; attempt < 200; attempt++)
                {
                    bool across = Random.Shared.Next(2) == 0;
                    int x = Random.Shared.Next(across ? N - size + 1 : N);
                    int y = Random.Shared.Next(across ? N : N - size + 1);
                    var ship = Enumerable.Range(0, size)
                        .Select(i => across ? y * N + x + i : (y + i) * N + x).ToArray();
                    if (ship.Any(busy.Contains)) continue;
                    ships.Add(ship);
                    foreach (int c in ship.Concat(ship.SelectMany(Around))) busy.Add(c);
                    break;
                }
            }
            if (ships.Count == Sizes.Length) return ships;
        }
    }

    private static IEnumerable<int> Around(int cell)
    {
        int x = cell % N, y = cell / N;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if ((dx != 0 || dy != 0) && x + dx is >= 0 and < N && y + dy is >= 0 and < N)
                    yield return (y + dy) * N + x + dx;
    }

    public override string? Move(int player, JsonElement move)
    {
        int cell = Int(move, "cell");
        if (cell is < 0 or >= N * N || _shots[player].Contains(cell)) return "Сюда уже стреляли";
        Shoot(player, cell);
        return null;
    }

    private void Shoot(int player, int cell)
    {
        var shots = _shots[player];
        shots.Add(cell);
        var enemy = _ships[1 - player];
        var ship = enemy.FirstOrDefault(s => s.Contains(cell));
        if (ship is null)
        {
            Turn = 1 - player; // промах, ход переходит
            return;
        }
        // Вокруг потопленного корабля пусто, открываем эти клетки сразу.
        if (ship.All(shots.Contains))
            foreach (int c in ship.SelectMany(Around)) shots.Add(c);
        if (enemy.All(s => s.All(shots.Contains))) Winner = player;
    }

    public override void BotMove(int bot)
    {
        var shots = _shots[bot];
        var free = Enumerable.Range(0, N * N).Where(c => !shots.Contains(c)).ToArray();

        // Если есть раненый корабль, добиваем его.
        var wounded = _ships[1 - bot].FirstOrDefault(s => s.Any(shots.Contains) && !s.All(shots.Contains));
        if (wounded is not null)
        {
            var hits = wounded.Where(shots.Contains).ToArray();
            var targets = free.Where(c => hits.Any(h => NextTo(c, h)));
            if (hits.Length > 1)
            {
                bool across = hits[0] / N == hits[1] / N;
                targets = targets.Where(c => across ? c / N == hits[0] / N : c % N == hits[0] % N);
            }
            free = targets.ToArray();
        }
        Shoot(bot, free[Random.Shared.Next(free.Length)]);
    }

    private static bool NextTo(int a, int b) =>
        Math.Abs(a % N - b % N) + Math.Abs(a / N - b / N) == 1;

    /// <summary>0 - неизвестно, 1 - корабль, 2 - мимо, 3 - ранен, 4 - потоплен.</summary>
    private int[] Field(int owner, bool showShips)
    {
        var field = new int[N * N];
        var shots = _shots[1 - owner];
        foreach (int c in shots) field[c] = 2;
        foreach (var ship in _ships[owner])
        {
            bool sunk = ship.All(shots.Contains);
            foreach (int c in ship)
            {
                if (shots.Contains(c)) field[c] = sunk ? 4 : 3;
                else if (showShips) field[c] = 1;
            }
        }
        return field;
    }

    public override object View(int player) => new
    {
        mine = Field(player, true),
        enemy = Field(1 - player, Winner is not null)
    };
}

/// <summary>
/// Русские шашки. Клетки: 0 пусто, 1 и 2 - шашка игрока 0 и 1, 3 и 4 - дамка.
/// Бить обязательно, дамка ходит на любое расстояние.
/// </summary>
public class Checkers : Game
{
    private const int N = 8;
    private readonly record struct Step(int From, int To, int Eaten);

    private readonly int[] _board = new int[N * N];
    private int _chain = -1;  // шашка, которая обязана бить дальше
    private int _quiet;       // ходы подряд дамками без взятия
    private Step? _last;

    public Checkers()
    {
        for (int c = 0; c < N * N; c++)
            if ((c % N + c / N) % 2 == 1)
                _board[c] = c / N < 3 ? 2 : c / N > 4 ? 1 : 0;
    }

    private static int Owner(int piece) => piece == 0 ? -1 : (piece - 1) % 2;

    private static List<Step> StepsFrom(int[] board, int from)
    {
        var steps = new List<Step>();
        int piece = board[from], me = Owner(piece);
        bool king = piece > 2;
        int forward = me == 0 ? -1 : 1;

        foreach (int dy in new[] { -1, 1 })
            foreach (int dx in new[] { -1, 1 })
            {
                int eaten = -1;
                for (int i = 1; ; i++)
                {
                    int x = from % N + dx * i, y = from / N + dy * i;
                    if (x is < 0 or >= N || y is < 0 or >= N) break;
                    int cell = y * N + x;
                    if (board[cell] != 0)
                    {
                        if (Owner(board[cell]) == me || eaten != -1) break;
                        eaten = cell;
                        continue;
                    }
                    if (eaten != -1) steps.Add(new Step(from, cell, eaten));
                    else if (king || dy == forward) steps.Add(new Step(from, cell, -1));
                    if (!king) break;
                }
            }
        return steps;
    }

    private static List<Step> AllSteps(int[] board, int player, int chain)
    {
        var all = new List<Step>();
        for (int c = 0; c < N * N; c++)
            if (chain == -1 ? Owner(board[c]) == player : c == chain)
                all.AddRange(StepsFrom(board, c));
        var eating = all.Where(s => s.Eaten != -1).ToList();
        return eating.Count > 0 ? eating : all;
    }

    /// <summary>Делает шаг и возвращает шашку, которая должна бить дальше, или -1.</summary>
    private static int Apply(int[] board, Step s)
    {
        int piece = board[s.From];
        board[s.From] = 0;
        if (s.Eaten != -1) board[s.Eaten] = 0;
        if (piece == 1 && s.To / N == 0) piece = 3;
        if (piece == 2 && s.To / N == N - 1) piece = 4;
        board[s.To] = piece;
        return s.Eaten != -1 && StepsFrom(board, s.To).Any(n => n.Eaten != -1) ? s.To : -1;
    }

    public override string? Move(int player, JsonElement move)
    {
        int from = Int(move, "from"), to = Int(move, "to");
        foreach (var step in AllSteps(_board, player, _chain))
            if (step.From == from && step.To == to)
            {
                Play(player, step);
                return null;
            }
        return "Так ходить нельзя";
    }

    private void Play(int player, Step step)
    {
        bool quiet = step.Eaten == -1 && _board[step.From] > 2;
        _chain = Apply(_board, step);
        _last = step;
        _quiet = quiet ? _quiet + 1 : 0;
        if (_chain == -1) Turn = 1 - player;

        if (AllSteps(_board, Turn, _chain).Count == 0) Winner = 1 - Turn;
        else if (_quiet >= 30) Winner = Draw;
    }

    public override void BotMove(int bot)
    {
        int best = int.MinValue;
        var choices = new List<Step>();
        foreach (var step in AllSteps(_board, bot, _chain))
        {
            var copy = (int[])_board.Clone();
            int chain = Apply(copy, step);
            int score = chain != -1 ? Search(copy, bot, chain, 4) : -Search(copy, 1 - bot, -1, 4);
            if (score > best) { best = score; choices.Clear(); }
            if (score == best) choices.Add(step);
        }
        Play(bot, choices[Random.Shared.Next(choices.Count)]);
    }

    private static int Search(int[] board, int player, int chain, int depth)
    {
        if (depth <= 0) return Evaluate(board, player);
        var steps = AllSteps(board, player, chain);
        if (steps.Count == 0) return -10000 - depth;
        int best = int.MinValue;
        foreach (var step in steps)
        {
            var copy = (int[])board.Clone();
            int next = Apply(copy, step);
            int score = next != -1 ? Search(copy, player, next, depth - 1) : -Search(copy, 1 - player, -1, depth - 1);
            best = Math.Max(best, score);
        }
        return best;
    }

    private static int Evaluate(int[] board, int player)
    {
        int score = 0;
        for (int c = 0; c < board.Length; c++)
        {
            if (board[c] == 0) continue;
            int row = c / N;
            int value = board[c] > 2 ? 350 : 100 + (Owner(board[c]) == 0 ? N - 1 - row : row) * 3;
            score += Owner(board[c]) == player ? value : -value;
        }
        return score;
    }

    public override object View(int player) => new
    {
        board = _board,
        moves = NeedsMove(player)
            ? AllSteps(_board, player, _chain).Select(s => new[] { s.From, s.To }).ToArray()
            : [],
        last = _last is { } l ? new[] { l.From, l.To } : null
    };
}
