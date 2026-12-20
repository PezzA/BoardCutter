using Akka.Actor;

using BoardCutter.Games.Abstractions;

namespace BoardCutter.Engine;

/// <summary>
/// Creates game actors (as children) from a game-tag → Props map, keeps the registry of running
/// games, and pushes the game list to the lobby whenever a game reports a change.
/// </summary>
public class GameManager : ReceiveActor
{
    private readonly Dictionary<string, Props> _gameActors;
    private readonly IActorRef? _lobbyHubWriter;

    private readonly Dictionary<string, RunningGame> _games = [];
    private readonly Dictionary<IActorRef, string> _gameIdsByActor = [];

    private sealed record RunningGame(IActorRef Actor, string Tag)
    {
        public GameManagerNotifications.BaseGameNotification? Details { get; set; }
    }

    public GameManager(Dictionary<string, Props> gameActors, IActorRef? lobbyHubWriter = null)
    {
        _gameActors = gameActors;
        _lobbyHubWriter = lobbyHubWriter;

        // Game Notifications
        Receive<GameManagerNotifications.GameCreated>(m => SetDetails(m.Details));
        Receive<GameManagerNotifications.GameUpdated>(m => SetDetails(m.Details));
        Receive<GameManagerNotifications.GameEnded>(EndGame);
        Receive<Terminated>(GameTerminated);

        // Generic Game Messages
        Receive<GameManagerMessages.CreateGameRequest>(CreateGameRequest);
        Receive<GameManagerMessages.JoinGameRequest>(JoinGame);
        Receive<GameManagerMessages.GetGameRequest>(GetGame);

        // Lobby Requests
        Receive<GameManagerMessages.GetGameList>(_ => Sender.Tell(GameList()));
    }

    /// <summary>
    /// A game actor that throws is stopped rather than restarted: a restart would silently reset
    /// the game to blank state. The Terminated watch then removes it from the registry.
    /// </summary>
    protected override SupervisorStrategy SupervisorStrategy() =>
        new OneForOneStrategy(_ => Directive.Stop);

    private void GetGame(GameManagerMessages.GetGameRequest message)
    {
        if (!_games.TryGetValue(message.GameId, out var game))
        {
            Sender.Tell(new GameManagerMessages.GameNotFound(message.GameId));
            return;
        }

        Sender.Tell(new GameManagerMessages.GetGameDetails(game.Actor, game.Tag));
    }

    private void SetDetails(GameManagerNotifications.BaseGameNotification details)
    {
        if (!_games.TryGetValue(details.Id, out var game)) return;

        game.Details = details;
        BroadcastGameListToLobby();
    }

    private void EndGame(GameManagerNotifications.GameEnded message)
    {
        if (!_games.TryGetValue(message.Details.Id, out var game)) return;

        // Messages the game sent before GameEnded (e.g. its final state) are already queued
        // ahead of the stop, so clients still receive them.
        Context.Stop(game.Actor);
        Remove(message.Details.Id, game.Actor);
    }

    private void GameTerminated(Terminated message)
    {
        if (_gameIdsByActor.TryGetValue(message.ActorRef, out var gameId))
        {
            Remove(gameId, message.ActorRef);
        }
    }

    private void Remove(string gameId, IActorRef actor)
    {
        _games.Remove(gameId);
        _gameIdsByActor.Remove(actor);
        BroadcastGameListToLobby();
    }

    private void CreateGameRequest(GameManagerMessages.CreateGameRequest message)
    {
        if (!_gameActors.TryGetValue(message.GameTag, out Props? props))
        {
            Sender.Tell(new GameManagerMessages.CreateGameResult(false, null, $"Unknown game type '{message.GameTag}'"));
            return;
        }

        var gameId = Guid.NewGuid().ToString();

        var gameActor = Context.ActorOf(props, $"{Uri.EscapeDataString(message.GameTag)}-{gameId}");
        Context.Watch(gameActor);

        _games.Add(gameId, new RunningGame(gameActor, message.GameTag));
        _gameIdsByActor.Add(gameActor, gameId);

        gameActor.Tell(new GameManagerMessages.CreateGameSpecificRequest(message.Player, gameId));

        Sender.Tell(new GameManagerMessages.CreateGameResult(true, gameId, null));
    }

    private void JoinGame(GameManagerMessages.JoinGameRequest message)
    {
        if (!_games.TryGetValue(message.GameId, out var game))
        {
            Sender.Tell(new GameManagerMessages.GameNotFound(message.GameId));
            return;
        }

        // Forward so the game's reply goes to the original requester.
        game.Actor.Forward(message);
    }

    private GameManagerNotifications.BaseGameNotification[] GameList() =>
        _games.Values.Select(g => g.Details).OfType<GameManagerNotifications.BaseGameNotification>().ToArray();

    private void BroadcastGameListToLobby()
    {
        _lobbyHubWriter?.Tell(new HubWriterMessages.WriteGroupObject(
            "GameLobby",
            "GameListUpdated",
            GameList()));
    }
}
