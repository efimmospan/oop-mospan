using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChatProtocol;

public sealed record ChatMessage(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("nick")] string Nick = "",
    [property: JsonPropertyName("to")] string? To = null,
    [property: JsonPropertyName("text")] string Text = "",
    [property: JsonPropertyName("time")] string Time = "",
    [property: JsonPropertyName("users")] List<string>? Users = null,
    [property: JsonPropertyName("history")] List<ChatMessage>? History = null
)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string NowTime() => DateTime.Now.ToString("HH:mm");

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static ChatMessage? FromJson(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        return JsonSerializer.Deserialize<ChatMessage>(line, JsonOptions);
    }
}