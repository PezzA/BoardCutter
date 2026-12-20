# Game module templates

Placeholders:
- `{{Game}}`: PascalCase;
- `{{tag}}`: lowercase tag;
- `{{Display}}`: display name.

The examples are for a turn-based multiplayer game. For a single-player game, set `MaxPlayers: 1` and drop the turn handling.

## A. Projects

`BoardCutter.Games.{{Game}}/BoardCutter.Games.{{Game}}.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <ItemGroup>
    <ProjectReference Include="..\BoardCutter.Games.Abstractions\BoardCutter.Games.Abstractions.csproj" />
  </ItemGroup>

</Project>
```

`BoardCutter.Games.{{Game}}.Tests/BoardCutter.Games.{{Game}}.Tests.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <ItemGroup>
    <ProjectReference Include="..\BoardCutter.Games.Testing\BoardCutter.Games.Testing.csproj" />
    <ProjectReference Include="..\BoardCutter.Games.{{Game}}\BoardCutter.Games.{{Game}}.csproj" />
  </ItemGroup>

</Project>
```

Settings and versions come from the repo's shared files:
- `Directory.Build.props` sets the target framework and nullable, and gives every `*.Tests` project xUnit and the test runner.
- `Directory.Packages.props` holds every package version. A `PackageReference` never has a `Version` attribute.

`BoardCutter.Games.Testing` brings in Akka.TestKit, the contract tests and `TestDataSetup`.

## B. Module (`{{Game}}Module.cs`)

```csharp
using System.Text.Json;

using Akka.Actor;

using BoardCutter.Games.Abstractions;

namespace BoardCutter.Games.{{Game}};

/// <summary>Client → server commands. Each comment documents the wire format.</summary>
public static class {{Game}}Commands
{
    /// <summary>"play" with payload <c>{ "cell": 0-8 }</c>.</summary>
    public record Play(int Cell);
}

public class {{Game}}Module : IGameModule
{
    public GameInfo Info { get; } = new("{{tag}}", "{{Display}}", MinPlayers: 2, MaxPlayers: 2,
        Description: "One line for the lobby.");

    public Props CreateActor(GameModuleContext context)
    {
        var info = Info;
        // Props are reused for every game: anything stateful must be created inside this expression.
        return Props.Create(() => new {{Game}}Actor(context.ClientWriter, info));
    }

    /// <summary>Untrusted client input → command, or null. Must never throw.</summary>
    public object? ParseCommand(string type, JsonElement payload)
    {
        switch (type)
        {
            case "play":
                if (payload.ValueKind == JsonValueKind.Object
                    && payload.TryGetProperty("cell", out var cell)
                    && cell.ValueKind == JsonValueKind.Number
                    && cell.TryGetInt32(out var index))
                {
                    return new {{Game}}Commands.Play(index);
                }
                return null;

            default:
                return null;
        }
    }
}
```

## C. Actor (`{{Game}}Actor.cs`) and rules (`{{Game}}Rules.cs`)

```csharp
using Akka.Actor;

using BoardCutter.Games.Abstractions;

namespace BoardCutter.Games.{{Game}};

/// <summary>What every client sees (serialized camelCase). No secrets, no connection IDs.</summary>
public record {{Game}}State(
    string GameId,
    GameStatus Status,
    string[] Players,     // names, in seat order: the client matches its playerName
    int CurrentTurn,      // seat index
    /* game-specific fields */
    string? Winner);

public class {{Game}}Actor(IActorRef clientWriter, GameInfo info) : GameActorBase(clientWriter, info)
{
    private int _turn;
    private string? _winner;

    protected override object GetPublicState() => new {{Game}}State(
        GameId, Status, Players.Select(p => p.Name).ToArray(), _turn, _winner);

    protected override void OnCommand(Player player, object command)
    {
        // The base class has already rejected non-players and finished games.
        if (Status != GameStatus.Running)
        {
            SendError(player, "Waiting for another player to join.");
            return;
        }

        switch (command)
        {
            case {{Game}}Commands.Play play:
                if (Players[_turn].Id != player.Id)
                {
                    SendError(player, "It's not your turn.");
                    return;
                }

                // Validate with {{Game}}Rules, apply, then:
                // if (finished) { _winner = ...; EndGame(); return; }
                _turn = (_turn + 1) % Players.Count;
                StateChanged();
                break;
        }
    }
}
```

`{{Game}}Rules` is a `public static class` of pure functions (legal move, apply, winner) with no actor types, so `[Theory]` tests can cover it directly.

Optional overrides:
- `Score` (shown in the lobby);
- `Title` (lobby title; defaults to `Info.DisplayName`);
- `OnCreated()` / `OnPlayerJoined(player)` (call `base` to keep the automatic `SettingUp` → `Running`).

