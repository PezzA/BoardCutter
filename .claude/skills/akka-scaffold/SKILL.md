---
name: akka-scaffold
description: Scaffold Akka.NET backend structure for BoardCutter — a whole new game module (server project with IGameModule + GameActorBase actor, tests, and the game's Svelte client folder) or a single actor/message set inside an existing project. Use when the user asks to add a game, create an actor, add actor messages, or set up an actor-based backend feature.
---

# Akka.NET scaffolding for BoardCutter

A game is a **self-contained module**: two new folders, and no edits to existing code.

```
BoardCutter.Games.{{Game}}/          IGameModule + actor + rules (+ client/ for the UI)
  client/index.ts                    default-exports { tag, component }
  client/{{Game}}.svelte
BoardCutter.Games.{{Game}}.Tests/    contract tests + actor tests + rule tests
```

How it gets picked up, so you don't wire anything by hand:
- `BoardCutter.Web.csproj` has a wildcard `ProjectReference` to `BoardCutter.Games.*`. At startup, `GameModuleDiscovery` scans the output folder for `IGameModule` classes, and `GameManager` gets a tag → `Props` entry for each one.
- The generic `GameHub` (`/gamehub`) handles `Create(tag)`, `Join(gameId)` and `Send(gameId, type, payload)` for every game. It calls the module's `ParseCommand` and tells the actor `GameHostMessages.GameCommand`.
- The client finds `BoardCutter.Games.*/client/index.ts` through `import.meta.glob`. `/play/{tag}` opens it, and the lobby lists the game from `GET /api/games`.
- `build.proj` (Traversal) finds the test project, and CI runs it.

The 2048 module (`BoardCutter.Games.Twenty48`) is the reference for single-player games. `CounterModule` in `BoardCutter.Games.Abstractions.Tests` is the smallest multiplayer example. Read `GameActorBase.cs` and `GameProtocol.cs` in `BoardCutter.Games.Abstractions` before you generate anything. If they disagree with the templates, follow them.

Code templates are in [templates.md](templates.md). Replace these placeholders:
- `{{Game}}`: PascalCase, e.g. `TicTacToe`;
- `{{tag}}`: the lowercase game tag, e.g. `tictactoe`, matching `^[a-z0-9][a-z0-9-]*$`;
- `{{Display}}`: the display name.

## Step 0: decide the scope

Ask only if it isn't clear from the request:
- **New game**: do every step below.
- **New actor inside an existing game**: write it as a plain `ReceiveActor` child of the game actor (`Context.ActorOf`), with its messages as nested records. Don't involve `GameManager`. Do step 5's tests only.
- **Players**: decide `MinPlayers` and `MaxPlayers`. Joiners beyond `MaxPlayers`, and anyone joining after the game has ended, become spectators: they receive state but their commands are rejected. The base class moves the game from `SettingUp` to `Running` as soon as `MinPlayers` players are in: on creation if that is 1, otherwise on a join. Override `OnCreated` or `OnPlayerJoined` only when there is extra setup to do, such as dealing cards or picking who goes first.

## Steps for a new game

1. **Projects** (template A). Create `BoardCutter.Games.{{Game}}` (classlib), which references only `BoardCutter.Games.Abstractions`. Create `BoardCutter.Games.{{Game}}.Tests`, which references the game and `BoardCutter.Games.Testing`. Copy the 2048 `.csproj` files.
   - `dotnet sln add` is optional, for IDE convenience only.
   - **Do not** edit `BoardCutter.Web`, `Program.cs`, `vite.config.ts` or any other existing file.
2. **Module** (template B). `{{Game}}Module : IGameModule`:
   - `Info`: tag, display name, player counts, a one-line description.
   - `CreateActor(context)` returns `Props.Create(() => new {{Game}}Actor(context.ClientWriter, info, ...))`. **Props are reused for every game.** Anything that has state per game (a `Random`, a deck) must be created *inside* that expression, through a static factory method, never captured from outside.
   - `ParseCommand(type, payload)` turns `{type, JSON payload}` into a command record, or returns `null` for anything unknown or malformed. It must never throw. This method is the security boundary for client input.
3. **Actor** (template C). `{{Game}}Actor : GameActorBase`:
   - Implement `GetPublicState()`, a record serialized camelCase to every client in the game's group. Never put secrets or connection IDs in it. Also implement `OnCommand(player, command)`.
   - The base class has already rejected commands from non-players and commands after the game is complete. You check the game's own rules (whose turn it is, a legal move) and call `SendError(player, "...")` when a rule is broken.
   - After a state change, call `StateChanged()`, which broadcasts and updates the lobby. To finish, call `EndGame()`. Override `Score`, `Title`, `OnCreated` and `OnPlayerJoined` as needed.
   - Keep the rules in a pure static class (`{{Game}}Rules`) so they can be tested without actors. Take randomness through an interface the tests can replace (see `ITilePlacer`).
4. **Client** (template D). In `BoardCutter.Games.{{Game}}/client/`:
   - `index.ts` default-exports `{ tag: "{{tag}}", component }`;
   - `{{Game}}.svelte` takes the `GameComponentProps` `{ session, playerName, newGame }`. It renders `session.state` and calls `session.send("type", payload)`.
   - Import shared code only through `$shared/...`. Keep styles scoped, with no `:global` rules.
   - Hand this step to the `frontend-dev` agent if it is available. Tell it the state shape and the command types.
5. **Tests** (template E):
   - `{{Game}}ModuleContractTests : GameModuleContractTests<{{Game}}Module>`, listing `CommandTypes`. This alone covers creation, resync, rejecting non-players and `ParseCommand` robustness.
   - Actor tests using `GameActorTestKit<{{Game}}Module>`: a happy path, a rule violation that produces a `GameError`, and the game ending, which sends `GameEnded` to the parent.
   - `[Theory]` tests for the rule functions.

## Rules that are easy to get wrong

- Never block in an actor (`.Result`, `.Wait()`). Never use `Sender` or `Context` after an `await` or inside a deferred lambda without copying it into a local first.
- Command and state records must be immutable. Never put `IActorRef`s or hub objects into them.
- Command type strings and the state shape are a contract with `client/`, so change both sides together. The client receives the state camelCased (`System.Text.Json`), and enums arrive as numbers.
- The tag must be identical in `GameInfo`, in `client/index.ts` and in any links.
- Players are identified by `Player.Id` on the server. The client only knows its own `playerName`, which is unique per user, so include player names in the state if the UI needs to say "your turn".

## Finish

Run `dotnet build build.proj`, `dotnet test build.proj`, `npm run check` and `npm run build`. Confirm with `git status` that only the two new folders were added. Report:
- the tag, the commands and the state shape;
- the test results, with output for any failure;
- how to play it: `/play/{{tag}}`, or from the lobby.
