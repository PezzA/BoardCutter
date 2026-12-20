using Akka.Actor;

using BoardCutter.Engine;
using BoardCutter.Games.Abstractions;

using Microsoft.AspNetCore.SignalR;

namespace BoardCutter.Web.Hubs;

/// <summary>
/// Bridges actors to SignalR clients: the only actor that knows about SignalR. Payloads are sent as
/// objects and serialized by SignalR's JSON protocol (System.Text.Json, camelCase).
/// </summary>
public class HubClientWriter<T> : ReceiveActor where T : Hub
{
    private readonly IHubContext<T> _hubContext;
    private readonly IPlayerService _playerService;

    public HubClientWriter(IHubContext<T> hubContext, IPlayerService playerService)
    {
        _hubContext = hubContext;
        _playerService = playerService;

        ReceiveAsync<HubWriterMessages.WriteClientObject>(ClientWriteObject);
        ReceiveAsync<HubWriterMessages.WriteGroupObject>(GroupWriteObject);
    }

    private async Task ClientWriteObject(HubWriterMessages.WriteClientObject message)
    {
        // Look up the player's current connection: it changes when they reconnect.
        var player = await _playerService.GetPlayerByUser(message.Player.Name);
        if (player == null) return;

        await _hubContext.Clients.Client(player.ConnectionId).SendAsync(message.Message, message.Payload);
    }

    private Task GroupWriteObject(HubWriterMessages.WriteGroupObject message) =>
        _hubContext.Clients.Group(message.GroupId).SendAsync(message.Message, message.Payload);
}
