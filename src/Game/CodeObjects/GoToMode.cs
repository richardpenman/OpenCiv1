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
		private const uint Cream = 0xfffff6d8;
		private const uint Gold = 0xffffc93c;
		private const uint Red = 0xffe8402c;
		private const uint Dark = 0xff2a2013;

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
				this.parent.MapManagement.F0_2aea_11d4_DrawCellWithUnit(square.X, square.Y);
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
		/// A square of the way: dots from where the unit comes from to where it goes on; a large golden one where a turn ends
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

			Dot(pixels, Size, Middle + (from.X * Third), Middle + (from.Y * Third), 3.5, Cream);

			if (to != null)
			{
				Dot(pixels, Size, Middle + (to.Value.X * Third), Middle + (to.Value.Y * Third), 3.5, Cream);
				Dot(pixels, Size, Middle, Middle, turnEnds ? 7.5 : 4.5, turnEnds ? Gold : Cream);
			}

			DrawOver(at, pixels, Size, 0, 0);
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
						pixels[(j * Size) + i] = (inwards is 1 or 6 || Math.Max(x, y) == 19) ? Dark : colour;
				}
			}

			if (reachable)
			{
				Dot(pixels, Size, Size / 2.0, Size / 2.0, 7.5, colour);
			}
			else
			{
				Line(pixels, Size, 23, 23, 41, 41, 3.0, colour);
				Line(pixels, Size, 41, 23, 23, 41, 3.0, colour);
			}

			DrawOver(at, pixels, Size, 0, 0);
		}

		/// <summary>
		/// The badge of a unit on its way, over its lower left corner (x, y: the square on the screen): an arrow the way it goes
		/// </summary>
		public void DrawBadge(int x, int y, GPoint way)
		{
			const int Size = 26;
			const double Middle = Size / 2.0;
			uint[] pixels = new uint[Size * Size];
			double length = Math.Max(1.0, Math.Sqrt((way.X * way.X) + (way.Y * way.Y)));
			double dx = way.X / length;
			double dy = way.Y / length;

			Dot(pixels, Size, Middle, Middle, 10.5, 0xff2c5a78, 0xfffff6d8);

			double tipX = Middle + (dx * 7.0);
			double tipY = Middle + (dy * 7.0);
			Line(pixels, Size, Middle - (dx * 6.0), Middle - (dy * 6.0), tipX, tipY, 1.6, Cream, false);
			Line(pixels, Size, tipX, tipY, tipX - (dx * 5.0) - (dy * 5.0), tipY - (dy * 5.0) + (dx * 5.0), 1.6, Cream, false);
			Line(pixels, Size, tipX, tipY, tipX - (dx * 5.0) + (dy * 5.0), tipY - (dy * 5.0) - (dx * 5.0), 1.6, Cream, false);

			DrawOver(new GPoint(x, y), pixels, Size, 1, (16 * GBitmap.HiResScale) - Size - 1);
		}

		private void DrawOver(GPoint at, uint[] pixels, int size, int right, int down)
		{
			GBitmap screen = this.parent.Graphics.Screens.GetValueByKey(this.parent.Var_aa_Screen0_Rectangle.ScreenID);

			screen.DrawHiResOver((at.X * GBitmap.HiResScale) + right, (at.Y * GBitmap.HiResScale) + down, size, size, pixels);
		}

		/// <summary>
		/// A round dot with a thin rim, its edges smooth
		/// </summary>
		private static void Dot(uint[] pixels, int size, double cx, double cy, double radius, uint colour, uint rim = Dark)
		{
			Shape(pixels, size, (x, y) => Math.Sqrt(((x - cx) * (x - cx)) + ((y - cy) * (y - cy))) - radius, colour, rim);
		}

		private static void Line(uint[] pixels, int size, double ax, double ay, double bx, double by, double radius, uint colour, bool rim = true)
		{
			double dx = bx - ax;
			double dy = by - ay;
			double length = Math.Max(0.001, (dx * dx) + (dy * dy));

			Shape(pixels, size, (x, y) =>
			{
				double t = Math.Clamp((((x - ax) * dx) + ((y - ay) * dy)) / length, 0.0, 1.0);
				double ex = ax + (t * dx) - x;
				double ey = ay + (t * dy) - y;

				return Math.Sqrt((ex * ex) + (ey * ey)) - radius;
			}, colour, rim ? Dark : null);
		}

		/// <summary>
		/// Paints a shape given by how far a point is outside it (less than 0 inside), with a rim 1.5 pixels wide around it
		/// </summary>
		private static void Shape(uint[] pixels, int size, Func<double, double, double> outside, uint colour, uint? rim)
		{
			for (int j = 0; j < size; j++)
			{
				for (int i = 0; i < size; i++)
				{
					double distance = outside(i + 0.5, j + 0.5);
					int index = (j * size) + i;

					if (rim != null)
						pixels[index] = Over(rim.Value, 2.0 - distance, pixels[index]);

					pixels[index] = Over(colour, 0.5 - distance, pixels[index]);
				}
			}
		}

		/// <summary>
		/// A colour laid over a pixel, covering it as much as given (0 - 1)
		/// </summary>
		private static uint Over(uint colour, double cover, uint under)
		{
			cover = Math.Clamp(cover, 0.0, 1.0);

			if (cover <= 0.0)
				return under;

			double below = (under >> 24) / 255.0 * (1.0 - cover);
			double alpha = cover + below;
			uint result = (uint)Math.Round(alpha * 255.0) << 24;

			for (int shift = 0; shift <= 16; shift += 8)
			{
				double part = ((((colour >> shift) & 0xff) * cover) + (((under >> shift) & 0xff) * below)) / alpha;
				result |= (uint)Math.Round(part) << shift;
			}

			return result;
		}
	}
}
