# Plan: self-contained game modules + single-page client

**Goal:** a new game is added by creating new folders only. After this refactor, adding a game changes **no existing file** in Web, Core, Client or the build scripts.

**Acceptance test:** add a small sample game (e.g. tic-tac-toe). `git status` must show only new paths under `BoardCutter.Games.TicTacToe/` and `BoardCutter.Games.TicTacToe.Tests/`, and the game must show up in the lobby, be playable, and have its tests run under `dotnet test`.

## Status: implemented (phases 0–7)

All phases were implemented with the default decisions D1–D3. Where the implementation differs from the plan below, it is because something simpler turned out to be enough:

- **`ParseCommand(type, payload)` has no `Player` parameter.** The base actor checks who may act (players only, game not complete), so parsing doesn't need the caller.
- **The hub manages SignalR groups, not the actors.** `GameHub.Create` and `Join` add the connection to `game:{id}`. No `AddToGroup` writer message was needed.
- **Resync is done by `Join`.** Joining a game you are already in rebroadcasts the state. The client re-calls `Join` after reconnecting, so there is no separate `Resync` hub method and no group rejoin in `OnConnectedAsync`.
- **Game types come from `GET /api/games`**, not `GameLobbyHub.GetGameTypes()`. The client already needs `/api/me` before it connects.
- **Base-class names.** The plan's `ReportUpdated` / `ReportEnded` / abstract `Describe` became `StateChanged()` / `EndGame()` (which broadcasts first) and a non-abstract `Describe()`. Games override `GetPublicState`, `OnCommand` and optionally `Score`, `Title`, `OnCreated`, `OnPlayerJoined`. Spectators (joiners beyond `MaxPlayers`) are built in.
- **The `useGame` helper is a `GameSession` class** (`src/Shared/gameSession.svelte.ts`), owned by `GamePage`. It is passed to game components as `session`, together with `playerName` and `newGame`.
- **Discovery happens in `AddGameModules()`** (`BoardCutter.Web/Extensions`), which fills a `GameModuleRegistry` from `BoardCutter.Games.*.dll` in the output folder.
- **Hardening found along the way:**
  - GameManager's supervisor stops crashed games and watches its children.
  - The anonymous cookie authenticates the request that creates it.
  - Each game gets its own tile placer (Props are reused).
  - The creator is joined after being added to the group, so the first state broadcast isn't missed.

## Where we are today

Adding 2048 required edits to: `Program.cs` (hub writer, `gameActors` entry, `MapHub`), `BoardCutter.Web.csproj`, `BoardCutter.sln`, `vite.config.ts` (entry), `_Layout.cshtml` (nav link), and a new Razor page plus a Vite entry file. Each game also has its own hub, which duplicates the player lookup and game lookup code.

## Target shape

```
BoardCutter.Games.Abstractions/     ← new: IGameModule, GameActorBase, command envelope
BoardCutter.Games.Testing/          ← new: GameModuleContractTests<TModule>
BoardCutter.Games.<Name>/
├── <Name>Module.cs                 ← IGameModule implementation (auto-discovered)
├── <Name>Actor.cs                  ← rules + state, inherits GameActorBase
├── <Name>Commands.cs               ← client → server command records
└── client/
    ├── index.ts                    ← export default { tag, name, component }  (auto-discovered)
    └── <Name>.svelte
BoardCutter.Games.<Name>.Tests/     ← inherits contract tests + game-specific tests
```

Runtime path: client → **one** `GameHub` (`/gamehub`) → `GameManager` → game actor → **one** `HubClientWriter<GameHub>` → SignalR group `game:{gameId}` (or a single player, for private information).

## Decisions to make before starting

| # | Decision | Default in this plan |
|---|---|---|
| D1 | Where game Svelte code lives | **Inside the game project (`client/`)**, made possible by npm workspaces at the repo root. Fallback if that tooling fights back: `BoardCutter.Client/src/games/<tag>/` (two folders per game, but still no edits to existing files). |
| D2 | How new test projects get picked up by `dotnet test` | **A root `build.proj` using Microsoft.Build.Traversal** that globs `BoardCutter.*/*.csproj`. Alternative: keep the `.sln` and accept `dotnet sln add` as the one exception. |
| D3 | Typed hub vs generic hub | **Generic hub with a command envelope** (`Send(gameId, type, payload)`). Each module parses its own commands. |

