---
name: akka-scaffold
description: Scaffold Akka.NET backend structure for BoardCutter — a whole new game (project, actor, messages, hub, Program.cs wiring, tests, frontend entry) or a single actor/message set inside an existing project. Use when the user asks to add a game, create an actor, add actor messages, or set up an actor-based backend feature.
---

# Akka.NET scaffolding for BoardCutter

Generate code that matches the existing 2048 implementation (`BoardCutter.Games.Twenty48`). It is the reference: read `GameActor.cs`, `GameMessages.cs`, `Server2048Messages.cs`, `Twenty48Hub.cs` and `GameActorTests.cs` before you generate anything, and copy their conventions over the templates if the two disagree.

Code templates are in [templates.md](templates.md). Replace `{{Game}}` (PascalCase, e.g. `Chess`), `{{game}}` (lowercase, e.g. `chess`) and `{{tag}}` (the GameManager tag, e.g. `chess`).

## Step 0: Decide the scope

Ask only if it isn't clear from the request:
- **New game**: do every step below.
- **New actor in an existing project**: do steps 2–3 and 7 only, and wire the actor up as a child of whichever actor owns it, not in `GameManager`.
- **Turn structure**: is the game single-player (like 2048, owner-only moves) or multiplayer (join, turn order)? Multiplayer games need a `JoinGameRequest` handler and a player list. They also need a SignalR group per game, sent with `WriteGroupObject`, rather than per-player writes.

## Steps for a new game

1. **Projects.** Create `BoardCutter.Games.{{Game}}` and `BoardCutter.Games.{{Game}}.Tests` with `dotnet new classlib` / `dotnet new xunit`. Then make both `.csproj` files match the Twenty48 ones (net9.0, nullable, Akka 1.5.42, Akka.Hosting, the same test packages). Run `dotnet sln add` for both, and add a ProjectReference from `BoardCutter.Web` to the game project.
2. **Messages.** Write `{{Game}}Messages.cs` (requests, nested records carrying `Player`) and `Server{{Game}}Messages.cs` (string constants for the SignalR method names sent to clients). Use template sections A and B.
3. **Actor.** Write `GameActor.cs` from template C. It must:
   - handle `GameManagerMessages.CreateGameSpecificRequest`, set the owner and game ID, and reply `GameCreated` to `Context.Sender`;
   - send `GameUpdated` to `Context.Parent` after every state change, and `GameEnded` when the game finishes;
   - send all client output through the injected hub-writer `IActorRef`;
   - take any randomness or other external dependency as a constructor interface (like `ITilePlacer`), so tests can be deterministic;
   - keep game rules in pure static/extension methods (like `GridExtensions`) so they can be unit-tested without actors.
4. **Hub.** Write `{{Game}}Hub.cs` in the game project from template D. It must be `[Authorize]`, resolve the player through `IPlayerService`, and only forward to actors.
5. **Wiring.** In `BoardCutter.Web/Program.cs`, using template E:
   - inside `WithActors`: create a `HubClientWriter<{{Game}}Hub>` named `{{Game}}HubWriter`, and add `{ "{{tag}}", Props.Create(() => new GameActor(...)) }` to `gameActors`;
   - after the existing hub mappings: `app.MapHub<{{Game}}Hub>("/{{game}}hub");`.
   - Two game projects will each have a class called `GameActor`, so use a namespace alias or the fully qualified name.
6. **Frontend.** Hand this to the `frontend-dev` agent if it's available, otherwise do it yourself using template F:
   - `src/{{Game}}/{{Game}}.svelte`, `src/entries/{{game}}.ts`, a `vite.config.ts` input entry, and `BoardCutter.Web/Pages/{{Game}}.cshtml` setting `ViewData["SvelteEntry"] = "{{game}}"`.
   - Tell it the hub URL, the hub method names, the server message names and the payload record shapes.
7. **Tests.** Use template G. Write at least:
   - a creation test: `CreateGameSpecificRequest` produces `GameCreated` with status `Running` (or `SettingUp`) and a client write;
   - a happy-path move test with a deterministic dependency;
   - a rejection test (wrong player, or a move after the game is complete) that produces an error write;
   - `[Theory]` tests for the pure rule functions.

## Rules that are easy to get wrong

- Never block in an actor (`.Result`, `.Wait()`). Never use `Sender` or `Context` after an `await` or inside a deferred lambda without copying it into a local first.
- Message records must be immutable. Do not put `IActorRef`s to hubs or the `HubCallerContext` inside messages.
- The SignalR method names in `Server{{Game}}Messages` are a contract with the frontend. Any change must be made on both sides.
- `GameManager` throws `KeyNotFoundException` if the tag in `CreateGameRequest` is not in `gameActors`. The tag sent by the hub, the dictionary key, and what the lobby's `CreateGame(gameTag)` sends must all match.

## Finish

Run `dotnet build` and `dotnet test`, and `npm run check` if the frontend was touched. Report what was created, the hub URL and the method contract, and any test failures with their output.
