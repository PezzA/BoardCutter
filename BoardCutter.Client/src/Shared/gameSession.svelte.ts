import { createSignalRConnection, type ConnectionStatus, type SignalRConnection } from "./signalr";

/**
 * One client's connection to one game on the generic GameHub (/gamehub).
 * Game components read `state` (the game's public state, kept up to date) and call `send`.
 *
 * Server contract (BoardCutter.Games.Abstractions.GameClientMessages):
 * - "GameState"     → state
 * - "GameError"     → error
 * - "GameNotFound"  → notFound
 * Games may also send their own messages (e.g. private hands); subscribe with `on`.
 */
export class GameSession<TState = any> {
  state = $state<TState | null>(null);
  connectionStatus = $state<ConnectionStatus>("disconnected");
  error = $state<string | null>(null);
  notFound = $state(false);
  /** True for a player, false for a spectator, null before joining. */
  isPlayer = $state<boolean | null>(null);
  gameId = $state<string | null>(null);

  readonly tag: string;
  private readonly connection: SignalRConnection;
  private errorTimer: ReturnType<typeof setTimeout> | undefined;

  constructor(tag: string) {
    this.tag = tag;
    this.connection = createSignalRConnection({ hubUrl: "/gamehub", withCredentials: true, automaticReconnect: true });

    this.connection.on("GameState", (state: TState) => {
      this.state = state;
      this.notFound = false;
    });
    this.connection.on("GameError", (message: string) => this.showError(message));
    this.connection.on("GameNotFound", () => {
      this.notFound = true;
      this.state = null;
    });

    this.connection.onStatusChange(async (status) => {
      const reconnected = status === "connected" && this.connectionStatus === "reconnecting";
      this.connectionStatus = status;
      // A reconnect is a new SignalR connection: join again to get back into the game's group.
      if (reconnected && this.gameId) await this.join(this.gameId);
    });
  }

  async connect(): Promise<void> {
    await this.connection.connect();
  }

  async disconnect(): Promise<void> {
    clearTimeout(this.errorTimer);
    await this.connection.disconnect();
  }

  /** Join an existing game (as a player if there is room, otherwise as a spectator). */
  async join(gameId: string): Promise<void> {
    this.gameId = gameId;
    this.isPlayer = await this.connection.invoke("Join", gameId);
  }

  /** Create a new game of this session's type and join it. Returns the new game ID. */
  async create(): Promise<string> {
    this.state = null;
    this.notFound = false;
    const gameId: string = await this.connection.invoke("Create", this.tag);
    this.gameId = gameId;
    this.isPlayer = true;
    return gameId;
  }

  /** Send a game command. Invalid commands come back as `error`. */
  async send(type: string, payload: unknown = {}): Promise<void> {
    if (!this.gameId) return;
    try {
      await this.connection.invoke("Send", this.gameId, type, payload);
    } catch (err) {
      this.showError(String(err));
    }
  }

  /** Subscribe to a game-specific server message. */
  on<T = unknown>(method: string, callback: (payload: T) => void): void {
    this.connection.on(method, callback);
  }

  private showError(message: string) {
    this.error = message;
    clearTimeout(this.errorTimer);
    this.errorTimer = setTimeout(() => (this.error = null), 4000);
  }
}
