using System.Collections.Concurrent;

using BoardCutter.Games.Abstractions;

namespace BoardCutter.Engine;

/// <summary>In-memory <see cref="IPlayerService"/>: players are lost when the server restarts.</summary>
public class MemoryPlayerService : IPlayerService
{
    private readonly ConcurrentDictionary<string, Player> _playerList = new();

    public Task<Player> AddOrUpdatePlayer(string userName, string connectionId)
    {
        var player = _playerList.AddOrUpdate(
            userName,
            _ => new Player(connectionId, userName),
            (_, existingPlayer) =>
            {
                existingPlayer.ConnectionId = connectionId;
                return existingPlayer;
            });

        return Task.FromResult(player);
    }

    public Task<Player?> GetPlayerByUser(string user)
    {
        _playerList.TryGetValue(user, out var player);
        return Task.FromResult(player);
    }
}
