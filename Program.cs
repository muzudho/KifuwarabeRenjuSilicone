using System.Text.Json;
using OasisRenju.Rules;

// One JSON request/response per line. Standard output contains protocol data only.
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var random = new Random();
var features = new EngineFeatures();
string? line;
while ((line = Console.ReadLine()) is not null)
{
    if (line == "quit") break;
    object response;
    try
    {
        var request = JsonSerializer.Deserialize<Request>(line, json) ?? throw new FormatException("Empty request.");
        if (request.Type == "quit") break;
        response = request.Type switch
        {
            "hello" when request.Protocol == "renju-json-v1" => Hello(request),
            "go" when request.Moves is not null => Choose(request.Moves),
            _ => throw new FormatException("Expected hello (renju-json-v1), go with moves, or quit.")
        };
    }
    catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException)
    { response = new { type = "error", message = e.Message }; }
    Console.WriteLine(JsonSerializer.Serialize(response, json));
    Console.Out.Flush();
}

object Choose(Move[] moves)
{
    if (moves.Length > 450) throw new FormatException("Too many moves.");
    var position = Position.FromMoves(moves);
    if (features.RandomMove)
    {
        var choices = Enumerable.Range(0, 225).Select(point => new Move(point % 15, point / 15)).Append(Move.Pass).ToArray();
        random.Shuffle(choices);
        foreach (var choice in choices)
            if (position.Examine(choice).Legal) return new { type = "bestmove", move = choice };
        throw new InvalidOperationException("No legal move.");
    }

    var tactic = (features.ImmediateWin ? FindImmediateWin(position) : null)
        ?? (features.ImmediateDefense ? FindImmediateDefense(position) : null)
        ?? (features.DoubleThreat ? FindDoubleThreat(position) : null)
        ?? (features.ContinuousFour ? FindContinuousFour(position, features.PreferShortContinuousFour, features.ExtendContinuousFour) : null)
        ?? (features.PreemptiveDefense ? FindDefense(position, features.ContinuousFour) : null);
    var move = tactic ?? PickFallback(position);

    return new { type = "bestmove", move };
}


Move PickFallback(Position position)
{
    var proposed = position.PickLegalMove(random);
    return features.ContinuousFour && features.PreemptiveDefense
        ? FilterFallbackMove(position, proposed, random)
        : proposed;
}

// Check a fallback move that can make an otherwise legal black block forbidden.
static Move FilterFallbackMove(Position position, Move proposed, Random random)
{
    if (position.Turn != 1 || position.Moves.Count < 6 || proposed.IsPass) return proposed;
    var clock = System.Diagnostics.Stopwatch.StartNew();
    const int limit = 40;
    if (!IntroducesForbiddenBlock(position, proposed, clock, limit)) return proposed;

    for (int attempt = 0; attempt < 4 && clock.ElapsedMilliseconds < limit; attempt++)
    {
        var alternative = position.PickLegalMove(random);
        if (alternative == proposed) continue;
        var next = After(position, alternative);
        if (next.Result == "draw") return alternative;
        if (FindImmediateWin(next).HasValue || FindDoubleThreat(next).HasValue) continue;
        var reply = SearchContinuousFour(next, clock, limit);
        if (reply.Complete && !reply.Move.HasValue) return alternative;
    }
    return proposed;
}

static bool IntroducesForbiddenBlock(Position position, Move move, System.Diagnostics.Stopwatch clock, int limit)
{
    var next = After(position, move);
    if (next.Result is not null) return false;

    Span<bool> candidates = stackalloc bool[225];
    candidates.Clear();
    foreach (var (first, second) in FindWinningPairs(next))
    {
        candidates[first] = true;
        candidates[second] = true;
    }
    for (int i = 0; i < candidates.Length; i++)
    {
        if (clock.ElapsedMilliseconds >= limit) return false;
        if (!candidates[i]) continue;
        var attack = new Move(i % 15, i / 15);
        var defense = After(next, attack);
        if (defense.Result is not null || FindImmediateWin(defense).HasValue) continue;

        var white = After(defense, Move.Pass);
        if (white.Result is not null) continue;
        if (FindOnlyWhiteWin(white) is Move block && !defense.Examine(block).Legal)
        {
            var previous = After(After(position, Move.Pass), attack);
            if (previous.Examine(block).Legal) return true;
        }
    }
    return false;
}


