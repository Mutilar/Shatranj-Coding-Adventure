namespace Shatranj.Core
{
	using System;
	using static PrecomputedMoveData;

	public class MoveGenerator
	{
		public const int MaxMoves = 218;

		// ---- Instance variables ----
		bool isWhiteToMove;
		int friendlyColour;
		int opponentColour;
		int friendlyKingSquare;
		int friendlyIndex;
		int enemyIndex;

		bool inCheck;
		bool inDoubleCheck;

		// If in check, this bitboard contains squares in line from checking piece up to king
		// If not in check, all bits are set to 1
		ulong checkRayBitmask;

		ulong pinRays;
		ulong notPinRays;
		ulong opponentAttackMapNoPawns;
		public ulong opponentAttackMap;
		public ulong opponentPawnAttackMap;
		ulong opponentSlidingAttackMap;

		bool generateQuietMoves;
		Board board;
		int currMoveIndex;

		ulong enemyPieces;
		ulong friendlyPieces;
		ulong allPieces;
		ulong emptySquares;
		ulong emptyOrEnemySquares;
		// If only captures should be generated, this will have 1s only in positions of enemy pieces.
		// Otherwise it will have 1s everywhere.
		ulong moveTypeMask;

		public Span<Move> GenerateMoves(Board board, bool capturesOnly = false)
		{
			Span<Move> moves = new Move[MaxMoves];
			GenerateMoves(board, ref moves, capturesOnly);
			return moves;
		}

		// Generates list of legal moves in current position.
		// Quiet moves (non captures) can optionally be excluded. This is used in quiescence search.
		public int GenerateMoves(Board board, ref Span<Move> moves, bool capturesOnly = false)
		{
			this.board = board;
			generateQuietMoves = !capturesOnly;

			Init();

			GenerateKingMoves(moves);

			// Only king moves are valid in a double check position, so can return early.
			if (!inDoubleCheck)
			{
				GenerateSlidingMoves(moves);
				GenerateKnightMoves(moves);
				GenerateFilMoves(moves);
				GenerateFirzanMoves(moves);
				GeneratePawnMoves(moves);
			}

			moves = moves.Slice(0, currMoveIndex);
			return moves.Length;
		}

		// Note, this will only return correct value after GenerateMoves() has been called in the current position
		public bool InCheck()
		{
			return inCheck;
		}

		void Init()
		{
			// Reset state
			currMoveIndex = 0;
			inCheck = false;
			inDoubleCheck = false;
			checkRayBitmask = 0;
			pinRays = 0;

			// Store some info for convenience
			isWhiteToMove = board.MoveColour == Piece.White;
			friendlyColour = board.MoveColour;
			opponentColour = board.OpponentColour;
			friendlyKingSquare = board.KingSquare[board.MoveColourIndex];
			friendlyIndex = board.MoveColourIndex;
			enemyIndex = 1 - friendlyIndex;

			// Store some bitboards for convenience
			enemyPieces = board.ColourBitboards[enemyIndex];
			friendlyPieces = board.ColourBitboards[friendlyIndex];
			allPieces = board.AllPiecesBitboard;
			emptySquares = ~allPieces;
			emptyOrEnemySquares = emptySquares | enemyPieces;
			moveTypeMask = generateQuietMoves ? ulong.MaxValue : enemyPieces;

			CalculateAttackData();
		}

		void GenerateKingMoves(System.Span<Move> moves)
		{
			ulong legalMask = ~(opponentAttackMap | friendlyPieces);
			ulong kingMoves = BitBoardUtility.KingMoves[friendlyKingSquare] & legalMask & moveTypeMask;
			while (kingMoves != 0)
			{
				int targetSquare = BitBoardUtility.PopLSB(ref kingMoves);
				moves[currMoveIndex++] = new Move(friendlyKingSquare, targetSquare);
			}
		}

		void GenerateSlidingMoves(System.Span<Move> moves)
		{
			// In Shatranj, only Rooks are sliders (orthogonal only)
			ulong moveMask = emptyOrEnemySquares & checkRayBitmask & moveTypeMask;

			ulong orthogonalSliders = board.FriendlyOrthogonalSliders;

			// Pinned pieces cannot move if king is in check
			if (inCheck)
			{
				orthogonalSliders &= ~pinRays;
			}

			while (orthogonalSliders != 0)
			{
				int startSquare = BitBoardUtility.PopLSB(ref orthogonalSliders);
				ulong moveSquares = Magic.GetRookAttacks(startSquare, allPieces) & moveMask;

				if (IsPinned(startSquare))
				{
					moveSquares &= alignMask[startSquare, friendlyKingSquare];
				}

				while (moveSquares != 0)
				{
					int targetSquare = BitBoardUtility.PopLSB(ref moveSquares);
					moves[currMoveIndex++] = new Move(startSquare, targetSquare);
				}
			}
		}


		void GenerateKnightMoves(System.Span<Move> moves)
		{
			int friendlyKnightPiece = Piece.MakePiece(Piece.Knight, board.MoveColour);
			// bitboard of all non-pinned knights
			ulong knights = board.PieceBitboards[friendlyKnightPiece] & notPinRays;
			ulong moveMask = emptyOrEnemySquares & checkRayBitmask & moveTypeMask;

			while (knights != 0)
			{
				int knightSquare = BitBoardUtility.PopLSB(ref knights);
				ulong moveSquares = BitBoardUtility.KnightAttacks[knightSquare] & moveMask;

				while (moveSquares != 0)
				{
					int targetSquare = BitBoardUtility.PopLSB(ref moveSquares);
					moves[currMoveIndex++] = new Move(knightSquare, targetSquare);
				}
			}
		}

		void GenerateFilMoves(System.Span<Move> moves)
		{
			int friendlyFilPiece = Piece.MakePiece(Piece.Fil, board.MoveColour);
			// Fil is a leaper (like knight), pinned Fils cannot move
			ulong fils = board.PieceBitboards[friendlyFilPiece] & notPinRays;
			ulong moveMask = emptyOrEnemySquares & checkRayBitmask & moveTypeMask;

			while (fils != 0)
			{
				int filSquare = BitBoardUtility.PopLSB(ref fils);
				ulong moveSquares = BitBoardUtility.FilAttacks[filSquare] & moveMask;

				while (moveSquares != 0)
				{
					int targetSquare = BitBoardUtility.PopLSB(ref moveSquares);
					moves[currMoveIndex++] = new Move(filSquare, targetSquare);
				}
			}
		}

		void GenerateFirzanMoves(System.Span<Move> moves)
		{
			int friendlyFirzanPiece = Piece.MakePiece(Piece.Firzan, board.MoveColour);
			// Firzan is a leaper (1 diagonal), pinned Firzans cannot move
			ulong firzans = board.PieceBitboards[friendlyFirzanPiece] & notPinRays;
			ulong moveMask = emptyOrEnemySquares & checkRayBitmask & moveTypeMask;

			while (firzans != 0)
			{
				int firzanSquare = BitBoardUtility.PopLSB(ref firzans);
				ulong moveSquares = BitBoardUtility.FirzanAttacks[firzanSquare] & moveMask;

				while (moveSquares != 0)
				{
					int targetSquare = BitBoardUtility.PopLSB(ref moveSquares);
					moves[currMoveIndex++] = new Move(firzanSquare, targetSquare);
				}
			}
		}

		void GeneratePawnMoves(System.Span<Move> moves)
		{
			int pushDir = board.IsWhiteToMove ? 1 : -1;
			int pushOffset = pushDir * 8;

			int friendlyPawnPiece = Piece.MakePiece(Piece.Pawn, board.MoveColour);
			ulong pawns = board.PieceBitboards[friendlyPawnPiece];

			ulong promotionRankMask = board.IsWhiteToMove ? BitBoardUtility.Rank8 : BitBoardUtility.Rank1;

			ulong singlePush = (BitBoardUtility.Shift(pawns, pushOffset)) & emptySquares;

			ulong pushPromotions = singlePush & promotionRankMask & checkRayBitmask;


			ulong captureEdgeFileMask = board.IsWhiteToMove ? BitBoardUtility.notAFile : BitBoardUtility.notHFile;
			ulong captureEdgeFileMask2 = board.IsWhiteToMove ? BitBoardUtility.notHFile : BitBoardUtility.notAFile;
			ulong captureA = BitBoardUtility.Shift(pawns & captureEdgeFileMask, pushDir * 7) & enemyPieces;
			ulong captureB = BitBoardUtility.Shift(pawns & captureEdgeFileMask2, pushDir * 9) & enemyPieces;

			ulong singlePushNoPromotions = singlePush & ~promotionRankMask & checkRayBitmask;

			ulong capturePromotionsA = captureA & promotionRankMask & checkRayBitmask;
			ulong capturePromotionsB = captureB & promotionRankMask & checkRayBitmask;

			captureA &= checkRayBitmask & ~promotionRankMask;
			captureB &= checkRayBitmask & ~promotionRankMask;

			// Single push (no double push in Shatranj)
			if (generateQuietMoves)
			{
				while (singlePushNoPromotions != 0)
				{
					int targetSquare = BitBoardUtility.PopLSB(ref singlePushNoPromotions);
					int startSquare = targetSquare - pushOffset;
					if (!IsPinned(startSquare) || alignMask[startSquare, friendlyKingSquare] == alignMask[targetSquare, friendlyKingSquare])
					{
						moves[currMoveIndex++] = new Move(startSquare, targetSquare);
					}
				}
			}

			// Captures
			while (captureA != 0)
			{
				int targetSquare = BitBoardUtility.PopLSB(ref captureA);
				int startSquare = targetSquare - pushDir * 7;

				if (!IsPinned(startSquare) || alignMask[startSquare, friendlyKingSquare] == alignMask[targetSquare, friendlyKingSquare])
				{
					moves[currMoveIndex++] = new Move(startSquare, targetSquare);
				}
			}

			while (captureB != 0)
			{
				int targetSquare = BitBoardUtility.PopLSB(ref captureB);
				int startSquare = targetSquare - pushDir * 9;

				if (!IsPinned(startSquare) || alignMask[startSquare, friendlyKingSquare] == alignMask[targetSquare, friendlyKingSquare])
				{
					moves[currMoveIndex++] = new Move(startSquare, targetSquare);
				}
			}

			// Promotions (Shatranj: promote to Firzan only)
			while (pushPromotions != 0)
			{
				int targetSquare = BitBoardUtility.PopLSB(ref pushPromotions);
				int startSquare = targetSquare - pushOffset;
				if (!IsPinned(startSquare))
				{
					moves[currMoveIndex++] = new Move(startSquare, targetSquare, Move.PromoteToFirzanFlag);
				}
			}

			while (capturePromotionsA != 0)
			{
				int targetSquare = BitBoardUtility.PopLSB(ref capturePromotionsA);
				int startSquare = targetSquare - pushDir * 7;

				if (!IsPinned(startSquare) || alignMask[startSquare, friendlyKingSquare] == alignMask[targetSquare, friendlyKingSquare])
				{
					moves[currMoveIndex++] = new Move(startSquare, targetSquare, Move.PromoteToFirzanFlag);
				}
			}

			while (capturePromotionsB != 0)
			{
				int targetSquare = BitBoardUtility.PopLSB(ref capturePromotionsB);
				int startSquare = targetSquare - pushDir * 9;

				if (!IsPinned(startSquare) || alignMask[startSquare, friendlyKingSquare] == alignMask[targetSquare, friendlyKingSquare])
				{
					moves[currMoveIndex++] = new Move(startSquare, targetSquare, Move.PromoteToFirzanFlag);
				}
			}
		}

		bool IsPinned(int square)
		{
			return ((pinRays >> square) & 1) != 0;
		}

		void GenSlidingAttackMap()
		{
			opponentSlidingAttackMap = 0;

			// Only orthogonal sliders (Rooks) in Shatranj
			UpdateSlideAttack(board.EnemyOrthogonalSliders, true);

			void UpdateSlideAttack(ulong pieceBoard, bool ortho)
			{
				ulong blockers = board.AllPiecesBitboard & ~(1ul << friendlyKingSquare);

				while (pieceBoard != 0)
				{
					int startSquare = BitBoardUtility.PopLSB(ref pieceBoard);
					ulong moveBoard = Magic.GetSliderAttacks(startSquare, blockers, ortho);

					opponentSlidingAttackMap |= moveBoard;
				}
			}
		}

		void CalculateAttackData()
		{
			GenSlidingAttackMap();
			// In Shatranj, only Rooks create pins/checks along rays (orthogonal only, dirs 0-3)
			int startDirIndex = 0;
			int endDirIndex = (board.Rooks[enemyIndex].Count > 0) ? 4 : 0;

			for (int dir = startDirIndex; dir < endDirIndex; dir++)
			{
				bool isDiagonal = dir > 3;
				ulong slider = isDiagonal ? board.EnemyDiagonalSliders : board.EnemyOrthogonalSliders;
				if ((dirRayMask[dir, friendlyKingSquare] & slider) == 0)
				{
					continue;
				}

				int n = numSquaresToEdge[friendlyKingSquare][dir];
				int directionOffset = directionOffsets[dir];
				bool isFriendlyPieceAlongRay = false;
				ulong rayMask = 0;

				for (int i = 0; i < n; i++)
				{
					int squareIndex = friendlyKingSquare + directionOffset * (i + 1);
					rayMask |= 1ul << squareIndex;
					int piece = board.Square[squareIndex];

					// This square contains a piece
					if (piece != Piece.None)
					{
						if (Piece.IsColour(piece, friendlyColour))
						{
							// First friendly piece we have come across in this direction, so it might be pinned
							if (!isFriendlyPieceAlongRay)
							{
								isFriendlyPieceAlongRay = true;
							}
							// This is the second friendly piece we've found in this direction, therefore pin is not possible
							else
							{
								break;
							}
						}
						// This square contains an enemy piece
						else
						{
							int pieceType = Piece.PieceType(piece);

							// Check if piece is in bitmask of pieces able to move in current direction
							if (isDiagonal && Piece.IsDiagonalSlider(pieceType) || !isDiagonal && Piece.IsOrthogonalSlider(pieceType))
							{
								// Friendly piece blocks the check, so this is a pin
								if (isFriendlyPieceAlongRay)
								{
									pinRays |= rayMask;
								}
								// No friendly piece blocking the attack, so this is a check
								else
								{
									checkRayBitmask |= rayMask;
									inDoubleCheck = inCheck; // if already in check, then this is double check
									inCheck = true;
								}
								break;
							}
							else
							{
								// This enemy piece is not able to move in the current direction, and so is blocking any checks/pins
								break;
							}
						}
					}
				}
				// Stop searching for pins if in double check, as the king is the only piece able to move in that case anyway
				if (inDoubleCheck)
				{
					break;
				}
			}

			notPinRays = ~pinRays;

			ulong opponentKnightAttacks = 0;
			ulong knights = board.PieceBitboards[Piece.MakePiece(Piece.Knight, board.OpponentColour)];
			ulong friendlyKingBoard = board.PieceBitboards[Piece.MakePiece(Piece.King, board.MoveColour)];

			while (knights != 0)
			{
				int knightSquare = BitBoardUtility.PopLSB(ref knights);
				ulong knightAttacks = BitBoardUtility.KnightAttacks[knightSquare];
				opponentKnightAttacks |= knightAttacks;

				if ((knightAttacks & friendlyKingBoard) != 0)
				{
					inDoubleCheck = inCheck;
					inCheck = true;
					checkRayBitmask |= 1ul << knightSquare;
				}
			}

			// Fil attacks (leap 2 squares diagonally)
			ulong opponentFilAttacks = 0;
			ulong fils = board.PieceBitboards[Piece.MakePiece(Piece.Fil, board.OpponentColour)];

			while (fils != 0)
			{
				int filSquare = BitBoardUtility.PopLSB(ref fils);
				ulong filAttacks = BitBoardUtility.FilAttacks[filSquare];
				opponentFilAttacks |= filAttacks;

				if ((filAttacks & friendlyKingBoard) != 0)
				{
					inDoubleCheck = inCheck;
					inCheck = true;
					checkRayBitmask |= 1ul << filSquare;
				}
			}

			// Firzan attacks (1 square diagonally)
			ulong opponentFirzanAttacks = 0;
			ulong firzans = board.PieceBitboards[Piece.MakePiece(Piece.Firzan, board.OpponentColour)];

			while (firzans != 0)
			{
				int firzanSquare = BitBoardUtility.PopLSB(ref firzans);
				ulong firzanAttacks = BitBoardUtility.FirzanAttacks[firzanSquare];
				opponentFirzanAttacks |= firzanAttacks;

				if ((firzanAttacks & friendlyKingBoard) != 0)
				{
					inDoubleCheck = inCheck;
					inCheck = true;
					checkRayBitmask |= 1ul << firzanSquare;
				}
			}

			// Pawn attacks
			PieceList opponentPawns = board.Pawns[enemyIndex];
			opponentPawnAttackMap = 0;

			ulong opponentPawnsBoard = board.PieceBitboards[Piece.MakePiece(Piece.Pawn, board.OpponentColour)];
			opponentPawnAttackMap = BitBoardUtility.PawnAttacks(opponentPawnsBoard, !isWhiteToMove);
			if (BitBoardUtility.ContainsSquare(opponentPawnAttackMap, friendlyKingSquare))
			{
				inDoubleCheck = inCheck; // if already in check, then this is double check
				inCheck = true;
				ulong possiblePawnAttackOrigins = board.IsWhiteToMove ? BitBoardUtility.WhitePawnAttacks[friendlyKingSquare] : BitBoardUtility.BlackPawnAttacks[friendlyKingSquare];
				ulong pawnCheckMap = opponentPawnsBoard & possiblePawnAttackOrigins;
				checkRayBitmask |= pawnCheckMap;
			}

			int enemyKingSquare = board.KingSquare[enemyIndex];

			opponentAttackMapNoPawns = opponentSlidingAttackMap | opponentKnightAttacks | opponentFilAttacks | opponentFirzanAttacks | BitBoardUtility.KingMoves[enemyKingSquare];
			opponentAttackMap = opponentAttackMapNoPawns | opponentPawnAttackMap;

			if (!inCheck)
			{
				checkRayBitmask = ulong.MaxValue;
			}
		}
	}

}