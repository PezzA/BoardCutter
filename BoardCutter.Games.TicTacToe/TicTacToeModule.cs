using System.Text.Json;

using Akka.Actor;

using BoardCutter.Games.Abstractions;

namespace BoardCutter.Games.TicTacToe;

/// <summary>Client → server commands for tic-tac-toe.</summary>
public static class TicTacToeCommands
{
    /// <summary>"play" with payload <c>{ "cell": 0-8 }</c> (row by row from the top-left).</summary>
    public record Play(int Cell);
}

public class TicTacToeModule : IGameModule
{
    public GameInfo Info { get; } = new("tictactoe", "Tic-tac-toe", MinPlayers: 2, MaxPlayers: 2,
        Description: "Two players take turns; three in a row wins.");

    public Props CreateActor(GameModuleContext context)
    {
        var info = Info;
        return Props.Create(() => new TicTacToeActor(context.ClientWriter, info));
    }

    public object? ParseCommand(string type, JsonElement payload)
    {
        if (type != "play" || payload.ValueKind != JsonValueKind.Object) return null;

        return payload.TryGetProperty("cell", out var cell)
               && cell.ValueKind == JsonValueKind.Number
               && cell.TryGetInt32(out var index)
            ? new TicTacToeCommands.Play(index)
            : null;
    }
}
