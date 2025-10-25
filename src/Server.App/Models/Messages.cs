using System.Text.Json;
using System.Text.Json.Serialization;

namespace Server.App.Models;

public record HelloMsg(
    [property: JsonPropertyName("type")] string Type, 
    [property: JsonPropertyName("clientId")] string ClientId);

public record SubscribeMsg(
    [property: JsonPropertyName("type")] string Type, 
    [property: JsonPropertyName("topics")] string[] Topics);

public record ServerNotification(
    [property: JsonPropertyName("type")] string Type, 
    [property: JsonPropertyName("topic")] string Topic, 
    [property: JsonPropertyName("ts")] DateTimeOffset Ts, 
    [property: JsonPropertyName("data")] JsonElement Data);

public record PublishRequest(
    [property: JsonPropertyName("topic")] string Topic, 
    [property: JsonPropertyName("data")] JsonElement Data);

public record HeartbeatMsg(
    [property: JsonPropertyName("type")] string Type);

public record Notification(string Topic, JsonElement Data, DateTimeOffset Timestamp);
