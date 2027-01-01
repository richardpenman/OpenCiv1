using OpenCiv1.Graphics;
using OpenCiv1.UI;

namespace OpenCiv1
{
	public class MapManagement
	{
		// The Map is currently kept as a bitmap, the layer number, description and position table following:
		// Layer 1: Terrain data (TerrainTypeEnum), 0:0
		// Layer 2: Player land ownership, 80:0
		//
		// Layer 3: Terrain groups, the land and water cells have separate group arrays, 0:50
		// Layer 4: Terrain-based land appeal for the computer to build cities, 80:50
		//
		// Layer 5: Same as layer 6, but only what's visible to the player, 0:100
		// Layer 6: Terrain improvements (irrigation, mining, roads), 80:100
		//
		// Layer 7: Same as layer 8, but only what's visible to the player, 0:150
		// Layer 8: Terrain improvements (railroads, roads, rivers, fortresses), 80:150
		//
		// Layer 9: Per-Civ land exploration and active units, 160:0
		// Layer 10: Mini-map render, 240:0

		private OpenCiv1Game parent;
		private GameData gameData;

		// Local variables used exclusively inside this section
		public static GSize MapSize = new GSize(80, 50);
		public static int XMedian = 80 / 2;

		/// <summary>Number of cities currently visible on the screen</summary>
		private List<CityInfo> VisibleCities = new List<CityInfo>();

		/// <summary>
		/// True when replacement map art is used: the two river rows are then picked by map position instead of the map flag
		/// </summary>
		public bool AlternateRiverPieces { get; set; } = false;

		/// <summary>
		/// Draws the high resolution terrain from textures, with custom terrain artwork that has them (otherwise null)
		/// </summary>
		public TerrainRenderer? Renderer
		{
			get => this.renderer;
			set
			{
				// a new game has a new renderer: the old one's painter stops
				if (this.renderer != value)
					this.renderer?.Stop();

				this.renderer = value;
			}
		}

		private TerrainRenderer? renderer = null;

		/// <summary>
		/// The game (for the map painter, which reads the view and what the player has explored)
		/// </summary>
		public OpenCiv1Game Game => this.parent;

		/// <summary>
		/// Puts the renderer's picture of a map square into the high resolution layer of the screen (in full light: the dark edge
		/// beside unexplored land comes when all that lies on the square is drawn, see DrawCellPieces)
		/// </summary>
		private void DrawRenderedSquare(int x, int y, int scrX, int scrY)
		{
			if (this.Renderer == null)
				return;

			GBitmap screen = this.parent.Graphics.Screens.GetValueByKey(this.parent.Var_aa_Screen0_Rectangle.ScreenID);
			int unexplored = this.parent.GlobalPreferences.Debug.DebugMode ? 0 : UnexploredAround(x, y);
			uint[] pixels = this.Renderer.GetSquare(this, x, y, out bool quick);
			screen.SetHiResRegion(scrX, scrY, 16, 16, pixels);

			// painted roughly for now: swapped for the finished picture in a moment
			if (quick)
			{
				float[]? light = LightOn(x, y);
				this.Renderer.Shown(x, y, screen, scrX, scrY, TerrainRenderer.Dim(TerrainRenderer.FadeToUnexplored(pixels, unexplored), light), unexplored, light);
			}
		}

		// the squares the human player's units and cities see now
		private bool[,] sight = new bool[80, 50];

		/// <summary>
		/// True if explored land that nobody sees now is shown darker: with the painted map only, and not on the city screen
		/// </summary>
		private bool DimsUnseenLand => this.Renderer != null && this.parent.GlobalPreferences.FogOfWar &&
			!this.parent.GlobalPreferences.Debug.DebugMode && !this.HidesBanners;

		/// <summary>
		/// The light on a square of the painted map (null for full light): low where nobody sees it now. What is seen is in full
		/// light up to its edges; the soft change is in the unseen squares beside it.
		/// </summary>
		private float[]? LightOn(int x, int y)
		{
			if (!DimsUnseenLand)
				return null;

			x = AdjustXPosition(x);

			if (this.sight[x, y])
				return null;

			int seen = 0;

			for (int i = 0; i < 8; i++)
			{
				// MoveDirections 1 - 8 go clockwise from north
				GPoint direction = this.parent.MoveDirections[i + 1];
				int newY = y + direction.Y;

				if (newY >= 0 && newY < 50 && this.sight[AdjustXPosition(x + direction.X), newY])
					seen |= 1 << i;
			}

			return TerrainRenderer.LightOf(seen);
		}

		/// <summary>
		/// Finds what the human player's units and cities see now, by the rules that explore the map (F0_1866_01dc): the squares
		/// around a unit, and the ring beyond for those that see further (ships only the water there); cities see both rings.
		/// </summary>
		/// <param name="redraw">Draw the squares again whose light changed</param>
		public void UpdateSight(bool redraw)
		{
			if (this.parent.BotsOnly || !DimsUnseenLand)
				return;

			bool[,] seen = new bool[80, 50];
			int playerID = this.parent.GameData.HumanPlayerID;

			foreach (Unit unit in this.parent.GameData.Players[playerID].Units)
			{
				if (unit.UnitType == UnitTypeEnum.None)
					continue;

				UnitDefinition definition = this.parent.GameData.Units[(int)unit.UnitType];
				See(seen, (unit == this.movingUnit) ? this.movingTo : unit.Position, (definition.SightRange & 0x2) != 0, definition.MovementType == UnitMovementTypeEnum.Water);
			}

			foreach (City city in this.parent.GameData.Cities)
			{
				if (city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID)
					See(seen, city.Position, true, false);
			}

			bool[,] before = this.sight;
			this.sight = seen;

			if (!redraw)
				return;

			foreach (GPoint square in LightChanges(before))
			{
				F0_2aea_11d4_DrawCellWithUnit(square.X, square.Y);
			}
		}

		/// <summary>
		/// The explored squares of the view whose light is no longer the same as with the sight before
		/// </summary>
		private List<GPoint> LightChanges(bool[,] before)
		{
			List<GPoint> squares = new();

			for (int i = 0; i < OpenCiv1Game.MapViewWidth; i++)
			{
				for (int j = 0; j < 12; j++)
				{
					int x = AdjustXPosition(this.parent.Var_d4cc_MapViewX + i);
					int y = this.parent.Var_d75e_MapViewY + j;

					if (y >= 50 || (this.parent.GameData.MapVisibility[x, y] & (0x1 << this.parent.GameData.HumanPlayerID)) == 0)
						continue;

					// a square's light depends on itself and its neighbours
					for (int k = 0; k < 9; k++)
					{
						int newX = AdjustXPosition(x + this.parent.MoveDirections[k].X);
						int newY = y + this.parent.MoveDirections[k].Y;

						if (newY >= 0 && newY < 50 && before[newX, newY] != this.sight[newX, newY])
						{
							squares.Add(new GPoint(x, y));
							break;
						}
					}
				}
			}

			return squares;
		}

		// the explored squares around x, y that look different once a unit sees from there
		private List<GPoint> ExploredAround(int x, int y)
		{
			List<GPoint> squares = new();

			for (int i = 0; i < 49; i++)
			{
				int newX = AdjustXPosition(x + this.parent.MoveDirections[i].X);
				int newY = y + this.parent.MoveDirections[i].Y;

				if (ValidateMapCoordinates(newX, newY) &&
					(this.parent.GameData.MapVisibility[newX, newY] & (0x1 << this.parent.GameData.HumanPlayerID)) != 0)
				{
					squares.Add(new GPoint(newX, newY));
				}
			}

			return squares;
		}

		/// <summary>
		/// The map shows from now on what is seen when a unit of the human player gets to x, y: the squares of the view to draw
		/// again for it (each once), which the caller does
		/// </summary>
		public List<GPoint> SeeFrom(int x, int y)
		{
			bool[,] before = this.sight;
			UpdateSight(false);
			List<GPoint> squares = ExploredAround(x, y);
			squares.RemoveAll(square => !IsInView(square));

			foreach (GPoint square in LightChanges(before))
			{
				if (!squares.Contains(square))
					squares.Add(square);
			}

			return squares;
		}

		private bool IsInView(GPoint square) => AdjustXPosition(square.X - this.parent.Var_d4cc_MapViewX) < OpenCiv1Game.MapViewWidth &&
			square.Y >= this.parent.Var_d75e_MapViewY && square.Y < this.parent.Var_d75e_MapViewY + 12;


		/// <summary>
		/// Marks what is seen from a square: the 8 squares around it, and with far also the ring beyond (its water only with waterOnly)
		/// </summary>
		private void See(bool[,] seen, GPoint position, bool far, bool waterOnly)
		{
			for (int i = 0; i < (far ? 25 : 9); i++)
			{
				int x = AdjustXPosition(position.X + this.parent.MoveDirections[i].X);
				int y = position.Y + this.parent.MoveDirections[i].Y;

				if (ValidateMapCoordinates(x, y) && (i < 9 || !waterOnly || GetTerrainType(x, y) == TerrainTypeEnum.Water))
					seen[x, y] = true;
			}
		}

		/// <summary>
		/// Which of the 8 squares around x, y the human player has not explored, a bit each from north clockwise
		/// (off the top or bottom of the map counts as unexplored, as for the original's edges)
		/// </summary>
		private int UnexploredAround(int x, int y)
		{
			int unexplored = 0;
			int[] dx = { 0, 1, 1, 1, 0, -1, -1, -1 }, dy = { -1, -1, 0, 1, 1, 1, 0, -1 };

			for (int i = 0; i < 8; i++)
			{
				int ny = y + dy[i];

				if (ny < 0 || ny >= 50 ||
					(this.parent.GameData.MapVisibility[AdjustXPosition(x + dx[i]), ny] & (0x1 << this.parent.GameData.HumanPlayerID)) == 0)
				{
					unexplored |= 1 << i;
				}
			}

			return unexplored;
		}

		/// <summary>
		/// The improvements the map shows on a square (as drawn by F0_2aea_03ba): roads, railroads, irrigation, mines and cities
		/// </summary>
		public TerrainImprovementFlagsEnum ShownImprovements(int x, int y)
		{
			x = AdjustXPosition(x);

			if (y < 0 || y >= 50)
				return TerrainImprovementFlagsEnum.None;

			TerrainImprovementFlagsEnum improvements = this.parent.GlobalPreferences.Debug.DebugMode ?
				F0_2aea_1585_GetVisibleTerrainImprovements(x, y) : F0_2aea_15c1_GetTerrainImprovements(x, y);

			if (this.parent.Var_dcfc != 0)
				improvements &= ~(TerrainImprovementFlagsEnum.Irrigation | TerrainImprovementFlagsEnum.Mines);

			if (improvements.HasFlag(TerrainImprovementFlagsEnum.City))
				improvements &= ~TerrainImprovementFlagsEnum.Irrigation;

			return improvements & (TerrainImprovementFlagsEnum.City | TerrainImprovementFlagsEnum.Irrigation | TerrainImprovementFlagsEnum.Mines |
				TerrainImprovementFlagsEnum.Road | TerrainImprovementFlagsEnum.RailRoad);
		}

		/// <summary>True while a city's screen draws the land around the city, where the map's banners don't belong</summary>
		public bool HidesBanners { get; set; }

		// how far the banners of cities close together are moved so they don't cover each other, by the city's square
		private readonly Dictionary<GPoint, GPoint> bannerShifts = new();

		/// <summary>
		/// The size and name on a city's banner, with their widths, trimming the name if it is wider than the map
		/// </summary>
		private (string Size, string Name, int SizeWidth, int NameWidth) BannerText(int cityID)
		{
			City city = this.parent.GameData.Cities[cityID];
			bool known = city.PlayerID == this.parent.GameData.HumanPlayerID || this.parent.GlobalPreferences.Debug.DebugMode;
			string size = $"{(known ? city.ActualSize : city.VisibleSize)}";
			string name = this.parent.Actions.F0_2459_08c6_GetCityName(cityID);
			int sizeWidth = this.parent.DrawTools.GetStringWidth(size) + 4;
			int nameWidth = this.parent.DrawTools.GetStringWidth(name) + 5;

			if (sizeWidth + nameWidth > OpenCiv1Game.ScreenWidth - 80)
			{
				name = this.parent.LanguageTools.F0_2f4d_04f7_TrimStringToWidth(name, OpenCiv1Game.ScreenWidth - 80 - sizeWidth - 5);
				nameWidth = this.parent.DrawTools.GetStringWidth(name) + 5;
			}

			return (size, name, sizeWidth, nameWidth);
		}

