using System.Text.Json;

namespace MarvaGames.Games;

/// <summary>Две змейки на одном поле. Кто врезался, тот проиграл.</summary>
public class SnakeDuel : Game
{
    private const int W = 24, H = 18;
    private static readonly (int X, int Y)[] Dirs = [(0, -1), (1, 0), (0, 1), (-1, 0)]; // вверх, вправо, вниз, влево

    private readonly LinkedList<int>[] _snakes = [Start(4, 1), Start(W - 5, -1)];
    private readonly int[] _dir = [1, 3];
    private readonly int[] _nextDir = [1, 3];
    private int _food;
    private int _wait = 20; // пауза перед стартом, чтобы игроки приготовились

    public SnakeDuel() => PlaceFood();

    public override int TickMs => 130;
    public override bool NeedsMove(int player) => Winner is null;

    private static LinkedList<int> Start(int x, int dx)
    {
        // Змейки стоят на разных строках, чтобы сразу не столкнуться лбами.
        int row = dx > 0 ? H / 3 : H * 2 / 3;
        var snake = new LinkedList<int>();
        for (int i = 0; i < 3; i++) snake.AddLast(row * W + x - dx * i);
        return snake;
    }

    private void PlaceFood()
    {
        var free = Enumerable.Range(0, W * H).Where(c => !_snakes[0].Contains(c) && !_snakes[1].Contains(c)).ToArray();
        _food = free[Random.Shared.Next(free.Length)];
    }

    public override string? Move(int player, JsonElement move)
    {
        int dir = Int(move, "dir");
        // Развернуться на месте нельзя.
        if (dir is >= 0 and <= 3 && (dir + 2) % 4 != _dir[player]) _nextDir[player] = dir;
        return null;
    }

    public override void Tick(int? bot)
    {
        if (_wait > 0) { _wait--; return; }

        var heads = new int[2];
        var dead = new bool[2];
        for (int p = 0; p < 2; p++)
        {
            _dir[p] = _nextDir[p];
            int head = _snakes[p].First!.Value;
            int x = head % W + Dirs[_dir[p]].X, y = head / W + Dirs[_dir[p]].Y;
            dead[p] = x is < 0 or >= W || y is < 0 or >= H;
            heads[p] = dead[p] ? -1 - p : y * W + x;
        }

        // Хвосты сдвигаются первыми, поэтому на место хвоста встать можно.
        for (int p = 0; p < 2; p++)
            if (heads[p] != _food) _snakes[p].RemoveLast();
        for (int p = 0; p < 2; p++)
            if (_snakes[0].Contains(heads[p]) || _snakes[1].Contains(heads[p])) dead[p] = true;
        if (heads[0] == heads[1]) dead[0] = dead[1] = true;

        for (int p = 0; p < 2; p++)
            if (heads[p] >= 0) _snakes[p].AddFirst(heads[p]);

        if (dead[0] || dead[1]) Winner = dead[0] && dead[1] ? Draw : dead[0] ? 1 : 0;
        else if (heads.Contains(_food)) PlaceFood();
    }

    public override object View(int player) => new
    {
        w = W,
        h = H,
        snakes = _snakes,
        food = _food,
        wait = (int)Math.Ceiling(_wait * TickMs / 1000.0)
    };
}

/// <summary>Пинг-понг. Поле 100 на 60, играем до 5 очков.</summary>
public class Pong : Game
{
    private const double W = 100, H = 60, Paddle = 12, Ball = 1.2;
    private const int Goal = 5;
    private readonly double[] _y = [H / 2, H / 2];
    private readonly int[] _dir = [0, 0];
    private readonly int[] _points = [0, 0];
    private double _bx, _by, _vx, _vy;
    private int _wait = 60;

    public Pong() => Serve(Random.Shared.Next(2));

    public override int TickMs => 33;
    public override bool NeedsMove(int player) => Winner is null;

    private void Serve(int to)
    {
        (_bx, _by) = (W / 2, H / 2);
        _vx = to == 0 ? -1.1 : 1.1;
        _vy = Random.Shared.NextDouble() * 1.2 - 0.6;
        _wait = Math.Max(_wait, 25);
    }

    public override string? Move(int player, JsonElement move)
    {
        // Клавиши присылают направление, а мышь и палец - сразу нужную высоту.
        if (move.TryGetProperty("y", out var y) && y.ValueKind == JsonValueKind.Number)
        {
            _dir[player] = 0;
            _y[player] = Clamp(y.GetDouble());
        }
        else
        {
            _dir[player] = Math.Clamp(Int(move, "dir"), -1, 1);
        }
        return null;
    }

    private static double Clamp(double y) => Math.Clamp(y, Paddle / 2, H - Paddle / 2);

    public override void Tick(int? bot)
    {
        for (int p = 0; p < 2; p++)
        {
            if (p == bot)
            {
                // Компьютер медленнее мяча, поэтому его можно обыграть.
                bool ballComes = p == 1 ? _vx > 0 : _vx < 0;
                double target = ballComes ? _by : H / 2;
                _y[p] = Clamp(_y[p] + Math.Clamp(target - _y[p], -0.85, 0.85));
            }
            else _y[p] = Clamp(_y[p] + _dir[p] * 1.6);
        }
        if (_wait > 0) { _wait--; return; }

        _bx += _vx;
        _by += _vy;
        if (_by < Ball) { _by = Ball; _vy = Math.Abs(_vy); }
        if (_by > H - Ball) { _by = H - Ball; _vy = -Math.Abs(_vy); }

        if (_vx < 0 && _bx - Ball <= 3 && _bx > 0) Hit(0);
        else if (_vx > 0 && _bx + Ball >= W - 3 && _bx < W) Hit(1);

        if (_bx < -2) Score(1);
        else if (_bx > W + 2) Score(0);
    }

    private void Hit(int p)
    {
        if (Math.Abs(_by - _y[p]) > Paddle / 2 + Ball) return;
        double speed = Math.Min(Math.Abs(_vx) * 1.05, 2.6);
        _vx = p == 0 ? speed : -speed;
        _vy = (_by - _y[p]) / (Paddle / 2) * 1.2;
    }

    private void Score(int player)
    {
        _points[player]++;
        if (_points[player] >= Goal) Winner = player;
        else Serve(1 - player);
    }

    public override object View(int player) => new
    {
        y = _y.Select(v => Math.Round(v, 2)),
        ball = new[] { Math.Round(_bx, 2), Math.Round(_by, 2) },
        points = _points
    };
}
