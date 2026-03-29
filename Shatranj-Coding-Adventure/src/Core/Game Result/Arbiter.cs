namespace Shatranj.Core
{
	using System.Linq;

	public static class Arbiter
	{
		public static bool IsDrawResult(GameResult result)
		{
			return result is GameResult.DrawByArbiter or GameResult.FiftyMoveRule or
				GameResult.Repetition or GameResult.InsufficientMaterial;
		}

		public static bool IsWinResult(GameResult result)
		{
			return IsWhiteWinsResult(result) || IsBlackWinsResult(result);
		}

		public static bool IsWhiteWinsResult(GameResult result)
		{
			return result is GameResult.BlackIsMated or GameResult.BlackTimeout or GameResult.BlackIllegalMove or GameResult.BlackStalemated;
		}

		public static bool IsBlackWinsResult(GameResult result)
		{
			return result is GameResult.WhiteIsMated or GameResult.WhiteTimeout or GameResult.WhiteIllegalMove or GameResult.WhiteStalemated;
		}


		public static GameResult GetGameState(Board board)
		{
			MoveGenerator moveGenerator = new MoveGenerator();
			var moves = moveGenerator.GenerateMoves(board);

			// Look for mate/stalemate (both are losses in Shatranj)
			if (moves.Length == 0)
			{
				if (moveGenerator.InCheck())
				{
					return (board.IsWhiteToMove) ? GameResult.WhiteIsMated : GameResult.BlackIsMated;
				}
				// Stalemate is a loss in Shatranj
				return (board.IsWhiteToMove) ? GameResult.WhiteStalemated : GameResult.BlackStalemated;
			}

			// Fifty move rule
			if (board.FiftyMoveCounter >= 100)
			{
				return GameResult.FiftyMoveRule;
			}

			// Threefold repetition
			int repCount = board.RepetitionPositionHistory.Count((x => x == board.ZobristKey));
			if (repCount == 3)
			{
				return GameResult.Repetition;
			}

			// Look for insufficient material (bare kings)
			if (InsufficentMaterial(board))
			{
				return GameResult.InsufficientMaterial;
			}
			return GameResult.InProgress;
		}

		// In Shatranj, insufficient material = both sides have only kings
		public static bool InsufficentMaterial(Board board)
		{
			if (board.Pawns[Board.WhiteIndex].Count > 0 || board.Pawns[Board.BlackIndex].Count > 0)
			{
				return false;
			}

			// Both sides have only kings
			return board.TotalPieceCountWithoutPawnsAndKings == 0;
		}
	}
}