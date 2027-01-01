using OpenCiv1.Graphics;

namespace OpenCiv1
{
	/// <summary>
	/// Paints a city as seen from a hill, from the custom artwork: one picture of the land (CITY_LAND) and one sheet of
	/// separate buildings (CITY_PARTS). Streets, shadows and where everything stands come from here. All is at one scale on
	/// flat land, in rows of lots from the front to the back. The same city always gets the same picture, and what stands
	/// keeps its place while the city grows.
	/// </summary>
	public sealed class CityPicture
	{
		public const int Width = 320 * GBitmap.HiResScale;
		public const int Height = 200 * GBitmap.HiResScale;

		// the sheet: cells of this size, the pictures standing on the middle of the cell's bottom edge
		private const int Cell = 200;
		private const int SheetColumns = 10;
		private const int SheetRows = 8;
		private const int FirstImprovement = 20;
		private const int FirstWonder = 42;
		private const int Oak = 66;
		private const int Poplar = 67;
		private const int Blossom = 68;
		private const int Bush = 69;
		private const int Well = 70;
		private const int Cart = 71;
		private const int Fountain = 72;
		private const int Fence = 73;
		private const int Lamp = 74;
		private const int Car = 75;
		private const int Bus = 76;
		private const int Bench = 77;

		// the town plan: rows of lots, a street behind every second row but the last, a side street before every fourth lot.
		// The pictures look at a building's corner: it stands on a diamond half as deep as it is wide, and that has to fit
		// between the streets, also beside the leaning ones (so nothing stands in the middle of its lot, but more to the right)
		private const int Rows = 6;
		private const int Columns = 24;
		private const int LotWidth = 92;
		private const int LotDepth = 74;
		private const int StreetDepth = 34;
		private const int SideStreet = 46;
		private const int Front = Height - 46;
		private const double Lean = 1.7;
		private const int HouseMiddle = 64;
		private const int BuildingMiddle = 112;

		// the wonders (CITY_WONDERS) are two to three times as high as the houses, as in the original. Each has a square of four lots
		private const int WonderWidth = 320;
		private const int WonderHeight = 330;
		private const int WonderColumns = 7;
		private const int WonderMiddle = 176;

		// what stands behind the city instead of in it: CITY_GREAT has a band for each, over the top of the whole picture, from the
		// farthest to the nearest
		private const int GreatHeight = 320;
		private static readonly int[] Great = { 7, 15, 1 };
		private const int PowerPlant = FirstImprovement + 20;
		private const int PowerPlantX = 1190;
		private const int HillFoot = 236;
		private const int CityWalls = FirstImprovement + 8;
		private const int WallHeight = 150;

		private const int FreeLot = -1;
		private const int SecondLot = -2;
		private const int GardenLot = -3;
		private const int WonderLot = -4;
		private const int BigWonder = 100;

		private readonly OpenCiv1Game parent;
		private uint[]? land;
		private uint[]? parts;
		private uint[]? crowds;
		private uint[]? wonders;
		private uint[]? great;
		private uint[]? wall;

		private const int CrowdWidth = 440;
		private const int CrowdHeight = 340;
		private const int CrowdColumns = 3;

		/// <summary>
		/// The people who may stand before the city: the pictures of CITY_CROWDS in their order
		/// </summary>
		public enum Crowd { None = -1, Spearmen, Musketeers, ModernSoldiers, Rioters, Revellers, Settlers }

