using Akka.Actor;

using BoardCutter.Core;
using BoardCutter.Core.Actors;
using BoardCutter.Core.Players;

namespace BoardCutter.Games.Abstractions;

/// <summary>
/// Base class for game actors. Handles creation, joining, command routing, resyncs, lobby
/// notifications and client output, so a game only implements its rules:
/// <list type="bullet">
/// <item><see cref="GetPublicState"/>: what every client in the game sees.</item>
/// <item><see cref="OnCommand"/>: apply a command from a player.</item>
/// <item>Optionally <see cref="OnCreated"/>, <see cref="OnPlayerJoined"/>, <see cref="Score"/>, <see cref="Title"/>.</item>
/// </list>
/// Call <see cref="StateChanged"/> after a command changes state, and <see cref="EndGame"/> when the game is over.
/// </summary>
public abstract class GameActorBase : ReceiveActor
{
    private readonly List<Player> _players = [];

    protected GameActorBase(IActorRef clientWriter, GameInfo info)
    {
        ClientWriter = clientWriter;
        Info = info;

        Receive<GameManagerMessages.CreateGameSpecificRequest>(HandleCreate);
        Receive<GameManagerMessages.JoinGameRequest>(HandleJoin);
        Receive<GameHostMessages.GameCommand>(HandleCommand);
        Receive<GameHostMessages.Resync>(_ => BroadcastState());
    }

    protected IActorRef ClientWriter { get; }

    protected GameInfo Info { get; }

    protected string GameId { get; private set; } = string.Empty;

    protected Player? Owner => _players.Count > 0 ? _players[0] : null;

    protected IReadOnlyList<Player> Players => _players;

    protected GameStatus Status { get; set; } = GameStatus.SettingUp;

    /// <summary>Score shown in the lobby. Override if the game has one.</summary>
    protected virtual int Score => 0;

    /// <summary>Title shown in the lobby.</summary>
    protected virtual string Title => Info.DisplayName;

    /// <summary>The state every client in the game sees. Must be JSON-serializable.</summary>
    protected abstract object GetPublicState();

    /// <summary>Apply a command from a player. Only called for players (not spectators) while the game is not complete.</summary>
    protected abstract void OnCommand(Player player, object command);

    /// <summary>Called once after the creator has been added. Default: start running if one player is enough.</summary>
    protected virtual void OnCreated()
    {
        if (Info.MinPlayers <= 1) Status = GameStatus.Running;
    }

    /// <summary>Called after a new player joins. Default: start running once MinPlayers is reached.</summary>
    protected virtual void OnPlayerJoined(Player player)
    {
        if (Status == GameStatus.SettingUp && _players.Count >= Info.MinPlayers) Status = GameStatus.Running;
    }

    protected bool IsPlayer(Player player) => _players.Any(p => p.Id == player.Id);

    /// <summary>Send a message to everyone in this game's SignalR group (players and spectators).</summary>
    protected void Broadcast(string method, object payload) =>
        ClientWriter.Tell(new HubWriterMessages.WriteGroupObject(GameGroups.For(GameId), method, payload));

    protected void BroadcastState() => Broadcast(GameClientMessages.GameState, GetPublicState());

    /// <summary>Send a message to one player only (e.g. private information such as a hand of cards).</summary>
    protected void SendTo(Player player, string method, object payload) =>
        ClientWriter.Tell(new HubWriterMessages.WriteClientObject(player, method, payload));

    protected void SendError(Player player, string error) => SendTo(player, GameClientMessages.GameError, error);

    /// <summary>Broadcast the new state and update the lobby.</summary>
    protected void StateChanged()
    {
        BroadcastState();
        Context.Parent.Tell(new GameManagerNotifications.GameUpdated(Describe()));
    }

    /// <summary>
    /// Mark the game complete, broadcast the final state and tell the manager, which then stops this actor.
    /// Nothing should be sent after calling this.
    /// </summary>
    protected void EndGame()
    {
        Status = GameStatus.Complete;
        BroadcastState();
        Context.Parent.Tell(new GameManagerNotifications.GameEnded(Describe()));
    }

    protected GameManagerNotifications.BaseGameNotification Describe() =>
        new(GameId, Title, Info.Tag, Status, _players.ToArray(), Score);

    private void HandleCreate(GameManagerMessages.CreateGameSpecificRequest message)
    {
        GameId = message.GameId;
        _players.Add(message.Player);

        OnCreated();

        Sender.Tell(new GameManagerNotifications.GameCreated(Describe()));
        BroadcastState();
    }

    private void HandleJoin(GameManagerMessages.JoinGameRequest message)
    {
        if (IsPlayer(message.Player))
        {
            Sender.Tell(new GameHostMessages.JoinGameResult(true));
            BroadcastState();
            return;
        }

        if (_players.Count >= Info.MaxPlayers || Status == GameStatus.Complete)
        {
            Sender.Tell(new GameHostMessages.JoinGameResult(false));
            BroadcastState();
            return;
        }

        _players.Add(message.Player);
        Sender.Tell(new GameHostMessages.JoinGameResult(true));

        OnPlayerJoined(message.Player);
        StateChanged();
    }

    private void HandleCommand(GameHostMessages.GameCommand message)
    {
        if (!IsPlayer(message.Player))
        {
            SendError(message.Player, "Only players in this game can do that");
            return;
        }

        if (Status == GameStatus.Complete)
        {
            SendError(message.Player, "The game is over");
            return;
        }

        OnCommand(message.Player, message.Command);
    }
}
