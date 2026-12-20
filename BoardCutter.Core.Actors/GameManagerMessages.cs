using Akka.Actor;

using BoardCutter.Core.Players;

namespace BoardCutter.Core.Actors;

public class GameManagerMessages
{
    public record GetGameRequest(string GameId);

    public record GetGameDetails(IActorRef GameActor, string Tag);

    /// <summary>Reply to <see cref="GetGameRequest"/> when no game has that ID.</summary>
    public record GameNotFound(string GameId);

    public record CreateGameRequest(Player Player, string GameTag);

    /// <summary>Reply to <see cref="CreateGameRequest"/>. GameId is set on success, Error otherwise.</summary>
    public record CreateGameResult(bool Success, string? GameId, string? Error);

    public record CreateGameSpecificRequest(Player Player, string GameId);

    public record JoinGameRequest(Player Player, string GameId);

    public record GetGameList;
}