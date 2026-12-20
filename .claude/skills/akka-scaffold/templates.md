# akka-scaffold templates

Placeholders: `{{Game}}` PascalCase, `{{game}}` lowercase, `{{tag}}` the GameManager tag. These are starting points. Where they differ from `BoardCutter.Games.Twenty48`, the 2048 code wins.

## A. `{{Game}}Messages.cs`

```csharp
using BoardCutter.Core.Players;

namespace BoardCutter.Games.{{Game}};

public class {{Game}}Messages
{
    public record MoveRequest(Player Player /*, move data */);
    public record BroadcastRequest(Player Player);
    public record LeaveGameRequest(Player Player);
}
```

## B. `Server{{Game}}Messages.cs` (SignalR client method names)

```csharp
namespace BoardCutter.Games.{{Game}};

public static class Server{{Game}}Messages
{
    public const string SetPlayerGame = "SetPlayerGame";
    public const string PublicVisible = "PublicVisible";
    public const string ErrorMessage = "ErrorMessage";
}
```

## C. `GameActor.cs`

```csharp
using Akka.Actor;

using BoardCutter.Core;
using BoardCutter.Core.Actors;
using BoardCutter.Core.Exceptions;
using BoardCutter.Core.Players;

namespace BoardCutter.Games.{{Game}};

public class GameActor : ReceiveActor
{
    private readonly IActorRef _hubWriterActor;
    private Player? _owner;
    private string _gameId = Guid.NewGuid().ToString();
    private GameStatus _gameStatus = GameStatus.SettingUp;
    private int _score;

    public GameActor(IActorRef hubWriterActor /*, IDeterministicDependency dep */)
    {
        _hubWriterActor = hubWriterActor;

        Receive<GameManagerMessages.CreateGameSpecificRequest>(CreateGame);
        Receive<{{Game}}Messages.MoveRequest>(MoveRequest);
        Receive<{{Game}}Messages.BroadcastRequest>(_ => BroadcastVisible());
    }

    private GameManagerNotifications.BaseGameNotification GetBaseDetails() =>
        _owner == null
            ? throw new InvalidGameStateException("No Owner detected")
            : new(_gameId, "{{Game}}", "{{tag}}", _gameStatus, [_owner], _score);

    private void CreateGame(GameManagerMessages.CreateGameSpecificRequest message)
    {
        _owner = message.Player;
        _gameId = string.IsNullOrEmpty(message.GameId) ? _gameId : message.GameId;
        _gameStatus = GameStatus.Running;

        Sender.Tell(new GameManagerNotifications.GameCreated(GetBaseDetails()));
        _hubWriterActor.Tell(new HubWriterMessages.WriteClientObject(
            _owner, Server{{Game}}Messages.SetPlayerGame, GetPublicVisible()));
    }

    private void MoveRequest({{Game}}Messages.MoveRequest message)
    {
        if (_owner == null) throw new InvalidGameStateException("Owner is null");

        if (_gameStatus != GameStatus.Running)
        {
            SendError(message.Player, "Game is not running");
            return;
        }

        // Apply rules via pure functions here, update _score / _gameStatus.

        Context.Parent.Tell(_gameStatus == GameStatus.Complete
            ? new GameManagerNotifications.GameEnded(GetBaseDetails())
            : new GameManagerNotifications.GameUpdated(GetBaseDetails()));

        BroadcastVisible();
    }

    private void SendError(Player player, string error) =>
        _hubWriterActor.Tell(new HubWriterMessages.WriteClientObject(
            player, Server{{Game}}Messages.ErrorMessage, error));

    private void BroadcastVisible()
    {
        if (_owner == null) return;
        _hubWriterActor.Tell(new HubWriterMessages.WriteClientObject(
            _owner, Server{{Game}}Messages.PublicVisible, GetPublicVisible()));
    }

    private object GetPublicVisible() => new { GameId = _gameId, Score = _score, Status = _gameStatus };
    // Replace with a public record, e.g. `public record PublicVisible(...)`, mirrored in TypeScript.
}
```

Note: sending `GameEnded` makes `GameManager` stop this actor (GracefulStop). Send the final broadcast **before** or **with** it, never after.

## D. `{{Game}}Hub.cs`