static Move? FindOnlyWhiteWin(Position position)
{
    Move? point = null;
    for (int y = 0; y < 15; y++)
    for (int x = 0; x < 15; x++)
    {
        if (position.At(x, y) != 0 || !CompletesWinningLine(position, x, y, 2)) continue;
        if (point.HasValue) return null;
        point = new Move(x, y);
    }
    return point;
}

static Position After(Position position, Move move)
{
    var copy = position.Copy();
    if (!copy.Play(move).Legal) throw new InvalidOperationException("Cannot simulate an illegal move.");
    return copy;
}

static Move? FindImmediateWin(Position position)
{
    if (position.Result is not null) return null;

    int colour = position.Turn;
    for (int y = 0; y < 15; y++)
    for (int x = 0; x < 15; x++)
    {
        if (position.At(x, y) != 0 || !CompletesWinningLine(position, x, y, colour)) continue;

        var move = new Move(x, y);
        if (position.Examine(move) is { Legal: true, Wins: true }) return move;
    }

    return null;
}

// A stone of our colour cannot change the lengths of the opponent's existing runs.
// With one winning point, only occupying that point prevents the next-move win.
static Move? FindImmediateDefense(Position position)
{
    if (position.Result is not null || position.Moves.Count < 3) return null;

    int opponent = 3 - position.Turn;
    Move? block = null;
    for (int y = 0; y < 15; y++)
    for (int x = 0; x < 15; x++)
    {
        if (position.At(x, y) != 0 || !CompletesWinningLine(position, x, y, opponent)) continue;
        if (block.HasValue) return null;
        block = new Move(x, y);
    }

    return block is Move move && position.Examine(move).Legal ? move : null;
}

static Move? FindDoubleThreat(Position position)
{
    if (position.Result is not null || position.Moves.Count < 5) return null;
    int colour = position.Turn;
    int opponent = 3 - colour;
    for (int y = 0; y < 15; y++)
    for (int x = 0; x < 15; x++)
        if (position.At(x, y) == 0 && CompletesWinningLine(position, x, y, opponent))
            return null;

    // With no immediate win, a move can create two wins by filling one of
    // two gaps in each five-point segment. Count distinct follow-up points.
    Span<int> firstFollowUp = stackalloc int[225];
    firstFollowUp.Fill(-1);
    foreach (var (first, second) in FindWinningPairs(position))
    {
        if (RegisterFollowUp(firstFollowUp, first, second))
        {
            var move = new Move(first % 15, first / 15);
            if (position.Examine(move).Legal) return move;
        }
        if (RegisterFollowUp(firstFollowUp, second, first))
        {
            var move = new Move(second % 15, second / 15);
            if (position.Examine(move).Legal) return move;
        }
    }
    return null;
}


// If passing would allow a double threat, retain a move that removes both
// immediate wins and all such threats from the opponent's next turn.
static Move? FindPreemptiveDefense(Position position)
{
    if (position.Result is not null || position.Moves.Count < 5) return null;

    var quiet = position.Copy();
    if (!quiet.Play(Move.Pass).Legal || quiet.Result is not null
        || FindDoubleThreat(quiet) is not Move threat) return null;

    if (PreventsThreat(threat)) return threat;
    for (int y = 0; y < 15; y++)
    for (int x = 0; x < 15; x++)
    {
        var move = new Move(x, y);
        if (move != threat && PreventsThreat(move)) return move;
    }
    return null;

    bool PreventsThreat(Move move)
    {
        if (!position.Examine(move).Legal) return false;
        var trial = position.Copy();
        _ = trial.Play(move);
        return FindImmediateWin(trial) is null && FindDoubleThreat(trial) is null;
    }
}