---

## Phase 0: Fix bugs in the current code (small, can merge on its own)

These need fixing regardless of the refactor, and would otherwise carry over into the new design.

1. **An unknown tag wipes all games.** In `GameManager.CreateGameRequest`, `_gameActors[message.GameTag]` throws `KeyNotFoundException` for an unregistered tag, the manager restarts, and every game in the registry is lost. Fix: use `TryGetValue` and reply with an error, plus a test.
2. **Unknown game ID times out.** `GameManager.GetGame` doesn't reply for an unknown ID, so the hub's `Ask` (100 ms in `Twenty48Hub`) throws. Fix: reply `GameNotFound`, and handle it in the hubs.
3. **JSON casing is inconsistent.** Actor pushes are Newtonsoft strings with PascalCase keys (`HubClientWriter`), while direct hub replies use System.Text.Json with camelCase (`GameLobbyHub.SendGameList`). `GameCard.svelte` reads `game.title` / `game.status`, which only matches the camelCase path, and `GameList.svelte` has to handle both strings and objects. Fix: send **objects** (no pre-serialization) through SignalR's System.Text.Json everywhere, camelCase, then remove the Newtonsoft dependency and the client-side `JSON.parse` calls. *This changes the client message contract, so update `Twenty48.svelte` in the same change.*
4. **Join button calls a missing method.** `GameList.svelte` invokes `JoinGame`, which `GameLobbyHub` doesn't have. Fix: remove the call for now. Phase 2 adds `GameHub.Join`.

**Done when:** `dotnet test` passes, including new tests for 1–2, and 2048 plus the lobby work end to end.

## Phase 1: Contract project

Create `BoardCutter.Games.Abstractions` (net9.0, depends on Akka and `BoardCutter.Core`, **not** on Web or SignalR):

```csharp
public interface IGameModule
{
    GameInfo Info { get; }                 // Tag, DisplayName, MinPlayers, MaxPlayers
    Props CreateActor(GameModuleContext ctx);
    object? ParseCommand(string type, JsonElement payload, Player player);  // null = unknown/invalid
}

public record GameModuleContext(IActorRef ClientWriter, IServiceProvider Services);
```

**`GameActorBase : ReceiveActor`** handles everything 2048's `GameActor` does today that isn't specific to 2048:
- `CreateGameSpecificRequest` → sets owner and ID, replies `GameCreated`, then calls the virtual `OnCreated()`;
- `JoinGameRequest` → checks MaxPlayers, adds the player to the SignalR group, then calls `OnPlayerJoined()`;
- helpers: `Broadcast(method, payload)` (to the game group), `SendTo(player, method, payload)` (private), `SendError(player, msg)`, `ReportUpdated()`, `ReportEnded()`. `ReportEnded()` must broadcast first, because `GameManager` stops the actor when it receives it;
- an abstract `BaseGameNotification Describe()` for lobby details.

**HubWriter messages:** add `WriteGroupObject` usage with the group name `game:{id}`, and an `AddToGroup(player, group)` message so actors can put players in groups. `HubClientWriter` already has `IHubContext.Groups` available.

Create `BoardCutter.Games.Testing` with an abstract `GameModuleContractTests<TModule> : TestKit`. It checks:
- `Info.Tag` is non-empty and URL-safe;
- `CreateActor` → `CreateGameSpecificRequest` → `GameCreated` with the right tag and ID;
- the first client write happens;
- `ParseCommand` returns null for an unknown type rather than throwing;
- `ReportEnded` is preceded by a broadcast.

**Done when:** both projects build, and the contract tests run against a dummy module in a test project.

## Phase 2: Generic hub + module discovery (backend)

1. **`GameModuleRegistry`** (singleton) builds the tag → module dictionary from `IEnumerable<IGameModule>`, and throws on duplicate tags at startup.
2. **`builder.AddGameModules()`** scans the assemblies `BoardCutter.Games.*.dll` from the app's base directory for non-abstract `IGameModule` types and registers them. **`GameManager`** gets its tag → `Props` map from the registry instead of the hard-coded dictionary in `Program.cs`.
3. **`BoardCutter.Web.csproj`** gets one wildcard reference, so game assemblies are built and copied:
   ```xml
   <ProjectReference Include="..\BoardCutter.Games.*\BoardCutter.Games.*.csproj"
                     Exclude="..\BoardCutter.Games.*.Tests\**;..\BoardCutter.Games.Abstractions\**;..\BoardCutter.Games.Testing\**" />
   ```
   Add an explicit reference to Abstractions. Check that `dotnet publish` includes the game DLLs.
