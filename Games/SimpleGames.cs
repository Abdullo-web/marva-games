using System.Text.Json;

namespace MarvaGames.Games;

/// <summary>Крестики-нолики. Клетки: -1 пусто, 0 и 1 - номер игрока.</summary>
public class TicTacToe : Game
{
    private static readonly int[][] Lines =
    [
        [0, 1, 2], [3, 4, 5], [6, 7, 8],
        [0, 3, 6], [1, 4, 7], [2, 5, 8],
        [0, 4, 8], [2, 4, 6]
    ];

    private readonly int[] _board = Enumerable.Repeat(-1, 9).ToArray();

    public override string? Move(int player, JsonElement move)
    {
        int cell = Int(move, "cell");
        if (cell is < 0 or > 8 || _board[cell] != -1) return "Сюда нельзя";
        Put(player, cell);
        return null;
    }

    private void Put(int player, int cell)
    {
        _board[cell] = player;
        if (HasLine(player)) Winner = player;
        else if (!_board.Contains(-1)) Winner = Draw;
        else Turn = 1 - player;
    }

    private bool HasLine(int player) => Lines.Any(line => line.All(c => _board[c] == player));

    public override void BotMove(int bot)
    {
        var free = Enumerable.Range(0, 9).Where(c => _board[c] == -1).ToArray();

        // Иногда компьютер ошибается, иначе его невозможно победить.
        if (Random.Shared.Next(100) < 20)
        {
            Put(bot, free[Random.Shared.Next(free.Length)]);
            return;
        }

        int best = int.MinValue, bestCell = free[0];
        foreach (int cell in free)
        {
            _board[cell] = bot;
            int score = -Search(1 - bot, 1);
            _board[cell] = -1;
            if (score > best) (best, bestCell) = (score, cell);
        }
        Put(bot, bestCell);
    }

    /// <summary>Перебирает все продолжения и оценивает позицию для игрока.</summary>
    private int Search(int player, int depth)
    {
        if (HasLine(1 - player)) return depth - 10;
        if (!_board.Contains(-1)) return 0;
        int best = int.MinValue;
        for (int cell = 0; cell < 9; cell++)
        {
            if (_board[cell] != -1) continue;
            _board[cell] = player;
            best = Math.Max(best, -Search(1 - player, depth + 1));
            _board[cell] = -1;
        }
        return best;
    }

    public override object View(int player) => new
    {
        board = _board,
        line = Lines.FirstOrDefault(l => _board[l[0]] != -1 && l.All(c => _board[c] == _board[l[0]]))
    };
}

/// <summary>Камень (0), ножницы (1), бумага (2). Игра до трёх побед.</summary>
public class RockPaperScissors : Game
{
    private readonly int[] _choice = [-1, -1];
    private readonly int[] _points = [0, 0];
    private int[]? _last;

    public override bool NeedsMove(int player) => Winner is null && _choice[player] == -1;

    public override string? Move(int player, JsonElement move)
    {
        int pick = Int(move, "pick");
        if (pick is < 0 or > 2) return "Выбери камень, ножницы или бумагу";
        Choose(player, pick);
        return null;
    }

    public override void BotMove(int bot) => Choose(bot, Random.Shared.Next(3));

    private void Choose(int player, int pick)
    {
        _choice[player] = pick;
        if (_choice.Contains(-1)) return;

        // Камень бьёт ножницы, ножницы бьют бумагу, бумага бьёт камень.
        int a = _choice[0], b = _choice[1];
        if (a != b) _points[(a + 1) % 3 == b ? 0 : 1]++;
        _last = [a, b];
        _choice[0] = _choice[1] = -1;

        if (_points[0] == 3) Winner = 0;
        if (_points[1] == 3) Winner = 1;
    }

    public override object View(int player) => new
    {
        points = _points,
        last = _last,
        mine = _choice[player],
        ready = _choice[1 - player] != -1
    };
}

