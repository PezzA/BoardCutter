using Akka.Actor;
using Akka.TestKit;

using BoardCutter.Core;
using BoardCutter.Core.Actors;
using BoardCutter.Core.Players;
using BoardCutter.Games.Abstractions;
using BoardCutter.Games.Testing;

using static BoardCutter.Core.Tests.TestDataSetup;

namespace BoardCutter.Games.TicTacToe.Tests;

[Trait("Category", "UnitTests")]
public class TicTacToeModuleContractTests : GameModuleContractTests<TicTacToeModule>
{
    protected override IEnumerable<string> CommandTypes => ["play"];
}

[Trait("Category", "UnitTests")]
public class TicTacToeActorTests : GameActorTestKit<TicTacToeModule>
{
    private (IActorRef Game, Player X, Player O) StartGame(TestProbe writer, TestProbe parent)
    {
        var game = CreateGame(writer, parent);
        var x = GetTestPlayer("x");
        var o = GetTestPlayer("o");

        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(x, "g1"));
        ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);
        game.Tell(new GameManagerMessages.JoinGameRequest(o, "g1"));
        Assert.True(ExpectMsg<GameHostMessages.JoinGameResult>(Timeout).IsPlayer);

        Drain(writer);
        Drain(parent);
        return (game, x, o);
    }

    private TicTacToeState NextState(TestProbe writer) =>
        Assert.IsType<TicTacToeState>(writer.ExpectMsg<HubWriterMessages.WriteGroupObject>(Timeout).Payload);

    [Fact]
    public void Create_WaitsForSecondPlayer()
    {
        var writer = CreateTestProbe();
        var game = CreateGame(writer, CreateTestProbe());

        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(GetTestPlayer("x"), "g1"));

        Assert.Equal(GameStatus.SettingUp, ExpectMsg<GameManagerNotifications.GameCreated>(Timeout).Details.Status);
        Assert.Equal(GameStatus.SettingUp, NextState(writer).Status);
    }

    [Fact]
    public void Move_BeforeOpponentJoins_IsRejected()
    {
        var writer = CreateTestProbe();
        var game = CreateGame(writer, CreateTestProbe());
        var x = GetTestPlayer("x");
        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(x, "g1"));
        ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);
        Drain(writer);

        game.Tell(new GameHostMessages.GameCommand(x, new TicTacToeCommands.Play(4)));

        Assert.Equal(GameClientMessages.GameError, writer.ExpectMsg<HubWriterMessages.WriteClientObject>(Timeout).Message);
    }

    [Fact]
    public void SecondPlayerJoining_StartsTheGame()
    {
        var writer = CreateTestProbe();
        var parent = CreateTestProbe();
        var game = CreateGame(writer, parent);
        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(GetTestPlayer("x"), "g1"));
        ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);
        Drain(writer);

        game.Tell(new GameManagerMessages.JoinGameRequest(GetTestPlayer("o"), "g1"));

        ExpectMsg<GameHostMessages.JoinGameResult>(Timeout);
        var state = NextState(writer);
        Assert.Equal(GameStatus.Running, state.Status);
        Assert.Equal(["user-x", "user-o"], state.Players);
        Assert.Equal(GameStatus.Running, parent.ExpectMsg<GameManagerNotifications.GameUpdated>(Timeout).Details.Status);
    }

    [Fact]
    public void ThirdVisitor_IsASpectator()
    {
        var writer = CreateTestProbe();
        var (game, _, _) = StartGame(writer, CreateTestProbe());

        game.Tell(new GameManagerMessages.JoinGameRequest(GetTestPlayer("spectator"), "g1"));

        Assert.False(ExpectMsg<GameHostMessages.JoinGameResult>(Timeout).IsPlayer);
    }

    [Fact]
    public void Move_MarksCell_AndPassesTurn()
    {
        var writer = CreateTestProbe();
        var (game, x, _) = StartGame(writer, CreateTestProbe());

        game.Tell(new GameHostMessages.GameCommand(x, new TicTacToeCommands.Play(4)));

        var state = NextState(writer);
        Assert.Equal(0, state.Board[4]);
        Assert.Equal(1, state.CurrentTurn);
    }

    [Fact]
    public void Move_OutOfTurn_IsRejected()
    {
        var writer = CreateTestProbe();
        var (game, _, o) = StartGame(writer, CreateTestProbe());

        game.Tell(new GameHostMessages.GameCommand(o, new TicTacToeCommands.Play(0)));

        var error = writer.ExpectMsg<HubWriterMessages.WriteClientObject>(Timeout);
        Assert.Equal(GameClientMessages.GameError, error.Message);
        Assert.Equal(o.Id, error.Player.Id);
    }

    [Fact]
    public void Move_OnTakenCell_IsRejected()
    {
        var writer = CreateTestProbe();
        var (game, x, o) = StartGame(writer, CreateTestProbe());
        game.Tell(new GameHostMessages.GameCommand(x, new TicTacToeCommands.Play(4)));
        NextState(writer);

        game.Tell(new GameHostMessages.GameCommand(o, new TicTacToeCommands.Play(4)));

        Assert.Equal(GameClientMessages.GameError, writer.ExpectMsg<HubWriterMessages.WriteClientObject>(Timeout).Message);
    }

    [Fact]
    public void ThreeInARow_WinsAndEndsTheGame()
    {
        var writer = CreateTestProbe();
        var parent = CreateTestProbe();
        var (game, x, o) = StartGame(writer, parent);

        // X: 0, 1, 2 (top row). O: 3, 4.
        foreach (var (player, cell) in new[] { (x, 0), (o, 3), (x, 1), (o, 4), (x, 2) })
        {
            game.Tell(new GameHostMessages.GameCommand(player, new TicTacToeCommands.Play(cell)));
        }

        TicTacToeState state;
        do state = NextState(writer); while (state.Status != GameStatus.Complete);

        Assert.Equal(0, state.Winner);
        Assert.Equal([0, 1, 2], state.WinningLine);
        parent.FishForMessage(m => m is GameManagerNotifications.GameEnded, Timeout);
    }

    [Fact]
    public void FullBoardWithoutLine_IsADraw()
    {
        var writer = CreateTestProbe();
        var (game, x, o) = StartGame(writer, CreateTestProbe());

        // X O X / X O O / O X X
        foreach (var (player, cell) in new[]
                 { (x, 0), (o, 1), (x, 2), (o, 4), (x, 3), (o, 5), (x, 7), (o, 6), (x, 8) })
        {
            game.Tell(new GameHostMessages.GameCommand(player, new TicTacToeCommands.Play(cell)));
        }

        TicTacToeState state;
        do state = NextState(writer); while (state.Status != GameStatus.Complete);

        Assert.Null(state.Winner);
        Assert.Null(state.WinningLine);
    }
}

public class TicTacToeRulesTests
{
    private const int E = TicTacToeRules.Empty;

    [Theory]
    [InlineData(-1, false)]
    [InlineData(9, false)]
    [InlineData(0, false)] // taken
    [InlineData(1, true)]
    public void IsLegalMove(int cell, bool expected)
    {
        int[] board = [0, E, E, E, E, E, E, E, E];
        Assert.Equal(expected, TicTacToeRules.IsLegalMove(board, cell));
    }

    public static TheoryData<int[], int[]?> Lines => new()
    {
        { [E, E, E, E, E, E, E, E, E], null },
        { [1, 1, 1, E, 0, 0, E, E, 0], [0, 1, 2] },
        { [0, 1, E, 0, 1, E, 0, E, E], [0, 3, 6] },
        { [E, E, 1, E, 1, E, 1, 0, 0], [2, 4, 6] },
        { [0, 1, 0, 0, 1, 1, 1, 0, 0], null },
    };

    [Theory]
    [MemberData(nameof(Lines))]
    public void WinningLine(int[] board, int[]? expected) =>
        Assert.Equal(expected, TicTacToeRules.WinningLine(board));
}
