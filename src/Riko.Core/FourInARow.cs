using System.Diagnostics;
using System.Numerics;
using System.Text.Json.Serialization;

namespace Riko.Core;

/// <summary>A game of four in a row, remembered as the columns played ("3342..."), so it can always be replayed.</summary>
public sealed class FourMatch : SavedGame
{
    public string Moves { get; set; } = "";
    /// <summary>The coin decided this.</summary>
    public bool YouStart { get; set; } = true;

    [JsonIgnore] public bool YourTurn => Moves.Length % 2 == 0 == YouStart;
    [JsonIgnore] public FourBoard Board => FourBoard.After(Moves) ?? new FourBoard();
    [JsonIgnore] public bool IsValid => Moves is not null && FourBoard.After(Moves) is not null;

    [JsonIgnore] public override bool IsOver => Board is var b && (b.LastMoveWon || b.IsFull);
    /// <summary>Whoever moved last made the four.</summary>
    [JsonIgnore] public override int Result => !Board.LastMoveWon ? 0 : YourTurn ? -1 : 1;
}

/// <summary>
/// The board as bits: 7 columns of 7 bits, the top one always empty. "Mine" are the pieces of whoever
/// plays next.
/// </summary>
public readonly struct FourBoard
{
    public const int Columns = 7, Rows = 6;
    private const int H = Rows + 1;
    private const ulong Bottom = 1UL | 1UL << H | 1UL << 2 * H | 1UL << 3 * H | 1UL << 4 * H | 1UL << 5 * H | 1UL << 6 * H;

    private readonly ulong _mine, _all;

    private FourBoard(ulong mine, ulong all) => (_mine, _all) = (mine, all);

    internal ulong Mine => _mine;
    internal ulong Theirs => _mine ^ _all;
    internal ulong Key => _mine + _all + Bottom;              // different for every position

    public int Count => BitOperations.PopCount(_all);
    public bool IsFull => Count == Columns * Rows;
    public bool CanPlay(int column) => column is >= 0 and < Columns && (_all & 1UL << column * H + Rows - 1) == 0;
    public int HeightOf(int column) => BitOperations.PopCount(_all >> column * H & (1UL << H) - 1);

    public FourBoard Play(int column) => new(_mine ^ _all, _all | _all + (1UL << column * H));

    public bool LastMoveWon => Four(Theirs);
    internal bool WinsWith(int column) => Four(_mine | (_all + (1UL << column * H)) & ((1UL << H) - 1) << column * H & ~_all);

    /// <summary>The board after these columns, or null if they aren't a real game.</summary>
    public static FourBoard? After(string moves)
    {
        var board = new FourBoard();
        foreach (char c in moves)
        {
            int column = c - '0';
            if (board.LastMoveWon || !board.CanPlay(column)) return null;
            board = board.Play(column);
        }
        return board;
    }

    private static bool Four(ulong p)
    {
        foreach (int step in (ReadOnlySpan<int>)[1, H, H - 1, H + 1])
        {
            ulong two = p & p >> step;
            if ((two & two >> 2 * step) != 0) return true;
        }
        return false;
    }

    /// <summary>The cells of the winning line(s), as (column, row from the bottom).</summary>
    public List<(int Column, int Row)> WinningCells()
    {
        var cells = new List<(int, int)>();
        ulong won = 0;
        foreach (ulong line in Lines) if ((Theirs & line) == line) won |= line;
        for (int c = 0; c < Columns; c++)
            for (int r = 0; r < Rows; r++)
                if ((won & 1UL << c * H + r) != 0) cells.Add((c, r));
        return cells;
    }

    /// <summary>All 69 places where four can stand.</summary>
    internal static readonly ulong[] Lines = MakeLines();

    private static ulong[] MakeLines()
    {
        var lines = new List<ulong>();
        foreach (var (dc, dr) in new[] { (1, 0), (0, 1), (1, 1), (1, -1) })
            for (int c = 0; c < Columns; c++)
                for (int r = 0; r < Rows; r++)
                {
                    if (c + 3 * dc >= Columns || r + 3 * dr is < 0 or >= Rows) continue;
                    ulong line = 0;
                    for (int i = 0; i < 4; i++) line |= 1UL << (c + i * dc) * H + r + i * dr;
                    lines.Add(line);
                }
        return lines.ToArray();
    }
}

