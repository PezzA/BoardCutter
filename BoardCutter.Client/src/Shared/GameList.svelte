<script lang="ts">
  import { onMount, onDestroy } from "svelte";
  import StatusBar from "./StatusBar.svelte";
  import GameCard from "./GameCard.svelte";
  import { createSignalRConnection, type ConnectionStatus } from "./signalr";
  import type { GameInfo, LobbyGame } from "./games";
  import { playPath, router } from "./router.svelte";

  interface Props {
    gameTypes: GameInfo[];
  }

  let { gameTypes }: Props = $props();

  let games = $state<LobbyGame[]>([]);
  let loading = $state(true);
  let error = $state<string | null>(null);
  let connectionStatus = $state<ConnectionStatus>("disconnected");

  let maxPlayersByTag = $derived(new Map(gameTypes.map((t) => [t.tag, t.maxPlayers])));

  const connection = createSignalRConnection({ hubUrl: "/gamelobbyhub", withCredentials: true, automaticReconnect: true });

  connection.onStatusChange(async (status) => {
    const reconnected = status === "connected" && connectionStatus === "reconnecting";
    connectionStatus = status;
    // A reconnect is a new connection: rejoin the lobby group.
    if (reconnected) await connection.invoke("JoinLobby");
  });

  connection.on("GameListUpdated", (gameList: LobbyGame[]) => {
    games = gameList ?? [];
    loading = false;
  });

  async function connect(): Promise<void> {
    error = null;
    try {
      await connection.connect();
      await connection.invoke("JoinLobby"); // replies with GameListUpdated
    } catch (err) {
      error = `Failed to connect to the lobby: ${err}`;
      loading = false;
    }
  }

  onMount(connect);
  onDestroy(() => connection.disconnect());
</script>

<div class="game-list-container">
  <StatusBar {connectionStatus} />

  <div class="header">
    <h2>Start a game</h2>
  </div>

  <div class="game-types">
    {#each gameTypes as type (type.tag)}
      <a class="game-type" href={playPath(type.tag)} onclick={router.link}>
        <strong>{type.displayName}</strong>
        <span class="players">
          {type.minPlayers === type.maxPlayers ? type.maxPlayers : `${type.minPlayers}–${type.maxPlayers}`}
          {type.maxPlayers === 1 ? "player" : "players"}
        </span>
        {#if type.description}<span class="description">{type.description}</span>{/if}
      </a>
    {:else}
      <p class="no-games">No games are installed.</p>
    {/each}
  </div>

  <div class="header">
    <h2>Games in progress</h2>
  </div>

  {#if error}
    <div class="error-message">
      <strong>Error:</strong>
      {error}
      <button class="retry-button" onclick={connect}>Retry Connection</button>
    </div>
  {/if}

  {#if loading}
    <div class="loading">
      <div class="loading-spinner"></div>
      <p>Loading games...</p>
    </div>
  {:else if games.length === 0}
    <div class="no-games">
      <p>No active games found.</p>
    </div>
  {:else}
    <div class="games-grid">
      {#each games as game (game.id)}
        <GameCard {game} maxPlayers={maxPlayersByTag.get(game.tag)} />
      {/each}
    </div>
  {/if}
</div>

<style>
  .game-list-container {
    max-width: 1200px;
    margin: 0 auto;
    padding: 1rem;
    font-family: Arial, sans-serif;
  }

  .header {
    display: flex;
    justify-content: space-between;
    align-items: center;
    margin-bottom: 1rem;
    padding-bottom: 1rem;
    border-bottom: 2px solid #e0e0e0;
  }

  .header h2 {
    margin: 0;
    color: #333;
  }

  .error-message {
    background-color: #ffebee;
    border: 1px solid #f44336;
    border-radius: 5px;
    padding: 1rem;
    margin-bottom: 1rem;
    color: #c62828;
  }

  .retry-button {
    background-color: #f44336;
    color: white;
    border: none;
    padding: 0.5rem 1rem;
    border-radius: 3px;
    cursor: pointer;
    margin-left: 1rem;
  }

  .loading {
    display: flex;
    flex-direction: column;
    align-items: center;
    padding: 2rem;
  }

  .loading-spinner {
    width: 40px;
    height: 40px;
    border: 4px solid #f0f0f0;
    border-top: 4px solid #2196f3;
    border-radius: 50%;
    animation: spin 1s linear infinite;
  }

  @keyframes spin {
    0% {
      transform: rotate(0deg);
    }
    100% {
      transform: rotate(360deg);
    }
  }

  .no-games {
    text-align: center;
    padding: 2rem;
    color: #666;
  }

  .games-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(300px, 1fr));
    gap: 1rem;
  }

  .game-types {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(220px, 1fr));
    gap: 1rem;
    margin-bottom: 2rem;
  }

  .game-type {
    display: flex;
    flex-direction: column;
    gap: 0.25rem;
    padding: 1rem;
    border: 1px solid #ddd;
    border-radius: 8px;
    background: #fff;
    color: #333;
    text-decoration: none;
    box-shadow: 0 2px 4px rgba(0, 0, 0, 0.1);
    transition: box-shadow 0.3s ease;
  }

  .game-type:hover {
    box-shadow: 0 4px 8px rgba(0, 0, 0, 0.15);
  }

  .game-type strong {
    font-size: 1.2rem;
  }

  .game-type .players,
  .game-type .description {
    color: #666;
    font-size: 0.9rem;
  }
</style>
