using Akka.Actor;

using BoardCutter.Core;
using BoardCutter.Core.Players;
using BoardCutter.Games.Abstractions;

namespace BoardCutter.Games.TicTacToe;

/// <summary>What every client in the game sees (serialized camelCase).</summary>
/// <param name="Players">Player names by seat: 0 plays X and moves first, 1 plays O.</param>
/// <param name="Board">9 cells, row by row: -1 empty, otherwise the seat that marked it.</param>
/// <param name="CurrentTurn">Seat whose turn it is.</param>
/// <param name="Winner">Winning seat, or null (still playing, or a draw).</param>
/// <param name="WinningLine">The three winning cells, or null.</param>
public record TicTacToeState(
    string GameId,
    GameStatus Status,
    string[] Players,
    int[] Board,
    int CurrentTurn,
    int? Winner,
    int[]? WinningLine);

/// <summary>One two-player tic-tac-toe game. Rules live in <see cref="TicTacToeRules"/>.</summary>
public class TicTacToeActor(IActorRef clientWriter, GameInfo info) : GameActorBase(clientWriter, info)
{
    private readonly int[] _board = TicTacToeRules.NewBoard();
    private int _turn;
    private int? _winner;
    private int[]? _winningLine;

    protected override string Title => Players.Count < 2
        ? $"Tic-tac-toe: {Players[0].Name} is waiting for an opponent"
        : $"Tic-tac-toe: {Players[0].Name} vs {Players[1].Name}";

    protected override object GetPublicState() => new TicTacToeState(
        GameId, Status, Players.Select(p => p.Name).ToArray(), (int[])_board.Clone(), _turn, _winner, _winningLine);

    protected override void OnCommand(Player player, object command)
    {
        if (command is not TicTacToeCommands.Play play) return;

        if (Status != GameStatus.Running)
        {
            SendError(player, "Waiting for an opponent to join.");
            return;
        }

        if (Players[_turn].Id != player.Id)
        {
            SendError(player, "It's not your turn.");
            return;
        }

        if (!TicTacToeRules.IsLegalMove(_board, play.Cell))
        {
            SendError(player, "That square is taken.");
            return;
        }

        _board[play.Cell] = _turn;

        _winningLine = TicTacToeRules.WinningLine(_board);
        if (_winningLine is not null)
        {
            _winner = _turn;
            EndGame();
            return;
        }

        if (TicTacToeRules.IsFull(_board))
        {
            EndGame();
            return;
        }

        _turn = 1 - _turn;
        StateChanged();
    }
}
