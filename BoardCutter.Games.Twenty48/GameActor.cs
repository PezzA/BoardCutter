using Akka.Actor;

using BoardCutter.Core;
using BoardCutter.Core.Players;
using BoardCutter.Games.Abstractions;

namespace BoardCutter.Games.Twenty48;

/// <summary>One single-player 2048 game. Rules live in <see cref="Twenty48Rules"/>.</summary>
public class GameActor : GameActorBase
{
    private const int GridSize = 4;

    private readonly ITilePlacer _tilePlacer;
    private readonly Dictionary<int, NumberCell> _cells = [];
    private int _score;

    public GameActor(IActorRef clientWriter, GameInfo info, ITilePlacer tilePlacer) : base(clientWriter, info)
    {
        _tilePlacer = tilePlacer;
    }

    protected override int Score => _score;

    protected override object GetPublicState() =>
        new PublicVisible(GameId, _score, Status, GridSize, _cells.Values.ToArray());

    protected override void OnCreated()
    {
        PlaceTile();
        PlaceTile();
        Status = GameStatus.Running;
    }

    protected override void OnCommand(Player player, object command)
    {
        if (command is not Twenty48Commands.Move move) return;

        Twenty48Rules.PrepareForMove(_cells);

        (bool hasChanged, int scoreIncrement) = Twenty48Rules.Shunt(move.Direction, _cells, GridSize);
        _score += scoreIncrement;

        // Only add a tile if the move changed the grid.
        if (hasChanged) PlaceTile();

        if (Twenty48Rules.IsGameOver(_cells, GridSize)) EndGame();
        else StateChanged();
    }

    private void PlaceTile()
    {
        (Point2D point, int value) = _tilePlacer.PlaceTile(_cells, GridSize);
        var id = Twenty48Rules.GetNextId(_cells);
        _cells[id] = new NumberCell(id, value, point, New: true, Destroy: false, Merged: false);
    }
}
