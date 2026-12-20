using BoardCutter.Core;
using BoardCutter.Core.Exceptions;

namespace BoardCutter.Games.Twenty48;

/// <summary>
/// Pure 2048 rules. The grid is a dictionary of cells by ID; moves mutate it in place.
/// Merged cells are kept (with Destroy = true) for one move so the client can animate them.
/// </summary>
public static class Twenty48Rules
{
    public static int GetNextId(Dictionary<int, NumberCell> grid) => grid.Count == 0 ? 1 : grid.Keys.Max() + 1;

    /// <summary>Clear cells destroyed by the previous move and the New flag on the rest.</summary>
    public static void PrepareForMove(Dictionary<int, NumberCell> grid)
    {
        foreach (var id in grid.Where(c => c.Value.Destroy).Select(c => c.Key).ToList())
        {
            grid.Remove(id);
        }

        foreach (var id in grid.Where(c => c.Value.New).Select(c => c.Key).ToList())
        {
            grid[id] = grid[id] with { New = false };
        }
    }

    public static (bool hasChanged, int increment) Shunt(Direction direction, Dictionary<int, NumberCell> grid, int gridSize) =>
        direction switch
        {
            Direction.Up => ShuntUp(grid, gridSize),
            Direction.Down => ShuntDown(grid, gridSize),
            Direction.Left => ShuntLeft(grid, gridSize),
            Direction.Right => ShuntRight(grid, gridSize),
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };

    public static bool IsGameOver(Dictionary<int, NumberCell> grid, int gridSize)
    {
        var cells = GridExtensions.ToJaggedArray(grid, gridSize);

        for (int y = 0; y < cells.Length; y++)
        {
            for (int x = 0; x < cells[y].Length; x++)
            {
                var cell = cells[y][x];

                if (cell == 0) return false;

                // Any adjacent cell with the same value can still merge.
                if (y > 0 && cells[y - 1][x] == cell) return false;
                if (y < cells.Length - 1 && cells[y + 1][x] == cell) return false;
                if (x > 0 && cells[y][x - 1] == cell) return false;
                if (x < cells[y].Length - 1 && cells[y][x + 1] == cell) return false;
            }
        }

        return true;
    }

    public static (bool hasChanged, int increment) ShuntUp(Dictionary<int, NumberCell> grid, int gridSize) =>
        ShuntLines(grid, gridSize, col => grid.Where(c => c.Value.Point.X == col).OrderBy(c => c.Value.Point.Y), 0, -1);

    public static (bool hasChanged, int increment) ShuntDown(Dictionary<int, NumberCell> grid, int gridSize) =>
        ShuntLines(grid, gridSize, col => grid.Where(c => c.Value.Point.X == col).OrderByDescending(c => c.Value.Point.Y), 0, 1);

    public static (bool hasChanged, int increment) ShuntLeft(Dictionary<int, NumberCell> grid, int gridSize) =>
        ShuntLines(grid, gridSize, row => grid.Where(c => c.Value.Point.Y == row).OrderBy(c => c.Value.Point.X), -1, 0);

    public static (bool hasChanged, int increment) ShuntRight(Dictionary<int, NumberCell> grid, int gridSize) =>
        ShuntLines(grid, gridSize, row => grid.Where(c => c.Value.Point.Y == row).OrderByDescending(c => c.Value.Point.X), 1, 0);

    private static (bool hasChanged, int increment) ShuntLines(
        Dictionary<int, NumberCell> grid,
        int gridSize,
        Func<int, IEnumerable<KeyValuePair<int, NumberCell>>> lineInMoveOrder,
        int xInc,
        int yInc)
    {
        var hasShuntChange = false;
        var shuntIncrement = 0;

        for (int line = 0; line < gridSize; line++)
        {
            // Materialize first: shunting mutates the grid.
            var ids = lineInMoveOrder(line).Select(c => c.Value.Id).ToList();

            foreach (var id in ids)
            {
                (bool hasChange, int increment) = ShuntCell(id, grid, xInc, yInc, gridSize);

                shuntIncrement += increment;
                hasShuntChange |= hasChange;
            }
        }

        return (hasShuntChange, shuntIncrement);
    }

    public static (bool hasChanged, int increment) ShuntCell(
        int cellId,
        Dictionary<int, NumberCell> grid,
        int xInc,
        int yInc,
        int gridSize)
    {
        bool hasChanged = false;

        var cell = GridExtensions.GetById(cellId, grid) ?? throw new InvalidGameStateException($"Failed to find cell {cellId}");

        while (true)
        {
            NumberCell testCell = cell with { Point = new Point2D(cell.Point.X + xInc, cell.Point.Y + yInc) };

            if (testCell.Point.X == gridSize || testCell.Point.Y == gridSize || testCell.Point.X < 0 ||
                testCell.Point.Y < 0) break;

            var targetCell = GridExtensions.GetByPos(testCell.Point, grid);

            if (targetCell == null)
            {
                cell = testCell;
                grid[cell.Id] = cell;
                hasChanged = true;
                continue;
            }

            if (targetCell.Value == cell.Value && !targetCell.New)
            {
                grid[targetCell.Id] = grid[targetCell.Id] with { Point = testCell.Point, Destroy = true };
                grid[cell.Id] = grid[cell.Id] with { Point = testCell.Point, Destroy = true };

                int nextId = GetNextId(grid);

                grid[nextId] = new NumberCell(nextId, targetCell.Value * 2, testCell.Point, true, false, true);
                return (true, targetCell.Value * 2);
            }

            return (hasChanged, 0);
        }

        return (hasChanged, 0);
    }
}