```csharp
using Akka.Actor;
using Akka.Hosting;

using BoardCutter.Core.Actors;
using BoardCutter.Core.Players;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BoardCutter.Games.{{Game}};

[Authorize]
public class {{Game}}Hub(IRequiredActor<GameManager> gameManager, IPlayerService playerService) : Hub
{
    private readonly IActorRef _gameManager = gameManager.ActorRef;

    private async Task<Player> GetPlayer()
    {
        var userName = Context.User?.Identity?.Name;
        if (string.IsNullOrEmpty(userName)) throw new InvalidDataException("Should have a user");
        return await playerService.AddOrUpdatePlayer(userName, Context.ConnectionId, true);
    }

    private async Task<IActorRef?> GetGameActor(string gameId) =>
        await _gameManager.Ask(new GameManagerMessages.GetGameRequest(gameId), TimeSpan.FromSeconds(1))
            is GameManagerMessages.GetGameDetails details ? details.GameActor : null;

    public async Task StartNew() =>
        _gameManager.Tell(new GameManagerMessages.CreateGameRequest(await GetPlayer(), "{{tag}}"));

    public async Task Move(string gameId /*, move data */)
    {
        var player = await GetPlayer();
        var game = await GetGameActor(gameId);
        game?.Tell(new {{Game}}Messages.MoveRequest(player));
    }
}
```

`GameManager.GetGame` does not reply when the ID is unknown, so the `Ask` will time out and throw `AskTimeoutException`. Catch it, or add a "not found" reply to `GameManager`.

## E. `Program.cs` wiring (inside `WithActors`)

```csharp
var {{game}}HubWriter = system.ActorOf(
    Props.Create(() => new HubClientWriter<{{Game}}Hub>(
        resolver.GetService<IHubContext<{{Game}}Hub>>(),
        resolver.GetService<IPlayerService>())),
    "{{Game}}HubWriter");

// in the gameActors dictionary:
{ "{{tag}}", Props.Create(() => new BoardCutter.Games.{{Game}}.GameActor({{game}}HubWriter)) },
```

And: `app.MapHub<{{Game}}Hub>("/{{game}}hub");`

## F. Frontend

`src/entries/{{game}}.ts`
```ts
import { mount } from 'svelte';
import {{Game}} from '../{{Game}}/{{Game}}.svelte';

export default mount({{Game}}, { target: document.getElementById('app')! });
```

`vite.config.ts` → `rollupOptions.input`: `{{game}}: './src/entries/{{game}}.ts'`

`BoardCutter.Web/Pages/{{Game}}.cshtml`
```cshtml
@page
@{
    ViewData["Title"] = "{{Game}}";
    ViewData["SvelteEntry"] = "{{game}}";
}
<div class="container">
    <main role="main" class="pb-3">
        <partial name="_SvelteApp" />
    </main>
</div>
```

`src/{{Game}}/{{Game}}.svelte` (skeleton)
```svelte
<script lang="ts">
  import { onMount } from "svelte";
  import StatusBar from "../Shared/StatusBar.svelte";
  import { createReactiveSignalRConnection, type ConnectionStatus } from "../Shared/signalr.js";

  const conn = createReactiveSignalRConnection({ hubUrl: "/{{game}}hub", withCredentials: true, automaticReconnect: true });
  let connectionStatus = $state<ConnectionStatus>("disconnected");
  let gameId = $state("");
  conn.onStatusChange((s) => (connectionStatus = s));

  onMount(() => {
    conn.on("SetPlayerGame", (msg: string) => { gameId = JSON.parse(msg).GameId; });
    conn.on("PublicVisible", (msg: string) => { const state = JSON.parse(msg); /* update $state */ });
    conn.on("ErrorMessage", (msg: string) => console.warn(msg));
    conn.connect();
    return () => conn.disconnect();
  });
</script>

<StatusBar {connectionStatus} />
<button onclick={() => conn.invoke("StartNew")}>New game</button>
```
Check `StatusBar.svelte`'s actual props before using it.

## G. Tests

```csharp
using Akka.Actor;
using Akka.TestKit.Xunit2;

using BoardCutter.Core;
using BoardCutter.Core.Actors;

using static BoardCutter.Core.Tests.TestDataSetup;

namespace BoardCutter.Games.{{Game}}.Tests;

[Trait("Category", "UnitTests")]
public class GameActorTests : TestKit
{
    private readonly TimeSpan _timeout = TimeSpan.FromMilliseconds(500);

    [Fact]
    public void CreateGame_RepliesGameCreated_AndWritesToClient()
    {
        var writer = CreateTestProbe();
        var player = GetTestPlayer("creator");
        var game = Sys.ActorOf(Props.Create(() => new GameActor(writer)));

        game.Tell(new GameManagerMessages.CreateGameSpecificRequest(player, "g1"), TestActor);

        var created = ExpectMsg<GameManagerNotifications.GameCreated>(_timeout);
        Assert.Equal("g1", created.Details.Id);
        Assert.Equal(GameStatus.Running, created.Details.Status);
        writer.ExpectMsg<HubWriterMessages.WriteClientObject>(_timeout);
    }
}
```

To assert on `Context.Parent` messages (`GameUpdated` / `GameEnded`), create the actor with a probe as its parent: `ActorOfAsTestActorRef<GameActor>(props, parentProbe)`. The existing `GameActorTests` uses this with `TestActor` as the parent.
