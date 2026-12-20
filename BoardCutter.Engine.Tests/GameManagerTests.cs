using Akka.Actor;
using Akka.TestKit.Xunit2;

using BoardCutter.Engine;
using BoardCutter.Games.Abstractions;

using static BoardCutter.Games.Testing.TestDataSetup;

namespace BoardCutter.Engine.Tests;

[Trait("Category", "UnitTests")]
public class GameManagerTests : TestKit
{
    private readonly TimeSpan _timeout = TimeSpan.FromSeconds(1);

    /// <summary>Stands in for a game actor: forwards everything it receives to a probe.</summary>
    private class ForwardingActor : ReceiveActor
    {
        public ForwardingActor(IActorRef target) => ReceiveAny(target.Forward);
    }

    private (IActorRef manager, Akka.TestKit.TestProbe gameProbe, Akka.TestKit.TestProbe lobbyProbe) CreateManager()
    {
        var gameProbe = CreateTestProbe();
        var lobbyProbe = CreateTestProbe();
        var games = new Dictionary<string, Props>
        {
            { "test", Props.Create(() => new ForwardingActor(gameProbe)) }
        };

        var manager = Sys.ActorOf(Props.Create(() => new GameManager(games, lobbyProbe)));
        return (manager, gameProbe, lobbyProbe);
    }

    [Fact]
    public void CreateGame_KnownTag_RepliesWithIdAndInitialisesGameActor()
    {
        var (manager, gameProbe, _) = CreateManager();
        var player = GetTestPlayer("p1");

        manager.Tell(new GameManagerMessages.CreateGameRequest(player, "test"));

        var result = ExpectMsg<GameManagerMessages.CreateGameResult>(_timeout);
        Assert.True(result.Success);
        Assert.False(string.IsNullOrEmpty(result.GameId));

        var init = gameProbe.ExpectMsg<GameManagerMessages.CreateGameSpecificRequest>(_timeout);
        Assert.Equal(result.GameId, init.GameId);
        Assert.Equal(player.Id, init.Player.Id);
    }

    [Fact]
    public void CreateGame_UnknownTag_RepliesFailure_AndKeepsExistingGames()
    {
        var (manager, _, _) = CreateManager();
        var player = GetTestPlayer("p1");

        manager.Tell(new GameManagerMessages.CreateGameRequest(player, "test"));
        var existing = ExpectMsg<GameManagerMessages.CreateGameResult>(_timeout);

        manager.Tell(new GameManagerMessages.CreateGameRequest(player, "no-such-game"));
        var failed = ExpectMsg<GameManagerMessages.CreateGameResult>(_timeout);
        Assert.False(failed.Success);
        Assert.Null(failed.GameId);
        Assert.Contains("no-such-game", failed.Error);

        // The manager must not have restarted: the first game is still registered.
        manager.Tell(new GameManagerMessages.GetGameRequest(existing.GameId!));
        ExpectMsg<GameManagerMessages.GetGameDetails>(_timeout);
    }

    [Fact]
    public void GetGame_UnknownId_RepliesGameNotFound()
    {
        var (manager, _, _) = CreateManager();

        manager.Tell(new GameManagerMessages.GetGameRequest("missing"));

        var reply = ExpectMsg<GameManagerMessages.GameNotFound>(_timeout);
        Assert.Equal("missing", reply.GameId);
    }

    private string CreateGame(IActorRef manager, Akka.TestKit.TestProbe gameProbe)
    {
        manager.Tell(new GameManagerMessages.CreateGameRequest(GetTestPlayer("p1"), "test"));
        var gameId = ExpectMsg<GameManagerMessages.CreateGameResult>(_timeout).GameId!;
        gameProbe.ExpectMsg<GameManagerMessages.CreateGameSpecificRequest>(_timeout);
        return gameId;
    }

    private static GameManagerNotifications.BaseGameNotification Details(string id) =>
        new(id, "Test", "test", GameStatus.Running, [GetTestPlayer("p1")], 0);

