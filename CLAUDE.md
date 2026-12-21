# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

BoardCutter is a multiplayer turn-based game server:
- Backend: ASP.NET Core (.NET 10, SDK pinned in `global.json`), SignalR and Akka.NET actors.
- Frontend: a Svelte 5 + Vite 8 single-page app (Node 24+, pinned in `.nvmrc`).
- Development orchestration: .NET Aspire.

Games are **self-contained modules**. Each is a `BoardCutter.Games.X` project, with its UI in `BoardCutter.Games.X/client/`, and is discovered automatically. Adding a game must not require editing existing code. The plan and rationale are in `docs/plans/game-modules.md`.

## Commands

```bash
# Full stack (backend + Vite) — open http://localhost:5173
dotnet run --project BoardCutter.AppHost

# Or separately: backend (http://localhost:5152) + Vite (proxies hubs/api/auth to the backend)
dotnet run --project BoardCutter.Web
npm run dev

# Build / test everything (build.proj = Traversal over every BoardCutter.* project)
dotnet build build.proj
dotnet test build.proj
dotnet test BoardCutter.Games.Twenty48.Tests
dotnet test build.proj --filter "FullyQualifiedName~ShuntTests"   # single class

# Frontend (npm workspaces: run from the repo root)
npm install
npm run check    # svelte-check + tsc (includes BoardCutter.Games.*/client)
npm run build    # outputs to BoardCutter.Web/wwwroot (git-ignored); dotnet publish runs this itself

# Production-like local run: builds the client, runs Web with the "testprod" profile (port 5252)
test-prod.bat

# SignalR load test against a running backend (args: serverUrl clients movesPerGame)
dotnet run --project BoardCutter.LoadTest -- http://localhost:5152 10 50
```

Tests use xUnit and Akka.TestKit:
- Shared helpers are in `BoardCutter.Games.Testing`: `GameModuleContractTests<T>`, `GameActorTestKit<T>` and `TestDataSetup.GetTestPlayer`.
- `BoardCutter.Engine.Tests` covers the framework: GameManager, GameActorBase and discovery.
- `BoardCutter.Web.Tests` runs the real app in memory (`WebApplicationFactory<Program>`) for endpoints, auth and `/gamehub`.
- For deterministic 2048 tests, use `PredictableTilePlacer` (in the 2048 tests), supplied through the test `Services`.

Build settings are shared:
- `Directory.Build.props` holds the target framework, nullable, implicit usings and the test packages for `*.Tests` projects.
- `Directory.Packages.props` holds every NuGet version, using central package management, so `PackageReference`s have no `Version`.

CI (`azure-pipelines-1.yml`) runs `dotnet test build.proj`, then publishes `BoardCutter.Web` to an Azure Web App. That Azure deployment no longer exists and is being replaced.

## Architecture

### Request / message flow

```
GameSession (Svelte) ──SignalR /gamehub──▶ GameHub ──Ask/Tell──▶ GameManager ──▶ game actor (child)
                                                                                      │
GameSession (Svelte) ◀──group "game:{id}"── HubClientWriter<GameHub> ◀──Tell──────────┘
```

- **Projects** (dependencies point down this list only):
  - `BoardCutter.Web`: ASP.NET hosting, hubs, `HubClientWriter` (the only SignalR-aware actor), auth and the API.
  - `BoardCutter.Engine`: server internals, Akka only. Contains `GameManager`, module discovery and `GameModuleRegistry`, and `IPlayerService`.
  - `BoardCutter.Games.*`: the games. They reference only Abstractions.
  - `BoardCutter.Games.Abstractions`: the game SDK, Akka only (no ASP.NET). Contains `IGameModule`, `GameActorBase`, `Player`, `GameStatus`, and the manager and writer messages.
  - Support projects:
    - `BoardCutter.Games.Testing`: contract tests and test helpers;
    - `BoardCutter.ServiceDefaults`: Aspire telemetry and health;
    - `BoardCutter.AppHost`: Aspire orchestration;
    - `BoardCutter.LoadTest`: the SignalR load test.
- **Module contract** (`IGameModule`):
  - `Info` (`GameInfo`: tag, display name, min/max players, description);
  - `CreateActor(GameModuleContext)` → `Props`;
  - `ParseCommand(type, JsonElement)` → a command record or null. This method is the input-validation boundary.
