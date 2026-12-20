using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;

namespace BoardCutter.Web.Tests;

/// <summary>Runs the real app in memory: middleware, authentication, module discovery, endpoints and hubs.</summary>
[Trait("Category", "IntegrationTests")]
public class WebAppTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Health_IsHealthy_AndIssuesAnonymousCookie()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("BoardCutter="));
    }

    [Fact]
    public async Task Me_FirstRequestWithoutCookie_IsAnonymousUser()
    {
        var me = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/me");

        Assert.StartsWith("Anonymous-", me.GetProperty("name").GetString());
        Assert.True(me.GetProperty("isAnonymous").GetBoolean());
    }

    [Fact]
    public async Task Games_ListsEveryDiscoveredModule()
    {
        var games = await factory.CreateClient().GetFromJsonAsync<JsonElement[]>("/api/games");

        Assert.NotNull(games);
        var tags = games.Select(g => g.GetProperty("tag").GetString()).ToList();
        Assert.Contains("2048", tags);
        Assert.Contains("tictactoe", tags);
    }

    [Fact]
    public async Task GameHub_CreateAndMove_BroadcastsState()
    {
        await using var connection = await ConnectToGameHub();
        var states = new BlockingStates(connection);

        var gameId = await connection.InvokeAsync<string>("Create", "2048");
        var initial = states.Next();
        Assert.Equal(gameId, initial.GetProperty("gameId").GetString());
        Assert.Equal(2, initial.GetProperty("cells").GetArrayLength());

        await connection.InvokeAsync("Send", gameId, "move", new { direction = "down" });

        Assert.Equal(gameId, states.Next().GetProperty("gameId").GetString());
    }

    [Fact]
    public async Task GameHub_JoinUnknownGame_ReturnsNullAndNotFound()
    {
        await using var connection = await ConnectToGameHub();
        var notFound = new TaskCompletionSource<string>();
        connection.On<string>("GameNotFound", id => notFound.TrySetResult(id));

        var joined = await connection.InvokeAsync<bool?>("Join", "no-such-game");

        Assert.Null(joined);
        Assert.Equal("no-such-game", await notFound.Task.WaitAsync(Timeout));
    }

    [Fact]
    public async Task GameHub_InvalidCookie_IsRejected()
    {
        // Visitors without a cookie are given one (anonymous play); a malformed one fails authentication.
        var connection = BuildGameHubConnection("BoardCutter=not-a-guid");

        await Assert.ThrowsAnyAsync<Exception>(() => connection.StartAsync());
    }

    private async Task<HubConnection> ConnectToGameHub()
    {
        var connection = BuildGameHubConnection($"BoardCutter={Guid.NewGuid()}");
        await connection.StartAsync();
        return connection;
    }

    private HubConnection BuildGameHubConnection(string cookie) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/gamehub"), options =>
            {
                // TestServer has no real sockets: use long polling over its in-memory handler.
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Headers["Cookie"] = cookie;
            })
            .Build();

    /// <summary>Collects "GameState" messages so a test can wait for each one in turn.</summary>
    private sealed class BlockingStates
    {
        private readonly System.Collections.Concurrent.BlockingCollection<JsonElement> _states = new();

        public BlockingStates(HubConnection connection) =>
            connection.On<JsonElement>("GameState", state => _states.Add(state));

        public JsonElement Next() =>
            _states.TryTake(out var state, Timeout) ? state : throw new TimeoutException("No GameState received");
    }
}
