using Akka.Actor;
using Akka.TestKit;
using Akka.TestKit.Xunit2;

using BoardCutter.Games.Abstractions;

namespace BoardCutter.Games.Testing;

/// <summary>
/// TestKit with helpers for testing a game module's actor. Use directly for game-specific tests;
/// <see cref="GameModuleContractTests{TModule}"/> builds on it.
/// </summary>
public abstract class GameActorTestKit<TModule> : TestKit where TModule : IGameModule, new()
{
    protected readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    protected TModule Module { get; } = new();

    /// <summary>Services passed to the module. Override if the game resolves dependencies.</summary>
    protected virtual IServiceProvider Services => new EmptyServiceProvider();

    /// <summary>
    /// Creates the game actor under a stand-in parent. Messages the game sends to its parent
    /// (lobby notifications) arrive at <paramref name="parentProbe"/>; client output at <paramref name="writer"/>.
    /// Replies (e.g. GameCreated, JoinGameResult) go to the sender as usual.
    /// </summary>
    protected IActorRef CreateGame(TestProbe writer, TestProbe parentProbe)
    {
        var props = Module.CreateActor(new GameModuleContext(writer, Services));
        return Sys.ActorOf(Props.Create(() => new StepParent(props, parentProbe)));
    }

    /// <summary>Discard anything the probe has received so far.</summary>
    protected static void Drain(TestProbe probe) => probe.ReceiveWhile(TimeSpan.FromMilliseconds(100), m => m);

    /// <summary>Creates the game as its child and routes child → parent messages to a probe.</summary>
    private sealed class StepParent : ReceiveActor
    {
        public StepParent(Props childProps, IActorRef parentProbe)
        {
            var child = Context.ActorOf(childProps, "game");
            ReceiveAny(message =>
            {
                if (Sender.Equals(child)) parentProbe.Forward(message);
                else child.Forward(message);
            });
        }
    }

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
