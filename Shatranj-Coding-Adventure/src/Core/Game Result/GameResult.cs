namespace Shatranj.Core
{
	public enum GameResult
	{
		NotStarted,
		InProgress,
		WhiteIsMated,
		BlackIsMated,
		WhiteStalemated,  // Stalemate is a loss in Shatranj
		BlackStalemated,
		Repetition,
		FiftyMoveRule,
		InsufficientMaterial,
		DrawByArbiter,
		WhiteTimeout,
		BlackTimeout,
		WhiteIllegalMove,
		BlackIllegalMove
	}
}