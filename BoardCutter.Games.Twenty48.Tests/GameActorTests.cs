using System.Text.Json;

using Akka.Actor;

using BoardCutter.Core;
using BoardCutter.Core.Actors;
using BoardCutter.Games.Abstractions;
using BoardCutter.Games.Testing;

using static BoardCutter.Core.Tests.TestDataSetup;

namespace BoardCutter.Games.Twenty48.Tests;

/// <summary>Supplies the deterministic tile placer to the module.</summary>
internal sealed class PredictableServices : IServiceProvider
{
    public object? GetService(Type serviceType) =>
        serviceType == typeof(ITilePlacer) ? new PredictableTilePlacer() : null;
}

[Trait("Category", "UnitTests")]
public class Twenty48ModuleContractTests : GameModuleContractTests<Twenty48Module>
{
    protected override IEnumerable<string> CommandTypes => ["move"];

    protected override IServiceProvider Services => new PredictableServices();
}

[Trait("Category", "UnitTests")]
public class GameActorTests : GameActorTestKit<Twenty48Module>
{
    protected override IServiceProvider Services => new PredictableServices();

    [Fact]
    public void Create_PlacesTwoTiles_AndRuns()
    {
        var writer = CreateTestProbe();
        var game = CreateGame(writer, CreateTestProbe());

        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(GetTestPlayer("p1"), "g1"));

        var created = ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);
        Assert.Equal(GameStatus.Running, created.Details.Status);
        var state = Assert.IsType<PublicVisible>(writer.ExpectMsg<HubWriterMessages.WriteGroupObject>(Timeout).Payload);
        Assert.Equal(2, state.Cells.Length);
        Assert.Equal(0, state.Score);
    }

    [Fact]
    public void Move_MergesTiles_ScoresAndUpdatesLobby()
    {
        var writer = CreateTestProbe();
        var parent = CreateTestProbe();
        var game = CreateGame(writer, parent);
        var player = GetTestPlayer("p1");
        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(player, "g1"));
        ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);
        Drain(writer);

        // The predictable placer puts 2s at (0,0) and (0,1): moving down merges them into a 4.
        game.Tell(new GameHostMessages.GameCommand(player, new Twenty48Commands.Move(Direction.Down)));

        var state = Assert.IsType<PublicVisible>(writer.ExpectMsg<HubWriterMessages.WriteGroupObject>(Timeout).Payload);
        Assert.Equal(4, state.Score);
        Assert.Contains(state.Cells, c => c is { Value: 4, Merged: true, Destroy: false } && c.Point == new Point2D(0, 3));
        Assert.Equal(4, parent.ExpectMsg<GameManagerNotifications.GameUpdated>(Timeout).Details.Score);
    }

    [Fact]
    public void Move_FromAnotherPlayer_IsRejected()
    {
        var writer = CreateTestProbe();
        var game = CreateGame(writer, CreateTestProbe());
        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(GetTestPlayer("p1"), "g1"));
        ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);
        Drain(writer);

        var other = GetTestPlayer("p2");
        game.Tell(new GameHostMessages.GameCommand(other, new Twenty48Commands.Move(Direction.Down)));

        var error = writer.ExpectMsg<HubWriterMessages.WriteClientObject>(Timeout);
        Assert.Equal(GameClientMessages.GameError, error.Message);
        Assert.Equal(other.Id, error.Player.Id);
    }

    [Theory]
    [InlineData("""{"direction":"up"}""", Direction.Up)]
    [InlineData("""{"direction":"Right"}""", Direction.Right)]
    [InlineData("""{"direction":1}""", Direction.Down)]
    public void ParseCommand_Move(string json, Direction expected)
    {
        using var doc = JsonDocument.Parse(json);

        var command = Assert.IsType<Twenty48Commands.Move>(Module.ParseCommand("move", doc.RootElement));
        Assert.Equal(expected, command.Direction);
    }

    [Theory]
    [InlineData("""{"direction":"sideways"}""")]
    [InlineData("""{"direction":9}""")]
    [InlineData("""{"dir":"up"}""")]
    public void ParseCommand_InvalidMove_ReturnsNull(string json)
    {
        using var doc = JsonDocument.Parse(json);

        Assert.Null(Module.ParseCommand("move", doc.RootElement));
    }

    [Fact]
    public void IsGameOver_FullGridWithNoMerges()
    {
        var grid = new Dictionary<int, NumberCell>();
        int[] values = [2, 4];
        for (int y = 0; y < 4; y++)
        for (int x = 0; x < 4; x++)
        {
            var id = grid.Count + 1;
            grid[id] = new NumberCell(id, values[(x + y) % 2], new Point2D(x, y), false, false, false);
        }

        Assert.True(Twenty48Rules.IsGameOver(grid, 4));

        grid[1] = grid[1] with { Value = 4 }; // (0,0) now matches its neighbour at (1,0)
        Assert.False(Twenty48Rules.IsGameOver(grid, 4));
    }
}
