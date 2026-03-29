using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Shatranj.Core
{
	// Helper class for dealing with FEN strings
	public static class FenUtility
	{
		public const string StartPositionFEN = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w - - 0 1";

		// Load position from fen string
		public static PositionInfo PositionFromFen(string fen)
		{

			PositionInfo loadedPositionInfo = new(fen);
			return loadedPositionInfo;
		}

		/// <summary>
		/// Get the fen string of the current position
		/// </summary>
		public static string CurrentFen(Board board, bool alwaysIncludeEPSquare = true)
		{
			string fen = "";
			for (int rank = 7; rank >= 0; rank--)
			{
				int numEmptyFiles = 0;
				for (int file = 0; file < 8; file++)
				{
					int i = rank * 8 + file;
					int piece = board.Square[i];
					if (piece != 0)
					{
						if (numEmptyFiles != 0)
						{
							fen += numEmptyFiles;
							numEmptyFiles = 0;
						}
						bool isBlack = Piece.IsColour(piece, Piece.Black);
						int pieceType = Piece.PieceType(piece);
						char pieceChar = ' ';
						switch (pieceType)
						{
							case Piece.Rook:
								pieceChar = 'R';
								break;
							case Piece.Knight:
								pieceChar = 'N';
								break;
							case Piece.Fil:
								pieceChar = 'B';
								break;
							case Piece.Firzan:
								pieceChar = 'Q';
								break;
							case Piece.King:
								pieceChar = 'K';
								break;
							case Piece.Pawn:
								pieceChar = 'P';
								break;
						}
						fen += (isBlack) ? pieceChar.ToString().ToLower() : pieceChar.ToString();
					}
					else
					{
						numEmptyFiles++;
					}

				}
				if (numEmptyFiles != 0)
				{
					fen += numEmptyFiles;
				}
				if (rank != 0)
				{
					fen += '/';
				}
			}

			// Side to move
			fen += ' ';
			fen += (board.IsWhiteToMove) ? 'w' : 'b';

			// No castling in Shatranj
			fen += " -";

			// No en passant in Shatranj
			fen += " -";

			// 50 move counter
			fen += ' ';
			fen += board.CurrentGameState.fiftyMoveCounter;

			// Full-move count (should be one at start, and increase after each move by black)
			fen += ' ';
			fen += (board.PlyCount / 2) + 1;

			return fen;
		}

		public static string FlipFen(string fen)
		{
			string flippedFen = "";
			string[] sections = fen.Split(' ');

			List<char> invertedFenChars = new();
			string[] fenRanks = sections[0].Split('/');

			for (int i = fenRanks.Length - 1; i >= 0; i--)
			{
				string rank = fenRanks[i];
				foreach (char c in rank)
				{
					flippedFen += InvertCase(c);
				}
				if (i != 0)
				{
					flippedFen += '/';
				}
			}

			flippedFen += " " + (sections[1][0] == 'w' ? 'b' : 'w');
			flippedFen += " -"; // No castling in Shatranj
			flippedFen += " -"; // No en passant in Shatranj
			flippedFen += " " + sections[sections.Length - 2] + " " + sections[sections.Length - 1];


			return flippedFen;

			char InvertCase(char c)
			{
				if (char.IsLower(c))
				{
					return char.ToUpper(c);
				}
				return char.ToLower(c);
			}
		}

		public readonly struct PositionInfo
		{
			public readonly string fen;
			public readonly ReadOnlyCollection<int> squares;

			public readonly bool whiteToMove;
			// Number of half-moves since last capture or pawn advance
			public readonly int fiftyMovePlyCount;
			// Total number of moves played in the game
			public readonly int moveCount;

			public PositionInfo(string fen)
			{
				this.fen = fen;
				int[] squarePieces = new int[64];

				string[] sections = fen.Split(' ');

				int file = 0;
				int rank = 7;

				foreach (char symbol in sections[0])
				{
					if (symbol == '/')
					{
						file = 0;
						rank--;
					}
					else
					{
						if (char.IsDigit(symbol))
						{
							file += (int)char.GetNumericValue(symbol);
						}
						else
						{
							int pieceColour = (char.IsUpper(symbol)) ? Piece.White : Piece.Black;
							int pieceType = char.ToLower(symbol) switch
							{
								'k' => Piece.King,
								'p' => Piece.Pawn,
								'n' => Piece.Knight,
								'b' => Piece.Fil,
								'r' => Piece.Rook,
								'q' => Piece.Firzan,
								_ => Piece.None
							};

							squarePieces[rank * 8 + file] = pieceType | pieceColour;
							file++;
						}
					}
				}

				squares = new(squarePieces);

				whiteToMove = (sections[1] == "w");

				// Default values
				fiftyMovePlyCount = 0;
				moveCount = 0;

				// Sections: [0]=pieces [1]=side [2]=castling(ignored) [3]=ep(ignored) [4]=halfmove [5]=fullmove
				// Half-move clock
				if (sections.Length > 4)
				{
					int.TryParse(sections[4], out fiftyMovePlyCount);
				}
				// Full move number
				if (sections.Length > 5)
				{
					int.TryParse(sections[5], out moveCount);
				}
			}
		}
	}
}