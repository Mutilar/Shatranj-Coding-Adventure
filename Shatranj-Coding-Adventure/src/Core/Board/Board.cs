using System;
using System.Collections.Generic;

namespace Shatranj.Core
{
	// Represents the current state of the board during a game.
	// The state includes things such as: positions of all pieces, side to move,
	// fifty-move counter, etc. Some extra information is included as well to
	// help with evaluation and move generation.

	// The initial state of the board can be set from a FEN string, and moves are
	// subsequently made (or undone) using the MakeMove and UnmakeMove functions.

	public sealed class Board
	{
		public const int WhiteIndex = 0;
		public const int BlackIndex = 1;

		// Stores piece code for each square on the board
		public readonly int[] Square;
		// Square index of white and black king
		public int[] KingSquare;
		// # Bitboards
		// Bitboard for each piece type and colour (white pawns, white knights, ... black pawns, etc.)
		public ulong[] PieceBitboards;
		// Bitboards for all pieces of either colour (all white pieces, all black pieces)
		public ulong[] ColourBitboards;
		public ulong AllPiecesBitboard;
		public ulong FriendlyOrthogonalSliders;
		public ulong FriendlyDiagonalSliders;
		public ulong EnemyOrthogonalSliders;
		public ulong EnemyDiagonalSliders;
		// Piece count excluding pawns and kings
		public int TotalPieceCountWithoutPawnsAndKings;
		// # Piece lists
		public PieceList[] Rooks;
		public PieceList[] Fils;
		public PieceList[] Firzans;
		public PieceList[] Knights;
		public PieceList[] Pawns;

		// # Side to move info
		public bool IsWhiteToMove;
		public int MoveColour => IsWhiteToMove ? Piece.White : Piece.Black;
		public int OpponentColour => IsWhiteToMove ? Piece.Black : Piece.White;
		public int MoveColourIndex => IsWhiteToMove ? WhiteIndex : BlackIndex;
		public int OpponentColourIndex => IsWhiteToMove ? BlackIndex : WhiteIndex;
		// List of (hashed) positions since last pawn move or capture (for detecting repetitions)
		public Stack<ulong> RepetitionPositionHistory;

		// Total plies (half-moves) played in game
		public int PlyCount;
		public int FiftyMoveCounter => CurrentGameState.fiftyMoveCounter;
		public GameState CurrentGameState;
		public ulong ZobristKey => CurrentGameState.zobristKey;
		public string CurrentFEN => FenUtility.CurrentFen(this);
		public string GameStartFEN => StartPositionInfo.fen;
		public List<Move> AllGameMoves;


		// # Private stuff
		PieceList[] allPieceLists;
		Stack<GameState> gameStateHistory;
		FenUtility.PositionInfo StartPositionInfo;
		bool cachedInCheckValue;
		bool hasCachedInCheckValue;

		public Board()
		{
			Square = new int[64];
		}

