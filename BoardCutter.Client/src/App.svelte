<script lang="ts">
  import { onMount } from "svelte";
  import GameList from "./Shared/GameList.svelte";
  import GamePage from "./pages/GamePage.svelte";
  import { fetchCurrentUser, fetchGameTypes, type CurrentUser } from "./Shared/api";
  import type { GameInfo } from "./Shared/games";
  import { playPath, router } from "./Shared/router.svelte";

  let user = $state<CurrentUser | null>(null);
  let gameTypes = $state<GameInfo[]>([]);
  let loadError = $state<string | null>(null);

  onMount(async () => {
    try {
      // /api/me first: it establishes the anonymous session cookie used by the hubs.
      user = await fetchCurrentUser();
      gameTypes = await fetchGameTypes();
    } catch (err) {
      loadError = `Could not reach the server: ${err}`;
    }
  });

  let route = $derived(router.route);
  let currentType = $derived(route.name === "play" ? gameTypes.find((t) => t.tag === route.tag) : undefined);

  $effect(() => {
    document.title = currentType ? `${currentType.displayName} - BoardCutter` : "BoardCutter";
  });
</script>

<header>
  <nav>
    <a class="brand" href="/" onclick={router.link}>BoardCutter</a>
    {#each gameTypes as type (type.tag)}
      <a href={playPath(type.tag)} onclick={router.link}>{type.displayName}</a>
    {/each}
    <span class="spacer"></span>
    {#if user}
      <span class="user">{user.name}</span>
      {#if user.isAnonymous}
        <a href="/login">Login</a>
      {:else}
        <a href="/logout">Logout</a>
      {/if}
    {/if}
  </nav>
</header>

<main>
  {#if loadError}
    <p class="error">{loadError}</p>
  {:else if !user}
    <p class="loading">Loading…</p>
  {:else if route.name === "lobby"}
    <h1>Welcome to BoardCutter</h1>
    <GameList {gameTypes} />
  {:else if route.name === "play"}
    {#key route.tag + (route.gameId ?? "")}
      <GamePage tag={route.tag} gameId={route.gameId} displayName={currentType?.displayName ?? route.tag} playerName={user.name} />
    {/key}
  {:else}
    <h1>Page not found</h1>
    <p><a href="/" onclick={router.link}>Back to the lobby</a></p>
  {/if}
</main>

<style>
  header {
    background: #fff;
    border-bottom: 1px solid #e5e5e5;
    box-shadow: 0 0.25rem 0.75rem rgba(0, 0, 0, 0.05);
  }

  nav {
    display: flex;
    align-items: center;
    gap: 1.25rem;
    max-width: 1200px;
    margin: 0 auto;
    padding: 0.75rem 1rem;
  }

  nav a {
    color: #222;
    text-decoration: none;
  }

  nav a:hover {
    text-decoration: underline;
  }

  .brand {
    font-weight: bold;
  }

  .spacer {
    flex: 1;
  }

  .user {
    color: #666;
  }

  main {
    max-width: 1200px;
    margin: 0 auto;
    padding: 1rem;
  }

  h1 {
    text-align: center;
    font-weight: 300;
    font-size: 2.5rem;
  }

  .error {
    color: #c62828;
  }

  .loading {
    text-align: center;
    color: #666;
  }
</style>