4. **`GameHub`** (`/gamehub`, `[Authorize]`), replacing per-game hubs:
   - `Create(tag)` → `GameManager`; the reply tells the caller the new game ID.
   - `Join(gameId)` → adds the connection to group `game:{id}` and tells the actor `JoinGameRequest`.
   - `Send(gameId, type, JsonElement payload)` → the registry finds the game's module by tag → `ParseCommand` → `Tell` the actor. Unknown or invalid commands → an error to the caller.
   - `Resync(gameId)` → the actor rebroadcasts state to the caller (replaces `CheckPlayerStatus`).
   - `OnConnectedAsync` / reconnect: rejoin the groups for the player's active games, so a reconnect doesn't lose updates.
5. **Lobby:** `GameLobbyHub.GetGameTypes()` returns `GameInfo[]` from the registry. `GameManager` tracks the game's tag (it already does through `BaseGameNotification.Tag`).
6. Wire **one** `HubClientWriter<GameHub>` and pass it in through `GameModuleContext.ClientWriter`.

Keep `Twenty48Hub` working until Phase 3 lands, so `development` stays usable throughout.

**Done when:** a dummy module in a test assembly gets discovered, can be created through `GameHub`, and shows up in the lobby list. All existing tests pass.

## Phase 3: Migrate 2048 to a module (backend)

1. Add `Twenty48Module : IGameModule` (tag `"2048"`; parses a `"move"` command into `Move(Direction)`).
2. Make `GameActor` inherit `GameActorBase`. Remove the code the base class now provides (lifecycle notifications, owner checks, error sends). Keep the rules in `GridExtensions`, and keep `ITilePlacer` injected. `RandomTilePlacer` comes from `ctx.Services`, or is newed up in the module.
3. Delete `Twenty48Hub` and its `HubClientWriter`, along with the `MapHub` and `gameActors` code in `Program.cs`.
4. `BoardCutter.Games.Twenty48.Tests`: add `Twenty48ModuleContractTests : GameModuleContractTests<Twenty48Module>`. Re-enable or rewrite the skipped `GameActor_CanStartGame` test against the new base class.
5. **Check the goal holds:** `git diff --stat` for this phase, ignoring the deletions, should mostly touch `BoardCutter.Games.Twenty48*`. Anything 2048-specific still left in Web or Core is a leak to fix.

**Done when:** 2048 works through `/gamehub` and no 2048-specific code remains in `Program.cs`.

## Phase 4: Single-page client + auto-discovered game UIs (frontend)

1. **npm workspaces (D1).** Add a root `package.json` with `"workspaces": ["BoardCutter.Client"]` and install from the root, so `node_modules` sits at the repo root and is found from `BoardCutter.Games.*/client/`. In `vite.config.ts`: `server.fs.allow: ['..']`. In `tsconfig.app.json` `include`: add `../BoardCutter.Games.*/client/**/*`. Point svelte-check at the same paths.
2. **App shell.** A single `index.html` + `src/main.ts` + `App.svelte` with a small router (hand-rolled on the History API; there are only three routes):
   - `/` → lobby (`GameList`), listing games from `GetGameTypes()` with a create button per type;
   - `/play/:tag` → create a game, then redirect;
   - `/play/:tag/:gameId` → load the game's component and join.
   - The nav comes from the module list, so no per-game links are hard-coded. `Claims`/`Privacy` become routes or are dropped.
3. **Game discovery:** `src/games.ts` does `import.meta.glob('../../BoardCutter.Games.*/client/index.ts')` and builds a tag → lazy-loaded component map. If a tag has no client, show "UI not installed".
4. **Shared game helper:** `src/Shared/useGame.svelte.ts` handles connecting to `/gamehub`, `Join`, `Resync` on reconnect, reactive `state` / `status` / `error`, and `send(type, payload)`. A game component then looks like `let game = useGame(tag, gameId)`, renders `game.state`, and calls `game.send("move", { direction })`.
5. **Migrate the 2048 UI** into `BoardCutter.Games.Twenty48/client/` (`index.ts`, `Twenty48.svelte`, `Twenty48.css`), rewritten to use `useGame`.
6. **Auth/session endpoint:** `GET /api/me` → `{ name, isAnonymous }` for the header. `/login` and `/logout` become minimal endpoints, or stay as Razor pages; either way they are full page loads, not SPA routes.