/// <summary>Четыре в ряд: 7 столбцов, 6 строк.</summary>
public class ConnectFour : Game
{
    private const int W = 7, H = 6;
    private static readonly int[][] Fours = BuildFours();
    private static readonly int[] ColumnOrder = [3, 2, 4, 1, 5, 0, 6];

    private readonly int[] _board = Enumerable.Repeat(-1, W * H).ToArray();
    private int _lastCell = -1;

    public override string? Move(int player, JsonElement move)
    {
        int col = Int(move, "col");
        if (col is < 0 or >= W || FreeRow(col) < 0) return "Столбец заполнен";
        Drop(player, col);
        return null;
    }

    private int FreeRow(int col)
    {
        for (int row = H - 1; row >= 0; row--)
            if (_board[row * W + col] == -1) return row;
        return -1;
    }

    private void Drop(int player, int col)
    {
        _lastCell = FreeRow(col) * W + col;
        _board[_lastCell] = player;
        if (WinLine(player) is not null) Winner = player;
        else if (!_board.Contains(-1)) Winner = Draw;
        else Turn = 1 - player;
    }

    private int[]? WinLine(int player)
    {
        foreach (var four in Fours)
            if (_board[four[0]] == player && _board[four[1]] == player &&
                _board[four[2]] == player && _board[four[3]] == player) return four;
        return null;
    }

    /// <summary>Все возможные четвёрки клеток на поле.</summary>
    private static int[][] BuildFours()
    {
        var result = new List<int[]>();
        foreach (var (dx, dy) in new[] { (1, 0), (0, 1), (1, 1), (1, -1) })
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int endX = x + dx * 3, endY = y + dy * 3;
                    if (endX is < 0 or >= W || endY is < 0 or >= H) continue;
                    var four = new int[4];
                    for (int i = 0; i < 4; i++) four[i] = (y + dy * i) * W + x + dx * i;
                    result.Add(four);
                }
        return result.ToArray();
    }

    public override void BotMove(int bot)
    {
        int best = int.MinValue, bestCol = -1;
        foreach (int col in ColumnOrder)
        {
            int row = FreeRow(col);
            if (row < 0) continue;
            _board[row * W + col] = bot;
            int score = WinLine(bot) is not null ? 100000 : -Search(1 - bot, 4, -1000000, 1000000);
            _board[row * W + col] = -1;
            if (score > best) (best, bestCol) = (score, col);
        }
        Drop(bot, bestCol);
    }

    private int Search(int player, int depth, int alpha, int beta)
    {
        if (!_board.Contains(-1)) return 0;
        if (depth == 0) return Evaluate(player);
        foreach (int col in ColumnOrder)
        {
            int row = FreeRow(col);
            if (row < 0) continue;
            int cell = row * W + col;
            _board[cell] = player;
            int score = WinLine(player) is not null
                ? 10000 + depth
                : -Search(1 - player, depth - 1, -beta, -alpha);
            _board[cell] = -1;
            alpha = Math.Max(alpha, score);
            if (alpha >= beta) break;
        }
        return alpha;
    }

    private int Evaluate(int player)
    {
        int score = 0;
        foreach (var four in Fours)
        {
            int mine = 0, other = 0;
            foreach (int c in four)
            {
                if (_board[c] == player) mine++;
                else if (_board[c] != -1) other++;
            }
            if (other == 0) score += mine * mine;
            if (mine == 0) score -= other * other;
        }
        return score;
    }

    public override object View(int player) => new
    {
        board = _board,
        last = _lastCell,
        line = WinLine(0) ?? WinLine(1)
    };
}

/// <summary>Найди пару: 16 карточек, нашёл пару - ходишь ещё раз.</summary>
public class Memory : Game
{
    private readonly int[] _cards = Enumerable.Range(0, 16).Select(i => i / 2).ToArray();
    private readonly int[] _owner = Enumerable.Repeat(-1, 16).ToArray();
    private readonly List<int> _open = [];

    public Memory() => Random.Shared.Shuffle(_cards);