		public CityPicture(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>
		/// True if the artwork for the picture is there
		/// </summary>
		public static bool Available => CustomAssets.HasReplacement("CITY_LAND.PIC") && CustomAssets.HasReplacement("CITY_PARTS.PIC") &&
			CustomAssets.HasReplacement("CITY_WONDERS.PIC") && CustomAssets.HasReplacement("CITY_GREAT.PIC");

		/// <summary>
		/// Paints the city, as ARGB pixels
		/// </summary>
		/// <param name="name">The city's name: it decides where everything stands</param>
		/// <param name="withoutID">An improvement (1 - 21) or a wonder (from 25) whose place stays empty, or a negative number</param>
		public uint[]? Paint(int cityID, string name, int withoutID, Crowd crowd)
		{
			this.land ??= Load("CITY_LAND", Width, Height);
			this.parts ??= Load("CITY_PARTS", SheetColumns * Cell, SheetRows * Cell);
			this.wonders ??= Load("CITY_WONDERS", WonderColumns * WonderWidth, 3 * WonderHeight);
			this.great ??= Load("CITY_GREAT", Width, Great.Length * GreatHeight);
			this.wall ??= Load("CITY_WALL", Width, WallHeight);

			if (this.land == null || this.parts == null || this.wonders == null || this.great == null)
				return null;

			City city = this.parent.GameData.Cities[cityID];
			uint seed = StableHash(name);
			int age = Age(city.PlayerID);
			int[,] lots = Plan(city, cityID, seed, age);
			int without = (withoutID > 24) ? FirstWonder + withoutID - 24 : (withoutID > 0) ? FirstImprovement + withoutID : int.MinValue;

			uint[] canvas = (uint[])this.land.Clone();


			for (int i = 0; i < Great.Length; i++)
			{
				if (this.parent.GameData.WonderCityID[Great[i]] == cityID && FirstWonder + Great[i] != without)
					DrawPicture(canvas, this.great, Width, 0, i * GreatHeight, Width, GreatHeight, 0, GreatHeight, 0);
			}

			if (city.HasImprovement((ImprovementEnum)(PowerPlant - FirstImprovement)) && PowerPlant != without)
				DrawPart(canvas, PowerPlant, PowerPlantX, HillFoot, false);

			DrawStreets(canvas, lots, city.PlayerID, age);

			List<(int Part, double X, double Y)> traffic = Traffic(lots, seed, age);

			for (int row = Rows - 1; row >= 0; row--)
			{
				// what is on the streets behind this row
				foreach ((int part, double x, double y) in traffic.Where(thing => thing.Y <= RowY(row) && (row == Rows - 1 || thing.Y > RowY(row + 1))))
					DrawPart(canvas, part, x, y);

				for (int column = 0; column < Columns; column++)
				{
					int part = lots[row, column];

					if (part == GardenLot)
					{
						DrawGarden(canvas, seed, row, column, age, IsHidden(lots, row, column));
					}
					else if (part >= BigWonder && part - BigWonder + FirstWonder != without)
					{
						int cell = part - BigWonder - 1;

						DrawPicture(canvas, this.wonders, WonderColumns * WonderWidth, (cell % WonderColumns) * WonderWidth, (cell / WonderColumns) * WonderHeight,
							WonderWidth, WonderHeight, (int)Math.Round(LotX(row, column)) + WonderMiddle - (WonderWidth / 2), RowY(row) - 6, 70);
					}
					else if (part >= FirstImprovement && part < BigWonder && part != without)
					{
						DrawPart(canvas, part, LotX(row, column) + BuildingMiddle, RowY(row));
					}
					else if (part >= 0 && part < FirstImprovement)
					{
						DrawPart(canvas, part, LotX(row, column) + HouseMiddle + (Chance(seed, row, column, 6) * 6.0) - 3.0, RowY(row));
					}
				}
			}

			// the wall runs before the whole city
			if (this.wall != null && city.HasImprovement((ImprovementEnum)(CityWalls - FirstImprovement)) && CityWalls != without)
				DrawPicture(canvas, this.wall, Width, 0, 0, Width, WallHeight, 0, Height + 24, 0);

			if (crowd != Crowd.None)
			{
				this.crowds ??= Load("CITY_CROWDS", CrowdWidth * CrowdColumns, CrowdHeight * 2);

				if (this.crowds != null)
				{
					DrawPicture(canvas, this.crowds, CrowdWidth * CrowdColumns, ((int)crowd % CrowdColumns) * CrowdWidth, ((int)crowd / CrowdColumns) * CrowdHeight,
						CrowdWidth, CrowdHeight, (Width - CrowdWidth) / 2, Height - 4, 20);
				}
			}

			return canvas;
		}

		private static uint[]? Load(string name, int width, int height)
		{
			uint[]? pixels = CustomAssets.LoadTexture(name, out int pictureWidth, out int pictureHeight);

			return (pictureWidth == width && pictureHeight == height) ? pixels : null;
		}

		private static void AddRange(ref int first, ref int last, int column)
		{
			first = Math.Min(first, column);
			last = Math.Max(last, column + 1);
		}

		/// <summary>
		/// What grows or stands on a lot without a house
		/// </summary>
		private void DrawGarden(uint[] canvas, uint seed, int row, int column, int age, bool hidden)
		{
			double x = LotX(row, column) + 50.0 + (Chance(seed, row, column, 5) * 24.0);
			double y = RowY(row);
			double choice = Chance(seed, row, column, 8);

			// behind a building only a tree is worth drawing: of the rest just bits would show
			if (hidden)
				choice = 0.2 + (choice * 0.5);

			if (choice < 0.1)
			{
				DrawPart(canvas, (age >= 3) ? Fountain : Well, x, y);
			}
			else if (choice < 0.2)
			{
				DrawPart(canvas, Bush, x - 14.0, y - 8.0);
				DrawPart(canvas, (age >= 3) ? Bench : Fence, x + 12.0, y);
			}
			else
			{
				DrawPart(canvas, (choice < 0.55) ? Oak : (choice < 0.78) ? Poplar : Blossom, x, y);

				if (Chance(seed, row, column, 9) < 0.4)
					DrawPart(canvas, Bush, x + 36.0, y + 2.0);
			}
		}

		/// <summary>
		/// The carts, or later the cars and buses, on the side streets (they run as the pictures look: to the lower left),
		/// and the lamps along the streets
		/// </summary>
		private static List<(int Part, double X, double Y)> Traffic(int[,] lots, uint seed, int age)
		{
			List<(int Part, double X, double Y)> things = new();

			for (int row = 0; row < Rows; row++)
			{
				int first = Columns, last = -1;

				for (int column = 0; column < Columns; column++)
				{
					if (lots[row, column] >= 0)
						AddRange(ref first, ref last, column);
				}

				for (int column = 4; column < Columns; column += 4)
				{
					if (column < first || column > last)
						continue;

					double y = RowY(row) - 12.0;
					double x = ColumnX(column, y) - 26.0;
					double chance = Chance(seed, row, column, 10);

					if (chance < ((age >= 4) ? 0.55 : 0.3))
						things.Add(((age < 4) ? Cart : (chance < 0.15) ? Bus : Car, x, y));
				}

				if (age >= 3 && (row & 1) == 1 && row < Rows - 1)
				{
					for (int column = first; column < last; column += 2)
						things.Add((Lamp, ColumnX(column, RowY(row) - LotDepth - 16.0) + 60.0, RowY(row) - LotDepth - 16.0));
				}
			}

			return things;
		}

		/// <summary>
		/// The foot of a row's houses, from the front (row 0) to the back
		/// </summary>
		private static int RowY(int row) => Front - (row * LotDepth) - ((row / 2) * StreetDepth);

		/// <summary>
		/// The left edge of a lot: the side streets lean to the right on their way to the back
		/// </summary>
		private static double LotX(int row, int column) => ColumnX(column, RowY(row));

		private static double ColumnX(int column, double y) => -834.0 + (column * LotWidth) + ((column / 4) * SideStreet) + ((Front - y) * Lean);

		/// <summary>
		/// The age the houses are of: 0 huts, 1 cabins, 2 timber houses, 3 brick houses, 4 towers
		/// </summary>
		private int Age(int playerID)
		{
			bool Knows(TechnologyAdvanceEnum technology) => this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, technology);

			return Knows(TechnologyAdvanceEnum.Automobile) ? 4 : Knows(TechnologyAdvanceEnum.Industrialization) ? 3 :
				Knows(TechnologyAdvanceEnum.Invention) ? 2 : Knows(TechnologyAdvanceEnum.Construction) ? 1 : 0;
		}

