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
    var move = (features.ImmediateWin ? FindImmediateWin(position) : null)
        ?? (features.ImmediateDefense ? FindImmediateDefense(position) : null)
        ?? (features.DoubleThreat ? FindDoubleThreat(position) : null)
        ?? (features.PreemptiveDefense ? FindPreemptiveDefense(position) : null)
        ?? position.PickLegalMove(random);
    return new { type = "bestmove", move };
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
    ReadOnlySpan<(int X, int Y)> directions = [(1, 0), (0, 1), (1, 1), (1, -1)];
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
        if (gaps != 2) continue;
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

    var quiet = Position.FromMoves(position.Moves);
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
        var trial = Position.FromMoves(position.Moves);
        _ = trial.Play(move);
        return FindImmediateWin(trial) is null && FindDoubleThreat(trial) is null;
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