// Check the opponent's short forcing line after giving them the move.
// A timed-out check cannot certify a defense.
static Move? FindContinuousFourDefense(Position position, Move? preferred)
{
    if (position.Result is not null || position.Moves.Count < 6) return null;
    var clock = System.Diagnostics.Stopwatch.StartNew();
    const int limit = 115;
    var quiet = After(position, Move.Pass);
    var opponent = SearchContinuousFour(quiet, clock, limit);
    if (opponent.Move is not Move threat) return null;

    // Try the existing defensive choice and the opponent's first threat first.
    var candidates = new List<Move>();
    if (preferred is Move previous) candidates.Add(previous);
    candidates.Add(threat);
    if (opponent.Block is Move block)
    {
        candidates.Add(block);
        candidates.AddRange(FindCounterFourSetup(After(quiet, threat), block));
    }
    foreach (var (first, second) in FindWinningPairs(quiet))
    {
        candidates.Add(new Move(first % 15, first / 15));
        candidates.Add(new Move(second % 15, second / 15));
    }
    foreach (var point in Enumerable.Range(0, 225))
        candidates.Add(new Move(point % 15, point / 15));

    foreach (var move in candidates.Distinct())
    {
        if (clock.ElapsedMilliseconds >= limit) return null;
        if (!position.Examine(move).Legal) continue;
        var trial = After(position, move);
        if (FindImmediateWin(trial).HasValue || FindDoubleThreat(trial).HasValue) continue;
        var result = SearchContinuousFour(trial, clock, limit);
        if (!result.Complete) return null;
        if (!result.Move.HasValue) return move;
    }

    return null;
}

static IEnumerable<Move> FindCounterFourSetup(Position position, Move block)
{
    var directions = new (int X, int Y)[] { (1, 0), (0, 1), (1, 1), (1, -1) };
    foreach (var (dx, dy) in directions)
    for (int start = -4; start <= 0; start++)
    {
        var gaps = new List<Move>(2);
        int stones = 0;
        for (int step = start; step < start + 5; step++)
        {
            var point = new Move(block.X + step * dx, block.Y + step * dy);
            int cell = position.At(point.X, point.Y);
            if (cell == position.Turn) stones++;
            else if (cell == 0)
            {
                if (point != block) gaps.Add(point);
            }
            else break;
        }
        if (stones == 2 && gaps.Count == 2)
            foreach (var point in gaps) yield return point;
    }
}

static Move? FindDefense(Position position, bool continuousFour)
{
    var preferred = FindPreemptiveDefense(position);
    return continuousFour ? FindContinuousFourDefense(position, preferred) ?? preferred : preferred;
}

// Reuse the previous two-four search, and only deepen after a complete negative result.
static Move? FindContinuousFour(Position position, bool preferShort, bool extend)
{
    var clock = System.Diagnostics.Stopwatch.StartNew();
    const int limit = 90;
    var result = SearchContinuousFour(position, clock, limit, preferShort: preferShort);
    if (!extend || !result.Complete || result.Move.HasValue) return result.Move;

    for (int depth = 3; depth <= 5; depth++)
    {
        result = SearchContinuousFour(position, clock, limit, depth, preferShort);
        if (!result.Complete || result.Move.HasValue) return result.Move;
    }
    return null;
}