		/// <summary>
		/// Decides what stands on every lot: first the improvements and the wonders (two lots each), then the houses, from the middle of the city outwards
		/// </summary>
		private int[,] Plan(City city, int cityID, uint seed, int age)
		{
			int[,] lots = new int[Rows, Columns];
			List<(int Row, int Column, double Distance)> spots = new();

			for (int row = 0; row < Rows; row++)
			{
				for (int column = 0; column < Columns; column++)
				{
					double x = LotX(row, column);

					lots[row, column] = FreeLot;

					if (x > -LotWidth && x < Width)
					{
						double dx = (x + (LotWidth / 2.0) - (Width / 2.0)) / 2.0;
						double dy = RowY(row) - RowY(2);

						spots.Add((row, column, Math.Sqrt((dx * dx) + (dy * dy))));
					}
				}
			}

			List<int> buildings = new();

			for (int i = 1; i <= 21; i++)
			{
				if (city.HasImprovement((ImprovementEnum)i) && FirstImprovement + i != PowerPlant &&
					(FirstImprovement + i != CityWalls || this.wall == null))
					buildings.Add(FirstImprovement + i);
			}

			for (int i = 1; i <= 21; i++)
			{
				if (this.parent.GameData.WonderCityID[i] == cityID && !Great.Contains(i))
					buildings.Add(FirstWonder + i);
			}

			int houses = 3 + (city.ActualSize * 4);
			// how far the city reaches, and with it its gardens
			double reach = spots.Select(spot => spot.Distance).OrderBy(distance => distance).ElementAt(Math.Min(spots.Count - 1, houses + (buildings.Count * 3)));

			// squares of four lots for the wonders, at the back, where they hide little: two in three of them, the nearest to the middle first
			var squares = Enumerable.Range(0, Rows / 2).SelectMany(pair => Enumerable.Range(0, Columns / 2).Select(half => (Row: pair * 2, Column: half * 2)))
				.Where(square => LotX(square.Row, square.Column) is > -60 and < Width - WonderMiddle - 100)
				.OrderBy(square => Math.Abs(LotX(square.Row, square.Column) + WonderMiddle - (Width / 2.0)) + (Chance(seed, square.Row, square.Column, 11) * 250.0) + (700.0 - (square.Row * 175.0)))
				.Where((_, i) => i % 3 != 1).Take(9).ToArray();
			bool InSquare(int row, int column) => squares.Any(square => (row & ~1) == square.Row && (column & ~1) == square.Column);

			// every improvement has a plot of its own (two lots), so it never moves when something else is built; the early ones are
			// nearer to the middle, and the rows right behind another come last, so that few hide each other. The squares of the wonders come last of all.
			var plots = spots.Where(spot => (spot.Column & 1) == 0 && LotX(spot.Row, spot.Column) is > -40 and < Width - (2 * LotWidth) + 40)
				.OrderBy(spot => spot.Distance + (Chance(seed, spot.Row, spot.Column, 7) * 220.0) + ((spot.Row & 1) * 250.0)).ToArray();
			var forImprovements = plots.Where(plot => !InSquare(plot.Row, plot.Column)).ToArray();

			foreach (int building in buildings)
			{
				bool wonder = building >= FirstWonder;

				if (wonder)
				{
					bool placed = false;

					foreach ((int row, int column) in squares)
					{
						if (lots[row, column] == FreeLot && lots[row, column + 1] == FreeLot && lots[row + 1, column] == FreeLot && lots[row + 1, column + 1] == FreeLot)
						{
							lots[row, column] = BigWonder + building - FirstWonder;
							lots[row, column + 1] = lots[row + 1, column] = lots[row + 1, column + 1] = WonderLot;
							placed = true;
							break;
						}
					}

					if (placed)
						continue;
				}

				// (a wonder without a square left is as small as an improvement)
				int number = building - (wonder ? FirstWonder : FirstImprovement) - 1;

				foreach ((int row, int column, _) in wonder ? plots : forImprovements.Skip(number).Concat(forImprovements).Concat(plots))
				{
					if (lots[row, column] == FreeLot && lots[row, column + 1] == FreeLot)
					{
						lots[row, column] = building;
						lots[row, column + 1] = SecondLot;
						break;
					}
				}
			}

			foreach ((int row, int column, double distance) in spots.OrderBy(spot => spot.Distance + (Chance(seed, spot.Row, spot.Column, 1) * 60.0)))
			{
				if (lots[row, column] != FreeLot)
					continue;

				int clear = ClearView(lots, row, column);

				if (houses <= 0)
				{
					if (distance < reach + 120.0 && Chance(seed, row, column, 2) < 0.3)
						lots[row, column] = GardenLot;
				}
				else if (clear == 0 || Chance(seed, row, column, 2) < 0.12)
				{
					lots[row, column] = GardenLot;
				}
				else
				{
					lots[row, column] = House(seed, row, column, age, distance, clear == 1);
					houses--;
				}
			}

			return lots;
		}

