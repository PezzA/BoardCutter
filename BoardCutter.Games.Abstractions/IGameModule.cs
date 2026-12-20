using System.Text.Json;

using Akka.Actor;

namespace BoardCutter.Games.Abstractions;

/// <summary>
/// Describes a game type. Shown in the lobby and used to route requests.
/// </summary>
/// <param name="Tag">Stable, URL-safe identifier (e.g. "2048"). Used in URLs, actor names and the client registry.</param>
/// <param name="DisplayName">Human-readable name.</param>
/// <param name="MinPlayers">Players needed before the game starts running.</param>
/// <param name="MaxPlayers">Further joiners become spectators.</param>
/// <param name="Description">Optional short description for the lobby.</param>
public record GameInfo(string Tag, string DisplayName, int MinPlayers = 1, int MaxPlayers = 1, string? Description = null);

/// <summary>
/// Services the host gives a module when it creates a game actor.
/// </summary>
/// <param name="ClientWriter">Actor that delivers <c>HubWriterMessages</c> to SignalR clients.</param>
/// <param name="Services">The application's service provider, for anything else a game needs.</param>
public record GameModuleContext(IActorRef ClientWriter, IServiceProvider Services);

/// <summary>
/// A self-contained game. Implementations are discovered automatically by the web host:
/// a public, non-abstract class with a parameterless constructor in a <c>BoardCutter.Games.*</c> assembly.
/// </summary>
public interface IGameModule
{
    GameInfo Info { get; }

    /// <summary>
    /// Props for the game's actor, usually one deriving from <see cref="GameActorBase"/>.
    /// Called once at startup; the same Props creates every game of this type, so create any
    /// per-game dependency inside the Props factory expression rather than capturing one instance.
    /// </summary>
    Props CreateActor(GameModuleContext context);

    /// <summary>
    /// Turn a client command (sent through the generic game hub) into a typed message for the game actor.
    /// Return null for an unknown type or an invalid payload; never throw.
    /// </summary>
    object? ParseCommand(string type, JsonElement payload);
}
