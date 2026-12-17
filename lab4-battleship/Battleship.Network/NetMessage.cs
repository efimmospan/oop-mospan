using System.Text.Json;
using System.Text.Json.Serialization;
using Battleship.Model;

namespace Battleship.Network;

public enum MessageType { Hello, Ready, Shot, Result }

/// <summary>Одна строка протокола: JSON-объект.</summary>
public sealed record NetMessage(
    MessageType Type,
    string? Name = null,
    Coord? At = null,
    ShotResult? Result = null,
    IReadOnlyList<Coord>? SunkCells = null,
    bool FleetDestroyed = false
)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static NetMessage? FromJson(string line) =>
        JsonSerializer.Deserialize<NetMessage>(line, JsonOptions);
}