		/// <summary>
		/// True if a building stands right before the lot, so that only a roof would show over it
		/// </summary>
		private static bool IsHidden(int[,] lots, int row, int column)
		{
			double x = LotX(row, column);

			for (int j = 0; row > 0 && RowY(row - 1) - RowY(row) <= LotDepth && j < Columns; j++)
			{
				if (lots[row - 1, j] >= FirstImprovement && x + 104.0 > LotX(row - 1, j) + 55.0 && x + 24.0 < LotX(row - 1, j) + 170.0)
					return true;
			}

			return false;
		}

		/// <summary>
		/// What may stand on a lot without hiding a building, or being hidden by one: 0 a garden, 1 a low house, 2 any house
		/// </summary>
		private static int ClearView(int[,] lots, int row, int column)
		{
			double x = LotX(row, column);
			int clear = 2;

			if (IsHidden(lots, row, column))
				return 0;

			for (int i = row + 1; i < Rows && RowY(row) - RowY(i) < 150; i++)
			{
				for (int j = 0; j < Columns; j++)
				{
					if (lots[i, j] >= FirstImprovement && x + 24.0 < LotX(i, j) + 170.0 && x + 104.0 > LotX(i, j) + 55.0)
						clear = Math.Min(clear, (RowY(row) - RowY(i) > 60) ? 1 : 0);
				}
			}

			return clear;
		}

