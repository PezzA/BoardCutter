using BoardCutter.Engine;
using BoardCutter.Games.Abstractions;

namespace BoardCutter.Engine.Tests;

[Trait("Category", "UnitTests")]
public class GameModuleRegistryTests
{
    [Theory]
    [InlineData("BoardCutter.Games.Twenty48.dll", true)]
    [InlineData(@"C:\app\BoardCutter.Games.Chess.dll", true)]
    [InlineData("BoardCutter.Games.Abstractions.dll", false)]
    [InlineData("BoardCutter.Games.Testing.dll", false)]
    [InlineData("BoardCutter.Games.Twenty48.Tests.dll", false)]
    [InlineData("BoardCutter.Games.Twenty48.pdb", false)]
    [InlineData("BoardCutter.Engine.dll", false)]
    public void IsGameAssemblyFile(string fileName, bool expected) =>
        Assert.Equal(expected, GameModuleDiscovery.IsGameAssemblyFile(fileName));

    [Fact]
    public void Discover_FindsConcreteModules()
    {
        var modules = GameModuleDiscovery.Discover([typeof(CounterModule).Assembly]);

        Assert.Contains(modules, m => m is CounterModule);
    }

    [Fact]
    public void Registry_LooksUpByTag()
    {
        var registry = new GameModuleRegistry([new CounterModule()]);

        Assert.True(registry.TryGet("counter", out var module));
        Assert.IsType<CounterModule>(module);
        Assert.False(registry.TryGet("nope", out _));
        Assert.Equal("counter", Assert.Single(registry.GameTypes).Tag);
    }

    [Fact]
    public void Registry_DuplicateTags_Throw() =>
        Assert.Throws<InvalidOperationException>(() => new GameModuleRegistry([new CounterModule(), new CounterModule()]));
}