/// <summary>
/// The bird's head in four in a row: it looks some moves ahead. Easy sees almost nothing and dreams a lot;
/// Extreme looks as far as it can in under a second, and only very rarely plays its second-best move.
/// </summary>
public sealed class FourPlayer
{
    private const int Win = 100_000, Sure = Win - 100;
    private static readonly int[] MiddleFirst = { 3, 2, 4, 1, 5, 0, 6 };

    private readonly Random _rng;
    private readonly TimeSpan _limit;
    private readonly Dictionary<ulong, (int Depth, int Score, sbyte Kind)> _seen = new();
    private readonly Stopwatch _clock = new();
    private bool _late;
    private int _count;

    public FourPlayer(Random rng, TimeSpan? limit = null)
    {
        _rng = rng;
        _limit = limit ?? TimeSpan.FromSeconds(0.8);
    }

    public int Choose(FourBoard board, GameLevel level)
    {
        int[] free = MiddleFirst.Where(board.CanPlay).ToArray();
        if (free.Length == 0) throw new InvalidOperationException("The board is full.");
        var (deep, dreams) = level switch { GameLevel.Easy => (1, 0.35), GameLevel.Normal => (3, 0.1), GameLevel.Hard => (6, 0.0), _ => (42, 0.0) };
        if (_rng.NextDouble() < dreams) return free[_rng.Next(free.Length)];

        _seen.Clear();
        _late = false;
        _clock.Restart();
        var scores = new Dictionary<int, int>();
        // One move deeper every time, until the time is up (only Extreme gets that far).
        for (int depth = level == GameLevel.Extreme ? 2 : deep; depth <= deep && depth <= Math.Max(1, 42 - board.Count); depth++)
        {
            var now = new Dictionary<int, int>();
            foreach (int c in free.OrderByDescending(c => scores.GetValueOrDefault(c)))
            {
                now[c] = board.WinsWith(c) ? Win : -Search(board.Play(c), depth - 1, -Win, Win);
                if (_late) break;
            }
            if (_late) break;
            scores = now;
            if (scores.Values.Max() >= Sure || scores.Values.All(s => s <= -Sure)) break;           // decided
        }
        if (scores.Count == 0) return free[0];
        int best = scores.Values.Max();
        int[] good = free.Where(c => scores[c] == best).ToArray();
        if (level == GameLevel.Extreme && best < Sure && board.Count > 2 && _rng.NextDouble() < 0.05)
        {
            // A small mistake: the next best move, but never one that loses for sure.
            int[] next = free.Where(c => scores[c] < best && scores[c] > -Sure).OrderByDescending(c => scores[c]).ToArray();
            if (next.Length > 0) return next[0];
        }
        return level == GameLevel.Extreme ? good[0] : good[_rng.Next(good.Length)];
    }

    /// <summary>How good the position is for whoever plays now.</summary>
    private int Search(FourBoard board, int depth, int low, int high)
    {
        if (board.IsFull) return 0;
        for (int c = 0; c < FourBoard.Columns; c++)
            if (board.CanPlay(c) && board.WinsWith(c)) return Win - board.Count - 1;
        if (depth <= 0) return Look(board);
        if ((++_count & 1023) == 0 && _clock.Elapsed > _limit) _late = true;
        if (_late) return 0;

        ulong key = board.Key;
        int from = low;
        if (_seen.TryGetValue(key, out var known) && known.Depth >= depth)
        {
            if (known.Kind == 0) return known.Score;
            if (known.Kind > 0) low = Math.Max(low, known.Score); else high = Math.Min(high, known.Score);
            if (low >= high) return known.Score;
        }
        int best = -Win;
        foreach (int c in MiddleFirst)
        {
            if (!board.CanPlay(c)) continue;
            best = Math.Max(best, -Search(board.Play(c), depth - 1, -high, -low));
            low = Math.Max(low, best);
            if (low >= high) break;
        }
        if (_late) return 0;
        if (_seen.Count < 1_500_000) _seen[key] = (depth, best, best <= from ? (sbyte)-1 : best >= high ? (sbyte)1 : (sbyte)0);
        return best;
    }

    /// <summary>No time to look further: count the lines each side can still fill.</summary>
    private static int Look(FourBoard board)
    {
        int score = 0;
        ulong mine = board.Mine, theirs = board.Theirs;
        foreach (ulong line in FourBoard.Lines)
        {
            int a = BitOperations.PopCount(mine & line), b = BitOperations.PopCount(theirs & line);
            if (b == 0) score += a * a * a;
            else if (a == 0) score -= b * b * b;
        }
        return score;
    }
}