    [Fact]
    public void GameCreatedNotification_BroadcastsGameListToLobby()
    {
        var (manager, gameProbe, lobbyProbe) = CreateManager();
        var gameId = CreateGame(manager, gameProbe);

        manager.Tell(new GameManagerNotifications.GameCreated(Details(gameId)));

        var write = lobbyProbe.ExpectMsg<HubWriterMessages.WriteGroupObject>(_timeout);
        Assert.Equal("GameLobby", write.GroupId);
        Assert.Equal("GameListUpdated", write.Message);
        var list = Assert.IsType<GameManagerNotifications.BaseGameNotification[]>(write.Payload);
        Assert.Equal(gameId, Assert.Single(list).Id);
    }

    [Fact]
    public void GetGame_ReturnsActorAndTag()
    {
        var (manager, gameProbe, _) = CreateManager();
        var gameId = CreateGame(manager, gameProbe);

        manager.Tell(new GameManagerMessages.GetGameRequest(gameId));

        Assert.Equal("test", ExpectMsg<GameManagerMessages.GetGameDetails>(_timeout).Tag);
    }

    [Fact]
    public void JoinGame_IsForwardedWithOriginalSender()
    {
        var (manager, gameProbe, _) = CreateManager();
        var gameId = CreateGame(manager, gameProbe);

        manager.Tell(new GameManagerMessages.JoinGameRequest(GetTestPlayer("p2"), gameId));

        gameProbe.ExpectMsg<GameManagerMessages.JoinGameRequest>(_timeout);
        Assert.Equal(TestActor, gameProbe.LastSender);
    }

    [Fact]
    public void JoinGame_UnknownId_RepliesGameNotFound()
    {
        var (manager, _, _) = CreateManager();

        manager.Tell(new GameManagerMessages.JoinGameRequest(GetTestPlayer("p2"), "missing"));

        ExpectMsg<GameManagerMessages.GameNotFound>(_timeout);
    }

    [Fact]
    public void GameEnded_RemovesGame()
    {
        var (manager, gameProbe, lobbyProbe) = CreateManager();
        var gameId = CreateGame(manager, gameProbe);

        manager.Tell(new GameManagerNotifications.GameEnded(Details(gameId)));

        var write = lobbyProbe.ExpectMsg<HubWriterMessages.WriteGroupObject>(_timeout);
        Assert.Empty(Assert.IsType<GameManagerNotifications.BaseGameNotification[]>(write.Payload));
        manager.Tell(new GameManagerMessages.GetGameRequest(gameId));
        ExpectMsg<GameManagerMessages.GameNotFound>(_timeout);
    }

    private class ThrowingGame : ReceiveActor
    {
        public ThrowingGame()
        {
            Receive<GameManagerMessages.CreateGameSpecificRequest>(_ => { });
            Receive<string>(_ => throw new InvalidOperationException("boom"));
        }
    }

    [Fact]
    public void CrashedGame_IsStoppedAndRemoved_NotRestarted()
    {
        var lobbyProbe = CreateTestProbe();
        var manager = Sys.ActorOf(Props.Create(() => new GameManager(
            new Dictionary<string, Props> { { "boom", Props.Create<ThrowingGame>() } }, lobbyProbe)));
        manager.Tell(new GameManagerMessages.CreateGameRequest(GetTestPlayer("p1"), "boom"));
        var gameId = ExpectMsg<GameManagerMessages.CreateGameResult>(_timeout).GameId!;
        manager.Tell(new GameManagerMessages.GetGameRequest(gameId));
        var game = ExpectMsg<GameManagerMessages.GetGameDetails>(_timeout).GameActor;
        Watch(game);

        EventFilter.Exception<InvalidOperationException>().ExpectOne(() => game.Tell("crash"));

        ExpectTerminated(game, _timeout);
        lobbyProbe.ExpectMsg<HubWriterMessages.WriteGroupObject>(_timeout);
        manager.Tell(new GameManagerMessages.GetGameRequest(gameId));
        ExpectMsg<GameManagerMessages.GameNotFound>(_timeout);
    }
}
