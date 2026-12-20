using Akka.Actor;

namespace BoardCutter.Core.Actors;

public class GameManager : ReceiveActor
{
    private readonly Dictionary<string, Props> _gameActors;
    private readonly IActorRef? _lobbyHubWriter;

    private readonly Dictionary<string, IActorRef> _gameActorList = [];
    private readonly Dictionary<string, GameManagerNotifications.BaseGameNotification> _gameDataList = [];

    public GameManager(Dictionary<string, Props> gameActors, IActorRef? lobbyHubWriter = null)
    {
        _gameActors = gameActors;
        _lobbyHubWriter = lobbyHubWriter;

        // Game Notifications
        Receive<GameManagerNotifications.GameCreated>(GameCreated);
        Receive<GameManagerNotifications.GameUpdated>(UpdateGame);
        ReceiveAsync<GameManagerNotifications.GameEnded>(EndGame);

        // Generic Game Messages
        Receive<GameManagerMessages.CreateGameRequest>(CreateGameRequest);
        Receive<GameManagerMessages.JoinGameRequest>(JoinGame);
        Receive<GameManagerMessages.GetGameRequest>(GetGame);

        // Lobby Requests
        Receive<GameManagerMessages.GetGameList>(GetGameList);
    }

    private void GetGame(GameManagerMessages.GetGameRequest message)
    {
        if (!_gameActorList.TryGetValue(message.GameId, out IActorRef? value))
        {
            Sender.Tell(new GameManagerMessages.GameNotFound(message.GameId));
            return;
        }

        Sender.Tell(new GameManagerMessages.GetGameDetails(value));
    }

    private void GameCreated(GameManagerNotifications.GameCreated message)
    {
        _gameDataList[message.Details.Id] = message.Details;
        BroadcastGameListToLobby();
    }

    private async Task EndGame(GameManagerNotifications.GameEnded message)
    {
        var id = message.Details.Id;
        if (!_gameDataList.ContainsKey(id))
        {
            return;
        }

        await _gameActorList[id].GracefulStop(TimeSpan.FromSeconds(10));
        _gameActorList.Remove(id);
        _gameDataList.Remove(id);
        BroadcastGameListToLobby();
    }

    private void GetGameList(GameManagerMessages.GetGameList message)
    {
        var gameList = _gameDataList.Select(entry => entry.Value).ToArray();

        Sender.Tell(gameList);
    }

    private void UpdateGame(GameManagerNotifications.GameUpdated message)
    {
        _gameDataList[message.Details.Id] = message.Details;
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

        _gameActorList.Add(gameId, gameActor);

        gameActor.Tell(new GameManagerMessages.CreateGameSpecificRequest(message.Player, gameId));

        Sender.Tell(new GameManagerMessages.CreateGameResult(true, gameId, null));
    }

    private void JoinGame(GameManagerMessages.JoinGameRequest message)
    {
        if (!_gameActorList.TryGetValue(message.GameId, out IActorRef? gameActor))
        {
            return;
        }

        gameActor.Tell(message);
    }

    private void BroadcastGameListToLobby()
    {
        if (_lobbyHubWriter == null) return;

        var gameList = _gameDataList.Select(entry => entry.Value).ToArray();
        _lobbyHubWriter.Tell(new HubWriterMessages.WriteGroupObject(
            "GameLobby",
            "GameListUpdated",
            gameList));
    }
}