using Akka.Actor;
using Akka.Hosting;

using Auth0.AspNetCore.Authentication;

using BoardCutter.Engine;
using BoardCutter.Games.Abstractions;
using BoardCutter.Web.Extensions;
using BoardCutter.Web.Hubs;
using BoardCutter.Web.Middleware;

using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);

// Add service defaults & Aspire client integrations.
builder.AddServiceDefaults();

builder.Services.AddHealthChecks();
builder.Services.AddSignalR();
builder.Services.AddProblemDetails();

builder.Services.AddAuth0WebAppAuthentication(options =>
{
    options.Domain = builder.Configuration["Auth0:Domain"] ?? throw new InvalidOperationException("Auth0:Domain configuration is required");
    options.ClientId = builder.Configuration["Auth0:ClientId"] ?? throw new InvalidOperationException("Auth0:ClientId configuration is required");
});

// Add BoardCutter cookie-based authentication for anonymous users
builder.Services.AddBoardCutterAuthentication();

// Configure authorization policies to support multiple authentication schemes
builder.Services.AddAuthorization(options =>
{
    options.DefaultPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .AddAuthenticationSchemes("Auth0", "BoardCutter")
        .Build();
});

builder.Services.AddSingleton<IPlayerService, MemoryPlayerService>();
builder.Services.AddGameModules();

builder.Services.AddAkka("MyActorSystem", configurationBuilder => configurationBuilder
    .WithActors((system, registry, resolver) =>
    {
        var lobbyHubWriter =
            system.ActorOf(
                Props.Create(() =>
                    new HubClientWriter<GameLobbyHub>(
                        resolver.GetService<IHubContext<GameLobbyHub>>(),
                        resolver.GetService<IPlayerService>())),
                "LobbyHubWriter");

        var gameHubWriter =
            system.ActorOf(
                Props.Create(() =>
                    new HubClientWriter<GameHub>(
                        resolver.GetService<IHubContext<GameHub>>(),
                        resolver.GetService<IPlayerService>())),
                "GameHubWriter");

        // Every discovered game module, keyed by tag.
        var moduleContext = new GameModuleContext(gameHubWriter, resolver.GetService<IServiceProvider>());
        var gameActors = resolver.GetService<GameModuleRegistry>().Modules
            .ToDictionary(m => m.Info.Tag, m => m.CreateActor(moduleContext));

        var gameManagerActor =
            system.ActorOf(
                Props.Create(
                    () => new GameManager(gameActors, lobbyHubWriter)),
                "GameManagerActor");

        registry.Register<GameManager>(gameManagerActor);
    }));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// The client (BoardCutter.Client, built into wwwroot). In development it is served by Vite
// instead, which proxies the hubs, /api and auth routes here.
app.UseDefaultFiles();
app.UseStaticFiles();

// Issues the anonymous BoardCutter cookie; must run before authentication.
app.UseMiddleware<BoardCutterCookieMiddleware>();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");

app.MapHub<GameHub>("/gamehub");
app.MapHub<GameLobbyHub>("/gamelobbyhub");

app.MapApiEndpoints();
app.MapAccountEndpoints();

// Client-side routes (/play/...) load the single-page app.
app.MapFallbackToFile("index.html");

app.Run();

// Lets BoardCutter.Web.Tests start the app with WebApplicationFactory<Program>.
public partial class Program;