## Phase 5: Simplify hosting

1. **Production:** `app.UseDefaultFiles(); app.UseStaticFiles();` from `wwwroot` (the Vite `outDir`), and `app.MapFallbackToFile("index.html")` registered after hubs, `/api` and auth routes.
2. **Development:** the browser opens the **Vite** URL. Vite's `server.proxy` forwards `/gamehub`, `/gamelobbyhub` (with `ws: true`), `/api`, `/login`, `/logout`, `/callback` (Auth0) and `/health` to the backend. This keeps cookies on the same origin.
3. **Delete:** YARP (package + `ReverseProxy` config), the CORS policy, `SvelteDevProxyMiddleware`, `_SvelteApp.cshtml`, the per-game Razor pages, `src/entries/*`, the stale `../BoardCutter.Client/dist` code in `Program.cs`, and Bootstrap/jQuery from `wwwroot/lib` if the shell doesn't use them.
4. **Aspire `AppHost.cs`:** keep starting both. Give Vite the backend URL through an environment variable (`WithReference` / `WithEnvironment`) rather than hard-coding port 5152.
5. **Auth0 check:** the Auth0 callback URL and allowed origins must cover the Vite dev origin. This is the riskiest part of the phase. Test login and logout early.

**Done when:** `dotnet run --project BoardCutter.AppHost` gives a working lobby and 2048 at the Vite URL; `test-prod.bat` works with only ASP.NET running; anonymous and Auth0 logins both work.

## Phase 6: Build, CI and tooling

1. **Test discovery (D2):** add `build.proj` (Microsoft.Build.Traversal) globbing `BoardCutter.*/*.csproj`. Update the commands in `CLAUDE.md` (`dotnet test build.proj`), or keep the `.sln`.
2. **`azure-pipelines-1.yml` and `test-prod.bat`:** run `npm ci` at the root, then `npm run build -w BoardCutter.Client`, then publish.
3. **Rewrite the `akka-scaffold` skill** to generate a module: the `IGameModule`, a `GameActorBase` subclass, commands, `client/index.ts` + component, and a test project inheriting the contract tests. Its templates must not touch any existing file.
4. **Update `CLAUDE.md`, `backend-dev.md` and `frontend-dev.md`** for the new architecture: one hub, groups, the command envelope, `useGame`, and the SPA routes.
5. Update `BoardCutter.LoadTest` for `/gamehub` + `Send("move", …)`.

## Phase 7: Acceptance

Using the rewritten skill, add `BoardCutter.Games.TicTacToe`: two players, turn order, group broadcasts. This also exercises `Join`, which 2048 never did. Check:
- `git status` shows only new paths;
- the lobby lists tic-tac-toe, two browser sessions (one anonymous, one private window) can play a full game, and the finished game leaves the lobby;
- `dotnet test` runs the new contract tests and game tests;
- `npm run check` and a production build pass.

Then delete the sample, or keep it as the reference example.

---

## Risks and notes

- **Generic hub boundary:** commands lose compile-time typing between the client and the server. Mitigations: `ParseCommand` validation in every module, contract tests, and optionally TypeScript types for commands written next to each module's client.
- **Assembly scanning only finds what's referenced:** the wildcard `ProjectReference` is what makes a game "installed". A game that doesn't build silently drops out of the build, so log the discovered modules at startup.
- **One SignalR connection per game page** (plus the lobby). Fine at this scale. Sharing one connection across the SPA is a later optimisation.
- **The current state is in memory** (`MemoryPlayerService`, the actor registry). A restart loses every game. That's out of scope here, but `GameActorBase` is the natural place for persistence later (Akka.Persistence).
- **Phase order:** 0 → 1 → 2 → 3 are backend-only and keep the current client working. 4 → 5 change the client and hosting together. 6 → 7 finish the job. Each phase should leave `development` building with tests passing.
