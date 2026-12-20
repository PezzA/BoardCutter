import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vite'
import { svelte } from '@sveltejs/vite-plugin-svelte'

const repoRoot = fileURLToPath(new URL('..', import.meta.url))

// ASP.NET backend that serves the hubs, /api, auth and /health. Aspire sets BACKEND_URL.
const backend = process.env.BACKEND_URL ?? 'http://localhost:5152'

// https://vitejs.dev/config/
export default defineConfig({
    plugins: [svelte()],
    resolve: {
        alias: {
            // Shared client code, importable from game projects' client folders.
            $shared: fileURLToPath(new URL('./src/Shared', import.meta.url)),
        },
    },
    server: {
        port: 5173,
        strictPort: true,
        host: 'localhost',
        fs: {
            // Game UIs live in ../BoardCutter.Games.*/client
            allow: [repoRoot],
        },
        // Same-origin in development: the browser only talks to Vite, which forwards these.
        // changeOrigin stays false so the backend sees localhost:5173 (cookies, Auth0 redirect URLs).
        proxy: {
            '/gamehub': { target: backend, ws: true },
            '/gamelobbyhub': { target: backend, ws: true },
            '/api': backend,
            '/login': backend,
            '/logout': backend,
            '/callback': backend,
            '/signout-callback-oidc': backend,
            '/health': backend,
        },
    },
    build: {
        // Served by ASP.NET in production (UseStaticFiles + MapFallbackToFile("index.html")).
        outDir: '../BoardCutter.Web/wwwroot',
        emptyOutDir: true,
    },
})
