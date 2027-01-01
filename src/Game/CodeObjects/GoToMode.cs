using OpenCiv1.Graphics;

namespace OpenCiv1
{
	/// <summary>
	/// Choosing where a unit goes (the g key, or GoTo in the Orders menu): the side panel says what to do, the square under the
	/// pointer is framed, and the way there is drawn on the map with the turns it takes. The original only changed the picture
	/// of the mouse pointer, which this version does not show.
	/// </summary>
	public class GoToMode
	{
		private const uint Gold = 0xffffc93c;
		private const uint Red = 0xffe8402c;

		private readonly OpenCiv1Game parent;
		private int playerID;
		private int unitID;

		// what is shown now: the square under the pointer, the map's place on the screen, and the squares drawn on
		private GPoint target = OpenCiv1Game.InvalidPosition;
		private GPoint view = OpenCiv1Game.InvalidPosition;
		private bool shown;
		private readonly List<GPoint> drawnOn = new();

		public GoToMode(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>True while the player chooses where the unit goes</summary>
		public bool Active { get; private set; }

		/// <summary>The turns the way to the square under the pointer takes; 0 when there is no way, or no square</summary>
		public int Turns { get; private set; }

		public void Begin(int playerID, int unitID)
		{
			this.playerID = playerID;
			this.unitID = unitID;
			this.Active = true;
			this.Turns = 0;
			this.shown = false;
			this.drawnOn.Clear();
		}

		/// <summary>
		/// Ends the choice and takes what was drawn off the map
		/// </summary>
		public void End()
		{
			if (!this.Active)
				return;

			this.Active = false;
			this.Turns = 0;

			lock (OpenCiv1Game.GraphicsLock)
			{
				Erase();
			}
		}

		/// <summary>
		/// The map or the panel was drawn again: everything is to be shown once more
		/// </summary>
		public void ShowAgain() => this.shown = false;

		/// <summary>
		/// The unit goes to the square, if there is a way: false if there is none (the player may choose another)
		/// </summary>
		public bool Choose(int x, int y)
		{
			Unit unit = this.parent.GameData.Players[this.playerID].Units[this.unitID];
			GPoint square = new(this.parent.MapManagement.AdjustXPosition(x), y);

			if (this.parent.UnitGoTo.FindPath(this.playerID, unit, square).Count == 0)
			{
				ShowAgain();
				return false;
			}

			End();
			unit.GoToDestination = square;
			unit.GoToNextDirection = -1;

			return true;
		}

		/// <summary>
		/// Shows the way to the square the pointer is over now (called over and over while the game waits for the player)
		/// </summary>
		public void Update()
		{
			if (!this.Active)
				return;

			GPoint pointer = this.parent.MousePosition;
			GPoint view = new(this.parent.Var_d4cc_MapViewX, this.parent.Var_d75e_MapViewY);
			GPoint square = OpenCiv1Game.InvalidPosition;

			if (pointer.X >= 80 && pointer.X < OpenCiv1Game.ScreenWidth && pointer.Y >= 8 && pointer.Y < 200)
			{
				square = new(this.parent.MapManagement.AdjustXPosition(((pointer.X - 80) / 16) + view.X), ((pointer.Y - 8) / 16) + view.Y);

				if (!this.parent.MapManagement.ValidateMapCoordinates(square))
					square = OpenCiv1Game.InvalidPosition;
			}

			if (this.shown && square == this.target && view == this.view)
				return;

			this.shown = true;
			this.target = square;
			this.view = view;

			Unit unit = this.parent.GameData.Players[this.playerID].Units[this.unitID];
			List<GPoint> path = (square == OpenCiv1Game.InvalidPosition || square == unit.Position) ? [] : this.parent.UnitGoTo.FindPath(this.playerID, unit, square);
			List<int> turns = TurnsOnTheWay(unit, path);
			this.Turns = (turns.Count == 0) ? 0 : turns[^1];

			lock (OpenCiv1Game.GraphicsLock)
			{
				Erase();

				for (int i = 0; i < path.Count; i++)
				{
					GPoint from = this.parent.MapManagement.GetDistanceOffset(path[i], (i == 0) ? unit.Position : path[i - 1]);
					GPoint? to = (i == path.Count - 1) ? null : this.parent.MapManagement.GetDistanceOffset(path[i], path[i + 1]);
					DrawStep(path[i], from, to, to != null && turns[i + 1] > turns[i]);
				}

				if (square != OpenCiv1Game.InvalidPosition && square != unit.Position)
					DrawFrame(square, path.Count > 0);

				DrawPanel(unit, square, path.Count);
			}
		}

		/// <summary>
		/// The turn in which the unit reaches each square of its way (1 for this turn), if nothing stops it
		/// </summary>
		private List<int> TurnsOnTheWay(Unit unit, List<GPoint> path)
		{
			MapManagement map = this.parent.MapManagement;
			UnitDefinition type = this.parent.GameData.Units[(int)unit.UnitType];
			List<int> turns = new();
			GPoint at = unit.Position;
			int moves = unit.RemainingMoves;
			int turn = 1;

			foreach (GPoint next in path)
			{
				if (moves <= 0)
				{
					turn++;
					moves = Math.Max(1, type.MoveCount * 3);
				}

				// (thirds of a move, as the unit pays them when it moves)
				int cost = 3;

				if (type.MovementType == UnitMovementTypeEnum.Land)
				{
					TerrainImprovementFlagsEnum both = map.F0_2aea_1585_GetVisibleTerrainImprovements(at.X, at.Y) &
						map.F0_2aea_1585_GetVisibleTerrainImprovements(next.X, next.Y);

					cost = both.HasFlag(TerrainImprovementFlagsEnum.RailRoad) ? 0 : both.HasFlag(TerrainImprovementFlagsEnum.Road) ? 1 :
						this.parent.GameData.Terrains[(int)map.GetTerrainType(next.X, next.Y)].MovementCost * 3;
				}

				moves -= cost;
				at = next;
				turns.Add(turn);
			}

			return turns;
		}

		private void Erase()
		{
			foreach (GPoint square in this.drawnOn)
			{
				if (this.parent.MapManagement.IsExplored(square.X, square.Y))
					this.parent.MapManagement.F0_2aea_11d4_DrawCellWithUnit(square.X, square.Y);
				else if (OnScreen(square) is GPoint at)
					this.parent.MapManagement.DrawUnexploredSquare(square.X, square.Y, at);
			}

			this.drawnOn.Clear();
		}

		/// <summary>
		/// The side panel while choosing, in place of the unit's
		/// </summary>
		private void DrawPanel(Unit unit, GPoint square, int steps)
		{
			DrawTools tools = this.parent.DrawTools;

			tools.F0_1238_1bb2_FillRectangleWithShadow(0, 97, 80, 103);
			tools.DrawStringToScreen0(this.parent.GameData.Units[(int)unit.UnitType].Name, 4, 99, 0);
			tools.DrawStringToScreen0("Go where?", 4, 111, 15);
			tools.DrawStringToScreen0("Click on", 4, 123, 0);
			tools.DrawStringToScreen0("the map.", 4, 131, 0);

			if (square != OpenCiv1Game.InvalidPosition && square != unit.Position)
			{
				if (steps == 0)
				{
					bool explored = (this.parent.GameData.MapVisibility[square.X, square.Y] & (1 << this.playerID)) != 0;
					tools.DrawStringToScreen0(explored ? "No way there" : "Unexplored", 4, 147, 4);
				}
				else
				{
					tools.DrawStringToScreen0($"{this.Turns} turn{((this.Turns == 1) ? "" : "s")}", 4, 147, 0);
				}
			}

			tools.DrawStringToScreen0("Esc: cancel", 4, 187, 0);
		}

		/// <summary>
		/// The square's upper left corner on the screen, or null if it is not shown
		/// </summary>
		private GPoint? OnScreen(GPoint square)
		{
			int x = (this.parent.MapManagement.AdjustXPosition(square.X - this.parent.Var_d4cc_MapViewX) * 16) + 80;
			int y = ((square.Y - this.parent.Var_d75e_MapViewY) * 16) + 8;

			return (x >= 80 && x < OpenCiv1Game.ScreenWidth && y >= 8 && y < 200) ? new GPoint(x, y) : null;
		}

		/// <summary>
		/// A square of the way: dots from where the unit comes from to where it goes on; a larger one where a turn ends
		/// </summary>
		private void DrawStep(GPoint square, GPoint from, GPoint? to, bool turnEnds)
		{
			if (OnScreen(square) is not GPoint at)
				return;

			this.drawnOn.Add(square);

			if (this.parent.MapManagement.Renderer == null)
			{
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, at.X + 6, at.Y + 6, 4, 4, 0);
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, at.X + 7, at.Y + 7, 2, 2, (ushort)(turnEnds ? 14 : 15));
				return;
			}