    public override string? Move(int player, JsonElement move)
    {
        int cell = Int(move, "cell");
        if (cell is < 0 or > 15 || _owner[cell] != -1) return "Выбери закрытую карточку";

        // Прошлая неудачная пара остаётся видна до следующего хода.
        if (_open.Count == 2) _open.Clear();
        if (_open.Contains(cell)) return "Эта карточка уже открыта";

        _open.Add(cell);
        if (_open.Count < 2) return null;

        if (_cards[_open[0]] != _cards[_open[1]])
        {
            Turn = 1 - player;
            return null;
        }

        foreach (int c in _open) _owner[c] = player;
        _open.Clear();
        if (!_owner.Contains(-1))
        {
            int a = _owner.Count(o => o == 0), b = _owner.Count(o => o == 1);
            Winner = a == b ? Draw : a > b ? 0 : 1;
        }
        return null;
    }

    public override object View(int player) => new
    {
        cards = _cards.Select((card, i) => _owner[i] != -1 || _open.Contains(i) ? card : -1),
        owner = _owner,
        points = new[] { _owner.Count(o => o == 0) / 2, _owner.Count(o => o == 1) / 2 }
    };
}

/// <summary>Виселица вдвоём: один загадывает слово, другой угадывает.</summary>
public class Hangman : Game
{
    private const int MaxMistakes = 7;
    private string _word = "";
    private int _setter = -1;
    private readonly HashSet<char> _letters = [];

    private int Mistakes => _letters.Count(c => !_word.Contains(c));

    public override string? Move(int player, JsonElement move)
    {
        if (_word == "")
        {
            string word = Str(move, "word").Trim().ToLowerInvariant().Replace('ё', 'е');
            if (word.Length is < 3 or > 15 || !word.All(IsLetter))
                return "Нужно одно слово русскими буквами, от 3 до 15 букв";
            _word = word;
            _setter = player;
            Turn = 1 - player;
            return null;
        }

        string text = Str(move, "letter").ToLowerInvariant();
        if (text.Length != 1 || !IsLetter(text[0]) || !_letters.Add(text[0])) return "Выбери другую букву";
        if (_word.All(_letters.Contains)) Winner = player;
        else if (Mistakes >= MaxMistakes) Winner = _setter;
        return null;
    }

    private static bool IsLetter(char c) => c is >= 'а' and <= 'я';

    public override object View(int player) => new
    {
        phase = _word == "" ? "word" : "guess",
        setter = _setter,
        word = _word.Select(c => _letters.Contains(c) || Winner is not null || player == _setter ? c.ToString() : "_"),
        letters = _letters.Select(c => c.ToString()),
        mistakes = Mistakes
    };
}

/// <summary>Гонка печати: кто первый без ошибок наберёт текст.</summary>
public class TypingRace : Game
{
    private static readonly string[] Texts =
    [
        "Утром город просыпается медленно, и только дворники знают, каким тихим он бывает.",
        "Хорошая программа похожа на хороший рассказ: в ней нет ничего лишнего.",
        "Мы долго шли вдоль реки, пока не увидели старый деревянный мост.",
        "Если что-то не получается с первого раза, попробуй снова и чуть иначе.",
        "Кот сидел на окне и внимательно следил за каждым голубем во дворе.",
        "Зимой темнеет рано, поэтому фонари на нашей улице включают уже в пять часов.",
        "Самое трудное в любом деле - начать, а дальше становится гораздо легче."
    ];

    private readonly string _text = Texts[Random.Shared.Next(Texts.Length)];
    private readonly int[] _progress = [0, 0];

    public override bool NeedsMove(int player) => Winner is null;

    public override string? Move(int player, JsonElement move)
    {
        string typed = Str(move, "typed");
        int right = 0;
        while (right < typed.Length && right < _text.Length && typed[right] == _text[right]) right++;
        _progress[player] = right;
        if (right == _text.Length) Winner = player;
        return null;
    }

    public override object View(int player) => new { text = _text, progress = _progress };
}
