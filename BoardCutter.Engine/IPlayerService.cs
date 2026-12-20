using BoardCutter.Games.Abstractions;

namespace BoardCutter.Engine;

/// <summary>Players by user name, with each player's current SignalR connection.</summary>
public interface IPlayerService
{
    /// <summary>Get or create the player for a user, recording their current connection.</summary>
    Task<Player> AddOrUpdatePlayer(string userName, string connectionId);

    Task<Player?> GetPlayerByUser(string user);
}
