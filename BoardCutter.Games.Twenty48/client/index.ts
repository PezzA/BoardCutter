import type { GameClient } from "$shared/games";
import Twenty48, { type Twenty48State } from "./Twenty48.svelte";

/** Picked up automatically by BoardCutter.Client (src/Shared/games.ts). */
const client: GameClient<Twenty48State> = {
  tag: "2048", // must match Twenty48Module.Info.Tag
  component: Twenty48,
};

export default client;
