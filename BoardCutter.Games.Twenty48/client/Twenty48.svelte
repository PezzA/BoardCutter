<script lang="ts" module>
  // Mirrors the C# NumberCell / Point2D / PublicVisible records (camelCase over SignalR).
  interface Point {
    x: number;
    y: number;
  }

  interface Cell {
    id: number;
    value: number;
    point: Point;
    new: boolean;
    merged: boolean;
    destroy: boolean;
  }

  export interface Twenty48State {
    gameId: string;
    score: number;
    status: number;
    gridSize: number;
    cells: Cell[];
  }
</script>

<script lang="ts">
  import { GameStatus, type GameComponentProps } from "$shared/games";
  import { debug } from "$shared/debug";

  let { session, newGame }: GameComponentProps<Twenty48State> = $props();

  // Sorted by id so the DOM order is stable between updates: ids only grow, so tiles are only ever
  // appended or removed. (If Svelte had to move a tile's element, its slide transition would be lost.)
  let cells = $derived([...(session.state?.cells ?? [])].sort((a, b) => a.id - b.id));
  let score = $derived(session.state?.score ?? 0);
  let status = $derived(session.state?.status ?? 0);

  // Game board constants
  const cellWidth = 75;
  const cellMargin = 5;
  const gridWidth = 4;
  // Tiles slide for 0.1s, then merged and newly placed tiles pop in (0.15s). Keep in step with the CSS below.
  const animationLockoutDurationMs = 250;

  let animLocked = $state(false);

  // Touch/Swipe variables
  let touchStartX = 0;
  let touchStartY = 0;

  const gridBorder = 3; // the coloured "ready" border; matches .grid in the CSS
  // Tiles are absolutely positioned inside the border, so the grid is the tiles and gaps plus the border.
  const gridSizePx = gridWidth * cellWidth + (gridWidth + 1) * cellMargin + 2 * gridBorder;

  function toPixels(input: number): number {
    return input * (cellWidth + cellMargin) + cellMargin;
  }

  type Direction = "up" | "down" | "left" | "right";

  const keyDirections: Record<string, Direction> = {
    ArrowUp: "up",
    w: "up",
    ArrowDown: "down",
    s: "down",
    ArrowLeft: "left",
    a: "left",
    ArrowRight: "right",
    d: "right",
  };

  function sendMove(direction: Direction) {
    if (session.isPlayer && status !== GameStatus.Complete) session.send("move", { direction });
  }

  function handleTouchStart(e: TouchEvent) {
    if (e.touches.length === 1) {
      touchStartX = e.touches[0].clientX;
      touchStartY = e.touches[0].clientY;
    }
  }

  function handleTouchEnd(e: TouchEvent) {
    if (e.changedTouches.length !== 1) return;
    e.preventDefault();

    const dx = e.changedTouches[0].clientX - touchStartX;
    const dy = e.changedTouches[0].clientY - touchStartY;
    const minDistance = 30;
    if (Math.abs(dx) < minDistance && Math.abs(dy) < minDistance) return;

    if (Math.abs(dx) > Math.abs(dy)) sendMove(dx > 0 ? "right" : "left");
    else sendMove(dy > 0 ? "down" : "up");
  }

  function keydown(e: KeyboardEvent) {
    if (e.repeat || animLocked) return;

    const direction = keyDirections[e.key];
    if (direction) {
      e.preventDefault();
      sendMove(direction);
    }
  }

  // Briefly ignore input after each update so tile animations can finish.
  $effect(() => {
    if (cells.length > 0) {
      animLocked = true;
      const timer = setTimeout(() => (animLocked = false), animationLockoutDurationMs);
      return () => clearTimeout(timer);
    }
  });

  /** Merged-away tiles sit under the merged result; new tiles sit on top. */
  function layer(cell: Cell): number {
    if (cell.destroy) return 1;
    return cell.new ? 3 : 2;
  }
</script>

<svelte:window onkeydown={keydown} />