Use `SendTo(player, method, payload)` for private information.

## D. Client (`BoardCutter.Games.{{Game}}/client/`)

`index.ts`:

```ts
import type { GameClient } from "$shared/games";
import {{Game}}, { type {{Game}}State } from "./{{Game}}.svelte";

/** Picked up automatically by BoardCutter.Client (src/Shared/games.ts). */
const client: GameClient<{{Game}}State> = {
  tag: "{{tag}}", // must match {{Game}}Module.Info.Tag
  component: {{Game}},
};

export default client;
```

`{{Game}}.svelte`:

```svelte
<script lang="ts" module>
  import type { GameStatus } from "$shared/games";

  /** Mirrors {{Game}}State (camelCase). */
  export interface {{Game}}State {
    gameId: string;
    status: GameStatus;
    players: string[];
    currentTurn: number;
    winner: string | null;
  }
</script>

<script lang="ts">
  import { GameStatus as Status, type GameComponentProps } from "$shared/games";

  let { session, playerName, newGame }: GameComponentProps<{{Game}}State> = $props();

  let state = $derived(session.state!); // GamePage only renders us once state exists
  let mySeat = $derived(state.players.indexOf(playerName));
  let myTurn = $derived(state.status === Status.Running && state.currentTurn === mySeat);

  function play(cell: number) {
    if (myTurn) session.send("play", { cell });
  }
</script>

<div class="game">
  {#if state.status === Status.SettingUp}
    <p>Waiting for an opponent. Share this page's address to invite someone.</p>
  {:else if state.status === Status.Complete}
    <p>{state.winner ? `${state.winner} wins!` : "It's a draw."}</p>
    {#if mySeat >= 0}<button onclick={newGame}>Play again</button>{/if}
  {:else}
    <p>{myTurn ? "Your turn" : `${state.players[state.currentTurn]}'s turn`}</p>
  {/if}
  <!-- board -->
</div>

<style>
  /* Scoped styles only — no :global rules, they would leak into other games. */
  .game {
    text-align: center;
  }
</style>
```

`session` also provides:
- `isPlayer`: `false` for spectators;
- `connectionStatus`;
- `on(method, cb)`: for extra server messages sent with `Broadcast` or `SendTo`.

`GamePage` already shows errors, connection status and "game not found".

## E. Tests (`BoardCutter.Games.{{Game}}.Tests/{{Game}}Tests.cs`)

```csharp
using Akka.Actor;

using BoardCutter.Games.Abstractions;
using BoardCutter.Games.Testing;

using static BoardCutter.Games.Testing.TestDataSetup;

namespace BoardCutter.Games.{{Game}}.Tests;

[Trait("Category", "UnitTests")]
public class {{Game}}ModuleContractTests : GameModuleContractTests<{{Game}}Module>
{
    protected override IEnumerable<string> CommandTypes => ["play"];
}

[Trait("Category", "UnitTests")]
public class {{Game}}ActorTests : GameActorTestKit<{{Game}}Module>
{
    /// <summary>Creates a game with two players joined; returns (game, p1, p2) with probes drained.</summary>
    private (IActorRef Game, Player P1, Player P2) StartGame(
        Akka.TestKit.TestProbe writer, Akka.TestKit.TestProbe parent)
    {
        var game = CreateGame(writer, parent);
        var p1 = GetTestPlayer("p1");
        var p2 = GetTestPlayer("p2");
        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(p1, "g1"));
        ExpectMsg<GameManagerNotifications.GameCreated>(Timeout);
        game.Tell(new GameManagerMessages.JoinGameRequest(p2, "g1"));
        ExpectMsg<GameHostMessages.JoinGameResult>(Timeout);
        Drain(writer);
        Drain(parent);
        return (game, p1, p2);
    }

    [Fact]
    public void Move_OutOfTurn_IsRejected()
    {
        var writer = CreateTestProbe();
        var (game, _, p2) = StartGame(writer, CreateTestProbe());

        game.Tell(new GameHostMessages.GameCommand(p2, new {{Game}}Commands.Play(0)));

        var error = writer.ExpectMsg<HubWriterMessages.WriteClientObject>(Timeout);
        Assert.Equal(GameClientMessages.GameError, error.Message);
    }

    // Also: a valid move broadcasts a WriteGroupObject with the new state and sends GameUpdated
    // to the parent; a finishing move ends with GameEnded (status Complete).
}

public class {{Game}}RulesTests
{
    // [Theory] + [InlineData] over the pure rule functions.
}
```

`HubWriterMessages.WriteGroupObject(GroupId, Message, Payload)` and `WriteClientObject(Player, Message, Payload)` are defined in `BoardCutter.Games.Abstractions/HubWriterMessages.cs`. Run `dotnet test build.proj`.
