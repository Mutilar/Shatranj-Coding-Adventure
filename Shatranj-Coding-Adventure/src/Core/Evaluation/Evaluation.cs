namespace Shatranj.Core
{
	public class Evaluation
	{

		public const int PawnValue = 100;
		public const int KnightValue = 250;
		public const int FilValue = 150;     // Fil (elephant) — weak leaper
		public const int RookValue = 500;
		public const int FirzanValue = 150;  // Firzan (counselor) — weak leaper

		static readonly int[] passedPawnBonuses = { 0, 120, 80, 50, 30, 15, 15 };
		static readonly int[] isolatedPawnPenaltyByCount = { 0, -10, -25, -50, -75, -75, -75, -75, -75 };

		const float endgameMaterialStart = RookValue * 2 + FilValue + KnightValue;
		Board board;

		public EvaluationData whiteEval;
		public EvaluationData blackEval;

		// Performs static evaluation of the current position.
		// The position is assumed to be 'quiet', i.e no captures are available that could drastically affect the evaluation.
		// The score that's returned is given from the perspective of whoever's turn it is to move.
		// So a positive score means the player who's turn it is to move has an advantage, while a negative score indicates a disadvantage.
		public int Evaluate(Board board)
		{
			this.board = board;
			whiteEval = new EvaluationData();
			blackEval = new EvaluationData();

			MaterialInfo whiteMaterial = GetMaterialInfo(Board.WhiteIndex);
			MaterialInfo blackMaterial = GetMaterialInfo(Board.BlackIndex);

			// Score based on number (and type) of pieces on board
			whiteEval.materialScore = whiteMaterial.materialScore;
			blackEval.materialScore = blackMaterial.materialScore;
			// Score based on positions of pieces
			whiteEval.pieceSquareScore = EvaluatePieceSquareTables(true, blackMaterial.endgameT);
			blackEval.pieceSquareScore = EvaluatePieceSquareTables(false, whiteMaterial.endgameT);
			// Encourage using own king to push enemy king to edge of board in winning endgame
			whiteEval.mopUpScore = MopUpEval(true, whiteMaterial, blackMaterial);
			blackEval.mopUpScore = MopUpEval(false, blackMaterial, whiteMaterial);


			whiteEval.pawnScore = EvaluatePawns(Board.WhiteIndex);
			blackEval.pawnScore = EvaluatePawns(Board.BlackIndex);

			whiteEval.bonusScore = EvaluatePieceBonuses(Board.WhiteIndex);
			blackEval.bonusScore = EvaluatePieceBonuses(Board.BlackIndex);

			int perspective = board.IsWhiteToMove ? 1 : -1;
			int eval = whiteEval.Sum() - blackEval.Sum();
			return eval * perspective;
		}

		// No king pawn shield in Shatranj (no castling)

		public int EvaluatePawns(int colourIndex)
		{
			PieceList pawns = board.Pawns[colourIndex];
			bool isWhite = colourIndex == Board.WhiteIndex;
			ulong opponentPawns = board.PieceBitboards[Piece.MakePiece(Piece.Pawn, isWhite ? Piece.Black : Piece.White)];
			ulong friendlyPawns = board.PieceBitboards[Piece.MakePiece(Piece.Pawn, isWhite ? Piece.White : Piece.Black)];
			ulong[] masks = isWhite ? Bits.WhitePassedPawnMask : Bits.BlackPassedPawnMask;
			int bonus = 0;
			int numIsolatedPawns = 0;

			//Debug.Log((isWhite ? "Black" : "White") + " has no pieces: " + opponentHasNoPieces);

			for (int i = 0; i < pawns.Count; i++)
			{
				int square = pawns[i];
				ulong passedMask = masks[square];
				// Is passed pawn
				if ((opponentPawns & passedMask) == 0)
				{
					int rank = BoardHelper.RankIndex(square);
					int numSquaresFromPromotion = isWhite ? 7 - rank : rank;
					bonus += passedPawnBonuses[numSquaresFromPromotion];
				}

				// Is isolated pawn
				if ((friendlyPawns & Bits.AdjacentFileMasks[BoardHelper.FileIndex(square)]) == 0)
				{
					numIsolatedPawns++;
				}
			}

			return bonus + isolatedPawnPenaltyByCount[numIsolatedPawns];
		}

		int EvaluatePieceBonuses(int colourIndex)
		{
			int bonus = 0;
			bool isWhite = colourIndex == Board.WhiteIndex;

			// Rook bonuses
			ulong friendlyPawns = board.PieceBitboards[Piece.MakePiece(Piece.Pawn, isWhite)];
			ulong enemyPawns = board.PieceBitboards[Piece.MakePiece(Piece.Pawn, !isWhite)];
			PieceList rooks = board.Rooks[colourIndex];

			for (int i = 0; i < rooks.Count; i++)
			{
				ulong fileMask = Bits.FileMask[BoardHelper.FileIndex(rooks[i])];

				// Rook on open file (no pawns at all)
				if ((fileMask & (friendlyPawns | enemyPawns)) == 0)
				{
					bonus += 20;
				}
				// Rook on semi-open file (no friendly pawns)
				else if ((fileMask & friendlyPawns) == 0)
				{
					bonus += 10;
				}
			}

			// Connected rooks: two rooks that can see each other along a rank or file
			if (rooks.Count >= 2)
			{
				ulong rookAttacks = Magic.GetRookAttacks(rooks[0], board.AllPiecesBitboard);
				if (BitBoardUtility.ContainsSquare(rookAttacks, rooks[1]))
				{
					bonus += 10;
				}
			}

			return bonus;
		}


		float EndgamePhaseWeight(int materialCountWithoutPawns)
		{
			const float multiplier = 1 / endgameMaterialStart;
			return 1 - System.Math.Min(1, materialCountWithoutPawns * multiplier);
		}

		// As game transitions to endgame, and if up material, then encourage moving king closer to opponent king
		int MopUpEval(bool isWhite, MaterialInfo myMaterial, MaterialInfo enemyMaterial)
		{
			if (myMaterial.materialScore > enemyMaterial.materialScore + PawnValue * 2 && enemyMaterial.endgameT > 0)
			{
				int mopUpScore = 0;
				int friendlyIndex = isWhite ? Board.WhiteIndex : Board.BlackIndex;
				int opponentIndex = isWhite ? Board.BlackIndex : Board.WhiteIndex;

				int friendlyKingSquare = board.KingSquare[friendlyIndex];
				int opponentKingSquare = board.KingSquare[opponentIndex];
				// Encourage moving king closer to opponent king
				mopUpScore += (14 - PrecomputedMoveData.OrthogonalDistance[friendlyKingSquare, opponentKingSquare]) * 4;
				// Encourage pushing opponent king to edge of board
				mopUpScore += PrecomputedMoveData.CentreManhattanDistance[opponentKingSquare] * 10;
				return (int)(mopUpScore * enemyMaterial.endgameT);
			}
			return 0;
		}

		int CountMaterial(int colourIndex)
		{
			int material = 0;
			material += board.Pawns[colourIndex].Count * PawnValue;
			material += board.Knights[colourIndex].Count * KnightValue;
			material += board.Fils[colourIndex].Count * FilValue;
			material += board.Rooks[colourIndex].Count * RookValue;
			material += board.Firzans[colourIndex].Count * FirzanValue;

			return material;
		}

		int EvaluatePieceSquareTables(bool isWhite, float endgameT)
		{
			int value = 0;
			int colourIndex = isWhite ? Board.WhiteIndex : Board.BlackIndex;
			//value += EvaluatePieceSquareTable(PieceSquareTable.Pawns, board.pawns[colourIndex], isWhite);
			value += EvaluatePieceSquareTable(PieceSquareTable.Rooks, board.Rooks[colourIndex], isWhite);
			value += EvaluatePieceSquareTable(PieceSquareTable.Knights, board.Knights[colourIndex], isWhite);
			value += EvaluatePieceSquareTable(PieceSquareTable.Fils, board.Fils[colourIndex], isWhite);
			value += EvaluatePieceSquareTable(PieceSquareTable.Firzans, board.Firzans[colourIndex], isWhite);

			int pawnEarly = EvaluatePieceSquareTable(PieceSquareTable.Pawns, board.Pawns[colourIndex], isWhite);
			int pawnLate = EvaluatePieceSquareTable(PieceSquareTable.PawnsEnd, board.Pawns[colourIndex], isWhite);
			value += (int)(pawnEarly * (1 - endgameT));
			value += (int)(pawnLate * endgameT);

			int kingEarlyPhase = PieceSquareTable.Read(PieceSquareTable.KingStart, board.KingSquare[colourIndex], isWhite);
			value += (int)(kingEarlyPhase * (1 - endgameT));
			int kingLatePhase = PieceSquareTable.Read(PieceSquareTable.KingEnd, board.KingSquare[colourIndex], isWhite);
			value += (int)(kingLatePhase * (endgameT));

			return value;
		}

		static int EvaluatePieceSquareTable(int[] table, PieceList pieceList, bool isWhite)
		{
			int value = 0;
			for (int i = 0; i < pieceList.Count; i++)
			{
				value += PieceSquareTable.Read(table, pieceList[i], isWhite);
			}
			return value;
		}

		public struct EvaluationData
		{
			public int materialScore;
			public int mopUpScore;
			public int pieceSquareScore;
			public int pawnScore;
			public int bonusScore;

			public int Sum()
			{
				return materialScore + mopUpScore + pieceSquareScore + pawnScore + bonusScore;
			}
		}

		MaterialInfo GetMaterialInfo(int colourIndex)
		{
			int numPawns = board.Pawns[colourIndex].Count;
			int numKnights = board.Knights[colourIndex].Count;
			int numFils = board.Fils[colourIndex].Count;
			int numRooks = board.Rooks[colourIndex].Count;
			int numFirzans = board.Firzans[colourIndex].Count;

			bool isWhite = colourIndex == Board.WhiteIndex;
			ulong myPawns = board.PieceBitboards[Piece.MakePiece(Piece.Pawn, isWhite)];
			ulong enemyPawns = board.PieceBitboards[Piece.MakePiece(Piece.Pawn, !isWhite)];

			return new MaterialInfo(numPawns, numKnights, numFils, numFirzans, numRooks, myPawns, enemyPawns);
		}

		public readonly struct MaterialInfo
		{
			public readonly int materialScore;
			public readonly int numPawns;
			public readonly int numMajors;
			public readonly int numMinors;
			public readonly int numFils;
			public readonly int numFirzans;
			public readonly int numRooks;

			public readonly ulong pawns;
			public readonly ulong enemyPawns;

			public readonly float endgameT;

			public MaterialInfo(int numPawns, int numKnights, int numFils, int numFirzans, int numRooks, ulong myPawns, ulong enemyPawns)
			{
				this.numPawns = numPawns;
				this.numFils = numFils;
				this.numFirzans = numFirzans;
				this.numRooks = numRooks;
				this.pawns = myPawns;
				this.enemyPawns = enemyPawns;

				numMajors = numRooks;
				numMinors = numFils + numKnights + numFirzans;

				materialScore = 0;
				materialScore += numPawns * PawnValue;
				materialScore += numKnights * KnightValue;
				materialScore += numFils * FilValue;
				materialScore += numRooks * RookValue;
				materialScore += numFirzans * FirzanValue;

				// Endgame Transition (0->1)
				const int rookEndgameWeight = 20;
				const int filEndgameWeight = 5;
				const int knightEndgameWeight = 10;
				const int firzanEndgameWeight = 5;

				const int endgameStartWeight = 2 * rookEndgameWeight + 2 * filEndgameWeight + 2 * knightEndgameWeight + firzanEndgameWeight;
				int endgameWeightSum = numFirzans * firzanEndgameWeight + numRooks * rookEndgameWeight + numFils * filEndgameWeight + numKnights * knightEndgameWeight;
				endgameT = 1 - System.Math.Min(1, endgameWeightSum / (float)endgameStartWeight);
			}
		}
	}
}