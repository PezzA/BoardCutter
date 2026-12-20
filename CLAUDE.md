# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

BoardCutter is a multiplayer turn-based game server: ASP.NET Core (.NET 9) + SignalR + Akka.NET actors on the backend, Svelte 5 + Vite on the frontend, orchestrated in development by .NET Aspire. 2048 (`BoardCutter.Games.Twenty48`) is currently the only game implementation.

## Commands

```bash
# Full stack (ASP.NET backend + Vite dev server) — recommended for development
dotnet run --project BoardCutter.AppHost

# Backend only (http://localhost:5152)
dotnet run --project BoardCutter.Web

# Build / test
dotnet build
dotnet test
dotnet test BoardCutter.Games.Twenty48.Tests
dotnet test --filter "FullyQualifiedName~ShuntTests"            # single class
dotnet test --filter "FullyQualifiedName~ShuntTests.MethodName" # single test

# Frontend (run from BoardCutter.Client/)
npm run dev      # Vite on localhost:5173
npm run build    # outputs to BoardCutter.Web/wwwroot/dist
npm run check    # svelte-check + tsc type checking

# Production-like local run: builds client, runs Web with the "testprod" launch profile (port 5252)
test-prod.bat

# SignalR load test against a running server (args: serverUrl clients movesPerGame)
dotnet run --project BoardCutter.LoadTest -- http://localhost:5152 10 50
```

Tests use xUnit + Akka.TestKit (`TestKit`, `CreateTestProbe`). Shared test helpers (e.g. `TestDataSetup.GetTestPlayer`) live in `BoardCutter.Core.Tests`. Use `PredictableTilePlacer` instead of `RandomTilePlacer` for deterministic 2048 tests.

CI (`azure-pipelines-1.yml`) builds the client with npm, then `dotnet publish`es and deploys to Azure Web App.

## Architecture

### Request / message flow

```
Svelte component ──SignalR──▶ Hub ──Tell/Ask──▶ GameManager ──▶ game actor (child)
                                                                     │
Svelte component ◀──SignalR── HubClientWriter<THub> ◀──Tell──────────┘
```

- **Hubs** (`[Authorize]`) resolve the caller via `IPlayerService.AddOrUpdatePlayer(userName, connectionId)`, then message the `GameManager` (injected as `IRequiredActor<GameManager>`). Hubs do not call clients for game state; actors do.
  - `Twenty48Hub` lives in the game project (`BoardCutter.Games.Twenty48`), mapped at `/twenty48hub`.
  - `GameLobbyHub` lives in `BoardCutter.Web/Hubs`, mapped at `/gamelobbyhub`; clients join the `"GameLobby"` SignalR group.
- **`GameManager`** (`BoardCutter.Core.Actors`) is constructed with a `Dictionary<string, Props>` mapping a game tag (e.g. `"2048"`) to that game's actor `Props`. On `CreateGameRequest` it spawns a child actor named `{tag}-{guid}` and sends it `CreateGameSpecificRequest`. It keeps a registry of game actors plus their `BaseGameNotification` details, and pushes `GameListUpdated` to the lobby group whenever a game reports `GameCreated` / `GameUpdated` / `GameEnded` (`GameEnded` gracefully stops the child).
- **Game actors** (`ReceiveActor`) hold all game state. They report lifecycle back to the manager via `GameManagerNotifications.*` (to `Sender`/`Context.Parent`) and send client updates by telling a `HubClientWriter` actor `HubWriterMessages.*`.
- **`HubClientWriter<THub>`** bridges actors to SignalR using `IHubContext<THub>`. `WriteClientObject` looks up the player's current connection ID via `IPlayerService` and JSON-serializes the payload with Newtonsoft; clients therefore receive a JSON *string* and parse it.
- All actors are wired up in `BoardCutter.Web/Program.cs` inside `AddAkka("MyActorSystem", ...)`: one `HubClientWriter` per hub, the game-tag → `Props` dictionary, and the registered `GameManager`.

Message conventions: requests in `*Messages.cs`, lifecycle notifications in `*Notifications.cs`, both as nested records.

### Frontend hosting (Razor pages + Svelte entries)

There is no SPA router. Each page is a Razor Page in `BoardCutter.Web/Pages/` that sets `ViewData["SvelteEntry"]` and renders the `_SvelteApp` partial, which mounts into `<div id="app">`:
- **Development:** loads `http://localhost:5173/src/entries/{entry}.ts` directly from Vite. YARP (`ReverseProxy` section in `appsettings.Development.json`) also proxies `/src`, `/@vite`, `/@fs`, `/node_modules` to Vite. (`SvelteDevProxyMiddleware` exists but is not registered.)
- **Production:** loads `~/dist/assets/{entry}.js` from `BoardCutter.Web/wwwroot/dist` (Vite `build.outDir`).

Entries are declared in `vite.config.ts` `rollupOptions.input` and live in `BoardCutter.Client/src/entries/` (`home`, `twenty48`). Components use the shared wrapper `src/Shared/signalr.ts` (`createSignalRConnection`), which queues `.on()` handlers registered before connect.

### Authentication

Two schemes, both accepted by the default authorization policy: `Auth0` (registered users; requires `Auth0:Domain` and `Auth0:ClientId` config or startup throws) and `BoardCutter` (anonymous). `BoardCutterCookieMiddleware` issues a `BoardCutter` cookie with a GUID on any request; `BoardCutterAuthenticationHandler` turns it into an anonymous identity (`Anonymous-xxxxxxxx`, `BoardCutterId` claim). Non-browser clients (e.g. the load tester) must hit an HTTP endpoint such as `/health` first to obtain the cookie before connecting to a hub. `IPlayerService` is in-memory (`MemoryPlayerService`).

### Adding a new game

The `akka-scaffold` skill (`.claude/skills/akka-scaffold/`) automates this, with templates. Specialist subagents live in `.claude/agents/`: `backend-dev` for C#, actors and hubs, and `frontend-dev` for Svelte and the SignalR client.

1. Create `BoardCutter.Games.[Name]` with a `ReceiveActor` that handles `GameManagerMessages.CreateGameSpecificRequest` and replies with `GameManagerNotifications.GameCreated` (plus `GameUpdated`/`GameEnded` to the parent as state changes).
2. Add a hub (`[Authorize]`) that forwards to `GameManager`.
3. In `Program.cs`: create a `HubClientWriter<YourHub>`, add a tag → `Props` entry to the `gameActors` dictionary, and `MapHub` the hub.
4. Add a Svelte component, an entry in `src/entries/`, register it in `vite.config.ts` inputs, and add a Razor Page setting `ViewData["SvelteEntry"]`.
