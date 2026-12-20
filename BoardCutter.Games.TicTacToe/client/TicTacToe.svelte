<script lang="ts" module>
  import type { GameStatus } from "$shared/games";

  /** Mirrors TicTacToeState (camelCase). */
  export interface TicTacToeState {
    gameId: string;
    status: GameStatus;
    /** Player names by seat: 0 = X (moves first), 1 = O. */
    players: string[];
    /** 9 cells, row by row: -1 empty, otherwise the seat that marked it. */
    board: number[];
    currentTurn: number;
    winner: number | null;
    winningLine: number[] | null;
  }
</script>

<script lang="ts">
  import { GameStatus as Status, type GameComponentProps } from "$shared/games";

  let { session, playerName, newGame }: GameComponentProps<TicTacToeState> = $props();

  const marks = ["X", "O"];

  // GamePage only renders this component once state has arrived.
  let game = $derived(session.state!);
  let mySeat = $derived(game.players.indexOf(playerName));
  let myTurn = $derived(game.status === Status.Running && game.currentTurn === mySeat);

  let message = $derived.by(() => {
    if (game.status === Status.SettingUp) return "Waiting for an opponent. Share this page's address to invite someone.";
    if (game.status === Status.Complete) {
      if (game.winner === null) return "It's a draw.";
      return game.winner === mySeat ? "You win!" : `${game.players[game.winner]} wins.`;
    }
    if (myTurn) return `Your turn (${marks[mySeat]})`;
    return `${game.players[game.currentTurn]}'s turn (${marks[game.currentTurn]})`;
  });

  function play(cell: number) {
    if (myTurn && game.board[cell] === -1) session.send("play", { cell });
  }
</script>

<div class="tictactoe">
  <div class="players">
    {#each game.players as name, seat (seat)}
      <span class={["player", { active: game.status === Status.Running && game.currentTurn === seat }]}>
        <strong>{marks[seat]}</strong> {name}{seat === mySeat ? " (you)" : ""}
      </span>
    {/each}
  </div>

  <p class="message">{message}</p>

  <div class={["board", { "my-turn": myTurn }]}>
    {#each game.board as value, cell (cell)}
      <button
        class={["cell", { winning: game.winningLine?.includes(cell) }]}
        disabled={!myTurn || value !== -1}
        onclick={() => play(cell)}
        aria-label={value === -1 ? `Square ${cell + 1}, empty` : `Square ${cell + 1}, ${marks[value]}`}
      >
        {value === -1 ? "" : marks[value]}
      </button>
    {/each}
  </div>

  {#if game.status === Status.Complete && mySeat >= 0}
    <button class="again" onclick={newGame}>Play again</button>
  {/if}
</div>

<style>
  .tictactoe {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 1rem;
    font-family: Arial, sans-serif;
  }

  .players {
    display: flex;
    gap: 1.5rem;
  }

  .player {
    padding: 0.3rem 0.8rem;
    border-radius: 999px;
    border: 2px solid transparent;
  }

  .player.active {
    border-color: #4caf50;
  }

  .message {
    margin: 0;
    font-size: 1.2rem;
  }

  .board {
    display: grid;
    grid-template-columns: repeat(3, 90px);
    grid-template-rows: repeat(3, 90px);
    gap: 6px;
    padding: 6px;
    background: #455a64;
    border-radius: 8px;
    border: 3px solid transparent;
  }

  .board.my-turn {
    border-color: #4caf50;
  }

  .cell {
    font-size: 3rem;
    font-weight: bold;
    color: #263238;
    background: #eceff1;
    border: none;
    border-radius: 4px;
  }

  .cell:not(:disabled) {
    cursor: pointer;
  }

  .cell:not(:disabled):hover {
    background: #fff;
  }

  .cell:disabled {
    color: #263238;
  }

  .cell.winning {
    background: #a5d6a7;
  }

  .again {
    padding: 0.6rem 1.2rem;
    font-size: 1rem;
    border: none;
    border-radius: 5px;
    background: #4caf50;
    color: #fff;
    cursor: pointer;
  }
</style>