		/// <summary>
		/// The left side of a banner in the high resolution layer: under the middle of its city, moved by shift, but always on the map
		/// </summary>
		private static int BannerLeft(CityInfo cityInfo, int width, int shift)
		{
			return Math.Clamp(((cityInfo.ScreenPos.X + 8) * GBitmap.HiResScale) - (width / 2) + shift, 80 * GBitmap.HiResScale,
				(OpenCiv1Game.ScreenWidth * GBitmap.HiResScale) - width);
		}

		/// <summary>
		/// Moves the banners of cities close together in a row apart, by half a square at most; a banner that still
		/// covers the one before it goes a line lower
		/// </summary>
		private void PlaceBanners()
		{
			const int gap = 4;
			int scale = GBitmap.HiResScale / 2;
			int limit = 8 * GBitmap.HiResScale;

			this.bannerShifts.Clear();

			foreach (IGrouping<int, CityInfo> row in this.VisibleCities.GroupBy(city => city.ScreenPos.Y))
			{
				CityInfo[] cities = row.OrderBy(city => city.ScreenPos.X).ToArray();
				int[] widths = cities.Select(city => BannerText(city.CityID)).Select(text => (text.SizeWidth + text.NameWidth) * scale).ToArray();
				int[] shifts = new int[cities.Length];

				// each pass parts the neighbours that overlap, which may push one of them onto the next
				for (int pass = 0; pass < 8; pass++)
				{
					for (int i = 1; i < cities.Length; i++)
					{
						int overlap = BannerLeft(cities[i - 1], widths[i - 1], shifts[i - 1]) + widths[i - 1] + gap - BannerLeft(cities[i], widths[i], shifts[i]);

						if (overlap > 0)
						{
							shifts[i - 1] = Math.Max(shifts[i - 1] - ((overlap + 1) / 2), -limit);
							shifts[i] = Math.Min(shifts[i] + ((overlap + 1) / 2), limit);
						}
					}
				}

				bool lower = false;

				for (int i = 0; i < cities.Length; i++)
				{
					lower = i > 0 && !lower && BannerLeft(cities[i - 1], widths[i - 1], shifts[i - 1]) + widths[i - 1] > BannerLeft(cities[i], widths[i], shifts[i]);
					this.bannerShifts[this.parent.GameData.Cities[cities[i].CityID].Position] = new GPoint(shifts[i], lower ? 11 * scale : 0);
				}
			}
		}

