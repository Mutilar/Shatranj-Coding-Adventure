# Shatranj-Coding-Adventure
A Shatranj (medieval chess) engine, converted from Sebastian Lague's Chess Coding Adventure V2. Speaks the UCI protocol.

**Shatranj rules implemented:**
- **Firzan** (counselor) replaces Queen — moves 1 square diagonally
- **Fil** (elephant) replaces Bishop — leaps exactly 2 squares diagonally (not blocked by intervening pieces)
- **No castling**, **no en passant**, **no pawn double-step**
- Pawns promote to **Firzan only**
- **Stalemate is a loss** (not a draw)
- Insufficient material = bare kings only

---

## Architecture Overview

| Layer | Files | Role |
|---|---|---|
| **Entry** | Program.cs, EngineUCI.cs | UCI protocol loop, command parsing |
| **Bot** | Bot.cs | Orchestrates search, time management |
| **Search** | Searcher.cs, TranspositionTable.cs, MoveOrdering.cs, RepetitionTable.cs | Alpha-beta with iterative deepening |
| **Evaluation** | Evaluation.cs, PieceSquareTable.cs, PrecomputedEvaluationData.cs | Material + PST + pawn structure + mop-up |
| **Move Generation** | MoveGenerator.cs, Magic.cs, BitBoardUtility.cs, Bits.cs | Legal movegen; magic bitboards for rooks, precomputed tables for Fil/Firzan |
| **Board** | Board.cs, Move.cs, Piece.cs, Zobrist.cs, etc. | Board representation, make/unmake, Zobrist hashing |
| **Helpers** | FenUtility.cs, MoveUtility.cs, BoardHelper.cs, PGNCreator.cs | FEN parsing, UCI move converters, SAN notation |

---

## Key Implementation Details

### Shatranj Pieces

| Piece | Code | Movement | Value |
|---|---|---|---|
| Pawn | `Piece.Pawn` | 1 forward, captures 1 diagonal, promotes to Firzan on 8th rank | 100 |
| Knight | `Piece.Knight` | Standard L-shape leap | 250 |
| Fil | `Piece.Fil` | Leaps exactly 2 squares diagonally (ignores blockers) | 150 |
| Rook | `Piece.Rook` | Slides orthogonally (only sliding piece) | 500 |
| Firzan | `Piece.Firzan` | Moves exactly 1 square diagonally | 150 |
| King | `Piece.King` | 1 square any direction (no castling) | — |

### Board Representation (Board.cs)
- **Hybrid**: 64-element `int[]` mailbox plus bitboards per piece type/colour.
- 16-bit compact `Move` struct (6-bit start, 6-bit target, 4-bit flag).
- Incremental **Zobrist hashing** (no castling/EP components).
- `GameState` stores only `capturedPieceType`, `fiftyMoveCounter`, `zobristKey`.
- Piece lists: `Pawns`, `Knights`, `Fils`, `Rooks`, `Firzans`.

### Move Generation (MoveGenerator.cs)
- **Legal move generation** — pins and checks computed up front via `CalculateAttackData()`.
- **Magic bitboards** for Rook attacks (only sliding piece in Shatranj).
- **Precomputed attack tables** for Fil (`FilAttacks[64]`) and Firzan (`FirzanAttacks[64]`) in `BitBoardUtility`.
- Fil and Firzan are leapers (like knights) — pinned ones cannot move, unpinned ones ignore blockers.
- Pin/check ray detection is orthogonal only (rooks are the only ray pieces).
- Single promotion type: `Move.PromoteToFirzanFlag`.

### Search (Searcher.cs)
- **Iterative deepening** with cancellation support.
- **Alpha-beta negamax** with:
  - **Transposition table** (64MB, Zobrist-keyed).
  - **Null-move pruning** (R=2).
  - **Aspiration windows** from depth 4+.
  - **Principal variation search** (zero-window for non-PV moves).
  - **Late Move Reductions** with variable reduction based on depth and move index.
  - **Search extensions**: check and pawn-to-7th-rank (+1 ply, capped at 16).
  - **Quiescence search** with delta pruning.
  - **Stalemate = loss**: no legal moves always returns `-mateScore` regardless of check state.
  - **Repetition detection** and **50-move rule**.
- **Move ordering**: hash move → winning captures (MVV-LVA) → promotions → killer moves → history heuristic → losing captures.

### Evaluation (Evaluation.cs)
- **Material**: P=100, N=250, F(il)=150, R=500, F(irzan)=150.
- **Piece-square tables** with midgame/endgame interpolation for pawns and king.
- **Pawn structure**: passed pawn bonuses, isolated pawn penalties.
- **Mop-up evaluation**: drives opponent king to edge in winning endgames.
- **Endgame transition** (`endgameT` 0→1) based on remaining piece weight.
- No king pawn shield (no castling in Shatranj).

### FEN Format
Standard 6-field FEN with `-` for castling and en passant:
```
rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w - - 0 1
```
Piece letters use chess convention for UCI compatibility: `B`=Fil, `Q`=Firzan.