		// Make a move on the board
		// The inSearch parameter controls whether this move should be recorded in the game history.
		// (for detecting three-fold repetition)
		public void MakeMove(Move move, bool inSearch = false)
		{
			// Get info about move
			int startSquare = move.StartSquare;
			int targetSquare = move.TargetSquare;
			int moveFlag = move.MoveFlag;
			bool isPromotion = move.IsPromotion;

			int movedPiece = Square[startSquare];
			int movedPieceType = Piece.PieceType(movedPiece);
			int capturedPiece = Square[targetSquare];
			int capturedPieceType = Piece.PieceType(capturedPiece);

			ulong newZobristKey = CurrentGameState.zobristKey;

			// Update bitboard of moved piece (pawn promotion is a special case and is corrected later)
			MovePiece(movedPiece, startSquare, targetSquare);

			// Handle captures
			if (capturedPieceType != Piece.None)
			{
				if (capturedPieceType != Piece.Pawn)
				{
					TotalPieceCountWithoutPawnsAndKings--;
				}

				// Remove captured piece from bitboards/piece list
				allPieceLists[capturedPiece].RemovePieceAtSquare(targetSquare);
				BitBoardUtility.ToggleSquare(ref PieceBitboards[capturedPiece], targetSquare);
				BitBoardUtility.ToggleSquare(ref ColourBitboards[OpponentColourIndex], targetSquare);
				newZobristKey ^= Zobrist.piecesArray[capturedPiece, targetSquare];
			}

			// Handle king
			if (movedPieceType == Piece.King)
			{
				KingSquare[MoveColourIndex] = targetSquare;
			}

			// Handle promotion (Shatranj: promote to Firzan only)
			if (isPromotion)
			{
				TotalPieceCountWithoutPawnsAndKings++;
				int promotionPiece = Piece.MakePiece(Piece.Firzan, MoveColour);

				// Remove pawn from promotion square and add promoted piece instead
				BitBoardUtility.ToggleSquare(ref PieceBitboards[movedPiece], targetSquare);
				BitBoardUtility.ToggleSquare(ref PieceBitboards[promotionPiece], targetSquare);
				allPieceLists[movedPiece].RemovePieceAtSquare(targetSquare);
				allPieceLists[promotionPiece].AddPieceAtSquare(targetSquare);
				Square[targetSquare] = promotionPiece;
			}

			// Update zobrist key with new piece position and side to move
			newZobristKey ^= Zobrist.sideToMove;
			newZobristKey ^= Zobrist.piecesArray[movedPiece, startSquare];
			newZobristKey ^= Zobrist.piecesArray[Square[targetSquare], targetSquare];

			// Change side to move
			IsWhiteToMove = !IsWhiteToMove;

			PlyCount++;
			int newFiftyMoveCounter = CurrentGameState.fiftyMoveCounter + 1;

			// Update extra bitboards
			AllPiecesBitboard = ColourBitboards[WhiteIndex] | ColourBitboards[BlackIndex];
			UpdateSliderBitboards();

			// Pawn moves and captures reset the fifty move counter and clear 3-fold repetition history
			if (movedPieceType == Piece.Pawn || capturedPieceType != Piece.None)
			{
				if (!inSearch)
				{
					RepetitionPositionHistory.Clear();
				}
				newFiftyMoveCounter = 0;
			}

			GameState newState = new(capturedPieceType, newFiftyMoveCounter, newZobristKey);
			gameStateHistory.Push(newState);
			CurrentGameState = newState;
			hasCachedInCheckValue = false;

			if (!inSearch)
			{
				RepetitionPositionHistory.Push(newState.zobristKey);
				AllGameMoves.Add(move);
			}
		}

		// Undo a move previously made on the board
		public void UnmakeMove(Move move, bool inSearch = false)
		{
			// Swap colour to move
			IsWhiteToMove = !IsWhiteToMove;

			bool undoingWhiteMove = IsWhiteToMove;

			// Get move info
			int movedFrom = move.StartSquare;
			int movedTo = move.TargetSquare;
			int moveFlag = move.MoveFlag;

			bool undoingPromotion = move.IsPromotion;
			bool undoingCapture = CurrentGameState.capturedPieceType != Piece.None;

			int movedPiece = undoingPromotion ? Piece.MakePiece(Piece.Pawn, MoveColour) : Square[movedTo];
			int movedPieceType = Piece.PieceType(movedPiece);
			int capturedPieceType = CurrentGameState.capturedPieceType;

			// If undoing promotion, then remove piece from promotion square and replace with pawn
			if (undoingPromotion)
			{
				int promotedPiece = Square[movedTo];
				int pawnPiece = Piece.MakePiece(Piece.Pawn, MoveColour);
				TotalPieceCountWithoutPawnsAndKings--;

				allPieceLists[promotedPiece].RemovePieceAtSquare(movedTo);
				allPieceLists[movedPiece].AddPieceAtSquare(movedTo);
				BitBoardUtility.ToggleSquare(ref PieceBitboards[promotedPiece], movedTo);
				BitBoardUtility.ToggleSquare(ref PieceBitboards[pawnPiece], movedTo);
			}

			MovePiece(movedPiece, movedTo, movedFrom);

			// Undo capture
			if (undoingCapture)
			{
				int captureSquare = movedTo;
				int capturedPiece = Piece.MakePiece(capturedPieceType, OpponentColour);

				if (capturedPieceType != Piece.Pawn)
				{
					TotalPieceCountWithoutPawnsAndKings++;
				}

				// Add back captured piece
				BitBoardUtility.ToggleSquare(ref PieceBitboards[capturedPiece], captureSquare);
				BitBoardUtility.ToggleSquare(ref ColourBitboards[OpponentColourIndex], captureSquare);
				allPieceLists[capturedPiece].AddPieceAtSquare(captureSquare);
				Square[captureSquare] = capturedPiece;
			}


			// Update king
			if (movedPieceType is Piece.King)
			{
				KingSquare[MoveColourIndex] = movedFrom;
			}

			AllPiecesBitboard = ColourBitboards[WhiteIndex] | ColourBitboards[BlackIndex];
			UpdateSliderBitboards();

			if (!inSearch && RepetitionPositionHistory.Count > 0)
			{
				RepetitionPositionHistory.Pop();
			}
			if (!inSearch)
			{
				AllGameMoves.RemoveAt(AllGameMoves.Count - 1);
			}

			// Go back to previous state
			gameStateHistory.Pop();
			CurrentGameState = gameStateHistory.Peek();
			PlyCount--;
			hasCachedInCheckValue = false;
		}

