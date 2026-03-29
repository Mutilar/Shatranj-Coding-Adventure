namespace Shatranj.Core
{
	public readonly struct GameState
	{
		public readonly int capturedPieceType;
		public readonly int fiftyMoveCounter;
		public readonly ulong zobristKey;

		public GameState(int capturedPieceType, int fiftyMoveCounter, ulong zobristKey)
		{
			this.capturedPieceType = capturedPieceType;
			this.fiftyMoveCounter = fiftyMoveCounter;
			this.zobristKey = zobristKey;
		}
	}
}