using System;

namespace Shatranj.Core
{
	public static class MoveUtility
	{
		/// <summary>
		/// Converts a moveName into internal move representation
		/// Name is expected in format: "e2e4"
		/// Promotions can be written with or without equals sign, for example: "e7e8=q" or "e7e8q"
		/// </summary>
		public static Move GetMoveFromUCIName(string moveName, Board board)
		{
			int startSquare = BoardHelper.SquareIndexFromName(moveName.Substring(0, 2));
			int targetSquare = BoardHelper.SquareIndexFromName(moveName.Substring(2, 2));

			int movedPieceType = Piece.PieceType(board.Square[startSquare]);

			// Figure out move flag
			int flag = Move.NoFlag;

			if (movedPieceType == Piece.Pawn)
			{
				// Promotion (Shatranj: always to Firzan, indicated by 'q' in UCI)
				if (moveName.Length > 4)
				{
					flag = Move.PromoteToFirzanFlag;
				}
			}

			return new Move(startSquare, targetSquare, flag);
		}

		/// <summary>
		/// Get algebraic name of move (with promotion specified)
		/// Examples: "e2e4", "e7e8q"
		/// </summary>
		public static string GetMoveNameUCI(Move move)
		{
			string startSquareName = BoardHelper.SquareNameFromIndex(move.StartSquare);
			string endSquareName = BoardHelper.SquareNameFromIndex(move.TargetSquare);
			string moveName = startSquareName + endSquareName;
			if (move.IsPromotion)
			{
				moveName += "q"; // Shatranj: Firzan promotion, use 'q' for UCI compat
			}
			return moveName;
		}

		/// <summary>
		/// Get name of move in Standard Algebraic Notation (SAN)
		/// Examples: "e4", "Bxf7+", "O-O", "Rh8#", "Nfd2"
		/// Note, the move must not yet have been made on the board
		/// </summary>
		public static string GetMoveNameSAN(Move move, Board board)
		{
			if (move.IsNull)
			{
				return "Null";
			}
			int movePieceType = Piece.PieceType(board.Square[move.StartSquare]);
			int capturedPieceType = Piece.PieceType(board.Square[move.TargetSquare]);

			MoveGenerator moveGen = new();
			string moveNotation = char.ToUpper(Piece.GetSymbol(movePieceType)) + "";

			// check if any ambiguity exists in notation (e.g if e2 can be reached via Nfe2 and Nbe2)
			if (movePieceType != Piece.Pawn && movePieceType != Piece.King)
			{
				var allMoves = moveGen.GenerateMoves(board);

				foreach (Move altMove in allMoves)
				{

					if (altMove.StartSquare != move.StartSquare && altMove.TargetSquare == move.TargetSquare)
					{ // if moving to same square from different square
						if (Piece.PieceType(board.Square[altMove.StartSquare]) == movePieceType)
						{ // same piece type
							int fromFileIndex = BoardHelper.FileIndex(move.StartSquare);
							int alternateFromFileIndex = BoardHelper.FileIndex(altMove.TargetSquare);
							int fromRankIndex = BoardHelper.RankIndex(move.StartSquare);
							int alternateFromRankIndex = BoardHelper.RankIndex(altMove.StartSquare);

							if (fromFileIndex != alternateFromFileIndex)
							{ // pieces on different files, thus ambiguity can be resolved by specifying file
								moveNotation += BoardHelper.fileNames[fromFileIndex];
								break; // ambiguity resolved
							}
							else if (fromRankIndex != alternateFromRankIndex)
							{
								moveNotation += BoardHelper.rankNames[fromRankIndex];
								break; // ambiguity resolved
							}
						}
					}
				}
			}

			if (capturedPieceType != 0)
			{
				// add 'x' to indicate capture
				if (movePieceType == Piece.Pawn)
				{
					moveNotation += BoardHelper.fileNames[BoardHelper.FileIndex(move.StartSquare)];
				}
				moveNotation += "x";
			}

			moveNotation += BoardHelper.fileNames[BoardHelper.FileIndex(move.TargetSquare)];
			moveNotation += BoardHelper.rankNames[BoardHelper.RankIndex(move.TargetSquare)];

			// add promotion piece
			if (move.IsPromotion)
			{
				int promotionPieceType = move.PromotionPieceType;
				moveNotation += "=" + char.ToUpper(Piece.GetSymbol(promotionPieceType));
			}

			board.MakeMove(move, inSearch: true);
			var legalResponses = moveGen.GenerateMoves(board);
			// add check/mate symbol if applicable
			if (moveGen.InCheck())
			{
				if (legalResponses.Length == 0)
				{
					moveNotation += "#";
				}
				else
				{
					moveNotation += "+";
				}
			}
			board.UnmakeMove(move, inSearch: true);

			return moveNotation;
		}