// A proof can only follow a four, and only when the defender has no immediate win.
static (Move? Move, bool Complete, Move? Block) SearchContinuousFour(
    Position position, System.Diagnostics.Stopwatch clock, int limit, int foursRemaining = 2, bool preferShort = false)
{
    if (clock.ElapsedMilliseconds >= limit) return (null, false, null);
    if (position.Result is not null || position.Moves.Count < 6 || FindImmediateWin(position) is not null)
        return (null, true, null);

    (Move? Move, bool Complete, Move? Block)? longer = null;
    int attacker = position.Turn;
    Span<bool> candidates = stackalloc bool[225];
    candidates.Clear();
    foreach (var (first, second) in FindWinningPairs(position))
    {
        candidates[first] = true;
        candidates[second] = true;
    }
    for (int i = 0; i < candidates.Length; i++)
    {
        if (!candidates[i]) continue;
        if (clock.ElapsedMilliseconds >= limit) return longer ?? (null, false, null);

        var move = new Move(i % 15, i / 15);
        if (!position.Examine(move).Legal) continue;
        var defense = After(position, move);
        if (defense.Result is not null || FindImmediateWin(defense) is not null) continue;

        // Occupying the unique winning point is the defender's only option
        // when they cannot win immediately themselves.
        var quiet = After(defense, Move.Pass);
        Move? onlyBlock = null;
        for (int y = 0; y < 15; y++)
        for (int x = 0; x < 15; x++)
        {
            if (quiet.At(x, y) != 0 || !CompletesWinningLine(quiet, x, y, attacker)) continue;
            var point = new Move(x, y);
            if (quiet.Examine(point) is not { Legal: true, Wins: true }) continue;
            if (onlyBlock.HasValue) return (move, true, null);
            onlyBlock = point;
        }

        if (onlyBlock is not Move block) continue;
        if (!defense.Examine(block).Legal) return (move, true, null);
        var next = After(defense, block);
        if (FindImmediateWin(next).HasValue) return (move, true, block);
        // A confirmed five-ply win is retained while looking for a three-ply win.
        if (foursRemaining == 1 || longer.HasValue) continue;
        if (FindDoubleThreat(next).HasValue)
        {
            if (!preferShort) return (move, true, block);
            longer = (move, true, block);
            continue;
        }

        // The second four may also win because the only block is forbidden.
        var continuation = SearchContinuousFour(next, clock, limit, foursRemaining - 1);
        if (continuation.Move.HasValue)
        {
            if (!preferShort) return (move, true, block);
            longer = (move, true, block);
        }
        else if (!continuation.Complete) return (null, false, null);
    }

    return longer ?? (null, clock.ElapsedMilliseconds < limit, null);
}

static IEnumerable<(int First, int Second)> FindWinningPairs(Position position)
{
    int colour = position.Turn;
    var directions = new (int X, int Y)[] { (1, 0), (0, 1), (1, 1), (1, -1) };
    foreach (var (dx, dy) in directions)
    for (int y = 0; y < 15; y++)
    for (int x = 0; x < 15; x++)
    {
        if (position.At(x + 4 * dx, y + 4 * dy) < 0) continue;
        if (colour == 1 && (position.At(x - dx, y - dy) == colour
            || position.At(x + 5 * dx, y + 5 * dy) == colour)) continue;
        int first = -1, second = -1, gaps = 0;
        for (int k = 0; k < 5; k++)
        {
            int px = x + k * dx, py = y + k * dy;
            int cell = position.At(px, py);
            if (cell == colour) continue;
            if (cell != 0 || ++gaps > 2) { gaps = -1; break; }
            if (gaps == 1) first = py * 15 + px;
            else second = py * 15 + px;
        }
        if (gaps == 2) yield return (first, second);
    }
}

static bool RegisterFollowUp(Span<int> firstFollowUp, int point, int followUp)
{
    if (firstFollowUp[point] >= 0) return firstFollowUp[point] != followUp;
    firstFollowUp[point] = followUp;
    return false;
}

static bool CompletesWinningLine(Position position, int x, int y, int colour)
{
    ReadOnlySpan<(int X, int Y)> directions = [(1, 0), (0, 1), (1, 1), (1, -1)];
    foreach (var (dx, dy) in directions)
    {
        int length = 1 + CountInDirection(dx, dy) + CountInDirection(-dx, -dy);
        // The shared rules give precedence to black's exact five over simultaneous forbidden shapes.
        if (colour == 1 ? length == 5 : length >= 5) return true;
    }

    return false;

    int CountInDirection(int dx, int dy)
    {
        int length = 0;
        for (int nx = x + dx, ny = y + dy; position.At(nx, ny) == colour; nx += dx, ny += dy)
            length++;
        return length;
    }
}

object Hello(Request request)
{
    features.Apply(request.Options);
    return new {type="ready",protocol="renju-json-v1",name="Kifuwarabe Silicone",version=EngineFeatures.Version,acceptedOptions=features.Options()};
}

internal sealed record Request(string Type, string? Protocol, Move[]? Moves, Dictionary<string,string>? Options);
