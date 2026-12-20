
using BoardCutter.Games.Abstractions;

namespace BoardCutter.Games.Twenty48
{
    public record PublicVisible(string GameId, int Score, GameStatus Status, int GridSize, NumberCell[] Cells);
}