<div class="game-window">
  {#if cells.length > 0}
    <div
      class="game-board"
      ontouchstart={handleTouchStart}
      ontouchend={handleTouchEnd}
    >
      <div class="score">Score: {score}</div>

      <div
        style="width: {gridSizePx}px; height: {gridSizePx}px;"
        class={["grid", { "game-over": status === GameStatus.Complete }, debug && (animLocked ? "locked" : "unlocked")]}
      >
        <!-- Base grid cells (always visible) -->
        {#each Array(gridWidth * gridWidth) as _, i}
          <div
            class="cell cell-base"
            style="
              left: {toPixels(i % gridWidth)}px;
              top: {toPixels(Math.floor(i / gridWidth))}px;
              width: {cellWidth}px;
              height: {cellWidth}px;
            "
          ></div>
        {/each}

        <!--
          Tiles. Each keeps its element between updates (keyed by id), so a change of position
          slides it (CSS transition on left/top). Tiles that merged are still sent for one update
          with destroy = true and the merge square as their position: they slide in underneath
          and the merged tile pops up on top of them once they arrive.
        -->
        {#each cells as cell (cell.id)}
          <div
            class={[
              "cell",
              "tile",
              `cell-${cell.value}`,
              { placed: cell.new && !cell.merged, merged: cell.merged, destroyed: cell.destroy },
            ]}
            style="
              left: {toPixels(cell.point.x)}px;
              top: {toPixels(cell.point.y)}px;
              width: {cellWidth}px;
              height: {cellWidth}px;
              z-index: {layer(cell)};
            "
          >
            {cell.value}
          </div>
        {/each}
      </div>

      {#if status === GameStatus.Complete}
        <div class="game-over-overlay">
          <div class="game-over-message">Game Over</div>
          {#if session.isPlayer}
            <button class="play-again-button" onclick={newGame}>Play Again</button>
          {/if}
        </div>
      {/if}
    </div>
  {/if}
</div>

<style>
  .game-window {
    max-width: 800px;
    margin: 0 auto;
    text-align: center;
    font-family: Arial, sans-serif;
  }

  .game-board {
    position: relative;
    display: inline-block;
    margin: 1rem auto 0;
    touch-action: none;
  }

  .score {
    font-size: 1.5rem;
    margin-bottom: 0.5rem;
  }

  .grid {
    position: relative;
    box-sizing: border-box;
    margin: 1rem 0;
    background-color: #bbada0;
    border: 3px solid transparent;
    border-radius: 6px;
    transition: border-color 0.3s ease;
  }

  /* Debug mode only (?debug=1): amber while tile animations run (input ignored), green when ready. */
  .grid.locked {
    border-color: #ffb300;
  }

  .grid.unlocked {
    border-color: #4caf50;
  }

  .grid.game-over {
    opacity: 0.3;
    filter: grayscale(50%);
    pointer-events: none;
  }

  .cell {
    position: absolute;
    display: flex;
    align-items: center;
    justify-content: center;
    font-weight: bold;
    font-size: 2rem;
    border-radius: 3px;
  }

  .cell-base {
    background-color: rgba(238, 228, 218, 0.35);
    z-index: 0;
  }

  /* Sliding: only position is animated, so colours and size change instantly. */
  .tile {
    transition:
      left 0.1s ease-in-out,
      top 0.1s ease-in-out;
  }

  /* A newly placed tile appears after the others have finished sliding. */
  .tile.placed {
    animation: appear 0.15s ease-out 0.1s backwards;
  }

  @keyframes appear {
    from {
      transform: scale(0);
    }
    to {
      transform: scale(1);
    }
  }

  /* The merged tile pops up over the two tiles that slid together. */
  .tile.merged {
    animation: merge-pop 0.15s ease-in-out 0.1s backwards;
  }

  @keyframes merge-pop {
    0% {
      transform: scale(0);
    }
    70% {
      transform: scale(1.2);
    }
    100% {
      transform: scale(1);
    }
  }

  /* Cell colors */
  .cell-2 {
    background-color: #eee4da;
    color: #776e65;
  }
  .cell-4 {
    background-color: #ede0c8;
    color: #776e65;
  }
  .cell-8 {
    background-color: #f2b179;
    color: #f9f6f2;
  }
  .cell-16 {
    background-color: #f59563;
    color: #f9f6f2;
  }
  .cell-32 {
    background-color: #f67c5f;
    color: #f9f6f2;
  }
  .cell-64 {
    background-color: #f65e3b;
    color: #f9f6f2;
  }
  .cell-128 {
    background-color: #edcf72;
    color: #f9f6f2;
    font-size: 1.75rem;
  }
  .cell-256 {
    background-color: #edcc61;
    color: #f9f6f2;
    font-size: 1.75rem;
  }
  .cell-512 {
    background-color: #edc850;
    color: #f9f6f2;
    font-size: 1.75rem;
  }
  .cell-1024 {
    background-color: #edc53f;
    color: #f9f6f2;
    font-size: 1.5rem;
  }
  .cell-2048 {
    background-color: #edc22e;
    color: #f9f6f2;
    font-size: 1.5rem;
  }
  .cell-4096 {
    background-color: #3c3a32;
    color: #f9f6f2;
    font-size: 1.25rem;
  }

  .game-over-overlay {
    position: absolute;
    top: 0;
    left: 0;
    right: 0;
    bottom: 0;
    background-color: rgba(238, 228, 218, 0.73);
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    border-radius: 6px;
  }

  .game-over-message {
    font-size: 3rem;
    font-weight: bold;
    color: #776e65;
    margin-bottom: 1rem;
  }

  .play-again-button {
    background-color: #8f7a66;
    color: #f9f6f2;
    border: none;
    padding: 1rem 2rem;
    font-size: 1.2rem;
    font-weight: bold;
    border-radius: 3px;
    cursor: pointer;
    transition: background-color 0.2s;
  }

  .play-again-button:hover {
    background-color: #9f8a76;
  }
</style>