		/// <summary>
		/// The kind of a house (the sheet's first twenty pictures: four of each age)
		/// </summary>
		private static int House(uint seed, int row, int column, int age, double distance, bool low)
		{
			double choice = Chance(seed, row, column, 3);
			int kind = age;

			// the towers stand in the middle; some houses are of the age before
			if ((age == 4 && distance > 260.0) || (age > 0 && choice < 0.3))
				kind--;

			if (low)
				kind = Math.Min(kind, 2);

			return kind + ((int)(Chance(seed, row, column, 4) * 4.0) * 5);
		}

		private void DrawStreets(uint[] canvas, int[,] lots, int playerID, int age)
		{
			int left = Columns, right = -1, front = Rows, back = -1;

			for (int row = 0; row < Rows; row++)
			{
				for (int column = 0; column < Columns; column++)
				{
					if (lots[row, column] >= 0)
					{
						left = Math.Min(left, column);
						right = Math.Max(right, column + 1);
						front = Math.Min(front, row);
						back = Math.Max(back, row);
					}
				}
			}

			if (right == -1)
				return;

			bool paved = this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, TechnologyAdvanceEnum.Automobile);
			double top = RowY(back) - LotDepth + 14.0;
			double bottom = (front == 0) ? Height + 2.0 : RowY(front) + 6.0;
			List<(double X, double Y)[]> streets = new();
			List<(double From, double To, double Y)> lines = new();

