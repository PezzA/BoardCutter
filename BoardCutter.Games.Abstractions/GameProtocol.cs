using BoardCutter.Core.Players;

namespace BoardCutter.Games.Abstractions;

/// <summary>Messages the host sends to every game actor (handled by <see cref="GameActorBase"/>).</summary>
public static class GameHostMessages
{
    /// <summary>A parsed client command from <paramref name="Player"/>.</summary>
    public record GameCommand(Player Player, object Command);

    /// <summary>Re-send the current state to the game's group (e.g. after a client reconnects).</summary>
    public record Resync(Player Player);

    /// <summary>Reply to <c>GameManagerMessages.JoinGameRequest</c>.</summary>
    /// <param name="IsPlayer">False when the joiner was added as a spectator because the game is full or finished.</param>
    public record JoinGameResult(bool IsPlayer);
}

/// <summary>SignalR method names that every game client understands.</summary>
public static class GameClientMessages
{
    /// <summary>Payload: the game's public state object.</summary>
    public const string GameState = "GameState";

    /// <summary>Payload: error message string.</summary>
    public const string GameError = "GameError";

    /// <summary>Payload: the game ID that could not be found.</summary>
    public const string GameNotFound = "GameNotFound";
}

/// <summary>SignalR group naming.</summary>
public static class GameGroups
{
    public static string For(string gameId) => $"game:{gameId}";
}
