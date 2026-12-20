using Akka.Actor;
using Akka.Hosting;
using BoardCutter.Core.Actors;
using BoardCutter.Games.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BoardCutter.Web.Hubs
{
    [Authorize]
    public class GameLobbyHub : Hub
    {
        private readonly IActorRef _gameManagerActor;
        private readonly GameModuleRegistry _modules;

        public GameLobbyHub(IRequiredActor<GameManager> gameManagerActor, GameModuleRegistry modules)
        {
            _gameManagerActor = gameManagerActor.ActorRef;
            _modules = modules;
        }

        public async Task JoinLobby()
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "GameLobby");
            
            // Send current game list to the newly connected user
            await SendGameList();
        }

        public async Task LeaveLobby()
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, "GameLobby");
        }

        public async Task GetGameList()
        {
            await SendGameList();
        }

        /// <summary>The installed game types. Games are created through GameHub.Create.</summary>
        public IReadOnlyList<GameInfo> GetGameTypes() => _modules.GameTypes;

        public async Task SendGameList()
        {
            try
            {
                var gameListResponse = await _gameManagerActor.Ask(new GameManagerMessages.GetGameList(), TimeSpan.FromSeconds(5));
                
                if (gameListResponse is GameManagerNotifications.BaseGameNotification[] gameList)
                {
                    await Clients.Caller.SendAsync("GameListUpdated", gameList);
                }
            }
            catch (Exception ex)
            {
                await Clients.Caller.SendAsync("Error", $"Failed to get game list: {ex.Message}");
            }
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, "GameLobby");
            await base.OnDisconnectedAsync(exception);
        }
    }
}