			// the streets end at the city's edge, each at its own length
			for (int row = 1; row < Rows - 1; row += 2)
			{
				int first = Columns, last = -1;

				for (int column = 0; column < Columns; column++)
				{
					if (lots[row, column] >= 0 || lots[row + 1, column] >= 0)
					{
						first = Math.Min(first, column);
						last = Math.Max(last, column + 1);
					}
				}

				if (last == -1)
					continue;

				double y = RowY(row) - LotDepth - (StreetDepth / 2.0) + 8.0;

				streets.Add(Corners((ColumnX(first, y) - 20.0, y - 10.0), (ColumnX(last, y) + 10.0, y - 10.0), (ColumnX(last, y) - 24.0, y + 10.0), (ColumnX(first, y) - 54.0, y + 10.0)));
				lines.Add((ColumnX(first, y), ColumnX(last, y) - 30.0, y));
			}

			for (int column = 4; column < Columns; column += 4)
			{
				if (column >= left && column <= right)
				{
					double x1 = ColumnX(column, top) - 28.0, x2 = ColumnX(column, bottom) - 28.0;

					streets.Add(Corners((x1 - 18.0, top), (x1 + 18.0, top), (x2 + 18.0, bottom), (x2 - 18.0, bottom)));
				}
			}

			if (age >= 3)
			{
				Fill(canvas, 0xd7c8bc9e, (ColumnX(left, top) - 60.0, top), (ColumnX(right, top) + 60.0, top), (ColumnX(right, bottom) + 60.0, bottom), (ColumnX(left, bottom) - 60.0, bottom));
			}

			// first all the edges, then all the surfaces, so that no edge crosses a street where two of them meet
			foreach ((double X, double Y)[] street in streets)
			{
				for (int i = 0; i < street.Length; i++)
				{
					Line(canvas, paved ? 0xff464442 : 0xff8c7048, street[i], street[(i + 1) % street.Length], 3.0);
				}
			}

			foreach ((double X, double Y)[] street in streets)
				Fill(canvas, paved ? 0xff8e8d88 : 0xffcdb27e, street);

			if (paved)
			{
				foreach ((double from, double to, double y) in lines)
				{
					for (double x = from; x < to; x += 38.0)
						Line(canvas, 0xffe2dcc8, (x, y), (x + 16.0, y), 2.0);
				}
			}
		}

		private static (double X, double Y)[] Corners(params (double X, double Y)[] corners) => corners;

		private static void Line(uint[] canvas, uint color, (double X, double Y) from, (double X, double Y) to, double width)
		{
			double dx = to.X - from.X, dy = to.Y - from.Y;
			double half = width / 2.0 / Math.Max(0.001, Math.Sqrt((dx * dx) + (dy * dy)));

			dx *= half;
			dy *= half;
			Fill(canvas, color, (from.X - dx - dy, from.Y - dy + dx), (to.X + dx - dy, to.Y + dy + dx), (to.X + dx + dy, to.Y + dy - dx), (from.X - dx + dy, from.Y - dy - dx));
		}

		/// <summary>
		/// Fills a shape without hollows, with smooth edges: each row of pixels is measured on four lines
		/// </summary>
		private static void Fill(uint[] canvas, uint color, params (double X, double Y)[] corners)
		{
			const int Lines = 4;
			int top = Math.Max(0, (int)Math.Floor(corners.Min(corner => corner.Y)));
			int bottom = Math.Min(Height - 1, (int)Math.Ceiling(corners.Max(corner => corner.Y)));
			double[] cover = new double[Width];

			for (int y = top; y <= bottom; y++)
			{
				Array.Clear(cover);

				for (int line = 0; line < Lines; line++)
				{
					double at = y + ((line + 0.5) / Lines);
					double left = double.MaxValue, right = double.MinValue;

					for (int i = 0; i < corners.Length; i++)
					{
						(double X, double Y) a = corners[i], b = corners[(i + 1) % corners.Length];

						if ((a.Y <= at) != (b.Y <= at))
						{
							double x = a.X + ((at - a.Y) / (b.Y - a.Y) * (b.X - a.X));

							left = Math.Min(left, x);
							right = Math.Max(right, x);
						}
					}

					left = Math.Max(left, 0.0);
					right = Math.Min(right, Width);

					for (int x = (int)left; x < right; x++)
						cover[x] += (Math.Min(right, x + 1.0) - Math.Max(left, x)) / Lines;
				}

				for (int x = 0; x < Width; x++)
				{
					if (cover[x] > 0.0)
						Blend(ref canvas[(y * Width) + x], color, (uint)((color >> 24) * cover[x]));
				}
			}
		}

