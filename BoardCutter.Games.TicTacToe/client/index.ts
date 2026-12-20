import type { GameClient } from "$shared/games";
import TicTacToe, { type TicTacToeState } from "./TicTacToe.svelte";

/** Picked up automatically by BoardCutter.Client (src/Shared/games.ts). */
const client: GameClient<TicTacToeState> = {
  tag: "tictactoe", // must match TicTacToeModule.Info.Tag
  component: TicTacToe,
};

export default client;