		// Switch side to play without making a move (NOTE: must not be in check when called)
		public void MakeNullMove()
		{
			IsWhiteToMove = !IsWhiteToMove;

			PlyCount++;

			ulong newZobristKey = CurrentGameState.zobristKey;
			newZobristKey ^= Zobrist.sideToMove;

			GameState newState = new(Piece.None, CurrentGameState.fiftyMoveCounter + 1, newZobristKey);
			CurrentGameState = newState;
			gameStateHistory.Push(CurrentGameState);
			UpdateSliderBitboards();
			hasCachedInCheckValue = true;
			cachedInCheckValue = false;
		}

		public void UnmakeNullMove()
		{
			IsWhiteToMove = !IsWhiteToMove;
			PlyCount--;
			gameStateHistory.Pop();
			CurrentGameState = gameStateHistory.Peek();
			UpdateSliderBitboards();
			hasCachedInCheckValue = true;
			cachedInCheckValue = false;
		}

		// Is current player in check?
		// Note: caches check value so calling multiple times does not require recalculating
		public bool IsInCheck()
		{
			if (hasCachedInCheckValue)
			{
				return cachedInCheckValue;
			}
			cachedInCheckValue = CalculateInCheckState();
			hasCachedInCheckValue = true;

			return cachedInCheckValue;
		}

		// Calculate in check value
		// Call IsInCheck instead for automatic caching of value
		public bool CalculateInCheckState()
		{
			int kingSquare = KingSquare[MoveColourIndex];
			ulong blockers = AllPiecesBitboard;

			if (EnemyOrthogonalSliders != 0)
			{
				ulong rookAttacks = Magic.GetRookAttacks(kingSquare, blockers);
				if ((rookAttacks & EnemyOrthogonalSliders) != 0)
				{
					return true;
				}
			}

			ulong enemyKnights = PieceBitboards[Piece.MakePiece(Piece.Knight, OpponentColour)];
			if ((BitBoardUtility.KnightAttacks[kingSquare] & enemyKnights) != 0)
			{
				return true;
			}

			ulong enemyPawns = PieceBitboards[Piece.MakePiece(Piece.Pawn, OpponentColour)];
			ulong pawnAttackMask = IsWhiteToMove ? BitBoardUtility.WhitePawnAttacks[kingSquare] : BitBoardUtility.BlackPawnAttacks[kingSquare];
			if ((pawnAttackMask & enemyPawns) != 0)
			{
				return true;
			}

			// Fil check (leaps 2 squares diagonally)
			ulong enemyFils = PieceBitboards[Piece.MakePiece(Piece.Fil, OpponentColour)];
			if ((BitBoardUtility.FilAttacks[kingSquare] & enemyFils) != 0)
			{
				return true;
			}

			// Firzan check (1 square diagonally)
			ulong enemyFirzans = PieceBitboards[Piece.MakePiece(Piece.Firzan, OpponentColour)];
			if ((BitBoardUtility.FirzanAttacks[kingSquare] & enemyFirzans) != 0)
			{
				return true;
			}

			return false;
		}


		// Load the starting position
		public void LoadStartPosition()
		{
			LoadPosition(FenUtility.StartPositionFEN);
		}

		public void LoadPosition(string fen)
		{
			FenUtility.PositionInfo posInfo = FenUtility.PositionFromFen(fen);
			LoadPosition(posInfo);
		}

		public void LoadPosition(FenUtility.PositionInfo posInfo)
		{
			StartPositionInfo = posInfo;
			Initialize();

			// Load pieces into board array and piece lists
			for (int squareIndex = 0; squareIndex < 64; squareIndex++)
			{
				int piece = posInfo.squares[squareIndex];
				int pieceType = Piece.PieceType(piece);
				int colourIndex = Piece.IsWhite(piece) ? WhiteIndex : BlackIndex;
				Square[squareIndex] = piece;

				if (piece != Piece.None)
				{
					BitBoardUtility.SetSquare(ref PieceBitboards[piece], squareIndex);
					BitBoardUtility.SetSquare(ref ColourBitboards[colourIndex], squareIndex);

					if (pieceType == Piece.King)
					{
						KingSquare[colourIndex] = squareIndex;
					}
					else
					{
						allPieceLists[piece].AddPieceAtSquare(squareIndex);
					}
					TotalPieceCountWithoutPawnsAndKings += (pieceType is Piece.Pawn or Piece.King) ? 0 : 1;
				}
			}

			// Side to move
			IsWhiteToMove = posInfo.whiteToMove;

			// Set extra bitboards
			AllPiecesBitboard = ColourBitboards[WhiteIndex] | ColourBitboards[BlackIndex];
			UpdateSliderBitboards();

			PlyCount = (posInfo.moveCount - 1) * 2 + (IsWhiteToMove ? 0 : 1);

			// Set game state (note: calculating zobrist key relies on current game state)
			CurrentGameState = new GameState(Piece.None, posInfo.fiftyMovePlyCount, 0);
			ulong zobristKey = Zobrist.CalculateZobristKey(this);
			CurrentGameState = new GameState(Piece.None, posInfo.fiftyMovePlyCount, zobristKey);

			RepetitionPositionHistory.Push(zobristKey);

			gameStateHistory.Push(CurrentGameState);
		}

