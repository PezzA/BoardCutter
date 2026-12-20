using System.Text.Json;

using Akka.Actor;
using Akka.Hosting;

using BoardCutter.Core.Actors;
using BoardCutter.Core.Players;
using BoardCutter.Games.Abstractions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BoardCutter.Web.Hubs;

/// <summary>
/// The single hub every game uses. Clients create or join a game, then send commands as
/// (type, payload); the game's module parses them and the game actor handles them. Game
/// output arrives on the game's SignalR group (<see cref="GameGroups.For"/>).
/// Clients should call <see cref="Join"/> again after reconnecting.
/// </summary>
[Authorize]
public class GameHub(
    IRequiredActor<GameManager> gameManager,
    IPlayerService playerService,
    GameModuleRegistry modules) : Hub
{
    private static readonly TimeSpan AskTimeout = TimeSpan.FromSeconds(2);
    private readonly IActorRef _gameManager = gameManager.ActorRef;

    /// <summary>Create a game of the given type with the caller as its first player. Returns the game ID.</summary>
    public async Task<string> Create(string tag)
    {
        if (!modules.TryGet(tag, out _)) throw new HubException($"Unknown game type '{tag}'");

        var player = await GetPlayer();
        var result = await _gameManager.Ask<GameManagerMessages.CreateGameResult>(
            new GameManagerMessages.CreateGameRequest(player, tag), AskTimeout);

        if (!result.Success || result.GameId is null) throw new HubException(result.Error ?? "Could not create game");

        await Groups.AddToGroupAsync(Context.ConnectionId, GameGroups.For(result.GameId));

        // The game broadcast its initial state while we were waiting, possibly before the caller
        // was in the group. Rejoining (idempotent for the creator) broadcasts it again.
        await _gameManager.Ask(new GameManagerMessages.JoinGameRequest(player, result.GameId), AskTimeout);

        return result.GameId;
    }

    /// <summary>
    /// Join (or rejoin) a game and start receiving its updates. Returns true for a player,
    /// false for a spectator, or null (plus a GameNotFound message) if the game does not exist.
    /// </summary>
    public async Task<bool?> Join(string gameId)
    {
        var player = await GetPlayer();

        if (await FindGame(gameId) is null) return null;

        await Groups.AddToGroupAsync(Context.ConnectionId, GameGroups.For(gameId));

        var reply = await _gameManager.Ask(new GameManagerMessages.JoinGameRequest(player, gameId), AskTimeout);
        return reply is GameHostMessages.JoinGameResult result ? result.IsPlayer : null;
    }

    /// <summary>Stop receiving a game's updates.</summary>
    public Task Leave(string gameId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, GameGroups.For(gameId));

    /// <summary>Send a game command. Invalid commands produce a GameError message for the caller.</summary>
    public async Task Send(string gameId, string type, JsonElement payload)
    {
        var player = await GetPlayer();

        if (await FindGame(gameId) is not { } game) return;

        if (!modules.TryGet(game.Tag, out var module))
        {
            await Clients.Caller.SendAsync(GameClientMessages.GameError, $"Game type '{game.Tag}' is not installed");
            return;
        }

        var command = module.ParseCommand(type, payload);
        if (command is null)
        {
            await Clients.Caller.SendAsync(GameClientMessages.GameError, $"Invalid command '{type}'");
            return;
        }

        game.GameActor.Tell(new GameHostMessages.GameCommand(player, command));
    }

    private async Task<GameManagerMessages.GetGameDetails?> FindGame(string gameId)
    {
        var reply = await _gameManager.Ask(new GameManagerMessages.GetGameRequest(gameId), AskTimeout);
        if (reply is GameManagerMessages.GetGameDetails details) return details;

        await Clients.Caller.SendAsync(GameClientMessages.GameNotFound, gameId);
        return null;
    }

    private async Task<Player> GetPlayer()
    {
        var userName = Context.User?.Identity?.Name;
        if (string.IsNullOrEmpty(userName)) throw new HubException("Not signed in");

        return await playerService.AddOrUpdatePlayer(userName, Context.ConnectionId, true);
    }
}
