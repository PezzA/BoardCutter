namespace BoardCutter.Games.TicTacToe;

/// <summary>
/// Pure tic-tac-toe rules. The board is 9 cells, indexed row by row (0 = top-left, 8 = bottom-right);
/// each cell is <see cref="Empty"/>, or the seat number (0 = X, 1 = O) of the player who marked it.
/// </summary>
public static class TicTacToeRules
{
    public const int Empty = -1;
    public const int CellCount = 9;

    public static readonly int[][] Lines =
    [
        [0, 1, 2], [3, 4, 5], [6, 7, 8], // rows
        [0, 3, 6], [1, 4, 7], [2, 5, 8], // columns
        [0, 4, 8], [2, 4, 6]             // diagonals
    ];

    public static int[] NewBoard() => Enumerable.Repeat(Empty, CellCount).ToArray();

    public static bool IsLegalMove(int[] board, int cell) =>
        cell is >= 0 and < CellCount && board[cell] == Empty;

    /// <summary>The winning line, or null if nobody has three in a row.</summary>
    public static int[]? WinningLine(int[] board) =>
        Lines.FirstOrDefault(line =>
            board[line[0]] != Empty && board[line[0]] == board[line[1]] && board[line[1]] == board[line[2]]);

    public static bool IsFull(int[] board) => board.All(c => c != Empty);
}
