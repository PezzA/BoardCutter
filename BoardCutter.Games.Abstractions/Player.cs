using System.Text.Json.Serialization;

namespace BoardCutter.Games.Abstractions;

public class Player
{
    public Player(string connectionId, string userName, string id = "")
    {
        Id = string.IsNullOrEmpty(id)
            ? Guid.NewGuid().ToString()
            : id;
        ConnectionId = connectionId;
        Name = userName;
    }

    public string Id { get; set; }

    /// <summary>Current SignalR connection. Server-side only; never sent to clients.</summary>
    [JsonIgnore]
    public string ConnectionId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
}