		public override string ToString()
		{
			return BoardHelper.CreateDiagram(this, IsWhiteToMove);
		}

		public static Board CreateBoard(string fen = FenUtility.StartPositionFEN)
		{
			Board board = new();
			board.LoadPosition(fen);
			return board;
		}

		public static Board CreateBoard(Board source)
		{
			Board board = new();
			board.LoadPosition(source.StartPositionInfo);

			for (int i = 0; i < source.AllGameMoves.Count; i++)
			{
				board.MakeMove(source.AllGameMoves[i]);
			}
			return board;
		}

		// Update piece lists / bitboards based on given move info.
		// Note that this does not account for the following things, which must be handled separately:
		// 1. Removal of a captured piece
		// 2. Removal of pawn from 1st/8th rank during pawn promotion
		// 3. Addition of promoted piece during pawn promotion
		void MovePiece(int piece, int startSquare, int targetSquare)
		{
			BitBoardUtility.ToggleSquares(ref PieceBitboards[piece], startSquare, targetSquare);
			BitBoardUtility.ToggleSquares(ref ColourBitboards[MoveColourIndex], startSquare, targetSquare);

			allPieceLists[piece].MovePiece(startSquare, targetSquare);
			Square[startSquare] = Piece.None;
			Square[targetSquare] = piece;
		}

		void UpdateSliderBitboards()
		{
			int friendlyRook = Piece.MakePiece(Piece.Rook, MoveColour);
			FriendlyOrthogonalSliders = PieceBitboards[friendlyRook];
			FriendlyDiagonalSliders = 0; // No diagonal sliders in Shatranj

			int enemyRook = Piece.MakePiece(Piece.Rook, OpponentColour);
			EnemyOrthogonalSliders = PieceBitboards[enemyRook];
			EnemyDiagonalSliders = 0; // No diagonal sliders in Shatranj
		}

		void Initialize()
		{
			AllGameMoves = new List<Move>();
			KingSquare = new int[2];
			Array.Clear(Square, 0, Square.Length);

			RepetitionPositionHistory = new Stack<ulong>(capacity: 64);
			gameStateHistory = new Stack<GameState>(capacity: 64);

			CurrentGameState = new GameState();
			PlyCount = 0;

			Knights = new PieceList[] { new PieceList(10), new PieceList(10) };
			Pawns = new PieceList[] { new PieceList(8), new PieceList(8) };
			Rooks = new PieceList[] { new PieceList(10), new PieceList(10) };
			Fils = new PieceList[] { new PieceList(10), new PieceList(10) };
			Firzans = new PieceList[] { new PieceList(9), new PieceList(9) };

			allPieceLists = new PieceList[Piece.MaxPieceIndex + 1];
			allPieceLists[Piece.WhitePawn] = Pawns[WhiteIndex];
			allPieceLists[Piece.WhiteKnight] = Knights[WhiteIndex];
			allPieceLists[Piece.WhiteFil] = Fils[WhiteIndex];
			allPieceLists[Piece.WhiteRook] = Rooks[WhiteIndex];
			allPieceLists[Piece.WhiteFirzan] = Firzans[WhiteIndex];
			allPieceLists[Piece.WhiteKing] = new PieceList(1);

			allPieceLists[Piece.BlackPawn] = Pawns[BlackIndex];
			allPieceLists[Piece.BlackKnight] = Knights[BlackIndex];
			allPieceLists[Piece.BlackFil] = Fils[BlackIndex];
			allPieceLists[Piece.BlackRook] = Rooks[BlackIndex];
			allPieceLists[Piece.BlackFirzan] = Firzans[BlackIndex];
			allPieceLists[Piece.BlackKing] = new PieceList(1);

			TotalPieceCountWithoutPawnsAndKings = 0;

			// Initialize bitboards
			PieceBitboards = new ulong[Piece.MaxPieceIndex + 1];
			ColourBitboards = new ulong[2];
			AllPiecesBitboard = 0;
		}

	}
}