		private static void Blend(ref uint pixel, uint color, uint alpha)
		{
			uint rest = 255 - alpha;
			uint red = ((((color >> 16) & 255) * alpha) + (((pixel >> 16) & 255) * rest)) / 255;
			uint green = ((((color >> 8) & 255) * alpha) + (((pixel >> 8) & 255) * rest)) / 255;
			uint blue = (((color & 255) * alpha) + ((pixel & 255) * rest)) / 255;

			pixel = 0xff000000 | (red << 16) | (green << 8) | blue;
		}

		/// <summary>
		/// Draws a picture of the sheet with its shadow, standing on x, y
		/// </summary>
		private void DrawPart(uint[] canvas, int part, double x, double y, bool shadow = true)
		{
			DrawPicture(canvas, this.parts!, SheetColumns * Cell, (part % SheetColumns) * Cell, (part / SheetColumns) * Cell, Cell, Cell,
				(int)Math.Round(x - (Cell / 2.0)), (int)y, shadow ? 44 : 0);
		}

		private static void DrawPicture(uint[] canvas, uint[] sheet, int sheetWidth, int sheetX, int sheetY, int width, int height, int left, int bottom, int shadowHeight)
		{
			int from = (sheetY * sheetWidth) + sheetX;

			// the shadow: the picture itself in one dark colour, laid flat to the right
			for (int j = 0; j < shadowHeight; j++)
			{
				int toY = bottom - 3 - j;
				int fromY = height - 1 - (j * height / shadowHeight);

				for (int i = 0; i < width; i++)
				{
					int toX = left + i + (j * 3 / 2);

					if (toX < 0 || toX >= Width || toY < 0 || toY >= Height)
						continue;

					// (the mean of a few pixels around it: a soft edge)
					uint alpha = 0;

					for (int k = -2; k <= 2; k += 2)
					{
						int fromX = i + k;

						if (fromX >= 0 && fromX < width)
							alpha += (sheet[from + (fromY * sheetWidth) + fromX] >> 24) + (sheet[from + (Math.Max(0, fromY - 2) * sheetWidth) + fromX] >> 24);
					}

					if (alpha > 0)
						Blend(ref canvas[(toY * Width) + toX], 0x262c3e, alpha / 6 * 87 / 255);
				}
			}

			for (int j = 0; j < height; j++)
			{
				int toY = bottom - height + j;

				for (int i = 0; i < width; i++)
				{
					int toX = left + i;
					uint color = sheet[from + (j * sheetWidth) + i];

					if (toX >= 0 && toX < Width && toY >= 0 && toY < Height && (color >> 24) != 0)
						Blend(ref canvas[(toY * Width) + toX], color, color >> 24);
				}
			}
		}

		/// <summary>
		/// A hash of the text that is the same in every run of the program (FNV-1a)
		/// </summary>
		private static uint StableHash(string text)
		{
			uint hash = 2166136261;

			foreach (char character in text)
				hash = unchecked((hash ^ character) * 16777619);

			return hash;
		}

		/// <summary>
		/// A number from 0 to 1 that only depends on the city, the lot and what it is for
		/// </summary>
		private static double Chance(uint seed, int row, int column, int purpose)
		{
			uint hash = unchecked((seed ^ (uint)((row * 7919) + (column * 104729) + (purpose * 1299709))) * 2654435761);

			hash ^= hash >> 15;
			hash = unchecked(hash * 2246822519);
			hash ^= hash >> 13;
			hash = unchecked(hash * 3266489917);
			hash ^= hash >> 16;

			return hash / 4294967296.0;
		}
	}
}