- **Discovery.** `BoardCutter.Web.csproj` wildcard-references `BoardCutter.Games.*`, excluding Abstractions, Testing and `*.Tests`. At startup `GameModuleDiscovery` scans the `BoardCutter.Games.*.dll` files for `IGameModule` and fills `GameModuleRegistry`. `Program.cs` then builds GameManager's tag → `Props` map from the registry.
- **`GameHub`** (`/gamehub`, `[Authorize]`) is generic. Its methods are `Create(tag)` → gameId, `Join(gameId)` → true (player), false (spectator) or null (not found), `Leave(gameId)` and `Send(gameId, type, payload)`.
  - It adds the connection to the SignalR group `game:{id}`.
  - Callers are resolved through `IPlayerService` (in memory, keyed by user name).
  - **`GameLobbyHub`** (`/gamelobbyhub`) only manages the `"GameLobby"` group.
- **`GameManager`** spawns a game actor named `{tag}-{guid}` for each `CreateGameRequest` and keeps a registry of running games.
  - It replies `CreateGameResult` / `GameNotFound` rather than throwing.
  - It forwards joins, and pushes `GameListUpdated` to the lobby on `GameCreated` / `GameUpdated` / `GameEnded`.
  - It stops games that have ended. Its supervisor strategy is Stop, and it watches each child and cleans up on `Terminated`.
- **`GameActorBase`** holds the common lifecycle: creation, joining (spectators once the game is full or complete), rejecting commands from non-players or after completion, resync, and lobby notifications.
  - A game implements `GetPublicState()` and `OnCommand(player, command)`.
  - It calls `StateChanged()` / `EndGame()`, and uses `SendTo` / `SendError` for per-player messages.
- **`HubClientWriter<THub>`** bridges actors to SignalR. Payloads are objects serialized by SignalR (camelCase, System.Text.Json).

Message conventions: requests go in `*Messages.cs` and lifecycle notifications in `*Notifications.cs`, both as nested records.

### Frontend and hosting

- `BoardCutter.Client` is a single-page app (`index.html` → `src/main.ts` → `App.svelte`). It has a tiny history router: `/` is the lobby and `/play/{tag}/{gameId?}` is a game. `src/pages/GamePage.svelte` hosts any game through a `GameSession` (`src/Shared/gameSession.svelte.ts`).
- Game UIs are found with `import.meta.glob("BoardCutter.Games.*/client/index.ts")`. Each exports `{ tag, component }`, and the component receives `{ session, playerName, newGame }`. Shared client code is imported as `$shared/...`.
- TypeScript is held at 6.x by an `overrides` entry in the root `package.json`. svelte-check's TypeScript 7 support is still experimental (it needs a separate content-mapper package), and without the override npm installs 7.x for svelte-check.
- **Development:** open Vite (5173). It proxies `/gamehub`, `/gamelobbyhub`, `/api`, `/login`, `/logout`, `/callback` and `/health` to the backend at `BACKEND_URL` (Aspire sets this; otherwise it is `http://localhost:5152`).
- **Production:** `npm run build` writes to `BoardCutter.Web/wwwroot`. ASP.NET serves it with `UseStaticFiles` and `MapFallbackToFile("index.html")`.
  - `dotnet publish BoardCutter.Web` runs `npm ci` (if `node_modules` is missing) and `npm run build` first, skipping the build when no client file changed. Publishing therefore needs Node; opt out with `-p:SkipClientBuild=true`.
  - `dotnet build`, `dotnet run` and `dotnet test` never run npm.
- API (minimal endpoints in `Extensions/EndpointExtensions.cs`):
  - `GET /api/me` returns `{ name, isAnonymous }`;
  - `GET /api/games` lists the installed game types;
  - `/login` and `/logout` handle Auth0.

### Authentication

Two schemes are accepted by the default authorization policy:
- `Auth0`, for registered users. It requires `Auth0:Domain` and `Auth0:ClientId` config, or startup throws.
- `BoardCutter`, for anonymous users. `BoardCutterCookieMiddleware` issues a `BoardCutter` cookie holding a GUID, and adds it to the current request so that the first request is already authenticated. `BoardCutterAuthenticationHandler` turns the cookie into `Anonymous-xxxxxxxx`.

Non-browser clients (such as the load tester) must make an HTTP request such as `GET /health` first, to get the cookie.

### Adding a new game

Use the `akka-scaffold` skill (`.claude/skills/akka-scaffold/`). In short:
1. Create `BoardCutter.Games.X`, which references Abstractions only. It needs an `IGameModule`, a `GameActorBase` actor and pure rules.
2. Create `BoardCutter.Games.X/client/index.ts` and the Svelte component.
3. Create `BoardCutter.Games.X.Tests`, containing a `GameModuleContractTests<XModule>` subclass plus actor and rules tests.

Nothing else changes. `git status` should show only the new folders.

Specialist subagents are in `.claude/agents/`: `backend-dev` for C#, actors and hubs, and `frontend-dev` for Svelte and the client.
