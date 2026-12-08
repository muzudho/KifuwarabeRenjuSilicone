using System.Text.Json;
using OasisRenju.Rules;

// One JSON request/response per line. Standard output contains protocol data only.
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var random = new Random();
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
            "hello" when request.Protocol == "renju-json-v1" => new { type = "ready", protocol = "renju-json-v1", name = "Kifuwarabe Silicone", version = "0.1.0" },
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
    var move = position.PickLegalMove(random);
    return new { type = "bestmove", move };
}

internal sealed record Request(string Type, string? Protocol, Move[]? Moves);