		/// <summary>
		/// The new map's city banner, under the city: its size on the owner's dark colour, then its name on the owner's colour,
		/// framed in white while units are in the city (the original's black frame round the box)
		/// </summary>
		private void DrawCityBanner(CityInfo cityInfo)
		{
			City city = this.parent.GameData.Cities[cityInfo.CityID];
			(string size, string name, int sizeWidth, int nameWidth) = BannerText(cityInfo.CityID);
			int width = sizeWidth + nameWidth;
			bool defended = F0_2aea_1458_GetCellActiveUnitID(city.Position.X, city.Position.Y) != -1 || city.FirstFortifiedCityUnits[0] != -1;
			int left;
			int top;
			int right;
			int bottom;

			if (this.Renderer != null)
			{
				// on the painted map, at half size in the high resolution layer, along the bottom of the city's square
				// (so it hides less of the land around)
				GBitmap screen = this.parent.Graphics.Screens.GetValueByKey(this.parent.Var_aa_Screen0_Rectangle.ScreenID);
				int scale = GBitmap.HiResScale / 2;
				int hiWidth = width * scale;
				GPoint shift = this.bannerShifts.GetValueOrDefault(city.Position);
				int hiLeft = BannerLeft(cityInfo, hiWidth, shift.X);
				int hiTop = ((cityInfo.ScreenPos.Y + 16) * GBitmap.HiResScale) - (11 * scale) + shift.Y;

				screen.DrawHiResOver(hiLeft, hiTop, hiWidth, 11 * scale, BannerPixels(size, name, sizeWidth, nameWidth, defended, city.PlayerID, scale));

				left = hiLeft / GBitmap.HiResScale;
				top = hiTop / GBitmap.HiResScale;
				right = (hiLeft + hiWidth - 1) / GBitmap.HiResScale;
				bottom = (hiTop + (11 * scale) - 1) / GBitmap.HiResScale;
			}
			else
			{
				left = Math.Clamp(cityInfo.ScreenPos.X + 8 - (width / 2), 80, OpenCiv1Game.ScreenWidth - width);
				top = cityInfo.ScreenPos.Y + 15;
				right = left + width - 1;
				bottom = top + 10;

				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, left, top, width, 11, (ushort)(defended ? 15 : 0));
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, left + 1, top + 1, sizeWidth - 1, 9, this.parent.Array_1956[city.PlayerID]);
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, left + sizeWidth, top + 1, nameWidth - 1, 9, this.parent.Array_1946_PlayerColours[city.PlayerID]);
				this.parent.DrawTools.DrawStringToScreen0(size, left + 3, top + 2, 15);
				this.parent.DrawTools.DrawStringToScreen0(name, left + sizeWidth + 2, top + 2, BannerTextColour(city.PlayerID));
			}

			// the squares the banner covers besides the city's own (to draw again if the city goes)
			List<GPoint> covered = new();

			for (int screenY = ((top - 8) / 16) * 16 + 8; screenY <= bottom; screenY += 16)
			{
				for (int screenX = ((left - 80) / 16) * 16 + 80; screenX <= right; screenX += 16)
				{
					GPoint square = new GPoint(AdjustXPosition(((screenX - 80) / 16) + this.parent.Var_d4cc_MapViewX), ((screenY - 8) / 16) + this.parent.Var_d75e_MapViewY);

					if (square != city.Position && screenY < 200 && square.Y < 50)
						covered.Add(square);
				}
			}

			this.bannerSquares[city.Position] = covered;
		}

		/// <summary>
		/// The banner's pixels for the high resolution layer, each font pixel scale x scale: the frame (white while
		/// units are in the city), the size on the owner's dark colour, the name on the owner's colour
		/// </summary>
		private uint[] BannerPixels(string size, string name, int sizeWidth, int nameWidth, bool defended, int playerID, int scale)
		{
			int width = sizeWidth + nameWidth;
			byte[] cells = new byte[width * 11];

			for (int j = 0; j < 11; j++)
			{
				for (int i = 0; i < width; i++)
				{
					bool frame = i == 0 || j == 0 || i == width - 1 || j == 10;
					cells[(j * width) + i] = frame ? (byte)(defended ? 15 : 0) :
						(byte)((i < sizeWidth) ? this.parent.Array_1956[playerID] : this.parent.Array_1946_PlayerColours[playerID]);
				}
			}

			GFont font = this.parent.Graphics.GetFont(this.parent.Var_aa_Screen0_Rectangle.FontID);
			PutText(cells, width, font, size, 3, 2, 15);
			PutText(cells, width, font, name, sizeWidth + 2, 2, BannerTextColour(playerID));

			uint[] pixels = new uint[width * scale * 11 * scale];

			for (int j = 0; j < 11 * scale; j++)
			{
				for (int i = 0; i < width * scale; i++)
				{
					pixels[(j * width * scale) + i] = BannerColour(cells[((j / scale) * width) + (i / scale)]);
				}
			}

			return pixels;
		}

		/// <summary>
		/// The colour of a city's name on its owner's colour: black, or white on the dark colours of a big game
		/// </summary>
		private byte BannerTextColour(int playerID)
		{
			Avalonia.Media.Color colour = PlayerPalette.GetColour(this.parent.Array_1946_PlayerColours[playerID]);

			return (byte)((this.parent.GameData.IsBigGame && ((colour.R * 3) + (colour.G * 6) + colour.B) / 10 < 110) ? 15 : 0);
		}

		/// <summary>
		/// A colour of the banner, from the game's own palette (not the screen's, which may be another picture's for a
		/// moment, as the newspaper's when the map is drawn again behind it: the banner would then be drawn black)
		/// </summary>
		private static uint BannerColour(byte index)
		{
			Avalonia.Media.Color color = PlayerPalette.GetColour(index);

			return 0xff000000 | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
		}

		private static void PutText(byte[] cells, int width, GFont font, string text, int x, int y, byte colour)
		{
			for (int c = 0; c < text.Length; c++)
			{
				GFontChar ch = font.Characters.ContainsKey(text[c]) ? font.Characters.GetValueByKey(text[c]) : font.Characters.GetValueByKey('?');

				for (int j = 0; j < ch.Height && y + j < 11; j++)
				{
					for (int i = 0; i < ch.Bitmap[j].Length; i++)
					{
						if (ch.Bitmap[j][i] != 0 && x + i < width - 1)
							cells[((y + j) * width) + x + i] = colour;
					}
				}

				x += ch.Width + font.CharacterWidthSpacing;
			}
		}

		// the squares each city banner on the screen covers, by the city's square
		private readonly Dictionary<GPoint, List<GPoint>> bannerSquares = new();

		/// <summary>
		/// What the roads of the new map are made of, by what the human player knows: 0 dirt tracks, 1 laid stones (Engineering),
		/// 2 asphalt (Automobile)
		/// </summary>
		public int RoadAge()
		{
			int human = this.parent.GameData.HumanPlayerID;

			return this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(human, TechnologyAdvanceEnum.Automobile) ? 2 :
				this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(human, TechnologyAdvanceEnum.Engineering) ? 1 : 0;
		}

		/// <summary>
		/// How the new map draws the city on a square, as the original's map shows it: 0 for no city, otherwise
		/// 1 + walls + 2 x size (1 - 3, 4 - 7, 8 - 12, 13 and more) + 16 once its owner has Invention, or 8 once Industrialization
		/// </summary>
		public int CityLook(int x, int y)
		{
			x = AdjustXPosition(x);

			if (y < 0 || y >= 50 || !ShownImprovements(x, y).HasFlag(TerrainImprovementFlagsEnum.City) || this.parent.Var_dcfc != 0)
				return 0;

			int cityID = GetCityByLocation(x, y);

			if (cityID == -1)
				return 0;

			City city = this.parent.GameData.Cities[cityID];
			bool known = city.PlayerID == this.parent.GameData.HumanPlayerID || this.parent.GlobalPreferences.Debug.DebugMode;

			if (!known && city.VisibleSize <= 0)
				return 0;

			int size = known ? city.ActualSize : city.VisibleSize;
			int sizeClass = (size >= 13) ? 3 : (size >= 8) ? 2 : (size >= 4) ? 1 : 0;
			bool modern = this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(city.PlayerID, TechnologyAdvanceEnum.Industrialization);

			bool medieval = this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(city.PlayerID, TechnologyAdvanceEnum.Invention);

			return 1 + (city.HasImprovement(ImprovementEnum.CityWalls) ? 1 : 0) + (sizeClass * 2) + (modern ? 8 : medieval ? 16 : 0);
		}

		/// <summary>
		/// Which of the four neighbours of a land square have the same terrain (picks the terrain sheet's variant)
		/// </summary>
		private int SameTerrainMask(int x, int y, TerrainTypeEnum terrainType)
		{
			int mask = 0;

			for (int i = 1; i < 9; i += 2)
			{
				mask >>= 1;

				GPoint direction = this.parent.MoveDirections[i];

				if (GetTerrainType(this.parent.MapManagement.AdjustXPosition(x + direction.X), y + direction.Y) == terrainType &&
					ValidateMapCoordinates(0, y + direction.Y))
				{
					mask |= 0x8;
				}
			}

			return mask;
		}

		public MapManagement(OpenCiv1Game parent)
		{
			this.parent = parent;
			this.gameData = parent.GameData;
			this.gameData.Map.Visible = false;
		}

		#region Map management functions

		/// <summary>
		/// Creates a new map with preloaded Earth landscape
		/// </summary>
		public void LoadEarthMap()
		{
			GBitmap? earthMap = GBitmap.FromPICFile(OpenCiv1Game.ResourcePath + "MAP.PIC", true);

			if (earthMap == null)
			{
				throw new Exception("Can't find Earth 'MAP.PIC' image file");
			}
			else
			{
				bool visible = this.gameData.Map.Visible;

				this.gameData.Map = new GBitmap(320, 200);
				this.gameData.Map.Visible = visible;
				this.gameData.Map.DrawBitmap(0, 0, earthMap, false);

				// Add this Map to a screen collection so we can inspect it later
				//this.gameData.Map.Visible = true;
				if (this.parent.Graphics.Screens.ContainsKey(3))
				{
					this.parent.Graphics.Screens.RemoveByKey(3);
				}

				this.parent.Graphics.Screens.Add(3, this.gameData.Map);
			}
		}

		/// <summary>
		/// Creates a new empty map that needs to be populated
		/// </summary>
		public void CreateNewEmptyMap()
		{
			bool visible = this.gameData.Map.Visible;

			this.gameData.Map = new GBitmap(320, 200);
			this.gameData.Map.Visible = visible;
			this.gameData.Map.FillRectangle(new GRectangle(0, 0, 80, 50), 1, PixelWriteModeEnum.Normal);

			// Add this Map screen to a screen collection so we can inspect it later
			//this.gameData.Map.Visible = true;
			if (this.parent.Graphics.Screens.ContainsKey(3))
			{
				this.parent.Graphics.Screens.RemoveByKey(3);
			}

			this.parent.Graphics.Screens.Add(3, this.gameData.Map);
		}
		#endregion

		#region Map drawing functions
		/// <summary>
		/// Center map according to given position
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="x"></param>
		/// <param name="y"></param>
		public void F0_1866_16a9_CenterMap(int playerID, int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F0_1866_16a9({playerID}, {x}, {y})");

			// function body
			bool flag = false;

			if (x < 16 && this.parent.Var_d4cc_MapViewX > 64)
			{
				x += 80;
			}

			if (x < this.parent.Var_d4cc_MapViewX + 2 || x > this.parent.Var_d4cc_MapViewX + 13 ||
				y < this.parent.Var_d75e_MapViewY + 2 || y > this.parent.Var_d75e_MapViewY + 9)
			{
				flag = true;
			}

			if (flag)
			{
				// Instruction address 0x1866:0x1719, size: 5
				this.parent.MapManagement.F0_2aea_0008_DrawVisibleMap(playerID, this.parent.MapManagement.AdjustXPosition(x - OpenCiv1Game.MapViewMiddle - 1), y - 6);
			}
		}

		/// <summary>
		/// Draws visible Map to screen
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="x"></param>
		/// <param name="y"></param>
		public void F0_2aea_0008_DrawVisibleMap(int playerID, int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_0008({playerID}, {x}, {y})");

			// function body
			this.parent.Var_1ae0 = 0;

			// nobody to draw it for
			if (this.parent.BotsOnly)
			{
				this.parent.Var_d4cc_MapViewX = this.parent.MapManagement.AdjustXPosition(x);
				this.parent.Var_d75e_MapViewY = this.parent.CommonTools.CheckValueRange(y, 0, 38);
				return;
			}

			DrawAtOnce(() => DrawWholeMap(playerID, x, y));
		}

		/// <summary>
		/// Draws many squares of the map so that the player sees them change together, not one after the other
		/// (nothing in it may wait for the player)
		/// </summary>
		public void DrawAtOnce(Action draw)
		{
			bool alreadyDrawing = this.parent.IsDrawingMap;

			lock (OpenCiv1Game.GraphicsLock)
			{
				this.parent.IsDrawingMap = true;
			}

			try
			{
				draw();
			}
			finally
			{
				lock (OpenCiv1Game.GraphicsLock)
				{
					this.parent.IsDrawingMap = alreadyDrawing;
				}
			}
		}

		// the unit of the human player that is about to move, and where to: what it will see is shown while it goes
		private Unit? movingUnit = null;
		private GPoint movingTo = OpenCiv1Game.InvalidPosition;

		/// <summary>
		/// A unit of the human player is about to move to x, y: from now on the map shows what is seen from there
		/// (EndMove once it is there)
		/// </summary>
		public void BeginMove(Unit unit, int x, int y)
		{
			this.movingUnit = unit;
			this.movingTo = new GPoint(x, y);
		}

		public void EndMove()
		{
			this.movingUnit = null;
		}

		/// <summary>
		/// Draws the land around a unit of the human player that moves here (or appeared) and what it sees now, all at once
		/// and in full (not roughly first)
		/// </summary>
		public void DrawSeenLand(int x, int y)
		{
			DrawAtOnce(() =>
			{
				if (this.Renderer != null)
					this.Renderer.InFull = true;

				try
				{
					UpdateSight(true);

					foreach (GPoint square in ExploredAround(x, y))
					{
						F0_2aea_11d4_DrawCellWithUnit(square.X, square.Y);
					}
				}
				finally
				{
					if (this.Renderer != null)
						this.Renderer.InFull = false;
				}
			});
		}

		private void DrawWholeMap(int playerID, int x, int y)
		{
			this.parent.Menus.F0_1238_0fea_DrawMainMenu();
			this.parent.GameEngine.F0_1238_107e_ReportHumanTaxAndPopulation();

			this.parent.Var_d4cc_MapViewX = this.parent.MapManagement.AdjustXPosition(x);
			this.parent.Var_d75e_MapViewY = this.parent.CommonTools.CheckValueRange(y, 0, 38);

			// the squares of the old view that wait for their finished pictures are drawn over now
			this.Renderer?.ForgetShown();

			// Another error, the code modified first parameter (playerID) to a
			// Visibility Mask and that conflicts with other code which expects playerID.
			int mapPlayerVisibilityMask = (0x1 << playerID);

			UpdateSight(false);
			this.VisibleCities.Clear();
			this.bannerSquares.Clear();
			this.parent.Graphics.Screens.GetValueByKey(this.parent.Var_aa_Screen0_Rectangle.ScreenID).ShowsMap = true;

			// Draw Visible Map on screen

			/*int cellDrawOrder = this.parent.GameRNG.Next(256);

			for (int i = 0; i < 256; i++)
			{
				int cellXPos = (cellDrawOrder & 0xf);
				int cellYPos = (cellDrawOrder & 0xf0) >> 4;

				if (cellXPos < 15 && cellYPos < 12)
				{
					if (this.parent.GlobalPreferences.Debug.DebugMode ||
						(this.parent.GameData.MapVisibility[this.parent.MapManagement.AdjustXPosition(this.parent.Var_d4cc_MapViewX + cellXPos),
							this.parent.Var_d75e_MapViewY + cellYPos] & mapPlayerVisibilityMask) != 0)
					{
						// Instruction address 0x2aea:0x0122, size: 3
						F0_2aea_11d4_DrawCellWithUnit(this.parent.MapManagement.AdjustXPosition(this.parent.Var_d4cc_MapViewX + cellXPos), this.parent.Var_d75e_MapViewY + cellYPos);
					}
					else
					{
						// Instruction address 0x2aea:0x0094, size: 5
						this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 80 + (cellXPos * 16), 8 + (cellYPos * 16), 16, 16, 0);
					}
				}

				cellDrawOrder = (5 * cellDrawOrder) + 1;

				// A bit of delay should be introduced in the future so that appearing map cells effect can be seen
				//this.oParent.Segment_1000.F0_1182_0134_WaitTimer(1);
				//Thread.Sleep(2);
			}//*/

			for (int i = 0; i < OpenCiv1Game.MapViewWidth; i++)
			{
				for (int j = 0; j < 12; j++)
				{
					int mapX = this.parent.MapManagement.AdjustXPosition(this.parent.Var_d4cc_MapViewX + i);
					int mapY = this.parent.Var_d75e_MapViewY + j;

					if (this.parent.GlobalPreferences.Debug.DebugMode || (this.parent.GameData.MapVisibility[mapX, mapY] & mapPlayerVisibilityMask) != 0)
					{
						// Instruction address 0x2aea:0x0122, size: 3
						F0_2aea_11d4_DrawCellWithUnit(mapX, mapY);
					}
					else
					{
						// Instruction address 0x2aea:0x0094, size: 5
						this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 80 + (i * 16), 8 + (j * 16), 16, 16, 0);
					}
				}
			}

			if (this.Renderer != null && this.Renderer.DrawsCities)
				PlaceBanners();

			// Draw city names
			for (int i = 0; i < this.VisibleCities.Count; i++)
			{
				CityInfo cityInfo = this.VisibleCities[i];

				if (cityInfo.ScreenPos.Y >= 184)
				{
					continue;
				}

				if (this.Renderer != null && this.Renderer.DrawsCities && CityLook(this.parent.GameData.Cities[cityInfo.CityID].Position.X,
					this.parent.GameData.Cities[cityInfo.CityID].Position.Y) != 0)
				{
					DrawCityBanner(cityInfo);
					continue;
				}

				// Instruction address 0x2aea:0x018d, size: 5
				this.parent.DrawTools.DrawStringWithShadow(
					this.parent.LanguageTools.F0_2f4d_04f7_TrimStringToWidth(this.parent.Actions.F0_2459_08c6_GetCityName(cityInfo.CityID), OpenCiv1Game.ScreenWidth + 7 - cityInfo.ScreenPos.X),
					this.parent.CommonTools.CheckValueRange(cityInfo.ScreenPos.X - 8, 80, 999), cityInfo.ScreenPos.Y + 16, 11);
			}

			int xMap = x - 32;
			int yMap = y - 19;
			int mapXSrc;
			int mapYSrc;
			int mapXDst;
			int mapYDst;
			int mapYOffset;

			// Instruction address 0x2aea:0x01b9, size: 5
			if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, TechnologyAdvanceEnum.Navigation))
			{
				yMap = 0;
			}

			if (xMap >= 0)
			{
				mapXSrc = xMap;
			}
			else
			{
				mapXSrc = xMap + 80;
			}

			mapXDst = 80;

			if (mapXSrc > 0)
			{
				mapXDst -= mapXSrc;
			}

			mapYSrc = (yMap >= 0) ? yMap : 0;
			mapYOffset = mapYSrc - yMap;
			mapYDst = 50 - mapYOffset;

			if (yMap > 0)
			{
				mapYDst -= yMap;
			}

			this.parent.Var_6ed6_MiniMapX = xMap;
			this.parent.Var_70ea_MiniMapY = yMap;

			// Draw Mini Map

			// Instruction address 0x2aea:0x0233, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 8, 80, 50, 0);

			if (this.parent.GlobalPreferences.Debug.DebugMode)
			{
				this.parent.Graphics.DrawBitmapToScreen(this.gameData.Map, mapXSrc, mapYSrc, mapXDst, mapYDst,
					this.parent.Var_aa_Screen0_Rectangle, 0, mapYOffset + 8);

				if (mapXDst < 80)
				{
					this.parent.Graphics.DrawBitmapToScreen(this.gameData.Map, 0, mapYSrc, 80 - mapXDst, mapYDst,
						this.parent.Var_aa_Screen0_Rectangle, mapXDst, mapYOffset + 8);
				}
			}
			else
			{
				// Instruction address 0x2aea:0x02af, size: 5
				this.parent.Graphics.DrawBitmapToScreen(this.gameData.Map, mapXSrc + 240, mapYSrc, mapXDst, mapYDst,
					this.parent.Var_aa_Screen0_Rectangle, 0, mapYOffset + 8);

				if (mapXDst < 80)
				{
					// Instruction address 0x2aea:0x02da, size: 5
					this.parent.Graphics.DrawBitmapToScreen(this.gameData.Map, 240, mapYSrc, 80 - mapXDst, mapYDst,
						this.parent.Var_aa_Screen0_Rectangle, mapXDst, mapYOffset + 8);
				}
			}

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				City city = this.parent.GameData.Cities[i];

				if (city.Status != CityStatusEnum.Invalid && (city.VisibleSize != 0 || city.PlayerID == this.parent.GameData.HumanPlayerID))
				{
					// Instruction address 0x2aea:0x031a, size: 5
					int cellXPos = this.parent.MapManagement.AdjustXPosition(city.Position.X - mapXSrc);
					int cellYPos = city.Position.Y - mapYSrc + mapYOffset;

					if (cellYPos >= 0 && cellYPos < 50)
					{
						// Instruction address 0x2aea:0x0355, size: 3
						this.parent.Graphics.F0_VGA_0550_SetPixel(this.parent.Var_aa_Screen0_Rectangle.ScreenID, cellXPos, cellYPos + 8,
							this.parent.PlayerMapColours[city.PlayerID]);
					}
				}
			}

			// Instruction address 0x2aea:0x037c, size: 5
			this.parent.DrawTools.DrawShadowRectangle(0, 8, 79, 49, 15, 8);

			// Instruction address 0x2aea:0x03a2, size: 5
			this.parent.DrawTools.DrawRectangle(x - xMap - 1, y - yMap + 7, OpenCiv1Game.MapViewWidth + 2, 10, 15);
		}

		/// <summary>
		/// Draws map cell with its terrain features, improvements, fog of war, Minor tribe hut and city if present
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public bool F0_2aea_03ba_DrawCell(int x, int y)
		{
			if (this.parent.BotsOnly)
				return false;

			// drawn whole before the browser copies the screen (see F0_2aea_11d4_DrawCellWithUnit)
			lock (OpenCiv1Game.GraphicsLock)
			{
				bool shown = DrawCellPieces(x, y);

				if (shown && LightOn(x, y) is float[] light)
				{
					this.parent.Graphics.Screens.GetValueByKey(this.parent.Var_aa_Screen0_Rectangle.ScreenID).DimHiResRegion(
						(AdjustXPosition(x - this.parent.Var_d4cc_MapViewX) * 16) + 80, ((y - this.parent.Var_d75e_MapViewY) * 16) + 8, 16, 16, light);
				}

				// a city banner over the square goes back on top (a unit leaving the square would otherwise cut into it)
				if (shown && this.bannerSquares.Count > 0 && !this.HidesBanners)
				{
					RedrawBannersOver(x, y);
				}

				return shown;
			}
		}

		private bool DrawCellPieces(int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_03ba({x}, {y})");

			// function body
			// Tile position in screen coordinates
			int scrX = this.parent.MapManagement.AdjustXPosition(x - this.parent.Var_d4cc_MapViewX) * 16 + 80;
			int scrY = (y - this.parent.Var_d75e_MapViewY) * 16 + 8;

			if (scrX < 80 || scrX >= OpenCiv1Game.ScreenWidth || scrY < 8 || scrY > 192)
			{
				// if cells screen coordinates are outside of actual screen

				return false;
			}
			else
			{
				// a city banner hangs over the squares below its city: when the city is gone, they are drawn again without it
				if (this.bannerSquares.Count > 0 && CityLook(x, y) == 0 && this.bannerSquares.Remove(new GPoint(x, y), out List<GPoint>? covered))
				{
					foreach (GPoint square in covered)
					{
						F0_2aea_11d4_DrawCellWithUnit(square.X, square.Y);
					}
				}

				TerrainTypeEnum terrainType = GetTerrainType(x, y);
				TerrainImprovementFlagsEnum terrainImprovements = F0_2aea_15c1_GetTerrainImprovements(x, y);

				if (this.parent.GlobalPreferences.Debug.DebugMode)
				{
					// Instruction address 0x2aea:0x04a3, size: 3
					terrainImprovements = F0_2aea_1585_GetVisibleTerrainImprovements(x, y);
				}
			
				if (terrainType == TerrainTypeEnum.Water)
				{
					// Draw ocean, coastal cells and river deltas
					int mask = 0;

					for (int i = 1; i < 9; i++)
					{
						mask >>= 1;

						GPoint direction = this.parent.MoveDirections[i];

						// Instruction address 0x2aea:0x0570, size: 3
						if (GetTerrainType(this.parent.MapManagement.AdjustXPosition(x + direction.X), y + direction.Y) != TerrainTypeEnum.Water &&
							ValidateMapCoordinates(0, y + direction.Y))
						{
							mask |= 0x80;
						}
					}

					int bitmapMask = (mask >> 6) & 0x3;
					bitmapMask += (mask << 2);

					for (int i = 0; i < 4; i++)
					{
						if (i < 2)
						{
							// Instruction address 0x2aea:0x05f4, size: 5
							this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX + ((i & 0x1) * 8), scrY,
								this.parent.Array_d294[(bitmapMask >> (i * 2)) & 0x7, i]);
						}
						else
						{
							// Instruction address 0x2aea:0x05f4, size: 5
							this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX - ((i & 0x1) * 8) + 8, scrY + 8,
								this.parent.Array_d294[(bitmapMask >> (i * 2)) & 0x7, i]);
						}
					}

					switch (mask)
					{
						case 0x1c:
							// Instruction address 0x2aea:0x0656, size: 5
							this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle, 224, 100, 16, 16, this.parent.Var_aa_Screen0_Rectangle, scrX, scrY);
							break;

						case 0xc1:
							// Instruction address 0x2aea:0x0680, size: 5
							this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle, 240, 100, 16, 16, this.parent.Var_aa_Screen0_Rectangle, scrX, scrY);
							break;

						case 0x7:
							// Instruction address 0x2aea:0x06a9, size: 5
							this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle, 256, 100, 16, 16, this.parent.Var_aa_Screen0_Rectangle, scrX, scrY);
							break;

						case 0x70:
							// Instruction address 0x2aea:0x06d2, size: 5
							this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle, 272, 100, 16, 16, this.parent.Var_aa_Screen0_Rectangle, scrX, scrY);
							break;

						case 0x8f:
							// Instruction address 0x2aea:0x06fc, size: 5
							this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle, 288, 100, 16, 16, this.parent.Var_aa_Screen0_Rectangle, scrX, scrY);
							break;

						case 0xf8:
							// Instruction address 0x2aea:0x0726, size: 5
							this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle, 304, 100, 16, 16, this.parent.Var_aa_Screen0_Rectangle, scrX, scrY);
							break;
					}

					// Draw river deltas on top of coastal cells
					for (int i = 1; i < 9; i += 2)
					{
						GPoint direction = this.parent.MoveDirections[i];

						// Instruction address 0x2aea:0x0752, size: 3
						if (GetTerrainType(this.parent.MapManagement.AdjustXPosition(x + direction.X), y + direction.Y) == TerrainTypeEnum.River)
						{
							// Instruction address 0x2aea:0x0777, size: 5
							this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_d2d4[(i - 1) / 2]);
						}
					}
				}

				if (terrainType != TerrainTypeEnum.Water)
				{
					// Draw grassland background for land cells
					// Instruction address 0x2aea:0x07cd, size: 5
					this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle, 256, 120, 16, 16, this.parent.Var_aa_Screen0_Rectangle, scrX, scrY);

					if (this.Renderer != null && terrainType != TerrainTypeEnum.River)
					{
						// with textures (painted below), the terrain goes down first, so irrigation, rivers and roads go over it
						this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY,
							this.parent.Array_b886[(int)terrainType, SameTerrainMask(x, y, terrainType)]);
					}
				}

				if (terrainImprovements.HasFlag(TerrainImprovementFlagsEnum.Irrigation) && terrainType != TerrainTypeEnum.Water &&
					this.parent.Var_dcfc == 0 && !terrainImprovements.HasFlag(TerrainImprovementFlagsEnum.City))
				{
					// Draw irrigation
					// Instruction address 0x2aea:0x07f8, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_d4ce[4]);
				}

				if (terrainType == TerrainTypeEnum.River)
				{
					// Draw rivers
					int mask = 0;

					for (int i = 1; i < 9; i += 2)
					{
						mask >>= 1;

						GPoint direction = this.parent.MoveDirections[i];
						TerrainTypeEnum terrainType1 = GetTerrainType(this.parent.MapManagement.AdjustXPosition(x + direction.X), y + direction.Y);

						if (terrainType1 == TerrainTypeEnum.Water || terrainType1 == TerrainTypeEnum.River)
						{
							mask |= 0x8;
						}
					}

					if (this.AlternateRiverPieces)
					{
						// The two rows of replacement river pieces bend to opposite sides, so alternating them by position
						// turns a long river into one smooth meander instead of the same curve repeated on every square
						// (a river square without water or river next to it has no piece in either row: nothing is drawn)
						if (((x + y) & 1) != 0 && mask != 0)
						{
							mask += 0x10;
						}
					}
					else if (this.F0_2aea_1585_GetVisibleTerrainImprovements(x, y).HasFlag(TerrainImprovementFlagsEnum.Flag80))
					{
						mask += 0x10;
					}

					// only with water or river next to it: the 16th piece of each row does not exist
					if ((mask & 0xf) != 0)
					{
						// Instruction address 0x2aea:0x0885, size: 5
						this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_6e00[mask - 1]);
					}
				}

				if (terrainType != TerrainTypeEnum.Water && terrainType != TerrainTypeEnum.River)
				{
					// Blend seas between cells with the same terrain types (with textures it is already drawn)
					if (this.Renderer == null)
					{
						// Instruction address 0x2aea:0x091e, size: 5
						this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY,
							this.parent.Array_b886[(int)terrainType, SameTerrainMask(x, y, terrainType)]);
					}

					if (terrainType == TerrainTypeEnum.Grassland && (((7 * x) + (11 * y)) & 0x2) == 0)
					{
						// Draw grassland tiles with production bonus
						// Instruction address 0x2aea:0x0996, size: 5
						this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX + 4, scrY + 4, this.parent.Var_b880);
					}
				}

				if (terrainImprovements.HasFlag(TerrainImprovementFlagsEnum.Pollution))
				{
					// Draw pollution

					// Instruction address 0x2aea:0x09bc, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_d4ce[6]);
				}

				if (terrainImprovements.HasFlag(TerrainImprovementFlagsEnum.Road))
				{
					// Draw roads and railroads
					int roadIcon = (terrainImprovements.HasFlag(TerrainImprovementFlagsEnum.RailRoad)) ? 0 : 6;

					for (int i = 1; i < 9; i++)
					{
						GPoint direction = this.parent.MoveDirections[i];

						// Instruction address 0x2aea:0x0a9a, size: 3
						TerrainImprovementFlagsEnum terrainImprovements1 =
							F0_2aea_15c1_GetTerrainImprovements(this.parent.MapManagement.AdjustXPosition(x + direction.X), y + direction.Y);

						if (terrainImprovements1.HasFlag(TerrainImprovementFlagsEnum.Road))
						{
							roadIcon = -1;

							TerrainImprovementFlagsEnum railRoadOrCity = TerrainImprovementFlagsEnum.RailRoad | TerrainImprovementFlagsEnum.City;

							if ((terrainImprovements & railRoadOrCity) == 0 || (terrainImprovements1 & railRoadOrCity) == 0)
							{
								// Instruction address 0x2aea:0x0a73, size: 5
								this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_b27a[i - 1]);
							}
							else
							{
								// Instruction address 0x2aea:0x0a73, size: 5
								this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_b29a[i - 1]);
							}
						}
					}

					if (roadIcon != -1)
					{
						// Draw single cell road or railroad

						// Instruction address 0x2aea:0x0ae0, size: 5
						this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, scrX + 7, scrY + 7, 2, 2, (ushort)roadIcon);
					}
				}

				if (terrainImprovements.HasFlag(TerrainImprovementFlagsEnum.Mines) && this.parent.Var_dcfc == 0)
				{
					// Draw mines

					// Instruction address 0x2aea:0x0aff, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_d4ce[5]);
				}

				if (this.Renderer != null)
				{
					// with textures, the whole square (terrain, coast, rivers, irrigation, roads and mines) is painted at once,
					// replacing the high resolution pictures of the pieces drawn above; pollution and the grassland shield go back on top
					DrawRenderedSquare(x, y, scrX, scrY);

					// (the shield never covers a city's buildings, and stands in the corner of a field or beside a road)
					if (terrainType == TerrainTypeEnum.Grassland && (((7 * x) + (11 * y)) & 0x2) == 0 && !(this.Renderer.DrawsCities && CityLook(x, y) != 0))
					{
						bool worked = (terrainImprovements & (TerrainImprovementFlagsEnum.Irrigation | TerrainImprovementFlagsEnum.Road |
							TerrainImprovementFlagsEnum.RailRoad)) != TerrainImprovementFlagsEnum.None;
						int offset = worked ? 9 : 4;

						this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX + offset, scrY + offset, this.parent.Var_b880);
					}

					if (terrainImprovements.HasFlag(TerrainImprovementFlagsEnum.Pollution))
					{
						this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_d4ce[6]);
					}
				}

				// Instruction address 0x2aea:0x0b11, size: 3
				if (F0_2aea_1836_CellHasSpecialResource(x, y) && !(this.Renderer?.DrawsTreasure((int)terrainType) ?? false))
				{
					// Draw special resources

					// Instruction address 0x2aea:0x0b28, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_d4ce[(int)terrainType + 16]);
				}

				// Instruction address 0x2aea:0x0b3a, size: 3
				if (F0_2aea_1894_CellHasMinorTribeHut(x, y, terrainType) && !(this.Renderer?.DrawsHuts ?? false))
				{
					// Draw Minot tribe hut

					// Instruction address 0x2aea:0x0b4e, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_d4ce[31]);
				}

				if (terrainImprovements.HasFlag(TerrainImprovementFlagsEnum.Fortress))
				{
					// Draw fortresses

					// Instruction address 0x2aea:0x0b66, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_d4ce[30]);
				}

				// with textures the square fades into the unexplored land instead, and what lies on it (coal, a hut) with it
				if (!this.parent.GlobalPreferences.Debug.DebugMode && this.Renderer != null)
				{
					this.parent.Graphics.Screens.GetValueByKey(this.parent.Var_aa_Screen0_Rectangle.ScreenID).FadeHiResSquare(scrX, scrY, UnexploredAround(x, y));
				}
				else if (!this.parent.GlobalPreferences.Debug.DebugMode)
				{
					// Draw fog of war borders

					for (int i = 1; i < 9; i += 2)
					{
						GPoint direction = this.parent.MoveDirections[i];

						// Instruction address 0x2aea:0x0b87, size: 5
						int yTemp = y + direction.Y;
						int visibilityMask = (yTemp >= 0 && yTemp < 50) ?
							this.parent.GameData.MapVisibility[this.parent.MapManagement.AdjustXPosition(x + direction.X), yTemp] : 0;

						if ((visibilityMask & (0x1 << this.parent.GameData.HumanPlayerID)) == 0)
						{
							// Instruction address 0x2aea:0x0bce, size: 5
							this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX, scrY, this.parent.Array_7eec[(i - 1) / 2]);
						}
					}
				}

				if (terrainImprovements.HasFlag(TerrainImprovementFlagsEnum.City) && this.parent.Var_dcfc == 0)
				{
					// Draw city

					// Instruction address 0x2aea:0x0c09, size: 5
					int cityID = this.parent.MapManagement.GetCityByLocation(x, y);

					if (cityID != -1)
					{
						// Draw city white borders at the left and bottom sides
						City city = this.parent.GameData.Cities[cityID];

						if (this.Renderer != null && this.Renderer.DrawsCities && CityLook(x, y) != 0)
						{
							// the new map draws the city's buildings, and a banner with its size and name (see DrawCityBanner);
							// only a city in disorder still shows the original's sign
							if ((city.Status & CityStatusEnum.CivilDisorder) != CityStatusEnum.None)
							{
								this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX + 5, scrY + 2, this.parent.Array_6e96[4]);
							}

							this.VisibleCities.Add(new CityInfo(scrX, scrY, cityID));
						}
						else if (city.PlayerID == this.parent.GameData.HumanPlayerID || city.VisibleSize > 0 || this.parent.GlobalPreferences.Debug.DebugMode)
						{
							// Instruction address 0x2aea:0x0c4b, size: 5
							this.parent.DrawTools.DrawRectangle(scrX + 1, scrY + 1, 13, 13, 15);

							// Draw city dark borders at the top and right sides

							// Instruction address 0x2aea:0x0c7d, size: 5
							this.parent.DrawTools.DrawRectangle(scrX + 2, scrY + 1, 12, 12, this.parent.Array_1956[city.PlayerID]);

							// Draw city main color

							// Instruction address 0x2aea:0x0cac, size: 5
							this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, scrX + 2, scrY + 2, 12, 12,
								this.parent.Array_1946_PlayerColours[city.PlayerID]);

							// Draw city 'streets'

							// Instruction address 0x2aea:0x0cba, size: 5
							this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX + 1, scrY + 1, this.parent.Array_d4ce[28]);

							// Color city 'streets' according to player nation

							// Instruction address 0x2aea:0x0ce5, size: 5
							this.parent.Graphics.F0_VGA_009a_ReplaceColor(this.parent.Var_aa_Screen0_Rectangle, scrX + 2, scrY + 2, 12, 12, 5,
								this.parent.Array_1956[city.PlayerID]);

							int citySize = (city.PlayerID == this.parent.GameData.HumanPlayerID || this.parent.GlobalPreferences.Debug.DebugMode) ?
									city.ActualSize : city.VisibleSize;

							if ((city.Status & CityStatusEnum.CivilDisorder) != CityStatusEnum.None)
							{
								// Draw city disorder

								// Instruction address 0x2aea:0x0d66, size: 5
								this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX + 5, scrY + 2, this.parent.Array_6e96[4]);
							}
							else
							{
								// Draw city size

								// Instruction address 0x2aea:0x0d8d, size: 5
								this.parent.DrawTools.DrawStringToScreen0($"{citySize}", ((citySize < 10) ? 6 : 3) + scrX, scrY + 5, 0);
							}

							// Instruction address 0x2aea:0x0d9c, size: 3
							if (F0_2aea_1458_GetCellActiveUnitID(x, y) != -1 || city.FirstFortifiedCityUnits[0] != -1)
							{
								// Draw city defenders

								// Instruction address 0x2aea:0x0dc2, size: 5
								this.parent.DrawTools.DrawRectangle(scrX, scrY, 15, 15, 0);
							}

							if (city.HasImprovement(ImprovementEnum.CityWalls))
							{
								// Draw city walls

								// Instruction address 0x2aea:0x0de7, size: 5
								this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, scrX + 1, scrY + 1, this.parent.Array_d4ce[29]);
							}

							this.VisibleCities.Add(new CityInfo(scrX, scrY, cityID));
						}
					}
				}
			}

			return true;
		}

		/// <summary>
		/// Draws unit(s) located on the currently visible map
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="unitID"></param>
		/// <returns>true if unit is drawn, otherwise false</returns>
		public bool F0_2aea_0e29_DrawUnit(int playerID, int unitID)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_0e29({playerID}, {unitID})");

			// function body
			// Instruction address 0x2aea:0x0ecd, size: 5
			Unit unit = this.parent.GameData.Players[playerID].Units[unitID];
			int x = this.parent.MapManagement.AdjustXPosition(unit.Position.X - this.parent.Var_d4cc_MapViewX) * 16 + 80;
			int y = (unit.Position.Y - this.parent.Var_d75e_MapViewY) * 16 + 8;

			if (x >= 80 && x < OpenCiv1Game.ScreenWidth && y >= 8 && y < 193)
			{
				if ((unit.Status & UnitStatusEnum.Sentry) == UnitStatusEnum.None || GetTerrainType(unit.Position.X, unit.Position.Y) != TerrainTypeEnum.Water ||
					this.parent.GameData.Units[(int)unit.UnitType].MovementType == UnitMovementTypeEnum.Water)
				{
					if (unit.NextUnitID != -1)
					{
						// There are multiple units stacked

						if (!DrawStackFlags(playerID, unitID, x, y))
						{
							this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, x + 1, y + 1,
								this.parent.Array_d4ce[64 + (playerID * 32) + (int)unit.UnitType]);
						}
					}

					// Instruction address 0x2aea:0x0fa0, size: 3
					F0_2aea_0fb3_DrawUnitWithStatus(playerID, unitID, x, y);

					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// With the painted units a stack is one unit with more flags behind its own: one more for two units, two more for
		/// three or more (the original draws the whole unit twice, which looks untidy with painted ones). False without them.
		/// </summary>
		private bool DrawStackFlags(int playerID, int unitID, int x, int y)
		{
			if (this.parent.BotsOnly || this.Renderer == null)
				return false;

			// every unit's picture has the same flag in the same place
			GBitmap picture = this.parent.Graphics.Bitmaps.GetValueByKey(this.parent.Array_d4ce[64 + (playerID * 32)]);

			if (!picture.HasHiRes)
				return false;

			Unit[] units = this.parent.GameData.Players[playerID].Units;
			int count = 1;

			for (int next = units[unitID].NextUnitID; next != -1 && next != unitID && count < 3; next = units[next].NextUnitID)
			{
				count++;
			}

			GBitmap screen = this.parent.Graphics.Screens.GetValueByKey(this.parent.Var_aa_Screen0_Rectangle.ScreenID);

			for (int i = count - 1; i > 0; i--)
			{
				// the flag at the top, and the rest of its pole
				screen.DrawBitmap(x + i, y + (i * 2), picture, new GRectangle(0, 0, 8, 4), true);
				screen.DrawBitmap(x + i, y + (i * 2) + 4, picture, new GRectangle(0, 4, 2, 3), true);
			}

			return true;
		}

		/// <summary>
		/// Draws unit and its statuses (Unit(s) in city production screen are drawn by other function)
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="unitID"></param>
		/// <param name="x"></param>
		/// <param name="y"></param>
		public void F0_2aea_0fb3_DrawUnitWithStatus(int playerID, int unitID, int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_0fb3({playerID}, {unitID}, {xPos}, {yPos})");

			// function body
			Unit unit = this.parent.GameData.Players[playerID].Units[unitID];

			// Instruction address 0x2aea:0x0fe2, size: 5
			this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, x, y,
				this.parent.Array_d4ce[64 + (playerID * 32) + (int)unit.UnitType]);

			// on the painted map round badges say what the unit is doing, not the original's letters
			bool badges = this.Renderer != null && !this.parent.BotsOnly;

			if ((unit.Status & UnitStatusEnum.Fortified) != UnitStatusEnum.None)
			{
				if (badges)
				{
					UnitBadge.DrawShield(this.parent, x, y);
				}
				else
				{
					// Instruction address 0x2aea:0x0ffb, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, x, y, this.parent.Array_d4ce[29]);
				}
			}
			else
			{
				if ((unit.Status & UnitStatusEnum.Fortifying) != UnitStatusEnum.None)
				{
					if (badges)
					{
						UnitBadge.DrawLetter(this.parent, x, y, 'F', false);
					}
					else
					{
						// Instruction address 0x2aea:0x103d, size: 5
						this.parent.DrawTools.DrawStringWithShadowToScreen0("F", x + 4, y + 7, (byte)((playerID == 1) ? 9 : 15));
					}
				}
			}

			if (!this.parent.BotsOnly && playerID == this.parent.GameData.HumanPlayerID && unit.GoToDestination.X != -1)
			{
				if (badges)
				{
					UnitBadge.DrawArrow(this.parent, x, y, GetDistanceOffset(unit.Position, unit.GoToDestination));
				}
				else
				{
					// Instruction address 0x2aea:0x1085, size: 5
					this.parent.DrawTools.DrawStringWithShadowToScreen0("G", x + 4, y + 7, (byte)((playerID == 1) ? 9 : 15));
				}
			}

			if ((unit.Status & (UnitStatusEnum.SettlerBuildRoadOrRail | UnitStatusEnum.SettlerBuildIrrigation | UnitStatusEnum.SettlerBuildMineOrForest)) != UnitStatusEnum.None && 
				this.parent.GameData.Units[(int)unit.UnitType].MovementType != UnitMovementTypeEnum.Air)
			{
				string status = "R";

				if ((unit.Status & UnitStatusEnum.SettlerBuildIrrigation) != UnitStatusEnum.None)
				{
					status = (unit.UnitType != UnitTypeEnum.Settler) ? "?" : "I";
				}

				if ((unit.Status & UnitStatusEnum.SettlerBuildMineOrForest) != UnitStatusEnum.None)
				{
					status = "M";

					if ((unit.Status & UnitStatusEnum.SettlerBuildIrrigation) != UnitStatusEnum.None)
					{
						status = "F";
					}

					if ((unit.Status & UnitStatusEnum.SettlerBuildRoadOrRail) != UnitStatusEnum.None)
					{
						status = "P";
					}
				}

				if (badges)
				{
					UnitBadge.DrawLetter(this.parent, x, y, status[0], true);
				}
				else
				{
					// Instruction address 0x2aea:0x1157, size: 5
					this.parent.DrawTools.DrawStringWithShadowToScreen0(status, x + 4, y + 7, (byte)((playerID == 1) ? 9 : 15));

					// Instruction address 0x2aea:0x1172, size: 5
					this.parent.DrawTools.DrawRectangle(x - 1, y - 1, 15, 15, 7);
				}
			}
		
			if ((unit.Status & UnitStatusEnum.Sentry) != UnitStatusEnum.None && badges)
			{
				// (the original turns the unit grey, which painted ones do not take on)
				UnitBadge.DrawSentry(this.parent, x, y);
			}
			else if ((unit.Status & UnitStatusEnum.Sentry) != UnitStatusEnum.None)
			{
				// Instruction address 0x2aea:0x11a8, size: 5
				this.parent.Graphics.F0_VGA_009a_ReplaceColor(this.parent.Var_aa_Screen0_Rectangle, x, y, 16, 16, 5, 7);

				// Instruction address 0x2aea:0x11c7, size: 5
				this.parent.Graphics.F0_VGA_009a_ReplaceColor(this.parent.Var_aa_Screen0_Rectangle, x, y, 16, 16, 8, 7);
			}
		}

		/// <summary>
		/// Draws map cell with a unit on it if it exists and is visible to the human player
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		public void F0_2aea_11d4_DrawCellWithUnit(int x, int y)
		{
			if (this.parent.BotsOnly)
				return;

			// the square is drawn in pieces (the low resolution picture first, then the painted one over it): the browser,
			// which copies the screen under GraphicsLock, must not show it half drawn (the old pictures flash)
			lock (OpenCiv1Game.GraphicsLock)
			{
				DrawCellWithUnitPieces(x, y);
			}
		}

		/// <summary>
		/// Makes the unexplored square x, y black again, at this place on the screen, where something was drawn on it
		/// </summary>
		public void DrawUnexploredSquare(int x, int y, GPoint screen)
		{
			lock (OpenCiv1Game.GraphicsLock)
			{
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, screen.X, screen.Y, 16, 16, 0);

				if (this.bannerSquares.Count > 0 && !this.HidesBanners)
				{
					RedrawBannersOver(x, y);
				}
			}
		}

		private void DrawCellWithUnitPieces(int x, int y)
		{
			// this.oCPU.Log.EnterBlock($"F0_2aea_11d4({x}, {y})");

			// function body
			// Instruction address 0x2aea:0x11e2, size: 3
			F0_2aea_03ba_DrawCell(x, y);

			if (this.parent.Var_dcfc == 0)
			{
				// Instruction address 0x2aea:0x11f6, size: 3
				int unitID = F0_2aea_1458_GetCellActiveUnitID(x, y);

				if (unitID != -1)
				{
					int playerID = F0_2aea_14e0_GetCellActiveUnitPlayerID(x, y);

					if (this.parent.GlobalPreferences.Debug.DebugMode || playerID == this.parent.GameData.HumanPlayerID ||
						(this.parent.GameData.Players[playerID].Units[unitID].VisibleByPlayer & (0x1 << this.parent.GameData.HumanPlayerID)) != 0)
					{
						// Instruction address 0x2aea:0x123e, size: 3
						if (!F0_2aea_1585_GetVisibleTerrainImprovements(x, y).HasFlag(TerrainImprovementFlagsEnum.City))
						{
							// Instruction address 0x2aea:0x1250, size: 3
							F0_2aea_125b_DrawWaterUnit((short)playerID, (short)unitID);
						}
					}
				}
			}

			// the square may hold or lie under a city banner, which it has just covered: the banner goes back on top
			if (this.bannerSquares.Count > 0 && !this.HidesBanners)
			{
				RedrawBannersOver(x, y);
			}
		}

		/// <summary>
		/// Draws again the banners of the cities on or above the square x, y
		/// </summary>
		private void RedrawBannersOver(int x, int y)
		{
			GPoint square = new GPoint(AdjustXPosition(x), y);
			List<GPoint> cities = new();

			foreach (KeyValuePair<GPoint, List<GPoint>> banner in this.bannerSquares)
			{
				if (banner.Key == square || banner.Value.Contains(square))
					cities.Add(banner.Key);
			}

			foreach (GPoint position in cities)
			{
				int cityID = GetCityByLocation(position.X, position.Y);
				int screenX = (AdjustXPosition(position.X - this.parent.Var_d4cc_MapViewX) * 16) + 80;
				int screenY = ((position.Y - this.parent.Var_d75e_MapViewY) * 16) + 8;

				if (cityID == -1 || CityLook(position.X, position.Y) == 0 || screenX < 80 || screenX >= OpenCiv1Game.ScreenWidth || screenY < 8 || screenY >= 184)
					continue;

				DrawCityBanner(new CityInfo(screenX, screenY, cityID));
			}
		}

		/// <summary>
		/// Draws stack of units or first found water carrier in unit stack on water terrain
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="unitID"></param>
		private void F0_2aea_125b_DrawWaterUnit(int playerID, int unitID)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_125b({playerID}, {unitID})");

			// function body
			// Instruction address 0x2aea:0x127f, size: 3
			Unit unit = this.parent.GameData.Players[playerID].Units[unitID];

			if (unit.NextUnitID != -1 && GetTerrainType(unit.Position.X, unit.Position.Y) == TerrainTypeEnum.Water &&
				this.parent.GameData.Units[(int)unit.UnitType].MovementType != UnitMovementTypeEnum.Water)
			{
				int currentUnitID = unitID;

				do
				{
					currentUnitID = this.parent.GameData.Players[playerID].Units[currentUnitID].NextUnitID;

					if (this.parent.GameData.Units[(int)this.parent.GameData.Players[playerID].Units[currentUnitID].UnitType].MovementType == UnitMovementTypeEnum.Water)
					{
						// Instruction address 0x2aea:0x12e2, size: 3
						F0_2aea_0e29_DrawUnit(playerID, currentUnitID);

						currentUnitID = -1;
					}
				}
				while (currentUnitID != -1 && currentUnitID != unitID);

				if (currentUnitID == unitID)
				{
					// Instruction address 0x2aea:0x131b, size: 3
					F0_2aea_0e29_DrawUnit(playerID, unitID);
				}
			}
			else
			{
				// Instruction address 0x2aea:0x131b, size: 3
				F0_2aea_0e29_DrawUnit(playerID, (short)this.parent.UnitManagement.F0_1866_1122_GetBestDefenseUnitInStack(playerID, unitID));
			}
		}
		#endregion

		#region Map functions
		/// <summary>
		/// Adjusts Map X position
		/// </summary>
		/// <param name="xPos">Map X position to adjust</param>
		/// <returns>Adjusted map X position</returns>
		public int AdjustXPosition(int xPos)
		{
			// function body
			while (xPos < 0)
			{
				xPos += 80;
			}

			while (xPos >= 80)
			{
				xPos -= 80;
			}

			return xPos;
		}

		/// <summary>
		/// Check if the given coordinates are within map bounds
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns>True if given coordinates are within map bounds</returns>
		public bool ValidateMapCoordinates(int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_1326_CheckMapBounds({xPos}, {yPos})");

			// function body
			x = AdjustXPosition(x);
			return x >= 0 && x < 80 && y >= 0 && y < 50;
		}

		/// <summary>
		/// Check if the given coordinates are within map bounds
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public bool ValidateMapCoordinates(GPoint pt)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_1326_CheckMapBounds({xPos}, {yPos})");

			// function body
			return ValidateMapCoordinates(pt.X, pt.Y);
		}

		/// <summary>
		/// Returns terrain type at specified map coordinates.
		/// Only basic terrain types are returned. Terrain addons presence should be checked separately using F0_2aea_1836().
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns>terrain ID</returns>
		public TerrainTypeEnum GetTerrainType(int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_134a_GetTerrainID({xPos}, {yPos})");
			// function body
			return this.parent.PixelValuesToTerrainTypes[this.gameData.Map.GetPixel(this.AdjustXPosition(x), y)];
		}

		/// <summary>
		/// Returns terrain type at specified map coordinates.
		/// Only basic terrain types are returned. Terrain addons presence should be checked separately using F0_2aea_1836().
		/// </summary>
		/// <param name="pt"></param>
		/// <returns>terrain ID</returns>
		public TerrainTypeEnum GetTerrainType(GPoint pt)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_134a_GetTerrainID({xPos}, {yPos})");
			// function body
			return this.parent.PixelValuesToTerrainTypes[this.gameData.Map.GetPixel(this.AdjustXPosition(pt.X), pt.Y)];
		}

		/// <summary>
		/// Returns terrain type at specified map coordinates.
		/// Only basic terrain types are returned. Terrain addons presence should be checked separately using F0_2aea_1836().
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns>terrain ID</returns>
		public void SetTerrainType(int x, int y, TerrainTypeEnum terrainType)
		{
			if (terrainType == TerrainTypeEnum.Invalid)
			{
				throw new Exception($"Trying to set invalid TerrainTypeEnum value at position {x}, {y}");
			}

			this.gameData.Map.SetPixel(this.AdjustXPosition(x), y, (byte)this.parent.TerrainTypeToPixelValues[(int)terrainType]);
		}

		/// <summary>
		/// The land's owner (0 to 7), or for land without an owner how good a city would be there (8 to 15).
		/// The players from 8 on have 24 to 30: see LandOwner.
		/// </summary>
		public int GetPlayerLandOwnership(int x, int y)
		{
			return this.gameData.Map.GetPixel(80 + this.AdjustXPosition(x), y);
		}

		/// <summary>
		/// The player that owns the land, from the value of GetPlayerLandOwnership, or -1 for land without an owner
		/// </summary>
		public static int LandOwner(int ownership) => (ownership < 8) ? ownership : (ownership < 16) ? -1 : ownership - 16;

		public void SetPlayerLandOwnership(int x, int y, int playerID)
		{
			this.gameData.Map.SetPixel(80 + this.AdjustXPosition(x), y, (byte)((playerID < 8) ? playerID : playerID + 16));
		}

		/// <summary>
		/// The land has no owner: how good a city would be there (8 to 15)
		/// </summary>
		public void SetLandRating(int x, int y, int rating)
		{
			this.gameData.Map.SetPixel(80 + this.AdjustXPosition(x), y, (byte)rating);
		}

		/// <summary>
		/// Gets the city owner
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns>ID of a player that owns the city</returns>
		public int F0_2aea_1369_GetCityOwner(int x, int y)
		{
			x = AdjustXPosition(x);

			// function body
			return GameData.UnpackPlayer(this.gameData.Map.GetPixel(x + 160, y));
		}

		/// <summary>
		/// Sets the city owner
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <param name="playerID"></param>
		public void F0_2aea_138c_SetCityOwner(int x, int y, int playerID)
		{
			x = AdjustXPosition(x);

			// function body
			// Instruction address 0x2aea:0x13a2, size: 5
			ushort oldValue = this.gameData.Map.GetPixel(x + 160, y);

			// Instruction address 0x2aea:0x13c0, size: 3
			this.gameData.Map.SetPixel(x + 160, y, (byte)((oldValue & 0x8) | GameData.PackPlayer(playerID)), 0);
		}

		/// <summary>
		/// Sets map cell owner player
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <param name="playerID"></param>
		/// <param name="unitID"></param>
		public void F0_2aea_13cb_SetCellPlayerID(int x, int y, int playerID, int unitID)
		{
			x = AdjustXPosition(x);

			//this.oCPU.Log.EnterBlock($"F0_2aea_13cb({playerID}, {unitID}, {xPos}, {yPos})");

			// function body
			// Instruction address 0x2aea:0x13d8, size: 3
			int activeUnitID = F0_2aea_1458_GetCellActiveUnitID(x, y);

			if (activeUnitID != -1)
			{
				// Instruction address 0x2aea:0x13ed, size: 5
				this.parent.AttackActions.F0_29f3_0b66_AddUnitToStack(playerID, unitID, activeUnitID);
			}
		
			// Instruction address 0x2aea:0x140b, size: 3
			this.gameData.Map.SetPixel(x + 160, y, (byte)(GameData.PackPlayer(playerID) | 0x8));
		}

		/// <summary>
		/// ?
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <param name="playerID"></param>
		/// <param name="unitID"></param>
		public void F0_2aea_1412_SetCellActivePlayerID(int x, int y, int playerID, int unitID)
		{
			x = AdjustXPosition(x);

			//this.CPU.Log.EnterBlock($"F0_2aea_1412({playerID}, {unitID}, {x}, {y})");

			// function body			
			if (this.parent.GameData.Players[playerID].Units[unitID].NextUnitID != -1)
			{
				// Instruction address 0x2aea:0x1433, size: 5
				this.parent.AttackActions.F0_29f3_0bc9_RemoveUnitFromStack(playerID, unitID);
			}
			else
			{
				// Instruction address 0x2aea:0x144f, size: 3
				this.gameData.Map.SetPixel(x + 160, y, (byte)GameData.PackPlayer(playerID));
			}
		}

		/// <summary>
		/// Gets the active unit on this map cell
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns>Unit ID if the unit is present, otherwise -1</returns>
		public int F0_2aea_1458_GetCellActiveUnitID(int x, int y)
		{
			x = AdjustXPosition(x);

			//this.oCPU.Log.EnterBlock($"F0_2aea_1458_GetCellActiveUnitID({x}, {y})");

			// function body
			// Instruction address 0x2aea:0x1466, size: 3
			int playerID = F0_2aea_14e0_GetCellActiveUnitPlayerID(x, y);

			if (playerID != -1)
			{
				for (int i = 0; i < 128; i++)
				{
					Unit unit = this.parent.GameData.Players[playerID].Units[i];

					if (unit.UnitType != UnitTypeEnum.None && unit.Position.X == x && unit.Position.Y == y)
					{
						return i;
					}
				}

				// Instruction address 0x2aea:0x14d3, size: 3
				this.gameData.Map.SetPixel(x + 160, y, 0);
			}

			return -1;
		}

		/// <summary>
		/// Gets the PlayerID of the active unit on this map cell
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns>Player ID of the active unit present, otherwise -1</returns>
		public int F0_2aea_14e0_GetCellActiveUnitPlayerID(int x, int y)
		{
			x = AdjustXPosition(x);

			// function body
			// Instruction address 0x2aea:0x14f4, size: 5
			int value = this.gameData.Map.GetPixel(x + 160, y);

			if ((value & 8) != 0)
			{
				value = GameData.UnpackPlayer(value);
			}
			else
			{
				value = -1;
			}

			return value;
		}

		/// <summary>
		/// ?
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		public void F0_2aea_1511_ActiveUnitSetFlag8(int x, int y)
		{
			// function body
			// Instruction address 0x2aea:0x1539, size: 3
			this.gameData.Map.SetPixel(x + 160, y, (byte)(this.gameData.Map.GetPixel(x + 160, y) | 0x8), 0);
		}

		/// <summary>
		/// Checks if this map cell has road improvement built
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public bool F0_2aea_1570_CheckIfCellHasRoad(int x, int y)
		{
			// function body
			// Instruction address 0x2aea:0x157a, size: 3
			return F0_2aea_1585_GetVisibleTerrainImprovements(x, y).HasFlag(TerrainImprovementFlagsEnum.Road);			
		}

		/// <summary>
		/// Checks whether map cell can be irrigated
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public bool CanIrrigateCell(int x, int y)
		{
			x = AdjustXPosition(x);

			// function body
			if (this.parent.MapManagement.GetTerrainType(x, y) != TerrainTypeEnum.River)
			{
				for (int Local_8 = 1; Local_8 < 9; Local_8 += 2)
				{
					GPoint direction = this.parent.MoveDirections[Local_8];
					int newX = x + direction.X;
					int newY = y + direction.Y;

					TerrainTypeEnum terrainType = this.parent.MapManagement.GetTerrainType(newX, newY);
					TerrainImprovementFlagsEnum terrainImprovements = this.parent.MapManagement.F0_2aea_1585_GetVisibleTerrainImprovements(newX, newY);

					if (((int)terrainImprovements & 0x1) == 0)
					{
						if (terrainType == TerrainTypeEnum.Water || terrainType == TerrainTypeEnum.River || ((int)terrainImprovements & 0x2) != 0)
						{
							return true;
						}
					}
				}

				return false;
			}

			return true;
		}

		/// <summary>
		/// Returns terrain improvements at specified map coordinates.
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns>Terrain improvements flags</returns>
		public TerrainImprovementFlagsEnum F0_2aea_1585_GetVisibleTerrainImprovements(int x, int y)
		{
			x = AdjustXPosition(x);

			// function body
			return (TerrainImprovementFlagsEnum)(this.gameData.Map.GetPixel(x, y + 100) |
				(this.gameData.Map.GetPixel(x, y + 150) << 4));
		}

		/// <summary>
		/// Gets visible (to the player) terrain improvements at specified map coordinates
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public TerrainImprovementFlagsEnum F0_2aea_15c1_GetTerrainImprovements(int x, int y)
		{
			x = AdjustXPosition(x);

			// function body			
			return (TerrainImprovementFlagsEnum)(this.gameData.Map.GetPixel(x + 80, y + 100) |
				(this.gameData.Map.GetPixel(x + 80, y + 150) << 4));
		}

		/// <summary>
		/// Updates the map cell status for human player
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		public void F0_2aea_1601_UpdateVisibleCellStatus(int x, int y)
		{
			x = AdjustXPosition(x);

			// function body			
			// Instruction address 0x2aea:0x1627, size: 3
			this.gameData.Map.SetPixel(x + 80, y + 100, (byte)this.gameData.Map.GetPixel(x, y + 100), 0);

			// Instruction address 0x2aea:0x1649, size: 3
			this.gameData.Map.SetPixel(x + 80, y + 150, (byte)this.gameData.Map.GetPixel(x, y + 150), 0);
		}

		/// <summary>
		/// Sets terrain improvements at specified map coordinates.
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <param name="improvements"></param>
		public void F0_2aea_1653_SetTerrainImprovements(int x, int y, TerrainImprovementFlagsEnum improvements)
		{
			x = AdjustXPosition(x);

			//this.oCPU.Log.EnterBlock($"F0_2aea_1653({improvements}, {xPos}, {yPos})");

			// function body
			if (improvements == TerrainImprovementFlagsEnum.None)
			{
				// Instruction address 0x2aea:0x16b7, size: 3
				this.gameData.Map.SetPixel(x, y + 100, 0);

				// Instruction address 0x2aea:0x16cf, size: 3
				this.gameData.Map.SetPixel(x, y + 150, 0);
			}
			else if (improvements >= TerrainImprovementFlagsEnum.RailRoad)
			{
				// Instruction address 0x2aea:0x1691, size: 5
				ushort current = this.gameData.Map.GetPixel(x, y + 150);

				// Instruction address 0x2aea:0x16cf, size: 3
				this.gameData.Map.SetPixel(x, y + 150, (byte)(((ushort)improvements >> 4) | current));
			}
			else
			{
				// Instruction address 0x2aea:0x1672, size: 5
				ushort current = this.gameData.Map.GetPixel(x, y + 100);

				// Instruction address 0x2aea:0x16cf, size: 3
				this.gameData.Map.SetPixel(x, y + 100, (byte)(current | (ushort)improvements));
			}

			if (this.parent.Var_6b90_CurrentPlayer == this.parent.GameData.HumanPlayerID)
			{
				// Instruction address 0x2aea:0x16e5, size: 3
				F0_2aea_1601_UpdateVisibleCellStatus(x, y);
			}		
		}

		/// <summary>
		/// ?
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <param name="improvements"></param>
		public void F0_2aea_16ee_ClearTerrainImprovements(int x, int y, TerrainImprovementFlagsEnum improvements)
		{
			x = AdjustXPosition(x);

			// function body
			if (((int)improvements & 0xf) != 0)
			{
				// Instruction address 0x2aea:0x171c, size: 3
				this.gameData.Map.SetPixel(x, y + 100, (byte)(((~(int)improvements) & this.gameData.Map.GetPixel(x, y + 100)) & 0xff), 0);
			}

			if ((((int)improvements & 0xf0) != 0))
			{
				// Instruction address 0x2aea:0x1751, size: 3
				this.gameData.Map.SetPixel(x, y + 150, (byte)(((~((int)improvements >> 4)) & this.gameData.Map.GetPixel(x, y + 150)) & 0xff), 0);
			}		
		}

		public void SetMiniMapCell(int x, int y, int value)
		{
			x = AdjustXPosition(x);

			this.gameData.Map.SetPixel(240 + x, y, (byte)value);
		}

		public int GetMiniMapCell(int x, int y)
		{
			x = AdjustXPosition(x);

			return this.gameData.Map.GetPixel(240 + x, y);
		}

		/// <summary>
		/// Finds the city at given coordinates. If the city doesn't exist print error
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public int F0_2aea_175a_FindCityHumanPlayer(int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_175a({x}, {y})");

			// function body
			// Instruction address 0x2aea:0x1768, size: 3
			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				City city = this.parent.GameData.Cities[i];

				if (city.Status != CityStatusEnum.Invalid && city.Position.X == x && city.Position.Y == y)
				{
					return i;
				}
			}

			// Instruction address 0x2aea:0x17bf, size: 5
			MessageBox.Show("Can't find the city at given coordinates", "Error", MessageBoxIcon.Error, MessageBoxButtons.OK);

			return -1;
		}

		/// <summary>
		/// True if the human player has explored the square (in debug mode all are shown)
		/// </summary>
		public bool IsExplored(int x, int y) => this.parent.GlobalPreferences.Debug.DebugMode ||
			(this.parent.GameData.MapVisibility[x, y] & (0x1 << this.parent.GameData.HumanPlayerID)) != 0;

		/// <summary>
		/// Checks if this map cell has special resource available at specified coordinates
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns>true if this cell has special resource</returns>
		public bool F0_2aea_1836_CellHasSpecialResource(int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_1836_CellHasSpecialResource({xPos}, {yPos})");
			// function body
			if (y > 1 && y < 48 && 
				(((x & 0x3) * 4) + (y & 0x3)) == ((((x / 4) * 13) + ((y / 4) * 11) + this.parent.GameData.RandomSeed) & 0xf))
			{
				return true;
			}

			return false;
		}

		/// <summary>
		/// Checks if this map cell has 'Minor Tribe Hut' available at specified coordinates
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <param name="terrainType"></param>
		public bool F0_2aea_1894_CellHasMinorTribeHut(int x, int y, TerrainTypeEnum terrainType)
		{
			x = AdjustXPosition(x);

			//this.oCPU.Log.EnterBlock($"F0_2aea_1894({terrainType}, {x}, {y})");
			// function body
			// When 'Minor Tribe Hut' is explored the (this.oParent.GameData.MapVisibility[x, y] & 0x1) != 0
			if (y > 1 && y < 48 && terrainType != TerrainTypeEnum.Water && 
				!F0_2aea_1585_GetVisibleTerrainImprovements(x, y).HasFlag(TerrainImprovementFlagsEnum.City) &&
				(this.parent.GameData.MapVisibility[x, y] & 0x1) == 0 &&
				(((x & 0x3) * 4) + (y & 0x3)) == ((((x / 4) * 13) + ((y / 4) * 11) + this.parent.GameData.RandomSeed + 8) & 0x1f))
			{
				return true;
			}

			return false;
		}

		/// <summary>
		/// Gets map cell group ID at selected coordinates
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public int F0_2aea_1942_GetGroupID(GPoint pt)
		{
			// Instruction address 0x2aea:0x1953, size: 5
			return F0_2aea_1942_GetGroupID(pt.X, pt.Y);
		}

		/// <summary>
		/// Gets map cell group ID at selected coordinates
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public int F0_2aea_1942_GetGroupID(int x, int y)
		{
			x = AdjustXPosition(x);

			// Instruction address 0x2aea:0x1953, size: 5
			return this.gameData.Map.GetPixel(x, y + 50);
		}

		/// <summary>
		/// Sets map cell group ID at selected coordinates
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public void SetGroupID(int x, int y, int groupID)
		{
			x = AdjustXPosition(x);

			this.gameData.Map.SetPixel(x, y + 50, (byte)groupID);
		}

		/// <summary>
		/// Gets the size of the Map group specified by coordinates
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public int F0_2aea_195d_GetMapGroupSize(int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F0_2aea_195d({x}, {y})");

			// function body
			// Instruction address 0x2aea:0x1967, size: 3
			if (GetTerrainType(x, y) != TerrainTypeEnum.Water)
			{
				// Land
				return this.parent.GameData.Continents[F0_2aea_1942_GetGroupID(x, y)].Size;
			}
			else
			{
				// Oceans
				return this.parent.GameData.Oceans[F0_2aea_1942_GetGroupID(x, y)].Size;
			}
		}

		public int GetBuildLocationScore(int x, int y)
		{
			x = AdjustXPosition(x);

			return this.gameData.Map.GetPixel(x + 80, y + 50);
		}

		public void SetBuildLocationScore(int x, int y, int score)
		{
			this.gameData.Map.SetPixel(80 + this.AdjustXPosition(x), y + 50, (byte)score);
		}

		public TerrainMapGroupTypeEnum GetGroupType(int x, int y)
		{
			switch (GetTerrainType(x, y))
			{
				case TerrainTypeEnum.Desert:
				case TerrainTypeEnum.Plains:
				case TerrainTypeEnum.Grassland:
				case TerrainTypeEnum.Forest:
				case TerrainTypeEnum.Hills:
				case TerrainTypeEnum.Mountains:
				case TerrainTypeEnum.Tundra:
				case TerrainTypeEnum.Arctic:
				case TerrainTypeEnum.Swamp:
				case TerrainTypeEnum.Jungle:
				case TerrainTypeEnum.River:
					return TerrainMapGroupTypeEnum.Land;

				case TerrainTypeEnum.Water:
					return TerrainMapGroupTypeEnum.Water;

				default:
					return TerrainMapGroupTypeEnum.Land;
			}
		}

		public TerrainMapGroupTypeEnum GetGroupType(GPoint pt)
		{
			switch (GetTerrainType(pt))
			{
				case TerrainTypeEnum.Desert:
				case TerrainTypeEnum.Plains:
				case TerrainTypeEnum.Grassland:
				case TerrainTypeEnum.Forest:
				case TerrainTypeEnum.Hills:
				case TerrainTypeEnum.Mountains:
				case TerrainTypeEnum.Tundra:
				case TerrainTypeEnum.Arctic:
				case TerrainTypeEnum.Swamp:
				case TerrainTypeEnum.Jungle:
				case TerrainTypeEnum.River:
					return TerrainMapGroupTypeEnum.Land;

				case TerrainTypeEnum.Water:
					return TerrainMapGroupTypeEnum.Water;

				default:
					return TerrainMapGroupTypeEnum.Land;
			}
		}

		/// <summary>
		/// The original game's map distance between two points: the longer side and half the shorter (rounded down).
		/// This is not the number of moves, see GetMoveCount.
		/// </summary>
		/// <param name="pt1">The position of the source point</param>
		/// <param name="x1">The position of the destination X coordinate</param>
		/// <param name="y1">The position of the destination Y coordinate</param>
		/// <returns>The distance</returns>
		public int GetDistance(GPoint pt1, int x1, int y1)
		{
			return GetDistance(pt1, new GPoint(x1, y1));
		}

		/// <summary>
		/// The original game's map distance between two points: the longer side and half the shorter (rounded down).
		/// This is not the number of moves, see GetMoveCount.
		/// </summary>
		/// <param name="x">The position of the start X coordinate</param>
		/// <param name="y">The position of the start Y coordinate</param>
		/// <param name="pt2">The position of the destination point</param>
		/// <returns>The distance</returns>
		public int GetDistance(int x, int y, GPoint pt2)
		{
			return GetDistance(new GPoint(x, y), pt2);
		}

		/// <summary>
		/// The original game's map distance between two points: the longer side and half the shorter (rounded down).
		/// This is not the number of moves, see GetMoveCount.
		/// </summary>
		/// <param name="x">The position of the start X coordinate</param>
		/// <param name="y">The position of the start Y coordinate</param>
		/// <param name="x1">The position of the destination X coordinate</param>
		/// <param name="y1">The position of the destination Y coordinate</param>
		/// <returns>The distance</returns>
		public int GetDistance(int x, int y, int x1, int y1)
		{
			return GetDistance(new GPoint(x, y), new GPoint(x1, y1));
		}

		/// <summary>
		/// The original game's map distance between two points: the longer side and half the shorter (rounded down).
		/// This is not the number of moves, see GetMoveCount.
		/// </summary>
		/// <param name="pt1">The position of the start point</param>
		/// <param name="pt2">The position of the destination point</param>
		/// <returns>The distance</returns>
		public int GetDistance(GPoint pt1, GPoint pt2)
		{
			return GetDistance(new GSize(GetDistanceOffset(pt1, pt2)));
		}

		/// <summary>
		/// The original game's map distance between two points: the longer side and half the shorter (rounded down).
		/// This is not the number of moves, see GetMoveCount.
		/// </summary>
		/// <param name="width">The width (number of cells between two points in X coordinate)</param>
		/// <param name="height">The width (number of cells between two points in Y coordinate)</param>
		/// <returns>The distance</returns>
		public int GetDistance(int width, int height)
		{
			return GetDistance(new GSize(width, height));
		}

		/// <summary>
		/// The original game's map distance between two points: the longer side and half the shorter (rounded down).
		/// This is not the number of moves, see GetMoveCount.
		/// </summary>
		/// <param name="size">The size (number of cells between two points in 2d space)</param>
		/// <returns>The distance</returns>
		public int GetDistance(GSize size)
		{
			size = AcrossTheSeam(size);

			return Math.Max(size.Width, size.Height) + Math.Min(size.Width, size.Height) / 2;
		}

		/// <summary>
		/// The original game's finer distance (0x2dc4:0x0243), twice the usual one without its rounding: it tells apart
		/// neighbouring squares that are about as far away
		/// </summary>
		/// <param name="width">The number of squares between two points in X coordinate</param>
		/// <param name="height">The number of squares between two points in Y coordinate</param>
		/// <returns>The distance in half squares</returns>
		public int GetFineDistance(int width, int height)
		{
			GSize size = AcrossTheSeam(new GSize(width, height));

			return Math.Max(size.Width, size.Height) * 2 + Math.Min(size.Width, size.Height);
		}

		/// <summary>
		/// The least number of moves between two points on an open map (Chebyshev distance), for finding paths: an estimate
		/// must not be longer than the path itself, or the shortest path can be missed
		/// </summary>
		/// <param name="pt1">The position of the start point</param>
		/// <param name="pt2">The position of the destination point</param>
		/// <returns>The number of moves</returns>
		public int GetMoveCount(GPoint pt1, GPoint pt2)
		{
			GSize size = AcrossTheSeam(new GSize(GetDistanceOffset(pt1, pt2)));

			return Math.Max(size.Width, size.Height);
		}

		/// <summary>The sides without their signs, the shorter way round the world</summary>
		private static GSize AcrossTheSeam(GSize size)
		{
			size = GSize.Abs(size);

			if (size.Width > MapManagement.XMedian)
			{
				size.Width = MapManagement.MapSize.Width - size.Width;
			}

			return size;
		}

		/// <summary>Is the square one of the 21 a city there works?</summary>
		public bool IsCitySquare(GPoint city, int x, int y)
		{
			GSize offset = GSize.Abs(new GSize(GetDistanceOffset(city, new GPoint(x, y))));

			return offset.Width <= 2 && offset.Height <= 2 && offset.Width + offset.Height < 4;
		}

		public GPoint GetDistanceOffset(GPoint start, GPoint end)
		{
			// Here we assume Y to be in the range 0..MapSize.Height, anything else is illegal
			// Y = start.Y, Y1 = end.Y
			// Y = 10, Y1 = 11 -> Y1 - Y = 11 - 10 = 1, OK
			// Y = 11, Y1 = 10 -> Y1 - Y = 10 - 11 = -1, OK, etc.

			// The X coordinate wraps itself around the Equator Line
			// case where start.X = 0 and destination.X = MapSize.Width - 1,
			// case where start.X = MapSize.Width - 1 and destination.X = 0, etc.
			// XMedian = 40, MapSize.Width = 80
			// X = start.X, X1 = end.X

			// Ensure also that difference is greater than XMedian so we get the smaller distance value
			if (start.X < end.X && (end.X - start.X) > XMedian)
			{
				// Here we normalize the start	
				// X = 0, X1 = 79, (X1 - X) = 79 > 40 -> X1 - (X + 80) = 79 - 80 = -1, OK
				// X = 10, X1 = 70, (X1 - X) = 60 > 40 -> X1 - (X + 80) = 70 - 90 = -20, OK
				// X = 19, X1 = 60, (X1 - X) = 41 > 40 -> X1 - (X + 80) = 60 - 99 = -39, OK
				// X = 9, X1 = 50, (X1 - X) = 41 > 40 -> X1 - (X + 80) = 50 - 89 = -39, OK
				return new GPoint(end.X - (start.X + MapSize.Width), end.Y - start.Y);
			}
			else if (start.X > end.X && (start.X - end.X) > XMedian)
			{
				// Here we normalize the end
				// X = 79, X1 = 0, (X - X1) = 79 > 40 -> (X1 + 80) - X = 80 - 79 = 1, OK
				// X = 70, X1 = 10, (X - X1) = 60 > 40 -> (X1 + 80) - X = 90 - 70 = 20, OK
				// X = 60, X1 = 19, (X - X1) = 41 > 40 -> (X1 + 80) - X = 99 - 60 = 39, OK
				// X = 50, X1 = 9, (X - X1) = 41 > 40 -> (X1 + 80) - X = 89 - 50 = 39, OK
				return new GPoint((end.X + MapSize.Width) - start.X, end.Y - start.Y);
			}

			// Both start and end X positions are in the same median area (difference is smaller than XMedian)
			// X = 10, X1 = 10 -> X1 - X = 10 - 10 = 0, OK
			// X = 10, X1 = 20 -> X1 - X = 20 - 10 = 10, OK
			// X = 20, X1 = 10 -> X1 - X = 10 - 20 = -10, OK
			// X = 10, X1 = 11 -> X1 - X = 11 - 10 = 1, OK
			// X = 11, X1 = 10 -> X1 - X = 10 - 11 = -1, OK
			// X = 40, X1 = 41 -> X1 - X = 41 - 40 = 1, OK
			// X = 41, X1 = 40 -> X1 - X = 40 - 41 = -1, OK
			// X = 20, X1 = 60 -> X1 - X = 60 - 20 = 40, OK
			// X = 60, X1 = 20 -> X1 - X = 20 - 60 = -40, OK
			// X = 70, X1 = 72 -> X1 - X = 72 - 70 = 2, OK
			// X = 72, X1 = 70 -> X1 - X = 70 - 72 = -2, OK
			return new GPoint(end.X - start.X, end.Y - start.Y);
		}

		public int GetMoveDirection(GPoint offset)
		{
			int directionIndex = -1;

			// Adjust for the horizontal map wrap. MoveDirections is expressed in signed offsets,
			// so reduce to the [-XMedian, XMedian> range rather than AdjustXPosition's [0, XSize>;
			// offsets already in range are unchanged.
			offset = new GPoint(AdjustXPosition(offset.X + XMedian) - XMedian, offset.Y);

			GPoint[] moveDirections = this.parent.MoveDirections;

			for (int i = 0; i < moveDirections.Length; i++)
			{
				if (moveDirections[i] == offset)
				{
					directionIndex = i;
					break;
				}
			}

			return directionIndex;
		}

		/// <summary>
		/// Tests if city is present at given coordinates
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns>City ID, otherwise -1</returns>
		public int GetCityByLocation(int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F0_2dc4_00ba({x}, {y})");

			// function body
			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				City city = this.parent.GameData.Cities[i];

				if (city.Status != CityStatusEnum.Invalid && city.Position.X == x && city.Position.Y == y)
				{
					return i;
				}
			}

			return -1;
		}

		/// <summary>
		/// Finds a nearest city
		/// </summary>
		/// <param name="pt"></param>
		/// <returns></returns>
		public int FindNearestCity(GPoint pt)
		{
			return FindNearestCity(pt.X, pt.Y);
		}

		/// <summary>
		/// Finds a nearest city
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public int FindNearestCity(int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F0_2dc4_0102({xPos}, {yPos})");

			// function body
			int minDistance = 999;
			int cityID = -1;

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				City city = this.parent.GameData.Cities[i];

				if (city.Status != CityStatusEnum.Invalid)
				{
					// Instruction address 0x2dc4:0x0142, size: 3
					int distance = this.parent.MapManagement.GetDistance(x, y, city.Position);

					if (distance < minDistance)
					{
						minDistance = distance;
						cityID = i;
					}
				}
			}

			return cityID;
		}
		#endregion

		private struct CityInfo
		{
			public readonly GPoint ScreenPos;
			public readonly int CityID;

			public CityInfo(int x, int y, int cityID)
			{
				this.ScreenPos = new GPoint(x, y);
				this.CityID = cityID;
			}
		}
	}
}
