<script lang="ts">
  import { GameStatus, type LobbyGame } from "./games";
  import { playPath, router } from "./router.svelte";

  interface Props {
    game: LobbyGame;
    /** From the game's type; undefined if that type is no longer installed. */
    maxPlayers?: number;
  }

  let { game, maxPlayers }: Props = $props();

  const statusLabels: Record<GameStatus, string> = {
    [GameStatus.SettingUp]: "waiting",
    [GameStatus.Running]: "active",
    [GameStatus.Results]: "results",
    [GameStatus.Complete]: "finished",
  };

  let canJoin = $derived(
    game.status === GameStatus.SettingUp && maxPlayers !== undefined && game.players.length < maxPlayers,
  );
</script>

<div class="game-card">
  <div class="game-header">
    <h3 class="game-title">{game.title || `Game ${game.id}`}</h3>
    <span
      class="game-status"
      class:active={game.status === GameStatus.Running}
      class:waiting={game.status === GameStatus.SettingUp}
      class:full={game.status >= GameStatus.Results}
    >
      {statusLabels[game.status] ?? "unknown"}
    </span>
  </div>

  <div class="game-info">
    <div class="info-row">
      <span class="label">Players:</span>
      <span class="value">{game.players.length}{maxPlayers ? ` / ${maxPlayers}` : ""}</span>
    </div>

    <div class="info-row">
      <span class="label">Score:</span>
      <span class="value score-value">{game.score}</span>
    </div>

    {#if game.players.length > 0}
      <div class="info-row">
        <span class="label">Host:</span>
        <span class="value">{game.players[0].name || "Anonymous"}</span>
      </div>
    {/if}
  </div>

  <div class="game-actions">
    <a class="join-button" href={playPath(game.tag, game.id)} onclick={router.link}>
      {canJoin ? "Join game" : "Open"}
    </a>
  </div>
</div>

<style>
  .game-card {
    border: 1px solid #ddd;
    border-radius: 8px;
    padding: 1rem;
    background-color: #fff;
    box-shadow: 0 2px 4px rgba(0, 0, 0, 0.1);
    transition: box-shadow 0.3s ease;
  }

  .game-card:hover {
    box-shadow: 0 4px 8px rgba(0, 0, 0, 0.15);
  }

  .game-header {
    display: flex;
    justify-content: space-between;
    align-items: center;
    margin-bottom: 1rem;
  }

  .game-title {
    margin: 0;
    font-size: 1.2rem;
    color: #333;
  }

  .game-status {
    padding: 0.25rem 0.75rem;
    border-radius: 15px;
    font-size: 0.8rem;
    font-weight: 500;
    text-transform: uppercase;
  }

  .game-status.active {
    background-color: #e8f5e8;
    color: #2e7d32;
  }

  .game-status.waiting {
    background-color: #fff3e0;
    color: #f57c00;
  }

  .game-status.full {
    background-color: #ffebee;
    color: #c62828;
  }

  .game-info {
    margin-bottom: 1rem;
  }

  .info-row {
    display: flex;
    justify-content: space-between;
    margin-bottom: 0.5rem;
  }

  .label {
    font-weight: 500;
    color: #666;
  }

  .value {
    color: #333;
  }

  .score-value {
    font-weight: 600;
    color: #2196f3;
  }

  .game-actions {
    display: flex;
    gap: 0.5rem;
  }

  .join-button {
    flex: 1;
    display: block;
    text-align: center;
    text-decoration: none;
    background-color: #4caf50;
    color: white;
    border: none;
    padding: 0.75rem;
    border-radius: 5px;
    cursor: pointer;
    font-size: 1rem;
    transition: background-color 0.3s ease;
  }

  .join-button:hover {
    background-color: #45a049;
  }
</style>
