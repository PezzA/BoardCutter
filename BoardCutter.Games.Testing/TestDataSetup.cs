
using BoardCutter.Games.Abstractions;

namespace BoardCutter.Games.Testing;

public static class TestDataSetup
{
    public static Player GetTestPlayer(string postfix)
    {
        return new Player($"connection-{postfix}", $"user-{postfix}", $"id-{postfix}");
    }
}
