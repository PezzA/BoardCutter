using Akka.Actor;
using Akka.TestKit.Xunit2;

using static BoardCutter.Core.Tests.TestDataSetup;

namespace BoardCutter.Core.Actors.Tests;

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

    [Fact]
    public void GameCreatedNotification_BroadcastsGameListToLobby()
    {
        var (manager, _, lobbyProbe) = CreateManager();
        var details = new GameManagerNotifications.BaseGameNotification(
            "g1", "Test", "test", GameStatus.Running, [GetTestPlayer("p1")], 0);

        manager.Tell(new GameManagerNotifications.GameCreated(details));

        var write = lobbyProbe.ExpectMsg<HubWriterMessages.WriteGroupObject>(_timeout);
        Assert.Equal("GameLobby", write.GroupId);
        Assert.Equal("GameListUpdated", write.Message);
        var list = Assert.IsType<GameManagerNotifications.BaseGameNotification[]>(write.Payload);
        Assert.Single(list);
    }
}
