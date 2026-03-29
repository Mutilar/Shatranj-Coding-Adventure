/*
Compact (16bit) move representation to preserve memory during search.

The format is as follows (ffffttttttssssss)
Bits 0-5: start square index
Bits 6-11: target square index
Bits 12-15: flag (promotion type, etc)
*/
namespace Shatranj.Core
{
	public readonly struct Move
	{
		// 16bit move value
		readonly ushort moveValue;

		// Flags
		public const int NoFlag = 0b0000;
		public const int PromoteToFirzanFlag = 0b0001; // Only promotion type in Shatranj

		// Masks
		const ushort startSquareMask = 0b0000000000111111;
		const ushort targetSquareMask = 0b0000111111000000;
		const ushort flagMask = 0b1111000000000000;

		public Move(ushort moveValue)
		{
			this.moveValue = moveValue;
		}

		public Move(int startSquare, int targetSquare)
		{
			moveValue = (ushort)(startSquare | targetSquare << 6);
		}

		public Move(int startSquare, int targetSquare, int flag)
		{
			moveValue = (ushort)(startSquare | targetSquare << 6 | flag << 12);
		}

		public ushort Value => moveValue;
		public bool IsNull => moveValue == 0;

		public int StartSquare => moveValue & startSquareMask;
		public int TargetSquare => (moveValue & targetSquareMask) >> 6;
		public bool IsPromotion => MoveFlag == PromoteToFirzanFlag;
		public int MoveFlag => moveValue >> 12;

		public int PromotionPieceType => MoveFlag == PromoteToFirzanFlag ? Piece.Firzan : Piece.None;

		public static Move NullMove => new Move(0);
		public static bool SameMove(Move a, Move b) => a.moveValue == b.moveValue;


	}
}