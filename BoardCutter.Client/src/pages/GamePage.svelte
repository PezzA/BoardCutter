<script lang="ts">
  import { onDestroy, onMount, untrack, type Component } from "svelte";
  import StatusBar from "../Shared/StatusBar.svelte";
  import { GameSession } from "../Shared/gameSession.svelte";
  import { getGameClient, type GameComponentProps } from "../Shared/games";
  import { playPath, router } from "../Shared/router.svelte";

  interface Props {
    tag: string;
    /** Null: create a new game. */
    gameId: string | null;
    displayName: string;
    playerName: string;
  }

  let { tag, gameId, displayName, playerName }: Props = $props();

  // App.svelte re-creates this page per route ({#key}), so reading `tag` once is intended.
  const session = new GameSession(untrack(() => tag));
  let GameComponent = $state<Component<GameComponentProps> | null>(null);
  let missingClient = $state(false);
  let startError = $state<string | null>(null);

  async function newGame() {
    const id = await session.create();
    // Keep this page mounted (and its connection); only the address changes.
    router.setUrl(playPath(tag, id));
  }

  onMount(async () => {
    const client = await getGameClient(tag);
    if (!client) {
      missingClient = true;
      return;
    }
    GameComponent = client.component;

    try {
      await session.connect();
      if (gameId) await session.join(gameId);
      else await newGame();
    } catch (err) {
      startError = String(err);
    }
  });

  onDestroy(() => session.disconnect());
</script>

<StatusBar connectionStatus={session.connectionStatus} />

<h1>{displayName}</h1>

{#if missingClient}
  <p class="message">There is no user interface installed for the game type “{tag}”.</p>
{:else if startError}
  <p class="message error">{startError}</p>
{:else if session.notFound}
  <div class="message">
    <p>This game doesn't exist any more. It may have finished, or the server restarted.</p>
    <button onclick={newGame}>Start a new game</button>
  </div>
{:else if GameComponent && session.state}
  {#if session.isPlayer === false}
    <p class="message">You are watching this game.</p>
  {/if}
  <GameComponent {session} {playerName} {newGame} />
{:else}
  <p class="message">Loading…</p>
{/if}

{#if session.error}
  <div class="toast" role="alert">{session.error}</div>
{/if}

<style>
  h1 {
    text-align: center;
    font-weight: 300;
    font-size: 2.5rem;
  }

  .message {
    text-align: center;
    color: #555;
  }

  .error {
    color: #c62828;
  }

  button {
    padding: 0.6rem 1.2rem;
    font-size: 1rem;
    border: none;
    border-radius: 5px;
    background: #4caf50;
    color: #fff;
    cursor: pointer;
  }

  .toast {
    position: fixed;
    bottom: 1.5rem;
    left: 50%;
    transform: translateX(-50%);
    background: #333;
    color: #fff;
    padding: 0.6rem 1.2rem;
    border-radius: 5px;
  }
</style>
