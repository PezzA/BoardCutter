using Akka.Actor;
using Akka.Hosting;

using BoardCutter.Engine;
using BoardCutter.Games.Abstractions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BoardCutter.Web.Hubs;

/// <summary>
/// The lobby: clients in the "GameLobby" group receive "GameListUpdated" whenever a game is
/// created, changes or ends (pushed by GameManager). Game types come from GET /api/games;
/// games are created and joined through GameHub.
/// </summary>
[Authorize]
public class GameLobbyHub(IRequiredActor<GameManager> gameManager) : Hub
{
    private const string LobbyGroup = "GameLobby";
    private readonly IActorRef _gameManager = gameManager.ActorRef;

    /// <summary>Start receiving lobby updates; replies with the current list.</summary>
    public async Task JoinLobby()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, LobbyGroup);
        await SendGameList();
    }

    public Task LeaveLobby() => Groups.RemoveFromGroupAsync(Context.ConnectionId, LobbyGroup);

    /// <summary>Send the current game list to the caller.</summary>
    public async Task SendGameList()
    {
        try
        {
            var reply = await _gameManager.Ask(new GameManagerMessages.GetGameList(), TimeSpan.FromSeconds(5));

            if (reply is GameManagerNotifications.BaseGameNotification[] gameList)
            {
                await Clients.Caller.SendAsync("GameListUpdated", gameList);
            }
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", $"Failed to get game list: {ex.Message}");
        }
    }
}