			const int Size = 16 * GBitmap.HiResScale;
			uint[] pixels = new uint[Size * Size];
			const double Middle = Size / 2.0;
			const double Third = Size / 3.0;

			UnitBadge.Dot(pixels, Size, Middle + (from.X * Third), Middle + (from.Y * Third), 3.5, UnitBadge.Cream);

			if (to != null)
			{
				UnitBadge.Dot(pixels, Size, Middle + (to.Value.X * Third), Middle + (to.Value.Y * Third), 3.5, UnitBadge.Cream);
				UnitBadge.Dot(pixels, Size, Middle, Middle, turnEnds ? 5.5 : 3.5, UnitBadge.Cream);
			}

			UnitBadge.DrawOver(this.parent, at, pixels, Size, 0, 0);
		}

		/// <summary>
		/// The corners of a frame round the square under the pointer, golden if the unit can go there; if not red, with a cross
		/// </summary>
		private void DrawFrame(GPoint square, bool reachable)
		{
			if (OnScreen(square) is not GPoint at)
				return;

			this.drawnOn.Add(square);

			if (this.parent.MapManagement.Renderer == null)
			{
				this.parent.DrawTools.DrawRectangle(at.X, at.Y, 15, 15, (ushort)(reachable ? 15 : 4));
				return;
			}

			const int Size = 16 * GBitmap.HiResScale;
			uint[] pixels = new uint[Size * Size];
			uint colour = reachable ? Gold : Red;

			for (int j = 0; j < Size; j++)
			{
				for (int i = 0; i < Size; i++)
				{
					// from the nearest corner
					int x = Math.Min(i, Size - 1 - i);
					int y = Math.Min(j, Size - 1 - j);
					int inwards = Math.Min(x, y);

					if (Math.Max(x, y) < 20 && inwards is >= 1 and < 7)
						pixels[(j * Size) + i] = (inwards is 1 or 6 || Math.Max(x, y) == 19) ? UnitBadge.Dark : colour;
				}
			}

			if (reachable)
			{
				// (in how many turns)
				UnitBadge.Dot(pixels, Size, Size / 2.0, Size / 2.0, 12.5, UnitBadge.OnTheWay, UnitBadge.Cream);
				UnitBadge.Number(pixels, Size, Size / 2.0, Size / 2.0, this.Turns, UnitBadge.Cream);
			}
			else
			{
				UnitBadge.Line(pixels, Size, 23, 23, 41, 41, 3.0, colour);
				UnitBadge.Line(pixels, Size, 41, 23, 23, 41, 3.0, colour);
			}

			UnitBadge.DrawOver(this.parent, at, pixels, Size, 0, 0);
		}
	}
}
