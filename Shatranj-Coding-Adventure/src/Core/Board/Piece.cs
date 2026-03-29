namespace Shatranj.Core
{
	// Contains definitions for each piece type (represented as integers),
	// as well as various helper functions for dealing with pieces.
	// Shatranj pieces: Pawn, Knight, Fil (elephant), Rook, Firzan (counselor), King
	public static class Piece
	{
		// Piece Types
		public const int None = 0;
		public const int Pawn = 1;
		public const int Knight = 2;
		public const int Fil = 3;        // Elephant (replaces Bishop) — leaps 2 squares diagonally
		public const int Rook = 4;
		public const int Firzan = 5;     // Counselor (replaces Queen) — moves 1 square diagonally
		public const int King = 6;

		// Piece Colours
		public const int White = 0;
		public const int Black = 8;

		// Pieces
		public const int WhitePawn = Pawn | White; // 1
		public const int WhiteKnight = Knight | White; // 2
		public const int WhiteFil = Fil | White; // 3
		public const int WhiteRook = Rook | White; // 4
		public const int WhiteFirzan = Firzan | White; // 5
		public const int WhiteKing = King | White; // 6

		public const int BlackPawn = Pawn | Black; // 9
		public const int BlackKnight = Knight | Black; // 10
		public const int BlackFil = Fil | Black; // 11
		public const int BlackRook = Rook | Black; // 12
		public const int BlackFirzan = Firzan | Black; // 13
		public const int BlackKing = King | Black; // 14

		public const int MaxPieceIndex = BlackKing;

		public static readonly int[] PieceIndices =
		{
			WhitePawn, WhiteKnight, WhiteFil, WhiteRook, WhiteFirzan, WhiteKing,
			BlackPawn, BlackKnight, BlackFil, BlackRook, BlackFirzan, BlackKing
		};

		// Bit Masks
		const int typeMask = 0b0111;
		const int colourMask = 0b1000;

		public static int MakePiece(int pieceType, int pieceColour) => pieceType | pieceColour;

		public static int MakePiece(int pieceType, bool pieceIsWhite) => MakePiece(pieceType, pieceIsWhite ? White : Black);

		// Returns true if given piece matches the given colour. If piece is of type 'none', result will always be false.
		public static bool IsColour(int piece, int colour) => (piece & colourMask) == colour && piece != 0;

		public static bool IsWhite(int piece) => IsColour(piece, White);

		public static int PieceColour(int piece) => piece & colourMask;

		public static int PieceType(int piece) => piece & typeMask;

		// Only Rook is an orthogonal slider in Shatranj
		public static bool IsOrthogonalSlider(int piece) => PieceType(piece) is Rook;

		// No diagonal sliders in Shatranj (Fil leaps, Firzan moves 1 square)
		public static bool IsDiagonalSlider(int piece) => false;

		// Only Rook slides in Shatranj
		public static bool IsSlidingPiece(int piece) => PieceType(piece) is Rook;

		public static char GetSymbol(int piece)
		{
			int pieceType = PieceType(piece);
			char symbol = pieceType switch
			{
				Rook => 'R',
				Knight => 'N',
				Fil => 'B',       // Keep 'B' for FEN/UCI compatibility
				Firzan => 'Q',    // Keep 'Q' for FEN/UCI compatibility
				King => 'K',
				Pawn => 'P',
				_ => ' '
			};
			symbol = IsWhite(piece) ? symbol : char.ToLower(symbol);
			return symbol;
		}

		public static int GetPieceTypeFromSymbol(char symbol)
		{
			symbol = char.ToUpper(symbol);
			return symbol switch
			{
				'R' => Rook,
				'N' => Knight,
				'B' => Fil,
				'Q' => Firzan,
				'K' => King,
				'P' => Pawn,
				_ => None
			};
		}

	}
}