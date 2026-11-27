using System.Text.Json;

namespace ChatCommon;

public record ChatMessage(string Type, string Nick, string Text, DateTime Time)
{
    public string? To { get; init; }
    public string[]? Users { get; init; }

    public string ToJson() => JsonSerializer.Serialize(this);
    public static ChatMessage FromJson(string line) =>
        JsonSerializer.Deserialize<ChatMessage>(line)!;
}