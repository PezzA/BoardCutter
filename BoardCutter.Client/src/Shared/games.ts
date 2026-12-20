import type { Component } from "svelte";
import type { GameSession } from "./gameSession.svelte";

/** Mirrors BoardCutter.Core.GameStatus. */
export enum GameStatus {
  SettingUp = 0,
  Running = 1,
  Results = 2,
  Complete = 3,
}

/** Mirrors BoardCutter.Games.Abstractions.GameInfo (GET /api/games). */
export interface GameInfo {
  tag: string;
  displayName: string;
  minPlayers: number;
  maxPlayers: number;
  description?: string | null;
}

/** Mirrors GameManagerNotifications.BaseGameNotification (lobby game list entries). */
export interface LobbyGame {
  id: string;
  title: string;
  tag: string;
  status: GameStatus;
  players: { id: string; name: string }[];
  score: number;
}

/** Props every game component receives. */
export interface GameComponentProps<TState = any> {
  /** Connection to this game: `state`, `isPlayer`, `send(type, payload)`, `on(method, cb)`. */
  session: GameSession<TState>;
  /** The signed-in user's name; matches `Player.Name` in game state (players are keyed by name). */
  playerName: string;
  /** Start a new game of the same type (e.g. a "Play again" button). */
  newGame: () => Promise<void>;
}

/**
 * What a game's `client/index.ts` default-exports. Discovered automatically from
 * `BoardCutter.Games.*\/client/index.ts`; `tag` must match the server module's GameInfo.Tag.
 */
export interface GameClient<TState = any> {
  tag: string;
  component: Component<GameComponentProps<TState>>;
}

// Every game project's client entry. Each becomes its own chunk, loaded only when a game page opens.
const clientModules = import.meta.glob<{ default: GameClient }>("../../../BoardCutter.Games.*/client/index.ts");

let clients: Promise<Map<string, GameClient>> | null = null;

/** The client for a game tag, or null if that game has no UI installed. */
export async function getGameClient(tag: string): Promise<GameClient | null> {
  clients ??= Promise.all(Object.values(clientModules).map((load) => load())).then(
    (modules) => new Map(modules.map((m) => [m.default.tag, m.default])),
  );
  return (await clients).get(tag) ?? null;
}
