using System.Text.Json;

using Akka.Actor;

using BoardCutter.Core.Players;

namespace BoardCutter.Games.Abstractions.Tests;

/// <summary>Minimal two-player game used to test the module contract and GameActorBase: first to 3 wins.</summary>
public class CounterModule : IGameModule
{
    public record Increment;

    public GameInfo Info { get; } = new("counter", "Counter", MinPlayers: 2, MaxPlayers: 2);

    public Props CreateActor(GameModuleContext context) =>
        Props.Create(() => new CounterActor(context.ClientWriter, Info));

    public object? ParseCommand(string type, JsonElement payload) =>
        type == "increment" ? new Increment() : null;

    private class CounterActor(IActorRef clientWriter, GameInfo info) : GameActorBase(clientWriter, info)
    {
        private int _count;

        protected override int Score => _count;

        protected override object GetPublicState() => new { gameId = GameId, count = _count, status = Status };

        protected override void OnCommand(Player player, object command)
        {
            if (command is not Increment) return;

            _count++;
            if (_count >= 3) EndGame();
            else StateChanged();
        }
    }
}
