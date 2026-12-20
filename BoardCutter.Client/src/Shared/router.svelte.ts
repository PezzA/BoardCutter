/**
 * Minimal History API router. Routes:
 *   /                     → lobby
 *   /play/:tag            → create a new game of that type
 *   /play/:tag/:gameId    → join a game
 */
export type Route =
  | { name: "lobby" }
  | { name: "play"; tag: string; gameId: string | null }
  | { name: "notFound"; path: string };

function parse(path: string): Route {
  const parts = path.split("/").filter(Boolean).map(decodeURIComponent);

  if (parts.length === 0) return { name: "lobby" };
  if (parts[0] === "play" && (parts.length === 2 || parts.length === 3)) {
    return { name: "play", tag: parts[1], gameId: parts[2] ?? null };
  }
  return { name: "notFound", path };
}

class Router {
  route = $state<Route>(parse(window.location.pathname));

  constructor() {
    window.addEventListener("popstate", () => (this.route = parse(window.location.pathname)));
  }

  navigate(path: string, { replace = false } = {}) {
    if (replace) history.replaceState(null, "", path);
    else history.pushState(null, "", path);
    this.route = parse(path);
  }

  /** Change the URL without changing the route (e.g. after creating a game, the page stays mounted). */
  setUrl(path: string) {
    history.replaceState(null, "", path);
  }

  /** onclick handler for in-app links: `<a href="/play/2048" onclick={router.link}>`. */
  link = (event: MouseEvent) => {
    const anchor = event.currentTarget as HTMLAnchorElement;
    if (event.ctrlKey || event.metaKey || event.shiftKey || event.button !== 0) return;
    event.preventDefault();
    this.navigate(anchor.pathname);
  };
}

export const router = new Router();

export const playPath = (tag: string, gameId?: string) =>
  `/play/${encodeURIComponent(tag)}${gameId ? `/${encodeURIComponent(gameId)}` : ""}`;
