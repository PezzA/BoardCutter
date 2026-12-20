namespace BoardCutter.Games.Abstractions;

/// <summary>
/// Messages to the client writer actor (<see cref="GameModuleContext.ClientWriter"/>), which sends them
/// to SignalR clients. Payloads are objects, serialized by SignalR as camelCase JSON.
/// </summary>
public abstract class HubWriterMessages
{
    /// <summary>Send to one player's current connection.</summary>
    public record WriteClientObject(Player Player, string Message, object Payload);

    /// <summary>Send to every connection in a SignalR group (e.g. a game's <c>game:{id}</c> group).</summary>
    public record WriteGroupObject(string GroupId, string Message, object Payload);
}
