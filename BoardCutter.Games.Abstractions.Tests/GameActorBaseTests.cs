using Akka.Actor;
using Akka.TestKit;

using BoardCutter.Core;
using BoardCutter.Core.Actors;
using BoardCutter.Games.Testing;

using static BoardCutter.Core.Tests.TestDataSetup;

namespace BoardCutter.Games.Abstractions.Tests;

[Trait("Category", "UnitTests")]
public class CounterModuleContractTests : GameModuleContractTests<CounterModule>
{
    protected override IEnumerable<string> CommandTypes => ["increment"];
}

[Trait("Category", "UnitTests")]
public class GameActorBaseTests : GameActorTestKit<CounterModule>
{
    private (IActorRef game, TestProbe writer, TestProbe parent) StartGame()
    {
        var writer = CreateTestProbe();
        var parent = CreateTestProbe();
        var game = CreateGame(writer, parent);
        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(GetTestPlayer("p1"), "g1"));
        ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);
        Drain(writer);
        return (game, writer, parent);
    }

    [Fact]
    public void Create_WithMinPlayersTwo_StaysInSetup()
    {
        var game = CreateGame(CreateTestProbe(), CreateTestProbe());
        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(GetTestPlayer("p1"), "g1"));

        var created = ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);
        Assert.Equal(GameStatus.SettingUp, created.Details.Status);
    }

    [Fact]
    public void Join_SecondPlayer_StartsGameAndUpdatesLobby()
    {
        var (game, writer, parent) = StartGame();

        game.Tell(new GameManagerMessages.JoinGameRequest(GetTestPlayer("p2"), "g1"));

        Assert.True(ExpectMsg<GameHostMessages.JoinGameResult>(Timeout).IsPlayer);
        var updated = parent.ExpectMsg<GameManagerNotifications.GameUpdated>(Timeout);
        Assert.Equal(GameStatus.Running, updated.Details.Status);
        Assert.Equal(2, updated.Details.Players.Length);
        writer.FishForMessage<HubWriterMessages.WriteGroupObject>(m => m.Message == GameClientMessages.GameState, Timeout);
    }

    [Fact]
    public void Join_WhenFull_JoinsAsSpectator_AndCannotCommand()
    {
        var (game, writer, parent) = StartGame();
        game.Tell(new GameManagerMessages.JoinGameRequest(GetTestPlayer("p2"), "g1"));
        ExpectMsg<GameHostMessages.JoinGameResult>(Timeout);
        parent.ExpectMsg<GameManagerNotifications.GameUpdated>(Timeout);

        var spectator = GetTestPlayer("p3");
        game.Tell(new GameManagerMessages.JoinGameRequest(spectator, "g1"));
        Assert.False(ExpectMsg<GameHostMessages.JoinGameResult>(Timeout).IsPlayer);
        parent.ExpectNoMsg(TimeSpan.FromMilliseconds(100));

        Drain(writer);
        game.Tell(new GameHostMessages.GameCommand(spectator, new CounterModule.Increment()));
        var error = writer.FishForMessage<HubWriterMessages.WriteClientObject>(m => m.Message == GameClientMessages.GameError, Timeout);
        Assert.Equal(spectator.Id, error.Player.Id);
    }

    [Fact]
    public void Rejoin_ExistingPlayer_IsStillAPlayer()
    {
        var (game, _, parent) = StartGame();

        game.Tell(new GameManagerMessages.JoinGameRequest(GetTestPlayer("p1"), "g1"));

        Assert.True(ExpectMsg<GameHostMessages.JoinGameResult>(Timeout).IsPlayer);
        parent.ExpectNoMsg(TimeSpan.FromMilliseconds(100));
    }

    [Fact]
    public void EndGame_BroadcastsFinalState_ThenNotifiesManager()
    {
        var (game, writer, parent) = StartGame();
        var p1 = GetTestPlayer("p1");
        game.Tell(new GameManagerMessages.JoinGameRequest(GetTestPlayer("p2"), "g1"));
        ExpectMsg<GameHostMessages.JoinGameResult>(Timeout);
        parent.ExpectMsg<GameManagerNotifications.GameUpdated>(Timeout);

        game.Tell(new GameHostMessages.GameCommand(p1, new CounterModule.Increment()));
        game.Tell(new GameHostMessages.GameCommand(p1, new CounterModule.Increment()));
        parent.ExpectMsg<GameManagerNotifications.GameUpdated>(Timeout);
        parent.ExpectMsg<GameManagerNotifications.GameUpdated>(Timeout);
        Drain(writer);

        game.Tell(new GameHostMessages.GameCommand(p1, new CounterModule.Increment()));

        var finalState = writer.ExpectMsg<HubWriterMessages.WriteGroupObject>(Timeout);
        Assert.Equal(GameClientMessages.GameState, finalState.Message);
        var ended = parent.ExpectMsg<GameManagerNotifications.GameEnded>(Timeout);
        Assert.Equal(GameStatus.Complete, ended.Details.Status);
        Assert.Equal(3, ended.Details.Score);

        // Further commands are rejected.
        game.Tell(new GameHostMessages.GameCommand(p1, new CounterModule.Increment()));
        writer.FishForMessage<HubWriterMessages.WriteClientObject>(m => m.Message == GameClientMessages.GameError, Timeout);
    }
}
