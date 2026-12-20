using System.Text.Json;
using System.Text.RegularExpressions;

using Akka.Actor;

using BoardCutter.Core.Actors;
using BoardCutter.Games.Abstractions;

using static BoardCutter.Core.Tests.TestDataSetup;

namespace BoardCutter.Games.Testing;

/// <summary>
/// Checks every game module must pass. In a game's test project:
/// <code>public class MyGameContractTests : GameModuleContractTests&lt;MyGameModule&gt; { }</code>
/// Override <see cref="CommandTypes"/> so malformed payloads are tried against each command type.
/// </summary>
public abstract partial class GameModuleContractTests<TModule> : GameActorTestKit<TModule> where TModule : IGameModule, new()
{
    /// <summary>The command types the module accepts.</summary>
    protected virtual IEnumerable<string> CommandTypes => [];

    [GeneratedRegex("^[a-z0-9][a-z0-9-]*$")]
    private static partial Regex TagPattern();

    [Fact]
    public void Info_IsValid()
    {
        var info = Module.Info;
        Assert.Matches(TagPattern(), info.Tag);
        Assert.False(string.IsNullOrWhiteSpace(info.DisplayName));
        Assert.InRange(info.MinPlayers, 1, info.MaxPlayers);
    }

    [Fact]
    public void Create_RepliesGameCreated_AndBroadcastsState()
    {
        var writer = CreateTestProbe();
        var game = CreateGame(writer, CreateTestProbe());
        var player = GetTestPlayer("creator");

        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(player, "game-1"));

        var created = ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);
        Assert.Equal("game-1", created.Details.Id);
        Assert.Equal(Module.Info.Tag, created.Details.Tag);
        Assert.Contains(created.Details.Players, p => p.Id == player.Id);

        var state = writer.FishForMessage<HubWriterMessages.WriteGroupObject>(
            m => m.Message == GameClientMessages.GameState, Timeout);
        Assert.Equal(GameGroups.For("game-1"), state.GroupId);
        Assert.NotNull(state.Payload);
        JsonSerializer.Serialize(state.Payload); // must be serializable for SignalR
    }

    [Fact]
    public void Resync_BroadcastsState()
    {
        var writer = CreateTestProbe();
        var game = CreateGame(writer, CreateTestProbe());
        var player = GetTestPlayer("creator");
        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(player, "game-1"));
        ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);
        Drain(writer);

        game.Tell(new GameHostMessages.Resync(player));

        writer.FishForMessage<HubWriterMessages.WriteGroupObject>(
            m => m.Message == GameClientMessages.GameState, Timeout);
    }

    [Fact]
    public void Command_FromNonPlayer_IsRejected()
    {
        var writer = CreateTestProbe();
        var game = CreateGame(writer, CreateTestProbe());
        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(GetTestPlayer("creator"), "game-1"));
        ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);

        var outsider = GetTestPlayer("outsider");
        game.Tell(new GameHostMessages.GameCommand(outsider, new object()));

        var error = writer.FishForMessage<HubWriterMessages.WriteClientObject>(
            m => m.Message == GameClientMessages.GameError, Timeout);
        Assert.Equal(outsider.Id, error.Player.Id);
    }

    [Fact]
    public void ParseCommand_UnknownOrMalformed_ReturnsNullWithoutThrowing()
    {
        string[] payloads = ["{}", "123", "null", "\"text\"", "[]", "{\"unexpected\":true}"];

        foreach (var json in payloads)
        {
            using var doc = JsonDocument.Parse(json);
            Assert.Null(Module.ParseCommand("__no_such_command__", doc.RootElement));

            foreach (var type in CommandTypes)
            {
                // Malformed payloads for a known type may parse or return null, but must not throw.
                Module.ParseCommand(type, doc.RootElement);
            }
        }
    }
}
