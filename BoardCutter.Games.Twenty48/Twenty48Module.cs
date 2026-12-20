using System.Text.Json;

using Akka.Actor;

using BoardCutter.Games.Abstractions;

namespace BoardCutter.Games.Twenty48;

/// <summary>Client → server commands for 2048.</summary>
public static class Twenty48Commands
{
    /// <summary>"move" with payload <c>{ "direction": "up" | "down" | "left" | "right" }</c> (or 0–3).</summary>
    public record Move(Direction Direction);
}

public class Twenty48Module : IGameModule
{
    public GameInfo Info { get; } = new("2048", "2048", MinPlayers: 1, MaxPlayers: 1,
        Description: "Slide tiles and merge matching numbers to reach 2048.");

    public Props CreateActor(GameModuleContext context)
    {
        var info = Info;
        // CreateTilePlacer runs per actor instance, so games never share a (non-thread-safe) Random.
        return Props.Create(() => new Twenty48Actor(context.ClientWriter, info, CreateTilePlacer(context.Services)));
    }

    /// <summary>Tests can supply a deterministic <see cref="ITilePlacer"/> through the service provider.</summary>
    private static ITilePlacer CreateTilePlacer(IServiceProvider services) =>
        services.GetService(typeof(ITilePlacer)) as ITilePlacer ?? new RandomTilePlacer();

    public object? ParseCommand(string type, JsonElement payload)
    {
        if (type != "move" || payload.ValueKind != JsonValueKind.Object) return null;
        if (!payload.TryGetProperty("direction", out var value)) return null;

        Direction? direction = value.ValueKind switch
        {
            JsonValueKind.String when Enum.TryParse<Direction>(value.GetString(), ignoreCase: true, out var d)
                                      && Enum.IsDefined(d) => d,
            JsonValueKind.Number when value.TryGetInt32(out var n) && Enum.IsDefined((Direction)n) => (Direction)n,
            _ => null
        };

        return direction is { } dir ? new Twenty48Commands.Move(dir) : null;
    }
}
