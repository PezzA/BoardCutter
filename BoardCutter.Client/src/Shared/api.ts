import type { GameInfo } from "./games";

export interface CurrentUser {
  name: string | null;
  isAnonymous: boolean;
}

async function getJson<T>(url: string): Promise<T> {
  const response = await fetch(url, { credentials: "include" });
  if (!response.ok) throw new Error(`${url}: ${response.status}`);
  return response.json();
}

/** The signed-in user (anonymous users get a generated name). */
export const fetchCurrentUser = () => getJson<CurrentUser>("/api/me");

/** The installed game types. */
export const fetchGameTypes = () => getJson<GameInfo[]>("/api/games");
