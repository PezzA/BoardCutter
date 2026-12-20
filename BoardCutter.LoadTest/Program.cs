using System.Diagnostics;
using System.Text.Json;

using Microsoft.AspNetCore.SignalR.Client;

namespace BoardCutter.LoadTest;

/// <summary>
/// Plays many 2048 games at once through the generic game hub (/gamehub), the same way the
/// browser client does: Create("2048"), then Send(gameId, "move", { direction }).
/// </summary>
public class Program
{
    private const string GameTag = "2048";
    private static readonly string[] Directions = ["up", "down", "left", "right"];
    private static readonly Random Random = new();

    public static async Task Main(string[] args)
    {
        Console.WriteLine("BoardCutter 2048 Load Test Client");
        Console.WriteLine("=================================\n");

        var serverUrl = (args.Length > 0 ? args[0] : "http://localhost:5152").TrimEnd('/');
        var concurrentClients = args.Length > 1 ? int.Parse(args[1]) : 1;
        var movesPerGame = args.Length > 2 ? int.Parse(args[2]) : 100;
        var staggerDelayMs = args.Length > 3 ? int.Parse(args[3]) : 0;

        Console.WriteLine($"Server URL: {serverUrl}");
        Console.WriteLine($"Concurrent Clients: {concurrentClients}");
        Console.WriteLine($"Moves per Game: {movesPerGame}");
        Console.WriteLine($"Stagger Delay: {staggerDelayMs}ms");
        Console.WriteLine();

        var stats = new LoadTestStats();
        var stopwatch = Stopwatch.StartNew();

        var tasks = new List<Task>();
        for (var i = 0; i < concurrentClients; i++)
        {
            tasks.Add(RunGameClient(i, serverUrl, movesPerGame, stats));
            if (staggerDelayMs > 0 && i < concurrentClients - 1)
            {
                await Task.Delay(staggerDelayMs);
            }
        }

        await Task.WhenAll(tasks);
        stopwatch.Stop();

        var seconds = stopwatch.Elapsed.TotalSeconds;
        Console.WriteLine("\n=================================");
        Console.WriteLine("Load Test Results");
        Console.WriteLine("=================================");
        Console.WriteLine($"Total Duration: {seconds:F2}s");
        Console.WriteLine($"Games Created: {stats.GamesCreated}");
        Console.WriteLine($"Games Finished: {stats.GamesFinished}");
        Console.WriteLine($"Moves Sent: {stats.TotalMoves}");
        Console.WriteLine($"Failed Moves: {stats.FailedMoves}");
        Console.WriteLine($"State Updates Received: {stats.StateUpdates}");
        Console.WriteLine($"Disconnections: {stats.Disconnections}");
        Console.WriteLine($"Errors: {stats.Errors}");
        Console.WriteLine($"Average Moves/sec: {stats.TotalMoves / seconds:F2}");
        if (stats.TotalMoves > 0)
        {
            Console.WriteLine($"Success Rate: {(double)(stats.TotalMoves - stats.FailedMoves) / stats.TotalMoves * 100:F2}%");
        }
    }

    private static async Task RunGameClient(int clientId, string serverUrl, int movesPerGame, LoadTestStats stats)
    {
        HubConnection? connection = null;
        var gameOver = false;

        try
        {
            // Any HTTP request issues the anonymous BoardCutter cookie; the hub requires it.
            var cookies = new System.Net.CookieContainer();
            using (var httpClient = new HttpClient(new HttpClientHandler { CookieContainer = cookies }))
            {
                var response = await httpClient.GetAsync($"{serverUrl}/health");
                Console.WriteLine($"[Client {clientId}] Pre-auth request status: {response.StatusCode}");
            }

            connection = new HubConnectionBuilder()
                .WithUrl($"{serverUrl}/gamehub", options =>
                {
                    options.Cookies = cookies;
                    options.HttpMessageHandlerFactory = _ => new HttpClientHandler { CookieContainer = cookies };
                })
                .WithAutomaticReconnect()
                .Build();

            connection.On<JsonElement>("GameState", state =>
            {
                Interlocked.Increment(ref stats.StateUpdates);

                // GameStatus.Complete = 3
                if (!gameOver && state.TryGetProperty("status", out var status) && status.GetInt32() == 3)
                {
                    gameOver = true;
                    Interlocked.Increment(ref stats.GamesFinished);
                    Console.WriteLine($"[Client {clientId}] Game over! Final score: {state.GetProperty("score").GetInt32()}");
                }
            });

            connection.On<string>("GameError", error =>
            {
                Console.WriteLine($"[Client {clientId}] Server error: {error}");
                Interlocked.Increment(ref stats.Errors);
            });

            connection.Closed += error =>
            {
                Console.WriteLine($"[Client {clientId}] Connection closed: {error?.Message ?? "normally"}");
                Interlocked.Increment(ref stats.Disconnections);
                return Task.CompletedTask;
            };

            await connection.StartAsync();

            var gameId = await connection.InvokeAsync<string>("Create", GameTag);
            Interlocked.Increment(ref stats.GamesCreated);
            Console.WriteLine($"[Client {clientId}] Playing game {gameId}");

            var moveCount = 0;
            for (; moveCount < movesPerGame && !gameOver; moveCount++)
            {
                var direction = Directions[Random.Next(Directions.Length)];

                try
                {
                    await connection.InvokeAsync("Send", gameId, "move", new { direction });
                    Interlocked.Increment(ref stats.TotalMoves);

                    // Small delay between moves to simulate realistic gameplay
                    await Task.Delay(Random.Next(50, 150));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Client {clientId}] Move failed: {ex.Message}");
                    Interlocked.Increment(ref stats.FailedMoves);
                }
            }

            Console.WriteLine($"[Client {clientId}] Completed {moveCount} moves");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Client {clientId}] Error: {ex.Message}");
            Interlocked.Increment(ref stats.Errors);
        }
        finally
        {
            if (connection != null)
            {
                await connection.DisposeAsync();
            }
        }
    }

    private class LoadTestStats
    {
        public int GamesCreated;
        public int GamesFinished;
        public int TotalMoves;
        public int FailedMoves;
        public int StateUpdates;
        public int Disconnections;
        public int Errors;
    }
}