		/// <summary>
		/// Get move from the given name in SAN notation (e.g. "Nxf3", "Rad1", "O-O", etc.)
		/// The given board must contain the position from before the move was made
		/// </summary>
		public static Move GetMoveFromSAN(Board board, string algebraicMove)
		{
			MoveGenerator moveGenerator = new();

			// Remove unrequired info from move string
			algebraicMove = algebraicMove.Replace("+", "").Replace("#", "").Replace("x", "").Replace("-", "");
			var allMoves = moveGenerator.GenerateMoves(board);

			Move move = new();

			foreach (Move moveToTest in allMoves)
			{
				move = moveToTest;

				int moveFromIndex = move.StartSquare;
				int moveToIndex = move.TargetSquare;
				int movePieceType = Piece.PieceType(board.Square[moveFromIndex]);
				Coord fromCoord = BoardHelper.CoordFromIndex(moveFromIndex);
				Coord toCoord = BoardHelper.CoordFromIndex(moveToIndex);
				if (algebraicMove == "OO" || algebraicMove == "OOO")
				{
					// No castling in Shatranj — skip
					continue;
				}
				// Is pawn move if starts with any file indicator (e.g. 'e'4. Note that uppercase B is used for Fil) 
				else if (BoardHelper.fileNames.Contains(algebraicMove[0].ToString()))
				{
					if (movePieceType != Piece.Pawn)
					{
						continue;
					}
					if (BoardHelper.fileNames.IndexOf(algebraicMove[0]) == fromCoord.fileIndex)
					{ 
						// correct starting file
						if (algebraicMove.Contains('='))
						{
							// is promotion
							if (toCoord.rankIndex == 0 || toCoord.rankIndex == 7)
							{

								if (algebraicMove.Length == 5) // pawn is capturing to promote
								{
									char targetFile = algebraicMove[1];
									if (BoardHelper.fileNames.IndexOf(targetFile) != toCoord.fileIndex)
									{
										// Skip if not moving to correct file
										continue;
									}
								}
								char promotionChar = algebraicMove[algebraicMove.Length - 1];

								if (move.PromotionPieceType != Piece.GetPieceTypeFromSymbol(promotionChar))
								{
									continue; // skip this move, incorrect promotion type
								}

								return move;
							}
						}
						else
						{
							char targetFile = algebraicMove[algebraicMove.Length - 2];
							char targetRank = algebraicMove[algebraicMove.Length - 1];

							if (BoardHelper.fileNames.IndexOf(targetFile) == toCoord.fileIndex)
							{ 
								// correct ending file
								if (targetRank.ToString() == (toCoord.rankIndex + 1).ToString())
								{ 
									// correct ending rank
									break;
								}
							}
						}
					}
				}
				else
				{
					// regular piece move
					char movePieceChar = algebraicMove[0];
					if (Piece.GetPieceTypeFromSymbol(movePieceChar) != movePieceType)
					{
						continue; // skip this move, incorrect move piece type
					}

					char targetFile = algebraicMove[algebraicMove.Length - 2];
					char targetRank = algebraicMove[algebraicMove.Length - 1];
					if (BoardHelper.fileNames.IndexOf(targetFile) == toCoord.fileIndex)
					{ 
						// correct ending file
						if (targetRank.ToString() == (toCoord.rankIndex + 1).ToString())
						{ 
							// correct ending rank
							if (algebraicMove.Length == 4)
							{ 
								// addition char present for disambiguation (e.g. Nbd7 or R7e2)
								char disambiguationChar = algebraicMove[1];

								if (BoardHelper.fileNames.Contains(disambiguationChar.ToString()))
								{ 
									// is file disambiguation
									if (BoardHelper.fileNames.IndexOf(disambiguationChar) != fromCoord.fileIndex)
									{ 
										// incorrect starting file
										continue;
									}
								}
								else
								{
									// is rank disambiguation
									if (disambiguationChar.ToString() != (fromCoord.rankIndex + 1).ToString())
									{
										// incorrect starting rank
										continue;
									}

								}
							}
							break;
						}
					}
				}
			}
			return move;
		}
	}
}